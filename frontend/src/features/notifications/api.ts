import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { Page } from '@/features/customers/api'
import { taskStatuses, type TaskStatus } from '@/features/tasks/api'
import { request } from '@/lib/api'
import { formatDay } from '@/lib/format'
import { t, translate } from '@/lib/i18n'
import { queryString } from '@/lib/listParams'
import { queryClient } from '@/lib/queryClient'

export type Notification = {
  id: string
  type: 'TaskAssigned' | 'TaskStatusChanged' | 'TaskCommented' | 'TaskDueSoon' | 'WorkspaceInvited'
  workspaceName: string
  workspaceSlug: string
  actorName: string | null
  subject: string
  detail: string | null
  projectId: string | null
  taskId: string | null
  occurrences: number
  createdAt: string
  readAt: string | null
}

const base = '/me/notifications'
const refresh = () => queryClient.invalidateQueries({ queryKey: ['notifications'] })

export const useUnreadCount = () =>
  useQuery({ queryKey: ['notifications', 'count'], queryFn: () => request<{ count: number }>(`${base}/unread-count`) })

export const useNotifications = (unread: boolean, page: number) =>
  useQuery({
    queryKey: ['notifications', 'list', { unread, page }],
    queryFn: () => request<Page<Notification>>(base + queryString({ unread, page, pageSize: 20 })),
    placeholderData: keepPreviousData,
  })

export const markRead = (id: string) => request(`${base}/${id}/read`, { method: 'POST' }).finally(refresh)
export const markAllRead = () => request(`${base}/read-all`, { method: 'POST' }).finally(refresh)

export function describe(n: Notification) {
  const actor = n.actorName ?? ''
  switch (n.type) {
    case 'TaskAssigned':
      return t('{actor} assigned you the task {task}', { actor, task: n.subject })
    case 'TaskStatusChanged': {
      const status = taskStatuses[n.detail as TaskStatus]
      return t('{actor} moved {task} to {status}', { actor, task: n.subject, status: status ? t(status.text) : '' })
    }
    case 'TaskCommented':
      return n.occurrences > 1
        ? t('{count} new comments on {task}, the latest by {actor}', { count: n.occurrences, actor, task: n.subject })
        : t('{actor} commented on {task}', { actor, task: n.subject })
    case 'TaskDueSoon':
      return t('{task} is due on {date}', { task: n.subject, date: n.detail ? formatDay(n.detail) : '' })
    case 'WorkspaceInvited':
      return t('{actor} invited you to {workspace} as {role}. Open the link you were sent to join.', {
        actor,
        workspace: n.subject,
        role: translate(n.detail ?? ''),
      })
  }
}
