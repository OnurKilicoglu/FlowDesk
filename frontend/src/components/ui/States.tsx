import type { ReactNode } from 'react'
import { Button } from './Button'
import { t } from '@/lib/i18n'

export function RowsSkeleton({ rows = 3 }: { rows?: number }) {
  return (
    <div role="status" aria-label={t('Loading')} className="space-y-3 motion-safe:animate-pulse">
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="h-16 rounded-xl bg-line" />
      ))}
    </div>
  )
}

export function PageSkeleton() {
  return (
    <div className="max-w-5xl space-y-6">
      <div className="h-8 w-48 rounded-md bg-line motion-safe:animate-pulse" />
      <RowsSkeleton />
    </div>
  )
}

export function EmptyState({ children }: { children: ReactNode }) {
  return <p className="rounded-xl border border-dashed border-line px-5 py-10 text-center text-ink-muted">{children}</p>
}

export function LoadFailed({ onRetry }: { onRetry: () => unknown }) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-4 rounded-xl border border-line bg-surface p-5">
      <p>{t('This could not be loaded.')}</p>
      <Button onClick={() => onRetry()}>{t('Try again')}</Button>
    </div>
  )
}
