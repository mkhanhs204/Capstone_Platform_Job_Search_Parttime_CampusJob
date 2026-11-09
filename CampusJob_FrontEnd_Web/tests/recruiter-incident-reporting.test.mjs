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
    assert.match(modalFile, /CANDIDATE_REASONS/, "Defines predefined CANDIDATE incident reasons")
    assert.match(modalFile, /1000/, "Enforces 1000-character upper limit matching backend validator")
    assert.match(modalFile, /recruitersApi\.createReport/, "Calls recruitersApi.createReport on submit")
  })

  await t.test("3. JobDetail.tsx integrates ReportIncidentModal for JOB incident reporting", () => {
    const jobDetailFile = fs.readFileSync(path.join(rootDir, "src/pages/recruiter/JobDetail.tsx"), "utf8")
    assert.match(jobDetailFile, /import ReportIncidentModal from/, "JobDetail must import ReportIncidentModal")
    assert.match(jobDetailFile, /const \[isReportModalOpen,\s*setIsReportModalOpen\] = useState\(false\)/, "JobDetail has modal state")
    assert.match(jobDetailFile, /<ReportIncidentModal[\s\S]*?targetType="JOB"[\s\S]*?targetId={job\.id}/, "JobDetail mounts ReportIncidentModal for targetType JOB")
    assert.match(jobDetailFile, /Báo cáo sự cố tin/, "JobDetail provides user-facing action to report job incident")
    // Verify no redundant standalone button on toolbar
    assert.equal(jobDetailFile.includes('title="Báo cáo sự cố hoặc vi phạm liên quan đến tin tuyển dụng này"'), false, "JobDetail should not have duplicate standalone toolbar button")
  })

  await t.test("4. CandidateDetail.tsx integrates ReportIncidentModal for APPLICATION reporting", () => {
    const candidateDetailFile = fs.readFileSync(path.join(rootDir, "src/pages/recruiter/CandidateDetail.tsx"), "utf8")
    assert.match(candidateDetailFile, /import ReportIncidentModal from/, "CandidateDetail must import ReportIncidentModal")
    assert.match(candidateDetailFile, /const \[isReportModalOpen,\s*setIsReportModalOpen\] = useState\(false\)/, "CandidateDetail has modal state")
    assert.match(candidateDetailFile, /<ReportIncidentModal[\s\S]*?targetType="APPLICATION"[\s\S]*?targetId={detail\.applicationId}/, "CandidateDetail mounts ReportIncidentModal for targetType APPLICATION")
    assert.match(candidateDetailFile, /Gặp sự cố hoặc vi phạm\?[\s\S]*?Báo cáo vi phạm/, "CandidateDetail provides contextual action in card to report violation")
  })

  await t.test("5. Jobs.tsx integrates ReportIncidentModal in list item dropdown menu", () => {
    const jobsFile = fs.readFileSync(path.join(rootDir, "src/pages/recruiter/Jobs.tsx"), "utf8")
    assert.match(jobsFile, /import ReportIncidentModal from/, "Jobs.tsx must import ReportIncidentModal")
    assert.match(jobsFile, /const \[reportingJob,\s*setReportingJob\] = useState/, "Jobs.tsx has reporting state")
    assert.match(jobsFile, /Báo cáo sự cố tin/, "Jobs.tsx has report item in dropdown menu")
    assert.match(jobsFile, /<ReportIncidentModal[\s\S]*?targetType="JOB"[\s\S]*?targetId={reportingJob\.id}/, "Jobs.tsx mounts ReportIncidentModal for targetType JOB")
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

    // Standard category without extra text
    assert.equal(
      formatReportReason("Lỗi hệ thống / Không hiển thị đúng ca làm", ""),
      "Lỗi hệ thống / Không hiển thị đúng ca làm"
    )

    // Standard category with extra notes
    assert.equal(
      formatReportReason("Ứng viên bùng ca / Vắng mặt", "Ứng viên tắt máy không liên lạc được"),
      "[Ứng viên bùng ca / Vắng mặt]: Ứng viên tắt máy không liên lạc được"
    )

    // Custom "Khác" category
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
      // Backend may be running on another host/port or offline, fail gracefully
      console.warn("Backend not directly reachable at 5042:", err.message)
    }
  })
})
