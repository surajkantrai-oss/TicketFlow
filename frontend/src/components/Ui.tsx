import { useEffect, useRef, type ReactNode } from 'react'
import { AlertCircle, X } from 'lucide-react'

export function Dialog({ title, children, close, busy = false }: {
  title: string; children: ReactNode; close: () => void; busy?: boolean
}) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const dialog = ref.current
    const trigger = document.activeElement
    dialog?.showModal()
    return () => {
      dialog?.close()
      if (trigger instanceof HTMLElement && trigger.isConnected) trigger.focus()
      else document.querySelector<HTMLElement>('#main-heading')?.focus()
    }
  }, [])
  useEffect(() => {
    ref.current?.querySelector<HTMLElement>('[data-dialog-focus]')?.focus()
  }, [title])

  return <dialog ref={ref} aria-labelledby="dialog-title" onCancel={(event) => {
    event.preventDefault()
    if (!busy) close()
  }}>
    <div className="dialog-head">
      <h2 id="dialog-title">{title}</h2>
      <button className="icon-button" aria-label="Close dialog" disabled={busy} onClick={close}><X size={20} /></button>
    </div>
    {children}
  </dialog>
}

export function ErrorState({ message, retry }: { message: string; retry?: () => void }) {
  return <div className="error-box" role="alert">
    <AlertCircle size={18} aria-hidden="true" />
    <span>{message}</span>
    {retry && <button className="button secondary" onClick={retry}>Retry</button>}
  </div>
}

export function Loading({ label }: { label: string }) {
  return <div className="loading" role="status">
    <span>{label}</span>
    <div className="skeleton" aria-hidden="true" />
  </div>
}
