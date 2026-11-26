# Verification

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

Live browser HTTPS trust, full claimant and officer browser journeys, formal accessibility checks and login throttling thresholds were outside the executed checks. The local HTTP smoke bound only to loopback and used synthetic data. Production TLS settings and certificate validation were preserved.
