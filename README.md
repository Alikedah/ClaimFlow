# ClaimFlow

ClaimFlow is a local technical assessment prototype for managing motor and property claims across markets. It supports claimant submission and status tracking, officer assignment and decisions, market workload and liability summaries, and Kafka lifecycle events. Settlements are simulated. Use synthetic data only.

Angular and TypeScript provide one browser app for both roles. The .NET 10 ASP.NET Core API uses Identity, JWT and EF Core with SQLite. The API writes claim changes, history and outbox events atomically. A background worker publishes events to Kafka, the only service running in Docker Compose. Native OpenAPI and Scalar document the REST endpoints. Tests run with xUnit and Vitest.

## Assessment Scope and Development Constraints

ClaimFlow is a local graduate assessment prototype. The assessment capped development at five hours, including setup. The implementation prioritizes the claims lifecycle, security, data integrity, reliable event publishing and usable dashboards. It demonstrates market isolation with Malaysia and Singapore and provides management reporting through the market-scoped officer dashboard. Advanced charts, broader search and additional frontend automation were deferred.

AI was used extensively for implementation, technical exploration and automated verification. The developer set scope, reviewed the application, tested workflows manually and directed corrections. See the [Human Developer Reflection](AI_WORKING_JOURNAL.md#human-developer-reflection) for the trade-offs and accountability statement.

## Prerequisites

- Windows with PowerShell and the .NET 10 SDK. The verified SDK is 10.0.404.
- Node.js and npm. The verified versions are Node.js 26.13.1 and npm 11.20.0 with Angular 22.3.0.
- Docker Desktop with Compose for Kafka. The API and Angular run directly on Windows.

## Run locally

From the repository root, restore the local EF tool, apply the database migration and set Development credentials in the current PowerShell session:

```powershell
dotnet restore ClaimFlow.slnx
dotnet tool restore
$env:ConnectionStrings__ClaimFlow = "Data Source=$(Join-Path $PWD 'claimflow.db')"
dotnet ef database update --project backend/ClaimFlow.Api

$key = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($key)
$rng.Dispose()
$env:Jwt__SigningKey = [Convert]::ToBase64String($key)
$env:Demo__Enabled = 'true'
$password = Read-Host 'Synthetic demo password (use upper/lowercase, digit and symbol)' -AsSecureString
$env:Demo__Password = [System.Net.NetworkCredential]::new('', $password).Password
docker compose up -d --wait
$env:Kafka__BootstrapServers = '127.0.0.1:9092'
dotnet run --project backend/ClaimFlow.Api --launch-profile https
```

The Development HTTPS profile serves [OpenAPI JSON](https://localhost:7178/openapi/v1.json) and [Scalar](https://localhost:7178/scalar/v1). Synthetic accounts are `claimant@example.test`, `claimant-other@example.test`, `officer@example.test` and `officer-other@example.test` for MY, and `claimant-sg@example.test` and `officer-sg@example.test` for SG. Seeding uses the supplied password for new accounts and preserves existing passwords.

The HTTPS profile requires a trusted local .NET development certificate. Browser trust remains unverified. Check certificate availability with `dotnet dev-certs https --check --trust`.

In a separate PowerShell window, run the Angular scaffold:

```powershell
cd frontend
npm.cmd ci
npm.cmd start
```

Open [the Angular app](http://localhost:4200/). As a claimant, use **Dashboard**, **My Claims** and **Submit Claim**. As a same-market officer, use **Dashboard**, **Claim Queue**, **My Assigned Claims** and **Team Workload**. Open a claim to see its timeline and available actions. Enter money in major units with up to two decimals, for example `1500.50`. The UI stores the access token in memory, so a refresh requires a new login. To build it for production, run `npm.cmd run build` from `frontend/`.

Browser Back and Forward restore dashboard, list, form and detail views. List filters and pages use URL query parameters. History navigation reads data without replaying claim creation or workflow actions. Signing out clears the session and previously visited protected URLs redirect to sign-in.

## Run tests

From the repository root, run `dotnet test ClaimFlow.slnx`. From `frontend/`, run `npm.cmd test -- --watch=false`. Backend integration tests use fresh temporary SQLite databases.

## Kafka and limitations

REST writes succeed during broker outages and queue lifecycle events in SQLite. When the broker is available, the worker publishes to `claimflow.claim-events.v1`, keyed by claim ID. The API can run without `Kafka__BootstrapServers` while developing against SQLite. Run `docker compose stop kafka` to stop the local broker while preserving its data.

To watch lifecycle events after the first claim is submitted, run:

```powershell
docker compose exec kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:29092 --topic claimflow.claim-events.v1 --from-beginning --property print.key=true
```

The assessment describes six APAC markets. The approved prototype demonstrates isolation with MY/MYR and SG/SGD. The API stores integer minor units and supports one full settlement for the approved amount. The officer dashboard provides market-scoped workload, all-time completion counts by recorded assignee and simplified operational liability. Both roles use one app. A separate manager role and cross-market reporting are outside the approved scope.

- [Project specification](MASTER_PROMPT.md)
- [Current project context](PROJECT_CONTEXT.md)
- [Requirements and verification evidence](docs/REQUIREMENTS_TRACKER.md)
- [Architecture](docs/ARCHITECTURE.md)
- [API](docs/API.md)
- [Verification](docs/TESTING.md)
- [Windows runbook and manual checks](docs/HUMAN_REVIEW.md)
- [Synthetic multi-account demo](docs/FINAL_DEMO_DATA.md)
- [AI working journal](AI_WORKING_JOURNAL.md)
