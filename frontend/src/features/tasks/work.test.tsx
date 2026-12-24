import { screen, waitFor, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { setAuthenticated } from '@/features/auth/session'
import type { Customer, CustomerInput } from '@/features/customers/api'
import type { Project, ProjectInput } from '@/features/projects/api'
import type { Role } from '@/features/workspaces/api'
import { localToday } from '@/lib/format'
import { setLanguage } from '@/lib/i18n'
import { open, problem } from '@/test/app'
import { server } from '@/test/server'
import { placeTask, type Task, type TaskDetail, type TaskStatus } from './api'

const me = { id: 'u1', email: 'ada@example.test', fullName: 'Ada Demo', createdAt: '2026-01-01T00:00:00Z' }
const base = '/api/workspaces/w1'
const dayFromToday = (days: number) => {
  const [y, m, d] = localToday().split('-').map(Number) as [number, number, number]
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10)
}

const task = (id: string, status: TaskStatus = 'ToDo', extra: Partial<Task> = {}): Task => ({
  id, status, title: `Task ${id}`, projectId: 'p1', projectName: 'Site', priority: 'High', assignee: null,
  startDate: null, dueDate: null, labels: [], commentCount: 0, completedAt: null, version: 1, ...extra,
})
const customer = (id: string, name: string, extra: Partial<Customer> = {}): Customer => ({
  id, companyName: name, contactName: null, email: null, phone: null, industry: null, address: null, notes: null,
  status: 'Active', projectCount: 0, createdAt: '2026-01-01T00:00:00Z', archivedAt: null, ...extra,
})

let role: Role
let tasks: Task[]
let customers: Customer[]
let contribute: boolean
let manage: boolean

const project = (): Project => {
  const done = tasks.filter((x) => x.status === 'Done').length
  return {
    id: 'p1', name: 'Site', description: null, customerId: null, customerName: null, lead: { id: 'u1', fullName: 'Ada Demo' },
    team: [{ id: 'u1', fullName: 'Ada Demo' }], startDate: null, dueDate: null, priority: 'High', status: 'Active',
    createdAt: '2026-01-01T00:00:00Z', can: { administer: role !== 'Member', manage, contribute },
    tasks: {
      total: tasks.length, toDo: 0, inProgress: 0, review: 0, done, overdue: 0,
      progress: tasks.length ? Math.floor((100 * done) / tasks.length) : 0,
    },
  }
}
const detail = (x: Task): TaskDetail => ({
  task: x, description: null, createdBy: me, createdAt: me.createdAt, archivedAt: null, team: project().team,
  comments: [], can: { edit: manage, move: manage || (contribute && x.assignee?.id === me.id), comment: contribute, archive: manage },
})

beforeEach(() => {
  setLanguage('en')
  setAuthenticated({ accessToken: 't', accessTokenExpiresAt: '', user: me })
  role = 'Owner'
  contribute = true
  manage = true
  tasks = [task('a'), task('b'), task('c', 'Done')]
  customers = []
  server.use(
    http.get('/api/workspaces', () => HttpResponse.json([{ id: 'w1', name: 'Acme', slug: 'acme', role }])),
    http.get(`${base}/members`, () =>
      HttpResponse.json([{ userId: 'u1', fullName: 'Ada Demo', email: me.email, role, joinedAt: me.createdAt }]),
    ),
    http.get(`${base}/customers`, ({ request }) => {
      const search = new URL(request.url).searchParams.get('search') ?? ''
      const items = customers.filter((c) => c.companyName.toLowerCase().includes(search.toLowerCase()))
      return HttpResponse.json({ items, total: items.length, page: 1, pageSize: 20 })
    }),
    http.get(`${base}/customers/options`, () => HttpResponse.json(customers)),
    http.get(`${base}/customers/:id`, ({ params }) => HttpResponse.json(customers.find((c) => c.id === params.id))),
    http.post(`${base}/customers`, async ({ request }) => {
      const body = (await request.json()) as CustomerInput
      const created = customer('new', body.companyName, body)
      customers.push(created)
      return HttpResponse.json(created, { status: 201 })
    }),
    http.get(`${base}/projects`, () =>
      HttpResponse.json({ items: [{ ...project(), teamSize: 1 }], total: 1, page: 1, pageSize: 18 }),
    ),
    http.get(`${base}/projects/p1`, () => HttpResponse.json(project())),
    http.get(`${base}/projects/p1/tasks`, () => HttpResponse.json(tasks)),
    http.get(`${base}/tasks/:id`, ({ params }) => HttpResponse.json(detail(tasks.find((x) => x.id === params.id)!))),
    http.post(`${base}/tasks/:id/move`, async ({ params, request }) => {
      const body = (await request.json()) as { status: TaskStatus; afterTaskId: string | null; version: number }
      const current = tasks.find((x) => x.id === params.id)!
      if (current.version !== body.version) return problem(409, 'changed_meanwhile', 'Stale.')
      tasks = placeTask(tasks, current.id, body.status, body.afterTaskId).map((x) =>
        x.id === current.id ? { ...x, version: x.version + 1 } : x,
      )
      return HttpResponse.json(tasks.find((x) => x.id === current.id))
    }),
  )
})

const column = (name: string) => screen.getByRole('list', { name })
const cards = (name: string) =>
  within(column(name)).queryAllByRole('button', { name: /^Task/ }).map((b) => b.textContent)

describe('customers', () => {
  it('adds a customer and opens it', async () => {
    const actor = open('/w/acme/customers')
    expect(await screen.findByText('No customers yet.')).toBeInTheDocument()

    await actor.click(screen.getByRole('button', { name: 'New customer' }))
    const dialog = screen.getByRole('dialog')
    await actor.click(within(dialog).getByRole('button', { name: 'Save' }))
    expect(await within(dialog).findByText('Enter a name.')).toBeInTheDocument()
    await actor.type(within(dialog).getByLabelText('Company name'), 'Northwind')
    await actor.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Northwind' })).toBeInTheDocument()
  })

  it('searches after typing pauses', async () => {
    customers = [customer('1', 'Alpha'), customer('2', 'Beta')]
    const actor = open('/w/acme/customers')
    await screen.findByRole('link', { name: 'Alpha' })

    await actor.type(screen.getByLabelText('Search'), 'bet')

    await waitFor(() => expect(screen.queryByRole('link', { name: 'Alpha' })).not.toBeInTheDocument())
    expect(screen.getByRole('link', { name: 'Beta' })).toBeInTheDocument()
  })

  it('cannot delete a customer that has projects', async () => {
    customers = [customer('1', 'Alpha', { projectCount: 1 })]
    open('/w/acme/customers/1')
    expect(await screen.findByRole('button', { name: 'Delete' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Archive' })).toBeEnabled()
  })

  it('shows members the data without the controls', async () => {
    role = 'Member'
    customers = [customer('1', 'Alpha')]
    open('/w/acme/customers/1')
    await screen.findByRole('heading', { name: 'Alpha' })
    for (const name of ['Edit', 'Archive', 'Delete', 'New project'])
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
  })
})

describe('projects', () => {
  it('shows progress computed from tasks', async () => {
    open('/w/acme/projects')
    const card = (await screen.findByRole('link', { name: 'Site' })).closest('li')!
    expect(within(card).getByRole('progressbar')).toHaveAttribute('aria-valuenow', '33')
    expect(within(card).getByText('1 of 3 tasks done')).toBeInTheDocument()
  })

  it('creates a project with the current user as lead', async () => {
    let sent: ProjectInput | undefined
    server.use(
      http.post(`${base}/projects`, async ({ request }) => {
        sent = (await request.json()) as ProjectInput
        return HttpResponse.json(project(), { status: 201 })
      }),
    )
    const actor = open('/w/acme/projects')
    await actor.click(await screen.findByRole('button', { name: 'New project' }))
    const dialog = screen.getByRole('dialog')
    await actor.type(await within(dialog).findByLabelText('Project name'), 'Site')
    await actor.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Tasks' })).toBeInTheDocument()
    expect(sent).toMatchObject({ name: 'Site', leadId: 'u1', customerId: null, dueDate: null, status: 'Planned' })
  })
})

describe('board', () => {
  const move = async (actor: ReturnType<typeof open>, title: string, status: string, below?: string) => {
    await actor.click(await screen.findByRole('button', { name: `Move ${title}` }))
    const dialog = screen.getByRole('dialog')
    await actor.selectOptions(within(dialog).getByLabelText('Status'), status)
    if (below) await actor.selectOptions(within(dialog).getByLabelText('Position'), `Below ${below}`)
    await actor.click(within(dialog).getByRole('button', { name: 'Move' }))
  }

  it('moves cards without a pointer, keeps the order and updates the progress', async () => {
    const actor = open('/w/acme/projects/p1')

    await move(actor, 'Task a', 'Done', 'Task c')
    expect(cards('Done')).toEqual(['Task c', 'Task a'])
    // Sent with the version returned by the first move.
    await move(actor, 'Task a', 'Review')

    await waitFor(() => expect(tasks.find((x) => x.id === 'a')).toMatchObject({ status: 'Review', version: 3 }))
    await waitFor(() => expect(screen.getByRole('progressbar')).toHaveAttribute('aria-valuenow', '33'))
    expect(cards('Review')).toEqual(['Task a'])
    expect(cards('To Do')).toEqual(['Task b'])
  })

  it('puts the card back when the server refuses', async () => {
    let release = () => {}
    const held = new Promise<void>((resolve) => (release = resolve))
    server.use(
      http.post(`${base}/tasks/:id/move`, async () => {
        await held
        return problem(409, 'changed_meanwhile', 'Changed by someone else.')
      }),
    )
    const actor = open('/w/acme/projects/p1')

    await move(actor, 'Task a', 'Done')
    expect(cards('Done')).toEqual(['Task a', 'Task c'])
    release()

    expect(await screen.findByText('Changed by someone else.')).toBeInTheDocument()
    expect(cards('To Do')).toEqual(['Task a', 'Task b'])
  })

  it('filters by assignee and priority', async () => {
    tasks = [task('a', 'ToDo', { assignee: { id: 'u1', fullName: 'Ada Demo' } }), task('b', 'ToDo', { priority: 'Low' })]
    const actor = open('/w/acme/projects/p1')
    await screen.findByRole('button', { name: 'Task a' })

    await actor.selectOptions(screen.getByLabelText('Assignee'), 'Ada Demo')
    expect(cards('To Do')).toEqual(['Task a'])
    await actor.selectOptions(screen.getByLabelText('Assignee'), 'Everyone')
    await actor.selectOptions(screen.getByLabelText('Priority'), 'Low')
    expect(cards('To Do')).toEqual(['Task b'])
  })

  it('is read-only for people outside the team', async () => {
    role = 'Member'
    contribute = false
    manage = false
    const actor = open('/w/acme/projects/p1')

    await actor.click(await screen.findByRole('button', { name: 'Task a' }))

    const panel = within(screen.getByRole('dialog'))
    expect(await panel.findByLabelText('Title')).toBeDisabled()
    expect(panel.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Move Task a' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'New task' })).not.toBeInTheDocument()
  })
})

describe('task panel', () => {
  it('lets a team member move and comment on their own task but not edit or archive it', async () => {
    role = 'Member'
    manage = false
    tasks = [task('a', 'ToDo', { assignee: { id: 'u1', fullName: 'Ada Demo' } })]
    const actor = open('/w/acme/projects/p1?task=a')
    const panel = within(await screen.findByRole('dialog'))

    for (const label of ['Title', 'Description', 'Assignee', 'Priority', 'Start date', 'Due date', 'Labels'])
      expect(await panel.findByLabelText(label)).toBeDisabled()
    expect(panel.getByLabelText('Assignee')).toHaveValue('u1')
    for (const name of ['Save', 'Archive']) expect(panel.queryByRole('button', { name })).not.toBeInTheDocument()
    expect(panel.getByLabelText('Add a comment')).toBeEnabled()
    await actor.selectOptions(panel.getByLabelText('Status'), 'Review')
    await waitFor(() => expect(tasks[0]).toMatchObject({ status: 'Review', title: 'Task a' }))
  })

  it("does not offer a team member to move other people's or unassigned tasks", async () => {
    role = 'Member'
    manage = false
    tasks = [
      task('mine', 'ToDo', { assignee: { id: 'u1', fullName: 'Ada Demo' } }),
      task('other', 'ToDo', { assignee: { id: 'u2', fullName: 'Bea' } }),
      task('free'),
    ]
    const actor = open('/w/acme/projects/p1')
    expect(await screen.findByRole('button', { name: 'Move Task mine' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Move Task other' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Move Task free' })).not.toBeInTheDocument()

    await actor.click(screen.getByRole('button', { name: 'Task free' }))
    const panel = within(screen.getByRole('dialog'))
    expect(await panel.findByLabelText('Add a comment')).toBeEnabled()
    expect(panel.queryByLabelText('Status')).not.toBeInTheDocument()
  })

  it('lets a team member create tasks without assignee or status', async () => {
    role = 'Member'
    manage = false
    let sent: unknown
    server.use(
      http.post(`${base}/projects/p1/tasks`, async ({ request }) => {
        sent = await request.json()
        return HttpResponse.json(task('new'), { status: 201 })
      }),
    )
    const actor = open('/w/acme/projects/p1')
    await actor.click(await screen.findByRole('button', { name: 'New task' }))
    const dialog = within(screen.getByRole('dialog'))
    expect(dialog.queryByLabelText('Assignee')).not.toBeInTheDocument()
    expect(dialog.queryByLabelText('Status')).not.toBeInTheDocument()
    await actor.type(dialog.getByLabelText('Title'), 'Idea')
    await actor.click(dialog.getByRole('button', { name: 'Create task' }))
    await waitFor(() => expect(sent).toMatchObject({ title: 'Idea', assigneeId: null, status: 'ToDo' }))
  })

  it('reports a conflicting edit, keeps the text and can load the latest version', async () => {
    server.use(
      http.put(`${base}/tasks/a`, () => {
        tasks = tasks.map((x) => (x.id === 'a' ? { ...x, title: 'Theirs', version: 9 } : x))
        return problem(409, 'changed_meanwhile', 'Changed by someone else.')
      }),
    )
    const actor = open('/w/acme/projects/p1?task=a')
    const title = await screen.findByLabelText('Title')

    await actor.clear(title)
    await actor.type(title, 'Mine')
    await actor.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Changed by someone else.')
    expect(title).toHaveValue('Mine')
    await actor.click(screen.getByRole('button', { name: 'Load latest version' }))
    await waitFor(() => expect(screen.getByLabelText('Title')).toHaveValue('Theirs'))
  })

  it('adds comments', async () => {
    server.use(
      http.post(`${base}/tasks/a/comments`, async ({ request }) => {
        const { body } = (await request.json()) as { body: string }
        return HttpResponse.json({ id: 'c1', author: me, body, createdAt: me.createdAt }, { status: 201 })
      }),
    )
    const actor = open('/w/acme/projects/p1?task=a')
    await actor.type(await screen.findByLabelText('Add a comment'), 'Looks good')
    await actor.click(screen.getByRole('button', { name: 'Send' }))
    expect(await screen.findByText('Looks good', { selector: 'p' })).toBeInTheDocument()
    expect(screen.getByLabelText('Add a comment')).toHaveValue('')
  })
})

it('groups my tasks by when they are due', async () => {
  const mine = [
    task('late', 'ToDo', { dueDate: dayFromToday(-1) }),
    task('now', 'Review', { dueDate: dayFromToday(0) }),
    task('soon', 'ToDo', { dueDate: dayFromToday(1) }),
    task('done', 'Done', { dueDate: dayFromToday(-5), completedAt: me.createdAt }),
    task('other', 'ToDo', { projectId: 'p2', projectName: 'Other' }),
  ]
  server.use(http.get(`${base}/my-tasks`, () => HttpResponse.json(mine)))
  const actor = open('/w/acme/my-tasks')
  await screen.findByText('Task late')

  const groups = { Overdue: 'late', Today: 'now', Upcoming: 'soon', 'No due date': 'other', 'Completed in the last 30 days': 'done' }
  for (const [name, id] of Object.entries(groups)) expect(cards(name)).toEqual([`Task ${id}`])

  await actor.selectOptions(screen.getByLabelText('Project'), 'Other')
  expect(screen.queryByText('Task late')).not.toBeInTheDocument()
  expect(screen.getByText('Task other')).toBeInTheDocument()
})

it('switches the whole interface to Turkish and back', async () => {
  const actor = open('/w/acme/projects')
  await screen.findByRole('heading', { name: 'Projects' })

  await actor.click(screen.getByRole('button', { name: 'Türkçe' }))
  expect(await screen.findByRole('heading', { name: 'Projeler' })).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Müşteriler' })).toBeInTheDocument()
  expect(document.documentElement).toHaveAttribute('lang', 'tr')

  await actor.click(screen.getByRole('button', { name: 'English' }))
  expect(await screen.findByRole('heading', { name: 'Projects' })).toBeInTheDocument()
})

it('places a card below another one or on top', () => {
  const list = [task('a'), task('b'), task('c', 'Done')]
  const ids = (l: Task[], s: TaskStatus) => l.filter((x) => x.status === s).map((x) => x.id)
  expect(ids(placeTask(list, 'a', 'ToDo', 'b'), 'ToDo')).toEqual(['b', 'a'])
  expect(ids(placeTask(list, 'a', 'Done', 'c'), 'Done')).toEqual(['c', 'a'])
  expect(ids(placeTask(list, 'b', 'Done', null), 'Done')).toEqual(['b', 'c'])
})
