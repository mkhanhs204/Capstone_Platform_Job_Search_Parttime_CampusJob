import { test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"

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
      const source = readFileSync(new URL(url), "utf8")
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

const {
  SYSTEM_EVENT_TYPES,
  findEventTypeInfo,
  normalizeLogLevel,
  normalizeLogCategory,
  parseLogDetails,
  httpStatusBadgeClass,
} = await import("../src/utils/adminLogHelpers.ts")

test("SYSTEM_EVENT_TYPES stays synchronized with real system_logs producers", () => {
  const codes = new Set(SYSTEM_EVENT_TYPES.map((item) => item.code))
  assert.equal(codes.size, SYSTEM_EVENT_TYPES.length, "Duplicate event codes should not exist")

  for (const required of [
    "ANOMALY_SPAM_DETECTED",
    "UNVERIFIED_ACCOUNTS_PRUNED",
    "RESTORE_FAILED",
    "BACKUP_INTERRUPTED",
    "BACKUP_LEASE_LOST",
    "RESTORE_INTERRUPTED",
    "RESTORE_LEASE_LOST",
    "PAYMENT_WEBHOOK_RECEIVED",
    "PAYMENT_WEBHOOK_DUPLICATE",
    "PAYMENT_WEBHOOK_PROCESSED",
    "PAYMENT_WEBHOOK_FAILED",
  ]) {
    assert.ok(codes.has(required), `Expected system_logs producer code ${required}`)
  }

  for (const outboxOnly of [
    "APPLICATION_OFFERED",
    "APPLICATION_COMPLETED",
    "APPLICATION_REJECTED",
    "APPLICATION_NO_SHOW",
    "APPLICATION_WITHDRAWN",
    "APPLICATION_OFFER_EXPIRED",
  ]) {
    assert.ok(!codes.has(outboxOnly), `NotificationOutbox code ${outboxOnly} should not pollute system_logs catalog`)
  }

  assert.equal(findEventTypeInfo("  restore_failed ")?.name, "Khôi phục thất bại")
  assert.equal(findEventTypeInfo(null), undefined)
})

test("normalizeLogLevel maps numeric enums and string variants", () => {
  assert.equal(normalizeLogLevel(0).key, "INFORMATION")
  assert.equal(normalizeLogLevel(1).key, "WARNING")
  assert.equal(normalizeLogLevel(2).key, "ERROR")
  assert.equal(normalizeLogLevel(3).key, "CRITICAL")
  assert.equal(normalizeLogLevel("Warning").label, "Cảnh báo")
  assert.equal(normalizeLogLevel("crit").key, "CRITICAL")
  assert.equal(normalizeLogLevel("error").code, "ERROR")
  assert.equal(normalizeLogLevel(undefined).key, "INFORMATION")
})

test("normalizeLogCategory maps numeric enums and string variants", () => {
  assert.equal(normalizeLogCategory(0).key, "SYSTEM")
  assert.equal(normalizeLogCategory(1).key, "AUTHENTICATION")
  assert.equal(normalizeLogCategory(2).key, "DATA_CHANGE")
  assert.equal(normalizeLogCategory(3).key, "SECURITY")
  assert.equal(normalizeLogCategory("DataChange").label, "Dữ liệu")
  assert.equal(normalizeLogCategory("DATA_CHANGE").label, "Dữ liệu")
  assert.equal(normalizeLogCategory("Security").key, "SECURITY")
  assert.equal(normalizeLogCategory(null).key, "SYSTEM")
})

test("parseLogDetails extracts IP, reason, DataChange diff rows, and exception info", () => {
  const diffPayload = JSON.stringify({
    ipAddress: "203.0.113.42",
    reason: "Quản trị viên phê duyệt",
    data: {
      entity: "Job",
      targetId: 912,
      operation: "Update",
      errorCode: "MOD_APPROVED",
      before: { status: "Pending", priority: 1, hiddenNote: null },
      after: { status: "Active", priority: 1, moderatedBy: 5 },
    },
  })

  const parsed = parseLogDetails(diffPayload)
  assert.equal(parsed.ipAddress, "203.0.113.42")
  assert.equal(parsed.reason, "Quản trị viên phê duyệt")
  assert.equal(parsed.entity, "Job")
  assert.equal(parsed.targetId, "912")
  assert.equal(parsed.operation, "Update")
  assert.equal(parsed.errorCode, "MOD_APPROVED")
  assert.equal(parsed.exception, null)

  const byField = Object.fromEntries(parsed.diffRows.map((row) => [row.field, row]))
  assert.deepEqual(byField.status, { field: "status", before: "Pending", after: "Active", changed: true })
  assert.deepEqual(byField.priority, { field: "priority", before: "1", after: "1", changed: false })
  assert.deepEqual(byField.hiddenNote, { field: "hiddenNote", before: "null", after: "—", changed: true })
  assert.deepEqual(byField.moderatedBy, { field: "moderatedBy", before: "—", after: "5", changed: true })

  const errorPayload = JSON.stringify({
    exceptionType: "MySqlConnector.MySqlException",
    innerExceptionType: "System.TimeoutException",
    databaseErrorCode: 1205,
    providerErrorNumber: 1205,
    stackTrace: "at CampusJob.Repo...\n  at Handler...",
  })
  const parsedError = parseLogDetails(errorPayload)
  assert.deepEqual(parsedError.exception, {
    type: "MySqlConnector.MySqlException",
    innerType: "System.TimeoutException",
    databaseErrorCode: 1205,
    providerErrorNumber: 1205,
    stackTrace: "at CampusJob.Repo...\n  at Handler...",
  })

  const bad = parseLogDetails("not-valid-json{")
  assert.equal(bad.diffRows.length, 0)
  assert.equal(bad.ipAddress, null)
  assert.equal(bad.exception, null)
})

test("httpStatusBadgeClass distinguishes 2xx, 4xx, 5xx and null", () => {
  assert.match(httpStatusBadgeClass(200), /12793a/)
  assert.match(httpStatusBadgeClass(403), /8a6a00/)
  assert.match(httpStatusBadgeClass(500), /b4235a/)
  assert.match(httpStatusBadgeClass(null), /slate-100/)
})
