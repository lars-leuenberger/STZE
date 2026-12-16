# Software Test Zeiterfassungssystem - STZE

Automated tests for Tempus. The test cases are defined in [`docs/Testfälle v1.CSV`](../docs/Testf%C3%A4lle%20v1.CSV).

- [Structure](#structure)
- [Conventions](#conventions)
- [Configuration](#configuration)
- [Run the tests locally](#run-the-tests-locally)
- [Load test (k6)](#load-test-k6)
- [Pipeline](#pipeline)
- [Reports](#reports-github-pages)

## Structure

| Folder | Level (`Trait Level`) | Runs against | Content |
| --- | --- | --- | --- |
| `Tempus.Core.Tests` | `Unit` | no server | xUnit tests on `Tempus.Core` |
| `Tempus.Api.Tests` | `Api` | local instance | HTTP tests with `HttpClient` |
| `Tempus.Api.Tests` | `AccessRights` | group server | HTTP tests for roles and permissions |
| `Tempus.E2E.Tests` | `E2E` | local instance | Selenium with headless Chrome |
| `Tempus.TestSupport` | – | – | Shared code: local instance startup (`TempusAppFixture`), `TempusApiClient`, `TestConfig` |
| `k6` | – | group server | Load test TC-053 (JavaScript, not part of `Tempus.sln`) |

## Conventions

Everything is English except the display name, which is German and starts with the test case ID:

```csharp
[Fact(DisplayName = "TC-021 Liste der Abwesenheitsarten")]
[Trait("TC", "TC-021")]
[Trait("Level", "Unit")]        // Unit | Api | E2E | AccessRights
[Trait("Priority", "P1")]       // P1 | P2 | P3
[Trait("Testziel", "Z-05")]     // test objective from the Testkonzept
[Trait("Risiko", "R-05")]       // risk from the Testkonzept
[AllureParentSuite("Unit")]     // same value as Level, top-level folder in the report
[AllureSeverity(SeverityLevel.critical)]  // P1 = critical, P2 = normal, P3 = minor
```

- Test methods are named `Subject_Condition_Expectation`.
- The Allure attributes need the usings `Allure.Xunit.Attributes` and `Allure.Net.Commons`.
- Api and E2E test classes belong to the collection `TempusAppCollection`, which provides the local instance.
- Tests that need the group server use `[RequiresEnvFact(...)]` instead of `[Fact]`.
- Tests that depend on the current time of day use `[TimeOfDayFact(earliest, latest)]` and are skipped outside that window.
- `TC-901` is a smoke test for the pipeline and has no test case in the CSV.

## Configuration

All addresses and credentials come from environment variables. No passwords in code.

| Variable | Used by | Meaning |
| --- | --- | --- |
| `TEMPUS_DEMO_PASSWORD` | Api, E2E | Demo password of the local instance (see the [README in the repository root](../README.md)) |
| `TEMPUS_LOCAL_URL` | Api, E2E | Optional. Address of an already running local instance, e.g. `http://127.0.0.1:5184`. **Not set**: the tests start their own instance with a fresh copy of the demo data |
| `TEMPUS_LOCAL_DATA_DIR` | Api | Data directory of the instance behind `TEMPUS_LOCAL_URL`. Needed by TC-016 (backdates the timer in the database). Not needed when the tests start their own instance |
| `TEMPUS_BASE_URL` | AccessRights, k6 | Address of the group server |
| `TEMPUS_ENTRANCE_USER`, `TEMPUS_ENTRANCE_PASSWORD` | AccessRights, k6 | Entrance credentials (HTTP Basic Auth) of the group server |
| `TEMPUS_GROUP_PASSWORD` | AccessRights, k6 | Initial password of the accounts on the group server |

Locally, the access rights tests are skipped if their variables are missing. In the pipeline (`CI=true`) they fail instead, so a missing secret does not go unnoticed.

The k6 load test has [additional variables](#variables).

## Run the tests locally

Needs the .NET 10 SDK, and Google Chrome for the E2E tests. In the repository root (PowerShell):

```powershell
$env:TEMPUS_DEMO_PASSWORD = "<demo password>"
dotnet test tests/Tempus.Core.Tests --filter "Level=Unit"
dotnet test tests/Tempus.Api.Tests  --filter "Level=Api"
dotnet test tests/Tempus.E2E.Tests  --filter "Level=E2E"
```

Access rights tests against the group server:

```powershell
$env:TEMPUS_BASE_URL = "https://..."
$env:TEMPUS_ENTRANCE_USER = "..."
$env:TEMPUS_ENTRANCE_PASSWORD = "..."
$env:TEMPUS_GROUP_PASSWORD = "..."
dotnet test tests/Tempus.Api.Tests --filter "Level=AccessRights"
```

A single test case: `--filter "TC=TC-021"`. Results as a trx file: `--logger "trx;LogFileName=unit.trx" --results-directory TestResults`.

## Load test (k6)

TC-053 measures response time and stability under load. It passes if:

- p(95) of the response time during the load phase is < 2000 ms
- failed requests during the load phase are < 1 %, and > 99 % of the checks pass
- at least one booking succeeds
- the number of bookings found afterwards equals the number of successful booking requests

The first three are k6 thresholds (exit code 99 if one fails). The booking count is written to `summary.json` as `oracle.ok`, which the pipeline checks with `jq`.

### Scenario

One virtual user per login in `TEMPUS_LOAD_LOGINS` (40 employee accounts), for 5 minutes by default. Each user logs in once (staggered by 0.5 s per user, so the password checks do not hit the server in the same second), then repeats:

1. Book the next 5-minute interval
2. Load the journal (`GET /api/state`)
3. Load the monthly evaluation (`GET /api/state` with the `person` parameter, as the app does)
4. Wait 1.5 s

### Files

| File | Content |
| --- | --- |
| `k6/load.js` | Scenario, thresholds, `setup`, `teardown`, `handleSummary` |
| `k6/lib/config.js` | Environment variables |
| `k6/lib/api.js` | Tempus API calls (login, state, create and delete booking) |
| `k6/lib/time.js` | Date and time helpers |

### Run locally

Install k6 (`winget install k6`), then in the repository root (PowerShell):

```powershell
$env:TEMPUS_BASE_URL = "https://..."          # group server, or a local instance
$env:TEMPUS_ENTRANCE_USER = "..."             # empty for a local instance
$env:TEMPUS_ENTRANCE_PASSWORD = "..."
$env:TEMPUS_GROUP_PASSWORD = "..."
$env:TEMPUS_LOAD_LOGINS = "login1,login2,..."
$env:LOAD_DURATION = "30s"                    # optional, default 5m
New-Item -ItemType Directory -Force k6-results | Out-Null
k6 run tests/k6/load.js
```

For the HTML report, additionally set `K6_WEB_DASHBOARD=true`, `K6_WEB_DASHBOARD_PORT=-1` and `K6_WEB_DASHBOARD_EXPORT=k6-results/index.html`.

Every failed check is written to the log as `FAILED <check>: HTTP <status> ...` (status 0 = timeout or connection error).

### Variables

In addition to the [group server variables](#configuration):

| Variable | Default | Meaning |
| --- | --- | --- |
| `TEMPUS_LOAD_LOGINS` | required | Comma-separated logins, one per virtual user |
| `LOAD_DURATION` | `5m` | Duration of the load phase |
| `LOAD_THINK_TIME` | `1.5` | Pause in seconds between two iterations |
| `LOAD_RUN_ID` | `local` | Marks the bookings (`k6-<id>` in the note). The pipeline uses run ID and attempt |
| `LOAD_LOGIN_STAGGER` | `0.5` | Seconds between the logins of two neighbouring virtual users |
| `LOAD_MAX_ERROR_RATE` | `0.01` | Tolerated share of failed requests and checks (0.01 = 1 %) |
| `LOAD_CLEANUP` | `true` | `false` keeps the bookings after the run |
| `LOAD_RESULTS_DIR` | `k6-results` | Folder for `summary.json`. It must exist (k6 does not create it) |

### Isolation and cleanup

The group server cannot be reset, so the load test cleans up after itself:

- `setup` selects per account the latest past day (up to 62 days back) without bookings, approved absence or closed month.
- Every account is used by exactly one virtual user, so users never conflict with each other.
- All bookings carry the note `k6-<run id>`. `teardown` counts the bookings on the selected days and deletes those with this note. Timeouts: setup 10 min, teardown 20 min.
- If a run is aborted before `teardown`, its bookings stay on that day and the next run selects another day.

## Pipeline

| File | Trigger | Content |
| --- | --- | --- |
| `.github/workflows/tests.yml` | daily at 03:17 UTC (04:17 Swiss winter time, 05:17 summer time), manual | Unit, Api, E2E and access rights tests; one trx file per level in the artifact `test-results`; publishes the reports |
| `.github/workflows/loadtest.yml` | manual only, with the duration of the load phase as input | k6 load test TC-053; results in the artifact `k6-results`; publishes the k6 report |
| `.github/workflows/pr-check.yml` | pull request to `main` | build only; the job `build` is the required check |

`tests.yml` and `loadtest.yml` share a concurrency group, so a load test never overlaps with the access rights tests.

Required settings (Settings, Secrets and variables, Actions):

- Variables: `TEMPUS_BASE_URL`, `TEMPUS_LOAD_LOGINS` (load test only), optional `TEMPUS_LOCAL_URL`
- Secrets: `TEMPUS_DEMO_PASSWORD`, `TEMPUS_ENTRANCE_USER`, `TEMPUS_ENTRANCE_PASSWORD`, `TEMPUS_GROUP_PASSWORD`

## Reports (GitHub Pages)

Runs on `main` publish to the branch `report`:

| URL path | Content | Published by |
| --- | --- | --- |
| `/` | Landing page with the links and the time of the last test run | `tests.yml` |
| `/allure/` | Allure 3 report of all xUnit levels, with trend history | `tests.yml` |
| `/coverage/` | Code coverage of the unit tests (coverlet + ReportGenerator) | `tests.yml` |
| `/k6/` | k6 report of the last load test. Not part of Allure, as k6 has no Allure format | `loadtest.yml` |

The link to the site is shown in the run summary. Runs from another branch do not publish anything.

**One-time setup:** after the first run on `main` has created the branch `report`, open Settings, Pages, and choose "Deploy from a branch", branch `report`, folder `/ (root)`.

How it works:

- `Allure.Xunit` writes `allure-results/` next to each test assembly. The pipeline collects them and runs `allure generate` (configuration: `allurerc.json` in the repository root).
- Trend history is the file `history.jsonl` on the `report` branch. The branch has a single commit that is force-pushed on every run, so the repository does not grow.
- Coverage is collected only by the unit test step. Api and E2E tests run Tempus as a separate process, which coverlet does not measure.
- `xunit.runner.visualstudio` is pinned to 2.8.2. Version 3.x prevents Allure from writing results (no error, just an empty report). Do not update it without testing.

To generate the Allure report locally (needs Node.js), copy the contents of the folders `tests/*/bin/<Debug|Release>/net10.0/allure-results` into one folder `allure-results`, then:

```powershell
npx allure@3.34.1 generate --clean allure-results
```

```powershell
npx allure@3.34.1 open site/allure
```
