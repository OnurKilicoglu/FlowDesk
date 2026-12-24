import { Check } from 'lucide-react'
import { useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react'
import { useDismiss } from '@/lib/dismiss'

/** Takes its color from the surrounding bar, so it works on light and navy backgrounds. */
export const iconButton =
  'inline-flex h-10 min-w-10 shrink-0 cursor-pointer items-center justify-center gap-1.5 rounded-lg px-2 hover:bg-current/10 focus-visible:outline-current'

type Item = {
  key: string
  label: string
  icon?: ReactNode
  /** Turns the item into one choice of several. */
  checked?: boolean
  lang?: string
  disabled?: boolean
  onSelect: () => void
}
type Props = { id?: string; label: string; trigger: ReactNode; header?: ReactNode; items: Item[] }

/** A menu button with the usual keys: arrows, Home, End, Escape and Tab. */
export function Menu({ id, label, trigger, header, items }: Props) {
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)
  const list = useRef<HTMLDivElement>(null)
  useDismiss(open, () => setOpen(false), root, button)

  const entries = () => [...(list.current?.querySelectorAll<HTMLButtonElement>('button:enabled') ?? [])]

  useEffect(() => {
    if (open) (list.current?.querySelector<HTMLButtonElement>('[aria-checked=true]') ?? entries()[0])?.focus()
  }, [open])

  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'Tab') return setOpen(false)
    const all = entries()
    const index = all.indexOf(document.activeElement as HTMLButtonElement)
    const next = { ArrowDown: index + 1, ArrowUp: index - 1, Home: 0, End: all.length - 1 }[event.key]
    if (next === undefined) return
    event.preventDefault()
    all[(next + all.length) % all.length]?.focus()
  }

  return (
    <div ref={root} className="relative">
      <button
        ref={button}
        id={id}
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={label}
        title={label}
        onClick={() => setOpen(!open)}
        className={iconButton}
      >
        {trigger}
      </button>
      {open && (
        <div className="absolute top-full right-0 z-30 mt-1.5 w-max max-w-[calc(100vw-2rem)] min-w-44 rounded-lg border border-line bg-surface p-1 text-sm text-ink shadow-lg">
          {header}
          <div ref={list} role="menu" aria-label={label} onKeyDown={onKeyDown}>
            {items.map((item) => (
              <button
                key={item.key}
                type="button"
                role={item.checked === undefined ? 'menuitem' : 'menuitemradio'}
                aria-checked={item.checked}
                lang={item.lang}
                disabled={item.disabled}
                tabIndex={-1}
                onClick={() => {
                  setOpen(false)
                  item.onSelect()
                }}
                className="flex min-h-10 w-full cursor-pointer items-center gap-2.5 rounded-md px-3 text-left hover:bg-canvas"
              >
                {item.icon}
                <span className="flex-1">{item.label}</span>
                {item.checked && <Check aria-hidden className="size-4 text-accent" />}
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
