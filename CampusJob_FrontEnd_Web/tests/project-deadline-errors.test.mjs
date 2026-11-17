import { test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync } from "node:fs"
import ts from "typescript"

const source = ts.transpileModule(readFileSync(new URL("../src/api/errorMessages.ts", import.meta.url), "utf8"), {
  compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext },
}).outputText
const { getProjectDeadlineEditErrorField, getProjectDeadlineValidationErrors, localizeErrorCode } = await import(
  "data:text/javascript;base64," + Buffer.from(source).toString("base64")
)

test("recruitment and delivery offer conflicts have localized messages at the corresponding form field", () => {
  assert.equal(getProjectDeadlineEditErrorField(4022), "deadline")
  assert.equal(getProjectDeadlineEditErrorField("4021"), "projectDeadline")
  assert.match(localizeErrorCode(4022), /hạn nhận hồ sơ.*lời mời nhận việc/)
  assert.match(localizeErrorCode(4021), /hạn bàn giao.*lời mời nhận việc/)
  assert.equal(getProjectDeadlineEditErrorField(4018), null)
  assert.equal(getProjectDeadlineEditErrorField(4019), null)
  assert.equal(getProjectDeadlineEditErrorField(4020), null)
  assert.match(localizeErrorCode(4020), /đã có ứng viên nộp hồ sơ/)
})

test("elapsed timestamps map independently to the two recruiter form fields", () => {
  const recruitment = "Job expiration time must be in the future."
  const delivery = "Project deadline must be in the future."
  assert.deepEqual(Object.keys(getProjectDeadlineValidationErrors({ expiredatutc: recruitment })), ["deadline"])
  assert.deepEqual(Object.keys(getProjectDeadlineValidationErrors({ deadline: delivery })), ["projectDeadline"])
  const both = getProjectDeadlineValidationErrors({ expiredatutc: recruitment, deadline: delivery })
  assert.match(both.deadline, /Hạn đóng nhận hồ sơ đã qua/)
  assert.match(both.projectDeadline, /Hạn bàn giao đã qua/)
  assert.deepEqual(getProjectDeadlineValidationErrors({ expiredatutc: "Application deadline cannot be after the project delivery deadline." }), {})
})

test("other errors retain their existing form handling", () => {
  for (const code of [null, undefined, 3028, 4009, 500, "unknown"]) {
    assert.equal(getProjectDeadlineEditErrorField(code), null)
  }
})
