import type { CampusReferenceDto } from "../../api/jobDiscovery"
import type { JourneyDeadlineMode, JourneyDirection } from "../../api/journeys"
import type { JourneyOriginDraft } from "./JourneyPlannerBar"

export interface JourneyAfterShiftDraft {
  direction: JourneyDirection
  destination: JourneyOriginDraft | null
  mustArriveByAt: string
  deadlineMode: JourneyDeadlineMode
  bufferMinutes: number
}

interface Props {
  draft: JourneyAfterShiftDraft | null
  campuses: CampusReferenceDto[]
  workDate: string
  home: JourneyOriginDraft | null
  mapReady: boolean
  pickingDestination: boolean
  onToggle: () => void
  onReverse: () => void
  onPickDestination: () => void
  onChange: (draft: JourneyAfterShiftDraft) => void
}

const inputClass =
  "rounded-xl border border-slate-200 bg-white px-2.5 py-1.5 text-[11px] font-semibold text-slate-800 outline-none focus:border-[#1847c6]"

export default function JourneyAfterShiftFields({
  draft,
  campuses,
  workDate,
  home,
  mapReady,
  pickingDestination,
  onToggle,
  onReverse,
  onPickDestination,
  onChange,
}: Props) {
  const toSchool = draft?.direction === "home-to-school"
  const campusCode =
    draft?.destination?.source === "campus"
      ? campuses.find(
          (campus) =>
            Math.abs(campus.latitude - (draft.destination?.latitude ?? 0)) < 0.0001 &&
            Math.abs(campus.longitude - (draft.destination?.longitude ?? 0)) < 0.0001,
        )?.code
      : undefined

  return (
    <div className="space-y-2.5 rounded-2xl border border-slate-200/90 bg-slate-50/75 p-2.5">
      <label className="flex w-full cursor-pointer items-center justify-between gap-2 font-bold text-slate-800">
        <span className="flex items-center gap-2 text-[11px]">
          <input
            type="checkbox"
            data-testid="journey-after-toggle"
            checked={Boolean(draft)}
            onChange={onToggle}
            className="accent-[#1847c6]"
          />
          Tính thêm chặng sau ca (A → Việc → B)
        </span>
      </label>

      {draft && (
        <div className="space-y-2.5 border-t border-slate-200/80 pt-2">
          <div className="flex items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white px-2.5 py-1.5">
            <strong data-testid="journey-direction" className="text-[11px] text-slate-900">
              {toSchool ? "Nhà/Trọ → Việc → Trường" : "Trường → Việc → Nhà/Trọ"}
            </strong>
            <button
              type="button"
              data-testid="journey-reverse"
              onClick={onReverse}
              className="shrink-0 rounded-lg border border-[#1847c6]/30 bg-[#eef4ff] px-2 py-0.5 text-[10px] font-bold text-[#1847c6] hover:bg-[#dfeaff] cursor-pointer"
            >
              ⇄ Đảo chiều
            </button>
          </div>

          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2">
              <span className="text-[11px] font-semibold text-slate-700 truncate">
                Điểm đến sau ca {draft.destination ? `· ${draft.destination.label}` : "· Chưa chọn"}
              </span>
              <button
                type="button"
                data-testid="journey-pick-destination"
                aria-pressed={pickingDestination}
                onClick={onPickDestination}
                disabled={!mapReady}
                className="shrink-0 rounded-lg border border-[#1847c6]/30 bg-white px-2 py-0.5 text-[10px] font-bold text-[#1847c6] hover:bg-[#eef4ff] disabled:opacity-50 cursor-pointer"
              >
                {pickingDestination ? "Đang chấm…" : "📍 Chấm bản đồ"}
              </button>
            </div>

            {toSchool && campuses.length > 0 && (
              <select
                aria-label="Chọn trường đến sau ca"
                value={campusCode ?? ""}
                className={`w-full ${inputClass}`}
                onChange={(event) => {
                  const campus = campuses.find((item) => item.code === event.target.value)
                  if (campus) {
                    onChange({
                      ...draft,
                      destination: {
                        latitude: campus.latitude,
                        longitude: campus.longitude,
                        label: campus.shortLabel,
                        source: "campus",
                      },
                    })
                  }
                }}
              >
                <option value="" disabled>
                  Chọn cơ sở trường
                </option>
                {campuses.map((campus) => (
                  <option key={campus.code} value={campus.code}>
                    🏫 {campus.shortLabel}
                  </option>
                ))}
              </select>
            )}

            {!toSchool && home && (
              <button
                type="button"
                onClick={() => onChange({ ...draft, destination: home })}
                className="rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-[10px] font-bold text-slate-700 hover:border-[#1847c6] cursor-pointer"
              >
                Dùng điểm Nhà/Trọ đã chọn
              </button>
            )}
          </div>

          <label className="grid gap-1 text-[11px] font-semibold text-slate-700">
            <span>{toSchool ? "Tới trường trước giờ học" : "Về nhà trước"} (giờ Việt Nam)</span>
            <input
              type="datetime-local"
              data-testid="journey-after-deadline"
              value={draft.mustArriveByAt}
              min={workDate ? `${workDate}T00:00` : undefined}
              onChange={(event) => onChange({ ...draft, mustArriveByAt: event.target.value })}
              className={`w-full ${inputClass}`}
            />
          </label>

          <div className="grid grid-cols-2 gap-2">
            <label className="grid gap-1 text-[11px] font-semibold text-slate-700">
              <span>Mức ràng buộc</span>
              <select
                data-testid="journey-deadline-mode"
                className={inputClass}
                disabled={!draft.mustArriveByAt}
                value={draft.deadlineMode}
                onChange={(event) =>
                  onChange({ ...draft, deadlineMode: event.target.value as JourneyDeadlineMode })
                }
              >
                <option value="required">Bắt buộc</option>
                <option value="preferred">Ưu tiên</option>
              </select>
            </label>

            <label className="grid gap-1 text-[11px] font-semibold text-slate-700">
              <span>Dự phòng sau ca</span>
              <select
                data-testid="journey-after-buffer"
                className={inputClass}
                disabled={!draft.mustArriveByAt}
                value={draft.bufferMinutes}
                onChange={(event) => onChange({ ...draft, bufferMinutes: Number(event.target.value) })}
              >
                {[0, 5, 10, 15, 20].map((min) => (
                  <option key={min} value={min}>
                    {min} phút
                  </option>
                ))}
              </select>
            </label>
          </div>

          <p className="text-[10px] leading-snug text-slate-500">
            Chọn ngày hôm sau cho ca qua đêm. Đổi ngày làm hoặc đảo chiều sẽ đặt lại hạn đến.
          </p>
        </div>
      )}
    </div>
  )
}
