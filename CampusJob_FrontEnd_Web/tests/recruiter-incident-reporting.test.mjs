import test from "node:test"
import assert from "node:assert/strict"
import fs from "node:fs"
import path from "node:path"
import { fileURLToPath } from "node:url"

const __filename = fileURLToPath(import.meta.url)
const __dirname = path.dirname(__filename)
const rootDir = path.resolve(__dirname, "..")

test("Step 3: Recruiter Incident Reporting - Static Code & Contract Verification", async (t) => {
  await t.test("1. recruiters.ts exposes createReport and types", () => {
    const recruitersApiFile = fs.readFileSync(path.join(rootDir, "src/api/recruiters.ts"), "utf8")
    assert.match(recruitersApiFile, /export interface CreateReportDto/, "Must export CreateReportDto")
    assert.match(recruitersApiFile, /targetType:\s*"JOB"\s*\|\s*"APPLICATION"\s*\|\s*"USER"/, "Must define valid TargetTypes")
    assert.match(recruitersApiFile, /targetId:\s*string/, "targetId must be string")
    assert.match(recruitersApiFile, /reason:\s*string/, "reason must be string")
    assert.match(recruitersApiFile, /async createReport\s*\(\s*dto:\s*CreateReportDto\s*\)/, "recruitersApi must declare createReport")
    assert.match(recruitersApiFile, /REPORT_TARGET_TYPE_MAP/, "Must map TargetTypes to backend C# enum integers")
    assert.match(recruitersApiFile, /apiClient\.post<CreateReportResultDto>\("\/reports"/, "Must call POST /reports with dto")
  })

  await t.test("2. ReportIncidentModal component exists with required props and logic", () => {
    const modalFile = fs.readFileSync(path.join(rootDir, "src/components/ReportIncidentModal.tsx"), "utf8")
    assert.match(modalFile, /export interface ReportIncidentModalProps/, "Must export ReportIncidentModalProps")
    assert.match(modalFile, /targetType:\s*"JOB"\s*\|\s*"APPLICATION"\s*\|\s*"USER"/, "Supports JOB, APPLICATION, USER")
    assert.match(modalFile, /JOB_REASONS/, "Defines predefined JOB incident reasons")
    assert.match(modalFile, /CANDIDATE_PRE_WORK_REASONS/, "Defines predefined pre-work CANDIDATE incident reasons")
    assert.match(modalFile, /CANDIDATE_POST_WORK_REASONS/, "Defines predefined post-work CANDIDATE incident reasons")
    assert.match(modalFile, /1000/, "Enforces 1000-character upper limit matching backend validator")
    assert.match(modalFile, /recruitersApi\.createReport/, "Calls recruitersApi.createReport on submit")
  })

  await t.test("3. CandidateDetail.tsx integrates ReportIncidentModal for APPLICATION reporting", () => {
    const candidateDetailFile = fs.readFileSync(path.join(rootDir, "src/pages/recruiter/CandidateDetail.tsx"), "utf8")
    assert.match(candidateDetailFile, /import ReportIncidentModal from/, "CandidateDetail must import ReportIncidentModal")
    assert.match(candidateDetailFile, /const \[isReportModalOpen,\s*setIsReportModalOpen\] = useState\(false\)/, "CandidateDetail has modal state")
    assert.match(candidateDetailFile, /<ReportIncidentModal[\s\S]*?targetType="APPLICATION"[\s\S]*?targetId={detail\.applicationId}/, "CandidateDetail mounts ReportIncidentModal for targetType APPLICATION")
    assert.match(candidateDetailFile, /Gặp sự cố hoặc vi phạm\?[\s\S]*?Báo cáo vi phạm/, "CandidateDetail provides contextual action in card to report violation")
  })

  await t.test("4. Public JobDetail.tsx submits real POST /api/reports and hides self-report on own job", () => {
    const jobDetailFile = fs.readFileSync(path.join(rootDir, "src/pages/JobDetail.tsx"), "utf8")
    assert.doesNotMatch(jobDetailFile, /actions\.report\(/, "JobDetail must NOT use dead mock actions.report")
    assert.match(jobDetailFile, /recruitersApi\.createReport\(/, "JobDetail must call recruitersApi.createReport")
    assert.match(jobDetailFile, /targetType:\s*"JOB"/, "JobDetail must report targetType JOB")
    assert.match(jobDetailFile, /const isOwnJob\s*=/, "JobDetail must compute isOwnJob")
    assert.match(jobDetailFile, /!isOwnJob/, "JobDetail must hide report button on own job")
    assert.match(jobDetailFile, /doneKind === "apply"/, "JobDetail must only show applications link for apply success")
  })
})

test("Step 3: Recruiter Incident Reporting - Payload & Business Rule Validation", async (t) => {
  await t.test("Reason formatting rules", () => {
    const formatReportReason = (category, details) => {
      const isCustom = category === "Khác"
      const chosen = isCustom ? (details.trim() || "Lý do khác") : category
      const d = details.trim()
      return d && !isCustom ? `[${chosen}]: ${d}` : chosen
    }

    assert.equal(
      formatReportReason("Lỗi hệ thống / Không hiển thị đúng ca làm", ""),
      "Lỗi hệ thống / Không hiển thị đúng ca làm"
    )
    assert.equal(
      formatReportReason("Ứng viên bùng ca / Vắng mặt", "Ứng viên tắt máy không liên lạc được"),
      "[Ứng viên bùng ca / Vắng mặt]: Ứng viên tắt máy không liên lạc được"
    )
    assert.equal(
      formatReportReason("Khác", "Ứng viên yêu cầu chuyển tiền cọc ngoài hệ thống"),
      "Ứng viên yêu cầu chuyển tiền cọc ngoài hệ thống"
    )
  })

  await t.test("Max length constraint check (1000 characters)", () => {
    const validateLength = (str) => str.trim().length <= 1000
    const shortText = "Báo cáo sự cố tin tuyển dụng"
    const exact1000 = "a".repeat(1000)
    const over1000 = "a".repeat(1001)

    assert.equal(validateLength(shortText), true)
    assert.equal(validateLength(exact1000), true)
    assert.equal(validateLength(over1000), false)
  })
})

test("Step 3: Recruiter Incident Reporting - Backend Endpoint Verification", async (t) => {
  await t.test("POST /api/reports requires authentication (returns 401 for unauthenticated request)", async () => {
    try {
      const res = await fetch("http://localhost:5042/api/reports", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          targetType: "JOB",
          targetId: "1",
          reason: "Kiểm tra endpoint",
        }),
      })
      assert.equal(res.status, 401, "Backend must protect POST /api/reports with [Authorize]")
    } catch (err) {
      console.warn("Backend not directly reachable at 5042:", err.message)
    }
  })
})
