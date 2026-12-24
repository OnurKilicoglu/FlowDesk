import { Navigate, useNavigate } from 'react-router'
import { PageSkeleton } from '@/components/ui/States'
import { useSession } from '@/features/auth/session'
import { createWorkspace, useWorkspaces } from './api'
import { WorkspaceForm } from './WorkspaceForm'
import { t } from '@/lib/i18n'

export function CreateWorkspacePage() {
  const navigate = useNavigate()
  return (
    <div className="max-w-md">
      <h1 className="mb-8 text-2xl font-semibold">{t('New workspace')}</h1>
      <WorkspaceForm
        submitLabel={t('Create workspace')}
        onSave={async (values) => navigate(`/w/${(await createWorkspace(values)).slug}`)}
      />
    </div>
  )
}

/** First screen for someone who belongs to no workspace yet. */
export function OnboardingPage() {
  const { user } = useSession()
  const { data, isPending } = useWorkspaces()
  if (isPending) return <PageSkeleton />
  if (data?.length) return <Navigate to="/" replace />

  return (
    <div className="mx-auto max-w-md py-10 md:py-20">
      <h1 className="text-2xl font-semibold">{t('Create your first workspace')}</h1>
      <p className="mt-2 mb-8 text-ink-muted">
        {t(
          'A workspace holds your team and its work. Joining an existing one? Open the invitation link sent to {email}.',
          { email: user?.email ?? '' },
        )}
      </p>
      <WorkspaceForm submitLabel={t('Create workspace')} onSave={createWorkspace} />
    </div>
  )
}
