import { Badge } from '@/components/ui/Badge'
import { priorities } from '@/features/projects/api'
import { t } from '@/lib/i18n'
import { taskStatuses, type Task } from './api'
import { CommentCount, DueDate, Labels } from './TaskMeta'

type Props = { tasks: Task[]; label: string; showProject?: boolean; onOpen: (task: Task) => void }

export function TaskList({ tasks, label, showProject = false, onOpen }: Props) {
  return (
    <ul aria-label={label} className="divide-y divide-line rounded-xl border border-line bg-surface">
      {tasks.map((task) => (
        <li key={task.id} className="relative flex flex-wrap items-center gap-x-5 gap-y-2 px-5 py-3.5 hover:bg-canvas">
          <div className="min-w-0 flex-1 basis-64 space-y-1.5">
            <button
              type="button"
              onClick={() => onOpen(task)}
              className="block max-w-full cursor-pointer truncate text-left font-medium after:absolute after:inset-0"
            >
              {task.title}
            </button>
            {showProject && <p className="truncate text-sm text-ink-muted">{task.projectName}</p>}
            <Labels labels={task.labels} />
          </div>
          <CommentCount count={task.commentCount} />
          <DueDate task={task} />
          {!showProject && (
            <span className="w-36 truncate text-sm text-ink-muted">{task.assignee?.fullName ?? t('Unassigned')}</span>
          )}
          <div className="flex w-44 gap-2">
            <Badge {...priorities[task.priority]} />
            <Badge {...taskStatuses[task.status]} />
          </div>
        </li>
      ))}
    </ul>
  )
}
