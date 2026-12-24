import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'

const nothing = { items: [], total: 0, page: 1, pageSize: 20 }

// What the frame around every page asks for. Tests override what they are about.
export const server = setupServer(
  http.get('/api/me/notifications/unread-count', () => HttpResponse.json({ count: 0 })),
  http.get('/api/me/notifications', () => HttpResponse.json(nothing)),
  http.get('/api/workspaces/:id/activity', () => HttpResponse.json(nothing)),
  http.get('/api/workspaces/:id/dashboard', () => HttpResponse.json(emptyDashboard)),
)

export const emptyDashboard = {
  days: 30, today: '2026-01-31', customers: 0, activeProjects: 0, completedProjects: 0, projectCompletionRate: 0,
  tasks: 0, doneTasks: 0, overdueTasks: 0, completedInPeriod: 0, completedInPreviousPeriod: 0, createdInPeriod: 0,
  completions: [], projectsByStatus: [], openTasksByPriority: [], workload: [], deadlines: [], attention: [],
}
