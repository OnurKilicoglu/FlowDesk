# Architecture

FlowDesk is a modular monolith: one API, one database, one deployment. Layers separate business rules from infrastructure.

```mermaid
flowchart LR
    Browser["React app"] -->|"HTTPS /api"| Nginx["nginx: static files and proxy"]
    Nginx --> API
    subgraph API["ASP.NET Core API"]
        direction TB
        Web["API: HTTP, validation, rate limits"] --> App["Application: use cases"]
        App --> Domain["Domain: entities and rules"]
        Infra["Infrastructure: EF Core, JWT, Redis"] --> App
        Web -.->|"wires up"| Infra
    end
    Infra --> PG[("PostgreSQL")]
    Infra --> Redis[("Redis")]
```

Dependencies point inward. Domain references nothing; Application defines the interfaces that Infrastructure implements.

## Data model

```mermaid
erDiagram
    USER ||--o{ REFRESH_TOKEN : "signs in with"
    USER ||--o{ WORKSPACE_MEMBER : "belongs through"
    WORKSPACE ||--|{ WORKSPACE_MEMBER : has
    WORKSPACE ||--o{ CUSTOMER : owns
    WORKSPACE ||--o{ PROJECT : owns
    WORKSPACE ||--o{ AUDIT_LOG : records
    CUSTOMER |o--o{ PROJECT : "ordered"
    WORKSPACE_MEMBER ||--o{ PROJECT : "is owner of"
    PROJECT ||--o{ PROJECT_MEMBER : has
    WORKSPACE_MEMBER ||--o{ PROJECT_MEMBER : "joins as"
    PROJECT ||--o{ TASK : contains
    WORKSPACE_MEMBER |o--o{ TASK : "is assigned"
    TASK ||--o{ TASK_COMMENT : has
    WORKSPACE_MEMBER ||--o{ NOTIFICATION : receives
    TASK |o--o{ NOTIFICATION : "is about"

    USER {
        uuid id PK
        varchar email UK
        varchar full_name
        varchar password_hash
    }
    REFRESH_TOKEN {
        uuid id PK
        uuid user_id FK
        uuid family_id
        varchar token_hash UK
        timestamptz expires_at
        timestamptz consumed_at
        timestamptz revoked_at
    }
    WORKSPACE {
        uuid id PK
        varchar name
        varchar slug UK
    }
    WORKSPACE_MEMBER {
        uuid workspace_id PK
        uuid user_id PK
        varchar role
    }
    CUSTOMER {
        uuid id PK
        uuid workspace_id FK
        varchar company_name "unique per workspace"
        varchar status
    }
    PROJECT {
        uuid id PK
        uuid workspace_id FK
        varchar name "unique per workspace"
        uuid owner_id FK
        uuid customer_id FK
        varchar status
        date due_date
    }
    PROJECT_MEMBER {
        uuid project_id PK
        uuid user_id PK
        uuid workspace_id FK
    }
    TASK {
        uuid id PK
        uuid workspace_id FK
        uuid project_id FK
        uuid assignee_id FK
        varchar status
        numeric position
        timestamptz completed_at
    }
    TASK_COMMENT {
        uuid id PK
        uuid workspace_id FK
        uuid task_id FK
        uuid author_id FK
    }
    NOTIFICATION {
        uuid id PK
        uuid workspace_id FK
        uuid recipient_id FK
        timestamptz read_at
    }
    AUDIT_LOG {
        uuid id PK
        uuid workspace_id FK
        uuid actor_id FK
        varchar action
        uuid entity_id
    }
```

## Tenant isolation

All tenants share one schema. Three independent mechanisms keep them apart:

1. **Reads.** A global query filter limits every tenant-owned entity to the current workspace. It is attached by interface (`ITenantOwned`), so a new entity gets it automatically. With no workspace resolved, queries return nothing.
2. **Writes.** `SaveChanges` throws when a row belongs to a different workspace than the current one.
3. **Database.** References between tenant-owned tables are composite foreign keys on `(workspace_id, id)`. PostgreSQL rejects a project in workspace A that points at a customer in workspace B, even if the application code is wrong.

Resolving the workspace from a request, by checking membership in the database, is stage 2. Until then no endpoint exposes tenant data.

A schema or database per tenant would isolate more strongly, but each migration and connection pool would multiply with the number of customers.

## Authentication

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as API
    participant D as PostgreSQL
    B->>A: POST /api/auth/login
    A->>D: store SHA-256 of refresh token R1
    A-->>B: access token (body), R1 (HttpOnly cookie)
    Note over B: access token expires
    B->>A: POST /api/auth/refresh with R1
    A->>D: mark R1 consumed, store R2
    A-->>B: new access token, R2
    Note over B,A: someone replays R1
    B->>A: POST /api/auth/refresh with R1
    A->>D: revoke the whole family, including R2
    A-->>B: 401
```

| Decision | Reason |
|---|---|
| Access token in memory, refresh token in an HttpOnly cookie | Injected script finds no long-lived credential to steal. `SameSite=Strict` and the `/api/auth` path keep the cookie off cross-site requests. |
| Rotation with reuse detection | A stolen refresh token works at most until either party uses it again. |
| `xmin` as concurrency token on refresh tokens | Of two simultaneous refreshes, only one can succeed. The browser serializes its own calls with a Web Lock. |
| Absolute session lifetime | Rotating keeps the original expiry, so a session ends 14 days after login. |
| No roles in the JWT | Roles belong to a workspace and must change immediately, so they are read from the database. |
| Failed logins counted in Redis per account and address | The count is shared between API instances, and an attacker cannot lock the owner out from another address. If Redis is down, logins continue and the per-address limiter still applies. |
| Unknown accounts verify against a decoy hash | Response time does not reveal which emails are registered at login. Registration does reveal it, because without email delivery there is no other way to report a duplicate. |

## Deliberately left out

- **Repository layer.** `DbSet` and `DbContext` already are repository and unit of work. Application depends on EF Core's abstractions through `IAppDbContext`.
- **CQRS and MediatR.** Services with a few methods each are easier to follow at this size.
- **Mocked database tests.** Filters, foreign keys and concurrency are the behaviour under test, so the tests use real PostgreSQL.
