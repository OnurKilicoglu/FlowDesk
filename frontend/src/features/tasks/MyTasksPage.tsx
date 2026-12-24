import { useState } from 'react'
import { useNavigate } from 'react-router'
import { SelectField } from '@/components/ui/SelectField'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { localToday } from '@/lib/format'
import { t, type TextKey } from '@/lib/i18n'
import { isOverdue, useMyTasks, type Task } from './api'
import { TaskList } from './TaskList'

function group(tasks: Task[], today: string): [TextKey, Task[]][] {
  const open = tasks.filter((x) => x.status !== 'Done')
  return [
    ['Overdue', open.filter((x) => isOverdue(x, today))],
    ['Today', open.filter((x) => x.dueDate === today)],
    ['Upcoming', open.filter((x) => x.dueDate !== null && x.dueDate > today)],
    ['No due date', open.filter((x) => x.dueDate === null)],
    [
      'Completed in the last 30 days',
      tasks.filter((x) => x.status === 'Done').sort((a, b) => (b.completedAt ?? '').localeCompare(a.completedAt ?? '')),
    ],
  ]
}

export function MyTasksPage() {
  const workspace = useWorkspace()
  const navigate = useNavigate()
  const { data, isPending, refetch } = useMyTasks(workspace.id)
  const [projectId, setProjectId] = useState('')
  const projects = [...new Map(data?.map((x) => [x.projectId, x.projectName])).entries()]

  return (
    <div className="max-w-5xl space-y-8">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <h1 className="text-2xl font-semibold">{t('My tasks')}</h1>
        {projects.length > 1 && (
          <div className="w-56">
            <SelectField label={t('Project')} value={projectId} onChange={(e) => setProjectId(e.target.value)}>
              <option value="">{t('All projects')}</option>
              {projects.map(([id, name]) => (
                <option key={id} value={id}>
                  {name}
                </option>
              ))}
            </SelectField>
          </div>
        )}
      </div>
      {isPending ? (
        <RowsSkeleton rows={5} />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : data.length === 0 ? (
        <EmptyState>{t('No tasks are assigned to you.')}</EmptyState>
      ) : (
        group(
          data.filter((x) => !projectId || x.projectId === projectId),
          localToday(),
        ).map(([title, tasks]) => (
          <section key={title}>
            <h2 className={`mb-3 flex items-baseline gap-2 text-lg font-semibold ${title === 'Overdue' && tasks.length > 0 ? 'text-danger' : ''}`}>
              {t(title)}
              <span className="text-sm font-normal text-ink-muted tabular-nums">{tasks.length}</span>
            </h2>
            {tasks.length === 0 ? (
              <p className="text-sm text-ink-muted">{t('Nothing here.')}</p>
            ) : (
              <TaskList
                label={t(title)}
                tasks={tasks}
                showProject
                onOpen={(task) => navigate(`/w/${workspace.slug}/projects/${task.projectId}?task=${task.id}`)}
              />
            )}
          </section>
        ))
      )}
    </div>
  )
}
