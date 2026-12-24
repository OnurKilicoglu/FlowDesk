import { useState } from 'react'
import { Button } from '@/components/ui/Button'
import { ConfirmDialog } from '@/components/ui/Dialog'
import { Section } from '@/components/ui/Section'
import { SelectField } from '@/components/ui/SelectField'
import { LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { toast } from '@/components/ui/toast'
import { transferOwnership, useMembers } from '@/features/members/api'
import { renameWorkspace } from './api'
import { WorkspaceForm } from './WorkspaceForm'
import { useWorkspace } from './WorkspaceRoutes'

export function SettingsPage() {
  const workspace = useWorkspace()
  return (
    <div className="max-w-2xl space-y-8">
      <h1 className="text-2xl font-semibold">Workspace settings</h1>
      <Section title="General">
        <WorkspaceForm
          name={workspace.name}
          submitLabel="Save name"
          onSave={async (values) => {
            await renameWorkspace(workspace.id, values)
            toast('Workspace renamed')
          }}
        />
      </Section>
      <TransferOwnership />
    </div>
  )
}

function TransferOwnership() {
  const workspace = useWorkspace()
  const { data, isPending, refetch } = useMembers(workspace.id)
  const [successorId, setSuccessorId] = useState('')
  const [confirming, setConfirming] = useState(false)
  const candidates = data?.filter((m) => m.role !== 'Owner') ?? []
  const successor = candidates.find((m) => m.userId === successorId)

  return (
    <Section title="Ownership">
      {isPending ? (
        <RowsSkeleton rows={1} />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : candidates.length === 0 ? (
        <p className="text-ink-muted">Invite someone first to be able to transfer ownership.</p>
      ) : (
        <div className="space-y-5">
          <SelectField label="New owner" value={successorId} onChange={(e) => setSuccessorId(e.target.value)}>
            <option value="">Choose a member</option>
            {candidates.map((m) => (
              <option key={m.userId} value={m.userId}>
                {m.fullName} ({m.email})
              </option>
            ))}
          </SelectField>
          <Button variant="danger" disabled={!successor} onClick={() => setConfirming(true)}>
            Transfer ownership
          </Button>
        </div>
      )}
      {successor && confirming && (
        <ConfirmDialog
          title={`Make ${successor.fullName} the owner?`}
          confirmLabel="Transfer ownership"
          onClose={() => setConfirming(false)}
          onConfirm={async () => {
            await transferOwnership(workspace.id, successor.userId)
            toast(`${successor.fullName} now owns ${workspace.name}`)
          }}
        >
          You become an admin and lose access to these settings. Only the new owner can reverse this.
        </ConfirmDialog>
      )}
    </Section>
  )
}
