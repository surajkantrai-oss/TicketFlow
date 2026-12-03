import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { ChevronLeft, ChevronRight, Inbox, Search } from 'lucide-react'
import { ErrorState, Loading } from '../../components/Ui'
import type { Ticket, TicketStatus } from '../../types/ticket'
import { ticketKeys, tickets } from './api'
import { LocalDate, Priority, Status } from './presentation'
import { statuses, statusValues } from './labels'

export function TicketList({ status, setStatus, open }: {
  status: TicketStatus | ''; setStatus: (value: TicketStatus | '') => void; open: (id: string) => void
}) {
  const [draft, setDraft] = useState('')
  const [search, setSearch] = useState('')
  const [paging, setPaging] = useState({ status, page: 1, pageSize: 20 })
  const page = paging.status === status ? paging.page : 1
  const { pageSize } = paging
  if (paging.status !== status) setPaging({ status, page: 1, pageSize })

  useEffect(() => {
    const timer = setTimeout(() => {
      const term = draft.trim()
      if (term !== search) {
        setSearch(term)
        setPaging((current) => ({ ...current, page: 1 }))
      }
    }, 300)
    return () => clearTimeout(timer)
  }, [draft, search])

  const filters = { status, search, page, pageSize }
  const query = useQuery({ queryKey: ticketKeys.list(filters), queryFn: ({ signal }) => tickets.list(filters, signal) })
  const totalPages = query.data?.total_pages

  if (totalPages !== undefined && page > Math.max(totalPages, 1)) {
    setPaging({ status, page: Math.max(totalPages, 1), pageSize })
  }

  const changePage = (next: number) => setPaging({ status, page: next, pageSize })
  function changeStatus(next: TicketStatus | '') {
    setPaging({ status: next, page: 1, pageSize })
    setStatus(next)
  }

  return <section className="panel list-panel" aria-label="Ticket list">
    <div className="list-tools">
      <label className="search-label"><span>Search titles</span><span className="search-control"><Search size={17} aria-hidden="true" />
        <input type="search" placeholder="Search by title" maxLength={120} value={draft} onChange={(e) => setDraft(e.target.value)} />
      </span></label>
      <label>Status<select value={status} onChange={(e) => changeStatus(e.target.value as TicketStatus | '')}>
        <option value="">All statuses</option>
        {statusValues.map((value) => <option key={value} value={value}>{statuses[value]}</option>)}
      </select></label>
      <label>Rows per page<select value={pageSize} onChange={(e) => setPaging({ status, page: 1, pageSize: Number(e.target.value) })}>
        {[5, 10, 20, 50, 100].map((size) => <option key={size}>{size}</option>)}
      </select></label>
    </div>
    {query.isPending ? <Loading label="Loading tickets…" /> : query.isError
      ? <ErrorState message={query.error.message} retry={() => void query.refetch()} />
      : <>
        {query.data.items.length ? <TicketRows items={query.data.items} open={open} /> : <div className="empty">
          <Inbox size={26} aria-hidden="true" />
          <h2>{search ? 'No matching tickets' : status ? `No ${statuses[status].toLowerCase()} tickets` : 'No tickets yet'}</h2>
          <p>{search ? 'Try a different title or change the status filter.' : status ? 'Choose another status to see more tickets.' : 'Use New ticket to add a support request.'}</p>
        </div>}
        <footer className="list-footer">
          <span role="status">{query.data.total_count.toLocaleString()} matching {query.data.total_count === 1 ? 'ticket' : 'tickets'}</span>
          <div className="pager">
            <button className="icon-button" aria-label="Previous page" disabled={page <= 1} onClick={() => changePage(page - 1)}><ChevronLeft size={20} /></button>
            <span>{query.data.total_pages ? `Page ${page} of ${query.data.total_pages}` : 'No pages'}</span>
            <button className="icon-button" aria-label="Next page" disabled={page >= query.data.total_pages} onClick={() => changePage(page + 1)}><ChevronRight size={20} /></button>
          </div>
        </footer>
      </>}
  </section>
}

function TicketRows({ items, open }: { items: Ticket[]; open: (id: string) => void }) {
  return <>
    <table className="ticket-table">
      <caption className="sr-only">Support tickets. Dates are shown in your local time.</caption>
      <thead><tr><th scope="col">Ticket ID</th><th scope="col">Title</th><th scope="col">Status</th><th scope="col">Priority</th><th scope="col">Created</th><th scope="col">Updated</th><th scope="col">Actions</th></tr></thead>
      <tbody>{items.map((ticket) => <tr key={ticket.id}>
        <td><code title={ticket.id}>{ticket.id.slice(-8)}</code></td><td className="ticket-title">{ticket.title}</td>
        <td><Status value={ticket.status} /></td><td><Priority value={ticket.priority} /></td>
        <td><LocalDate value={ticket.created_at} /></td><td><LocalDate value={ticket.updated_at} /></td>
        <td><button className="button secondary small" aria-label={`View ${ticket.title}`} onClick={() => open(ticket.id)}>View</button></td>
      </tr>)}</tbody>
    </table>
    <ul className="ticket-cards">{items.map((ticket) => <li key={ticket.id}>
      <code title={ticket.id}>{ticket.id.slice(-8)}</code>
      <h2>{ticket.title}</h2>
      <div className="badge-row"><Status value={ticket.status} /><Priority value={ticket.priority} /></div>
      <p>Created <LocalDate value={ticket.created_at} /></p>
      <button className="button secondary" aria-label={`View ${ticket.title}`} onClick={() => open(ticket.id)}>View ticket</button>
    </li>)}</ul>
  </>
}
