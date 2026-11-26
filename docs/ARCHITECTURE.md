# ClaimFlow Architecture

Angular calls the .NET 10 API over HTTPS. The API is a modular monolith with Identity, claims, dashboard queries and an outbox publisher. EF Core persists identity, claims, information requests, immutable lifecycle history and outbox rows in SQLite. Kafka is the only containerized service.

## Claims and authorization

The API derives the actor and market from signed JWT claims. Claimants access their own claims. Officers can read their market's claims, pick up eligible claims and mutate those assigned to them. List queries, detail and history all apply the same scope. A GUID version on the claim makes concurrent writes compare against the previous version.

An authorized officer moves Submitted → UnderReview → Assessment. UnderReview or Assessment can move to AwaitingInformation. A response from the owning claimant returns the claim to UnderReview. Assessment can end in Rejected or move to Approved. Approved claims can settle once for the approved amount. Rejected and Settled are terminal.

## Persistence and messaging

REST performs claim operations synchronously. Each mutation stores the claim state, related request or response, history and outbox event through one EF save transaction. The local worker sends events keyed by claim ID, marks them after acknowledgement and backs off on failure. An acknowledgement followed by a crash before the database update can cause a duplicate. Use the event ID for consumer deduplication.

The worker processes pending rows in order, with one worker per local API instance. A failed oldest event briefly delays newer events. The prototype has no consumer, dead-letter queue or multi-instance coordination. Kafka uses a persistent named volume and is exposed only on host loopback.

Reporting aggregates open workload and outstanding approved or estimated amounts, less recorded settlement, by currency. Unknown estimates are counted separately. Claim and event payloads use different DTOs so sensitive descriptions and user identifiers stay out of Kafka.
