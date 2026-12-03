import type { TicketPriority, TicketStatus } from '../../types/ticket'

import { priorities, statuses } from './labels'

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })
export function LocalDate({ value }: { value: string }) {
  return <time dateTime={value} title={value}>{dateFormat.format(new Date(value))}</time>
}

export function Status({ value }: { value: TicketStatus }) {
  return <span className={`badge ${value}`}><i aria-hidden="true" />{statuses[value]}</span>
}
export function Priority({ value }: { value: TicketPriority }) {
  return <span className={`badge ${value}`}><i aria-hidden="true" />{priorities[value]}</span>
}
