import { Pagination } from '@/components/ui/Pagination'
import { SearchField } from '@/components/ui/SearchField'
import { SelectField } from '@/components/ui/SelectField'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { TextField } from '@/components/ui/TextField'
import { useMembers } from '@/features/members/api'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { t, type TextKey } from '@/lib/i18n'
import { useListParams } from '@/lib/listParams'
import { ActivityItems } from './ActivityFeed'
import { useActivity, type EntityType } from './api'

const everyone: [EntityType, TextKey][] = [['Task', 'Tasks'], ['Project', 'Projects'], ['Customer', 'Customers']]
const adminsOnly: [EntityType, TextKey][] = [['Member', 'Members'], ['Invitation', 'Invitations'], ['Workspace', 'Workspace']]

/** Local midnight of a day, shifted by whole days, as an instant for the API. */
function startOf(day: string, shift = 0) {
  if (!day) return ''
  const [y, m, d] = day.split('-').map(Number) as [number, number, number]
  return new Date(y, m - 1, d + shift).toISOString()
}

export function ActivityPage() {
  const workspace = useWorkspace()
  const { get, page, set } = useListParams()
  const members = useMembers(workspace.id)
  const filters = { search: get('search'), entityType: get('type'), actorId: get('actor') }
  const [from, to] = [get('from'), get('to')]
  const { data, isPending, isPlaceholderData, refetch } = useActivity(workspace.id, {
    ...filters,
    from: startOf(from),
    to: startOf(to, 1), // The chosen last day is included.
    page,
    pageSize: 25,
  })
  const isFiltered = [...Object.values(filters), from, to].some(Boolean)

  return (
    <div className="max-w-5xl space-y-6">
      <h1 className="text-2xl font-semibold">{t('Activity history')}</h1>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="sm:col-span-2 lg:col-span-4">
          <SearchField value={filters.search} onChange={(search) => set({ search })} />
        </div>
        <SelectField label={t('Type')} value={filters.entityType} onChange={(e) => set({ type: e.target.value })}>
          <option value="">{t('Everything')}</option>
          {[...everyone, ...(workspace.role === 'Member' ? [] : adminsOnly)].map(([value, text]) => (
            <option key={value} value={value}>
              {t(text)}
            </option>
          ))}
        </SelectField>
        <SelectField label={t('Person')} value={filters.actorId} onChange={(e) => set({ actor: e.target.value })}>
          <option value="">{t('Everyone')}</option>
          {members.data?.map((m) => (
            <option key={m.userId} value={m.userId}>
              {m.fullName}
            </option>
          ))}
        </SelectField>
        <TextField label={t('From')} type="date" value={from} max={to || undefined} onChange={(e) => set({ from: e.target.value })} />
        <TextField label={t('To')} type="date" value={to} min={from || undefined} onChange={(e) => set({ to: e.target.value })} />
      </div>
      {isPending ? (
        <RowsSkeleton rows={6} />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : data.items.length === 0 ? (
        <EmptyState>{isFiltered ? t('No activity matches.') : t('No activity yet.')}</EmptyState>
      ) : (
        <>
          <div className={`rounded-xl border border-line bg-surface p-5 ${isPlaceholderData ? 'opacity-60' : ''}`}>
            <ActivityItems items={data.items} />
          </div>
          <Pagination page={page} pageSize={data.pageSize} total={data.total} onChange={(p) => set({ page: String(p) })} />
        </>
      )}
    </div>
  )
}
