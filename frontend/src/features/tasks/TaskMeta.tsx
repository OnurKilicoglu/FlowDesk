import { CalendarClock, MessageSquare } from 'lucide-react'
import { formatDay, localToday } from '@/lib/format'
import { t } from '@/lib/i18n'
import { isOverdue, type Task } from './api'

/** The due date; overdue is written out, not only coloured. */
export function DueDate({ task }: { task: Task }) {
  if (!task.dueDate) return null
  const overdue = isOverdue(task, localToday())
  return (
    <span className={`inline-flex items-center gap-1 text-xs whitespace-nowrap ${overdue ? 'font-semibold text-danger' : 'text-ink-muted'}`}>
      <CalendarClock aria-hidden className="size-3.5" />
      {overdue && `${t('Overdue')}, `}
      {formatDay(task.dueDate)}
    </span>
  )
}

export function CommentCount({ count }: { count: number }) {
  if (count === 0) return null
  return (
    <span aria-label={t('{count} comments', { count })} role="img" className="inline-flex items-center gap-1 text-xs text-ink-muted">
      <MessageSquare aria-hidden className="size-3.5" />
      {count}
    </span>
  )
}

export function Labels({ labels }: { labels: string[] }) {
  if (labels.length === 0) return null
  return (
    <ul aria-label={t('Labels')} className="flex flex-wrap gap-1">
      {labels.map((label) => (
        <li key={label} className="max-w-full truncate rounded border border-line px-1.5 py-0.5 text-xs text-ink-muted">
          {label}
        </li>
      ))}
    </ul>
  )
}
