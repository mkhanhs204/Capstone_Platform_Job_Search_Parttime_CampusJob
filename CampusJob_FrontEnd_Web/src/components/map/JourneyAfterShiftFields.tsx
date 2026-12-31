import SchoolSearchInput from "./SchoolSearchInput"
import type { SchoolChoice } from "../../utils/chosenSchool"
import type { JourneyAfterShiftInputDto, JourneyDeadlineMode, JourneyDirection } from "../../api/journeys"
import { describeHomeBy, resolveHomeBy } from "../../utils/journeyHomeBy"
import type { JourneyOriginDraft } from "./JourneyPlannerBar"

export interface JourneyAfterShiftDraft {
  direction: JourneyDirection
  destination: JourneyOriginDraft | null
  /** Hạn đến trường, dạng ngày giờ đầy đủ. Chỉ dùng ở chiều Nhà → Việc → Trường. */
  mustArriveByAt: string
  /** Giờ muốn về nhà "HH:mm"; rỗng là không giới hạn. Chỉ dùng ở chiều Trường → Việc → Nhà. */
  homeBy: string
  deadlineMode: JourneyDeadlineMode
  bufferMinutes: number
}

/** Đổi ô đang nhập thành thông tin gửi lên API; hạn về nhà được tính theo ngày làm của lượt đó. */
export function toAfterShiftInput(
  draft: JourneyAfterShiftDraft | null,
  workDate: string,
): JourneyAfterShiftInputDto | null {
  if (!draft?.destination) return null
  const toHome = draft.direction === "school-to-home"
  return {
    direction: draft.direction,
    destination: { latitude: draft.destination.latitude, longitude: draft.destination.longitude },
    mustArriveByAt: toHome ? resolveHomeBy(workDate, draft.homeBy) : draft.mustArriveByAt || null,
    deadlineMode: toHome ? "required" : draft.deadlineMode,
    bufferMinutes: draft.bufferMinutes,
  }
}

interface Props {
  draft: JourneyAfterShiftDraft | null
  onPickSchool: (school: SchoolChoice) => void
  workDate: string
  home: JourneyOriginDraft | null
  mapReady: boolean
  pickingDestination: boolean
  onChooseDirection: (direction: JourneyDirection | null) => void
  onPickDestination: () => void
  onChange: (draft: JourneyAfterShiftDraft) => void
}

const inputClass =
  "rounded-xl border border-slate-200 bg-white px-2.5 py-1.5 text-[11px] font-semibold text-slate-800 outline-none focus:border-[#1847c6]"

export default function JourneyAfterShiftFields({
  draft,
  onPickSchool,
  workDate,
  home,
  mapReady,
  pickingDestination,
  onChooseDirection,
  onPickDestination,
  onChange,
}: Props) {
  const toSchool = draft?.direction === "home-to-school"
  const homeBy = !toSchool && draft ? resolveHomeBy(workDate, draft.homeBy) : null
  const hasDeadline = Boolean(toSchool ? draft?.mustArriveByAt : draft?.homeBy)
  return (
    <div className="space-y-2.5 rounded-2xl border border-slate-200/90 bg-slate-50/75 p-2.5">
      <span className="block text-[11.5px] font-extrabold text-slate-800">3. Sau ca bạn đi đâu?</span>
      <div className="grid grid-cols-3 gap-1.5">
        {([
          [null, "none", "Không"],
          ["school-to-home", "home", "Về nhà"],
          ["home-to-school", "school", "Đến trường"],
        ] as const).map(([direction, key, label]) => {
          const active = (draft?.direction ?? null) === direction
          return (
            <button
              key={key}
              type="button"
              data-testid={`journey-after-${key}`}
              aria-pressed={active}
              onClick={() => onChooseDirection(direction)}
              className={`cursor-pointer rounded-xl border px-2 py-2 text-[11px] font-bold transition ${
                active
                  ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                  : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
              }`}
            >
              {label}
            </button>
          )
        })}
      </div>

      {draft && (
        <div className="space-y-2.5 border-t border-slate-200/80 pt-2">
          <strong data-testid="journey-direction" className="block text-[11px] text-[#1847c6]">
            {toSchool ? "Nhà/Trọ → Việc → Trường" : "Trường → Việc → Nhà/Trọ"}
          </strong>

          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2">
              <span className="text-[11px] font-bold text-slate-700 truncate">
                Đi tiếp tới {draft.destination ? `· ${draft.destination.label}` : "· Chưa chọn"}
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

            {toSchool && (
              <SchoolSearchInput
                testId="journey-destination-school"
                ariaLabel="Trường đến sau ca"
                selectedLabel={draft.destination?.source === "campus" ? draft.destination.label : null}
                onSelect={onPickSchool}
              />
            )}

            {!toSchool && home && (
              <button
                type="button"
                onClick={() => onChange({ ...draft, destination: home })}
                className="rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-[10px] font-bold text-slate-700 hover:border-[#1847c6] cursor-pointer"
              >
                🏠 Dùng điểm Nhà/Trọ đã chọn
              </button>
            )}
          </div>

          {toSchool ? (
            <label className="grid gap-1 text-[11px] font-bold text-slate-700">
              <span>Cần có mặt ở trường trước</span>
              <input
                type="datetime-local"
                data-testid="journey-after-deadline"
                value={draft.mustArriveByAt}
                min={workDate ? `${workDate}T00:00` : undefined}
                onChange={(event) => onChange({ ...draft, mustArriveByAt: event.target.value })}
                className={`w-full ${inputClass}`}
              />
            </label>
          ) : (
            <fieldset className="grid gap-1.5 text-[11px] font-bold text-slate-700">
              <legend className="mb-1">Bạn muốn về nhà trước mấy giờ?</legend>
              <label className="flex cursor-pointer items-center gap-1.5">
                <input
                  type="radio"
                  name="journey-home-by"
                  data-testid="journey-home-by-none"
                  checked={!draft.homeBy}
                  onChange={() => onChange({ ...draft, homeBy: "" })}
                  className="accent-[#1847c6]"
                />
                Không giới hạn
              </label>
              <div className="flex items-center gap-2">
                <label className="flex cursor-pointer items-center gap-1.5">
                  <input
                    type="radio"
                    name="journey-home-by"
                    data-testid="journey-home-by-toggle"
                    checked={Boolean(draft.homeBy)}
                    onChange={() => onChange({ ...draft, homeBy: draft.homeBy || "22:00" })}
                    className="accent-[#1847c6]"
                  />
                  Trước
                </label>
                <input
                  type="time"
                  aria-label="Giờ muốn về nhà"
                  data-testid="journey-home-by-time"
                  value={draft.homeBy}
                  onChange={(event) => onChange({ ...draft, homeBy: event.target.value })}
                  className={`w-32 ${inputClass}`}
                />
              </div>
              {homeBy && <p className="font-medium text-slate-500">Về nhà {describeHomeBy(homeBy)}</p>}
              {draft.homeBy && !draft.destination && (
                <p role="alert" className="font-semibold text-amber-700">
                  Chọn điểm Nhà/Trọ để tính giờ về.
                </p>
              )}
            </fieldset>
          )}

          <div className="grid grid-cols-2 gap-2">
            {toSchool && (
              <label className="grid gap-1 text-[10.5px] font-semibold text-slate-600">
                <span>Hạn sau ca</span>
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
            )}

            <label className="grid gap-1 text-[10.5px] font-semibold text-slate-600">
              <span>Dự phòng sau ca</span>
              <select
                data-testid="journey-after-buffer"
                className={inputClass}
                disabled={!hasDeadline}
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
        </div>
      )}
    </div>
  )
}
