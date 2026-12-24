import { useId, type ComponentProps } from 'react'

type Props = ComponentProps<'input'> & { label: string; hint?: string; error?: string }

export function TextField({ label, hint, error, ...props }: Props) {
  const id = useId()
  const note = error ?? hint
  return (
    <div>
      <label htmlFor={id} className="mb-1.5 block text-sm font-medium">
        {label}
      </label>
      <input
        id={id}
        aria-invalid={!!error}
        aria-describedby={note ? `${id}-note` : undefined}
        className="h-11 w-full rounded-lg border border-field bg-surface px-3.5 read-only:border-line read-only:bg-canvas read-only:text-ink-muted aria-invalid:border-danger"
        {...props}
      />
      {note && (
        <p id={`${id}-note`} className={`mt-1.5 text-sm ${error ? 'text-danger' : 'text-ink-muted'}`}>
          {note}
        </p>
      )}
    </div>
  )
}

export function FormError({ message }: { message?: string }) {
  return message ? (
    <p role="alert" className="rounded-lg border border-danger px-3.5 py-2.5 text-sm text-danger">
      {message}
    </p>
  ) : null
}
