import { useState, type ReactNode } from "react"
import {
  formatLocalTimeHHmm,
  formatShiftSpanHHmm,
  type MidStopPlace,
  type MidStopQuestionDto,
  type SecondShiftSuggestionDto,
  type SuggestSecondShiftResponse,
} from "../../api/journeys"
import type { SecondShiftStatus } from "./useSecondShift"

interface Props {
  status: SecondShiftStatus
  data: SuggestSecondShiftResponse | null
  error: string | null
  restMinutes: number
  /** Ca 2 đang được vẽ trên bản đồ. */
  chosen: { jobId: number; shiftRef: string } | null
  /** Gợi ý của ca 2 đang chọn, để hiện cam kết và bảng cả tuần. */
  chosenItem: SecondShiftSuggestionDto | null
  /** Ca 2 đang chọn không còn hợp lệ thì không mời ứng tuyển. */
  chosenProblem: boolean
  knownPlaces: { school: boolean; home: boolean }
  /** Ca đầu cũng lặp hằng tuần, nên tổng giờ tuần đã gồm cả hai việc. */
  firstWeekly: boolean
  hasAnswers: boolean
  weekTable: ReactNode
  onFind: () => void
  onChangeRest: (minutes: number) => void
  onAnswer: (isoDays: number[], place: MidStopPlace) => void
  onResetAnswers: () => void
  onSelect: (suggestion: SecondShiftSuggestionDto) => void
  onRemove: () => void
  /** Chỉ có khi ứng viên đã đăng nhập: ghép cặp khi ứng tuyển ca 2. Khách đi thẳng tới trang việc. */
  onApply?: () => void
  /** Lời hỏi lại khi chưa ghép được: thiếu đơn ca 1 hoặc kiểm tra lỗi. */
  applyNotice?: ReactNode
}

const REST_CHOICES = [
  [0, "Không nghỉ"],
  [15, "15 phút"],
  [30, "30 phút"],
  [60, "1 giờ"],
] as const

const PLACE_CHOICES = [
  ["SCHOOL", "Ở trường"],
  ["HOME", "Ở nhà"],
  ["STAY", "Không cần di chuyển"],
] as const

const SHORT_DAYS = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"]

function durationText(minutes: number): string {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  return [hours ? `${hours} giờ` : "", rest || !hours ? `${rest} phút` : ""].filter(Boolean).join(" ")
}

function dateText(isoDate: string): string {
  const [year, month, day] = isoDate.split("-")
  return `${day}/${month}/${year}`
}

function dayList(item: SecondShiftSuggestionDto): string {
  return item.days.map((day) => SHORT_DAYS[day.isoDay - 1]).join(", ")
}

function summaryText(item: SecondShiftSuggestionDto): string {
  const perSession = item.endDate ? " mỗi buổi" : ""
  const parts = [
    `+${durationText(item.addedWorkMinutes)}${perSession}`,
    item.addedPay != null ? `+${item.addedPay.toLocaleString("vi-VN")}đ${perSession}` : item.salaryLabel,
    item.addedTravelMin == null
      ? null
      : item.addedTravelMin >= 0
        ? `đi thêm ${durationText(item.addedTravelMin)}`
        : `đi bớt ${durationText(-item.addedTravelMin)}`,
    item.laterHomeMin != null && item.laterHomeMin > 0 ? `về muộn hơn ${durationText(item.laterHomeMin)}` : null,
  ]
  return parts.filter(Boolean).join(" · ")
}

function Question({
  question,
  questions,
  knownPlaces,
  onAnswer,
}: {
  question: MidStopQuestionDto
  questions: MidStopQuestionDto[]
  knownPlaces: Props["knownPlaces"]
  onAnswer: Props["onAnswer"]
}) {
  const [applyAll, setApplyAll] = useState(true)
  const sameTime = questions
    .filter((item) => item.busyFrom === question.busyFrom && item.busyTo === question.busyTo)
    .map((item) => item.isoDay)

  return (
    <div data-testid={`mid-stop-${question.isoDay}`} className="mt-2 rounded-xl border border-amber-300 bg-amber-50 p-2">
      <p className="font-bold text-slate-900">
        {question.dayLabel}, bạn bận {question.busyFrom}–{question.busyTo}. Lúc đó bạn ở đâu?
      </p>
      <div className="mt-1.5 flex flex-wrap gap-1.5">
        {PLACE_CHOICES.map(([place, label]) => {
          const unknown = (place === "SCHOOL" && !knownPlaces.school) || (place === "HOME" && !knownPlaces.home)
          return (
            <button
              key={place}
              type="button"
              data-testid={`mid-stop-${question.isoDay}-${place}`}
              disabled={unknown}
              title={unknown ? "Chọn điểm này trong phần hành trình trước" : undefined}
              onClick={() => onAnswer(applyAll ? sameTime : [question.isoDay], place)}
              className="cursor-pointer rounded-lg border border-slate-200 bg-white px-2 py-1 font-bold text-slate-800 disabled:cursor-not-allowed disabled:opacity-50"
            >
              {label}
            </button>
          )
        })}
      </div>
      {sameTime.length > 1 && (
        <label className="mt-1.5 flex items-center gap-1.5">
          <input type="checkbox" checked={applyAll} onChange={(event) => setApplyAll(event.target.checked)} />
          Áp dụng cho mọi thứ có cùng giờ
        </label>
      )}
    </div>
  )
}

export default function SecondShiftPanel({
  status,
  data,
  error,
  restMinutes,
  chosen,
  chosenItem,
  chosenProblem,
  knownPlaces,
  firstWeekly,
  hasAnswers,
  weekTable,
  onFind,
  onChangeRest,
  onAnswer,
  onResetAnswers,
  onSelect,
  onRemove,
  onApply,
  applyNotice,
}: Props) {
  const [committing, setCommitting] = useState<string | null>(null)
  const weekly = chosenItem?.endDate ? chosenItem : null
  const chosenKey = chosen ? `${chosen.jobId}:${chosen.shiftRef}` : ""
  const applyClass = "rounded-lg bg-[#1847c6] px-2.5 py-1.5 font-bold text-white"
  const applyAction = (jobId: number, label: string) => onApply ? (
    <button type="button" data-testid="second-shift-apply" onClick={onApply} className={`cursor-pointer ${applyClass}`}>
      {label}
    </button>
  ) : (
    <a href={`/job/${jobId}`} data-testid="second-shift-apply" className={applyClass}>
      {label}
    </a>
  )

  const renderOption = (item: SecondShiftSuggestionDto) => {
    const active = chosen?.jobId === item.jobId && chosen.shiftRef === item.shiftRef
    return (
      <button
        key={`${item.jobId}:${item.shiftRef}`}
        type="button"
        data-testid={`second-shift-option-${item.shiftRef}`}
        aria-pressed={active}
        onClick={() => onSelect(item)}
        className={`block w-full cursor-pointer rounded-xl border px-2.5 py-1.5 text-left ${
          active ? "border-[#b45309] bg-amber-50" : "border-slate-200 bg-white"
        }`}
      >
        <span className="block font-bold text-slate-900">{item.title}</span>
        <span className="block truncate text-slate-500">
          {formatShiftSpanHHmm(formatLocalTimeHHmm(item.startLocal), formatLocalTimeHHmm(item.endLocal))} ·{" "}
          {item.companyName}
        </span>
        {item.endDate && (
          <span className="block font-semibold text-[#b45309]">
            Hằng tuần · {dayList(item)} · đến {dateText(item.endDate)}
          </span>
        )}
        {item.fitReasons && item.fitReasons.length > 0 && (
          <span className={`block font-semibold ${item.fitGroup === "MATCH" ? "text-emerald-700" : "text-slate-500"}`}>
            {item.fitReasons.join(" · ")}
          </span>
        )}
        <span className="block font-semibold text-emerald-700">Có thể kịp, dư {item.slackMin} phút</span>
        <span className="block font-semibold">{summaryText(item)}</span>
        {item.weeklyMinutes != null && (
          <span className="block">Tổng {durationText(item.weeklyMinutes)} mỗi tuần</span>
        )}
        {item.warnings.map((warning) => (
          <span key={warning} className="block text-amber-700">
            {warning}
          </span>
        ))}
      </button>
    )
  }
  const suggestions = data?.suggestions ?? []
  // Có nhóm nghĩa là ứng viên đã khai ngành hoặc lương mong muốn.
  const grouped = suggestions.some((item) => item.fitGroup)
  const matched = suggestions.filter((item) => item.fitGroup === "MATCH")
  const others = suggestions.filter((item) => item.fitGroup !== "MATCH")

  // Tiêu đề "Tìm ca 2 cùng ngày" đã nằm trên đầu bảng.
  return (
    <div data-testid="second-shift-panel">
      <label className="flex items-center gap-1.5">
        Nghỉ giữa hai ca
        <select
          data-testid="second-shift-rest"
          value={restMinutes}
          onChange={(event) => onChangeRest(Number(event.target.value))}
          className="h-8 rounded-lg border border-slate-200 bg-white px-2 font-bold text-slate-900 outline-none focus:border-[#1847c6]"
        >
          {REST_CHOICES.map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </select>
      </label>

      {chosen && (
        <div className="mt-2 flex items-center gap-2">
          {!chosenProblem && !weekly && applyAction(chosen.jobId, "Ứng tuyển ca 2")}
          {!chosenProblem && weekly && (
            <button
              type="button"
              data-testid="second-shift-apply-weekly"
              onClick={() => setCommitting(chosenKey)}
              className={`cursor-pointer ${applyClass}`}
            >
              Ứng tuyển ca 2
            </button>
          )}
          <button
            type="button"
            data-testid="second-shift-remove"
            onClick={onRemove}
            className="cursor-pointer rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 font-bold text-slate-700"
          >
            Bỏ ca 2
          </button>
        </div>
      )}

      {weekly && committing === chosenKey && !chosenProblem && !applyNotice && (
        <div data-testid="second-shift-commitment" className="mt-2 rounded-xl border border-[#1847c6]/30 bg-[#eef4ff] p-2">
          <p className="font-semibold text-slate-900">
            Bạn sẽ làm ca 2 vào <strong>{dayList(weekly)}</strong> đến hết <strong>{dateText(weekly.endDate!)}</strong>
            {weekly.weeklyMinutes != null && (
              <>
                , tổng <strong>{durationText(weekly.weeklyMinutes)} mỗi tuần</strong>{firstWeekly ? " cho cả hai việc" : " cho ca 2"}
              </>
            )}
            .
          </p>
          <div className="mt-1.5 flex gap-2">
            {applyAction(weekly.jobId, "Tiếp tục ứng tuyển")}
            <button type="button" onClick={() => setCommitting(null)} className="cursor-pointer font-bold text-slate-600">
              Để sau
            </button>
          </div>
        </div>
      )}

      {chosen && !chosenProblem && applyNotice}

      {weekly && weekTable}

      {(status === "idle" || status === "error") && (
        <button
          type="button"
          data-testid="second-shift-find"
          onClick={onFind}
          className="mt-2 w-full cursor-pointer rounded-xl border border-[#1847c6]/30 bg-[#eef4ff] py-1.5 font-bold text-[#1847c6]"
        >
          Tìm ca 2
        </button>
      )}
      {status === "error" && (
        <p role="alert" className="mt-1 font-semibold text-red-700">
          {error}
        </p>
      )}
      {status === "loading" && <p className="mt-2 font-semibold">Đang tìm ca…</p>}

      {status === "ready" && data && (
        <>
          {!data.scheduleChecked && data.status !== "NOT_SUPPORTED" && (
            <p data-testid="second-shift-guest" className="mt-2 font-semibold text-amber-700">
              Chưa đối chiếu với lịch của bạn.{" "}
              <a href="/login" className="font-bold text-[#1847c6] underline">Đăng nhập</a>{" "}
              để kiểm tra trùng lịch và xếp ca hợp với bạn lên đầu.
            </p>
          )}
          {data.statusText && (
            <p data-testid="second-shift-status" className="mt-2 font-semibold">
              {data.statusText}
            </p>
          )}
          {data.midStopQuestions.map((question) => (
            <Question
              key={question.isoDay}
              question={question}
              questions={data.midStopQuestions}
              knownPlaces={knownPlaces}
              onAnswer={onAnswer}
            />
          ))}
          {data.waitingForAnswer > 0 && (
            <p className="mt-1 font-semibold text-slate-500">Còn {data.waitingForAnswer} ca đang chờ câu trả lời của bạn.</p>
          )}
          {hasAnswers && (
            <button type="button" onClick={onResetAnswers} className="mt-1 cursor-pointer font-bold text-[#1847c6]">
              Trả lời lại về giờ bận
            </button>
          )}
          {grouped ? (
            <>
              <section data-testid="second-shift-match" className="mt-2 space-y-1.5">
                <h4 className="text-[12px] font-extrabold text-slate-900">Hợp với bạn</h4>
                {matched.length > 0 ? matched.map(renderOption) : (
                  <p className="font-semibold text-slate-500">Chưa có ca nào đúng ngành và mức lương bạn chọn.</p>
                )}
              </section>
              {others.length > 0 && (
                <section data-testid="second-shift-other" className="mt-2.5 space-y-1.5">
                  <h4 className="text-[12px] font-extrabold text-slate-900">Ca khác vừa giờ</h4>
                  {others.map(renderOption)}
                </section>
              )}
            </>
          ) : (
            <>
              {/* Khách đã có dòng mời đăng nhập ở trên. */}
              {data.scheduleChecked && suggestions.length > 0 && (
                <p data-testid="second-shift-prefs-hint" className="mt-2 text-slate-500">
                  <a href="/preferences" className="font-bold text-[#1847c6] underline">
                    Khai ngành và lương mong muốn
                  </a>{" "}
                  để ca hợp với bạn lên đầu.
                </p>
              )}
              <div className="mt-2 space-y-1.5">{suggestions.map(renderOption)}</div>
            </>
          )}
          {data.suggestions.length > 0 && (
            <p className="mt-1.5 text-[11px] font-semibold text-amber-700">{data.estimateDisclaimer}</p>
          )}
        </>
      )}
    </div>
  )
}
