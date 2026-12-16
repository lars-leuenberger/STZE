# k6 load test (TC-053)

Response time and stability under load against the group server. Target (Lastsoll A-09):

- p(95) of the response time < 2000 ms
- failed requests < 1 % (`LOAD_MAX_ERROR_RATE`)
- increase of the bookings = number of successful booking requests

Scenario: 40 virtual users (one per employee account) for 5 minutes. Each one logs in once (staggered by 0.5 s per user, so the 40 password checks do not hit the server in the same second), then repeats: book the next
5-minute interval, load the journal, load the monthly evaluation (both `GET /api/state`; the second one with the `person`
parameter, as the app does). A day has 288 intervals, with the default think time of 1.5 s a user stays below that.

## Files

| File | Content |
| --- | --- |
| `tc-053-load.js` | Scenario, thresholds, `setup`, `teardown`, `handleSummary` |
| `lib/config.js` | Environment variables |
| `lib/api.js` | Tempus API calls (login, state, create and delete booking) |
| `lib/time.js` | Date and time helpers |

## Run locally

Install k6 (`winget install k6`), then in the repository root (PowerShell):

```powershell
$env:TEMPUS_BASE_URL = "https://..."          # group server, or a local instance
$env:TEMPUS_ENTRANCE_USER = "..."             # empty for a local instance
$env:TEMPUS_ENTRANCE_PASSWORD = "..."
$env:TEMPUS_GROUP_PASSWORD = "..."
$env:TEMPUS_LOAD_LOGINS = "login1,login2,..."  # 40 employee accounts
$env:LOAD_DURATION = "30s"                     # optional, default 5m
New-Item -ItemType Directory -Force k6-results | Out-Null
k6 run tests/k6/tc-053-load.js
```

| Variable | Default | Meaning |
| --- | --- | --- |
| `TEMPUS_BASE_URL`, `TEMPUS_GROUP_PASSWORD`, `TEMPUS_LOAD_LOGINS` | required | Server, shared password, one login per virtual user |
| `TEMPUS_ENTRANCE_USER`, `TEMPUS_ENTRANCE_PASSWORD` | empty | Basic auth in front of the group server |
| `LOAD_DURATION` | `5m` | Duration of the load phase |
| `LOAD_THINK_TIME` | `1.5` | Pause in seconds between two iterations |
| `LOAD_RUN_ID` | `local` | Marks the bookings (`k6-<id>` in the note). The pipeline uses the run number |
| `LOAD_LOGIN_STAGGER` | `0.5` | Seconds between the logins of two neighbouring virtual users |
| `LOAD_MAX_ERROR_RATE` | `0.01` | Tolerated share of failed requests and checks (0.01 = 1 %) |
| `LOAD_CLEANUP` | `true` | `false` keeps the bookings after the run |
| `LOAD_RESULTS_DIR` | `k6-results` | Folder for `summary.json`. It must exist (k6 does not create it) |

Every failed request is written to the log as `FAILED <check>: HTTP <status> ...` (status 0 = timeout or connection error).

The pass/fail result comes from the thresholds (exit code 99 if one fails). The booking count criterion is in
`summary.json` (`oracle.ok`); the pipeline checks it with `jq`. For the HTML report set `K6_WEB_DASHBOARD=true`,
`K6_WEB_DASHBOARD_PORT=-1` and `K6_WEB_DASHBOARD_EXPORT=k6-results/index.html`.

## Isolation and idempotence (the group server cannot be reset)

- `setup()` selects per account the latest past day without bookings, approved absence or closed month. A rerun never
  collides with earlier data.
- Every account is used by exactly one virtual user, so users never conflict with each other.
- Teardown deletes the bookings of all accounts in parallel (`http.batch`). Timeouts: setup 10 min, teardown 20 min.
- All bookings carry the note `k6-<run id>`. `teardown()` counts them (compared with the successful booking requests,
  never with absolute numbers) and deletes them again, so the day is free for the next run.
- `loadtest.yml` shares a concurrency group with `tests.yml`: a load test never overlaps with the nightly access rights tests.
- If a run is aborted before teardown, its bookings stay on that day (note `k6-<run id>`); the next run uses another day.

## Pipeline

`.github/workflows/loadtest.yml`, manual start. Required in addition to the variables and secrets of the other
workflows: the repository variable `TEMPUS_LOAD_LOGINS`. On `main` the HTML report is published to `/k6/` of the
report branch (the Allure and coverage reports stay untouched), and the landing page links to it.
