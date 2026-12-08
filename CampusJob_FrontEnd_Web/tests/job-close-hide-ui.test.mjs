import test from "node:test"
import assert from "node:assert/strict"
import fs from "node:fs"
import path from "node:path"

const root = path.resolve(process.cwd(), "src")
const read = (rel) => fs.readFileSync(path.join(root, rel), "utf8")

test("recruiterHelpers.getJobActionPermissions blocks closeJob during AI scanning or AI rejection", () => {
  const src = read("utils/recruiterHelpers.ts")
  const match = src.match(/const canCloseJob\s*=([\s\S]*?)return \{/)
  assert.ok(match, "canCloseJob definition should exist")
  assert.match(match[1], /!isAiScanning/, "canCloseJob must guard !isAiScanning")
  assert.match(match[1], /!isAiRejected/, "canCloseJob must guard !isAiRejected")
})

test("Recruiter Jobs page only renders hidden badge for Open unexpired approved jobs", () => {
  const src = read("pages/recruiter/Jobs.tsx")
  assert.match(
    src,
    /p\.isHidden\s*&&\s*normStatus === "Open"\s*&&\s*!isExpired\s*&&\s*!isChangesRequested\s*&&\s*!isMgrPending\s*&&\s*!isMgrRejected\s*&&\s*!isAiScanning\s*&&\s*!isAiRejected/,
    "Hidden badge should not appear alongside Closed/Expired/Pending/Rejected jobs",
  )
})

test("Recruiter CandidateDetail disables send offer when canSendOffer is false", () => {
  const src = read("pages/recruiter/CandidateDetail.tsx")
  assert.match(src, /detail\.canSendOffer === false/, "CandidateDetail must check detail.canSendOffer === false")
  assert.match(src, /disabled=\{isShiftFull \|\| detail\.canSendOffer === false\}/, "Offer button must be disabled")
})

test("SavedJobs JobCard & Applications hide apply link and prioritize unavailable badge over Urgent", () => {
  const card = read("components/JobCard.tsx")
  assert.ok(card.indexOf("{closed ? (") < card.indexOf(") : isUrgent ? ("), "Unavailable badge must precede Urgent badge")
  assert.match(card, /isHiddenSaved/, "JobCard must detect hidden saved jobs")
  assert.match(card, /if \(closed\)\s*\{\s*return <div className=\{cardClassName\}>\{cardInner\}<\/div>/, "Unavailable saved job card must not navigate to 404")

  const apps = read("pages/seeker/Applications.tsx")
  assert.match(apps, /isSavedUnavailable/, "Saved jobs tab must check unavailability")
  assert.match(apps, /Boolean\(j\.isHidden\)/, "Saved jobs tab must check isHidden")
})
