import { QueryCache, QueryClient } from '@tanstack/react-query'
import { ApiError } from './api'

const isAccessError = (error: unknown) => error instanceof ApiError && (error.status === 403 || error.status === 404)

export const queryClient: QueryClient = new QueryClient({
  queryCache: new QueryCache({
    onError: (error, query) => {
      // Losing access inside a workspace means the cached list of workspaces and roles is out of date.
      if (isAccessError(error) && query.queryKey[0] === 'workspace') refreshWorkspaces()
    },
  }),
  defaultOptions: {
    queries: {
      staleTime: 15_000,
      retry: (count, error) => count < 2 && error instanceof ApiError && (error.status === 0 || error.status >= 500),
    },
  },
})

export const refreshWorkspaces = () => queryClient.invalidateQueries({ queryKey: ['workspaces'] })
