import { useState, type KeyboardEvent } from 'react'
import { t } from '@/lib/i18n'
import { niceMax } from './scale'
import { DataTable } from './DataTable'

export type Column = { key: string; label: string; value: number }
type Props = { title: string; columns: Column[]; unit: string; columnHeading: string }

/** One series over time. Values appear on hover, with the arrow keys, and in the table below. */
export function ColumnChart({ title, columns, unit, columnHeading }: Props) {
  const [active, setActive] = useState<number | null>(null)
  const max = niceMax(Math.max(...columns.map((c) => c.value)))
  const peak = columns.reduce((best, c, i) => (c.value > (columns[best]?.value ?? 0) ? i : best), 0)
  // As many date labels as fit side by side, always including the last one.
  const step = Math.ceil(columns.length / 7)
  const current = active === null ? null : columns[active]

  const onKeyDown = (event: KeyboardEvent) => {
    const move = { ArrowLeft: -1, ArrowRight: 1 }[event.key]
    if (event.key === 'Escape') setActive(null)
    if (!move) return
    event.preventDefault()
    setActive((i) => Math.min(columns.length - 1, Math.max(0, i === null ? columns.length - 1 : i + move)))
  }

  return (
    <figure>
      <figcaption className="sr-only">{title}</figcaption>
      <div className="flex gap-3">
        <div aria-hidden className="flex h-48 flex-col justify-between text-right text-xs text-ink-muted tabular-nums">
          <span className="-translate-y-1/2">{max}</span>
          <span>{max / 2}</span>
          <span className="translate-y-1/2">0</span>
        </div>
        <div className="min-w-0 flex-1">
          <div
            role="img"
            tabIndex={0}
            aria-label={`${title}. ${t('Highest: {value} on {label}', { value: columns[peak]?.value ?? 0, label: columns[peak]?.label ?? '' })}`}
            onKeyDown={onKeyDown}
            onBlur={() => setActive(null)}
            onPointerLeave={() => setActive(null)}
            className="relative h-48 border-b border-line"
          >
            <div aria-hidden className="absolute inset-x-0 top-0 border-t border-line" />
            <div aria-hidden className="absolute inset-x-0 top-1/2 border-t border-line" />
            <div className="absolute inset-0 flex">
              {columns.map((c, i) => (
                <div key={c.key} onPointerEnter={() => setActive(i)} className="relative flex flex-1 items-end justify-center px-px">
                  {c.value > 0 && (
                    <div
                      style={{ height: `${(100 * c.value) / max}%` }}
                      className={`w-full max-w-6 rounded-t bg-chart ${active !== null && active !== i ? 'opacity-45' : ''}`}
                    />
                  )}
                  {active === null && i === peak && c.value > 0 && (
                    <span
                      style={{ bottom: `${(100 * c.value) / max}%` }}
                      className="absolute mb-0.5 text-xs font-semibold tabular-nums"
                    >
                      {c.value}
                    </span>
                  )}
                </div>
              ))}
            </div>
            {current && active !== null && (
              <div
                role="status"
                style={{ left: `${(100 * (active + 0.5)) / columns.length}%` }}
                className={`pointer-events-none absolute -top-2 z-10 rounded-lg border border-line bg-surface px-3 py-1.5 text-sm whitespace-nowrap shadow-md ${
                  active < columns.length / 4 ? '' : active > (columns.length * 3) / 4 ? '-translate-x-full' : '-translate-x-1/2'
                }`}
              >
                <span className="font-semibold tabular-nums">{current.value}</span>{' '}
                <span className="text-ink-muted">{current.label}</span>
              </div>
            )}
          </div>
          <div aria-hidden className="mt-1.5 flex text-xs text-ink-muted">
            {columns.map((c, i) => (
              <span key={c.key} className="relative h-4 flex-1">
                {(columns.length - 1 - i) % step === 0 && (
                  <span
                    className={`absolute whitespace-nowrap ${i === columns.length - 1 ? 'right-0' : 'left-1/2 -translate-x-1/2'} ${
                      ((columns.length - 1 - i) / step) % 2 === 1 ? 'max-sm:hidden' : ''
                    }`}
                  >
                    {c.label}
                  </span>
                )}
              </span>
            ))}
          </div>
        </div>
      </div>
      <DataTable headings={[columnHeading, unit]} rows={columns.map((c) => [c.label, c.value])} />
    </figure>
  )
}
