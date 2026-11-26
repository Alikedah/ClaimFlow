# ClaimFlow Project Context

Snapshot dated 26 November 2026. This is a portable summary for independent consultation. Replace outdated status at meaningful checkpoints. Preserve chronological decisions and verification in `AI_WORKING_JOURNAL.md`. The project specification and operating instructions live in `MASTER_PROMPT.md` and `AGENTS.md`.

## 1. Project overview and business requirements

ClaimFlow is a local motor and property claims prototype. Claimants submit claims, read their own claim and history, and respond to information requests. Claims officers read claims in their market, pick up unassigned claims, and assess, request information, approve, reject or record simulated settlement on assigned claims. The officer dashboard summarizes claim statuses, open workload and liability by currency. Kafka carries asynchronous lifecycle notifications.

## 2. Assessment constraints

The developer approved approximately 150 minutes of implementation within a five-hour total cap including preparation. Priorities are business correctness, security, relational tests and reproducible local operation. Use synthetic data and no proprietary materials. Public deployment, push and visibility changes require explicit approval. Verified local commits are authorized.

## 3. Technology stack and verified package versions

- .NET SDK 10.0.404, ASP.NET Core 10.0.15 and EF CLI 10.0.15. EF Core SQLite, Identity EF, JWT bearer, OpenAPI and MVC Testing are pinned to 10.0.15.
- Scalar.AspNetCore 3.2.1, Confluent.Kafka 2.16.0, xUnit 2.9.3, xUnit runner 3.1.4, test SDK 17.14.1 and coverlet 6.0.4.
- Angular 22.3.0, TypeScript 6.0.3, Node 26.13.1, npm 11.20.0 and Vitest 5.1.2.
- Docker Engine 29.9.3, Compose v5.7.1 and pinned `apache/kafka:4.1.1`.

## 4. Current architecture and architectural decisions

Approved and implemented as one ASP.NET Core modular monolith and one Angular standalone app on Windows. ASP.NET Core Identity and JWT supply server-side identity, roles and market. Claim service methods apply explicit transitions and scope checks. SQLite is authoritative. Each change saves claim state, history and an outbox event in one transaction. An asynchronous worker publishes to Kafka using the claim ID key and marks an event published after acknowledgement. KRaft runs in Compose with persistent storage, health checks and a loopback-only host port.

## 5. Current project structure

- `backend/ClaimFlow.Api/` contains authentication, claims, reporting, messaging and data migrations.
- `backend/ClaimFlow.Tests/` contains SQLite-backed authentication and claims integration tests.
- `frontend/` contains the standalone Angular app and client tests.
- `compose.yaml` runs Kafka. `README.md` documents setup and a demo journey. `docs/` contains the architecture, API, testing and requirements tracker.

## 6. Completed functionality

SQLite migrations, opt-in demo users, JWT, claim intake and lifecycle, reporting, transactional outbox and broker recovery. The shared Angular app provides separate claimant and officer dashboards, an authorized team roster, paged claim tables, a detail workspace, action-specific forms, history timeline and major-unit currency display.

## 7. Partially implemented functionality

Angular supports core claimant and officer journeys through real API calls. See the latest browser and automated verification evidence in `docs/TESTING.md`. Formal accessibility conformance remains unverified.

## 8. Unimplemented functionality

A separate manager role or cross-market privileges are outside approved scope. The assessment context describes six APAC markets, but the developer approved MY/MYR and SG/SGD as the prototype demonstration. Advanced charts, broad search, a Kafka consumer and multi-instance outbox coordination are outside the current implementation.

## 9. Security requirements and implemented controls

Identity hashes passwords and applies lockout. JWT validates HS256 signature, issuer, audience and expiry. API endpoints enforce authentication by default, resource ownership, market scope and assignment checks. Explicit DTOs and server validation limit writable fields. CORS permits the configured origin, login is rate limited, secrets come from configuration, and synthetic accounts require opt-in Development settings. Angular keeps tokens in memory. Events omit descriptions and user identifiers.

## 10. Verified build, test and runtime results

See `docs/TESTING.md` for the exact final results. Backend tests exercise fresh SQLite migrations, authentication, CORS, claim scopes, filtering, transitions, history, concurrency, liability and atomic outbox failure. Live Kestrel tests confirmed health and broker-outage continuity. Kafka delivered keyed events, retained the earlier event across restart and subsequently delivered the queued claim. Angular production build and client tests passed. NuGet and npm audits reported no known vulnerable packages.

## 11. Known issues and limitations

Trusted HTTPS was exercised in an isolated Windows Edge browser. The demo supports MY/MYR and SG/SGD, with integer minor units and full settlement of the approved amount. Reporting is simplified and market-scoped. The local publisher is single-instance and at-least-once. A failing oldest event can delay later messages, and duplicates can occur after an acknowledged publish if the database update fails.

## 12. Current development phase

The final submission checkpoint includes Angular Router URLs for the existing workspace views. Back and Forward restore views and list filters without replaying writes. See `docs/TESTING.md` for verification.

## 13. Pending human decisions

Review the final staged checkpoint and verify the intended submission remote before pushing.

## 14. Next highest-priority tasks

Repeat the human acceptance walkthrough for the enhanced dashboards and forms, then finalize the submission.

## 15. Latest Git checkpoint

`fbeb579` initialized the repository, `c251121` implemented identity and authentication, and `b1fdcb8` delivered the original claims milestone. The enhancement and human-review documents are in the working tree.
