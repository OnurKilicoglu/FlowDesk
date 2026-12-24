import { t } from '@/lib/i18n'
import { Button } from './Button'

type Props = { page: number; pageSize: number; total: number; onChange: (page: number) => void }

export function Pagination({ page, pageSize, total, onChange }: Props) {
  const pages = Math.max(1, Math.ceil(total / pageSize))
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 text-sm text-ink-muted">
      <p>{t('{count} total', { count: total })}</p>
      {pages > 1 && (
        <div className="flex items-center gap-2">
          <Button variant="quiet" disabled={page <= 1} onClick={() => onChange(page - 1)}>
            {t('Previous')}
          </Button>
          <span aria-live="polite">{t('Page {page} of {pages}', { page, pages })}</span>
          <Button variant="quiet" disabled={page >= pages} onClick={() => onChange(page + 1)}>
            {t('Next')}
          </Button>
        </div>
      )}
    </div>
  )
}
