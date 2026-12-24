import { getLanguage } from './i18n'

const format = (date: Date, options: Intl.DateTimeFormatOptions) =>
  new Intl.DateTimeFormat(getLanguage(), options).format(date)

export const formatDate = (iso: string) => format(new Date(iso), { dateStyle: 'medium' })
export const formatDateTime = (iso: string) => format(new Date(iso), { dateStyle: 'medium', timeStyle: 'short' })

/** For plain dates ("2026-01-31"), which must not shift with the time zone. */
export function formatDay(day: string) {
  const [year, month, date] = day.split('-').map(Number) as [number, number, number]
  return format(new Date(year, month - 1, date), { dateStyle: 'medium' })
}

/** Without the year, for axes and lists close to today. */
export function formatShortDay(day: string) {
  const [year, month, date] = day.split('-').map(Number) as [number, number, number]
  return format(new Date(year, month - 1, date), { day: 'numeric', month: 'short' })
}

/** The user's own calendar date, comparable with other plain dates as text. */
export function localToday() {
  const now = new Date()
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}
