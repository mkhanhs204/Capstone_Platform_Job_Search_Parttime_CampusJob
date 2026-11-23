import { beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"

const sourceRoot = new URL("../src/", import.meta.url).href
registerHooks({
  resolve(specifier, context, next) {
    if (context.parentURL?.startsWith(sourceRoot) && specifier.startsWith(".") && !/\.[a-z]+$/i.test(specifier)) {
      const file = new URL(specifier + ".ts", context.parentURL)
      if (existsSync(file)) return next(file.href, context)
      const index = new URL(specifier + "/index.ts", context.parentURL)
      if (existsSync(index)) return next(index.href, context)
    }
    return next(specifier, context)
  },
  load(url, context, next) {
    if (url.startsWith(sourceRoot) && new URL(url).pathname.endsWith(".ts")) return {
      format: "module", shortCircuit: true,
      source: ts.transpileModule(readFileSync(new URL(url), "utf8").replaceAll("import.meta.env", "({ VITE_API_BASE_URL: '' })"),
        { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext } }).outputText,
    }
    return next(url, context)
  },
})
const storage = new Map([["cjs_access_token", "fixture-token"]])
globalThis.localStorage = { getItem: key => storage.get(key) ?? null, setItem: (key, value) => storage.set(key, String(value)), removeItem: key => storage.delete(key) }
globalThis.window = Object.assign(new EventTarget(), { location: { hash: "" } })
const { apiClient } = await import("../src/api/client.ts")
const { applicationsApi } = await import("../src/api/applications.ts")
const row = (id, target = 1) => ({ id, jobId: 10, status: 7, jobType: target,
  jobTimeSlotId: target === 1 ? id : null, jobRecurringShiftId: target === 2 ? id : null })
let calls
function adapt(handler) {
  apiClient.defaults.adapter = async config => {
    calls.push(config)
    return { data: await handler(config), config, status: 200, statusText: "OK", headers: {} }
  }
}
beforeEach(() => { calls = []; storage.set("cjs_access_token", "fixture-token") })

test("job-filtered context loads every page and preserves withdrawn/nullable target identities", async () => {
  adapt(config => config.params.pageNumber === 1
    ? { items: Array.from({ length: 50 }, (_, i) => row(i + 1)), pageNumber: 1, totalCount: 52, totalPages: 2, hasNextPage: true }
    : { items: [row(51, 2), row(52, 3)], pageNumber: 2, totalCount: 52, totalPages: 2, hasNextPage: false })
  const items = await applicationsApi.getApplicationsForJob(10)
  assert.equal(items.length, 52)
  assert.deepEqual(calls.map(c => c.params), [1, 2].map(pageNumber => ({ pageNumber, pageSize: 50, jobId: 10 })))
  assert.equal(items[50].status, "WITHDRAWN")
  assert.equal(items[50].jobTimeSlotId, null); assert.equal(items[50].jobRecurringShiftId, 51)
  assert.equal(items[51].jobTimeSlotId, null); assert.equal(items[51].jobRecurringShiftId, null)
})

test("a failed later page rejects the whole context rather than publishing partial history", async () => {
  adapt(config => { if (config.params.pageNumber === 2) throw new Error("controlled page failure")
    return { items: [row(1)], pageNumber: 1, totalCount: 2, totalPages: 2, hasNextPage: true } })
  await assert.rejects(applicationsApi.getApplicationsForJob(10), /controlled page failure/)
  assert.equal(calls.length, 2)
})

test("unknown or non-progressing pagination never becomes a complete empty context", async () => {
  for (const page of [null, {}, { items: [], hasNextPage: true },
    { items: [row(1)], pageNumber: 9, hasNextPage: false },
    { items: [{ ...row(1), jobId: 20 }], hasNextPage: false },
    { items: [row(1)], totalCount: 2, hasNextPage: false },
    { items: [], totalCount: "invalid", hasNextPage: false },
    { items: [], totalCount: -1, hasNextPage: false },
    { items: [], totalPages: -1, hasNextPage: false }]) {
    adapt(() => page)
    await assert.rejects(applicationsApi.getApplicationsForJob(10))
  }
  adapt(config => ({ items: [row(1)], pageNumber: config.params.pageNumber, hasNextPage: true }))
  await assert.rejects(applicationsApi.getApplicationsForJob(10))
})

test("canceling a context between pages does not continue its retired read", async () => {
  const controller = new AbortController()
  adapt(() => { controller.abort(); return { items: [row(1)], hasNextPage: true } })
  await assert.rejects(applicationsApi.getApplicationsForJob(10, controller.signal))
  assert.equal(calls.length, 1)
})

test("invalid job identifiers do not send a request", async () => {
  for (const id of [0, -1, NaN, 1.5, Number.MAX_SAFE_INTEGER + 1])
    await assert.rejects(applicationsApi.getApplicationsForJob(id))
  assert.equal(calls.length, 0)
})
