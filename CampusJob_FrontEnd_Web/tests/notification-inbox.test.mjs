import { beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"

// Exercise the real store against controlled API replies, including delayed/stale requests.
const sourceUrl = new URL("../src/store.ts", import.meta.url).href
const targetUrl = new URL("../src/utils/notificationTarget.ts", import.meta.url).href
registerHooks({ load(url, context, next) {
  if (url !== sourceUrl && url !== targetUrl) return next(url, context)
  const source = readFileSync(new URL(url), "utf8")
    .replace('import { useSyncExternalStore } from "react"', 'const useSyncExternalStore = (_, get) => get()')
    .replace('import { getErrorMessage } from "./api/client"', 'const getErrorMessage = e => e.message')
    .replace('import { navigate } from "./routing"', 'const navigate = () => {}')
    .replace('from "./utils/notificationTarget"', 'from "./utils/notificationTarget.ts"')
    .replace(/import \{[^}]*\} from "\.\/api"/, 'const { notificationsApi, formatUtcDateVi, formatUtcDateTimeVi } = globalThis.inboxApi')
  return { format: "module", shortCircuit: true, source: ts.transpileModule(source,
    { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext } }).outputText }
} })
const storage = new Map()
globalThis.localStorage = { getItem: k => storage.get(k) ?? null, setItem: (k,v) => storage.set(k,v) }
let items, unreadItems, unreadCount, gets, reads, readAlls, getItems, getCount, markRead, markAll
globalThis.inboxApi = {
  formatUtcDateVi: value => value,
  formatUtcDateTimeVi: value => {
    const d = new Date(value)
    return Number.isNaN(d.getTime()) ? value : `${d.toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit", hour12: false })} · ${d.toLocaleDateString("vi-VN", { day: "2-digit", month: "2-digit", year: "numeric" })}`
  },
  notificationsApi: {
    getNotifications: async params => { gets.push(params); return getItems ? getItems(params) : { items: params.isRead === false ? unreadItems ?? items.filter(i=>!i.isRead) : items } },
    getUnreadCount: async () => getCount ? getCount() : unreadCount,
    markAsRead: async (id,signal) => { reads.push(id); if (markRead) await markRead(id,signal) },
    markAllAsRead: async () => { readAlls++; if (markAll) await markAll() },
  },
}
const { actions, update, useStore } = await import(sourceUrl)
const snapshot = () => useStore()
const deferred = () => { let resolve, reject; const promise = new Promise((a,b) => { resolve=a; reject=b }); return {promise,resolve,reject} }
const dto = (id, isRead = false) => ({ id, title: `Notice ${id}`, content: "Content", isRead, createdAtUtc: "2026-11-10T08:00:00Z" })
const login = (id = "a") => {
  storage.set("cjs_access_token", `token-${id}`)
  update(s => ({ ...s, user: { id, role: "seeker", email: `${id}@test.local` } }))
}
beforeEach(() => {
  update(s => ({ ...s, user: null }))
  storage.clear(); gets=[]; reads=[]; readAlls=0; items=[dto(1)]; unreadCount=75
  getItems=getCount=markRead=markAll=undefined
  unreadItems=undefined
  login()
})

test("inbox and realtime application results both open the owned application", async () => {
  for (const [index, notificationType] of [
    "APPLICATION_REJECTED", "APPLICATION_NO_SHOW", "SHIFT_COMPLETED", "APPLICATION_COMPLETED",
  ].entries()) {
    const id = 100 + index
    const payload = { applicationId: "119", jobId: 2, targetUrl: "/job/2" }
    items = [{ ...dto(id), notificationType, payload: JSON.stringify(payload) }]
    await actions.fetchNotifications(false)
    const expected = "/applications?tab=applied&applicationId=119"
    assert.equal(snapshot().notifs.find(n => n.id === id)?.href, expected)
    actions.addRealtimeNotification({ id: id + 10, notificationType, payload, title: "Result", body: "" }, snapshot().user.id)
    assert.equal(snapshot().notifs.find(n => n.id === id + 10)?.href, expected)
  }
})

test("badges use the server total beyond the loaded page, and inbox contains each ID once", async () => {
  items=[dto(1),dto(1),dto(2,true)]
  await actions.fetchNotifications(false)
  assert.equal(snapshot().unreadNotificationCount,75)
  assert.deepEqual(snapshot().notifs.map(n=>n.id),[1,2])
  assert.deepEqual(gets,[{pageNumber:1,pageSize:50},{isRead:false,pageNumber:1,pageSize:50}])
})

test("bursty realtime/poll refreshes coalesce and ignore the older snapshot", async () => {
  const first=deferred(), second=deferred()
  getItems=()=>gets.length<=2 ? first.promise : second.promise
  const run=actions.fetchNotifications()
  const again=actions.fetchNotifications()
  actions.fetchNotifications()
  first.resolve({items:[dto(10)]})
  await new Promise(resolve=>setImmediate(resolve))
  assert.equal(snapshot().notifs.length,0)
  assert.equal(gets.length,4)
  second.resolve({items:[dto(11)]})
  await Promise.all([run,again])
  assert.deepEqual(snapshot().notifs.map(n=>n.id),[11])
})

test("A to B to A cannot apply an earlier session's response even with the same token", async () => {
  const stale=deferred()
  getItems=()=>stale.promise
  const first=actions.fetchNotifications()
  login("b"); login("a")
  getItems=undefined; items=[dto(22)]
  await actions.fetchNotifications()
  stale.resolve({items:[dto(99)]}); await first
  assert.deepEqual(snapshot().notifs.map(n=>n.id),[22])
})

test("logout clears inbox and count and rejects pending requests", async () => {
  await actions.fetchNotifications()
  const stale=deferred(); getItems=()=>stale.promise
  const run=actions.fetchNotifications()
  update(s=>({...s,user:null})); storage.clear()
  stale.resolve({items:[dto(99)]}); await run
  assert.equal(snapshot().unreadNotificationCount,0)
  assert.deepEqual(snapshot().notifs,[])
})

test("failed read and read-all do not optimistically claim success", async () => {
  await actions.fetchNotifications()
  markRead=markAll=async()=>{throw new Error("offline")}
  assert.equal(await actions.read(1),false)
  assert.equal(await actions.readAll(),false)
  assert.equal(snapshot().notifs[0].read,false)
  assert.equal(snapshot().unreadNotificationCount,75)
})

test("read success refreshes the authoritative inbox and unread count", async () => {
  await actions.fetchNotifications()
  markRead=async()=>{items=[dto(1,true)]; unreadCount=74}
  assert.equal(await actions.read(1),true)
  assert.deepEqual(reads,[1])
  assert.equal(snapshot().notifs[0].read,true)
  assert.equal(snapshot().unreadNotificationCount,74)
  markAll=async()=>{unreadCount=0}
  assert.equal(await actions.readAll(),true)
  assert.equal(readAlls,1)
  assert.equal(snapshot().unreadNotificationCount,0)
})

test("late read completion cannot change the next account's count or list", async () => {
  await actions.fetchNotifications()
  const stale=deferred(); markRead=()=>stale.promise
  const run=actions.read(1)
  login("b"); items=[dto(2)]; unreadCount=5
  await actions.fetchNotifications()
  stale.resolve(); assert.equal(await run,false)
  assert.equal(snapshot().unreadNotificationCount,5)
  assert.deepEqual(snapshot().notifs.map(n=>n.id),[2])
})

test("a GET started before mark-read cannot revert the successful mutation", async () => {
  await actions.fetchNotifications()
  const stale=deferred()
  getItems=()=>stale.promise
  const oldFetch=actions.fetchNotifications()
  markRead=async()=>{items=[dto(1,true)]; unreadCount=74; getItems=undefined}
  const mutation=actions.read(1)
  await new Promise(resolve=>setImmediate(resolve))
  stale.resolve({items:[dto(1,false)]})
  await Promise.all([oldFetch,mutation])
  assert.equal(snapshot().notifs[0].read,true)
  assert.equal(snapshot().unreadNotificationCount,74)
})

test("failed inbox refresh preserves only the current session's confirmed snapshot", async () => {
  await actions.fetchNotifications()
  getItems=async()=>{throw new Error("500")}
  await actions.fetchNotifications()
  assert.equal(snapshot().notifs[0].id,1)
  login("b"); await actions.fetchNotifications()
  assert.deepEqual(snapshot().notifs,[])
  assert.equal(snapshot().unreadNotificationCount,0)
})

test("unread view can show old unread notifications outside the newest inbox page", async () => {
  items=[dto(100,true)]; unreadItems=[dto(1)]
  await actions.fetchNotifications()
  assert.deepEqual(snapshot().notifs.map(n=>n.id),[100])
  assert.deepEqual(snapshot().unreadNotifs.map(n=>n.id),[1])
})

test("switching accounts aborts queued notification mutations before they can use a new token", async () => {
  let requestSignal
  const done=deferred()
  markRead=async(_,signal)=>{requestSignal=signal;await done.promise}
  const run=actions.read(1)
  assert.equal(requestSignal.aborted,false)
  login("b")
  assert.equal(requestSignal.aborted,true)
  done.resolve()
  assert.equal(await run,false)
})

test("offer reminders open the offer for seekers only", async () => {
  const { notificationTarget } = await import(targetUrl)
  for (const type of ["JOB_OFFER_REMINDER", "OFFER_REMINDER"]) {
    assert.equal(notificationTarget("seeker", type, { applicationId: 42 }), "/applications?tab=offers&applicationId=42")
    assert.ok(!String(notificationTarget("recruiter", type, { applicationId: 42 })).startsWith("/applications"))
  }
})

test("shift pair notices follow their own link", async () => {
  const { notificationTarget } = await import(targetUrl)
  for (const [type, url] of [
    ["PAIR_PRIMARY_ENDED", "/applications?tab=offers&applicationId=2"],
    ["PAIR_SECONDARY_ENDED", "/jobs?view=map&journeyJob=1&journeyShift=slot:10"],
    ["PAIR_SCHEDULE_CONFLICT", "/applications?tab=applied&applicationId=1"],
  ]) {
    assert.equal(notificationTarget("seeker", type, { applicationId: 2, jobId: 1, targetUrl: url }), url)
  }
})
