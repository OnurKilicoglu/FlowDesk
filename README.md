# FlowDesk

[Türkçe](README.tr.md)

A multi-tenant B2B workspace for customers, projects and tasks, built with ASP.NET Core 10, React and PostgreSQL.

**Status: stage 1 of 5.** Authentication, account management and the full data model work. Everything marked "planned" below does not exist yet.

| Stage | Scope | State |
|---|---|---|
| 1 | Architecture, data model, Docker, authentication, account page | Done |
| 2 | Workspaces, tenant resolution, roles | Planned |
| 3 | Customers, projects, Kanban tasks | Planned |
| 4 | Dashboard, real-time notifications, audit log | Planned |
| 5 | Demo data, screenshots, security review | Planned |

## Run it

You need Docker.

1. Copy `.env.example` to `.env` and fill in the two empty values. The file shows how to generate them.
2. Run `docker compose up --build`.
3. Open http://localhost:8081 and create an account.

Swagger UI is at http://localhost:5080/swagger. Database migrations run when the API starts.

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
- An access token stays valid until it expires (15 minutes at most), even after signing out or changing the password. Refresh tokens are revoked immediately.
- Failed logins are limited per account and address. An attacker using many addresses against one account is only slowed down.
- Migrating at startup suits a single API instance. Run migrations as a separate deployment step when scaling out.
- TLS is expected to end at a proxy in front of the containers.

## License

[MIT](LICENSE)
