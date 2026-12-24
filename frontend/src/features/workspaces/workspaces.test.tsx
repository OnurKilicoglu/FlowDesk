import { screen, waitFor, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { setAnonymous, setAuthenticated } from '@/features/auth/session'
import type { Invitation } from '@/features/invitations/api'
import type { Member } from '@/features/members/api'
import { open, problem } from '@/test/app'
import { server } from '@/test/server'
import type { Role, Workspace } from './api'

const me = { id: 'u1', email: 'ada@example.test', fullName: 'Ada Demo', createdAt: '2026-01-01T00:00:00Z' }
const session = { accessToken: 't', accessTokenExpiresAt: '2026-01-01T00:15:00Z', user: me }
const person = (userId: string, fullName: string, role: Role): Member => ({
  userId, fullName, role, email: `${userId}@example.test`, joinedAt: '2026-01-01T00:00:00Z',
})

// A small in-memory server, so each test checks what the user sees after a real round trip.
let workspaces: Workspace[]
let members: Member[]
let invitations: Invitation[]

const asRole = (role: Role) => {
  workspaces = [{ id: 'w1', name: 'Acme', slug: 'acme-1', role }]
  members = [
    person('u1', 'Ada Demo', role),
    person('u2', 'Bea Admin', 'Admin'),
    person('u3', 'Cem Member', 'Member'),
    ...(role === 'Owner' ? [] : [person('u4', 'Dee Owner', 'Owner')]),
  ]
}

beforeEach(() => {
  setAuthenticated(session)
  invitations = []
  asRole('Owner')
  server.use(
    http.get('/api/workspaces', () => HttpResponse.json(workspaces)),
    http.post('/api/workspaces', async ({ request }) => {
      const { name } = (await request.json()) as { name: string }
      const created: Workspace = { id: `id-${name}`, name, slug: `${name.toLowerCase()}-9`, role: 'Owner' }
      workspaces = [...workspaces, created]
      return HttpResponse.json(created, { status: 201 })
    }),
    http.get('/api/workspaces/:id/projects', () => HttpResponse.json({ items: [], total: 0, page: 1, pageSize: 18 })),
    http.get('/api/workspaces/:id/customers/options', () => HttpResponse.json([])),
    http.get('/api/workspaces/:id/members', () => HttpResponse.json(members)),
    http.get('/api/workspaces/:id/invitations', () => HttpResponse.json(invitations)),
  )
})

describe('entering a workspace', () => {
  it('starts with onboarding and continues into the new workspace', async () => {
    workspaces = []
    const actor = open('/')

    await actor.type(await screen.findByLabelText('Workspace name'), 'Fresh')
    await actor.click(screen.getByRole('button', { name: 'Create workspace' }))

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /current: Fresh/ })).toBeInTheDocument()
  })

  it('switches between workspaces', async () => {
    workspaces.push({ id: 'w2', name: 'Beta', slug: 'beta-2', role: 'Member' })
    const actor = open('/w/acme-1/members')

    await actor.click(await screen.findByRole('button', { name: /current: Acme/ }))
    await actor.click(screen.getByRole('link', { name: /Beta/ }))

    expect(await screen.findByRole('button', { name: /current: Beta/ })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Settings' })).not.toBeInTheDocument()
  })

  it('refuses a workspace the user does not belong to', async () => {
    open('/w/someone-else/members')
    expect(await screen.findByRole('heading', { name: 'You don’t have access' })).toBeInTheDocument()
  })

  it('refuses the settings to an admin', async () => {
    asRole('Admin')
    open('/w/acme-1/settings')
    expect(await screen.findByRole('heading', { name: 'You don’t have access' })).toBeInTheDocument()
  })

  it('shows the refusal when membership ends while the page is open', async () => {
    server.use(
      http.get('/api/workspaces/:id/projects', () => HttpResponse.json({ items: [], total: 0, page: 1, pageSize: 18 })),
    http.get('/api/workspaces/:id/customers/options', () => HttpResponse.json([])),
    http.get('/api/workspaces/:id/members', () => {
        workspaces = []
        return problem(404, 'workspace_not_found', '')
      }),
    )
    open('/w/acme-1/members')
    expect(await screen.findByRole('heading', { name: 'You don’t have access' })).toBeInTheDocument()
  })
})

describe('managing members', () => {
  it('lets the owner change a role', async () => {
    server.use(
      http.put('/api/workspaces/w1/members/u3/role', async ({ request }) => {
        const { role } = (await request.json()) as { role: Role }
        members = members.map((m) => (m.userId === 'u3' ? { ...m, role } : m))
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const actor = open('/w/acme-1/members')

    await actor.selectOptions(await screen.findByLabelText('Role of Cem Member'), 'Admin')

    expect(await screen.findByText('Cem Member is now an admin')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByLabelText('Role of Cem Member')).toHaveValue('Admin'))
  })

  it('offers an admin only what the server would allow', async () => {
    asRole('Admin')
    open('/w/acme-1/members')

    expect(await screen.findByRole('button', { name: 'Remove Cem Member' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Remove Bea Admin' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Remove Dee Owner' })).not.toBeInTheDocument()
    expect(screen.queryByLabelText(/^Role of/)).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Leave workspace' })).toBeInTheDocument()
  })

  it('keeps the dialog open and explains when removal is refused', async () => {
    server.use(http.delete('/api/workspaces/w1/members/u3', () => problem(409, 'in_use', 'Still in use.')))
    const actor = open('/w/acme-1/members')

    await actor.click(await screen.findByRole('button', { name: 'Remove Cem Member' }))
    const dialog = screen.getByRole('dialog')
    await actor.click(within(dialog).getByRole('button', { name: 'Remove member' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Still in use.')
  })

  it('filters by text and role', async () => {
    const actor = open('/w/acme-1/members')
    const rows = () => within(screen.getByRole('list', { name: 'Members' })).getAllByRole('listitem')
    await screen.findByText('Bea Admin')

    await actor.type(screen.getByLabelText('Search'), 'cem')
    expect(rows()).toHaveLength(1)
    await actor.selectOptions(screen.getByLabelText('Role'), 'Admin')
    expect(screen.getByText('No members match.')).toBeInTheDocument()
  })
})

describe('invitations', () => {
  it('creates a link with the token in the fragment', async () => {
    server.use(
      http.post('/api/workspaces/w1/invitations', () => HttpResponse.json({ token: 'secret-token' }, { status: 201 })),
    )
    const actor = open('/w/acme-1/members')

    await actor.click(await screen.findByRole('button', { name: 'Invite' }))
    await actor.type(screen.getByLabelText('Email'), 'guest@example.test')
    await actor.click(screen.getByRole('button', { name: 'Create link' }))

    expect(await screen.findByLabelText('Invitation link')).toHaveValue('http://localhost/invite#secret-token')
  })

  it('takes a new user through registration back to the invitation and into the workspace', async () => {
    setAnonymous()
    workspaces = []
    server.use(
      http.post('/api/invitations/preview', () =>
        HttpResponse.json({ workspaceName: 'Acme', email: me.email, role: 'Member', invitedBy: 'Dee' }),
      ),
      http.post('/api/auth/register', () => HttpResponse.json(session, { status: 201 })),
      http.post('/api/invitations/accept', async ({ request }) => {
        expect(await request.json()).toEqual({ token: 'secret-token' })
        asRole('Member')
        return HttpResponse.json(workspaces[0])
      }),
    )
    const actor = open('/invite#secret-token')

    await actor.click(await screen.findByRole('button', { name: 'Create account' }))
    expect(screen.getByLabelText('Email')).toHaveValue(me.email)
    await actor.type(screen.getByLabelText('Full name'), me.fullName)
    await actor.type(screen.getByLabelText('Password'), 'long-enough-pw{Enter}')
    await actor.click(await screen.findByRole('button', { name: 'Join workspace' }))

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument()
  })

  it('explains a used link and a wrong account', async () => {
    server.use(
      http.post('/api/invitations/preview', () => problem(410, 'invitation_used', 'This invitation has already been used.')),
    )
    open('/invite#old')
    expect(await screen.findByText('This invitation has already been used.')).toBeInTheDocument()
  })

  it('offers to switch accounts when signed in as someone else', async () => {
    server.use(
      http.post('/api/invitations/preview', () =>
        HttpResponse.json({ workspaceName: 'Acme', email: 'other@example.test', role: 'Member', invitedBy: 'Dee' }),
      ),
    )
    open('/invite#x')
    expect(await screen.findByRole('button', { name: 'Use another account' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Join workspace' })).not.toBeInTheDocument()
  })
})
