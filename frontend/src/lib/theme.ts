import { useState } from 'react'

export function useTheme() {
  const [isDark, setIsDark] = useState(() => document.documentElement.classList.contains('dark'))

  const toggle = () => {
    const next = !isDark
    document.documentElement.classList.toggle('dark', next)
    try {
      localStorage.setItem('flowdesk.theme', next ? 'dark' : 'light')
    } catch {
      // Storage unavailable: the choice lasts until reload.
    }
    setIsDark(next)
  }

  return { isDark, toggle }
}
