import { useEffect, useRef, useState } from "react"
import { getErrorMessage, recruitersApi } from "../api"
import { Button } from "./ui"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"
import ReportEvidenceUploader from "./ReportEvidenceUploader"

export interface ReportIncidentModalProps {
  isOpen: boolean
  onClose: () => void
  targetType: "JOB" | "APPLICATION" | "USER" | "REVIEW"
  targetId: string | number
  targetTitle: string
  targetSubtitle?: string
  isCandidateHired?: boolean
  onSuccess?: () => void
}

interface ReportReasonOption {
  id: string
  label: string
  desc: string
}

const JOB_REASONS: readonly ReportReasonOption[] = [
  {
    id: "Spam ứng tuyển / Tài khoản ảo",
    label: "Spam ứng tuyển / Tài khoản ảo",
    desc: "Phát hiện ứng tuyển bất thường hoặc tài khoản giả mạo gây phiền nhiễu.",
  },
  {
    id: "Sai lệch thông tin hiển thị",
    label: "Sai lệch thông tin hiển thị",
    desc: "Ca làm việc, địa chỉ hoặc nội dung tin hiển thị không đúng thực tế.",
  },
  {
    id: "Tranh chấp nội dung tuyển dụng",
    label: "Tranh chấp nội dung tuyển dụng",
    desc: "Vấn đề liên quan đến quyền sở hữu hoặc nội dung tin đăng.",
  },
  {
    id: "Lý do khác",
    label: "Lý do khác",
    desc: "Mô tả sự cố cụ thể bạn muốn ban quản lý xem xét.",
  },
]

const CANDIDATE_PRE_WORK_REASONS: readonly ReportReasonOption[] = [
  {
    id: "Thông tin hồ sơ / CV giả mạo",
    label: "Thông tin hồ sơ / CV giả mạo",
    desc: "Cung cấp thông tin cá nhân, CV, kinh nghiệm hoặc giấy tờ không trung thực.",
  },
  {
    id: "Spam đơn ứng tuyển / Tài khoản ảo",
    label: "Spam đơn ứng tuyển / Tài khoản ảo",
    desc: "Nộp đơn hàng loạt, nội dung rác/vô nghĩa hoặc nghi vấn tài khoản ảo.",
  },
  {
    id: "Nội dung CV / Lời nhắn không phù hợp",
    label: "Nội dung CV / Lời nhắn không phù hợp",
    desc: "Chứa ngôn từ xúc phạm, phản cảm, quảng cáo trái phép hoặc liên kết lừa đảo.",
  },
  {
    id: "Lý do khác",
    label: "Lý do khác",
    desc: "Mô tả vấn đề cụ thể bạn muốn ban quản lý xem xét.",
  },
]

const CANDIDATE_POST_WORK_REASONS: readonly ReportReasonOption[] = [
  {
    id: "Bùng ca / Không đến làm việc",
    label: "Bùng ca / Không đến làm việc",
    desc: "Đã xác nhận nhận việc nhưng vắng mặt không báo trước hoặc không bàn giao đúng hẹn.",
  },
  {
    id: "Thông tin hồ sơ không trung thực",
    label: "Thông tin hồ sơ không trung thực",
    desc: "Thực tế làm việc hoặc danh tính không khớp với hồ sơ/CV đã nộp.",
  },
  {
    id: "Thái độ không phù hợp / Quấy rối",
    label: "Thái độ không phù hợp / Quấy rối",
    desc: "Ngôn từ thiếu tôn trọng, gây rối hoặc có hành vi đe dọa tại nơi làm việc.",
  },
  {
    id: "Vi phạm nội quy / Gây thiệt hại",
    label: "Vi phạm nội quy / Gây thiệt hại",
    desc: "Không tuân thủ quy định làm việc, tự ý bỏ ca giữa chừng hoặc làm thất thoát tài sản.",
  },
  {
    id: "Lý do khác",
    label: "Lý do khác",
    desc: "Mô tả vấn đề cụ thể bạn muốn ban quản lý xem xét.",
  },
]

const REVIEW_REASONS: readonly ReportReasonOption[] = [
  {
    id: "Đánh giá sai sự thật về kết quả / tiến độ",
    label: "Đánh giá sai sự thật về kết quả / tiến độ",
    desc: "Nội dung hoặc số sao không đúng thực tế bàn giao.",
  },
  {
    id: "Ngôn từ xúc phạm / Công kích cá nhân",
    label: "Ngôn từ xúc phạm / Công kích cá nhân",
    desc: "Lời lẽ thiếu tôn trọng, miệt thị hoặc công kích.",
  },
  {
    id: "Đánh giá ác ý / Trả đũa ngoài công việc",
    label: "Đánh giá ác ý / Trả đũa ngoài công việc",
    desc: "Đánh giá tiêu cực ngoài phạm vi công việc đã thỏa thuận.",
  },
  {
    id: "Lý do khác",
    label: "Lý do khác",
    desc: "Nhập lý do cụ thể khác.",
  },
]

export default function ReportIncidentModal({
  isOpen,
  onClose,
  targetType,
  targetId,
  targetTitle,
  targetSubtitle,
  isCandidateHired = false,
  onSuccess,
}: ReportIncidentModalProps) {
  const reasonList =
    targetType === "JOB"
      ? JOB_REASONS
      : targetType === "REVIEW"
        ? REVIEW_REASONS
        : isCandidateHired
          ? CANDIDATE_POST_WORK_REASONS
          : CANDIDATE_PRE_WORK_REASONS
  const [selectedReason, setSelectedReason] = useState<string>(reasonList[0].id)
  const [otherDetail, setOtherDetail] = useState("")
  const [evidenceUrls, setEvidenceUrls] = useState<string[]>([])
  const [uploadingEvidence, setUploadingEvidence] = useState(false)
  const [loading, setLoading] = useState(false)
  const [errorMsg, setErrorMsg] = useState("")
  const [successMsg, setSuccessMsg] = useState("")
  const otherInputRef = useRef<HTMLTextAreaElement>(null)

  // Reset form khi modal mở ra
  useEffect(() => {
    if (isOpen) {
      setSelectedReason(reasonList[0].id)
      setOtherDetail("")
      setEvidenceUrls([])
      setUploadingEvidence(false)
      setErrorMsg("")
      setSuccessMsg("")
      setLoading(false)
    }
  }, [isOpen, targetId, targetType, isCandidateHired])

  useBodyScrollLock(isOpen)

  // Lắng nghe phím ESC để đóng modal
  useEffect(() => {
    if (!isOpen) return
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape" && !loading && !uploadingEvidence) onClose()
    }
    window.addEventListener("keydown", handleKeyDown)
    return () => window.removeEventListener("keydown", handleKeyDown)
  }, [isOpen, loading, uploadingEvidence, onClose])

  if (!isOpen) return null

  const isOtherSelected = selectedReason === "Lý do khác"
  const canSubmit =
    !loading &&
    !uploadingEvidence &&
    !successMsg &&
    Boolean(selectedReason) &&
    (!isOtherSelected || Boolean(otherDetail.trim()))

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMsg("")
    setSuccessMsg("")

    const trimmedDetail = otherDetail.trim()
    if (isOtherSelected && !trimmedDetail) {
      setErrorMsg("Vui lòng nhập mô tả lý do cụ thể khi chọn 'Lý do khác'.")
      return
    }

    const finalReason = isOtherSelected
      ? `Lý do khác: ${trimmedDetail}`
      : selectedReason

    if (finalReason.length > 1000) {
      setErrorMsg("Nội dung báo cáo vượt quá giới hạn 1000 ký tự. Vui lòng rút gọn.")
      return
    }

    if (uploadingEvidence) {
      setErrorMsg("Vui lòng đợi ảnh bằng chứng tải lên hoàn tất.")
      return
    }

    setLoading(true)
    try {
      await recruitersApi.createReport({
        targetType,
        targetId: String(targetId),
        reason: finalReason,
        evidenceImageUrls: evidenceUrls,
      })

      setSuccessMsg("Đã gửi báo cáo thành công. Ban quản lý sẽ xem xét và xử lý.")
      setTimeout(() => {
        onSuccess?.()
        onClose()
      }, 1200)
    } catch (err: any) {
      console.warn("Failed to create report:", err)
      setErrorMsg(getErrorMessage(err))
    } finally {
      setLoading(false)
    }
  }

  const modalHeading =
    targetType === "JOB"
      ? "Báo cáo sự cố tin tuyển dụng"
      : targetType === "REVIEW"
        ? "Khiếu nại đánh giá từ Nhà tuyển dụng"
        : "Báo cáo ứng viên vi phạm"
  const targetTypeBadge =
    targetType === "JOB"
      ? "Tin tuyển dụng"
      : targetType === "REVIEW"
        ? "Đánh giá"
        : targetType === "APPLICATION"
          ? "Đơn ứng tuyển"
          : "Ứng viên"

  return (
    <div
      className="theme-pro fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-4 bg-slate-900/50 backdrop-blur-[2px] transition-opacity"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !loading && !uploadingEvidence) onClose()
      }}
    >
      <form
        onSubmit={handleSubmit}
        role="dialog"
        aria-modal="true"
        aria-labelledby="incident-report-modal-title"
        className="relative my-auto flex max-h-[min(90vh,700px)] sm:max-h-[min(92vh,760px)] w-full max-w-[500px] sm:max-w-[520px] flex-col rounded-2xl border border-rule/80 bg-white shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150"
      >
        {/* Fixed Header */}
        <div className="flex shrink-0 items-center justify-between border-b border-rule/60 bg-white px-5 py-3.5 sm:px-6 sm:py-4">
          <div className="flex items-center gap-3">
            <span className="grid size-9 place-items-center rounded-xl border border-rose-100 bg-rose-50 text-danger shrink-0">
              <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
                <line x1="4" y1="22" x2="4" y2="15" />
              </svg>
            </span>
            <div>
              <h2
                id="incident-report-modal-title"
                className="font-display text-base sm:text-lg font-bold text-navy"
              >
                {modalHeading}
              </h2>
              {targetType !== "REVIEW" && (
                <p className="text-xs text-[#64748B] mt-0.5">
                  Ban quản lý sẽ xem xét báo cáo của bạn.
                </p>
              )}
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Đóng"
            title="Đóng"
            disabled={loading || uploadingEvidence}
            className="grid size-8 shrink-0 place-items-center rounded-full text-ink-soft hover:bg-slate-100 hover:text-navy cursor-pointer transition disabled:opacity-40"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round">
              <path d="M18 6 6 18M6 6l12 12" />
            </svg>
          </button>
        </div>

        {/* Scrollable Body */}
        <div className="flex-1 overflow-y-auto px-5 py-3.5 sm:px-6 space-y-3.5 min-h-0">
          {/* Compact Target Summary */}
          <div className="flex items-center gap-3 rounded-xl border border-slate-200/80 bg-slate-50/80 px-3.5 py-2.5">
            <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-white border border-slate-200 text-brand shadow-2xs">
              {targetType === "JOB" ? (
                <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                  <rect width="20" height="14" x="2" y="7" rx="2" ry="2" />
                  <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                </svg>
              ) : (
                <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                  <path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2" />
                  <circle cx="12" cy="7" r="4" />
                </svg>
              )}
            </span>
            <div className="min-w-0 flex-1">
              <div className="flex items-center gap-2">
                <p className="text-xs sm:text-sm font-bold text-navy truncate" title={targetTitle}>
                  {targetTitle}
                </p>
                <span className="shrink-0 rounded-md bg-brand/10 px-1.5 py-0.5 text-[10px] font-bold text-brand">
                  {targetTypeBadge}
                </span>
              </div>
              {targetSubtitle && (
                <p className="text-[11px] text-slate-500 truncate mt-0.5" title={targetSubtitle}>
                  {targetSubtitle}
                </p>
              )}
            </div>
          </div>

          {/* Reason Selector */}
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-2">
              Chọn lý do báo cáo:
            </label>
            <div className="rounded-xl border border-slate-200/90 bg-white divide-y divide-slate-100 overflow-hidden shadow-2xs">
              {reasonList.map((opt) => {
                const isSelected = selectedReason === opt.id
                const isOther = opt.id === "Lý do khác"
                return (
                  <div
                    key={opt.id}
                    onClick={() => {
                      if (loading || Boolean(successMsg)) return
                      if (selectedReason !== opt.id) {
                        if (selectedReason === "Lý do khác" || opt.id === "Lý do khác") {
                          setOtherDetail("")
                        }
                        setSelectedReason(opt.id)
                        if (errorMsg) setErrorMsg("")
                      }
                      if (isOther) {
                        setTimeout(() => {
                          otherInputRef.current?.scrollIntoView({ behavior: "smooth", block: "nearest" })
                          otherInputRef.current?.focus()
                        }, 60)
                      }
                    }}
                    className={`transition cursor-pointer ${
                      isSelected ? "bg-[#EFF6FF]/70" : "bg-white hover:bg-slate-50/70"
                    }`}
                  >
                    <div className="flex w-full items-start gap-3 px-3.5 py-2.5">
                      <span
                        className={`size-4 rounded-full border-2 grid place-items-center mt-0.5 shrink-0 transition-colors ${
                          isSelected ? "border-brand bg-brand" : "border-slate-300 bg-white"
                        }`}
                      >
                        {isSelected && <span className="size-1.5 rounded-full bg-white" />}
                      </span>
                      <div className="flex-1 min-w-0">
                        <p className={`text-xs sm:text-sm font-semibold ${isSelected ? "text-brand" : "text-slate-800"}`}>
                          {opt.label}
                        </p>
                        <p className="text-[11px] sm:text-xs text-[#64748B] mt-0.5 leading-snug">
                          {opt.desc}
                        </p>
                      </div>
                    </div>

                    {isSelected && isOther && (
                      <div
                        className="px-3.5 pb-3.5 pt-1.5 pl-10 border-t border-blue-100/60 mt-1"
                        onClick={(e) => e.stopPropagation()}
                      >
                        <label
                          htmlFor="incident-custom-reason-input"
                          className="block text-xs font-semibold text-slate-700 mb-1.5"
                        >
                          Mô tả lý do <span className="text-danger">*</span>
                        </label>
                        <textarea
                          ref={otherInputRef}
                          id="incident-custom-reason-input"
                          autoFocus
                          rows={2}
                          maxLength={900}
                          value={otherDetail}
                          onChange={(e) => {
                            setOtherDetail(e.target.value)
                            if (errorMsg) setErrorMsg("")
                          }}
                          disabled={loading || Boolean(successMsg)}
                          placeholder={
                            targetType === "JOB"
                              ? "Mô tả sự cố bạn gặp phải với tin tuyển dụng này..."
                              : "Mô tả hành vi vi phạm hoặc sự cố bạn gặp phải với ứng viên này..."
                          }
                          className="w-full rounded-lg border border-slate-300 bg-white p-2.5 text-xs text-navy outline-none transition focus:border-transparent focus:ring-2 focus:ring-brand focus:outline-none resize-none placeholder:text-slate-400"
                        />
                        {!otherDetail.trim() && (
                          <p className="mt-1 text-[11px] text-amber-600 font-medium">
                            * Vui lòng nhập mô tả trước khi gửi báo cáo
                          </p>
                        )}
                      </div>
                    )}
                  </div>
                )
              })}
            </div>
          </div>

          {/* Evidence Image Upload (Optional — max 1 image) */}
          <div className="pt-1">
            <ReportEvidenceUploader
              urls={evidenceUrls}
              onChange={(nextUrls) => {
                setEvidenceUrls(nextUrls)
                if (nextUrls.length > 0 && errorMsg) setErrorMsg("")
              }}
              onUploadingChange={setUploadingEvidence}
              disabled={loading || Boolean(successMsg)}
            />
          </div>

          {targetType === "REVIEW" && (
            <p className="rounded-xl border border-amber-200/90 bg-amber-50/70 px-3 py-2 text-[11.5px] text-amber-900">
              Mỗi đánh giá chỉ khiếu nại <strong>1 lần</strong> · Tạm ẩn trong lúc Quản trị viên xác minh.
            </p>
          )}

          {/* Alert Messages */}
          {errorMsg && (
            <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs font-medium text-rose-700">
              {errorMsg}
            </p>
          )}

          {successMsg && (
            <p role="status" className="rounded-xl border border-emerald-200 bg-emerald-50 px-3 py-2 text-xs font-semibold text-emerald-700">
              {successMsg}
            </p>
          )}
        </div>

        {/* Sticky Footer */}
        <div className="flex shrink-0 items-center justify-end gap-2.5 border-t border-rule/50 bg-slate-50/70 px-5 py-3 sm:px-6">
          <Button
            type="button"
            variant="ghost"
            onClick={onClose}
            disabled={loading || uploadingEvidence}
            className="!rounded-xl !px-4 !py-2 text-xs"
          >
            Hủy
          </Button>
          <Button
            type="submit"
            disabled={!canSubmit}
            className="!rounded-xl !px-5 !py-2 text-xs !bg-brand hover:!bg-[#1741b8] text-white font-semibold disabled:opacity-40 shadow-xs transition"
          >
            {loading ? "Đang gửi..." : "Gửi báo cáo"}
          </Button>
        </div>
      </form>
    </div>
  )
}
