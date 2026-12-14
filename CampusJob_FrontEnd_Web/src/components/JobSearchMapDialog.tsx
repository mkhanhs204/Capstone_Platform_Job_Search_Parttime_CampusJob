import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import { navigate } from "../routing"
import type { CategoryDto } from "../api/categories"
import { buildDiscoveryFilterFromUi, type SearchJobDiscoveryResponse } from "../api/jobDiscovery"
import type { JobSummaryDto } from "../api/jobs"
import type { EvaluateJourneyResponse, JourneyJobEvaluationDto } from "../api/journeys"
import { administrativeData, getDistrictByCode, getDistrictsOfProvince, getProvinceByCode } from "../data/administrative"
import { actions, useStore } from "../store"
import { formatJobLocation, formatJobSalary, formatJobShift, initialsOf, VerifiedCompanyBadge } from "./HomeStyleJobCard"
import { CustomSelectDropdown } from "./map/CustomSelectDropdown"
import {
  JobMapExplorer,
  type AdminAreaSelectionChange,
  type FullscreenMapUiState,
  type JobMapExplorerHandle,
} from "./map/JobMapExplorer"
import { JourneyVerdictCard } from "./map/JourneyVerdictCard"

export interface JobSearchMapDialogProps {
  onDismiss: () => void
  initialKeyword?: string
  initialProvinceCode?: string
  initialDistrictCode?: string
  categories?: CategoryDto[]
}

const DIALOG_PAGE_SIZE = 12
const MAP_PREFERRED_PROVINCE_STORAGE_KEY = "campusjob:map:preferred-province"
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
      navigate(`/login?next=job/${job.id}`)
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
        href={`/job/${job.id}`}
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
  const [provinceCode, setProvinceCode] = useState(() => {
    if (initialProvinceCode) return initialProvinceCode
    if (typeof window !== "undefined") {
      try {
        const saved = window.localStorage.getItem(MAP_PREFERRED_PROVINCE_STORAGE_KEY)
        if (saved) return saved
      } catch {
        // Bỏ qua nếu trình duyệt chặn truy cập localStorage
      }
    }
    return "01"
  })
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
  const [searchDropdownOpen, setSearchDropdownOpen] = useState(false)
  const [campusPopoverOpen, setCampusPopoverOpen] = useState(false)
  const [homeDraft, setHomeDraft] = useState("")

  const explorerRef = useRef<JobMapExplorerHandle | null>(null)
  const searchShellRef = useRef<HTMLDivElement | null>(null)
  const searchInputRef = useRef<HTMLInputElement | null>(null)
  const campusWrapRef = useRef<HTMLDivElement | null>(null)
  const lastMultiPinKeyRef = useRef<string | null>(null)
  const suppressInitialFocusRef = useRef(true)

  const [mapUi, setMapUi] = useState<FullscreenMapUiState | null>(null)

  const [items, setItems] = useState<JobSummaryDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [zoomRequired, setZoomRequired] = useState(false)
  const [remoteJobCount, setRemoteJobCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [journeyEvaluation, setJourneyEvaluation] = useState<EvaluateJourneyResponse | null>(null)

  useEffect(() => {
    const onDocPointerDown = (e: PointerEvent) => {
      const target = e.target as Node | null
      if (target && searchShellRef.current && !searchShellRef.current.contains(target)) {
        setSearchDropdownOpen(false)
      }
      if (target && campusWrapRef.current && !campusWrapRef.current.contains(target)) {
        setCampusPopoverOpen(false)
      }
    }
    document.addEventListener("pointerdown", onDocPointerDown)
    return () => document.removeEventListener("pointerdown", onDocPointerDown)
  }, [])

  const handleFullscreenUiState = useCallback((next: FullscreenMapUiState) => {
    setMapUi(next)
    const multiPinKey =
      next.selectedPinDetail && next.selectedPinDetail.jobCount > 1 ? next.selectedLocationKey : null
    if (multiPinKey && multiPinKey !== lastMultiPinKeyRef.current) {
      lastMultiPinKeyRef.current = multiPinKey
      setSheetSnap((prev) => (prev === 0 ? 2 : prev))
    } else if (!multiPinKey) {
      lastMultiPinKeyRef.current = null
    }
  }, [])

  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog) return

    suppressInitialFocusRef.current = true
    const rootStyle = document.documentElement.style
    const previousOverflow = rootStyle.overflow
    const previousScrollbarGutter = rootStyle.scrollbarGutter
    dialog.showModal()
    rootStyle.overflow = "hidden"
    rootStyle.scrollbarGutter = "auto"
    closeButtonRef.current?.focus({ preventScroll: true })
    setSearchDropdownOpen(false)
    const rafId = window.requestAnimationFrame(() => {
      suppressInitialFocusRef.current = false
    })

    const onResize = () => setViewportH(window.innerHeight)
    window.addEventListener("resize", onResize)

    return () => {
      window.cancelAnimationFrame(rafId)
      window.removeEventListener("resize", onResize)
      dialog.close()
      rootStyle.overflow = previousOverflow
      rootStyle.scrollbarGutter = previousScrollbarGutter
    }
  }, [])

  useEffect(() => {
    if (!provinceCode || typeof window === "undefined") return
    try {
      window.localStorage.setItem(MAP_PREFERRED_PROVINCE_STORAGE_KEY, provinceCode)
    } catch {
      // Bỏ qua nếu trình duyệt chặn truy cập localStorage
    }
  }, [provinceCode])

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

  const provinceOptions = useMemo(
    () => [
      { value: "all", label: "Toàn quốc" },
      ...administrativeData.map((p) => ({
        value: p.code,
        label: p.name.replace(/^(Thành phố|Tỉnh)\s+/i, ""),
      })),
    ],
    [],
  )

  const districtOptions = useMemo(
    () => [
      { value: "", label: "Tất cả phường/xã" },
      ...districts.map((d) => ({ value: d.code, label: d.name })),
    ],
    [districts],
  )

  const payOptions = useMemo(
    () => [
      { value: "", label: "💰 Mọi mức lương" },
      { value: "low", label: "Dưới 25K/giờ" },
      { value: "mid", label: "25K – 40K/giờ" },
      { value: "high", label: "Trên 40K/giờ" },
    ],
    [],
  )

  const jobKindOptions = useMemo(
    () => [
      { value: "", label: "Tất cả loại hình" },
      { value: "short", label: "Theo ca cụ thể" },
      { value: "recurring", label: "Part-time định kỳ theo tuần" },
      { value: "project", label: "Dự án / Freelance" },
    ],
    [],
  )

  const chipJobKindOptions = useMemo(
    () => [
      { value: "", label: "💼 Hình thức" },
      { value: "short", label: "Theo ca cụ thể" },
      { value: "recurring", label: "Part-time định kỳ theo tuần" },
      { value: "project", label: "Dự án / Freelance" },
    ],
    [],
  )

  const categoryOptions = useMemo(
    () => [
      { value: "0", label: "Mọi ngành nghề" },
      ...categories.map((c) => ({ value: String(c.id), label: c.name })),
    ],
    [categories],
  )

  const sortOptions = useMemo(
    () => [
      { value: "createdAt", label: "Mới nhất" },
      { value: "salary", label: "Lương cao nhất" },
    ],
    [],
  )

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

  const activeMultiPin =
    mapUi?.selectedPinDetail && mapUi.selectedPinDetail.jobCount > 1 ? mapUi.selectedPinDetail : null

  const baseSheetItems = activeMultiPin ? activeMultiPin.items : items

  const displayedItems = useMemo(() => {
    if (!onlyRequiredJourney || !journeyEvaluation?.afterShift) return baseSheetItems
    return baseSheetItems.filter((job) => {
      const ev = journeyEvaluationMap.get(job.id)
      return ev?.occurrences.some((occ) => occ.afterShift?.meetsRequiredConstraints === true)
    })
  }, [baseSheetItems, onlyRequiredJourney, journeyEvaluation, journeyEvaluationMap])

  const activeFilterCount =
    (districtCode || legacyDistrictCode ? 1 : 0) +
    (categoryId > 0 ? 1 : 0) +
    (jobKind ? 1 : 0) +
    (pay ? 1 : 0) +
    (onlyEvening ? 1 : 0) +
    (onlyUrgent ? 1 : 0)

  const hasCustomScope = Boolean(
    mapUi &&
      (mapUi.geoMode === "Radius" ||
        mapUi.geoMode === "Viewport" ||
        districtCode ||
        legacyDistrictCode),
  )

  const handleResetFilters = () => {
    setKeyword("")
    setDebouncedKeyword("")
    explorerRef.current?.setAreaSearchQuery("")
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

  const handleDiscoverySnapshot = (res: SearchJobDiscoveryResponse | null) => {
    setZoomRequired(!res)
    if (!res) {
      setItems([])
      setTotalCount(0)
      setRemoteJobCount(0)
      setTotalPages(1)
      return
    }
    setItems(res.listPage.items)
    setTotalCount(res.listPage.totalCount)
    setRemoteJobCount(res.totals.remoteJobCount)
    setTotalPages(Math.max(1, res.listPage.totalPages || Math.ceil(res.listPage.totalCount / DIALOG_PAGE_SIZE)))
  }

  const handleAdminAreaSelect = (sel: AdminAreaSelectionChange) => {
    setProvinceCode(sel.provinceCode || "all")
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

  const normalizedSearch = keyword.trim().toLowerCase()
  const filteredCampuses = useMemo(() => {
    const list = mapUi?.campuses ?? []
    if (!normalizedSearch) return list.slice(0, 5)
    return list
      .filter(
        (c) =>
          c.shortLabel.toLowerCase().includes(normalizedSearch) ||
          c.universityName.toLowerCase().includes(normalizedSearch) ||
          c.address.toLowerCase().includes(normalizedSearch),
      )
      .slice(0, 5)
  }, [mapUi?.campuses, normalizedSearch])

  const activeAreaLevel = mapUi?.areaCountLevel ?? "legacyDistrict"

  return (
    <dialog
      ref={dialogRef}
      data-testid="job-search-map-dialog"
      aria-labelledby="job-search-map-title"
      onCancel={(event) => {
        event.preventDefault()
        if (searchDropdownOpen || campusPopoverOpen) {
          setSearchDropdownOpen(false)
          setCampusPopoverOpen(false)
          return
        }
        onDismiss()
      }}
      className="fixed inset-0 m-0 h-dvh max-h-none w-full max-w-none flex-col overflow-hidden bg-white text-slate-900 open:flex"
    >
      <h2 id="job-search-map-title" className="sr-only">
        Khám phá việc làm trên bản đồ toàn màn hình
      </h2>

      {/* NỀN TRẮNG GỌN 2 HÀNG: THANH TÌM KIẾM CĂN GIỮA TUYỆT ĐỐI + NÚT ĐÓNG GÓC PHẢI */}
      <header className="relative z-40 shrink-0 border-b border-slate-200/80 bg-white px-4 pt-3 pb-2.5 shadow-[0_2px_14px_-8px_rgba(15,23,42,0.14)]">
        {/* HÀNG 1: LƯỚI 3 CỘT ĐỂ THANH TÌM KIẾM LUÔN CĂN GIỮA TUYỆT ĐỐI */}
        <div className="flex w-full items-center gap-2 sm:grid sm:grid-cols-[1fr_minmax(0,840px)_1fr] sm:gap-3">
          <div className="hidden sm:block" aria-hidden="true" />

          <div
            ref={searchShellRef}
            className="relative flex min-w-0 flex-1 items-center gap-2.5 sm:w-full"
          >
            <div className="flex h-12 min-w-0 flex-1 items-center gap-2 rounded-2xl border border-slate-200/80 bg-[#f4f5f7] px-4 transition focus-within:border-[#1847c6] focus-within:bg-white focus-within:shadow-[0_0_0_3px_rgba(24,71,198,0.1)]">
            <svg
              viewBox="0 0 24 24"
              aria-hidden="true"
              className="size-5 shrink-0 text-slate-500"
              fill="none"
              stroke="currentColor"
              strokeWidth="2.1"
              strokeLinecap="round"
              strokeLinejoin="round"
            >
              <circle cx="11" cy="11" r="7.5" />
              <path d="m20 20-3.8-3.8" />
            </svg>
            <input
              ref={searchInputRef}
              type="text"
              enterKeyHint="search"
              data-testid="map-unified-search-input"
              value={keyword}
              onClick={() => {
                suppressInitialFocusRef.current = false
                setCampusPopoverOpen(false)
                setSearchDropdownOpen(true)
              }}
              onFocus={() => {
                if (suppressInitialFocusRef.current) return
                setCampusPopoverOpen(false)
                setSearchDropdownOpen(true)
              }}
              onKeyDown={(e) => {
                if (e.key === "Escape" && searchDropdownOpen) {
                  e.preventDefault()
                  setSearchDropdownOpen(false)
                }
              }}
              onChange={(e) => {
                const val = e.target.value
                setKeyword(val)
                explorerRef.current?.setAreaSearchQuery(val)
                setSearchDropdownOpen(true)
                setPage(1)
              }}
              placeholder="Tìm việc làm, khu vực (Quận cũ / Phường mới) hoặc Trường ĐH…"
              className="h-full w-full min-w-0 bg-transparent text-sm font-medium text-slate-800 outline-none placeholder:text-slate-500"
            />

            {keyword && (
              <button
                type="button"
                data-testid="map-unified-search-clear"
                aria-label="Xóa từ khóa tìm kiếm"
                title="Xóa từ khóa"
                onClick={() => {
                  setKeyword("")
                  setDebouncedKeyword("")
                  explorerRef.current?.setAreaSearchQuery("")
                  setPage(1)
                  searchInputRef.current?.focus()
                }}
                className="grid size-7 shrink-0 place-items-center rounded-full bg-slate-200/80 text-slate-600 transition hover:bg-slate-300/90 hover:text-slate-900 cursor-pointer"
              >
                <svg
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                  className="size-3.5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.4"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                >
                  <path d="M18 6 6 18" />
                  <path d="m6 6 12 12" />
                </svg>
              </button>
            )}

            <span className="hidden sm:block h-6 w-px shrink-0 bg-slate-300/80" aria-hidden="true" />

            <CustomSelectDropdown
              ariaLabel="Chọn Tỉnh/Thành phố"
              dataTestId="map-province-select"
              value={provinceCode}
              options={provinceOptions}
              searchable
              searchPlaceholder="Tìm tỉnh / thành phố…"
              align="right"
              menuWidthClassName="w-60"
              onBeforeOpen={() => {
                setSearchDropdownOpen(false)
                setCampusPopoverOpen(false)
              }}
              onChange={(nextProvince) => {
                setProvinceCode(nextProvince)
                setDistrictCode("")
                setLegacyDistrictCode("")
                setLegacyDistrictName("")
                setPage(1)
              }}
              buttonClassName="hidden sm:inline-flex h-9 shrink-0 rounded-xl bg-transparent px-2.5 text-xs font-bold text-slate-700 hover:bg-slate-200/60"
            />

            <button
              type="button"
              data-testid="map-dialog-filter-btn"
              onClick={() => {
                setSearchDropdownOpen(false)
                setCampusPopoverOpen(false)
                setFilterDrawerOpen(true)
              }}
              className={`inline-flex h-9 shrink-0 items-center gap-1.5 rounded-xl border px-3 text-xs font-bold transition cursor-pointer ${
                activeFilterCount > 0
                  ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                  : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
              }`}
            >
              <span>🎛️ Lọc</span>
              {activeFilterCount > 0 && (
                <span className="grid min-w-4.5 h-4.5 place-items-center rounded-full bg-[#1847c6] px-1 text-[10px] font-extrabold text-white">
                  {activeFilterCount}
                </span>
              )}
            </button>
          </div>

          {/* DROPDOWN GỢI Ý HỢP NHẤT: TRƯỜNG ĐH + QUẬN CŨ / PHƯỜNG MỚI */}
          {searchDropdownOpen && (
            <div
              data-testid="map-unified-dropdown"
              className="absolute left-0 right-0 top-[calc(100%+8px)] z-50 max-h-[420px] overflow-y-auto rounded-2xl border border-slate-200 bg-white p-3 shadow-2xl text-xs"
            >
              {/* Nhóm 1: Gần trường đại học */}
              {filteredCampuses.length > 0 && (
                <div className="mb-3">
                  <div className="px-2 pb-1.5 text-[10.5px] font-extrabold uppercase tracking-wider text-slate-400">
                    🏫 Gần trường đại học
                  </div>
                  <div className="space-y-0.5">
                    {filteredCampuses.map((c) => (
                      <button
                        key={c.code}
                        type="button"
                        onClick={() => {
                          setKeyword("")
                          setDebouncedKeyword("")
                          explorerRef.current?.setAreaSearchQuery("")
                          explorerRef.current?.selectCampus(c.code, 3)
                          setSearchDropdownOpen(false)
                        }}
                        className="flex w-full items-center justify-between gap-2.5 rounded-xl px-2.5 py-2 text-left transition hover:bg-slate-50 cursor-pointer"
                      >
                        <div className="flex min-w-0 items-center gap-2.5">
                          <span className="grid size-7 shrink-0 place-items-center rounded-lg bg-[#eef4ff] text-xs">
                            🏫
                          </span>
                          <div className="min-w-0">
                            <div className="truncate font-bold text-slate-900">{c.shortLabel}</div>
                            <div className="truncate text-[10.5px] text-slate-500">{c.address}</div>
                          </div>
                        </div>
                        <span className="shrink-0 rounded-full bg-[#eef4ff] px-2 py-0.5 text-[10.5px] font-extrabold text-[#1847c6]">
                          3 km
                        </span>
                      </button>
                    ))}
                  </div>
                </div>
              )}

              {/* Nhóm 2: Khu vực (Quận cũ ⇄ Phường mới) */}
              <div>
                <div className="flex items-center justify-between gap-2 px-2 pb-1.5">
                  <span className="text-[10.5px] font-extrabold uppercase tracking-wider text-slate-400">
                    📍 Khu vực (Hành chính kép)
                  </span>
                  <div className="inline-flex rounded-full bg-slate-100 p-0.5 text-[10.5px] font-bold">
                    <button
                      type="button"
                      onClick={() => explorerRef.current?.setAreaCountLevel("legacyDistrict")}
                      className={`rounded-full px-2.5 py-0.5 transition cursor-pointer ${
                        activeAreaLevel === "legacyDistrict"
                          ? "bg-white text-[#1847c6] shadow-2xs"
                          : "text-slate-500 hover:text-slate-800"
                      }`}
                    >
                      Quận cũ
                    </button>
                    <button
                      type="button"
                      onClick={() => explorerRef.current?.setAreaCountLevel("ward")}
                      className={`rounded-full px-2.5 py-0.5 transition cursor-pointer ${
                        activeAreaLevel === "ward"
                          ? "bg-white text-[#1847c6] shadow-2xs"
                          : "text-slate-500 hover:text-slate-800"
                      }`}
                    >
                      Phường mới
                    </button>
                  </div>
                </div>

                <div className="space-y-0.5">
                  {!normalizedSearch && (mapUi?.areaCounts.length ?? 0) > 0 ? (
                    mapUi!.areaCounts.slice(0, 6).map((ac) => (
                      <button
                        key={`${activeAreaLevel}-${ac.code}`}
                        type="button"
                        onClick={() => {
                          explorerRef.current?.selectArea(
                            activeAreaLevel === "legacyDistrict"
                              ? { provinceCode: ac.provinceCode, legacyDistrictCode: ac.code, legacyDistrictName: ac.name }
                              : { provinceCode: ac.provinceCode, wardCode: ac.code, wardName: ac.name },
                          )
                          setSearchDropdownOpen(false)
                        }}
                        className="flex w-full items-center justify-between gap-2.5 rounded-xl px-2.5 py-2 text-left transition hover:bg-slate-50 cursor-pointer"
                      >
                        <div className="flex min-w-0 items-center gap-2.5">
                          <span
                            className={`grid size-7 shrink-0 place-items-center rounded-lg text-xs ${
                              activeAreaLevel === "legacyDistrict" ? "bg-amber-50" : "bg-blue-50"
                            }`}
                          >
                            📍
                          </span>
                          <div className="min-w-0">
                            <div className="truncate font-bold text-slate-900">{ac.name}</div>
                            {ac.secondaryHint && (
                              <div className="truncate text-[10.5px] text-slate-500">{ac.secondaryHint}</div>
                            )}
                          </div>
                        </div>
                        <span className="shrink-0 rounded-full bg-[#eef4ff] px-2 py-0.5 text-[10.5px] font-extrabold text-[#1847c6]">
                          {ac.jobCount} việc
                        </span>
                      </button>
                    ))
                  ) : activeAreaLevel === "legacyDistrict" ? (
                    (mapUi?.suggestedLegacyDistricts ?? []).slice(0, 6).map((ld) => (
                      <button
                        key={`leg-${ld.code}`}
                        type="button"
                        onClick={() => {
                          setKeyword("")
                          setDebouncedKeyword("")
                          explorerRef.current?.setAreaSearchQuery("")
                          explorerRef.current?.selectArea({
                            provinceCode: ld.provinceCode,
                            legacyDistrictCode: ld.code,
                            legacyDistrictName: ld.name,
                          })
                          setSearchDropdownOpen(false)
                        }}
                        className="flex w-full items-center justify-between gap-2.5 rounded-xl px-2.5 py-2 text-left transition hover:bg-slate-50 cursor-pointer"
                      >
                        <div className="min-w-0">
                          <div className="truncate font-bold text-slate-900">{ld.name}</div>
                          {ld.mappedWardCount > 0 && (
                            <div className="truncate text-[10.5px] text-slate-500">
                              Gồm {ld.mappedWardNames.slice(0, 3).join(", ")}
                            </div>
                          )}
                        </div>
                        <span className="shrink-0 rounded-md bg-amber-50 px-2 py-0.5 text-[10px] font-bold text-amber-800">
                          Quận cũ
                        </span>
                      </button>
                    ))
                  ) : (
                    (mapUi?.suggestedWards ?? []).slice(0, 6).map((w) => (
                      <button
                        key={`ward-${w.code}`}
                        type="button"
                        onClick={() => {
                          setKeyword("")
                          setDebouncedKeyword("")
                          explorerRef.current?.setAreaSearchQuery("")
                          explorerRef.current?.selectArea({
                            provinceCode: w.provinceCode,
                            wardCode: w.code,
                            wardName: w.name,
                          })
                          setSearchDropdownOpen(false)
                        }}
                        className="flex w-full items-center justify-between gap-2.5 rounded-xl px-2.5 py-2 text-left transition hover:bg-slate-50 cursor-pointer"
                      >
                        <div className="min-w-0">
                          <div className="truncate font-bold text-slate-900">{w.name}</div>
                          {w.legacyDistrictNames.length > 0 && (
                            <div className="truncate text-[10.5px] text-slate-500">
                              Trước đây thuộc {w.legacyDistrictNames.join(", ")}
                            </div>
                          )}
                        </div>
                        <span className="shrink-0 rounded-md bg-blue-50 px-2 py-0.5 text-[10px] font-bold text-[#1847c6]">
                          Phường mới
                        </span>
                      </button>
                    ))
                  )}
                </div>
              </div>
            </div>
          )}
          </div>

          <div className="flex shrink-0 items-center justify-end">
            <button
              ref={closeButtonRef}
              type="button"
              data-testid="map-dialog-close-btn"
              onClick={onDismiss}
              aria-label="Đóng bản đồ"
              className="inline-flex h-12 shrink-0 items-center gap-2 rounded-full border border-slate-200/90 bg-slate-50/90 px-5 text-sm font-bold text-slate-800 shadow-[0_1px_3px_rgba(15,23,42,0.06)] transition hover:border-rose-200 hover:bg-rose-50 hover:text-rose-700 active:scale-95 cursor-pointer"
              title="Đóng bản đồ"
            >
              <svg
                viewBox="0 0 24 24"
                aria-hidden="true"
                className="size-4.5 shrink-0"
                fill="none"
                stroke="currentColor"
                strokeWidth="2.5"
                strokeLinecap="round"
                strokeLinejoin="round"
              >
                <path d="M18 6 6 18" />
                <path d="m6 6 12 12" />
              </svg>
              <span>Đóng</span>
            </button>
          </div>
        </div>

        {/* HÀNG 2: DẢI CHIP GỌN TRÊN NỀN TRẮNG GỒM QUANH TRƯỜNG, KỊP GIỜ LÀM, LỌC NHANH & CÁC NHÓM NGÀNH */}
        <div
          onWheel={(e) => {
            if (Math.abs(e.deltaY) > Math.abs(e.deltaX)) {
              e.currentTarget.scrollLeft += e.deltaY
            }
          }}
          className="no-scrollbar mt-2.5 flex items-center gap-2 overflow-x-auto pb-0.5"
        >
          <button
            type="button"
            data-testid="map-chip-gps"
            disabled={Boolean(mapUi?.locatingOrigin)}
            aria-pressed={mapUi?.geoMode === "Radius" && mapUi.originKind === "gps"}
            onClick={() => {
              setSearchDropdownOpen(false)
              setCampusPopoverOpen(false)
              explorerRef.current?.triggerGps()
            }}
            className={`inline-flex h-8.5 shrink-0 items-center gap-1.5 rounded-full border px-3.5 text-xs font-extrabold transition cursor-pointer disabled:opacity-75 ${
              mapUi?.geoMode === "Radius" && mapUi.originKind === "gps"
                ? "border-teal-600 bg-gradient-to-r from-teal-600 to-[#1847c6] text-white shadow-[0_4px_14px_-4px_rgba(13,148,136,0.55)]"
                : "border-teal-500/50 bg-gradient-to-r from-teal-50 to-sky-50 text-teal-800 shadow-2xs hover:border-teal-600 hover:from-teal-100 hover:to-sky-100"
            }`}
          >
            <svg
              viewBox="0 0 24 24"
              aria-hidden="true"
              className={`size-3.5 shrink-0 ${mapUi?.locatingOrigin ? "animate-spin" : ""}`}
              fill="none"
              stroke="currentColor"
              strokeWidth="2.3"
              strokeLinecap="round"
              strokeLinejoin="round"
            >
              <circle cx="12" cy="12" r="3" />
              <path d="M12 2v3" />
              <path d="M12 19v3" />
              <path d="M2 12h3" />
              <path d="M19 12h3" />
              <circle cx="12" cy="12" r="7" />
            </svg>
            <span>{mapUi?.locatingOrigin ? "Đang định vị…" : "Vị trí hiện tại"}</span>
          </button>

          <div ref={campusWrapRef} className="shrink-0">
            <button
              type="button"
              data-testid="map-chip-campus"
              onClick={() => {
                setSearchDropdownOpen(false)
                setCampusPopoverOpen((v) => !v)
              }}
              className={`inline-flex h-8.5 items-center gap-1 rounded-full border px-3.5 text-xs font-bold transition cursor-pointer ${
                mapUi?.geoMode === "Radius" && (mapUi.originKind === "campus" || mapUi.originKind === "home")
                  ? "border-[#1847c6] bg-[#1847c6] text-white"
                  : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6] hover:text-[#1847c6]"
              }`}
            >
              <span>🏫 Quanh trường ▾</span>
            </button>

            {campusPopoverOpen && (
              <div className="absolute left-4 top-[calc(100%+6px)] z-50 w-[330px] max-w-[calc(100vw-32px)] rounded-2xl border border-slate-200 bg-white p-3 shadow-2xl text-xs">
                <div className="px-1.5 pb-1.5 text-[10.5px] font-extrabold uppercase tracking-wider text-slate-400">
                  Chọn trường đại học
                </div>
                <div className="max-h-48 space-y-0.5 overflow-y-auto">
                  {(mapUi?.campuses ?? []).map((c) => (
                    <button
                      key={c.code}
                      type="button"
                      onClick={() => {
                        explorerRef.current?.selectCampus(c.code, mapUi?.radiusKm || 3)
                        setCampusPopoverOpen(false)
                      }}
                      className={`flex w-full items-center justify-between gap-2 rounded-xl px-2.5 py-2 text-left transition cursor-pointer ${
                        mapUi?.geoMode === "Radius" && mapUi.originKind === "campus" && mapUi.selectedCampusCode === c.code
                          ? "bg-[#eef4ff] text-[#1847c6]"
                          : "hover:bg-slate-50 text-slate-800"
                      }`}
                    >
                      <div className="min-w-0">
                        <div className="truncate font-bold">{c.shortLabel}</div>
                        <div className="truncate text-[10.5px] text-slate-500">{c.address}</div>
                      </div>
                      <span className="shrink-0 rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-bold text-slate-600">
                        {mapUi?.radiusKm || 3} km
                      </span>
                    </button>
                  ))}
                </div>

                <div className="mt-2.5 space-y-2 border-t border-slate-100 pt-2.5">
                  <button
                    type="button"
                    onClick={() => {
                      setCampusPopoverOpen(false)
                      explorerRef.current?.startPickHomeOnMap()
                    }}
                    className="flex w-full items-center gap-2 rounded-xl border border-emerald-200 bg-emerald-50/70 px-3 py-2 text-left font-bold text-emerald-800 hover:bg-emerald-100/70 cursor-pointer"
                  >
                    <span>🏠</span>
                    <span>Chấm vị trí Nhà / Trọ trên bản đồ</span>
                  </button>
                  <form
                    onSubmit={(e) => {
                      e.preventDefault()
                      if (!homeDraft.trim()) return
                      setCampusPopoverOpen(false)
                      void explorerRef.current?.geocodeHomeAddress(homeDraft)
                    }}
                    className="flex items-center gap-1.5"
                  >
                    <input
                      type="text"
                      value={homeDraft}
                      onChange={(e) => setHomeDraft(e.target.value)}
                      placeholder="Hoặc nhập tên đường/khu trọ…"
                      className="h-8 flex-1 rounded-xl border border-slate-200 bg-slate-50 px-2.5 text-[11px] outline-none focus:border-[#1847c6] focus:bg-white"
                    />
                    <button
                      type="submit"
                      className="h-8 rounded-xl bg-slate-800 px-3 text-[11px] font-bold text-white hover:bg-slate-700 cursor-pointer"
                    >
                      Tìm
                    </button>
                  </form>
                </div>
              </div>
            )}
          </div>

          <button
            type="button"
            data-testid="journey-planner-toggle"
            aria-expanded={Boolean(mapUi?.journeyOpen)}
            onClick={() => {
              setSearchDropdownOpen(false)
              setCampusPopoverOpen(false)
              explorerRef.current?.toggleJourney()
            }}
            className={`inline-flex h-8.5 shrink-0 items-center gap-1 rounded-full border px-3.5 text-xs font-bold transition cursor-pointer ${
              mapUi?.journeyOpen || mapUi?.journeyActive
                ? "border-[#1847c6] bg-[#1847c6] text-white"
                : "border-[#1847c6]/30 bg-[#eef4ff]/60 text-[#1847c6] hover:bg-[#eef4ff]"
            }`}
          >
            <span>⏱</span>
            <span>
              {mapUi?.journeyActive && !mapUi.journeyIsStale
                ? `${mapUi.journeySafeCount} kịp giờ${mapUi.journeyShortCount > 0 ? ` · ${mapUi.journeyShortCount} sát` : ""}`
                : "Kịp giờ làm?"}
            </span>
          </button>

          <span className="mx-0.5 h-5 w-px shrink-0 bg-slate-200" aria-hidden="true" />

          <CustomSelectDropdown
            ariaLabel="Chọn mức lương"
            value={pay}
            options={payOptions}
            menuWidthClassName="w-48"
            onChange={(nextPay) => {
              setPay(nextPay)
              setPage(1)
            }}
            buttonClassName={`h-8.5 shrink-0 rounded-full border px-3 text-xs font-bold ${
              pay
                ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
            }`}
          />

          <CustomSelectDropdown
            ariaLabel="Chọn hình thức tuyển dụng"
            dataTestId="map-chip-job-kind-select"
            value={jobKind}
            options={chipJobKindOptions}
            menuWidthClassName="w-56"
            onChange={(nextKind) => {
              setJobKind(nextKind)
              setPage(1)
            }}
            buttonClassName={`h-8.5 shrink-0 rounded-full border px-3 text-xs font-bold ${
              jobKind
                ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
            }`}
          />

          <button
            type="button"
            aria-pressed={onlyUrgent}
            onClick={() => {
              setOnlyUrgent((v) => !v)
              setPage(1)
            }}
            className={`h-8.5 shrink-0 rounded-full border px-3.5 text-xs font-bold transition cursor-pointer ${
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
            className={`h-8.5 shrink-0 rounded-full border px-3.5 text-xs font-bold transition cursor-pointer ${
              onlyEvening
                ? "border-indigo-600 bg-indigo-600 text-white"
                : "border-slate-200 bg-white text-slate-700 hover:border-indigo-300"
            }`}
          >
            🌙 Ca tối
          </button>

          {categories.length > 0 && (
            <span className="mx-0.5 h-5 w-px shrink-0 bg-slate-200" aria-hidden="true" />
          )}

          {categories.map((c) => {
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
                className={`h-8.5 shrink-0 rounded-full border px-3.5 text-xs font-bold transition cursor-pointer ${
                  active
                    ? "border-[#1847c6] bg-[#1847c6] text-white"
                    : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6] hover:text-[#1847c6]"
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
              className="h-8.5 shrink-0 rounded-full border border-slate-200 bg-slate-50 px-3 text-xs font-bold text-slate-600 hover:text-slate-900 cursor-pointer"
            >
              × Xóa lọc
            </button>
          )}
        </div>
      </header>

      {/* PHẦN BẢN ĐỒ PHỦ TRỌN KHÔNG GIAN BÊN DƯỚI HEADER TRẮNG + PILL PHẠM VI + BOTTOM SHEET */}
      <div className="relative min-h-0 flex-1 overflow-hidden bg-slate-100">
        {mapUi?.locatingOrigin && (
          <div
            data-testid="map-gps-loading-pill"
            role="status"
            aria-live="polite"
            className="pointer-events-none absolute left-1/2 top-3 z-35 -translate-x-1/2 inline-flex items-center gap-2.5 rounded-full border border-[#1847c6]/25 bg-white/95 px-4 py-2 text-xs font-bold text-slate-800 shadow-[0_8px_28px_-8px_rgba(24,71,198,0.35)] backdrop-blur-md"
          >
            <span className="relative flex size-2.5 shrink-0">
              <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-[#1847c6] opacity-75" />
              <span className="relative inline-flex size-2.5 rounded-full bg-[#1847c6]" />
            </span>
            <span>Đang lấy vị trí GPS</span>
            <span className="inline-flex items-center gap-0.5 text-[#1847c6]" aria-hidden="true">
              <span className="size-1 rounded-full bg-current animate-bounce [animation-delay:-0.3s]" />
              <span className="size-1 rounded-full bg-current animate-bounce [animation-delay:-0.15s]" />
              <span className="size-1 rounded-full bg-current animate-bounce" />
            </span>
          </div>
        )}

        <JobMapExplorer
          layout="fullscreen"
          heightClassName="h-full"
          topOverlayInsetClassName={hasCustomScope ? "top-14" : "top-3"}
          bottomInsetClassName="bottom-[76px]"
          explorerRef={explorerRef}
          onFullscreenUiState={handleFullscreenUiState}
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

        {/* PILL PHẠM VI NỔI GÓC TRÊN TRÁI: KHI ĐANG LỌC KHUNG BẢN ĐỒ -> NÚT "XEM TOÀN BẢN ĐỒ"; KHI LỌC BÁN KÍNH/KHU VỰC -> PILL KÈM × */}
        {hasCustomScope && mapUi && (
          mapUi.geoMode === "Viewport" ? (
            <button
              type="button"
              data-testid="map-reset-viewport-btn"
              onClick={() => explorerRef.current?.resetScope()}
              title="Quay lại toàn vùng đã chọn"
              className="absolute left-3.5 top-3 z-30 inline-flex items-center gap-1.5 rounded-full border border-slate-700/80 bg-slate-900/92 px-3.5 py-2 text-xs font-bold text-white shadow-lg backdrop-blur-md transition hover:bg-slate-800 active:scale-95 cursor-pointer"
            >
              <span>Xem toàn bản đồ</span>
            </button>
          ) : (
            <div className="absolute left-3.5 top-3 z-30 inline-flex flex-wrap items-center gap-2 rounded-full bg-slate-900/92 px-3 py-1.5 text-[11.5px] font-bold text-white shadow-lg backdrop-blur-md">
              <span>
                {mapUi.geoMode === "Radius" && mapUi.originKind === "gps"
                  ? "◎ "
                  : mapUi.geoMode === "Radius" && mapUi.originKind === "campus"
                    ? "🏫 "
                    : mapUi.geoMode === "Radius" && mapUi.originKind === "home"
                      ? "🏠 "
                      : "📍 "}
                {mapUi.appliedScopeLabel}
              </span>

              {mapUi.geoMode === "Radius" && (
                <div className="inline-flex rounded-full bg-white/15 p-0.5 text-[10.5px] font-extrabold">
                  {[3, 5, 7].map((km) => (
                    <button
                      key={km}
                      type="button"
                      onClick={() => explorerRef.current?.setRadiusKm(km)}
                      className={`rounded-full px-2 py-0.5 transition cursor-pointer ${
                        mapUi.radiusKm === km ? "bg-white text-[#1847c6]" : "text-slate-200 hover:text-white"
                      }`}
                    >
                      {km} km
                    </button>
                  ))}
                </div>
              )}

              <button
                type="button"
                aria-label="Bỏ phạm vi lọc hiện tại"
                onClick={() => explorerRef.current?.resetScope()}
                className="grid size-5 place-items-center rounded-full bg-white/20 text-xs font-extrabold hover:bg-white/35 cursor-pointer"
                title="Quay lại toàn tỉnh"
              >
                ×
              </button>
            </div>
          )
        )}

        {/* BOTTOM SHEET CĂN GIỮA 3 NẤC KÉO (0 -> 1 VIỆC -> 3 VIỆC) — DÙNG CHUNG CHO CẢ CỤM ĐA VIỆC! */}
        <section
          data-testid="map-dialog-bottom-sheet"
          data-snap={sheetSnap}
          aria-label="Danh sách việc làm trong khu vực bản đồ"
          style={{ height: `${currentSheetHeight}px` }}
          className={`absolute bottom-0 left-1/2 z-30 flex w-[calc(100%-24px)] max-w-[760px] -translate-x-1/2 flex-col rounded-t-[20px] border border-b-0 border-slate-200/90 bg-white shadow-[0_-6px_32px_-8px_rgba(15,23,42,0.22)] ${
            dragHeightPx !== null ? "transition-none" : "transition-[height] duration-300 ease-out"
          }`}
        >
          {/* Tay nắm kéo & tiêu đề căn giữa */}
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

            {activeMultiPin ? (
              <div className="flex flex-wrap items-center justify-center gap-2 pr-14">
                <p data-testid="dialog-list-count" className="text-center text-sm font-extrabold text-slate-900">
                  📍 {activeMultiPin.jobCount} việc tại{" "}
                  {formatJobLocation(activeMultiPin.items[0]?.address || "").split(",")[0]}
                </p>
                <button
                  type="button"
                  onClick={(e) => {
                    e.stopPropagation()
                    explorerRef.current?.clearSelectedPin()
                  }}
                  className="rounded-full border border-[#1847c6]/30 bg-[#eef4ff] px-2.5 py-0.5 text-[11px] font-extrabold text-[#1847c6] hover:bg-[#dfeaff] cursor-pointer"
                >
                  ← Xem tất cả ({totalCount})
                </button>
              </div>
            ) : (
              <p data-testid="dialog-list-count" className="text-center text-sm font-extrabold text-slate-900">
                {zoomRequired ? "Phóng to bản đồ để tìm việc" : `${totalCount} việc làm trong khu vực này`}
                {remoteJobCount > 0 && (
                  <span className="ml-2 inline-flex items-center rounded-full bg-emerald-50 px-2 py-0.5 text-[10px] font-bold text-emerald-700 align-middle">
                    +{remoteJobCount} Online
                  </span>
                )}
              </p>
            )}

            {/* Nút điều khiển nấc tinh tế ở góc phải */}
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
              {/* Dải sắp xếp & lọc ca đạt mốc gọn gàng */}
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
                        Chỉ hiện ca kịp mốc bắt buộc
                      </label>
                    )}
                  </div>
                  {!activeMultiPin && (
                    <div className="flex items-center gap-1.5">
                      <span className="text-[11px] text-slate-400">Sắp xếp:</span>
                      <CustomSelectDropdown
                        ariaLabel="Sắp xếp kết quả"
                        value={sortBy}
                        options={sortOptions}
                        align="right"
                        menuWidthClassName="w-40"
                        onChange={(nextSort) => {
                          setSortBy(nextSort as "createdAt" | "salary")
                          setPage(1)
                        }}
                        buttonClassName="h-7 rounded-lg border border-slate-200 bg-white px-2 text-[11px] font-semibold text-slate-700 hover:border-slate-300"
                      />
                    </div>
                  )}
                </div>
              )}

              {/* Danh sách thanh ngang xếp dọc để cuộn */}
              <div className="min-h-0 flex-1 space-y-3 overflow-y-auto px-4 pt-1 pb-4">
                {displayedItems.length === 0 ? (
                  <div className="rounded-2xl border border-dashed border-slate-200 bg-slate-50/60 py-10 text-center text-xs text-slate-500">
                    {zoomRequired ? "Chọn vùng nhỏ hơn để xem việc làm." : "Chưa có việc làm còn chỗ khớp với điều kiện đang chọn trong vùng này."}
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

              {/* Phân trang gọn (chỉ hiện ở nấc 2 khi có nhiều hơn 1 trang và không đang xem cụm ghim) */}
              {!activeMultiPin && sheetSnap === 2 && totalPages > 1 && (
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
              <div className="grid gap-1.5 font-bold text-slate-700">
                <span>Phường / Xã</span>
                <CustomSelectDropdown
                  ariaLabel="Chọn Phường/Xã"
                  value={districtCode}
                  options={districtOptions}
                  disabled={!provinceCode || provinceCode === "all"}
                  searchable
                  searchPlaceholder="Tìm phường / xã…"
                  menuWidthClassName="w-68"
                  onChange={(nextDistrict) => {
                    setDistrictCode(nextDistrict)
                    setLegacyDistrictCode("")
                    setLegacyDistrictName("")
                    setPage(1)
                  }}
                  buttonClassName="h-9.5 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-700 hover:border-[#1847c6]/60"
                />
              </div>

              <div className="grid gap-1.5 font-bold text-slate-700">
                <span>Hình thức tuyển dụng</span>
                <CustomSelectDropdown
                  ariaLabel="Chọn hình thức tuyển dụng"
                  value={jobKind}
                  options={jobKindOptions}
                  menuWidthClassName="w-68"
                  onChange={(nextKind) => {
                    setJobKind(nextKind)
                    setPage(1)
                  }}
                  buttonClassName="h-9.5 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-700 hover:border-[#1847c6]/60"
                />
              </div>

              {categories.length > 0 && (
                <div className="grid gap-1.5 font-bold text-slate-700">
                  <span>Ngành nghề</span>
                  <CustomSelectDropdown
                    ariaLabel="Chọn ngành nghề"
                    value={String(categoryId)}
                    options={categoryOptions}
                    searchable={categoryOptions.length > 8}
                    searchPlaceholder="Tìm ngành nghề…"
                    menuWidthClassName="w-68"
                    onChange={(nextCat) => {
                      setCategoryId(Number(nextCat))
                      setPage(1)
                    }}
                    buttonClassName="h-9.5 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-700 hover:border-[#1847c6]/60"
                  />
                </div>
              )}

              <div className="grid gap-1.5 font-bold text-slate-700">
                <span>Mức lương (theo giờ)</span>
                <CustomSelectDropdown
                  ariaLabel="Chọn mức lương theo giờ"
                  value={pay}
                  options={payOptions}
                  menuWidthClassName="w-68"
                  onChange={(nextPay) => {
                    setPay(nextPay)
                    setPage(1)
                  }}
                  buttonClassName="h-9.5 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-700 hover:border-[#1847c6]/60"
                />
              </div>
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
