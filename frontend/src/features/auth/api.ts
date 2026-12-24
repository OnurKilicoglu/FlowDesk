import { publicRequest } from '@/lib/api'
import { setAnonymous, setAuthenticated, type AuthResponse } from './session'

export async function login(body: { email: string; password: string }) {
  setAuthenticated(await publicRequest<AuthResponse>('/auth/login', { method: 'POST', body }))
}

export async function register(body: { fullName: string; email: string; password: string }) {
  setAuthenticated(await publicRequest<AuthResponse>('/auth/register', { method: 'POST', body }))
}

export async function logout() {
  await publicRequest('/auth/logout', { method: 'POST' })
  setAnonymous()
}
