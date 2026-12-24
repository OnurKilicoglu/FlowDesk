import { z } from '@/lib/zod'

// Mirrors the server rules for quick feedback; the server remains the authority.
export const newPassword = z.string().min(10, 'Use at least 10 characters.').max(128, 'Use at most 128 characters.')
export const fullName = z.string().trim().min(1, 'Enter your name.').max(120, 'Use at most 120 characters.')

export const loginSchema = z.object({
  email: z.email('Enter a valid email address.'),
  password: z.string().min(1, 'Enter your password.'),
})

export const registerSchema = z.object({
  fullName,
  email: z.email('Enter a valid email address.'),
  password: newPassword,
})
