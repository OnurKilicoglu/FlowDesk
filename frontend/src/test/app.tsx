import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { HttpResponse } from 'msw'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { routes } from '@/app/routes'
import { Toaster } from '@/components/ui/Toaster'
import { queryClient } from '@/lib/queryClient'

/** Renders the whole app at a path, as main.tsx does. */
export function open(path: string) {
  render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />
      <Toaster />
    </QueryClientProvider>,
  )
  return userEvent.setup()
}

export const problem = (status: number, code: string, detail: string, extra = {}) =>
  HttpResponse.json({ status, code, detail, ...extra }, { status })
