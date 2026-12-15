function required(name) {
  const value = __ENV[name];
  if (!value) {
    throw new Error(`Environment variable ${name} is not set (see tests/k6/README.md)`);
  }
  return value;
}

export const BASE_URL = required('TEMPUS_BASE_URL').replace(/\/$/, '');
export const GROUP_PASSWORD = required('TEMPUS_GROUP_PASSWORD');

export const ENTRANCE_USER = __ENV.TEMPUS_ENTRANCE_USER || '';
export const ENTRANCE_PASSWORD = __ENV.TEMPUS_ENTRANCE_PASSWORD || '';

export const LOGINS = required('TEMPUS_LOAD_LOGINS')
  .split(',')
  .map((x) => x.trim())
  .filter((x) => x.length > 0);

export const DURATION = __ENV.LOAD_DURATION || '5m';
export const THINK_TIME_SECONDS = Number(__ENV.LOAD_THINK_TIME || 1.5);

export const RUN_ID = __ENV.LOAD_RUN_ID || 'local';
export const NOTE = `k6-${RUN_ID}`;

export const CLEANUP = (__ENV.LOAD_CLEANUP || 'true') !== 'false';

export const LOGIN_STAGGER_SECONDS = Number(__ENV.LOAD_LOGIN_STAGGER || 0.5);

export const MAX_ERROR_RATE = Number(__ENV.LOAD_MAX_ERROR_RATE || 0.01);
