import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { beforeEach, describe, expect, it } from 'vitest'
import { routes } from '@/app/routes'
import { request } from '@/lib/api'
import { server } from '@/test/server'
import { setAnonymous, setAuthenticated } from './session'

const user = { id: '1', email: 'ada@example.test', fullName: 'Ada Demo', createdAt: '2026-01-01T00:00:00Z' }
const session = (accessToken = 'token-1') => ({ accessToken, accessTokenExpiresAt: '2026-01-01T00:15:00Z', user })
const problem = (status: number, code: string, detail: string, extra = {}) =>
  HttpResponse.json({ status, code, detail, ...extra }, { status })

function open(path: string) {
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />)
  return userEvent.setup()
}

beforeEach(() => setAnonymous())

describe('signing in', () => {
  it('returns to the page that required a session', async () => {
    server.use(http.post('/api/auth/login', () => HttpResponse.json(session())))
    const actor = open('/account')

    await actor.type(await screen.findByLabelText('Email'), user.email)
    await actor.type(screen.getByLabelText('Password'), 'long-enough-pw{Enter}')

    expect(await screen.findByRole('heading', { name: 'Account' })).toBeInTheDocument()
    expect(screen.getByLabelText('Email')).toHaveValue(user.email)
  })

  it('shows why the server refused', async () => {
    server.use(
      http.post('/api/auth/login', () => problem(401, 'invalid_credentials', 'Email or password is incorrect.')),
    )
    const actor = open('/login')

    await actor.type(screen.getByLabelText('Email'), user.email)
    await actor.type(screen.getByLabelText('Password'), 'wrong{Enter}')

    expect(await screen.findByRole('alert')).toHaveTextContent('Email or password is incorrect.')
  })
})

describe('registering', () => {
  it('validates before calling the server and focuses the first problem', async () => {
    const actor = open('/register')

    await actor.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByText('Enter your name.')).toBeInTheDocument()
    expect(screen.getByLabelText('Full name')).toHaveFocus()
    expect(screen.getByLabelText('Password')).toHaveAccessibleDescription('Use at least 10 characters.')
  })

  it('puts server validation errors next to their field', async () => {
    server.use(
      http.post('/api/auth/register', () =>
        problem(400, 'validation_failed', '', { errors: { email: ['Email is not allowed.'] } }),
      ),
    )
    const actor = open('/register')

    await actor.type(screen.getByLabelText('Full name'), 'Ada')
    await actor.type(screen.getByLabelText('Email'), user.email)
    await actor.type(screen.getByLabelText('Password'), 'long-enough-pw{Enter}')

    await waitFor(() => expect(screen.getByLabelText('Email')).toHaveAccessibleDescription('Email is not allowed.'))
  })
})

describe('session renewal', () => {
  it('refreshes once for parallel requests and retries them', async () => {
    let refreshes = 0
    server.use(
      http.get('/api/me', ({ request: r }) =>
        r.headers.get('Authorization') === 'Bearer token-2'
          ? HttpResponse.json(user)
          : problem(401, 'unauthenticated', ''),
      ),
      http.post('/api/auth/refresh', () => {
        refreshes++
        return HttpResponse.json(session('token-2'))
      }),
    )
    setAuthenticated(session('expired'))

    await Promise.all([request('/me'), request('/me'), request('/me')])

    expect(refreshes).toBe(1)
  })

  it('sends the user to sign in when the session is over', async () => {
    server.use(
      http.put('/api/me', () => problem(401, 'unauthenticated', '')),
      http.post('/api/auth/refresh', () => problem(401, 'session_expired', 'Expired')),
    )
    setAuthenticated(session())
    const actor = open('/account')

    await actor.type(screen.getByLabelText('Full name'), ' II')
    await actor.click(screen.getByRole('button', { name: 'Save profile' }))

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
  })
})

it('signs out', async () => {
  server.use(http.post('/api/auth/logout', () => new HttpResponse(null, { status: 204 })))
  setAuthenticated(session())
  const actor = open('/account')

  await actor.click(screen.getByRole('button', { name: 'Sign out' }))

  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
})
