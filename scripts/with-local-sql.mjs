import { spawnSync } from 'node:child_process'

const { MSSQL_SA_PASSWORD: password, ...env } = process.env
if (!password || password === 'replace-with-a-strong-local-password' || !process.argv[2]) {
  console.error('Load the local SQL password with --env-file=.env and supply a command.')
  process.exit(1)
}

const escapedPassword = password.replaceAll('"', '""')
env.ConnectionStrings__TicketTracker =
  `Server=127.0.0.1,1433;Database=TicketFlow;User ID=sa;Password="${escapedPassword}";Encrypt=True;TrustServerCertificate=True;Connect Timeout=5`
env.TICKETFLOW_TEST_SQL = env.ConnectionStrings__TicketTracker

const [command, ...args] = process.argv.slice(2)
const result = spawnSync(command, args, { env, stdio: 'inherit' })
if (result.error) console.error(result.error.message)
process.exitCode = result.status ?? 1
