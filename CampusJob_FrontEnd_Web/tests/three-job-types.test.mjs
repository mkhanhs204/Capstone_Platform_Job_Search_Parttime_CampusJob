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


const {normalizeWork,formatWorkSummary,formatWithdrawalWarning}=await import('../src/api/applicationWork.ts')
test('withdrawal warnings identify the immutable application target for all three job types',()=>{
 assert.equal(formatWithdrawalWarning({jobType:1}),'Sau khi rút, bạn không thể ứng tuyển lại ca làm này.')
 assert.equal(formatWithdrawalWarning({jobType:'RecurringParttime'}),'Sau khi rút, bạn không thể ứng tuyển lại nhóm ca định kỳ này.')
 assert.equal(formatWithdrawalWarning({jobType:'ProjectDeadline'}),'Sau khi rút, bạn không thể ứng tuyển lại dự án này.')
})
test('nullable schedule identity and salary metadata survive normalization',()=>{
 const w=normalizeWork({jobType:'RecurringParttime',jobRecurringShiftId:22,salaryType:'Monthly',isRemote:true})
 assert.equal(w.jobRecurringShiftId,22);assert.equal(w.salaryType,'Monthly');assert.equal(w.isRemote,true)
 assert.equal(normalizeWork({jobType:'ProjectDeadline'}).jobRecurringShiftId,null)
})
test('owned application summaries distinguish recurring hours and project deadlines',()=>{
 assert.match(formatWorkSummary({jobType:2,recurringDaysOfWeek:'[1,3,5]',startTime:'22:00',endTime:'02:00'}),/22:00–02:00/)
 assert.match(formatWorkSummary({jobType:3,deadline:'2026-11-12T23:00:00Z'}),/Dự án/)
 assert.doesNotMatch(formatWorkSummary({jobType:3,deadline:'2026-11-12T23:00:00Z'}),/0001|00:00–00:00/)
})

const {workOccurrences,isCalendarRangeValid}=await import('../src/api/workCalendar.ts')
test('calendar expands exact dates and bounds project milestones in Vietnam',()=>{
 const recurring={jobType:2,recurringDaysOfWeek:'[1,3,5]',recurringStartDate:'2026-11-01',recurringEndDate:'2026-11-30',startTime:'22:00',endTime:'02:00'}
 assert.deepEqual(workOccurrences(recurring,'2026-11-16','2026-11-22').map(i=>i.workDate),['2026-11-16','2026-11-18','2026-11-20'])
 assert.deepEqual(workOccurrences({...recurring,recurringDaysOfWeek:'null'},'2026-11-16','2026-11-22'),[])
 assert.equal(workOccurrences({jobType:3,deadline:'2026-11-12T23:00:00'},'2026-11-13','2026-11-13')[0].workDate,'2026-11-13')
 assert.deepEqual(workOccurrences({jobType:3,deadline:'2026-11-12T23:00:00Z'},'2026-11-14','2026-11-20'),[])
})

test('calendar rejects inverted, invalid or oversized ranges before showing partial results',()=>{
 assert.equal(isCalendarRangeValid('2026-11-13','2027-11-14'),true)
 assert.equal(isCalendarRangeValid('2026-11-13','2027-11-15'),false)
 assert.equal(isCalendarRangeValid('2026-11-14','2026-11-13'),false)
 assert.equal(isCalendarRangeValid('','2026-11-13'),false)
})
