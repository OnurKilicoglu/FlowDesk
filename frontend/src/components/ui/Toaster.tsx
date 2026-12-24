import { CircleAlert, CircleCheck, X } from 'lucide-react'
import { useSyncExternalStore } from 'react'
import { dismissToast, getToasts, subscribeToToasts } from './toast'
import { t } from '@/lib/i18n'

export function Toaster() {
  const messages = useSyncExternalStore(subscribeToToasts, getToasts)
  return (
    <div role="status" className="fixed inset-x-4 bottom-4 z-50 space-y-2 sm:left-auto sm:w-96">
      {messages.map(({ id, text, tone }) => (
        <div key={id} className="flex items-center gap-3 rounded-xl border border-line bg-surface py-2 pr-2 pl-4 shadow-lg">
          {tone === 'success' ? (
            <CircleCheck aria-hidden className="size-5 shrink-0 text-accent" />
          ) : (
            <CircleAlert aria-hidden className="size-5 shrink-0 text-danger" />
          )}
          <p className="flex-1 text-sm">{text}</p>
          <button
            type="button"
            aria-label={t('Dismiss')}
            onClick={() => dismissToast(id)}
            className="cursor-pointer rounded-md p-2 text-ink-muted hover:text-ink"
          >
            <X aria-hidden className="size-4" />
          </button>
        </div>
      ))}
    </div>
  )
}
