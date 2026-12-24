import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/Button'
import { Badge } from '@/components/ui/Badge'
import { Dialog } from '@/components/ui/Dialog'
import { SelectField } from '@/components/ui/SelectField'
import { LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { FormError, TextArea } from '@/components/ui/TextField'
import { toast } from '@/components/ui/toast'
import { ActivityFeed } from '@/features/activity/ActivityFeed'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { ApiError, errorMessage } from '@/lib/api'
import { formatDate, formatDateTime } from '@/lib/format'
import { showServerError } from '@/lib/forms'
import { t } from '@/lib/i18n'
import {
  addComment, moveTask, setTaskArchived, statusOrder, taskStatuses, updateTask, useTaskDetail,
  type TaskDetail, type TaskStatus,
} from './api'
import { TaskFields, taskSchema, toInput, toValues } from './TaskFields'

export function TaskPanel({ taskId, onClose }: { taskId: string; onClose: () => void }) {
  const workspace = useWorkspace()
  const { data, isPending, error, refetch } = useTaskDetail(workspace.id, taskId)

  return (
    <Dialog shape="drawer" title={data?.task.title ?? t('Task')} onClose={onClose}>
      {isPending ? (
        <RowsSkeleton rows={6} />
      ) : !data ? (
        error instanceof ApiError && error.status === 404 ? <FormError message={errorMessage(error)} /> : <LoadFailed onRetry={refetch} />
      ) : (
        <div className="space-y-8">
          <TaskForm detail={data} reload={async () => (await refetch()).data} onClose={onClose} />
          <Comments detail={data} />
          <section className="space-y-4 border-t border-line pt-6">
            <h3 className="font-semibold">{t('History')}</h3>
            <ActivityFeed entityId={taskId} pageSize={10} linked={false} />
          </section>
          <p className="text-sm text-ink-muted">
            {t('Created by {name} on {date}', { name: data.createdBy.fullName, date: formatDate(data.createdAt) })}
          </p>
        </div>
      )}
    </Dialog>
  )
}

type FormProps = { detail: TaskDetail; reload: () => Promise<TaskDetail | undefined>; onClose: () => void }

function TaskForm({ detail, reload, onClose }: FormProps) {
  const { task, can } = detail
  const workspace = useWorkspace()
  const [archiving, setArchiving] = useState(false)
  const form = useForm({ resolver: zodResolver(taskSchema), defaultValues: toValues(task, detail.description) })
  const { errors, isSubmitting, isDirty } = form.formState

  const save = form.handleSubmit(async (values) => {
    try {
      await updateTask(workspace.id, task.id, task.version, toInput(values))
      form.reset(values)
      toast(t('Task saved'))
    } catch (error) {
      showServerError(form, error)
    }
  })

  // The typed text stays visible until the user decides to replace it.
  const loadLatest = async () => {
    const latest = await reload()
    if (latest) form.reset(toValues(latest.task, latest.description))
  }

  // Nothing typed yet, so the newer version can simply be shown.
  useEffect(() => {
    if (detail.isOutdated && !isDirty && !isSubmitting) void loadLatest()
  }, [detail.isOutdated])

  const changeStatus = async (status: TaskStatus) => {
    await moveTask(workspace.id, task.projectId, task.id, status, null)
  }

  const toggleArchived = async () => {
    setArchiving(true)
    try {
      await setTaskArchived(workspace.id, task.id, !detail.archivedAt)
      toast(detail.archivedAt ? t('Task restored') : t('Task archived'))
      onClose()
    } catch (error) {
      toast(errorMessage(error), 'error')
      setArchiving(false)
    }
  }

  return (
    <div className="space-y-4">
      {can.move ? (
        <SelectField label={t('Status')} value={task.status} onChange={(e) => changeStatus(e.target.value as TaskStatus)}>
          {statusOrder.map((s) => (
            <option key={s} value={s}>
              {t(taskStatuses[s].text)}
            </option>
          ))}
        </SelectField>
      ) : (
        <div className="flex flex-wrap items-center gap-3 text-sm text-ink-muted">
          <Badge {...taskStatuses[task.status]} />
          {detail.archivedAt && t('This task is archived. Restore it first.')}
        </div>
      )}
      {!can.edit && !detail.archivedAt && (
        <p className="text-sm text-ink-muted">{t('Only an admin, the owner or the project lead can edit this task.')}</p>
      )}
      <form noValidate className="space-y-4" onSubmit={save}>
        <FormError message={errors.root?.message} />
        {detail.isOutdated && isDirty && !errors.root && (
          <p role="status" className="rounded-lg border border-line bg-canvas px-3.5 py-2.5 text-sm">
            {t('Someone else has just changed this task. Your changes can’t be saved on top of theirs.')}
          </p>
        )}
        {(errors.root || (detail.isOutdated && isDirty)) && (
          <Button variant="quiet" onClick={loadLatest}>
            {t('Load latest version')}
          </Button>
        )}
        <fieldset disabled={!can.edit} className="space-y-4">
          <TaskFields
            form={form}
            // Someone who has left the team still shows as the person who finished the task.
            team={
              task.assignee && !detail.team.some((p) => p.id === task.assignee?.id)
                ? [...detail.team, task.assignee]
                : detail.team
            }
          />
        </fieldset>
        <div className="flex flex-wrap justify-between gap-3">
          {can.archive ? (
            <Button variant="quiet" busy={archiving} onClick={toggleArchived}>
              {detail.archivedAt ? t('Restore') : t('Archive')}
            </Button>
          ) : (
            <span />
          )}
          {can.edit && (
            <Button type="submit" busy={isSubmitting} disabled={!isDirty}>
              {t('Save')}
            </Button>
          )}
        </div>
      </form>
    </div>
  )
}

function Comments({ detail }: { detail: TaskDetail }) {
  const workspace = useWorkspace()
  const [body, setBody] = useState('')
  const [error, setError] = useState<string>()
  const [busy, setBusy] = useState(false)

  const send = async () => {
    if (!body.trim()) return setError('Write something first.')
    setBusy(true)
    setError(undefined)
    try {
      await addComment(workspace.id, detail.task.id, body)
      setBody('')
    } catch (e) {
      setError(errorMessage(e))
    }
    setBusy(false)
  }

  return (
    <section className="space-y-4 border-t border-line pt-6">
      <h3 className="font-semibold">{t('Comments')}</h3>
      {detail.comments.length === 0 ? (
        <p className="text-sm text-ink-muted">{t('No comments yet.')}</p>
      ) : (
        <ul className="space-y-4">
          {detail.comments.map((c) => (
            <li key={c.id}>
              <p className="text-sm">
                <span className="font-medium">{c.author.fullName}</span>{' '}
                <span className="text-ink-muted">{formatDateTime(c.createdAt)}</span>
              </p>
              <p className="break-words whitespace-pre-wrap">{c.body}</p>
            </li>
          ))}
        </ul>
      )}
      {detail.can.comment && (
        <form
          noValidate
          className="space-y-3"
          onSubmit={(e) => {
            e.preventDefault()
            void send()
          }}
        >
          <TextArea label={t('Add a comment')} rows={3} maxLength={4000} value={body} error={error} onChange={(e) => setBody(e.target.value)} />
          <Button type="submit" busy={busy}>
            {t('Send')}
          </Button>
        </form>
      )}
    </section>
  )
}
