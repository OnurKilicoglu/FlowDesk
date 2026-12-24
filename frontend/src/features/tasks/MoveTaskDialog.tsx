import { useState } from 'react'
import { Button } from '@/components/ui/Button'
import { Dialog } from '@/components/ui/Dialog'
import { SelectField } from '@/components/ui/SelectField'
import { t } from '@/lib/i18n'
import { statusOrder, taskStatuses, type Task, type TaskStatus } from './api'

type Props = { task: Task; tasks: Task[]; onMove: (status: TaskStatus, afterId: string | null) => void; onClose: () => void }

/** Everything dragging can do, for keyboards, screen readers and anyone who prefers a form. */
export function MoveTaskDialog({ task, tasks, onMove, onClose }: Props) {
  const [status, setStatus] = useState(task.status)
  const [afterId, setAfterId] = useState('')
  const column = tasks.filter((x) => x.status === status && x.id !== task.id)

  return (
    <Dialog title={t('Move {title}', { title: task.title })} onClose={onClose}>
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          onMove(status, afterId || null)
          onClose()
        }}
      >
        <SelectField
          label={t('Status')}
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as TaskStatus)
            setAfterId('')
          }}
        >
          {statusOrder.map((s) => (
            <option key={s} value={s}>
              {t(taskStatuses[s].text)}
            </option>
          ))}
        </SelectField>
        <SelectField label={t('Position')} value={afterId} onChange={(e) => setAfterId(e.target.value)}>
          <option value="">{t('At the top')}</option>
          {column.map((x) => (
            <option key={x.id} value={x.id}>
              {t('Below {title}', { title: x.title })}
            </option>
          ))}
        </SelectField>
        <div className="flex justify-end gap-3 pt-2">
          <Button variant="quiet" onClick={onClose}>
            {t('Cancel')}
          </Button>
          <Button type="submit">{t('Move')}</Button>
        </div>
      </form>
    </Dialog>
  )
}
