import { z } from 'zod'
import { request } from '../../lib/api'
export { ApiError } from '../../lib/api'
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
    return request(`/api/tickets?${params}`, listSchema, { signal })
  },
  summary: (signal: AbortSignal) => request('/api/tickets/summary', summarySchema, { signal }),
  detail: (id: string, signal?: AbortSignal) => request(`/api/tickets/${encodeURIComponent(id)}`, ticketSchema, { signal }),
  create: (body: CreateTicket, token: string, signal: AbortSignal) =>
    request('/api/tickets', ticketSchema, { method: 'POST', body: JSON.stringify(body), signal }, token),
  update: (id: string, body: UpdateTicket, token: string, signal: AbortSignal) => request(`/api/tickets/${encodeURIComponent(id)}`, ticketSchema, { method: 'PUT', body: JSON.stringify(body), signal }, token),
  remove: (id: string, token: string, signal: AbortSignal) => request(`/api/tickets/${encodeURIComponent(id)}`, z.undefined(), { method: 'DELETE', signal }, token),
}
