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
import { t } from '@/lib/i18n'

export function SettingsPage() {
  const workspace = useWorkspace()
  return (
    <div className="max-w-2xl space-y-8">
      <h1 className="text-2xl font-semibold">{t('Workspace settings')}</h1>
      <Section title={t('General')}>
        <WorkspaceForm
          name={workspace.name}
          submitLabel={t('Save name')}
          onSave={async (values) => {
            await renameWorkspace(workspace.id, values)
            toast(t('Workspace renamed'))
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
    <Section title={t('Ownership')}>
      {isPending ? (
        <RowsSkeleton rows={1} />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : candidates.length === 0 ? (
        <p className="text-ink-muted">{t('Invite someone first to be able to transfer ownership.')}</p>
      ) : (
        <div className="space-y-5">
          <SelectField label={t('New owner')} value={successorId} onChange={(e) => setSuccessorId(e.target.value)}>
            <option value="">{t('Choose a member')}</option>
            {candidates.map((m) => (
              <option key={m.userId} value={m.userId}>
                {m.fullName} ({m.email})
              </option>
            ))}
          </SelectField>
          <Button variant="danger" disabled={!successor} onClick={() => setConfirming(true)}>
            {t('Transfer ownership')}
          </Button>
        </div>
      )}
      {successor && confirming && (
        <ConfirmDialog
          title={t('Make {name} the owner?', { name: successor.fullName })}
          confirmLabel={t('Transfer ownership')}
          onClose={() => setConfirming(false)}
          onConfirm={async () => {
            await transferOwnership(workspace.id, successor.userId)
            toast(t('{name} now owns {workspace}', { name: successor.fullName, workspace: workspace.name }))
          }}
        >
          {t('You become an admin and lose access to these settings. Only the new owner can reverse this.')}
        </ConfirmDialog>
      )}
    </Section>
  )
}
