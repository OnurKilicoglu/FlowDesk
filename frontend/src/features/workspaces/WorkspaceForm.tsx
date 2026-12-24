import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/Button'
import { FormError, TextField } from '@/components/ui/TextField'
import { showServerError } from '@/lib/forms'
import { z } from '@/lib/zod'
import { t } from '@/lib/i18n'

const schema = z.object({
  name: z.string().trim().min(1, 'Enter a name.').max(100, 'Use at most 100 characters.'),
})

type Props = { name?: string; submitLabel: string; onSave: (values: { name: string }) => Promise<unknown> }

export function WorkspaceForm({ name = '', submitLabel, onSave }: Props) {
  const form = useForm({ resolver: zodResolver(schema), defaultValues: { name } })
  const { errors, isSubmitting, isDirty } = form.formState

  const save = form.handleSubmit(async (values) => {
    try {
      await onSave(values)
      form.reset(values)
    } catch (error) {
      showServerError(form, error)
    }
  })

  return (
    <form noValidate className="space-y-5" onSubmit={save}>
      <FormError message={errors.root?.message} />
      <TextField label={t('Workspace name')} autoComplete="organization" error={errors.name?.message} {...form.register('name')} />
      <Button type="submit" busy={isSubmitting} disabled={!isDirty && name !== ''}>
        {submitLabel}
      </Button>
    </form>
  )
}
