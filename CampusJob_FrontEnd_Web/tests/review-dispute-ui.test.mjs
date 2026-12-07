import { test } from "node:test"
import assert from "node:assert/strict"
import { readFileSync } from "node:fs"
import { fileURLToPath } from "node:url"
import { join } from "node:path"

const root = fileURLToPath(new URL("..", import.meta.url))
const readSrc = (relPath) => readFileSync(join(root, relPath), "utf8")

test("Candidates.tsx: offline completion does not auto-open star review modal and sort label clarifies Project/Online", () => {
  const src = readSrc("src/pages/recruiter/Candidates.tsx")
  assert.match(src, /RATING:\s*"Đánh giá sao \(Dự án\/Online\)"/)
  assert.match(src, /if\s*\(meta\.isReviewEligible\)\s*\{[\s\S]*?type:\s*"review"/)
  assert.match(
    src,
    /Đánh giá sao chỉ áp dụng cho công việc Dự án \/ Freelance \/ Online/,
  )
})

test("CandidateDetail.tsx: hides other recruiters' internal jobTitle and enforces >= 3 threshold in fallback summary", () => {
  const src = readSrc("src/pages/recruiter/CandidateDetail.tsx")
  assert.match(src, /\{rev\.isCurrentRecruiter && rev\.jobTitle && \(/)
  assert.match(src, /Chỉ gồm đánh giá từ công việc Dự án \/ Freelance \/ Online/)
  assert.match(
    src,
    /detail\.averageRating && \(detail\.totalReviewsCount \?\? 0\) >= 3/,
  )
})

test("Notifications.tsx: routes seeker review and review-dispute resolution notices to /me?tab=reviews", () => {
  const src = readSrc("src/pages/seeker/Notifications.tsx")
  assert.match(
    src,
    /lowerTitle\.includes\("đánh giá"\)\s*\|\|\s*lowerBody\.includes\("về đánh giá"\)/,
  )
  assert.match(src, /navigate\("\/me\?tab=reviews"\)/)
})

test("Me.tsx & SeekerReviewsTab.tsx: syncs summary upward, supports load-more pagination, and renders reputation KPIs in public preview mode", () => {
  const meSrc = readSrc("src/pages/seeker/Me.tsx")
  const tabSrc = readSrc("src/pages/seeker/SeekerReviewsTab.tsx")
  assert.match(tabSrc, /onSummaryChangeRef\.current\?\.\(res\.summary\)/)
  assert.match(tabSrc, /data\?\.hasMore/)
  assert.match(tabSrc, /Xem thêm đánh giá/)
  assert.match(meSrc, /onSummaryChange=\{/)
  assert.match(meSrc, /Dải 3 chỉ số uy tín giống Nhà tuyển dụng nhìn thấy/)
})

test("manager/Reports.tsx: REVIEW accept action only offers hiding the review (Hướng 1)", () => {
  const reportsSrc = readSrc("src/pages/manager/Reports.tsx")
  assert.match(
    reportsSrc,
    /case "REVIEW":\s*\r?\n\s*return \["Gỡ\/ẩn đánh giá vi phạm"\]/,
  )
})
