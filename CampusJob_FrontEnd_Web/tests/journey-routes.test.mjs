import { test } from "node:test"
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
    if (url.startsWith(sourceRoot) && new URL(url).pathname.endsWith(".ts")) {
      const raw = readFileSync(new URL(url), "utf8").replaceAll(
        "import.meta",
        "({ env: { VITE_API_BASE_URL: '', VITE_TRACKASIA_API_KEY: 'test-key-from-env' } })",
      )
      return {
        format: "module",
        shortCircuit: true,
        source: ts.transpileModule(raw, {
          compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext },
        }).outputText,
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

const { getJourneyVerdictMeta, getJourneyRequirementMeta, compareJourneyOccurrences } = await import("../src/api/journeys.ts")
const { resolveHomeBy, describeHomeBy } = await import("../src/utils/journeyHomeBy.ts")
const { buildJourneyLink, parseJourneyLink, upcomingWorkDate } = await import("../src/utils/journeyLink.ts")
const { suggestFreeTime } = await import("../src/utils/journeyFreeTime.ts")
const { decodePolyline, buildRouteFeatures, getRoutesBounds } = await import("../src/utils/journeyRoutes.ts")

const SAMPLE = "_p~iF~ps|U_ulLnnqC_mqNvxq`@"
const leg = (routes) => ({ kind: "TO_SHIFT", routes })

test("decodePolyline trả kinh độ trước, vĩ độ sau", () => {
  assert.deepEqual(decodePolyline(SAMPLE), [
    [-120.2, 38.5],
    [-120.95, 40.7],
    [-126.453, 43.252],
  ])
  assert.deepEqual(decodePolyline(""), [])
  assert.deepEqual(decodePolyline("_p~iF"), [])
})

test("tuyến đang chọn nằm cuối để vẽ trên cùng", () => {
  const legs = [leg([{ routeId: "r0", polyline: SAMPLE }, { routeId: "r1", polyline: SAMPLE }])]

  const byDefault = buildRouteFeatures(legs, {}).features
  assert.deepEqual(byDefault.map((f) => [f.properties.routeId, f.properties.selected]), [["r1", false], ["r0", true]])

  const picked = buildRouteFeatures(legs, { TO_SHIFT: "r1" }).features
  assert.equal(picked.at(-1).properties.routeId, "r1")
  assert.equal(picked.at(-1).properties.selected, true)
  assert.equal(picked.at(-1).properties.kind, "TO_SHIFT")
})

test("khung bao các tuyến", () => {
  assert.deepEqual(getRoutesBounds([leg([{ routeId: "r0", polyline: SAMPLE }])]), [
    [-126.453, 38.5],
    [-120.2, 43.252],
  ])
  assert.equal(getRoutesBounds([leg([])]), null)
})

test("chỉ dự báo giao thông mới được nói Kịp giờ", () => {
  const label = (verdict, basis, late) => getJourneyVerdictMeta(verdict, false, basis, late).label

  assert.equal(label("ON_TIME_WITH_BUFFER", "Forecast"), "Kịp giờ")
  assert.equal(label("SHORT_BUFFER", "Forecast"), "Sát giờ")
  assert.equal(label("LATE", "Forecast", 7), "Trễ khoảng 7 phút")
  assert.equal(label("LATE", "Forecast", null), "Trễ giờ")
  assert.equal(label("ON_TIME_WITH_BUFFER", "Baseline"), "Có thể kịp")
  assert.equal(label("SHORT_BUFFER", "Baseline"), "Có thể sát giờ")
  assert.equal(label("LATE", "Baseline", 7), "Có thể trễ")
  assert.equal(getJourneyVerdictMeta("ON_TIME_WITH_BUFFER").label, "Có thể kịp")
  assert.equal(label("ON_TIME_WITH_BUFFER", undefined), "Có thể kịp")
})

test("giờ muốn về nhà đến 06:00 là rạng sáng hôm sau", () => {
  const cases = [
    ["2026-12-29", "22:30", "2026-12-29T22:30"],
    ["2026-12-29", "00:00", "2026-12-30T00:00"],
    ["2026-12-29", "06:00", "2026-12-30T06:00"],
    ["2026-12-29", "06:01", "2026-12-29T06:01"],
    ["2026-12-31", "01:00", "2027-01-01T01:00"],
    ["2026-12-29", "", null],
    ["2026-12-29", null, null],
  ]
  for (const [date, time, expected] of cases) assert.equal(resolveHomeBy(date, time), expected)
  assert.equal(describeHomeBy("2026-12-30T01:00"), "trước 01:00 thứ Tư 30/12")
})

test("đường dẫn hành trình chỉ nhận mã việc và mã ca hợp lệ", () => {
  assert.equal(buildJourneyLink(5), "/jobs?view=map&journeyJob=5")
  assert.equal(buildJourneyLink(5, "slot:9"), "/jobs?view=map&journeyJob=5&journeyShift=slot%3A9")
  const parse = (query) => parseJourneyLink(new URLSearchParams(query))
  assert.deepEqual(parse("journeyJob=5&journeyShift=recurring%3A2"), { jobId: 5, shiftRef: "recurring:2" })
  assert.deepEqual(parse("journeyJob=5&journeyShift=slot:0"), { jobId: 5 })
  assert.deepEqual(parse("journeyJob=5&journeyShift=21.03,105.78"), { jobId: 5 })
  for (const bad of ["", "journeyJob=abc", "journeyJob=0", "journeyJob=-1", "journeyJob=1.5"]) assert.equal(parse(bad), null)
})

test("đường dẫn mang ngày giờ ca và bước ca 2, không mang gì khác", () => {
  const link = buildJourneyLink(5, "slot:9", { date: "2027-01-04", start: "18:00:00", end: "22:00", second: true })
  assert.equal(
    link,
    "/jobs?view=map&journeyJob=5&journeyShift=slot%3A9&journeyDate=2027-01-04&journeyStart=18%3A00&journeyEnd=22%3A00&journeyStep=second",
  )
  assert.deepEqual(parseJourneyLink(new URLSearchParams(link.split("?")[1])), {
    jobId: 5, shiftRef: "slot:9", date: "2027-01-04", start: "18:00", end: "22:00", second: true,
  })
  // Thiếu ca, ngày hoặc giờ vào thì không đưa phần còn lại lên đường dẫn.
  assert.equal(buildJourneyLink(5, undefined, { date: "2027-01-04", start: "18:00", second: true }), "/jobs?view=map&journeyJob=5")
  assert.equal(buildJourneyLink(5, "slot:9", { start: "18:00", second: true }), "/jobs?view=map&journeyJob=5&journeyShift=slot%3A9")
  assert.equal(buildJourneyLink(5, "slot:9", { date: "21.03,105.78", start: "18:00" }), "/jobs?view=map&journeyJob=5&journeyShift=slot%3A9")
  assert.deepEqual(
    parseJourneyLink(new URLSearchParams("journeyJob=5&journeyShift=slot:9&journeyDate=2027-01-04&journeyStart=99:99")),
    { jobId: 5, shiftRef: "slot:9" },
  )
})

test("ngày làm gần nhất còn đi được của một ca", () => {
  const now = new Date(2026, 11, 29, 19, 0) // Thứ Ba 29/12, 19:00
  const single = (workDate, startTime = "18:00") => upcomingWorkDate({ workDate, startTime }, now)
  assert.equal(single("2027-01-04"), "2027-01-04")
  assert.equal(single("2026-12-29", "20:00"), "2026-12-29")
  assert.equal(single("2026-12-29"), null)
  assert.equal(single("2026-12-28"), null)
  const weekly = (daysOfWeek, startDate = "2026-12-01", endDate = "2027-02-28") =>
    upcomingWorkDate({ startTime: "18:00", recurring: { daysOfWeek, startDate, endDate } }, now)
  assert.equal(weekly("[1,4]"), "2026-12-31")
  assert.equal(weekly("2"), "2027-01-05", "Thứ Ba hôm nay đã qua giờ")
  assert.equal(weekly("7"), "2027-01-03")
  assert.equal(weekly("1", "2027-01-20"), "2027-01-25")
  assert.equal(weekly("1", "2026-12-01", "2026-12-31"), null)
  assert.equal(weekly(""), null)
})

test("giờ rảnh theo thời khóa biểu", () => {
  const slot = (startTime, endTime, extra = {}) => ({ startTime: `${startTime}:00`, endTime: `${endTime}:00`, ...extra })
  const schedule = (weekly, specific = []) => ({
    weeklySchedule: [{ dayOfWeek: "TUESDAY", busySlots: weekly }],
    specificBusyDates: specific,
  })
  const at = (value) => suggestFreeTime(value, "2026-12-29", "18:00")
  assert.deepEqual(at(schedule([slot("13:00", "14:30"), slot("14:30", "16:30")])), { kind: "suggest", time: "16:30" })
  assert.deepEqual(at(schedule([slot("19:00", "21:00")])), { kind: "none" })
  assert.deepEqual(at(schedule([slot("17:00", "19:00")])), { kind: "conflict", from: "17:00", to: "19:00" })
  assert.deepEqual(at(schedule([slot("16:00", "18:00")])), { kind: "suggest", time: "18:00" })
  assert.deepEqual(
    at(schedule([slot("13:00", "15:00")], [slot("15:30", "17:00", { busyDate: "2026-12-29" })])),
    { kind: "suggest", time: "17:00" },
  )
  assert.deepEqual(suggestFreeTime(schedule([slot("13:00", "15:00")]), "2026-12-30", "18:00"), { kind: "none" })
})

test("xếp ca: đạt mốc bắt buộc, rồi tổng phút đi lại, rồi ca vào sớm", () => {
  const shift = (name, met, total, start) => ({
    name,
    shiftStartLocal: `2026-12-29T${start}`,
    afterShift: { meetsRequiredConstraints: met, totalTravelMinutes: total },
  })
  const sorted = [
    shift("trễ hạn", false, 10, "08:00"),
    shift("đi lâu", true, 50, "08:00"),
    shift("vào muộn", true, 30, "19:00"),
    shift("vào sớm", true, 30, "17:00"),
  ].sort(compareJourneyOccurrences).map((item) => item.name)
  assert.deepEqual(sorted, ["vào sớm", "vào muộn", "đi lâu", "trễ hạn"])
})

test("mốc sau ca chỉ được khẳng định khi có dự báo giao thông", () => {
  const met = { meetsRequiredConstraints: true }
  const missed = { meetsRequiredConstraints: false }
  assert.equal(getJourneyRequirementMeta(met).label, "Có thể đạt các mốc")
  assert.equal(getJourneyRequirementMeta(missed).label, "Có thể không đạt mốc")
  assert.equal(getJourneyRequirementMeta(met, null, "Forecast").label, "Đạt các mốc bắt buộc")
  assert.equal(getJourneyRequirementMeta(missed, null, "Forecast").label, "Không đạt mốc bắt buộc")
})
