/** Stands in for @microsoft/signalr. Tests decide when it connects, what arrives and when it breaks. */
type Handler = (event: unknown) => void

export class FakeConnection {
  handler: Handler = () => {}
  onClosed = () => {}
  invoked: unknown[][] = []

  on(_: string, handler: Handler) {
    this.handler = handler
  }
  onclose(callback: () => void) {
    this.onClosed = callback
  }
  async start() {
    if (!hub.online) throw new Error('offline')
    hub.connections.push(this)
  }
  async stop() {
    this.onClosed()
  }
  async invoke(...call: unknown[]) {
    this.invoked.push(call)
    return hub.isMember
  }
}

export const hub = {
  online: false,
  isMember: true,
  connections: [] as FakeConnection[],
  reset() {
    this.online = false
    this.isMember = true
    this.connections = []
  },
  emit(event: Record<string, unknown>) {
    this.connections.at(-1)!.handler({ workspaceId: 'w1', projectId: null, taskId: null, origin: null, ...event })
  },
}

export class HubConnectionBuilder {
  withUrl() {
    return this
  }
  configureLogging() {
    return this
  }
  build() {
    return new FakeConnection()
  }
}
export const LogLevel = { None: 6 }
