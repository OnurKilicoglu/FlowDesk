import { Languages } from 'lucide-react'
import { getLanguage, setLanguage } from '@/lib/i18n'

/** Labelled in the language it switches to, so it can be found without knowing the current one. */
export function LanguageButton({ className }: { className: string }) {
  const next = getLanguage() === 'tr' ? 'en' : 'tr'
  return (
    <button type="button" lang={next} onClick={() => setLanguage(next)} className={className}>
      <Languages aria-hidden className="size-5" />
      {next === 'tr' ? 'Türkçe' : 'English'}
    </button>
  )
}
