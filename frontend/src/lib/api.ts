import { z } from 'zod'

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

export async function request<T>(path: `/api/${string}`, schema: z.ZodType<T>, init: RequestInit = {}, token?: string): Promise<T> {
  const timeout = AbortSignal.timeout(10000)
  const signal = init.signal ? AbortSignal.any([init.signal, timeout]) : timeout
  try {
    const response = await fetch(base + path, {
      ...init, signal, redirect: 'error', credentials: 'omit',
      headers: {
        Accept: 'application/json, application/problem+json',
        ...(init.body && { 'Content-Type': 'application/json' }),
        ...(token && { Authorization: `Bearer ${token}` }),
      },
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
