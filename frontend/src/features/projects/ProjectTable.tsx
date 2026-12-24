import { Link } from 'react-router'
import { Badge } from '@/components/ui/Badge'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { formatDay } from '@/lib/format'
import { t } from '@/lib/i18n'
import { priorities, projectStatuses, type ProjectListItem, type TaskStats } from './api'

export function ProgressBar({ tasks }: { tasks: TaskStats }) {
  return (
    <div className="flex items-center gap-3">
      <div
        role="progressbar"
        aria-label={t('Progress')}
        aria-valuenow={tasks.progress}
        aria-valuemin={0}
        aria-valuemax={100}
        className="h-2 min-w-20 flex-1 overflow-hidden rounded-full bg-line"
      >
        <div className="h-full rounded-full bg-accent" style={{ width: `${tasks.progress}%` }} />
      </div>
      <span className="w-10 text-right text-sm font-medium tabular-nums">{tasks.progress}%</span>
    </div>
  )
}

export function OverdueCount({ count }: { count: number }) {
  return count > 0 ? <span className="text-sm font-medium text-danger">{t('{count} overdue', { count })}</span> : null
}

export function ProjectTable({ projects }: { projects: ProjectListItem[] }) {
  const { slug } = useWorkspace()
  return (
    <div className="overflow-x-auto rounded-xl border border-line bg-surface">
      <table className="w-full text-left text-sm">
        <thead className="border-b border-line text-ink-muted">
          <tr className="h-11">
            <th scope="col" className="px-5 font-medium">
              {t('Project')}
            </th>
            <th scope="col" className="hidden px-5 font-medium lg:table-cell">
              {t('Project lead')}
            </th>
            <th scope="col" className="px-5 font-medium">
              {t('Status')}
            </th>
            <th scope="col" className="hidden px-5 font-medium sm:table-cell">
              {t('Priority')}
            </th>
            <th scope="col" className="hidden px-5 font-medium md:table-cell">
              {t('End date')}
            </th>
            <th scope="col" className="hidden px-5 font-medium md:table-cell">
              {t('Progress')}
            </th>
          </tr>
        </thead>
        <tbody className="divide-y divide-line">
          {projects.map((p) => (
            <tr key={p.id} className="relative hover:bg-canvas">
              <td className="max-w-64 px-5 py-3.5">
                <Link to={`/w/${slug}/projects/${p.id}`} className="block truncate text-base font-medium after:absolute after:inset-0">
                  {p.name}
                </Link>
                <span className="block truncate text-ink-muted">{p.customerName}</span>
              </td>
              <td className="hidden px-5 lg:table-cell">{p.lead.fullName}</td>
              <td className="px-5">
                <Badge {...projectStatuses[p.status]} />
              </td>
              <td className="hidden px-5 sm:table-cell">
                <Badge {...priorities[p.priority]} />
              </td>
              <td className="hidden px-5 whitespace-nowrap md:table-cell">{p.dueDate && formatDay(p.dueDate)}</td>
              <td className="hidden px-5 md:table-cell">
                <ProgressBar tasks={p.tasks} />
                <OverdueCount count={p.tasks.overdue} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export function ProjectCards({ projects }: { projects: ProjectListItem[] }) {
  const { slug } = useWorkspace()
  return (
    <ul aria-label={t('Projects')} className="grid gap-5 sm:grid-cols-2 xl:grid-cols-3">
      {projects.map((p) => (
        <li key={p.id} className="relative flex flex-col gap-4 rounded-xl border border-line bg-surface p-5 hover:border-field">
          <div className="flex items-start justify-between gap-3">
            <div className="min-w-0">
              <Link to={`/w/${slug}/projects/${p.id}`} className="block truncate text-lg font-semibold after:absolute after:inset-0">
                {p.name}
              </Link>
              <p className="truncate text-sm text-ink-muted">{p.customerName ?? p.lead.fullName}</p>
            </div>
            <Badge {...projectStatuses[p.status]} />
          </div>
          <div>
            <ProgressBar tasks={p.tasks} />
            <p className="mt-1 flex justify-between gap-2 text-sm text-ink-muted">
              {p.tasks.total > 0
                ? t('{done} of {total} tasks done', { done: p.tasks.done, total: p.tasks.total })
                : t('No tasks')}
              <OverdueCount count={p.tasks.overdue} />
            </p>
          </div>
          <div className="mt-auto flex items-center justify-between gap-3 text-sm text-ink-muted">
            <Badge {...priorities[p.priority]} />
            <span>{p.dueDate ? t('Due {date}', { date: formatDay(p.dueDate) }) : t('{count} people', { count: p.teamSize })}</span>
          </div>
        </li>
      ))}
    </ul>
  )
}
