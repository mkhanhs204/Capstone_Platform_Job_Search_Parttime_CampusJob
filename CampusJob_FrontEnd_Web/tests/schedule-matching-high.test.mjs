import { test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync } from "node:fs"

const scheduleSrc = readFileSync(new URL("../src/pages/seeker/Schedule.tsx", import.meta.url), "utf8")
const prefsSrc = readFileSync(new URL("../src/pages/seeker/Preferences.tsx", import.meta.url), "utf8")
const jobCardSrc = readFileSync(new URL("../src/components/JobCard.tsx", import.meta.url), "utf8")
const homeCardSrc = readFileSync(new URL("../src/components/HomeStyleJobCard.tsx", import.meta.url), "utf8")
const jobsSrc = readFileSync(new URL("../src/pages/Jobs.tsx", import.meta.url), "utf8")

test("H-FE-1: Schedule.tsx uses vietnamDate() (UTC+7) and timezone-safe formatBusyDateVi instead of UTC toISOString/new Date(busyDate)", () => {
  assert.ok(!scheduleSrc.includes('new Date().toISOString().split("T")[0]'))
  assert.ok(!scheduleSrc.includes("new Date(item.busyDate)"))
  assert.ok(!scheduleSrc.includes("new Date(dateToDelete.busyDate)"))
  assert.ok(scheduleSrc.includes("busyDate: vietnamDate()"))
  assert.ok(scheduleSrc.includes("formatBusyDateVi(item.busyDate)"))
  assert.ok(scheduleSrc.includes("formatBusyDateVi(dateToDelete.busyDate)"))
})

test("H-FE-4: Preferences.tsx never falls back to mock src/data categories or fake matching job counts", () => {
  assert.ok(!prefsSrc.includes('from "../../data"'))
  assert.ok(!prefsSrc.includes("fallbackCategoryNames"))
  assert.ok(prefsSrc.includes("const matchingJobsCount = apiMatchCount ?? 0"))
  assert.ok(prefsSrc.includes("loadError"))
  assert.ok(prefsSrc.includes("Thử lại"))
})

test("H-FE-5 (Web): JobCard and HomeStyleJobCard do not multiply matchScore <= 1 by 100", () => {
  assert.ok(!jobCardSrc.includes("rawMatchScore > 1 ? rawMatchScore : rawMatchScore * 100"))
  assert.ok(!homeCardSrc.includes("Number(job.matchScore) > 1 ? Number(job.matchScore) : Number(job.matchScore) * 100"))
  assert.ok(jobCardSrc.includes("Math.round(rawMatchScore)"))
  assert.ok(homeCardSrc.includes("Math.round(Number(job.matchScore))"))
})

test("H-FE-7: Jobs.tsx applies sort on matching & saved tabs and renders loading/error retry states for matching tab", () => {
  assert.ok(jobsSrc.includes("loadingMatching"))
  assert.ok(jobsSrc.includes("matchingError"))
  assert.ok(jobsSrc.includes("setMatchingReloadKey"))
  assert.ok(jobsSrc.includes('if (sort === "pay")'))
  assert.ok(jobsSrc.includes('activeTab === "matching" && user && loadingMatching'))
  assert.ok(jobsSrc.includes('activeTab === "matching" && user && matchingError'))
})
