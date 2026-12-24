import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { BackLink } from '@/components/ui/BackLink'
import { Badge } from '@/components/ui/Badge'
import { Button } from '@/components/ui/Button'
import { ConfirmDialog } from '@/components/ui/Dialog'
import { LoadFailed, PageSkeleton } from '@/components/ui/States'
import { toast } from '@/components/ui/toast'
import { ProjectTasks } from '@/features/tasks/ProjectTasks'
import { AccessDenied, useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { isMissing } from '@/lib/api'
import { formatDay } from '@/lib/format'
import { t } from '@/lib/i18n'
import { deleteProject, priorities, projectStatuses, useProject, type Project } from './api'
import { ProjectDialog } from './ProjectDialog'
import { OverdueCount, ProgressBar } from './ProjectTable'

export function ProjectPage() {
  const workspace = useWorkspace()
  const { projectId = '' } = useParams()
  const { data, isPending, error, refetch } = useProject(workspace.id, projectId)
  if (isPending) return <PageSkeleton />
  if (!data) return isMissing(error) ? <AccessDenied /> : <LoadFailed onRetry={refetch} />
  return (
    <div className="space-y-8">
      <ProjectHeader project={data} />
      <ProjectTasks project={data} />
    </div>
  )
}

function ProjectHeader({ project }: { project: Project }) {
  const workspace = useWorkspace()
  const navigate = useNavigate()
  const [dialog, setDialog] = useState<'edit' | 'delete' | null>(null)
  const { tasks } = project

  return (
    <div className="space-y-5">
      <BackLink to="..">{t('Projects')}</BackLink>
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="min-w-0 space-y-2">
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-2xl font-semibold break-words">{project.name}</h1>
            <Badge {...projectStatuses[project.status]} />
            <Badge {...priorities[project.priority]} />
          </div>
          {project.description && (
            <p className="max-w-3xl break-words whitespace-pre-wrap text-ink-muted">{project.description}</p>
          )}
        </div>
        <div className="flex gap-2">
          {project.can.manage && (
            <Button variant="quiet" onClick={() => setDialog('edit')}>
              {t('Edit')}
            </Button>
          )}
          {project.can.administer && tasks.total === 0 && (
            <Button variant="quiet" onClick={() => setDialog('delete')}>
              {t('Delete')}
            </Button>
          )}
        </div>
      </div>

      <dl className="grid gap-x-8 gap-y-5 rounded-xl border border-line bg-surface p-5 text-sm sm:grid-cols-2 xl:grid-cols-[1.4fr_1fr_1fr_1fr_1.4fr]">
        <div className="space-y-1">
          <dt className="text-ink-muted">{t('Progress')}</dt>
          <dd>
            <ProgressBar tasks={tasks} />
            <span className="flex flex-wrap gap-x-3 text-ink-muted">
              {tasks.total > 0 ? t('{done} of {total} tasks done', { done: tasks.done, total: tasks.total }) : t('No tasks')}
              <OverdueCount count={tasks.overdue} />
            </span>
          </dd>
        </div>
        <div className="space-y-1">
          <dt className="text-ink-muted">{t('Customer')}</dt>
          <dd className="break-words">
            {project.customerId ? (
              <Link to={`/w/${workspace.slug}/customers/${project.customerId}`} className="font-medium text-accent hover:underline">
                {project.customerName}
              </Link>
            ) : (
              '-'
            )}
          </dd>
        </div>
        <div className="space-y-1">
          <dt className="text-ink-muted">{t('Start date')}</dt>
          <dd>{project.startDate ? formatDay(project.startDate) : '-'}</dd>
        </div>
        <div className="space-y-1">
          <dt className="text-ink-muted">{t('End date')}</dt>
          <dd>{project.dueDate ? formatDay(project.dueDate) : '-'}</dd>
        </div>
        <div className="space-y-1">
          <dt className="text-ink-muted">{t('Team')}</dt>
          <dd>
            <ul>
              {project.team.map((p) => (
                <li key={p.id}>
                  {p.fullName}
                  {p.id === project.lead.id && <span className="text-ink-muted"> ({t('Project lead')})</span>}
                </li>
              ))}
            </ul>
          </dd>
        </div>
      </dl>

      {dialog === 'edit' && <ProjectDialog project={project} onClose={() => setDialog(null)} />}
      {dialog === 'delete' && (
        <ConfirmDialog
          title={t('Delete {name}?', { name: project.name })}
          confirmLabel={t('Delete project')}
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await deleteProject(workspace.id, project.id)
            toast(t('Project deleted'))
            navigate(`/w/${workspace.slug}/projects`, { replace: true })
          }}
        >
          {t('This cannot be undone.')}
        </ConfirmDialog>
      )}
    </div>
  )
}
