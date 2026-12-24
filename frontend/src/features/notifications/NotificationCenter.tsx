import { Bell } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { Button } from '@/components/ui/Button'
import { Dialog } from '@/components/ui/Dialog'
import { iconButton } from '@/components/ui/Menu'
import { Pagination } from '@/components/ui/Pagination'
import { LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { toast } from '@/components/ui/toast'
import { errorMessage } from '@/lib/api'
import { formatDateTime } from '@/lib/format'
import { t } from '@/lib/i18n'
import { describe, markAllRead, markRead, useNotifications, useUnreadCount, type Notification } from './api'

export function NotificationBell() {
  const [open, setOpen] = useState(false)
  const { data } = useUnreadCount()
  const count = data?.count ?? 0
  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        title={t('Notifications')}
        className={`${iconButton} relative`}
      >
        <Bell aria-hidden className="size-5" />
        <span aria-live="polite" className="sr-only">
          {count > 0 ? t('Notifications, {count} unread', { count }) : t('Notifications')}
        </span>
        {count > 0 && (
          <span
            aria-hidden
            className="absolute top-0 right-0 min-w-4.5 rounded-full bg-accent px-1 text-center text-[0.6875rem] leading-4.5 font-semibold text-on-accent tabular-nums"
          >
            {count > 99 ? '99+' : count}
          </span>
        )}
      </button>
      {open && <NotificationCenter unreadCount={count} onClose={() => setOpen(false)} />}
    </>
  )
}

function NotificationCenter({ unreadCount, onClose }: { unreadCount: number; onClose: () => void }) {
  const navigate = useNavigate()
  const [unread, setUnread] = useState(false)
  const [page, setPage] = useState(1)
  const { data, isPending, refetch } = useNotifications(unread, page)

  const fail = (error: unknown) => toast(errorMessage(error), 'error')
  const openNotification = (n: Notification) => {
    if (!n.readAt) markRead(n.id).catch(fail)
    if (!n.projectId) return
    navigate(`/w/${n.workspaceSlug}/projects/${n.projectId}${n.taskId ? `?task=${n.taskId}` : ''}`)
    onClose()
  }

  return (
    <Dialog shape="drawer" title={t('Notifications')} onClose={onClose}>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <label className="flex h-11 cursor-pointer items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={unread}
            onChange={(e) => {
              setUnread(e.target.checked)
              setPage(1)
            }}
            className="size-4 accent-accent"
          />
          {t('Only unread')}
        </label>
        <Button variant="quiet" disabled={unreadCount === 0} onClick={() => markAllRead().catch(fail)}>
          {t('Mark all as read')}
        </Button>
      </div>
      {isPending ? (
        <RowsSkeleton rows={5} />
      ) : !data ? (
        <LoadFailed onRetry={refetch} />
      ) : data.items.length === 0 ? (
        <p className="py-10 text-center text-ink-muted">{t('No notifications.')}</p>
      ) : (
        <>
          <ul aria-label={t('Notifications')} className="mb-4 divide-y divide-line border-y border-line">
            {data.items.map((n) => (
              <li key={n.id} className="flex items-start gap-3 py-3.5">
                <span aria-hidden className={`mt-2 size-2 shrink-0 rounded-full ${n.readAt ? '' : 'bg-accent'}`} />
                <div className="min-w-0 flex-1">
                  <button
                    type="button"
                    onClick={() => openNotification(n)}
                    className={`cursor-pointer text-left break-words hover:underline ${n.readAt ? '' : 'font-medium'}`}
                  >
                    {!n.readAt && <span className="sr-only">{t('Unread')}: </span>}
                    {describe(n)}
                  </button>
                  <p className="text-sm text-ink-muted">
                    {n.type !== 'WorkspaceInvited' && `${n.workspaceName}, `}
                    {formatDateTime(n.createdAt)}
                  </p>
                </div>
                {!n.readAt && (
                  <Button variant="quiet" className="shrink-0 text-sm" onClick={() => markRead(n.id).catch(fail)}>
                    {t('Mark as read')}
                  </Button>
                )}
              </li>
            ))}
          </ul>
          <Pagination page={page} pageSize={data.pageSize} total={data.total} onChange={setPage} />
        </>
      )}
    </Dialog>
  )
}
