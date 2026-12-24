import { useSyncExternalStore } from 'react'
import { tr } from './tr'

export type Language = 'en' | 'tr'

/** The English text itself is the key, so a text without a translation fails the type check. */
export type TextKey = keyof typeof tr

const STORAGE_KEY = 'flowdesk.language'

function initial(): Language {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    if (stored === 'en' || stored === 'tr') return stored
  } catch {
    // Storage unavailable: follow the browser.
  }
  return navigator.language.toLowerCase().startsWith('tr') ? 'tr' : 'en'
}

let language = initial()
document.documentElement.lang = language
const listeners = new Set<() => void>()

export const getLanguage = () => language

export function setLanguage(next: Language) {
  language = next
  document.documentElement.lang = next
  try {
    localStorage.setItem(STORAGE_KEY, next)
  } catch {
    // Storage unavailable: the choice lasts until reload.
  }
  listeners.forEach((notify) => notify())
}

export const useLanguage = () =>
  useSyncExternalStore((notify) => {
    listeners.add(notify)
    return () => listeners.delete(notify)
  }, getLanguage)

/** Translates a text of the app, filling in {placeholders}. */
export function t(text: TextKey, params: Record<string, string | number> = {}) {
  return translate(text).replace(/\{(\w+)\}/g, (match, name: string) => String(params[name] ?? match))
}

/** For texts only known at run time, such as server messages; unknown ones stay as they are. */
export const translate = (text: string) => (language === 'tr' && Object.hasOwn(tr, text) ? tr[text as TextKey] : text)
