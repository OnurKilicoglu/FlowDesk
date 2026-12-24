import { useQuery } from '@tanstack/react-query'
import { cacheWorkspace, type Role, type Workspace } from '@/features/workspaces/api'
import { publicRequest, request } from '@/lib/api'
import { queryClient } from '@/lib/queryClient'

export type Invitation = {
  id: string
  email: string
  role: Role
  status: 'Pending' | 'Accepted' | 'Revoked' | 'Expired'
  invitedBy: string
  createdAt: string
  expiresAt: string
}
export type InvitationPreview = { workspaceName: string; email: string; role: Role; invitedBy: string }

const key = (workspaceId: string) => ['workspace', workspaceId, 'invitations']
const refresh = (workspaceId: string) => queryClient.invalidateQueries({ queryKey: key(workspaceId) })

export const useInvitations = (workspaceId: string) =>
  useQuery({
    queryKey: key(workspaceId),
    queryFn: () => request<Invitation[]>(`/workspaces/${workspaceId}/invitations`),
  })

/**
 * Returns the link to pass on. The token sits in the URL fragment, which browsers never
 * send to a server, so it stays out of access logs and Referer headers.
 */
export async function createInvitation(workspaceId: string, body: { email: string; role: Role }) {
  const { token } = await request<{ token: string }>(`/workspaces/${workspaceId}/invitations`, { method: 'POST', body })
  void refresh(workspaceId)
  return `${window.location.origin}/invite#${token}`
}

export const revokeInvitation = (workspaceId: string, id: string) =>
  request(`/workspaces/${workspaceId}/invitations/${id}`, { method: 'DELETE' }).finally(() => refresh(workspaceId))

export const useInvitationPreview = (token: string) =>
  useQuery({
    queryKey: ['invitation', token],
    queryFn: () => publicRequest<InvitationPreview>('/invitations/preview', { method: 'POST', body: { token } }),
    enabled: token !== '',
    staleTime: Infinity,
  })

export async function acceptInvitation(token: string) {
  const workspace = await request<Workspace>('/invitations/accept', { method: 'POST', body: { token } })
  // Load the full list first: caching one entry into an empty cache would hide the others.
  await queryClient.invalidateQueries({ queryKey: ['workspaces'] })
  if (queryClient.getQueryData(['workspaces'])) cacheWorkspace(workspace)
  return workspace
}
