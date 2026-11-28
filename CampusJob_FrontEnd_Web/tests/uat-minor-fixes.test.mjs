import { test } from "node:test"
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

const { extractNameInitials } = await import("../src/utils/nameInitials.ts")
const { formatShiftSalaryVi } = await import("../src/api/applications.ts")

test("DEF-UAT-008: extractNameInitials strips parenthetical notes and avoids punctuation initials", () => {
  assert.equal(extractNameInitials("Nguyen Minh Anh (Updated)"), "MA")
  assert.equal(extractNameInitials("Nguyen Minh Anh [Verified]"), "MA")
  assert.equal(
    extractNameInitials("Highlands Coffee (Chi nhánh 1)", { position: "first", fallback: "CJ" }),
    "HC",
  )
  assert.equal(extractNameInitials("(Updated)", { fallback: "SV" }), "SV")
  assert.equal(extractNameInitials("  ", { fallback: "NTD" }), "NTD")
})

test("DEF-UAT-004: formatShiftSalaryVi keeps hourly unit for HOURLY jobs even with 'ca' in title", () => {
  assert.equal(formatShiftSalaryVi(35000, "HOURLY", "Phục vụ ca tối"), "35.000 VNĐ/giờ")
  assert.equal(formatShiftSalaryVi(35000, " Hourly ", "Phục vụ ca tối"), "35.000 VNĐ/giờ")
  assert.equal(formatShiftSalaryVi(35000, 0, "Phục vụ ca tối"), "35.000 VNĐ/giờ")
  assert.equal(formatShiftSalaryVi(35000, undefined, "Phục vụ ca tối"), "35.000 VNĐ/giờ")
  assert.equal(formatShiftSalaryVi(150000, "SHIFT", "Phục vụ ca tối"), "150.000 VNĐ/ca")
  assert.equal(formatShiftSalaryVi(2500000, "PROJECT", "Thiết kế web"), "2.500.000 VNĐ/dự án")
})
