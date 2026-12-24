import { act, screen, waitFor, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { byWeek, niceMax } from '@/components/charts/scale'
import type { Activity } from '@/features/activity/api'
import { setAuthenticated } from '@/features/auth/session'
import type { Notification } from '@/features/notifications/api'
import type { Task, TaskDetail } from '@/features/tasks/api'
import type { Role } from '@/features/workspaces/api'
import { clientId } from '@/lib/api'
import { setLanguage } from '@/lib/i18n'
import { open, problem } from '@/test/app'
import { emptyDashboard, server } from '@/test/server'
import { hub } from '@/test/signalr'

const me = { id: 'u1', email: 'ada@example.test', fullName: 'Ada Demo', createdAt: '2026-01-01T00:00:00Z' }
const base = '/api/workspaces/w1'
let role: Role
let workspaces: { id: string; name: string; slug: string; role: Role }[]

beforeEach(() => {
  setLanguage('en')
  setAuthenticated({ accessToken: 't', accessTokenExpiresAt: '2999-01-01T00:00:00Z', user: me })
  role = 'Owner'
  workspaces = [{ id: 'w1', name: 'Acme', slug: 'acme', role }]
  server.use(
    http.get('/api/workspaces', () => HttpResponse.json(workspaces.map((w) => ({ ...w, role })))),
    http.get(`${base}/members`, () => HttpResponse.json([])),
    http.get(`${base}/customers/options`, () => HttpResponse.json([])),
  )
})

describe('dashboard', () => {
  const days = (n: number, count: (i: number) => number) =>
    Array.from({ length: n }, (_, i) => ({
      day: new Date(Date.UTC(2026, 0, 31 - n + 1 + i)).toISOString().slice(0, 10),
      count: count(i),
    }))
  const full = {
    ...emptyDashboard, customers: 12, activeProjects: 3, completedProjects: 1, projectCompletionRate: 25, tasks: 40, doneTasks: 22,
    overdueTasks: 4, completedInPeriod: 9, completedInPreviousPeriod: 5, createdInPeriod: 11,
    completions: days(30, (i) => (i === 29 ? 6 : i === 0 ? 3 : 0)),
    projectsByStatus: [{ status: 'Active', count: 3 }, { status: 'Completed', count: 1 }],
    openTasksByPriority: [{ priority: 'Urgent', count: 2 }, { priority: 'Low', count: 16 }],
    workload: [{ person: { id: 'u1', fullName: 'Ada Demo' }, open: 7, overdue: 4 }, { person: null, open: 11, overdue: 0 }],
    deadlines: [{ taskId: 't1', title: 'Send offer', projectId: 'p1', projectName: 'Site', assigneeName: null, dueDate: '2026-01-31', priority: 'High' }],
    attention: [{ projectId: 'p1', name: 'Site', dueDate: '2026-01-20', isLate: true, overdueTasks: 4, progress: 50 }],
  }

  it('shows the figures from the server, readable without seeing the charts', async () => {
    server.use(http.get(`${base}/dashboard`, () => HttpResponse.json(full)))
    open('/w/acme/dashboard')

    const totals = within(await screen.findByRole('list', { name: 'Totals' }))
    expect(totals.getAllByRole('listitem').map((li) => li.textContent)).toEqual([
      'Customers12', 'Active projects3', 'Completed projects1Completion rate: 25%', 'Tasks4022 completed', 'Overdue tasks4',
    ])
    expect(screen.getByRole('img', { name: 'Completed tasks per day. Highest: 6 on Jan 31' })).toBeInTheDocument()
    expect(screen.getByText('completed, 5 in the 30 days before. 11 new tasks were added.')).toBeInTheDocument()
    expect(screen.getByRole('list', { name: 'Team workload' })).toHaveTextContent('Ada Demo7 (7 open, 4 of them overdue)')
    expect(screen.getByRole('link', { name: 'Send offer' })).toHaveAttribute('href', '/w/acme/projects/p1?task=t1')
    expect(screen.getByText('Was due Jan 20, 2026')).toBeInTheDocument()
  })

  it('reads single values with the arrow keys', async () => {
    server.use(http.get(`${base}/dashboard`, () => HttpResponse.json(full)))
    const actor = open('/w/acme/dashboard')
    const chart = await screen.findByRole('img', { name: /^Completed tasks/ })
    act(() => chart.focus())
    await actor.keyboard('{ArrowRight}')
    expect(screen.getAllByRole('status').some((s) => s.textContent === '6 Jan 31')).toBe(true)
    await actor.keyboard('{ArrowLeft}')
    expect(screen.getAllByRole('status').some((s) => s.textContent === '0 Jan 30')).toBe(true)
  })

  it('asks for the chosen period and sums 90 days by week', async () => {
    server.use(
      http.get(`${base}/dashboard`, ({ request }) => {
        const n = Number(new URL(request.url).searchParams.get('days'))
        return HttpResponse.json({ ...full, days: n, completions: days(n, () => 1), completedInPeriod: n })
      }),
    )
    const actor = open('/w/acme/dashboard')
    await actor.click(await screen.findByRole('button', { name: '90 days' }))
    expect(await screen.findByRole('img', { name: /^Completed tasks per week\. Highest: 7/ })).toBeInTheDocument()
  })

  it('has states for no data and for failure', async () => {
    let fail = true
    server.use(http.get(`${base}/dashboard`, () => (fail ? problem(403, 'forbidden', '') : HttpResponse.json(emptyDashboard))))
    const actor = open('/w/acme/dashboard')
    const retry = await screen.findByRole('button', { name: 'Try again' })
    fail = false
    await actor.click(retry)
    expect(await screen.findByText('No task was completed in this period.')).toBeInTheDocument()
    expect(screen.getByText('All projects are on schedule.')).toBeInTheDocument()
  })

  it('scales axes to round, even numbers and keeps every day when summing weeks', () => {
    expect([0, 1, 3, 7, 11, 45, 101].map(niceMax)).toEqual([2, 2, 4, 8, 20, 60, 200])
    const weeks = byWeek(days(90, () => 1))
    expect(weeks).toHaveLength(13)
    expect([weeks[0]!.count, weeks.at(-1)!.count, weeks.reduce((s, w) => s + w.count, 0)]).toEqual([6, 7, 90])
  })
})

describe('activity history', () => {
  const entry = (extra: Partial<Activity>): Activity => ({
    id: 'a1', action: 'task.status_changed', entityType: 'Task', entityId: 't1', name: 'Draft', projectId: 'p1',
    actor: { id: 'u1', fullName: 'Ada Demo' }, changes: [{ field: 'Status', from: 'ToDo', to: 'Done' }],
    occurredAt: '2026-01-01T10:00:00Z', ...extra,
  })

  it('explains entries in the chosen language', async () => {
    const items = [entry({}), entry({ id: 'a2', action: 'customer.updated', entityType: 'Customer', name: 'Acme', changes: [{ field: 'Email', from: null, to: null }] })]
    server.use(http.get(`${base}/activity`, () => HttpResponse.json({ items, total: 2, page: 1, pageSize: 25 })))
    const actor = open('/w/acme/activity')

    expect(await screen.findByRole('link', { name: 'moved the task Draft' })).toHaveAttribute('href', '/w/acme/projects/p1?task=t1')
    expect(screen.getByText('Status: To Do → Done')).toBeInTheDocument()
    expect(screen.getByText('Email', { selector: 'li' })).toBeInTheDocument()
    await actor.click(screen.getByRole('button', { name: 'Language' }))
    await actor.click(screen.getByRole('menuitemradio', { name: 'Türkçe' }))
    expect(await screen.findByText('Durum: Yapılacak → Tamamlandı')).toBeInTheDocument()
  })

  it('offers members only the types they may see and sends the filters', async () => {
    role = 'Member'
    const queries: string[] = []
    server.use(
      http.get(`${base}/activity`, ({ request }) => {
        queries.push(new URL(request.url).search)
        return HttpResponse.json({ items: [], total: 0, page: 1, pageSize: 25 })
      }),
    )
    const actor = open('/w/acme/activity')
    const type = await screen.findByLabelText('Type')
    expect(within(type).getAllByRole('option').map((o) => o.textContent)).toEqual(['Everything', 'Tasks', 'Projects', 'Customers'])
    await actor.selectOptions(type, 'Projects')
    expect(await screen.findByText('No activity matches.')).toBeInTheDocument()
    expect(queries.at(-1)).toContain('entityType=Project')
  })
})

describe('notifications', () => {
  let inbox: Notification[]
  beforeEach(() => {
    const item = (id: string, extra: Partial<Notification>): Notification => ({
      id, type: 'TaskAssigned', workspaceName: 'Acme', workspaceSlug: 'acme', actorName: 'Bea', subject: 'Draft', detail: null,
      projectId: 'p1', taskId: 't1', occurrences: 1, createdAt: '2026-01-01T10:00:00Z', readAt: null, ...extra,
    })
    inbox = [item('n1', {}), item('n2', { type: 'TaskCommented', occurrences: 3 }), item('n3', { type: 'WorkspaceInvited', subject: 'Studio', detail: 'Admin', projectId: null, taskId: null })]
    const read = (ids: string[]) => (inbox = inbox.map((n) => (ids.includes(n.id) ? { ...n, readAt: '2026-01-02T00:00:00Z' } : n)))
    server.use(
      http.get('/api/me/notifications/unread-count', () => HttpResponse.json({ count: inbox.filter((n) => !n.readAt).length })),
      http.get('/api/me/notifications', ({ request }) => {
        const items = inbox.filter((n) => !n.readAt || new URL(request.url).searchParams.get('unread') !== 'true')
        return HttpResponse.json({ items, total: items.length, page: 1, pageSize: 20 })
      }),
      http.post('/api/me/notifications/:id/read', ({ params }) => {
        read([String(params.id)])
        return new HttpResponse(null, { status: 204 })
      }),
      http.post('/api/me/notifications/read-all', () => {
        read(inbox.map((n) => n.id))
        return new HttpResponse(null, { status: 204 })
      }),
    )
  })

  it('counts, explains, filters and marks as read', async () => {
    const actor = open('/w/acme/activity')
    await actor.click(await screen.findByRole('button', { name: 'Notifications, 3 unread' }))

    expect(await screen.findByRole('button', { name: /Bea assigned you the task Draft/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /3 new comments on Draft, the latest by Bea/ })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /invited you to Studio as Admin/ })).toBeInTheDocument()

    await actor.click(screen.getAllByRole('button', { name: 'Mark as read' })[0]!)
    expect(await screen.findByText('Notifications, 2 unread')).toBeInTheDocument()
    await actor.click(screen.getByLabelText('Only unread'))
    await waitFor(() => expect(screen.queryByRole('button', { name: /assigned you/ })).not.toBeInTheDocument())
    await actor.click(screen.getByRole('button', { name: 'Mark all as read' }))
    expect(await screen.findByText('No notifications.')).toBeInTheDocument()
  })

  it('updates the bell live, also for what this tab did itself', async () => {
    inbox = inbox.map((n) => ({ ...n, readAt: 'x' }))
    hub.online = true
    open('/w/acme/activity')
    await waitFor(() => expect(hub.connections).toHaveLength(1))
    await screen.findByRole('button', { name: 'Notifications' })
    inbox = inbox.map((n) => ({ ...n, readAt: null }))
    act(() => hub.emit({ kind: 'Notification', workspaceId: null, origin: clientId }))
    expect(await screen.findByText('Notifications, 3 unread')).toBeInTheDocument()
  })
})

describe('live updates', () => {
  let task: Task
  let detail: Partial<TaskDetail>
  beforeEach(() => {
    hub.online = true
    task = {
      id: 't1', projectId: 'p1', projectName: 'Site', title: 'Draft', status: 'ToDo', priority: 'Low', assignee: null, startDate: null,
      dueDate: null, labels: [], commentCount: 0, completedAt: null, version: 1,
    }
    detail = {}
    const stats = { total: 1, toDo: 1, inProgress: 0, review: 0, done: 0, overdue: 0, progress: 0 }
    server.use(
      http.get(`${base}/projects/p1`, () =>
        HttpResponse.json({
          id: 'p1', name: 'Site', description: null, customerId: null, customerName: null, lead: { id: 'u1', fullName: 'Ada Demo' }, team: [],
          startDate: null, dueDate: null, priority: 'Low', status: 'Active', createdAt: me.createdAt, tasks: stats,
          can: { administer: true, manage: true, contribute: true },
        }),
      ),
      http.get(`${base}/projects/p1/tasks`, () => HttpResponse.json([task])),
      http.get(`${base}/tasks/t1`, () =>
        HttpResponse.json({
          task, description: null, createdBy: { id: 'u2', fullName: 'Bea' }, createdAt: me.createdAt, archivedAt: null, team: [], comments: [],
          can: { edit: true, move: true, comment: true, archive: true }, ...detail,
        }),
      ),
    )
  })
  const inColumn = (name: string) => within(screen.getByRole('list', { name })).queryByRole('button', { name: 'Draft' })
  const connected = () => waitFor(() => expect(hub.connections.at(-1)?.invoked).toContainEqual(['Join', 'w1']))

  it("moves a card when someone else does, but ignores the echo of this tab's own change", async () => {
    open('/w/acme/projects/p1')
    await screen.findByRole('button', { name: 'Draft' })
    await connected()
    await new Promise((r) => setTimeout(r, 200)) // Lets the initial catch-up finish.

    task = { ...task, status: 'Review', version: 2 }
    act(() => hub.emit({ kind: 'Task', projectId: 'p1', taskId: 't1', origin: clientId }))
    await new Promise((r) => setTimeout(r, 300))
    expect(inColumn('To Do')).toBeInTheDocument()

    act(() => hub.emit({ kind: 'Task', projectId: 'p1', taskId: 't1', origin: 'another-tab' }))
    await waitFor(() => expect(inColumn('Review')).toBeInTheDocument())
  })

  it('reconnects, joins again and catches up on what was missed', async () => {
    open('/w/acme/projects/p1')
    await screen.findByRole('button', { name: 'Draft' })
    await connected()

    task = { ...task, status: 'Done', version: 2 }
    act(() => hub.connections[0]!.onClosed())
    expect(await screen.findByText('Live updates are paused, reconnecting…')).toBeInTheDocument()

    await waitFor(() => expect(hub.connections).toHaveLength(2), { timeout: 3000 })
    await connected()
    await waitFor(() => expect(inColumn('Done')).toBeInTheDocument())
    expect(screen.queryByText('Live updates are paused, reconnecting…')).not.toBeInTheDocument()
  })

  it('closes the workspace when access is revoked', async () => {
    open('/w/acme/projects/p1')
    await screen.findByRole('button', { name: 'Draft' })
    await connected()
    workspaces = []
    act(() => hub.emit({ kind: 'AccessRevoked' }))
    expect(await screen.findByRole('heading', { name: 'You don’t have access' })).toBeInTheDocument()
    expect(screen.getByText('Your access to a workspace has ended.')).toBeInTheDocument()
  })

  it('adds new comments to an open panel without touching unsaved text', async () => {
    const actor = open('/w/acme/projects/p1?task=t1')
    await actor.type(await screen.findByLabelText('Title'), ' edited')
    await connected()

    task = { ...task, title: 'Theirs', version: 2, commentCount: 1 }
    detail = { comments: [{ id: 'c1', author: { id: 'u2', fullName: 'Bea' }, body: 'News', createdAt: me.createdAt }] }
    act(() => hub.emit({ kind: 'Task', projectId: 'p1', taskId: 't1' }))

    expect(await screen.findByText('News')).toBeInTheDocument()
    expect(screen.getByLabelText('Title')).toHaveValue('Draft edited')
    expect(screen.getByText(/Someone else has just changed this task/)).toBeInTheDocument()
    await actor.click(screen.getByRole('button', { name: 'Load latest version' }))
    await waitFor(() => expect(screen.getByLabelText('Title')).toHaveValue('Theirs'))
  })
})
