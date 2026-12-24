import { useSyncExternalStore } from 'react'

export type User = { id: string; email: string; fullName: string; createdAt: string }
export type AuthResponse = { accessToken: string; accessTokenExpiresAt: string; user: User }

type Session =
  | { status: 'loading' | 'anonymous'; user?: undefined; accessToken?: undefined; expiresAt?: undefined }
  | { status: 'authenticated'; user: User; accessToken: string; expiresAt: string }

// The access token lives in memory only. Unlike localStorage, that leaves nothing for an
// injected script to read later; the HttpOnly refresh cookie restores it after a reload.
let session: Session = { status: 'loading' }
const listeners = new Set<() => void>()

function set(next: Session) {
  session = next
  listeners.forEach((notify) => notify())
}

export const getSession = () => session
export const setAnonymous = () => set({ status: 'anonymous' })
export const setAuthenticated = ({ user, accessToken, accessTokenExpiresAt }: AuthResponse) =>
  set({ status: 'authenticated', user, accessToken, expiresAt: accessTokenExpiresAt })
export const setUser = (user: User) => {
  if (session.status === 'authenticated') set({ ...session, user })
}

export function useSession() {
  return useSyncExternalStore((notify) => {
    listeners.add(notify)
    return () => listeners.delete(notify)
  }, getSession)
}
