import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';
import exec from 'k6/execution';
import {
  BASE_URL, LOGINS, DURATION, THINK_TIME_SECONDS, RUN_ID, NOTE, CLEANUP, LOGIN_STAGGER_SECONDS, MAX_ERROR_RATE,
} from './lib/config.js';
import { newSession, login, readState, createEntry, deleteEntries } from './lib/api.js';
import { SLOTS_PER_DAY, SLOT_MINUTES, clock, addDays, monthOf, previousMonth } from './lib/time.js';

const bookingsOk = new Counter('bookings_ok');
const bookingsFound = new Counter('bookings_found');

export const options = {
  scenarios: {
    load: {
      executor: 'constant-vus',
      vus: LOGINS.length,
      duration: DURATION,
      gracefulStop: '30s',
    },
  },
  thresholds: {
    'http_req_duration{phase:load}': ['p(95)<2000'],
    'http_req_failed{phase:load}': [`rate<${MAX_ERROR_RATE}`],
    'checks{phase:load}': [`rate>${1 - MAX_ERROR_RATE}`],
    bookings_ok: ['count>0'],
  },
  setupTimeout: '10m',
  teardownTimeout: '20m',
  batch: 50,
  batchPerHost: 50,
};

const LOAD = { phase: 'load' };
const SETUP = { phase: 'setup' };
const TEARDOWN = { phase: 'teardown' };

let session = null;
let slot = 0;

function verify(response, name, expectedStatus, tags) {
  const ok = check(response, { [name]: (r) => r.status === expectedStatus }, tags);
  if (!ok) {
    const body = response.body ? String(response.body).slice(0, 200) : '';
    console.warn(`FAILED ${name}: HTTP ${response.status} after ${Math.round(response.timings.duration)} ms, `
      + `${response.request.method} ${response.request.url}, error="${response.error || ''}", body="${body}"`);
  }
  return ok;
}

function parse(response) {
  return response.status === 200 ? response.json() : null;
}

function loginOrFail(sessionToUse, user, tags) {
  const response = login(sessionToUse, user, tags);
  if (response.status !== 204) {
    throw new Error(`Login of ${user} failed: HTTP ${response.status}`);
  }
}

function pickFreeDay(states, person) {
  const today = states.current.today;
  const earliest = person.start > addDays(today, -62) ? person.start : addDays(today, -62);
  for (let day = addDays(today, -1); day >= earliest; day = addDays(day, -1)) {
    const state = states[monthOf(day)];
    if (!state || state.closed) continue;
    if (state.entries.some((e) => e.day === day)) continue;
    if (state.absences.some((a) => a.status === 'Bewilligt' && a.von <= day && day <= a.bis)) continue;
    return { day, baseline: 0 };
  }
  throw new Error(`No free past day found for ${person.login}`);
}

export function setup() {
  const accounts = [];
  for (const user of LOGINS) {
    const s = newSession();
    loginOrFail(s, user, SETUP);
    const current = parse(readState(s, undefined, undefined, SETUP));
    if (!current) throw new Error(`State of ${user} not readable`);
    const states = { current };
    states[current.month] = current;
    const previous = previousMonth(current.month);
    states[previous] = parse(readState(s, previous, undefined, SETUP));
    const { day, baseline } = pickFreeDay(states, current.person);
    accounts.push({
      login: user,
      personId: current.person.id,
      projectId: current.projects[0].id,
      day,
      baseline,
    });
  }
  console.log(`TC-053 run ${RUN_ID} against ${BASE_URL}: ${accounts.map((a) => `${a.login}@${a.day}`).join(', ')}`);
  return { accounts };
}

export default function (data) {
  const account = data.accounts[exec.vu.idInTest - 1];
  if (session === null) {
    if (exec.vu.iterationInScenario === 0) sleep((exec.vu.idInTest - 1) * LOGIN_STAGGER_SECONDS);
    session = newSession();
    const response = login(session, account.login, LOAD);
    const ok = verify(response, 'login 204', 204, LOAD);
    if (!ok) {
      session = null;
      sleep(THINK_TIME_SECONDS);
      return;
    }
  }

  if (slot < SLOTS_PER_DAY) {
    const from = slot * SLOT_MINUTES;
    const response = createEntry(session, {
      day: account.day,
      from: clock(from),
      to: clock(from + SLOT_MINUTES),
      pause: 0,
      projectId: account.projectId,
      note: NOTE,
    }, LOAD);
    slot++;
    if (verify(response, 'booking 204', 204, LOAD)) bookingsOk.add(1);
  }

  const month = account.day.slice(0, 7);
  const journal = readState(session, month, undefined, { phase: 'load', step: 'journal' });
  verify(journal, 'journal 200', 200, LOAD);
  const monthly = readState(session, month, account.personId, { phase: 'load', step: 'monthly' });
  verify(monthly, 'monthly evaluation 200', 200, LOAD);

  sleep(THINK_TIME_SECONDS);
}

export function teardown(data) {
  const toDelete = [];
  for (const account of data.accounts) {
    const s = newSession();
    loginOrFail(s, account.login, TEARDOWN);
    const state = parse(readState(s, account.day.slice(0, 7), undefined, TEARDOWN));
    if (!state) throw new Error(`State of ${account.login} not readable in teardown`);
    const onDay = state.entries.filter((e) => e.day === account.day);
    const own = onDay.filter((e) => e.note === NOTE);
    bookingsFound.add(onDay.length - account.baseline);
    console.log(`${account.login}: ${own.length} bookings of this run on ${account.day}`);
    for (const entry of own) toDelete.push({ session: s, id: entry.id });
  }
  if (!CLEANUP) return;
  const chunk = 500;
  for (let i = 0; i < toDelete.length; i += chunk) {
    const responses = deleteEntries(toDelete.slice(i, i + chunk), TEARDOWN);
    for (const response of responses) verify(response, 'cleanup 204', 204, TEARDOWN);
  }
  console.log(`Cleanup: ${toDelete.length} bookings deleted`);
}

function metric(data, name, key) {
  const m = data.metrics[name];
  return m && m.values ? m.values[key] : undefined;
}

export function handleSummary(data) {
  const ok = metric(data, 'bookings_ok', 'count') || 0;
  const found = metric(data, 'bookings_found', 'count') || 0;
  const thresholds = {};
  for (const [name, m] of Object.entries(data.metrics)) {
    if (m.thresholds) for (const [rule, t] of Object.entries(m.thresholds)) thresholds[`${name} ${rule}`] = t.ok;
  }
  const result = {
    testCase: 'TC-053',
    runId: RUN_ID,
    baseUrl: BASE_URL,
    oracle: { successfulBookingRequests: ok, bookingsFound: found, ok: ok === found },
    p95: metric(data, 'http_req_duration{phase:load}', 'p(95)'),
    failedRate: metric(data, 'http_req_failed{phase:load}', 'rate'),
    requests: metric(data, 'http_reqs', 'count'),
    thresholds,
  };
  const lines = [
    `TC-053 run ${RUN_ID}`,
    `  p(95) response time: ${result.p95 === undefined ? 'n/a' : result.p95.toFixed(0) + ' ms'}`,
    `  failed requests:     ${result.failedRate === undefined ? 'n/a' : (result.failedRate * 100).toFixed(2) + ' %'}`,
    `  bookings:            ${ok} successful requests, ${found} found -> ${result.oracle.ok ? 'OK' : 'MISMATCH'}`,
    ...Object.entries(thresholds).map(([k, v]) => `  threshold ${v ? 'ok    ' : 'FAILED'} ${k}`),
    '',
  ];
  const dir = __ENV.LOAD_RESULTS_DIR || 'k6-results';
  return {
    stdout: lines.join('\n'),
    [`${dir}/summary.json`]: JSON.stringify({ ...result, raw: data }, null, 2),
  };
}
