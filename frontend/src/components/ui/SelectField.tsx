import { ChevronDown } from 'lucide-react'
import { useId, type ComponentProps } from 'react'
import { translate } from '@/lib/i18n'

type Props = ComponentProps<'select'> & { label: string; hideLabel?: boolean; error?: string }

export function SelectField({ label, hideLabel, error, ...props }: Props) {
  const id = useId()
  return (
    <div>
      <label htmlFor={id} className={hideLabel ? 'sr-only' : 'mb-1.5 block text-sm font-medium'}>
        {label}
      </label>
      <div className="relative">
        <select
          id={id}
          aria-invalid={!!error}
          aria-describedby={error ? `${id}-note` : undefined}
          className="h-11 w-full cursor-pointer disabled:cursor-default disabled:border-line disabled:bg-canvas aria-invalid:border-danger appearance-none rounded-lg border border-field bg-surface pr-9 pl-3"
          {...props}
        />
        <ChevronDown aria-hidden className="pointer-events-none absolute top-3.5 right-3 size-4 text-ink-muted" />
      </div>
      {error && (
        <p id={`${id}-note`} className="mt-1.5 text-sm text-danger">
          {translate(error)}
        </p>
      )}
    </div>
  )
}
