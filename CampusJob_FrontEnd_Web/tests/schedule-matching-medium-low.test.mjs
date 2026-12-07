import test from "node:test"
import assert from "node:assert/strict"
import fs from "node:fs"
import path from "node:path"

const root = path.resolve(import.meta.dirname, "..")
const read = (rel) => fs.readFileSync(path.join(root, rel), "utf8")

test("M-FE-1 & L-FE-1 (Web): Preferences weight ratio shows 0% when weight=0, uses getErrorMessage without mutating store on error, and resets to Backend defaults", () => {
  const src = read("src/pages/seeker/Preferences.tsx")
  assert.doesNotMatch(src, /Math\.max\(0,\s*100\s*-\s*dist\s*-\s*sal\s*-\s*cat\)/)
  assert.match(src, /weightSchedule > 0 \? Math\.round/)
  assert.match(src, /setFeedback\(\{\s*type:\s*"error",\s*text:\s*getErrorMessage\(err\)\s*\}\)/)
  assert.doesNotMatch(src, /Lưu vào máy chủ thất bại, đã ghi nhận tạm thời/)
  // Reset defaults align with Backend GetMyPreferencesHandler
  assert.match(src, /setSelectedCategoryIds\(\[\]\)/)
  assert.match(src, /setHasMinSalary\(false\)/)
  assert.match(src, /setWeightSchedule\(1\.0\)/)
})

test("M-FE-2 (Web): Schedule links to offers under applications, deduplicates confirmedByDay, removes duplicate time text, adds validations and loading/delete error states", () => {
  const src = read("src/pages/seeker/Schedule.tsx")
  const storeSrc = read("src/store.ts")
  assert.doesNotMatch(src, /href="\/offers"/)
  assert.match(src, /href="\/applications\?tab=offers"/)
  assert.match(src, /occurrenceCount/)
  assert.match(src, /scheduleLoadError/)
  assert.match(src, /deleteError/)
  assert.match(src, /min=\{vietnamDate\(\)\}/)
  assert.match(src, /maxLength=\{255\}/)
  assert.match(src, /startHhMm >= endHhMm/)
  assert.match(storeSrc, /busy:\s*\[\],/)
})

test("M-FE-5 & M-FE-6 & L-FE-2 (Web): 4-factor breakdown rendered, jobsQueryCacheRef scoped by user, ProjectDeadline labeled accurately, no mock fallbackJobs or literal 0 badge", () => {
  const jobsSrc = read("src/pages/Jobs.tsx")
  const homeSrc = read("src/pages/Home.tsx")
  const cardSrc = read("src/components/JobCard.tsx")
  const homeCardSrc = read("src/components/HomeStyleJobCard.tsx")

  // Scoped cache & zero literal '0' bug
  assert.match(jobsSrc, /const cacheKey = `\$\{user\?\.id \?\? "guest"\}:\$\{JSON\.stringify\(query\)\}`/)
  assert.match(jobsSrc, /jobsQueryCacheRef\.current\.clear\(\)/)
  assert.doesNotMatch(jobsSrc, /\{matchScore && \(/)
  assert.match(jobsSrc, /matchScore != null && matchScore > 0/)

  // Home honest error state & no fallbackJobs mock
  assert.match(homeSrc, /matchingError/)
  assert.doesNotMatch(homeSrc, /const tabJobs = noData \? fallbackJobs/)
  assert.match(homeSrc, /explanation:\s*m\.explanation \?\? null/)

  // 4-factor breakdown & ProjectDeadline label
  assert.match(cardSrc, /Khoảng cách/)
  assert.match(cardSrc, /vị trí còn trống/)
  assert.match(homeCardSrc, /job\.explanation/)
  assert.match(homeCardSrc, /vị trí dự án/)
})
