import { LoaderCircle } from 'lucide-react'
import type { ComponentProps } from 'react'

const variants = {
  primary: 'bg-accent px-5 text-on-accent enabled:hover:bg-accent-hover',
  danger: 'border border-danger px-5 text-danger enabled:hover:bg-danger/10',
  quiet: 'px-3 text-ink-muted enabled:hover:bg-canvas enabled:hover:text-ink',
}

type Props = ComponentProps<'button'> & { busy?: boolean; variant?: keyof typeof variants }

export function Button({
  busy = false,
  variant = 'primary',
  disabled,
  type = 'button',
  className = '',
  children,
  ...props
}: Props) {
  return (
    <button
      type={type}
      disabled={disabled || busy}
      aria-busy={busy}
      className={`inline-flex h-11 items-center justify-center gap-2 rounded-lg font-medium transition-colors enabled:cursor-pointer disabled:opacity-55 ${variants[variant]} ${className}`}
      {...props}
    >
      {busy && <LoaderCircle aria-hidden className="size-4 motion-safe:animate-spin" />}
      {children}
    </button>
  )
}
