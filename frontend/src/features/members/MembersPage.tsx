import { UserPlus } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/Button'
import { ConfirmDialog } from '@/components/ui/Dialog'
import { SelectField } from '@/components/ui/SelectField'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { TextField } from '@/components/ui/TextField'
import { toast } from '@/components/ui/toast'
import { useSession } from '@/features/auth/session'
import { InvitationList } from '@/features/invitations/InvitationList'
import { InviteDialog } from '@/features/invitations/InviteDialog'
import type { Role } from '@/features/workspaces/api'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { errorMessage } from '@/lib/api'
import { formatDate } from '@/lib/format'
import { changeRole, leaveWorkspace, removeMember, useMembers, type Member } from './api'

export function MembersPage() {
  const workspace = useWorkspace()
  const [inviting, setInviting] = useState(false)
  // Mirrors the server's policy to hide what would be refused; it does not replace it.
  const canInvite = workspace.role !== 'Member'

  return (
    <div className="max-w-5xl space-y-10">
      <div className="space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <h1 className="text-2xl font-semibold">Members</h1>
          {canInvite && (
            <Button onClick={() => setInviting(true)}>
              <UserPlus aria-hidden className="size-4" />
              Invite
            </Button>
          )}
        </div>
        <MemberList />
      </div>
      {canInvite && <InvitationList />}
      {inviting && <InviteDialog workspace={workspace} onClose={() => setInviting(false)} />}
    </div>
  )
}

function MemberList() {
  const workspace = useWorkspace()
  const { user } = useSession()
  const { data, isPending, refetch } = useMembers(workspace.id)
  const [search, setSearch] = useState('')
  const [role, setRole] = useState<Role | ''>('')
  const [removing, setRemoving] = useState<Member | null>(null)

  if (isPending) return <RowsSkeleton />
  if (!data) return <LoadFailed onRetry={refetch} />

  const term = search.trim().toLowerCase()
  const visible = data.filter(
    (m) => (!role || m.role === role) && `${m.fullName} ${m.email}`.toLowerCase().includes(term),
  )
  const isSelf = (m: Member) => m.userId === user?.id
  const canRemove = (m: Member) =>
    m.role !== 'Owner' &&
    (isSelf(m) || workspace.role === 'Owner' || (workspace.role === 'Admin' && m.role === 'Member'))

  const setMemberRole = (m: Member, next: Role) =>
    changeRole(workspace.id, m.userId, next)
      .then(() => toast(`${m.fullName} is now ${next === 'Admin' ? 'an admin' : 'a member'}`))
      .catch((error) => toast(errorMessage(error), 'error'))

  return (
    <>
      <div className="grid gap-4 sm:grid-cols-[1fr_12rem]">
        <TextField label="Search" type="search" value={search} onChange={(e) => setSearch(e.target.value)} />
        <SelectField label="Role" value={role} onChange={(e) => setRole(e.target.value as Role | '')}>
          <option value="">All roles</option>
          <option>Owner</option>
          <option>Admin</option>
          <option>Member</option>
        </SelectField>
      </div>
      {visible.length === 0 ? (
        <EmptyState>No members match.</EmptyState>
      ) : (
        <ul aria-label="Members" className="divide-y divide-line rounded-xl border border-line bg-surface">
          {visible.map((m) => (
            <li key={m.userId} className="flex flex-wrap items-center gap-x-6 gap-y-2 px-5 py-4">
              <div className="min-w-0 flex-1 basis-56">
                <p className="truncate font-medium">
                  {m.fullName}
                  {isSelf(m) && <span className="font-normal text-ink-muted"> (you)</span>}
                </p>
                <p className="truncate text-sm text-ink-muted">{m.email}</p>
              </div>
              <p className="hidden w-36 text-sm text-ink-muted lg:block">Joined {formatDate(m.joinedAt)}</p>
              <div className="w-32">
                {workspace.role === 'Owner' && m.role !== 'Owner' ? (
                  <SelectField
                    label={`Role of ${m.fullName}`}
                    hideLabel
                    value={m.role}
                    onChange={(e) => setMemberRole(m, e.target.value as Role)}
                  >
                    <option>Admin</option>
                    <option>Member</option>
                  </SelectField>
                ) : (
                  <span className="text-sm sm:px-3">{m.role}</span>
                )}
              </div>
              <div className="w-24 text-right">
                {canRemove(m) && (
                  <Button
                    variant="quiet"
                    aria-label={isSelf(m) ? 'Leave workspace' : `Remove ${m.fullName}`}
                    onClick={() => setRemoving(m)}
                  >
                    {isSelf(m) ? 'Leave' : 'Remove'}
                  </Button>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
      {removing && (
        <ConfirmDialog
          title={isSelf(removing) ? `Leave ${workspace.name}?` : `Remove ${removing.fullName}?`}
          confirmLabel={isSelf(removing) ? 'Leave workspace' : 'Remove member'}
          onClose={() => setRemoving(null)}
          onConfirm={async () => {
            if (isSelf(removing)) {
              await leaveWorkspace(workspace.id, removing.userId)
              toast(`You left ${workspace.name}`)
            } else {
              await removeMember(workspace.id, removing.userId)
              toast(`${removing.fullName} was removed`)
            }
          }}
        >
          Access ends immediately. Coming back takes a new invitation.
        </ConfirmDialog>
      )}
    </>
  )
}
