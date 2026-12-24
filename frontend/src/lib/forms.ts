import type { FieldValues, Path, UseFormReturn } from 'react-hook-form'
import { ApiError } from './api'

/** Shows server-side errors next to their fields, or above the form when they have none. */
export function showServerError<T extends FieldValues>(form: UseFormReturn<T>, error: unknown) {
  const known = Object.keys(form.getValues())
  const fieldErrors = error instanceof ApiError ? Object.entries(error.fieldErrors) : []
  const matching = fieldErrors.filter(([field]) => known.includes(field))

  matching.forEach(([field, messages], index) =>
    form.setError(field as Path<T>, { message: messages[0] }, { shouldFocus: index === 0 }),
  )
  if (matching.length === 0) {
    form.setError('root', {
      message: error instanceof ApiError ? error.message : 'Something went wrong. Try again.',
    })
  }
}
