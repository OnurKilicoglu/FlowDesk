// Copies the values from .env into .NET user-secrets, which `dotnet run` reads.
// Usage: node scripts/dev-secrets.mjs
import { spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

const root = new URL('../', import.meta.url)
const env = Object.fromEntries(
  readFileSync(new URL('.env', root), 'utf8')
    .split(/\r?\n/)
    .filter((line) => /^\w+=/.test(line))
    .map((line) => [line.slice(0, line.indexOf('=')), line.slice(line.indexOf('=') + 1).trim()]),
)

for (const name of ['POSTGRES_PASSWORD', 'JWT_SIGNING_KEY']) {
  if (!env[name]) {
    console.error(`${name} is empty in .env. Fill it in first.`)
    process.exit(1)
  }
}

const secrets = {
  'ConnectionStrings:Database': `Host=127.0.0.1;Port=${env.POSTGRES_PORT || 5433};Database=flowdesk;Username=flowdesk;Password=${env.POSTGRES_PASSWORD}`,
  'ConnectionStrings:Redis': `127.0.0.1:${env.REDIS_PORT || 6380}`,
  'Database:MigrateOnStartup': 'true',
  'Jwt:SigningKey': env.JWT_SIGNING_KEY,
  'Demo:Password': env.DEMO_PASSWORD ?? '',
}

// Passed through stdin, so the values do not show up in the process list.
const result = spawnSync(
  'dotnet',
  ['user-secrets', 'set', '--project', fileURLToPath(new URL('backend/src/FlowDesk.API', root))],
  { input: JSON.stringify(secrets), encoding: 'utf8' },
)
if (result.status !== 0) {
  console.error(result.error?.message ?? (result.stderr || result.stdout))
  process.exit(1)
}
console.log('Development secrets saved.')
