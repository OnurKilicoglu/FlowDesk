import { zodResolver } from '@hookform/resolvers/zod'
import type { ReactNode } from 'react'
import { useForm } from 'react-hook-form'
import { z } from '@/lib/zod'
import { Button } from '@/components/ui/Button'
import { FormError, TextField } from '@/components/ui/TextField'
import { toast } from '@/components/ui/toast'
import { fullName, newPassword } from '@/features/auth/schemas'
import { setAuthenticated, setUser, useSession, type AuthResponse, type User } from '@/features/auth/session'
import { request } from '@/lib/api'
import { showServerError } from '@/lib/forms'

const profileSchema = z.object({ fullName })
const passwordSchema = z
  .object({ currentPassword: z.string().min(1, 'Enter your current password.'), newPassword })
  .refine((v) => v.currentPassword !== v.newPassword, {
    path: ['newPassword'],
    message: 'Choose a password you are not using now.',
  })

export function AccountPage() {
  const { user } = useSession()
  if (!user) return null

  return (
    <div className="max-w-2xl space-y-8">
      <h1 className="text-2xl font-semibold">Account</h1>
      <ProfileForm user={user} />
      <PasswordForm />
    </div>
  )
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="rounded-xl border border-line bg-surface p-6">
      <h2 className="mb-5 text-lg font-semibold">{title}</h2>
      {children}
    </section>
  )
}

function ProfileForm({ user }: { user: User }) {
  const form = useForm({ resolver: zodResolver(profileSchema), defaultValues: { fullName: user.fullName } })
  const { errors, isSubmitting, isDirty } = form.formState

  const save = form.handleSubmit(async (values) => {
    try {
      const updated = await request<User>('/me', { method: 'PUT', body: values })
      setUser(updated)
      form.reset({ fullName: updated.fullName })
      toast('Profile saved')
    } catch (error) {
      showServerError(form, error)
    }
  })

  return (
    <Section title="Profile">
      <form noValidate className="space-y-5" onSubmit={save}>
        <FormError message={errors.root?.message} />
        <TextField label="Full name" autoComplete="name" error={errors.fullName?.message} {...form.register('fullName')} />
        <TextField label="Email" type="email" value={user.email} readOnly />
        <Button type="submit" busy={isSubmitting} disabled={!isDirty}>
          Save profile
        </Button>
      </form>
    </Section>
  )
}

function PasswordForm() {
  const form = useForm({
    resolver: zodResolver(passwordSchema),
    defaultValues: { currentPassword: '', newPassword: '' },
  })
  const { errors, isSubmitting } = form.formState

  const save = form.handleSubmit(async (values) => {
    try {
      setAuthenticated(await request<AuthResponse>('/me/password', { method: 'PUT', body: values }))
      form.reset()
      toast('Password changed. Other devices were signed out.')
    } catch (error) {
      showServerError(form, error)
    }
  })

  return (
    <Section title="Password">
      <form noValidate className="space-y-5" onSubmit={save}>
        <FormError message={errors.root?.message} />
        <TextField
          label="Current password"
          type="password"
          autoComplete="current-password"
          error={errors.currentPassword?.message}
          {...form.register('currentPassword')}
        />
        <TextField
          label="New password"
          type="password"
          autoComplete="new-password"
          hint="At least 10 characters"
          error={errors.newPassword?.message}
          {...form.register('newPassword')}
        />
        <Button type="submit" busy={isSubmitting}>
          Change password
        </Button>
      </form>
    </Section>
  )
}
