import type { UseFormReturn } from 'react-hook-form'
import { SelectField } from '@/components/ui/SelectField'
import { TextArea, TextField } from '@/components/ui/TextField'
import { priorities, type Person, type Priority } from '@/features/projects/api'
import { t } from '@/lib/i18n'
import { z } from '@/lib/zod'
import type { Task, TaskInput } from './api'

const splitLabels = (text: string) =>
  text
    .split(',')
    .map((label) => label.trim())
    .filter(Boolean)

export const taskSchema = z
  .object({
    title: z.string().trim().min(1, 'Enter a title.').max(200, 'This text is too long.'),
    description: z.string().trim().max(8000, 'This text is too long.'),
    assigneeId: z.string(),
    priority: z.enum(['Low', 'Medium', 'High', 'Urgent']),
    startDate: z.string(),
    dueDate: z.string(),
    labels: z
      .string()
      .refine(
        (text) => splitLabels(text).length <= 8 && splitLabels(text).every((label) => label.length <= 30),
        'Use at most 8 labels of up to 30 characters.',
      ),
  })
  .refine((v) => !v.startDate || !v.dueDate || v.startDate <= v.dueDate, {
    path: ['dueDate'],
    message: 'The due date cannot be before the start date.',
  })

export type TaskValues = z.infer<typeof taskSchema>

export const toValues = (task?: Task, description?: string | null): TaskValues => ({
  title: task?.title ?? '',
  description: description ?? '',
  assigneeId: task?.assignee?.id ?? '',
  priority: task?.priority ?? ('Medium' as Priority),
  startDate: task?.startDate ?? '',
  dueDate: task?.dueDate ?? '',
  labels: task?.labels.join(', ') ?? '',
})

export const toInput = (values: TaskValues): TaskInput => ({
  ...values,
  assigneeId: values.assigneeId || null,
  startDate: values.startDate || null,
  dueDate: values.dueDate || null,
  labels: splitLabels(values.labels),
})

type Props = {
  form: UseFormReturn<TaskValues>
  team: Person[]
  /** Who may change the assignee is decided by the server; others see it without being able to edit. */
  canAssign: boolean
}

export function TaskFields({ form, team, canAssign }: Props) {
  const { errors } = form.formState
  return (
    <>
      <TextField label={t('Title')} error={errors.title?.message} {...form.register('title')} />
      <TextArea label={t('Description')} error={errors.description?.message} {...form.register('description')} />
      <div className="grid gap-4 sm:grid-cols-2">
        {/* Not registered as disabled: react-hook-form would then submit it as empty. */}
        <SelectField
          label={t('Assignee')}
          error={errors.assigneeId?.message}
          {...(canAssign
            ? form.register('assigneeId')
            : { disabled: true, value: form.getValues('assigneeId'), title: t('Only an admin, the owner or the project lead can assign tasks.') })}
        >
          <option value="">{t('Unassigned')}</option>
          {team.map((p) => (
            <option key={p.id} value={p.id}>
              {p.fullName}
            </option>
          ))}
        </SelectField>
        <SelectField label={t('Priority')} {...form.register('priority')}>
          {Object.entries(priorities).map(([value, { text }]) => (
            <option key={value} value={value}>
              {t(text)}
            </option>
          ))}
        </SelectField>
        <TextField label={t('Start date')} type="date" error={errors.startDate?.message} {...form.register('startDate')} />
        <TextField label={t('Due date')} type="date" error={errors.dueDate?.message} {...form.register('dueDate')} />
      </div>
      <TextField
        label={t('Labels')}
        hint={t('Separate with commas')}
        error={errors.labels?.message}
        {...form.register('labels')}
      />
    </>
  )
}
