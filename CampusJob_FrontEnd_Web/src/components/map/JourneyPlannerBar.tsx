import {
  BASELINE_ESTIMATE_DISCLAIMER,
  formatLegTravelSummary,
  formatShortDateDdMm,
  getJourneyVerdictMeta,
  summarizeJourneyVerdicts,
  type EvaluateJourneyResponse,
  type JourneyTravelMode,
} from "../../api/journeys"
import type { CampusReferenceDto, RadiusCenterDto } from "../../api/jobDiscovery"
import type { ReactNode } from "react"

export interface JourneyOriginDraft {
  latitude: number
  longitude: number
  label: string
  source: "campus" | "radius" | "map-pin"
}

export interface JourneyPlannerBarProps {
  isOpen: boolean
  onToggleOpen: () => void
  campuses: CampusReferenceDto[]
  activeRadiusCenter: RadiusCenterDto | null
  origin: JourneyOriginDraft | null
  onSelectOrigin: (next: JourneyOriginDraft) => void
  pickingOriginOnMap: boolean
  onTogglePickOriginOnMap: () => void
  workDate: string
  onChangeWorkDate: (next: string) => void
  departTime: string
  onChangeDepartTime: (next: string) => void
  travelMode: JourneyTravelMode
  onChangeTravelMode: (next: JourneyTravelMode) => void
  bufferMinutes: number
  onChangeBufferMinutes: (next: number) => void
  targetCount: number
  evaluating: boolean
  isStale: boolean
  error: string | null
  result: EvaluateJourneyResponse | null
  onEvaluate: () => void
  onClear: () => void
  afterShiftFields?: ReactNode
  afterShiftEnabled?: boolean
  readyToEvaluate?: boolean
  afterShiftResults?: ReactNode
  homeDeparture?: boolean
  homeOrigin?: JourneyOriginDraft | null
  /** Ẩn tạm panel khi người dùng đang chấm điểm trên bản đồ để mở toàn bộ khung bản đồ */
  suspendedForMapPick?: boolean
  /** Khoảng hở dưới đáy khi đặt bên trong khung có Bottom Sheet */
  bottomInsetClassName?: string
}

const BUFFER_PRESETS = [0, 5, 10, 15, 20] as const

export interface JourneyPlannerTriggerProps {
  isOpen: boolean
  onToggleOpen: () => void
  result: EvaluateJourneyResponse | null
  isStale: boolean
  onClear: () => void
}

/**
 * Nút bật/tắt gọn đặt trực tiếp trên thanh điều khiển đầu bản đồ (không tạo thêm tầng toolbar thừa).
 */
export function JourneyPlannerTrigger({
  isOpen,
  onToggleOpen,
  result,
  isStale,
  onClear,
}: JourneyPlannerTriggerProps) {
  const counts = result ? summarizeJourneyVerdicts(result.results) : null

  return (
    <div data-testid="journey-planner-bar" className="flex flex-wrap items-center gap-1.5">
      <button
        type="button"
        data-testid="journey-planner-toggle"
        aria-expanded={isOpen}
        onClick={onToggleOpen}
        className={`inline-flex h-8 items-center gap-1.5 rounded-full border px-3 text-[11px] font-extrabold transition cursor-pointer ${
          isOpen || result
            ? "border-[#1847c6] bg-[#1847c6] text-white shadow-xs"
            : "border-[#1847c6]/35 bg-[#eef4ff] text-[#1847c6] hover:bg-[#dfeaff]"
        }`}
      >
        <span>⏱</span>
        <span>{isOpen ? "Thu gọn tính giờ" : "Tính giờ tới ca"}</span>
      </button>

      {result && counts && !isStale && (
        <div
          data-testid="journey-summary-pills"
          className="hidden sm:flex flex-wrap items-center gap-1 text-[10px] font-bold"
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
 * Ngăn nổi bên trái trên mặt bản đồ (Floating Overlay Side Panel).
 * Không bao giờ đẩy khung bản đồ xuống dưới hay làm bẹp chiều cao bản đồ.
 */
export function JourneyPlannerBar({
  isOpen,
  onToggleOpen,
  campuses,
  activeRadiusCenter,
  origin,
  onSelectOrigin,
  pickingOriginOnMap,
  onTogglePickOriginOnMap,
  workDate,
  onChangeWorkDate,
  departTime,
  onChangeDepartTime,
  travelMode,
  onChangeTravelMode,
  bufferMinutes,
  onChangeBufferMinutes,
  targetCount,
  evaluating,
  isStale,
  error,
  result,
  onEvaluate,
  onClear,
  afterShiftFields,
  afterShiftEnabled = false,
  readyToEvaluate = true,
  afterShiftResults,
  homeDeparture = false,
  homeOrigin,
  suspendedForMapPick = false,
  bottomInsetClassName = "bottom-3",
}: JourneyPlannerBarProps) {
  if (!isOpen || suspendedForMapPick) return null

  return (
    <aside
      data-testid="journey-planner-panel"
      aria-label="Bảng tính thời gian di chuyển tới ca làm"
      className={`absolute top-3 left-3 ${bottomInsetClassName} z-30 flex w-[360px] max-w-[calc(100%-24px)] flex-col overflow-hidden rounded-2xl border border-slate-200/90 bg-white/95 text-xs shadow-2xl backdrop-blur-md`}
    >
      {/* Đầu ngăn nổi */}
      <div className="flex shrink-0 items-center justify-between gap-2 border-b border-slate-100 bg-gradient-to-r from-[#f4f8ff] to-white px-3.5 py-2.5">
        <div className="flex items-center gap-2 min-w-0">
          <span className="grid size-7 shrink-0 place-items-center rounded-xl bg-[#1847c6] text-xs text-white shadow-2xs">
            ⏱
          </span>
          <div className="min-w-0">
            <h3 className="truncate text-xs font-extrabold text-slate-900">
              {afterShiftEnabled ? "Hành trình 2 chặng (A → Việc → B)" : "Tính giờ tới ca làm"}
            </h3>
            <p className="truncate text-[10px] font-medium text-slate-500">
              Chỉ lưu tạm điểm đi, điểm đến trong phiên xem
            </p>
          </div>
        </div>
        <div className="flex shrink-0 items-center gap-1">
          {result && (
            <button
              type="button"
              onClick={onClear}
              className="rounded-lg border border-slate-200 bg-white px-2 py-1 text-[10px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
            >
              Đặt lại
            </button>
          )}
          <button
            type="button"
            onClick={onToggleOpen}
            aria-label="Thu gọn bảng tính giờ tới ca"
            className="rounded-lg border border-slate-200 bg-white px-2 py-1 text-[11px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
          >
            ✕
          </button>
        </div>
      </div>

      {/* Nội dung cuộn gọn gàng bên trong ngăn nổi */}
      <div className="min-h-0 flex-1 space-y-3 overflow-y-auto px-3.5 py-3">
        {/* BƯỚC 1: Điểm xuất phát */}
        <div className="space-y-1.5">
          <div className="flex items-center justify-between gap-2">
            <span className="text-[11px] font-bold text-slate-700">
              {homeDeparture ? `Điểm đi · ${origin?.label ?? "Chưa chọn Nhà/Trọ"}` : "Điểm xuất phát"}
            </span>
            <button
              type="button"
              data-testid="journey-pick-origin-map-btn"
              onClick={onTogglePickOriginOnMap}
              className={`rounded-lg border px-2 py-0.5 text-[10px] font-bold transition cursor-pointer ${
                pickingOriginOnMap
                  ? "border-emerald-600 bg-emerald-600 text-white"
                  : "border-[#1847c6]/30 bg-[#eef4ff] text-[#1847c6] hover:bg-[#dfeaff]"
              }`}
            >
              {pickingOriginOnMap ? "Đang chấm trên bản đồ…" : "📍 Chấm bản đồ"}
            </button>
          </div>

          {!homeDeparture && (
            <select
              aria-label="Chọn điểm xuất phát"
              data-testid="journey-origin-select"
              value={
                origin?.source === "campus"
                  ? campuses.find(
                      (c) =>
                        Math.abs(c.latitude - origin.latitude) < 0.0001 &&
                        Math.abs(c.longitude - origin.longitude) < 0.0001,
                    )?.code ?? "__custom__"
                  : "__custom__"
              }
              onChange={(e) => {
                const chosen = campuses.find((c) => c.code === e.target.value)
                if (chosen) {
                  onSelectOrigin({
                    latitude: chosen.latitude,
                    longitude: chosen.longitude,
                    label: chosen.shortLabel,
                    source: "campus",
                  })
                }
              }}
              className="h-8 w-full rounded-xl border border-slate-200 bg-slate-50/70 px-2.5 text-[11px] font-bold text-slate-800 outline-none focus:border-[#1847c6] focus:bg-white"
            >
              {campuses.map((c) => (
                <option key={c.code} value={c.code}>
                  🏫 {c.shortLabel}
                </option>
              ))}
              {(origin?.source !== "campus" || campuses.length === 0) && (
                <option value="__custom__" disabled>
                  {origin ? `📍 ${origin.label}` : "Chọn điểm đi"}
                </option>
              )}
            </select>
          )}

          <div className="flex flex-wrap items-center gap-1.5">
            {homeDeparture && homeOrigin && (
              <button
                type="button"
                className="rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-[10px] font-bold text-slate-700 hover:border-[#1847c6] cursor-pointer"
                onClick={() => onSelectOrigin(homeOrigin)}
              >
                Dùng điểm Nhà/Trọ đã chọn
              </button>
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
                className="rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-[10px] font-bold text-slate-700 hover:border-[#1847c6] hover:text-[#1847c6] cursor-pointer"
              >
                Dùng tâm đang chọn
              </button>
            )}
          </div>
        </div>

        {/* BƯỚC 2: Ngày, giờ rời, phương tiện & dự phòng */}
        <div className="grid grid-cols-2 gap-2">
          <label className="grid gap-1 text-[11px] font-semibold text-slate-600">
            <span>Ngày làm việc</span>
            <input
              type="date"
              data-testid="journey-work-date"
              value={workDate}
              onChange={(e) => onChangeWorkDate(e.target.value)}
              className="h-8 rounded-xl border border-slate-200 bg-slate-50/70 px-2.5 text-[11px] font-bold text-slate-800 outline-none focus:border-[#1847c6] focus:bg-white"
            />
          </label>

          <label className="grid gap-1 text-[11px] font-semibold text-slate-600">
            <span>Rời đi lúc</span>
            <input
              type="time"
              data-testid="journey-depart-time"
              value={departTime}
              onChange={(e) => onChangeDepartTime(e.target.value)}
              className="h-8 rounded-xl border border-slate-200 bg-slate-50/70 px-2.5 text-[11px] font-bold text-slate-800 outline-none focus:border-[#1847c6] focus:bg-white"
            />
          </label>
        </div>

        <div className="space-y-2">
          <div className="flex items-center justify-between gap-2">
            <span className="text-[11px] font-semibold text-slate-600">Phương tiện</span>
            <div
              role="group"
              aria-label="Phương tiện di chuyển"
              className="inline-flex rounded-xl border border-slate-200 bg-slate-50 p-0.5"
            >
              <button
                type="button"
                data-testid="journey-mode-moto"
                aria-pressed={travelMode === "moto"}
                onClick={() => onChangeTravelMode("moto")}
                className={`rounded-lg px-2.5 py-1 text-[11px] font-bold cursor-pointer ${
                  travelMode === "moto" ? "bg-[#1847c6] text-white shadow-2xs" : "text-slate-600 hover:text-slate-900"
                }`}
              >
                🛵 Xe máy
              </button>
              <button
                type="button"
                data-testid="journey-mode-walk"
                aria-pressed={travelMode === "walk"}
                onClick={() => onChangeTravelMode("walk")}
                className={`rounded-lg px-2.5 py-1 text-[11px] font-bold cursor-pointer ${
                  travelMode === "walk" ? "bg-[#1847c6] text-white shadow-2xs" : "text-slate-600 hover:text-slate-900"
                }`}
              >
                🚶 Đi bộ
              </button>
            </div>
          </div>

          <div className="flex items-center justify-between gap-2">
            <span className="text-[11px] font-semibold text-slate-600">Dự phòng đầu ca</span>
            <div className="inline-flex rounded-xl border border-slate-200 bg-slate-50 p-0.5">
              {BUFFER_PRESETS.map((m) => (
                <button
                  key={m}
                  type="button"
                  data-testid={`journey-buffer-${m}`}
                  aria-pressed={bufferMinutes === m}
                  onClick={() => onChangeBufferMinutes(m)}
                  className={`rounded-lg px-2 py-0.5 text-[10px] font-bold cursor-pointer ${
                    bufferMinutes === m ? "bg-white text-[#1847c6] shadow-2xs" : "text-slate-600 hover:text-slate-900"
                  }`}
                >
                  {m}&apos;
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* BƯỚC 3 (TÙY CHỌN): Hành trình 2 chặng sau ca */}
        {afterShiftFields}

        {/* Ghi chú trung thực */}
        <p data-testid="journey-disclaimer" className="text-[10px] leading-snug text-slate-500">
          ℹ️ {result?.estimateDisclaimer || BASELINE_ESTIMATE_DISCLAIMER}
        </p>

        {/* Trạng thái stale / lỗi / kết quả */}
        {isStale && result && (
          <div
            data-testid="journey-stale-banner"
            className="rounded-xl border border-amber-200 bg-amber-50 px-2.5 py-2 text-[11px] font-semibold text-amber-900"
          >
            Thông số hành trình vừa thay đổi. Bấm <strong>“↻ Tính lại kịp ca”</strong> bên dưới để cập nhật kết quả mới.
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

        {result && !isStale && (
          <div
            data-testid="journey-result-banner"
            className="space-y-2 rounded-xl border border-[#dbe4f3] bg-[#f8faff] px-2.5 py-2 text-[11px] text-slate-700"
          >
            <div className="space-y-1">
              <div className="leading-snug">
                Từ <strong>{result.originLabel}</strong> · <strong>{formatShortDateDdMm(result.workDate)}</strong> ·{" "}
                <strong>{result.departTime}</strong> ·{" "}
                <strong>{result.travelMode === "walk" ? "Đi bộ" : "Xe máy"}</strong> · Dự phòng{" "}
                <strong>{result.bufferMinutes}&apos;</strong>
              </div>
              {result.budget.uniqueDestinationsSkippedByLimit > 0 && (
                <span
                  data-testid="journey-limit-warning"
                  className="inline-block rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-[10px] font-bold text-amber-800"
                >
                  Đã xét {result.budget.uniqueDestinationsEvaluated} địa điểm ({result.budget.uniqueDestinationsSkippedByLimit} vượt trần)
                </span>
              )}
            </div>

            {result.afterShift ? afterShiftResults : (() => {
              const activeShiftResults = result.results.filter(
                (r) => !["NO_SHIFT_ON_DATE", "NOT_SHIFT_BASED", "UNAVAILABLE"].includes(r.summaryVerdict),
              )
              if (activeShiftResults.length === 0) return null
              return (
                <div
                  data-testid="journey-matched-quick-list"
                  className="space-y-1.5 border-t border-slate-200/70 pt-1.5"
                >
                  <span className="block text-[10px] font-bold text-slate-500">
                    Ca khớp ngày {formatShortDateDdMm(result.workDate)} ({activeShiftResults.length}):
                  </span>
                  <div className="flex flex-wrap gap-1">
                    {activeShiftResults.slice(0, 6).map((r) => {
                      const meta = getJourneyVerdictMeta(r.summaryVerdict)
                      return (
                        <a
                          key={r.jobId}
                          href={`#/job/${r.jobId}`}
                          className={`inline-flex items-center gap-1 rounded-lg border px-2 py-0.5 text-[10px] font-bold transition hover:opacity-85 ${meta.badgeClass}`}
                          title={`${r.title} — ${r.summaryReason}`}
                        >
                          <span>{meta.icon}</span>
                          <span className="max-w-[140px] truncate">{r.title}</span>
                          {r.outboundLeg?.durationMin != null && (
                            <span className="opacity-80">
                              ({formatLegTravelSummary(r.outboundLeg, result.travelMode).split("·")[0].trim()})
                            </span>
                          )}
                        </a>
                      )
                    })}
                  </div>
                </div>
              )
            })()}
          </div>
        )}
      </div>

      {/* Nút hành động cố định dưới chân ngăn nổi */}
      <div className="shrink-0 border-t border-slate-100 bg-white px-3.5 py-2.5">
        <button
          type="button"
          data-testid="journey-evaluate-btn"
          disabled={evaluating || !origin || !readyToEvaluate || targetCount === 0 || !workDate || !departTime}
          onClick={onEvaluate}
          className="w-full rounded-xl bg-[#1847c6] px-4 py-2 text-xs font-extrabold text-white shadow-sm transition hover:bg-blue-800 disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
        >
          {evaluating
            ? "Đang tính TrackAsia…"
            : result && isStale
              ? "↻ Tính lại kịp ca"
              : afterShiftEnabled
                ? `Tính hai chặng · ${targetCount} tin`
                : `Tính giờ tới ${targetCount} tin`}
        </button>
      </div>
    </aside>
  )
}
