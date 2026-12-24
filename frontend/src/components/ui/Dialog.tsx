import { X } from 'lucide-react'
import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { errorMessage } from '@/lib/api'
import { Button } from './Button'
import { FormError } from './TextField'
import { t } from '@/lib/i18n'

/** Native modal: the browser provides the focus trap, Escape and an inert background. */
const shapes = {
  modal: 'm-auto w-[min(34rem,calc(100vw-2rem))] rounded-xl border',
  drawer: 'my-0 mr-0 ml-auto h-dvh max-h-none w-[min(38rem,100vw)] max-w-none border-l',
}

type DialogProps = { title: string; onClose: () => void; children: ReactNode; shape?: keyof typeof shapes }

export function Dialog({ title, onClose, children, shape = 'modal' }: DialogProps) {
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
      className={`border-line bg-surface p-6 text-ink shadow-xl backdrop:bg-[#0a1428]/60 ${shapes[shape]}`}
    >
      <div className="mb-4 flex items-start justify-between gap-4">
        <h2 id={id} className="min-w-0 pt-1 text-lg font-semibold break-words">
          {title}
        </h2>
        <button
          type="button"
          aria-label={t('Close window')}
          onClick={onClose}
          className="-mt-1 -mr-2 cursor-pointer rounded-md p-2 text-ink-muted hover:text-ink"
        >
          <X aria-hidden className="size-5" />
        </button>
      </div>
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
          {t('Cancel')}
        </Button>
        <Button variant="danger" busy={busy} onClick={confirm}>
          {confirmLabel}
        </Button>
      </div>
    </Dialog>
  )
}
