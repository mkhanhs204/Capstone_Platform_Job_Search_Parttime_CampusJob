import { useState } from "react"
import { formatOfferDeadlineVi } from "../../api/offers"
import { shiftPairsApi, type OfferPairContextDto, type OfferPairItemDto } from "../../api/shiftPairs"
import { parseUtcDate } from "../../api/users"

interface Props {
  context: OfferPairContextDto
  /** Trạng thái của đơn đang mở. */
  status: string
  canConfirm: boolean
  canDecline: boolean
  busy: boolean
  onConfirm: () => void
  onDecline: () => void
  onClose: () => void
  onFindAnotherSecondShift: () => void
  /** Ca 1 không thành: tính lại đường cho ca đang giữ. */
  onReplan: () => void
}

const ENDED = ["REJECTED", "OFFER_EXPIRED", "WITHDRAWN", "DECLINED", "CANCELLED_CONFLICT"]

/** Khối đầu hộp thoại lời mời: ca kia đang ra sao và ứng viên có những lựa chọn nào. */
export default function PairOfferNotice(props: Props) {
  const { context, status } = props
  const items = context.pairs.filter((item) =>
    item.situation === "SECOND_OFFER_FIRST_PENDING" || item.situation === "FIRST_OFFER_SECOND_PENDING" ||
    item.situation === "BOTH_OFFERED" || item.situation === "FIRST_ENDED" || item.situation === "SECOND_ENDED" ||
    item.travelFits === false)
  if (items.length === 0 || (status !== "OFFERED" && status !== "CONFIRMED")) return null

  return (
    <div data-testid="pair-offer-notice" className="space-y-2">
      {items.map((item) => (
        <PairItem key={item.pairId} item={item} {...props} />
      ))}
    </div>
  )
}

function PairItem({
  item,
  context,
  status,
  canConfirm,
  canDecline,
  busy,
  onConfirm,
  onDecline,
  onClose,
  onFindAnotherSecondShift,
  onReplan,
}: Props & { item: OfferPairItemDto }) {
  const [remind, setRemind] = useState(item.reminderEnabled)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState("")
  const second = !item.isPrimary
  const offered = status === "OFFERED"
  const name = `'${item.otherJobTitle}'`

  const deadline = parseUtcDate(context.effectiveDeadlineUtc)
  const minutesLeft = deadline ? Math.ceil((deadline.getTime() - Date.now()) / 60_000) : null
  const byLeaveTime = Boolean(
    deadline && parseUtcDate(item.leaveAtUtc)?.getTime() === deadline.getTime(),
  )

  const waitMore = async () => {
    if (minutesLeft === null || minutesLeft < 15) {
      onClose()
      return
    }
    setSaving(true)
    setError("")
    try {
      await shiftPairsApi.setReminder(context.applicationId, remind)
      onClose()
    } catch {
      setError("Chưa lưu được lời nhắc. Vui lòng thử lại.")
    } finally {
      setSaving(false)
    }
  }

  const bothDeadlines = [
    { label: "Ca 1", value: second ? item.otherDeadlineUtc : context.effectiveDeadlineUtc },
    { label: "Ca 2", value: second ? context.effectiveDeadlineUtc : item.otherDeadlineUtc },
  ]

  return (
    <div className="rounded-2xl border border-amber-300 bg-amber-50 p-3.5 text-xs text-navy">
      {item.situation === "SECOND_OFFER_FIRST_PENDING" && second && offered && (
        <>
          <p className="font-bold">Ca 1 {name} chưa có kết quả.</p>
          {byLeaveTime && minutesLeft !== null && minutesLeft <= 0 ? (
            <p className="mt-0.5">
              Đã qua giờ cần xuất phát (<strong>{formatOfferDeadlineVi(context.effectiveDeadlineUtc)}</strong>). Lời mời vẫn
              còn hạn, hãy chắc là bạn còn kịp giờ trước khi nhận.
            </p>
          ) : (
            <p className="mt-0.5">
              Bạn cần trả lời ca 2 trước <strong>{formatOfferDeadlineVi(context.effectiveDeadlineUtc)}</strong>
              {byLeaveTime ? " để kịp xuất phát." : "."}
            </p>
          )}
          <div className="mt-2.5 space-y-2">
            <div className="flex flex-wrap items-center gap-2">
              <button
                type="button"
                data-testid="pair-wait"
                disabled={saving || busy}
                onClick={() => void waitMore()}
                className="cursor-pointer rounded-xl border border-rule bg-white px-3 py-1.5 font-bold disabled:opacity-50"
              >
                Chờ thêm
              </button>
              {minutesLeft !== null && minutesLeft >= 15 ? (
                <label className="flex items-center gap-1.5">
                  <input
                    type="checkbox"
                    data-testid="pair-remind"
                    checked={remind}
                    onChange={(event) => setRemind(event.target.checked)}
                  />
                  Nhắc tôi trước 15 phút
                </label>
              ) : (
                minutesLeft !== null && minutesLeft > 0 && <span>Còn {minutesLeft} phút để trả lời</span>
              )}
            </div>
            {canDecline && (
              <button
                type="button"
                data-testid="pair-decline"
                disabled={busy}
                onClick={onDecline}
                className="cursor-pointer rounded-xl border border-danger/30 bg-white px-3 py-1.5 font-bold text-danger disabled:opacity-50"
              >
                Từ chối ca 2
              </button>
            )}
            {canConfirm && (
              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  data-testid="pair-confirm"
                  disabled={busy}
                  onClick={onConfirm}
                  className="cursor-pointer rounded-xl bg-brand px-3 py-1.5 font-bold text-white disabled:opacity-50"
                >
                  Vẫn nhận ca 2
                </button>
                <span>Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2.</span>
              </div>
            )}
          </div>
          {error && <p role="alert" className="mt-1.5 font-semibold text-danger">{error}</p>}
        </>
      )}

      {item.situation === "FIRST_OFFER_SECOND_PENDING" && !second && (
        <p>Nhận ca này không ảnh hưởng đến đơn ca 2 {name}.</p>
      )}

      {item.situation === "BOTH_OFFERED" && (
        <>
          <p className="font-bold">Bạn đang có lời mời cho cả hai ca ({name} là ca {second ? 1 : 2}).</p>
          {bothDeadlines.map((row) => (
            <p key={row.label}>
              {row.label}: hạn trả lời <strong>{formatOfferDeadlineVi(row.value)}</strong>
            </p>
          ))}
          {second && <p className="mt-1">Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2.</p>}
        </>
      )}

      {item.situation === "FIRST_ENDED" && second && (
        <>
          <p className="font-semibold">
            {status === "CONFIRMED"
              ? "Ca 1 không thành. Ca 2 vẫn còn hiệu lực, bạn vẫn cần đi làm."
              : `Ca 1 ${name} không thành. Bạn muốn giữ hay bỏ ca 2?`}
          </p>
          <button type="button" onClick={onReplan} className="mt-1.5 cursor-pointer font-bold text-brand underline">
            Tính lại hành trình
          </button>
        </>
      )}

      {item.situation === "SECOND_ENDED" && !second && (
        <>
          <p className="font-semibold">Ca 2 không thành. Ca 1 không thay đổi.</p>
          <button type="button" onClick={onFindAnotherSecondShift} className="mt-1.5 cursor-pointer font-bold text-brand underline">
            Tìm ca 2 khác
          </button>
        </>
      )}

      {item.travelFits === false && !ENDED.includes(item.otherStatus) && (
        <p className="mt-1 font-semibold text-amber-800">Thời gian giữa hai ca có thể không đủ để di chuyển.</p>
      )}
    </div>
  )
}
