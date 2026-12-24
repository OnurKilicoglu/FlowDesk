export type Bar = { key: string; label: string; value: number; alert?: number }
type Props = { label: string; bars: Bar[]; describe?: (bar: Bar) => string }

/**
 * Horizontal bars with their number written out, so no table or tooltip is needed. An alert part
 * is a share of the value and drawn first, separated by a gap.
 */
export function BarList({ label, bars, describe }: Props) {
  const max = Math.max(1, ...bars.map((b) => b.value))
  return (
    <ul aria-label={label} className="space-y-3">
      {bars.map((b) => {
        const alert = b.alert ?? 0
        return (
          <li key={b.key} title={describe?.(b)} className="grid grid-cols-[minmax(6rem,9rem)_1fr_2.5rem] items-center gap-3 text-sm">
            <span className="truncate">{b.label}</span>
            <span aria-hidden className="flex h-3 gap-0.5">
              {alert > 0 && (
                <span
                  style={{ width: `${(100 * alert) / max}%` }}
                  className={`bg-chart-alert ${alert === b.value ? 'rounded-r' : ''}`}
                />
              )}
              {b.value > alert && (
                <span style={{ width: `${(100 * (b.value - alert)) / max}%` }} className="rounded-r bg-chart" />
              )}
            </span>
            <span className="text-right font-medium tabular-nums">
              {b.value}
              {describe && <span className="sr-only"> ({describe(b)})</span>}
            </span>
          </li>
        )
      })}
    </ul>
  )
}
