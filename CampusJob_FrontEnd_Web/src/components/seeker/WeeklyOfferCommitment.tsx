import { formatDaysOfWeekVi } from "../../api/recruiters"

interface Props {
  daysOfWeek: string
  endDate: string
  startTime: string
  endTime: string
  onReplan: () => void
}

function minutesOfDay(value: string): number {
  const [hours, minutes] = value.split(":").map(Number)
  return hours * 60 + minutes
}

/** Nhắc rõ cam kết của việc hằng tuần trước khi xác nhận lời mời. */
export default function WeeklyOfferCommitment({ daysOfWeek, endDate, startTime, endTime, onReplan }: Props) {
  const days = formatDaysOfWeekVi(daysOfWeek)
  const count = days ? days.split(", ").length : 0
  // Ca qua đêm kết thúc vào hôm sau.
  const perSession = (minutesOfDay(endTime) - minutesOfDay(startTime) + 24 * 60) % (24 * 60)
  const weekly = perSession * count
  const hours = Math.floor(weekly / 60)
  const rest = weekly % 60
  const [year, month, day] = endDate.slice(0, 10).split("-")
  if (!count || !year || !month || !day) return null

  return (
    <div data-testid="weekly-offer-commitment" className="rounded-2xl border border-brand/30 bg-sky p-3.5 text-xs text-navy">
      <p className="font-semibold">
        Bạn sẽ làm <strong>{days}</strong> đến hết <strong>{`${day}/${month}/${year}`}</strong>
        {weekly > 0 && (
          <>
            , tổng <strong>{rest ? `${hours} giờ ${rest} phút` : `${hours} giờ`} mỗi tuần</strong>
          </>
        )}
        .
      </p>
      <button type="button" onClick={onReplan} className="mt-1.5 cursor-pointer font-bold text-brand underline">
        Tính lại hành trình
      </button>
    </div>
  )
}
