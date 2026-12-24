import { test } from "node:test"
import assert from "node:assert/strict"
import http from "node:http"
import fs from "node:fs"
import path from "node:path"
import { fileURLToPath } from "node:url"
import puppeteer from "puppeteer-core"

const __dirname = path.dirname(fileURLToPath(import.meta.url))
const DIST_DIR = path.resolve(__dirname, "../dist")

const CHROME_CANDIDATES = [
  process.env.CHROME_PATH,
  "C:/Program Files/Google/Chrome/Application/chrome.exe",
  "C:/Program Files (x86)/Google/Chrome/Application/chrome.exe",
  "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
]
const CHROME_PATH = CHROME_CANDIDATES.find((p) => p && fs.existsSync(p))

const MIME_TYPES = {
  ".html": "text/html; charset=utf-8",
  ".js": "application/javascript; charset=utf-8",
  ".mjs": "application/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".svg": "image/svg+xml",
  ".png": "image/png",
  ".jpg": "image/jpeg",
}

function makeJobSummary(id, title, companyName, address, lat, lng, salary = 35000) {
  return {
    id,
    title,
    companyName,
    categoryId: 1,
    categoryName: "F&B",
    address,
    latitude: lat,
    longitude: lng,
    salaryPerHour: salary,
    salaryType: "HOURLY",
    jobType: "SPECIFIC_SHIFT",
    isRemote: false,
    urgent: id % 2 === 0,
    availableShiftsCount: 2,
    isSaved: false,
    isCompanyVerified: true,
    createdAtUtc: "2026-11-24T01:00:00Z",
  }
}

function startStaticAndMockApiServer(apiHandler) {
  return new Promise((resolve) => {
    const server = http.createServer(async (req, res) => {
      const urlObj = new URL(req.url || "/", "http://127.0.0.1")

      if (urlObj.pathname.startsWith("/api/")) {
        let rawBody = ""
        req.on("data", (chunk) => {
          rawBody += chunk
        })
        req.on("end", async () => {
          await apiHandler(req, res, urlObj, rawBody ? JSON.parse(rawBody) : null)
        })
        return
      }

      let filePath = path.join(DIST_DIR, urlObj.pathname === "/" ? "index.html" : urlObj.pathname)
      if (!fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
        filePath = path.join(DIST_DIR, "index.html")
      }
      const ext = path.extname(filePath).toLowerCase()
      res.writeHead(200, { "Content-Type": MIME_TYPES[ext] || "application/octet-stream" })
      fs.createReadStream(filePath).pipe(res)
    })

    server.listen(0, "127.0.0.1", () => {
      const addr = server.address()
      resolve({
        server,
        baseUrl: `http://127.0.0.1:${addr.port}`,
      })
    })
  })
}

async function withHomeMap(run, { webgl = false } = {}) {
  const searches = []
  const counts = []
  const { server, baseUrl } = await startStaticAndMockApiServer(async (_, res, url, body) => {
    const json = (data) => {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify(data))
    }
    if (url.pathname === "/api/job-discovery/search") {
      searches.push(body)
      const job = makeJobSummary(321, "Map job", "Cafe", "Hà Nội", 21.03, 105.78)
      return json({
        mode: "points", appliedScope: { geoMode: body.geoMode, scopeLabel: "Map" },
        totals: { locationCount: 1, jobCount: 1, openShiftCount: 2, openVacancies: 2, remoteJobCount: 0 },
        locations: [], listPage: { items: [job], totalCount: 1, pageNumber: 1, totalPages: 1 },
      })
    }
    if (url.pathname === "/api/job-discovery/area-counts") {
      counts.push(url.searchParams.get("jobType"))
      return json({ items: [] })
    }
    if (url.pathname === "/api/job-discovery/reference-areas") return json({ campuses: [], wards: [], legacyDistricts: [] })
    res.writeHead(404)
    res.end()
  })
  let browser
  try {
    browser = await puppeteer.launch({ executablePath: CHROME_PATH, headless: true,
      args: webgl ? ["--enable-unsafe-swiftshader"] : [] })
    const page = await browser.newPage()
    page.setDefaultTimeout(7000)
    await page.setViewport({ width: 1440, height: 900 })
    if (webgl) {
      // Exercise real MapLibre camera events with offline tiles.
      await page.setRequestInterception(true)
      page.on("request", req => {
        if (req.url().startsWith(baseUrl) || !req.url().startsWith("http")) return req.continue()
        if (req.url().includes("google.com/vt")) return req.respond({
          contentType: "image/png", headers: { "Access-Control-Allow-Origin": "*" },
          body: Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=", "base64"),
        })
        return req.abort()
      })
    } else {
      await page.evaluateOnNewDocument(() => { window.__CJS_FORCE_DISABLE_WEBGL = true })
    }
    await page.goto(baseUrl + "/home", { waitUntil: "domcontentloaded" })
    await page.locator('button[aria-haspopup="dialog"]::-p-text(Xem bản đồ)').click()
    await page.waitForFunction(() => document.querySelector('[data-testid="dialog-list-count"]')?.textContent.includes("1 việc làm"))
    const choose = async (selector, label) => {
      await page.click(selector)
      await page.locator('[role="option"]::-p-text(' + label + ')').click()
    }
    await run({ page, searches, counts, choose })
  } finally {
    await browser?.close()
    server.close()
  }
}

test("Home map: quick filter and drawer send matching job types for jobs and area counts", () =>
  withHomeMap(async ({ page, searches, counts, choose }) => {
    for (const drawer of [false, true]) {
      if (drawer) await page.click('[data-testid="map-dialog-filter-btn"]')
      const selector = drawer ? 'button[aria-label="Chọn hình thức tuyển dụng"]:not([data-testid])' : '[data-testid="map-chip-job-kind-select"]'
      for (const [label, id] of [["Theo ca cụ thể", 1], ["Part-time định kỳ theo tuần", 2], ["Dự án / Freelance", 3]]) {
        const next = Promise.all(["search", "area-counts"].map(endpoint =>
          page.waitForResponse(res => res.url().includes("/job-discovery/" + endpoint))))
        await Promise.all([choose(selector, label), next]).catch(error => {
          throw new Error(`Failed to select ${label} (drawer=${drawer}, counts=${counts})`, { cause: error })
        })
        assert.equal(searches.at(-1).filters.jobType, id)
        assert.equal(counts.at(-1), String(id))
      }
    }
  }))

test("Home map: preserve nationwide and provincial filters after reset, clear wide regions and resume", () =>
  withHomeMap(async ({ page, searches, choose }) => {
    const province = '[data-testid="map-province-select"]'
    const reset = '[data-testid="map-reset-viewport-btn"]'
    const wide = '[data-testid="map-zoom-required"]'
    const move = (size) => page.evaluate((span) => window.__CJS_MAP_TEST_API.triggerViewportMove({
      minLat: 16, minLng: 108, maxLat: 16 + span, maxLng: 108 + span,
    }, false), size)
    const nextSearch = () => page.waitForResponse(res => res.url().endsWith("/job-discovery/search"))
    for (const [name, code] of [["Toàn quốc", undefined], ["Hà Nội", "01"]]) {
      await Promise.all([nextSearch(), choose(province, name)])
      assert.equal(searches.at(-1).filters.provinceCode, code)
      await Promise.all([nextSearch(), move(0.1)])
      assert.equal(searches.at(-1).geoMode, "Viewport")
      const before = searches.length
      await move(5)
      await page.waitForSelector(wide)
      await page.waitForFunction(() => document.querySelector('[data-testid="dialog-list-count"]').textContent.includes("Phóng to"))
      assert.equal(searches.length, before)
      await Promise.all([nextSearch(), move(0.2)])
      await page.waitForSelector(wide, { hidden: true })
      assert.equal(searches.at(-1).viewport.maxLat, 16.2)
      await Promise.all([nextSearch(), page.click(reset)])
      assert.equal(searches.at(-1).geoMode, "AdminArea")
      assert.equal(searches.at(-1).filters.provinceCode, code)
      assert.ok((await page.$eval(province, el => el.textContent)).includes(name))
    }
  }))

test("Home map: moving the map preserves the campus radius until explicit confirmation", () =>
  withHomeMap(async ({ page, searches }) => {
    await page.click('[data-testid="map-chip-campus"]')
    await Promise.all([
      page.waitForResponse(res => res.url().endsWith("/job-discovery/search")),
      page.locator('button::-p-text(ĐH FPT Hà Nội - Hòa Lạc)').click(),
    ])
    assert.equal(searches.at(-1).radiusCenter.radiusKm, 3)
    const before = searches.length
    const searchHere = '[data-testid="map-search-this-area"]'
    await page.evaluate(() => window.__CJS_MAP_TEST_API.triggerViewportMove({
      minLat: 21, minLng: 105.5, maxLat: 21.03, maxLng: 105.54,
    }, false))
    await page.waitForSelector(searchHere)
    await new Promise(resolve => setTimeout(resolve, 650))
    assert.equal(searches.length, before)
    await Promise.all([
      page.waitForResponse(res => res.url().endsWith("/job-discovery/search")),
      page.click(searchHere),
    ])
    assert.equal(searches.at(-1).geoMode, "Viewport")
    assert.equal(searches.at(-1).radiusCenter, null)
  }))

test("Home map: MapLibre zoom buttons update the viewport and respect an active radius", () =>
  withHomeMap(async ({ page, searches }) => {
    const zoom = 'button[aria-label="Phóng to bản đồ"]'
    await page.waitForSelector(".maplibregl-canvas", { visible: true })
    await page.waitForFunction(() => !document.body.innerText.includes("Đang khởi tạo bản đồ"))
    await Promise.all([page.waitForResponse(res => res.url().endsWith("/job-discovery/search")), page.click(zoom)])
    assert.equal(searches.at(-1).geoMode, "Viewport")
    await page.click('[data-testid="map-chip-campus"]')
    await Promise.all([
      page.waitForResponse(res => res.url().endsWith("/job-discovery/search")),
      page.locator('button::-p-text(ĐH FPT Hà Nội - Hòa Lạc)').click(),
    ])
    await new Promise(resolve => setTimeout(resolve, 650))
    await page.click(zoom)
    await page.waitForSelector('[data-testid="map-search-this-area"]', { visible: true })
    assert.equal(searches.at(-1).geoMode, "Radius")
  }, { webgl: true }))

test("Browser E2E: Out-of-order response from Region A arriving AFTER Region B never overwrites Region B pins, totals, or list", async () => {
  assert.ok(CHROME_PATH, "Chrome/Edge executable must exist on test machine")

  const searchLog = []

  const { server, baseUrl } = await startStaticAndMockApiServer(async (req, res, urlObj, body) => {
    if (urlObj.pathname.toLowerCase() === "/api/account/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          id: "rec-test",
          username: "hr_chuaboc",
          fullName: "HR Chùa Bộc",
          email: "hr@chuaboc.test",
          role: "RECRUITER",
          accountStatus: "ACTIVE",
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/categories") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([{ id: 1, name: "F&B" }]))
      return
    }
    if (urlObj.pathname === "/api/jobs/featured") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([]))
      return
    }
    if (urlObj.pathname === "/api/jobs") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ items: [], totalCount: 0, pageNumber: 1, pageSize: 6, totalPages: 1 }))
      return
    }
    if (urlObj.pathname === "/api/job-discovery/search") {
      searchLog.push(body)

      const isViewportB = body?.geoMode === "Viewport" && body?.viewport?.minLat > 21.04
      const isViewportA = body?.geoMode === "Viewport" && !isViewportB

      // Cố ý giữ trễ phản hồi Vùng A 650ms để trả về SAU Vùng B (50ms)
      if (isViewportA) {
        await new Promise((r) => setTimeout(r, 650))
        const jobA = makeJobSummary(101, "Quán Vùng A Trả Muộn", "Coffee A", "Cầu Giấy, Hà Nội", 21.025, 105.79)
        res.writeHead(200, { "Content-Type": "application/json" })
        res.end(
          JSON.stringify({
            mode: "points",
            evaluatedAtUtc: new Date().toISOString(),
            appliedScope: { geoMode: "Viewport", scopeLabel: "Vùng A (Cũ)" },
            totals: { locationCount: 1, jobCount: 1, openShiftCount: 1, openVacancies: 2, remoteJobCount: 0 },
            locations: [
              {
                locationKey: "21.0250:105.7900",
                latitude: 21.025,
                longitude: 105.79,
                label: "Coffee A",
                address: "Cầu Giấy",
                jobCount: 1,
                openShiftCount: 1,
                openVacancies: 2,
                minHourly: 30000,
                primarySalaryDisplay: "30K/giờ",
                primaryJobType: "SpecificShift",
                hasUrgent: false,
                verifiedAny: true,
                previewJobs: [],
              },
            ],
            listPage: { items: [jobA], totalCount: 1, pageNumber: 1, pageSize: 6, totalPages: 1, hasNextPage: false },
          }),
        )
        return
      }

      if (isViewportB) {
        await new Promise((r) => setTimeout(r, 40))
        const jobB1 = makeJobSummary(201, "Trà Sữa Vùng B Chuẩn", "Tea B1", "Tây Hồ, Hà Nội", 21.065, 105.82)
        const jobB2 = makeJobSummary(202, "Bánh Ngọt Vùng B Chuẩn", "Bakery B2", "Tây Hồ, Hà Nội", 21.068, 105.825)
        res.writeHead(200, { "Content-Type": "application/json" })
        res.end(
          JSON.stringify({
            mode: "points",
            evaluatedAtUtc: new Date().toISOString(),
            appliedScope: { geoMode: "Viewport", scopeLabel: "Vùng B (Mới)" },
            totals: { locationCount: 2, jobCount: 2, openShiftCount: 3, openVacancies: 5, remoteJobCount: 1 },
            locations: [
              {
                locationKey: "21.0650:105.8200",
                latitude: 21.065,
                longitude: 105.82,
                label: "Tea B1",
                address: "Tây Hồ",
                jobCount: 1,
                openShiftCount: 2,
                openVacancies: 3,
                minHourly: 35000,
                primarySalaryDisplay: "35K/giờ",
                primaryJobType: "SpecificShift",
                hasUrgent: true,
                verifiedAny: true,
                previewJobs: [],
              },
              {
                locationKey: "21.0680:105.8250",
                latitude: 21.068,
                longitude: 105.825,
                label: "Bakery B2",
                address: "Tây Hồ",
                jobCount: 1,
                openShiftCount: 1,
                openVacancies: 2,
                minHourly: 38000,
                primarySalaryDisplay: "38K/giờ",
                primaryJobType: "SpecificShift",
                hasUrgent: false,
                verifiedAny: true,
                previewJobs: [],
              },
            ],
            listPage: {
              items: [jobB1, jobB2],
              totalCount: 2,
              pageNumber: 1,
              pageSize: 6,
              totalPages: 1,
              hasNextPage: false,
            },
          }),
        )
        return
      }

      // Initial AdminArea load
      const initJob = makeJobSummary(1, "Tin Khởi Đầu", "Init Shop", "Hà Nội", 21.03, 105.8)
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          mode: "points",
          evaluatedAtUtc: new Date().toISOString(),
          appliedScope: { geoMode: "AdminArea", scopeLabel: "Toàn quốc" },
          totals: { locationCount: 1, jobCount: 1, openShiftCount: 1, openVacancies: 2, remoteJobCount: 0 },
          locations: [
            {
              locationKey: "21.0300:105.8000",
              latitude: 21.03,
              longitude: 105.8,
              label: "Init Shop",
              address: "Hà Nội",
              jobCount: 1,
              openShiftCount: 1,
              openVacancies: 2,
              minHourly: 30000,
              primarySalaryDisplay: "30K/giờ",
              primaryJobType: "SpecificShift",
              hasUrgent: false,
              verifiedAny: true,
              previewJobs: [],
            },
          ],
          listPage: { items: [initJob], totalCount: 1, pageNumber: 1, pageSize: 6, totalPages: 1, hasNextPage: false },
        }),
      )
      return
    }

    res.writeHead(404)
    res.end()
  })

  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    args: ["--no-sandbox", "--disable-setuid-sandbox", "--window-size=1440,900"],
  })

  try {
    const page = await browser.newPage()
    await page.setViewport({ width: 1440, height: 900 })
    // Tắt WebGL để test thuần túy luồng dữ liệu + DOM mà không phụ thuộc mạng tải tile ngoài
    await page.evaluateOnNewDocument(() => {
      window.__CJS_FORCE_DISABLE_WEBGL = true
    })

    await page.goto(`${baseUrl}/jobs?view=map`, { waitUntil: "domcontentloaded" })
    await page.waitForSelector('[data-testid="job-map-explorer"]')

    // 1. Kéo tới Vùng A và bấm "Tìm trong khung bản đồ này" (request A bị giữ trễ 650ms)
    await page.evaluate(() => {
      window.__CJS_MAP_TEST_API.triggerViewportMove({
        minLat: 21.01,
        minLng: 105.77,
        maxLat: 21.035,
        maxLng: 105.81,
      })
    })
    await page.waitForSelector('[data-testid="map-search-this-area"]')
    await page.click('[data-testid="map-search-this-area"]')

    // 2. Ngay lập tức (sau 60ms, khi A vẫn đang treo) kéo sang Vùng B và bấm tìm lại (B trả về sau 40ms)
    await new Promise((r) => setTimeout(r, 60))
    await page.evaluate(() => {
      window.__CJS_MAP_TEST_API.triggerViewportMove({
        minLat: 21.05,
        minLng: 105.80,
        maxLat: 21.08,
        maxLng: 105.85,
      })
    })
    await page.waitForSelector('[data-testid="map-search-this-area"]')
    await page.click('[data-testid="map-search-this-area"]')

    // 3. Đợi 900ms để chắc chắn phản hồi muộn của Vùng A đã kết thúc
    await new Promise((r) => setTimeout(r, 900))

    const snapshot = await page.evaluate(() => ({
      scopeText: document.querySelector('[data-testid="map-applied-scope-label"]')?.textContent ?? "",
      totalsText: document.querySelector('[data-testid="map-totals-summary"]')?.textContent ?? "",
      hasCardB1: Boolean(document.querySelector('[data-testid="split-job-card-201"]')),
      hasCardB2: Boolean(document.querySelector('[data-testid="split-job-card-202"]')),
      hasStaleCardA: Boolean(document.querySelector('[data-testid="split-job-card-101"]')),
      hasPinB1: Boolean(document.querySelector('[data-testid="fallback-pin-21.0650:105.8200"]')),
      hasStalePinA: Boolean(document.querySelector('[data-testid="fallback-pin-21.0250:105.7900"]')),
    }))

    assert.match(snapshot.scopeText, /Vùng B \(Mới\)/)
    assert.match(snapshot.totalsText, /2 tin · 2 địa điểm · 5 chỗ trống/)
    assert.equal(snapshot.hasCardB1, true)
    assert.equal(snapshot.hasCardB2, true)
    assert.equal(snapshot.hasStaleCardA, false, "Stale Region A card must NOT overwrite Region B list")
    assert.equal(snapshot.hasPinB1, true)
    assert.equal(snapshot.hasStalePinA, false, "Stale Region A pin must NOT overwrite Region B pins")
  } finally {
    await browser.close()
    server.close()
  }
})

test("Browser E2E: WebGL fallback preserves full region list, pagination (includeMapFeatures=false on Page 2), and multi-job location drawer", async () => {
  assert.ok(CHROME_PATH, "Chrome/Edge executable must exist on test machine")

  const searchPayloads = []
  const locationPayloads = []
  const allJobs = Array.from({ length: 8 }, (_, idx) =>
    makeJobSummary(
      idx + 1,
      `Việc làm kiểm thử #${idx + 1}`,
      idx < 2 ? "Tòa Nhà Xuân Thủy" : `Cơ sở ${idx + 1}`,
      "241 Xuân Thủy, Cầu Giấy, Hà Nội",
      idx < 2 ? 21.0368 : 21.02 + idx * 0.003,
      idx < 2 ? 105.7832 : 105.79 + idx * 0.003,
      32000 + idx * 1000,
    ),
  )

  const { server, baseUrl } = await startStaticAndMockApiServer(async (req, res, urlObj, body) => {
    if (urlObj.pathname.toLowerCase() === "/api/account/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          id: "rec-test",
          username: "hr_chuaboc",
          fullName: "HR Chùa Bộc",
          email: "hr@chuaboc.test",
          role: "RECRUITER",
          accountStatus: "ACTIVE",
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/categories") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([{ id: 1, name: "F&B" }]))
      return
    }
    if (urlObj.pathname === "/api/jobs/featured") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([]))
      return
    }
    if (urlObj.pathname === "/api/jobs") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ items: [], totalCount: 0, pageNumber: 1, pageSize: 6, totalPages: 1 }))
      return
    }
    if (urlObj.pathname === "/api/job-discovery/search") {
      searchPayloads.push(body)
      const page = body?.page ?? 1
      const pageSize = body?.pageSize ?? 6
      const paged = allJobs.slice((page - 1) * pageSize, page * pageSize)

      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          mode: "points",
          evaluatedAtUtc: new Date().toISOString(),
          appliedScope: { geoMode: "AdminArea", scopeLabel: "Thành phố Hà Nội" },
          totals: { locationCount: 7, jobCount: 8, openShiftCount: 16, openVacancies: 20, remoteJobCount: 2 },
          locations: body?.includeMapFeatures
            ? [
                {
                  locationKey: "21.0368:105.7832",
                  latitude: 21.0368,
                  longitude: 105.7832,
                  label: "Tòa Nhà Xuân Thủy (+1)",
                  address: "241 Xuân Thủy, Cầu Giấy, Hà Nội",
                  jobCount: 2,
                  openShiftCount: 4,
                  openVacancies: 5,
                  minHourly: 32000,
                  primarySalaryDisplay: "2 việc · từ 32K/giờ",
                  primaryJobType: "SpecificShift",
                  hasUrgent: true,
                  verifiedAny: true,
                  previewJobs: [],
                },
              ]
            : null,
          listPage: {
            items: paged,
            totalCount: 8,
            pageNumber: page,
            pageSize,
            totalPages: 2,
            hasNextPage: page < 2,
          },
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/job-discovery/location-jobs") {
      locationPayloads.push(body)
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          locationKey: body.locationKey,
          latitude: 21.0368,
          longitude: 105.7832,
          jobCount: 2,
          openShiftCount: 4,
          openVacancies: 5,
          items: allJobs.slice(0, 2),
        }),
      )
      return
    }
    res.writeHead(404)
    res.end()
  })

  const pageErrors = []
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    args: ["--no-sandbox", "--disable-setuid-sandbox", "--window-size=1440,900"],
  })

  try {
    const page = await browser.newPage()
    page.on("pageerror", (err) => pageErrors.push(err.message))
    await page.setViewport({ width: 1440, height: 900 })
    await page.evaluateOnNewDocument(() => {
      window.__CJS_FORCE_DISABLE_WEBGL = true
    })

    await page.goto(`${baseUrl}/jobs?province=01&view=map`, { waitUntil: "domcontentloaded" })
    await page.waitForSelector('[data-testid="map-webgl-fallback"]')
    await page.waitForSelector('[data-testid="split-job-card-1"]')

    // Bấm vào địa điểm có 2 tin trong chế độ dự phòng -> mở ngăn chi tiết đúng 2 tin
    await page.click('[data-testid="fallback-pin-21.0368:105.7832"]')
    await page.waitForSelector('[data-testid="map-location-drawer"]')
    await page.waitForSelector('[data-testid="drawer-job-item-1"]')
    await page.waitForSelector('[data-testid="drawer-job-item-2"]')
    assert.equal(locationPayloads.length, 1)
    assert.equal(locationPayloads[0].filters.provinceCode, "01")

    // Lật sang Trang 2 -> gửi includeMapFeatures = false, vẫn giữ nguyên vùng Thành phố Hà Nội
    await page.click('[data-testid="jobs-next-page"]')
    await page.waitForSelector('[data-testid="split-job-card-7"]')
    await page.waitForSelector('[data-testid="split-job-card-8"]')

    const page2Call = searchPayloads.find((p) => p.page === 2)
    assert.ok(page2Call, "Page 2 search request must be sent")
    assert.equal(page2Call.includeMapFeatures, false, "Page 2 must set includeMapFeatures=false")
    assert.equal(pageErrors.length, 0, `Expected 0 page errors, got: ${pageErrors.join("; ")}`)
  } finally {
    await browser.close()
    server.close()
  }
})

test("Browser E2E Milestone 2: Radius search (3 km -> 7 km), dual admin search (Quận cũ vs Phường mới), and Grid mode consistency", async () => {
  assert.ok(CHROME_PATH, "Chrome/Edge executable must exist on test machine")

  const searchPayloads = []

  const { server, baseUrl } = await startStaticAndMockApiServer(async (req, res, urlObj, body) => {
    if (urlObj.pathname.toLowerCase() === "/api/account/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          id: "rec-test",
          username: "hr_chuaboc",
          fullName: "HR Chùa Bộc",
          email: "hr@chuaboc.test",
          role: "RECRUITER",
          accountStatus: "ACTIVE",
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/categories") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([{ id: 1, name: "F&B" }]))
      return
    }
    if (urlObj.pathname === "/api/jobs/featured") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([]))
      return
    }
    if (urlObj.pathname === "/api/jobs") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ items: [], totalCount: 0, pageNumber: 1, pageSize: 6, totalPages: 1 }))
      return
    }
    if (urlObj.pathname === "/api/job-discovery/reference-areas") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          campuses: [
            {
              id: 1,
              code: "vnu-xuan-thuy",
              universityName: "ĐHQGHN",
              campusName: "144 Xuân Thủy",
              shortLabel: "ĐHQGHN - Cổng Xuân Thủy",
              address: "144 Xuân Thủy, Cầu Giấy",
              provinceCode: "01",
              wardCode: "00166",
              legacyDistrictCode: "005",
              latitude: 21.0375,
              longitude: 105.7845,
            },
          ],
          wards: [
            {
              code: "00166",
              name: "Phường Cầu Giấy",
              provinceCode: "01",
              legacyDistrictNames: ["Quận Cầu Giấy"],
            },
          ],
          legacyDistricts: [
            {
              code: "005",
              name: "Quận Cầu Giấy",
              provinceCode: "01",
              mappedWardCount: 3,
              mappedWardNames: ["Phường Cầu Giấy", "Phường Nghĩa Đô", "Phường Yên Hòa"],
            },
          ],
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/job-discovery/area-counts") {
      const level = urlObj.searchParams.get("level") || "legacyDistrict"
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          level,
          provinceCode: "01",
          evaluatedAtUtc: new Date().toISOString(),
          items:
            level === "legacyDistrict"
              ? [
                  {
                    code: "005",
                    name: "Quận Cầu Giấy",
                    provinceCode: "01",
                    secondaryHint: "Khu vực Quận Cầu Giấy (cũ)",
                    latitude: 21.0368,
                    longitude: 105.7832,
                    jobCount: 9,
                    openShiftCount: 14,
                    openVacancies: 23,
                  },
                ]
              : [
                  {
                    code: "00166",
                    name: "Phường Cầu Giấy",
                    provinceCode: "01",
                    secondaryHint: "Trước đây thuộc Quận Cầu Giấy",
                    latitude: 21.0368,
                    longitude: 105.7832,
                    jobCount: 5,
                    openShiftCount: 8,
                    openVacancies: 13,
                  },
                ],
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/job-discovery/search") {
      searchPayloads.push(body)

      const isRadius = body?.geoMode === "Radius"
      const radKm = body?.radiusCenter?.radiusKm ?? 3
      const legCode = body?.filters?.legacyDistrictCode
      const wardCode = body?.filters?.wardCode
      const forceGrid = body?.forceGridMode === true

      let jobCount = 21
      let scopeLabel = "Thành phố Hà Nội"
      if (isRadius) {
        jobCount = radKm === 3 ? 9 : radKm === 7 ? 19 : 21
        scopeLabel = `Quanh ${body?.radiusCenter?.centerLabel ?? "Trường"} · ${radKm} km`
      } else if (legCode === "005") {
        jobCount = 9
        scopeLabel = "Khu vực Quận Cầu Giấy (tên quen)"
      } else if (wardCode === "00166") {
        jobCount = 5
        scopeLabel = "Phường Cầu Giấy"
      }

      const sampleJobs = Array.from({ length: Math.min(jobCount, 6) }, (_, idx) =>
        makeJobSummary(500 + idx, `Việc Mốc 2 #${idx + 1}`, "Campus Store", "Xuân Thủy, Hà Nội", 21.037, 105.784),
      )

      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          mode: forceGrid ? "grid" : "points",
          evaluatedAtUtc: new Date().toISOString(),
          appliedScope: {
            geoMode: body?.geoMode || "AdminArea",
            scopeLabel,
            legacyDistrictCode: legCode || null,
            wardCode: wardCode || null,
          },
          totals: {
            locationCount: Math.max(1, Math.ceil(jobCount / 2)),
            jobCount,
            openShiftCount: jobCount + 3,
            openVacancies: jobCount * 2,
            remoteJobCount: isRadius ? 0 : 4,
          },
          locations: forceGrid
            ? null
            : [
                {
                  locationKey: "21.0370:105.7840",
                  latitude: 21.037,
                  longitude: 105.784,
                  label: "Campus Store",
                  address: "Xuân Thủy, Hà Nội",
                  jobCount,
                  openShiftCount: jobCount + 3,
                  openVacancies: jobCount * 2,
                  minHourly: 30000,
                  primarySalaryDisplay: `${jobCount} việc · từ 30K/giờ`,
                  primaryJobType: "SpecificShift",
                  hasUrgent: true,
                  verifiedAny: true,
                  hasVerifiedPin: true,
                  distanceKm: isRadius ? 0.12 : null,
                  previewJobs: [],
                },
              ],
          grid: forceGrid
            ? [
                {
                  cellKey: "grid:12:4207:2115",
                  latitude: 21.037,
                  longitude: 105.784,
                  minLat: 21.03,
                  minLng: 105.78,
                  maxLat: 21.045,
                  maxLng: 105.795,
                  jobCount,
                  locationCount: Math.max(1, Math.ceil(jobCount / 2)),
                  openShiftCount: jobCount + 3,
                  openVacancies: jobCount * 2,
                  minHourly: 30000,
                  primarySalaryDisplay: `${jobCount} việc · từ 30K/giờ`,
                  hasUrgent: true,
                },
              ]
            : null,
          listPage: {
            items: sampleJobs,
            totalCount: jobCount,
            pageNumber: 1,
            pageSize: 6,
            totalPages: Math.ceil(jobCount / 6),
            hasNextPage: jobCount > 6,
          },
        }),
      )
      return
    }
    res.writeHead(404)
    res.end()
  })

  const pageErrors = []
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    args: ["--no-sandbox", "--disable-setuid-sandbox", "--window-size=1440,900"],
  })

  try {
    const page = await browser.newPage()
    page.on("pageerror", (err) => pageErrors.push(err.message))
    await page.setViewport({ width: 1440, height: 900 })
    await page.evaluateOnNewDocument(() => {
      window.__CJS_FORCE_DISABLE_WEBGL = true
    })

    await page.goto(`${baseUrl}/jobs?province=01&view=map`, { waitUntil: "domcontentloaded" })
    await page.waitForSelector('[data-testid="job-map-explorer"]')

    // 1. Chuyển sang Quanh Trường / Nhà (3 km mặc định) -> kiểm tra nhãn đường chim bay & số đếm 9 tin
    await page.click('[data-testid="scope-mode-radius"]')
    await page.waitForSelector('[data-testid="map-crow-flies-note"]')
    await page.waitForFunction(
      () => (document.querySelector('[data-testid="map-totals-summary"]')?.textContent ?? "").includes("9 tin"),
    )

    // 2. Đổi bán kính sang 7 km -> kiểm tra request gửi radiusKm=7 và tổng tăng lên 19 tin
    await page.click('[data-testid="map-radius-7"]')
    await page.waitForFunction(
      () => (document.querySelector('[data-testid="map-totals-summary"]')?.textContent ?? "").includes("19 tin"),
    )
    const radius7Call = searchPayloads.find((p) => p.geoMode === "Radius" && p.radiusCenter?.radiusKm === 7)
    assert.ok(radius7Call, "Must send Radius search with radiusKm=7")

    // 3. Quay về Theo khu vực -> chọn Quận Cầu Giấy cũ (9 tin) vs Phường Cầu Giấy mới (5 tin)
    await page.click('[data-testid="scope-mode-admin"]')
    await page.waitForSelector('[data-testid="map-dual-area-input"]')
    await page.focus('[data-testid="map-dual-area-input"]')
    await page.waitForSelector('[data-testid="suggest-legacy-005"]')
    await page.click('[data-testid="suggest-legacy-005"]')
    await page.waitForFunction(
      () => (document.querySelector('[data-testid="map-totals-summary"]')?.textContent ?? "").includes("9 tin"),
    )

    const legacyCall = searchPayloads.find((p) => p.filters?.legacyDistrictCode === "005")
    assert.ok(legacyCall, "Must send legacyDistrictCode=005")
    assert.equal(legacyCall.filters.wardCode, undefined, "legacyDistrictCode must clear wardCode")

    await page.focus('[data-testid="map-dual-area-input"]')
    await page.waitForSelector('[data-testid="suggest-ward-00166"]')
    await page.click('[data-testid="suggest-ward-00166"]')
    await page.waitForFunction(
      () => (document.querySelector('[data-testid="map-totals-summary"]')?.textContent ?? "").includes("5 tin"),
    )

    const wardCall = searchPayloads.find((p) => p.filters?.wardCode === "00166")
    assert.ok(wardCall, "Must send wardCode=00166")
    assert.equal(wardCall.filters.legacyDistrictCode, undefined, "wardCode must clear legacyDistrictCode")

    // 4. Bật chế độ lưới (grid mode) trên trang mới -> hiển thị huy hiệu Lưới mật độ nhưng giữ nguyên 21 tin
    const gridPage = await browser.newPage()
    gridPage.on("pageerror", (err) => pageErrors.push(err.message))
    await gridPage.setViewport({ width: 1440, height: 900 })
    await gridPage.evaluateOnNewDocument(() => {
      window.__CJS_FORCE_DISABLE_WEBGL = true
      window.__CJS_FORCE_GRID_MODE = true
    })
    await gridPage.goto(`${baseUrl}/jobs?province=01&view=map`, { waitUntil: "domcontentloaded" })
    await gridPage.waitForSelector('[data-testid="map-mode-grid-badge"]')
    await gridPage.waitForSelector('[data-testid="fallback-grid-grid:12:4207:2115"]')
    const gridTotals = await gridPage.$eval('[data-testid="map-totals-summary"]', (el) => el.textContent ?? "")
    assert.match(gridTotals, /21 tin/)

    assert.equal(pageErrors.length, 0, `Expected 0 page errors, got: ${pageErrors.join("; ")}`)
  } finally {
    await browser.close()
    server.close()
  }
})

test("Browser E2E P2-4 & P2-6: Shrinking page 2 recovers automatically to page 1, and selecting Nhà/Trọ without address keeps previous results instead of searching around campus", async () => {
  assert.ok(CHROME_PATH, "Chrome/Edge executable must exist on test machine")

  const searchPayloads = []
  let shrunkToFive = false

  const eightJobs = Array.from({ length: 8 }, (_, idx) =>
    makeJobSummary(700 + idx + 1, `Tin phân trang #${idx + 1}`, "Shop Co", "Cầu Giấy, Hà Nội", 21.0368, 105.7832),
  )

  const { server, baseUrl } = await startStaticAndMockApiServer(async (req, res, urlObj, body) => {
    if (urlObj.pathname.toLowerCase() === "/api/account/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          id: "rec-test",
          username: "hr_chuaboc",
          fullName: "HR Chùa Bộc",
          email: "hr@chuaboc.test",
          role: "RECRUITER",
          accountStatus: "ACTIVE",
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/categories") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([{ id: 1, name: "F&B" }]))
      return
    }
    if (urlObj.pathname === "/api/jobs/featured") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([]))
      return
    }
    if (urlObj.pathname === "/api/jobs") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ items: [], totalCount: 0, pageNumber: 1, pageSize: 6, totalPages: 1 }))
      return
    }
    if (urlObj.pathname === "/api/job-discovery/reference-areas") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          campuses: [
            {
              id: 1,
              code: "vnu-xuan-thuy",
              universityName: "ĐHQGHN",
              campusName: "144 Xuân Thủy",
              shortLabel: "ĐHQGHN - Cổng Xuân Thủy",
              address: "144 Xuân Thủy",
              provinceCode: "01",
              latitude: 21.0375,
              longitude: 105.7845,
            },
          ],
          wards: [],
          legacyDistricts: [],
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/job-discovery/area-counts") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ level: "legacyDistrict", provinceCode: "01", evaluatedAtUtc: new Date().toISOString(), items: [] }))
      return
    }
    if (urlObj.pathname === "/api/job-discovery/search") {
      searchPayloads.push(body)
      const page = body?.page ?? 1
      const pageSize = body?.pageSize ?? 6
      const activePool = shrunkToFive ? eightJobs.slice(0, 5) : eightJobs
      const paged = activePool.slice((page - 1) * pageSize, page * pageSize)
      const totalPages = Math.max(1, Math.ceil(activePool.length / pageSize))

      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          mode: "points",
          evaluatedAtUtc: new Date().toISOString(),
          appliedScope: {
            geoMode: body?.geoMode || "AdminArea",
            scopeLabel:
              body?.geoMode === "Radius"
                ? `Quanh ${body?.radiusCenter?.centerLabel ?? "Điểm"} · ${body?.radiusCenter?.radiusKm ?? 3} km`
                : "Thành phố Hà Nội",
          },
          totals: {
            locationCount: 1,
            jobCount: activePool.length,
            openShiftCount: activePool.length,
            openVacancies: activePool.length * 2,
            remoteJobCount: 0,
          },
          locations: body?.includeMapFeatures
            ? [
                {
                  locationKey: "21.0368:105.7832",
                  latitude: 21.0368,
                  longitude: 105.7832,
                  label: "Shop Co",
                  address: "Cầu Giấy, Hà Nội",
                  jobCount: activePool.length,
                  openShiftCount: activePool.length,
                  openVacancies: activePool.length * 2,
                  minHourly: 30000,
                  primarySalaryDisplay: `${activePool.length} việc`,
                  primaryJobType: "SpecificShift",
                  hasUrgent: false,
                  verifiedAny: true,
                  previewJobs: [],
                },
              ]
            : null,
          listPage: {
            items: paged,
            totalCount: activePool.length,
            pageNumber: page,
            pageSize,
            totalPages,
            hasNextPage: page < totalPages,
          },
        }),
      )
      return
    }
    res.writeHead(404)
    res.end()
  })

  const pageErrors = []
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    args: ["--no-sandbox", "--disable-setuid-sandbox", "--window-size=1440,900"],
  })

  try {
    const page = await browser.newPage()
    page.on("pageerror", (err) => pageErrors.push(err.message))
    await page.setViewport({ width: 1440, height: 900 })
    await page.evaluateOnNewDocument(() => {
      window.__CJS_FORCE_DISABLE_WEBGL = true
    })

    // P2-4: Trang 1 nhận 8 tin (2 trang). Dữ liệu co xuống còn 5 tin (1 trang) ngay trước khi bấm Trang 2 ->
    // UI phải tự quay về Trang 1 hiển thị 5 tin chứ KHÔNG rơi vào màn hình rỗng mất nút Trang trước.
    await page.goto(`${baseUrl}/jobs?province=01&view=map`, { waitUntil: "domcontentloaded" })
    await page.waitForSelector('[data-testid="split-job-card-701"]')

    shrunkToFive = true
    await page.click('[data-testid="jobs-next-page"]')

    await page.waitForFunction(
      () => (document.querySelector('[data-testid="map-totals-summary"]')?.textContent ?? "").includes("5 tin"),
    )
    await page.waitForSelector('[data-testid="split-job-card-701"]')
    await page.waitForSelector('[data-testid="split-job-card-705"]')

    // P2-6: Bấm "Quanh Trường / Nhà" rồi chuyển ngay sang "Nhà / Trọ" (chưa đặt tọa độ nhà) ->
    // hiển thị nhắc chọn tâm, KHÔNG gọi API tìm nhầm quanh cổng trường khi đổi bán kính sang 7 km!
    await page.click('[data-testid="scope-mode-radius"]')
    await page.waitForSelector('[data-testid="origin-kind-home"]')
    await page.click('[data-testid="origin-kind-home"]')
    await page.waitForSelector('[data-testid="map-awaiting-origin-prompt"]')

    const callsBeforeRadiusChange = searchPayloads.length
    await page.click('[data-testid="map-radius-7"]')
    await new Promise((r) => setTimeout(r, 250))
    assert.equal(
      searchPayloads.length,
      callsBeforeRadiusChange,
      "Must NOT fire a fallback campus search while Nhà/Trọ has no coordinates yet",
    )

    // Khi đặt tọa độ Nhà/Trọ -> mới thực sự gửi Radius search với originKind='home' và radiusKm=7
    await page.evaluate(() => {
      window.__CJS_MAP_TEST_API.setCustomOrigin(21.0185, 105.8272, "Trọ Chùa Bộc", 7)
    })
    await page.waitForFunction(
      () => (document.querySelector('[data-testid="map-applied-scope-label"]')?.textContent ?? "").includes("Trọ Chùa Bộc"),
    )
    const homeSearchCall = searchPayloads.find(
      (p) => p.geoMode === "Radius" && p.radiusCenter?.originKind === "home" && p.radiusCenter?.radiusKm === 7,
    )
    assert.ok(homeSearchCall, "Radius search must fire with originKind='home' only after home coordinates are set")

    assert.equal(pageErrors.length, 0, `Expected 0 page errors, got: ${pageErrors.join("; ")}`)
  } finally {
    await browser.close()
    server.close()
  }
})

test("Browser E2E P1 (LocationPickerModal + JobForm): Geocode isFallback=true never overwrites Hanoi address with HCMC fallback or allows RecruiterConfirmedPin until a real pin is picked", async () => {
  assert.ok(CHROME_PATH, "Chrome/Edge executable must exist on test machine")

  const geocodeCalls = []

  const { server, baseUrl } = await startStaticAndMockApiServer(async (req, res, urlObj, body) => {
    if (urlObj.pathname.toLowerCase() === "/api/account/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          id: "rec-test",
          username: "hr_chuaboc",
          fullName: "HR Chùa Bộc",
          email: "hr@chuaboc.test",
          role: "RECRUITER",
          accountStatus: "ACTIVE",
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/categories") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([{ id: 1, name: "F&B" }]))
      return
    }
    if (urlObj.pathname === "/api/recruiters/quota") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ normalPostsRemaining: 5, urgentPostsRemaining: 2 }))
      return
    }
    if (urlObj.pathname === "/api/recruiters/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ id: "rec-test", companyName: "Cafe Chùa Bộc", address: "12 Chùa Bộc, Đống Đa, Hà Nội" }))
      return
    }
    if (urlObj.pathname === "/api/notifications" || urlObj.pathname === "/api/notifications/unread-count") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify(urlObj.pathname.endsWith("unread-count") ? { unreadCount: 0 } : { items: [], totalCount: 0 }))
      return
    }
    if (urlObj.pathname === "/api/locations/geocode") {
      const addr = urlObj.searchParams.get("address") || body?.address || ""
      geocodeCalls.push(addr)
      // Giả lập đúng phản hồi backend trả khi thiếu khóa TrackAsia: tọa độ dự phòng Đường Cao Thắng, TP.HCM + isFallback=true
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          latitude: 10.77099,
          longitude: 106.68111,
          inputAddress: addr,
          formattedAddress: "Đường Cao Thắng, Phường 5, Quận 3, Thành phố Hồ Chí Minh",
          isFallback: true,
        }),
      )
      return
    }
    res.writeHead(200, { "Content-Type": "application/json" })
    res.end(JSON.stringify({}))
  })

  const pageErrors = []
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    args: ["--no-sandbox", "--disable-setuid-sandbox", "--window-size=1440,940"],
  })

  try {
    const page = await browser.newPage()
    page.on("pageerror", (err) => pageErrors.push(err.message))
    await page.setViewport({ width: 1440, height: 940 })
    await page.evaluateOnNewDocument(() => {
      window.__CJS_FORCE_DISABLE_WEBGL = true
      localStorage.setItem("cjs_access_token", "fake-recruiter-jwt")
      localStorage.setItem(
        "cjs-state-v1",
        JSON.stringify({
          user: { id: "rec-test", name: "HR Chùa Bộc", email: "hr@chuaboc.test", role: "recruiter" },
          profileOwnerId: "rec-test",
        }),
      )
    })

    await page.goto(`${baseUrl}/r/new`, { waitUntil: "domcontentloaded" })
    await page.waitForSelector('[data-testid="job-form-address-input"]', { timeout: 15000 })

    // === CA 1A: Mở hộp thoại với địa chỉ có sẵn ở Đống Đa, Hà Nội khi geocode trả isFallback=true (Cao Thắng, TP.HCM) ===
    const initialHanoiAddress = "Số 12 Chùa Bộc, Đống Đa, Hà Nội"
    await page.click('[data-testid="job-form-address-input"]')
    await page.type('[data-testid="job-form-address-input"]', initialHanoiAddress)
    await page.click('[data-testid="job-form-open-map-btn"]')
    await page.waitForSelector('[data-testid="location-picker-modal"]')
    await page.waitForSelector('[data-testid="location-picker-error"]')

    const caseASnapshot = await page.evaluate(() => ({
      searchVal: document.querySelector('[data-testid="location-picker-search-input"]')?.value ?? "",
      errorText: document.querySelector('[data-testid="location-picker-error"]')?.textContent ?? "",
      hasSuccess: Boolean(document.querySelector('[data-testid="location-picker-success"]')),
      coordsText: document.querySelector('[data-testid="location-picker-coords"]')?.textContent ?? "",
      confirmDisabled: Boolean(document.querySelector('[data-testid="location-picker-confirm"]')?.disabled),
    }))

    assert.equal(caseASnapshot.searchVal, initialHanoiAddress, "Phải giữ nguyên địa chỉ Hà Nội người dùng nhập, KHÔNG thay thành Cao Thắng TP.HCM")
    assert.doesNotMatch(caseASnapshot.searchVal, /Cao Thắng|Hồ Chí Minh/i)
    assert.equal(caseASnapshot.hasSuccess, false, "Không được báo 'Đã tìm thấy vị trí' khi nhận isFallback=true")
    assert.match(caseASnapshot.errorText, /Chưa định vị được|dự phòng|ghim thật/i)
    assert.match(caseASnapshot.coordsText, /Chưa chọn ghim thật/i)
    assert.doesNotMatch(caseASnapshot.coordsText, /10\.77099|106\.68111/)
    assert.equal(caseASnapshot.confirmDisabled, true, "Phải KHÓA nút 'Xác nhận vị trí' khi chưa có ghim thật")

    // === CA 1B: Nhập trực tiếp một địa chỉ Đống Đa khác trong hộp thoại và bấm 'Tìm vị trí' -> vẫn nhận isFallback=true ===
    const directModalAddress = "Số 82 Chùa Bộc, Đống Đa, Hà Nội"
    await page.click('[data-testid="location-picker-search-input"]')
    await page.keyboard.down("Control")
    await page.keyboard.press("KeyA")
    await page.keyboard.up("Control")
    await page.keyboard.press("Backspace")
    await page.type('[data-testid="location-picker-search-input"]', directModalAddress)
    await page.click('[data-testid="location-picker-search-submit"]')
    await page.waitForSelector('[data-testid="location-picker-error"]')

    const caseBSnapshot = await page.evaluate(() => ({
      searchVal: document.querySelector('[data-testid="location-picker-search-input"]')?.value ?? "",
      hasSuccess: Boolean(document.querySelector('[data-testid="location-picker-success"]')),
      coordsText: document.querySelector('[data-testid="location-picker-coords"]')?.textContent ?? "",
      confirmDisabled: Boolean(document.querySelector('[data-testid="location-picker-confirm"]')?.disabled),
    }))

    assert.equal(caseBSnapshot.searchVal, directModalAddress, "Nhập trực tiếp trong hộp thoại vẫn phải giữ nguyên địa chỉ người dùng nhập")
    assert.equal(caseBSnapshot.hasSuccess, false)
    assert.match(caseBSnapshot.coordsText, /Chưa chọn ghim thật/i)
    assert.equal(caseBSnapshot.confirmDisabled, true, "Nút 'Xác nhận vị trí' vẫn phải khóa sau tìm kiếm trực tiếp trả isFallback=true")
    assert.ok(geocodeCalls.length >= 2, "Cả 2 luồng mở modal và tìm trực tiếp đều đã gọi geocode")

    // === CA 2: Người dùng chọn GHIM THẬT tại Đống Đa (21.0091, 105.8286) -> mở khóa xác nhận và lưu vào JobForm ===
    await page.evaluate(() => {
      window.__CJS_LOCATION_PICKER_TEST_API.pickRealPin(21.0091, 105.8286, "Số 82 Chùa Bộc, Đống Đa, Hà Nội")
    })
    await page.waitForFunction(
      () => document.querySelector('[data-testid="location-picker-confirm"]')?.disabled === false,
    )
    await page.click('[data-testid="location-picker-confirm"]')

    // Modal đóng, JobForm hiển thị thẻ Đã xác thực bản đồ với đúng tọa độ Đống Đa (không phải TP.HCM!)
    await page.waitForSelector('[data-testid="job-form-verified-badge"]')
    const verifiedText = await page.$eval('[data-testid="job-form-verified-badge"]', (el) => el.textContent ?? "")
    const formAddressVal = await page.$eval('[data-testid="job-form-address-input"]', (el) => el.value)

    assert.equal(formAddressVal, directModalAddress)
    assert.match(verifiedText, /Đã xác thực bản đồ/)
    assert.match(verifiedText, /21\.0091/)
    assert.match(verifiedText, /105\.8286/)
    assert.doesNotMatch(verifiedText, /10\.7709/)

    assert.equal(pageErrors.length, 0, `Expected 0 page errors, got: ${pageErrors.join("; ")}`)
  } finally {
    await browser.close()
    server.close()
  }
})

test("Browser E2E P1 & P2 (LocationPickerModal Async Map Clicks): Clicking map while search is pending unlocks confirm immediately, and out-of-order reverseGeocode (Pin B fast, Pin A slow) keeps Pin B address & coordinates", async () => {
  assert.ok(CHROME_PATH, "Chrome/Edge executable must exist on test machine")

  let pendingGeocodeResolved = false

  const { server, baseUrl } = await startStaticAndMockApiServer(async (req, res, urlObj) => {
    if (urlObj.pathname.toLowerCase() === "/api/account/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          id: "rec-test",
          username: "hr_async",
          fullName: "HR Async Test",
          email: "hr@async.test",
          role: "RECRUITER",
          accountStatus: "ACTIVE",
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/categories") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([{ id: 1, name: "F&B" }]))
      return
    }
    if (urlObj.pathname === "/api/recruiters/quota") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ normalPostsRemaining: 5, urgentPostsRemaining: 2 }))
      return
    }
    if (urlObj.pathname === "/api/recruiters/profile") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ id: "rec-test", companyName: "Cafe Async", address: "Hà Nội" }))
      return
    }
    if (urlObj.pathname === "/api/notifications" || urlObj.pathname === "/api/notifications/unread-count") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify(urlObj.pathname.endsWith("unread-count") ? { unreadCount: 0 } : { items: [], totalCount: 0 }))
      return
    }
    if (urlObj.pathname === "/api/locations/geocode") {
      // Giữ request tra cứu địa chỉ ở trạng thái đang chờ (pending 600ms) để tái hiện P2
      await new Promise((r) => setTimeout(r, 600))
      pendingGeocodeResolved = true
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          latitude: 21.0285,
          longitude: 105.8542,
          inputAddress: "Địa chỉ đang chờ",
          formattedAddress: "Địa chỉ trả về muộn sau khi đã bấm bản đồ",
          isFallback: false,
        }),
      )
      return
    }
    res.writeHead(200, { "Content-Type": "application/json" })
    res.end(JSON.stringify({}))
  })

  const pageErrors = []
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    args: [
      "--no-sandbox",
      "--disable-setuid-sandbox",
      "--use-gl=angle",
      "--use-angle=swiftshader",
      "--enable-unsafe-swiftshader",
      "--window-size=1440,940",
    ],
  })

  try {
    const page = await browser.newPage()
    page.on("pageerror", (err) => pageErrors.push(err.message))
    await page.setViewport({ width: 1440, height: 940 })
    await page.evaluateOnNewDocument(() => {
      localStorage.setItem("cjs_access_token", "fake-recruiter-jwt")
      localStorage.setItem(
        "cjs-state-v1",
        JSON.stringify({
          user: { id: "rec-test", name: "HR Async Test", email: "hr@async.test", role: "recruiter" },
          profileOwnerId: "rec-test",
        }),
      )

      // Giả lập phản hồi mạng TrackAsia Reverse Geocode:
      // Lần bấm ghim A (request #1) trả về CHẬM sau 450ms ("Số 241 Xuân Thủy, Cầu Giấy, Hà Nội")
      // Lần bấm ghim B (request #2) trả về NHANH sau 30ms ("Số 12 Chùa Bộc, Đống Đa, Hà Nội")
      window.__reverseGeocodeCallCount = 0
      window.__reverseGeocodeLog = []
      const origFetch = window.fetch.bind(window)
      window.fetch = async (input, init) => {
        const url = typeof input === "string" ? input : input?.url || ""
        if (url.includes("maps.track-asia.com/api/v2/geocode/json")) {
          window.__reverseGeocodeCallCount += 1
          const callOrder = window.__reverseGeocodeCallCount
          const isPinA = callOrder === 2 // Call #1 là lúc test P2; Call #2 là Ghim A; Call #3 là Ghim B
          const delayMs = callOrder === 1 ? 20 : isPinA ? 450 : 30
          const formattedAddress =
            callOrder === 1
              ? "Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội"
              : isPinA
                ? "Số 241 Xuân Thủy, Cầu Giấy, Hà Nội (Ghim A trả về muộn)"
                : "Số 12 Chùa Bộc, Đống Đa, Hà Nội (Ghim B mới nhất)"

          await new Promise((r) => setTimeout(r, delayMs))
          window.__reverseGeocodeLog.push({ callOrder, url, formattedAddress })
          return new Response(
            JSON.stringify({
              status: "OK",
              results: [{ formatted_address: formattedAddress }],
            }),
            { status: 200, headers: { "Content-Type": "application/json" } },
          )
        }
        if (url.includes("maps.track-asia.com")) {
          return new Response(JSON.stringify({ version: 8, sources: {}, layers: [] }), {
            status: 200,
            headers: { "Content-Type": "application/json" },
          })
        }
        return origFetch(input, init)
      }
    })

    await page.goto(`${baseUrl}/r/new`, { waitUntil: "domcontentloaded" })
    await page.waitForSelector('[data-testid="job-form-address-input"]', { timeout: 15000 })

    // Mở LocationPickerModal
    await page.click('[data-testid="job-form-open-map-btn"]')
    await page.waitForSelector('[data-testid="location-picker-modal"]')
    // Chờ MapLibre khởi tạo xong canvas (100ms timer trong LocationPickerModal)
    await new Promise((r) => setTimeout(r, 250))

    // Helper: bấm thật lên canvas MapLibre nếu WebGL hoạt động, hoặc gọi interactive pin handler
    const clickMapPoint = async (offsetX, offsetY, fallbackLat, fallbackLng) => {
      const clickedCanvas = await page.evaluate(
        ({ ox, oy }) => {
          const canvas = document.querySelector('[data-testid="location-picker-modal"] .maplibregl-canvas')
          if (!canvas) return null
          const rect = canvas.getBoundingClientRect()
          if (rect.width < 50 || rect.height < 50) return null
          return { x: rect.left + ox, y: rect.top + oy }
        },
        { ox: offsetX, oy: offsetY },
      )
      if (clickedCanvas) {
        await page.mouse.click(clickedCanvas.x, clickedCanvas.y)
        return "canvas"
      }
      await page.evaluate(
        ({ lat, lng }) => window.__CJS_LOCATION_PICKER_TEST_API.pickRealPin(lat, lng),
        { lat: fallbackLat, lng: fallbackLng },
      )
      return "api"
    }

    // =========================================================================
    // CA P2: Giữ request tra cứu địa chỉ ở trạng thái đang chờ rồi bấm trực tiếp lên bản đồ
    // =========================================================================
    await page.click('[data-testid="location-picker-search-input"]')
    await page.type('[data-testid="location-picker-search-input"]', "Số 99 Đường Đang Treo, Hà Nội")
    await page.click('[data-testid="location-picker-search-submit"]')

    // Xác nhận request đang chờ (loading = true -> nút Tìm vị trí & Xác nhận đều đang khóa)
    const duringPendingBeforeClick = await page.evaluate(() => ({
      submitText: document.querySelector('[data-testid="location-picker-search-submit"]')?.textContent ?? "",
      confirmDisabled: Boolean(document.querySelector('[data-testid="location-picker-confirm"]')?.disabled),
    }))
    assert.match(duringPendingBeforeClick.submitText, /Đang tìm/i)
    assert.equal(duringPendingBeforeClick.confirmDisabled, true)
    assert.equal(pendingGeocodeResolved, false, "Request geocode phải vẫn đang pending khi người dùng bấm bản đồ")

    // Bấm trực tiếp lên bản đồ trong khi request cũ vẫn đang chờ!
    const clickModeP2 = await clickMapPoint(180, 160, 21.0045, 105.8431)

    // Ngay lập tức (trước cả khi request geocode 600ms trả về):
    // Hộp thoại phải báo "Đã cập nhật vị trí ghim" VÀ nút "Xác nhận vị trí" phải ĐƯỢC MỞ KHÓA!
    const immediatelyAfterMapClick = await page.evaluate(() => ({
      successText: document.querySelector('[data-testid="location-picker-success"]')?.textContent ?? "",
      confirmDisabled: Boolean(document.querySelector('[data-testid="location-picker-confirm"]')?.disabled),
      submitDisabled: Boolean(document.querySelector('[data-testid="location-picker-search-submit"]')?.disabled),
    }))
    assert.match(immediatelyAfterMapClick.successText, /Đã cập nhật vị trí ghim/i)
    assert.equal(
      immediatelyAfterMapClick.confirmDisabled,
      false,
      `P2: Nút 'Xác nhận vị trí' phải mở khóa ngay khi bấm bản đồ (mode=${clickModeP2}) dù request cũ đang pending`,
    )
    assert.equal(immediatelyAfterMapClick.submitDisabled, false)

    // Chờ thêm 700ms cho request geocode cũ hoàn tất -> nút Xác nhận vị trí vẫn mở khóa và địa chỉ muộn không ghi đè ghim
    await new Promise((r) => setTimeout(r, 700))
    assert.equal(pendingGeocodeResolved, true)
    const afterOldRequestFinished = await page.evaluate(() => ({
      confirmDisabled: Boolean(document.querySelector('[data-testid="location-picker-confirm"]')?.disabled),
      searchVal: document.querySelector('[data-testid="location-picker-search-input"]')?.value ?? "",
    }))
    assert.equal(
      afterOldRequestFinished.confirmDisabled,
      false,
      "P2: Sau khi request cũ trả về, nút 'Xác nhận vị trí' vẫn phải mở khóa",
    )
    assert.doesNotMatch(afterOldRequestFinished.searchVal, /Địa chỉ trả về muộn/)

    // =========================================================================
    // CA P1: Bấm ghim A rồi bấm ghim B; phản hồi tra địa chỉ của B về trước (30ms), của A về sau (450ms)
    // =========================================================================
    // Bấm ghim A (góc trái trên của bản đồ)
    await clickMapPoint(130, 130, 21.0368, 105.7832)
    const coordsAfterPinA = await page.$eval('[data-testid="location-picker-coords"]', (el) => el.textContent ?? "")
    const pinACoordsOnly = (coordsAfterPinA.split("•")[1] || coordsAfterPinA).trim()

    // 25ms sau, bấm tiếp ghim B (góc phải dưới của bản đồ)
    await new Promise((r) => setTimeout(r, 25))
    await clickMapPoint(360, 260, 21.0091, 105.8286)
    const coordsImmediatelyAtPinB = await page.$eval('[data-testid="location-picker-coords"]', (el) => el.textContent ?? "")
    const pinBCoordsOnly = (coordsImmediatelyAtPinB.split("•")[1] || coordsImmediatelyAtPinB).trim()
    assert.notEqual(pinBCoordsOnly, pinACoordsOnly, "Tọa độ ghim B phải khác tọa độ ghim A")

    // Chờ 650ms để CẢ phản hồi nhanh của B (30ms) VÀ phản hồi chậm của A (450ms) đều đã hoàn tất
    await new Promise((r) => setTimeout(r, 650))

    const p1Snapshot = await page.evaluate(() => ({
      searchVal: document.querySelector('[data-testid="location-picker-search-input"]')?.value ?? "",
      coordsText: document.querySelector('[data-testid="location-picker-coords"]')?.textContent ?? "",
      confirmDisabled: Boolean(document.querySelector('[data-testid="location-picker-confirm"]')?.disabled),
    }))
    const finalCoordsOnly = (p1Snapshot.coordsText.split("•")[1] || p1Snapshot.coordsText).trim()

    assert.equal(
      finalCoordsOnly,
      pinBCoordsOnly,
      "P1: Tọa độ trên hộp thoại phải giữ nguyên là tọa độ của ghim B mới nhất",
    )
    assert.match(
      p1Snapshot.coordsText,
      /Số 12 Chùa Bộc, Đống Đa, Hà Nội \(Ghim B mới nhất\)/,
      "P1: Nhãn địa chỉ dưới chân hộp thoại phải là địa chỉ của ghim B mới nhất",
    )
    assert.equal(
      p1Snapshot.searchVal,
      "Số 12 Chùa Bộc, Đống Đa, Hà Nội (Ghim B mới nhất)",
      "P1: Phản hồi chậm của ghim A không được ghi đè địa chỉ của ghim B mới nhất",
    )
    assert.doesNotMatch(p1Snapshot.searchVal, /Xuân Thủy|Ghim A/i)
    assert.equal(p1Snapshot.confirmDisabled, false)

    // Bấm "Xác nhận vị trí" -> JobForm phải nhận đúng cặp (địa chỉ B + tọa độ B)
    await page.click('[data-testid="location-picker-confirm"]')
    await page.waitForSelector('[data-testid="job-form-verified-badge"]')

    const finalFormState = await page.evaluate(() => ({
      address: document.querySelector('[data-testid="job-form-address-input"]')?.value ?? "",
      badge: document.querySelector('[data-testid="job-form-verified-badge"]')?.textContent ?? "",
    }))

    assert.equal(
      finalFormState.address,
      "Số 12 Chùa Bộc, Đống Đa, Hà Nội (Ghim B mới nhất)",
      "JobForm phải nhận địa chỉ của ghim B",
    )
    assert.doesNotMatch(finalFormState.address, /Xuân Thủy|Ghim A/i)
    assert.match(finalFormState.badge, /Đã xác thực bản đồ/)

    assert.equal(pageErrors.length, 0, `Expected 0 page errors, got: ${pageErrors.join("; ")}`)
  } finally {
    await browser.close()
    server.close()
  }
})

test("Browser E2E Milestones 3 and 4: Single leg, return deadline, selection, comparison and private inputs", async () => {
  assert.ok(CHROME_PATH, "Chrome/Edge executable must exist on test machine")

  const evaluateRequests = []
  const sampleJobs = [
    makeJobSummary(301, "Phục vụ ca tối Xuân Thủy", "Coffee Xuân Thủy", "241 Xuân Thủy, Cầu Giấy, Hà Nội", 21.0368, 105.7832, 32000),
    makeJobSummary(302, "Thu ngân Chùa Bộc (Sát dự phòng)", "Bánh Ngọt Chùa Bộc", "12 Chùa Bộc, Đống Đa, Hà Nội", 21.0091, 105.8286, 35000),
    makeJobSummary(303, "Pha chế Giải Phóng (Trễ ca)", "Trà Sữa Giải Phóng", "Số 1 Giải Phóng, Hai Bà Trưng, Hà Nội", 21.0051, 105.8433, 38000),
    makeJobSummary(304, "Trợ giảng đảo không có tuyến", "Trung tâm Đảo Xanh", "Khu vực không có tuyến, Hà Nội", 21.0285, 105.8542, 40000),
    {
      ...makeJobSummary(305, "Gia sư IELTS T2-T4-T6", "IELTS Cầu Giấy", "68 Dịch Vọng, Cầu Giấy, Hà Nội", 21.0341, 105.7885, 45000),
      jobType: 2,
    },
    makeJobSummary(306, "Nhân viên kho (Chưa tính được)", "Kho Láng Hạ", "100 Láng Hạ, Đống Đa, Hà Nội", 21.0211, 105.8122, 30000),
  ]

  const samplePins = sampleJobs.map((j) => ({
    locationKey: `${j.latitude.toFixed(4)}:${j.longitude.toFixed(4)}`,
    latitude: j.latitude,
    longitude: j.longitude,
    label: j.companyName,
    address: j.address,
    jobCount: 1,
    openShiftCount: 1,
    openVacancies: 2,
    minHourly: j.salaryPerHour,
    primarySalaryDisplay: `${Math.round(j.salaryPerHour / 1000)}K/giờ`,
    primaryJobType: j.jobType,
    hasUrgent: false,
    verifiedAny: true,
    hasVerifiedPin: true,
    previewJobs: [
      {
        jobId: j.id,
        title: j.title,
        companyName: j.companyName,
        jobType: j.jobType,
        urgent: false,
        isCompanyVerified: true,
        salaryAmount: j.salaryPerHour,
        salaryType: "Hourly",
        salaryDisplay: `${Math.round(j.salaryPerHour / 1000)}K/giờ`,
        openShiftCount: 1,
        openVacancies: 2,
      },
    ],
  }))

  const { server, baseUrl } = await startStaticAndMockApiServer(async (req, res, urlObj, body) => {
    if (urlObj.pathname === "/api/categories") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify([{ id: 1, name: "F&B" }]))
      return
    }
    if (urlObj.pathname === "/api/job-discovery/reference-areas") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          campuses: [
            {
              id: 1,
              code: "vnu-xuan-thuy",
              universityName: "Đại học Quốc gia Hà Nội",
              campusName: "Cơ sở 144 Xuân Thủy",
              shortLabel: "ĐHQGHN - Cổng Xuân Thủy",
              address: "144 Xuân Thủy, Cầu Giấy, Hà Nội",
              provinceCode: "01",
              latitude: 21.0381,
              longitude: 105.7826,
            },
          ],
          wards: [],
          legacyDistricts: [],
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/job-discovery/area-counts") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(JSON.stringify({ level: "legacyDistrict", provinceCode: "01", evaluatedAtUtc: new Date().toISOString(), items: [] }))
      return
    }
    if (urlObj.pathname === "/api/job-discovery/search") {
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          mode: "points",
          evaluatedAtUtc: new Date().toISOString(),
          appliedScope: { geoMode: "AdminArea", scopeLabel: "Hà Nội", provinceCode: "01", provinceName: "Hà Nội" },
          totals: { locationCount: samplePins.length, jobCount: sampleJobs.length, openShiftCount: 6, openVacancies: 12, remoteJobCount: 0 },
          locations: body?.includeMapFeatures === false ? null : samplePins,
          grid: null,
          listPage: { items: sampleJobs, totalCount: sampleJobs.length, page: 1, pageSize: 6, totalPages: 1 },
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/job-discovery/location-jobs") {
      const matched = sampleJobs.filter(
        (j) => `${j.latitude.toFixed(4)}:${j.longitude.toFixed(4)}` === body?.locationKey,
      )
      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          locationKey: body?.locationKey,
          latitude: matched[0]?.latitude ?? 21.0341,
          longitude: matched[0]?.longitude ?? 105.7885,
          jobCount: matched.length,
          openShiftCount: matched.length,
          openVacancies: matched.length * 2,
          items: matched,
        }),
      )
      return
    }
    if (urlObj.pathname === "/api/journeys/evaluate") {
      evaluateRequests.push(body)
      const mode = body?.travelMode || "moto"
      const isWalk = mode === "walk"
      const nowIso = new Date().toISOString()
      const disclaimer = "Ước tính thông thường (chưa tính biến động giao thông theo giờ)"

      const results = [
        {
          jobId: 301,
          title: sampleJobs[0].title,
          companyName: sampleJobs[0].companyName,
          address: sampleJobs[0].address,
          jobType: 1,
          locationKey: "21.0368:105.7832",
          latitude: 21.0368,
          longitude: 105.7832,
          summaryVerdict: isWalk ? "SHORT_BUFFER" : "ON_TIME_WITH_BUFFER",
          summaryReason: isWalk
            ? "Dự kiến đến trước ca 5 phút, chưa đủ 10 phút dự phòng."
            : "Dự kiến đến trước ca 30 phút, đủ 10 phút dự phòng.",
          outboundLeg: {
            status: "OK",
            durationMin: isWalk ? 40 : 15,
            durationLowMin: isWalk ? 40 : 15,
            durationHighMin: isWalk ? 40 : 15,
            distanceMeters: 4200,
            basis: "Baseline",
            basisLabel: disclaimer,
            provider: "trackasia",
            calculatedAtUtc: nowIso,
            fromCache: false,
          },
          occurrences: [
            {
              shiftRef: "slot:3011",
              shiftName: "Ca tối (18:00 – 22:00)",
              workDate: body?.workDate || "2026-11-25",
              startTime: "18:00:00",
              endTime: "22:00:00",
              isOvernight: false,
              remainingSlots: 2,
              departAtLocal: "2026-11-25T17:15",
              expectedArrivalLocal: isWalk ? "2026-11-25T17:55" : "2026-11-25T17:30",
              expectedArrivalLowLocal: isWalk ? "2026-11-25T17:55" : "2026-11-25T17:30",
              expectedArrivalHighLocal: isWalk ? "2026-11-25T17:55" : "2026-11-25T17:30",
              desiredArrivalLocal: "2026-11-25T17:50",
              shiftStartLocal: "2026-11-25T18:00",
              verdict: isWalk ? "SHORT_BUFFER" : "ON_TIME_WITH_BUFFER",
              waitMinutes: isWalk ? 5 : 30,
              bufferSlackMinutes: isWalk ? -5 : 20,
              lateMinutes: null,
              reasonText: isWalk
                ? "Dự kiến đến trước ca 5 phút, chưa đủ 10 phút dự phòng."
                : "Dự kiến đến trước ca 30 phút, đủ 10 phút dự phòng.",
              waitNote: isWalk ? "Chờ khoảng 5 phút trước giờ vào ca." : "Chờ khoảng 30 phút trước giờ vào ca.",
            },
          ],
        },
        {
          jobId: 302,
          title: sampleJobs[1].title,
          companyName: sampleJobs[1].companyName,
          address: sampleJobs[1].address,
          jobType: 1,
          locationKey: "21.0091:105.8286",
          latitude: 21.0091,
          longitude: 105.8286,
          summaryVerdict: "SHORT_BUFFER",
          summaryReason: "Dự kiến đến trước ca 5 phút, chưa đủ 10 phút dự phòng.",
          outboundLeg: {
            status: "OK",
            durationMin: 40,
            durationLowMin: 40,
            durationHighMin: 40,
            distanceMeters: 7163,
            basis: "Baseline",
            basisLabel: disclaimer,
            provider: "trackasia",
            calculatedAtUtc: nowIso,
            fromCache: false,
          },
          occurrences: [
            {
              shiftRef: "slot:3021",
              shiftName: "Ca tối (18:00 – 22:00)",
              workDate: body?.workDate || "2026-11-25",
              startTime: "18:00:00",
              endTime: "22:00:00",
              isOvernight: false,
              remainingSlots: 2,
              departAtLocal: "2026-11-25T17:15",
              expectedArrivalLocal: "2026-11-25T17:55",
              desiredArrivalLocal: "2026-11-25T17:50",
              shiftStartLocal: "2026-11-25T18:00",
              verdict: "SHORT_BUFFER",
              waitMinutes: 5,
              bufferSlackMinutes: -5,
              lateMinutes: null,
              reasonText: "Dự kiến đến trước ca 5 phút, chưa đủ 10 phút dự phòng.",
              waitNote: "Chờ khoảng 5 phút trước giờ vào ca.",
            },
          ],
        },
        {
          jobId: 303,
          title: sampleJobs[2].title,
          companyName: sampleJobs[2].companyName,
          address: sampleJobs[2].address,
          jobType: 1,
          locationKey: "21.0051:105.8433",
          latitude: 21.0051,
          longitude: 105.8433,
          summaryVerdict: "LATE",
          summaryReason: "Dự kiến đến sau giờ bắt đầu ca 1 phút.",
          outboundLeg: {
            status: "OK",
            durationMin: 46,
            durationLowMin: 46,
            durationHighMin: 46,
            distanceMeters: 9500,
            basis: "Baseline",
            basisLabel: disclaimer,
            provider: "trackasia",
            calculatedAtUtc: nowIso,
            fromCache: false,
          },
          occurrences: [
            {
              shiftRef: "slot:3031",
              shiftName: "Ca tối (18:00 – 22:00)",
              workDate: body?.workDate || "2026-11-25",
              startTime: "18:00:00",
              endTime: "22:00:00",
              isOvernight: false,
              remainingSlots: 1,
              departAtLocal: "2026-11-25T17:15",
              expectedArrivalLocal: "2026-11-25T18:01",
              desiredArrivalLocal: "2026-11-25T17:50",
              shiftStartLocal: "2026-11-25T18:00",
              verdict: "LATE",
              waitMinutes: null,
              bufferSlackMinutes: -11,
              lateMinutes: 1,
              reasonText: "Dự kiến đến sau giờ bắt đầu ca 1 phút.",
              waitNote: null,
            },
          ],
        },
        {
          jobId: 304,
          title: sampleJobs[3].title,
          companyName: sampleJobs[3].companyName,
          address: sampleJobs[3].address,
          jobType: 1,
          locationKey: "21.0285:105.8542",
          latitude: 21.0285,
          longitude: 105.8542,
          summaryVerdict: "NO_ROUTE",
          summaryReason: "Không tìm được tuyến phù hợp cho phương tiện này.",
          outboundLeg: {
            status: "NO_ROUTE",
            durationMin: null,
            distanceMeters: null,
            basis: "Unknown",
            basisLabel: "Chưa có dữ liệu tuyến đường",
            provider: "trackasia",
            calculatedAtUtc: nowIso,
            qualityReason: "Không tìm được tuyến phù hợp cho phương tiện này.",
            fromCache: false,
          },
          occurrences: [],
        },
        {
          jobId: 305,
          title: sampleJobs[4].title,
          companyName: sampleJobs[4].companyName,
          address: sampleJobs[4].address,
          jobType: 2,
          locationKey: "21.0341:105.7885",
          latitude: 21.0341,
          longitude: 105.7885,
          summaryVerdict: "ON_TIME_WITH_BUFFER",
          summaryReason: "Dự kiến đến trước ca 31 phút, đủ 10 phút dự phòng.",
          outboundLeg: {
            status: "OK",
            durationMin: 14,
            durationLowMin: 14,
            durationHighMin: 14,
            distanceMeters: 3100,
            basis: "Baseline",
            basisLabel: disclaimer,
            provider: "trackasia",
            calculatedAtUtc: nowIso,
            fromCache: false,
          },
          recurringScope: {
            checkedDateFrom: "2026-11-25",
            checkedDateTo: "2026-11-25",
            committedDaysOfWeek: [1, 3, 5],
            committedDayLabels: ["T2", "T4", "T6"],
            evaluatedDaysOfWeek: [3],
            evaluatedDayLabels: ["T4"],
            uncheckedDaysOfWeek: [1, 5],
            uncheckedDayLabels: ["T2", "T6"],
            matchedSessionsCount: 1,
            evaluatedSessionsCount: 1,
            totalWeeklySessionsCount: 3,
            isFullWeeklyScheduleVerified: false,
            scopeNote:
              "Đã xét 1/3 buổi/tuần (ngày 25/11: T4, đạt đủ dự phòng 1/1 buổi). Chưa có dữ liệu giờ đi cho: T2, T6 — chưa đủ căn cứ kết luận phù hợp trọn gói cả nhóm ca.",
          },
          occurrences: [
            {
              shiftRef: "recurring:3051",
              shiftName: "Ca tối T2-T4-T6",
              workDate: body?.workDate || "2026-11-25",
              startTime: "18:00:00",
              endTime: "22:00:00",
              isOvernight: false,
              remainingSlots: 2,
              departAtLocal: "2026-11-25T17:15",
              expectedArrivalLocal: "2026-11-25T17:29",
              desiredArrivalLocal: "2026-11-25T17:50",
              shiftStartLocal: "2026-11-25T18:00",
              verdict: "ON_TIME_WITH_BUFFER",
              waitMinutes: 31,
              bufferSlackMinutes: 21,
              lateMinutes: null,
              reasonText: "Dự kiến đến trước ca 31 phút, đủ 10 phút dự phòng.",
              waitNote: "Chờ khoảng 31 phút trước giờ vào ca.",
            },
          ],
        },
        {
          jobId: 306,
          title: sampleJobs[5].title,
          companyName: sampleJobs[5].companyName,
          address: sampleJobs[5].address,
          jobType: 1,
          locationKey: "21.0211:105.8122",
          latitude: 21.0211,
          longitude: 105.8122,
          summaryVerdict: "ROUTE_UNAVAILABLE",
          summaryReason: "Chưa tính được thời gian di chuyển.",
          outboundLeg: {
            status: "ROUTE_UNAVAILABLE",
            durationMin: null,
            distanceMeters: null,
            basis: "Unknown",
            basisLabel: "Chưa có dữ liệu tuyến đường",
            provider: "trackasia",
            calculatedAtUtc: nowIso,
            qualityReason: "Chưa tính được thời gian di chuyển.",
            fromCache: false,
          },
          occurrences: [],
        },
      ]

      const afterShift = body.afterShift && {
        direction: body.afterShift.direction,
        destinationLabel: body.afterShift.direction === "home-to-school" ? "Trường" : "Nhà/Trọ",
        deadlineMode: body.afterShift.deadlineMode,
        mustArriveByAt: body.afterShift.mustArriveByAt,
        bufferMinutes: body.afterShift.bufferMinutes,
      }
      if (afterShift) {
        for (const item of results) {
          if (item.jobId === 304) {
            Object.assign(item, { jobType: "ProjectDeadline", summaryVerdict: "NOT_SHIFT_BASED", salaryLabel: "3tr/dự án", occurrences: [] })
            continue
          }
          const salary = { 301: 40000, 302: 35000, 303: null, 305: 40000 }[item.jobId]
          const missesDeadline = item.jobId === 302
          const noReturnRoute = item.jobId === 303
          const afterDuration = noReturnRoute ? null : 20
          item.afterShiftLeg = {
            ...results[0].outboundLeg,
            status: noReturnRoute ? "NO_ROUTE" : "OK",
            durationMin: afterDuration, durationLowMin: afterDuration, durationHighMin: afterDuration,
          }
          if (missesDeadline || noReturnRoute) {
            item.summaryVerdict = "ON_TIME_WITH_BUFFER"
          }
          item.salaryLabel = item.jobId === 303 ? "6tr/tháng" : salary == null ? "Thỏa thuận" : `${salary / 1000}K/giờ`
          item.occurrences = item.occurrences.slice(0, 1).map((occurrence) => ({
            ...occurrence,
            verdict: missesDeadline || noReturnRoute ? "ON_TIME_WITH_BUFFER" : occurrence.verdict,
            isOvernight: item.jobId === 301,
            startTime: item.jobId === 301 ? "20:00:00" : occurrence.startTime,
            endTime: item.jobId === 301 ? "00:30:00" : occurrence.endTime,
            comparableHourlySalary: salary ?? null,
            afterShift: {
              shiftEndLocal: "2026-11-28T00:30",
              arrivalLocal: noReturnRoute ? null : missesDeadline ? "2026-11-28T01:05" : "2026-11-28T00:50",
              mustArriveByAt: afterShift.mustArriveByAt,
              deadlineStatus: !afterShift.mustArriveByAt ? "NOT_SET" : noReturnRoute ? "UNKNOWN" : missesDeadline ? "LATE" : "MET",
              deadlineSlackMinutes: noReturnRoute || !afterShift.mustArriveByAt ? null : missesDeadline ? -5 : 10,
              meetsRequiredConstraints: !noReturnRoute && (!missesDeadline || !afterShift.mustArriveByAt || afterShift.deadlineMode === "preferred"),
              totalTravelMinutes: noReturnRoute ? null : 30 + item.jobId - 301,
              extraTravelMinutes: 12,
              extraTravelMeters: 1100,
            },
          }))
          if (item.jobId === 306) {
            const firstJob = results[0]
            const example = firstJob.occurrences[0]
            item.summaryVerdict = firstJob.summaryVerdict
            item.outboundLeg = firstJob.outboundLeg
            item.occurrences = [1, 2, 3].map((index) => ({
              ...example, shiftRef: `slot:306${index}`,
              afterShift: {
                ...example.afterShift,
                meetsRequiredConstraints: index === 3,
                totalTravelMinutes: 40,
              },
            }))
          }
        }
      }

      res.writeHead(200, { "Content-Type": "application/json" })
      res.end(
        JSON.stringify({
          evaluatedAtUtc: nowIso,
          travelMode: mode,
          originLabel: body?.origin?.label || "ĐHQGHN - Cổng Xuân Thủy",
          workDate: body?.workDate || "2026-11-25",
          departTime: (body?.departTime || "17:15:00").slice(0, 5),
          bufferMinutes: body?.bufferMinutes ?? 10,
          estimateDisclaimer: disclaimer,
          results,
          afterShift,
          budget: {
            maxUniqueMatrixElements: 40,
            uniqueDestinationsRequested: 6,
            uniqueDestinationsEvaluated: 6,
            uniqueDestinationsSkippedByLimit: 0,
            cacheHits: 0,
            providerCalls: 1,
          },
        }),
      )
      return
    }
    res.writeHead(200, { "Content-Type": "application/json" })
    res.end(JSON.stringify({ items: [], totalCount: 0 }))
  })

  const pageErrors = []
  const browser = await puppeteer.launch({
    executablePath: CHROME_PATH,
    headless: true,
    args: ["--no-sandbox", "--disable-setuid-sandbox", "--use-gl=angle", "--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--window-size=1440,960"],
  })

  try {
    const page = await browser.newPage()
    page.on("pageerror", (err) => pageErrors.push(err.message))
    await page.setViewport({ width: 1440, height: 960 })
    await page.evaluateOnNewDocument(() => {
      window.__CJS_FORCE_DISABLE_WEBGL = true
    })

    await page.goto(`${baseUrl}/jobs?view=map`, { waitUntil: "domcontentloaded" })
    await page.waitForSelector('[data-testid="journey-planner-toggle"]', { timeout: 15000 })
    await page.waitForSelector('[data-testid="split-job-card-301"]', { timeout: 15000 })

    // Mở thanh Tính giờ tới ca và bấm đánh giá (xe máy, 17:15, dự phòng 10 phút)
    await page.$eval('[data-testid="journey-planner-toggle"]', (el) => el.click())
    await page.waitForSelector('[data-testid="journey-planner-panel"]')
    await page.$eval('[data-testid="journey-evaluate-btn"]', (el) => el.click())
    await page.waitForSelector('[data-testid="journey-result-banner"]')
    await page.waitForSelector('[data-testid="journey-verdict-badge-301"]')

    assert.equal(evaluateRequests.length, 1)
    assert.equal(evaluateRequests[0].travelMode, "moto")
    assert.equal(evaluateRequests[0].bufferMinutes, 10)
    assert.ok(evaluateRequests[0].targets.length >= 6)

    // Bảo vệ quyền riêng tư: tọa độ cá nhân KHÔNG xuất hiện trên URL trình duyệt
    const currentHref = await page.evaluate(() => window.location.href)
    assert.doesNotMatch(currentHref, /21\.0381|105\.7826|origin=/i)

    const uiSnapshot = await page.evaluate(() => ({
      disclaimer: document.querySelector('[data-testid="journey-disclaimer"]')?.textContent ?? "",
      badge301: document.querySelector('[data-testid="journey-verdict-badge-301"]')?.textContent ?? "",
      leg301: document.querySelector('[data-testid="journey-leg-summary-301"]')?.textContent ?? "",
      wait301: document.querySelector('[data-testid="journey-wait-note-301"]')?.textContent ?? "",
      badge302: document.querySelector('[data-testid="journey-verdict-badge-302"]')?.textContent ?? "",
      card302: document.querySelector('[data-testid="journey-verdict-card-302"]')?.textContent ?? "",
      badge303: document.querySelector('[data-testid="journey-verdict-badge-303"]')?.textContent ?? "",
      badge304: document.querySelector('[data-testid="journey-verdict-badge-304"]')?.textContent ?? "",
      scope305: document.querySelector('[data-testid="journey-recurring-scope-305"]')?.textContent ?? "",
      badge306: document.querySelector('[data-testid="journey-verdict-badge-306"]')?.textContent ?? "",
    }))

    assert.match(uiSnapshot.disclaimer, /Ước tính thông thường \(chưa tính biến động giao thông theo giờ\)/)
    assert.match(uiSnapshot.badge301, /Đủ dự phòng/)
    assert.match(uiSnapshot.leg301, /~15 phút xe máy/)
    assert.match(uiSnapshot.wait301, /Chờ khoảng 30 phút/)
    assert.match(uiSnapshot.badge302, /Chưa đủ dự phòng/)
    assert.doesNotMatch(uiSnapshot.card302, /Trễ/i, "SHORT_BUFFER trên UI không được hiển thị 'Trễ'")
    assert.match(uiSnapshot.badge303, /Dự kiến trễ giờ vào ca/)
    assert.match(uiSnapshot.badge304, /Không có tuyến/)
    assert.match(uiSnapshot.scope305, /1\/3 buổi\/tuần/)
    assert.match(uiSnapshot.scope305, /T2, T6/)
    assert.match(uiSnapshot.badge306, /Chưa tính được/)

    // P2: Đổi phương tiện sang Đi bộ -> phải hiện cảnh báo thông số đã đổi (stale) VÀ ẨN NGAY kết luận cũ trên thẻ việc
    await page.$eval('[data-testid="journey-mode-walk"]', (el) => el.click())
    await page.waitForSelector('[data-testid="journey-stale-banner"]')

    const whileStaleBeforeRecalculate = await page.evaluate(() => ({
      hasBadge301: Boolean(document.querySelector('[data-testid="journey-verdict-badge-301"]')),
      hasCard301: Boolean(document.querySelector('[data-testid="journey-verdict-card-301"]')),
      hasSummaryPills: Boolean(document.querySelector('[data-testid="journey-summary-pills"]')),
    }))
    assert.equal(
      whileStaleBeforeRecalculate.hasBadge301,
      false,
      "P2: Khi vừa đổi sang Đi bộ, không được giữ badge 'Đủ dự phòng' cũ của Xe máy trên thẻ việc",
    )
    assert.equal(whileStaleBeforeRecalculate.hasCard301, false)
    assert.equal(whileStaleBeforeRecalculate.hasSummaryPills, false)

    // Bấm Tính lại -> cập nhật kết quả walk mới lên thẻ việc
    await page.$eval('[data-testid="journey-evaluate-btn"]', (el) => el.click())
    await page.waitForFunction(
      () => document.querySelector('[data-testid="journey-verdict-badge-301"]')?.getAttribute("data-verdict") === "SHORT_BUFFER",
    )
    assert.equal(evaluateRequests.length, 2)
    assert.equal(evaluateRequests[1].travelMode, "walk")

    // Mở ghim Job 305 -> kiểm tra ngăn chi tiết ghim hiển thị đầy đủ JourneyVerdictCard & RecurringScope
    await page.evaluate(() => window.__CJS_MAP_TEST_API.selectLocationPin("21.0341:105.7885"))
    await page.waitForSelector('[data-testid="drawer-job-item-305"]')
    const drawerScopeText = await page.$eval(
      '[data-testid="drawer-job-item-305"] [data-testid="journey-recurring-scope-305"]',
      (el) => el.textContent ?? "",
    )
    assert.match(drawerScopeText, /T2, T6/)

    const mapPage = await browser.newPage()
    mapPage.on("pageerror", (err) => pageErrors.push(err.message))
    await mapPage.setViewport({ width: 1440, height: 960 })
    const journeyUrls = []
    await mapPage.setRequestInterception(true)
    mapPage.on("request", (req) => {
      const url = new URL(req.url())
      if (url.pathname === "/api/journeys/evaluate") journeyUrls.push({ method: req.method(), url })
      if (url.hostname === "maps.track-asia.com") {
        if (url.pathname.includes("/styles/")) {
          return req.respond({
            contentType: "application/json",
            headers: { "access-control-allow-origin": "*" },
            body: JSON.stringify({
              version: 8, sources: {}, glyphs: `${baseUrl}/glyphs/{fontstack}/{range}.pbf`,
              layers: [{ id: "base", type: "background", paint: { "background-color": "#f0f5fd" } }],
            }),
          })
        }
      }
      if (url.pathname.startsWith("/glyphs/")) return req.respond({ contentType: "application/x-protobuf", body: Buffer.alloc(0) })
      return req.continue()
    })
    await mapPage.goto(`${baseUrl}/jobs?view=map`, { waitUntil: "domcontentloaded" })
    await mapPage.waitForSelector('[data-testid="split-job-card-301"]')
    await mapPage.$eval('[data-testid="journey-planner-toggle"]', (el) => el.click())
    await mapPage.waitForSelector(".maplibregl-ctrl-zoom-in")
    const canvas = await mapPage.waitForSelector('[data-testid="job-map-explorer"] .maplibregl-canvas')
    async function clickMap(fraction) {
      await canvas.scrollIntoView()
      const box = await canvas.boundingBox()
      assert.ok(box && box.height > 80)
      await mapPage.mouse.click(box.x + box.width * fraction, box.y + box.height * 0.54)
    }
    const originSelector = '[data-testid="journey-origin-select"]'
    await mapPage.click('[data-testid="journey-pick-origin-map-btn"]')
    await clickMap(0.43)
    await mapPage.waitForFunction((selector) => document.querySelector(selector)?.value === "__custom__", {}, originSelector)
    await mapPage.$eval('[data-testid="journey-after-toggle"]', (el) => el.click())
    assert.equal(await mapPage.$eval(originSelector, (el) => el.value), "__custom__")
    await mapPage.click('[data-testid="journey-reverse"]')
    await mapPage.$eval('[data-testid="journey-after-toggle"]', (el) => el.click())
    assert.equal(await mapPage.$eval(originSelector, (el) => el.value), "__custom__")
    await mapPage.waitForSelector('[data-testid="journey-evaluate-btn"]:enabled')
    await mapPage.$eval('[data-testid="journey-after-toggle"]', (el) => el.click())
    await mapPage.waitForSelector('[data-testid="journey-pick-destination"]:enabled', { timeout: 15000 })
    await mapPage.click('[data-testid="journey-pick-destination"]')
    await clickMap(0.69)
    await mapPage.waitForSelector('[data-testid="journey-evaluate-btn"]:enabled')

    const setFormDate = (selector, value) => mapPage.$eval(selector, (input, next) => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set.call(input, next)
      input.dispatchEvent(new Event("input", { bubbles: true }))
      input.dispatchEvent(new Event("change", { bubbles: true }))
    }, value)
    await setFormDate('[data-testid="journey-work-date"]', "2026-11-27")
    await setFormDate('[data-testid="journey-after-deadline"]', "2026-11-28T01:00")
    await mapPage.click('[data-testid="journey-evaluate-btn"]')
    await mapPage.waitForSelector('[data-testid="journey-open-compare"]')
    assert.equal(evaluateRequests.at(-1).afterShift.mustArriveByAt, "2026-11-28T01:00")
    assert.equal(evaluateRequests.at(-1).afterShift.direction, "school-to-home")
    assert.equal(evaluateRequests.at(-1).afterShift.deadlineMode, "required")
    await mapPage.waitForSelector('[data-testid="split-job-card-302"] [data-testid="journey-verdict-badge-302"]')
    assert.match(await mapPage.$eval('[data-testid="split-job-card-302"] [data-testid="journey-verdict-badge-302"]', (el) => el.textContent),
      /Không đạt mốc bắt buộc/)
    assert.match(await mapPage.$eval('[data-testid="split-job-card-303"] [data-testid="journey-verdict-badge-303"]', (el) => el.textContent),
      /Không có tuyến sau ca/)
    assert.match(await mapPage.$eval('[data-testid="split-job-card-305"] [data-testid="journey-verdict-badge-305"]', (el) => el.textContent),
      /Đánh giá từng buổi định kỳ/)
    assert.equal(await mapPage.$$eval('[data-testid="split-job-card-306"] [data-testid^="journey-occ-306-"]',
      (items) => items[0].dataset.testid), "journey-occ-306-slot:3063")

    const ranked = '[data-testid="journey-ranked-shift"]'
    await mapPage.click('[data-testid="journey-ranked-list-toggle"]')
    await mapPage.click('[data-testid="journey-required-filter"]')
    assert.deepEqual(await mapPage.$$eval(ranked, (items) => items.map((item) => item.dataset.jobId)), ["301", "305", "306"])
    await mapPage.click('[data-testid="journey-required-filter"]')
    assert.equal(await mapPage.$$(ranked).then((items) => items.length), 7)
    assert.equal(await mapPage.$(`${ranked}[data-job-id="304"]`), null)
    await mapPage.evaluate(() => window.__CJS_MAP_TEST_API.selectLocationPin("21.0368:105.7832"))
    await mapPage.waitForSelector('[data-testid="map-location-drawer"]')
    await mapPage.click(`${ranked}[data-job-id="301"] button`)
    await mapPage.waitForSelector('[data-testid="journey-link-disclaimer"]')
    assert.equal(await mapPage.$('[data-testid="map-location-drawer"]'), null)
    assert.deepEqual(await mapPage.$$eval("[data-journey-point]", (items) => items.map((item) => item.textContent)), ["A", "Việc", "B"])
    assert.ok(await mapPage.evaluate(() => {
      const note = document.querySelector('[data-testid="journey-link-disclaimer"]')
      const chips = document.querySelector('[aria-label="Địa điểm tuyển dụng nổi bật trên bản đồ"]')
      return note && chips && note.getBoundingClientRect().bottom < chips.getBoundingClientRect().top
    }))
    await mapPage.click('[data-testid="journey-hide-link"]')
    await mapPage.waitForSelector('[data-testid="journey-link-disclaimer"]', { hidden: true })
    assert.equal(await mapPage.$$eval("[data-journey-point]", (items) => items.length), 0)
    for (const id of [301, 302, 303]) await mapPage.click(`${ranked}[data-job-id="${id}"] input`)
    assert.ok(await mapPage.$eval(`${ranked}[data-job-id="305"] input`, (input) => input.disabled))
    await mapPage.click('[data-testid="journey-open-compare"]')
    const compare = '[data-testid="journey-compare-drawer"][open]'
    await mapPage.waitForSelector(compare)
    assert.equal(await mapPage.$$eval(`${compare} [data-testid="journey-compared-shift"]`, (items) => items.length), 3)
    const contents = await mapPage.$eval(compare, (item) => item.textContent)
    assert.match(contents, /00:50 · 28\/11/)
    assert.match(contents, /Lương cao nhất/)
    assert.match(contents, /6tr\/tháng/)
    assert.match(contents, /40K\/giờ\s*Lương cao nhất/)
    await mapPage.keyboard.press("Escape")
    await mapPage.waitForSelector(compare, { hidden: true })
    await mapPage.click(`${ranked}[data-job-id="302"] input`)
    await mapPage.click(`${ranked}[data-job-id="305"] input`)
    await mapPage.click('[data-testid="journey-open-compare"]')
    await mapPage.waitForSelector(compare)
    assert.doesNotMatch(await mapPage.$eval(compare, (item) => item.textContent), /Lương cao nhất/)
    await mapPage.keyboard.press("Escape")
    await mapPage.waitForSelector(compare, { hidden: true })

    await mapPage.select('[data-testid="journey-deadline-mode"]', "preferred")
    await mapPage.waitForSelector('[data-testid="journey-stale-banner"]')
    assert.equal(await mapPage.$('[data-testid="journey-link-disclaimer"]'), null)
    await mapPage.click('[data-testid="journey-evaluate-btn"]')
    await mapPage.waitForSelector('[data-testid="journey-open-compare"]')
    await mapPage.click('[data-testid="journey-ranked-list-toggle"]')
    await mapPage.click('[data-testid="journey-required-filter"]')
    assert.deepEqual(await mapPage.$$eval(ranked, (items) => items.map((item) => item.dataset.jobId)), ["301", "302", "305", "306"])

    const firstDirection = evaluateRequests.at(-1)
    await mapPage.click('[data-testid="journey-reverse"]')
    assert.match(await mapPage.$eval('[data-testid="journey-direction"]', (item) => item.textContent), /Nhà\/Trọ → Việc → Trường/)
    assert.equal(await mapPage.$eval('[data-testid="journey-after-deadline"]', (input) => input.value), "")
    await mapPage.click('[data-testid="journey-evaluate-btn"]')
    await mapPage.waitForSelector('[data-testid="journey-open-compare"]')
    const reverse = evaluateRequests.at(-1)
    assert.equal(reverse.afterShift.direction, "home-to-school")
    assert.equal(reverse.origin.latitude, firstDirection.afterShift.destination.latitude)
    assert.equal(reverse.afterShift.destination.longitude, firstDirection.origin.longitude)
    assert.equal(journeyUrls.length, 3)
    assert.ok(journeyUrls.every(({ method, url }) => method === "POST" && url.pathname === "/api/journeys/evaluate" && url.search === ""))
    const privateLongitude = String(firstDirection.afterShift.destination.longitude)
    assert.ok(!mapPage.url().includes(privateLongitude))
    const browserStorage = await mapPage.evaluate(() => JSON.stringify([localStorage, sessionStorage]))
    assert.ok(!browserStorage.includes(privateLongitude))
    await mapPage.close()

    assert.equal(pageErrors.length, 0, `Expected 0 page errors, got: ${pageErrors.join("; ")}`)
  } finally {
    await browser.close()
    server.close()
  }
})
