import { useState, useEffect } from "react"
import { getErrorMessage, recruitersApi } from "../api"
import { Button } from "./ui"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"
import ReportEvidenceUploader from "./ReportEvidenceUploader"

export interface ReportIncidentModalProps {
  isOpen: boolean
  onClose: () => void
  targetType: "JOB" | "APPLICATION" | "USER"
  targetId: string | number
  targetTitle: string
  targetSubtitle?: string
  onSuccess?: () => void
}

const JOB_REASONS = [
  "Lỗi hệ thống / Không hiển thị đúng ca làm hoặc địa chỉ làm việc",
  "Bị spam ứng tuyển bất thường / Tài khoản ảo quấy rối",
  "Tranh chấp quyền sở hữu hoặc nội dung tuyển dụng",
  "Lỗi đồng bộ trạng thái ứng viên hoặc số lượng nhận ca",
  "Khác",
]

const CANDIDATE_REASONS = [
  "Ứng viên bùng ca / Không bàn giao sản phẩm và không thể liên lạc",
  "Gian lận hồ sơ / Cung cấp giấy tờ hoặc thông tin liên lạc giả mạo",
  "Thái độ bất lịch sự / Hành vi quấy rối hoặc đe dọa tại nơi làm việc",
  "Đòi hỏi thanh toán sai quy định hoặc không đúng thỏa thuận ứng tuyển",
  "Vi phạm nội quy an toàn lao động / Quy định nơi làm việc",
  "Khác",
]

export default function ReportIncidentModal({
  isOpen,
  onClose,
  targetType,
  targetId,
  targetTitle,
  targetSubtitle,
  onSuccess,
}: ReportIncidentModalProps) {
  const reasonList = targetType === "JOB" ? JOB_REASONS : CANDIDATE_REASONS
  const [selectedReason, setSelectedReason] = useState<string>(reasonList[0])
  const [customReason, setCustomReason] = useState("")
  const [details, setDetails] = useState("")
  const [evidenceUrls, setEvidenceUrls] = useState<string[]>([])
  const [uploadingEvidence, setUploadingEvidence] = useState(false)
  const [loading, setLoading] = useState(false)
  const [errorMsg, setErrorMsg] = useState("")
  const [successMsg, setSuccessMsg] = useState("")

  // Reset form khi modal mở ra
  useEffect(() => {
    if (isOpen) {
      setSelectedReason(reasonList[0])
      setCustomReason("")
      setDetails("")
      setEvidenceUrls([])
      setUploadingEvidence(false)
      setErrorMsg("")
      setSuccessMsg("")
      setLoading(false)
    }
  }, [isOpen, targetId])

  useBodyScrollLock(isOpen)

  // Lắng nghe phím ESC để đóng modal
  useEffect(() => {
    if (!isOpen) return
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape" && !loading) onClose()
    }
    window.addEventListener("keydown", handleKeyDown)
    return () => window.removeEventListener("keydown", handleKeyDown)
  }, [isOpen, loading, onClose])

  if (!isOpen) return null

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMsg("")
    setSuccessMsg("")

    const isCustom = selectedReason === "Khác"
    const chosenCategory = isCustom ? (customReason.trim() || "Lý do khác") : selectedReason
    const detailsTrimmed = details.trim()

    if (isCustom && !customReason.trim() && !detailsTrimmed) {
      setErrorMsg("Vui lòng nhập lý do hoặc mô tả chi tiết sự cố.")
      return
    }

    const finalReason = detailsTrimmed
      ? `[${chosenCategory}]: ${detailsTrimmed}`
      : chosenCategory

    if (finalReason.length > 1000) {
      setErrorMsg("Nội dung báo cáo vượt quá giới hạn 1000 ký tự. Vui lòng rút gọn.")
      return
    }

    if (uploadingEvidence) {
      setErrorMsg("Vui lòng đợi ảnh bằng chứng tải lên hoàn tất.")
      return
    }

    if (evidenceUrls.length === 0) {
      setErrorMsg("Vui lòng tải lên ít nhất 1 ảnh làm bằng chứng vi phạm.")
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

      setSuccessMsg("✓ Đã gửi báo cáo thành công! Ban quản trị hệ thống sẽ xem xét và xử lý.")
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

  const modalHeading = targetType === "JOB" ? "Báo cáo sự cố tin tuyển dụng" : "Báo cáo ứng viên vi phạm"
  const targetTypeBadge = targetType === "JOB" ? "Tin tuyển dụng" : targetType === "APPLICATION" ? "Đơn ứng tuyển" : "Ứng viên"

  return (
    <div
      className="fixed inset-0 z-50 grid place-items-center bg-navy/65 p-3 sm:p-4 backdrop-blur-sm transition-opacity"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !loading) onClose()
      }}
    >
      <div
        role="dialog"
        aria-modal="true"
        aria-label={modalHeading}
        className="relative w-full max-w-lg rounded-3xl bg-white shadow-2xl border border-rule overflow-hidden animate-in fade-in zoom-in-95 duration-200"
      >
        {/* Header Modal */}
        <div className="flex items-center justify-between gap-4 border-b border-rule px-5 py-3.5 shrink-0 bg-snow/50">
          <div className="flex items-center gap-2.5">
            <span className="grid size-9 place-items-center rounded-xl bg-danger/10 text-danger text-lg font-bold">
              🚩
            </span>
            <div>
              <h2 className="font-display text-base sm:text-lg font-bold text-navy flex items-center gap-2">
                <span>{modalHeading}</span>
              </h2>
              <p className="text-[11px] text-ink-soft">
                Thông tin báo cáo sẽ được chuyển tới Ban quản trị hệ thống xét duyệt
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Đóng"
            disabled={loading}
            className="grid size-8 shrink-0 place-items-center rounded-full text-ink-soft hover:bg-mist hover:text-navy cursor-pointer transition"
          >
            <svg viewBox="0 0 20 20" className="size-5" fill="none" stroke="currentColor" strokeWidth="2">
              <path d="M5 5l10 10M15 5L5 15" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </button>
        </div>

        {/* Form Body */}
        <form onSubmit={handleSubmit} className="p-5 space-y-4 max-h-[75vh] overflow-y-auto">
          {/* Target Summary Card */}
          <div className="rounded-2xl border border-rule bg-mist/40 p-3 flex items-start gap-3">
            <span className="text-xl">🎯</span>
            <div className="min-w-0 flex-1">
              <div className="flex items-center gap-2">
                <span className="rounded-md bg-brand/10 text-brand px-1.5 py-0.5 text-[10px] font-bold uppercase">
                  {targetTypeBadge}
                </span>
              </div>
              <h3 className="font-semibold text-navy text-sm mt-0.5 truncate" title={targetTitle}>
                {targetTitle}
              </h3>
              {targetSubtitle && (
                <p className="text-xs text-ink-soft truncate mt-0.5">
                  {targetSubtitle}
                </p>
              )}
            </div>
          </div>

          {/* Reason Selector */}
          <div>
            <label className="block text-xs font-bold text-navy mb-2">
              Lý do báo cáo vi phạm / sự cố *
            </label>
            <div className="space-y-1.5">
              {reasonList.map((r) => {
                const isSelected = selectedReason === r
                return (
                  <label
                    key={r}
                    className={`flex items-start gap-2.5 rounded-xl border p-2.5 cursor-pointer text-xs transition ${
                      isSelected
                        ? "border-brand bg-brand/5 text-navy font-semibold shadow-2xs"
                        : "border-rule bg-white text-ink hover:bg-mist/50"
                    }`}
                  >
                    <input
                      type="radio"
                      name="reportReason"
                      value={r}
                      checked={isSelected}
                      onChange={() => setSelectedReason(r)}
                      className="mt-0.5 size-3.5 text-brand focus:ring-brand"
                    />
                    <span className="flex-1 leading-snug">{r}</span>
                  </label>
                )
              })}
            </div>
          </div>

          {/* Ô nhập lý do khác nếu chọn "Khác" */}
          {selectedReason === "Khác" && (
            <div className="animate-in fade-in duration-150">
              <label className="block text-xs font-semibold text-navy mb-1">
                Tóm tắt lý do khác *
              </label>
              <input
                type="text"
                value={customReason}
                onChange={(e) => setCustomReason(e.target.value)}
                placeholder="VD: Không hoàn thành ca làm, đòi thêm phụ phí..."
                maxLength={200}
                className="w-full rounded-xl border border-rule bg-snow px-3 py-2 text-xs text-navy placeholder:text-ink-soft/60 focus:border-brand focus:bg-white focus:outline-none transition"
              />
            </div>
          )}

          {/* Detailed Description */}
          <div>
            <div className="flex items-center justify-between mb-1">
              <label className="block text-xs font-bold text-navy">
                Mô tả chi tiết sự việc (tùy chọn)
              </label>
              <span className="text-[11px] text-ink-soft">
                {details.length}/1000 ký tự
              </span>
            </div>
            <textarea
              rows={3}
              value={details}
              onChange={(e) => setDetails(e.target.value)}
              maxLength={1000}
              placeholder="Cung cấp thêm mốc thời gian, bằng chứng hoặc diễn biến chi tiết để Ban quản trị xử lý nhanh hơn..."
              className="w-full rounded-xl border border-rule bg-snow p-3 text-xs text-navy placeholder:text-ink-soft/60 focus:border-brand focus:bg-white focus:outline-none transition resize-none leading-relaxed"
            />
          </div>

          {/* Evidence Images Upload (Required) */}
          <ReportEvidenceUploader
            urls={evidenceUrls}
            onChange={(nextUrls) => {
              setEvidenceUrls(nextUrls)
              if (nextUrls.length > 0 && errorMsg) setErrorMsg("")
            }}
            onUploadingChange={setUploadingEvidence}
            disabled={loading || Boolean(successMsg)}
          />

          {/* Alert Message */}
          {errorMsg && (
            <div className="rounded-xl border border-red-200 bg-red-50 p-2.5 text-xs text-danger flex items-center gap-2 animate-in fade-in duration-150">
              <span>⚠️</span>
              <span>{errorMsg}</span>
            </div>
          )}

          {successMsg && (
            <div className="rounded-xl border border-mint/70 bg-mint/30 p-2.5 text-xs font-semibold text-[#12793a] flex items-center gap-2 animate-in fade-in duration-150">
              <span>{successMsg}</span>
            </div>
          )}

          {/* Footer Actions */}
          <div className="flex items-center justify-end gap-2.5 pt-2 border-t border-rule">
            <Button
              type="button"
              variant="ghost"
              onClick={onClose}
              disabled={loading || uploadingEvidence}
              className="!py-2 !px-4 text-xs font-semibold cursor-pointer"
            >
              Hủy
            </Button>

            <Button
              type="submit"
              disabled={loading || uploadingEvidence || Boolean(successMsg)}
              className="!py-2 !px-5 text-xs font-bold bg-danger hover:bg-danger/90 text-white shadow-md hover:shadow-lg transition cursor-pointer active:scale-95"
            >
              {loading ? "Đang gửi báo cáo..." : "🚩 Gửi báo cáo"}
            </Button>
          </div>
        </form>
      </div>
    </div>
  )
}
