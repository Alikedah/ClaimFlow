# ClaimFlow — AI Agent Instructions

## Required Context

Before making changes:

1. Read MASTER_PROMPT.md for the complete project specification.
2. Read AI_WORKING_JOURNAL.md for development history and previous decisions.
3. Inspect README.md and relevant architecture documentation.
4. Inspect the current Git status and repository structure.
5. Respect relevant nested agent instructions.

## Engineering Priorities

- Security
- Simplicity
- Efficiency
- Flexibility
- Maintainability
- Business correctness

Prefer the simplest implementation that satisfies the requirements.

## Technical Constraints

- Retain .NET 10.
- Use the existing Angular application in frontend/.
- Use compatible, verified dependency versions.
- Use native OpenAPI and Scalar.
- Do not reinstall Swashbuckle.
- Do not recreate existing projects.
- Prioritize backend correctness over frontend completeness.

## Verification Rules

- Inspect existing code before editing.
- Run relevant builds and tests after meaningful changes.
- Investigate root causes rather than applying speculative fixes.
- Never fabricate test results.
- Clearly identify incomplete functionality.

## Journal Rules

Maintain AI_WORKING_JOURNAL.md continuously.

Preserve existing entries.

Record actual AI recommendations, human decisions, implementation changes, failed attempts and verification results.

Mark unapproved decisions as Pending human review.

## Git Rules

- Preserve existing Git history.
- Review changes before proposing commits.
- Use meaningful commit messages.
- Do not commit or push without explicit approval.
- Do not rewrite history.

## Security Rules

- Never commit secrets or credentials.
- Use synthetic data only.
- Enforce authorization on the backend.
- Avoid exposing sensitive information.
- Do not include proprietary company materials or branding.
- Do not publicly deploy the application.

## Communication

Explain significant decisions and trade-offs concisely.

At meaningful checkpoints, report:

- Changes made
- Reasons for changes
- Verification results
- Remaining limitations
- Proposed next action

The human developer must be able to understand and defend the implementation.