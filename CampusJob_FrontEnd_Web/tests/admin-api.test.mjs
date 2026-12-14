import { beforeEach, test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"
import axios, { AxiosError } from "axios"

// Run the API contracts against Axios adapters. No server or database is mutated.
const sourceRoot = new URL("../src/", import.meta.url).href
registerHooks({
  resolve(specifier, context, next) {
    if (
      context.parentURL?.startsWith(sourceRoot) &&
      specifier.startsWith(".") &&
      !/\.[a-z]+$/i.test(specifier)
    ) {
      const candidate = new URL(specifier + ".ts", context.parentURL)
      if (existsSync(candidate)) return next(candidate.href, context)
    }
    return next(specifier, context)
  },
  load(url, context, next) {
    if (url.startsWith(sourceRoot) && url.endsWith(".ts")) {
      const source = readFileSync(new URL(url), "utf8").replaceAll(
        "import.meta.env",
        "({ VITE_API_BASE_URL: '' })",
      )
      return {
        format: "module",
        shortCircuit: true,
        source: ts.transpileModule(source, {
          compilerOptions: {
            target: ts.ScriptTarget.ES2022,
            module: ts.ModuleKind.ESNext,
          },
        }).outputText,
      }
    }
    return next(url, context)
  },
})
const { adminApi } = await import("../src/api/admin.ts")
const { aiModerationPoliciesApi } = await import("../src/api/aiModerationPolicies.ts")
const { apiClient, getErrorMessage } = await import("../src/api/client.ts")
const { authApi, mapBackendRoleToFrontend } = await import("../src/api/auth.ts")
const { validateUserForm, getUserFieldErrors } = await import("../src/utils/userValidation.ts")
const { canonicalAppUrl, parseAppLocation, adminLoginDestination, managerLoginDestination } = await import("../src/routing.ts")
const { loadUserSummary } = await import("../src/utils/userSummary.ts")
const { userStatusTransitions, effectiveUserStatus } = await import("../src/utils/userStatus.ts")
const { reportGrowthBuckets } = await import("../src/utils/reportMetrics.ts")
const { groupManagerReports } = await import("../src/utils/managerReports.ts")
const { canRestoreBackup, operationPending, backupDate, backupRequestName } = await import("../src/utils/backupPresentation.ts")
const { validatePolicy, validateBackup, validateRestore, validateStatus, validatePasswordChange, validateDateRange, apiFieldErrors } = await import("../src/utils/formValidation.ts")
const values = new Map()
globalThis.localStorage = {
  getItem: (key) => values.get(key) ?? null,
  setItem: (key, value) => values.set(key, String(value)),
  removeItem: (key) => values.delete(key),
}
globalThis.window = new EventTarget()
let calls = []
function response(config, data, status = 200) {
  const result = {
    data,
    status,
    statusText: String(status),
    headers: {},
    config,
  }
  if (status >= 400)
    throw new AxiosError("HTTP " + status, undefined, config, undefined, result)
  return result
}
function adapter(handle = (config) => response(config, {})) {
  const run = async (config) => {
    calls.push(config)
    return handle(config)
  }
  apiClient.defaults.adapter = run
  axios.defaults.adapter = run
}
beforeEach(() => {
  calls = []
  values.clear()
  values.set("cjs_access_token", "admin-token")
  adapter()
})

test("admin GET requests carry the token, filters and cursor without empty parameters", async () => {
  await adminApi.users({
    search: "",
    role: "MANAGER",
    pageNumber: 2,
    pageSize: 20,
  })
  await adminApi.logs({ afterId: 70, category: 0, limit: 20 })
  await adminApi.policies({ isActive: false, pageNumber: 1 })
  assert.equal(calls[0].url, "/users")
  assert.equal(calls[0].headers.get("Authorization"), "Bearer admin-token")
  assert.equal(calls[0].withCredentials, true)
  assert.deepEqual(calls[0].params, {
    role: "MANAGER",
    pageNumber: 2,
    pageSize: 20,
  })
  assert.deepEqual(calls[1].params, { afterId: 70, category: 0, limit: 20 })
  assert.equal(calls[2].params.isActive, false)
})

test("backup summary reads server totals and preserves cancellation without requesting an operation", async () => {
  const data = { totalBackups: 12, completedBackups: 10, pendingBackups: 1, hasRunningOperations: true, latestBackup: null, latestRestore: null }
  adapter(config => response(config, data))
  const controller = new AbortController()
  assert.deepEqual(await adminApi.backupSummary(controller.signal), data)
  assert.equal(calls.length, 1)
  assert.equal(calls[0].url, "/admin/backups/summary")
  assert.equal(calls[0].method, "get")
  assert.equal(calls[0].signal, controller.signal)
  assert.equal(calls[0].params, undefined)
})

test("restore eligibility requires a completed backup with nonempty artifact metadata", () => {
  const backup = { status: "COMPLETED", sizeBytes: 4096, sha256: "a".repeat(64) }
  assert.equal(canRestoreBackup(backup), true)
  for (const status of ["QUEUED", "CREATING", "FAILED", "DELETED", "UNKNOWN"]) assert.equal(canRestoreBackup({ ...backup, status }), false)
  for (const sizeBytes of [null, 0, -1]) assert.equal(canRestoreBackup({ ...backup, sizeBytes }), false)
  for (const sha256 of [null, "", " "]) assert.equal(canRestoreBackup({ ...backup, sha256 }), false)
  for (const status of ["QUEUED", "CREATING", "RUNNING"]) assert.equal(operationPending(status), true)
  for (const status of ["COMPLETED", "FAILED", "DELETED"]) assert.equal(operationPending(status), false)
})

test("backup dates use Vietnam time across midnight and request names avoid reusing a failed name", () => {
  const date = new Date("2026-10-30T17:05:06Z")
  assert.equal(backupDate("2026-10-30T17:05:06"), "31/10/2026")
  assert.equal(backupDate("2026-10-31T17:05:06Z"), "01/11/2026")
  assert.equal(backupDate(date.toISOString(), "time"), "00:05")
  assert.equal(backupDate(null), "—")
  assert.equal(backupDate("not-a-date"), "—")
  assert.equal(backupRequestName(undefined, date), "backup-manual-2026-10-31-000506")
  const failed = { backupName: "x".repeat(255) }
  const first = backupRequestName(failed, date)
  assert.ok(first.length <= 255)
  assert.notEqual(first, failed.backupName)
  assert.notEqual(first, backupRequestName(failed, new Date(date.getTime() + 1)))
})

test("user mutations use string IDs and backend command fields", async () => {
  await adminApi.setUserStatus("account 12", "ACTIVE", "Reviewed and unlocked")
  await adminApi.createUser({
    username: "newuser",
    fullName: "New User",
    email: "new@example.com",
    password: "TestPassword1!",
    role: "MANAGER",
  })
  assert.equal(calls[0].url, "/users/account%2012/status")
  assert.equal(calls[0].method, "patch")
  assert.deepEqual(JSON.parse(calls[0].data), {
    userId: "account 12",
    status: "ACTIVE",
    reason: "Reviewed and unlocked",
  })
  assert.equal(JSON.parse(calls[1].data).password, "TestPassword1!")
})

test("manager report filters keep 63 unique reports in separate status groups across pages", () => {
  const reports = Array.from({ length: 63 }, (_, i) => ({
    id: i + 1,
    status: i < 14 ? (i % 2 ? "PENDING" : 1) : i < 43 ? (i % 2 ? "ACCEPTED" : 4) : "REJECTED",
  }))
  const groups = groupManagerReports([
    ...reports.slice(0, 50), { id: "43", status: "RESOLVED" }, reports[44], ...reports.slice(50),
  ])
  assert.equal(groups.ALL.length, 63)
  for (const [key, start, end] of [["PENDING", 1, 14], ["RESOLVED", 15, 43], ["REJECTED", 44, 63]]) {
    assert.deepEqual(groups[key].map(r => Number(r.id)), Array.from({ length: end - start + 1 }, (_, i) => start + i))
  }
})

test("a refreshed report leaves its previous status group", () => {
  const groups = groupManagerReports([{ id: 45, status: "PENDING" }, { id: 45, status: "Resolved" }])
  assert.equal(groups.PENDING.length, 0)
  assert.equal(groups.ALL.length, 1)
  assert.deepEqual(groups.RESOLVED, groups.ALL)
})

test("reports and dashboard use the selected dates", async () => {
  const dates = { fromDate: "2026-10-01", toDate: "2026-10-29" }
  await adminApi.dashboard(dates)
  await adminApi.logReport(dates)
  await adminApi.adminReport(dates)
  assert.equal(calls[0].url, "/dashboards/system-admin")
  assert.equal(calls[1].url, "/admin/system-reports/system-logs")
  assert.equal(calls[2].url, "/admin/reports")
  assert.deepEqual(
    calls.map((call) => call.params),
    [dates, dates, dates],
  )
})

test("report chart groups real cohorts into months and Monday weeks without future or old rows", () => {
  const monthRows = [
    { date: "2025-11-30", newJobSeekers: 999, newRecruiters: 999 },
    { date: "2025-12-31", newJobSeekers: 2, newRecruiters: 1 },
    { date: "2026-01-01", newJobSeekers: 3, newRecruiters: 2 },
    { date: "2026-05-31", newJobSeekers: 4, newRecruiters: 3 },
    { date: "2026-06-01", newJobSeekers: 999, newRecruiters: 999 },
  ]
  const months = reportGrowthBuckets(monthRows, "2026-05-31", "month", "2025-12-01")
  assert.deepEqual(months.map(row => row.label), ["T12", "T1", "T2", "T3", "T4", "T5"])
  assert.equal(months.reduce((sum, row) => sum + row.seekers, 0), 9)
  assert.equal(months.reduce((sum, row) => sum + row.recruiters, 0), 6)
  assert.equal(months[2].seekers, 0)
  const weeks = reportGrowthBuckets([
    { date: "2026-09-20", newJobSeekers: 999, newRecruiters: 0 },
    { date: "2026-09-21", newJobSeekers: 2, newRecruiters: 1 },
    { date: "2026-10-25", newJobSeekers: 3, newRecruiters: 2 },
    { date: "2026-10-26", newJobSeekers: 4, newRecruiters: 3 },
    { date: "2026-10-31", newJobSeekers: 999, newRecruiters: 0 },
  ], "2026-10-30", "week", "2026-05-01")
  assert.equal(weeks[0].fromDate, "2026-09-21")
  assert.equal(weeks[4].seekers, 3)
  assert.equal(weeks[5].seekers, 4)
  assert.equal(weeks[5].toDate, "2026-10-30")
})

test("moderation summary and switches use real admin endpoints", async () => {
  adapter(config => response(config, config.url.endsWith("/summary") ? { totalPolicies: 10, activePolicies: 7 } : {}))
  const summary = await adminApi.moderationSummary()
  await adminApi.setPolicyStatus(12, false)
  assert.equal(calls[0].url, "/admin/ai-moderation-policies/summary")
  assert.equal(calls[0].headers.get("Authorization"), "Bearer admin-token")
  assert.equal(summary.activePolicies, 7)
  assert.equal(calls[1].url, "/admin/ai-moderation-policies/12/status")
  assert.equal(calls[1].method, "patch")
  assert.deepEqual(JSON.parse(calls[1].data), { isActive: false })
})

test("backup and restore mutations preserve the queued response", async () => {
  adapter((config) =>
    response(
      config,
      config.url.endsWith("/restores")
        ? { restoreId: 9, targetDatabase: "restore_test", status: "QUEUED" }
        : { backupId: 8, status: "QUEUED" },
      202,
    ),
  )
  const backup = await adminApi.createBackup(
    "Before maintenance",
    "Requested by admin",
  )
  const restore = await adminApi.createRestore(8, "Verify saved data")
  assert.equal(backup.status, "QUEUED")
  assert.equal(restore.targetDatabase, "restore_test")
  assert.deepEqual(JSON.parse(calls[1].data), {
    backupId: 8,
    reason: "Verify saved data",
    applyToPrimary: false,
  })
})

test("AI policies send the supported PENDING_REVIEW action and numeric threshold", async () => {
  const policy = {
    ruleName: "Review",
    ruleScope: "JOB",
    confidenceThreshold: 85.5,
    moderationAction: "PENDING_REVIEW",
    isActive: false,
  }
  await adminApi.createPolicy(policy)
  await adminApi.updatePolicy(11, policy)
  assert.equal(calls[1].url, "/admin/ai-moderation-policies/11")
  assert.deepEqual(JSON.parse(calls[0].data), policy)
})

test("403 is surfaced without refreshing or replacing it with demo data", async () => {
  adapter((config) =>
    response(config, { detail: "Admin access required" }, 403),
  )
  await assert.rejects(
    () => adminApi.users({}),
    (error) => error.response.status === 403,
  )
  assert.equal(calls.length, 1)
  assert.equal(localStorage.getItem("cjs_access_token"), "admin-token")
})

test(
  "concurrent 401 responses share one refresh and retry with the new token",
  { timeout: 3000 },
  async () => {
    adapter(async (config) => {
      if (config.url.includes("/Auth/refresh-token")) {
        await new Promise((resolve) => setImmediate(resolve))
        return response(config, { accessToken: "refreshed-token" })
      }
      return config.headers.get("Authorization") === "Bearer refreshed-token"
        ? response(config, { items: [] })
        : response(config, {}, 401)
    })
    await Promise.all([adminApi.users({}), adminApi.policies({})])
    assert.equal(
      calls.filter((call) => call.url.includes("/Auth/refresh-token")).length,
      1,
    )
    assert.equal(localStorage.getItem("cjs_access_token"), "refreshed-token")
  },
)

test(
  "malformed refresh responses reject all waiting requests without hanging",
  { timeout: 3000 },
  async () => {
    adapter(async (config) => {
      if (config.url.includes("/Auth/refresh-token")) {
        await new Promise((resolve) => setImmediate(resolve))
        return response(config, {})
      }
      return response(config, {}, 401)
    })
    const results = await Promise.allSettled([
      adminApi.users({}),
      adminApi.policies({}),
    ])
    assert.ok(results.every((result) => result.status === "rejected"))
    assert.equal(
      calls.filter((call) => call.url.includes("/Auth/refresh-token")).length,
      1,
    )
  },
)

test("denied refresh clears the token and notifies the UI", async () => {
  let expired = 0
  const listener = () => expired++
  window.addEventListener("cjs-session-expired", listener)
  adapter((config) => response(config, {}, 401))
  try {
    await assert.rejects(() => adminApi.users({}))
    assert.equal(localStorage.getItem("cjs_access_token"), null)
    assert.equal(expired, 1)
  } finally {
    window.removeEventListener("cjs-session-expired", listener)
  }
})

test("role mapping requires an exact backend role", () => {
  assert.equal(mapBackendRoleToFrontend(" ADMIN "), "admin")
  assert.equal(mapBackendRoleToFrontend("NOT_ADMIN"), "seeker")
  assert.equal(mapBackendRoleToFrontend("MANAGER"), "manager")
})

test("an empty proxy error still produces a visible Vietnamese error message", () => {
  const config = { headers: {} }
  const error = new AxiosError("HTTP 500", undefined, config, undefined, {
    status: 500,
    data: "",
    headers: {},
    config,
    statusText: "500",
  })
  assert.equal(
    getErrorMessage(error),
    "Máy chủ tạm thời không xử lý được yêu cầu. Vui lòng thử lại.",
  )
})

test("failed login shows Vietnamese credentials error without refreshing or discarding a session", async () => {
  adapter(config => response(config, {
    Code: 1002, Title: "Application Error", Status: 401,
    Detail: "Incorrect email or password. Please check again.",
  }, 401))
  await assert.rejects(() => authApi.login({ email: "demo@example.test", password: "invalid-password" }), error => {
    assert.equal(error.response.status, 401)
    assert.equal(getErrorMessage(error), "Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại.")
    return true
  })
  assert.equal(calls.length, 1)
  assert.equal(calls[0].url, "/Auth/login")
  assert.equal(localStorage.getItem("cjs_access_token"), "admin-token")
})

test("known account error codes take precedence over server wording and accept both JSON casing styles", () => {
  const cases = [
    [{ code: "1002", detail: "Changed server wording" }, "Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại."],
    [{ Code: 1005, Detail: "Account not activated" }, "Tài khoản chưa được xác minh. Vui lòng kiểm tra email để xác minh tài khoản."],
    [{ Code: 1009, Message: "Invalid OTP" }, "Mã xác nhận (OTP) không hợp lệ hoặc đã hết hạn."],
    [{ code: 1032, message: "Expired ticket" }, "Phiên đăng nhập Google đã hết hạn. Vui lòng chọn lại tài khoản Google."],
  ]
  for (const [data, expected] of cases) {
    const error = new AxiosError("API error", undefined, undefined, undefined, { status: 400, data })
    assert.equal(getErrorMessage(error), expected)
  }
})

test("legacy authentication text and validation dictionaries are localized while unrelated details are preserved", () => {
  const cases = [
    ["Incorrect email or password. Please check again.", "Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại."],
    [{ Message: "Current password is incorrect." }, "Mật khẩu hiện tại không chính xác."],
    [{ Title: "Validation Failed", Errors: { Password: ["Password must be at least 8 characters long and include a number and a special character."] } }, "Mật khẩu phải có ít nhất 8 ký tự, gồm số và ký tự đặc biệt."],
    [{ errors: { Email: ["Invalid email format. Please enter a valid email address."] } }, "Email chưa đúng định dạng. Vui lòng kiểm tra lại."],
    [{ errors: { FullName: ["The input exceeds the maximum length of 100 characters."] } }, "Thông tin nhập không được vượt quá 100 ký tự."],
    [{ code: 999999, Detail: "Thông báo nghiệp vụ riêng." }, "Thông báo nghiệp vụ riêng."],
    [{ detail: "Custom business error" }, "Custom business error"],
  ]
  for (const [data, expected] of cases) {
    const error = new AxiosError("API error", undefined, undefined, undefined, { status: 400, data })
    assert.equal(getErrorMessage(error), expected)
  }
})

const validUserForm = {
  username: "nguyen_van-a.01", fullName: "Nguyễn Văn An", email: "test@example.com",
  phoneNumber: "+84912345678", password: "Password1!", role: "MANAGER",
}

test("account form reports every invalid field, including the short values in the screenshot", () => {
  const errors = validateUserForm({ username: "a", fullName: "a", email: "a@", phoneNumber: "a", password: "a", role: "ADMIN" }, true)
  assert.deepEqual(Object.keys(errors).sort(), ["email", "fullName", "password", "phoneNumber", "role", "username"])
})

test("valid account data supports Vietnamese names and optional phone numbers", () => {
  for (const role of ["MANAGER", "JOBSEEKER", "RECRUITER"]) {
    for (const phoneNumber of ["", "   ", "0912345678", "+84912345678"]) {
      assert.deepEqual(validateUserForm({ ...validUserForm, role, phoneNumber }, true), {})
    }
  }
  assert.deepEqual(validateUserForm({ ...validUserForm, fullName: "Nguyễn Thị-An", username: " valid_name ", email: " test@example.com " }, true), {})
  assert.deepEqual(validateUserForm({ ...validUserForm, password: "", role: "JOBSEEKER" }, false), {})
})

test("editing an account validates the selected role without requiring a new password", () => {
  for (const role of ["MANAGER", "JOBSEEKER", "RECRUITER"]) {
    assert.deepEqual(validateUserForm({ ...validUserForm, password: "", role }, false), {})
  }
  for (const role of ["", "ADMIN", "UNKNOWN"]) {
    assert.ok(validateUserForm({ ...validUserForm, password: "", role }, false).role)
  }
})

test("account form rejects invalid formats and weak passwords", () => {
  const cases = {
    username: ["", "  ", "ab", "a".repeat(51), "user name", "tên", "user\nname"],
    fullName: ["", "a", "12", "Nguyễn 123", "A".repeat(101), "Nguyễn\nAn"],
    email: ["", "a@", "test@example", "a@b@c.com", "a b@example.com", "a".repeat(89) + "@example.com"],
    phoneNumber: ["a", "12345678", "1".repeat(16), "09 12345678", "++84912345678"],
    password: ["", "a", "Abcdef1", "Abcdef12", "Abcdef!@", "        "],
    role: ["", "ADMIN", "NOT_MANAGER"],
  }
  for (const [field, values] of Object.entries(cases)) {
    for (const value of values) {
      assert.ok(validateUserForm({ ...validUserForm, [field]: value }, true)[field], field + ": " + value)
    }
  }
  assert.deepEqual(validateUserForm({ ...validUserForm, username: "a".repeat(50), fullName: "A".repeat(100), email: "a".repeat(88) + "@example.com" }, true), {})
})

test("server validation and duplicate conflicts map to the corresponding input", () => {
  const apiError = data => new AxiosError("HTTP error", undefined, undefined, undefined, { data, status: 400 })
  assert.deepEqual(getUserFieldErrors(apiError({ code: 1007 })), { email: "Email này đã được sử dụng." })
  assert.deepEqual(getUserFieldErrors(apiError({ Code: 1008 })), { username: "Tên đăng nhập này đã được sử dụng." })
  assert.deepEqual(getUserFieldErrors(apiError({ Errors: { Username: ["Tên sai"], "$.PhoneNumber": ["Số sai"], Role: ["Vai trò sai"], Unknown: ["ignored"] } })), { username: "Tên sai", phoneNumber: "Số sai", role: "Vai trò sai" })
  assert.deepEqual(getUserFieldErrors(apiError({ errors: { email: ["Email sai"] } })), { email: "Email sai" })
  assert.deepEqual(getUserFieldErrors(new Error("Offline")), {})
})

test("legacy admin bookmarks resolve to clean paths and preserve query values", () => {
  const cases = [
    ["http://app/#/a", "/admin"], ["http://app/#/a/users", "/admin/users"],
    ["http://app/#/admin/logs?search=test/", "/admin/logs?search=test/"],
    ["http://app/admin/users/", "/admin/users"], ["http://app/admin?range=7", "/admin?range=7"],
    ["http://app/#/applications", "/applications"], ["http://app/admin/users#/login", "/login"],
  ]
  for (const [input, expected] of cases) assert.equal(canonicalAppUrl(new URL(input)), expected)
  const parsed = parseAppLocation(new URL("http://app/admin/users?search=a%3Fb"))
  assert.equal(parsed.route, "admin")
  assert.equal(parsed.arg, "users")
  assert.equal(parsed.path, "admin/users")
  assert.equal(parsed.params.get("search"), "a?b")
  assert.equal(parseAppLocation(new URL("http://app/#/a/backups")).arg, "backups")
})

test("admin login returns to an allowed subpage and rejects unsafe destinations", () => {
  assert.equal(adminLoginDestination("a/users"), "/admin/users")
  assert.equal(adminLoginDestination("admin/logs?search=example"), "/admin/logs?search=example")
  for (const target of [null, "https://evil.invalid", "//evil.invalid", "admin/../r", "admin/users#bad", "admin\\users", "administrator", "admin/unknown"])
    assert.equal(adminLoginDestination(target), "/")
})

test("legacy manager bookmarks resolve to clean paths and preserve query values", () => {
  const cases = [
    ["http://app/#/m", "/manager"],
    ["http://app/#/m/jobs", "/manager/jobs"],
    ["http://app/#/manager/reports/?search=test/", "/manager/reports?search=test/"],
    ["http://app/manager/jobs/", "/manager/jobs"],
    ["http://app/manager?range=7", "/manager?range=7"],
    ["http://app/#/me", "/me"],
    ["http://app/manager/jobs#/login", "/login"],
  ]
  for (const [input, expected] of cases) assert.equal(canonicalAppUrl(new URL(input)), expected)
  const parsed = parseAppLocation(new URL("http://app/manager/jobs?q=a%3Fb"))
  assert.equal(parsed.route, "manager")
  assert.equal(parsed.arg, "jobs")
  assert.equal(parsed.path, "manager/jobs")
  assert.equal(parsed.params.get("q"), "a?b")
  assert.equal(parseAppLocation(new URL("http://app/#/m/reports")).arg, "reports")
})

test("manager login returns to an allowed subpage and rejects unsafe destinations", () => {
  assert.equal(managerLoginDestination("m/jobs"), "/manager/jobs")
  assert.equal(managerLoginDestination("manager/reports?status=OPEN"), "/manager/reports?status=OPEN")
  for (const target of [null, "https://evil.invalid", "//evil.invalid", "manager/../r", "manager/jobs#bad", "manager\\jobs", "managers", "manager/unknown"])
    assert.equal(managerLoginDestination(target), "/home")
})

test("AI policy validation rejects missing values, invalid enums and invalid thresholds", () => {
  const form = { ruleName: "Quy tắc AI", ruleScope: "ALL", confidenceThreshold: "80", moderationAction: "PENDING_REVIEW", isActive: true }
  for (const ruleScope of ["JOB", "POST", "ALL"])
    assert.deepEqual(validatePolicy({ ...form, ruleScope }), {})
  for (const ruleScope of ["COMMENT", "REVIEW"])
    assert.ok(validatePolicy({ ...form, ruleScope }).ruleScope)
  for (const value of ["", " ", "NaN", "Infinity", "-0.01", "100.01", "12.345", "0.29000000000001"])
    assert.ok(validatePolicy({ ...form, confidenceThreshold: value }).confidenceThreshold, value)
  for (const value of ["0", "0.29", "19.99", "100", "80.00"])
    assert.deepEqual(validatePolicy({ ...form, confidenceThreshold: value }), {})
  assert.deepEqual(Object.keys(validatePolicy({ ...form, ruleName: " ", ruleScope: "OTHER", moderationAction: "DELETE", isActive: "yes" })).sort(), ["isActive", "moderationAction", "ruleName", "ruleScope"])
  assert.ok(validatePolicy({ ...form, ruleName: "x".repeat(151) }).ruleName)
})

test("backup, restore and status forms enforce text length and confirmation", () => {
  assert.ok(validateBackup({ name: " ", reason: "" }).name)
  assert.ok(validateBackup({ name: "x".repeat(256), reason: "x".repeat(501) }).reason)
  assert.deepEqual(validateBackup({ name: "x".repeat(255), reason: "x".repeat(500) }), {})
  assert.deepEqual(Object.keys(validateRestore({ reason: " ", confirm: "khoi phuc" })).sort(), ["confirm", "reason"])
  assert.ok(validateRestore({ reason: "x".repeat(501), confirm: "KHOI PHUC" }).reason)
  assert.deepEqual(validateRestore({ reason: "Khôi phục dữ liệu", confirm: "KHOI PHUC" }), {})
  assert.deepEqual(Object.keys(validateStatus({ status: "ADMIN", reason: " " })).sort(), ["reason", "status"])
  assert.ok(validateStatus({ status: "ACTIVE", reason: "x".repeat(1001) }).reason)
  assert.deepEqual(validateStatus({ status: "BLOCKED", reason: "Lý do hợp lệ" }), {})
  assert.deepEqual(validateStatus({ status: "PENDING_VERIFICATION", reason: "Mở khóa để xác minh email" }), {})
})

test("status choices match verification and exclude the current status", () => {
  const cases = [
    ["PENDING_VERIFICATION", false, ["SUSPENDED", "BLOCKED", "DEACTIVATED"]],
    ["PENDING_VERIFICATION", true, ["ACTIVE", "SUSPENDED", "BLOCKED", "DEACTIVATED"]],
    ["ACTIVE", false, ["SUSPENDED", "BLOCKED", "DEACTIVATED"]],
    ["ACTIVE", true, ["SUSPENDED", "BLOCKED", "DEACTIVATED"]],
    ["SUSPENDED", false, ["PENDING_VERIFICATION", "BLOCKED", "DEACTIVATED"]],
    ["SUSPENDED", true, ["ACTIVE", "BLOCKED", "DEACTIVATED"]],
    ["BLOCKED", false, ["PENDING_VERIFICATION", "SUSPENDED", "DEACTIVATED"]],
    ["BLOCKED", true, ["ACTIVE", "SUSPENDED", "DEACTIVATED"]],
    ["DEACTIVATED", false, ["PENDING_VERIFICATION", "SUSPENDED", "BLOCKED"]],
    ["DEACTIVATED", true, ["ACTIVE", "SUSPENDED", "BLOCKED"]],
  ]
  for (const [accountStatus, verified, expected] of cases) {
    const user = { accountStatus, emailVerifiedAtUtc: verified ? "2026-10-30T00:00:00Z" : null }
    assert.deepEqual(userStatusTransitions(user), expected)
    assert.ok(!userStatusTransitions(user).includes(effectiveUserStatus(user)))
  }
})

test("password changes require all fields, a strong password, a match and a different value", () => {
  assert.deepEqual(Object.keys(validatePasswordChange({ cur: " ", next: "", again: "" })).sort(), ["again", "cur", "next"])
  assert.ok(validatePasswordChange({ cur: "Password1!", next: "Password1!", again: "Password1!" }).next)
  assert.ok(validatePasswordChange({ cur: "old", next: "Password1!", again: "other" }).again)
  assert.deepEqual(validatePasswordChange({ cur: "old", next: "Password1!", again: "Password1!" }), {})
})

test("date validation handles calendar days, ordering, report limits and optional log filters", () => {
  const validate = (fromDate, toDate, reporting = true) => validateDateRange({ fromDate, toDate }, "2026-10-29", reporting)
  for (const fromDate of ["", "2026-02-30", "0001-01-01"]) assert.ok(validate(fromDate, "2026-10-29").fromDate)
  assert.ok(validate("2026-10-29", "2026-10-28").toDate)
  assert.ok(validate("2026-10-29", "2026-10-30").toDate)
  assert.ok(validate("2025-10-28", "2026-10-29").toDate)
  assert.deepEqual(validate("2025-10-29", "2026-10-29"), {})
  assert.deepEqual(validate("2024-02-29", "2024-02-29"), {})
  assert.deepEqual(validate("", "", false), {})
  assert.deepEqual(validate("2026-10-29", "", false), {})
  assert.ok(validate("2026-10-30", "2026-10-29", false).toDate)
})

test("API aliases, duplicate backup names and password errors map to form inputs", () => {
  const apiError = data => new AxiosError("HTTP error", undefined, undefined, undefined, { data, status: 400 })
  assert.deepEqual(apiFieldErrors(apiError({ errors: { BackupName: ["Trùng tên"] } }), ["name", "reason"], { backupname: "name" }), { name: "Trùng tên" })
  assert.deepEqual(apiFieldErrors(apiError({ code: 7501 }), ["name", "reason"]), { name: "Tên bản sao lưu này đã được sử dụng." })
  assert.deepEqual(apiFieldErrors(apiError({ code: 1012 }), ["cur", "next", "again"]), { cur: "Mật khẩu hiện tại không chính xác." })
})

test("user summary uses server totals and only includes managed roles in its activity count", async () => {
  adapter(config => {
    if (config.url === "/dashboards/system-admin") return response(config, {
      totalUsers: 100,
      roleDistribution: [
        { role: "ADMIN", totalUsers: 10, activeUsers: 10 },
        { role: "MANAGER", totalUsers: 5, activeUsers: 4 },
        { role: "RECRUITER", totalUsers: 25, activeUsers: 20 },
        { role: "JOBSEEKER", totalUsers: 60, activeUsers: 50 },
      ],
    })
    return response(config, { items: [{}], totalCount: { BLOCKED: 7, SUSPENDED: 3, PENDING_VERIFICATION: 11 }[config.params.status] })
  })
  assert.deepEqual(await loadUserSummary(), {
    active: 74, managedTotal: 90, locked: 10, pending: 11, privileged: 15, systemTotal: 100,
  })
  const statusRequests = calls.filter(call => call.url === "/users")
  assert.equal(statusRequests.length, 3)
  assert.ok(calls.every(call => call.method === "get"))
  assert.ok(statusRequests.every(call => call.params.pageNumber === 1 && call.params.pageSize === 1 && call.params.role === undefined))
})

test("user summary exposes API failures instead of showing sample data", async () => {
  adapter(config => response(config, { detail: "Admin access required" }, 403))
  await assert.rejects(() => loadUserSummary(), error => error.response.status === 403)
})

test("AI policy lists never convert legacy comment or review scopes to ALL", async () => {
  const items = ["COMMENT", "JOB", "REVIEW", "POST", "ALL", "OTHER"].map((ruleScope, id) => ({ id, ruleScope }))
  adapter(config => response(config, { items }))
  const result = await aiModerationPoliciesApi.getPolicies()
  assert.deepEqual(result.items.map(rule => rule.ruleScope), ["JOB", "POST", "ALL"])
})

test("aiModerationPoliciesApi passes server-side moderationAction and omits blank filters", async () => {
  await aiModerationPoliciesApi.getPolicies({
    search: "   ",
    scope: "",
    moderationAction: " hide ",
    pageNumber: 2,
    pageSize: 6,
  })
  assert.equal(calls.length, 1)
  assert.equal(calls[0].url, "/admin/ai-moderation-policies")
  assert.deepEqual(calls[0].params, {
    pageNumber: 2,
    pageSize: 6,
    moderationAction: "HIDE",
  })
})

test("manager dashboard and analytics endpoints carry range and role filters", async () => {
  await adminApi.managerDashboard({ fromDate: "2026-11-01", toDate: "2026-11-07" })
  await adminApi.operationalStatistics({ fromDate: "2026-11-01", toDate: "2026-11-07", role: "RECRUITER" })
  await adminApi.jobPostingPerformance({ fromDate: "2026-11-01", toDate: "2026-11-07", pageNumber: 1, pageSize: 8 })
  await adminApi.operationalStatisticsExport({ fromDate: "2026-11-01", toDate: "2026-11-07", role: "" })
  await adminApi.jobPostingPerformanceExport({ fromDate: "2026-11-01", toDate: "2026-11-07", categoryId: 2, status: "Expired" })

  assert.equal(calls[0].url, "/dashboards/manager")
  assert.deepEqual(calls[0].params, { fromDate: "2026-11-01", toDate: "2026-11-07" })
  assert.equal(calls[1].url, "/analytics/operational-statistics")
  assert.deepEqual(calls[1].params, { fromDate: "2026-11-01", toDate: "2026-11-07", role: "RECRUITER" })
  assert.equal(calls[2].url, "/analytics/job-posting-performance")
  assert.deepEqual(calls[2].params, { fromDate: "2026-11-01", toDate: "2026-11-07", pageNumber: 1, pageSize: 8 })
  assert.equal(calls[3].url, "/analytics/operational-statistics/export")
  assert.deepEqual(calls[3].params, { fromDate: "2026-11-01", toDate: "2026-11-07" })
  assert.equal(calls[3].responseType, "blob")
  assert.equal(calls[4].url, "/analytics/job-posting-performance/export")
  assert.deepEqual(calls[4].params, { fromDate: "2026-11-01", toDate: "2026-11-07", categoryId: 2, status: "Expired" })
  assert.equal(calls[4].responseType, "blob")
})
