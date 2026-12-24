import { getSession, setAnonymous, setAuthenticated, type AuthResponse } from '@/features/auth/session'
import { translate } from './i18n'

/** Names this tab, so it can recognise the live updates caused by its own requests. */
export const clientId = crypto.randomUUID?.() ?? '00000000-0000-4000-8000-' + String(Math.floor(Math.random() * 1e12)).padStart(12, '0')

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly fieldErrors: Record<string, string[]>

  constructor(status: number, code: string, message: string, fieldErrors: Record<string, string[]> = {}) {
    super(message)
    this.status = status
    this.code = code
    this.fieldErrors = fieldErrors
  }
}

export const isMissing = (error: unknown) => error instanceof ApiError && error.status === 404

export const errorMessage = (error: unknown) =>
  translate(error instanceof ApiError ? error.message : 'Something went wrong. Try again.')

type RequestOptions = { method?: 'GET' | 'POST' | 'PUT' | 'DELETE'; body?: unknown }

async function send<T>(path: string, { method = 'GET', body }: RequestOptions, accessToken?: string): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: {
        'X-Client-Id': clientId,
        ...(body !== undefined && { 'Content-Type': 'application/json' }),
        ...(accessToken && { Authorization: `Bearer ${accessToken}` }),
      },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, 'network', 'Cannot reach the server. Check your connection.')
  }

  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new ApiError(
      response.status,
      problem?.code ?? 'unexpected',
      problem?.detail ?? 'Something went wrong. Try again.',
      problem?.errors,
    )
  }
  return response.status === 204 ? (undefined as T) : response.json()
}

let pendingRefresh: Promise<void> | null = null

/**
 * Trades the refresh cookie for a new access token. The server treats a replayed refresh
 * token as theft and ends the session, so calls must never overlap: the shared promise
 * covers this tab and the Web Lock covers the others.
 */
export function refreshSession(): Promise<void> {
  pendingRefresh ??= (async () => {
    const refresh = () => send<AuthResponse>('/auth/refresh', { method: 'POST' })
    try {
      setAuthenticated(await (navigator.locks ? navigator.locks.request('flowdesk.refresh', refresh) : refresh()))
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) setAnonymous()
      throw error
    }
  })().finally(() => {
    pendingRefresh = null
  })
  return pendingRefresh
}

/** For endpoints that work without a session. */
export const publicRequest = <T>(path: string, options: RequestOptions = {}) => send<T>(path, options)

/** For endpoints that need a session; renews an expired access token once and retries. */
export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const used = getSession().accessToken
  try {
    return await send<T>(path, options, used)
  } catch (error) {
    if (!(error instanceof ApiError) || error.status !== 401) throw error
    // A slow answer to the old token may arrive after another request has renewed it already.
    if (getSession().accessToken === used) await refreshSession()
    return send<T>(path, options, getSession().accessToken)
  }
}
