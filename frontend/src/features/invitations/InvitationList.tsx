import { useState } from 'react'
import { Button } from '@/components/ui/Button'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { toast } from '@/components/ui/toast'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { errorMessage } from '@/lib/api'
import { formatDate } from '@/lib/format'
import { revokeInvitation, useInvitations, type Invitation } from './api'
import { t } from '@/lib/i18n'

export function InvitationList() {
  const workspace = useWorkspace()
  const { data, isPending, refetch } = useInvitations(workspace.id)
  const [revoking, setRevoking] = useState<string | null>(null)

  const revoke = (invitation: Invitation) => {
    setRevoking(invitation.id)
    revokeInvitation(workspace.id, invitation.id)
      .then(() => toast(t('Invitation for {email} revoked', { email: invitation.email })))
      .catch((error) => toast(errorMessage(error), 'error'))
      .finally(() => setRevoking(null))
  }

  return (
    <section>
      <h2 className="mb-4 text-lg font-semibold">{t('Invitations')}</h2>
      {isPending ? (
        <RowsSkeleton />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : data.length === 0 ? (
        <EmptyState>{t('No invitations yet.')}</EmptyState>
      ) : (
        <ul aria-label={t('Invitations')} className="divide-y divide-line rounded-xl border border-line bg-surface">
          {data.map((i) => (
            <li key={i.id} className="flex flex-wrap items-center gap-x-6 gap-y-2 px-5 py-4">
              <div className="min-w-0 flex-1 basis-56">
                <p className="truncate font-medium">{i.email}</p>
                <p className="truncate text-sm text-ink-muted">
                  {t('{role}, invited by {name}', { role: t(i.role), name: i.invitedBy })}
                </p>
              </div>
              <p className="w-44 text-sm">
                <span className={i.status === 'Pending' ? 'font-medium text-accent' : 'text-ink-muted'}>{t(i.status)}</span>
                {i.status === 'Pending' && <span className="text-ink-muted"> {t('until {date}', { date: formatDate(i.expiresAt) })}</span>}
              </p>
              <div className="w-24 text-right">
                {i.status === 'Pending' && (workspace.role === 'Owner' || i.role === 'Member') && (
                  <Button
                    variant="quiet"
                    busy={revoking === i.id}
                    aria-label={t('Revoke invitation for {email}', { email: i.email })}
                    onClick={() => revoke(i)}
                  >
                    {t('Revoke')}
                  </Button>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
