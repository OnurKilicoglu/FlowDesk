import { useQuery } from '@tanstack/react-query'
import type { Role } from '@/features/workspaces/api'
import { request } from '@/lib/api'
import { queryClient, refreshWorkspaces } from '@/lib/queryClient'

export type Member = { userId: string; fullName: string; email: string; role: Role; joinedAt: string }

const key = (workspaceId: string) => ['workspace', workspaceId, 'members']

export const useMembers = (workspaceId: string) =>
  useQuery({ queryKey: key(workspaceId), queryFn: () => request<Member[]>(`/workspaces/${workspaceId}/members`) })

// Also after a failure: a refusal usually means the page was showing something outdated.
// Invitations are included, because they are revoked along with the inviter's rights.
const refresh = (workspaceId: string) => queryClient.invalidateQueries({ queryKey: ['workspace', workspaceId] })

export const changeRole = (workspaceId: string, userId: string, role: Role) =>
  request(`/workspaces/${workspaceId}/members/${userId}/role`, { method: 'PUT', body: { role } }).finally(() =>
    refresh(workspaceId),
  )

export const removeMember = (workspaceId: string, userId: string) =>
  request(`/workspaces/${workspaceId}/members/${userId}`, { method: 'DELETE' }).finally(() => refresh(workspaceId))

export async function leaveWorkspace(workspaceId: string, userId: string) {
  await request(`/workspaces/${workspaceId}/members/${userId}`, { method: 'DELETE' })
  await refreshWorkspaces()
}

export async function transferOwnership(workspaceId: string, userId: string) {
  await request(`/workspaces/${workspaceId}/transfer-ownership`, { method: 'POST', body: { userId } })
  await Promise.all([refresh(workspaceId), refreshWorkspaces()])
}
