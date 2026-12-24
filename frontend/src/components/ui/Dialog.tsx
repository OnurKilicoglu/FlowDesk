import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { errorMessage } from '@/lib/api'
import { Button } from './Button'
import { FormError } from './TextField'

/** Native modal: the browser provides the focus trap, Escape and an inert background. */
export function Dialog({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null)
  const id = useId()

  useEffect(() => {
    const dialog = ref.current!
    dialog.showModal()
    return () => dialog.close()
  }, [])

  return (
    <dialog
      ref={ref}
      aria-labelledby={id}
      onCancel={(event) => {
        event.preventDefault()
        onClose()
      }}
      className="m-auto w-[min(30rem,calc(100vw-2rem))] rounded-xl border border-line bg-surface p-6 text-ink shadow-xl backdrop:bg-[#0a1428]/60"
    >
      <h2 id={id} className="mb-4 text-lg font-semibold break-words">
        {title}
      </h2>
      {children}
    </dialog>
  )
}

type ConfirmProps = {
  title: string
  confirmLabel: string
  children: ReactNode
  onConfirm: () => Promise<void>
  onClose: () => void
}

export function ConfirmDialog({ title, confirmLabel, children, onConfirm, onClose }: ConfirmProps) {
  const [busy, setBusy] = useState(false)
  const [failure, setFailure] = useState<string>()

  const confirm = async () => {
    setBusy(true)
    setFailure(undefined)
    try {
      await onConfirm()
      onClose()
    } catch (error) {
      setFailure(errorMessage(error))
      setBusy(false)
    }
  }

  return (
    <Dialog title={title} onClose={onClose}>
      <p className="mb-4 text-ink-muted">{children}</p>
      <FormError message={failure} />
      <div className="mt-6 flex flex-wrap justify-end gap-3">
        <Button variant="quiet" onClick={onClose}>
          Cancel
        </Button>
        <Button variant="danger" busy={busy} onClick={confirm}>
          {confirmLabel}
        </Button>
      </div>
    </Dialog>
  )
}
