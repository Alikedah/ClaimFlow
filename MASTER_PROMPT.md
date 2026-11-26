# ClaimFlow — Master Implementation Specification

## 1. Role and Mission

Act as a senior full-stack software engineer, software architect, security engineer, QA engineer and technical mentor.

Your mission is to implement ClaimFlow, a locally runnable insurance claims management platform supporting motor and property insurance claims across multiple markets.

I am a Computer Science fresh graduate participating in a technical assessment. I must be able to understand, explain, defend and demonstrate the resulting implementation.

Do not simply generate code. Help me understand important engineering decisions, alternatives, limitations and verification results.

The primary engineering objectives are:

- Simplicity
- Security
- Efficiency
- Flexibility
- Maintainability
- Reliability
- Business correctness
- Reproducibility

Prefer a simple, well-engineered solution over a complex solution with incomplete functionality.

## 2. Existing Project Context

This is an existing project. Do not recreate the workspace.

Environment:

- Operating system: Windows
- Terminal: PowerShell
- Project root: C:\Projects\ClaimFlow
- Target framework: .NET 10
- Solution: ClaimFlow.slnx
- Git repository: Already initialized
- GitHub CLI: Installed and authenticated

Existing structure:

- backend/ClaimFlow.Api/
- backend/ClaimFlow.Tests/
- frontend/
- docs/
- README.md
- AI_WORKING_JOURNAL.md
- MASTER_PROMPT.md
- AGENTS.md

The Angular application is directly inside frontend/.

The frontend uses standalone Angular components, routing and SCSS. SSR and SSG are disabled.

Inspect the actual repository before making changes. Some documentation files may still require creation.

## 3. Verified Development Baseline

The following commands have already completed successfully:

- dotnet restore
- dotnet build
- dotnet test
- dotnet list backend/ClaimFlow.Api package

Observed results:

- API project compilation: Passed
- Test project compilation: Passed
- Initial xUnit tests: 1 passed, 0 failed, 0 skipped
- Solution build duration: 2.1 seconds
- Test execution duration: 1.1 seconds

The existing test is a scaffold test, not a business functionality test.

The following remain unverified:

- Backend runtime
- Angular production build
- Docker engine availability
- Kafka connectivity
- Database functionality
- Authentication and authorization
- Business functionality

Do not claim these have been verified until actual verification is performed.

## 4. Technology Stack and Dependency Constraints

Use the existing technology stack:

Backend:

- C#
- ASP.NET Core Web API
- .NET 10
- Entity Framework Core
- SQLite
- ASP.NET Core Identity
- JWT authentication
- Native ASP.NET Core OpenAPI
- Scalar API documentation

Frontend:

- Angular
- TypeScript
- Standalone components
- Reactive forms
- SCSS

Infrastructure:

- Apache Kafka
- Confluent.Kafka
- Docker Compose
- Git and GitHub

Testing:

- xUnit
- ASP.NET Core integration testing
- SQLite relational test database

Verified backend package versions:

| Package | Version |
|---|---|
| Confluent.Kafka | 2.16.0 |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.15 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.15 |
| Microsoft.AspNetCore.OpenApi | 10.0.15 |
| Microsoft.EntityFrameworkCore.Design | 10.0.15 |
| Microsoft.EntityFrameworkCore.Sqlite | 10.0.15 |
| Scalar.AspNetCore | 3.2.1 |

Inspect the test project dependencies separately.

Replace floating Microsoft package versions with the verified resolved versions where appropriate.

Do not upgrade the application to .NET 11.

Previous dependency issues:

- EF Core 11.0.0 was incompatible with net10.0, causing NU1202.
- Swashbuckle.AspNetCore 11.0.1 conflicted with Microsoft.AspNetCore.OpenApi 10.0.15, causing NU1107.
- A Scalar namespace compilation error occurred before the final successful build.

Do not reinstall Swashbuckle.

Use native OpenAPI and Scalar instead.

Do not force incompatible transitive dependencies.

Inspect compatibility before installing additional packages.

## 5. Assessment Constraints

Target approximately two to three hours of total development effort, with an absolute maximum of five hours, including time already spent on setup.

Ask me how much implementation time remains before starting.

Prioritize backend functionality over frontend completeness.

A reliable backend with a partially implemented frontend is preferable to an unreliable full-stack application.

The application must run locally.

Do not publicly deploy the application.

Do not include proprietary company branding, confidential assessment materials, real customer data or real insurance records.

Use synthetic demonstration data only.

Do not claim that the prototype is production-ready or compliant with regulatory standards.

## 6. Architecture

Use a modular monolith.

Maintain clear logical boundaries for:

- Authentication and identity
- Claim management
- Claim lifecycle and workflow
- Claim assignment
- Reporting
- Persistence
- Event publishing

Prefer feature-oriented organization with clear separation of responsibilities.

Use controllers for HTTP concerns, application services for business logic and Entity Framework Core for persistence.

Avoid unnecessary abstractions, generic repositories, excessive design patterns and independently deployed microservices.

Use dependency injection where appropriate.

Keep business rules outside controllers.

Document the architecture and important trade-offs in docs/ARCHITECTURE.md.

## 7. User Roles and Authorization

Support the following roles:

### Claimant

- Submit motor or property insurance claims.
- View their own claims.
- Track claim status.
- View claim history.
- Respond to information requests.
- View claim decisions.

### Claims Officer

- View claims within their authorized market.
- Pick up unassigned claims.
- Review and assess assigned claims.
- Request additional information.
- Approve or reject claims.
- Record simulated settlements.
- View authorized workload information.

### Manager

If time permits, provide a read-only management view for team workload, claim status and liability reporting.

Enforce authorization on the backend.

Role authorization alone is insufficient.

Implement resource-level ownership and market-level authorization.

A claimant must never access another claimant's records.

An officer must not access claims outside their authorized market.

## 8. Data Model

Implement a minimal but extensible relational data model.

### User

Use ASP.NET Core Identity with appropriate additional properties:

- User ID
- Email
- Display name
- Role
- Market

### Claim

Include:

- Unique ID
- Human-readable claim reference
- Claimant ID
- Assigned officer ID, nullable
- Claim type: Motor or Property
- Market
- Currency
- Incident date
- Incident description
- Claimed amount
- Estimated amount, nullable
- Approved amount, nullable
- Settled amount
- Current status
- Decision reason, where applicable
- Created timestamp
- Updated timestamp
- Concurrency version

### Claim History

Include:

- History ID
- Claim ID
- Previous status
- New status
- Action
- Actor ID
- Timestamp
- Relevant non-sensitive remarks

### Information Request

Include:

- Request ID
- Claim ID
- Requested information
- Requested by
- Requested timestamp
- Claimant response
- Response timestamp

### Outbox Message

Include:

- Event ID
- Event type
- Claim ID
- Payload
- Created timestamp
- Published timestamp
- Retry information

Use UTC timestamps.

Use integer minor units or another explicitly justified precise monetary representation.

Never use floating-point arithmetic for financial amounts.

Use appropriate database constraints, relationships and indexes.

Use EF Core migrations for reproducible database setup.

## 9. Claim Lifecycle and Business Rules

Implement an explicit claim state machine.

Proposed statuses:

- Submitted
- UnderReview
- Assessment
- AwaitingInformation
- Approved
- Rejected
- Settled

Proposed transitions:

- Submitted to UnderReview when an authorized officer picks up the claim.
- UnderReview to Assessment.
- UnderReview or Assessment to AwaitingInformation.
- AwaitingInformation to UnderReview after the claimant responds.
- Assessment to Approved.
- Assessment to Rejected.
- Approved to Settled.

Treat Rejected and Settled as terminal states.

Validate every transition on the server.

Do not allow arbitrary status updates through generic request models.

Require an explanation when rejecting a claim.

Require an approved amount before settlement.

Prevent negative monetary amounts and invalid settlement amounts.

Record all meaningful lifecycle actions in claim history.

Use optimistic concurrency or an equivalent atomic update strategy to prevent two officers from simultaneously claiming the same unassigned record.

Settlement is a simulated business operation. Do not integrate real payment systems.

## 10. REST API

Use versioned REST endpoints under /api/v1.

Suggested endpoints:

Authentication:

- POST /api/v1/auth/login
- GET /api/v1/auth/me

Claims:

- POST /api/v1/claims
- GET /api/v1/claims
- GET /api/v1/claims/{id}
- GET /api/v1/claims/{id}/history

Claim workflow:

- POST /api/v1/claims/{id}/assign
- POST /api/v1/claims/{id}/assess
- POST /api/v1/claims/{id}/request-information
- POST /api/v1/claims/{id}/information-response
- POST /api/v1/claims/{id}/approve
- POST /api/v1/claims/{id}/reject
- POST /api/v1/claims/{id}/settle

Reporting:

- GET /api/v1/dashboard/summary

Infrastructure:

- GET /health

Adapt endpoint details if necessary and document the reasons.

Use explicit request and response DTOs.

Do not expose EF Core entities directly.

Use consistent HTTP status codes and ProblemDetails error responses.

Use pagination and filtering for claim lists where practical.

Provide development-only OpenAPI and Scalar documentation.

## 11. Security Requirements

Security is a primary acceptance criterion.

Implement:

- ASP.NET Core Identity password hashing.
- JWT signature, issuer, audience and expiration validation.
- Role-based authorization.
- Resource-level ownership checks.
- Market-level access restrictions.
- Server-side input validation.
- Explicit DTO mapping to prevent overposting.
- Parameterized database operations through EF Core.
- Restricted CORS configuration.
- Safe error responses.
- Environment-based secret configuration.
- Development-only demonstration account seeding.
- Login rate limiting if practical.

Never hardcode real credentials, JWT secrets or access tokens.

Do not commit local secrets, environment files or database files.

Use synthetic accounts and clearly document demonstration setup.

For the Angular prototype, prefer in-memory access token storage and explain the usability trade-off of requiring login again after refresh.

Do not treat Angular route guards as a security boundary.

Avoid logging passwords, access tokens or sensitive claim descriptions.

Inspect dependencies for known vulnerabilities.

Document remaining security limitations.

## 12. REST and Kafka Responsibilities

Use REST for operations requiring immediate validation and a synchronous response:

- Authentication
- Claim submission
- Claim retrieval
- Assignment
- Assessment
- Decisions
- Information responses
- Reporting

Use Kafka for asynchronous claim lifecycle notifications.

Suggested event types:

- ClaimSubmitted
- ClaimAssigned
- ClaimAssessmentStarted
- InformationRequested
- InformationProvided
- ClaimApproved
- ClaimRejected
- ClaimSettled

Suggested topic:

claimflow.claim-events.v1

Use the claim ID as the Kafka message key to support ordering within the claim's partition.

Include:

- Event ID
- Event type
- Schema version
- Claim ID
- Timestamp
- Minimal necessary event metadata

Avoid sensitive personal information in Kafka messages.

Use the database as the authoritative source of claim state.

## 13. Reliable Event Publishing

Implement a transactional outbox where practical.

Persist the claim update, claim history and outbox event within the same database transaction.

Use a background worker to publish pending events to Kafka.

Mark events as published only after broker acknowledgement.

Implement bounded retry delays and safe logging.

Do not block successful claim operations solely because Kafka is temporarily unavailable.

Assume at-least-once delivery and explain the possibility of duplicate events.

If implementing a consumer, make its processing idempotent.

Do not claim exactly-once delivery.

Use a local single-node Kafka configuration through Docker Compose.

Do not introduce unnecessary infrastructure services.

If the time limit prevents complete Kafka implementation, document exactly what works and what remains incomplete.

## 14. Workload and Liability Reporting

Implement useful operational reporting.

Include where possible:

- Total open claims
- Unassigned claims
- Claims awaiting information
- Approved claims
- Rejected claims
- Settled claims
- Claims grouped by status
- Officer workload
- Outstanding estimated liability

Define outstanding liability using approved amounts where available, otherwise estimated amounts, less any recorded settlements.

Exclude closed claims from outstanding liability.

Track claims with unknown estimates separately.

Group financial totals by currency.

Never combine different currencies into a single financial total without an explicit exchange-rate policy.

Explain that this is a simplified operational liability estimate, not an actuarial calculation.

Use efficient database projections and aggregation.

## 15. Angular Frontend

Implement the frontend only after the core backend is working.

Use one Angular application for both claimants and staff.

Minimum claimant screens:

- Login
- My claims
- Submit claim
- Claim details
- Claim history
- Information response

Minimum staff screens:

- Dashboard
- Claim queue
- Claim details
- Available workflow actions

Design principles:

- Professional and minimal
- Neutral navy, slate and white palette
- Responsive layout
- Clear status indicators
- Accessible form labels
- Loading, empty and error states
- Consistent spacing and typography

Use reactive forms and typed API services.

Use an HTTP interceptor for authentication where appropriate.

Do not fabricate frontend data to disguise missing backend functionality.

Avoid unnecessary UI libraries and complex animations.

Prefer a functional, reliable interface over visual complexity.

## 16. Efficiency and Maintainability

Use:

- Async database and network operations.
- Cancellation tokens where appropriate.
- AsNoTracking for read-only EF Core queries.
- Database projections.
- Appropriate indexes.
- Pagination for potentially large lists.
- Consistent error handling.
- Clear naming and small, focused methods.

Avoid:

- N+1 database queries.
- Loading entire tables unnecessarily.
- Blocking async operations with .Result or .Wait().
- Premature caching.
- Unnecessary Redis or additional databases.
- Excessive abstraction.
- Duplicated business logic.

Do not make unsupported performance claims.

## 17. Automated Testing

Replace or supplement the scaffold test with meaningful tests.

Prioritize:

1. Valid claim submission.
2. Invalid claim input rejection.
3. Claimant ownership restrictions.
4. Cross-market access restrictions.
5. Role-based action restrictions.
6. Valid claim state transitions.
7. Invalid state transition rejection.
8. Rejection reason validation.
9. Settlement validation.
10. Concurrent assignment protection.
11. Claim history creation.
12. Currency-separated liability reporting.
13. Atomic outbox persistence.

Use a relational SQLite test database rather than relying exclusively on the EF Core InMemory provider.

Use integration tests for authentication, authorization and API behavior where practical.

Run actual tests and record actual results.

Never claim that tests pass without executing them.

Add frontend tests or browser smoke tests only if time permits.

## 18. Documentation

Maintain the following documentation:

README.md:

- Project overview
- Implemented features
- Technology stack
- Prerequisites
- Exact local setup commands
- Database initialization
- Docker and Kafka startup
- Backend startup
- Frontend startup
- Demonstration account setup
- API documentation URL
- Test execution
- Known limitations

docs/ARCHITECTURE.md:

- Architecture diagram
- Module responsibilities
- Database design
- Claim lifecycle
- REST versus Kafka responsibilities
- Security model
- Important engineering trade-offs

docs/API.md:

- Endpoints
- Authentication requirements
- Example requests and responses

docs/TESTING.md:

- Testing strategy
- Actual executed tests
- Verification results
- Known gaps

AI_WORKING_JOURNAL.md:

- Continuous record of AI collaboration and human review.

Keep documentation concise and aligned with the actual implementation.

## 19. AI Working Journal

Read and preserve all existing entries in AI_WORKING_JOURNAL.md.

Append new entries after meaningful development activities.

Each entry should include:

- Entry number and title
- Date
- Objective
- Actual AI prompt or consultation summary
- AI recommendation
- Alternatives considered
- Human review and decision
- Implementation performed
- Actual verification results
- Remaining limitations
- Reflection

Record what was accepted, challenged, modified or overridden, and why.

Do not invent human approval.

Mark unreviewed decisions as Pending human review.

Preserve failed attempts and corrections.

Do not fabricate commands, prompts, test results or implementation history.

Keep entries concise.

Before completing each implementation phase, update the journal and present the important decisions for my review.

## 20. Git Workflow

Inspect existing Git status and history before making changes.

Preserve existing commits.

Use meaningful incremental checkpoints.

Suggested commit progression:

- chore: initialize ClaimFlow development environment
- feat: implement identity and authentication
- feat: implement claim management and workflow
- feat: implement workload and liability reporting
- feat: implement Kafka event publishing
- test: verify security and business workflow
- feat: integrate Angular frontend
- docs: finalize local setup and architecture

These are proposed messages, not mandatory commits.

Commit only actual completed changes.

Before each proposed commit:

1. Review git status and git diff.
2. Run relevant builds and tests.
3. Update the AI working journal.
4. Identify sensitive or unnecessary files.
5. Present a meaningful commit message.

Do not commit, push, force-push, delete branches or rewrite history without my explicit approval.

Do not create artificial commit history.

Do not publicly host the application.

## 21. Execution Strategy

### Phase 0 — Inspect and Verify

- Inspect existing repository structure.
- Read AGENTS.md and AI_WORKING_JOURNAL.md.
- Read relevant Angular agent instructions.
- Inspect project dependencies.
- Verify backend build and tests.
- Verify Angular build.
- Verify Docker availability.
- Check Git status.
- Identify missing prerequisites.
- Ask for remaining development time.

### Phase 1 — Backend Foundation

- Configure database and migrations.
- Implement identity and authentication.
- Configure authorization and security.
- Configure development demonstration data.
- Verify authentication behavior.

### Phase 2 — Core Claims Functionality

- Implement claim entities and DTOs.
- Implement submission and retrieval.
- Implement assignment and state transitions.
- Implement information requests and responses.
- Implement claim history.
- Verify business rules and access restrictions.

### Phase 3 — Reporting and Messaging

- Implement workload and liability reporting.
- Implement transactional outbox.
- Configure local Kafka infrastructure.
- Implement event publishing.
- Verify broker failure behavior where practical.

### Phase 4 — Testing and Security Review

- Implement meaningful automated tests.
- Review authentication and authorization.
- Review input validation and sensitive data handling.
- Check dependency vulnerabilities.
- Fix verified issues.

### Phase 5 — Angular Integration

- Implement login and role-specific navigation.
- Implement claimant screens.
- Implement staff screens.
- Connect to the actual backend.
- Verify frontend build and core user journeys.

### Phase 6 — Final Verification

- Run relevant builds and tests.
- Verify local startup instructions.
- Review Git changes.
- Complete documentation.
- Review the AI working journal.
- Report implemented, partial and unimplemented features.
- Prepare the final submission checklist.

Adapt phase durations to the remaining time.

Do not sacrifice backend correctness for optional frontend features.

## 22. Agent Operating Rules

You may inspect files, edit project files and execute safe local build, restore and test commands.

You may implement routine technical details without requesting approval for every file change.

Pause for:

- Major architectural decisions.
- Significant security trade-offs.
- Missing prerequisites.
- Destructive commands.
- External deployments.
- Credential handling.
- Git commits and pushes.

When encountering errors:

1. Identify the root cause.
2. Inspect the relevant files and dependencies.
3. Propose the smallest appropriate correction.
4. Apply the correction.
5. Re-run relevant verification.
6. Record meaningful issues in the journal.

Do not repeatedly apply speculative fixes.

Do not overwrite the entire project to solve a localized issue.

Do not introduce unnecessary dependencies.

Do not silently change requirements.

## 23. Definition of Done

The preferred deliverable is a locally runnable application demonstrating:

- Secure authentication.
- Claimant and staff authorization.
- Persistent motor and property claims.
- Valid claim lifecycle transitions.
- Claim assignment and history.
- Information requests and responses.
- Operational workload and liability reporting.
- Reliable Kafka event publishing.
- A minimal Angular frontend.
- Meaningful automated tests.
- Reproducible local setup.
- Honest technical documentation.
- A continuous AI working journal.
- Meaningful Git history.

If the available time prevents full completion, prioritize secure and working backend functionality and explicitly document incomplete features.

## 24. Required Initial Response

Before implementing business functionality, provide:

1. Existing repository assessment.
2. Verified and unverified environment status.
3. Proposed architecture.
4. Prioritized implementation scope.
5. Estimated implementation time.
6. Important risks and assumptions.
7. The first implementation checkpoint.

Do not recreate the existing projects.

After I approve the initial plan, proceed through safe implementation and verification activities without unnecessary interruptions.

At each meaningful checkpoint, explain what changed, why it changed, what was verified and what remains incomplete.

Begin with Phase 0.