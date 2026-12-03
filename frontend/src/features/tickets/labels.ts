import type { TicketPriority, TicketStatus } from '../../types/ticket'

export const statuses = { open: 'Open', in_progress: 'In progress', closed: 'Closed' } satisfies Record<TicketStatus, string>
export const priorities = { low: 'Low', medium: 'Medium', high: 'High' } satisfies Record<TicketPriority, string>
export const statusValues = ['open', 'in_progress', 'closed'] as const
export const priorityValues = ['low', 'medium', 'high'] as const
