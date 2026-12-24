import { ChevronDown } from 'lucide-react'
import { useId, type ComponentProps } from 'react'

type Props = ComponentProps<'select'> & { label: string; hideLabel?: boolean }

export function SelectField({ label, hideLabel, ...props }: Props) {
  const id = useId()
  return (
    <div>
      <label htmlFor={id} className={hideLabel ? 'sr-only' : 'mb-1.5 block text-sm font-medium'}>
        {label}
      </label>
      <div className="relative">
        <select
          id={id}
          className="h-11 w-full cursor-pointer appearance-none rounded-lg border border-field bg-surface pr-9 pl-3"
          {...props}
        />
        <ChevronDown aria-hidden className="pointer-events-none absolute top-3.5 right-3 size-4 text-ink-muted" />
      </div>
    </div>
  )
}
