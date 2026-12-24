import { zodResolver } from '@hookform/resolvers/zod'
import { Check, Copy } from 'lucide-react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/Button'
import { Dialog } from '@/components/ui/Dialog'
import { SelectField } from '@/components/ui/SelectField'
import { FormError, TextField } from '@/components/ui/TextField'
import { toast } from '@/components/ui/toast'
import type { Workspace } from '@/features/workspaces/api'
import { showServerError } from '@/lib/forms'
import { z } from '@/lib/zod'
import { createInvitation } from './api'
import { t } from '@/lib/i18n'

const schema = z.object({ email: z.email('Enter a valid email address.'), role: z.enum(['Member', 'Admin']) })

export function InviteDialog({ workspace, onClose }: { workspace: Workspace; onClose: () => void }) {
  const [created, setCreated] = useState<{ email: string; link: string } | null>(null)
  const form = useForm({
    resolver: zodResolver(schema),
    defaultValues: { email: '', role: 'Member' as 'Member' | 'Admin' },
  })
  const { errors, isSubmitting } = form.formState

  if (created) {
    return (
      <Dialog title={t('Invitation ready')} onClose={onClose}>
        <p className="mb-4 text-ink-muted">
          {t('Send this link to {email}. It works once, for 7 days, and is not shown again.', { email: created.email })}
        </p>
        <TextField label={t('Invitation link')} readOnly value={created.link} onFocus={(e) => e.target.select()} />
        <div className="mt-6 flex flex-wrap justify-end gap-3">
          <Button variant="quiet" onClick={onClose}>
            {t('Close')}
          </Button>
          <CopyButton text={created.link} />
        </div>
      </Dialog>
    )
  }

  return (
    <Dialog title={t('Invite to {name}', { name: workspace.name })} onClose={onClose}>
      <form
        noValidate
        className="space-y-5"
        onSubmit={form.handleSubmit(async (values) => {
          try {
            setCreated({ email: values.email, link: await createInvitation(workspace.id, values) })
          } catch (error) {
            showServerError(form, error)
          }
        })}
      >
        <FormError message={errors.root?.message} />
        <TextField label={t('Email')} type="email" autoComplete="off" error={errors.email?.message} {...form.register('email')} />
        <SelectField label={t('Role')} {...form.register('role')}>
          <option value="Member">{t('Member')}</option>
          {workspace.role === 'Owner' && <option value="Admin">{t('Admin')}</option>}
        </SelectField>
        <div className="flex justify-end gap-3">
          <Button variant="quiet" onClick={onClose}>
            {t('Cancel')}
          </Button>
          <Button type="submit" busy={isSubmitting}>
            {t('Create link')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

function CopyButton({ text }: { text: string }) {
  const [copied, setCopied] = useState(false)
  return (
    <Button
      onClick={() =>
        navigator.clipboard
          .writeText(text)
          .then(() => setCopied(true))
          .catch(() => toast(t('Copying was blocked. Select the link and copy it.'), 'error'))
      }
    >
      {copied ? <Check aria-hidden className="size-4" /> : <Copy aria-hidden className="size-4" />}
      {copied ? t('Copied') : t('Copy link')}
    </Button>
  )
}
