import { LoaderCircle } from 'lucide-react'
import type { ComponentProps } from 'react'

export function Button({
  busy = false,
  disabled,
  type = 'button',
  className = '',
  children,
  ...props
}: ComponentProps<'button'> & { busy?: boolean }) {
  return (
    <button
      type={type}
      disabled={disabled || busy}
      aria-busy={busy}
      className={`inline-flex h-11 items-center justify-center gap-2 rounded-lg bg-accent px-5 font-medium text-on-accent transition-colors enabled:cursor-pointer enabled:hover:bg-accent-hover disabled:opacity-55 ${className}`}
      {...props}
    >
      {busy && <LoaderCircle aria-hidden className="size-4 motion-safe:animate-spin" />}
      {children}
    </button>
  )
}
