import { Kanban, List, Plus } from 'lucide-react'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { Button } from '@/components/ui/Button'
import { SelectField } from '@/components/ui/SelectField'
import { EmptyState, LoadFailed, RowsSkeleton } from '@/components/ui/States'
import { ViewToggle } from '@/components/ui/ViewToggle'
import { priorities, type Project } from '@/features/projects/api'
import { useSession } from '@/features/auth/session'
import { useWorkspace } from '@/features/workspaces/WorkspaceRoutes'
import { t } from '@/lib/i18n'
import { useStoredChoice } from '@/lib/storedChoice'
import { moveTask, statusOrder, useTasks, type Task } from './api'
import { Board } from './Board'
import { MoveTaskDialog } from './MoveTaskDialog'
import { NewTaskDialog } from './NewTaskDialog'
import { TaskList } from './TaskList'
import { TaskPanel } from './TaskPanel'

const NOBODY = 'none'

export function ProjectTasks({ project }: { project: Project }) {
  const workspace = useWorkspace()
  const { user } = useSession()
  const [view, setView] = useStoredChoice('flowdesk.tasks', ['board', 'list'])
  const [archived, setArchived] = useState(false)
  const [assignee, setAssignee] = useState('')
  const [priority, setPriority] = useState('')
  const [adding, setAdding] = useState(false)
  const [moving, setMoving] = useState<Task | null>(null)
  const [params, setParams] = useSearchParams()
  const openId = params.get('task')
  const showArchived = view === 'list' && archived
  const { data, isPending, refetch } = useTasks(workspace.id, project.id, showArchived)

  const setOpen = (id: string | null) =>
    setParams((previous) => {
      const next = new URLSearchParams(previous)
      if (id) next.set('task', id)
      else next.delete('task')
      return next
    })

  const visible = data?.filter(
    (x) =>
      (!assignee || (assignee === NOBODY ? !x.assignee : x.assignee?.id === assignee)) &&
      (!priority || x.priority === priority),
  )
  // The board has columns; the list follows the same order, column by column.
  const listed = visible && statusOrder.flatMap((s) => visible.filter((x) => x.status === s))

  return (
    <section className="space-y-5">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <h2 className="self-center text-lg font-semibold">{t('Tasks')}</h2>
        <div className="flex flex-wrap items-end gap-3">
          {view === 'list' && (
            <label className="flex h-11 cursor-pointer items-center gap-2 text-sm">
              <input
                type="checkbox"
                checked={archived}
                onChange={(e) => setArchived(e.target.checked)}
                className="size-4 accent-accent"
              />
              {t('Show archived')}
            </label>
          )}
          <div className="w-44">
            <SelectField label={t('Assignee')} value={assignee} onChange={(e) => setAssignee(e.target.value)}>
              <option value="">{t('Everyone')}</option>
              <option value={NOBODY}>{t('Unassigned')}</option>
              {project.team.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.fullName}
                </option>
              ))}
            </SelectField>
          </div>
          <div className="w-40">
            <SelectField label={t('Priority')} value={priority} onChange={(e) => setPriority(e.target.value)}>
              <option value="">{t('All priorities')}</option>
              {Object.entries(priorities).map(([value, { text }]) => (
                <option key={value} value={value}>
                  {t(text)}
                </option>
              ))}
            </SelectField>
          </div>
          <ViewToggle
            value={view}
            onChange={setView}
            options={[
              { value: 'board', label: 'Board', icon: Kanban },
              { value: 'list', label: 'List', icon: List },
            ]}
          />
          {project.can.contribute && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden className="size-4" />
              {t('New task')}
            </Button>
          )}
        </div>
      </div>

      {isPending ? (
        <RowsSkeleton rows={4} />
      ) : !visible || !listed ? (
        <LoadFailed onRetry={refetch} />
      ) : view === 'board' ? (
        <Board
          tasks={visible}
          canMove={(task) => project.can.manage || (project.can.contribute && task.assignee?.id === user?.id)}
          onOpen={setOpen}
          onMoveDialog={setMoving}
          onMove={(id, status, afterId) => void moveTask(workspace.id, project.id, id, status, afterId)}
        />
      ) : listed.length === 0 ? (
        <EmptyState>{data?.length ? t('No tasks match.') : t('No tasks yet.')}</EmptyState>
      ) : (
        <TaskList label={t('Tasks')} tasks={listed} onOpen={(task) => setOpen(task.id)} />
      )}

      {adding && <NewTaskDialog project={project} onClose={() => setAdding(false)} />}
      {moving && (
        <MoveTaskDialog
          task={moving}
          tasks={data ?? []}
          onClose={() => setMoving(null)}
          onMove={(status, afterId) => void moveTask(workspace.id, project.id, moving.id, status, afterId)}
        />
      )}
      {openId && <TaskPanel key={openId} taskId={openId} onClose={() => setOpen(null)} />}
    </section>
  )
}
