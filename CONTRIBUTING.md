# Contributing

FlowDesk is a portfolio project, but issues and pull requests are welcome.

## Before you start

Open an issue first for anything larger than a fix, so we can agree on the direction. [README](README.md#develop) explains the local setup.

## Rules for changes

- Business rules belong in `FlowDesk.Domain`, use cases in `FlowDesk.Application`. `ArchitectureTests` fails when a dependency points the wrong way.
- A new entity that belongs to a workspace implements `ITenantOwned`. References between such entities are composite foreign keys on `(workspace_id, id)`.
- An endpoint under a workspace carries `[RequireWorkspaceRole]`. Decide permissions on the server; the web app only hides what would be refused.
- Record changes through `ActivityRecorder`, so history, notifications and live updates stay complete.
- Add texts to `frontend/src/lib/tr.ts`. A missing translation fails the type check.
- Schema changes need a migration. Never edit one that has been merged.

## Checks

GitHub Actions runs these, so run them first:

```bash
cd backend
dotnet format --verify-no-changes
dotnet test --project tests/FlowDesk.UnitTests
dotnet test --project tests/FlowDesk.IntegrationTests

cd ../frontend
npm run lint
npm test
npm run build
```

New behaviour needs a test. Permission changes need an integration test that sends the forbidden request directly.

## Security

Please do not report vulnerabilities in a public issue. Use "Report a vulnerability" in the repository's Security tab if it is available, or contact the owner through their GitHub profile.
