import { z } from 'zod'
import type { PagedResponse, Ticket, TicketPriority, TicketStatus } from '../../types/ticket'
import { priorityValues, statusValues } from './labels'

export type CreateTicket = { title: string; description: string | null; priority: TicketPriority }
export type UpdateTicket = CreateTicket & { status: TicketStatus }
export type Filters = { status: TicketStatus | ''; search: string; page: number; pageSize: number }
export type Summary = { total: number; by_status: Record<TicketStatus, number>; by_priority: Record<TicketPriority, number> }

const count = z.number().int().nonnegative()
const instant = z.iso.datetime({ offset: true })
const ticketSchema = z.object({
  id: z.uuid(),
  title: z.string(),
  description: z.string().nullable(),
  status: z.enum(statusValues),
  priority: z.enum(priorityValues),
  created_at: instant,
  updated_at: instant,
}) satisfies z.ZodType<Ticket>
const listSchema = z.object({
  items: z.array(ticketSchema), page: count.min(1), page_size: count.min(1).max(100),
  total_count: count, total_pages: count,
}) satisfies z.ZodType<PagedResponse<Ticket>>
const summarySchema = z.object({
  total: count, by_status: z.record(z.enum(statusValues), count),
  by_priority: z.record(z.enum(priorityValues), count),
}) satisfies z.ZodType<Summary>

export class ApiError extends Error {
  readonly status: number
  readonly fields: Record<string, string>

  constructor(message: string, status: number, fields: Record<string, string> = {}) {
    super(message)
    this.status = status
    this.fields = fields
  }
}

function parseProblem(body: unknown) {
  const fields: Record<string, string> = Object.create(null)
  if (!body || typeof body !== 'object') return { message: '', fields }
  if ('errors' in body && body.errors && typeof body.errors === 'object') {
    for (const [key, messages] of Object.entries(body.errors)) {
      if (Array.isArray(messages)) {
        const message = messages.find((value: unknown): value is string => typeof value === 'string')
        if (message) fields[key.replace(/^\$\./, '').toLowerCase()] = message
      }
    }
  }
  const detail = 'detail' in body && typeof body.detail === 'string' ? body.detail : ''
  const title = 'title' in body && typeof body.title === 'string' ? body.title : ''
  return { message: detail || title, fields }
}

const base = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '')

async function request<T>(path: string, schema: z.ZodType<T>, init: RequestInit = {}): Promise<T> {
  const timeout = AbortSignal.timeout(10000)
  const signal = init.signal ? AbortSignal.any([init.signal, timeout]) : timeout
  try {
    const response = await fetch(base + '/api/tickets' + path, {
      ...init, signal,
      headers: { Accept: 'application/json, application/problem+json', ...(init.body && { 'Content-Type': 'application/json' }) },
    })
    if (!response.ok) {
      // Proxy errors can have an empty or non-JSON body.
      const body: unknown = response.headers.get('content-type')?.includes('json')
        ? await response.json().catch(() => null)
        : null
      const { message, fields } = parseProblem(body)
      throw new ApiError(response.status >= 500
        ? 'The ticket service is unavailable. Please try again.'
        : message || `Request failed (HTTP ${response.status}).`, response.status, fields)
    }
    const body: unknown = response.status === 204 ? undefined : await response.json()
    const parsed = schema.safeParse(body)
    if (!parsed.success) throw new ApiError('The ticket service returned an invalid response.', response.status)
    return parsed.data
  } catch (error) {
    if (init.signal?.aborted || error instanceof ApiError) throw error
    if (timeout.aborted) throw new ApiError('The request timed out. Please try again.', 0)
    if (error instanceof SyntaxError) throw new ApiError('The ticket service returned an invalid response.', 0)
    throw new ApiError('Could not reach the ticket service. Check your connection and try again.', 0)
  }
}

export const ticketKeys = {
  lists: ['tickets', 'list'] as const,
  list: (filters: Filters) => ['tickets', 'list', filters] as const,
  detail: (id: string) => ['tickets', 'detail', id] as const,
  summary: ['tickets', 'summary'] as const,
}

export const tickets = {
  list(filters: Filters, signal: AbortSignal) {
    const params = new URLSearchParams({ page: String(filters.page), page_size: String(filters.pageSize) })
    if (filters.status) params.set('status', filters.status)
    if (filters.search) params.set('search', filters.search)
    return request('?' + params, listSchema, { signal })
  },
  summary: (signal: AbortSignal) => request('/summary', summarySchema, { signal }),
  detail: (id: string, signal?: AbortSignal) => request('/' + encodeURIComponent(id), ticketSchema, { signal }),
  create: (body: CreateTicket) => request('', ticketSchema, { method: 'POST', body: JSON.stringify(body) }),
  update: (id: string, body: UpdateTicket) => request('/' + encodeURIComponent(id), ticketSchema, { method: 'PUT', body: JSON.stringify(body) }),
  remove: (id: string) => request('/' + encodeURIComponent(id), z.undefined(), { method: 'DELETE' }),
}
