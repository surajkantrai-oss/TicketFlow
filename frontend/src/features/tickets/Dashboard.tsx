import { useQuery } from '@tanstack/react-query'
import { CircleCheck, CircleDot, Clock3, Layers3, ArrowRight } from 'lucide-react'
import { ErrorState, Loading } from '../../components/Ui'
import { tickets, ticketKeys } from './api'
import { statuses, statusValues, priorities, priorityValues } from './labels'

export function Dashboard({ browse }: { browse: () => void }) {
  const summary = useQuery({ queryKey: ticketKeys.summary, queryFn: ({ signal }) => tickets.summary(signal) })

  if (summary.isPending) return <div className="panel"><Loading label="Loading dashboard summary…" /></div>
  if (summary.isError) return <ErrorState message={summary.error.message} retry={() => void summary.refetch()} />

  const { total, by_status, by_priority } = summary.data
  const stats = [
    { label: 'Total tickets', value: total, icon: Layers3, tone: 'total' },
    { label: 'Open', value: by_status.open, icon: CircleDot, tone: 'open' },
    { label: 'In progress', value: by_status.in_progress, icon: Clock3, tone: 'in_progress' },
    { label: 'Closed', value: by_status.closed, icon: CircleCheck, tone: 'closed' },
  ]
  return <>
    <section className="metrics" aria-label="Ticket counts">
      {stats.map(({ label, value, icon: Icon, tone }) => <article className="panel metric" key={tone}>
        <span className={`metric-icon ${tone}`}><Icon size={21} aria-hidden="true" /></span>
        <h2>{label}</h2><strong data-testid={`metric-${tone}`}>{value.toLocaleString()}</strong>
      </article>)}
    </section>
    <div className="distributions">
      <Distribution title="Status distribution" total={total} data={statusValues.map((key) => ({ key, label: statuses[key], value: by_status[key] }))} />
      <Distribution title="Priority distribution" total={total} data={[...priorityValues].reverse().map((key) => ({ key, label: priorities[key], value: by_priority[key] }))} />
    </div>
    <section className="panel dashboard-footer">
      <div><h2>Ticket workspace</h2><p>{total ? 'Search, filter, and manage support requests.' : 'No tickets yet. Create a ticket to start tracking support requests.'}</p></div>
      <button className="button secondary" onClick={browse}>Browse tickets <ArrowRight size={16} aria-hidden="true" /></button>
    </section>
  </>
}

function Distribution({ title, total, data }: {
  title: string; total: number; data: { key: string; label: string; value: number }[]
}) {
  return <section className="panel distribution">
    <h2>{title}</h2>
    <ul>{data.map(({ key, label, value }) => <li key={key}>
      <div className="distribution-label"><span><i className={key} aria-hidden="true" />{label}</span><strong>{value.toLocaleString()}</strong></div>
      <div className="bar-track" aria-hidden="true"><div className={key} style={{ width: `${total ? value / total * 100 : 0}%` }} /></div>
    </li>)}</ul>
  </section>
}
