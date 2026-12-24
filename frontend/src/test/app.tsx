import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse } from 'msw'
import { createMemoryRouter } from 'react-router'
import { App } from '@/app/App'
import { routes } from '@/app/routes'

/** Renders the whole app at a path, as main.tsx does. */
export function open(path: string) {
  render(<App router={createMemoryRouter(routes, { initialEntries: [path] })} />)
  return userEvent.setup()
}

export const problem = (status: number, code: string, detail: string, extra = {}) =>
  HttpResponse.json({ status, code, detail, ...extra }, { status })
