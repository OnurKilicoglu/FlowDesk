import { t, type TextKey } from '@/lib/i18n'

const tones = {
  gray: 'bg-slate-200/70 text-slate-700 dark:bg-slate-700/50 dark:text-slate-200',
  blue: 'bg-sky-100 text-sky-800 dark:bg-sky-900/60 dark:text-sky-200',
  teal: 'bg-teal-100 text-teal-800 dark:bg-teal-900/60 dark:text-teal-200',
  amber: 'bg-amber-100 text-amber-900 dark:bg-amber-900/50 dark:text-amber-200',
  red: 'bg-rose-100 text-rose-800 dark:bg-rose-900/60 dark:text-rose-200',
}
export type Tone = keyof typeof tones
export type Label = { text: TextKey; tone: Tone }

export function Badge({ text, tone }: Label) {
  return (
    <span className={`inline-flex shrink-0 rounded-md px-2 py-0.5 text-xs font-semibold whitespace-nowrap ${tones[tone]}`}>
      {t(text)}
    </span>
  )
}
