# Verification

## Final navigation regression

| Check | Actual result |
| --- | --- |
| `dotnet build ClaimFlow.slnx`, `dotnet test ClaimFlow.slnx` | Build passed with zero warnings or errors. 20 tests passed. |
| `npm.cmd run build`, `npm.cmd test -- --watch=false` | Production build passed. Six tests passed. |
| Trusted HTTPS Edge walkthrough | Claimant submission stayed in Angular. Back restored the form and Forward restored detail. The list contained one claim. Officer pickup occurred once and Back/Forward restored its queue/detail. Back after logout and reloading a protected URL required sign-in. A different claimant received API 404 for the original detail. |

The original local API was listening on port 7178. The browser test used a fresh temporary database and routed only its own API requests to port 7191. The running demo and existing database files were left intact. No claim persistence or Kafka code changed during navigation work.

## Business and usability enhancement

| Check | Actual result |
| --- | --- |
| Starting baseline at `b1fdcb8` | Restore and builds passed with 17 backend and three frontend tests passing. The developer manually confirmed the original workflow and reported usability and reporting gaps. |
| Enhanced .NET restore and build | Passed, with zero build warnings and errors. |
| Enhanced .NET tests | 20 passed. The new cases exercised a claimant with 26 claims across pages, ownership and role isolation, officer reporting, named zero-load officers, completion counts, reassessment estimate retention and removal of the weather route from OpenAPI. |
| Enhanced Angular build and tests | Production build passed. Six tests passed, covering dashboard and claim retrieval with bearer auth, disabled sign-out during a pending request, clearing claim state on sign-out, and exact MYR/SGD amount conversion and formatting. |
| Fresh SQLite setup | Both existing migrations applied to a new temporary database for the browser run. Existing databases were preserved. |
| Trusted HTTPS browser smoke | Passed in isolated headless Edge. Covered claimant and officer dashboards, Motor and Property submission, claim tables, separate claimant and market visibility, information request and response, reassessment, approval, settlement, rejection, amount formatting and named team totals. At 390 px there was no page-level horizontal overflow and Tab moved focus. |
| Kafka regression scope | Claim mutations and the publisher/delivery path were unchanged. Backend regression tests exercised history, outbox persistence and rollback. The live broker outage check below is from the prior milestone. |

The first browser attempt reported a network error at rejection. The rerun with route/status diagnostics completed the full workflow using the existing trusted certificate. A client test initially tried to click while navigation was still disabled. Waiting for the application to leave its busy state resolved the test failure. This was focused browser verification. Full accessibility conformance, all viewport widths and all keyboard paths remain unverified.

## Original milestone

| Check | Actual result |
| --- | --- |
| .NET solution build | Passed. |
| `dotnet test ClaimFlow.slnx --no-restore` | 17 passed, zero failed or skipped. |
| EF Core migration | Applied from scratch to a temporary SQLite file through the CLI and test fixtures. EF reported no model changes pending. |
| Kestrel smoke | Liveness, synthetic login, claim submission and claim retrieval passed on HTTP loopback with generated test-only credentials. |
| Kafka Compose | Pinned image downloaded and broker became healthy. A keyed online event was observed. A second claim was created and retrieved with the broker stopped. On restart, the first event remained readable and the second was published. |
| `npm ci`, `npm run build` | Clean lockfile install and production build passed. |
| `npm test -- --watch=false` | Three Angular tests passed, including bearer token use and claimant list rendering with a mocked HTTP backend. |
| Dependency audits | NuGet transitive package scan and npm audit reported zero known vulnerabilities from the configured sources. |

SQLite-backed tests cover valid and invalid tokens, incorrect password, restricted CORS, valid and invalid submission, ownership, market and assignment checks, pagination, information request and response, decisions and settlement, terminal states, concurrent assignment, scoped reporting, and atomic rollback after an injected outbox write failure.

The sandbox initially blocked remote advisory queries. The authorized reruns passed. VSTest fell back to a private temporary artifacts directory. npm reported advisory warnings about install scripts, and the clean install, build and tests still passed.

At the original milestone, live browser HTTPS trust, full claimant and officer browser journeys, formal accessibility checks and login throttling thresholds were outside the executed checks. The local HTTP smoke bound only to loopback and used synthetic data. Production TLS settings and certificate validation were preserved.
