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
const { apiClient, getErrorMessage } = await import("../src/api/client.ts")
const { mapBackendRoleToFrontend } = await import("../src/api/auth.ts")
const { validateUserForm, getUserFieldErrors } = await import("../src/pages/admin/userValidation.ts")
const { canonicalAppUrl, parseAppLocation, adminLoginDestination } = await import("../src/routing.ts")
const { validatePolicy, validateBackup, validateRestore, validateStatus, validatePasswordChange, validateDateRange, apiFieldErrors } = await import("../src/pages/admin/formValidation.ts")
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

test("user mutations use string IDs and backend command fields", async () => {
  const input = {
    userId: "account 12",
    username: "name",
    email: "test@example.com",
    fullName: "Test",
    phoneNumber: null,
    dateOfBirth: "2000-01-01",
    gender: 1,
  }
  await adminApi.updateUser(input)
  await adminApi.setUserStatus(input.userId, "ACTIVE", "Reviewed and unlocked")
  await adminApi.createUser({
    username: "newuser",
    fullName: "New User",
    email: "new@example.com",
    password: "TestPassword1!",
    role: "MANAGER",
  })
  assert.equal(calls[0].url, "/users/account%2012")
  assert.equal(calls[0].method, "put")
  assert.deepEqual(JSON.parse(calls[0].data), input)
  assert.deepEqual(JSON.parse(calls[1].data), {
    userId: input.userId,
    status: "ACTIVE",
    reason: "Reviewed and unlocked",
  })
  assert.equal(JSON.parse(calls[2].data).password, "TestPassword1!")
})

test("reports and dashboard use the selected dates", async () => {
  const dates = { fromDate: "2026-10-01", toDate: "2026-10-29" }
  await adminApi.dashboard(dates)
  await adminApi.logReport(dates)
  assert.equal(calls[0].url, "/dashboards/system-admin")
  assert.equal(calls[1].url, "/admin/system-reports/system-logs")
  assert.deepEqual(
    calls.map((call) => call.params),
    [dates, dates],
  )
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
  assert.deepEqual(validateUserForm({ ...validUserForm, password: "", role: "ADMIN" }, false), {})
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
    ["http://app/#/applications", "/#/applications"], ["http://app/admin/users#/login", "/#/login"],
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
    assert.equal(adminLoginDestination(target), "/admin")
})

test("AI policy validation rejects missing values, invalid enums and invalid thresholds", () => {
  const form = { ruleName: "Quy tắc AI", ruleScope: "ALL", confidenceThreshold: "80", moderationAction: "PENDING_REVIEW", isActive: true }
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
