import { useEffect, useState } from 'react'
import { Navigate, Outlet, useLocation } from 'react-router'
import { Button } from '@/components/ui/Button'
import { refreshSession } from '@/lib/api'
import { queryClient } from '@/lib/queryClient'
import { useSession } from './session'
import { t } from '@/lib/i18n'

/** Restores the session from the refresh cookie before any route decides who is signed in. */
export function SessionBoundary() {
  const { status } = useSession()
  const [failed, setFailed] = useState(false)

  const restore = () => {
    setFailed(false)
    refreshSession().catch((error) => setFailed(error.status !== 401))
  }

  useEffect(() => {
    if (status === 'loading') restore()
    // Only on first load; later renewals happen inside the API client.
  }, [])

  // Cached data belongs to whoever was signed in; the next user must never see it.
  useEffect(() => {
    if (status === 'anonymous') queryClient.removeQueries({ predicate: (q) => q.queryKey[0] !== 'invitation' })
  }, [status])

  if (status !== 'loading') return <Outlet />
  if (failed) {
    return (
      <main className="grid min-h-dvh place-content-center justify-items-center gap-4 p-6 text-center">
        <h1 className="text-xl font-semibold">{t('FlowDesk is unreachable')}</h1>
        <Button onClick={restore}>{t('Try again')}</Button>
      </main>
    )
  }
  return (
    <div role="status" aria-label={t('Loading')} className="flex min-h-dvh motion-safe:animate-pulse">
      <div className="hidden w-60 bg-sidebar md:block" />
      <div className="flex-1 space-y-6 p-10">
        <div className="h-8 w-48 rounded-md bg-line" />
        <div className="h-56 max-w-2xl rounded-xl bg-line" />
      </div>
    </div>
  )
}

export function RequireAuth() {
  const { status } = useSession()
  const location = useLocation()
  return status === 'authenticated' ? <Outlet /> : <Navigate to="/login" replace state={{ from: location.pathname + location.hash }} />
}

export function RequireAnonymous() {
  const { status } = useSession()
  const from = (useLocation().state as { from?: string } | null)?.from
  return status === 'authenticated' ? <Navigate to={from ?? '/'} replace /> : <Outlet />
}
