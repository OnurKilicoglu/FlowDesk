import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/Button'
import { Dialog } from '@/components/ui/Dialog'
import { SelectField } from '@/components/ui/SelectField'
import { LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { FormError, TextArea, TextField } from '@/components/ui/TextField'
import { toast } from '@/components/ui/toast'
import { useSession } from '@/features/auth/session'
import { useCustomerOptions } from '@/features/customers/api'
import { useMembers, type Member } from '@/features/members/api'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { showServerError } from '@/lib/forms'
import { t, translate } from '@/lib/i18n'
import { z } from '@/lib/zod'
import { priorities, projectStatuses, saveProject, type Priority, type Project, type ProjectStatus } from './api'

const schema = z
  .object({
    name: z.string().trim().min(1, 'Enter a name.').max(160, 'This text is too long.'),
    description: z.string().trim().max(4000, 'This text is too long.'),
    customerId: z.string(),
    leadId: z.string().min(1, 'Choose a project lead.'),
    memberIds: z.array(z.string()),
    startDate: z.string(),
    dueDate: z.string(),
    priority: z.enum(['Low', 'Medium', 'High', 'Urgent']),
    status: z.enum(['Planned', 'Active', 'OnHold', 'Completed', 'Cancelled']),
  })
  .refine((v) => !v.startDate || !v.dueDate || v.startDate <= v.dueDate, {
    path: ['dueDate'],
    message: 'The due date cannot be before the start date.',
  })

type Props = { project?: Project; customerId?: string; onClose: () => void; onSaved?: (project: Project) => void }

export function ProjectDialog(props: Props) {
  const workspace = useWorkspace()
  const members = useMembers(workspace.id)
  const customers = useCustomerOptions(workspace.id)
  const { project } = props

  return (
    <Dialog title={project ? t('Edit project') : t('New project')} onClose={props.onClose}>
      {members.isPending || customers.isPending ? (
        <RowsSkeleton rows={5} />
      ) : !members.data || !customers.data ? (
        <LoadFailed onRetry={() => Promise.all([members.refetch(), customers.refetch()])} />
      ) : (
        <ProjectForm
          {...props}
          members={members.data}
          // An archived customer is no longer offered, but a project keeps the one it has.
          customers={
            project?.customerId && !customers.data.some((c) => c.id === project.customerId)
              ? [{ id: project.customerId, companyName: project.customerName ?? '' }, ...customers.data]
              : customers.data
          }
        />
      )}
    </Dialog>
  )
}

type FormProps = Props & { members: Member[]; customers: { id: string; companyName: string }[] }

function ProjectForm({ project, customerId, members, customers, onClose, onSaved }: FormProps) {
  const workspace = useWorkspace()
  const { user } = useSession()
  const form = useForm({
    resolver: zodResolver(schema),
    defaultValues: {
      name: project?.name ?? '',
      description: project?.description ?? '',
      customerId: project ? (project.customerId ?? '') : (customerId ?? ''),
      leadId: project?.lead.id ?? user?.id ?? '',
      memberIds: project?.team.map((p) => p.id) ?? [],
      startDate: project?.startDate ?? '',
      dueDate: project?.dueDate ?? '',
      priority: project?.priority ?? ('Medium' as Priority),
      status: project?.status ?? ('Planned' as ProjectStatus),
    },
  })
  const { errors, isSubmitting } = form.formState
  const leadId = form.watch('leadId')
  const canChooseLead = project ? project.can.administer : true

  const save = form.handleSubmit(async (values) => {
    try {
      const saved = await saveProject(workspace.id, project?.id, {
        ...values,
        customerId: values.customerId || null,
        startDate: values.startDate || null,
        dueDate: values.dueDate || null,
      })
      toast(t('Project saved'))
      onClose()
      onSaved?.(saved)
    } catch (error) {
      showServerError(form, error)
    }
  })

  return (
    <form noValidate className="space-y-4" onSubmit={save}>
      <FormError message={errors.root?.message} />
      <TextField label={t('Project name')} error={errors.name?.message} {...form.register('name')} />
      <TextArea label={t('Description')} error={errors.description?.message} {...form.register('description')} />
      <div className="grid gap-4 sm:grid-cols-2">
        <SelectField label={t('Customer')} error={errors.customerId?.message} {...form.register('customerId')}>
          <option value="">{t('None')}</option>
          {customers.map((c) => (
            <option key={c.id} value={c.id}>
              {c.companyName}
            </option>
          ))}
        </SelectField>
        {/* Not registered as disabled: react-hook-form would drop the value on submit. */}
        <SelectField
          label={t('Project lead')}
          error={errors.leadId?.message}
          disabled={!canChooseLead}
          value={leadId}
          onChange={(e) => form.setValue('leadId', e.target.value, { shouldValidate: true })}
        >
          {members.map((m) => (
            <option key={m.userId} value={m.userId}>
              {m.fullName}
            </option>
          ))}
        </SelectField>
        <TextField label={t('Start date')} type="date" error={errors.startDate?.message} {...form.register('startDate')} />
        <TextField label={t('End date')} type="date" error={errors.dueDate?.message} {...form.register('dueDate')} />
        <SelectField label={t('Priority')} {...form.register('priority')}>
          {Object.entries(priorities).map(([value, { text }]) => (
            <option key={value} value={value}>
              {t(text)}
            </option>
          ))}
        </SelectField>
        <SelectField label={t('Status')} {...form.register('status')}>
          {Object.entries(projectStatuses).map(([value, { text }]) => (
            <option key={value} value={value}>
              {t(text)}
            </option>
          ))}
        </SelectField>
      </div>
      <fieldset>
        <legend className="mb-1.5 text-sm font-medium">{t('Team')}</legend>
        <div className="max-h-48 overflow-y-auto rounded-lg border border-field px-3 py-1">
          {members.map((m) => (
            <label key={m.userId} className="flex min-h-9 cursor-pointer items-center gap-2.5 text-sm">
              {m.userId === leadId ? (
                <input type="checkbox" checked disabled className="size-4 accent-accent" />
              ) : (
                <input type="checkbox" value={m.userId} className="size-4 accent-accent" {...form.register('memberIds')} />
              )}
              <span className="truncate">{m.fullName}</span>
              {m.userId === leadId && <span className="text-ink-muted">{t('Project lead')}</span>}
            </label>
          ))}
        </div>
        {errors.memberIds?.message && <p className="mt-1.5 text-sm text-danger">{translate(errors.memberIds.message)}</p>}
        {project && (
          <p className="mt-1.5 text-sm text-ink-muted">{t('Open tasks of people you take off the team become unassigned.')}</p>
        )}
      </fieldset>
      <div className="flex justify-end gap-3 pt-2">
        <Button variant="quiet" onClick={onClose}>
          {t('Cancel')}
        </Button>
        <Button type="submit" busy={isSubmitting}>
          {t('Save')}
        </Button>
      </div>
    </form>
  )
}
