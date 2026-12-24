import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { Label } from '@/components/ui/Badge'
import { request } from '@/lib/api'
import { queryString } from '@/lib/listParams'
import { queryClient } from '@/lib/queryClient'

export type Page<T> = { items: T[]; total: number; page: number; pageSize: number }
export type CustomerStatus = 'Active' | 'Lead' | 'Inactive'
export type CustomerListItem = {
  id: string
  companyName: string
  contactName: string | null
  email: string | null
  industry: string | null
  status: CustomerStatus
  projectCount: number
  createdAt: string
}
export type Customer = CustomerListItem & {
  phone: string | null
  address: string | null
  notes: string | null
  archivedAt: string | null
}
export type CustomerInput = Pick<
  Customer,
  'companyName' | 'contactName' | 'email' | 'phone' | 'industry' | 'address' | 'notes' | 'status'
>

export const customerStatuses: Record<CustomerStatus, Label> = {
  Active: { text: 'Active', tone: 'teal' },
  Lead: { text: 'Prospect', tone: 'blue' },
  Inactive: { text: 'Inactive', tone: 'gray' },
}

const base = (ws: string) => `/workspaces/${ws}/customers`

// Project lists show customer names, so both are refreshed together.
const refresh = (ws: string) =>
  Promise.all(
    ['customers', 'projects', 'dashboard', 'activity'].map((part) => queryClient.invalidateQueries({ queryKey: ['workspace', ws, part] })),
  )

type ListQuery = { search: string; status: string; archived: boolean; sort: string; descending: boolean; page: number }

export const useCustomers = (ws: string, query: ListQuery) =>
  useQuery({
    queryKey: ['workspace', ws, 'customers', 'list', query],
    queryFn: () => request<Page<CustomerListItem>>(base(ws) + queryString(query)),
    placeholderData: keepPreviousData,
  })

export const useCustomerOptions = (ws: string) =>
  useQuery({
    queryKey: ['workspace', ws, 'customers', 'options'],
    queryFn: () => request<{ id: string; companyName: string }[]>(`${base(ws)}/options`),
  })

export const useCustomer = (ws: string, id: string) =>
  useQuery({ queryKey: ['workspace', ws, 'customers', id], queryFn: () => request<Customer>(`${base(ws)}/${id}`) })

export async function saveCustomer(ws: string, id: string | undefined, body: CustomerInput) {
  const saved = await (id
    ? request<Customer>(`${base(ws)}/${id}`, { method: 'PUT', body })
    : request<Customer>(base(ws), { method: 'POST', body }))
  await refresh(ws)
  return saved
}

export async function setCustomerArchived(ws: string, id: string, archived: boolean) {
  await request(`${base(ws)}/${id}/${archived ? 'archive' : 'restore'}`, { method: 'POST' })
  await refresh(ws)
}

export async function deleteCustomer(ws: string, id: string) {
  await request(`${base(ws)}/${id}`, { method: 'DELETE' })
  queryClient.removeQueries({ queryKey: ['workspace', ws, 'customers', id] })
  void refresh(ws)
}
