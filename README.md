# ClaimFlow

ClaimFlow is a local technical assessment prototype for managing motor and property insurance claims across multiple markets. The API currently supports SQLite-backed Identity, JWT login and a protected profile endpoint. Native OpenAPI and Scalar are available in Development.

## Prerequisites

- Windows with PowerShell and the .NET 10 SDK. The verified SDK is 10.0.404.
- Node.js and npm. The verified versions are Node.js 26.13.1 and npm 11.20.0 with Angular 22.3.0.
- Docker Desktop with Compose for the planned Kafka broker. The API and Angular run directly on Windows.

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
dotnet run --project backend/ClaimFlow.Api --launch-profile https
```

The Development HTTPS profile serves `POST /api/v1/auth/login`, `GET /api/v1/auth/me`, [OpenAPI JSON](https://localhost:7178/openapi/v1.json) and [Scalar](https://localhost:7178/scalar/v1). The synthetic accounts are `claimant@example.test` (MY), `officer@example.test` (MY) and `officer-sg@example.test` (SG), with the password supplied on first seed. Re-enabling seeding preserves existing passwords. Login takes an email and password and returns an access token. Pass that token to the profile endpoint as a Bearer token.

The HTTPS profile requires a trusted local .NET development certificate. Browser trust remains unverified. Check certificate availability with `dotnet dev-certs https --check --trust`.

In a separate PowerShell window, run the Angular scaffold:

```powershell
cd frontend
npm.cmd ci
npm.cmd start
```

Open [the Angular app](http://localhost:4200/). To build it for production, run `npm.cmd run build` from `frontend/`.

## Run tests

From the repository root, run `dotnet test ClaimFlow.slnx`. Authentication integration tests apply the migration to a fresh temporary SQLite database and exercise login and protected profile access.

## Current scope

Claims workflows, reporting, Kafka Compose and Angular API integration are planned. The authentication foundation runs without a broker. Use synthetic data for demonstrations and keep local secrets outside Git.

- [Project specification](MASTER_PROMPT.md)
- [Current project context](PROJECT_CONTEXT.md)
- [Requirements and verification evidence](docs/REQUIREMENTS_TRACKER.md)
- [AI working journal](AI_WORKING_JOURNAL.md)
