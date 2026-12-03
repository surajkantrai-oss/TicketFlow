import { useEffect, useRef, useState } from 'react'
import { Eye, EyeOff, Ticket as TicketIcon } from 'lucide-react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { useAuth } from './session'

const schema = z.object({
  email: z.string().trim().min(1, 'Enter your email.').max(254).pipe(z.email('Enter a valid email address.')),
  password: z.string().min(1, 'Enter your password.').max(128),
})

export function LoginScreen({ close }: { close: () => void }) {
  const { login } = useAuth()
  const [show, setShow] = useState(false)
  const pending = useRef<AbortController>(null)
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<z.input<typeof schema>>()
  useEffect(() => () => pending.current?.abort(), [])

  async function submit(values: z.input<typeof schema>) {
    if (pending.current) return
    const parsed = schema.safeParse(values)
    if (!parsed.success) {
      for (const field of ['email', 'password'] as const) {
        const issue = parsed.error.issues.find((item) => item.path[0] === field)
        if (issue) setError(field, { message: issue.message }, { shouldFocus: true })
      }
      return
    }
    const controller = new AbortController()
    pending.current = controller
    try {
      await login(parsed.data.email, parsed.data.password, controller.signal)
      close()
    } catch (error) {
      if (!controller.signal.aborted)
        setError('root', { message: error instanceof Error ? error.message : 'Sign in failed. Try again.' })
    } finally {
      if (pending.current === controller) pending.current = null
    }
  }

  return <main className="login-screen">
    <aside className="login-brand">
      <div className="brand"><span><TicketIcon size={22} aria-hidden="true" /></span><strong>TicketFlow</strong></div>
      <p>Support workspace</p>
    </aside>
    <section className="login-panel">
      <form className="ticket-form" noValidate onSubmit={(event) => void handleSubmit(submit)(event)}>
        <header><h1>Sign in</h1><p>Sign in to create, update, and delete tickets.</p></header>
        <label>Email
          <input autoFocus type="email" autoComplete="username" maxLength={254} required {...register('email')}
            aria-invalid={!!errors.email} aria-describedby={errors.email ? 'login-email-error' : undefined} />
          {errors.email && <span id="login-email-error" className="field-error" role="alert">{errors.email.message}</span>}
        </label>
        <div className="login-password">
          <label htmlFor="login-password">Password</label>
          <div className="password-input">
            <input id="login-password" type={show ? 'text' : 'password'} autoComplete="current-password" maxLength={128}
              required {...register('password')} aria-invalid={!!errors.password}
              aria-describedby={errors.password ? 'login-password-error' : undefined} />
            <button type="button" className="icon-button" aria-label={show ? 'Hide password' : 'Show password'} onClick={() => setShow(!show)}>
              {show ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
            </button>
          </div>
          {errors.password && <span id="login-password-error" className="field-error" role="alert">{errors.password.message}</span>}
        </div>
        {errors.root && <p className="error-box" role="alert">{errors.root.message}</p>}
        <button className="button primary" disabled={isSubmitting}>{isSubmitting ? 'Signing in…' : 'Sign in'}</button>
        <button type="button" className="button secondary" onClick={() => { pending.current?.abort(); close() }}>Continue as guest</button>
      </form>
    </section>
  </main>
}
