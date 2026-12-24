import type { LucideIcon } from 'lucide-react'
import { t, type TextKey } from '@/lib/i18n'

type Option<T> = { value: T; label: TextKey; icon: LucideIcon }
type Props<T> = { value: T; options: Option<T>[]; onChange: (value: T) => void }

export function ViewToggle<T extends string>({ value, options, onChange }: Props<T>) {
  return (
    <div role="group" aria-label={t('View')} className="flex rounded-lg border border-line bg-surface p-1">
      {options.map(({ value: option, label, icon: Icon }) => (
        <button
          key={option}
          type="button"
          aria-pressed={option === value}
          onClick={() => onChange(option)}
          className="flex h-9 cursor-pointer items-center gap-2 rounded-md px-3 text-sm font-medium text-ink-muted hover:text-ink aria-pressed:bg-canvas aria-pressed:text-ink"
        >
          <Icon aria-hidden className="size-4" />
          {t(label)}
        </button>
      ))}
    </div>
  )
}
