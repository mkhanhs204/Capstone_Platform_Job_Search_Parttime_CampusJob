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

const { apiClient } = await import("../src/api/client.ts")
const {
  buildDiscoveryFilterFromUi,
  buildGridCellsGeoJson,
  buildLocationsGeoJson,
  buildRadiusCircleGeoJson,
  createSequencedRequestTracker,
  jobDiscoveryApi,
  resolveRadiusZoom,
} = await import("../src/api/jobDiscovery.ts")
const { getTrackAsiaVectorStyleUrl, resolveInitialDiscoveryCamera } = await import("../src/config/mapConfig.ts")
const {
  BASELINE_ESTIMATE_DISCLAIMER,
  formatLegTravelSummary,
  getJourneyVerdictMeta,
  journeysApi,
  normalizeDepartTimeToApi,
  summarizeJourneyVerdicts,
} = await import("../src/api/journeys.ts")

let recordedCalls = []
beforeEach(() => {
  recordedCalls = []
})

test("buildDiscoveryFilterFromUi maps administrative districtCode to wardCode and preserves minSalary + maxSalary + evening window", () => {
  const filter = buildDiscoveryFilterFromUi({
    keyword: "  phục vụ  ",
    provinceCode: "01",
    provinceName: "Hà Nội",
    districtCode: "00166",
    districtName: "Cầu Giấy",
    selectedCatIds: [1, 4],
    onlyUrgent: true,
    pay: "mid",
    jobKind: "1",
    timeSlots: ["Buổi tối"],
  })

  assert.equal(filter.keyword, "phục vụ")
  assert.equal(filter.provinceCode, "01")
  assert.equal(filter.wardCode, "00166")
  assert.equal(filter.minSalary, 25000)
  assert.equal(filter.maxSalary, 40000)
  assert.equal(filter.startTime, "17:30:00")
  assert.equal(filter.endTime, "23:59:59")
  assert.equal(filter.urgent, true)
  assert.equal(filter.jobType, 1)
})

test("map dialog job kinds reach both search and area counts as valid job types", async () => {
  apiClient.defaults.adapter = async (config) => {
    recordedCalls.push(config.method === "post" ? JSON.parse(config.data).filters : config.params)
    return { data: {}, config, status: 200, statusText: "OK", headers: {} }
  }
  for (const [jobKind, expected] of [
    ["short", 1], ["recurring", 2], ["project", 3],
    ["1", 1], ["2", 2], ["3", 3], ["", undefined], ["unknown", undefined],
  ]) {
    const filters = buildDiscoveryFilterFromUi({ jobKind })
    await jobDiscoveryApi.search({ filters })
    await jobDiscoveryApi.getAreaCounts({ jobType: filters.jobType })
    assert.equal(recordedCalls.at(-2).jobType, expected, jobKind)
    assert.equal(recordedCalls.at(-1).jobType, expected, jobKind)
  }
})

test("buildLocationsGeoJson emits [lng, lat] coordinates and preserves jobCount/openVacancies for cluster summation", () => {
  const geo = buildLocationsGeoJson([
    {
      locationKey: "21.0368:105.7832",
      latitude: 21.0368,
      longitude: 105.7832,
      label: "The Coffee House (+1)",
      address: "241 Xuân Thủy",
      jobCount: 2,
      openShiftCount: 3,
      openVacancies: 5,
      minHourly: 32000,
      primarySalaryDisplay: "2 việc · từ 32K/giờ",
      primaryJobType: "SpecificShift",
      hasUrgent: true,
      verifiedAny: true,
      previewJobs: [],
    },
  ])

  assert.equal(geo.type, "FeatureCollection")
  assert.equal(geo.features.length, 1)
  assert.deepEqual(geo.features[0].geometry.coordinates, [105.7832, 21.0368])
  assert.equal(geo.features[0].properties.jobCount, 2)
  assert.equal(geo.features[0].properties.openVacancies, 5)
})

test("createSequencedRequestTracker aborts stale requests and guarantees out-of-order Region A cannot overwrite Region B", async () => {
  const tracker = createSequencedRequestTracker()
  let appliedRegion = null

  const reqA = tracker.begin()
  const reqB = tracker.begin()

  assert.equal(reqA.signal.aborted, true)
  assert.equal(tracker.isCurrent(reqA.seq), false)
  assert.equal(tracker.isCurrent(reqB.seq), true)

  // Region B resolves first
  if (tracker.isCurrent(reqB.seq)) {
    appliedRegion = "REGION_B"
  }
  // Delayed Region A arrives later -> must be ignored
  if (tracker.isCurrent(reqA.seq)) {
    appliedRegion = "REGION_A"
  }

  assert.equal(appliedRegion, "REGION_B")
})

test("jobDiscoveryApi posts search with includeMapFeatures=false on page 2 and reads VITE_TRACKASIA_API_KEY", async () => {
  apiClient.defaults.adapter = async (config) => {
    recordedCalls.push({ url: config.url, method: config.method, body: JSON.parse(config.data) })
    return {
      data: {
        mode: "points",
        evaluatedAtUtc: "2026-11-24T04:00:00Z",
        appliedScope: { geoMode: "AdminArea", scopeLabel: "Hà Nội" },
        totals: { locationCount: 11, jobCount: 12, openShiftCount: 13, openVacancies: 24, remoteJobCount: 1 },
        locations: null,
        listPage: { items: [], totalCount: 12, pageNumber: 2, pageSize: 10, totalPages: 2, hasNextPage: false },
      },
      config,
      status: 200,
      statusText: "OK",
      headers: {},
    }
  }

  const res = await jobDiscoveryApi.search({
    geoMode: "AdminArea",
    page: 2,
    pageSize: 10,
    includeMapFeatures: false,
  })

  assert.equal(recordedCalls.length, 1)
  assert.equal(recordedCalls[0].url, "/job-discovery/search")
  assert.equal(recordedCalls[0].method, "post")
  assert.equal(recordedCalls[0].body.includeMapFeatures, false)
  assert.equal(res.locations, null)
  assert.equal(res.totals.jobCount, 12)

  assert.match(getTrackAsiaVectorStyleUrl(), /key=test-key-from-env/)
  assert.deepEqual(resolveInitialDiscoveryCamera("79").center, [106.6881, 10.7769])
  assert.deepEqual(resolveInitialDiscoveryCamera(), resolveInitialDiscoveryCamera("all"))
  assert.ok(resolveInitialDiscoveryCamera().zoom < resolveInitialDiscoveryCamera("01").zoom)
})

test("Milestone 2: buildDiscoveryFilterFromUi enforces mutual exclusivity between legacyDistrictCode and wardCode", () => {
  const legacyFilter = buildDiscoveryFilterFromUi({
    provinceCode: "01",
    provinceName: "Hà Nội",
    districtCode: "00166",
    districtName: "Cầu Giấy",
    legacyDistrictCode: "005",
    legacyDistrictName: "Quận Cầu Giấy",
  })

  assert.equal(legacyFilter.provinceCode, "01")
  assert.equal(legacyFilter.legacyDistrictCode, "005")
  assert.equal(legacyFilter.legacyDistrictName, "Quận Cầu Giấy")
  assert.equal(legacyFilter.wardCode, undefined)
  assert.equal(legacyFilter.districtName, undefined)

  const wardFilter = buildDiscoveryFilterFromUi({
    provinceCode: "01",
    districtCode: "00166",
    districtName: "Phường Cầu Giấy",
  })

  assert.equal(wardFilter.wardCode, "00166")
  assert.equal(wardFilter.districtName, "Phường Cầu Giấy")
  assert.equal(wardFilter.legacyDistrictCode, undefined)
  assert.equal(wardFilter.legacyDistrictName, undefined)
})

test("Milestone 2: buildGridCellsGeoJson, buildRadiusCircleGeoJson, resolveRadiusZoom, and area-counts/reference-areas APIs", async () => {
  const gridGeo = buildGridCellsGeoJson([
    {
      cellKey: "grid:12:4207:2115",
      latitude: 21.0368,
      longitude: 105.7832,
      minLat: 21.03,
      minLng: 105.78,
      maxLat: 21.04,
      maxLng: 105.79,
      jobCount: 9,
      locationCount: 5,
      openShiftCount: 14,
      openVacancies: 23,
      minHourly: 28000,
      primarySalaryDisplay: "9 việc · từ 28K/giờ",
      hasUrgent: true,
    },
  ])
  assert.equal(gridGeo.features.length, 1)
  assert.deepEqual(gridGeo.features[0].geometry.coordinates, [105.7832, 21.0368])
  assert.equal(gridGeo.features[0].properties.jobCount, 9)
  assert.equal(gridGeo.features[0].properties.openVacancies, 23)

  const ringGeo = buildRadiusCircleGeoJson(21.0375, 105.7845, 3, 32)
  const ringCoords = ringGeo.features[0].geometry.coordinates[0]
  assert.equal(ringCoords.length, 33)
  assert.deepEqual(ringCoords[0], ringCoords[32], "Polygon ring must close cleanly")

  assert.equal(resolveRadiusZoom(3), 13.3)
  assert.equal(resolveRadiusZoom(7), 12.1)
  assert.equal(resolveRadiusZoom(10), 11.5)

  apiClient.defaults.adapter = async (config) => {
    recordedCalls.push({ url: config.url, method: config.method, params: config.params })
    return {
      data: { items: [], campuses: [], wards: [], legacyDistricts: [] },
      config,
      status: 200,
      statusText: "OK",
      headers: {},
    }
  }

  await jobDiscoveryApi.getAreaCounts({
    provinceCode: "01",
    level: "legacyDistrict",
    categoryIds: [1, 3],
    workDate: "2026-11-25",
    startTime: "17:30:00",
    endTime: "23:59:59",
  })
  await jobDiscoveryApi.getReferenceAreas({ provinceCode: "01", q: "Cầu Giấy" })

  assert.equal(recordedCalls[0].url, "/job-discovery/area-counts")
  assert.equal(recordedCalls[0].params.level, "legacyDistrict")
  assert.equal(recordedCalls[0].params.categoryIds, "1,3")
  assert.equal(recordedCalls[0].params.workDate, "2026-11-25")
  assert.equal(recordedCalls[0].params.startTime, "17:30:00")
  assert.equal(recordedCalls[0].params.endTime, "23:59:59")
  assert.equal(recordedCalls[1].url, "/job-discovery/reference-areas")
  assert.equal(recordedCalls[1].params.q, "Cầu Giấy")
})

test("Milestone 3: journeysApi.evaluate posts coordinates in body, formats honest single baseline duration, and keeps SHORT_BUFFER distinct from LATE", async () => {
  // 1. Nhãn trạng thái 2 mốc giờ & ngoại lệ
  const onTimeMeta = getJourneyVerdictMeta("ON_TIME_WITH_BUFFER")
  const shortBufMeta = getJourneyVerdictMeta("SHORT_BUFFER")
  const lateMeta = getJourneyVerdictMeta("LATE")
  const noRouteMeta = getJourneyVerdictMeta("NO_ROUTE")
  const unavailMeta = getJourneyVerdictMeta("ROUTE_UNAVAILABLE")
  const limitMeta = getJourneyVerdictMeta("NOT_EVALUATED_LIMIT_REACHED")

  assert.match(onTimeMeta.label, /Đủ dự phòng/)
  assert.match(shortBufMeta.label, /Chưa đủ dự phòng/)
  assert.doesNotMatch(shortBufMeta.label, /Trễ/i, "SHORT_BUFFER không được gắn nhãn Trễ ca")
  assert.match(lateMeta.label, /trễ giờ vào ca/i)
  assert.match(noRouteMeta.label, /Không có tuyến/)
  assert.match(unavailMeta.label, /Chưa tính được/)
  assert.match(limitMeta.label, /40 điểm/)

  // 2. Thời lượng đơn trung thực cho TrackAsia Baseline (KHÔNG bịa khoảng [low, high])
  const baselineText = formatLegTravelSummary(
    {
      status: "OK",
      durationMin: 15,
      durationLowMin: 15,
      durationHighMin: 15,
      distanceMeters: 7163,
      basis: "Baseline",
      basisLabel: BASELINE_ESTIMATE_DISCLAIMER,
      provider: "trackasia",
      calculatedAtUtc: "2026-11-24T10:00:00Z",
      fromCache: false,
    },
    "moto",
  )
  assert.equal(baselineText, "~15 phút xe máy · 7.2 km")
  assert.doesNotMatch(baselineText, /15–\d+/, "Baseline không được tự bịa khoảng giả")

  const noRouteText = formatLegTravelSummary(
    {
      status: "NO_ROUTE",
      durationMin: null,
      distanceMeters: null,
      basis: "Unknown",
      basisLabel: "",
      provider: "trackasia",
      calculatedAtUtc: "2026-11-24T10:00:00Z",
      fromCache: false,
    },
    "walk",
  )
  assert.match(noRouteText, /Không tìm được tuyến phù hợp/)

  assert.equal(normalizeDepartTimeToApi("17:15"), "17:15:00")

  const summary = summarizeJourneyVerdicts([
    { summaryVerdict: "ON_TIME_WITH_BUFFER" },
    { summaryVerdict: "SHORT_BUFFER" },
    { summaryVerdict: "LATE" },
    { summaryVerdict: "NO_ROUTE" },
    { summaryVerdict: "ROUTE_UNAVAILABLE" },
    { summaryVerdict: "NOT_EVALUATED_LIMIT_REACHED" },
  ])
  assert.deepEqual(summary, {
    onTime: 1,
    shortBuffer: 1,
    late: 1,
    noRoute: 1,
    unavailable: 1,
    limitReached: 1,
  })

  // 3. POST /journeys/evaluate gửi tọa độ trong body (không nằm trong URL query)
  apiClient.defaults.adapter = async (config) => {
    recordedCalls.push({ url: config.url, method: config.method, body: JSON.parse(config.data), params: config.params })
    return {
      data: {
        evaluatedAtUtc: "2026-11-24T10:00:00Z",
        travelMode: "moto",
        originLabel: "ĐHQGHN - Cổng Xuân Thủy",
        workDate: "2026-11-25",
        departTime: "17:15",
        bufferMinutes: 10,
        estimateDisclaimer: BASELINE_ESTIMATE_DISCLAIMER,
        results: [],
        budget: {
          maxUniqueMatrixElements: 40,
          uniqueDestinationsRequested: 1,
          uniqueDestinationsEvaluated: 1,
          uniqueDestinationsSkippedByLimit: 0,
          cacheHits: 0,
          providerCalls: 1,
        },
      },
      config,
      status: 200,
      statusText: "OK",
      headers: {},
    }
  }

  await journeysApi.evaluate({
    targets: [{ jobId: 101 }],
    origin: { latitude: 21.0381, longitude: 105.7826, label: "ĐHQGHN - Cổng Xuân Thủy" },
    workDate: "2026-11-25",
    departTime: "17:15:00",
    travelMode: "moto",
    bufferMinutes: 10,
  })

  assert.equal(recordedCalls[0].url, "/journeys/evaluate")
  assert.equal(recordedCalls[0].method, "post")
  assert.equal(recordedCalls[0].params, undefined)
  assert.equal(recordedCalls[0].body.origin.latitude, 21.0381)
  assert.equal(recordedCalls[0].body.travelMode, "moto")
})
