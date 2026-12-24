import { Globe, Moon, Sun } from 'lucide-react'
import { iconButton, Menu } from '@/components/ui/Menu'
import { getLanguage, setLanguage, t, type Language } from '@/lib/i18n'
import { useTheme } from '@/lib/theme'

// Each language names itself, so it can be found without understanding the current one.
const languages: { code: Language; name: string }[] = [
  { code: 'tr', name: 'Türkçe' },
  { code: 'en', name: 'English' },
]

export function LanguageMenu() {
  const current = getLanguage()
  return (
    <Menu
      id="language"
      label={t('Language')}
      trigger={
        <>
          <Globe aria-hidden className="size-5" />
          <span aria-hidden className="hidden text-xs font-semibold uppercase sm:inline">
            {current}
          </span>
        </>
      }
      items={languages.map(({ code, name }) => ({
        key: code,
        label: name,
        lang: code,
        checked: code === current,
        icon: (
          <span aria-hidden className="w-6 text-xs font-semibold text-ink-muted uppercase">
            {code}
          </span>
        ),
        onSelect: () => {
          setLanguage(code)
          // The page is rendered anew in the other language; the focus belongs back on its button.
          requestAnimationFrame(() => document.getElementById('language')?.focus())
        },
      }))}
    />
  )
}

export function ThemeToggle() {
  const { isDark, toggle } = useTheme()
  const label = isDark ? t('Switch to light mode') : t('Switch to dark mode')
  return (
    <button type="button" aria-label={label} title={label} onClick={toggle} className={iconButton}>
      {isDark ? <Sun aria-hidden className="size-5" /> : <Moon aria-hidden className="size-5" />}
    </button>
  )
}
