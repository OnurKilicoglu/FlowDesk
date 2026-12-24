export type ToastMessage = { id: number; text: string; tone: 'success' | 'error' }

let nextId = 0
let messages: ToastMessage[] = []
const listeners = new Set<() => void>()

function set(next: ToastMessage[]) {
  messages = next
  listeners.forEach((notify) => notify())
}

export function toast(text: string, tone: ToastMessage['tone'] = 'success') {
  const id = nextId++
  set([...messages, { id, text, tone }])
  setTimeout(() => dismissToast(id), 6000)
}

export const dismissToast = (id: number) => set(messages.filter((m) => m.id !== id))
export const getToasts = () => messages
export const subscribeToToasts = (notify: () => void) => {
  listeners.add(notify)
  return () => listeners.delete(notify)
}
