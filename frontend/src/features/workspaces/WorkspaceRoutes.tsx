import { ShieldX } from 'lucide-react'
import { useEffect } from 'react'
import { Link, Navigate, Outlet, useOutletContext, useParams } from 'react-router'
import { LoadFailed, PageSkeleton } from '@/components/ui/States'
import { pickWorkspace, rememberWorkspace, useWorkspaces, type Role, type Workspace } from './api'
import { t } from '@/lib/i18n'

/** "/" opens the last used workspace, or onboarding when there is none. */
export function HomeRedirect() {
  const { data, isPending, refetch } = useWorkspaces()
  if (isPending) return <PageSkeleton />
  if (!data) return <LoadFailed onRetry={refetch} />
  const workspace = pickWorkspace(data)
  return <Navigate to={workspace ? `/w/${workspace.slug}` : '/onboarding'} replace />
}

/** Provides the workspace named in the URL to its pages. The server enforces access independently. */
export function WorkspaceBoundary() {
  const { slug } = useParams()
  const { data, isPending, refetch } = useWorkspaces()
  const workspace = data?.find((w) => w.slug === slug)

  useEffect(() => {
    if (workspace) rememberWorkspace(workspace.slug)
  }, [workspace])

  if (isPending) return <PageSkeleton />
  if (!data) return <LoadFailed onRetry={refetch} />
  // The key drops form state and search text when switching workspaces.
  return workspace ? <Outlet key={workspace.id} context={workspace} /> : <AccessDenied />
}

export const useWorkspace = () => useOutletContext<Workspace>()

export function RequireRole({ role }: { role: Role }) {
  const workspace = useWorkspace()
  return workspace.role === role ? <Outlet context={workspace} /> : <AccessDenied />
}

export function AccessDenied() {
  return (
    <div className="mx-auto grid max-w-sm justify-items-center gap-3 py-24 text-center">
      <ShieldX aria-hidden className="size-10 text-ink-muted" />
      <h1 className="text-xl font-semibold">{t('You don’t have access')}</h1>
      <p className="text-ink-muted">{t('This page doesn’t exist, or your role doesn’t include it.')}</p>
      <Link to="/" className="mt-2 font-medium text-accent hover:underline">
        {t('Go to your workspace')}
      </Link>
    </div>
  )
}
