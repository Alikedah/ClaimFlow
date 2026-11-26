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

**Implemented.** One controller-based ASP.NET Core API, a SQLite Identity context and migration, JWT authentication, a separate xUnit integration test project and a separate Angular SPA with an empty route table.

**Proposed.** Keep one feature-oriented backend process. Controllers handle HTTP, application services enforce business rules, and EF Core manages SQLite migrations and persistence. Use versioned REST under `/api/v1` for synchronous operations, explicit DTOs and ProblemDetails. Plan for user, claim, history, information request and outbox records, with UTC timestamps, integer minor units and optimistic concurrency for assignment.

SQLite is the source of truth. Write claim changes, history and outbox events in one transaction. A background worker publishes minimal lifecycle events keyed by claim ID and marks them published after broker acknowledgement. Retry with bounded delays and expect at-least-once delivery with possible duplicates. The suggested topic is `claimflow.claim-events.v1`.

The developer specified single-node Kafka in KRaft mode through Docker Compose, with a pinned image version, persistent storage, a health check and localhost-only host port binding. ASP.NET Core and Angular run directly on Windows.

## 5. Current project structure

- `ClaimFlow.slnx` and `dotnet-tools.json` at the root.
- `backend/ClaimFlow.Api/` contains startup, the sample controller, `Auth/` and the SQLite context and migrations under `Data/`.
- `backend/ClaimFlow.Tests/` references the API and contains `AuthenticationTests.cs`.
- `frontend/` contains the existing Angular app, npm lockfile, scaffold README and frontend agent instructions.
- `docs/REQUIREMENTS_TRACKER.md` links requirements to evidence. The root `README.md` documents local startup, the migration and synthetic account setup. Root project guidance and status live in `MASTER_PROMPT.md`, `AGENTS.md`, `AI_WORKING_JOURNAL.md` and this file.

## 6. Completed functionality

The API supports `POST /api/v1/auth/login` and protected `GET /api/v1/auth/me`, with opt-in Development synthetic accounts and a liveness endpoint at `/health`. SQLite Identity persistence and JWT authentication are covered by integration tests. Native OpenAPI and Scalar remain Development-only.

## 7. Partially implemented functionality

Angular routing is configured with zero feature routes. The API issues role and market claims and requires authentication by default. Claim-specific ownership, market and assignment checks are pending. Kafka has a package reference.

## 8. Unimplemented functionality

Claim schema and endpoints, workflows, history, information requests, reporting, Kafka Compose and outbox worker, Angular claimant and staff journeys, claim-specific integration tests and final documentation.

## 9. Security requirements and implemented controls

**Implemented.** Identity hashes passwords and locks out repeated failures. JWT validation checks the HS256 signature, issuer, audience and expiration. Authentication is required by default. The API uses explicit auth DTOs, opt-in Development seeding, configured signing keys, IP-based login rate limiting, restricted CORS and safe error handling. Documentation endpoints are gated to Development. HTTPS redirection is configured.

**Required next.** Enforce roles, claimant ownership, officer market and assignment checks on claims. Keep sensitive data out of logs and events. Prefer in-memory Angular access tokens, which require signing in again after refresh. Audit dependencies before handoff.

## 10. Verified build, test and runtime results

- Initial NuGet restore and Phase 0 build passed. Phase 1 replaced the empty scaffold test with eight passing SQLite-backed integration cases. A clean migration and synthetic login succeeded. The protected profile accepted a valid token and rejected missing, malformed, expired, wrong-signature, wrong-issuer and wrong-audience tokens. Login rejected an incorrect password.
- A Development HTTP loopback smoke test returned responses for the sample controller, native OpenAPI JSON and Scalar HTML. The Angular production build passed.
- The developer verified `docker info`, `docker run --rm hello-world`, image download and container execution. An independent check confirmed the running `desktop-linux` engine.

## 11. Known issues and limitations

The agent session found no valid development HTTPS certificate. In-process tests cover HTTP application behavior and do not validate TLS or browser trust. Claim authorization, Kafka delivery and dependency audits are pending. VSTest reported a temporary artifacts fallback.

## 12. Current development phase

Phase 1 authentication foundation is implemented and verified. The next implementation phase covers claims and relational business tests.

## 13. Pending human decisions

Approve the proposed Phase 1 commit. The developer allocated approximately 150 minutes for implementation before this checkpoint, within the five-hour total cap. Reporting and Kafka remain in scope. Manager screens, advanced charts, animations and extra frontend automation can be deferred. The developer will verify local HTTPS trust separately.

## 14. Next highest-priority tasks

1. Implement the claims API and add relational tests for ownership, market boundaries, workflow, amounts, history and concurrent assignment.
2. Add reporting, then verify outbox atomicity, Kafka delivery and broker outage behavior.
3. Add minimal Angular journeys and finish reproducible setup documentation within the remaining time.

## 15. Latest Git checkpoint

The latest commit on `main` is `fbeb579`, `chore: initialize ClaimFlow development environment`. Phase 1 changes are uncommitted.
