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
    WORKSPACE ||--o{ WORKSPACE_INVITATION : "is offered by"
    USER ||--o{ WORKSPACE_INVITATION : creates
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
        varchar role "one Owner per workspace"
    }
    WORKSPACE_INVITATION {
        uuid id PK
        uuid workspace_id FK
        varchar email "one open per workspace"
        varchar role
        varchar token_hash UK
        uuid invited_by_id FK
        timestamptz expires_at
        timestamptz accepted_at
        timestamptz revoked_at
    }
    CUSTOMER {
        uuid id PK
        uuid workspace_id FK
        varchar company_name "unique per workspace"
        varchar industry
        varchar status
        timestamptz archived_at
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
        text_array labels
        date start_date
        date due_date
        timestamptz completed_at
        timestamptz archived_at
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

All tenants share one schema. Four mechanisms keep them apart:

1. **Entry.** The workspace id in the URL is only a claim. `[RequireWorkspaceRole]` looks up the caller's membership in the database on every request and opens the tenant only if it exists. A test asserts that every workspace endpoint carries the attribute.
2. **Reads.** A global query filter limits every tenant-owned entity to the current workspace. It is attached by interface (`ITenantOwned`), so a new entity gets it automatically. With no workspace resolved, queries return nothing.
3. **Writes.** `SaveChanges` throws when a row belongs to a different workspace than the current one.
4. **Database.** References between tenant-owned tables are composite foreign keys on `(workspace_id, id)`. PostgreSQL rejects a project in workspace A that points at a customer in workspace B, even if the application code is wrong.

```mermaid
sequenceDiagram
    participant C as Client
    participant F as RequireWorkspaceRole
    participant D as PostgreSQL
    participant S as Service
    C->>F: GET /api/workspaces/{id}/members
    F->>D: role of this user in {id}?
    alt not a member, or no such workspace
        F-->>C: 404 (same answer for both)
    else role too low
        F-->>C: 403
    else allowed
        F->>S: tenant opened for this request
        S->>D: query, filtered to {id}
        S-->>C: 200
    end
```

The query filter is bypassed in exactly three places, where no tenant can be known yet: checking membership, listing one's own workspaces, and finding an invitation by its secret token.

A schema or database per tenant would isolate more strongly, but each migration and connection pool would multiply with the number of customers.

## Roles and membership

`WorkspacePolicy` in the domain layer holds the rules; the web app repeats them only to hide controls that would be refused.

| Decision | Reason |
|---|---|
| Roles are read per request, not stored in the JWT | A demotion or removal applies to the very next request, at the cost of one primary key lookup. |
| Nobody manages people at or above their own level | An admin cannot create another admin, so no one can hand out a privilege they lack the right to give. |
| Exactly one owner | A partial unique index forbids a second. Owners can neither leave nor be demoted, only transfer, so there is never none. |
| `xmin` concurrency token on memberships | Without it, removing a member while ownership is being transferred to them could leave the workspace ownerless. A test races these operations. |
| Workspace and first owner in one `SaveChanges` | They are inserted in one transaction, so no ownerless workspace can appear. |
| Random suffix on every slug | Avoids a race for popular names and does not reveal that a name is taken. |

## Invitations

- The token has 256 random bits. The database stores its SHA-256 hash, and the API returns the token once.
- The link carries it in the URL fragment (`/invite#token`). Browsers do not send fragments, so it stays out of access logs and `Referer` headers.
- An invitation is bound to an email address, valid for 7 days and usable once. Two simultaneous attempts are settled by a concurrency token.
- Inviting an address again revokes its earlier link.
- When an inviter is removed or demoted, their open invitations that they could no longer create are revoked.

## Customers, projects and tasks

`ProjectPolicy` in the domain layer decides who may change what. The API returns the outcome with each project and task (`can`), so the web app does not repeat the rules. The [README](../README.md#roles) shows the full matrix.

| Decision | Reason |
|---|---|
| Archive customers and tasks; delete only what is empty | A customer with projects, or a project that has had tasks, answers a delete with 409. The restricting foreign key and a row lock keep that true for simultaneous requests. |
| Progress is counted in the query, not stored | A stored percentage would have to be kept right by every write. |
| "Overdue" uses the caller's date | Around midnight the date in Istanbul is not the date in UTC. The client sends its own; the server accepts at most one day of difference. |
| Assignees must be on the project team | Leaving the team releases a person's open tasks. Finished ones keep their name. |
| Labels are a `text[]` column | They have no properties of their own, so a table and a join would add nothing yet. |
| `search_fold()` in PostgreSQL | `lower()` never matches `IŞIK` with `ışık`. The function ignores case and Turkish accents on both sides. |

### Board order

Each task has a numeric `position`. A card dropped between two others gets the value halfway between them, so a move writes one row. When a gap is used up after dozens of moves into the same spot, that column is renumbered.

```mermaid
sequenceDiagram
    participant U as Browser
    participant A as API
    participant D as PostgreSQL
    U->>U: show the card in its new place
    U->>A: move (status, card above, version)
    A->>D: lock the project row
    A->>D: read task and column
    alt version is old, or the card above has left the column
        A-->>U: 409
        U->>U: put the card back, reload the board
    else
        A->>D: save status and position
        A-->>U: task with its new version
    end
```

The lock lets moves in one project queue up, so each sees the result of the previous one. The version, PostgreSQL's `xmin`, refuses a change based on something the user has not seen. The browser sends its own moves one after another for the same reason.

Dragging works with mouse and touch. A form on every card does the same for keyboards and screen readers.

## Languages

The English text is the key: `t('Save')`. The Turkish dictionary defines which keys exist, so an untranslated text fails the type check. Server messages are looked up the same way.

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
| `Sec-Fetch-Site` check on the auth endpoints | `SameSite` treats other subdomains, and other ports on localhost, as the same site. Other endpoints need a bearer token, which a forged request cannot carry. |
| Rotation with reuse detection | A stolen refresh token works at most until either party uses it again. |
| `xmin` as concurrency token on refresh tokens | Of two simultaneous refreshes, only one can succeed. The browser serializes its own calls with a Web Lock. |
| Absolute session lifetime | Rotating keeps the original expiry, so a session ends 14 days after login. |
| No roles in the JWT | Roles belong to a workspace and must change immediately, so they are read from the database. |
| Failed logins counted in Redis per account and address | The count is shared between API instances, and an attacker cannot lock the owner out from another address. If Redis is down, each instance counts in memory instead: logins keep working and the limit becomes weaker, not absent. |
| Unknown accounts verify against a decoy hash | Response time does not reveal which emails are registered at login. Registration does reveal it, because without email delivery there is no other way to report a duplicate. |

## Deliberately left out

- **Repository layer.** `DbSet` and `DbContext` already are repository and unit of work. Application depends on EF Core's abstractions through `IAppDbContext`.
- **CQRS and MediatR.** Services with a few methods each are easier to follow at this size.
- **Mocked database tests.** Filters, foreign keys and concurrency are the behaviour under test, so the tests use real PostgreSQL.
