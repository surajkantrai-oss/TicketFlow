import { useRef, useState } from 'react'
import { ChevronRight, CircleCheck, CircleDot, Clock3, LayoutDashboard, Menu, Plus, Ticket as TicketIcon } from 'lucide-react'
import { Dialog } from './components/Ui'
import { Dashboard } from './features/tickets/Dashboard'
import { TicketDialog } from './features/tickets/TicketDialog'
import { TicketList } from './features/tickets/TicketList'
import type { TicketStatus } from './types/ticket'
import { LoginScreen } from './features/auth/LoginScreen'
import { useAuth, type Session } from './features/auth/session'

type View = 'overview' | 'tickets'
type Selection = { id: string | null; session: Session | null } | null

const navigation = [
  { label: 'Overview', view: 'overview', status: '', icon: LayoutDashboard },
  { label: 'All tickets', view: 'tickets', status: '', icon: TicketIcon },
  { label: 'Open tickets', view: 'tickets', status: 'open', icon: CircleDot },
  { label: 'In-progress tickets', view: 'tickets', status: 'in_progress', icon: Clock3 },
  { label: 'Closed tickets', view: 'tickets', status: 'closed', icon: CircleCheck },
] as const

function Navigation({ view, status, navigate }: {
  view: View; status: TicketStatus | ''; navigate: (view: View, status: TicketStatus | '') => void
}) {
  return <nav aria-label="Workspace">
    {navigation.map(({ label, view: dest, status: filter, icon: Icon }) => {
      const active = dest === view && filter === status
      return <button key={label} aria-current={active ? 'page' : undefined} onClick={() => navigate(dest, filter)}>
        <Icon size={18} aria-hidden="true" />{label}
      </button>
    })}
  </nav>
}

function Brand() {
  return <div className="brand"><span><TicketIcon size={22} aria-hidden="true" /></span><strong>TicketFlow</strong></div>
}

export default function App() {
  const [view, setView] = useState<View>('overview')
  const [status, setStatus] = useState<TicketStatus | ''>('')
  const [drawer, setDrawer] = useState(false)
  const [dialog, setDialog] = useState<Selection>(null)
  const [notice, setNotice] = useState('')
  const [showLogin, setShowLogin] = useState(false)
  const { session, message, logout } = useAuth()
  const heading = useRef<HTMLHeadingElement>(null)

  function navigate(next: View, filter: TicketStatus | '') {
    setView(next)
    setStatus(filter)
    setDrawer(false)
    requestAnimationFrame(() => heading.current?.focus())
  }

  function openLogin() {
    setDialog(null)
    setNotice('')
    setShowLogin(true)
  }

  if (showLogin) return <LoginScreen close={() => {
    setShowLogin(false)
    requestAnimationFrame(() => heading.current?.focus())
  }} />

  return <div className="app-shell">
    <a className="skip-link" href="#main-heading">Skip to content</a>
    <aside className="sidebar">
      <Brand />
      <div className="nav-label">Workspace</div>
      <Navigation view={view} status={status} navigate={navigate} />
    </aside>
    <div className="workspace">
      <header className="topbar">
        <div className="mobile-brand"><button className="icon-button" aria-label="Open navigation" onClick={() => setDrawer(true)}><Menu size={22} /></button><Brand /></div>
        <div className="breadcrumb" aria-label="Current location"><span>Workspace</span><ChevronRight size={14} aria-hidden="true" /><strong>{view === 'overview' ? 'Overview' : 'Tickets'}</strong></div>
        <div className="workspace-account">
          <span>{session?.user.display_name ?? 'Guest · Read only'}</span>
          {session
            ? <button className="button secondary" onClick={() => { setDialog(null); setNotice(''); logout() }}>Sign out</button>
            : <button className="button secondary" onClick={openLogin}>Sign in</button>}
        </div>
      </header>
      <main className="content">
        <header className="page-header">
          <div><h1 id="main-heading" ref={heading} tabIndex={-1}>{view === 'overview' ? 'Support overview' : 'Tickets'}</h1>
            <p>{view === 'overview' ? 'Track support volume and ticket status.' : 'Search and manage support requests. Dates use your local time.'}</p></div>
          {session && <button className="button primary" onClick={() => { setNotice(''); setDialog({ id: null, session }) }}><Plus size={18} aria-hidden="true" />New ticket</button>}
        </header>
        <div role="status" className={notice || message ? 'notice' : 'sr-only'}>{notice || message}</div>
        {view === 'overview' ? <Dashboard browse={() => navigate('tickets', '')} />
          : <TicketList status={status} setStatus={setStatus} open={(id) => { setNotice(''); setDialog({ id, session }) }} />}
      </main>
    </div>
    {drawer && <Dialog title="Workspace navigation" close={() => setDrawer(false)}>
      <div className="mobile-nav dialog-body"><Navigation view={view} status={status} navigate={navigate} /></div>
    </Dialog>}
    {dialog && dialog.session === session && <TicketDialog id={dialog.id} signIn={openLogin} close={() => setDialog(null)} complete={(message, goToList) => {
      setNotice(message)
      if (goToList && view === 'overview') navigate('tickets', '')
    }} />}
  </div>
}
