import { useState, type ReactNode } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import { Button } from '@/components/ui/Button'
import { RowsSkeleton } from '@/components/ui/States'
import { FormError } from '@/components/ui/TextField'
import { logout } from '@/features/auth/api'
import { useSession } from '@/features/auth/session'
import { errorMessage } from '@/lib/api'
import { acceptInvitation, useInvitationPreview } from './api'
import { t } from '@/lib/i18n'

export function AcceptInvitationPage() {
  const location = useLocation()
  const token = location.hash.slice(1)
  const { data, error, isLoading } = useInvitationPreview(token)
  const { user } = useSession()
  const navigate = useNavigate()
  const [busy, setBusy] = useState(false)
  const [failure, setFailure] = useState<string>()

  const run = (action: () => Promise<unknown>) => {
    setBusy(true)
    setFailure(undefined)
    action()
      .catch((e) => setFailure(errorMessage(e)))
      .finally(() => setBusy(false))
  }

  if (isLoading) return <RowsSkeleton rows={2} />
  if (!data) {
    return (
      <Message title={t('This invitation can’t be used')}>
        <p className="text-ink-muted">{token ? errorMessage(error) : t('The link is incomplete.')}</p>
        <p className="mt-2 text-ink-muted">{t('Ask the person who invited you for a new link.')}</p>
        <Link to="/" className="mt-6 inline-block font-medium text-accent hover:underline">
          {t('Go to FlowDesk')}
        </Link>
      </Message>
    )
  }

  // Signing in or registering returns here, with the token still in the fragment.
  const state = { from: `/invite${location.hash}`, email: data.email }
  return (
    <Message title={t('Join {name}', { name: data.workspaceName })}>
      <p className="text-ink-muted">
        {t(data.role === 'Admin' ? '{name} invited {email} as an admin.' : '{name} invited {email} as a member.', {
          name: data.invitedBy,
          email: data.email,
        })}
      </p>
      <div className="mt-8 space-y-4">
        <FormError message={failure} />
        {!user ? (
          <div className="flex flex-wrap items-center gap-5">
            <Button onClick={() => navigate('/register', { state })}>{t('Create account')}</Button>
            <Link to="/login" state={state} className="font-medium text-accent hover:underline">
              {t('I have an account')}
            </Link>
          </div>
        ) : user.email === data.email ? (
          <Button
            busy={busy}
            onClick={() => run(async () => navigate(`/w/${(await acceptInvitation(token)).slug}`))}
          >
            {t('Join workspace')}
          </Button>
        ) : (
          <>
            <p>{t('You’re signed in as {email}.', { email: user.email })}</p>
            <Button busy={busy} onClick={() => run(logout)}>
              {t('Use another account')}
            </Button>
          </>
        )}
      </div>
    </Message>
  )
}

function Message({ title, children }: { title: string; children: ReactNode }) {
  return (
    <>
      <h1 className="mb-2 text-2xl font-semibold break-words">{title}</h1>
      {children}
    </>
  )
}
