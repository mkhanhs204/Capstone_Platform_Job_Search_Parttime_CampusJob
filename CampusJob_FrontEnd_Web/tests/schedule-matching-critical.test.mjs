import { beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"

const sourceRoot = new URL("../src/", import.meta.url).href
registerHooks({
  resolve(specifier, context, next) {
    if (context.parentURL?.startsWith(sourceRoot) && specifier.startsWith(".") && !/\.[a-z]+$/i.test(specifier)) {
      const candidate = new URL(specifier + ".ts", context.parentURL)
      if (existsSync(candidate)) return next(candidate.href, context)
      const index = new URL(specifier + "/index.ts", context.parentURL)
      if (existsSync(index)) return next(index.href, context)
    }
    return next(specifier, context)
  },
  load(url, context, next) {
    if (url.startsWith(sourceRoot) && new URL(url).pathname.endsWith(".ts")) {
      return {
        format: "module",
        shortCircuit: true,
        source: ts.transpileModule(
          readFileSync(new URL(url), "utf8").replaceAll("import.meta.env", "({ VITE_API_BASE_URL: '' })"),
          { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext } },
        ).outputText,
      }
    }
    return next(url, context)
  },
})

const storage = new Map()
globalThis.localStorage = {
  getItem: (k) => storage.get(k) ?? null,
  setItem: (k, v) => storage.set(k, String(v)),
  removeItem: (k) => storage.delete(k),
}
globalThis.window = Object.assign(new EventTarget(), { location: { hash: "" } })

const {
  FRONTEND_DAYS,
  HOURLY_SLOTS,
  expandIntervalToKeys,
  getDayFreeIntervals,
  mapBusyKeysToBackend,
} = await import("../src/api/scheduleMapper.ts")
const { actions, update } = await import("../src/store.ts")
const { apiClient } = await import("../src/api/client.ts")

const snapshot = () => {
  let result
  update((s) => {
    result = s
    return s
  })
  return result
}

const makeAllBusy = () => {
  const all = new Set()
  for (const d of FRONTEND_DAYS) {
    for (const s of HOURLY_SLOTS) {
      all.add(`${d}-${s.timeStr}`)
    }
  }
  return all
}

const makeAvailableGridSlots = () =>
  Array.from({ length: 24 }, (_, h) => ({
    timeSlotId: h + 1,
    startTime: `${String(h).padStart(2, "0")}:00:00`,
    endTime: h === 23 ? "24:00:00" : `${String(h + 1).padStart(2, "0")}:00:00`,
  }))

beforeEach(() => {
  storage.clear()
  apiClient.defaults.adapter = undefined
})

test("expandIntervalToKeys assigns overnight early-morning hours to NEXT day (T6 22:00-06:00 -> T6 22-23 + T7 00-05)", () => {
  const fridayNight = expandIntervalToKeys(["T6"], 22, 6)
  assert.deepEqual(fridayNight, [
    "T6-22:00",
    "T6-23:00",
    "T7-00:00",
    "T7-01:00",
    "T7-02:00",
    "T7-03:00",
    "T7-04:00",
    "T7-05:00",
  ])

  // Sunday overnight wraps cleanly into Monday early morning
  const sundayNight = expandIntervalToKeys(["CN"], 22, 6)
  assert.deepEqual(sundayNight, [
    "CN-22:00",
    "CN-23:00",
    "T2-00:00",
    "T2-01:00",
    "T2-02:00",
    "T2-03:00",
    "T2-04:00",
    "T2-05:00",
  ])
})

test("getDayFreeIntervals partitions overnight shifts cleanly across day boundaries with zero double counting", () => {
  const busy = makeAllBusy()
  for (const k of expandIntervalToKeys(["T6"], 22, 6)) busy.delete(k)
  for (const k of expandIntervalToKeys(["T7"], 12, 17)) busy.delete(k)

  const t6 = getDayFreeIntervals("T6", busy)
  const t7 = getDayFreeIntervals("T7", busy)

  assert.equal(t6.length, 1)
  assert.equal(t6[0].startTime, "22:00")
  assert.equal(t6[0].endTime, "06:00")
  assert.equal(t6[0].duration, 8)
  assert.equal(t6[0].isOvernight, true)

  assert.equal(t7.length, 1)
  assert.equal(t7[0].startTime, "12:00")
  assert.equal(t7[0].endTime, "17:00")
  assert.equal(t7[0].duration, 5)
  assert.equal(t7[0].isOvernight, false)

  // Total rendered chip duration across all 7 days must equal exact available hours (8 + 5 = 13)
  const totalRendered = FRONTEND_DAYS.reduce(
    (sum, d) => sum + getDayFreeIntervals(d, busy).reduce((a, i) => a + i.duration, 0),
    0,
  )
  assert.equal(totalRendered, 13)
})

test("mapBusyKeysToBackend rejects empty availableSlots and never emits timeSlotId 0", () => {
  assert.throws(
    () => mapBusyKeysToBackend(["T2-00:00"], []),
    /Chưa tải danh sách khung giờ/,
  )

  const cmd = mapBusyKeysToBackend(["T2-00:00", "T2-23:00"], makeAvailableGridSlots())
  const monday = cmd.days.find((d) => d.dayOfWeek === "MONDAY")
  assert.deepEqual(monday?.timeSlotIds, [1, 24])
  assert.ok(cmd.days.every((d) => d.timeSlotIds.every((id) => id > 0)))
})

test("actions.setBusy awaits server save, rolls back state.busy on error, and hydrates missing grid slots", async () => {
  storage.set("cjs_access_token", "test-token")
  const initialBusy = ["T2-08:00"]
  update((s) => ({
    ...s,
    user: { id: "u-1", role: "seeker", name: "Seeker", email: "s@test.local", phone: "", school: "", major: "", year: "" },
  }))
  update((s) => ({
    ...s,
    scheduleOverview: {
      availableGridSlots: [],
      weeklySchedule: [],
      specificBusyDates: [],
    },
    busy: initialBusy,
  }))

  let putCount = 0
  let getCount = 0
  apiClient.defaults.adapter = async (config) => {
    if (config.method === "get" && String(config.url).includes("/job-seekers/me/schedule")) {
      getCount++
      return {
        config,
        status: 200,
        statusText: "OK",
        headers: {},
        data: {
          availableGridSlots: makeAvailableGridSlots(),
          weeklySchedule: [],
          specificBusyDates: [],
        },
      }
    }
    if (config.method === "put" && String(config.url).includes("/job-seekers/me/schedule/weekly")) {
      putCount++
      if (putCount === 1) {
        const err = new Error("Internal Server Error")
        err.response = { status: 500, data: { message: "Lỗi lưu lịch" } }
        throw err
      }
      return { config, status: 200, statusText: "OK", headers: {}, data: [] }
    }
    throw new Error(`Unexpected request: ${config.method} ${config.url}`)
  }

  // First save fails -> must reject AND roll back state.busy to initialBusy
  await assert.rejects(() => actions.setBusy(["T2-09:00"]))
  assert.equal(getCount, 1)
  assert.equal(putCount, 1)
  assert.deepEqual(snapshot().busy, initialBusy)

  // Second save succeeds -> state.busy stays updated
  await actions.setBusy(["T2-10:00"])
  assert.equal(putCount, 2)
  assert.deepEqual(snapshot().busy, ["T2-10:00"])
})

test("HomeStyleJobCard, JobQuickPreviewPopover, and JobDetail guard removedSavedIds and pass forceCurrentSavedState", () => {
  const homeCardSrc = readFileSync(new URL("../src/components/HomeStyleJobCard.tsx", import.meta.url), "utf8")
  const jobDetailSrc = readFileSync(new URL("../src/pages/JobDetail.tsx", import.meta.url), "utf8")

  // Both HomeStyleJobCard and JobQuickPreviewPopover must check removedSavedIds and pass isSaved
  assert.equal((homeCardSrc.match(/!removedSavedIds\.includes\(job\.id\)/g) ?? []).length, 2)
  assert.equal((homeCardSrc.match(/actions\.toggleSave\(job\.id,\s*isSaved\)/g) ?? []).length, 2)

  // JobDetail must pass isSaved as forceCurrentSavedState
  assert.ok(jobDetailSrc.includes("actions.toggleSave(jobDetail.id, isSaved)"))
})
