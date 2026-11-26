# ClaimFlow Architecture

Angular calls the .NET 10 API over HTTPS. The API is a modular monolith with Identity, claims, dashboard queries and an outbox publisher. EF Core persists identity, claims, information requests, immutable lifecycle history and outbox rows in SQLite. Kafka is the only containerized service.

```mermaid
flowchart LR
    A["Angular on Windows"] -->|HTTPS| B["ASP.NET Core API on Windows"]
    B --> C[("SQLite")]
    D["Outbox worker in API process"] --> C
    D --> E["Kafka in Docker"]
```

```mermaid
erDiagram
    USER ||--o{ CLAIM : owns
    USER o|--o{ CLAIM : assigned
    CLAIM ||--o{ INFORMATION_REQUEST : contains
    CLAIM ||--o{ CLAIM_HISTORY : records
    CLAIM ||--o{ OUTBOX_MESSAGE : emits
```

## Claims and authorization

The API derives the actor and market from signed JWT claims. Claimants access their own claims. Officers can read their market's claims, pick up eligible claims and mutate those assigned to them. List queries, detail and history all apply the same scope. A GUID version on the claim makes concurrent writes compare against the previous version.

An authorized officer moves Submitted → UnderReview → Assessment. UnderReview or Assessment can move to AwaitingInformation. A response from the owning claimant returns the claim to UnderReview. Assessment can end in Rejected or move to Approved. Approved claims can settle once for the approved amount. Rejected and Settled are terminal.

```mermaid
stateDiagram-v2
    [*] --> Submitted
    Submitted --> UnderReview: Assign
    UnderReview --> Assessment: Assess
    UnderReview --> AwaitingInformation: Request information
    Assessment --> AwaitingInformation: Request information
    AwaitingInformation --> UnderReview: Claimant responds
    Assessment --> Approved
    Assessment --> Rejected
    Approved --> Settled
    Rejected --> [*]
    Settled --> [*]
```

An assessment without a new estimate retains the previous estimate, including after an information response. This preserves existing behavior. Enter zero explicitly to record a zero estimate.

## Persistence and messaging

REST performs claim operations synchronously. Each mutation stores the claim state, related request or response, history and outbox event through one EF save transaction. The local worker sends events keyed by claim ID, marks them after acknowledgement and backs off on failure. An acknowledgement followed by a crash before the database update can cause a duplicate. Use the event ID for consumer deduplication.

The worker processes pending rows in order, with one worker per local API instance. Repeated failure of the oldest event can continue to delay newer events. The prototype has no consumer, dead-letter queue or multi-instance coordination. Kafka uses a persistent named volume and is exposed only on host loopback.

```mermaid
sequenceDiagram
    participant API
    participant DB as SQLite
    participant Worker
    participant Kafka
    API->>DB: Commit claim, history and outbox together
    DB-->>API: Saved
    Worker->>DB: Read oldest unpublished event
    Worker->>Kafka: Publish with claim ID as key
    alt Acknowledged
        Worker->>DB: Mark published
    else Failed or unacknowledged
        Worker->>DB: Schedule retry
    end
```

Reporting aggregates open workload and outstanding approved or estimated amounts, less recorded settlement, by currency. Unknown estimates are counted separately. Claim and event payloads use different DTOs so sensitive descriptions and user identifiers stay out of Kafka.

## Reporting scope

The original business context references six APAC markets. The approved prototype demonstrates market isolation with Malaysia (MYR) and Singapore (SGD). `SupportedMarkets.CurrencyFor` centralizes the mapping used for claim creation and the profile returned to Angular. Claimants see only their own totals and five recent updates. Officers see their market totals and the current officer roster, including officers with zero active claims. All-time completed figures are settled plus rejected, attributed to the assignee recorded on the claim. The two roles share one Angular app, and officers supply management reporting within their authorized market.

Counts and financial summaries use the full scoped dataset. Dashboard queries can observe slightly different snapshots if claims change between queries. Refresh is explicit and also follows successful claim updates in the UI.

The Angular Router manages workspace URLs and list query parameters. The root component renders those views and reads details through authenticated API calls. The token remains in memory. Reloading requires sign-in, and protected history entries cannot restore a signed-out session.
