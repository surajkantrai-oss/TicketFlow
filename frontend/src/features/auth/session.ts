import { createContext, useContext } from 'react'
import { z } from 'zod'
import { request } from '../../lib/api'

const userSchema = z.object({ id: z.uuid(), email: z.string(), display_name: z.string() })
const loginSchema = z.object({
  access_token: z.string().min(1),
  token_type: z.literal('Bearer'),
  expires_at: z.iso.datetime({ offset: true }),
  user: userSchema,
})

export type Session = z.infer<typeof loginSchema> & { signal: AbortSignal }

export const signInRequest = (email: string, password: string, signal: AbortSignal) =>
  request('/api/auth/login', loginSchema, { method: 'POST', body: JSON.stringify({ email, password }), signal })

type AuthState = {
  session: Session | null
  message: string
  login: (email: string, password: string, signal: AbortSignal) => Promise<void>
  logout: () => void
  expire: (session: Session) => void
  isCurrent: (session: Session) => boolean
}

export const AuthContext = createContext<AuthState | null>(null)

export function useAuth() {
  const auth = useContext(AuthContext)
  if (!auth) throw new Error('AuthenticationProvider is required.')
  return auth
}
