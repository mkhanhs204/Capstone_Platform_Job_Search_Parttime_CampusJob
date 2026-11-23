import test from "node:test"
import assert from "node:assert/strict"
import fs from "node:fs"
import path from "node:path"
import { fileURLToPath } from "node:url"

const __filename = fileURLToPath(import.meta.url)
const __dirname = path.dirname(__filename)
const rootDir = path.resolve(__dirname, "..")

function getStatusPriority(status) {
  const s = String(status).toUpperCase()
  if (s === "PENDING") return 0
  if (s === "OFFERED") return 1
  if (s === "CONFIRMED") return 2
  if (s === "COMPLETED") return 3
  return 4
}

function groupAndSortCandidates(items, sortBy = "NEWEST") {
  const groupedMap = new Map()
  const groupMaxAppliedAt = new Map()
  const groupMinAppliedAt = new Map()

  for (const item of items) {
    const key = `${item.jobId}_${item.jobSeekerId}`
    const appliedMs = Date.parse(item.appliedAtUtc || "") || 0
    const prevMax = groupMaxAppliedAt.get(key)
    if (prevMax === undefined || appliedMs > prevMax) groupMaxAppliedAt.set(key, appliedMs)
    const prevMin = groupMinAppliedAt.get(key)
    if (prevMin === undefined || (appliedMs > 0 && appliedMs < prevMin)) groupMinAppliedAt.set(key, appliedMs)

    const existing = groupedMap.get(key)
    if (!existing || getStatusPriority(item.status) < getStatusPriority(existing.status)) {
      groupedMap.set(key, item)
    }
  }

  return Array.from(groupedMap.values()).sort((a, b) => {
    const keyA = `${a.jobId}_${a.jobSeekerId}`
    const keyB = `${b.jobId}_${b.jobSeekerId}`
    if (sortBy === "OLDEST") {
      return (groupMinAppliedAt.get(keyA) ?? 0) - (groupMinAppliedAt.get(keyB) ?? 0)
    }
    return (groupMaxAppliedAt.get(keyB) ?? 0) - (groupMaxAppliedAt.get(keyA) ?? 0)
  })
}

test("Recruiter Candidates: stable group sort prevents card jumping when a shift is rejected", () => {
  const before = [
    { applicationId: 106, jobId: 103, jobSeekerId: "duc", status: "PENDING", appliedAtUtc: "2026-11-15T08:00:00Z" },
    { applicationId: 99952, jobId: 103, jobSeekerId: "duc", status: "OFFERED", appliedAtUtc: "2026-11-19T03:40:00Z" },
    { applicationId: 99921, jobId: 102, jobSeekerId: "duc", status: "PENDING", appliedAtUtc: "2026-11-19T03:08:00Z" },
  ]
  const afterReject106 = [
    { applicationId: 106, jobId: 103, jobSeekerId: "duc", status: "REJECTED", appliedAtUtc: "2026-11-15T08:00:00Z" },
    { applicationId: 99952, jobId: 103, jobSeekerId: "duc", status: "OFFERED", appliedAtUtc: "2026-11-19T03:40:00Z" },
    { applicationId: 99921, jobId: 102, jobSeekerId: "duc", status: "PENDING", appliedAtUtc: "2026-11-19T03:08:00Z" },
  ]

  const listBefore = groupAndSortCandidates(before, "NEWEST")
  const listAfter = groupAndSortCandidates(afterReject106, "NEWEST")

  assert.deepEqual(
    listBefore.map((x) => x.jobId),
    [103, 102],
    "Job 103 has newer max(appliedAtUtc) so it stays first"
  )
  assert.deepEqual(
    listAfter.map((x) => x.jobId),
    [103, 102],
    "Rejecting shift 106 must not change Job 103 position"
  )
  assert.equal(listBefore[0].applicationId, 106, "Before reject, representative is PENDING shift 106")
  assert.equal(listAfter[0].applicationId, 99952, "After reject, representative shifts to OFFERED 99952")
})

test("Recruiter Candidates & CandidateDetail: static contract for per-shift review, no batch actions, and ProjectDeadline guard", () => {
  const candidatesFile = fs.readFileSync(path.join(rootDir, "src/pages/recruiter/Candidates.tsx"), "utf8")
  const detailFile = fs.readFileSync(path.join(rootDir, "src/pages/recruiter/CandidateDetail.tsx"), "utf8")
  const modalsFile = fs.readFileSync(path.join(rootDir, "src/components/CandidateActionModals.tsx"), "utf8")

  // Batch actions completely removed
  assert.equal(candidatesFile.includes("batch_offer"), false, "Candidates.tsx must not contain batch_offer")
  assert.equal(candidatesFile.includes("batch_complete"), false, "Candidates.tsx must not contain batch_complete")
  assert.equal(detailFile.includes("applyToAllSiblingShifts"), false, "CandidateDetail.tsx must not contain applyToAllSiblingShifts")
  assert.equal(modalsFile.includes("applyToAllSiblings"), false, "CandidateActionModals.tsx must not contain applyToAllSiblings")

  // ProjectDeadline guard & multi-shift UI rules
  assert.match(
    candidatesFile,
    /const hasMultiShifts\s*=\s*candJobType !== JobType\.ProjectDeadline && siblingApps\.length > 1/,
    "Candidates.tsx must exclude ProjectDeadline from multi-shift grouping UI"
  )
  assert.match(candidatesFile, /function getCompleteModalMeta/, "Candidates.tsx must sync complete modal metadata via getCompleteModalMeta")
  assert.match(candidatesFile, /groupMaxAppliedAt/, "Candidates.tsx must sort NEWEST using groupMaxAppliedAt")

  // CandidateDetail shift switcher enabled for both SpecificShift and RecurringParttime
  assert.match(
    detailFile,
    /\{!isProject && siblingApplications\.length > 1 && \(/,
    "CandidateDetail.tsx must show shift switcher for both SpecificShift and RecurringParttime"
  )
  assert.match(detailFile, /RECRUITER_OFFERED/, "CandidateDetail.tsx must map RECRUITER_OFFERED")
  assert.match(detailFile, /OFFER_CONFIRMED/, "CandidateDetail.tsx must map OFFER_CONFIRMED")
  assert.match(detailFile, /Báo không bàn giao/, "CandidateDetail.tsx must support ProjectDeadline no-show reporting after deadline")
  assert.match(modalsFile, /PROJECT_NOT_DELIVERED_PRESET_REASONS/, "CandidateActionModals.tsx must provide ProjectDeadline preset reasons")
})
