# ClaimFlow Developer Guide

## 1. Business problem and objectives

An insurer needs to track what was reported, who owns the work, what decision was made and how much remains outstanding. ClaimFlow demonstrates that workflow for motor and property claims in Malaysia and Singapore, with synthetic users and simulated settlements. A claimant follows their own case. An officer handles work in their market. Kafka lets other systems learn about changes asynchronously.

## 2. Overall architecture

A modular monolith is one backend process with code grouped by responsibility. Angular and ASP.NET Core run on Windows. Docker Compose runs the Kafka broker. SQLite is the authoritative record of claims.

```mermaid
flowchart LR
    Browser["Angular browser app"] -->|HTTPS JSON| API["ASP.NET Core controllers"]
    API --> Identity["Identity and JWT"]
    API --> Claims["ClaimService"]
    Identity --> DB[("SQLite")]
    Claims -->|Claim, history, outbox| DB
    Worker["OutboxPublisher"] -->|Read pending and record acknowledgement| DB
    Worker -->|Publish event| Kafka["Kafka in Docker"]
```

## 3. Technology choices

ASP.NET Core 10 routes HTTP requests and provides authentication middleware. EF Core maps C# objects to SQLite and manages schema changes. Identity hashes passwords and manages accounts and roles. JWT gives each request a signed identity. Angular supplies forms and renders API responses. Kafka stores lifecycle events. Native OpenAPI describes the API, Scalar displays it, xUnit tests the backend and Vitest tests the Angular component.

## 4. Project layout

`ClaimFlow.slnx` groups the API and test projects. In `backend/ClaimFlow.Api/`, `Auth/` covers users, login and JWT, `Claims/` holds the claim model, service and controllers, `Data/` contains EF configuration and migrations, and `Messaging/` contains the publisher. `backend/ClaimFlow.Tests/` exercises the API. `frontend/src/app/` contains the Angular page and typed API client. Root `compose.yaml` defines Kafka, and `docs/` holds setup evidence and design notes.

## 5. Startup and dependency injection

Dependency injection means the framework supplies what an object needs. For example, `ClaimsController` receives a `ClaimService`, which receives a `ClaimFlowDbContext`. In [Program.cs](../backend/ClaimFlow.Api/Program.cs), service registrations come before `builder.Build()`. The claim service and database context are scoped, ordinarily one instance per request. The publisher runs in the background and opens a fresh database scope for each iteration. It is registered only when Kafka bootstrap servers are configured. Middleware handles errors, HTTPS redirection, cross-origin requests, login rate limiting, authentication and authorization before dispatching to controllers. Startup seeds users only when Development and `Demo:Enabled` are both set. Database migration is a separate command.

## 6. Database and migrations

[ClaimFlowDbContext.OnModelCreating](../backend/ClaimFlow.Api/Data/ClaimFlowDbContext.cs) starts with Identity's users and roles, then adds claim relationships, indexes and money constraints. [ApplicationUser](../backend/ClaimFlow.Api/Auth/ApplicationUser.cs) adds display name and market. [ClaimRecord](../backend/ClaimFlow.Api/Claims/ClaimRecord.cs) has a required claimant and an optional assigned officer. Each claim can have many information requests, history entries and outbox messages. History stores the actor ID and status changes. The outbox stores publishing state separately. Amounts are integers in minor units. A migration is an ordered schema change. `InitialIdentity` creates account tables and `ClaimsAndOutbox` adds claims and related tables. The model snapshot is EF's design-time baseline for the next migration.

## 7. Authentication and JWT

Authentication answers “Who is calling?” [AuthController.Login](../backend/ClaimFlow.Api/Auth/AuthController.cs) finds a user by email and delegates password checking and lockout to Identity. On success it issues a 30-minute JWT with subject, market and role claims. A JWT is a signed set of statements. Anyone holding it can read its contents, so it belongs in an HTTPS request header and should be treated like a password. [JwtSettings.ValidationParameters](../backend/ClaimFlow.Api/Auth/JwtSettings.cs) validates the HS256 signature, issuer, audience and expiry. `AuthController.Me` reads the subject and loads the current profile from the database. [DemoAccounts.SeedAsync](../backend/ClaimFlow.Api/Auth/DemoAccounts.cs) creates the synthetic users and roles.

## 8. Authorization and scope

Authorization answers “What can this caller do?” [ClaimsController](../backend/ClaimFlow.Api/Claims/ClaimsController.cs) uses role attributes and derives its actor from the authenticated token. [ClaimService.Visible](../backend/ClaimFlow.Api/Claims/ClaimService.cs) scopes claimants by claimant ID and officers by market. It applies to reads and actions. `ChangeAsync` also checks the assignee for officer actions other than pickup. An out-of-scope claim returns 404, a prohibited role or assignment returns 403, and an invalid transition returns 409. Angular controls are navigation aids. The API enforces the rules independently.

## 9. Claim submission and lifecycle

`ClaimService.SubmitAsync` validates the claim type, date and supported market, derives MYR or SGD, and creates a Submitted claim. `ChangeAsync` accepts explicit actions. `RecordAction` writes history and a Kafka outbox record as part of that same change.

```mermaid
stateDiagram-v2
    [*] --> Submitted
    Submitted --> UnderReview: Officer picks up
    UnderReview --> Assessment: Officer assesses
    UnderReview --> AwaitingInformation: Officer asks
    Assessment --> AwaitingInformation: Officer asks
    AwaitingInformation --> UnderReview: Claimant responds
    Assessment --> Approved: Officer approves
    Assessment --> Rejected: Officer rejects with reason
    Approved --> Settled: Full approved amount recorded
    Rejected --> [*]
    Settled --> [*]
```

## 10. Concurrent assignment

Two officers may read the same unassigned row. Optimistic concurrency lets both read but checks whether the row changed before saving. EF treats `ClaimRecord.Version` as a concurrency token and includes the old value in the update condition. The winning update replaces that value. If the second update matches no row, EF throws `DbUpdateConcurrencyException` and `ChangeAsync` reports 409. If the second officer reads later, the state check already rejects pickup. A failed save rolls back its history and outbox writes.

## 11. Workload and liability

[DashboardController.Summary](../backend/ClaimFlow.Api/Claims/DashboardController.cs) passes the officer's market to `ClaimService.DashboardAsync`. SQL groups claims by status and open assignments by officer. For open claims, liability uses the approved amount if available or the estimate otherwise, less settlement. Unknown estimates are counted separately and amounts grouped by currency. Rejected and Settled are closed. This is a simplified estimate for operational review.

## 12. REST design

[ClaimContracts.cs](../backend/ClaimFlow.Api/Claims/ClaimContracts.cs) defines request and response DTOs, the public shapes exchanged over HTTP. The server validates these before applying workflow rules. `POST /api/v1/claims` returns 201 with a resource location. `GET /api/v1/claims` is scoped and supports paging and status filtering. Mutations use action URLs such as `POST /api/v1/claims/{id}/assign`. See the [API reference](API.md) for payloads and status codes.

## 13. Kafka and transactional outbox

The outbox is a SQLite table of messages waiting to be published. One EF save commits the claim, its history and its pending event together. [OutboxPublisher.PublishNextAsync](../backend/ClaimFlow.Api/Messaging/OutboxPublisher.cs) sends a message to `claimflow.claim-events.v1` with the claim ID as key and records publication after acknowledgement. `ScheduleRetry` backs off on failure. REST can complete while Kafka is down. If the broker acknowledges a message and the API crashes before saving that acknowledgement, the message may be sent again. A future consumer can use the event ID to deduplicate.

## 14. Angular integration

[app.routes.ts](../frontend/src/app/app.routes.ts) gives the workspace meaningful browser URLs and stores list filters and pages in query parameters. Route changes load data through GET requests. Claim submissions and officer actions run only from their respective form handlers.

[app.ts](../frontend/src/app/app.ts) holds the session, forms, claim list, detail and dashboard state. [claims-api.ts](../frontend/src/app/claims-api.ts) uses Angular's HTTP client and sends the bearer header to the HTTPS API. [app.html](../frontend/src/app/app.html) renders buttons based on role, assignment and status. Refresh clears the session because the token lives in memory. The API's Development CORS policy allows the Angular origin at `http://localhost:4200`.

## 15. Automated testing

[AuthenticationTests.cs](../backend/ClaimFlow.Tests/AuthenticationTests.cs) uses an ASP.NET test host and temporary SQLite file with the actual migrations. It covers token validation and CORS. [ClaimWorkflowTests.cs](../backend/ClaimFlow.Tests/ClaimWorkflowTests.cs) covers scopes, concurrent assignment, lifecycle, liability and rollback when an outbox insert fails. [app.spec.ts](../frontend/src/app/app.spec.ts) uses a mocked HTTP backend. The live Kafka outage check was a separate smoke test. See [verification results](TESTING.md).

## 16. Git history

| Commit | Learning checkpoint |
| --- | --- |
| `fbeb579` | Scaffold, project configuration and initial documentation |
| `c251121` | Identity migration, JWT and authentication integration tests |
| `b1fdcb8` | Claims, reporting, outbox, Kafka, Angular and verification |

## 17. Limitations and trade-offs

The demo supports MY/MYR and SG/SGD, a single local API instance and one broker. Settlement is a single simulated full payment. Kafka delivery is at-least-once and has no consumer in this repository. A repeatedly failing oldest event can hold up later events. Live browser HTTPS, a full browser walkthrough and formal accessibility checks remain unverified. Optional manager views and advanced visualization were deferred.

## Recommended reading order

1. [Program.cs](../backend/ClaimFlow.Api/Program.cs) — see how the parts connect.
2. [ApplicationUser.cs](../backend/ClaimFlow.Api/Auth/ApplicationUser.cs) — identify who uses the system.
3. [ClaimRecord.cs](../backend/ClaimFlow.Api/Claims/ClaimRecord.cs) — learn the domain data.
4. [ClaimFlowDbContext.cs](../backend/ClaimFlow.Api/Data/ClaimFlowDbContext.cs) — map it to SQLite.
5. [AuthController.cs](../backend/ClaimFlow.Api/Auth/AuthController.cs) — follow a login.
6. [JwtSettings.cs](../backend/ClaimFlow.Api/Auth/JwtSettings.cs) — see how the next request is authenticated.
7. [ClaimContracts.cs](../backend/ClaimFlow.Api/Claims/ClaimContracts.cs) — inspect the HTTP payloads.
8. [ClaimsController.cs](../backend/ClaimFlow.Api/Claims/ClaimsController.cs) — follow a claim request.
9. [ClaimService.cs](../backend/ClaimFlow.Api/Claims/ClaimService.cs) — trace permission, transition, audit and reporting rules.
10. [DashboardController.cs](../backend/ClaimFlow.Api/Claims/DashboardController.cs) — follow a reporting request.
11. [OutboxPublisher.cs](../backend/ClaimFlow.Api/Messaging/OutboxPublisher.cs) — follow an event after the HTTP request ends.
12. [claims-api.ts](../frontend/src/app/claims-api.ts) — trace the browser-to-API boundary.
13. [app.ts](../frontend/src/app/app.ts) — see how the UI reacts to API results.
14. [AuthenticationTests.cs](../backend/ClaimFlow.Tests/AuthenticationTests.cs) — learn how the test host exercises authentication.
15. [ClaimWorkflowTests.cs](../backend/ClaimFlow.Tests/ClaimWorkflowTests.cs) — read the assertions that defend business decisions.
