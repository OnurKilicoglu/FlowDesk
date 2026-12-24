import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { BarList } from '@/components/charts/BarList'
import { ColumnChart } from '@/components/charts/ColumnChart'
import { byWeek } from '@/components/charts/scale'
import { Badge } from '@/components/ui/Badge'
import { Section } from '@/components/ui/Section'
import { LoadFailed, PageSkeleton } from '@/components/ui/States'
import { ActivityFeed } from '@/features/activity/ActivityFeed'
import { priorities, projectStatuses } from '@/features/projects/api'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { formatDay, formatShortDay } from '@/lib/format'
import { t } from '@/lib/i18n'
import { useStoredChoice } from '@/lib/storedChoice'
import { periods, useDashboard, type Dashboard, type Days } from './api'

export function DashboardPage() {
  const workspace = useWorkspace()
  const [choice, setChoice] = useStoredChoice('flowdesk.period', ['30', '7', '90'])
  const days = Number(choice) as Days
  const { data, isPending, isPlaceholderData, refetch } = useDashboard(workspace.id, days)

  if (isPending) return <PageSkeleton />
  if (!data) return <LoadFailed onRetry={refetch} />
  return (
    <div className="max-w-6xl space-y-6">
      <h1 className="text-2xl font-semibold">{t('Dashboard')}</h1>
      <Totals data={data} />
      <Section
        title={t('Completed tasks')}
        action={
          <div role="group" aria-label={t('Period')} className="flex rounded-lg border border-line p-1">
            {periods.map((p) => (
              <button
                key={p}
                type="button"
                aria-pressed={p === days}
                onClick={() => setChoice(String(p) as '7' | '30' | '90')}
                className="h-9 cursor-pointer rounded-md px-3 text-sm font-medium text-ink-muted hover:text-ink aria-pressed:bg-canvas aria-pressed:text-ink"
              >
                {t('{count} days', { count: p })}
              </button>
            ))}
          </div>
        }
      >
        <div className={isPlaceholderData ? 'opacity-60' : ''}>
          <Completions data={data} />
        </div>
      </Section>
      <div className="grid gap-6 lg:grid-cols-2">
        <Section title={t('Projects by status')}>
          <BarList
            label={t('Projects by status')}
            bars={data.projectsByStatus.map((s) => ({ key: s.status, label: t(projectStatuses[s.status].text), value: s.count }))}
          />
        </Section>
        <Section title={t('Open tasks by priority')}>
          <BarList
            label={t('Open tasks by priority')}
            bars={data.openTasksByPriority.map((p) => ({ key: p.priority, label: t(priorities[p.priority].text), value: p.count }))}
          />
        </Section>
        <Section title={t('Team workload')}>
          <Workload data={data} />
        </Section>
        <Section title={t('Projects that need attention')}>
          <Attention data={data} />
        </Section>
        <Section title={t('Due in the next 14 days')}>
          <Deadlines data={data} />
        </Section>
        <Section
          title={t('Recent activity')}
          action={
            <Link to="../activity" relative="path" className="text-sm font-medium text-accent hover:underline">
              {t('Show all')}
            </Link>
          }
        >
          <ActivityFeed pageSize={6} />
        </Section>
      </div>
      <Rules />
    </div>
  )
}

function Totals({ data }: { data: Dashboard }) {
  const { slug } = useWorkspace()
  const tiles: { label: string; value: ReactNode; to: string; note?: string; alert?: boolean }[] = [
    { label: t('Customers'), value: data.customers, to: 'customers' },
    { label: t('Active projects'), value: data.activeProjects, to: 'projects?status=Active' },
    {
      label: t('Completed projects'),
      value: data.completedProjects,
      to: 'projects?status=Completed',
      note: t('Completion rate: {rate}%', { rate: data.projectCompletionRate }),
    },
    {
      label: t('Tasks'),
      value: data.tasks,
      to: 'projects',
      note: t('{count} completed', { count: data.doneTasks }),
    },
    { label: t('Overdue tasks'), value: data.overdueTasks, to: 'projects', alert: data.overdueTasks > 0 },
  ]
  return (
    <ul aria-label={t('Totals')} className="grid grid-cols-2 gap-4 md:grid-cols-3 xl:grid-cols-5">
      {tiles.map((tile) => (
        <li key={tile.label} className="relative rounded-xl border border-line bg-surface p-5 last:col-span-2 hover:border-field md:last:col-span-1">
          <Link to={`/w/${slug}/${tile.to}`} className="text-sm text-ink-muted after:absolute after:inset-0">
            {tile.label}
          </Link>
          <p className={`mt-1 text-3xl font-semibold tabular-nums ${tile.alert ? 'text-danger' : ''}`}>{tile.value}</p>
          {tile.note && <p className="mt-0.5 text-sm text-ink-muted">{tile.note}</p>}
        </li>
      ))}
    </ul>
  )
}

function Completions({ data }: { data: Dashboard }) {
  const weekly = data.days === 90
  const columns = weekly
    ? byWeek(data.completions).map((w) => ({
        key: w.from,
        label: `${formatShortDay(w.from)} – ${formatShortDay(w.to)}`,
        value: w.count,
      }))
    : data.completions.map((d) => ({ key: d.day, label: formatShortDay(d.day), value: d.count }))

  return (
    <div className="space-y-5">
      <p className="text-ink-muted">
        <span className="text-3xl font-semibold text-ink tabular-nums">{data.completedInPeriod}</span>{' '}
        {t('completed, {previous} in the {days} days before. {created} new tasks were added.', {
          previous: data.completedInPreviousPeriod,
          days: data.days,
          created: data.createdInPeriod,
        })}
      </p>
      {data.completedInPeriod === 0 ? (
        <p className="py-8 text-center text-ink-muted">{t('No task was completed in this period.')}</p>
      ) : (
        <ColumnChart
          title={weekly ? t('Completed tasks per week') : t('Completed tasks per day')}
          columns={columns}
          columnHeading={weekly ? t('Week') : t('Day')}
          unit={t('Completed tasks')}
        />
      )}
    </div>
  )
}

function Workload({ data }: { data: Dashboard }) {
  return (
    <>
      <BarList
        label={t('Team workload')}
        bars={data.workload.map((w) => ({
          key: w.person?.id ?? 'none',
          label: w.person?.fullName ?? t('Unassigned'),
          value: w.open,
          alert: w.overdue,
        }))}
        describe={(b) => t('{open} open, {overdue} of them overdue', { open: b.value, overdue: b.alert ?? 0 })}
      />
      <ul aria-hidden className="mt-4 flex gap-5 text-sm text-ink-muted">
        <li className="flex items-center gap-2">
          <span className="size-3 rounded-sm bg-chart-alert" />
          {t('Overdue')}
        </li>
        <li className="flex items-center gap-2">
          <span className="size-3 rounded-sm bg-chart" />
          {t('Other open tasks')}
        </li>
      </ul>
    </>
  )
}

function Attention({ data }: { data: Dashboard }) {
  const { slug } = useWorkspace()
  if (data.attention.length === 0) return <p className="text-ink-muted">{t('All projects are on schedule.')}</p>
  return (
    <ul className="-my-3 divide-y divide-line">
      {data.attention.map((p) => (
        <li key={p.projectId} className="relative flex items-center justify-between gap-4 py-3">
          <Link to={`/w/${slug}/projects/${p.projectId}`} className="min-w-0 truncate font-medium after:absolute after:inset-0 hover:underline">
            {p.name}
          </Link>
          <span className="shrink-0 text-right text-sm text-danger">
            {p.isLate && p.dueDate && <span className="block">{t('Was due {date}', { date: formatDay(p.dueDate) })}</span>}
            {p.overdueTasks > 0 && <span className="block">{t('{count} overdue tasks', { count: p.overdueTasks })}</span>}
          </span>
        </li>
      ))}
    </ul>
  )
}

function Deadlines({ data }: { data: Dashboard }) {
  const { slug } = useWorkspace()
  if (data.deadlines.length === 0) return <p className="text-ink-muted">{t('Nothing is due.')}</p>
  return (
    <ul className="-my-3 divide-y divide-line">
      {data.deadlines.map((d) => (
        <li key={d.taskId} className="relative flex items-center gap-4 py-3">
          <div className="min-w-0 flex-1">
            <Link
              to={`/w/${slug}/projects/${d.projectId}?task=${d.taskId}`}
              className="block truncate font-medium after:absolute after:inset-0 hover:underline"
            >
              {d.title}
            </Link>
            <p className="truncate text-sm text-ink-muted">
              {d.projectName}, {d.assigneeName ?? t('Unassigned')}
            </p>
          </div>
          <Badge {...priorities[d.priority]} />
          <span className="w-16 shrink-0 text-right text-sm whitespace-nowrap">
            {d.dueDate === data.today ? t('Today') : formatShortDay(d.dueDate)}
          </span>
        </li>
      ))}
    </ul>
  )
}

function Rules() {
  return (
    <details className="text-sm text-ink-muted">
      <summary className="w-fit cursor-pointer hover:text-ink">{t('How are these numbers calculated?')}</summary>
      <ul className="mt-3 max-w-3xl list-disc space-y-1.5 pl-5">
        <li>{t('Archived customers and tasks, and tasks of cancelled projects, are left out.')}</li>
        <li>{t('Totals, distributions and workload show the current state. Only the chart of completed tasks depends on the period.')}</li>
        <li>{t('A period includes today. A task counts on the day it was moved to Done, as long as it is still there.')}</li>
        <li>{t('Overdue means not done and due before today. Days follow your time zone.')}</li>
        <li>{t('The completion rate is the share of completed projects among all that were not cancelled.')}</li>
        <li>{t('A project needs attention when its end date has passed or it has overdue tasks.')}</li>
      </ul>
    </details>
  )
}
