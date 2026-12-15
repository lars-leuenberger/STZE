// Configuration from environment variables (k6 reads them with __ENV). No secrets in code.

function required(name) {
  const value = __ENV[name];
  if (!value) {
    throw new Error(`Environment variable ${name} is not set (see tests/k6/README.md)`);
  }
  return value;
}

export const BASE_URL = required('TEMPUS_BASE_URL').replace(/\/$/, '');
export const GROUP_PASSWORD = required('TEMPUS_GROUP_PASSWORD');

// Basic-auth "entrance" of the group server. Optional, a local instance has none.
export const ENTRANCE_USER = __ENV.TEMPUS_ENTRANCE_USER || '';
export const ENTRANCE_PASSWORD = __ENV.TEMPUS_ENTRANCE_PASSWORD || '';

// Comma separated logins of the employee accounts, one virtual user per login.
export const LOGINS = required('TEMPUS_LOAD_LOGINS')
  .split(',')
  .map((x) => x.trim())
  .filter((x) => x.length > 0);

export const DURATION = __ENV.LOAD_DURATION || '5m';
export const THINK_TIME_SECONDS = Number(__ENV.LOAD_THINK_TIME || 1.5);

// Identifies the bookings of this run (written into the booking note). Must be the same in every VU,
// setup and teardown, so it comes from the environment (the pipeline sets the run number).
export const RUN_ID = __ENV.LOAD_RUN_ID || 'local';
export const NOTE = `k6-${RUN_ID}`;

// Delete the bookings of this run in teardown. Set to "false" to keep them.
export const CLEANUP = (__ENV.LOAD_CLEANUP || 'true') !== 'false';
