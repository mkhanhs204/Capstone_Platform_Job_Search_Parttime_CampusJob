import { useEffect, useState } from "react"
import { Pill, Stars } from "./recruiter"
import { Modal, areaCls, initials } from "./seeker"
import { Button } from "./ui"
import {
  getErrorMessage,
  recruitersApi,
  type RecruiterCandidateDetailDto,
} from "../api"

interface CandidateModalProps {
  jobId: number
  applicationId: number
  onClose: () => void
  onActionSuccess?: () => void
}

const statusTone: Record<string, [string, string]> = {
  Pending: ["Chờ duyệt", "bg-sky text-brand"],
  Offered: ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"],
  Confirmed: ["Đã chốt ca", "bg-mint text-[#12793a]"],
  Completed: ["Hoàn thành", "bg-lilac text-[#5b34c9]"],
  Rejected: ["Đã từ chối", "bg-pink text-[#b4235a]"],
  NoShow: ["Vắng mặt", "bg-mist text-ink-soft"],
  Withdrawn: ["Đã rút đơn", "bg-mist text-ink-soft"],
  PENDING: ["Chờ duyệt", "bg-sky text-brand"],
  OFFERED: ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"],
  CONFIRMED: ["Đã chốt ca", "bg-mint text-[#12793a]"],
  COMPLETED: ["Hoàn thành", "bg-lilac text-[#5b34c9]"],
  REJECTED: ["Đã từ chối", "bg-pink text-[#b4235a]"],
  NO_SHOW: ["Vắng mặt", "bg-mist text-ink-soft"],
}

export function CandidateModal({ jobId, applicationId, onClose, onActionSuccess }: CandidateModalProps) {
  const [detail, setDetail] = useState<RecruiterCandidateDetailDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [submitting, setSubmitting] = useState(false)

  // Actions state
  const [actionPrompt, setActionPrompt] = useState<"" | "offer" | "reject" | "complete" | "noshow" | "review">("")
  const [reason, setReason] = useState("")
  const [rating, setRating] = useState(5)
  const [reviewComment, setReviewComment] = useState("")

  const fetchDetail = async () => {
    setLoading(true)
    setErrorMsg("")
    try {
      const data = await recruitersApi.getCandidateApplicationDetail(jobId, applicationId)
      setDetail(data)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void fetchDetail()
  }, [jobId, applicationId])

  const handleSendOffer = async () => {
    setSubmitting(true)
    setErrorMsg("")
    try {
      await recruitersApi.sendJobOffer(jobId, applicationId)
      setActionPrompt("")
      await fetchDetail()
      onActionSuccess?.()
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleReject = async () => {
    if (!reason.trim()) {
      setErrorMsg("Vui lòng nhập lý do từ chối ứng viên.")
      return
    }
    setSubmitting(true)
    setErrorMsg("")
    try {
      await recruitersApi.rejectCandidate(jobId, applicationId, reason.trim())
      setActionPrompt("")
      setReason("")
      await fetchDetail()
      onActionSuccess?.()
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleComplete = async () => {
    setSubmitting(true)
    setErrorMsg("")
    try {
      await recruitersApi.confirmJobCompletion(jobId, applicationId)
      setActionPrompt("")
      await fetchDetail()
      onActionSuccess?.()
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleNoShow = async () => {
    if (!reason.trim()) {
      setErrorMsg("Vui lòng nhập ghi chú / lý do xác nhận ứng viên vắng mặt.")
      return
    }
    setSubmitting(true)
    setErrorMsg("")
    try {
      await recruitersApi.reportCandidateNoShow(jobId, applicationId, reason.trim())
      setActionPrompt("")
      setReason("")
      await fetchDetail()
      onActionSuccess?.()
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  const handleReview = async () => {
    setSubmitting(true)
    setErrorMsg("")
    try {
      await recruitersApi.reviewCandidate(jobId, applicationId, {
        rating,
        comment: reviewComment.trim() || undefined,
      })
      setActionPrompt("")
      setReviewComment("")
      await fetchDetail()
      onActionSuccess?.()
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  if (loading) {
    return (
      <Modal title="Hồ sơ ứng viên" onClose={onClose}>
        <div className="py-12 text-center text-ink-soft">Đang nạp chi tiết hồ sơ & dữ liệu AI...</div>
      </Modal>
    )
  }

  if (!detail) {
    return (
      <Modal title="Hồ sơ ứng viên" onClose={onClose}>
        <div className="py-6 text-center text-danger">
          {errorMsg || "Không tìm thấy hồ sơ ứng viên."}
        </div>
      </Modal>
    )
  }

  const statusBadge = statusTone[detail.status] || [detail.status, "bg-mist text-ink-soft"]
  const isPending = detail.status === "Pending" || detail.status === "PENDING"
  const isOffered = detail.status === "Offered" || detail.status === "OFFERED"
  const isConfirmed = detail.status === "Confirmed" || detail.status === "CONFIRMED"
  const isCompleted = detail.status === "Completed" || detail.status === "COMPLETED"

  return (
    <Modal title="Chi tiết Hồ sơ Ứng viên & Đánh giá AI" onClose={onClose}>
      <div className="space-y-5">
        {/* Header ứng viên */}
        <div className="flex items-center gap-4 border-b border-rule pb-4">
          {detail.avatarUrl ? (
            <img src={detail.avatarUrl} alt={detail.fullName} className="size-14 rounded-2xl object-cover border border-rule" />
          ) : (
            <span className="grid size-14 place-items-center rounded-2xl bg-sun font-display text-xl font-bold text-navy">
              {initials(detail.fullName)}
            </span>
          )}
          <div className="min-w-0 flex-1">
            <h3 className="font-display text-xl font-bold text-navy">{detail.fullName}</h3>
            <p className="text-sm text-ink-soft">
              {detail.school || "Sinh viên"} {detail.major ? `• ${detail.major}` : ""} {detail.academicYear ? `• Năm ${detail.academicYear}` : ""}
            </p>
          </div>
          <Pill t={statusBadge} />
        </div>

        {/* Thông tin ca làm & liên hệ */}
        <div className="grid gap-3 sm:grid-cols-2 rounded-2xl bg-snow p-4 text-sm">
          <div>
            <span className="block text-xs font-semibold text-ink-soft">Ca làm việc ứng tuyển</span>
            <p className="font-bold text-navy">
              {detail.shiftWorkDate ? new Date(detail.shiftWorkDate).toLocaleDateString("vi-VN", { weekday: "short", day: "2-digit", month: "2-digit", year: "numeric" }) : ""}
            </p>
            <p className="text-xs font-mono text-ink-soft">
              ⏰ {detail.shiftStartTime?.slice(0, 5)} - {detail.shiftEndTime?.slice(0, 5)}
            </p>
          </div>
          <div>
            <span className="block text-xs font-semibold text-ink-soft">Liên hệ trực tiếp</span>
            <p className="font-medium text-ink">📧 {detail.email}</p>
            <p className="font-medium text-ink">📞 {detail.phoneNumber || "Chưa cập nhật SĐT"}</p>
          </div>
        </div>

        {/* Bio & Kỹ năng */}
        {detail.bio && (
          <div>
            <h4 className="text-xs font-bold uppercase text-ink-soft mb-1">Giới thiệu bản thân</h4>
            <p className="rounded-xl border border-rule bg-white p-3 text-sm leading-relaxed text-ink">{detail.bio}</p>
          </div>
        )}

        {detail.skills && detail.skills.length > 0 && (
          <div>
            <h4 className="text-xs font-bold uppercase text-ink-soft mb-1.5">Kỹ năng chuyên môn</h4>
            <div className="flex flex-wrap gap-1.5">
              {detail.skills.map((s, idx) => (
                <span key={idx} className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">
                  {s}
                </span>
              ))}
            </div>
          </div>
        )}

        {/* CV Snapshot & Cover note */}
        <div className="space-y-2">
          <h4 className="text-xs font-bold uppercase text-ink-soft">Hồ sơ ứng tuyển & CV Snapshot</h4>
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-white p-3.5">
            <div className="flex items-center gap-3">
              <span className="grid size-10 place-items-center rounded-xl bg-pink/20 text-danger text-lg">📄</span>
              <div>
                <p className="text-sm font-bold text-navy">Bản sao CV lúc nộp đơn (Snapshot)</p>
                <p className="text-xs text-ink-soft">Lưu trữ nguyên vẹn dữ liệu ứng tuyển</p>
              </div>
            </div>
            {detail.cvSnapshotUrl ? (
              <a
                href={detail.cvSnapshotUrl}
                target="_blank"
                rel="noreferrer"
                className="rounded-full bg-navy px-4 py-1.5 text-xs font-bold text-white hover:bg-brand transition-colors"
              >
                Mở xem PDF ↗
              </a>
            ) : (
              <span className="text-xs text-ink-soft italic">Không đính kèm file CV</span>
            )}
          </div>

          {detail.coverLetter && (
            <div className="rounded-xl border border-rule bg-snow p-3 text-xs leading-relaxed text-ink">
              <b className="text-navy">Lời nhắn của ứng viên:</b> "{detail.coverLetter}"
            </div>
          )}
        </div>

        {/* Portfolio Media */}
        {detail.portfolioMedia && detail.portfolioMedia.length > 0 && (
          <div>
            <h4 className="text-xs font-bold uppercase text-ink-soft mb-2">Ảnh dự án / Portfolio minh chứng</h4>
            <div className="grid grid-cols-3 gap-2">
              {detail.portfolioMedia.map((m) => (
                <a key={m.id} href={m.mediaUrl} target="_blank" rel="noreferrer" className="group overflow-hidden rounded-xl border border-rule">
                  <img src={m.mediaUrl} alt={m.title || "Portfolio"} className="aspect-video w-full object-cover transition-transform group-hover:scale-105" />
                </a>
              ))}
            </div>
          </div>
        )}

        {/* BẢNG ĐỐI CHIẾU TIÊU CHÍ AI (GEMINI SCREENING BREAKDOWN) */}
        <div>
          <div className="mb-2 flex items-center justify-between">
            <h4 className="text-xs font-bold uppercase text-navy flex items-center gap-1.5">
              <span>✨ Kết quả Sàng lọc AI (Gemini AI Screening)</span>
            </h4>
            <span className="rounded-full bg-lilac/50 px-2.5 py-0.5 text-xs font-bold text-[#5b34c9]">
              Tiến trình: {detail.aiScreeningStatus}
            </span>
          </div>

          {detail.criteriaEvaluations && detail.criteriaEvaluations.length > 0 ? (
            <div className="space-y-2 rounded-2xl border border-rule bg-white p-3">
              {detail.criteriaEvaluations.map((cr) => {
                const matchBadge =
                  cr.status === "MATCH"
                    ? "bg-mint text-[#12793a]"
                    : cr.status === "NO_MATCH"
                    ? "bg-pink text-[#b4235a]"
                    : "bg-butter text-[#8a6a00]"

                return (
                  <div key={cr.criterionId} className="rounded-xl border border-rule bg-snow/60 p-3">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <span className="text-sm font-bold text-navy">{cr.criterionName}</span>
                        <span className="text-xs text-ink-soft">{cr.isRequired ? "(Bắt buộc)" : "(Ưu tiên)"}</span>
                      </div>
                      <span className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${matchBadge}`}>
                        {cr.status}
                      </span>
                    </div>
                    {cr.reason && (
                      <p className="mt-1.5 text-xs text-ink-soft leading-relaxed border-t border-rule/50 pt-1.5">
                        🤖 <b>Phân tích AI:</b> {cr.reason}
                      </p>
                    )}
                  </div>
                )
              })}
            </div>
          ) : (
            <p className="text-xs text-ink-soft italic">Công việc này chưa thiết lập tiêu chí sàng lọc AI.</p>
          )}
        </div>

        {/* Hạn chót Offer đếm ngược */}
        {isOffered && detail.offerExpiresAtUtc && (
          <div className="rounded-2xl border border-butter bg-butter/20 p-3.5 text-xs font-medium text-[#8a6a00]">
            ⏳ <b>Lời mời nhận việc đang có hiệu lực.</b> Hạn chót sinh viên phản hồi:{" "}
            {new Date(detail.offerExpiresAtUtc).toLocaleString("vi-VN")}. Sau thời gian này chỗ sẽ tự động được giải phóng.
          </div>
        )}

        {/* Lịch sử trạng thái */}
        {detail.statusHistory && detail.statusHistory.length > 0 && (
          <div>
            <h4 className="text-xs font-bold uppercase text-ink-soft mb-2">Lịch sử trạng thái đơn</h4>
            <div className="max-h-36 overflow-y-auto space-y-1.5 text-xs text-ink-soft rounded-xl border border-rule p-2.5 bg-snow">
              {detail.statusHistory.map((h) => (
                <div key={h.id} className="flex justify-between gap-2 py-0.5 border-b border-rule/40 last:border-0">
                  <span>
                    <b>{h.newStatus}</b> {h.reasonCode ? `(${h.reasonCode})` : ""}: {h.details || "Cập nhật trạng thái"}
                  </span>
                  <span className="shrink-0 font-mono text-[11px]">
                    {new Date(h.createdAtUtc).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })}
                  </span>
                </div>
              ))}
            </div>
          </div>
        )}

        {errorMsg && (
          <div className="rounded-xl bg-danger/10 p-3 text-xs font-semibold text-danger">
            ⚠️ {errorMsg}
          </div>
        )}

        {/* CÁC FORM TƯƠNG TÁC NGHIỆP VỤ */}
        {actionPrompt === "reject" && (
          <div className="rounded-2xl border border-danger/30 bg-danger/5 p-4 space-y-2">
            <h5 className="text-sm font-bold text-danger">Từ chối đơn ứng tuyển này?</h5>
            <textarea
              rows={2}
              placeholder="Nhập lý do từ chối gửi cho ứng viên..."
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              className={areaCls}
            />
            <div className="flex gap-2 justify-end">
              <Button variant="ghost" onClick={() => setActionPrompt("")} disabled={submitting} className="!py-1 text-xs">
                Hủy
              </Button>
              <Button onClick={handleReject} disabled={submitting} className="!py-1 text-xs !bg-danger">
                {submitting ? "Đang xử lý..." : "Xác nhận từ chối"}
              </Button>
            </div>
          </div>
        )}

        {actionPrompt === "noshow" && (
          <div className="rounded-2xl border border-mist bg-snow p-4 space-y-2">
            <h5 className="text-sm font-bold text-navy">Báo cáo ứng viên vắng mặt (No-Show)?</h5>
            <p className="text-xs text-ink-soft">Hành động này sẽ ghi nhận vi phạm uy tín vào hồ sơ sinh viên.</p>
            <textarea
              rows={2}
              placeholder="Nhập ghi chú hoặc lý do vắng mặt..."
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              className={areaCls}
            />
            <div className="flex gap-2 justify-end">
              <Button variant="ghost" onClick={() => setActionPrompt("")} disabled={submitting} className="!py-1 text-xs">
                Hủy
              </Button>
              <Button onClick={handleNoShow} disabled={submitting} className="!py-1 text-xs">
                {submitting ? "Đang xử lý..." : "Xác nhận No-Show"}
              </Button>
            </div>
          </div>
        )}

        {actionPrompt === "offer" && (
          <div className="rounded-2xl border border-butter bg-butter/10 p-4 space-y-2">
            <h5 className="text-sm font-bold text-navy">Gửi lời mời nhận việc (Job Offer)?</h5>
            <p className="text-xs text-ink-soft">
              Hệ thống sẽ giữ 1 chỗ trong ca làm cho sinh viên với thời hạn 12 giờ. Bạn có chắc chắn muốn gửi Offer?
            </p>
            <div className="flex gap-2 justify-end">
              <Button variant="ghost" onClick={() => setActionPrompt("")} disabled={submitting} className="!py-1 text-xs">
                Hủy
              </Button>
              <Button onClick={handleSendOffer} disabled={submitting} className="!py-1 text-xs">
                {submitting ? "Đang gửi..." : "Gửi lời mời ngay"}
              </Button>
            </div>
          </div>
        )}

        {actionPrompt === "complete" && (
          <div className="rounded-2xl border border-mint bg-mint/10 p-4 space-y-2">
            <h5 className="text-sm font-bold text-[#12793a]">Xác nhận hoàn thành ca làm việc?</h5>
            <p className="text-xs text-ink-soft">
              Chỉ xác nhận khi ca làm việc đã kết thúc và ứng viên hoàn thành tốt nhiệm vụ. Thao tác này sẽ mở khóa tính năng Chấm sao & Đánh giá.
            </p>
            <div className="flex gap-2 justify-end">
              <Button variant="ghost" onClick={() => setActionPrompt("")} disabled={submitting} className="!py-1 text-xs">
                Hủy
              </Button>
              <Button onClick={handleComplete} disabled={submitting} className="!py-1 text-xs">
                {submitting ? "Đang xử lý..." : "Xác nhận hoàn thành"}
              </Button>
            </div>
          </div>
        )}

        {actionPrompt === "review" && (
          <div className="rounded-2xl border border-lilac bg-lilac/10 p-4 space-y-3">
            <h5 className="text-sm font-bold text-navy">Chấm sao & Đánh giá sinh viên (Mỗi ca tối đa 1 lần)</h5>
            <div className="flex items-center gap-2">
              <span className="text-xs font-semibold text-ink-soft">Chấm điểm:</span>
              <Stars value={rating} onChange={setRating} />
            </div>
            <textarea
              rows={2}
              placeholder="Nhận xét thái độ, sự đúng giờ, chất lượng công việc..."
              value={reviewComment}
              onChange={(e) => setReviewComment(e.target.value)}
              className={areaCls}
            />
            <div className="flex gap-2 justify-end">
              <Button variant="ghost" onClick={() => setActionPrompt("")} disabled={submitting} className="!py-1 text-xs">
                Hủy
              </Button>
              <Button onClick={handleReview} disabled={submitting} className="!py-1 text-xs">
                {submitting ? "Đang gửi..." : "Gửi đánh giá"}
              </Button>
            </div>
          </div>
        )}

        {/* NÚT THAO TÁC CHÍNH DƯỚI MODAL */}
        {!actionPrompt && (
          <div className="flex flex-wrap items-center justify-end gap-2.5 border-t border-rule pt-4">
            {isPending && (
              <>
                <Button variant="ghost" onClick={() => setActionPrompt("reject")} className="!text-danger">
                  Từ chối
                </Button>
                <Button onClick={() => setActionPrompt("offer")}>
                  Gửi lời mời nhận việc
                </Button>
              </>
            )}

            {isOffered && (
              <Button variant="ghost" onClick={() => setActionPrompt("reject")} className="!text-danger">
                Hủy lời mời / Từ chối
              </Button>
            )}

            {isConfirmed && (
              <>
                <Button variant="ghost" onClick={() => setActionPrompt("noshow")} className="!text-danger">
                  Báo vắng mặt (No-Show)
                </Button>
                <Button onClick={() => setActionPrompt("complete")}>
                  Xác nhận hoàn thành ca
                </Button>
              </>
            )}

            {isCompleted && (
              <Button onClick={() => setActionPrompt("review")}>
                ⭐ Chấm sao & Đánh giá
              </Button>
            )}

            <Button variant="ghost" onClick={onClose}>
              Đóng
            </Button>
          </div>
        )}
      </div>
    </Modal>
  )
}
