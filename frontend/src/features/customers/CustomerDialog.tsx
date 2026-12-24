import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/Button'
import { Dialog } from '@/components/ui/Dialog'
import { SelectField } from '@/components/ui/SelectField'
import { FormError, TextArea, TextField } from '@/components/ui/TextField'
import { toast } from '@/components/ui/toast'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { showServerError } from '@/lib/forms'
import { t } from '@/lib/i18n'
import { z } from '@/lib/zod'
import { customerStatuses, saveCustomer, type Customer, type CustomerStatus } from './api'

const text = (max: number) => z.string().trim().max(max, 'This text is too long.')
const schema = z.object({
  companyName: text(160).min(1, 'Enter a name.'),
  contactName: text(120),
  email: z.union([z.literal(''), z.email('Enter a valid email address.')]),
  phone: text(40),
  industry: text(80),
  address: text(400),
  notes: text(4000),
  status: z.enum(['Active', 'Lead', 'Inactive']),
})

type Props = { customer?: Customer; onClose: () => void; onSaved?: (customer: Customer) => void }

export function CustomerDialog({ customer, onClose, onSaved }: Props) {
  const workspace = useWorkspace()
  const form = useForm({
    resolver: zodResolver(schema),
    defaultValues: {
      companyName: customer?.companyName ?? '',
      contactName: customer?.contactName ?? '',
      email: customer?.email ?? '',
      phone: customer?.phone ?? '',
      industry: customer?.industry ?? '',
      address: customer?.address ?? '',
      notes: customer?.notes ?? '',
      status: customer?.status ?? ('Active' as CustomerStatus),
    },
  })
  const { errors, isSubmitting } = form.formState

  const save = form.handleSubmit(async (values) => {
    try {
      const saved = await saveCustomer(workspace.id, customer?.id, values)
      toast(t('Customer saved'))
      onClose()
      onSaved?.(saved)
    } catch (error) {
      showServerError(form, error)
    }
  })

  return (
    <Dialog title={customer ? t('Edit customer') : t('New customer')} onClose={onClose}>
      <form noValidate className="space-y-4" onSubmit={save}>
        <FormError message={errors.root?.message} />
        <TextField label={t('Company name')} error={errors.companyName?.message} {...form.register('companyName')} />
        <div className="grid gap-4 sm:grid-cols-2">
          <TextField label={t('Contact')} error={errors.contactName?.message} {...form.register('contactName')} />
          <SelectField label={t('Status')} {...form.register('status')}>
            {Object.entries(customerStatuses).map(([value, { text }]) => (
              <option key={value} value={value}>
                {t(text)}
              </option>
            ))}
          </SelectField>
          <TextField label={t('Email')} type="email" error={errors.email?.message} {...form.register('email')} />
          <TextField label={t('Phone')} type="tel" error={errors.phone?.message} {...form.register('phone')} />
        </div>
        <TextField label={t('Industry')} error={errors.industry?.message} {...form.register('industry')} />
        <TextField label={t('Address')} error={errors.address?.message} {...form.register('address')} />
        <TextArea label={t('Notes')} error={errors.notes?.message} {...form.register('notes')} />
        <div className="flex justify-end gap-3 pt-2">
          <Button variant="quiet" onClick={onClose}>
            {t('Cancel')}
          </Button>
          <Button type="submit" busy={isSubmitting}>
            {t('Save')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
