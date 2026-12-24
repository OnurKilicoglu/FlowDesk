import { Plus } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { useNavigate, useParams } from 'react-router'
import { Badge } from '@/components/ui/Badge'
import { BackLink } from '@/components/ui/BackLink'
import { Button } from '@/components/ui/Button'
import { ConfirmDialog } from '@/components/ui/Dialog'
import { Section } from '@/components/ui/Section'
import { SelectField } from '@/components/ui/SelectField'
import { EmptyState, LoadFailed, PageSkeleton, RowsSkeleton } from '@/components/ui/States'
import { toast } from '@/components/ui/toast'
import { ActivityFeed } from '@/features/activity/ActivityFeed'
import { useProjects } from '@/features/projects/api'
import { ProjectDialog } from '@/features/projects/ProjectDialog'
import { ProjectTable } from '@/features/projects/ProjectTable'
import { AccessDenied, useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { errorMessage, isMissing } from '@/lib/api'
import { formatDate } from '@/lib/format'
import { t } from '@/lib/i18n'
import {
  customerStatuses, deleteCustomer, saveCustomer, setCustomerArchived, useCustomer, type Customer, type CustomerStatus,
} from './api'
import { CustomerDialog } from './CustomerDialog'

export function CustomerPage() {
  const workspace = useWorkspace()
  const { customerId = '' } = useParams()
  const { data, isPending, error, refetch } = useCustomer(workspace.id, customerId)
  if (isPending) return <PageSkeleton />
  if (!data) return isMissing(error) ? <AccessDenied /> : <LoadFailed onRetry={refetch} />
  return <CustomerView customer={data} />
}

function CustomerView({ customer }: { customer: Customer }) {
  const workspace = useWorkspace()
  const navigate = useNavigate()
  const [dialog, setDialog] = useState<'edit' | 'delete' | 'project' | null>(null)
  const canManage = workspace.role !== 'Member'
  const close = () => setDialog(null)

  const run = (action: Promise<unknown>, done: string) =>
    action.then(() => toast(done)).catch((error) => toast(errorMessage(error), 'error'))

  return (
    <div className="max-w-5xl space-y-6">
      <BackLink to="..">{t('Customers')}</BackLink>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div className="flex min-w-0 flex-wrap items-center gap-3">
          <h1 className="text-2xl font-semibold break-words">{customer.companyName}</h1>
          {customer.archivedAt ? (
            <Badge text="Archived" tone="gray" />
          ) : (
            !canManage && <Badge {...customerStatuses[customer.status]} />
          )}
        </div>
        {canManage && (
          <div className="flex flex-wrap items-center gap-2">
            {!customer.archivedAt && (
              <div className="w-40">
                <SelectField
                  label={t('Status')}
                  hideLabel
                  value={customer.status}
                  onChange={(e) =>
                    run(
                      saveCustomer(workspace.id, customer.id, { ...customer, status: e.target.value as CustomerStatus }),
                      t('Customer saved'),
                    )
                  }
                >
                  {Object.entries(customerStatuses).map(([value, { text }]) => (
                    <option key={value} value={value}>
                      {t(text)}
                    </option>
                  ))}
                </SelectField>
              </div>
            )}
            <Button variant="quiet" onClick={() => setDialog('edit')}>
              {t('Edit')}
            </Button>
            <Button
              variant="quiet"
              onClick={() =>
                run(
                  setCustomerArchived(workspace.id, customer.id, !customer.archivedAt),
                  customer.archivedAt ? t('Customer restored') : t('Customer archived'),
                )
              }
            >
              {customer.archivedAt ? t('Restore') : t('Archive')}
            </Button>
            <Button
              variant="quiet"
              disabled={customer.projectCount > 0}
              title={customer.projectCount > 0 ? t('Has projects, so it can only be archived.') : undefined}
              onClick={() => setDialog('delete')}
            >
              {t('Delete')}
            </Button>
          </div>
        )}
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Section title={t('Contact')}>
          <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-3 text-sm">
            <Detail name={t('Contact')}>{customer.contactName}</Detail>
            <Detail name={t('Email')}>
              {customer.email && (
                <a href={`mailto:${customer.email}`} className="text-accent hover:underline">
                  {customer.email}
                </a>
              )}
            </Detail>
            <Detail name={t('Phone')}>
              {customer.phone && (
                <a href={`tel:${customer.phone.replace(/[^+\d]/g, '')}`} className="text-accent hover:underline">
                  {customer.phone}
                </a>
              )}
            </Detail>
            <Detail name={t('Industry')}>{customer.industry}</Detail>
            <Detail name={t('Address')}>{customer.address}</Detail>
            <Detail name={t('Created')}>{formatDate(customer.createdAt)}</Detail>
          </dl>
        </Section>
        <Section title={t('Notes')}>
          {customer.notes ? (
            <p className="break-words whitespace-pre-wrap">{customer.notes}</p>
          ) : (
            <p className="text-ink-muted">{t('No notes.')}</p>
          )}
        </Section>
      </div>

      <section className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <h2 className="text-lg font-semibold">{t('Projects')}</h2>
          {canManage && !customer.archivedAt && (
            <Button onClick={() => setDialog('project')}>
              <Plus aria-hidden className="size-4" />
              {t('New project')}
            </Button>
          )}
        </div>
        <CustomerProjects customerId={customer.id} />
      </section>

      <Section title={t('History')}>
        <ActivityFeed entityId={customer.id} pageSize={10} linked={false} />
      </Section>

      {dialog === 'edit' && <CustomerDialog customer={customer} onClose={close} />}
      {dialog === 'project' && (
        <ProjectDialog
          customerId={customer.id}
          onClose={close}
          onSaved={(p) => navigate(`/w/${workspace.slug}/projects/${p.id}`)}
        />
      )}
      {dialog === 'delete' && (
        <ConfirmDialog
          title={t('Delete {name}?', { name: customer.companyName })}
          confirmLabel={t('Delete customer')}
          onClose={close}
          onConfirm={async () => {
            await deleteCustomer(workspace.id, customer.id)
            toast(t('Customer deleted'))
            navigate(`/w/${workspace.slug}/customers`, { replace: true })
          }}
        >
          {t('This cannot be undone.')}
        </ConfirmDialog>
      )}
    </div>
  )
}

function Detail({ name, children }: { name: string; children: ReactNode }) {
  return (
    <>
      <dt className="text-ink-muted">{name}</dt>
      <dd className="min-w-0 break-words">{children || '-'}</dd>
    </>
  )
}

function CustomerProjects({ customerId }: { customerId: string }) {
  const workspace = useWorkspace()
  const { data, isPending, refetch } = useProjects(workspace.id, { customerId, sort: 'CreatedAt', descending: true, pageSize: 100 })
  if (isPending) return <RowsSkeleton rows={2} />
  if (!data) return <LoadFailed onRetry={refetch} />
  return data.items.length === 0 ? <EmptyState>{t('No projects yet.')}</EmptyState> : <ProjectTable projects={data.items} />
}
