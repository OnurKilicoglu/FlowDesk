/** The smallest even, round number that is at least the maximum, so the half-way line is whole too. */
export function niceMax(value: number) {
  if (value <= 2) return 2
  const magnitude = 10 ** Math.floor(Math.log10(value))
  for (const factor of [1, 2, 4, 6, 8, 10]) {
    const candidate = factor * magnitude
    if (candidate >= value && candidate % 2 === 0) return candidate
  }
  return 20 * magnitude
}

/** Seven-day sums ending today, for periods with too many days to tell apart. */
export function byWeek<T extends { day: string; count: number }>(days: T[]) {
  const weeks: { from: string; to: string; count: number }[] = []
  for (let end = days.length; end > 0; end -= 7) {
    const week = days.slice(Math.max(0, end - 7), end)
    weeks.unshift({ from: week[0]!.day, to: week.at(-1)!.day, count: week.reduce((sum, d) => sum + d.count, 0) })
  }
  return weeks
}
