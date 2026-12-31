import { beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"
import axios, { AxiosError } from "axios"

// Exercise the real store and API adapter without a server or database.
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

const user = (id) => ({ id, role: "seeker", name: id, email: id + "@example.test", phone: "", school: "", major: "", year: "" })
const values = new Map([
  ["cjs_access_token", "test-token"],
  ["cjs-state-v1", JSON.stringify({ user: user("legacy"), profile: { intro: "another account's cached introduction", exps: [{ id: 1 }] } })],
])
globalThis.localStorage = {
  getItem: (key) => values.get(key) ?? null,
  setItem: (key, value) => values.set(key, String(value)),
  removeItem: (key) => values.delete(key),
}
globalThis.window = Object.assign(new EventTarget(), { location: { hash: "" } })
const { actions, update } = await import("../src/store.ts")
const { apiClient } = await import("../src/api/client.ts")
const { jobSeekersApi } = await import("../src/api/jobSeekers.ts")
const { workExperiencesApi, normalizeEmploymentType } = await import("../src/api/workExperiences.ts")
const {
  applicationsApi,
  canWithdrawApplication,
  formatStatusReasonVi,
  getApplicationErrorMessage,
  isCvNotFoundError,
  isJobNotFoundError,
  isTerminalApplicationStatus,
  mapApplicationStatusToQueryParam,
  normalizeApplicationStatus,
} = await import("../src/api/applications.ts")
const {
  evaluateLiveOfferWindow,
  getOfferErrorCode,
  getOfferErrorMessage,
  isConflictImpactAcknowledged,
  isOfferImpactChangedError,
  offersApi,
} = await import("../src/api/offers.ts")
function snapshot(updateState = update) {
  let result
  updateState((s) => { result = s; return s })
  return result
}
const legacyProfile = snapshot().profile
let calls = []
function response(config, data, status = 200) {
  const result = { config, data, status, statusText: String(status), headers: {} }
  if (status >= 400) throw new AxiosError("HTTP " + status, undefined, config, undefined, result)
  return result
}
function adapter(handle = (config) => response(config, { items: [], availableGridSlots: [], weeklySchedule: [], specificBusyDates: [] })) {
  const run = async (config) => { calls.push(config); return handle(config) }
  apiClient.defaults.adapter = run
  axios.defaults.adapter = run
}

const experience = (id = 1) => ({ id, role: "Barista", organization: "Cafe", employmentType: 1,
  startDate: "2025-01-01", endDate: null, isCurrent: true, recurringShift: null, description: null,
  version: "11111111-1111-1111-1111-111111111111", evidence: [{ id: 7, originalFileName: "proof.png", contentType: "image/png", uploadedAtUtc: "2026-11-10T00:00:00Z", storageReference: "private" }] })
test("04.05 — fetches all pages and normalizes every employment type", async () => {
  adapter(config => response(config, { items: [experience(config.params.pageNumber)], hasNextPage: config.params.pageNumber === 1 }))
  const items = await workExperiencesApi.list()
  assert.equal(items.length, 2); assert.equal(items[0].employmentType, "PART_TIME")
  assert.deepEqual(calls.map(c => c.params), [{ pageNumber: 1, pageSize: 100 }, { pageNumber: 2, pageSize: 100 }])
  assert.equal(items[0].evidence[0].storageReference, undefined)
  for (const [raw, expected] of [[0,"FULL_TIME"],["PartTime","PART_TIME"],["INTERNSHIP","INTERNSHIP"],[3,"VOLUNTEER"],["Other","OTHER"]]) assert.equal(normalizeEmploymentType(raw), expected)
  assert.throws(() => normalizeEmploymentType("unknown"))
})
test("04.05 — writes whitelist fields, normalizes current end date and sends update version", async () => {
  adapter(config => response(config, experience()))
  const payload = { ...experience(), role: " Barista ", organization: " Cafe ", endDate: "2025-02-01", recurringShift: " Weekends ", userId: "forged" }
  await workExperiencesApi.create(payload)
  assert.deepEqual(JSON.parse(calls[0].data), { role: "Barista", organization: "Cafe", employmentType: 1, startDate: "2025-01-01", endDate: null, isCurrent: true, recurringShift: "Weekends", description: null })
  await workExperiencesApi.update(1, payload, "latest-version")
  assert.equal(JSON.parse(calls[1].data).version, "latest-version")
})
test("04.05 — evidence uploads are multipart with version; deletes use version query", async () => {
  adapter(config => response(config, experience()))
  const file = new File(["png"], "proof.png", { type: "image/png" })
  await workExperiencesApi.upload(1, file, "v2")
  assert(calls[0].data instanceof FormData); assert.equal(calls[0].data.get("version"), "v2"); assert.equal(calls[0].data.get("file").name, "proof.png")
  await workExperiencesApi.removeEvidence(1, 7, "v3"); await workExperiencesApi.remove(1, "v4")
  assert.equal(calls[1].url, "/job-seekers/me/profile/work-experiences/1/evidence/7"); assert.deepEqual(calls[1].params, { version: "v3" }); assert.deepEqual(calls[2].params, { version: "v4" })
})
test("04.05 — signed image access is fetched afresh and scoped to application", async () => {
  adapter(config => response(config, { accessUrl: "https://example.test/signed", expiresAtUtc: "2099-01-01T00:00:00Z" }))
  await workExperiencesApi.access(1, 7); await workExperiencesApi.access(1, 7); await workExperiencesApi.candidateAccess(10, 20, 1, 7)
  assert.equal(calls.length, 3); assert.equal(calls[2].url, "/jobs/10/applications/20/work-experiences/1/evidence/7/access")
})
test("04.05 — workspace and preview expose evidence metadata without storage references", async () => {
  adapter(config => response(config, { jobSeekerId: "a", workExperiences: [experience()] }))
  const workspace = await jobSeekersApi.getMyProfile(); const preview = await jobSeekersApi.getMyPublicProfilePreview()
  assert.equal(workspace.workExperiences[0].version, experience().version); assert.equal(preview.workExperiences[0].version, undefined)
  assert.equal(preview.workExperiences[0].evidence[0].storageReference, undefined)
})
test("04.05 — malformed pages and server failures reject rather than becoming empty experience", async () => {
  adapter(config => response(config, { items: [], hasNextPage: true })); await assert.rejects(workExperiencesApi.list())
  adapter(config => response(config, {}, 500)); await assert.rejects(workExperiencesApi.list())
})
test("04.05 — retiring a session before dispatch cancels the write instead of attaching B's token", async () => {
  adapter(config => response(config, experience()))
  const pending = workExperiencesApi.create(experience())
  values.set("cjs_access_token", "token-b")
  await assert.rejects(pending, error => axios.isCancel(error)); assert.equal(calls.length, 0)
})
test("04.05 — an old 401 cannot refresh or retry the write as a new account", async () => {
  let release, reached
  const started = new Promise(resolve => { reached = resolve })
  adapter(async config => { reached(); await new Promise(resolve => { release = resolve }); return response(config, {}, 401) })
  const pending = workExperiencesApi.create(experience()); await started
  values.set("cjs_access_token", "token-b"); release()
  await assert.rejects(pending, error => axios.isCancel(error)); assert.equal(calls.length, 1); assert.equal(values.get("cjs_access_token"), "token-b")
})
test("04.05 — an in-flight refresh cannot replace the new account's token", async () => {
  let release, reached; const started = new Promise(resolve => { reached = resolve })
  apiClient.defaults.adapter = async config => { calls.push(config); return response(config, {}, 401) }
  axios.defaults.adapter = async config => { reached(); await new Promise(resolve => { release = resolve }); return response(config, { accessToken: "refreshed-a" }) }
  const pending = workExperiencesApi.create(experience()); await started
  values.set("cjs_access_token", "token-b"); release()
  await assert.rejects(pending, error => axios.isCancel(error)); assert.equal(values.get("cjs_access_token"), "token-b"); assert.equal(calls.length, 1)
})
test("04.05 — normal refresh retries within the same session and continues pagination", async () => {
  let first = true
  apiClient.defaults.adapter = async config => {
    calls.push(config)
    if (first) { first = false; return response(config, {}, 401) }
    return response(config, { items: [experience(config.params.pageNumber)], hasNextPage: config.params.pageNumber === 1 })
  }
  axios.defaults.adapter = async config => response(config, { accessToken: "refreshed-a" })
  assert.equal((await workExperiencesApi.list()).length, 2)
  assert.equal(calls.at(-1).headers.Authorization, "Bearer refreshed-a")
})
test("04.05 — B's write cannot join A's refresh queue or receive A's refreshed token", async () => {
  let release, reached; const started = new Promise(resolve => { reached = resolve })
  apiClient.defaults.adapter = async config => { calls.push(config); return response(config, {}, 401) }
  axios.defaults.adapter = async config => { reached(); await new Promise(resolve => { release = resolve }); return response(config, { accessToken: "refreshed-a" }) }
  const oldRead = apiClient.get("/job-seekers/me/profile"); await started
  values.set("cjs_access_token", "token-b")
  await assert.rejects(workExperiencesApi.create(experience()), error => axios.isCancel(error))
  release(); await assert.rejects(oldRead, error => axios.isCancel(error))
  assert.equal(values.get("cjs_access_token"), "token-b"); assert.equal(calls.filter(c => c.method === "post").length, 1)
})
test("04.05 — a late old 401 can reuse a completed refresh for the same session", async () => {
  let release, reached; const started = new Promise(resolve => { reached = resolve })
  apiClient.defaults.adapter = async config => {
    calls.push(config)
    if (config.url.endsWith('/7/access') && !config._retry) { reached(); await new Promise(resolve => { release = resolve }); return response(config, {}, 401) }
    if (config.url.endsWith('/8/access') && !config._retry) return response(config, {}, 401)
    return response(config, { accessUrl: 'https://example.test/signed', expiresAtUtc: '2099-01-01T00:00:00Z' })
  }
  axios.defaults.adapter = async config => response(config, { accessToken: 'fresh-late-a' })
  const late = workExperiencesApi.access(1, 7); await started
  await workExperiencesApi.access(1, 8); release()
  assert.equal((await late).accessUrl, 'https://example.test/signed')
  assert.equal(calls.at(-1).headers.Authorization, 'Bearer fresh-late-a')
})

test("notifications are cleared on account switch and a late response cannot restore the previous inbox", async () => {
  update((s) => ({ ...s, notifs: [{ id: 1, title: "Private A", body: "A only", read: false }] }))
  const releases = []
  let requested
  const started = new Promise(resolve => { requested = resolve })
  adapter(async config => {
    if (config.url.endsWith("/unread-count")) return response(config, { unreadCount: 1 })
    requested()
    return new Promise(resolve => { releases.push(() => resolve(response(config, { items: [
      { id: 1, title: "Private A", content: "A only", isRead: false, notificationType: "SYSTEM", createdAtUtc: "2026-11-10T08:00:00Z" },
    ], totalCount: 1 }))) })
  })
  const fetch = actions.fetchNotifications()
  await started
  values.set("cjs_access_token", "token-b")
  update(s => ({ ...s, user: user("b") }))
  assert.deepEqual(snapshot().notifs, [])
  releases.forEach(release => release())
  await fetch
  assert.deepEqual(snapshot().notifs, [])
})

test("notification cache is cleared when the session expires", () => {
  update((s) => ({ ...s, notifs: [{ id: 2, title: "Private", body: "Private", read: false }] }))
  values.delete("cjs_access_token")
  update(s => ({ ...s, user: null }))
  assert.deepEqual(snapshot().notifs, [])
})
beforeEach(() => {
  values.clear()
  update((s) => ({ ...s, user: null }))
  values.set("cjs_access_token", "token-a")
  update((s) => ({ ...s, user: user("a") }))
  calls = []
  adapter()
})

test("legacy caches without an owner never restore a profile or demo experience", () => {
  assert.deepEqual(legacyProfile, { intro: "", skills: [], exps: [], cvs: [], defaultCv: null })
})

test("switching accounts discards the previous introduction, skills, experience and CV", () => {
  actions.profile({ intro: "A only", skills: ["A skill"], exps: [{ id: 1 }], cvs: [{ id: 2 }], defaultCv: 2 }, "a")
  update((s) => ({ ...s, user: user("b") }))
  assert.equal(snapshot().profileOwnerId, "b")
  assert.deepEqual(snapshot().profile, legacyProfile)
})

test("a delayed write owned by A cannot overwrite B's profile", () => {
  update((s) => ({ ...s, user: user("b") }))
  actions.profile({ intro: "B only" }, "b")
  actions.profile({ intro: "late response from A" }, "a")
  assert.equal(snapshot().profile.intro, "B only")
})

test("logout removes profile data even when the logout request fails", async () => {
  actions.profile({ intro: "private A", cvs: [{ id: 1 }] }, "a")
  adapter((config) => response(config, {}, 503))
  await actions.logout()
  assert.equal(snapshot().user, null)
  assert.equal(snapshot().profileOwnerId, null)
  assert.deepEqual(snapshot().profile, legacyProfile)
  assert.equal(values.get("cjs_access_token"), undefined)
  actions.profile({ intro: "late response" }, "a")
  assert.equal(snapshot().profile.intro, "")
})

test("logout clears user synchronously while logout API request is still pending and never refreshes on 401", async () => {
  values.set("cjs_access_token", "active-token-123")
  update((s) => ({ ...s, user: user("a") }))
  let releaseRequest
  let markStarted
  const requestStarted = new Promise((resolve) => {
    markStarted = resolve
  })
  const calledPaths = []
  let authHeaderSent = null
  adapter((config) => {
    calledPaths.push(config.url)
    if (String(config.url).toLowerCase().includes("/auth/logout")) {
      authHeaderSent = config.headers?.Authorization ?? config.headers?.authorization ?? null
      return new Promise((resolve, reject) => {
        releaseRequest = () => {
          try {
            resolve(response(config, { code: "UNAUTHORIZED" }, 401))
          } catch (err) {
            reject(err)
          }
        }
        markStarted()
      })
    }
    return response(config, {}, 401)
  })

  const pendingLogout = actions.logout("/home")
  // Immediately (before /Auth/logout HTTP response returns) header state & storage must be cleared
  assert.equal(snapshot().user, null)
  assert.equal(values.get("cjs_access_token"), undefined)

  await requestStarted
  releaseRequest()
  await pendingLogout

  assert.equal(snapshot().user, null)
  assert.equal(authHeaderSent, "Bearer active-token-123")
  assert.equal(calledPaths.some((p) => String(p).toLowerCase().includes("refresh-token")), false)
})

test("session expiry through the shared store also clears the profile", () => {
  actions.profile({ intro: "private A" }, "a")
  update((s) => ({ ...s, user: null }))
  assert.deepEqual(JSON.parse(values.get("cjs-state-v1")).profile, legacyProfile)
})

test("updating the same account preserves its local experience", () => {
  actions.profile({ intro: "A", exps: [{ id: 7, role: "QA" }] }, "a")
  update((s) => ({ ...s, user: { ...s.user, name: "Updated name" } }))
  assert.equal(snapshot().profile.intro, "A")
  assert.equal(snapshot().profile.exps[0].id, 7)
})

test("persisted profiles are only restored for their recorded owner", async () => {
  values.set("cjs-state-v1", JSON.stringify({ user: user("b"), profileOwnerId: "a", profile: { intro: "A only" } }))
  const reloaded = await import("../src/store.ts?wrong-owner")
  assert.deepEqual(snapshot(reloaded.update).profile, legacyProfile)
})

test("a new auth session for B cannot inherit A's profile or missing phone number", () => {
  update((s) => ({ ...s, user: { ...user("a"), phone: "0900000001" } }))
  actions.profile({ intro: "private A" }, "a")
  actions.setAuthSession({ accessToken: "token-b", user: { id: "b", role: "JOBSEEKER", username: "b", fullName: "B", email: "b@example.test", phoneNumber: null } })
  assert.equal(snapshot().user.id, "b")
  assert.equal(snapshot().user.phone, "")
  assert.equal(snapshot().profile.intro, "")
})

test("a profile write for the current owner persists its ownership", () => {
  actions.profile({ intro: "A only" }, "a")
  const cached = JSON.parse(values.get("cjs-state-v1"))
  assert.equal(cached.profileOwnerId, "a")
  assert.equal(cached.profile.intro, "A only")
})

test("catalog server failures reject while a successful empty catalog is empty", async () => {
  adapter((config) => response(config, { detail: "catalog unavailable" }, 500))
  await assert.rejects(jobSeekersApi.getSkillOptions(), (err) => err.response.status === 500)
  adapter((config) => response(config, []))
  assert.deepEqual(await jobSeekersApi.getSkillOptions(), [])
})

test("workspace normalizes active fields and ignores retired publication metadata", async () => {
  adapter((config) => response(config, { jobSeekerId: "a", profileVisibility: "PUBLIC", publishedAtUtc: "2026-11-13T00:00:00Z", currentCv: null, skills: [{ skillId: 11, name: "QA", proficiencyLevel: 0 }], portfolioMedia: [{ id: 4, mediaType: 1, mediaUrl: "https://example.test/video" }] }))
  const result = await jobSeekersApi.getMyProfile()
  assert.equal(Object.hasOwn(result, "profileVisibility"), false)
  assert.equal(Object.hasOwn(result, "publishedAtUtc"), false)
  assert.equal(jobSeekersApi.updateMyProfileVisibility, undefined)
  assert.equal(result.skills[0].proficiencyLevel, "BEGINNER")
  assert.equal(result.portfolioMedia[0].mediaType, "VIDEO")
  assert.equal(result.currentCv, null)
  assert.equal(calls[0].headers.Authorization, "Bearer token-a")
})

test("replacing skills sends numeric proficiency and preserves an empty list for deletion", async () => {
  adapter((config) => response(config, []))
  await jobSeekersApi.updateMySkills({ skills: [{ skillId: 11, proficiencyLevel: "ADVANCED" }] })
  assert.deepEqual(JSON.parse(calls[0].data), { skills: [{ skillId: 11, proficiencyLevel: 2 }] })
  await jobSeekersApi.updateMySkills({ skills: [] })
  assert.deepEqual(JSON.parse(calls[1].data), { skills: [] })
})

test("portfolio captions up to the backend limit reach the API intact", async () => {
  adapter((config) => response(config, { id: 1, mediaType: 2, ...JSON.parse(config.data), displayOrder: 0 }, 201))
  const caption = "x".repeat(500)
  const result = await jobSeekersApi.addPortfolioLink({ url: "https://example.test/portfolio", caption })
  assert.equal(result.caption, caption)
})

test("CV view and download request separate short-lived access URLs", async () => {
  adapter((config) => response(config, { accessUrl: "https://example.test/private", expiresAtUtc: "2026-11-02T10:00:00Z" }))
  await jobSeekersApi.getCurrentCvAccess(false)
  await jobSeekersApi.getCurrentCvAccess(true)
  assert.equal(calls[0].params.download, false)
  assert.equal(calls[1].params.download, true)
  assert(calls.every((c) => c.url === "/job-seekers/me/profile/cv/access"))
})

test("09.01 & 09.05 — application history normalizes numeric 10-state statuses and maps query filters to C# enum names", async () => {
  adapter((config) =>
    response(config, {
      items: [
        {
          id: 501,
          jobId: 12,
          jobTimeSlotId: 34,
          jobTitle: "Trợ giảng",
          companyName: "CJS Lab",
          workDate: "2026-11-15",
          startTime: "08:00:00",
          endTime: "12:00:00",
          salary: null,
          status: 4,
          appliedAtUtc: "2026-11-01T10:00:00Z",
          offerExpiresAtUtc: "2026-11-02T10:00:00Z",
        },
      ],
      pageNumber: 2,
      pageSize: 10,
      totalCount: 11,
      totalPages: 2,
      hasPreviousPage: true,
      hasNextPage: false,
    }),
  )

  const page = await applicationsApi.getMyApplications({
    pageNumber: 2,
    pageSize: 10,
    status: "OFFER_EXPIRED",
  })

  assert.equal(calls[0].url, "/applications/my-applications")
  assert.deepEqual(calls[0].params, {
    pageNumber: 2,
    pageSize: 10,
    status: "OfferExpired",
  })
  assert.equal(page.items[0].status, "OFFER_EXPIRED")
  assert.equal(page.items[0].startTime, "08:00")
  assert.equal(page.items[0].endTime, "12:00")
  assert.equal(page.items[0].salary, null)
  assert.equal(mapApplicationStatusToQueryParam("CANCELLED_CONFLICT"), "CancelledConflict")
  assert.equal(mapApplicationStatusToQueryParam("NO_SHOW"), "NoShow")
})

test("09.02 — application detail normalizes AI screening, criteria results, status history and CV snapshot access", async () => {
  adapter((config) => {
    if (config.url === "/applications/501") {
      return response(config, {
        id: 501,
        jobId: 12,
        jobTimeSlotId: 34,
        jobTitle: "Trợ giảng",
        jobDescription: "Hỗ trợ lớp học",
        address: "Cầu Giấy, Hà Nội",
        companyName: "CJS Lab",
        companyLogoUrl: null,
        companyWebsiteUrl: "https://example.test",
        workDate: "2026-11-15",
        startTime: "08:00:00",
        endTime: "12:00:00",
        salary: 45000,
        coverNote: "Em có thể đi làm đúng giờ",
        status: 1,
        appliedAtUtc: "2026-11-01T10:00:00Z",
        updatedAtUtc: "2026-11-01T11:00:00Z",
        offeredAtUtc: "2026-11-01T11:00:00Z",
        offerExpiresAtUtc: "2026-11-01T23:00:00Z",
        respondedAtUtc: null,
        confirmedAtUtc: null,
        completedAtUtc: null,
        hasCvSnapshot: true,
        aiScreeningStatus: 2,
        statusHistory: [
          { id: 1, oldStatus: null, newStatus: "PENDING", reasonCode: "INITIAL_APPLICATION", createdAtUtc: "2026-11-01T10:00:00Z" },
          { id: 2, oldStatus: "PENDING", newStatus: 1, reasonCode: null, createdAtUtc: "2026-11-01T11:00:00Z" },
        ],
        criteriaResults: [
          { criterionId: 90, criterionName: "Kinh nghiệm", matchStatus: 0, evaluatedAtUtc: "2026-11-01T10:05:00Z" },
        ],
      })
    }
    return response(config, { accessUrl: "https://example.test/cv-snapshot", expiresAtUtc: "2026-11-04T10:00:00Z" })
  })

  const detail = await applicationsApi.getApplicationDetail(501)
  assert.equal(detail.status, "OFFERED")
  assert.equal(detail.aiScreeningStatus, "COMPLETED")
  assert.equal(detail.hasCvSnapshot, true)
  assert.equal(detail.statusHistory[0].oldStatus, null)
  assert.equal(detail.statusHistory[1].newStatus, "OFFERED")
  assert.equal(detail.criteriaResults[0].matchStatus, "MATCH")

  const viewAccess = await applicationsApi.getApplicationCvAccess(501, false)
  const downloadAccess = await applicationsApi.getApplicationCvAccess(501, true)
  assert.equal(viewAccess.accessUrl, "https://example.test/cv-snapshot")
  assert.equal(downloadAccess.accessUrl, "https://example.test/cv-snapshot")
  assert.equal(calls[1].params.download, false)
  assert.equal(calls[2].params.download, true)
})

test("09.03, 09.04, 09.05 & 09.06 — applyForShift, withdrawApplication, state machine guards and error translation", async () => {
  adapter((config) => {
    if (config.method === "post" && config.url === "/applications") {
      return response(config, 777, 201)
    }
    if (config.method === "post" && config.url === "/applications/777/withdraw") {
      return response(config, "", 204)
    }
    return response(config, {})
  })

  const createdId = await applicationsApi.applyForShift({
    jobTimeSlotId: 34,
    coverNote: "  Sẵn sàng nhận ca  ",
    attachCurrentCv: true,
  })
  assert.equal(createdId, 777)
  assert.deepEqual(JSON.parse(calls[0].data), {
    jobTimeSlotId: 34,
    coverNote: "Sẵn sàng nhận ca",
    attachCurrentCv: true,
  })

  await applicationsApi.withdrawApplication(777)
  assert.equal(calls[1].url, "/applications/777/withdraw")

  // Only PENDING can be manually withdrawn via UC-41
  assert.equal(canWithdrawApplication("PENDING"), true)
  for (const status of [
    "OFFERED",
    "CONFIRMED",
    "DECLINED",
    "OFFER_EXPIRED",
    "CANCELLED_CONFLICT",
    "REJECTED",
    "WITHDRAWN",
    "COMPLETED",
    "NO_SHOW",
  ]) {
    assert.equal(canWithdrawApplication(normalizeApplicationStatus(status)), false)
  }

  assert.equal(isTerminalApplicationStatus("PENDING"), false)
  assert.equal(isTerminalApplicationStatus("OFFERED"), false)
  assert.equal(isTerminalApplicationStatus("CONFIRMED"), false)
  assert.equal(isTerminalApplicationStatus("WITHDRAWN"), true)
  assert.equal(isTerminalApplicationStatus("COMPLETED"), true)

  // Duplicate shift (3020) and confirmed schedule conflict (3022) translate to Vietnamese
  adapter((config) => response(config, { Code: 3020, Detail: "You have already applied to this shift." }, 409))
  await assert.rejects(
    applicationsApi.applyForShift({ jobTimeSlotId: 34 }),
    (err) => {
      assert.equal(getApplicationErrorMessage(err), "Bạn đã ứng tuyển vào ca làm việc này rồi.")
      return true
    },
  )

  // Timeline reason code JOBSEEKER_APPLIED translates to Vietnamese
  assert.equal(formatStatusReasonVi("JOBSEEKER_APPLIED"), "Ứng viên nộp hồ sơ ứng tuyển")
  assert.equal(formatStatusReasonVi("RECRUITER_SENT_OFFER"), "Nhà tuyển dụng gửi lời mời nhận ca")
  assert.equal(formatStatusReasonVi("RECRUITER_REJECTED"), "Nhà tuyển dụng từ chối hồ sơ")

  // Public job detail loads from GET /jobs/{id}, never invents fallback shifts on 503, and distinguishes 404 vs 503 for CV & Job
  adapter((config) =>
    response(config, {
      id: 1,
      title: "Phục vụ bàn ca tối",
      description: "Đón khách\nBưng bê đồ uống",
      requirements: "Nhanh nhẹn\nĐúng giờ",
      urgent: true,
      address: "Cầu Giấy, Hà Nội",
      latitude: 21.03,
      longitude: 105.79,
      salaryPerHour: 35000,
      createdAtUtc: "2026-11-01T00:00:00Z",
      expiredAtUtc: "2026-11-30T00:00:00Z",
      categoryId: 2,
      categoryName: "F&B",
      recruiter: {
        id: "rec-1",
        companyName: "The Coffee Campus",
        companyAddress: "Cầu Giấy, Hà Nội",
        avatarUrl: null,
      },
      shifts: [
        {
          id: 5001,
          workDate: "2026-11-18",
          startTime: "18:00:00",
          endTime: "22:00:00",
          vacancies: 3,
          remainingVacancies: 2,
        },
      ],
      requiredSkills: [],
      candidateCriteria: [],
      isSaved: false,
      hasApplied: false,
    }),
  )
  const jobDetail = await applicationsApi.getPublicJobDetail(1)
  assert.equal(jobDetail.id, 1)
  assert.equal(jobDetail.title, "Phục vụ bàn ca tối")
  assert.equal(jobDetail.requirements, "Nhanh nhẹn\nĐúng giờ")
  assert.equal(jobDetail.recruiter.companyName, "The Coffee Campus")
  assert.equal(jobDetail.salaryPerHour, 35000)
  assert.equal(jobDetail.shifts.length, 1)
  assert.equal(jobDetail.shifts[0].id, 5001)
  assert.equal(jobDetail.shifts[0].startTime, "18:00")

  // 503 on GET /jobs/1 rejects (does not fabricate shifts or report 404)
  adapter((config) => response(config, { Detail: "Service Unavailable" }, 503))
  await assert.rejects(
    applicationsApi.getPublicJobDetail(1),
    (err) => {
      assert.equal(isJobNotFoundError(err), false)
      return true
    },
  )

  // 404 vs 503 on CV check
  adapter((config) => response(config, { Code: 2031, Detail: "Current CV was not found." }, 404))
  await assert.rejects(
    jobSeekersApi.getCurrentCv(),
    (err) => {
      assert.equal(isCvNotFoundError(err), true)
      return true
    },
  )

  adapter((config) => response(config, { Detail: "Service Unavailable" }, 503))
  await assert.rejects(
    jobSeekersApi.getCurrentCv(),
    (err) => {
      assert.equal(isCvNotFoundError(err), false)
      return true
    },
  )
})

test("11.01 — getMyOffers normalizes offer inbox items and maps status filter query params", async () => {
  adapter((config) =>
    response(config, {
      items: [
        {
          applicationId: 801,
          jobId: 40,
          jobTimeSlotId: 120,
          jobTitle: "Nhân viên phục vụ sự kiện",
          recruiterId: "rec-01",
          companyName: "Event Pro VN",
          workDate: "2026-11-20",
          startTime: "13:00:00",
          endTime: "17:00:00",
          salary: 50000,
          status: 1,
          offeredAtUtc: "2026-11-04T01:00:00Z",
          offerExpiresAtUtc: "2026-11-04T13:00:00Z",
          effectiveDeadlineUtc: "2026-11-04T13:00:00Z",
          respondedAtUtc: null,
          confirmedAtUtc: null,
          hasValidOfferTerms: true,
          isExpired: false,
          hasConfirmedShiftConflict: false,
          canConfirm: true,
          canDecline: true,
        },
        {
          applicationId: 802,
          jobId: 41,
          jobTimeSlotId: 121,
          jobTitle: "Trợ giảng tiếng Anh",
          recruiterId: "rec-02",
          companyName: "Campus English",
          workDate: "2026-11-20",
          startTime: "14:00:00",
          endTime: "18:00:00",
          salary: 65000,
          status: "CancelledConflict",
          offeredAtUtc: "2026-11-03T08:00:00Z",
          offerExpiresAtUtc: "2026-11-03T20:00:00Z",
          effectiveDeadlineUtc: "2026-11-03T20:00:00Z",
          respondedAtUtc: "2026-11-03T10:00:00Z",
          confirmedAtUtc: null,
          hasValidOfferTerms: true,
          isExpired: false,
          hasConfirmedShiftConflict: true,
          canConfirm: false,
          canDecline: false,
        },
      ],
      pageNumber: 1,
      pageSize: 10,
      totalCount: 2,
      totalPages: 1,
      hasPreviousPage: false,
      hasNextPage: false,
    }),
  )

  const page = await offersApi.getMyOffers({ pageNumber: 1, pageSize: 10, status: "OFFERED" })
  assert.equal(calls[0].url, "/offers/my-offers")
  assert.deepEqual(calls[0].params, { pageNumber: 1, pageSize: 10, status: "Offered" })
  assert.equal(page.items.length, 2)
  assert.equal(page.items[0].applicationId, 801)
  assert.equal(page.items[0].status, "OFFERED")
  assert.equal(page.items[0].startTime, "13:00")
  assert.equal(page.items[0].endTime, "17:00")
  assert.equal(page.items[0].canConfirm, true)
  assert.equal(page.items[1].status, "CANCELLED_CONFLICT")
  assert.equal(page.items[1].hasConfirmedShiftConflict, true)
})

test("11.02 — getOfferDetail normalizes impactVersion, affectedApplications and blockingConfirmedApplications", async () => {
  const sampleImpactVersion = "a".repeat(64)
  adapter((config) =>
    response(config, {
      applicationId: 801,
      jobId: 40,
      jobTimeSlotId: 120,
      jobTitle: "Nhân viên phục vụ sự kiện",
      companyName: "Event Pro VN",
      address: "Quận 1, TP.HCM",
      workDate: "2026-11-20",
      startTime: "13:00:00",
      endTime: "17:00:00",
      status: "Offered",
      effectiveDeadlineUtc: "2026-11-04T13:00:00Z",
      serverTimeUtc: "2026-11-04T03:00:00Z",
      hasValidOfferTerms: true,
      isExpired: false,
      canConfirm: true,
      canDecline: true,
      impact: {
        impactVersion: sampleImpactVersion,
        affectedApplications: [
          {
            applicationId: 810,
            jobId: 50,
            jobTimeSlotId: 150,
            jobTitle: "Phụ bếp ca chiều",
            companyName: "Bếp Xanh",
            workDate: "2026-11-20",
            startTime: "15:00:00",
            endTime: "19:00:00",
            status: 0,
            resultingStatus: 7,
          },
          {
            applicationId: 811,
            jobId: 51,
            jobTimeSlotId: 151,
            jobTitle: "Thu ngân cửa hàng",
            companyName: "MiniMart",
            workDate: "2026-11-20",
            startTime: "12:00:00",
            endTime: "16:00:00",
            status: "Offered",
            resultingStatus: "CancelledConflict",
          },
        ],
        blockingConfirmedApplications: [],
      },
    }),
  )

  const detail = await offersApi.getOfferDetail(801)
  assert.equal(calls[0].url, "/offers/801")
  assert.equal(detail.status, "OFFERED")
  assert.equal(detail.impact.impactVersion, sampleImpactVersion)
  assert.equal(detail.impact.affectedApplications.length, 2)
  assert.equal(detail.impact.affectedApplications[0].status, "PENDING")
  assert.equal(detail.impact.affectedApplications[0].resultingStatus, "WITHDRAWN")
  assert.equal(detail.impact.affectedApplications[1].status, "OFFERED")
  assert.equal(detail.impact.affectedApplications[1].resultingStatus, "CANCELLED_CONFLICT")
  assert.equal(detail.impact.blockingConfirmedApplications.length, 0)
})

test("11.03 & 11.05 — confirmOffer, declineOffer, impactVersion conflict detection (3030) and error messages", async () => {
  const sampleImpactVersion = "b".repeat(64)
  adapter((config) => {
    if (config.method === "post" && config.url === "/offers/801/confirm") {
      return response(config, {
        applicationId: 801,
        status: 2,
        respondedAtUtc: "2026-11-04T03:05:00Z",
        confirmedAtUtc: "2026-11-04T03:05:00Z",
        isReplay: false,
        affectedApplicationIds: [810, 811],
      })
    }
    if (config.method === "post" && config.url === "/offers/802/decline") {
      return response(config, {
        applicationId: 802,
        status: "Declined",
        respondedAtUtc: "2026-11-04T03:06:00Z",
        confirmedAtUtc: null,
        isReplay: false,
        affectedApplicationIds: [],
      })
    }
    return response(config, {})
  })

  const confirmed = await offersApi.confirmOffer(801, sampleImpactVersion)
  assert.equal(calls[0].url, "/offers/801/confirm")
  assert.deepEqual(JSON.parse(calls[0].data), { impactVersion: sampleImpactVersion })
  assert.equal(confirmed.status, "CONFIRMED")
  assert.equal(confirmed.isReplay, false)
  assert.deepEqual(confirmed.affectedApplicationIds, [810, 811])

  const declined = await offersApi.declineOffer(802)
  assert.equal(calls[1].url, "/offers/802/decline")
  assert.equal(declined.status, "DECLINED")
  assert.deepEqual(declined.affectedApplicationIds, [])

  // Status reason labels for Group 11
  assert.equal(formatStatusReasonVi("OFFER_CONFIRMED"), "Ứng viên xác nhận nhận ca làm việc")
  assert.equal(formatStatusReasonVi("OFFER_DECLINED"), "Ứng viên từ chối lời mời nhận ca")
  assert.equal(formatStatusReasonVi("AUTO_WITHDRAWN_CONFLICT"), "Hệ thống tự động rút đơn do trùng lịch với ca đã chốt")
  assert.equal(formatStatusReasonVi("AUTO_CANCELLED_CONFLICT"), "Hệ thống tự động hủy lời mời do trùng lịch với ca đã chốt")

  // 3030 OfferImpactChanged detection & localized error message
  adapter((config) =>
    response(
      config,
      { Code: 3030, Detail: "The confirmation impact has changed. Review the latest impact before confirming." },
      409,
    ),
  )
  await assert.rejects(
    offersApi.confirmOffer(801, sampleImpactVersion),
    (err) => {
      assert.equal(getOfferErrorCode(err), 3030)
      assert.equal(isOfferImpactChangedError(err), true)
      assert.equal(
        getOfferErrorMessage(err),
        "Danh sách đơn trùng lịch vừa thay đổi. Hệ thống đã tải lại tác động mới nhất, vui lòng kiểm tra lại trước khi xác nhận.",
      )
      return true
    },
  )

  // Version-bound acknowledgment invalidates when impactVersion changes after 3030 reload
  const versionV1 = "a".repeat(64)
  const versionV2 = "c".repeat(64)
  assert.equal(isConflictImpactAcknowledged(versionV1, versionV1), true)
  assert.equal(isConflictImpactAcknowledged(versionV1, versionV2), false)
  assert.equal(isConflictImpactAcknowledged(null, versionV2), false)

  // Live offer window advances with elapsed time and disables confirm/decline once deadline is reached
  const offerSnapshot = {
    isExpired: false,
    canConfirm: true,
    canDecline: true,
    serverTimeUtc: "2026-11-04T12:59:00Z",
    recruitmentExpiresAtUtc: "2026-11-04T12:59:29Z",
    effectiveDeadlineUtc: "2026-11-04T13:00:00Z",
  }
  const beforeExpiry = evaluateLiveOfferWindow(offerSnapshot, 1000, 30_000)
  assert.equal(beforeExpiry.isExpired, false)
  assert.equal(beforeExpiry.canConfirm, true)
  assert.equal(beforeExpiry.canDecline, true)
  assert.equal(beforeExpiry.notice, null)
  assert.equal(beforeExpiry.countdownText, "Còn dưới 1 phút để phản hồi lời mời")
  const closed = evaluateLiveOfferWindow({
    ...offerSnapshot, canConfirm: false, confirmBlockedReason: "JOB_CLOSED",
  }, 1000, 30_000)
  assert.equal(closed.canConfirm, false)
  assert.equal(closed.canDecline, true)
  assert.match(closed.notice, /đã đóng tin/)

  const afterExpiry = evaluateLiveOfferWindow(offerSnapshot, 1000, 62_000)
  assert.equal(afterExpiry.isExpired, true)
  assert.equal(afterExpiry.canConfirm, false)
  assert.equal(afterExpiry.canDecline, false)
  assert.equal(afterExpiry.countdownText, "Lời mời đã hết hạn phản hồi")
})


test("seeker-owned history preserves nullable targets while legacy discovery retains its contract", async () => {
  adapter(config => response(config, {items:[{id:1,jobId:10,jobTimeSlotId:null,jobRecurringShiftId:22,jobType:2,startTime:"22:00:00",endTime:"02:00:00",recurringDaysOfWeek:"[1,3,5]"}],totalCount:1}));
  const page = await applicationsApi.getSeekerApplications();
  assert.equal(page.items[0].jobTimeSlotId,null);
  assert.equal(page.items[0].jobRecurringShiftId,22);
  assert.equal(page.items[0].startTime,"22:00");
  const legacy = await applicationsApi.getMyApplications();
  assert.equal(legacy.items[0].jobTimeSlotId,0);
});

test("project application submits no invented shift identity", async () => {
  adapter(config => response(config, 101));
  await applicationsApi.applyForShift({jobId:10,jobTimeSlotId:null,jobRecurringShiftId:null});
  const body = JSON.parse(calls[0].data);
  assert.equal(body.jobId,10); assert.equal(body.jobTimeSlotId,null); assert.equal(body.jobRecurringShiftId,null);
});

test("AI screening consent is sent only when the seeker granted it, and new statuses are understood", async () => {
  adapter((config) => response(config, 778, 201))

  await applicationsApi.applyForShift({ jobTimeSlotId: 34, aiScreeningConsent: true })
  await applicationsApi.applyForShift({ jobTimeSlotId: 34, aiScreeningConsent: false })
  assert.equal(JSON.parse(calls[0].data).aiScreeningConsent, true)
  assert.equal("aiScreeningConsent" in JSON.parse(calls[1].data), false)

  const { normalizeAiScreeningStatus, AI_SCREENING_STATUS_META } = await import("../src/api/applications.ts")
  // The application detail API serialises the status as a number.
  for (const raw of [4, "4", "MANUAL_REVIEW", "ManualReview"]) {
    assert.equal(normalizeAiScreeningStatus(raw), "MANUAL_REVIEW")
  }
  assert.equal(AI_SCREENING_STATUS_META.MANUAL_REVIEW.label, "Cần xem thủ công")
  assert.equal(normalizeAiScreeningStatus("NOT_CONSENTED"), null)
})
