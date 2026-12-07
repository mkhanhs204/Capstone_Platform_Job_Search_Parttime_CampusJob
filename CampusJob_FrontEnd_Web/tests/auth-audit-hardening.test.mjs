import { beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"
import axios from "axios"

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

const storageMap = new Map()
globalThis.localStorage = {
  getItem: (key) => storageMap.get(key) ?? null,
  setItem: (key, value) => storageMap.set(key, String(value)),
  removeItem: (key) => storageMap.delete(key),
}
globalThis.window = Object.assign(new EventTarget(), { location: { pathname: "/jobs" } })

const { update } = await import("../src/store.ts")
const { apiClient } = await import("../src/api/client.ts")
const { localizeErrorCode } = await import("../src/api/errorMessages.ts")
const { validateUserForm } = await import("../src/utils/userValidation.ts")
const { cleanRegistrationPhone, validateRegistrationField } = await import("../src/utils/registration.ts")

const readSrc = (rel) => readFileSync(new URL(`../src/${rel}`, import.meta.url), "utf8")
const snapshot = () => {
  let result
  update((s) => {
    result = s
    return s
  })
  return result
}

beforeEach(() => {
  storageMap.clear()
})

// UTC123 / UIT-ACT-11: Admin sends staySignedIn:false; Seeker/Recruiter/Manager dispatch cjs-session-expired
test("UTC123: ChangePassword pages enforce staySignedIn:false on Admin and dispatch cjs-session-expired", () => {
  const adminAccount = readSrc("pages/admin/AAccount.tsx")
  assert.match(adminAccount, /staySignedIn:\s*false/)
  assert.match(adminAccount, /cjs-session-expired/)

  const seekerAccount = readSrc("pages/seeker/Account.tsx")
  const recruiterAccount = readSrc("pages/recruiter/RAccount.tsx")
  const managerAccount = readSrc("pages/manager/Account.tsx")
  for (const src of [seekerAccount, recruiterAccount, managerAccount]) {
    assert.match(src, /cjs-session-expired/)
  }
})

// UTC124 / TC-SEC-018 / TC-SEC-039: Store resets recruiter, admin, manager, apps, reports on logout/account switch
test("UTC124: store.ts clears recruiter, admin, manager, apps, and reports on logout and account switch", () => {
  update((s) => ({
    ...s,
    user: { id: "admin-1", role: "admin", name: "Admin", email: "admin@cjs.vn", phone: "", school: "", major: "", year: "" },
    admin: { ...s.admin, users: [{ id: "u1", username: "u1", name: "User 1", email: "u1@cjs.vn", phone: "", role: "JOBSEEKER", status: "ACTIVE", created: "", detail: "" }] },
    recruiter: { ...s.recruiter, postings: [{ id: 99, title: "Secret Job", cat: "", district: "", address: "", min: 0, max: 0, unit: "giờ", shift: "", days: "", slots: 1, urgent: false, desc: "", req: "", status: "OPEN", hidden: false, mod: "APPROVED", created: "", deadline: "", criteria: [] }] },
    manager: { ...s.manager, reports: [{ id: 1, code: "VR-9", type: "JOB", target: "X", reporter: "Y", reason: "Z", detail: "", at: "", status: "PENDING" }] },
    apps: [{ jobId: 123, status: "Đã gửi", at: "", cv: "", note: "" }],
    reports: [{ jobId: 123, reason: "spam", at: "" }],
  }))

  // Logout (user -> null)
  update((s) => ({ ...s, user: null }))
  const afterLogout = snapshot()
  assert.equal(afterLogout.user, null)
  assert.deepEqual(afterLogout.admin.users, [])
  assert.deepEqual(afterLogout.recruiter.postings, [])
  assert.deepEqual(afterLogout.manager.reports, [])
  assert.deepEqual(afterLogout.apps, [])
  assert.deepEqual(afterLogout.reports, [])
})

// UTC125 / UIT-ACT-12 / ST-02-10: Anonymous guest 401 does NOT call refresh-token or dispatch cjs-session-expired
test("UTC125: anonymous guest 401 does not trigger /api/Auth/refresh-token or cjs-session-expired", async () => {
  let expiredEvents = 0
  let refreshCalled = false
  const listener = () => { expiredEvents++ }
  window.addEventListener("cjs-session-expired", listener)

  const originalPost = axios.post
  axios.post = async () => {
    refreshCalled = true
    throw new Error("Should not call refresh-token for anonymous guest")
  }

  const originalAdapter = apiClient.defaults.adapter
  apiClient.defaults.adapter = async (config) => {
    const err = new axios.AxiosError("Unauthorized", "ERR_BAD_REQUEST", config, null, {
      status: 401,
      statusText: "Unauthorized",
      headers: {},
      config,
      data: { code: 1001 },
    })
    throw err
  }

  try {
    await assert.rejects(() => apiClient.get("/protected-resource"))
    assert.equal(refreshCalled, false)
    assert.equal(expiredEvents, 0)
  } finally {
    apiClient.defaults.adapter = originalAdapter
    axios.post = originalPost
    window.removeEventListener("cjs-session-expired", listener)
  }
})

// UTC126 / UIT-ACT-13 / ST-01-05 / ST-03-07: No fake offline demo fallback in Register.tsx & Forgot.tsx
test("UTC126: Register.tsx and Forgot.tsx contain no silent offline demo fallback", () => {
  const registerSrc = readSrc("pages/Register.tsx")
  const forgotSrc = readSrc("pages/Forgot.tsx")
  assert.doesNotMatch(registerSrc, /Fallback demo/i)
  assert.doesNotMatch(registerSrc, /if\s*\(msg\.includes\("Không thể kết nối đến máy chủ"\)\)/)
  assert.doesNotMatch(forgotSrc, /if\s*\(msg\.includes\("Không thể kết nối đến máy chủ"\)\)/)
})

// UTC127 / ST-01-07 / ST-01-08 / ST-03-07: Forgot strength clamped, 5 phút, Register edit email preserves username, userValidation 4..30
test("UTC127: Forgot.tsx clamps 12+ char strength & uses 5-min OTP; Register.tsx locks username & cooldown; userValidation enforces 4..30", () => {
  const forgotSrc = readSrc("pages/Forgot.tsx")
  assert.match(forgotSrc, /Math\.min\(3,\s*Math\.max\(1,\s*strength\)\)/)
  assert.match(forgotSrc, /5 phút/)
  assert.doesNotMatch(forgotSrc, /15 phút/)

  const registerSrc = readSrc("pages/Register.tsx")
  assert.match(registerSrc, /setUserModifiedUsername\(true\)/)
  assert.match(registerSrc, /setOtp\(""\)/)
  assert.match(registerSrc, /setResendCooldown\(60\)/)
  assert.equal(cleanRegistrationPhone("091 234-5678"), "0912345678")
  for (const length of [3, 31]) assert.ok(validateRegistrationField("username", "a".repeat(length), "seeker"))
  for (const length of [4, 30]) assert.equal(validateRegistrationField("username", "a".repeat(length), "seeker"), undefined)

  const shortAdminErr = validateUserForm({ username: "ab", fullName: "Nguyen Van A", email: "a@b.com", phoneNumber: "", role: "JOBSEEKER", password: "Password@1" }, true)
  assert.ok(shortAdminErr.username, "2-char admin username must fail validation")
  const okErr = validateUserForm({ username: "abcd", fullName: "Nguyen Van A", email: "a@b.com", phoneNumber: "", role: "JOBSEEKER", password: "Password@1" }, true)
  assert.equal(okErr.username, undefined)
})

// UTC128 / ST-02-11: Localized Vietnamese messages for 1017 & 1026 + Recruiter deep-link next=r*
test("UTC128: errorMessages localizes 1017 & 1026 and Login.tsx preserves recruiter deep-links", () => {
  const msg1017 = localizeErrorCode(1017)
  const msg1026 = localizeErrorCode(1026)
  assert.ok(msg1017 && msg1017.includes("Số điện thoại"), "1017 must localize PhoneAlreadyExists")
  assert.ok(msg1026 && msg1026.includes("Cổng Web"), "1026 must localize MobileRoleNotAllowed")

  const loginSrc = readSrc("pages/Login.tsx")
  assert.match(loginSrc, /isRecruiterDeepLink/)
  assert.match(loginSrc, /next\.startsWith\("r-"\)/)
})
