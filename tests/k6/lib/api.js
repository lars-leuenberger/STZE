import http from 'k6/http';
import encoding from 'k6/encoding';
import { BASE_URL, ENTRANCE_USER, ENTRANCE_PASSWORD, GROUP_PASSWORD } from './config.js';

// Every session has its own cookie jar, so one virtual user can hold several logins
// (setup and teardown log in with all accounts).
export function newSession() {
  return { jar: new http.CookieJar() };
}

function headers(hasBody) {
  const result = { 'X-Tempus': '1' };
  if (hasBody) result['Content-Type'] = 'application/json';
  if (ENTRANCE_USER) {
    result.Authorization = 'Basic ' + encoding.b64encode(`${ENTRANCE_USER}:${ENTRANCE_PASSWORD}`);
  }
  return result;
}

function request(session, method, path, body, tags) {
  const hasBody = body !== undefined;
  return http.request(method, BASE_URL + path, hasBody ? JSON.stringify(body) : null, {
    jar: session.jar,
    headers: headers(hasBody),
    tags,
  });
}

export function login(session, login, tags) {
  return request(session, 'POST', '/api/login', { login, password: GROUP_PASSWORD }, tags);
}

export function readState(session, month, person, tags) {
  const parts = [];
  if (person !== undefined) parts.push(`person=${person}`);
  if (month !== undefined) parts.push(`month=${month}`);
  return request(session, 'GET', `/api/state?${parts.join('&')}`, undefined, tags);
}

export function createEntry(session, entry, tags) {
  return request(session, 'POST', '/api/entries', entry, tags);
}

// Deletes many bookings in parallel (http.batch). Each item is { session, id }, so one batch can span all accounts.
export function deleteEntries(items, tags) {
  const requests = items.map((item) => ({
    method: 'DELETE',
    url: `${BASE_URL}/api/entries/${item.id}`,
    body: null,
    params: { jar: item.session.jar, headers: headers(false), tags },
  }));
  return http.batch(requests);
}
