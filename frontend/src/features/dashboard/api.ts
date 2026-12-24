import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { Person, Priority, ProjectStatus } from '@/features/projects/api'
import { request } from '@/lib/api'
import { queryString } from '@/lib/listParams'

export const periods = [7, 30, 90] as const
export type Days = (typeof periods)[number]

export type Dashboard = {
  days: Days
  today: string
  customers: number
  activeProjects: number
  completedProjects: number
  projectCompletionRate: number
  tasks: number
  doneTasks: number
  overdueTasks: number
  completedInPeriod: number
  completedInPreviousPeriod: number
  createdInPeriod: number
  completions: { day: string; count: number }[]
  projectsByStatus: { status: ProjectStatus; count: number }[]
  openTasksByPriority: { priority: Priority; count: number }[]
  workload: { person: Person | null; open: number; overdue: number }[]
  deadlines: {
    taskId: string
    title: string
    projectId: string
    projectName: string
    assigneeName: string | null
    dueDate: string
    priority: Priority
  }[]
  attention: { projectId: string; name: string; dueDate: string | null; isLate: boolean; overdueTasks: number; progress: number }[]
}

export const useDashboard = (ws: string, days: Days) =>
  useQuery({
    queryKey: ['workspace', ws, 'dashboard', days],
    queryFn: () =>
      request<Dashboard>(
        `/workspaces/${ws}/dashboard${queryString({ days, timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC' })}`,
      ),
    placeholderData: keepPreviousData,
  })
