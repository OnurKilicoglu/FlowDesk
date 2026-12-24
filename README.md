# FlowDesk

[Türkçe](README.tr.md)

A multi-tenant B2B workspace for customers, projects and tasks, built with ASP.NET Core 10, React and PostgreSQL.

**Status: stage 2 of 5.** Accounts, workspaces, members, roles and invitations work. Everything marked "planned" below does not exist yet.

| Stage | Scope | State |
|---|---|---|
| 1 | Architecture, data model, Docker, authentication, account page | Done |
| 2 | Workspaces, tenant resolution, roles, invitations | Done |
| 3 | Customers, projects, Kanban tasks | Planned |
| 4 | Dashboard, real-time notifications, audit log | Planned |
| 5 | Demo data, screenshots, security review | Planned |

## Run it

You need Docker.

1. Copy `.env.example` to `.env` and fill in the two empty values. The file shows how to generate them.
2. Run `docker compose up --build`.
3. Open http://localhost:8081 and create an account.

Swagger UI is at http://localhost:5080/swagger. Database migrations run when the API starts.

## Roles

| | Owner | Admin | Member |
|---|---|---|---|
| See the workspace and its members | Yes | Yes | Yes |
| Leave the workspace | After transferring it | Yes | Yes |
| Invite and remove members | Yes | Yes | No |
| Invite and remove admins | Yes | No | No |
| Change roles | Yes | No | No |
| Rename the workspace, transfer ownership | Yes | No | No |

A workspace always has exactly one owner. To try it with two people, invite an email address, copy the link and open it in a private window. FlowDesk sends no email.

## Develop

You need the .NET 10 SDK, Node.js 24 or later, and Docker.

```bash
docker compose up -d postgres redis

# API on http://localhost:5080. Use the password from your .env file.
cd backend/src/FlowDesk.API
dotnet user-secrets set "ConnectionStrings:Database" "Host=localhost;Port=5433;Database=flowdesk;Username=flowdesk;Password=<POSTGRES_PASSWORD>"
dotnet user-secrets set "ConnectionStrings:Redis" "127.0.0.1:6380"
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>"
dotnet user-secrets set "Database:MigrateOnStartup" "true"
dotnet run

# Web app on http://localhost:5173, in a second terminal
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

[Architecture](docs/architecture.md) covers the system diagram, ER diagram, authentication flow, tenant isolation and the reasons behind them.

## Known limits

- Email addresses are not verified and there is no password reset, because the project sends no email.
- An access token stays valid until it expires (15 minutes at most), even after signing out or changing the password. Refresh tokens are revoked immediately, and so is access to a workspace, because membership is checked on every request.
- Failed logins are limited per account and address. An attacker using many addresses against one account is only slowed down.
- While Redis is unreachable, failed logins are counted in the memory of each API instance. The limit then applies per instance and resets on restart.
- Because emails are not verified, an invitation proves only that someone has the link and an account with the invited address.
- Workspaces cannot be deleted yet. Role and membership changes are written to the application log; the audit log screen is stage 4.
- Migrating at startup suits a single API instance. Run migrations as a separate deployment step when scaling out.
- TLS is expected to end at a proxy in front of the containers.

## License

[MIT](LICENSE)
