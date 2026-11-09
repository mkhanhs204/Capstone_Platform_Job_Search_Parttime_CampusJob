import { afterEach, beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"

// Exercise the real service without credentials, a live API or database writes.
const sourceUrl = new URL("../src/services/realtimeNotifications.ts", import.meta.url).href
registerHooks({
  load(url, context, next) {
    if (url !== sourceUrl) return next(url, context)
    const source = readFileSync(new URL(url), "utf8")
      .replace('import * as signalR from "@microsoft/signalr"', "const signalR = globalThis.signalRMock")
      .replace('import { actions } from "../store"', "const actions = globalThis.notificationActions")
    return { format: "module", shortCircuit: true, source: ts.transpileModule(source,
      { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext } }).outputText }
  },
})

let connections = []
let fetches = 0
let intervals = new Map()
let storage = new Map()
let nextTimer = 0
let activeUser = "a"
const flush = async () => { await Promise.resolve(); await Promise.resolve() }
class Connection {
  handlers = new Map()
  stopCount = 0
  state = "Disconnected"
  async start() { this.state = "Connected" }
  async stop() { this.stopCount++; this.state = "Disconnected" }
  on(name, callback) { this.handlers.set(name, callback) }
  onreconnected(callback) { this.reconnected = callback }
  emit(data) { this.handlers.get("ReceiveNotification")?.(data) }
  invoke() { throw new Error("Identity must never be supplied by the client") }
}
globalThis.signalRMock = {
  HttpTransportType: { WebSockets: 1, LongPolling: 4 }, LogLevel: { Warning: 3 },
  HubConnectionBuilder: class {
    withUrl(url, options) { this.options = options; return this }
    withAutomaticReconnect() { return this }
    configureLogging() { return this }
    build() { const c = new Connection(); c.options = this.options; connections.push(c); return c }
  },
}
globalThis.notificationActions = { fetchNotifications: async () => { fetches++ }, isCurrentUser: id => id === activeUser }
globalThis.localStorage = { getItem: key => storage.get(key) ?? null }
globalThis.CustomEvent = class extends Event { constructor(type, options) { super(type); this.detail = options.detail } }
const service = await import(sourceUrl)

beforeEach(() => {
  connections = []; fetches = 0; intervals = new Map(); storage = new Map([["cjs_access_token", "token-a"]])
  activeUser = "a"
  globalThis.document = Object.assign(new EventTarget(), { visibilityState: "visible" })
  globalThis.window = Object.assign(new EventTarget(), {
    setInterval: callback => { const id = ++nextTimer; intervals.set(id, callback); return id },
  })
  globalThis.clearInterval = id => intervals.delete(id)
})
afterEach(() => service.stopRealtimeNotifications())

test("server owns group assignment on connect and reconnect", async () => {
  service.initRealtimeNotifications("a")
  await flush()
  assert.equal(connections.length, 1)
  assert.equal(fetches, 1)
  assert.equal(connections[0].options.accessTokenFactory(), "token-a")
  connections[0].reconnected()
  assert.equal(fetches, 2)
  service.initRealtimeNotifications("a")
  assert.equal(connections.length, 1)
})

test("stable event identity, notification ID and target payload reach subscribers", async () => {
  const events = []
  const unsubscribe = service.onRealtimeNotification(e => events.push(e))
  try {
    service.initRealtimeNotifications("a"); await flush()
    const data = { eventId: "notification:42", id: 42, notificationType: "APPLICATION_OFFERED", title: "Offer", message: "New offer",
      timestamp: "2026-11-10T08:00:00Z", payload: { applicationId: 10 } }
    connections[0].emit(data)
    assert.deepEqual(events, [data])
    assert.equal(fetches, 2)
  } finally { unsubscribe() }
})

test("legacy property casing remains compatible", async () => {
  let event
  const unsubscribe = service.onRealtimeNotification(e => { event = e })
  try {
    service.initRealtimeNotifications("a"); await flush()
    connections[0].emit({ EventId: "notification:5", Id: 5, NotificationType: "SYSTEM", Title: "Title", Message: "Content", Timestamp: "now", Payload: { targetRole: "ALL" } })
    assert.equal(event.eventId, "notification:5")
    assert.equal(event.notificationType, "SYSTEM")
    assert.equal(event.id, 5)
    assert.equal(event.message, "Content")
  } finally { unsubscribe() }
})

test("account switch stops old connection and ignores its late events and reconnect", async () => {
  const events = []
  const unsubscribe = service.onRealtimeNotification(e => events.push(e))
  try {
    service.initRealtimeNotifications("a"); await flush()
    const old = connections[0]
    storage.set("cjs_access_token", "token-b")
    activeUser = "b"
    service.initRealtimeNotifications("b"); await flush()
    const count = fetches
    old.emit({ title: "Private A" }); old.reconnected()
    assert.equal(fetches, count)
    assert.equal(events.length, 0)
    assert.ok(old.stopCount > 0)
    assert.equal(old.options.accessTokenFactory(), "")
    assert.equal(connections[1].options.accessTokenFactory(), "token-b")
    connections[1].emit({ title: "Private B" })
    assert.equal(events[0].title, "Private B")
  } finally { unsubscribe() }
})

test("logout removes polling and focus listeners and ignores late callbacks", async () => {
  service.initRealtimeNotifications("a"); await flush()
  const old = connections[0]
  service.stopRealtimeNotifications()
  const count = fetches
  window.dispatchEvent(new Event("focus")); document.dispatchEvent(new Event("visibilitychange"))
  old.emit({ title: "Late event" }); old.reconnected()
  assert.equal(fetches, count)
  assert.equal(intervals.size, 0)
})

test("repeated sessions do not accumulate focus subscriptions", async () => {
  service.initRealtimeNotifications("a"); await flush()
  activeUser = "b"
  service.initRealtimeNotifications("b"); await flush()
  const count = fetches
  window.dispatchEvent(new Event("focus")); document.dispatchEvent(new Event("visibilitychange"))
  assert.equal(fetches, count + 2)
  assert.equal(intervals.size, 1)
})

test("missing token or identity cannot start a connection", () => {
  service.initRealtimeNotifications()
  storage.clear()
  service.initRealtimeNotifications("a")
  assert.equal(connections.length, 0)
  assert.equal(intervals.size, 0)
})

test("late start completion cannot revive the previous account", async () => {
  service.initRealtimeNotifications("a")
  const old = connections[0]
  activeUser = "b"
  service.initRealtimeNotifications("b")
  await flush()
  assert.equal(fetches, 1)
  assert.ok(old.stopCount > 0)
})

test("old events are rejected immediately when store identity changes before the next connection effect", async () => {
  const events = []
  const unsubscribe = service.onRealtimeNotification(e => events.push(e))
  try {
    service.initRealtimeNotifications("a"); await flush()
    activeUser = "b"
    storage.set("cjs_access_token", "token-b")
    connections[0].emit({ title: "Private A" })
    assert.equal(events.length, 0)
    assert.equal(connections[0].options.accessTokenFactory(), "")
  } finally { unsubscribe() }
})
