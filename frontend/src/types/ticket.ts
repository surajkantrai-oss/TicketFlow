export type TicketStatus = 'open' | 'in_progress' | 'closed'
export type TicketPriority = 'low' | 'medium' | 'high'

export interface Ticket {
  id: string
  title: string
  description: string | null
  status: TicketStatus
  priority: TicketPriority
  created_at: string
  updated_at: string
}

export interface PagedResponse<T> {
  items: T[]
  page: number
  page_size: number
  total_count: number
  total_pages: number
}
