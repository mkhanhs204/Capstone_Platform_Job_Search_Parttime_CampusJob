import { useEffect, useRef, type ReactNode } from "react"
import { buildJourneyLink } from "../utils/journeyLink"
import type { PendingShiftPair } from "../utils/pendingShiftPair"

export interface AppliedShift {
  jobId: number
  shiftRef: string
  date: string | null
  start: string
  end: string
  /** Có khi vừa gửi đơn ca 2 của một cặp đã chọn trên bản đồ. */
  pair: PendingShiftPair | null
}

interface Props {
  applied: AppliedShift
  jobTitle: string
  /** Kết quả ghép cặp, hoặc nút thử lại khi ghép chưa được. */
  pairNotice?: ReactNode
  onDismiss: () => void
}

const primary = "inline-flex min-h-11 cursor-pointer items-center rounded-full bg-brand px-4 text-sm font-bold text-white transition hover:opacity-90"
const secondary = "inline-flex min-h-11 cursor-pointer items-center rounded-full border border-brand/40 bg-white px-4 text-sm font-bold text-brand transition hover:bg-sky"

const clockOf = (local: string | null) => local?.slice(11, 16) ?? ""

function Step({ time, title, note }: { time: string; title: string; note?: string }) {
  return (
    <li className="flex gap-3">
      <b className="w-12 shrink-0 tabular-nums">{time}</b>
      <span>
        <b className="block">{title}</b>
        {note && <span className="block text-ink-soft">{note}</span>}
      </span>
    </li>
  )
}

/** Khối ngay sau khi gửi đơn: mời tìm ca 2, hoặc tóm tắt cả hai đơn khi vừa gửi đơn ca 2. */
export function AfterApplyCard({ applied, jobTitle, pairNotice, onDismiss }: Props) {
  const cardRef = useRef<HTMLDivElement>(null)
  useEffect(() => {
    cardRef.current?.scrollIntoView?.({ block: "center", behavior: "smooth" })
  }, [applied])

  const { jobId, shiftRef, date, start, end, pair } = applied
  const span = `${start}–${end}`
  const link = (second: boolean) => buildJourneyLink(jobId, shiftRef, { date: date ?? undefined, start, end, second })

  if (pair) {
    return (
      <div ref={cardRef} data-testid="after-apply-pair" role="status" className="mt-4 rounded-2xl border border-brand/30 bg-white p-5 text-sm text-navy shadow-sm">
        <h2 className="font-display text-lg font-bold">Đã gửi hai đơn</h2>
        <ol className="mt-3 space-y-2">
          {pair.primaryLeaveAtLocal && <Step time={clockOf(pair.primaryLeaveAtLocal)} title="Rời đi muộn nhất để kịp ca 1" />}
          <Step
            time={pair.primaryStart ?? "Ca 1"}
            title={`Ca 1: ${pair.primaryTitle}`}
            note={pair.primaryEnd ? `Đã có đơn · hết ca lúc ${pair.primaryEnd}` : "Đã có đơn"}
          />
          {pair.secondaryLeaveAtLocal && <Step time={clockOf(pair.secondaryLeaveAtLocal)} title="Rời đi muộn nhất để kịp ca 2" />}
          <Step time={start} title={`Ca 2: ${jobTitle}`} note="Đang chờ duyệt" />
          <Step time={end} title="Hết ca 2" />
        </ol>
        <p className="mt-3 rounded-xl bg-sky p-3">
          <b>Tiếp theo sẽ thế nào?</b> Hai ca được duyệt riêng. Có lời mời, bạn sẽ được báo và tự quyết định nhận hay không.
        </p>
        {pairNotice}
        <div className="mt-3 flex flex-wrap items-center gap-3">
          <a href="/applications" className={primary}>Theo dõi trong Việc của tôi</a>
          <a href="/jobs?view=map" className={secondary}>Về bản đồ</a>
        </div>
      </div>
    )
  }

  return (
    <div ref={cardRef} data-testid="after-apply-first" role="status" className="mt-4 rounded-2xl border border-emerald-300 bg-emerald-50 p-5 text-sm text-navy">
      <p className="font-display text-lg font-bold text-emerald-800">✓ Đã gửi đơn ca {span}, đang chờ duyệt</p>
      {date && <p className="mt-1">Muốn làm thêm một ca nữa trong ngày hôm đó?</p>}
      <div className="mt-3 flex flex-wrap items-center gap-3">
        {date && <a href={link(true)} data-testid="after-apply-second" className={primary}>Tìm ca 2 cùng ngày</a>}
        <a href={link(false)} data-testid="after-apply-route" className={secondary}>Xem đường đi</a>
        <button type="button" onClick={onDismiss} className="min-h-11 cursor-pointer px-2 text-sm font-bold text-brand">
          Để sau
        </button>
      </div>
    </div>
  )
}
