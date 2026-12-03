import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { AuthContext, signInRequest, type Session } from './session'

export function AuthenticationProvider({ children }: { children: ReactNode }) {
  const client = useQueryClient()
  const active = useRef<{ session: Session; controller: AbortController } | null>(null)
  const [session, setSession] = useState<Session | null>(null)
  const [message, setMessage] = useState('')

  const clear = useCallback((notice: string) => {
    active.current?.controller.abort()
    active.current = null
    client.getMutationCache().clear()
    setSession(null)
    setMessage(notice)
  }, [client])

  const expire = useCallback((expected: Session) => {
    if (active.current?.session === expected) clear('Your session ended. Sign in again to make changes.')
  }, [clear])

  useEffect(() => {
    if (!session) return
    const timer = window.setTimeout(() => expire(session), Math.max(0, Date.parse(session.expires_at) - Date.now()))
    return () => window.clearTimeout(timer)
  }, [session, expire])

  async function login(email: string, password: string, signal: AbortSignal) {
    const result = await signInRequest(email, password, signal)
    signal.throwIfAborted()
    if (Date.parse(result.expires_at) <= Date.now()) throw new ApiError('The session already expired. Try again.', 401)
    active.current?.controller.abort()
    const controller = new AbortController()
    const next = { ...result, signal: controller.signal }
    active.current = { session: next, controller }
    setSession(next)
    setMessage('')
    void client.invalidateQueries({ queryKey: ['tickets'] })
  }

  return <AuthContext.Provider value={{
    session, message, login, expire,
    logout: () => clear('Signed out. You are browsing as a guest.'),
    isCurrent: (expected) => active.current?.session === expected,
  }}>{children}</AuthContext.Provider>
}
