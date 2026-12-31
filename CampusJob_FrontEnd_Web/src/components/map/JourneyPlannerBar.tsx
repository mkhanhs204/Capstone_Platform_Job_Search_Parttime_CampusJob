import { useRef, useState, type ReactNode } from "react"
import {
  BASELINE_ESTIMATE_DISCLAIMER,
  formatLegTravelSummary,
  formatShortDateDdMm,
  getJourneyVerdictMeta,
  summarizeJourneyVerdicts,
  type EvaluateJourneyResponse,
  type JourneyOccurrenceEvaluationDto,
  type JourneyTravelMode,
} from "../../api/journeys"
import type { RadiusCenterDto } from "../../api/jobDiscovery"
import SchoolSearchInput from "./SchoolSearchInput"
import type { SchoolChoice } from "../../utils/chosenSchool"
import { JourneyVerdictCard } from "./JourneyVerdictCard"

export interface JourneyOriginDraft {
  latitude: number
  longitude: number
  label: string
  source: "campus" | "radius" | "map-pin"
}

export interface JourneyPlannerBarProps {
  view: "form" | "results"
  /** Nhắc chọn điểm đi khi vừa mở từ một ca mà chưa có trường. */
  needOrigin?: boolean
  onPickSchool: (school: SchoolChoice) => void
  onShowRoute: (jobId: number, occurrence: JourneyOccurrenceEvaluationDto) => void
  onSwitchWorkDate: (date: string) => void
  activeRadiusCenter: RadiusCenterDto | null
  origin: JourneyOriginDraft | null
  onSelectOrigin: (next: JourneyOriginDraft) => void
  onRequestGpsOrigin?: () => void
  locatingGps?: boolean
  pickingOriginOnMap: boolean
  onTogglePickOriginOnMap: () => void
  workDate: string
  onChangeWorkDate: (next: string) => void
  departTime: string
  onChangeDepartTime: (next: string) => void
  /** Giải thích vì sao giờ đi được điền sẵn. */
  departTimeNote?: string | null
  bufferMinutes: number
  onChangeBufferMinutes: (next: number) => void
  targetCount: number
  evaluating: boolean
  isStale: boolean
  error: string | null
  result: EvaluateJourneyResponse | null
  onEvaluate: () => void
  afterShiftFields?: ReactNode
  afterShiftEnabled?: boolean
  readyToEvaluate?: boolean
  afterShiftResults?: ReactNode
  homeDeparture?: boolean
  homeOrigin?: JourneyOriginDraft | null
}

/** Kịp trước, sát giờ sau, còn lại (trễ, không có tuyến…) xuống cuối. */
const reachableRank = (verdict: string) =>
  verdict === "ON_TIME_WITH_BUFFER" ? 0 : verdict === "SHORT_BUFFER" ? 1 : 2

const BUFFER_PRESETS = [0, 5, 10, 15, 20] as const

export interface JourneyLaunchButtonProps {
  className: string
  onOpen: () => void
  result: EvaluateJourneyResponse | null
  isStale: boolean
  onClear: () => void
}

/**
 * Nút lớn nổi góc trên trái của bản đồ, dùng chung cho cả hai kiểu hiển thị. Ẩn khi bảng đang mở.
 */
export function JourneyLaunchButton({
  className,
  onOpen,
  result,
  isStale,
  onClear,
}: JourneyLaunchButtonProps) {
  const counts = result ? summarizeJourneyVerdicts(result.results) : null

  return (
    <div
      data-testid="journey-planner-bar"
      className={`pointer-events-none absolute left-3 z-30 flex max-w-[calc(100%-24px)] flex-col items-start gap-1.5 *:pointer-events-auto ${className}`}
    >
      <button
        type="button"
        data-testid="journey-planner-toggle"
        aria-expanded={false}
        onClick={onOpen}
        className="flex min-h-14 cursor-pointer items-center gap-3 rounded-2xl bg-[#1847c6] py-2 pr-5 pl-2 text-left text-white shadow-[0_8px_24px_rgba(24,71,198,0.38)] transition hover:opacity-95 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#1847c6]"
      >
        <span aria-hidden="true" className="grid size-10 shrink-0 place-items-center rounded-xl bg-white text-xl text-[#1847c6]">
          ⏱
        </span>
        <span className="flex flex-col">
          <span className="font-display text-base leading-tight font-extrabold">Đi có kịp không?</span>
          <span className="text-xs leading-snug">Tìm ca bạn tới kịp sau giờ học</span>
        </span>
      </button>

      {result && counts && !isStale && (
        <div
          data-testid="journey-summary-pills"
          className="flex flex-wrap items-center gap-1 text-[10px] font-bold"
        >
          {counts.onTime > 0 && (
            <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-emerald-800">
              ✓ {counts.onTime}
            </span>
          )}
          {counts.shortBuffer > 0 && (
            <span className="rounded-full bg-amber-100 px-2 py-0.5 text-amber-900">
              ⚠ {counts.shortBuffer}
            </span>
          )}
          {counts.late > 0 && (
            <span className="rounded-full bg-red-100 px-2 py-0.5 text-red-700">
              ✕ {counts.late}
            </span>
          )}
          {counts.noRoute > 0 && (
            <span className="rounded-full bg-slate-200 px-2 py-0.5 text-slate-700">
              ⊘ {counts.noRoute}
            </span>
          )}
          {counts.unavailable > 0 && (
            <span className="rounded-full bg-slate-100 px-2 py-0.5 text-slate-600">
              … {counts.unavailable}
            </span>
          )}
          {counts.limitReached > 0 && (
            <span className="rounded-full bg-slate-100 px-2 py-0.5 text-slate-600">
              ⋯ {counts.limitReached}
            </span>
          )}
        </div>
      )}

      {result && (
        <button
          type="button"
          data-testid="journey-clear-btn"
          onClick={onClear}
          className="inline-flex h-7 items-center rounded-full border border-slate-200 bg-white px-2.5 text-[10px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
        >
          × Tắt
        </button>
      )}
    </div>
  )
}

/**
 * Thân hai bước đầu của bảng "Đi có kịp không?": điền hành trình và xem các ca tới kịp.
 */
export function JourneyPlannerBar({
  view,
  needOrigin = false,
  onPickSchool,
  onShowRoute,
  onSwitchWorkDate,
  activeRadiusCenter,
  origin,
  onSelectOrigin,
  onRequestGpsOrigin,
  locatingGps = false,
  pickingOriginOnMap,
  onTogglePickOriginOnMap,
  workDate,
  onChangeWorkDate,
  departTime,
  onChangeDepartTime,
  departTimeNote,
  bufferMinutes,
  onChangeBufferMinutes,
  targetCount,
  evaluating,
  isStale,
  error,
  result,
  onEvaluate,
  afterShiftFields,
  afterShiftEnabled = false,
  readyToEvaluate = true,
  afterShiftResults,
  homeDeparture = false,
  homeOrigin,
}: JourneyPlannerBarProps) {
  const [advancedOpen, setAdvancedOpen] = useState(false)
  const [onlyReachable, setOnlyReachable] = useState(false)
  const schoolInputRef = useRef<HTMLInputElement>(null)

  const counts = result && !isStale ? summarizeJourneyVerdicts(result.results) : null
  const activeResults = (result?.results ?? []).filter(
    (item) => !["NO_SHIFT_ON_DATE", "NOT_SHIFT_BASED", "UNAVAILABLE"].includes(item.summaryVerdict),
  )
  const listed = activeResults
    .filter((item) => !onlyReachable || reachableRank(item.summaryVerdict) < 2)
    .sort((left, right) => reachableRank(left.summaryVerdict) - reachableRank(right.summaryVerdict))

  if (view === "results") {
    return (
      <div data-testid="journey-results-step" className="min-h-0 flex-1 space-y-3 overflow-y-auto px-3.5 py-3">
        {isStale && (
          <div
            data-testid="journey-stale-banner"
            className="space-y-2 rounded-xl border border-amber-200 bg-amber-50 px-2.5 py-2 text-[11px] font-semibold text-amber-900"
          >
            <p>{evaluating ? "Đang tính lại…" : "Vùng bản đồ hoặc thông số vừa đổi."}</p>
            <button
              type="button"
              data-testid="journey-recalculate"
              disabled={evaluating || !origin || targetCount === 0}
              onClick={onEvaluate}
              className="w-full cursor-pointer rounded-lg bg-[#1847c6] px-3 py-1.5 font-extrabold text-white disabled:opacity-50"
            >
              ↻ Tính lại
            </button>
          </div>
        )}
        {error && (
          <div data-testid="journey-error-banner" role="alert" className="rounded-xl border border-red-200 bg-red-50 px-2.5 py-2 text-[11px] font-semibold text-red-700">
            {error}
          </div>
        )}
        {result && !isStale && (
          <div
            data-testid="journey-result-banner"
            className="space-y-2 rounded-2xl border border-emerald-200/90 bg-emerald-50/75 px-3 py-2.5 text-[11px] text-slate-700"
          >
            {counts && (
              <div className="text-xs font-extrabold text-emerald-900">
                {counts.onTime > 0 || counts.shortBuffer > 0
                  ? `Có ${counts.onTime} việc có thể kịp${counts.shortBuffer > 0 ? ` · ${counts.shortBuffer} việc có thể sát giờ` : ""}`
                  : "Chưa thấy ca có thể kịp trong khung đã chọn"}
              </div>
            )}
            <div className="text-[10.5px] leading-snug text-slate-600">
              Từ <strong>{result.originLabel}</strong> · {formatShortDateDdMm(result.workDate)} lúc{" "}
              <strong>{result.departTime}</strong> (Xe máy)
            </div>
            {result.budget.uniqueDestinationsSkippedByLimit > 0 && (
              <span
                data-testid="journey-limit-warning"
                className="inline-block rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-[10px] font-bold text-amber-800"
              >
                Đã xét {result.budget.uniqueDestinationsEvaluated} địa điểm ({result.budget.uniqueDestinationsSkippedByLimit} vượt trần)
              </span>
            )}

            {result.afterShift && afterShiftResults}
          </div>
        )}

        {result && !isStale && !result.afterShift && activeResults.length > 0 && (
          <>
            <label className="flex cursor-pointer items-center gap-2 text-[11.5px] font-bold text-slate-800">
              <input
                type="checkbox"
                data-testid="journey-only-reachable"
                checked={onlyReachable}
                onChange={(event) => setOnlyReachable(event.target.checked)}
              />
              Chỉ hiện ca tới kịp
            </label>
            <div data-testid="journey-matched-quick-list" className="space-y-2">
              {listed.map((item) => (
                <div key={item.jobId} data-testid={`journey-result-job-${item.jobId}`} className="space-y-1">
                  <a href={`/job/${item.jobId}`} className="block truncate text-xs font-extrabold text-slate-900 hover:text-[#1847c6]">
                    {item.title}
                  </a>
                  <JourneyVerdictCard
                    evaluation={item}
                    travelMode={result.travelMode}
                    onShowRoute={(occurrence) => onShowRoute(item.jobId, occurrence)}
                    onSwitchWorkDate={onSwitchWorkDate}
                  />
                </div>
              ))}
              {listed.length === 0 && <p className="font-semibold text-slate-500">Chưa có ca nào tới kịp trong khung đã chọn.</p>}
            </div>
          </>
        )}

        <p data-testid="journey-disclaimer" className="text-[10px] leading-snug text-slate-400">
          {result?.estimateDisclaimer || BASELINE_ESTIMATE_DISCLAIMER}
        </p>
      </div>
    )
  }

  return (
    <div data-testid="journey-planner-panel" className="flex min-h-0 flex-1 flex-col">
      <div className="min-h-0 flex-1 space-y-3.5 overflow-y-auto px-3.5 py-3">
        {needOrigin && (
          <p data-testid="journey-need-origin" className="rounded-xl bg-[#eef4ff] px-2.5 py-2 font-bold text-[#1847c6]">
            Chọn trường hoặc điểm xuất phát, rồi bản đồ sẽ tính đường tới ca bạn vừa chọn.
          </p>
        )}
        {/* BƯỚC 1: Bạn xuất phát từ đâu? */}
        <div className="space-y-1.5">
          <div className="flex items-center justify-between gap-2">
            <span className="text-[11.5px] font-extrabold text-slate-800">
              1. Bạn đi từ đâu?
            </span>
            <span data-testid="journey-origin-label" className="max-w-[165px] truncate text-[10.5px] font-bold text-[#1847c6]">
              {origin?.label ?? (homeDeparture ? "Chưa chọn Nhà/Trọ" : "Chọn điểm đi")}
            </span>
          </div>

          <div className={`grid gap-1.5 ${onRequestGpsOrigin && !homeDeparture ? "grid-cols-3" : "grid-cols-2"}`}>
            {onRequestGpsOrigin && !homeDeparture && (
              <button
                type="button"
                disabled={locatingGps}
                onClick={onRequestGpsOrigin}
                className={`rounded-xl border px-2 py-2 text-[11px] font-bold transition cursor-pointer ${
                  origin?.source === "radius"
                    ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                    : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
                }`}
              >
                {locatingGps ? "Đang tìm…" : "◎ Vị trí hiện tại"}
              </button>
            )}
            {!homeDeparture && (
              <button
                type="button"
                onClick={() => schoolInputRef.current?.focus()}
                className={`rounded-xl border px-2 py-2 text-[11px] font-bold transition cursor-pointer ${
                  origin?.source === "campus"
                    ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                    : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
                }`}
              >
                🏫 Trường
              </button>
            )}
            <button
              type="button"
              data-testid="journey-pick-origin-map-btn"
              onClick={onTogglePickOriginOnMap}
              className={`rounded-xl border px-2 py-2 text-[11px] font-bold transition cursor-pointer ${
                pickingOriginOnMap
                  ? "border-emerald-600 bg-emerald-600 text-white"
                  : origin?.source === "map-pin"
                    ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                    : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
              }`}
            >
              {pickingOriginOnMap ? "Đang chấm…" : "📍 Chấm bản đồ"}
            </button>
            {homeDeparture && homeOrigin && (
              <button
                type="button"
                className="rounded-xl border border-slate-200 bg-white px-2 py-2 text-[11px] font-bold text-slate-700 hover:border-[#1847c6] cursor-pointer"
                onClick={() => onSelectOrigin(homeOrigin)}
              >
                🏠 Dùng Nhà/Trọ
              </button>
            )}
          </div>

          {!homeDeparture && (
            <SchoolSearchInput
              inputRef={schoolInputRef}
              testId="journey-origin-school"
              ariaLabel="Trường bạn xuất phát"
              selectedLabel={origin?.source === "campus" ? origin.label : null}
              onSelect={onPickSchool}
            />
          )}

          {!afterShiftEnabled && activeRadiusCenter && (
            <button
              type="button"
              data-testid="journey-use-radius-origin-btn"
              onClick={() =>
                onSelectOrigin({
                  latitude: activeRadiusCenter.latitude,
                  longitude: activeRadiusCenter.longitude,
                  label: activeRadiusCenter.centerLabel || "Tâm tìm kiếm đang chọn",
                  source: "radius",
                })
              }
              className="rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-[10.5px] font-bold text-slate-700 hover:border-[#1847c6] hover:text-[#1847c6] cursor-pointer"
            >
              ◎ Dùng điểm tâm đang lọc ({activeRadiusCenter.centerLabel || "tâm bán kính"})
            </button>
          )}
        </div>

        {/* BƯỚC 3: Ngày & giờ rời đi */}
        <div className="space-y-1.5">
          <span className="block text-[11.5px] font-extrabold text-slate-800">2. Ngày &amp; giờ rời đi</span>
          <div className="grid grid-cols-2 gap-2">
            <input
              type="date"
              aria-label="Ngày làm việc"
              data-testid="journey-work-date"
              value={workDate}
              onChange={(e) => onChangeWorkDate(e.target.value)}
              className="h-9 rounded-xl border border-slate-200 bg-white px-2.5 text-[11.5px] font-bold text-slate-800 outline-none focus:border-[#1847c6]"
            />
            <input
              type="time"
              aria-label="Giờ rời đi"
              data-testid="journey-depart-time"
              value={departTime}
              onChange={(e) => onChangeDepartTime(e.target.value)}
              className="h-9 rounded-xl border border-slate-200 bg-white px-2.5 text-[11.5px] font-bold text-slate-800 outline-none focus:border-[#1847c6]"
            />
            {departTimeNote && <span data-testid="journey-depart-note" className="text-[10.5px] font-medium text-slate-500">{departTimeNote}</span>}
          </div>
        </div>

        {/* TÙY CHỌN CHẶNG 2 SAU CA */}
        {afterShiftFields}

        {/* TÙY CHỈNH NÂNG CAO (THU GỌN MẶC ĐỊNH ĐỂ BỚT NHIỄU) */}
        <div className="border-t border-slate-100 pt-2">
          <button
            type="button"
            aria-expanded={advancedOpen}
            onClick={() => setAdvancedOpen((v) => !v)}
            className="flex w-full items-center justify-between text-[11px] font-bold text-slate-500 hover:text-[#1847c6] cursor-pointer"
          >
            <span>⚙ Tùy chỉnh nâng cao (Dự phòng đến sớm {bufferMinutes} phút)</span>
            <span>{advancedOpen ? "▴" : "▾"}</span>
          </button>

          {advancedOpen && (
            <div className="mt-2 flex items-center justify-between gap-2 rounded-xl bg-slate-50 px-2.5 py-2">
              <span className="text-[11px] font-semibold text-slate-600">Dự phòng đầu ca</span>
              <div className="inline-flex rounded-lg border border-slate-200 bg-white p-0.5">
                {BUFFER_PRESETS.map((m) => (
                  <button
                    key={m}
                    type="button"
                    data-testid={`journey-buffer-${m}`}
                    aria-pressed={bufferMinutes === m}
                    onClick={() => onChangeBufferMinutes(m)}
                    className={`rounded-md px-2 py-0.5 text-[10px] font-bold cursor-pointer ${
                      bufferMinutes === m ? "bg-[#1847c6] text-white" : "text-slate-600 hover:text-slate-900"
                    }`}
                  >
                    {m}&apos;
                  </button>
                ))}
              </div>
            </div>
          )}
        </div>

        {/* Trạng thái stale / lỗi */}
        {isStale && result && (
          <div
            data-testid="journey-stale-banner"
            className="rounded-xl border border-amber-200 bg-amber-50 px-2.5 py-2 text-[11px] font-semibold text-amber-900"
          >
            Thông số vừa đổi. Bấm <strong>“↻ Tính lại kịp ca”</strong> để cập nhật kết quả mới.
          </div>
        )}

        {error && (
          <div
            data-testid="journey-error-banner"
            role="alert"
            className="rounded-xl border border-red-200 bg-red-50 px-2.5 py-2 text-[11px] font-semibold text-red-700"
          >
            {error}
          </div>
        )}

        <p data-testid="journey-disclaimer" className="text-[10px] leading-snug text-slate-400">
          {result?.estimateDisclaimer || BASELINE_ESTIMATE_DISCLAIMER}
        </p>
      </div>

      {/* Nút hành động chính */}
      <div className="shrink-0 border-t border-slate-100 bg-white px-3.5 py-2.5">
        <button
          type="button"
          data-testid="journey-evaluate-btn"
          disabled={evaluating || !origin || !readyToEvaluate || targetCount === 0 || !workDate || !departTime}
          onClick={onEvaluate}
          className="w-full rounded-xl bg-[#1847c6] px-4 py-2.5 text-xs font-extrabold text-white shadow-sm transition hover:bg-blue-800 disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
        >
          {evaluating
            ? "Đang tính đường đi thực tế…"
            : result && isStale
              ? "↻ Tính lại"
              : "Xem ca tôi tới kịp"}
        </button>
      </div>
    </div>
  )
}
