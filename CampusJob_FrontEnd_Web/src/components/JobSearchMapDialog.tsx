import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import type { CategoryDto } from "../api/categories"
import { buildDiscoveryFilterFromUi, type SearchJobDiscoveryResponse } from "../api/jobDiscovery"
import type { JobSummaryDto } from "../api/jobs"
import type { EvaluateJourneyResponse, JourneyJobEvaluationDto } from "../api/journeys"
import { administrativeData, getDistrictByCode, getDistrictsOfProvince, getProvinceByCode } from "../data/administrative"
import { actions, useStore } from "../store"
import { formatJobLocation, formatJobSalary, formatJobShift, initialsOf, VerifiedCompanyBadge } from "./HomeStyleJobCard"
import { JobMapExplorer, type AdminAreaSelectionChange } from "./map/JobMapExplorer"
import { JourneyVerdictCard } from "./map/JourneyVerdictCard"

export interface JobSearchMapDialogProps {
  onDismiss: () => void
  initialKeyword?: string
  initialProvinceCode?: string
  initialDistrictCode?: string
  categories?: CategoryDto[]
}

const DIALOG_PAGE_SIZE = 12
type SheetSnapLevel = 0 | 1 | 2

const LOGO_TINTS = [
  "bg-[#ffe4ec] text-[#e0457b]",
  "bg-[#fff1e6] text-[#ee6c1f]",
  "bg-[#e6f0ff] text-[#2f6bff]",
  "bg-[#e6f8ec] text-[#1f9d55]",
  "bg-[#efe8ff] text-[#7a55e6]",
]

function categoryEmoji(name: string): string {
  const n = name.toLowerCase()
  if (n.includes("f&b") || n.includes("nhà hàng") || n.includes("cà phê")) return "🍽️"
  if (n.includes("gia sư") || n.includes("dạy kèm")) return "🎓"
  if (n.includes("bán hàng") || n.includes("thu ngân")) return "🛒"
  if (n.includes("sự kiện") || n.includes("lễ tân")) return "🎉"
  if (n.includes("văn phòng") || n.includes("nhập liệu")) return "💻"
  if (n.includes("giao hàng") || n.includes("logistics")) return "📦"
  if (n.includes("marketing") || n.includes("nội dung")) return "📣"
  if (n.includes("thiết kế") || n.includes("media")) return "🎨"
  return "💼"
}

function getSnapHeightPx(level: SheetSnapLevel, viewportH: number): number {
  const maxAvailable = Math.max(360, viewportH - 165)
  if (level === 0) return 62
  if (level === 1) return Math.min(278, maxAvailable)
  return Math.min(665, maxAvailable)
}

function MapBottomSheetJobRow({
  job,
  journeyEval,
  travelMode,
  onHoverStart,
  onHoverEnd,
}: {
  job: JobSummaryDto
  journeyEval?: JourneyJobEvaluationDto
  travelMode?: string
  onHoverStart: () => void
  onHoverEnd: () => void
}) {
  const { saved, user } = useStore()
  const [imgFailed, setImgFailed] = useState(false)
  const isSaved = saved.includes(job.id) || Boolean((job as unknown as { isSaved?: boolean }).isSaved)
  const shiftLabel = formatJobShift(job.nextStartTime, job.nextEndTime)
  const locationLabel = formatJobLocation(job.address)
  const streetPart = job.address?.split(",")[0]?.trim()
  const topLocationText =
    streetPart && !locationLabel.toLowerCase().includes(streetPart.toLowerCase())
      ? `${locationLabel.split(",")[0].trim()} · ${streetPart}`
      : job.address || locationLabel
  const salaryText = formatJobSalary(job)
  const tint = LOGO_TINTS[Math.abs(job.id ?? 0) % LOGO_TINTS.length]

  const handleToggleSave = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      window.location.hash = `#/login?next=job/${job.id}`
      return
    }
    actions.toggleSave(job.id)
  }

  return (
    <div
      data-testid={`dialog-job-card-${job.id}`}
      onMouseEnter={onHoverStart}
      onMouseLeave={onHoverEnd}
      className="rounded-2xl border border-slate-200/85 bg-white shadow-[0_2px_10px_-6px_rgba(15,23,42,0.16)] transition hover:border-[#1847c6]/45 hover:shadow-[0_10px_24px_-16px_rgba(24,71,198,0.3)]"
    >
      <a
        href={`#/job/${job.id}`}
        className="flex items-stretch justify-between gap-4 p-4 text-left"
      >
        {/* Cột thông tin chính bên trái (dạng thanh ngang chuẩn Viecoday) */}
        <div className="flex min-w-0 flex-1 flex-col justify-between gap-2">
          <div>
            <p className="truncate text-xs font-medium text-slate-400">
              {topLocationText}
              {job.distanceKm != null && (
                <span className="ml-1.5 font-semibold text-slate-500">· {job.distanceKm} km</span>
              )}
            </p>
            <h3 className="mt-1 line-clamp-1 text-[15px] font-extrabold text-slate-900">
              {job.title}
            </h3>
          </div>

          <div className="space-y-1 text-xs text-slate-600">
            <div className="flex items-center gap-1.5 font-bold text-slate-800">
              <span className="grid size-4 shrink-0 place-items-center rounded-full border border-slate-300 text-[10px] font-extrabold text-slate-500">
                đ
              </span>
              <span>{salaryText}</span>
            </div>

            <div className="flex items-center gap-1.5 font-medium text-slate-600">
              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2">
                <circle cx="12" cy="12" r="9" />
                <path d="M12 7v5l3 2" />
              </svg>
              <span className="truncate">
                {shiftLabel || "Làm theo ca linh hoạt"}
                {job.availableShiftsCount != null && job.availableShiftsCount > 0 && (
                  <span className="ml-1 text-slate-400">· {job.availableShiftsCount} ca đang mở</span>
                )}
              </span>
            </div>

            <p className="truncate text-xs font-medium text-slate-400">{job.companyName}</p>
          </div>

          <div className="flex flex-wrap items-center gap-1.5 pt-0.5">
            {job.isCompanyVerified && (
              <span className="inline-flex items-center gap-1 rounded-md bg-blue-50 px-2 py-0.5 text-[11px] font-bold text-[#1847c6]">
                <VerifiedCompanyBadge className="size-3.5" />
                <span>Đã xác minh</span>
              </span>
            )}
            {job.urgent && (
              <span className="inline-flex items-center gap-1 rounded-md bg-rose-50 px-2 py-0.5 text-[11px] font-bold text-rose-600">
                ⚡ Tuyển gấp
              </span>
            )}
            {!job.urgent && (
              <span className="inline-flex items-center rounded-md bg-emerald-50 px-2 py-0.5 text-[11px] font-bold text-emerald-700">
                Phù hợp sinh viên
              </span>
            )}
          </div>
        </div>

        {/* Cột phải: Tim lưu + Logo vuông bo góc lớn + thông số phụ */}
        <div className="flex shrink-0 flex-col items-end justify-between gap-2">
          <button
            type="button"
            aria-label={isSaved ? "Bỏ lưu việc làm" : "Lưu việc làm"}
            onClick={handleToggleSave}
            className="grid size-7 place-items-center rounded-full text-slate-400 transition hover:bg-rose-50 hover:text-rose-500 cursor-pointer"
          >
            <svg
              viewBox="0 0 24 24"
              className="size-4.5"
              fill={isSaved ? "#ef4444" : "none"}
              stroke={isSaved ? "#ef4444" : "currentColor"}
              strokeWidth="2"
            >
              <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
            </svg>
          </button>

          {job.companyAvatarUrl && !imgFailed ? (
            <img
              src={job.companyAvatarUrl}
              alt={job.companyName}
              onError={() => setImgFailed(true)}
              className="size-16 rounded-2xl border border-slate-100 bg-white object-cover shadow-2xs"
            />
          ) : (
            <span className={`grid size-16 place-items-center rounded-2xl font-display text-lg font-extrabold shadow-2xs ${tint}`}>
              {initialsOf(job.companyName)}
            </span>
          )}

          <span className="text-[11px] font-semibold text-slate-400">
            {job.availableShiftsCount ? `${job.availableShiftsCount} ca` : "Chi tiết →"}
          </span>
        </div>
      </a>

      {journeyEval && travelMode && (
        <div className="border-t border-slate-100 px-3.5 pb-3 pt-2">
          <JourneyVerdictCard evaluation={journeyEval} travelMode={travelMode} compact />
        </div>
      )}
    </div>
  )
}

export function JobSearchMapDialog({
  onDismiss,
  initialKeyword = "",
  initialProvinceCode = "",
  initialDistrictCode = "",
  categories = [],
}: JobSearchMapDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const closeButtonRef = useRef<HTMLButtonElement>(null)

  const [keyword, setKeyword] = useState(initialKeyword)
  const [debouncedKeyword, setDebouncedKeyword] = useState(initialKeyword)
  const [provinceCode, setProvinceCode] = useState(initialProvinceCode || "01")
  const [districtCode, setDistrictCode] = useState(initialDistrictCode)
  const [legacyDistrictCode, setLegacyDistrictCode] = useState("")
  const [legacyDistrictName, setLegacyDistrictName] = useState("")
  const [categoryId, setCategoryId] = useState<number>(0)
  const [jobKind, setJobKind] = useState<string>("")
  const [pay, setPay] = useState("")
  const [onlyEvening, setOnlyEvening] = useState(false)
  const [onlyUrgent, setOnlyUrgent] = useState(false)
  const [sortBy, setSortBy] = useState<"createdAt" | "salary">("createdAt")
  const [page, setPage] = useState(1)
  const [hoveredJobId, setHoveredJobId] = useState<number | null>(null)

  // Bottom Sheet 3 nấc kéo/bấm: 0 = thu gọn, 1 = hiện 1 việc dạng thanh ngang, 2 = hiện 3 việc dạng thanh ngang xếp dọc
  const [sheetSnap, setSheetSnap] = useState<SheetSnapLevel>(0)
  const [dragHeightPx, setDragHeightPx] = useState<number | null>(null)
  const [viewportH, setViewportH] = useState<number>(() =>
    typeof window !== "undefined" ? window.innerHeight : 900,
  )
  const dragStateRef = useRef<{
    startY: number
    startHeight: number
    startSnap: SheetSnapLevel
    didDrag: boolean
  } | null>(null)

  const [filterDrawerOpen, setFilterDrawerOpen] = useState(false)
  const [onlyRequiredJourney, setOnlyRequiredJourney] = useState(false)

  const [items, setItems] = useState<JobSummaryDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [remoteJobCount, setRemoteJobCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [journeyEvaluation, setJourneyEvaluation] = useState<EvaluateJourneyResponse | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog) return

    const rootStyle = document.documentElement.style
    const previousOverflow = rootStyle.overflow
    const previousScrollbarGutter = rootStyle.scrollbarGutter
    dialog.showModal()
    rootStyle.overflow = "hidden"
    rootStyle.scrollbarGutter = "auto"
    closeButtonRef.current?.focus({ preventScroll: true })

    const onResize = () => setViewportH(window.innerHeight)
    window.addEventListener("resize", onResize)

    return () => {
      window.removeEventListener("resize", onResize)
      dialog.close()
      rootStyle.overflow = previousOverflow
      rootStyle.scrollbarGutter = previousScrollbarGutter
    }
  }, [])

  useEffect(() => {
    const t = window.setTimeout(() => setDebouncedKeyword(keyword), 250)
    return () => window.clearTimeout(t)
  }, [keyword])

  const currentSheetHeight = dragHeightPx ?? getSnapHeightPx(sheetSnap, viewportH)

  const handleSheetPointerDown = useCallback(
    (e: React.PointerEvent<HTMLDivElement>) => {
      if ((e.target as HTMLElement).closest("button, select, input, a")) return
      const startHeight = getSnapHeightPx(sheetSnap, viewportH)
      const maxH = getSnapHeightPx(2, viewportH)
      const minH = getSnapHeightPx(0, viewportH)
      dragStateRef.current = {
        startY: e.clientY,
        startHeight,
        startSnap: sheetSnap,
        didDrag: false,
      }

      const handleMove = (ev: PointerEvent) => {
        const st = dragStateRef.current
        if (!st) return
        const deltaY = st.startY - ev.clientY
        if (Math.abs(deltaY) > 6) {
          st.didDrag = true
        }
        if (st.didDrag) {
          const nextH = Math.max(minH, Math.min(maxH, st.startHeight + deltaY))
          setDragHeightPx(nextH)
        }
      }

      const handleUp = (ev: PointerEvent) => {
        window.removeEventListener("pointermove", handleMove)
        window.removeEventListener("pointerup", handleUp)
        window.removeEventListener("pointercancel", handleUp)
        const st = dragStateRef.current
        dragStateRef.current = null
        setDragHeightPx(null)
        if (!st) return

        if (!st.didDrag) {
          // Bấm nhanh vào thanh tiêu đề / tay nắm: nấc 0 -> nấc 1 (1 việc) -> nấc 2 (3 việc) -> thu gọn về 0
          setSheetSnap((prev) => (prev === 0 ? 1 : prev === 1 ? 2 : 0))
          return
        }

        const dy = st.startY - ev.clientY // dương = kéo lên, âm = kéo xuống
        let nextSnap: SheetSnapLevel = st.startSnap
        if (st.startSnap === 0) {
          if (dy > 260) nextSnap = 2
          else if (dy > 35) nextSnap = 1
          else nextSnap = 0
        } else if (st.startSnap === 1) {
          if (dy > 45) nextSnap = 2
          else if (dy < -45) nextSnap = 0
          else nextSnap = 1
        } else {
          if (dy < -260) nextSnap = 0
          else if (dy < -45) nextSnap = 1
          else nextSnap = 2
        }
        setSheetSnap(nextSnap)
      }

      window.addEventListener("pointermove", handleMove)
      window.addEventListener("pointerup", handleUp)
      window.addEventListener("pointercancel", handleUp)
    },
    [sheetSnap, viewportH],
  )

  const districts = useMemo(() => getDistrictsOfProvince(provinceCode), [provinceCode])

  const selectedProvinceName = useMemo(() => {
    if (!provinceCode || provinceCode === "all") return ""
    const prov = getProvinceByCode(provinceCode)
    return prov ? prov.name.replace(/^(Thành phố|Tỉnh)\s+/i, "").trim() : ""
  }, [provinceCode])

  const selectedDistrictName = useMemo(() => {
    if (!provinceCode || !districtCode) return ""
    const dist = getDistrictByCode(provinceCode, districtCode)
    return dist
      ? dist.name.replace(/^(Quận|Huyện|Thị xã|Thành phố|Phường|Xã|Thị trấn|Đặc khu)\s+/i, "").trim()
      : ""
  }, [provinceCode, districtCode])

  const filters = useMemo(
    () =>
      buildDiscoveryFilterFromUi({
        keyword: debouncedKeyword,
        provinceCode,
        provinceName: selectedProvinceName,
        districtCode,
        districtName: selectedDistrictName,
        legacyDistrictCode,
        legacyDistrictName,
        selectedCatIds: categoryId > 0 ? [categoryId] : [],
        jobKind,
        onlyUrgent,
        pay,
        timeSlots: onlyEvening ? ["Buổi tối"] : [],
      }),
    [
      debouncedKeyword,
      provinceCode,
      selectedProvinceName,
      districtCode,
      selectedDistrictName,
      legacyDistrictCode,
      legacyDistrictName,
      categoryId,
      jobKind,
      onlyUrgent,
      pay,
      onlyEvening,
    ],
  )

  const journeyEvaluationMap = useMemo(() => {
    const map = new Map<number, JourneyJobEvaluationDto>()
    if (journeyEvaluation?.results) {
      for (const item of journeyEvaluation.results) {
        map.set(item.jobId, item)
      }
    }
    return map
  }, [journeyEvaluation])

  const displayedItems = useMemo(() => {
    if (!onlyRequiredJourney || !journeyEvaluation?.afterShift) return items
    return items.filter((job) => {
      const ev = journeyEvaluationMap.get(job.id)
      return ev?.occurrences.some((occ) => occ.afterShift?.meetsRequiredConstraints === true)
    })
  }, [items, onlyRequiredJourney, journeyEvaluation, journeyEvaluationMap])

  const activeFilterCount =
    (districtCode || legacyDistrictCode ? 1 : 0) +
    (categoryId > 0 ? 1 : 0) +
    (jobKind ? 1 : 0) +
    (pay ? 1 : 0) +
    (onlyEvening ? 1 : 0) +
    (onlyUrgent ? 1 : 0)

  const handleResetFilters = () => {
    setKeyword("")
    setDebouncedKeyword("")
    setDistrictCode("")
    setLegacyDistrictCode("")
    setLegacyDistrictName("")
    setCategoryId(0)
    setJobKind("")
    setPay("")
    setOnlyEvening(false)
    setOnlyUrgent(false)
    setOnlyRequiredJourney(false)
    setPage(1)
  }

  const handleDiscoverySnapshot = (res: SearchJobDiscoveryResponse) => {
    setItems(res.listPage.items)
    setTotalCount(res.listPage.totalCount)
    setRemoteJobCount(res.totals.remoteJobCount)
    setTotalPages(Math.max(1, res.listPage.totalPages || Math.ceil(res.listPage.totalCount / DIALOG_PAGE_SIZE)))
  }

  const handleAdminAreaSelect = (sel: AdminAreaSelectionChange) => {
    setProvinceCode(sel.provinceCode || "01")
    if (sel.legacyDistrictCode) {
      setLegacyDistrictCode(sel.legacyDistrictCode)
      setLegacyDistrictName(sel.legacyDistrictName || "")
      setDistrictCode("")
    } else {
      setLegacyDistrictCode("")
      setLegacyDistrictName("")
      setDistrictCode(sel.wardCode || "")
    }
    setPage(1)
  }

  return (
    <dialog
      ref={dialogRef}
      data-testid="job-search-map-dialog"
      aria-labelledby="job-search-map-title"
      onCancel={(event) => {
        event.preventDefault()
        onDismiss()
      }}
      className="fixed inset-0 m-0 h-dvh max-h-none w-full max-w-none flex-col overflow-hidden bg-white text-slate-900 open:flex"
    >
      {/* ĐẦU TRANG FULL-SCREEN KIỂU VIECODAY: GỌN 2 DÒNG (TÌM KIẾM + CHIP LỌC NHANH) */}
      <header className="z-40 shrink-0 border-b border-slate-200/80 bg-white px-3.5 py-2 sm:px-5">
        <div className="flex flex-wrap items-center gap-2">
          <button
            ref={closeButtonRef}
            type="button"
            onClick={onDismiss}
            aria-label="Quay lại trang chủ"
            className="grid size-9 shrink-0 place-items-center rounded-full border border-slate-200 bg-white text-base font-bold text-slate-700 hover:bg-slate-100 cursor-pointer"
          >
            ←
          </button>

          <h2 id="job-search-map-title" className="sr-only">
            Khám phá việc làm trên bản đồ toàn màn hình
          </h2>

          {/* Ô tìm kiếm bo tròn kiểu Viecoday */}
          <div className="relative min-w-[190px] flex-1 max-w-md">
            <span
              aria-hidden="true"
              className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-xs text-slate-400"
            >
              🔍
            </span>
            <input
              type="search"
              value={keyword}
              onChange={(e) => {
                setKeyword(e.target.value)
                setPage(1)
              }}
              placeholder="Tìm tên việc làm, quán cà phê, tên đường…"
              className="h-9 w-full rounded-full border border-slate-200 bg-slate-100/80 pl-9 pr-3.5 text-xs font-medium text-slate-800 outline-none transition focus:border-[#1847c6] focus:bg-white"
            />
          </div>

          <select
            aria-label="Chọn Tỉnh/Thành phố"
            value={provinceCode}
            onChange={(e) => {
              setProvinceCode(e.target.value)
              setDistrictCode("")
              setLegacyDistrictCode("")
              setLegacyDistrictName("")
              setPage(1)
            }}
            className="h-9 rounded-full border border-slate-200 bg-white px-3 text-xs font-bold text-slate-700 outline-none hover:border-[#1847c6] cursor-pointer"
          >
            <option value="all">Toàn quốc</option>
            {administrativeData.map((p) => (
              <option key={p.code} value={p.code}>
                {p.name.replace(/^(Thành phố|Tỉnh)\s+/i, "")}
              </option>
            ))}
          </select>

          <button
            type="button"
            data-testid="map-dialog-filter-btn"
            onClick={() => setFilterDrawerOpen(true)}
            className={`inline-flex h-9 items-center gap-1.5 rounded-full border px-3.5 text-xs font-bold transition cursor-pointer ${
              activeFilterCount > 0
                ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
            }`}
          >
            <span>🎛️ Bộ lọc</span>
            {activeFilterCount > 0 && (
              <span className="grid min-w-5 h-5 place-items-center rounded-full bg-[#1847c6] px-1 text-[10px] font-extrabold text-white">
                {activeFilterCount}
              </span>
            )}
          </button>

          <button
            type="button"
            onClick={onDismiss}
            className="ml-auto hidden sm:inline-flex h-9 items-center rounded-full border border-slate-200 bg-white px-3.5 text-xs font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
          >
            Đóng ×
          </button>
        </div>

        {/* HÀNG 2: DẢI CHIP LỌC NHANH CUỘN NGANG KIỂU VIECODAY */}
        <div className="mt-2 flex items-center gap-1.5 overflow-x-auto pb-0.5 text-xs">
          <button
            type="button"
            aria-pressed={onlyUrgent}
            onClick={() => {
              setOnlyUrgent((v) => !v)
              setPage(1)
            }}
            className={`h-7 shrink-0 rounded-full border px-3 text-[11px] font-bold transition cursor-pointer ${
              onlyUrgent
                ? "border-red-600 bg-red-600 text-white"
                : "border-slate-200 bg-white text-slate-700 hover:border-red-300"
            }`}
          >
            ⚡ Tuyển gấp
          </button>

          <button
            type="button"
            aria-pressed={onlyEvening}
            onClick={() => {
              setOnlyEvening((v) => !v)
              setPage(1)
            }}
            className={`h-7 shrink-0 rounded-full border px-3 text-[11px] font-bold transition cursor-pointer ${
              onlyEvening
                ? "border-indigo-600 bg-indigo-600 text-white"
                : "border-slate-200 bg-white text-slate-700 hover:border-indigo-300"
            }`}
          >
            🌙 Ca tối
          </button>

          <select
            aria-label="Chọn mức lương"
            value={pay}
            onChange={(e) => {
              setPay(e.target.value)
              setPage(1)
            }}
            className={`h-7 shrink-0 rounded-full border px-2.5 text-[11px] font-bold outline-none cursor-pointer ${
              pay
                ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
            }`}
          >
            <option value="">💰 Mọi mức lương</option>
            <option value="low">Dưới 25K/giờ</option>
            <option value="mid">25K – 40K/giờ</option>
            <option value="high">Trên 40K/giờ</option>
          </select>

          {categories.slice(0, 8).map((c) => {
            const active = categoryId === c.id
            return (
              <button
                key={c.id}
                type="button"
                aria-pressed={active}
                onClick={() => {
                  setCategoryId(active ? 0 : c.id)
                  setPage(1)
                }}
                className={`h-7 shrink-0 rounded-full border px-3 text-[11px] font-bold transition cursor-pointer ${
                  active
                    ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                    : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
                }`}
              >
                {categoryEmoji(c.name)} {c.name.split(" - ")[0]}
              </button>
            )
          })}

          {activeFilterCount > 0 && (
            <button
              type="button"
              onClick={handleResetFilters}
              className="h-7 shrink-0 rounded-full border border-slate-200 bg-slate-50 px-2.5 text-[11px] font-bold text-slate-500 hover:text-slate-900 cursor-pointer"
            >
              × Xóa lọc
            </button>
          )}
        </div>
      </header>

      {/* BẢN ĐỒ FULL-SCREEN 100% + BOTTOM SHEET CĂN GIỮA 3 NẤC KÉO (0 -> 1 VIỆC -> 3 VIỆC) */}
      <div className="relative min-h-0 flex-1 overflow-hidden bg-slate-100">
        <JobMapExplorer
          layout="fullscreen"
          heightClassName="h-full"
          bottomInsetClassName="bottom-[76px]"
          filters={filters}
          sortBy={sortBy}
          sortOrder="desc"
          page={page}
          pageSize={DIALOG_PAGE_SIZE}
          onPageChange={setPage}
          hoveredJobId={hoveredJobId}
          visibleListJobIds={items.map((j) => j.id)}
          onDiscoverySnapshot={handleDiscoverySnapshot}
          onJourneyEvaluationChange={setJourneyEvaluation}
          onAdminAreaSelect={handleAdminAreaSelect}
        />

        {/* BOTTOM SHEET KHÔNG FULL NGANG — CĂN GIỮA KIỂU VIECODAY (MAX 760px) */}
        <section
          data-testid="map-dialog-bottom-sheet"
          data-snap={sheetSnap}
          aria-label="Danh sách việc làm trong khu vực bản đồ"
          style={{ height: `${currentSheetHeight}px` }}
          className={`absolute bottom-0 left-1/2 z-30 flex w-[calc(100%-24px)] max-w-[760px] -translate-x-1/2 flex-col rounded-t-[20px] border border-b-0 border-slate-200/90 bg-white shadow-[0_-6px_32px_-8px_rgba(15,23,42,0.22)] ${
            dragHeightPx !== null ? "transition-none" : "transition-[height] duration-300 ease-out"
          }`}
        >
          {/* Tay nắm kéo & tiêu đề căn giữa — kéo lên lần 1 (1 việc), kéo lên lần 2 (3 việc) */}
          <div
            role="button"
            tabIndex={0}
            aria-expanded={sheetSnap > 0}
            data-testid="map-dialog-sheet-toggle"
            onPointerDown={handleSheetPointerDown}
            onKeyDown={(e) => {
              if (e.key === "Enter" || e.key === " ") {
                e.preventDefault()
                setSheetSnap((prev) => (prev === 0 ? 1 : prev === 1 ? 2 : 0))
              }
            }}
            className="relative flex shrink-0 cursor-grab active:cursor-grabbing flex-col items-center px-4 pt-2.5 pb-3 select-none touch-none rounded-t-[20px] hover:bg-slate-50/70"
            title="Kéo lên hoặc bấm để mở rộng (1 việc → 3 việc → thu gọn)"
          >
            <span className="mb-2 h-1 w-10 rounded-full bg-slate-300" aria-hidden="true" />

            <p data-testid="dialog-list-count" className="text-center text-sm font-extrabold text-slate-900">
              {totalCount} việc làm trong khu vực này
              {remoteJobCount > 0 && (
                <span className="ml-2 inline-flex items-center rounded-full bg-emerald-50 px-2 py-0.5 text-[10px] font-bold text-emerald-700 align-middle">
                  +{remoteJobCount} Online
                </span>
              )}
            </p>

            {/* Nút điều khiển nấc tinh tế ở góc phải cho người dùng dùng chuột thích bấm trực tiếp */}
            <div className="absolute right-3 top-1/2 flex -translate-y-1/2 items-center gap-1">
              {sheetSnap < 2 && (
                <button
                  type="button"
                  data-testid="map-dialog-sheet-expand"
                  aria-label={sheetSnap === 0 ? "Mở xem 1 việc" : "Mở rộng xem 3 việc"}
                  onClick={() => setSheetSnap((prev) => (prev === 0 ? 1 : 2))}
                  className="grid size-7 place-items-center rounded-full border border-slate-200 bg-white text-[11px] font-bold text-slate-600 hover:border-[#1847c6] hover:text-[#1847c6] cursor-pointer"
                  title={sheetSnap === 0 ? "Xem 1 việc" : "Mở rộng xem 3 việc"}
                >
                  ▲
                </button>
              )}
              {sheetSnap > 0 && (
                <button
                  type="button"
                  data-testid="map-dialog-sheet-collapse"
                  aria-label="Thu gọn danh sách"
                  onClick={() => setSheetSnap((prev) => (prev === 2 ? 1 : 0))}
                  className="grid size-7 place-items-center rounded-full border border-slate-200 bg-white text-[11px] font-bold text-slate-600 hover:border-[#1847c6] hover:text-[#1847c6] cursor-pointer"
                  title={sheetSnap === 2 ? "Thu về 1 việc" : "Thu gọn sát đáy"}
                >
                  ▼
                </button>
              )}
            </div>
          </div>

          {/* Danh sách dạng thanh ngang xếp dọc 1 cột — kéo/cuộn mượt */}
          {(sheetSnap > 0 || (dragHeightPx !== null && dragHeightPx > 90)) && (
            <div className="flex min-h-0 flex-1 flex-col">
              {/* Dải sắp xếp & lọc ca đạt mốc gọn gàng (hiện ở nấc 2 hoặc khi có đánh giá 2 chặng) */}
              {(sheetSnap === 2 || Boolean(journeyEvaluation?.afterShift)) && (
                <div className="flex shrink-0 flex-wrap items-center justify-between gap-2 border-t border-slate-100 px-4 py-1.5 text-xs">
                  <div>
                    {journeyEvaluation?.afterShift && (
                      <label className="inline-flex items-center gap-1.5 font-semibold text-slate-700 cursor-pointer">
                        <input
                          type="checkbox"
                          checked={onlyRequiredJourney}
                          onChange={(e) => setOnlyRequiredJourney(e.target.checked)}
                          className="accent-[#1847c6]"
                        />
                        Chỉ hiện ca đạt mốc bắt buộc
                      </label>
                    )}
                  </div>
                  <div className="flex items-center gap-1.5">
                    <span className="text-[11px] text-slate-400">Sắp xếp:</span>
                    <select
                      aria-label="Sắp xếp kết quả"
                      value={sortBy}
                      onChange={(e) => {
                        setSortBy(e.target.value as "createdAt" | "salary")
                        setPage(1)
                      }}
                      className="rounded-lg border border-slate-200 bg-white px-2 py-0.5 text-[11px] font-semibold text-slate-700 outline-none cursor-pointer"
                    >
                      <option value="createdAt">Mới nhất</option>
                      <option value="salary">Lương cao nhất</option>
                    </select>
                  </div>
                </div>
              )}

              {/* Danh sách thanh ngang xếp dọc để cuộn */}
              <div className="min-h-0 flex-1 space-y-3 overflow-y-auto px-4 pt-1 pb-4">
                {displayedItems.length === 0 ? (
                  <div className="rounded-2xl border border-dashed border-slate-200 bg-slate-50/60 py-10 text-center text-xs text-slate-500">
                    Chưa có việc làm còn chỗ khớp với điều kiện đang chọn trong vùng này.
                  </div>
                ) : (
                  displayedItems.map((job) => (
                    <MapBottomSheetJobRow
                      key={job.id}
                      job={job}
                      journeyEval={journeyEvaluationMap.get(job.id)}
                      travelMode={journeyEvaluation?.travelMode}
                      onHoverStart={() => setHoveredJobId(job.id)}
                      onHoverEnd={() => setHoveredJobId(null)}
                    />
                  ))
                )}
              </div>

              {/* Phân trang gọn (chỉ hiện ở nấc 2 khi có nhiều hơn 1 trang) */}
              {sheetSnap === 2 && totalPages > 1 && (
                <div className="flex shrink-0 items-center justify-between border-t border-slate-100 bg-white px-4 py-2 text-xs">
                  <button
                    type="button"
                    disabled={page <= 1}
                    onClick={() => setPage((p) => Math.max(1, p - 1))}
                    className="rounded-xl border border-slate-200 px-3 py-1 font-bold text-slate-700 hover:bg-slate-50 disabled:opacity-40 cursor-pointer"
                  >
                    ← Trang trước
                  </button>
                  <span data-testid="dialog-page-indicator" className="font-semibold text-slate-600">
                    Trang <strong className="text-slate-900">{page}</strong> / {totalPages}
                  </span>
                  <button
                    type="button"
                    disabled={page >= totalPages}
                    onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                    className="rounded-xl border border-slate-200 px-3 py-1 font-bold text-slate-700 hover:bg-slate-50 disabled:opacity-40 cursor-pointer"
                  >
                    Trang sau →
                  </button>
                </div>
              )}
            </div>
          )}
        </section>
      </div>

      {/* DRAWER BỘ LỌC NÂNG CAO (SLIDE-OVER PHẢI — GIỮ THANH ĐẦU BẢN ĐỒ SIÊU GỌN) */}
      {filterDrawerOpen && (
        <div
          onClick={() => setFilterDrawerOpen(false)}
          className="fixed inset-0 z-50 bg-slate-900/35 backdrop-blur-[1px]"
        >
          <aside
            onClick={(e) => e.stopPropagation()}
            aria-label="Bộ lọc nâng cao trên bản đồ"
            className="fixed inset-y-0 right-0 flex w-full max-w-xs flex-col border-l border-slate-200 bg-white p-5 shadow-2xl text-xs"
          >
            <div className="flex items-center justify-between border-b border-slate-100 pb-3">
              <h3 className="text-sm font-extrabold text-slate-900">🎛️ Bộ lọc nâng cao</h3>
              <button
                type="button"
                onClick={() => setFilterDrawerOpen(false)}
                className="rounded-lg border border-slate-200 px-2.5 py-1 font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                Đóng ×
              </button>
            </div>

            <div className="min-h-0 flex-1 space-y-4 overflow-y-auto py-4">
              <label className="grid gap-1.5 font-bold text-slate-700">
                <span>Phường / Xã</span>
                <select
                  aria-label="Chọn Phường/Xã"
                  value={districtCode}
                  disabled={!provinceCode || provinceCode === "all"}
                  onChange={(e) => {
                    setDistrictCode(e.target.value)
                    setLegacyDistrictCode("")
                    setLegacyDistrictName("")
                    setPage(1)
                  }}
                  className="h-9 rounded-xl border border-slate-200 bg-white px-2.5 text-xs font-semibold text-slate-700 outline-none disabled:opacity-50"
                >
                  <option value="">Tất cả phường/xã</option>
                  {districts.map((d) => (
                    <option key={d.code} value={d.code}>
                      {d.name}
                    </option>
                  ))}
                </select>
              </label>

              <label className="grid gap-1.5 font-bold text-slate-700">
                <span>Hình thức tuyển dụng</span>
                <select
                  value={jobKind}
                  onChange={(e) => {
                    setJobKind(e.target.value)
                    setPage(1)
                  }}
                  className="h-9 rounded-xl border border-slate-200 bg-white px-2.5 text-xs font-semibold text-slate-700 outline-none"
                >
                  <option value="">Tất cả loại hình</option>
                  <option value="short">Theo ca cụ thể</option>
                  <option value="recurring">Part-time định kỳ theo tuần</option>
                  <option value="project">Dự án / Freelance</option>
                </select>
              </label>

              {categories.length > 0 && (
                <label className="grid gap-1.5 font-bold text-slate-700">
                  <span>Ngành nghề</span>
                  <select
                    aria-label="Chọn ngành nghề"
                    value={categoryId}
                    onChange={(e) => {
                      setCategoryId(Number(e.target.value))
                      setPage(1)
                    }}
                    className="h-9 rounded-xl border border-slate-200 bg-white px-2.5 text-xs font-semibold text-slate-700 outline-none"
                  >
                    <option value={0}>Mọi ngành nghề</option>
                    {categories.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.name}
                      </option>
                    ))}
                  </select>
                </label>
              )}

              <label className="grid gap-1.5 font-bold text-slate-700">
                <span>Mức lương (theo giờ)</span>
                <select
                  value={pay}
                  onChange={(e) => {
                    setPay(e.target.value)
                    setPage(1)
                  }}
                  className="h-9 rounded-xl border border-slate-200 bg-white px-2.5 text-xs font-semibold text-slate-700 outline-none"
                >
                  <option value="">Mọi mức lương</option>
                  <option value="low">Dưới 25K/giờ</option>
                  <option value="mid">25K – 40K/giờ</option>
                  <option value="high">Trên 40K/giờ</option>
                </select>
              </label>
            </div>

            <div className="flex gap-2 border-t border-slate-100 pt-3">
              <button
                type="button"
                onClick={handleResetFilters}
                className="flex-1 rounded-xl border border-slate-200 py-2 font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Đặt lại
              </button>
              <button
                type="button"
                onClick={() => setFilterDrawerOpen(false)}
                className="flex-1 rounded-xl bg-[#1847c6] py-2 font-bold text-white hover:bg-blue-800 cursor-pointer"
              >
                Áp dụng
              </button>
            </div>
          </aside>
        </div>
      )}
    </dialog>
  )
}
