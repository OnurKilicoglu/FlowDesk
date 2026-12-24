import { useEffect, useState } from 'react'
import { t } from '@/lib/i18n'
import { TextField } from './TextField'

/** Reports the text once typing pauses, so lists are not requested on every key. */
export function SearchField({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const [text, setText] = useState(value)

  useEffect(() => {
    if (text === value) return
    const timer = setTimeout(() => onChange(text), 300)
    return () => clearTimeout(timer)
  }, [text])

  return <TextField label={t('Search')} type="search" maxLength={100} value={text} onChange={(e) => setText(e.target.value)} />
}
