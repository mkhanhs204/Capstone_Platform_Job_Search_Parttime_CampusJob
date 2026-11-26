import { useState, type ReactNode } from "react"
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
  onRequestGpsOrigin?: () => void
  locatingGps?: boolean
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
  /** Khoảng hở phía trên khi đặt bên dưới thanh tìm kiếm nổi */
  topInsetClassName?: string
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
  onRequestGpsOrigin,
  locatingGps = false,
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
  topInsetClassName = "top-3",
  bottomInsetClassName = "bottom-3",
}: JourneyPlannerBarProps) {
  const [advancedOpen, setAdvancedOpen] = useState(false)

  if (!isOpen || suspendedForMapPick) return null

  const counts = result && !isStale ? summarizeJourneyVerdicts(result.results) : null
  const matchedCampusCode =
    origin?.source === "campus"
      ? campuses.find(
          (c) =>
            Math.abs(c.latitude - origin.latitude) < 0.0001 &&
            Math.abs(c.longitude - origin.longitude) < 0.0001,
        )?.code ?? "__custom__"
      : "__custom__"

  return (
    <aside
      data-testid="journey-planner-panel"
      aria-label="Bảng kiểm tra kịp giờ làm"
      className={`absolute ${topInsetClassName} left-3.5 ${bottomInsetClassName} z-35 flex w-[352px] max-w-[calc(100%-28px)] flex-col overflow-hidden rounded-2xl border border-slate-200/90 bg-white/98 text-xs shadow-2xl backdrop-blur-md`}
    >
      {/* Đầu ngăn nổi gọn gàng */}
      <div className="flex shrink-0 items-center justify-between gap-2 border-b border-slate-100 bg-gradient-to-r from-[#f4f8ff] to-white px-3.5 py-2.5">
        <div className="flex items-center gap-2.5 min-w-0">
          <span className="grid size-8 shrink-0 place-items-center rounded-xl bg-[#1847c6] text-sm text-white shadow-2xs">
            ⏱
          </span>
          <div className="min-w-0">
            <h3 className="truncate text-[13px] font-extrabold text-slate-900">
              {afterShiftEnabled ? "Hành trình 2 chặng" : "Kiểm tra kịp giờ làm"}
            </h3>
            <p className="truncate text-[10.5px] font-medium text-slate-500">
              Tính theo đường đi thực tế · Không lưu vị trí
            </p>
          </div>
        </div>
        <div className="flex shrink-0 items-center gap-1">
          {result && (
            <button
              type="button"
              onClick={onClear}
              className="rounded-lg border border-slate-200 bg-white px-2 py-1 text-[10.5px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
            >
              Đặt lại
            </button>
          )}
          <button
            type="button"
            onClick={onToggleOpen}
            aria-label="Thu gọn bảng kiểm tra kịp giờ làm"
            className="grid size-7 place-items-center rounded-full border border-slate-200 bg-white text-[11px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
          >
            ✕
          </button>
        </div>
      </div>

      {/* Nội dung 3 bước rõ ràng — Progressive Disclosure */}
      <div className="min-h-0 flex-1 space-y-3.5 overflow-y-auto px-3.5 py-3">
        {/* BƯỚC 1: Bạn xuất phát từ đâu? */}
        <div className="space-y-1.5">
          <div className="flex items-center justify-between gap-2">
            <span className="text-[11.5px] font-extrabold text-slate-800">
              1. Bạn xuất phát từ đâu?
            </span>
            <span className="max-w-[165px] truncate text-[10.5px] font-bold text-[#1847c6]">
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
                {locatingGps ? "Đang tìm…" : "◎ Hiện tại"}
              </button>
            )}
            {!homeDeparture && (
              <button
                type="button"
                onClick={() => {
                  const first = campuses[0]
                  if (first && origin?.source !== "campus") {
                    onSelectOrigin({
                      latitude: first.latitude,
                      longitude: first.longitude,
                      label: first.shortLabel,
                      source: "campus",
                    })
                  }
                }}
                className={`rounded-xl border px-2 py-2 text-[11px] font-bold transition cursor-pointer ${
                  origin?.source === "campus"
                    ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                    : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
                }`}
              >
                🏫 Trường ĐH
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
              {pickingOriginOnMap ? "Đang chấm…" : "📍 Chấm map"}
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
            <select
              aria-label="Chọn điểm xuất phát"
              data-testid="journey-origin-select"
              value={matchedCampusCode}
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
              className="h-9 w-full rounded-xl border border-slate-200 bg-slate-50/70 px-2.5 text-[11.5px] font-bold text-slate-800 outline-none focus:border-[#1847c6] focus:bg-white cursor-pointer"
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

        {/* BƯỚC 2: Di chuyển bằng gì? */}
        <div className="space-y-1.5">
          <span className="block text-[11.5px] font-extrabold text-slate-800">2. Di chuyển bằng gì?</span>
          <div role="group" aria-label="Phương tiện di chuyển" className="grid grid-cols-2 gap-2">
            <button
              type="button"
              data-testid="journey-mode-moto"
              aria-pressed={travelMode === "moto"}
              onClick={() => onChangeTravelMode("moto")}
              className={`rounded-xl border py-2 text-xs font-extrabold transition cursor-pointer ${
                travelMode === "moto"
                  ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                  : "border-slate-200 bg-white text-slate-600 hover:border-slate-300"
              }`}
            >
              🛵 Xe máy
            </button>
            <button
              type="button"
              data-testid="journey-mode-walk"
              aria-pressed={travelMode === "walk"}
              onClick={() => onChangeTravelMode("walk")}
              className={`rounded-xl border py-2 text-xs font-extrabold transition cursor-pointer ${
                travelMode === "walk"
                  ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                  : "border-slate-200 bg-white text-slate-600 hover:border-slate-300"
              }`}
            >
              🚶 Đi bộ
            </button>
          </div>
        </div>

        {/* BƯỚC 3: Ngày & giờ rời đi */}
        <div className="space-y-1.5">
          <span className="block text-[11.5px] font-extrabold text-slate-800">3. Ngày &amp; giờ rời đi</span>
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

        {/* Trạng thái stale / lỗi / kết quả tự nhiên */}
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

        {result && !isStale && (
          <div
            data-testid="journey-result-banner"
            className="space-y-2 rounded-2xl border border-emerald-200/90 bg-emerald-50/75 px-3 py-2.5 text-[11px] text-slate-700"
          >
            {counts && (
              <div className="text-xs font-extrabold text-emerald-900">
                {counts.onTime > 0 || counts.shortBuffer > 0
                  ? `Có ${counts.onTime} việc kịp giờ${counts.shortBuffer > 0 ? ` · ${counts.shortBuffer} việc sát giờ` : ""}`
                  : "Chưa thấy ca kịp giờ trong khung đã chọn"}
              </div>
            )}
            <div className="text-[10.5px] leading-snug text-slate-600">
              Từ <strong>{result.originLabel}</strong> · {formatShortDateDdMm(result.workDate)} lúc{" "}
              <strong>{result.departTime}</strong> ({result.travelMode === "walk" ? "Đi bộ" : "Xe máy"})
            </div>
            {result.budget.uniqueDestinationsSkippedByLimit > 0 && (
              <span
                data-testid="journey-limit-warning"
                className="inline-block rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-[10px] font-bold text-amber-800"
              >
                Đã xét {result.budget.uniqueDestinationsEvaluated} địa điểm ({result.budget.uniqueDestinationsSkippedByLimit} vượt trần)
              </span>
            )}

            {result.afterShift ? afterShiftResults : (() => {
              const activeShiftResults = result.results.filter(
                (r) => !["NO_SHIFT_ON_DATE", "NOT_SHIFT_BASED", "UNAVAILABLE"].includes(r.summaryVerdict),
              )
              if (activeShiftResults.length === 0) return null
              return (
                <div
                  data-testid="journey-matched-quick-list"
                  className="space-y-1.5 border-t border-emerald-200/70 pt-2"
                >
                  <span className="block text-[10px] font-bold text-emerald-800">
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
              ? "↻ Tính lại kịp ca"
              : afterShiftEnabled
                ? `Xem việc kịp 2 chặng (${targetCount})`
                : `Xem việc kịp giờ (${targetCount})`}
        </button>
      </div>
    </aside>
  )
}
