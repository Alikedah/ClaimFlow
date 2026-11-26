# ClaimFlow

ClaimFlow is a local technical assessment prototype for managing motor and property insurance claims across multiple markets. The current checkpoint contains the ASP.NET Core, xUnit and Angular scaffolds. The API serves a sample weather endpoint with native OpenAPI and Scalar in Development.

## Prerequisites

- Windows with PowerShell and the .NET 10 SDK. The verified SDK is 10.0.404.
- Node.js and npm. The verified versions are Node.js 26.13.1 and npm 11.20.0 with Angular 22.3.0.
- Docker Desktop with Compose for the planned Kafka broker. The API and Angular run directly on Windows.

## Run the scaffold locally

From the repository root, restore and build the solution, then start the API:

```powershell
dotnet restore ClaimFlow.slnx
dotnet build ClaimFlow.slnx --no-restore
dotnet run --project backend/ClaimFlow.Api --launch-profile http --no-build
```

The Development HTTP profile serves the [sample endpoint](http://localhost:5103/WeatherForecast), [OpenAPI JSON](http://localhost:5103/openapi/v1.json) and [Scalar](http://localhost:5103/scalar/v1).

In a separate PowerShell window, run the Angular scaffold:

```powershell
cd frontend
npm.cmd ci
npm.cmd start
```

Open [the Angular app](http://localhost:4200/). To build it for production, run `npm.cmd run build` from `frontend/`.

## Run tests

From the repository root, run `dotnet test ClaimFlow.slnx`. The baseline contains one empty scaffold test. Business and security coverage is pending.

## Current scope

SQLite initialization, synthetic sign-in accounts, claims workflows, reporting, Kafka Compose and Angular API integration are planned. The scaffold needs neither a database nor a broker. HTTPS browser trust remains unverified. Use synthetic data for all future demonstrations and keep local secrets outside Git.

- [Project specification](MASTER_PROMPT.md)
- [Current project context](PROJECT_CONTEXT.md)
- [Requirements and verification evidence](docs/REQUIREMENTS_TRACKER.md)
- [AI working journal](AI_WORKING_JOURNAL.md)
