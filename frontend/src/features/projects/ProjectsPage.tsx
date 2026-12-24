import { LayoutGrid, List, Plus } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { Button } from '@/components/ui/Button'
import { Pagination } from '@/components/ui/Pagination'
import { SearchField } from '@/components/ui/SearchField'
import { SelectField } from '@/components/ui/SelectField'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { ViewToggle } from '@/components/ui/ViewToggle'
import { useCustomerOptions } from '@/features/customers/api'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { t } from '@/lib/i18n'
import { useListParams } from '@/lib/listParams'
import { useStoredChoice } from '@/lib/storedChoice'
import { priorities, projectStatuses, useProjects } from './api'
import { ProjectDialog } from './ProjectDialog'
import { ProjectCards, ProjectTable } from './ProjectTable'

export function ProjectsPage() {
  const workspace = useWorkspace()
  const navigate = useNavigate()
  const { get, page, set } = useListParams()
  const [view, setView] = useStoredChoice('flowdesk.projects', ['cards', 'list'])
  const [adding, setAdding] = useState(false)
  const customers = useCustomerOptions(workspace.id)
  const filters = {
    search: get('search'),
    status: get('status'),
    priority: get('priority'),
    customerId: get('customerId'),
  }
  const sort = get('sort') || 'Name'
  const { data, isPending, isPlaceholderData, refetch } = useProjects(workspace.id, {
    ...filters,
    sort,
    descending: sort === 'CreatedAt',
    page,
    pageSize: 18,
  })

  return (
    <div className="max-w-6xl space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">{t('Projects')}</h1>
        <div className="flex flex-wrap items-center gap-3">
          <ViewToggle
            value={view}
            onChange={setView}
            options={[
              { value: 'cards', label: 'Cards', icon: LayoutGrid },
              { value: 'list', label: 'List', icon: List },
            ]}
          />
          {workspace.role !== 'Member' && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden className="size-4" />
              {t('New project')}
            </Button>
          )}
        </div>
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4 2xl:grid-cols-[1fr_repeat(4,10rem)]">
        <div className="sm:col-span-2 lg:col-span-4 2xl:col-span-1">
          <SearchField value={filters.search} onChange={(search) => set({ search })} />
        </div>
        <SelectField label={t('Status')} value={filters.status} onChange={(e) => set({ status: e.target.value })}>
          <option value="">{t('All statuses')}</option>
          {Object.entries(projectStatuses).map(([value, { text }]) => (
            <option key={value} value={value}>
              {t(text)}
            </option>
          ))}
        </SelectField>
        <SelectField label={t('Priority')} value={filters.priority} onChange={(e) => set({ priority: e.target.value })}>
          <option value="">{t('All priorities')}</option>
          {Object.entries(priorities).map(([value, { text }]) => (
            <option key={value} value={value}>
              {t(text)}
            </option>
          ))}
        </SelectField>
        <SelectField label={t('Customer')} value={filters.customerId} onChange={(e) => set({ customerId: e.target.value })}>
          <option value="">{t('All customers')}</option>
          {customers.data?.map((c) => (
            <option key={c.id} value={c.id}>
              {c.companyName}
            </option>
          ))}
        </SelectField>
        <SelectField label={t('Sort')} value={sort} onChange={(e) => set({ sort: e.target.value })}>
          <option value="Name">{t('Name')}</option>
          <option value="DueDate">{t('End date')}</option>
          <option value="CreatedAt">{t('Newest first')}</option>
        </SelectField>
      </div>

      {isPending ? (
        <RowsSkeleton rows={4} />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : data.items.length === 0 ? (
        <EmptyState>{Object.values(filters).some(Boolean) ? t('No projects match.') : t('No projects yet.')}</EmptyState>
      ) : (
        <div className={isPlaceholderData ? 'opacity-60' : ''}>
          {view === 'cards' ? <ProjectCards projects={data.items} /> : <ProjectTable projects={data.items} />}
        </div>
      )}
      {data && data.total > 0 && (
        <Pagination page={page} pageSize={data.pageSize} total={data.total} onChange={(p) => set({ page: String(p) })} />
      )}
      {adding && <ProjectDialog onClose={() => setAdding(false)} onSaved={(p) => navigate(p.id)} />}
    </div>
  )
}
