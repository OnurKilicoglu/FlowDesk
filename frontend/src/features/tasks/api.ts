import { useQuery } from '@tanstack/react-query'
import type { Label } from '@/components/ui/Badge'
import { toast } from '@/components/ui/toast'
import { refreshWork, type Person, type Priority } from '@/features/projects/api'
import { errorMessage, request } from '@/lib/api'
import { queryClient } from '@/lib/queryClient'

export type TaskStatus = 'ToDo' | 'InProgress' | 'Review' | 'Done'
export type Task = {
  id: string
  projectId: string
  projectName: string
  title: string
  status: TaskStatus
  priority: Priority
  assignee: Person | null
  startDate: string | null
  dueDate: string | null
  labels: string[]
  commentCount: number
  completedAt: string | null
  version: number
}
export type Comment = { id: string; author: Person; body: string; createdAt: string }
export type TaskDetail = {
  task: Task
  description: string | null
  createdBy: Person
  createdAt: string
  archivedAt: string | null
  team: Person[]
  comments: Comment[]
  can: { edit: boolean; move: boolean; comment: boolean; archive: boolean }
  /** Set when someone else has changed the task since the form was filled. */
  isOutdated?: boolean
}
export type TaskInput = {
  title: string
  description: string
  assigneeId: string | null
  priority: Priority
  startDate: string | null
  dueDate: string | null
  labels: string[]
}

export const taskStatuses: Record<TaskStatus, Label> = {
  ToDo: { text: 'To Do', tone: 'gray' },
  InProgress: { text: 'In Progress', tone: 'blue' },
  Review: { text: 'Review', tone: 'amber' },
  Done: { text: 'Done', tone: 'teal' },
}
export const statusOrder = Object.keys(taskStatuses) as TaskStatus[]

export const isOverdue = (task: Task, today: string) =>
  task.status !== 'Done' && task.dueDate !== null && task.dueDate < today

const listKey = (ws: string, projectId: string, archived = false) => [
  'workspace', ws, 'tasks', projectId, archived ? 'archived' : 'current',
]
const detailKey = (ws: string, id: string) => ['workspace', ws, 'task', id]

export const useTasks = (ws: string, projectId: string, archived: boolean) =>
  useQuery({
    queryKey: listKey(ws, projectId, archived),
    queryFn: () => request<Task[]>(`/workspaces/${ws}/projects/${projectId}/tasks${archived ? '?archived=true' : ''}`),
  })

export const useMyTasks = (ws: string) =>
  useQuery({ queryKey: ['workspace', ws, 'my-tasks'], queryFn: () => request<Task[]>(`/workspaces/${ws}/my-tasks`) })

/**
 * Loaded once per opening and never refreshed behind the user's back. Otherwise the form would
 * pick up a newer version unnoticed and overwrite someone else's change instead of reporting it.
 */
export const useTaskDetail = (ws: string, id: string) =>
  useQuery({
    queryKey: detailKey(ws, id),
    queryFn: () => request<TaskDetail>(`/workspaces/${ws}/tasks/${id}`),
    staleTime: Infinity,
    gcTime: 0,
  })

export async function createTask(ws: string, projectId: string, body: TaskInput & { status: TaskStatus }) {
  await request<Task>(`/workspaces/${ws}/projects/${projectId}/tasks`, { method: 'POST', body })
  await refreshWork(ws)
}

function storeTask(ws: string, task: Task) {
  queryClient.setQueryData<Task[]>(listKey(ws, task.projectId), (list) => list?.map((x) => (x.id === task.id ? task : x)))
  queryClient.setQueryData<TaskDetail>(detailKey(ws, task.id), (detail) => detail && { ...detail, task })
}

export async function updateTask(ws: string, id: string, version: number, body: TaskInput) {
  const task = await request<Task>(`/workspaces/${ws}/tasks/${id}`, { method: 'PUT', body: { ...body, version } })
  storeTask(ws, task)
  void refreshWork(ws)
}

export async function setTaskArchived(ws: string, id: string, archived: boolean) {
  await request(`/workspaces/${ws}/tasks/${id}/${archived ? 'archive' : 'restore'}`, { method: 'POST' })
  await refreshWork(ws)
}

export async function addComment(ws: string, id: string, body: string) {
  const comment = await request<Comment>(`/workspaces/${ws}/tasks/${id}/comments`, { method: 'POST', body: { body } })
  queryClient.setQueryData<TaskDetail>(
    detailKey(ws, id),
    (detail) => detail && { ...detail, comments: [...detail.comments, comment] },
  )
  for (const part of ['tasks', 'activity', 'dashboard'])
    void queryClient.invalidateQueries({ queryKey: ['workspace', ws, part] })
}

/** The list as it looks after dropping a card below another one, or on top of a column. */
export function placeTask(list: Task[], id: string, status: TaskStatus, afterId: string | null): Task[] {
  const task = list.find((x) => x.id === id)
  if (!task) return list
  const rest = list.filter((x) => x.id !== id)
  const index = afterId ? rest.findIndex((x) => x.id === afterId) + 1 : 0
  return [...rest.slice(0, index), { ...task, status }, ...rest.slice(index)]
}

/** Loads a board again after someone else changed it, but not on top of moves still being saved. */
export function refreshBoard(ws: string, projectId: string) {
  const queue = queues.get(projectId)
  if (queue) queue.reload = true
  else void queryClient.invalidateQueries({ queryKey: ['workspace', ws, 'tasks', projectId] })
}

/**
 * Brings new comments into an open panel. The task itself is not replaced, because the form may
 * hold unsaved text; the panel is told that a newer version exists and decides.
 */
export async function refreshOpenTask(ws: string, id: string) {
  const key = detailKey(ws, id)
  if (!queryClient.getQueryData(key)) return
  try {
    const latest = await request<TaskDetail>(`/workspaces/${ws}/tasks/${id}`)
    queryClient.setQueryData<TaskDetail>(key, (shown) =>
      shown && shown.task.version === latest.task.version
        ? { ...shown, comments: latest.comments, archivedAt: latest.archivedAt, can: latest.can }
        : shown && { ...shown, comments: latest.comments, isOutdated: true },
    )
  } catch {
    // The panel keeps what it shows; saving will report any problem.
  }
}

const queues = new Map<string, { tail: Promise<unknown>; waiting: number; reload: boolean }>()

/**
 * Shows a move at once and saves it in the background. Moves in a project are sent one after
 * another, because each needs the version the previous one produced. If the server refuses,
 * the card returns to where it was and the board is loaded again.
 */
export function moveTask(ws: string, projectId: string, id: string, status: TaskStatus, afterId: string | null) {
  const key = listKey(ws, projectId)
  const queue = queues.get(projectId) ?? { tail: Promise.resolve(), waiting: 0, reload: false }
  queues.set(projectId, queue)
  queue.waiting++

  // A response already under way would put the card back.
  void queryClient.cancelQueries({ queryKey: key })
  const before = queryClient.getQueryData<Task[]>(key)
  if (before) queryClient.setQueryData(key, placeTask(before, id, status, afterId))

  const save = queue.tail.then(async () => {
    try {
      // An open panel counts first: the board may have loaded a newer version its form has not seen.
      const version =
        queryClient.getQueryData<TaskDetail>(detailKey(ws, id))?.task.version ??
        queryClient.getQueryData<Task[]>(key)?.find((x) => x.id === id)?.version
      const saved = await request<Task>(`/workspaces/${ws}/tasks/${id}/move`, {
        method: 'POST',
        body: { status, afterTaskId: afterId, version },
      })
      // The status on screen may already be ahead of this response.
      const shown = queryClient.getQueryData<Task[]>(key)?.find((x) => x.id === id)?.status ?? saved.status
      storeTask(ws, { ...saved, status: shown })
    } catch (error) {
      queue.reload = true
      if (queue.waiting === 1) queryClient.setQueryData(key, before)
      toast(errorMessage(error), 'error')
    } finally {
      queue.waiting--
      if (queue.waiting === 0) {
        queues.delete(projectId)
        // Progress and counts changed; the board itself is already right unless something failed.
        for (const part of ['projects', 'my-tasks', 'dashboard', 'activity', ...(queue.reload ? ['tasks'] : [])])
          void queryClient.invalidateQueries({ queryKey: ['workspace', ws, part] })
      }
    }
  })
  queue.tail = save
  return save
}
