import { useSearchParams } from 'react-router'

/** Keeps search, filters and page in the URL, so Back and shared links restore the same list. */
export function useListParams() {
  const [params, setParams] = useSearchParams()

  const set = (changes: Record<string, string>) =>
    setParams(
      (previous) => {
        const next = new URLSearchParams(previous)
        // Any other change starts again at the first page.
        if (!('page' in changes)) next.delete('page')
        for (const [name, value] of Object.entries(changes)) {
          if (value) next.set(name, value)
          else next.delete(name)
        }
        return next
      },
      { replace: true },
    )

  return { get: (name: string) => params.get(name) ?? '', page: Math.max(1, Number(params.get('page')) || 1), set }
}

export function queryString(values: Record<string, string | number | boolean | undefined>) {
  const params = new URLSearchParams()
  for (const [name, value] of Object.entries(values)) {
    if (value !== '' && value !== undefined && value !== false) params.set(name, String(value))
  }
  return params.size > 0 ? `?${params}` : ''
}
