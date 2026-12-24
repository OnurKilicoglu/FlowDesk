import { Check, ChevronsUpDown, Plus } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import type { Workspace } from './api'
import { t } from '@/lib/i18n'

export function WorkspaceSwitcher({ current, workspaces }: { current?: Workspace; workspaces: Workspace[] }) {
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!open) return
    const onPointer = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false)
    }
    const onKey = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      setOpen(false)
      button.current?.focus()
    }
    document.addEventListener('pointerdown', onPointer)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('pointerdown', onPointer)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  const row = 'flex min-h-11 items-center gap-2 rounded-md px-3 text-sm hover:bg-canvas'
  return (
    <div ref={root} className="relative min-w-0">
      <button
        ref={button}
        type="button"
        aria-expanded={open}
        aria-label={t('Switch workspace, current: {name}', { name: current?.name ?? '-' })}
        onClick={() => setOpen(!open)}
        className="flex min-h-11 w-full cursor-pointer items-center gap-2 rounded-lg border border-white/15 px-3 text-left text-sm font-medium text-white hover:bg-white/8"
      >
        <span className="flex-1 truncate">{current?.name ?? t('Choose workspace')}</span>
        <ChevronsUpDown aria-hidden className="size-4 shrink-0 text-[#9fb0d0]" />
      </button>
      {open && (
        <div className="absolute inset-x-0 top-full z-20 mt-1 min-w-56 rounded-lg border border-line bg-surface p-1 text-ink shadow-lg">
          <ul className="max-h-72 overflow-y-auto">
            {workspaces.map((w) => (
              <li key={w.id}>
                <Link
                  to={`/w/${w.slug}`}
                  aria-current={w.id === current?.id || undefined}
                  onClick={() => setOpen(false)}
                  className={row}
                >
                  <span className="flex-1 truncate">{w.name}</span>
                  <span className="text-ink-muted">{t(w.role)}</span>
                  {w.id === current?.id && <Check aria-hidden className="size-4 text-accent" />}
                </Link>
              </li>
            ))}
          </ul>
          <Link to="/workspaces/new" onClick={() => setOpen(false)} className={`${row} mt-1 font-medium text-accent`}>
            <Plus aria-hidden className="size-4" />
            {t('New workspace')}
          </Link>
        </div>
      )}
    </div>
  )
}
