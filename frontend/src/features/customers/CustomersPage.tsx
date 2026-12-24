import { ArrowDown, ArrowUp, Plus } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { Badge } from '@/components/ui/Badge'
import { Button } from '@/components/ui/Button'
import { Pagination } from '@/components/ui/Pagination'
import { SearchField } from '@/components/ui/SearchField'
import { SelectField } from '@/components/ui/SelectField'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { formatDate } from '@/lib/format'
import { t } from '@/lib/i18n'
import { useListParams } from '@/lib/listParams'
import { customerStatuses, useCustomers } from './api'
import { CustomerDialog } from './CustomerDialog'

export function CustomersPage() {
  const workspace = useWorkspace()
  const navigate = useNavigate()
  const { get, page, set } = useListParams()
  const [adding, setAdding] = useState(false)
  const query = {
    search: get('search'),
    status: get('status'),
    archived: get('archived') === 'true',
    sort: get('sort') || 'Name',
    descending: get('descending') === 'true',
    page,
  }
  const { data, isPending, isPlaceholderData, refetch } = useCustomers(workspace.id, query)
  const isFiltered = query.search !== '' || query.status !== '' || query.archived

  const sortHeader = (sort: string, label: string) => {
    const active = query.sort === sort
    const Icon = query.descending ? ArrowDown : ArrowUp
    return (
      <th scope="col" aria-sort={active ? (query.descending ? 'descending' : 'ascending') : 'none'} className="px-5">
        <button
          type="button"
          onClick={() => set({ sort, descending: active && !query.descending ? 'true' : '' })}
          className="flex h-11 cursor-pointer items-center gap-1.5 font-medium hover:text-ink"
        >
          {label}
          {active && <Icon aria-hidden className="size-3.5" />}
        </button>
      </th>
    )
  }

  return (
    <div className="max-w-6xl space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">{t('Customers')}</h1>
        {workspace.role !== 'Member' && (
          <Button onClick={() => setAdding(true)}>
            <Plus aria-hidden className="size-4" />
            {t('New customer')}
          </Button>
        )}
      </div>

      <div className="grid items-end gap-4 sm:grid-cols-[1fr_12rem_auto]">
        <SearchField value={query.search} onChange={(search) => set({ search })} />
        <SelectField label={t('Status')} value={query.status} onChange={(e) => set({ status: e.target.value })}>
          <option value="">{t('All statuses')}</option>
          {Object.entries(customerStatuses).map(([value, { text }]) => (
            <option key={value} value={value}>
              {t(text)}
            </option>
          ))}
        </SelectField>
        <label className="flex h-11 cursor-pointer items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={query.archived}
            onChange={(e) => set({ archived: e.target.checked ? 'true' : '' })}
            className="size-4 accent-accent"
          />
          {t('Show archived')}
        </label>
      </div>

      {isPending ? (
        <RowsSkeleton rows={5} />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : data.items.length === 0 ? (
        <EmptyState>{isFiltered ? t('No customers match.') : t('No customers yet.')}</EmptyState>
      ) : (
        <div className={`overflow-x-auto rounded-xl border border-line bg-surface ${isPlaceholderData ? 'opacity-60' : ''}`}>
          <table className="w-full text-left text-sm">
            <thead className="border-b border-line text-ink-muted">
              <tr>
                {sortHeader('Name', t('Name'))}
                <th scope="col" className="hidden px-5 font-medium md:table-cell">
                  {t('Contact')}
                </th>
                <th scope="col" className="hidden px-5 font-medium lg:table-cell">
                  {t('Industry')}
                </th>
                <th scope="col" className="px-5 font-medium">
                  {t('Status')}
                </th>
                <th scope="col" className="hidden px-5 text-right font-medium sm:table-cell">
                  {t('Projects')}
                </th>
                {sortHeader('CreatedAt', t('Created'))}
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {data.items.map((c) => (
                <tr key={c.id} className="relative hover:bg-canvas">
                  <td className="max-w-64 px-5 py-3.5">
                    <Link to={c.id} className="block truncate text-base font-medium after:absolute after:inset-0">
                      {c.companyName}
                    </Link>
                    {c.email && <span className="block truncate text-ink-muted">{c.email}</span>}
                  </td>
                  <td className="hidden px-5 md:table-cell">{c.contactName}</td>
                  <td className="hidden px-5 lg:table-cell">{c.industry}</td>
                  <td className="px-5">
                    <Badge {...customerStatuses[c.status]} />
                  </td>
                  <td className="hidden px-5 text-right tabular-nums sm:table-cell">{c.projectCount}</td>
                  <td className="px-5 whitespace-nowrap text-ink-muted">{formatDate(c.createdAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && data.total > 0 && (
        <Pagination page={page} pageSize={data.pageSize} total={data.total} onChange={(p) => set({ page: String(p) })} />
      )}
      {adding && <CustomerDialog onClose={() => setAdding(false)} onSaved={(c) => navigate(c.id)} />}
    </div>
  )
}
