# FlowDesk

[Türkçe](README.tr.md)

A multi-tenant B2B workspace for customers, projects and tasks, built with ASP.NET Core 10, React and PostgreSQL.

**Status: stage 4 of 5.** Accounts, workspaces, roles, customers, projects, Kanban tasks, dashboard, live updates, notifications and activity history work, in English and Turkish. Everything marked "planned" below does not exist yet.

| Stage | Scope | State |
|---|---|---|
| 1 | Architecture, data model, Docker, authentication, account page | Done |
| 2 | Workspaces, tenant resolution, roles, invitations | Done |
| 3 | Customers, projects, Kanban tasks, English and Turkish | Done |
| 4 | Dashboard, live updates, notifications, audit log | Done |
| 5 | Demo data, screenshots, security review | Planned |

## Run it

You need Docker.

1. Copy `.env.example` to `.env` and fill in the two empty values. The file shows how to generate them.
2. Run `docker compose up --build`.
3. Open http://localhost:8081 and create an account.

Swagger UI is at http://localhost:5080/swagger. Database migrations run when the API starts.

### Demo workspace

Set `DEMO_PASSWORD` in `.env` (with `APP_ENVIRONMENT=Development`) before starting. The API then creates a separate workspace with 5 customers, 8 projects and 20 tasks. Existing workspaces are not touched. Sign in with that password as `owner@flowdesk.test`, `admin@flowdesk.test`, `mert@flowdesk.test` or `selin@flowdesk.test`; the last two are members.

## Roles

Everyone in a workspace can read all of its customers, projects, tasks and members. What they can change:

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

A workspace always has exactly one owner, who can leave only after transferring it. Tasks can be assigned only to people on the project team. To try roles with two people, invite an email address, copy the link and open it in a private window. FlowDesk sends no email.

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

## Test

```bash
cd backend
dotnet test --project tests/FlowDesk.UnitTests
dotnet test --project tests/FlowDesk.IntegrationTests   # needs Docker running

cd ../frontend
npm run lint
npm test
npm run build
```

Integration tests run the real API against throwaway PostgreSQL and Redis containers.

## Documentation

[Architecture](docs/architecture.md) covers the system diagram, ER diagram, authentication flow, tenant isolation, live updates, dashboard rules, measured performance and the reasons behind them. The [manual test checklist](docs/manual-test.tr.md) is in Turkish.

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

## License

[MIT](LICENSE)
