import { useState } from 'react'
import { Button } from '@/components/ui/Button'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { toast } from '@/components/ui/toast'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { errorMessage } from '@/lib/api'
import { formatDate } from '@/lib/format'
import { revokeInvitation, useInvitations, type Invitation } from './api'

export function InvitationList() {
  const workspace = useWorkspace()
  const { data, isPending, refetch } = useInvitations(workspace.id)
  const [revoking, setRevoking] = useState<string | null>(null)

  const revoke = (invitation: Invitation) => {
    setRevoking(invitation.id)
    revokeInvitation(workspace.id, invitation.id)
      .then(() => toast(`Invitation for ${invitation.email} revoked`))
      .catch((error) => toast(errorMessage(error), 'error'))
      .finally(() => setRevoking(null))
  }

  return (
    <section>
      <h2 className="mb-4 text-lg font-semibold">Invitations</h2>
      {isPending ? (
        <RowsSkeleton />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : data.length === 0 ? (
        <EmptyState>No invitations yet.</EmptyState>
      ) : (
        <ul aria-label="Invitations" className="divide-y divide-line rounded-xl border border-line bg-surface">
          {data.map((i) => (
            <li key={i.id} className="flex flex-wrap items-center gap-x-6 gap-y-2 px-5 py-4">
              <div className="min-w-0 flex-1 basis-56">
                <p className="truncate font-medium">{i.email}</p>
                <p className="truncate text-sm text-ink-muted">
                  {i.role}, invited by {i.invitedBy}
                </p>
              </div>
              <p className="w-44 text-sm">
                <span className={i.status === 'Pending' ? 'font-medium text-accent' : 'text-ink-muted'}>{i.status}</span>
                {i.status === 'Pending' && <span className="text-ink-muted"> until {formatDate(i.expiresAt)}</span>}
              </p>
              <div className="w-24 text-right">
                {i.status === 'Pending' && (workspace.role === 'Owner' || i.role === 'Member') && (
                  <Button
                    variant="quiet"
                    busy={revoking === i.id}
                    aria-label={`Revoke invitation for ${i.email}`}
                    onClick={() => revoke(i)}
                  >
                    Revoke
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
