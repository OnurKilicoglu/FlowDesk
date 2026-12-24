import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Link, useLocation } from 'react-router'
import { Button } from '@/components/ui/Button'
import { FormError, TextField } from '@/components/ui/TextField'
import { showServerError } from '@/lib/forms'
import { register } from './api'
import { registerSchema } from './schemas'

export function RegisterPage() {
  const state = useLocation().state as { email?: string } | null
  const form = useForm({
    resolver: zodResolver(registerSchema),
    defaultValues: { fullName: '', email: state?.email ?? '', password: '' },
  })
  const { errors, isSubmitting } = form.formState

  return (
    <>
      <h1 className="text-2xl font-semibold">Create your account</h1>
      <form
        noValidate
        className="mt-8 space-y-5"
        onSubmit={form.handleSubmit((values) => register(values).catch((error) => showServerError(form, error)))}
      >
        <FormError message={errors.root?.message} />
        <TextField label="Full name" autoComplete="name" error={errors.fullName?.message} {...form.register('fullName')} />
        <TextField label="Email" type="email" autoComplete="email" error={errors.email?.message} {...form.register('email')} />
        <TextField
          label="Password"
          type="password"
          autoComplete="new-password"
          hint="At least 10 characters"
          error={errors.password?.message}
          {...form.register('password')}
        />
        <Button type="submit" busy={isSubmitting} className="w-full">
          Create account
        </Button>
      </form>
      <p className="mt-6 text-sm text-ink-muted">
        Already have an account?{' '}
        <Link to="/login" state={state} className="font-medium text-accent hover:underline">
          Sign in
        </Link>
      </p>
    </>
  )
}
