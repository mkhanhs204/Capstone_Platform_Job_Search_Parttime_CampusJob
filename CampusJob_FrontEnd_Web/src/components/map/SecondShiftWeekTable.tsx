import type { SecondShiftSuggestionDto, WeeklyCheckDayDto, WeeklyCheckResponse } from "../../api/journeys"

interface Props {
  suggestion: SecondShiftSuggestionDto
  /** Ngày đang xem, có sẵn số liệu từ danh sách gợi ý. */
  viewedDate: string
  status: "idle" | "loading" | "ready" | "error"
  result: WeeklyCheckResponse | null
  error?: string
  onCheck: () => void
}

const VERDICTS: Record<string, [string, string]> = {
  OK: ["Kịp", "text-emerald-700"],
  POSSIBLE: ["Có thể kịp", "text-emerald-700"],
  FAIL: ["Không kịp", "text-red-700"],
  UNKNOWN: ["Chưa kiểm tra được", "text-amber-700"],
}

function checkedCells(day: WeeklyCheckDayDto) {
  const legs = day.legs.filter((leg) => leg.kind !== "AFTER_SHIFT")
  const travel = legs.reduce((sum, leg) => sum + (leg.durationMin ?? 0), 0)
  const slacks = legs.flatMap((leg) => (leg.slackMin == null ? [] : [leg.slackMin]))
  const ample = legs.length > 0 && legs.every((leg) => leg.status === "AMPLE")
  return {
    travel: legs.length ? `${travel} phút` : "—",
    slack: ample ? "Dư trên 60 phút" : slacks.length ? `${Math.min(...slacks)} phút` : "—",
  }
}

export default function SecondShiftWeekTable({ suggestion, viewedDate, status, result, error, onCheck }: Props) {
  return (
    <div data-testid="second-shift-week" className="mt-2">
      <table className="w-full text-left text-[11px]">
        <thead className="text-slate-500">
          <tr>
            <th className="py-0.5">Thứ</th>
            <th>Đi</th>
            <th>Dư</th>
            <th>Kết quả</th>
          </tr>
        </thead>
        <tbody>
          {suggestion.days.map((day) => {
            const checked = result?.days.find((item) => item.isoDay === day.isoDay)
            const viewed = day.sampleDate === viewedDate
            const cells = !day.hasFirstShift
              ? { travel: "—", slack: "—" }
              : checked
                ? checkedCells(checked)
                : viewed
                  ? { travel: `${suggestion.travelMin} phút`, slack: `${suggestion.slackMin} phút` }
                  : { travel: "—", slack: "—" }
            const [verdict, tone] = checked
              ? (VERDICTS[checked.verdict] ?? VERDICTS.UNKNOWN)
              : viewed
                ? VERDICTS.POSSIBLE
                : ["—", "text-slate-400"]
            return (
              <tr key={day.isoDay} data-testid={`second-shift-week-day-${day.isoDay}`} className="border-t border-slate-100">
                <td className="py-0.5 font-bold text-slate-900">{day.dayLabel}</td>
                <td>{cells.travel}</td>
                <td>{cells.slack}</td>
                <td className={`font-semibold ${tone}`}>{!day.hasFirstShift ? "Chỉ có ca 2" : verdict}</td>
              </tr>
            )
          })}
        </tbody>
      </table>
      {result && (
        <p data-testid="second-shift-week-overall" className="mt-1 font-bold text-slate-900">
          {result.overallText}
        </p>
      )}
      {status === "error" && (
        <p role="alert" className="mt-1 font-semibold text-red-700">
          {error}
        </p>
      )}
      {(!result || result.overall === "POSSIBLE") && (
        <button
          type="button"
          data-testid="second-shift-week-check"
          disabled={status === "loading"}
          onClick={onCheck}
          className="mt-1.5 w-full cursor-pointer rounded-xl border border-[#1847c6]/30 bg-[#eef4ff] py-1.5 font-bold text-[#1847c6] disabled:opacity-60"
        >
          {status === "loading" ? "Đang kiểm tra…" : result ? "Kiểm tra lại" : "Kiểm tra cả tuần"}
        </button>
      )}
    </div>
  )
}
