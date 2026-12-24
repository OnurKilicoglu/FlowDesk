import { useState } from 'react'

/** A view preference kept on this device. The first option is the default. */
export function useStoredChoice<const T extends string>(key: string, options: readonly T[]) {
  const [value, setValue] = useState<T>(() => {
    try {
      return options.find((o) => o === localStorage.getItem(key)) ?? options[0]!
    } catch {
      return options[0]!
    }
  })
  const choose = (next: T) => {
    setValue(next)
    try {
      localStorage.setItem(key, next)
    } catch {
      // Storage unavailable: the choice lasts until reload.
    }
  }
  return [value, choose] as const
}
