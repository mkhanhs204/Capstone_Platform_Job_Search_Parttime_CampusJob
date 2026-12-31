import { useEffect, useRef, useState, type Ref } from "react"
import { jobDiscoveryApi } from "../../api/jobDiscovery"
import { searchTrackAsiaPlaces } from "../../api/placeSearch"
import { setChosenSchool, type SchoolChoice } from "../../utils/chosenSchool"

interface Suggestion extends SchoolChoice {
  key: string
  title: string
  detail: string
}

const SCHOOL_NAME = /^(trường|đại học|học viện|cao đẳng|đh )/i

export interface SchoolSearchInputProps {
  /** Tên trường đang dùng; rỗng khi chưa chọn. */
  selectedLabel: string | null
  onSelect: (school: SchoolChoice) => void
  ariaLabel: string
  testId: string
  inputRef?: Ref<HTMLInputElement>
  className?: string
}

/**
 * Gõ tên trường rồi chọn một gợi ý. Đang gõ dở thì chưa đổi gì: chỉ lúc chọn mới có điểm đi.
 * Gợi ý lấy từ danh mục trường của hệ thống trước, sau đó tới tìm địa điểm TrackAsia.
 */
export default function SchoolSearchInput({
  selectedLabel,
  onSelect,
  ariaLabel,
  testId,
  inputRef,
  className = "",
}: SchoolSearchInputProps) {
  const [text, setText] = useState(selectedLabel ?? "")
  const [open, setOpen] = useState(false)
  const [items, setItems] = useState<Suggestion[]>([])
  const [loading, setLoading] = useState(false)
  const requestRef = useRef(0)
  const timerRef = useRef<ReturnType<typeof setTimeout> | null>(null)
  const abortRef = useRef<AbortController | null>(null)

  const cancel = () => {
    requestRef.current += 1
    if (timerRef.current) clearTimeout(timerRef.current)
    abortRef.current?.abort()
  }

  useEffect(() => cancel, [])
  useEffect(() => setText(selectedLabel ?? ""), [selectedLabel])

  const search = (value: string) => {
    setText(value)
    cancel()
    const query = value.trim()
    setItems([])
    setOpen(query.length >= 2)
    setLoading(query.length >= 2)
    if (query.length < 2) return

    const request = requestRef.current
    timerRef.current = setTimeout(async () => {
      const controller = new AbortController()
      abortRef.current = controller
      let found: Suggestion[] = []
      const add = (next: Suggestion[]) => {
        // Phản hồi về muộn của chữ gõ trước đó thì bỏ.
        if (request !== requestRef.current) return
        const seen = new Set(found.map((item) => item.title.toLowerCase()))
        found = [...found, ...next.filter((item) => !seen.has(item.title.toLowerCase()))]
        setItems(found)
      }

      try {
        const areas = await jobDiscoveryApi.getReferenceAreas({ q: query }, controller.signal)
        add((areas.campuses ?? []).slice(0, 6).map((campus) => ({
          key: `campus:${campus.code}`,
          title: campus.shortLabel,
          detail: campus.address,
          label: campus.shortLabel,
          latitude: campus.latitude,
          longitude: campus.longitude,
        })))
      } catch {
        // Danh mục lỗi thì vẫn còn gợi ý địa điểm.
      }

      try {
        const places = await searchTrackAsiaPlaces(query, null, controller.signal)
        // TrackAsia trả cả xã, đường, cửa hàng: đưa địa điểm có tên là trường lên trước.
        const rank = (name: string) => (SCHOOL_NAME.test(name) ? 0 : 1)
        add([...(places ?? [])].sort((left, right) => rank(left.name) - rank(right.name)).map((place) => ({
          key: `place:${place.lat},${place.lng}`,
          title: place.name,
          detail: place.label,
          label: place.name,
          latitude: place.lat,
          longitude: place.lng,
        })))
      } catch {
        // Không gọi được TrackAsia thì giữ gợi ý từ danh mục.
      }

      if (request === requestRef.current) setLoading(false)
    }, 250)
  }

  const choose = (item: Suggestion) => {
    cancel()
    const school = { latitude: item.latitude, longitude: item.longitude, label: item.label }
    setChosenSchool(school)
    setText(item.label)
    setOpen(false)
    setLoading(false)
    onSelect(school)
  }

  return (
    <div className={`relative ${className}`}>
      <input
        ref={inputRef}
        type="text"
        role="combobox"
        aria-expanded={open}
        aria-label={ariaLabel}
        data-testid={testId}
        autoComplete="off"
        placeholder="🔍 Gõ tên trường…"
        value={text}
        onChange={(event) => search(event.target.value)}
        onFocus={(event) => event.target.select()}
        onBlur={() => {
          // Rời ô mà chưa chọn thì trả lại trường đang dùng.
          cancel()
          setOpen(false)
          setLoading(false)
          setText(selectedLabel ?? "")
        }}
        onKeyDown={(event) => {
          if (event.key === "Enter" && open && items[0]) {
            event.preventDefault()
            choose(items[0])
          } else if (event.key === "Escape" && open) {
            event.stopPropagation()
            setOpen(false)
          }
        }}
        className="h-9 w-full rounded-xl border border-slate-200 bg-white px-2.5 text-[11.5px] font-bold text-slate-800 outline-none focus:border-[#1847c6]"
      />
      {open && (
        <div
          data-testid={`${testId}-options`}
          className="absolute top-full right-0 left-0 z-50 mt-1 max-h-56 overflow-y-auto rounded-xl border border-slate-200 bg-white p-1 text-left shadow-xl"
        >
          {items.map((item) => (
            <button
              key={item.key}
              type="button"
              data-testid={`${testId}-option`}
              onMouseDown={(event) => event.preventDefault()}
              onClick={() => choose(item)}
              className="block w-full cursor-pointer rounded-lg px-2.5 py-1.5 text-left hover:bg-[#eef4ff]"
            >
              <span className="block truncate text-[11.5px] font-bold text-slate-900">{item.title}</span>
              <span className="block truncate text-[10.5px] font-medium text-slate-500">{item.detail}</span>
            </button>
          ))}
          {loading && <p className="px-2.5 py-1.5 text-[11px] font-semibold text-slate-500">Đang tìm…</p>}
          {!loading && items.length === 0 && (
            <p className="px-2.5 py-1.5 text-[11px] font-semibold text-slate-500">
              Không thấy trường? Chấm trên bản đồ.
            </p>
          )}
        </div>
      )}
    </div>
  )
}
