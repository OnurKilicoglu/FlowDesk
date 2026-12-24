import type { HubConnection } from '@microsoft/signalr'
import { useSyncExternalStore } from 'react'
import { toast } from '@/components/ui/toast'
import { getSession } from '@/features/auth/session'
import { refreshBoard, refreshOpenTask } from '@/features/tasks/api'
import { clientId, refreshSession } from './api'
import { t } from './i18n'
import { queryClient, refreshWorkspaces } from './queryClient'

export type RealtimeEvent = {
  kind: 'Task' | 'Project' | 'Customer' | 'Member' | 'Notification' | 'AccessRevoked'
  workspaceId: string | null
  projectId: string | null
  taskId: string | null
  origin: string | null
}

// Which lists show something derived from the changed record.
const affected: Partial<Record<RealtimeEvent['kind'], string[]>> = {
  Task: ['projects', 'my-tasks', 'dashboard', 'activity'],
  Project: ['projects', 'customers', 'my-tasks', 'dashboard', 'activity'],
  Customer: ['customers', 'projects', 'dashboard', 'activity'],
  Member: ['members', 'invitations', 'dashboard', 'activity'],
}

/** Events say what changed, not how. The current state always comes from the API. */
export function applyEvents(events: RealtimeEvent[]) {
  const keys = new Map<string, readonly string[]>()
  const invalidate = (...key: string[]) => keys.set(key.join('/'), key)

  for (const e of events) {
    if (e.kind === 'Notification') {
      invalidate('notifications')
      continue
    }
    if (e.kind === 'AccessRevoked') {
      queryClient.removeQueries({ queryKey: ['workspace', e.workspaceId] })
      void refreshWorkspaces()
      toast(t('Your access to a workspace has ended.'), 'error')
      continue
    }
    // This tab has already updated itself after its own change.
    if (e.origin === clientId || !e.workspaceId) continue

    affected[e.kind]?.forEach((part) => invalidate('workspace', e.workspaceId!, part))
    if (e.kind === 'Member') invalidate('workspaces')
    if ((e.kind === 'Task' || e.kind === 'Project') && e.projectId) refreshBoard(e.workspaceId, e.projectId)
    if (e.kind === 'Project' && !e.projectId) invalidate('workspace', e.workspaceId, 'tasks')
    if (e.kind === 'Task' && e.taskId) void refreshOpenTask(e.workspaceId, e.taskId)
  }
  keys.forEach((queryKey) => void queryClient.invalidateQueries({ queryKey }))
}

type State = 'connecting' | 'live' | 'offline'
let state: State = 'connecting'
const listeners = new Set<() => void>()
function setState(next: State) {
  state = next
  listeners.forEach((notify) => notify())
}
export const useRealtimeState = () =>
  useSyncExternalStore((notify) => {
    listeners.add(notify)
    return () => listeners.delete(notify)
  }, () => state)

let wanted: string | null = null
let active: HubConnection | null = null

/** Changes made between loading the page and joining, or while disconnected, were not announced. */
const catchUp = () => {
  void refreshWorkspaces()
  void queryClient.invalidateQueries({ queryKey: ['notifications'] })
  // An open task form is left alone; it reports a conflict when it is saved.
  void queryClient.invalidateQueries({ predicate: (q) => q.queryKey[0] === 'workspace' && q.queryKey[2] !== 'task' })
}

async function join() {
  if (!active) return
  if (!wanted) await active.invoke('Leave')
  else if (!(await active.invoke<boolean>('Join', wanted))) await refreshWorkspaces()
}

/** The server allows one workspace per connection and checks membership when it is joined. */
export function followWorkspace(workspaceId: string | null) {
  if (workspaceId === wanted) return
  wanted = workspaceId
  // A failure ends in a lost connection, and reconnecting joins again.
  if (active) join().then(catchUp, () => {})
}

async function accessToken() {
  const { accessToken: token, expiresAt } = getSession()
  if (token && expiresAt && Date.parse(expiresAt) - Date.now() > 15_000) return token
  await refreshSession()
  return getSession().accessToken ?? ''
}

const pause = (ms: number, signal: AbortSignal) =>
  new Promise<void>((resolve) => {
    const done = () => {
      clearTimeout(timer)
      window.removeEventListener('online', done)
      signal.removeEventListener('abort', done)
      resolve()
    }
    const timer = setTimeout(done, ms)
    window.addEventListener('online', done)
    signal.addEventListener('abort', done)
  })

/**
 * Keeps a connection open until the returned function is called. One loop covers every way of
 * losing it: network failure, a restarted server, and the regular end when the token expires.
 */
export function startRealtime() {
  const abort = new AbortController()
  void run(abort.signal)
  return () => abort.abort()
}

async function run(signal: AbortSignal) {
  const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr')
  let failures = 0
  let batch: RealtimeEvent[] = []

  while (!signal.aborted) {
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/workspace', { accessTokenFactory: accessToken })
      .configureLogging(LogLevel.None)
      .build()
    connection.on('changed', (event: RealtimeEvent) => {
      // Several events often belong to one action; load the result once.
      if (batch.length === 0) {
        setTimeout(() => {
          const events = batch
          batch = []
          if (!signal.aborted) applyEvents(events)
        }, 150)
      }
      batch.push(event)
    })
    const closed = new Promise<void>((resolve) => connection.onclose(() => resolve()))
    const stop = () => void connection.stop()
    signal.addEventListener('abort', stop)

    try {
      await connection.start()
      if (!signal.aborted) {
        active = connection
        await join()
        failures = 0
        setState('live')
        catchUp()
        await closed
      }
    } catch {
      await connection.stop()
    }
    signal.removeEventListener('abort', stop)
    if (active === connection) active = null
    if (signal.aborted) break
    setState('offline')
    // Random delay, so clients do not all return in the same moment after a server restart.
    await pause(Math.min(30_000, 1000 * 2 ** failures++) * (0.5 + Math.random() / 2), signal)
  }
}
