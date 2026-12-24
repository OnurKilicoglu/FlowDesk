import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { Label } from '@/components/ui/Badge'
import type { Page } from '@/features/customers/api'
import { request } from '@/lib/api'
import { localToday } from '@/lib/format'
import { queryString } from '@/lib/listParams'
import { queryClient } from '@/lib/queryClient'

export type Priority = 'Low' | 'Medium' | 'High' | 'Urgent'
export type ProjectStatus = 'Planned' | 'Active' | 'OnHold' | 'Completed' | 'Cancelled'
export type Person = { id: string; fullName: string }
export type TaskStats = {
  total: number
  toDo: number
  inProgress: number
  review: number
  done: number
  overdue: number
  progress: number
}
type ProjectBase = {
  id: string
  name: string
  customerId: string | null
  customerName: string | null
  lead: Person
  startDate: string | null
  dueDate: string | null
  priority: Priority
  status: ProjectStatus
  tasks: TaskStats
}
export type ProjectListItem = ProjectBase & { teamSize: number }
export type Project = ProjectBase & {
  description: string | null
  team: Person[]
  createdAt: string
  can: { administer: boolean; manage: boolean; contribute: boolean }
}
export type ProjectInput = {
  name: string
  description: string
  customerId: string | null
  leadId: string
  memberIds: string[]
  startDate: string | null
  dueDate: string | null
  priority: Priority
  status: ProjectStatus
}

export const priorities: Record<Priority, Label> = {
  Low: { text: 'Low', tone: 'gray' },
  Medium: { text: 'Medium', tone: 'blue' },
  High: { text: 'High', tone: 'amber' },
  Urgent: { text: 'Urgent', tone: 'red' },
}
export const projectStatuses: Record<ProjectStatus, Label> = {
  Planned: { text: 'Planned', tone: 'gray' },
  Active: { text: 'Ongoing', tone: 'blue' },
  OnHold: { text: 'On hold', tone: 'amber' },
  Completed: { text: 'Completed', tone: 'teal' },
  Cancelled: { text: 'Cancelled', tone: 'red' },
}

const base = (ws: string) => `/workspaces/${ws}/projects`

/** Projects, tasks and customers show figures derived from each other. */
export const refreshWork = (ws: string) =>
  Promise.all(
    ['projects', 'tasks', 'my-tasks', 'customers', 'dashboard', 'activity'].map((part) =>
      queryClient.invalidateQueries({ queryKey: ['workspace', ws, part] }),
    ),
  )

type ListQuery = {
  search?: string
  status?: string
  priority?: string
  customerId?: string
  sort?: string
  descending?: boolean
  page?: number
  pageSize?: number
}

export const useProjects = (ws: string, query: ListQuery) =>
  useQuery({
    queryKey: ['workspace', ws, 'projects', 'list', query],
    queryFn: () => request<Page<ProjectListItem>>(base(ws) + queryString({ ...query, today: localToday() })),
    placeholderData: keepPreviousData,
  })

export const useProject = (ws: string, id: string) =>
  useQuery({
    queryKey: ['workspace', ws, 'projects', id],
    queryFn: () => request<Project>(`${base(ws)}/${id}${queryString({ today: localToday() })}`),
  })

export async function saveProject(ws: string, id: string | undefined, body: ProjectInput) {
  const saved = await (id
    ? request<Project>(`${base(ws)}/${id}`, { method: 'PUT', body })
    : request<Project>(base(ws), { method: 'POST', body }))
  await refreshWork(ws)
  return saved
}

export async function deleteProject(ws: string, id: string) {
  await request(`${base(ws)}/${id}`, { method: 'DELETE' })
  queryClient.removeQueries({ queryKey: ['workspace', ws, 'projects', id] })
  void refreshWork(ws)
}
