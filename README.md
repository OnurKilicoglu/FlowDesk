# FlowDesk

[![CI](https://github.com/OnurKilicoglu/FlowDesk/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/OnurKilicoglu/FlowDesk/actions/workflows/ci.yml)

[Türkçe](README.tr.md)

FlowDesk is a multi-tenant B2B application in which small and medium-sized companies manage their customers, projects, tasks and team. It is a portfolio project built with ASP.NET Core 10, React and PostgreSQL.

![Dashboard](docs/screenshots/en/dashboard.png)

| Kanban board | Projects |
|---|---|
| ![Kanban board](docs/screenshots/en/board.png) | ![Projects](docs/screenshots/en/projects.png) |
| **Customers** | **Activity history** |
| ![Customers](docs/screenshots/en/customers.png) | ![Activity history](docs/screenshots/en/activity.png) |
| **Notifications** | **Dark theme** |
| ![Notifications](docs/screenshots/en/notifications.png) | ![Dark theme](docs/screenshots/en/dark.png) |

<p>
  <img src="docs/screenshots/en/login.png" alt="Sign-in page" width="66%">
  <img src="docs/screenshots/en/mobile.png" alt="Dashboard on a phone" width="19%">
</p>

The screenshots come from the running application with its demo data, whose names are fictional and Turkish.

## The problem

Many smaller companies keep customers in a spreadsheet, tasks in a chat and deadlines in someone's head. Nobody sees which project is late, who has too much to do, or who changed what. FlowDesk keeps these in one place. Several companies share one installation without being able to see each other's data.

## Features

- **Workspaces:** one user can belong to several, with the role owner, admin or member in each. New members join through single-use links that expire.
- **Customers:** searching, filtering, sorting, notes and archiving. A customer with projects cannot be deleted.
- **Projects:** team, lead, priority and dates. Progress is computed from the tasks.
- **Tasks:** Kanban board with drag and drop, list view, comments, labels and a personal task page.
- **Live updates:** changes by others appear without reloading. Conflicting edits are detected instead of overwritten.
- **Dashboard:** completed tasks over 7, 30 or 90 days, distributions, workload, deadlines and late projects.
- **Notifications and activity history:** both are stored in the same transaction as the change they describe. The history cannot be edited.
- **Interface:** English and Turkish, light and dark theme, usable on a phone and with the keyboard.

## Technology

| Area | Used |
|---|---|
| Backend | C#, ASP.NET Core 10 (LTS), Entity Framework Core 10, FluentValidation, Serilog |
| Frontend | React 19, TypeScript, Vite, Tailwind CSS 4, TanStack Query, React Hook Form, dnd-kit |
| Data | PostgreSQL 17, Redis 7 |
| Live updates | SignalR |
| Security | JWT access tokens, rotating refresh tokens in an HttpOnly cookie, PBKDF2 password hashes |
| Tests | xUnit v3, Testcontainers, Vitest, Testing Library, MSW |
| Delivery | Docker Compose, nginx, GitHub Actions |

## Architecture

FlowDesk is a modular monolith. Dependencies point inward, and a test checks that they do.

```mermaid
flowchart LR
    Browser["React app"] -->|"REST and WebSocket"| Nginx["nginx"]
    Nginx --> API
    subgraph API["ASP.NET Core API"]
        direction TB
        Web["API: HTTP, SignalR, rate limits"] --> App["Application: use cases"]
        App --> Domain["Domain: entities and rules"]
        Infra["Infrastructure: EF Core, JWT, Redis"] --> App
    end
    Infra --> PG[("PostgreSQL")]
    Infra --> Redis[("Redis")]
```

### Multi-tenancy

All companies share one database schema. Four independent mechanisms keep them apart:

1. **Entry:** the workspace id in a URL proves nothing. Every request looks up the caller's membership in the database, so removing someone takes effect at once.
2. **Reads:** a global query filter limits every tenant-owned entity to the current workspace. Without a workspace, queries return nothing.
3. **Writes:** saving a row of another workspace throws.
4. **Database:** foreign keys between tenant tables include the workspace id. PostgreSQL rejects a project that points at another company's customer, even if the code were wrong.

### Data model

```mermaid
erDiagram
    USER ||--o{ WORKSPACE_MEMBER : "belongs through"
    WORKSPACE ||--|{ WORKSPACE_MEMBER : has
    WORKSPACE ||--o{ WORKSPACE_INVITATION : offers
    WORKSPACE ||--o{ CUSTOMER : owns
    WORKSPACE ||--o{ PROJECT : owns
    WORKSPACE ||--o{ AUDIT_LOG : records
    CUSTOMER |o--o{ PROJECT : orders
    PROJECT ||--o{ PROJECT_MEMBER : has
    WORKSPACE_MEMBER ||--o{ PROJECT_MEMBER : "joins as"
    PROJECT ||--o{ TASK : contains
    WORKSPACE_MEMBER |o--o{ TASK : "is assigned"
    TASK ||--o{ TASK_COMMENT : has
    USER ||--o{ NOTIFICATION : receives
    USER ||--o{ REFRESH_TOKEN : "signs in with"
```

[docs/architecture.md](docs/architecture.md) explains the decisions in detail: authentication, board ordering, live updates, caching, the audit log and measured performance.

## Run it

You need Docker.

1. Clone the repository and copy `.env.example` to `.env`.
2. Fill in `POSTGRES_PASSWORD` and `JWT_SIGNING_KEY`. The file shows how to generate them.
3. For sample data, also set `DEMO_PASSWORD` to at least 10 characters.
4. Run `docker compose up --build`.

| | Address |
|---|---|
| Application | http://localhost:8081 |
| Swagger UI | http://localhost:5080/swagger |
| Health check | http://localhost:5080/health/ready |

Migrations run when the API starts.

### Demo

With `DEMO_PASSWORD` set and `APP_ENVIRONMENT=Development`, the API creates a separate workspace with 5 customers, 8 projects and 20 tasks. Sign in with that password:

| Account | Role | Worth trying |
|---|---|---|
| `owner@flowdesk.test` | Owner | Everything, including settings and member history |
| `admin@flowdesk.test` | Admin | Managing customers, projects and members |
| `mert@flowdesk.test` | Member | Leads the project "Online Mağaza" and can manage its tasks |
| `selin@flowdesk.test` | Member | Leads two other projects; elsewhere moves only their own tasks |

To see live updates, open the same project as two users, one of them in a private window.

## Roles

Everyone in a workspace can read its customers, projects, tasks and members. What they can change:

| | Owner | Admin | Project lead (member) | Team member | Other member |
|---|---|---|---|---|---|
| See the dashboard and the history of customers, projects and tasks | Yes | Yes | Yes | Yes | Yes |
| See the history of members, roles and invitations | Yes | Yes | No | No | No |
| Create, edit, archive, delete customers | Yes | Yes | No | No | No |
| Create and delete projects, choose the lead | Yes | Yes | No | No | No |
| Edit a project and its team | Yes | Yes | Their project | No | No |
| Create tasks | Yes | Yes | Their project | Their projects, unassigned under To Do | No |
| Change a task's status and place on the board | Yes | Yes | Their project | Only tasks assigned to them | No |
| Comment on tasks | Yes | Yes | Their project | Their projects | No |
| Edit, assign, archive and restore tasks | Yes | Yes | Their project | No | No |
| Invite and remove members | Yes | Yes | No | No | No |
| Invite and remove admins, change roles | Yes | No | No | No | No |
| Rename the workspace, transfer ownership | Yes | No | No | No | No |

A workspace always has exactly one owner, who can leave only after transferring it. Tasks can be assigned only to people on the project team.

## Develop

You need the .NET 10 SDK, Node.js 24 or later, and Docker.

```bash
docker compose up -d postgres redis
docker compose stop api web        # frees port 5080 if the full stack is running
node scripts/dev-secrets.mjs       # copies the values from .env, needed once

# API on http://localhost:5080
cd backend/src/FlowDesk.API
dotnet run

# Web app on http://localhost:5180, in a second terminal
cd frontend
npm install
npm run dev
```

To add a migration after changing the model, run this from `backend`:

```bash
dotnet ef migrations add <Name> -p src/FlowDesk.Infrastructure -s src/FlowDesk.API -o Persistence/Migrations
```

## Tests

```bash
cd backend
dotnet test --project tests/FlowDesk.UnitTests
dotnet test --project tests/FlowDesk.IntegrationTests   # needs Docker running

cd ../frontend
npm run lint
npm test
npm run build
```

Results on 25 December 2026, all passing:

| Suite | Tests |
|---|---|
| Unit | 48 |
| Integration, against real PostgreSQL and Redis containers and a real SignalR client | 133 |
| Frontend | 55 |

GitHub Actions runs the same suites for every push to `main` and every pull request, then builds the images and starts the whole stack.

## Known limits

- Email addresses are not verified and there is no password reset, because the project sends no email.
- An access token stays valid until it expires (15 minutes at most), even after signing out or changing the password. Refresh tokens are revoked immediately, and so is access to a workspace, because membership is checked on every request.
- Failed logins are limited per account and address. An attacker using many addresses against one account is only slowed down.
- While Redis is unreachable, failed logins are counted in the memory of each API instance. The limit then applies per instance and resets on restart.
- Because emails are not verified, an invitation proves only that someone has the link and an account with the invited address.
- The board of a project loads all of its current tasks at once, which suits hundreds of tasks, not many thousands.
- Live updates work within one API instance. Running several needs a SignalR backplane.
- Text search in the activity history reads the whole history of a workspace. It took about half a second with 100,000 entries.
- The history starts with stage 4; earlier changes were not recorded.
- Two people editing the same customer or project at once: the last save wins. Tasks detect this and refuse the older edit.
- Workspaces cannot be deleted yet.
- Migrating at startup suits a single API instance. Run migrations as a separate deployment step when scaling out.
- TLS is expected to end at a proxy in front of the containers.

## Roadmap

These would come next. None of them exists yet.

- Email delivery for verification, password reset and invitations.
- SignalR backplane, so that several API instances can run side by side.
- A trigram index for searching large activity histories.
- Deleting workspaces and exporting their data.
- File attachments on tasks.

## More

- [Architecture](docs/architecture.md)
- [Interview guide](docs/interview-guide.tr.md) (Turkish): questions and answers about the design
- [Manual test checklist](docs/manual-test.tr.md) (Turkish)
- [Contributing](CONTRIBUTING.md)

## License

[MIT](LICENSE)
