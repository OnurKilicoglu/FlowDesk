import { Link } from 'react-router'
import { LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { formatDateTime } from '@/lib/format'
import { t } from '@/lib/i18n'
import { describe, describeChange, useActivity, type Activity, type ActivityFilter } from './api'

function linkTo(slug: string, a: Activity) {
  if (a.action.endsWith('.deleted')) return null
  if (a.entityType === 'Task') return `/w/${slug}/projects/${a.projectId}?task=${a.entityId}`
  if (a.entityType === 'Project') return `/w/${slug}/projects/${a.entityId}`
  if (a.entityType === 'Customer') return `/w/${slug}/customers/${a.entityId}`
  return null
}

export function ActivityItems({ items, linked = true }: { items: Activity[]; linked?: boolean }) {
  const { slug } = useWorkspace()
  return (
    <ol aria-label={t('Activity')} className="-my-3 divide-y divide-line">
      {items.map((a) => {
        const to = linked ? linkTo(slug, a) : null
        return (
          <li key={a.id} className="py-3 text-sm">
            <p className="break-words">
              <span className="font-medium">{a.actor.fullName}</span>{' '}
              {to ? (
                <Link to={to} className="hover:underline">
                  {describe(a)}
                </Link>
              ) : (
                describe(a)
              )}
            </p>
            {a.changes.length > 0 && (
              <ul className="mt-0.5 text-ink-muted">
                {a.changes.map((c) => (
                  <li key={c.field} className="break-words">
                    {describeChange(a.entityType, c)}
                  </li>
                ))}
              </ul>
            )}
            <time dateTime={a.occurredAt} className="text-xs text-ink-muted">
              {formatDateTime(a.occurredAt)}
            </time>
          </li>
        )
      })}
    </ol>
  )
}

/** The latest entries, for a whole workspace or for one record. */
export function ActivityFeed(props: ActivityFilter & { linked?: boolean }) {
  const { linked, ...filter } = props
  const workspace = useWorkspace()
  const { data, isPending, refetch } = useActivity(workspace.id, filter)
  if (isPending) return <RowsSkeleton rows={2} />
  if (!data) return <LoadFailed onRetry={refetch} />
  return data.items.length === 0 ? (
    <p className="text-sm text-ink-muted">{t('No activity yet.')}</p>
  ) : (
    <ActivityItems items={data.items} linked={linked} />
  )
}
