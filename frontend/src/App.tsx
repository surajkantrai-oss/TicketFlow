import { CircleDot, Clock3, LayoutDashboard, TicketCheck } from 'lucide-react'

const metrics = [
  { label: 'Total tickets', icon: TicketCheck },
  { label: 'Open', icon: CircleDot },
  { label: 'In progress', icon: Clock3 },
]

export default function App() {
  return (
    <div className="min-h-screen bg-slate-50 text-slate-950 lg:grid lg:grid-cols-[240px_1fr]">
      <aside className="bg-slate-950 px-6 py-5 text-white lg:min-h-screen">
        <div className="flex items-center gap-3 text-lg font-semibold">
          <span className="grid size-9 place-items-center rounded-lg bg-indigo-500">
            <TicketCheck aria-hidden="true" size={20} />
          </span>
          TicketFlow
        </div>
        <nav aria-label="Primary" className="mt-8">
          <a className="flex items-center gap-3 rounded-lg bg-white/10 px-3 py-2 text-sm" href="#dashboard">
            <LayoutDashboard aria-hidden="true" size={18} />
            Dashboard
          </a>
        </nav>
      </aside>

      <main id="dashboard" className="p-5 sm:p-8 lg:p-10">
        <div className="mx-auto max-w-6xl">
          <header>
            <p className="text-sm font-medium text-indigo-600">Support operations</p>
            <h1 className="mt-1 text-3xl font-bold tracking-tight">Ticket dashboard</h1>
            <p className="mt-2 max-w-2xl text-sm text-slate-600">
              Phase 0 establishes the application shell. Ticket workflows arrive in Phase 1.
            </p>
          </header>

          <section aria-label="Ticket metrics" className="mt-8 grid gap-4 sm:grid-cols-3">
            {metrics.map(({ label, icon: Icon }) => (
              <article key={label} className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
                <Icon aria-hidden="true" className="text-indigo-600" size={20} />
                <p className="mt-5 text-sm text-slate-600">{label}</p>
                <p className="mt-1 text-2xl font-semibold">—</p>
              </article>
            ))}
          </section>

          <section className="mt-6 rounded-xl border border-slate-200 bg-white p-8 text-center shadow-sm">
            <h2 className="text-lg font-semibold">Ticket workspace ready</h2>
            <p className="mx-auto mt-2 max-w-lg text-sm text-slate-600">
              Search, filtering, pagination, forms, charts, and ticket actions are planned and intentionally not implemented in Phase 0.
            </p>
          </section>
        </div>
      </main>
    </div>
  )
}
