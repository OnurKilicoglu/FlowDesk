import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { customerStatuses, type CustomerStatus, type Page } from '@/features/customers/api'
import { priorities, projectStatuses, type Person, type Priority, type ProjectStatus } from '@/features/projects/api'
import { taskStatuses, type TaskStatus } from '@/features/tasks/api'
import { request } from '@/lib/api'
import { formatDay } from '@/lib/format'
import { t, translate, type TextKey } from '@/lib/i18n'
import { queryString } from '@/lib/listParams'

export type EntityType = 'Workspace' | 'Member' | 'Invitation' | 'Customer' | 'Project' | 'Task'
export type FieldChange = { field: string; from: string | null; to: string | null }
export type Activity = {
  id: string
  action: string
  entityType: EntityType
  entityId: string
  name: string | null
  projectId: string | null
  actor: Person
  changes: FieldChange[]
  occurredAt: string
}

export type ActivityFilter = {
  search?: string
  entityType?: string
  entityId?: string
  actorId?: string
  from?: string
  to?: string
  page?: number
  pageSize?: number
}

export const useActivity = (ws: string, filter: ActivityFilter) =>
  useQuery({
    queryKey: ['workspace', ws, 'activity', filter],
    queryFn: () => request<Page<Activity>>(`/workspaces/${ws}/activity${queryString(filter)}`),
    placeholderData: keepPreviousData,
  })

const sentences: Record<string, TextKey> = {
  'workspace.created': 'created the workspace {name}',
  'workspace.updated': 'renamed the workspace to {name}',
  'member.joined': 'joined the workspace',
  'member.left': 'left the workspace',
  'member.removed': 'removed {name} from the workspace',
  'member.role_changed': 'changed the role of {name}',
  'member.ownership_transferred': 'transferred ownership to {name}',
  'invitation.created': 'created an invitation',
  'invitation.revoked': 'revoked an invitation',
  'customer.created': 'added the customer {name}',
  'customer.updated': 'edited the customer {name}',
  'customer.archived': 'archived the customer {name}',
  'customer.restored': 'restored the customer {name}',
  'customer.deleted': 'deleted the customer {name}',
  'project.created': 'created the project {name}',
  'project.updated': 'edited the project {name}',
  'project.status_changed': 'changed the status of the project {name}',
  'project.deleted': 'deleted the project {name}',
  'task.created': 'created the task {name}',
  'task.updated': 'edited the task {name}',
  'task.assigned': 'reassigned the task {name}',
  'task.status_changed': 'moved the task {name}',
  'task.commented': 'commented on the task {name}',
  'task.archived': 'archived the task {name}',
  'task.restored': 'restored the task {name}',
}

export function describe({ action, name }: Activity) {
  const sentence = sentences[action]
  return sentence ? t(sentence, { name: name ?? '' }) : action
}

const fields: Record<string, TextKey> = {
  Name: 'Name', Title: 'Title', Status: 'Status', Priority: 'Priority', Role: 'Role', Lead: 'Project lead', Team: 'Team',
  Assignee: 'Assignee', StartDate: 'Start date', DueDate: 'Due date', Labels: 'Labels', Description: 'Description',
  Customer: 'Customer', Industry: 'Industry', Contact: 'Contact', Email: 'Email', Phone: 'Phone', Address: 'Address', Notes: 'Notes',
}

function valueText(entity: EntityType, field: string, value: string) {
  if (field === 'Status') {
    const label =
      entity === 'Task'
        ? taskStatuses[value as TaskStatus]
        : entity === 'Project'
          ? projectStatuses[value as ProjectStatus]
          : customerStatuses[value as CustomerStatus]
    return label ? t(label.text) : value
  }
  if (field === 'Priority') return priorities[value as Priority] ? t(priorities[value as Priority].text) : value
  if (field === 'Role') return translate(value)
  if (field === 'StartDate' || field === 'DueDate') return formatDay(value)
  return value
}

/** "Status: To Do → Done", or only the field's name where the server keeps the content private. */
export function describeChange(entity: EntityType, { field, from, to }: FieldChange) {
  const label = fields[field] ? t(fields[field]) : field
  if (from === null && to === null) return label
  const show = (value: string | null) => (value ? valueText(entity, field, value) : t('None'))
  return from === null && field === 'Role' ? `${label}: ${show(to)}` : `${label}: ${show(from)} → ${show(to)}`
}
