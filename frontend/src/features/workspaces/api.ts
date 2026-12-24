import { useQuery } from '@tanstack/react-query'
import { request } from '@/lib/api'
import { queryClient } from '@/lib/queryClient'

export type Role = 'Owner' | 'Admin' | 'Member'
export type Workspace = { id: string; name: string; slug: string; role: Role }

export const useWorkspaces = () =>
  useQuery({ queryKey: ['workspaces'], queryFn: () => request<Workspace[]>('/workspaces') })

/** Puts a workspace into the cached list, so navigating to it right away works. */
export function cacheWorkspace(workspace: Workspace) {
  queryClient.setQueryData<Workspace[]>(['workspaces'], (list = []) =>
    [...list.filter((w) => w.id !== workspace.id), workspace].sort((a, b) => a.name.localeCompare(b.name)),
  )
}

export async function createWorkspace(body: { name: string }) {
  const workspace = await request<Workspace>('/workspaces', { method: 'POST', body })
  cacheWorkspace(workspace)
  return workspace
}

export async function renameWorkspace(id: string, body: { name: string }) {
  cacheWorkspace(await request<Workspace>(`/workspaces/${id}`, { method: 'PUT', body }))
}

const LAST_KEY = 'flowdesk.workspace'

/** Remembers the last workspace as a convenience; the server checks access on every request. */
export function rememberWorkspace(slug: string) {
  try {
    localStorage.setItem(LAST_KEY, slug)
  } catch {
    // Storage unavailable: the first workspace opens next time.
  }
}

export function pickWorkspace(list: Workspace[]) {
  let last: string | null = null
  try {
    last = localStorage.getItem(LAST_KEY)
  } catch {
    // Storage unavailable.
  }
  return list.find((w) => w.slug === last) ?? list[0]
}
