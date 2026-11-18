import { Modal, areaCls, initials } from "./seeker"
import { Button } from "./ui"

interface CandidateModalSummaryProps {
  fullName: string
  avatarUrl?: string | null
  subtitle?: string | null
  error?: string
}

function CandidateModalSummary({
  fullName,
  avatarUrl,
  subtitle,
  error,
}: CandidateModalSummaryProps) {
  return (
    <>
      <div className="flex items-center gap-3 rounded-xl border border-rule bg-snow p-3">
        {avatarUrl ? (
          <img
            src={avatarUrl}
            alt={fullName}
            className="size-11 shrink-0 rounded-xl object-cover border border-rule"
          />
        ) : (
          <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-sun font-display text-sm font-bold text-navy">
            {initials(fullName)}
          </span>
        )}
        <div className="min-w-0 flex-1">
          <p className="truncate font-display text-sm font-bold text-navy">{fullName}</p>
          {subtitle && <p className="truncate text-xs text-ink-soft">{subtitle}</p>}
        </div>
      </div>

      {error && (
        <div className="rounded-xl bg-danger/10 p-3 text-xs font-semibold text-danger">
          ⚠️ {error}
        </div>
      )}
    </>
  )
}

export interface CandidateCompleteConfirmModalProps {
  isOpen: boolean
  title: string
  candidateName: string
  avatarUrl?: string | null
  jobTitle?: string | null
  workLabel?: string
  noteText: string
  submitting: boolean
  error?: string
  siblingShiftCount?: number
  applyToAllSiblings?: boolean
  onToggleApplyToAllSiblings?: (checked: boolean) => void
  onClose: () => void
  onConfirm: () => void
}

export function CandidateCompleteConfirmModal({
  isOpen,
  title,
  candidateName,
  avatarUrl,
  jobTitle,
  workLabel = "ca làm việc",
  noteText,
  submitting,
  error,
  siblingShiftCount = 0,
  applyToAllSiblings = false,
  onToggleApplyToAllSiblings,
  onClose,
  onConfirm,
}: CandidateCompleteConfirmModalProps) {
  if (!isOpen) return null

  const showBatchCheckbox = siblingShiftCount > 0 && Boolean(onToggleApplyToAllSiblings)
  const confirmLabel = submitting
    ? "Đang xử lý..."
    : showBatchCheckbox && applyToAllSiblings
    ? `✓ Hoàn thành cả ${siblingShiftCount + 1} ca`
    : "✓ Xác nhận hoàn thành"

  return (
    <Modal
      title={title}
      className="max-w-md"
      onClose={() => {
        if (!submitting) onClose()
      }}
    >
      <div className="space-y-4">
        <CandidateModalSummary
          fullName={candidateName}
          avatarUrl={avatarUrl}
          subtitle={jobTitle}
          error={error}
        />

        <p className="text-sm text-navy leading-relaxed">
          Bạn có chắc chắn muốn xác nhận ứng viên <b>{candidateName}</b> đã hoàn thành {workLabel} theo đúng thỏa thuận?
        </p>

        <div className="rounded-xl bg-mint/20 border border-[#12793a]/30 p-3 text-xs text-[#12793a] leading-relaxed">
          💡 {noteText}
        </div>

        {showBatchCheckbox && (
          <label className="flex items-center gap-2 rounded-xl border border-[#12793a]/30 bg-white p-3 text-xs font-semibold text-navy cursor-pointer select-none">
            <input
              type="checkbox"
              checked={applyToAllSiblings}
              onChange={(e) => onToggleApplyToAllSiblings?.(e.target.checked)}
              className="size-3.5 rounded accent-[#12793a] cursor-pointer"
            />
            <span>
              Áp dụng hoàn thành cho cả <b className="text-[#12793a]">{siblingShiftCount + 1} ca</b> đã chốt
            </span>
          </label>
        )}

        <div className="flex items-center justify-end gap-2 pt-2">
          <Button type="button" variant="ghost" onClick={onClose} disabled={submitting}>
            Hủy
          </Button>
          <Button
            type="button"
            variant="primary"
            onClick={onConfirm}
            disabled={submitting}
            className="!bg-[#12793a] hover:!bg-[#0e6330]"
          >
            {confirmLabel}
          </Button>
        </div>
      </div>
    </Modal>
  )
}

const NOSHOW_PRESET_REASONS = [
  "Không đến nhận ca như đã chốt",
  "Không liên lạc được qua điện thoại",
  "Đến muộn quá thời gian quy định",
] as const

export interface CandidateNoShowModalProps {
  isOpen: boolean
  candidateName: string
  avatarUrl?: string | null
  jobTitle?: string | null
  reason: string
  submitting: boolean
  error?: string
  onReasonChange: (value: string) => void
  onClose: () => void
  onConfirm: () => void
}

export function CandidateNoShowModal({
  isOpen,
  candidateName,
  avatarUrl,
  jobTitle,
  reason,
  submitting,
  error,
  onReasonChange,
  onClose,
  onConfirm,
}: CandidateNoShowModalProps) {
  if (!isOpen) return null

  return (
    <Modal
      title="Báo cáo ứng viên vắng mặt"
      className="max-w-md"
      onClose={() => {
        if (!submitting) onClose()
      }}
    >
      <div className="space-y-4">
        <CandidateModalSummary
          fullName={candidateName}
          avatarUrl={avatarUrl}
          subtitle={jobTitle}
          error={error}
        />

        <div className="rounded-xl bg-danger/10 border border-danger/25 p-3 text-xs text-danger leading-relaxed">
          ⚠️ Thao tác này sẽ chuyển đơn sang trạng thái <b>Vắng mặt (No-show)</b> và ảnh hưởng trực tiếp đến điểm uy tín của ứng viên.
        </div>

        <div className="space-y-2">
          <div className="flex items-center justify-between text-xs">
            <span className="font-semibold text-navy">Lý do vắng mặt *</span>
            <span className="text-ink-soft">{reason.length}/500</span>
          </div>
          <div className="flex flex-wrap gap-1.5">
            {NOSHOW_PRESET_REASONS.map((preset) => (
              <button
                key={preset}
                type="button"
                onClick={() => onReasonChange(preset)}
                className={`rounded-full border px-2.5 py-1 text-[11px] font-medium transition cursor-pointer ${
                  reason.trim() === preset
                    ? "border-danger bg-danger/10 text-danger font-semibold"
                    : "border-rule bg-snow text-ink-soft hover:border-danger/40 hover:text-navy"
                }`}
              >
                {preset}
              </button>
            ))}
          </div>
          <textarea
            rows={3}
            maxLength={500}
            placeholder="Nhập chi tiết lý do / ghi chú vắng mặt *"
            value={reason}
            onChange={(e) => onReasonChange(e.target.value)}
            className={areaCls}
          />
        </div>

        <div className="flex justify-end gap-2 pt-1">
          <Button type="button" variant="ghost" onClick={onClose} disabled={submitting}>
            Hủy
          </Button>
          <Button
            type="button"
            onClick={onConfirm}
            disabled={submitting || !reason.trim()}
            className="!bg-danger disabled:opacity-50"
          >
            {submitting ? "Đang xử lý..." : "Xác nhận vắng mặt"}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
