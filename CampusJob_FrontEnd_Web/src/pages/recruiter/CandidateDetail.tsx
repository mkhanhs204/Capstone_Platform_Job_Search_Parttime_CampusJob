import { useEffect, useMemo, useState } from "react"
import { Pill, RecruiterShell, Stars } from "../../components/recruiter"
import { ReviewCandidateModal } from "../../components/ReviewCandidateModal"
import { CandidateCompleteConfirmModal, CandidateNoShowModal } from "../../components/CandidateActionModals"
import { formatAiMatchPercentage, useAutoDismiss } from "../../utils/recruiterHelpers"
import { Card, Modal, SafeAvatar, areaCls, initials } from "../../components/seeker"
import { Button } from "../../components/ui"
import ReportIncidentModal from "../../components/ReportIncidentModal"
import { formatOfferDeadlineVi } from "../../api/offers"
import { useCandidateCvAccess } from "./useCandidateCvAccess"
import WorkExperienceDetails from "../../components/WorkExperienceDetails"
import {
  formatDaysOfWeekVi,
  getApplicationStatusBadge,
  getErrorMessage,
  getJobTypeBadge,
  getProficiencyLabel,
  JobType,
  normalizeApplicationStatus,
  normalizeCriterionMatchStatus,
  normalizeJobType,
  recruitersApi,
  type JobCandidateItemDto,
  type RecruiterCandidateDetailDto,
  type CandidateHistoricalReviewDto,
  type CandidateHistoricalReviewsResponseDto,
} from "../../api"
import {
  formatShiftTimeRange,
  formatWorkDateVi,
  getOvernightEndPeriodVi,
  getShiftIntervalMs,
  isNightShift,
  isOvernightShift,
  toShortTime,
} from "../../utils/shiftTimeHelper"

interface CandidateDetailProps {
  jobId: number
  applicationId: number
}

function formatGender(g: unknown): string | null {
  if (g === 0 || g === "0" || String(g ?? "").toUpperCase() === "MALE") return "Nam"
  if (g === 1 || g === "1" || String(g ?? "").toUpperCase() === "FEMALE") return "Nữ"
  if (g === 2 || g === "2" || String(g ?? "").toUpperCase() === "OTHER") return "Khác"
  return null
}

function formatStatusReason(reason: string | null | undefined): string | null {
  if (!reason) return null
  const r = reason.trim().toUpperCase()
  if (r === "SHIFT_COMPLETED") return "Đã hoàn thành ca làm việc theo đúng lịch hẹn."
  if (r === "AUTO_COMPLETED_AFTER_72H") return "Hệ thống tự động xác nhận hoàn thành (sau 72 giờ kết thúc ca / hạn dự án)."
  if (r === "CANDIDATE_NO_SHOW") return "Nhà tuyển dụng ghi nhận vắng mặt / không bàn giao công việc."
  if (r === "OFFER_EXPIRED") return "Lời mời nhận việc đã hết thời hạn phản hồi."
  if (r === "CANCELLED_CONFLICT") return "Hủy tự động do ứng viên đã chốt ca làm khác trùng khung giờ."
  if (r === "RECRUITER_REJECTED") return "Nhà tuyển dụng đã từ chối hồ sơ ứng tuyển."
  if (r === "RECRUITER_SENT_OFFER" || r === "RECRUITER_OFFERED" || r === "OFFER_SENT") return "Đã gửi lời mời nhận việc cho ứng viên."
  if (r === "CANDIDATE_ACCEPTED" || r === "OFFER_ACCEPTED" || r === "OFFER_CONFIRMED" || r === "JOBSEEKER_CONFIRMED") return "Ứng viên đã đồng ý nhận việc."
  if (r === "CANDIDATE_DECLINED" || r === "OFFER_DECLINED") return "Ứng viên đã từ chối lời mời nhận việc."
  if (r === "JOBSEEKER_APPLIED") return "Ứng viên đã nộp đơn ứng tuyển."
  if (r === "MANUAL_WITHDRAWAL") return "Ứng viên đã tự rút đơn ứng tuyển."
  return reason
}

function formatHistoryDetails(details?: string | null, reasonCode?: string | null): string {
  const text = (details || "").trim()

  // 1. Ánh xạ các câu tiếng Anh phổ biến từ database
  if (text.includes("Recruiter confirmed that the candidate completed the scheduled work shift")) {
    return "Nhà tuyển dụng đã xác nhận ứng viên hoàn thành ca làm việc theo đúng lịch."
  }
  if (text.includes("System automatically marked the work shift as completed after 72 hours") || text.includes("System completed the shift after 72 hours")) {
    return "Hệ thống tự động xác nhận hoàn thành ca / lịch làm việc (sau 72 giờ kết thúc)."
  }
  if (text === "Rejected by recruiter." || reasonCode === "RECRUITER_REJECTED") {
    return text === "Rejected by recruiter." ? "Nhà tuyển dụng đã từ chối hồ sơ ứng tuyển." : text
  }
  if (text.includes("System expired the unanswered offer")) {
    return "Hệ thống tự động hủy lời mời do ứng viên không phản hồi trước thời hạn."
  }
  if (text.startsWith("Job offer issued;")) {
    return "Đã gửi lời mời nhận việc và tạm giữ 1 vị trí cho ứng viên."
  }
  if (text.startsWith("Job offer issued. Expires at")) {
    const timeMatch = text.match(/Expires at\s+([^\s]+)/i)
    if (timeMatch && timeMatch[1]) {
      const timeStr = formatOfferDeadlineVi(timeMatch[1])
      return `Đã gửi lời mời nhận việc. Hạn phản hồi: ${timeStr}.`
    }
    return "Đã gửi lời mời nhận việc cho ứng viên."
  }

  // 2. Nếu có reasonCode mà text chưa có hoặc là mã code
  if (reasonCode === "SHIFT_COMPLETED") return "Đã hoàn thành ca làm việc theo đúng lịch."
  if (reasonCode === "AUTO_COMPLETED_AFTER_72H") return "Hệ thống tự động xác nhận hoàn thành (sau 72 giờ kết thúc ca / lịch làm việc)."
  if (reasonCode === "CANDIDATE_NO_SHOW") return text || "Nhà tuyển dụng ghi nhận vắng mặt / không bàn giao công việc."
  if (reasonCode === "RECRUITER_SENT_OFFER") return text || "Nhà tuyển dụng đã gửi lời mời nhận việc."
  if (reasonCode === "OFFER_EXPIRED") return "Lời mời nhận việc đã hết thời hạn phản hồi."
  if (reasonCode === "CANCELLED_CONFLICT") return "Hủy tự động do ứng viên đã chốt ca làm khác trùng khung giờ."
  if (reasonCode === "OFFER_ACCEPTED" || reasonCode === "CANDIDATE_ACCEPTED") return text || "Ứng viên đã đồng ý nhận việc."
  if (reasonCode === "OFFER_DECLINED" || reasonCode === "CANDIDATE_DECLINED") return text || "Ứng viên đã từ chối lời mời nhận việc."
  if (reasonCode === "JOBSEEKER_APPLIED") return text || "Ứng viên đã nộp đơn ứng tuyển."
  if (reasonCode === "MANUAL_WITHDRAWAL") return text || "Ứng viên đã tự rút đơn ứng tuyển."

  return text
}

function getStarLabel(rating: number): string {
  if (rating >= 5) return "Xuất sắc"
  if (rating === 4) return "Tốt"
  if (rating === 3) return "Đạt yêu cầu"
  if (rating === 2) return "Cần cải thiện"
  return "Không hài lòng"
}

function formatDateVi(iso: string | null | undefined): string {
  if (!iso) return "—"
  try {
    const d = new Date(iso)
    if (isNaN(d.getTime())) return iso
    return d.toLocaleDateString("vi-VN", {
      day: "2-digit",
      month: "2-digit",
      year: "numeric",
    })
  } catch {
    return iso
  }
}

function formatAiTaskStatus(status: unknown): [string, string] {
  const upper = String(status ?? "").toUpperCase()
  if (upper === "NOT_REQUIRED" || upper === "") {
    return ["Không yêu cầu AI", "bg-mist text-ink-soft"]
  }
  if (status === 0 || status === "0" || upper === "PENDING") {
    return ["Đang chờ phân tích AI", "bg-butter text-[#8a6a00]"]
  }
  if (status === 1 || status === "1" || upper === "PROCESSING") {
    return ["Đang xử lý AI", "bg-sky text-brand"]
  }
  if (status === 2 || status === "2" || upper === "COMPLETED") {
    return ["Đã phân tích AI", "bg-mint text-[#12793a]"]
  }
  if (status === 3 || status === "3" || upper === "FAILED") {
    return ["AI gián đoạn", "bg-pink text-[#b4235a]"]
  }
  if (status === 4 || status === "4" || upper === "MANUAL_REVIEW") {
    return ["Cần xem thủ công", "bg-butter text-[#8a6a00]"]
  }
  if (upper === "NOT_CONSENTED") {
    return ["Ứng viên không dùng AI", "bg-mist text-ink-soft"]
  }
  return ["Không yêu cầu AI", "bg-mist text-ink-soft"]
}

type PortfolioKind = "IMAGE" | "VIDEO" | "LINK"

function getPortfolioKind(mediaType?: string | number, mediaUrl?: string): PortfolioKind {
  const t = String(mediaType ?? "").toUpperCase()
  if (t === "VIDEO" || t === "1" || /\.(mp4|webm|mov|ogg)($|\?)/i.test(mediaUrl || "")) {
    return "VIDEO"
  }
  if (t === "LINK" || t === "2") {
    return "LINK"
  }
  if (t === "IMAGE" || t === "0" || /\.(jpg|jpeg|png|webp|gif|svg)($|\?)/i.test(mediaUrl || "")) {
    return "IMAGE"
  }
  if (/^https?:\/\//i.test(mediaUrl || "") && !/\.(jpg|jpeg|png|webp|gif|svg)($|\?)/i.test(mediaUrl || "")) {
    return "LINK"
  }
  return "IMAGE"
}

export default function RCandidateDetail({ jobId, applicationId }: CandidateDetailProps) {
  const [detail, setDetail] = useState<RecruiterCandidateDetailDto | null>(null)
  const [siblingApplications, setSiblingApplications] = useState<JobCandidateItemDto[]>([])
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [actionError, setActionError] = useState("")
  const [actionSuccess, setActionSuccess] = useState("")
  const [submitting, setSubmitting] = useState(false)

  useAutoDismiss(actionSuccess, () => setActionSuccess(""))
  const cvAccess = useCandidateCvAccess(jobId, applicationId)
  const [isReportModalOpen, setIsReportModalOpen] = useState(false)

  // Actions state
  const [actionPrompt, setActionPrompt] = useState<"" | "offer" | "reject" | "complete" | "noshow">("")
  const [reason, setReason] = useState("")
  const [rating, setRating] = useState(5)
  const [reviewComment, setReviewComment] = useState("")
  const [showReviewModal, setShowReviewModal] = useState(false)

  // Lịch sử đánh giá từ các NTD khác (Lazy Loading + Phân trang)
  const [showReviewsModal, setShowReviewsModal] = useState(false)
  const [reviewsData, setReviewsData] = useState<CandidateHistoricalReviewsResponseDto | null>(null)
  const [reviewsLoading, setReviewsLoading] = useState(false)
  const [reviewsLoadingMore, setReviewsLoadingMore] = useState(false)
  const [reviewsError, setReviewsError] = useState("")
  const [reEvaluatingAi, setReEvaluatingAi] = useState(false)
  const [leftTab, setLeftTab] = useState<"OVERVIEW" | "AI" | "EXPERIENCE">("OVERVIEW")

  const isAiInProgressStatus = (status: unknown): boolean => {
    const upper = String(status ?? "").trim().toUpperCase()
    return upper === "PENDING" || upper === "PROCESSING" || upper === "0" || upper === "1"
  }

  const handleReEvaluateAi = async (silent = false) => {
    if (!jobId || !applicationId || reEvaluatingAi) return
    setReEvaluatingAi(true)
    if (!silent) {
      setActionError("")
      setActionSuccess("")
    }
    try {
      const updated = await recruitersApi.reEvaluateCandidateAi(jobId, applicationId)
      setDetail(updated)
      if (!silent) {
        const aiUpper = String(updated.aiScreeningStatus ?? "").trim().toUpperCase()
        if (aiUpper === "COMPLETED" || aiUpper === "2") {
          setActionSuccess(
            "AI đã phân tích lại hồ sơ, sau khi đã che thông tin cá nhân của ứng viên."
          )
        } else if (isAiInProgressStatus(aiUpper)) {
          setActionSuccess(
            "Đã đưa yêu cầu chấm lại AI vào hàng chờ. Hệ thống đang phân tích và sẽ tự động cập nhật kết quả..."
          )
        } else if (aiUpper === "FAILED" || aiUpper === "3") {
          setActionError(
            "AI tạm thời gián đoạn khi phân tích lại hồ sơ này. Vui lòng thử lại sau ít phút."
          )
        } else {
          setActionSuccess("Đã cập nhật trạng thái sàng lọc AI cho hồ sơ ứng viên.")
        }
      }
    } catch (e) {
      if (!silent) {
        setActionError(getErrorMessage(e))
      }
    } finally {
      setReEvaluatingAi(false)
    }
  }

  const handleOpenReviewsModal = async () => {
    setShowReviewsModal(true)
    if (!reviewsData && !reviewsLoading) {
      setReviewsLoading(true)
      setReviewsError("")
      try {
        const res = await recruitersApi.getCandidateReviews(jobId, applicationId, {
          pageNumber: 1,
          pageSize: 20,
        })
        setReviewsData(res)
      } catch (e) {
        setReviewsError(getErrorMessage(e))
      } finally {
        setReviewsLoading(false)
      }
    }
  }

  const handleRefreshReviews = async () => {
    setReviewsLoading(true)
    setReviewsError("")
    try {
      const res = await recruitersApi.getCandidateReviews(jobId, applicationId, {
        pageNumber: 1,
        pageSize: 20,
      })
      setReviewsData(res)
    } catch (e) {
      setReviewsError(getErrorMessage(e))
    } finally {
      setReviewsLoading(false)
    }
  }

  const handleLoadMoreReviews = async () => {
    if (!reviewsData?.hasMore || reviewsLoadingMore || reviewsLoading) return
    const nextPage = (reviewsData.pageNumber ?? 1) + 1
    setReviewsLoadingMore(true)
    setReviewsError("")
    try {
      const res = await recruitersApi.getCandidateReviews(jobId, applicationId, {
        pageNumber: nextPage,
        pageSize: reviewsData.pageSize ?? 20,
      })
      setReviewsData((prev) => {
        if (!prev) return res
        const seen = new Set(prev.reviews.map((r) => r.reviewId))
        const appended = (res.reviews || []).filter((r) => !seen.has(r.reviewId))
        return {
          ...res,
          reviews: [...prev.reviews, ...appended],
        }
      })
    } catch (e) {
      setReviewsError(getErrorMessage(e))
    } finally {
      setReviewsLoadingMore(false)
    }
  }

  const fetchDetail = async () => {
    if (!jobId || !applicationId) {
      setErrorMsg("Đường dẫn hồ sơ ứng viên không hợp lệ.")
      setLoading(false)
      return
    }
    setLoading(true)
    setErrorMsg("")
    try {
      const data = await recruitersApi.getCandidateApplicationDetail(jobId, applicationId)
      setDetail(data)

      // Tải danh sách các ca khác mà ứng viên này đã đăng ký trong cùng tin tuyển dụng
      recruitersApi
        .getJobCandidates(jobId, { pageNumber: 1, pageSize: 100, sortBy: "NEWEST" })
        .then((res) => {
          const sameSeeker = (res.items || [])
            .filter((item) => item.jobSeekerId === data.jobSeekerId)
            .sort((a, b) =>
              `${a.workDate || ""}T${a.startTime || ""}`.localeCompare(
                `${b.workDate || ""}T${b.startTime || ""}`
              )
            )
          setSiblingApplications(sameSeeker)
        })
        .catch(() => {
          setSiblingApplications([])
        })
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    setReviewsData(null)
    setReviewsError("")
    setShowReviewsModal(false)
    setShowReviewModal(false)
    setIsReportModalOpen(false)
    setActionPrompt("")
    setActionError("")
    setActionSuccess("")
    setReason("")
    setRating(5)
    setReviewComment("")
    void fetchDetail()
  }, [jobId, applicationId])

  // Tự động cập nhật ngầm khi trạng thái AI Screening đang PENDING / PROCESSING
  useEffect(() => {
    if (!detail || !isAiInProgressStatus(detail.aiScreeningStatus)) return
    let cancelled = false
    let ticks = 0
    const timer = window.setInterval(async () => {
      ticks += 1
      if (ticks > 12) {
        window.clearInterval(timer)
        return
      }
      try {
        const latest = await recruitersApi.getCandidateApplicationDetail(jobId, applicationId)
        if (cancelled) return
        setDetail(latest)
        if (!isAiInProgressStatus(latest.aiScreeningStatus)) {
          window.clearInterval(timer)
        }
      } catch {
        // Bỏ qua lỗi mạng tạm thời trong quá trình polling
      }
    }, 5000)

    return () => {
      cancelled = true
      window.clearInterval(timer)
    }
  }, [jobId, applicationId, detail?.aiScreeningStatus])

  const otherPendingSiblings = useMemo(
    () =>
      siblingApplications.filter(
        (s) => s.applicationId !== applicationId && normalizeApplicationStatus(s.status) === "Pending"
      ),
    [siblingApplications, applicationId]
  )

  const handleSendOffer = async () => {
    setSubmitting(true)
    setActionError("")
    setActionSuccess("")
    try {
      await recruitersApi.sendJobOffer(jobId, applicationId)
      setActionPrompt("")
      setActionSuccess("Đã gửi lời mời nhận việc thành công.")
      await fetchDetail()
    } catch (e) {
      setActionError(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleReject = async () => {
    if (reason.trim().length > 500) {
      setActionError("Lý do từ chối không được vượt quá 500 ký tự.")
      return
    }
    setSubmitting(true)
    setActionError("")
    setActionSuccess("")
    try {
      await recruitersApi.rejectCandidate(jobId, applicationId, reason.trim() || null)
      setActionPrompt("")
      setReason("")
      setActionSuccess("Đã từ chối đơn ứng tuyển thành công.")
      await fetchDetail()
    } catch (e) {
      setActionError(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleComplete = async () => {
    setSubmitting(true)
    setActionError("")
    setActionSuccess("")
    try {
      await recruitersApi.confirmJobCompletion(jobId, applicationId)
      setActionPrompt("")
      setActionSuccess("Đã xác nhận hoàn thành công việc thành công.")
      await fetchDetail()
      // Chỉ tự động mở Modal Đánh giá đối với công việc Online / Dự án
      const reviewEligible = detail
        ? (detail.isReviewEligible ?? (Boolean(detail.isRemote) || normalizeJobType(detail.jobType) === JobType.ProjectDeadline))
        : false
      if (reviewEligible) {
        setShowReviewModal(true)
      }
    } catch (e) {
      setActionError(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleNoShow = async () => {
    const isProjectAction = detail ? normalizeJobType(detail.jobType) === JobType.ProjectDeadline : false
    const actionLabel = isProjectAction ? "không bàn giao dự án" : "vắng mặt"
    if (!reason.trim()) {
      setActionError(`Vui lòng nhập ghi chú xác nhận ứng viên ${actionLabel}.`)
      return
    }
    if (reason.trim().length < 5) {
      setActionError(`Lý do báo ${actionLabel} cần ít nhất 5 ký tự để đảm bảo tính minh bạch.`)
      return
    }
    if (reason.trim().length > 500) {
      setActionError(`Lý do báo ${actionLabel} không được vượt quá 500 ký tự.`)
      return
    }
    setSubmitting(true)
    setActionError("")
    setActionSuccess("")
    try {
      await recruitersApi.reportCandidateNoShow(jobId, applicationId, reason.trim())
      setActionPrompt("")
      setReason("")
      setActionSuccess(`Đã ghi nhận ứng viên ${actionLabel} thành công.`)
      await fetchDetail()
    } catch (e) {
      setActionError(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleReview = async () => {
    if (reviewComment.trim().length > 1000) {
      setActionError("Nhận xét đánh giá không được vượt quá 1000 ký tự.")
      return
    }
    setSubmitting(true)
    setActionError("")
    setActionSuccess("")
    try {
      await recruitersApi.reviewCandidate(jobId, applicationId, {
        rating,
        comment: reviewComment.trim() || undefined,
      })
      setReviewComment("")
      setShowReviewModal(false)
      setActionSuccess("Đã gửi đánh giá cho ứng viên thành công.")
      setReviewsData(null)
      await fetchDetail()
    } catch (e) {
      setActionError(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  if (loading) {
    return (
      <RecruiterShell active="candidates" title="Chi tiết hồ sơ ứng viên">
        <div className="py-20 text-center text-ink-soft">
          Đang tải hồ sơ ứng viên và kết quả đánh giá AI...
        </div>
      </RecruiterShell>
    )
  }

  if (errorMsg || !detail) {
    return (
      <RecruiterShell active="candidates" title="Không tìm thấy hồ sơ">
        <div className="py-12 text-center">
          <p className="mb-4 text-sm font-semibold text-danger">
            {errorMsg || "Hồ sơ ứng tuyển không tồn tại hoặc bạn không có quyền truy cập."}
          </p>
          <a
            href={jobId ? `/r/candidates?jobId=${jobId}` : "/r/candidates"}
            className="text-sm font-bold text-brand hover:underline"
          >
            ← Quay lại danh sách ứng viên
          </a>
        </div>
      </RecruiterShell>
    )
  }

  const isRecurring =
    normalizeJobType(detail.jobType) === JobType.RecurringParttime || Boolean(detail.jobRecurringShiftId)
  const isProject =
    normalizeJobType(detail.jobType) === JobType.ProjectDeadline ||
    (!detail.jobTimeSlotId && !detail.jobRecurringShiftId)
  const jobType = isProject ? JobType.ProjectDeadline : isRecurring ? JobType.RecurringParttime : JobType.SpecificShift
  const normStatus = normalizeApplicationStatus(detail.status)
  const statusBadge = getApplicationStatusBadge(detail.status, jobType)
  const aiStatusBadge = formatAiTaskStatus(detail.aiScreeningStatus)
  const isPending = normStatus === "Pending"
  const isOffered = normStatus === "Offered"
  const isConfirmed = normStatus === "Confirmed"
  const isCompleted = normStatus === "Completed"
  const isContactUnlocked =
    normStatus === "Confirmed" || normStatus === "Completed" || normStatus === "NoShow"

  const workDateStr = detail.workDate || ""
  const startTimeStr = detail.startTime || ""
  const endTimeStr = detail.endTime || ""
  const introText = detail.selfIntroduction || ""
  const genderLabel = formatGender(detail.gender)

  const isOvernight = isOvernightShift(startTimeStr, endTimeStr)
  const isNight = isNightShift(startTimeStr, endTimeStr)
  const workStartsAtMs = detail.workStartsAtUtc ? Date.parse(detail.workStartsAtUtc) : NaN
  const workEndsAtMs = detail.workEndsAtUtc ? Date.parse(detail.workEndsAtUtc) : NaN
  const firstShiftEndsAtMs = detail.firstShiftEndsAtUtc ? Date.parse(detail.firstShiftEndsAtUtc) : NaN
  const fallbackInterval = !isRecurring && !isProject
    ? getShiftIntervalMs(workDateStr, startTimeStr, endTimeStr)
    : null
  const shiftStartMs = Number.isFinite(workStartsAtMs)
    ? workStartsAtMs
    : fallbackInterval?.startMs ?? null
  const shiftEndMs = Number.isFinite(workEndsAtMs)
    ? workEndsAtMs
    : fallbackInterval?.endMs ?? null
  const firstShiftEndMs = isRecurring
    ? (Number.isFinite(firstShiftEndsAtMs) ? firstShiftEndsAtMs : shiftEndMs)
    : shiftEndMs

  const nowMs = Date.now()
  const isShiftEnded = isProject || (shiftEndMs !== null && nowMs >= shiftEndMs)
  const canComplete = isProject || (isRecurring
    ? firstShiftEndMs !== null && nowMs >= firstShiftEndMs
    : isShiftEnded)
  const projectDeadlineMs = isProject && detail.deadline ? Date.parse(detail.deadline) : NaN
  const graceAnchorMs = isProject
    ? (Number.isFinite(projectDeadlineMs) ? projectDeadlineMs : null)
    : shiftEndMs
  const isGraceExpired = graceAnchorMs !== null
    && nowMs >= graceAnchorMs + 72 * 60 * 60 * 1000
  const canReportNoShow = !isGraceExpired && (isProject
    ? (Number.isFinite(projectDeadlineMs) && nowMs >= projectDeadlineMs)
    : (shiftStartMs !== null && nowMs >= shiftStartMs))

  const shiftVacancies = detail.shiftVacancies || 0
  const shiftConfirmed = detail.shiftConfirmedCount || 0
  const shiftOffered = detail.shiftActiveOfferedCount || 0
  const shiftAvailable = Math.max(0, shiftVacancies - shiftConfirmed - shiftOffered)
  const isShiftFull = shiftVacancies > 0 && shiftAvailable <= 0
  const shiftFillPct = shiftVacancies > 0 ? Math.min(100, Math.round((shiftConfirmed / shiftVacancies) * 100)) : 0

  // Tiêu chí nhà tuyển dụng tự xem không được đếm vào đạt / không đạt.
  const scoredEvaluations = (detail.criteriaEvaluations || []).filter((cr) => cr.evaluatedBy !== "RECRUITER")
  const matchedCount = scoredEvaluations.filter(
    (cr) => normalizeCriterionMatchStatus(cr.matchStatus ?? cr.status) === "MATCH"
  ).length
  const totalCriteria = detail.criteriaEvaluations?.length || 0
  const matchPercentage = detail.aiMatchPercentage
  const screeningRecommendation = detail.aiScreeningRecommendation
  const notSuitable = screeningRecommendation === "REQUIRED_CRITERIA_NOT_MET"
  const needsVerification = screeningRecommendation === "NEEDS_VERIFICATION"
  const screeningOutcome = notSuitable ? "Không phù hợp" : needsVerification ? "Cần xác minh" : null
  const matchPercentageLabel = matchPercentage == null ? null : formatAiMatchPercentage(matchPercentage)
  const suitabilityLabel = screeningOutcome ?? (matchPercentageLabel ? `${matchPercentageLabel} phù hợp` : null)
  const suitabilityColor = notSuitable ? "text-danger" : needsVerification ? "text-amber-800" : "text-brand"
  const screeningRecommendationLabel = screeningRecommendation ? {
    PRIORITY_REVIEW: "Ưu tiên xem",
    REVIEW: "Xem xét thêm",
    NEEDS_VERIFICATION: "Cần xác minh tiêu chí bắt buộc",
    REQUIRED_CRITERIA_NOT_MET: "Chưa đạt tiêu chí bắt buộc",
  }[screeningRecommendation] : null

  const aiStatusText = String(detail.aiScreeningStatus ?? "").toUpperCase()
  const aiNotice = aiStatusText === "NOT_CONSENTED"
    ? "Ứng viên không dùng AI — Hãy xem hồ sơ trực tiếp."
    : aiStatusText !== "MANUAL_REVIEW"
    ? null
    : detail.aiManualReviewReason === "PERSONAL_DATA_DETECTED"
    ? "Cần xem thủ công — Hồ sơ còn thông tin cá nhân chưa che được nên không gửi cho AI. Hãy xem hồ sơ trực tiếp."
    : detail.aiManualReviewReason === "CV_UNAVAILABLE"
    ? "Cần xem thủ công — Không mở được CV đã nộp. Hãy xem hồ sơ trực tiếp."
    : "Cần xem thủ công — AI không đọc được CV này. Hãy mở CV để xem."

  const birthYearAndAge = (() => {
    if (!detail.dateOfBirth) return null
    const d = new Date(detail.dateOfBirth)
    if (isNaN(d.getTime())) return null
    const birthYear = d.getFullYear()
    const now = new Date()
    const ageByYear = Math.max(0, now.getFullYear() - birthYear)
    return {
      dateStr: formatDateVi(detail.dateOfBirth),
      birthYear,
      ageByYear,
    }
  })()

  const skillsSummaryList = (detail.skills || []).map((s) =>
    typeof s === "string"
      ? s
      : `${s.skillName}${
          s.proficiencyLevel !== undefined && s.proficiencyLevel !== null
            ? ` (${getProficiencyLabel(s.proficiencyLevel)})`
            : ""
        }`
  )

  const workExperiencesSummaryList = (detail.workExperiences || []).map(
    (w) => `${w.role} tại ${w.organization}`
  )

  const aiFullProfileConclusion = (() => {
    const parts: string[] = []
    const demographicBits: string[] = []
    if (genderLabel) demographicBits.push(`giới tính ${genderLabel}`)
    if (birthYearAndAge) {
      demographicBits.push(
        `sinh ngày ${birthYearAndAge.dateStr} (năm sinh ${birthYearAndAge.birthYear}, ${birthYearAndAge.ageByYear} tuổi)`
      )
    }
    if (detail.address) demographicBits.push(`cư trú tại ${detail.address}`)

    parts.push(
      `Ứng viên ${detail.fullName}${
        demographicBits.length > 0 ? ` (${demographicBits.join(" · ")})` : ""
      }.`
    )

    if (skillsSummaryList.length > 0) {
      parts.push(`Kỹ năng trên hồ sơ: ${skillsSummaryList.join(", ")}.`)
    } else {
      parts.push("Chưa cập nhật danh sách kỹ năng chuyên môn trên hồ sơ.")
    }

    if (workExperiencesSummaryList.length > 0) {
      parts.push(
        `Kinh nghiệm làm việc đã khai báo (${workExperiencesSummaryList.length}): ${workExperiencesSummaryList.join("; ")}.`
      )
    } else {
      parts.push("Chưa khai báo mục kinh nghiệm làm việc trên hệ thống.")
    }

    const repText = `Lịch sử uy tín trên CampusJob: hoàn thành ${
      detail.completedShiftsCount ?? 0
    } công việc, vắng mặt ${detail.noShowCount ?? 0} lần (12 tháng gần nhất)${
      detail.averageRating && (detail.totalReviewsCount ?? 0) >= 3
        ? `, điểm đánh giá công việc Dự án / Freelance / Online ★ ${detail.averageRating.toFixed(1)}/5.0 (${
            detail.totalReviewsCount
          } lượt)`
        : ""
    }.`
    parts.push(repText)

    const attachmentBits: string[] = []
    attachmentBits.push(detail.cvSnapshotUrl ? "có đính kèm CV PDF" : "không đính kèm file CV")
    if (detail.coverLetter) attachmentBits.push("có lời nhắn từ ứng viên")
    if (detail.portfolioMedia && detail.portfolioMedia.length > 0) {
      attachmentBits.push(`${detail.portfolioMedia.length} minh chứng Portfolio`)
    }
    parts.push(`Hồ sơ nộp kèm: ${attachmentBits.join(", ")}.`)

    if (scoredEvaluations.some((cr) => (cr.matchStatus ?? cr.status) != null)) {
      parts.push(
        `Kết luận đối chiếu: Đạt ${matchedCount}/${scoredEvaluations.length} tiêu chí được chấm.`
      )
    }
    return parts.join(" ")
  })()


  const backToCandidatesHref = `/r/candidates?jobId=${detail.jobId}${
    detail.jobRecurringShiftId
      ? `&recurringShiftId=${detail.jobRecurringShiftId}`
      : detail.jobTimeSlotId
      ? `&shiftId=${detail.jobTimeSlotId}`
      : ""
  }`

  return (
    <RecruiterShell
      active="candidates"
      title={detail.fullName}
      intro={`Ứng tuyển vị trí "${
        detail.jobTitle || "Tin tuyển dụng"
      }" · Nộp ngày ${formatDateVi(detail.appliedAtUtc)}`}
      action={
        <div className="flex flex-wrap items-center gap-2.5">
          <a
            href={backToCandidatesHref}
            className="rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
          >
            ← Danh sách ứng viên
          </a>
          <a
            href={`/r/job/${detail.jobId}`}
            className="rounded-full bg-sky px-4 py-2 text-sm font-bold text-brand hover:bg-brand hover:text-white transition-colors"
          >
            Chi tiết tin tuyển dụng
          </a>
        </div>
      }
    >
      {actionSuccess && (
        <div className="mb-6 flex items-center justify-between gap-3 rounded-2xl border border-emerald-200 bg-mint/40 p-4 text-sm font-bold text-[#12793a]">
          <span>✓ {actionSuccess}</span>
          <button
            type="button"
            onClick={() => setActionSuccess("")}
            className="shrink-0 text-xs font-bold text-[#12793a]/70 hover:text-[#12793a] cursor-pointer"
          >
            ✕
          </button>
        </div>
      )}

      {actionError && (
        <div className="mb-6 flex items-center justify-between gap-3 rounded-2xl border border-danger/30 bg-danger/10 p-4 text-sm font-semibold text-danger">
          <span>⚠️ {actionError}</span>
          <button
            type="button"
            onClick={() => setActionError("")}
            className="shrink-0 text-xs font-bold text-danger/70 hover:text-danger cursor-pointer"
          >
            ✕
          </button>
        </div>
      )}

      {/* BỐ CỤC 2 CỘT RÕ RÀNG, THOÁNG ĐÃNG */}
      <div className="grid gap-6 lg:grid-cols-[1fr_340px] xl:grid-cols-[1fr_370px] items-start">
        {/* CỘT TRÁI (2/3): Hồ sơ, Phân tích AI, Kỹ năng & CV */}
        <div className="min-w-0 space-y-6">
          <div className="@container rounded-2xl border border-rule bg-white p-2 shadow-2xs">
            <div
              className="grid grid-cols-3 gap-1 rounded-xl bg-mist/50 p-1"
              role="tablist"
              aria-label="Các mục hồ sơ ứng viên"
            >
              {[
                {
                  key: "OVERVIEW" as const,
                  label: "Tổng quan",
                  badge: null as string | null,
                  icon: (
                    <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                      <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
                      <circle cx="12" cy="7" r="4" />
                    </svg>
                  ),
                },
                {
                  key: "AI" as const,
                  label: "Đánh giá AI",
                  badge: screeningOutcome ?? matchPercentageLabel,
                  icon: (
                    <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                      <path d="M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9L12 3z" />
                    </svg>
                  ),
                },
                {
                  key: "EXPERIENCE" as const,
                  label: "Kinh nghiệm & CV",
                  badge: null as string | null,
                  icon: (
                    <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                      <rect x="2" y="7" width="20" height="14" rx="2" />
                      <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                    </svg>
                  ),
                },
              ].map((tab, index, tabs) => {
                const isActive = leftTab === tab.key
                return (
                  <button
                    key={tab.key}
                    id={`candidate-profile-tab-${tab.key}`}
                    type="button"
                    role="tab"
                    aria-selected={isActive}
                    aria-controls="candidate-profile-panel"
                    tabIndex={isActive ? 0 : -1}
                    onClick={() => setLeftTab(tab.key)}
                    onKeyDown={(event) => {
                      let nextIndex
                      switch (event.key) {
                        case "ArrowLeft":
                          nextIndex = (index + tabs.length - 1) % tabs.length
                          break
                        case "ArrowRight":
                          nextIndex = (index + 1) % tabs.length
                          break
                        case "Home":
                          nextIndex = 0
                          break
                        case "End":
                          nextIndex = tabs.length - 1
                          break
                        default:
                          return
                      }
                      event.preventDefault()
                      const nextTab = tabs[nextIndex]
                      setLeftTab(nextTab.key)
                      document.getElementById(`candidate-profile-tab-${nextTab.key}`)?.focus()
                    }}
                    className={`relative flex min-h-12 min-w-0 cursor-pointer items-center justify-center gap-1.5 rounded-lg border px-2 py-2 text-center text-xs font-semibold leading-tight transition-colors focus-visible:z-10 ${
                      isActive
                        ? "border-brand/20 bg-white text-brand shadow-2xs"
                        : "border-transparent text-ink-soft hover:bg-white/80 hover:text-navy"
                    }`}
                  >
                    <span className="hidden shrink-0 @min-[26rem]:block">{tab.icon}</span>
                    <span className="flex min-w-0 flex-wrap items-center justify-center gap-x-1.5 gap-y-0.5">
                      <span>{tab.label}</span>
                      {tab.badge && (
                        <span
                          className={`rounded-full px-1.5 py-0.5 text-[11px] font-bold tabular-nums ${
                            isActive ? "bg-brand text-white" : "bg-sky text-brand-deep"
                          }`}
                        >
                          {tab.badge}
                        </span>
                      )}
                    </span>
                  </button>
                )
              })}
            </div>
          </div>

          <div
            id="candidate-profile-panel"
            role="tabpanel"
            aria-labelledby={`candidate-profile-tab-${leftTab}`}
            tabIndex={0}
            className="space-y-6 rounded-2xl"
          >
          {/* 1. Thông tin ứng viên & Uy tín */}
          {leftTab === "OVERVIEW" && (
          <div className="animate-in fade-in duration-200">
          <Card title="Thông tin cá nhân & Chỉ số uy tín">
            <div className="flex flex-col sm:flex-row items-start gap-5 border-b border-rule pb-6">
              <SafeAvatar
                src={detail.avatarUrl}
                alt={detail.fullName}
                className="size-20 shrink-0 rounded-3xl object-cover border border-rule"
                fallback={
                  <span className="grid size-20 shrink-0 place-items-center rounded-3xl bg-sun font-display text-2xl font-bold text-navy">
                    {initials(detail.fullName)}
                  </span>
                }
              />

              <div className="min-w-0 flex-1 w-full space-y-3">
                <div className="grid gap-4 sm:grid-cols-2">
                  <div className="rounded-xl bg-snow p-3">
                    <span className="block text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                      Email liên hệ
                    </span>
                    <p className="mt-1 text-sm font-semibold text-navy break-all">
                      {isContactUnlocked ? (
                        detail.email || "Chưa cập nhật"
                      ) : (
                        <span className="inline-flex items-center gap-1.5 text-ink-soft">
                          <span aria-hidden="true">🔒</span>
                          <span>Chưa mở quyền liên hệ</span>
                        </span>
                      )}
                    </p>
                  </div>

                  <div className="rounded-xl bg-snow p-3">
                    <span className="block text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                      Số điện thoại
                    </span>
                    <p className="mt-1 text-sm font-semibold text-navy">
                      {isContactUnlocked ? (
                        detail.phoneNumber || "Chưa cập nhật"
                      ) : (
                        <span className="inline-flex items-center gap-1.5 text-ink-soft">
                          <span aria-hidden="true">🔒</span>
                          <span>Chưa mở quyền liên hệ</span>
                        </span>
                      )}
                    </p>
                  </div>

                  <div className="rounded-xl bg-snow p-3">
                    <span className="block text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                      Giới tính & Ngày sinh
                    </span>
                    <p className="mt-1 text-sm font-semibold text-navy">
                      {genderLabel || "Chưa rõ"}
                      {detail.dateOfBirth
                        ? ` · ${formatDateVi(detail.dateOfBirth)}`
                        : ""}
                    </p>
                  </div>

                  <div className="rounded-xl bg-snow p-3">
                    <span className="block text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                      Địa chỉ hiện tại
                    </span>
                    <p className="mt-1 text-sm font-semibold text-navy">
                      {detail.address || "Chưa cập nhật"}
                    </p>
                  </div>
                </div>

                {!isContactUnlocked && (
                  <div className="flex items-center gap-2 rounded-xl border border-rule bg-snow/80 px-3.5 py-2 text-xs text-ink-soft">
                    <span className="shrink-0">{isOffered ? "⏳" : "🔒"}</span>
                    <span>
                      {isPending ? (
                        <>
                          Số điện thoại & Email đầy đủ sẽ tự động hiển thị sau khi bạn{" "}
                          <b className="text-navy">Gửi lời mời nhận việc</b> và ứng viên{" "}
                          <b className="text-navy">Xác nhận nhận việc</b> (bảo vệ quyền riêng tư theo chính sách tuyển dụng).
                        </>
                      ) : isOffered ? (
                        <>
                          Đang chờ ứng viên <b className="text-navy">Xác nhận nhận việc</b> để tự
                          động hiển thị đầy đủ Số điện thoại & Email.
                        </>
                      ) : (
                        <>
                          Thông tin liên hệ được ẩn tự động do đơn ứng tuyển không ở trạng thái xác nhận nhận việc.
                        </>
                      )}
                    </span>
                  </div>
                )}
              </div>
            </div>

            {/* 3 Thẻ thống kê uy tín */}
            <div className="mt-6 grid gap-4 sm:grid-cols-3">
              <div className="rounded-2xl border border-emerald-200/80 bg-emerald-50/60 p-4">
                <span className="block text-xs font-semibold text-emerald-900/80">Công việc hoàn thành</span>
                <p className="mt-1.5 font-display text-2xl font-extrabold text-[#12793a]">
                  {detail.completedShiftsCount ?? 0} <span className="text-sm font-semibold">việc</span>
                </p>
                <p className="mt-0.5 text-[11px] text-emerald-900/65">Toàn thời gian</p>
              </div>

              <div className="rounded-2xl border border-rose-200/80 bg-rose-50/60 p-4">
                <span className="block text-xs font-semibold text-rose-900/80">Vắng mặt (12 tháng)</span>
                <p className="mt-1.5 font-display text-2xl font-extrabold text-[#b4235a]">
                  {detail.noShowCount ?? 0} <span className="text-sm font-semibold">lần</span>
                </p>
                <p className="mt-0.5 text-[11px] text-rose-900/65">12 tháng gần nhất</p>
              </div>

              <div className="flex flex-col justify-between rounded-2xl border border-amber-200/80 bg-amber-50/60 p-4">
                <div>
                  <span className="block text-xs font-semibold text-amber-900/80">Đánh giá (Online / Dự án)</span>
                  <div className="mt-1.5 flex items-baseline gap-2">
                    <span className="font-display text-2xl font-extrabold text-[#b88700]">
                      ★ {detail.averageRating ? detail.averageRating.toFixed(1) : "—"}
                    </span>
                    <span className="text-xs text-ink-soft">
                      ({detail.totalReviewsCount ?? 0} lượt)
                    </span>
                  </div>
                </div>
                {(detail.totalReviewsCount ?? 0) > 0 && (
                  <button
                    type="button"
                    onClick={() => void handleOpenReviewsModal()}
                    className="mt-2 inline-flex items-center gap-1 text-xs font-semibold text-brand hover:underline focus:outline-none cursor-pointer"
                  >
                    <span>Xem nhận xét</span>
                    <span aria-hidden="true">&rarr;</span>
                  </button>
                )}
              </div>
            </div>

            {introText && (
              <div className="mt-6">
                <span className="mb-2 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                  Giới thiệu bản thân
                </span>
                <p className="rounded-2xl border border-rule bg-snow/50 p-4 text-sm leading-relaxed text-ink whitespace-pre-line">
                  {introText}
                </p>
              </div>
            )}
          </Card>

          </div>
          )}

          {/* 2. Kết quả Sàng lọc & Đánh giá bằng AI */}
          {(leftTab === "AI" || leftTab === "OVERVIEW") && (
          <div className="animate-in fade-in duration-200">
          <Card
            title="Đánh giá mức độ phù hợp (AI)"
            aside={
              <div className="flex flex-wrap items-center gap-2">
                {totalCriteria > 0 ? (
                  <>
                    <Pill t={aiStatusBadge} />
                    {detail.hasAiConsent !== false && <button
                      type="button"
                      disabled={reEvaluatingAi}
                      onClick={() => void handleReEvaluateAi(false)}
                      className="inline-flex items-center gap-1.5 rounded-full border border-brand/30 bg-sky/70 px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors disabled:opacity-50 cursor-pointer"
                      title="Chạy lại AI đánh giá hồ sơ"
                    >
                      <span>{reEvaluatingAi ? "⏳" : "✨"}</span>
                      <span>{reEvaluatingAi ? "Đang phân tích..." : "Phân tích lại"}</span>
                    </button>}
                  </>
                ) : (
                  <span className="rounded-full bg-indigo-50 border border-indigo-200 px-3 py-1 text-xs font-bold text-indigo-700">
                    Tóm tắt tự động
                  </span>
                )}
              </div>
            }
          >
            {aiNotice && (
              <p role="status" className="mb-3 rounded-2xl border border-butter bg-butter/40 px-3.5 py-2.5 text-xs font-semibold text-navy">
                {aiNotice}
              </p>
            )}
            {detail.criteriaEvaluations && detail.criteriaEvaluations.length > 0 ? (
              (() => {
                const evaluatedCount = scoredEvaluations.filter((cr) => (cr.matchStatus ?? cr.status) != null).length
                if (evaluatedCount === 0) return null
                const noMatchCount = scoredEvaluations.filter(
                  (cr) => normalizeCriterionMatchStatus(cr.matchStatus ?? cr.status) === "NO_MATCH"
                ).length
                const unknownCount = Math.max(0, evaluatedCount - matchedCount - noMatchCount)
                return (
                  <div className="mb-4 rounded-2xl border border-brand/20 bg-gradient-to-br from-sky/35 via-white to-indigo-50/40 p-4 space-y-2.5">
                    <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="inline-flex items-center gap-1 rounded-full bg-mint px-2.5 py-1 font-bold text-[#12793a]">
                          ✓ {matchedCount} Đạt
                        </span>
                        {noMatchCount > 0 && (
                          <span className="inline-flex items-center gap-1 rounded-full bg-pink px-2.5 py-1 font-bold text-[#b4235a]">
                            ✕ {noMatchCount} Không đạt
                          </span>
                        )}
                        {unknownCount > 0 && (
                          <span className="inline-flex items-center gap-1 rounded-full bg-butter px-2.5 py-1 font-bold text-[#8a6a00]">
                            ? {unknownCount} Chưa rõ
                          </span>
                        )}
                      </div>
                      {suitabilityLabel ? (
                        <span className={`text-sm font-bold tabular-nums ${suitabilityColor}`}>{suitabilityLabel}</span>
                      ) : (
                        <span className="font-medium text-ink-soft">Chưa có điểm phù hợp AI</span>
                      )}
                    </div>
                    {matchPercentage != null && screeningOutcome == null && (
                      <div aria-hidden="true" className="h-1.5 w-full overflow-hidden rounded-full border border-rule/60 bg-snow">
                        <div className="h-full rounded-full bg-brand transition-all duration-500" style={{ width: `${matchPercentage}%` }} />
                      </div>
                    )}
                    {screeningRecommendationLabel && (
                      <p className="text-xs font-semibold text-navy">{screeningRecommendationLabel}</p>
                    )}
                  </div>
                )
              })()
            ) : (
              <div className="space-y-3">
                <div className="grid gap-3 sm:grid-cols-2">
                  {/* Thẻ trái: Kỹ năng trên hồ sơ */}
                  <div className="rounded-2xl border border-brand/20 bg-sky/35 p-4 space-y-2.5">
                    <div className="flex items-center gap-2">
                      <span className="grid size-6 place-items-center rounded-lg bg-brand/15 text-brand">
                        <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
                          <path d="M13 2L3 14h9l-1 8 10-12h-9l1-8z" />
                        </svg>
                      </span>
                      <span className="font-display text-xs font-bold uppercase tracking-wider text-navy">
                        Kỹ năng trên hồ sơ
                      </span>
                    </div>
                    {skillsSummaryList.length > 0 ? (
                      <div className="flex flex-wrap gap-1.5">
                        {skillsSummaryList.map((skillText, idx) => (
                          <span
                            key={idx}
                            className="rounded-lg border border-brand/20 bg-white/90 px-2.5 py-1 text-xs font-semibold text-navy"
                          >
                            {skillText}
                          </span>
                        ))}
                      </div>
                    ) : (
                      <p className="text-xs italic text-ink-soft">
                        Ứng viên chưa khai báo kỹ năng.
                      </p>
                    )}
                  </div>

                  {/* Thẻ phải: Kinh nghiệm đã khai báo */}
                  <div className="rounded-2xl border border-indigo-200 bg-indigo-50/50 p-4 space-y-2.5">
                    <div className="flex items-center gap-2">
                      <span className="grid size-6 place-items-center rounded-lg bg-indigo-500/15 text-indigo-700">
                        <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
                          <rect x="2" y="7" width="20" height="14" rx="2" />
                          <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                        </svg>
                      </span>
                      <span className="font-display text-xs font-bold uppercase tracking-wider text-navy">
                        Kinh nghiệm đã khai báo
                      </span>
                    </div>
                    {workExperiencesSummaryList.length > 0 ? (
                      <ul className="space-y-1.5 text-xs text-ink">
                        {workExperiencesSummaryList.map((expText, idx) => (
                          <li key={idx} className="flex items-start gap-2 leading-relaxed">
                            <span className="mt-1.5 size-1.5 shrink-0 rounded-full bg-indigo-500" />
                            <span className="font-medium text-navy">{expText}</span>
                          </li>
                        ))}
                      </ul>
                    ) : (
                      <p className="text-xs italic text-ink-soft">
                        Ứng viên chưa khai báo kinh nghiệm làm việc.
                      </p>
                    )}
                  </div>
                </div>

                <p className="rounded-xl border border-dashed border-rule bg-snow/80 px-3.5 py-2 text-xs text-ink-soft">
                  Tin này không cài đặt tiêu chí sàng lọc AI khi đăng tin.
                </p>
              </div>
            )}

            {detail.criteriaEvaluations && detail.criteriaEvaluations.length > 0 && (
              <div className="space-y-3">
                {detail.criteriaEvaluations.map((cr) => {
                  const normMatch = normalizeCriterionMatchStatus(cr.matchStatus ?? cr.status)
                  const byRecruiter = cr.evaluatedBy === "RECRUITER"
                  const bySystem = cr.evaluatedBy === "SYSTEM"
                  const notEvaluated = (cr.matchStatus ?? cr.status) == null
                  const matchBadge =
                    byRecruiter
                      ? ["Bạn tự xem", "bg-sky text-brand"]
                      : notEvaluated
                      ? ["Chưa chấm", "bg-mist text-ink-soft"]
                      : normMatch === "MATCH"
                      ? ["✓ Đạt", "bg-mint text-[#12793a]"]
                      : normMatch === "NO_MATCH"
                      ? ["✕ Không đạt", "bg-pink text-[#b4235a]"]
                      : ["? Chưa rõ", "bg-butter text-[#8a6a00]"]
                  const borderAccent =
                    byRecruiter || notEvaluated
                      ? "border-l-slate-300"
                      : normMatch === "MATCH"
                      ? "border-l-emerald-500"
                      : normMatch === "NO_MATCH"
                      ? "border-l-rose-500"
                      : "border-l-amber-400"
                  const reasonText = cr.aiReason || cr.reason

                  return (
                    <div
                      key={cr.criterionId}
                      className={`rounded-2xl border border-rule border-l-4 ${borderAccent} bg-white p-4 space-y-2`}
                    >
                      <div className="flex flex-wrap items-center justify-between gap-3">
                        <div className="flex flex-wrap items-center gap-2.5">
                          <span className="font-display text-sm font-bold text-navy">
                            {cr.criterionName}
                          </span>
                          <span
                            className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
                              cr.isRequired
                                ? "bg-pink/40 text-[#b4235a]"
                                : "bg-snow text-ink-soft border border-rule"
                            }`}
                          >
                            {cr.isRequired ? "Bắt buộc" : "Ưu tiên"}
                          </span>
                        </div>
                        <div className="flex flex-wrap items-center gap-2">
                          {bySystem && (
                            <span className="rounded-md border border-rule bg-snow px-2 py-0.5 text-[11px] font-semibold text-ink-soft">
                              Hệ thống xét
                            </span>
                          )}
                          <span className={`rounded-full px-3 py-1 text-xs font-bold ${matchBadge[1]}`}>
                            {matchBadge[0]}
                          </span>
                        </div>
                      </div>

                      {byRecruiter && (
                        <p className="text-xs text-ink-soft">Không tính vào điểm phù hợp</p>
                      )}

                      {!byRecruiter && (cr.weightPercentage != null || (matchPercentage != null && cr.matchPercentage != null)) && (
                        <div className="flex flex-wrap gap-x-3 gap-y-1 text-xs text-ink-soft">
                          {matchPercentage != null && cr.matchPercentage != null && (
                            <span>Điểm tiêu chí {formatAiMatchPercentage(cr.matchPercentage)}</span>
                          )}
                          {cr.weightPercentage != null && (
                            <span>Trọng số {formatAiMatchPercentage(cr.weightPercentage)}</span>
                          )}
                        </div>
                      )}

                      {cr.criterionValue && (
                        <p className="text-xs text-ink-soft leading-relaxed">
                          <b className="text-navy">Yêu cầu:</b> {cr.criterionValue}
                        </p>
                      )}

                      {reasonText && (
                        <div className="rounded-xl bg-snow p-3 text-xs leading-relaxed text-ink">
                          <b className="text-navy">{byRecruiter ? "Ghi chú:" : bySystem ? "Hệ thống:" : "Nhận xét AI:"}</b> {reasonText}
                        </div>
                      )}
                    </div>
                  )
                })}
              </div>
            )}
          </Card>
          </div>
          )}

          {/* 3. Kỹ năng, Kinh nghiệm làm việc & Hồ sơ CV / Portfolio */}
          {(leftTab === "EXPERIENCE" || leftTab === "OVERVIEW") && (
          <div className="space-y-6 animate-in fade-in duration-200">
          <Card title="Kỹ năng & Hồ sơ Đính kèm">
            <div className="space-y-6">
              <div>
                <span className="mb-2.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                  Kỹ năng chuyên môn ({detail.skills?.length || 0})
                </span>
                {detail.skills && detail.skills.length > 0 ? (
                  <div className="flex flex-wrap gap-2.5">
                    {detail.skills.map((s, idx) => {
                      if (typeof s === "string") {
                        return (
                          <span
                            key={idx}
                            className="rounded-xl border border-brand/20 bg-sky/40 px-3.5 py-2 text-xs font-semibold text-navy"
                          >
                            {s}
                          </span>
                        )
                      }
                      const profLabel =
                        s.proficiencyLevel !== undefined && s.proficiencyLevel !== null
                          ? getProficiencyLabel(s.proficiencyLevel)
                          : null
                      const isAdvanced = profLabel === "Nâng cao" || profLabel === "Thành thạo"
                      const isIntermediate = profLabel === "Trung cấp" || profLabel === "Khá"
                      const pillCls = isAdvanced
                        ? "border-brand/30 bg-sky/60 text-navy"
                        : isIntermediate
                        ? "border-indigo-200 bg-indigo-50/70 text-indigo-950"
                        : "border-rule bg-snow text-navy"
                      const levelCls = isAdvanced
                        ? "text-brand"
                        : isIntermediate
                        ? "text-indigo-700"
                        : "text-ink-soft"

                      return (
                        <span
                          key={s.skillId || idx}
                          className={`rounded-xl border px-3.5 py-2 text-xs font-semibold ${pillCls}`}
                        >
                          {s.skillName}
                          {profLabel && (
                            <span className={`ml-1.5 font-bold ${levelCls}`}>
                              · {profLabel}
                            </span>
                          )}
                        </span>
                      )
                    })}
                  </div>
                ) : (
                  <p className="text-xs text-ink-soft">Ứng viên chưa cập nhật danh sách kỹ năng.</p>
                )}
              </div>

              <div className="border-t border-rule pt-5">
                <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-snow/60 p-4">
                  <div className="flex flex-wrap items-center gap-2">
                    <p className="text-sm font-semibold text-navy">CV ứng tuyển</p>
                    <span className={`rounded-full px-2 py-0.5 text-xs font-medium ${detail.cvSnapshotUrl ? "bg-mint text-emerald-800" : "bg-mist text-ink-soft"}`}>
                      {detail.cvSnapshotUrl ? "Đã đính kèm" : "Chưa đính kèm"}
                    </span>
                  </div>

                  {detail.cvSnapshotUrl && (
                    <div className="flex flex-wrap items-center gap-2.5">
                      <button
                        type="button"
                        onClick={cvAccess.toggle}
                        disabled={cvAccess.loading}
                        className="rounded-full border border-brand/30 bg-white px-4 py-2 text-xs font-bold text-brand hover:bg-sky/60 transition-colors cursor-pointer disabled:opacity-50"
                      >
                        {cvAccess.loading ? "Đang tải..." : cvAccess.isOpen ? "Đóng CV" : "Xem CV"}
                      </button>
                      <button
                        type="button"
                        onClick={cvAccess.openInNewTab}
                        disabled={cvAccess.loading}
                        className="rounded-full bg-navy px-4 py-2 text-xs font-bold text-white hover:bg-brand transition-colors cursor-pointer disabled:opacity-50"
                      >
                        Mở tab mới ↗
                      </button>
                    </div>
                  )}
                </div>

                {cvAccess.error && (
                  <div className="mt-3 flex items-start gap-2.5 rounded-xl border border-amber-200 bg-amber-50/80 px-3.5 py-2.5 text-xs font-medium text-amber-900">
                    <span className="shrink-0 mt-0.5">⚠️</span>
                    <span>{cvAccess.error}</span>
                  </div>
                )}

                {cvAccess.isOpen && detail.cvSnapshotUrl && (
                  <div className="mt-4 overflow-hidden rounded-2xl border border-rule bg-white">
                    <iframe
                      src={cvAccess.src}
                      title="Xem CV ứng viên"
                      className="h-[560px] w-full"
                    />
                  </div>
                )}

                {detail.coverLetter && (
                  <div className="mt-4 rounded-2xl border border-brand/20 border-l-4 border-l-brand bg-sky/25 p-4 text-sm leading-relaxed text-ink">
                    <span className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-brand">
                      Lời nhắn từ ứng viên
                    </span>
                    "{detail.coverLetter}"
                  </div>
                )}
              </div>
            </div>
          </Card>

          {detail.workExperiences?.length > 0 && (
            <Card title={`Kinh nghiệm làm việc (${detail.workExperiences.length})`}>
              <ul className="space-y-3">
                {detail.workExperiences.map((item) => (
                  <li
                    key={item.id}
                    className="min-w-0 rounded-2xl border border-rule border-l-4 border-l-brand/70 bg-snow/70 p-4 transition-colors hover:bg-sky/20"
                  >
                    <WorkExperienceDetails
                      item={item}
                      context={{ kind: "candidate", jobId, applicationId }}
                    />
                  </li>
                ))}
              </ul>
            </Card>
          )}

          {/* 4. Portfolio Media (nếu có) */}
          {detail.portfolioMedia && detail.portfolioMedia.length > 0 && (
            <Card title={`Dự án & Minh chứng (${detail.portfolioMedia.length})`}>
              <div className="grid gap-4 sm:grid-cols-3">
                {detail.portfolioMedia.map((m) => {
                  const kind = getPortfolioKind(m.mediaType, m.mediaUrl)
                  return (
                    <a
                      key={m.id}
                      href={m.mediaUrl}
                      target="_blank"
                      rel="noreferrer"
                      className="group flex flex-col h-full overflow-hidden rounded-2xl border border-rule bg-snow transition hover:border-brand/40 hover:shadow-md"
                    >
                      {/* Media Header / Preview */}
                      {kind === "IMAGE" && (
                        <div className="relative aspect-video w-full overflow-hidden bg-snow">
                          <img
                            src={m.mediaUrl}
                            alt={m.caption || m.title || "Minh chứng dự án"}
                            className="h-full w-full object-cover transition-transform group-hover:scale-105"
                          />
                          <span className="absolute left-2.5 top-2.5 rounded-lg bg-navy/80 px-2 py-0.5 text-[10px] font-bold text-white shadow-sm backdrop-blur-sm">
                            Hình ảnh
                          </span>
                        </div>
                      )}

                      {kind === "VIDEO" && (
                        <div className="relative aspect-video w-full overflow-hidden bg-slate-900 flex items-center justify-center">
                          <video
                            src={m.mediaUrl}
                            preload="metadata"
                            className="h-full w-full object-cover opacity-85 transition-transform group-hover:scale-105"
                          />
                          <div className="absolute inset-0 flex items-center justify-center bg-black/35 transition group-hover:bg-black/20">
                            <div className="flex size-11 items-center justify-center rounded-full bg-brand text-white shadow-lg transition-transform group-hover:scale-110">
                              <svg className="size-5 fill-current ml-0.5" viewBox="0 0 24 24">
                                <path d="M8 5v14l11-7z" />
                              </svg>
                            </div>
                          </div>
                          <span className="absolute left-2.5 top-2.5 rounded-lg bg-purple-600/90 px-2 py-0.5 text-[10px] font-bold text-white shadow-sm backdrop-blur-sm">
                            Video clip
                          </span>
                        </div>
                      )}

                      {kind === "LINK" && (
                        <div className="relative aspect-video w-full overflow-hidden bg-gradient-to-br from-amber-50 to-orange-100 flex flex-col items-center justify-center p-4 text-center border-b border-rule">
                          <div className="flex size-11 items-center justify-center rounded-2xl bg-amber-500/10 text-amber-600 mb-2 transition-transform group-hover:scale-110">
                            <svg className="size-6" fill="none" viewBox="0 0 24 24" strokeWidth="2" stroke="currentColor">
                              <path strokeLinecap="round" strokeLinejoin="round" d="M13.19 8.688a4.5 4.5 0 011.242 7.244l-4.5 4.5a4.5 4.5 0 01-6.364-6.364l1.757-1.757m13.35-.622l1.757-1.757a4.5 4.5 0 00-6.364-6.364l-4.5 4.5a4.5 4.5 0 001.242 7.244" />
                            </svg>
                          </div>
                          <span className="text-[11px] font-semibold text-amber-900 line-clamp-1 break-all max-w-[90%]">
                            {(() => {
                              try {
                                return new URL(m.mediaUrl).hostname.replace(/^www\./, '')
                              } catch {
                                return "Liên kết ngoài"
                              }
                            })()}
                          </span>
                          <span className="absolute left-2.5 top-2.5 rounded-lg bg-amber-600/90 px-2 py-0.5 text-[10px] font-bold text-white shadow-sm backdrop-blur-sm">
                            Liên kết dự án ↗
                          </span>
                        </div>
                      )}

                      {/* Caption */}
                      <div className="flex flex-1 p-3.5">
                        <p
                          className="text-xs font-semibold leading-relaxed text-navy break-words"
                          title={m.caption || m.title || "Minh chứng dự án"}
                        >
                          {m.caption || m.title || "Minh chứng dự án"}
                        </p>
                      </div>
                    </a>
                  )
                })}
              </div>
            </Card>
          )}
          </div>
          )}
          </div>
        </div>

        {/* CỘT PHẢI (1/3): Quyết định tuyển dụng, Ca làm việc & Lịch sử */}
        <div className="space-y-6">
          {/* 5. Quyết định tuyển dụng & Ngữ cảnh ca làm việc */}
          <Card
            title="Quyết định tuyển dụng"
            aside={
              <div className="flex items-center gap-1.5">
                <Pill t={getJobTypeBadge(jobType)} />
                <Pill t={statusBadge} />
              </div>
            }
          >
            <div className="space-y-4">
              {/* Thông tin ca làm việc / nhóm ca / dự án đăng ký & Tiến độ chỉ tiêu */}
              <div className="rounded-2xl bg-snow border border-rule p-3.5 space-y-2.5">
                {isRecurring ? (
                  <div className="space-y-2 text-xs">
                    <div className="flex items-center justify-between">
                      <span className="font-semibold text-ink-soft">Nhóm ca làm việc</span>
                      <span className="font-bold text-brand">{detail.recurringShiftName || "Nhóm ca cố định"}</span>
                    </div>
                    {detail.recurringDaysOfWeek && (
                      <div className="flex items-center justify-between">
                        <span className="font-semibold text-ink-soft">Lịch trong tuần</span>
                        <span className="font-bold text-navy">{formatDaysOfWeekVi(detail.recurringDaysOfWeek)}</span>
                      </div>
                    )}
                    <div className="flex items-center justify-between">
                      <span className="font-semibold text-ink-soft">Khung giờ làm</span>
                      <span className="font-mono font-bold text-navy tabular-nums">
                        {toShortTime(startTimeStr)} – {toShortTime(endTimeStr)}
                      </span>
                    </div>
                    {detail.recurringStartDate && detail.recurringEndDate && (
                      <div className="flex items-center justify-between">
                        <span className="font-semibold text-ink-soft">Giai đoạn</span>
                        <span className="font-medium text-ink-soft">
                          {formatWorkDateVi(detail.recurringStartDate)} – {formatWorkDateVi(detail.recurringEndDate)}
                        </span>
                      </div>
                    )}
                  </div>
                ) : isProject ? (
                  <div className="space-y-2 text-xs">
                    <div className="flex items-center justify-between">
                      <span className="font-semibold text-ink-soft">Hình thức làm việc</span>
                      <span className="font-bold text-navy">
                        {detail.isRemote ? "🌐 Làm việc Online / Từ xa" : "📍 Làm việc trực tiếp"}
                      </span>
                    </div>
                    {detail.deadline && (
                      <div className="flex items-center justify-between">
                        <span className="font-semibold text-ink-soft">Hạn nộp sản phẩm</span>
                        <span className="font-bold text-navy">
                          {new Date(detail.deadline).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })} ·{" "}
                          {new Date(detail.deadline).toLocaleDateString("vi-VN", {
                            day: "2-digit",
                            month: "2-digit",
                            year: "numeric",
                          })}
                        </span>
                      </div>
                    )}
                  </div>
                ) : (
                  <div className="flex items-center justify-between text-xs">
                    <span className="font-semibold text-ink-soft">Ca làm đăng ký</span>
                    <span className="font-bold text-navy">
                      {workDateStr
                        ? new Date(workDateStr).toLocaleDateString("vi-VN", {
                            weekday: "short",
                            day: "2-digit",
                            month: "2-digit",
                            year: "numeric",
                          })
                        : "Chưa rõ"}{" "}
                      ·{" "}
                      <span className="text-brand">
                        <span className="font-mono tabular-nums">
                          {toShortTime(startTimeStr)} – {toShortTime(endTimeStr)}
                        </span>
                        {isOvernight && (
                          <span className="ml-1 font-sans font-semibold text-indigo-700">
                            ({getOvernightEndPeriodVi(endTimeStr)})
                          </span>
                        )}
                      </span>
                      {isNight && (
                        <span className="ml-1.5 inline-flex items-center rounded-full bg-indigo-50 border border-indigo-200 px-2 py-0.5 font-sans text-[10px] font-semibold text-indigo-700">
                          {isOvernight ? "Ca qua đêm" : "Ca đêm"}
                        </span>
                      )}
                    </span>
                  </div>
                )}

                {shiftVacancies > 0 && (
                  <div className="space-y-1.5 pt-2 border-t border-rule">
                    <div className="flex items-center justify-between text-xs">
                      <span className="text-ink-soft">Tiến độ lấp đầy</span>
                      <b className="text-navy">
                        {shiftConfirmed}/{shiftVacancies} chỉ tiêu
                      </b>
                    </div>
                    <div className="h-1.5 w-full overflow-hidden rounded-full bg-mist">
                      <div
                        className="h-full rounded-full bg-[#12793a] transition-all"
                        style={{ width: `${shiftFillPct}%` }}
                      />
                    </div>
                    <div className="grid grid-cols-3 gap-1.5 pt-0.5 text-center text-xs">
                      <div className="rounded-xl bg-emerald-50/70 border border-emerald-200/80 py-1.5 px-1.5">
                        <span className="block text-[10px] font-medium text-emerald-900/75">
                          {isProject ? "Đã tuyển" : isRecurring ? "Đã nhận việc" : "Đã chốt"}
                        </span>
                        <b className="text-[#12793a]">{shiftConfirmed}</b>
                      </div>
                      <div className="rounded-xl bg-amber-50/70 border border-amber-200/80 py-1.5 px-1.5">
                        <span className="block text-[10px] font-medium text-amber-900/75">
                          {isProject ? "Đang mời" : "Chờ phản hồi"}
                        </span>
                        <b className="text-[#8a6a00]">{shiftOffered}</b>
                      </div>
                      <div className="rounded-xl bg-sky/40 border border-brand/20 py-1.5 px-1.5">
                        <span className="block text-[10px] font-medium text-navy/75">Còn trống</span>
                        <b className={shiftAvailable === 0 ? "text-danger" : "text-brand"}>
                          {shiftAvailable}
                        </b>
                      </div>
                    </div>
                  </div>
                )}
              </div>

              {/* Danh sách các ca đã đăng ký - dạng pills ngang gọn gàng (Ca cụ thể & Part-time cố định) */}
              {!isProject && siblingApplications.length > 1 && (
                <div className="space-y-1.5 rounded-xl border border-indigo-100 bg-indigo-50/30 p-2.5 text-xs">
                  <div className="flex items-center justify-between text-[11px]">
                    <span className="font-bold text-indigo-900">
                      Các ca đã nộp ({siblingApplications.length}):
                    </span>
                    {otherPendingSiblings.length > 0 && (
                      <span className="text-[10px] font-bold text-[#8a6a00]">
                        {otherPendingSiblings.length + (isPending ? 1 : 0)} chờ duyệt
                      </span>
                    )}
                  </div>
                  <div className="max-h-28 overflow-y-auto flex flex-wrap gap-1.5 pr-0.5">
                    {siblingApplications.map((sib) => {
                      const isCurrent = sib.applicationId === applicationId
                      const sibStatus = normalizeApplicationStatus(sib.status)
                      const badgeCls = isCurrent
                        ? "bg-brand text-white border-brand font-bold shadow-2xs"
                        : sibStatus === "Confirmed" || sibStatus === "Completed"
                        ? "bg-mint/60 text-[#12793a] border-emerald-200"
                        : sibStatus === "Offered"
                        ? "bg-sky text-brand border-sky-300"
                        : sibStatus === "Pending"
                        ? "bg-butter/60 text-[#8a6a00] border-amber-200"
                        : "bg-snow text-ink-soft border-rule"
                      const dateLabel = sib.workDate
                        ? new Date(sib.workDate).toLocaleDateString("vi-VN", {
                            day: "2-digit",
                            month: "2-digit",
                          })
                        : "—"
                      const timeRange =
                        sib.startTime && sib.endTime
                          ? formatShiftTimeRange(sib.startTime, sib.endTime)
                          : ""
                      const baseLabel = sib.recurringShiftName ? sib.recurringShiftName : dateLabel
                      const pillLabel = timeRange ? `${baseLabel} (${timeRange})` : baseLabel
                      const sibStatusLabel = getApplicationStatusBadge(sib.status, jobType)[0]
                      return (
                        <a
                          key={sib.applicationId}
                          href={`/r/candidate/${jobId}/${sib.applicationId}`}
                          className={`rounded-md border px-2 py-0.5 text-[11px] transition ${badgeCls}`}
                          title={`${baseLabel}${timeRange ? ` (${timeRange})` : ""}: ${sibStatusLabel}`}
                        >
                          {pillLabel}
                        </a>
                      )
                    })}
                  </div>
                </div>
              )}

              {isOffered && (
                <div className="rounded-2xl border border-butter bg-butter/20 p-4 text-xs leading-relaxed text-[#8a6a00]">
                  <b>Đang chờ ứng viên phản hồi lời mời.</b>
                  {detail.offerExpiresAtUtc && (
                    <span className="block mt-1">
                      Hạn phản hồi:{" "}
                      <b>{formatOfferDeadlineVi(detail.offerExpiresAtUtc, true)}</b>
                    </span>
                  )}
                </div>
              )}

              {!isCompleted && detail.statusReason && (
                <div className="rounded-2xl border border-rule bg-snow p-3.5 text-xs text-ink">
                  <b className="text-navy">Ghi chú:</b> {formatStatusReason(detail.statusReason)}
                </div>
              )}

              {/* Hành động khi Pending */}
              {isPending && (
                <div className="space-y-3">
                  {detail.canSendOffer === false && (
                    <div className="rounded-2xl border border-amber-200 bg-amber-50/80 p-3 text-xs leading-relaxed text-amber-900">
                      Tin tuyển dụng đã đóng, hết hạn hoặc không còn mở tuyển nên không thể gửi thêm lời mời nhận việc.
                    </div>
                  )}
                  {actionPrompt === "" && (
                    <div className="grid gap-2.5">
                      <Button
                        onClick={() => {
                          setActionPrompt("offer")
                        }}
                        disabled={isShiftFull || detail.canSendOffer === false}
                        className="w-full justify-center"
                      >
                        {detail.canSendOffer === false
                          ? "Tin đã đóng / không thể gửi lời mời"
                          : isShiftFull
                          ? shiftConfirmed < shiftVacancies
                            ? "Đang giữ đủ chỗ (Chờ phản hồi)"
                            : isProject
                            ? "Đã đủ chỉ tiêu tuyển"
                            : isRecurring
                            ? "Kỳ làm việc đã đủ người"
                            : "Ca làm đã đủ người"
                          : "Gửi lời mời nhận việc"}
                      </Button>
                      <Button
                        variant="ghost"
                        onClick={() => {
                          setReason("")
                          setActionPrompt("reject")
                        }}
                        className="w-full justify-center !text-danger border border-rule"
                      >
                        Từ chối hồ sơ
                      </Button>
                    </div>
                  )}

                  {actionPrompt === "offer" && (
                    <div className="rounded-2xl border border-butter bg-butter/15 p-4 space-y-3">
                      <h5 className="text-sm font-bold text-navy">Xác nhận gửi lời mời?</h5>
                      <p className="text-xs text-ink-soft leading-relaxed">
                        {isProject
                          ? "Hệ thống sẽ giữ chỉ tiêu và gửi thông báo cho ứng viên xác nhận nhận việc."
                          : isRecurring
                          ? "Hệ thống sẽ tạm giữ vị trí và gửi thông báo cho ứng viên xác nhận tham gia kỳ làm việc."
                          : "Hệ thống sẽ tạm giữ chỗ trong ca làm và gửi thông báo cho ứng viên xác nhận."}
                      </p>
                      <div className="flex justify-end gap-2">
                        <Button
                          variant="ghost"
                          onClick={() => setActionPrompt("")}
                          disabled={submitting}
                          className="!py-1.5 text-xs"
                        >
                          Hủy
                        </Button>
                        <Button
                          onClick={() => void handleSendOffer()}
                          disabled={submitting}
                          className="!py-1.5 text-xs"
                        >
                          {submitting ? "Đang gửi..." : "Xác nhận gửi"}
                        </Button>
                      </div>
                    </div>
                  )}

                  {actionPrompt === "reject" && (
                    <div className="rounded-2xl border border-danger/30 bg-danger/5 p-4 space-y-3">
                      <h5 className="text-sm font-bold text-danger">Từ chối đơn ứng tuyển</h5>
                      <textarea
                        rows={3}
                        maxLength={500}
                        placeholder="Lý do từ chối (không bắt buộc)..."
                        value={reason}
                        onChange={(e) => setReason(e.target.value)}
                        className={areaCls}
                      />
                      <div className="flex justify-end gap-2">
                        <Button
                          variant="ghost"
                          onClick={() => setActionPrompt("")}
                          disabled={submitting}
                          className="!py-1.5 text-xs"
                        >
                          Hủy
                        </Button>
                        <Button
                          onClick={() => void handleReject()}
                          disabled={submitting}
                          className="!py-1.5 text-xs !bg-danger"
                        >
                          {submitting ? "Đang xử lý..." : "Từ chối"}
                        </Button>
                      </div>
                    </div>
                  )}
                </div>
              )}

              {/* Hành động khi Confirmed */}
              {isConfirmed && (
                <div className="space-y-3">
                  {!isShiftEnded && !isProject && !isRecurring && (
                    <div className="rounded-2xl border border-sky/40 bg-sky/20 p-3.5 text-xs text-brand leading-relaxed">
                      <b>Ca làm việc chưa kết thúc.</b> Bạn có thể xác nhận hoàn thành sau khi ca làm việc kết thúc lúc{" "}
                      <b>{toShortTime(endTimeStr)}{isOvernight ? " sáng hôm sau" : ""}</b> ngày{" "}
                      <b>
                        {shiftEndMs !== null
                          ? new Date(shiftEndMs).toLocaleDateString("vi-VN")
                          : formatDateVi(workDateStr)}
                      </b>
                      {canReportNoShow
                        ? " (hoặc báo vắng mặt nếu ứng viên không đến)."
                        : " (có thể báo vắng mặt khi ca bắt đầu)."}
                    </div>
                  )}

                  {isRecurring && !canComplete && (
                    <div className="rounded-2xl border border-amber-300 bg-amber-50 p-3.5 text-xs text-amber-800">
                      {firstShiftEndMs === null
                        ? "Chưa xác định được lịch kết thúc buổi đầu tiên của nhóm ca."
                        : "Bạn có thể xác nhận hoàn thành sau khi kết thúc buổi làm đầu tiên, lúc " + new Intl.DateTimeFormat("vi-VN", {
                          dateStyle: "short", timeStyle: "short", timeZone: "Asia/Ho_Chi_Minh",
                        }).format(firstShiftEndMs) + "."}
                    </div>
                  )}

                  {isGraceExpired && (
                    <div className="rounded-2xl border border-amber-300 bg-amber-50 p-3.5 text-xs text-amber-800 leading-relaxed">
                      <b>
                        {isProject
                          ? "Đã quá hạn 72 giờ sau hạn chót dự án."
                          : "Đã quá hạn 72 giờ sau khi lịch làm việc kết thúc."}
                      </b>{" "}
                      Đơn ứng tuyển này đã được chuyển sang quy trình tự động xử lý bởi hệ thống.
                    </div>
                  )}

                  {isProject && !isGraceExpired && !canReportNoShow && (
                    <div className="rounded-2xl border border-sky/40 bg-sky/20 p-3 text-xs text-brand leading-relaxed">
                      Bạn có thể nghiệm thu dự án bất kỳ lúc nào. Nút <b>Báo không bàn giao</b> sẽ mở sau khi qua hạn chót dự án (trong vòng 72 giờ).
                    </div>
                  )}

                  {(actionPrompt === "" || actionPrompt === "complete" || actionPrompt === "noshow") && (
                    <div className="grid gap-2.5">
                      <Button
                        onClick={() => {
                          setActionPrompt("complete")
                        }}
                        disabled={!canComplete || isGraceExpired}
                        className="w-full justify-center disabled:opacity-50"
                      >
                        {isProject
                          ? "Nghiệm thu & Hoàn thành dự án"
                          : isRecurring
                          ? "Xác nhận hoàn thành công việc"
                          : "Xác nhận hoàn thành ca"}
                      </Button>
                      <Button
                        variant="ghost"
                        onClick={() => {
                          setReason("")
                          setActionPrompt("noshow")
                        }}
                        disabled={!canReportNoShow}
                        title={
                          !canReportNoShow
                            ? isGraceExpired
                              ? "Đã quá hạn 72 giờ kể từ khi kết thúc ca / hạn dự án"
                              : isProject
                              ? "Chỉ có thể báo không bàn giao sau khi qua hạn chót dự án"
                              : "Chỉ có thể báo vắng mặt sau khi ca làm bắt đầu"
                            : undefined
                        }
                        className="w-full justify-center !text-danger border border-rule disabled:opacity-50"
                      >
                        {isProject ? "Báo không bàn giao" : "Báo vắng mặt"}
                      </Button>
                    </div>
                  )}
                </div>
              )}

              {/* Trạng thái Hoàn thành ca làm việc & Đánh giá ứng viên */}
              {isCompleted && (
                <div className="space-y-4">
                  {/* Banner ca làm việc đã hoàn thành */}
                  <div className="rounded-2xl border border-[#12793a]/30 bg-mint/15 p-4 space-y-2">
                    <div className="flex items-center gap-2 text-xs font-bold text-[#12793a]">
                      <span className="grid size-5 place-items-center rounded-full bg-[#12793a] text-white text-[11px]">
                        ✓
                      </span>
                      <span>
                        {isProject
                          ? "Dự án đã nghiệm thu hoàn thành"
                          : isRecurring
                          ? "Kỳ làm việc đã hoàn thành"
                          : "Ca làm việc đã hoàn thành"}
                      </span>
                    </div>
                    <p className="text-xs text-navy/85 leading-relaxed">
                      {detail.statusReason === "AUTO_COMPLETED_AFTER_72H"
                        ? isProject
                          ? "Hệ thống tự động xác nhận hoàn thành sau 72 giờ kể từ hạn bàn giao dự án."
                          : "Hệ thống tự động xác nhận hoàn thành sau 72 giờ kể từ khi kết thúc ca làm."
                        : isProject
                        ? "Ứng viên đã bàn giao sản phẩm và được nghiệm thu hoàn thành theo đúng thỏa thuận."
                        : "Ứng viên đã đến nhận ca và hoàn thành công việc theo đúng thỏa thuận."}
                    </p>
                    {detail.completedAtUtc && (
                      <p className="text-[11px] text-ink-soft font-mono">
                        Xác nhận lúc: {new Date(detail.completedAtUtc).toLocaleString("vi-VN")}
                      </p>
                    )}
                  </div>

                  {/* Khối Đánh giá: Chỉ áp dụng cho việc Online / Dự án & trong hạn 14 ngày */}
                  {!detail.review ? (() => {
                    const reviewEligible =
                      detail.isReviewEligible ??
                      (Boolean(detail.isRemote) || normalizeJobType(detail.jobType) === JobType.ProjectDeadline)
                    if (!reviewEligible) {
                      return (
                        <p className="flex items-start gap-1.5 px-1 text-[11.5px] leading-relaxed text-ink-soft">
                          <span aria-hidden="true">ⓘ</span>
                          <span>Đánh giá sao chỉ áp dụng cho công việc Dự án / Freelance / Online. Số ca hoàn thành đã được cộng vào hồ sơ uy tín.</span>
                        </p>
                      )
                    }
                    const canSubmit = detail.canSubmitReview ?? true
                    if (!canSubmit) {
                      return (
                        <p className="rounded-xl border border-amber-200 bg-amber-50/70 px-3 py-2 text-xs text-amber-900">
                          Đã quá hạn <strong>14 ngày</strong> gửi đánh giá cho công việc này.
                        </p>
                      )
                    }
                    return (
                      <div className="rounded-2xl border border-[#5b34c9]/25 bg-lilac/10 p-4 text-center space-y-2.5">
                        <div className="space-y-0.5">
                          <h5 className="font-display text-sm font-bold text-navy">
                            Đánh giá ứng viên
                          </h5>
                          {detail.reviewDeadlineUtc && (
                            <p className="text-xs text-[#5b34c9] font-medium">
                              Hạn gửi: {formatDateVi(detail.reviewDeadlineUtc)}
                            </p>
                          )}
                        </div>
                        <Button
                          type="button"
                          onClick={() => {
                            setActionError("")
                            setRating(5)
                            setReviewComment("")
                            setShowReviewModal(true)
                          }}
                          className="w-full justify-center !bg-[#5b34c9] hover:!bg-[#4828a1] shadow-sm font-bold"
                        >
                          ★ Viết đánh giá
                        </Button>
                      </div>
                    )
                  })() : (
                    <div className="rounded-2xl border border-lilac bg-white p-4 shadow-sm space-y-2.5">
                      <div className="flex items-center justify-between border-b border-rule pb-2">
                        <div className="flex items-center gap-1.5 text-xs font-bold text-[#5b34c9]">
                          <span>★</span> Đánh giá từ bạn
                        </div>
                        <span className="font-mono text-[11px] text-ink-soft">
                          {formatDateVi(detail.review.createdAtUtc)}
                        </span>
                      </div>
                      {detail.review.isHidden && (
                        <div className="rounded-xl border border-amber-300 bg-amber-50 px-3 py-2 text-[11.5px] font-semibold text-amber-800">
                          ⚠️ Đánh giá này đang bị quản trị viên ẩn khỏi hồ sơ công khai.
                        </div>
                      )}
                      <div className="space-y-1.5">
                        <div className="flex items-center gap-2">
                          <div className="text-base font-bold text-[#b88700]">
                            {"★".repeat(detail.review.rating)}
                            {"☆".repeat(Math.max(0, 5 - detail.review.rating))}
                          </div>
                          <span className="text-xs font-bold text-[#b88700]">
                            ({detail.review.rating}/5 · {getStarLabel(detail.review.rating)})
                          </span>
                        </div>
                        {detail.review.comment ? (
                          <blockquote className="rounded-xl border-l-4 border-[#5b34c9] bg-snow p-3 text-xs italic text-ink">
                            "{detail.review.comment}"
                          </blockquote>
                        ) : (
                          <p className="text-xs italic text-ink-soft">
                            (Không để lại nhận xét bằng lời)
                          </p>
                        )}
                      </div>
                    </div>
                  )}
                </div>
              )}

              {!isPending && !isOffered && !isConfirmed && !isCompleted && !detail.statusReason && (
                <p className="text-center text-xs text-ink-soft">
                  Hồ sơ hiện ở trạng thái <b>{statusBadge[0]}</b>.
                </p>
              )}

              <div className="pt-3 border-t border-rule/60 flex items-center justify-between">
                <span className="text-[11px] text-ink-soft">Gặp sự cố hoặc vi phạm?</span>
                <button
                  type="button"
                  onClick={() => setIsReportModalOpen(true)}
                  className="text-xs font-semibold text-danger hover:underline inline-flex items-center gap-1 cursor-pointer"
                >
                  <span>🚩</span>
                  <span>Báo cáo vi phạm</span>
                </button>
              </div>
            </div>
          </Card>

          {/* 6. Lịch sử trạng thái */}
          <Card title="Lịch sử xử lý đơn">
            {detail.statusHistory && detail.statusHistory.length > 0 ? (
              <div className="space-y-3">
                {detail.statusHistory.map((h) => {
                  const stBadge = getApplicationStatusBadge(h.newStatus, jobType)
                  return (
                    <div
                      key={h.id}
                      className="rounded-2xl border border-rule bg-snow/70 p-3.5 text-xs space-y-1.5"
                    >
                      <div className="flex items-center justify-between gap-2">
                        <Pill t={stBadge} />
                        <span className="font-mono text-[11px] text-ink-soft">
                          {new Date(h.createdAtUtc).toLocaleString("vi-VN", {
                            day: "2-digit",
                            month: "2-digit",
                            hour: "2-digit",
                            minute: "2-digit",
                          })}
                        </span>
                      </div>
                      {formatHistoryDetails(h.details, h.reasonCode) && (
                        <p className="text-ink leading-relaxed">
                          {formatHistoryDetails(h.details, h.reasonCode)}
                        </p>
                      )}
                    </div>
                  )
                })}
              </div>
            ) : (
              <p className="text-xs text-ink-soft">Chưa có lịch sử cập nhật.</p>
            )}
          </Card>
        </div>
      </div>
      {/* POPUP MODAL ĐÁNH GIÁ ỨNG VIÊN */}
      <ReviewCandidateModal
        open={showReviewModal}
        title="Đánh giá ứng viên"
        reviewDeadlineUtc={detail?.reviewDeadlineUtc}
        rating={rating}
        onRatingChange={setRating}
        comment={reviewComment}
        onCommentChange={setReviewComment}
        submitting={submitting}
        error={actionError}
        onClose={() => {
          if (!submitting) {
            setShowReviewModal(false)
            setActionError("")
          }
        }}
        onSubmit={() => void handleReview()}
      />

      {/* POPUP MODAL LỊCH SỬ ĐÁNH GIÁ TỪ CÁC NHÀ TUYỂN DỤNG KHÁC */}
      {showReviewsModal && (
        <Modal
          title="Lịch sử đánh giá ứng viên"
          className="max-w-2xl"
          onClose={() => setShowReviewsModal(false)}
        >
          <div className="space-y-5">
            {/* Header info / Summary */}
            <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl bg-snow border border-rule p-4">
              <div className="flex items-center gap-3">
                <SafeAvatar
                  src={detail.avatarUrl}
                  alt={detail.fullName}
                  className="size-12 shrink-0 rounded-2xl object-cover border border-rule"
                  fallback={
                    <span className="grid size-12 shrink-0 place-items-center rounded-2xl bg-sun font-display text-lg font-bold text-navy">
                      {initials(detail.fullName || "Ứng viên")}
                    </span>
                  }
                />
                <div>
                  <h3 className="font-display text-base font-bold text-navy">{detail.fullName}</h3>
                  <p className="mt-0.5 text-[11.5px] text-ink-soft">
                    Chỉ gồm đánh giá từ công việc Dự án / Freelance / Online
                  </p>
                </div>
              </div>

              <div className="flex items-center gap-3">
                <div className="text-right">
                  <div className="flex items-center gap-1.5 justify-end">
                    <span className="font-display text-2xl font-extrabold text-[#b88700]">
                      ★ {reviewsData?.averageRating ? reviewsData.averageRating.toFixed(1) : (detail.averageRating ? detail.averageRating.toFixed(1) : "—")}
                    </span>
                    <span className="text-xs font-semibold text-ink-soft">/ 5</span>
                  </div>
                  <span className="text-xs text-ink-soft">
                    {reviewsData ? `${reviewsData.totalReviewsCount} đánh giá` : "Đang tính..."}
                  </span>
                </div>
                <button
                  type="button"
                  title="Tải lại danh sách"
                  disabled={reviewsLoading}
                  onClick={() => void handleRefreshReviews()}
                  className="rounded-full border border-rule p-2 text-ink-soft hover:border-brand hover:text-brand transition-colors disabled:opacity-50"
                >
                  <svg className={`h-4 w-4 ${reviewsLoading ? "animate-spin" : ""}`} fill="none" viewBox="0 0 24 24" stroke="currentColor">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15" />
                  </svg>
                </button>
              </div>
            </div>

            {/* Error banner if any */}
            {reviewsError && (
              <div className="flex items-center justify-between rounded-xl bg-danger/10 p-3 text-xs font-semibold text-danger">
                <span>⚠️ {reviewsError}</span>
                <button
                  type="button"
                  onClick={() => void handleRefreshReviews()}
                  className="underline hover:text-danger/80"
                >
                  Thử lại
                </button>
              </div>
            )}

            {/* Loading Skeleton */}
            {reviewsLoading && (
              <div className="space-y-3 py-4">
                {[1, 2, 3].map((i) => (
                  <div key={i} className="animate-pulse rounded-2xl border border-rule p-4 space-y-3">
                    <div className="flex items-center gap-3">
                      <div className="h-10 w-10 rounded-full bg-mist" />
                      <div className="flex-1 space-y-1.5">
                        <div className="h-4 w-1/3 rounded bg-mist" />
                        <div className="h-3 w-1/4 rounded bg-mist" />
                      </div>
                      <div className="h-4 w-16 rounded bg-mist" />
                    </div>
                    <div className="h-3 w-2/3 rounded bg-mist" />
                    <div className="h-12 rounded-xl bg-mist" />
                  </div>
                ))}
              </div>
            )}

            {/* Empty state: No reviews overall */}
            {!reviewsLoading && reviewsData && reviewsData.reviews.length === 0 && (
              <div className="py-12 text-center">
                <div className="mx-auto grid size-16 place-items-center rounded-full bg-snow text-3xl">
                  💬
                </div>
                <h4 className="mt-4 font-display text-base font-bold text-navy">
                  Chưa có đánh giá nào
                </h4>
                <p className="mx-auto mt-1 max-w-sm text-xs leading-relaxed text-ink-soft">
                  Ứng viên hiện chưa có đánh giá nào từ các công việc Dự án / Freelance / Online.
                </p>
              </div>
            )}

            {/* Reviews list */}
            {!reviewsLoading && reviewsData && reviewsData.reviews.length > 0 && (
              <div className="space-y-3.5 max-h-[60vh] overflow-y-auto pr-1">
                {reviewsData.reviews.map((rev) => (
                  <div
                    key={rev.reviewId}
                    className={`rounded-2xl border p-4 transition-all ${
                      rev.isCurrentRecruiter
                        ? "border-brand/40 bg-sky/20"
                        : "border-rule bg-white hover:border-brand/30"
                    }`}
                  >
                    {/* Recruiter info header */}
                    <div className="flex items-start justify-between gap-3">
                      <div className="flex items-center gap-2.5">
                        <SafeAvatar
                          src={rev.companyLogoUrl}
                          alt={rev.companyName}
                          className="h-9 w-9 shrink-0 rounded-full object-cover object-center border border-rule bg-mist"
                          fallback={
                            <span className="grid size-9 place-items-center rounded-full bg-navy font-display text-xs font-bold text-sun">
                              {initials(rev.companyName || "NTD")}
                            </span>
                          }
                        />
                        <div>
                          <div className="flex flex-wrap items-center gap-1.5">
                            <span className="font-display text-sm font-bold text-navy">
                              {rev.companyName}
                            </span>
                            {rev.isCompanyVerified && (
                              <span className="inline-flex items-center text-[10px] font-bold text-[#12793a] bg-mint px-1.5 py-0.5 rounded-full">
                                ✓ Đã xác thực
                              </span>
                            )}
                            {rev.isCurrentRecruiter && (
                              <span className="inline-flex items-center text-[10px] font-bold text-brand bg-sky px-1.5 py-0.5 rounded-full">
                                Đánh giá từ bạn
                              </span>
                            )}
                          </div>
                          {rev.isCurrentRecruiter && rev.jobTitle && (
                            <p className="mt-0.5 text-[11px] text-ink-soft">
                              {rev.jobTitle}
                            </p>
                          )}
                        </div>
                      </div>

                      <span className="shrink-0 text-xs text-ink-soft">
                        {formatDateVi(rev.createdAtUtc)}
                      </span>
                    </div>

                    {/* Rating stars & label */}
                    <div className="mt-3 flex items-center gap-2">
                      <Stars value={rev.rating} size="sm" />
                      <span className="text-xs font-bold text-[#b88700]">
                        {rev.rating}/5
                      </span>
                      <span className="text-xs font-medium text-ink-soft">
                        · {getStarLabel(rev.rating)}
                      </span>
                    </div>

                    {/* Comment text */}
                    {rev.comment?.trim() ? (
                      <div className="mt-2.5 rounded-xl border border-rule/60 bg-snow/80 p-3 text-xs leading-relaxed text-ink italic">
                        &ldquo;{rev.comment.trim()}&rdquo;
                      </div>
                    ) : (
                      <p className="mt-2 text-xs italic text-ink-soft/70">
                        (Nhà tuyển dụng không để lại nhận xét chi tiết)
                      </p>
                    )}
                  </div>
                ))}
                {reviewsData.hasMore && (
                  <div className="pt-2 text-center">
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={reviewsLoadingMore}
                      onClick={() => void handleLoadMoreReviews()}
                      className="text-xs font-bold text-brand"
                    >
                      {reviewsLoadingMore
                        ? "Đang tải thêm đánh giá..."
                        : `Xem thêm đánh giá (${reviewsData.reviews.length}/${reviewsData.totalReviewsCount})`}
                    </Button>
                  </div>
                )}
              </div>
            )}
          </div>
        </Modal>
      )}

      {/* Modal Xác nhận hoàn thành ca / kỳ làm việc / dự án */}
      {detail && (
        <CandidateCompleteConfirmModal
          isOpen={actionPrompt === "complete"}
          title={
            isProject
              ? "Nghiệm thu & Hoàn thành dự án"
              : isRecurring
              ? "Xác nhận hoàn thành công việc"
              : "Xác nhận hoàn thành ca làm việc"
          }
          candidateName={detail.fullName || "Ứng viên"}
          avatarUrl={detail.avatarUrl}
          jobTitle={detail.jobTitle}
          workLabel={isProject ? "dự án" : isRecurring ? "kỳ làm việc" : "ca làm việc"}
          noteText={
            (detail.isReviewEligible ?? (Boolean(detail.isRemote) || isProject))
              ? "Sau khi xác nhận hoàn thành, bạn có thể chấm sao và gửi nhận xét cho ứng viên trong vòng 14 ngày."
              : "Số ca hoàn thành sẽ được cộng vào hồ sơ uy tín của ứng viên. Đánh giá sao chỉ áp dụng cho công việc Dự án / Freelance / Online."
          }
          submitting={submitting}
          error={actionError}
          onClose={() => {
            setActionError("")
            setActionPrompt("")
          }}
          onConfirm={() => void handleComplete()}
        />
      )}

      {/* Modal Báo cáo ứng viên vắng mặt / không bàn giao */}
      {detail && (
        <CandidateNoShowModal
          isOpen={actionPrompt === "noshow"}
          candidateName={detail.fullName || "Ứng viên"}
          avatarUrl={detail.avatarUrl}
          jobTitle={detail.jobTitle}
          isProject={isProject}
          reason={reason}
          submitting={submitting}
          error={actionError}
          onReasonChange={setReason}
          onClose={() => {
            setActionError("")
            setActionPrompt("")
          }}
          onConfirm={() => void handleNoShow()}
        />
      )}

      {/* Modal Báo cáo vi phạm sự cố ứng viên */}
      {detail && (
        <ReportIncidentModal
          isOpen={isReportModalOpen}
          onClose={() => setIsReportModalOpen(false)}
          targetType="APPLICATION"
          targetId={detail.applicationId}
          targetTitle={detail.fullName || "Ứng viên"}
          targetSubtitle={`Vị trí: ${detail.jobTitle || "Tin tuyển dụng"}`}
          isCandidateHired={isContactUnlocked}
          onSuccess={() => {
            setActionSuccess("Đã gửi báo cáo vi phạm tới Ban quản trị thành công. Hệ thống sẽ xem xét và xử lý.")
          }}
        />
      )}
    </RecruiterShell>
  )
}
