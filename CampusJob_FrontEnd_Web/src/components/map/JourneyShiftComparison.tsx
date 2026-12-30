import { useRef, useState } from "react"
import type { ReactNode } from "react"
import {
  formatDistanceMetersVi,
  formatJourneyLocalDateTime,
  formatLegTravelSummary,
  formatShiftSpanHHmm,
  formatShortDateDdMm,
  getAfterShiftDeadlineText,
  getJourneyRequirementMeta,
  compareJourneyOccurrences,
  type EvaluateJourneyResponse,
  type JourneyJobEvaluationDto,
  type JourneyOccurrenceEvaluationDto,
} from "../../api/journeys"

interface Choice {
  id: string
  job: JourneyJobEvaluationDto
  occurrence: JourneyOccurrenceEvaluationDto
}

const compareLimit = 3
const currency = new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 0 })

function signedMinutes(minutes?: number | null) {
  if (minutes == null) return "Chưa tính được"
  return `${minutes > 0 ? "+" : minutes < 0 ? "−" : ""}${Math.abs(minutes)} phút`
}

function signedDistance(meters?: number | null) {
  if (meters == null) return ""
  return ` · ${meters > 0 ? "+" : meters < 0 ? "−" : ""}${formatDistanceMetersVi(Math.abs(meters))}`
}

export default function JourneyShiftComparison({
  result, onShowJobOnMap, mapReady,
}: {
  result: EvaluateJourneyResponse
  onShowJobOnMap: (job: JourneyJobEvaluationDto) => void
  mapReady: boolean
}) {
  const [selected, setSelected] = useState<string[]>([])
  const [onlyRequired, setOnlyRequired] = useState(false)
  const dialogRef = useRef<HTMLDialogElement>(null)
  const choices = result.results.flatMap((job) => job.occurrences
    .filter((occurrence) => Boolean(occurrence.afterShift))
    .map((occurrence) => ({ id: `${job.jobId}:${occurrence.shiftRef}:${occurrence.workDate}`, job, occurrence })))
    .sort((a, b) => compareJourneyOccurrences(a.occurrence, b.occurrence) ||
      a.job.jobId - b.job.jobId ||
      a.occurrence.shiftRef.localeCompare(b.occurrence.shiftRef) ||
      a.occurrence.workDate.localeCompare(b.occurrence.workDate))
  const compared = selected.map((id) => choices.find((choice) => choice.id === id)).filter((choice) => choice !== undefined)
  const comparableSalaries = compared.map(({ occurrence }) => occurrence.comparableHourlySalary)
    .filter((amount): amount is number => typeof amount === "number" && Number.isFinite(amount) && amount > 0)
  const maxHourly = comparableSalaries.length >= 2 ? Math.max(...comparableSalaries) : null
  const highestHourly = maxHourly !== null && maxHourly > Math.min(...comparableSalaries) ? maxHourly : null
  const visibleChoices = onlyRequired ? choices.filter(({ occurrence }) => occurrence.afterShift?.meetsRequiredConstraints === true) : choices
  const rows: { label: string; render: (choice: Choice) => ReactNode }[] = [
    { label: "Đi tới ca", render: ({ job }) => formatLegTravelSummary(job.outboundLeg, result.travelMode) },
    { label: "Chờ trước ca", render: ({ occurrence }) => occurrence.waitMinutes == null ? "—" : `${occurrence.waitMinutes} phút` },
    { label: "Rời nơi làm", render: ({ occurrence }) => formatJourneyLocalDateTime(occurrence.afterShift?.shiftEndLocal) },
    { label: "Đi sau ca", render: ({ job }) => formatLegTravelSummary(job.afterShiftLeg, result.travelMode) },
    { label: `Đến ${result.afterShift?.destinationLabel}`, render: ({ occurrence }) => formatJourneyLocalDateTime(occurrence.afterShift?.arrivalLocal) },
    { label: "Tổng đi lại", render: ({ occurrence }) => occurrence.afterShift?.totalTravelMinutes == null
      ? "Chưa đủ ETA hai chặng" : `${occurrence.afterShift.totalTravelMinutes} phút` },
    { label: "So với đi thẳng", render: ({ occurrence }) =>
      signedMinutes(occurrence.afterShift?.extraTravelMinutes) + signedDistance(occurrence.afterShift?.extraTravelMeters) },
    { label: "Hạn sau ca", render: ({ occurrence, job }) => job.afterShiftLeg?.status === "NO_ROUTE"
      ? "Không có tuyến sau ca" : getAfterShiftDeadlineText(occurrence.afterShift!) || "Chưa đặt hạn" },
    { label: "Lương", render: ({ job, occurrence }) => (
      <>
        {job.salaryLabel || "Thỏa thuận"}
        {occurrence.comparableHourlySalary != null && job.salaryLabel?.endsWith("/ca") &&
          <> · ~{currency.format(occurrence.comparableHourlySalary)} đ/giờ</>}
        {highestHourly !== null && occurrence.comparableHourlySalary === highestHourly &&
          <span className="ml-1 inline-block rounded bg-emerald-100 px-1.5 py-0.5 font-semibold text-emerald-800">Lương cao nhất</span>}
      </>
    ) },
  ]

  function toggleChoice(id: string) {
    setSelected((current) => current.includes(id)
      ? current.filter((item) => item !== id)
      : current.length < compareLimit ? [...current, id] : current)
  }

  return (
    <div className="space-y-1.5 border-t border-slate-100 pt-1.5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span>
          Đến <strong>{result.afterShift?.destinationLabel}</strong> sau ca
          {result.afterShift?.mustArriveByAt &&
            <> · Hạn {formatJourneyLocalDateTime(result.afterShift.mustArriveByAt)}
              {result.afterShift.direction === "home-to-school" &&
                ` (${result.afterShift.deadlineMode === "required" ? "bắt buộc" : "ưu tiên"})`}</>}
        </span>
        <button
          type="button"
          data-testid="journey-open-compare"
          disabled={compared.length === 0}
          onClick={() => dialogRef.current?.showModal()}
          className="rounded-lg bg-[#1847c6] px-2 py-1 font-bold text-white disabled:opacity-50"
        >
          So sánh ({compared.length}/{compareLimit})
        </button>
      </div>
      <details className="rounded-lg border border-slate-200 px-2 py-1">
        <summary data-testid="journey-ranked-list-toggle" className="cursor-pointer font-bold">
          Xem các ca đã xét ({choices.length}) và chọn so sánh
        </summary>
        <label className="my-1 flex w-fit items-center gap-1.5">
          <input type="checkbox" data-testid="journey-required-filter" checked={onlyRequired} onChange={(event) => setOnlyRequired(event.target.checked)} />
          Chỉ hiện ca dự kiến đạt các mốc bắt buộc
        </label>
        {visibleChoices.length === 0 && <p className="text-slate-600">Chưa có ca phù hợp với điều kiện này.</p>}
        <ul className="max-h-32 divide-y divide-slate-100 overflow-y-auto">
          {visibleChoices.map(({ id, job, occurrence }) => {
            const after = occurrence.afterShift!
            const hasNoReturnRoute = job.afterShiftLeg?.status === "NO_ROUTE"
            const deadlineText = getAfterShiftDeadlineText(after, job.afterShiftLeg)
            const checked = selected.includes(id)
            return (
              <li key={id} data-testid="journey-ranked-shift" data-job-id={job.jobId} className="flex flex-wrap items-center justify-between gap-1 py-1">
                <div>
                  <span className="font-bold">{job.title}</span>
                  {" · "}{formatShortDateDdMm(occurrence.workDate)} {formatShiftSpanHHmm(occurrence.startTime, occurrence.endTime)}
                  <div className="text-slate-600">
                    {getJourneyRequirementMeta(after, job.afterShiftLeg).label}
                    {!hasNoReturnRoute && (after.totalTravelMinutes == null ? " · Chưa đủ dữ liệu thời gian hai chặng" : ` · ${after.totalTravelMinutes} phút đi lại`)}
                    {deadlineText && ` · ${deadlineText}`}
                  </div>
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  {mapReady && job.latitude != null && job.longitude != null && (
                    <button type="button" onClick={() => onShowJobOnMap(job)} className="font-bold text-[#1847c6]">Xem đường nối</button>
                  )}
                  <label className="flex items-center gap-1">
                    <input type="checkbox" checked={checked} disabled={!checked && selected.length >= compareLimit} onChange={() => toggleChoice(id)} />
                    So sánh
                  </label>
                </div>
              </li>
            )
          })}
        </ul>
      </details>
      <dialog
        ref={dialogRef}
        aria-labelledby="journey-compare-title"
        data-testid="journey-compare-drawer"
        className="fixed inset-y-0 right-0 left-auto m-0 h-full max-h-full w-full max-w-4xl overflow-y-auto border-l border-slate-200 bg-white p-5 text-sm text-slate-800 shadow-xl backdrop:bg-slate-900/35"
      >
        <div className="flex items-center justify-between gap-3">
          <h2 id="journey-compare-title" className="text-lg font-extrabold">So sánh ca làm</h2>
          <div className="flex items-center gap-3">
            {compared.length > 0 && <button type="button" onClick={() => setSelected([])} className="text-sm text-slate-600">Bỏ chọn hết</button>}
            <button type="button" onClick={() => dialogRef.current?.close()} className="rounded-lg border border-slate-200 px-3 py-1">Đóng</button>
          </div>
        </div>
        <p className="mt-2 text-xs text-slate-600">{result.estimateDisclaimer}</p>
        {compared.length === 0 ? <p className="mt-4">Chọn ca từ danh sách để so sánh.</p> : (
          <div className="mt-4 overflow-x-auto rounded-xl border border-slate-200">
            <table className="w-full border-collapse text-left text-xs">
              <thead className="bg-slate-50">
                <tr>
                  <th scope="col" className="min-w-27 p-3">Tiêu chí</th>
                  {compared.map(({ id, job, occurrence }) => (
                    <th scope="col" key={id} data-testid="journey-compared-shift" className="min-w-36 border-l border-slate-200 p-3 align-top">
                      <p className="font-extrabold">{job.title}</p>
                      <p className="font-normal text-slate-600">
                        {formatShortDateDdMm(occurrence.workDate)} · {formatShiftSpanHHmm(occurrence.startTime, occurrence.endTime)}
                        {occurrence.isOvernight ? " · Qua đêm" : ""}
                      </p>
                      <button type="button" onClick={() => toggleChoice(id)} aria-label={`Bỏ ca ${job.title} khỏi so sánh`} className="mt-1 font-semibold text-[#1847c6]">Bỏ ca</button>
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {rows.map(({ label, render }) => (
                  <tr key={label}>
                    <th scope="row" className="border-t border-slate-200 p-3">{label}</th>
                    {compared.map((choice) => <td key={choice.id} className="border-t border-l border-slate-200 p-3">{render(choice)}</td>)}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </dialog>
    </div>
  )
}
