import { test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import { registerHooks } from "node:module"
import ts from "typescript"

// Exercise the real work metadata and calendar helpers without a server or database.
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


const {normalizeWork,formatWorkSummary,expandWorkOccurrences}=await import('../src/api/applicationWork.ts')
test('nullable schedule identity and salary metadata survive normalization',()=>{
 const w=normalizeWork({jobType:'RecurringParttime',jobRecurringShiftId:22,salaryType:'Monthly',isRemote:true})
 assert.equal(w.jobRecurringShiftId,22);assert.equal(w.salaryType,'Monthly');assert.equal(w.isRemote,true)
 assert.equal(normalizeWork({jobType:'ProjectDeadline'}).jobRecurringShiftId,null)
})
test('recurring calendar expands only actual weekdays inside the requested range',()=>{
 const work={jobType:2,recurringDaysOfWeek:'[1,3,5]',recurringStartDate:'2026-11-01',recurringEndDate:'2026-11-30',startTime:'22:00',endTime:'02:00'}
 const rows=expandWorkOccurrences(work,'2026-11-09','2026-11-15')
 assert.deepEqual(rows.map(r=>r.workDate),['2026-11-09','2026-11-11','2026-11-13'])
 assert.equal(rows[0].endTime,'02:00');assert.match(formatWorkSummary(rows[0]),/T2/)
 assert.equal(expandWorkOccurrences({...work,recurringDaysOfWeek:'broken'},'2026-11-09','2026-11-15').length,0)
})
test('project calendar is a Vietnam deadline milestone without reserved hours',()=>{
 const work={jobType:3,deadline:'2026-11-12T23:00:00Z'}
 const rows=expandWorkOccurrences(work,'2026-11-01','2026-11-30')
 assert.equal(rows[0].workDate,'2026-11-13');assert.equal(rows[0].startTime,'')
 assert.match(formatWorkSummary(work),/Dự án/);assert.doesNotMatch(formatWorkSummary(work),/0001/)
})
