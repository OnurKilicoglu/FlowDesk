import { screen, waitFor, within } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { beforeEach, expect, it } from 'vitest'
import { setAnonymous, setAuthenticated } from '@/features/auth/session'
import { setLanguage } from '@/lib/i18n'
import { open } from '@/test/app'
import { server } from '@/test/server'

const user = { id: 'u1', email: 'ada@example.test', fullName: 'Ada Demo', createdAt: '2026-01-01T00:00:00Z' }

beforeEach(() => {
  setLanguage('en')
  document.documentElement.classList.remove('dark')
  setAuthenticated({ accessToken: 't', accessTokenExpiresAt: '2999-01-01T00:00:00Z', user })
  server.use(http.get('/api/workspaces', () => HttpResponse.json([{ id: 'w1', name: 'Acme', slug: 'acme', role: 'Owner' }])))
})

it('keeps the sidebar for navigation and the controls in the top bar', async () => {
  open('/w/acme/activity')
  await screen.findByRole('link', { name: 'Dashboard' })

  const sidebar = within(screen.getByRole('complementary'))
  expect(sidebar.getAllByRole('button').map((b) => b.getAttribute('aria-label'))).toEqual(['Switch workspace, current: Acme'])
  expect(sidebar.getAllByRole('link').map((a) => a.textContent)).toEqual([
    'Dashboard', 'Customers', 'Projects', 'My tasks', 'Members', 'Activity history', 'Settings', 'Account',
  ])
  const bar = within(screen.getByRole('banner'))
  for (const name of ['Notifications', 'Switch to dark mode', 'Language', 'Profile menu, Ada Demo'])
    expect(bar.getByRole('button', { name })).toBeInTheDocument()
})

it('changes the language with the keyboard, remembers it and keeps the focus', async () => {
  const actor = open('/w/acme/activity')
  await screen.findByRole('heading', { name: 'Activity history' })

  screen.getByRole('button', { name: 'Language' }).focus()
  await actor.keyboard('{Enter}')
  expect(screen.getByRole('menuitemradio', { name: 'English' })).toHaveFocus()
  expect(screen.getByRole('menuitemradio', { name: 'English' })).toBeChecked()
  await actor.keyboard('{Escape}')
  expect(screen.queryByRole('menu')).not.toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Language' })).toHaveFocus()

  await actor.keyboard('{Enter}{ArrowDown}{Enter}')
  expect(await screen.findByRole('heading', { name: 'Aktivite geçmişi' })).toBeInTheDocument()
  await waitFor(() => expect(screen.getByRole('button', { name: 'Dil' })).toHaveFocus())
  expect(document.documentElement).toHaveAttribute('lang', 'tr')
  expect(localStorage.getItem('flowdesk.language')).toBe('tr')
})

it('changes the theme and remembers it', async () => {
  const actor = open('/w/acme/activity')
  await actor.click(await screen.findByRole('button', { name: 'Switch to dark mode' }))
  expect(document.documentElement).toHaveClass('dark')
  expect(localStorage.getItem('flowdesk.theme')).toBe('dark')
  await actor.click(screen.getByRole('button', { name: 'Switch to light mode' }))
  expect(document.documentElement).not.toHaveClass('dark')
  expect(localStorage.getItem('flowdesk.theme')).toBe('light')
})

it('opens and closes the navigation on small screens with the focus following', async () => {
  const actor = open('/w/acme/activity')
  await screen.findByRole('link', { name: 'Dashboard' })
  const button = screen.getByRole('button', { name: 'Menu' })
  await actor.click(button)
  expect(button).toHaveAttribute('aria-expanded', 'true')
  expect(screen.getByRole('complementary')).toContainElement(document.activeElement as HTMLElement)
  await actor.keyboard('{Escape}')
  expect(button).toHaveAttribute('aria-expanded', 'false')
  expect(button).toHaveFocus()
})

it('offers language and theme before signing in', async () => {
  setAnonymous()
  open('/login')
  expect(await screen.findByRole('button', { name: 'Language' })).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Switch to dark mode' })).toBeInTheDocument()
})
