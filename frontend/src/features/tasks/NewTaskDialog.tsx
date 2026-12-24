import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/Button'
import { Dialog } from '@/components/ui/Dialog'
import { SelectField } from '@/components/ui/SelectField'
import { FormError } from '@/components/ui/TextField'
import { toast } from '@/components/ui/toast'
import type { Project } from '@/features/projects/api'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { showServerError } from '@/lib/forms'
import { t } from '@/lib/i18n'
import { createTask, statusOrder, taskStatuses, type TaskStatus } from './api'
import { TaskFields, taskSchema, toInput, toValues } from './TaskFields'

export function NewTaskDialog({ project, onClose }: { project: Project; onClose: () => void }) {
  const workspace = useWorkspace()
  const [status, setStatus] = useState<TaskStatus>('ToDo')
  const form = useForm({ resolver: zodResolver(taskSchema), defaultValues: toValues() })
  const { errors, isSubmitting } = form.formState

  const save = form.handleSubmit(async (values) => {
    try {
      await createTask(workspace.id, project.id, { ...toInput(values), status })
      toast(t('Task created'))
      onClose()
    } catch (error) {
      showServerError(form, error)
    }
  })

  return (
    <Dialog title={t('New task')} onClose={onClose}>
      <form noValidate className="space-y-4" onSubmit={save}>
        <FormError message={errors.root?.message} />
        <TaskFields form={form} team={project.team} canAssign={project.can.manage} />
        {project.can.manage ? (
          <SelectField label={t('Status')} value={status} onChange={(e) => setStatus(e.target.value as TaskStatus)}>
            {statusOrder.map((s) => (
              <option key={s} value={s}>
                {t(taskStatuses[s].text)}
              </option>
            ))}
          </SelectField>
        ) : (
          <p className="text-sm text-ink-muted">{t('The task starts unassigned under To Do.')}</p>
        )}
        <div className="flex justify-end gap-3 pt-2">
          <Button variant="quiet" onClick={onClose}>
            {t('Cancel')}
          </Button>
          <Button type="submit" busy={isSubmitting}>
            {t('Create task')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
