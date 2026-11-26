# ClaimFlow Project Context

Snapshot dated 26 November 2026. Use this document to consult another assistant about ClaimFlow. Replace outdated information after every meaningful implementation checkpoint. Keep chronological activities, decisions and verification evidence in `AI_WORKING_JOURNAL.md`. The full specification and repository operating rules live in `MASTER_PROMPT.md` and `AGENTS.md`.

## 1. Project overview and business requirements

ClaimFlow is a locally runnable technical assessment prototype for motor and property insurance claims across multiple markets. Claimants submit claims, view their own records and history, respond to information requests and see decisions. Claims officers see claims within their market, pick up unassigned claims, assess them, request information, approve or reject them, and record simulated settlements. A read-only manager view is optional.

The planned workflow is Submitted → UnderReview → Assessment → Approved → Settled, with Assessment → Rejected as an alternate outcome. UnderReview or Assessment can move to AwaitingInformation, and a claimant response returns the claim to UnderReview. Rejected and Settled are terminal. Require a rejection reason and an approved amount before settlement. Validate amounts and transitions server-side, record meaningful actions in history and prevent simultaneous pickup by two officers.

Reporting covers status counts, unassigned work, officer workload and outstanding liability. For open claims, use the approved amount when present or the estimate otherwise, subtract settlements, and track unknown estimates separately. Group totals by currency.

## 2. Assessment constraints

Target two to three hours total, with a five-hour maximum including setup. Confirm remaining time before implementation and prioritize a secure, tested backend over frontend breadth. Preserve the existing projects and .NET 10. Run locally on Windows with PowerShell. Use synthetic data only and exclude confidential materials, proprietary branding, real records and credentials. Public deployment is prohibited. Commits and pushes require explicit approval. The deliverable is an assessment prototype.

## 3. Technology stack and verified package versions

| Area | Verified baseline |
|---|---|
| .NET | SDK 10.0.404, ASP.NET Core runtime 10.0.15, EF CLI 10.0.15. API and tests target `net10.0`. |
| API packages | Microsoft.AspNetCore.OpenApi, Microsoft.AspNetCore.Authentication.JwtBearer, Microsoft.AspNetCore.Identity.EntityFrameworkCore, Microsoft.EntityFrameworkCore.Design and Microsoft.EntityFrameworkCore.Sqlite all resolve to 10.0.15. Scalar.AspNetCore 3.2.1 and Confluent.Kafka 2.16.0. |
| Test packages | Microsoft.AspNetCore.Mvc.Testing 10.0.15, Microsoft.NET.Test.Sdk 17.14.1, xunit 2.9.3, xunit.runner.visualstudio 3.1.4 and coverlet.collector 6.0.4. |
| Frontend | Angular Core and CLI 22.3.0, TypeScript 6.0.3, Node 26.13.1 and npm 11.20.0. Standalone components, routing and SCSS. |
| Infrastructure | Docker Engine 29.9.3 in Linux mode and Docker Compose v5.7.1. Git and GitHub CLI are available. |

Microsoft API and MVC Testing references that currently use `10.*` should be pinned to the verified resolution during foundation work. Retain native OpenAPI and Scalar.

## 4. Current architecture and architectural decisions

**Implemented.** One controller-based ASP.NET Core scaffold, a separate xUnit project and a separate Angular SPA with an empty route table.

**Proposed.** Keep one feature-oriented backend process. Controllers handle HTTP, application services enforce business rules, and EF Core manages SQLite migrations and persistence. Use versioned REST under `/api/v1` for synchronous operations, explicit DTOs and ProblemDetails. Plan for user, claim, history, information request and outbox records, with UTC timestamps, integer minor units and optimistic concurrency for assignment.

SQLite is the source of truth. Write claim changes, history and outbox events in one transaction. A background worker publishes minimal lifecycle events keyed by claim ID and marks them published after broker acknowledgement. Retry with bounded delays and expect at-least-once delivery with possible duplicates. The suggested topic is `claimflow.claim-events.v1`.

The developer specified single-node Kafka in KRaft mode through Docker Compose, with a pinned image version, persistent storage, a health check and localhost-only host port binding. ASP.NET Core and Angular run directly on Windows.

## 5. Current project structure

- `ClaimFlow.slnx` and `dotnet-tools.json` at the root.
- `backend/ClaimFlow.Api/` contains startup, development settings and the sample controller.
- `backend/ClaimFlow.Tests/` references the API and contains `UnitTest1.cs`.
- `frontend/` contains the existing Angular app, npm lockfile, scaffold README and frontend agent instructions.
- `docs/REQUIREMENTS_TRACKER.md` links specification requirements to implementation and verification evidence. The root `README.md` documents scaffold setup. Root project guidance and status live in `MASTER_PROMPT.md`, `AGENTS.md`, `AI_WORKING_JOURNAL.md` and this file.

## 6. Completed functionality

The scaffold serves `/WeatherForecast`, with `/openapi/v1.json` and `/scalar/v1` mapped in Development. The existing Angular shell builds and the xUnit project executes. This is the verified scaffold baseline.

## 7. Partially implemented functionality

Angular routing is configured with zero feature routes. Authorization middleware is present, and Identity, JWT, SQLite and Kafka dependencies resolve. Service registration and feature integration for those dependencies are pending.

## 8. Unimplemented functionality

Identity accounts and JWT login, SQLite schema and migrations, claim endpoints and workflow, history, information requests, reporting, `/health`, Kafka Compose configuration and outbox worker, Angular claimant and staff journeys, relational integration tests and final setup documentation.

## 9. Security requirements and implemented controls

**Implemented.** API documentation endpoints are gated to Development. HTTPS redirection middleware is configured.

**Required.** Hash passwords with Identity. Validate JWT signature, issuer, audience and expiry. Enforce roles, claimant ownership, officer market and applicable assignment checks on the server. Use explicit DTOs, server validation, restricted CORS, safe errors and environment-supplied secrets. Seed synthetic accounts only in Development and rate-limit login if practical. Keep sensitive data out of logs and events. Prefer in-memory Angular access tokens, which require signing in again after refresh. Audit dependencies before handoff.

## 10. Verified build, test and runtime results

- Initial NuGet restore passed. The Phase 0 build from restored assets passed with zero warnings and errors. The single empty xUnit scaffold test passed, with zero failures or skips.
- A Development HTTP loopback smoke test returned responses for the sample controller, native OpenAPI JSON and Scalar HTML. The Angular production build passed.
- The developer verified `docker info`, `docker run --rm hello-world`, image download and container execution. An independent check confirmed the running `desktop-linux` engine.

## 11. Known issues and limitations

The agent session found no valid development HTTPS certificate. Local browser trust, Kafka health and delivery, database persistence and security behavior remain unverified. The test runner reported a temporary artifacts directory fallback. The previous EF Core 11 target mismatch and Swashbuckle OpenAPI conflict were resolved. Dependency vulnerability status is pending audit.

## 12. Current development phase

Phase 0 is complete. The developer approved the architecture and adjusted implementation plan. Phase 1 awaits approval of the initial Git checkpoint.

## 13. Pending human decisions

Approve the staged initial commit. Approximately 150 minutes remain within the five-hour total cap. Reporting and Kafka remain in scope alongside secure claims, relational tests and a minimal Angular journey. Manager screens, advanced charts, animations and extra frontend automation can be deferred. The developer will verify local HTTPS trust separately. Preserve TLS validation and production security configuration.

## 14. Next highest-priority tasks

1. After approval, pin verified references, add SQLite migrations and configure Identity and JWT. Verify a clean migration, synthetic login and acceptance or rejection of valid, missing and invalid tokens.
2. Implement the claims API and add relational tests for ownership, market boundaries, workflow, amounts, history and concurrent assignment.
3. Add reporting, then verify outbox atomicity, Kafka delivery and broker outage behavior. Add minimal Angular journeys and finish reproducible setup documentation within the remaining time.

## 15. Latest Git checkpoint

The local repository is on `main` with no commits. The initial scaffold checkpoint is staged for commit approval, so no commit hash is available.
