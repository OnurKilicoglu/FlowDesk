import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Link, useLocation } from 'react-router'
import { Button } from '@/components/ui/Button'
import { FormError, TextField } from '@/components/ui/TextField'
import { showServerError } from '@/lib/forms'
import { login } from './api'
import { loginSchema } from './schemas'

export function LoginPage() {
  const state = useLocation().state as { email?: string } | null
  const form = useForm({ resolver: zodResolver(loginSchema), defaultValues: { email: state?.email ?? '', password: '' } })
  const { errors, isSubmitting } = form.formState

  return (
    <>
      <h1 className="text-2xl font-semibold">Sign in</h1>
      <form
        noValidate
        className="mt-8 space-y-5"
        onSubmit={form.handleSubmit((values) => login(values).catch((error) => showServerError(form, error)))}
      >
        <FormError message={errors.root?.message} />
        <TextField label="Email" type="email" autoComplete="email" error={errors.email?.message} {...form.register('email')} />
        <TextField
          label="Password"
          type="password"
          autoComplete="current-password"
          error={errors.password?.message}
          {...form.register('password')}
        />
        <Button type="submit" busy={isSubmitting} className="w-full">
          Sign in
        </Button>
      </form>
      <p className="mt-6 text-sm text-ink-muted">
        New to FlowDesk?{' '}
        <Link to="/register" state={state} className="font-medium text-accent hover:underline">
          Create an account
        </Link>
      </p>
    </>
  )
}
