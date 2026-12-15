# Software Test Zeiterfassungssystem - STZE

## Structure

| Folder | Level (`Trait Level`) | Content |
| --- | --- | --- |
| `Tempus.Core.Tests` | `Unit` | xUnit tests on `Tempus.Core` (no server) |
| `Tempus.Api.Tests` | `Api`, `AccessRights` | HTTP tests with `HttpClient`. `Api` runs against the local instance, `AccessRights` against the group server |
| `Tempus.E2E.Tests` | `E2E` | Selenium (headless Chrome) against the local instance |
| `Tempus.TestSupport` | – | Shared code: local instance startup (`TempusAppFixture`), `TempusApiClient`, `TestConfig` |
| `k6` | – | Load test TC-053 with k6 against the group server (JavaScript, not part of `Tempus.sln`, started manually) |

Every test method carries the traits `TC` (ID from the Excel), `Level` and `Priority`, and the ID in its display name. Everything is English except the display name, which stays German:

```csharp
[Fact(DisplayName = "TC-001 Buchung speichern")]
[Trait("TC", "TC-001")]
[Trait("Level", "Api")]       // Unit | Api | E2E | AccessRights
[Trait("Priority", "P1")]     // P1 | P2 | P3
```

The four example tests `TC-900` to `TC-903` are pipeline smoke tests. They get replaced by the real test cases from the Excel.

## Configuration (environment variables, no passwords in code)

| Variable | Used by | Meaning |
| --- | --- | --- |
| `TEMPUS_DEMO_PASSWORD` | Api, E2E | Demo password of the local instance (see the README in the repository root) |
| `TEMPUS_LOCAL_URL` | Api, E2E | Address of an already running local instance, e.g. `http://127.0.0.1:5184`. **Not set**: the tests start their own instance with a fresh copy of the demo data |
| `TEMPUS_LOCAL_DATA_DIR` | Api | Data directory of the instance behind `TEMPUS_LOCAL_URL`. Only TC-016 needs it (backdates the timer in the database). Not needed when the tests start their own instance |
| `TEMPUS_BASE_URL` | AccessRights | Address of the group server |
| `TEMPUS_ENTRANCE_USER`, `TEMPUS_ENTRANCE_PASSWORD` | AccessRights | Entrance credentials (HTTP Basic Auth) of the group server |
| `TEMPUS_GROUP_PASSWORD` | AccessRights | Initial password of the accounts on the group server |

Without the access rights variables, those tests are skipped locally. In the pipeline (`CI=true`) they fail instead, so a missing secret does not go unnoticed.

## Run locally

```powershell
$env:TEMPUS_DEMO_PASSWORD = "<demo password from the README>"
dotnet test tests/Tempus.Core.Tests --filter "Level=Unit"
dotnet test tests/Tempus.Api.Tests  --filter "Level=Api"
dotnet test tests/Tempus.E2E.Tests  --filter "Level=E2E"      # needs Google Chrome
```

Results as a trx file: `--logger "trx;LogFileName=unit.trx" --results-directory TestResults`.

## Pipeline

| File | Trigger | Content |
| --- | --- | --- |
| `.github/workflows/tests.yml` | daily 05:00 Swiss time, manual (`workflow_dispatch`) | Unit, API, E2E, access rights; one trx file per level in the artifact `test-results`; publishes the reports (see below) |
| `.github/workflows/loadtest.yml` | manual only (`workflow_dispatch`) | k6 load test TC-053 (about 8 minutes, 40 virtual users), publishes `/k6/`. Shares a concurrency group with `tests.yml`, so both never run at the same time |
| `.github/workflows/pr-check.yml` | pull request to `main` | build only; the job `build` is the required check |

Repository variables (Settings, Secrets and variables, Actions, Variables): `TEMPUS_BASE_URL`, optional `TEMPUS_LOCAL_URL`.
Secrets: `TEMPUS_DEMO_PASSWORD`, `TEMPUS_ENTRANCE_USER`, `TEMPUS_ENTRANCE_PASSWORD`, `TEMPUS_GROUP_PASSWORD`.
The load test additionally needs the repository variable `TEMPUS_LOAD_LOGINS` (see [k6/README.md](k6/README.md)).

## Reports (GitHub Pages)

Every run of `tests.yml` on `main` publishes one site to the branch `report`:

| URL path | Content |
| --- | --- |
| `/` | Landing page with the links and the time of the last run |
| `/allure/` | Allure 3 report of all levels, with trend history |
| `/coverage/` | Code coverage of the unit tests (coverlet + ReportGenerator) |
| `/k6/` | k6 report of the last load test (`loadtest.yml`, TC-053). Not part of Allure: k6 has no Allure format, pass/fail comes from the k6 thresholds |

The link is also shown in the run summary. Runs started from another branch build the report but do not publish it.

**One-time setup:** after the first run on `main` has created the branch `report`, open Settings, Pages, and choose "Deploy from a branch", branch `report`, folder `/ (root)`.

How it works:

- `Allure.Xunit` writes `allure-results/` next to each test assembly. The pipeline collects them and runs `allure generate` (configuration: `allurerc.json` in the repository root).
- Trend history is the file `history.jsonl` on the `report` branch. The branch has a single commit that is force-pushed on every run, so the repository does not grow.
- Coverage is collected only by the unit test step. Api and E2E tests start Tempus as a separate process, which coverlet does not measure.

Rules for test cases (so that they appear correctly in the report):

- The `DisplayName` (German, with the TC-ID) is the name in the report.
- Next to the traits, set `[AllureParentSuite("<Level>")]` (top-level folder) and `[AllureSeverity(SeverityLevel.<...>)]`. Mapping: P1 is `critical`, P2 is `normal`, P3 is `minor`. Usings: `Allure.Xunit.Attributes` and `Allure.Net.Commons`.
- `xunit.runner.visualstudio` is pinned to 2.8.2. Version 3.x prevents Allure from writing results (no error, just an empty report). Do not update it without testing.

Run Allure locally (needs Node.js): collect the folders `tests/*/bin/Release/net10.0/allure-results`, then `npx allure@3.34.1 generate --clean <folder>` and `npx allure open`.

