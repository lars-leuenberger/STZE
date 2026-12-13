# Software Test Time Tracking System - STZE

## Structure

| Folder | Level (`Trait Level`) | Content |
| --- | --- | --- |
| `Tempus.Core.Tests` | `Unit` | xUnit tests on `Tempus.Core` (no server) |
| `Tempus.Api.Tests` | `Api`, `AccessRights` | HTTP tests with `HttpClient`. `Api` runs against the local instance, `AccessRights` against the group server |
| `Tempus.E2E.Tests` | `E2E` | Selenium (headless Chrome) against the local instance |
| `Tempus.TestSupport` | – | Shared code: local instance startup (`TempusAppFixture`), `TempusApiClient`, `TestConfig` |
| `k6` | – | Load test (added later, started manually) |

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
| `.github/workflows/tests.yml` | daily 05:00 Swiss time, manual (`workflow_dispatch`) | Unit, API, E2E, access rights; one trx file per level in the artifact `test-results` |
| `.github/workflows/pr-check.yml` | pull request to `main` | build only; the job `build` is the required check |

Repository variables (Settings, Secrets and variables, Actions, Variables): `TEMPUS_BASE_URL`, optional `TEMPUS_LOCAL_URL`.
Secrets: `TEMPUS_DEMO_PASSWORD`, `TEMPUS_ENTRANCE_USER`, `TEMPUS_ENTRANCE_PASSWORD`, `TEMPUS_GROUP_PASSWORD`.
