import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Dialog, ErrorState, Loading } from '../../components/Ui'
import type { Ticket, TicketStatus } from '../../types/ticket'
import { ApiError, ticketKeys, tickets, type CreateTicket, type UpdateTicket } from './api'
import { LocalDate, Priority, Status } from './presentation'
import { priorities, priorityValues, statuses, statusValues } from './labels'
import { useAuth, type Session } from '../auth/session'

const schema = z.object({
  title: z.string().max(120, 'Use 120 characters or fewer.').trim().min(1, 'Enter a title.'),
  description: z.string(),
  priority: z.enum(priorityValues),
  status: z.enum(statusValues),
})

type FormValues = z.input<typeof schema>
type Action = { type: 'create'; body: CreateTicket }
  | { type: 'edit'; id: string; body: UpdateTicket }
  | { type: 'status'; id: string; status: TicketStatus }
  | { type: 'delete'; id: string }

async function save(action: Action, { access_token, signal }: Session) {
  switch (action.type) {
    case 'create': return tickets.create(action.body, access_token, signal)
    case 'edit': return tickets.update(action.id, action.body, access_token, signal)
    case 'delete': return tickets.remove(action.id, access_token, signal)
    case 'status': {
      // Read current editable fields before issuing the full replacement.
      const { title, description, priority } = await tickets.detail(action.id, signal)
      return tickets.update(action.id, { title, description, priority, status: action.status }, access_token, signal)
    }
  }
}

function describeError(error: Error) {
  return error instanceof ApiError && error.status === 404 ? 'This ticket no longer exists.' : error.message
}

export function TicketDialog({ id, close, complete, signIn }: {
  id: string | null; close: () => void; complete: (message: string, navigate: boolean) => void; signIn: () => void
}) {
  const { session, expire, isCurrent } = useAuth()
  const [mode, setMode] = useState<'details' | 'edit' | 'delete'>('details')
  const writeInFlight = useRef(false)
  const client = useQueryClient()
  const detail = useQuery({
    queryKey: ticketKeys.detail(id ?? ''),
    queryFn: ({ signal }) => tickets.detail(id ?? '', signal),
    enabled: id !== null,
  })

  async function run(action: Action) {
    if (writeInFlight.current) return
    writeInFlight.current = true
    try {
      return await mutation.mutateAsync(action)
    } finally {
      writeInFlight.current = false
    }
  }

  function runButtonAction(action: Action) {
    // Mutation state renders the error for button actions. Forms map errors to fields.
    void run(action).catch(() => undefined)
  }

  const mutation = useMutation({
    mutationFn: (action: Action) => {
      if (!session || !isCurrent(session)) throw new ApiError('Sign in to make changes.', 401)
      return save(action, session)
    },
    onError: (error) => {
      if (session && error instanceof ApiError && error.status === 401) expire(session)
    },
    onSuccess: async (ticket, action) => {
      if (!session || !isCurrent(session)) return
      if (ticket) client.setQueryData(ticketKeys.detail(ticket.id), ticket)
      if (action.type === 'delete') client.removeQueries({ queryKey: ticketKeys.detail(action.id), exact: true })
      else if (action.type !== 'create') void client.invalidateQueries({ queryKey: ticketKeys.detail(action.id), exact: true })
      await Promise.all([
        client.invalidateQueries({ queryKey: ticketKeys.lists }),
        client.invalidateQueries({ queryKey: ticketKeys.summary }),
      ])
      if (!isCurrent(session)) return
      const messages = { create: 'Ticket created.', edit: 'Ticket updated.', status: 'Status updated.', delete: 'Ticket deleted.' }
      if (action.type === 'status') complete(messages.status, false)
      else {
        close()
        complete(messages[action.type], action.type === 'create')
      }
    },
  })

  const switchMode = (next: typeof mode) => { mutation.reset(); setMode(next) }
  const ticket = detail.data
  const heading = id === null ? 'New ticket' : mode === 'edit' ? 'Edit ticket' : mode === 'delete' ? 'Delete ticket' : 'Ticket details'

  return <Dialog title={heading} close={close} busy={mutation.isPending}>
    {id === null ? <TicketForm busy={mutation.isPending} submit={(body) => run({ type: 'create', body: { title: body.title, description: body.description, priority: body.priority } })} close={close} />
      : detail.isPending ? <Loading label="Loading ticket…" />
      : detail.isError || !ticket ? <ErrorState message={detail.error ? describeError(detail.error) : 'This ticket no longer exists.'}
          retry={detail.error instanceof ApiError && detail.error.status === 404 ? undefined : () => void detail.refetch()} />
      : mode === 'edit' ? <TicketForm busy={mutation.isPending} ticket={ticket} submit={(body) => run({ type: 'edit', id, body })} close={() => switchMode('details')} />
      : mode === 'delete' ? <div className="dialog-body">
          <p>Delete <strong>{ticket.title}</strong>? This action permanently removes the ticket.</p>
          {mutation.isError && <ErrorState message={describeError(mutation.error)} />}
          <div className="dialog-actions"><button data-dialog-focus className="button secondary" disabled={mutation.isPending} onClick={() => switchMode('details')}>Cancel</button>
            <button className="button danger" disabled={mutation.isPending} onClick={() => runButtonAction({ type: 'delete', id })}>
              {mutation.isPending ? 'Deleting…' : 'Delete ticket'}
            </button></div>
        </div>
      : <TicketDetails ticket={ticket} canEdit={!!session} signIn={signIn} busy={mutation.isPending} error={mutation.error}
          notice={mutation.isSuccess ? 'Status updated.' : ''}
          changeStatus={(status) => runButtonAction({ type: 'status', id, status })}
          edit={() => switchMode('edit')} remove={() => switchMode('delete')} />}
  </Dialog>
}

function TicketForm({ ticket, busy, submit, close }: {
  ticket?: Ticket; busy: boolean; submit: (body: UpdateTicket) => Promise<Ticket | void>; close: () => void
}) {
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<FormValues>({
    defaultValues: {
      title: ticket?.title ?? '', description: ticket?.description ?? '',
      priority: ticket?.priority ?? 'medium', status: ticket?.status ?? 'open',
    },
  })
  const saving = isSubmitting || busy

  async function onSubmit(values: FormValues) {
    const parsed = schema.safeParse(values)
    if (!parsed.success) {
      for (const field of ['title', 'description', 'priority', 'status'] as const) {
        const issue = parsed.error.issues.find(({ path }) => path[0] === field)
        if (issue) setError(field, { message: issue.message }, { shouldFocus: field === 'title' })
      }
      return
    }
    try {
      await submit({ ...parsed.data, description: parsed.data.description || null })
    } catch (error) {
      if (error instanceof ApiError) {
        for (const field of ['title', 'description', 'priority', 'status'] as const) {
          if (error.fields[field]) setError(field, { message: error.fields[field] })
        }
      }
      setError('root', { message: error instanceof Error ? describeError(error) : 'Could not save this ticket.' })
    }
  }

  return <form className="dialog-body ticket-form" noValidate onSubmit={handleSubmit(onSubmit)}>
    <label>Title<input data-dialog-focus required maxLength={120} {...register('title')} aria-invalid={!!errors.title} aria-describedby={errors.title ? 'title-error' : undefined} />
      {errors.title && <span id="title-error" role="alert" className="field-error">{errors.title.message}</span>}</label>
    <label>Description<textarea rows={4} {...register('description')} aria-invalid={!!errors.description} aria-describedby={errors.description ? 'description-error' : undefined} />
      {errors.description && <span id="description-error" role="alert" className="field-error">{errors.description.message}</span>}</label>
    <label>Priority<select {...register('priority')} aria-invalid={!!errors.priority} aria-describedby={errors.priority ? 'priority-error' : undefined}>
      {priorityValues.map((value) => <option value={value} key={value}>{priorities[value]}</option>)}</select>
      {errors.priority && <span id="priority-error" role="alert" className="field-error">{errors.priority.message}</span>}</label>
    {ticket && <label>Status<select {...register('status')} aria-invalid={!!errors.status} aria-describedby={errors.status ? 'status-error' : undefined}>
      {statusValues.map((value) => <option value={value} key={value}>{statuses[value]}</option>)}</select>
      {errors.status && <span id="status-error" role="alert" className="field-error">{errors.status.message}</span>}</label>}
    {errors.root?.message && <ErrorState message={errors.root.message} />}
    <div className="dialog-actions"><button type="button" className="button secondary" disabled={saving} onClick={close}>Cancel</button>
      <button className="button primary" disabled={saving}>{saving ? 'Saving…' : ticket ? 'Save changes' : 'Create ticket'}</button></div>
  </form>
}

function TicketDetails({ ticket, canEdit, signIn, busy, error, notice, changeStatus, edit, remove }: {
  ticket: Ticket; busy: boolean; error: Error | null; notice: string; changeStatus: (status: TicketStatus) => void;
  edit: () => void; remove: () => void; signIn: () => void; canEdit: boolean
}) {
  const [selection, setSelection] = useState<{ original: TicketStatus; value: TicketStatus }>({ original: ticket.status, value: ticket.status })
  const next = selection.original === ticket.status ? selection.value : ticket.status
  return <div className="dialog-body">
    <h3 className="detail-title">{ticket.title}</h3>
    <div className="badge-row"><Status value={ticket.status} /><Priority value={ticket.priority} /></div>
    <dl className="detail-metadata">
      <div><dt>Ticket ID</dt><dd><code>{ticket.id}</code></dd></div>
      <div><dt>Created (local time)</dt><dd><LocalDate value={ticket.created_at} /></dd></div>
      <div><dt>Updated (local time)</dt><dd><LocalDate value={ticket.updated_at} /></dd></div>
      <div><dt>Description</dt><dd className="description">{ticket.description || 'No description provided.'}</dd></div>
    </dl>
    {canEdit ? <><div className="status-action">
      <label>Change status<select disabled={busy} value={next} onChange={(e) => setSelection({ original: ticket.status, value: e.target.value as TicketStatus })}>
        {statusValues.map((value) => <option key={value} value={value}>{statuses[value]}</option>)}</select></label>
      <button className="button primary" disabled={busy || next === ticket.status} onClick={() => changeStatus(next)}>
        {busy ? 'Updating…' : 'Update status'}
      </button>
    </div>
    {error && <ErrorState message={describeError(error)} />}
    <div className={notice ? 'notice' : 'sr-only'} role="status">{notice}</div>
    <div className="dialog-actions"><button className="button secondary" disabled={busy} onClick={edit}>Edit ticket</button>
      <button className="button danger-outline" disabled={busy} onClick={remove}>Delete ticket</button></div></>
      : <div className="dialog-actions"><button className="button secondary" onClick={signIn}>Sign in to edit</button></div>}
  </div>
}
