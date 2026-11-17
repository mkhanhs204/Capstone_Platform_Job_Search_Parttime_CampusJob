import { Stars } from "./recruiter"
import { Modal, areaCls } from "./seeker"
import { Button } from "./ui"
import { getStarRatingLabel } from "../utils/recruiterHelpers"

export function ReviewCandidateModal({
  open,
  title = "Đánh giá ứng viên sau khi hoàn thành",
  subtitle,
  rating,
  onRatingChange,
  comment,
  onCommentChange,
  submitting,
  error,
  onClose,
  onSubmit,
}: {
  open: boolean
  title?: string
  subtitle?: string
  rating: number
  onRatingChange: (value: number) => void
  comment: string
  onCommentChange: (value: string) => void
  submitting: boolean
  error?: string
  onClose: () => void
  onSubmit: () => void
}) {
  if (!open) return null

  return (
    <Modal title={title} onClose={onClose}>
      <div className="space-y-4">
        {subtitle && <p className="text-xs text-ink-soft">{subtitle}</p>}

        {error && (
          <p className="rounded-xl border border-danger/30 bg-danger/10 px-3 py-2 text-xs font-semibold text-danger">
            ⚠️ {error}
          </p>
        )}

        <div>
          <label className="mb-2 block text-xs font-bold uppercase tracking-wider text-ink-soft">
            Chất lượng làm việc (1 – 5 sao)
          </label>
          <div className="flex flex-col items-center justify-center gap-2 rounded-2xl border border-rule bg-snow py-4">
            <Stars value={rating} onChange={onRatingChange} size="xl" />
            <span className="text-sm font-bold text-[#b88700]">
              {rating}/5 sao · {getStarRatingLabel(rating)}
            </span>
          </div>
        </div>

        <div>
          <label className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
            Nhận xét & Góp ý (Tùy chọn)
          </label>
          <textarea
            rows={4}
            value={comment}
            onChange={(e) => onCommentChange(e.target.value)}
            placeholder="Nhập nhận xét về thái độ, tác phong và chất lượng công việc..."
            className={areaCls}
            maxLength={1000}
          />
          <p className="mt-1 text-right text-[11px] text-ink-soft">
            {comment.length}/1000 ký tự
          </p>
        </div>

        <div className="flex items-center justify-end gap-2 pt-2">
          <Button
            type="button"
            variant="ghost"
            disabled={submitting}
            onClick={onClose}
          >
            Đóng
          </Button>
          <Button
            type="button"
            variant="primary"
            disabled={submitting}
            onClick={onSubmit}
            className="!bg-[#5b34c9] hover:!bg-[#4828a1]"
          >
            {submitting ? "Đang gửi..." : "Gửi đánh giá"}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
