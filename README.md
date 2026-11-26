# ClaimFlow

ClaimFlow is a local technical assessment prototype for managing motor and property claims across markets. It supports claimant submission and status tracking, officer assignment and decisions, market workload and liability summaries, and Kafka lifecycle events. Settlements are simulated. Use synthetic data only.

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

Open [the Angular app](http://localhost:4200/). Sign in as a claimant to submit a claim. Sign in as a same-market officer to pick it up and assess, request information, approve, reject or settle as allowed by its status. The UI stores the access token in memory, so a refresh requires a new login. To build it for production, run `npm.cmd run build` from `frontend/`.

## Run tests

From the repository root, run `dotnet test ClaimFlow.slnx`. From `frontend/`, run `npm.cmd test -- --watch=false`. Backend integration tests use fresh temporary SQLite databases.

## Kafka and limitations

REST writes succeed during broker outages and queue lifecycle events in SQLite. When the broker is available, the worker publishes to `claimflow.claim-events.v1`, keyed by claim ID. The API can run without `Kafka__BootstrapServers` while developing against SQLite. Run `docker compose stop kafka` to stop the local broker while preserving its data.

To watch lifecycle events after the first claim is submitted, run:

```powershell
docker compose exec kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:29092 --topic claimflow.claim-events.v1 --from-beginning --property print.key=true
```

The demo supports MY/MYR and SG/SGD. Amounts are integer minor units, with a single settlement for the full approved amount. Reporting is scoped to the officer's market and provides a simplified operational liability estimate. The app is designed for one local API instance and one Kafka broker. Optional manager screens and advanced visualization are deferred.

- [Project specification](MASTER_PROMPT.md)
- [Current project context](PROJECT_CONTEXT.md)
- [Requirements and verification evidence](docs/REQUIREMENTS_TRACKER.md)
- [Architecture](docs/ARCHITECTURE.md)
- [API](docs/API.md)
- [Verification](docs/TESTING.md)
- [AI working journal](AI_WORKING_JOURNAL.md)
