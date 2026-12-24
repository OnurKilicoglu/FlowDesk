import {
  closestCorners, DndContext, DragOverlay, MouseSensor, TouchSensor, useDroppable, useSensor, useSensors,
  type DragEndEvent, type DragOverEvent,
} from '@dnd-kit/core'
import { arrayMove, SortableContext, useSortable, verticalListSortingStrategy } from '@dnd-kit/sortable'
import { CSS } from '@dnd-kit/utilities'
import { ArrowRightLeft } from 'lucide-react'
import { useState, type HTMLAttributes } from 'react'
import { Badge } from '@/components/ui/Badge'
import { priorities } from '@/features/projects/api'
import { t } from '@/lib/i18n'
import { statusOrder, taskStatuses, type Task, type TaskStatus } from './api'
import { CommentCount, DueDate, Labels } from './TaskMeta'

type Columns = Record<TaskStatus, string[]>
type Props = {
  tasks: Task[]
  /** Mirrors the server's rule, so that only cards it would accept can be picked up. */
  canMove: (task: Task) => boolean
  onOpen: (id: string) => void
  onMove: (id: string, status: TaskStatus, afterId: string | null) => void
  onMoveDialog: (task: Task) => void
}

const toColumns = (tasks: Task[]) =>
  Object.fromEntries(statusOrder.map((s) => [s, tasks.filter((x) => x.status === s).map((x) => x.id)])) as Columns

// Dragging is for pointers; the move dialog is what assistive technology gets instead.
const silent = () => undefined
const accessibility = {
  announcements: { onDragStart: silent, onDragOver: silent, onDragEnd: silent, onDragCancel: silent },
}

export function Board({ tasks, canMove, onOpen, onMove, onMoveDialog }: Props) {
  // While a card is in the air, this holds the arrangement on screen.
  const [drag, setDrag] = useState<{ id: string; columns: Columns } | null>(null)
  const columns = drag?.columns ?? toColumns(tasks)
  const byId = new Map(tasks.map((x) => [x.id, x]))
  const dragged = drag && byId.get(drag.id)

  const sensors = useSensors(
    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
    // A short press first, so swiping still scrolls the page.
    useSensor(TouchSensor, { activationConstraint: { delay: 200, tolerance: 8 } }),
  )

  const columnOf = (state: Columns, id: string) =>
    statusOrder.find((s) => s === id) ?? statusOrder.find((s) => state[s].includes(id))

  const onDragOver = ({ active, over }: DragOverEvent) => {
    if (!over) return
    setDrag((current) => {
      if (!current) return current
      const id = String(active.id)
      const from = columnOf(current.columns, id)
      const to = columnOf(current.columns, String(over.id))
      if (!from || !to || from === to) return current
      const target = current.columns[to]
      const overIndex = target.indexOf(String(over.id))
      const activeTop = active.rect.current.translated?.top ?? 0
      const below = overIndex >= 0 && activeTop > over.rect.top + over.rect.height / 2 ? 1 : 0
      const index = overIndex >= 0 ? overIndex + below : target.length
      return {
        id,
        columns: {
          ...current.columns,
          [from]: current.columns[from].filter((x) => x !== id),
          [to]: [...target.slice(0, index), id, ...target.slice(index)],
        },
      }
    })
  }

  const onDragEnd = ({ active, over }: DragEndEvent) => {
    const id = String(active.id)
    const task = byId.get(id)
    setDrag(null)
    if (!drag || !over || !task) return

    const status = columnOf(drag.columns, id)!
    let order = drag.columns[status]
    const overIndex = order.indexOf(String(over.id))
    if (overIndex >= 0) order = arrayMove(order, order.indexOf(id), overIndex)
    const original = toColumns(tasks)[status]
    if (task.status === status && order.every((x, i) => x === original[i])) return
    onMove(id, status, order[order.indexOf(id) - 1] ?? null)
  }

  return (
    <DndContext
      sensors={sensors}
      collisionDetection={closestCorners}
      accessibility={accessibility}
      onDragStart={({ active }) => setDrag({ id: String(active.id), columns: toColumns(tasks) })}
      onDragOver={onDragOver}
      onDragEnd={onDragEnd}
      onDragCancel={() => setDrag(null)}
    >
      <div className="-mx-4 flex gap-4 overflow-x-auto px-4 pb-4 md:-mx-10 md:px-10">
        {statusOrder.map((status) => (
          <Column key={status} status={status} ids={columns[status]}>
            {columns[status].map((id) => {
              const task = byId.get(id)
              return (
                task && (
                  <SortableCard
                    key={id}
                    task={{ ...task, status }}
                    canMove={canMove(task)}
                    onOpen={() => onOpen(id)}
                    onMoveDialog={() => onMoveDialog(task)}
                  />
                )
              )
            })}
          </Column>
        ))}
      </div>
      <DragOverlay>{dragged && <Card task={dragged} className="rotate-2 cursor-grabbing shadow-xl" />}</DragOverlay>
    </DndContext>
  )
}

function Column({ status, ids, children }: { status: TaskStatus; ids: string[]; children: React.ReactNode }) {
  const { setNodeRef, isOver } = useDroppable({ id: status })
  const label = t(taskStatuses[status].text)
  return (
    <section
      aria-label={label}
      className={`flex w-72 min-w-64 flex-1 flex-col rounded-xl border bg-line/35 ${isOver ? 'border-accent' : 'border-transparent'}`}
    >
      <h3 className="flex items-center justify-between px-4 pt-3.5 pb-2 text-sm font-semibold">
        {label}
        <span className="text-ink-muted tabular-nums">{ids.length}</span>
      </h3>
      <SortableContext items={ids} strategy={verticalListSortingStrategy}>
        <ul ref={setNodeRef} aria-label={label} className="flex min-h-32 flex-1 flex-col gap-2.5 p-2.5">
          {children}
        </ul>
      </SortableContext>
    </section>
  )
}

type CardProps = { task: Task; canMove: boolean; onOpen: () => void; onMoveDialog: () => void }

function SortableCard({ task, canMove, onOpen, onMoveDialog }: CardProps) {
  const { listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: task.id, disabled: !canMove })
  return (
    <li ref={setNodeRef} style={{ transform: CSS.Translate.toString(transform), transition }} className={isDragging ? 'opacity-35' : ''}>
      <Card
        task={task}
        onOpen={onOpen}
        onMoveDialog={canMove ? onMoveDialog : undefined}
        className={canMove ? 'cursor-grab' : ''}
        {...listeners}
      />
    </li>
  )
}

type CardViewProps = HTMLAttributes<HTMLDivElement> & { task: Task; onOpen?: () => void; onMoveDialog?: () => void }

function Card({ task, onOpen, onMoveDialog, className = '', ...props }: CardViewProps) {
  return (
    <div
      className={`relative space-y-3 rounded-lg border border-line bg-surface p-3.5 hover:border-field ${className}`}
      {...props}
    >
      <div className="flex items-start justify-between gap-2">
        <button
          type="button"
          onClick={onOpen}
          className="min-w-0 cursor-[inherit] text-left font-medium break-words after:absolute after:inset-0"
        >
          {task.title}
        </button>
        {onMoveDialog && (
          <button
            type="button"
            aria-label={t('Move {title}', { title: task.title })}
            title={t('Move task')}
            onClick={onMoveDialog}
            className="relative z-[1] -mt-1 -mr-1 shrink-0 cursor-pointer rounded-md p-1.5 text-ink-muted hover:bg-canvas hover:text-ink"
          >
            <ArrowRightLeft aria-hidden className="size-4" />
          </button>
        )}
      </div>
      <Labels labels={task.labels} />
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1.5">
        <Badge {...priorities[task.priority]} />
        <DueDate task={task} />
        <CommentCount count={task.commentCount} />
      </div>
      {task.assignee && <p className="truncate text-xs text-ink-muted">{task.assignee.fullName}</p>}
    </div>
  )
}
