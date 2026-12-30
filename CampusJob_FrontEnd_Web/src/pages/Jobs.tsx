import { useEffect, useMemo, useRef, useState } from "react"
import { navigate } from "../routing"
import {
  HomeStyleJobCard,
  JobQuickPreviewPopover,
  useJobQuickPreview,
} from "../components/HomeStyleJobCard"
import { JobCardInput } from "../components/JobCard"
import { JobSearchBox } from "../components/JobSearchBox"
import { hourly } from "../data"
import { getDistrictByCode, getProvinceByCode } from "../data/administrative"
import {
  categoriesApi,
  formatShiftSalaryVi,
  jobsApi,
  normalizeJobType,
  savedJobsApi,
  type CategoryDto,
  type JobSearchQuery,
  type JobSummaryDto,
  type MatchingJobDto,
  type SavedJobDto,
} from "../api"
import { actions, useStore } from "../store"
import { saveSearchKeyword } from "../utils/jobSearchHelper"
import { parseJourneyLink } from "../utils/journeyLink"
import {
  buildDiscoveryFilterFromUi,
  deriveTimeWindowFromLabels,
  type SearchJobDiscoveryResponse,
} from "../api/jobDiscovery"
import { JobMapExplorer, type AdminAreaSelectionChange, type JobMapExplorerHandle } from "../components/map/JobMapExplorer"
import type { EvaluateJourneyResponse, JourneyJobEvaluationDto } from "../api/journeys"
import { JourneyVerdictCard } from "../components/map/JourneyVerdictCard"

const PER = 6
const jobKinds = [
  ["", "Tất cả loại hình"],
  ["1", "Theo ca cụ thể"],
  ["2", "Part-time định kỳ"],
  ["3", "Dự án / Freelance"],
] as const

const pays = [
  ["low", "Dưới 25.000 VNĐ/giờ"],
  ["mid", "25.000 – 40.000 VNĐ/giờ"],
  ["high", "Trên 40.000 VNĐ/giờ"],
] as const

const fold = (s: string) =>
  s
    .normalize("NFD")
    .replace(/[̀-ͯ]/g, "")
    .replace(/đ/g, "d")
    .toLowerCase()

const QUICK_TAGS = ["Phục vụ", "Bán hàng", "Gia sư", "Nhập liệu", "Sự kiện"]

type JobsTabIconName = "briefcase" | "zap" | "flame" | "trend" | "heart"

function JobsTabIcon({
  name,
  active,
  className = "size-3.5 shrink-0",
}: {
  name: JobsTabIconName
  active?: boolean
  className?: string
}) {
  const filledZap = name === "zap" && active
  const filledHeart = name === "heart" && active
  return (
    <svg
      viewBox="0 0 24 24"
      className={className}
      fill={filledZap || filledHeart ? "currentColor" : "none"}
      stroke="currentColor"
      strokeWidth={filledZap ? 0 : 2}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {name === "briefcase" && (
        <>
          <rect x="2" y="7" width="20" height="14" rx="2" />
          <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
        </>
      )}
      {name === "zap" && (
        <path d="M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z" />
      )}
      {name === "flame" && (
        <path d="M8.5 14.5A2.5 2.5 0 0 0 11 12c0-1.38-.5-2-1-3-1.072-2.143-.224-4.054 2-6 .5 2.5 2 4.9 4 6.5 2 1.6 3 3.5 3 5.5a7 7 0 1 1-14 0c0-1.153.433-2.294 1-3a2.5 2.5 0 0 0 2.5 2.5z" />
      )}
      {name === "trend" && (
        <>
          <path d="M16 7h6v6" />
          <path d="m22 7-8.5 8.5-5-5L2 17" />
        </>
      )}
      {name === "heart" && (
        <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
      )}
    </svg>
  )
}

function shuffleArray<T>(array: T[]): T[] {
  const arr = [...array]
  for (let i = arr.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[arr[i], arr[j]] = [arr[j], arr[i]]
  }
  return arr
}

function FilterGroup({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <div role="group" aria-label={title} className="border-t border-rule/60 pt-4 first:border-0 first:pt-0">
      <p className="mb-2.5 text-[11px] font-extrabold uppercase tracking-[0.08em] text-ink-soft/85">
        {title}
      </p>
      <div className="space-y-1 text-[13px]">{children}</div>
    </div>
  )
}

function FilterCheck({
  on,
  onChange,
  label,
  right,
  radio,
}: {
  on: boolean
  onChange: () => void
  label: string
  right?: React.ReactNode
  radio?: boolean
}) {
  return (
    <label
      className={`group relative flex cursor-pointer items-center gap-2.5 rounded-xl px-2.5 py-2 transition-all duration-150 select-none ${
        on
          ? "bg-sky/75 text-brand font-semibold ring-1 ring-brand/15"
          : "text-slate-700 hover:bg-snow hover:text-navy"
      }`}
    >
      <input
        type={radio ? "radio" : "checkbox"}
        checked={on}
        onChange={onChange}
        className="sr-only"
      />
      {radio ? (
        <span
          aria-hidden="true"
          className={`grid size-4 shrink-0 place-items-center rounded-full border-2 transition-colors ${
            on
              ? "border-brand bg-brand"
              : "border-slate-300 bg-white group-hover:border-brand/60"
          }`}
        >
          {on && <span className="size-1.5 rounded-full bg-white" />}
        </span>
      ) : (
        <span
          aria-hidden="true"
          className={`grid size-4 shrink-0 place-items-center rounded-[5px] border-2 transition-colors ${
            on
              ? "border-brand bg-brand text-white"
              : "border-slate-300 bg-white group-hover:border-brand/60"
          }`}
        >
          {on && (
            <svg viewBox="0 0 24 24" className="size-2.5" fill="none" stroke="currentColor" strokeWidth="3.5" strokeLinecap="round" strokeLinejoin="round">
              <path d="M20 6 9 17l-5-5" />
            </svg>
          )}
        </span>
      )}
      <span className="min-w-0 flex-1 leading-snug">{label}</span>
      {right}
    </label>
  )
}

export default function Jobs({ params }: { params: URLSearchParams }) {
  const [initialJourney, setInitialJourney] = useState(() => parseJourneyLink(params))
  const mapExplorerRef = useRef<JobMapExplorerHandle | null>(null)
  const mapSectionRef = useRef<HTMLDivElement>(null)
  // Vào từ nút "Xem đường đi" thì đưa bản đồ vào tầm nhìn, sau khi trang đã cuộn về đầu.
  useEffect(() => {
    if (!initialJourney) return
    const timer = window.setTimeout(() => mapSectionRef.current?.scrollIntoView({ block: "start" }), 100)
    return () => window.clearTimeout(timer)
  }, [initialJourney])
  const { user, saved, removedSavedIds = [] } = useStore()
  const userKey = user?.id || user?.email || "guest"

  const initialTab =
    params.get("tab") === "matching"
      ? "matching"
      : params.get("urgent") === "1" || params.get("urgent") === "true"
        ? "urgent"
        : params.get("tab") === "featured"
          ? "featured"
          : params.get("tab") === "saved"
            ? "saved"
            : "all"

  const parseMinScoreParam = (sp: URLSearchParams): number | null => {
    const raw = sp.get("minScore")
    if (!raw) return null
    const num = Number(raw)
    return Number.isFinite(num) && num > 0 && num <= 100 ? num : null
  }

  const parseAlertJobsParam = (sp: URLSearchParams): number[] => {
    const raw = sp.get("alertJobs")
    if (!raw) return []
    return raw
      .split(",")
      .map((s) => Number(s.trim()))
      .filter((n) => Number.isFinite(n) && n > 0)
  }

  const initialQ = params.get("q") ?? ""
  const [activeTab, setActiveTab] = useState<"all" | "urgent" | "featured" | "matching" | "saved">(initialTab)
  const [minMatchScore, setMinMatchScore] = useState<number | null>(() => parseMinScoreParam(params))
  const [alertJobIds, setAlertJobIds] = useState<number[]>(() => parseAlertJobsParam(params))
  const [q, setQ] = useState(initialQ)
  const [debouncedQ, setDebouncedQ] = useState(initialQ)
  const [provinceCode, setProvinceCode] = useState(
    params.get("province") ?? ""
  )
  const [districtCode, setDistrictCode] = useState(params.get("ward") ?? params.get("district") ?? "")
  const [legacyDistrictCode, setLegacyDistrictCode] = useState(params.get("legacyDistrict") ?? "")
  const [legacyDistrictName, setLegacyDistrictName] = useState(params.get("legacyDistrictName") ?? "")
  const parseCatParams = (sp: URLSearchParams) => {
    const rawIds = sp.get("categories") ?? sp.get("categoryIds") ?? sp.get("category") ?? sp.get("categoryId")
    const rawCatName = sp.get("cat") ?? ""
    const ids: number[] = []
    const names: string[] = []

    if (rawIds) {
      for (const p of rawIds.split(",")) {
        const num = Number(p.trim())
        if (!isNaN(num) && num > 0) {
          if (!ids.includes(num)) ids.push(num)
        } else if (p.trim() && !names.includes(p.trim())) {
          names.push(p.trim())
        }
      }
    }
    if (rawCatName) {
      for (const p of rawCatName.split(",")) {
        if (p.trim() && !names.includes(p.trim())) names.push(p.trim())
      }
    }
    return { ids, names }
  }

  const initialCats = parseCatParams(params)
  const [selectedCatIds, setSelectedCatIds] = useState<number[]>(initialCats.ids)
  const [pendingCatNames, setPendingCatNames] = useState<string[]>(initialCats.names)
  const [onlyUrgent, setOnlyUrgent] = useState<boolean>(initialTab === "urgent")
  const [pay, setPay] = useState("")
  const [ts, setTs] = useState<string[]>(() =>
    params.get("time") === "evening" ? ["Buổi tối"] : []
  )
  const [sh, setSh] = useState<string[]>([])
  const [sort, setSort] = useState(initialTab === "matching" ? "match" : "new")
  const [jobKind, setJobKind] = useState("")
  const [remoteFilter, setRemoteFilter] = useState("")
  const [viewMode, setViewMode] = useState<"list" | "map">(() =>
    params.get("view") === "map" ? "map" : "list"
  )
  const [hoveredMapJobId, setHoveredMapJobId] = useState<number | null>(null)
  const [mapAppliedScopeLabel, setMapAppliedScopeLabel] = useState<string>("")
  const [page, setPage] = useState(1)
  const [more, setMore] = useState(false)
  const [mobileFilterOpen, setMobileFilterOpen] = useState(false)

  useEffect(() => {
    if (!mobileFilterOpen) return
    const prevOverflow = document.body.style.overflow
    document.body.style.overflow = "hidden"
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") setMobileFilterOpen(false)
    }
    window.addEventListener("keydown", handleKeyDown)
    return () => {
      document.body.style.overflow = prevOverflow
      window.removeEventListener("keydown", handleKeyDown)
    }
  }, [mobileFilterOpen])

  const [categoriesList, setCategoriesList] = useState<CategoryDto[]>([])
  const [jobItems, setJobItems] = useState<JobSummaryDto[]>([])
  const [matchingJobs, setMatchingJobs] = useState<MatchingJobDto[]>([])
  const [loadingMatching, setLoadingMatching] = useState(false)
  const [matchingError, setMatchingError] = useState("")
  const [matchingReloadKey, setMatchingReloadKey] = useState(0)
  const [urgentJobs, setUrgentJobs] = useState<JobSummaryDto[]>([])
  const [loadingUrgent, setLoadingUrgent] = useState(true)
  const [featuredJobs, setFeaturedJobs] = useState<JobSummaryDto[]>([])
  const [recommendedJobs, setRecommendedJobs] = useState<JobSummaryDto[]>([])
  const [savedJobs, setSavedJobs] = useState<SavedJobDto[]>([])
  const [loadingSaved, setLoadingSaved] = useState(false)
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const jobsQueryCacheRef = useRef(
    new Map<string, { items: JobSummaryDto[]; totalCount: number; totalPages: number }>()
  )

  // Tải danh sách việc làm đã lưu nếu đã đăng nhập
  useEffect(() => {
    let isMounted = true
    if (!user) {
      setSavedJobs([])
      return
    }
    setLoadingSaved(true)
    savedJobsApi
      .getMySavedJobs(1, 100)
      .then((res) => {
        if (isMounted && res?.items) {
          setSavedJobs(res.items)
        }
      })
      .catch((err) => {
        console.warn("Lỗi tải danh sách việc đã lưu:", err)
      })
      .finally(() => {
        if (isMounted) setLoadingSaved(false)
      })
    return () => {
      isMounted = false
    }
  }, [user?.id, saved.length])

  const {
    previewState,
    previewDetail,
    previewLoading,
    scheduleClosePreview,
    keepPreviewOpen,
    handleCardHoverStart,
  } = useJobQuickPreview()

  // Tải dữ liệu thật cho 3 khối: Tuyển gấp (Random), Nổi bật, Gợi ý
  useEffect(() => {
    let isMounted = true

    // 1. Tải danh sách TUYỂN GẤP thật và xáo trộn ngẫu nhiên (Random)
    setLoadingUrgent(true)
    jobsApi
      .getJobs({ urgent: true, pageSize: 20 })
      .then((res) => {
        if (!isMounted) return
        if (res?.items && res.items.length > 0) {
          setUrgentJobs(shuffleArray(res.items))
        } else {
          setUrgentJobs([])
        }
      })
      .catch((err) => console.warn("Lỗi tải tin tuyển gấp:", err))
      .finally(() => {
        if (isMounted) setLoadingUrgent(false)
      })

    // 2. Tải danh sách NỔI BẬT thật
    jobsApi
      .getFeaturedJobs(6)
      .then((res) => {
        if (!isMounted) return
        if (Array.isArray(res) && res.length > 0) {
          setFeaturedJobs(res)
        } else {
          jobsApi
            .getJobs({ sortBy: "salary", sortOrder: "desc", pageSize: 6 })
            .then((fb) => {
              if (isMounted && fb?.items) setFeaturedJobs(fb.items)
            })
            .catch(() => {})
        }
      })
      .catch((err) => console.warn("Lỗi tải tin nổi bật:", err))

    // 3. Tải danh sách GỢI Ý thật
    jobsApi
      .getJobs({ page: 1, pageSize: 6, sortBy: "createdAt", sortOrder: "desc" })
      .then((res) => {
        if (!isMounted) return
        if (res?.items) setRecommendedJobs(res.items)
      })
      .catch((err) => console.warn("Lỗi tải tin gợi ý:", err))

    return () => {
      isMounted = false
    }
  }, [])

  // Lưu từ khóa tìm kiếm khi có thay đổi URL
  useEffect(() => {
    const urlQuery = params.get("q")?.trim()
    if (urlQuery) {
      saveSearchKeyword(urlQuery, userKey)
    }
  }, [params, userKey])

  // Debounce từ khóa
  useEffect(() => {
    if (!q.trim()) {
      setDebouncedQ("")
      return
    }
    const timer = window.setTimeout(() => {
      setDebouncedQ(q)
    }, 250)
    return () => window.clearTimeout(timer)
  }, [q])

  // Đồng bộ khi URL params thay đổi
  useEffect(() => {
    const t =
      params.get("tab") === "matching"
        ? "matching"
        : params.get("urgent") === "1" || params.get("urgent") === "true"
          ? "urgent"
          : params.get("tab") === "featured"
            ? "featured"
            : params.get("tab") === "saved"
              ? "saved"
              : "all"
    setActiveTab(t)
    setOnlyUrgent(t === "urgent")
    setTs(params.get("time") === "evening" ? ["Buổi tối"] : [])
    if (t === "matching") setSort("match")
    setMinMatchScore(parseMinScoreParam(params))
    setAlertJobIds(parseAlertJobsParam(params))
    if (params.has("view")) {
      setViewMode(params.get("view") === "map" ? "map" : "list")
    }

    const paramQ = params.get("q") ?? ""
    if (paramQ !== q) {
      setQ(paramQ)
      setDebouncedQ(paramQ)
      setPage(1)
    }

    if (params.has("province") || params.has("district") || params.has("ward") || params.has("legacyDistrict")) {
      const nextProv = params.get("province") ?? ""
      const nextDist = params.get("ward") ?? params.get("district") ?? ""
      const nextLeg = params.get("legacyDistrict") ?? ""
      const nextLegName = params.get("legacyDistrictName") ?? ""
      setProvinceCode(nextProv)
      setDistrictCode(nextDist)
      setLegacyDistrictCode(nextLeg)
      setLegacyDistrictName(nextLegName)
      setPage(1)
    }

    const parsed = parseCatParams(params)
    if (parsed.ids.length > 0 || parsed.names.length > 0) {
      if (parsed.names.length > 0) {
        setPendingCatNames(parsed.names)
      }
      if (parsed.ids.length > 0) {
        setSelectedCatIds(parsed.ids)
      }
      setPage(1)
    }
  }, [params.toString()])

  // Tải danh mục ngành nghề từ backend
  useEffect(() => {
    let isMounted = true
    categoriesApi
      .getCategories()
      .then((data) => {
        if (isMounted && data && data.length > 0) {
          setCategoriesList(data)
          const parsed = parseCatParams(params)
          const matchedIds = [...parsed.ids]
          for (const name of parsed.names) {
            const found = data.find(
              (c) =>
                c.name.toLowerCase() === name.toLowerCase() ||
                c.name.toLowerCase().includes(name.toLowerCase()) ||
                name.toLowerCase().includes(c.name.toLowerCase())
            )
            if (found && !matchedIds.includes(found.id)) {
              matchedIds.push(found.id)
            }
          }
          if (matchedIds.length > 0) {
            setSelectedCatIds(matchedIds)
            if (matchedIds.some((id) => data.findIndex((c) => c.id === id) >= 6)) {
              setMore(true)
            }
          }
        }
      })
      .catch(() => {})
    return () => {
      isMounted = false
    }
  }, [params.toString()])

  // Map tên danh mục đang chờ sang ID khi categoriesList sẵn sàng
  useEffect(() => {
    if (pendingCatNames.length > 0 && categoriesList.length > 0) {
      const addedIds: number[] = []
      for (const name of pendingCatNames) {
        const found = categoriesList.find(
          (c) =>
            c.name.toLowerCase() === name.toLowerCase() ||
            c.name.toLowerCase().includes(name.toLowerCase()) ||
            name.toLowerCase().includes(c.name.toLowerCase())
        )
        if (found && !selectedCatIds.includes(found.id) && !addedIds.includes(found.id)) {
          addedIds.push(found.id)
        }
      }
      if (addedIds.length > 0) {
        setSelectedCatIds((prev) => Array.from(new Set([...prev, ...addedIds])))
        setPendingCatNames([])
        if (addedIds.some((id) => categoriesList.findIndex((c) => c.id === id) >= 6)) {
          setMore(true)
        }
      }
    }
  }, [pendingCatNames, categoriesList, selectedCatIds])

  // Tải danh sách AI Matching nếu đăng nhập với vai trò seeker
  useEffect(() => {
    let isMounted = true
    if (!user || (user.role && user.role !== "seeker")) {
      setMatchingJobs([])
      setLoadingMatching(false)
      setMatchingError("")
      return
    }

    setLoadingMatching(true)
    setMatchingError("")

    jobsApi
      .getMatchingJobs(50)
      .then((data) => {
        if (isMounted && Array.isArray(data)) {
          setMatchingJobs(data)
        }
      })
      .catch((err) => {
        if (!isMounted) return
        console.warn("Không thể tải danh sách AI Matching:", err)
        setMatchingError("Không thể tải danh sách việc làm gợi ý phù hợp. Vui lòng thử lại.")
      })
      .finally(() => {
        if (isMounted) setLoadingMatching(false)
      })

    return () => {
      isMounted = false
    }
  }, [user?.id, user?.role, matchingReloadKey])

  // Map tra cứu AI Matching theo jobId
  const matchingMap = useMemo(() => {
    const map = new Map<number, MatchingJobDto>()
    for (const m of matchingJobs) {
      map.set(Number(m.jobId), m)
    }
    return map
  }, [matchingJobs])

  // Kết quả đánh giá hành trình 1 chặng (Mốc 3) — chỉ giữ trong bộ nhớ phiên xem, không ghi vào URL
  const [journeyEvaluation, setJourneyEvaluation] = useState<EvaluateJourneyResponse | null>(null)
  const journeyEvaluationMap = useMemo(() => {
    const map = new Map<number, JourneyJobEvaluationDto>()
    for (const item of journeyEvaluation?.results ?? []) {
      map.set(item.jobId, item)
    }
    return map
  }, [journeyEvaluation])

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

  const matchesLocationFilter = (address?: string | null) => {
    if (!selectedProvinceName && !selectedDistrictName) return true
    const addr = fold(address || "")
    if (!addr) return false
    if (selectedProvinceName) {
      const prov = fold(selectedProvinceName)
      const matchedProv =
        addr.includes(prov) ||
        (prov === "ho chi minh" &&
          (addr.includes("tp hcm") || addr.includes("tp.hcm") || addr.includes("tphcm") || addr.includes("sai gon")))
      if (!matchedProv) return false
    }
    if (selectedDistrictName) {
      const dist = fold(selectedDistrictName)
      const matchedDist =
        addr.includes(dist) ||
        ((dist.includes("-") || dist.includes("/")) &&
          dist
            .split(/[-/]/)
            .map((p) => p.trim())
            .some((p) => p.length >= 3 && addr.includes(p)))
      if (!matchedDist) return false
    }
    return true
  }

  const isPublicDiscoveryTab = activeTab === "all" || activeTab === "urgent" || activeTab === "featured"
  const isMapActive = isPublicDiscoveryTab && viewMode === "map"

  // Đổi Danh sách/Bản đồ tại chỗ: ghi vào đường dẫn để tải lại trang vẫn đúng kiểu xem.
  const changeViewMode = (mode: "list" | "map") => {
    setViewMode(mode)
    const url = new URL(window.location.href)
    if (mode === "map") url.searchParams.set("view", "map")
    else for (const key of ["view", "journeyJob", "journeyShift"]) url.searchParams.delete(key)
    if (url.href !== window.location.href) window.history.replaceState(window.history.state, "", url)
  }

  // Đường dẫn "Xem đường đi" chỉ dùng cho lần mở bản đồ đầu tiên.
  useEffect(() => {
    if (!isMapActive) setInitialJourney(null)
  }, [isMapActive])

  const mapDiscoveryFilters = useMemo(
    () =>
      buildDiscoveryFilterFromUi({
        keyword: debouncedQ,
        provinceCode,
        provinceName: selectedProvinceName,
        districtCode,
        districtName: selectedDistrictName,
        legacyDistrictCode,
        legacyDistrictName,
        selectedCatIds,
        onlyUrgent: onlyUrgent || activeTab === "urgent",
        pay,
        jobKind,
        timeSlots: ts,
      }),
    [
      debouncedQ,
      provinceCode,
      selectedProvinceName,
      districtCode,
      selectedDistrictName,
      legacyDistrictCode,
      legacyDistrictName,
      selectedCatIds,
      onlyUrgent,
      activeTab,
      pay,
      jobKind,
      ts,
    ],
  )

  const mapSortBy = useMemo(() => {
    if (sort === "pay") return "salary"
    if (activeTab === "featured") return "featured"
    return "createdAt"
  }, [sort, activeTab])

  const handleMapDiscoverySnapshot = (res: SearchJobDiscoveryResponse | null) => {
    if (!res) {
      setJobItems([])
      setTotalCount(0)
      setTotalPages(1)
      setMapAppliedScopeLabel("Cần phóng to bản đồ")
      setLoading(false)
      return
    }
    const nextTotalPages = Math.max(1, res.listPage.totalPages || Math.ceil(res.listPage.totalCount / PER))
    setTotalCount(res.listPage.totalCount)
    setTotalPages(nextTotalPages)
    setMapAppliedScopeLabel(res.appliedScope.scopeLabel)
    // P2-4: Nếu tập kết quả vừa co lại làm trang hiện tại rỗng (vd: đang ở trang 2 nhưng giờ chỉ còn 1 trang),
    // tự động kéo về trang hợp lệ cuối cùng thay vì hiển thị màn hình rỗng mất nút Trang trước.
    if (res.listPage.items.length === 0 && res.listPage.totalCount > 0 && page > nextTotalPages) {
      setPage(nextTotalPages)
      return
    }
    setJobItems(res.listPage.items)
    setLoading(false)
  }

  useEffect(() => {
    jobsQueryCacheRef.current.clear()
  }, [user?.id, saved.length, removedSavedIds.length])

  // Tải danh sách việc làm chính (chế độ Danh sách thường; ở chế độ Bản đồ do JobMapExplorer đồng bộ 1 nguồn duy nhất)
  useEffect(() => {
    if (activeTab === "matching" || activeTab === "saved" || isMapActive) {
      if (!isMapActive) setLoading(false)
      return
    }

    let isMounted = true

    const isFeaturedTab = activeTab === "featured"
    const isUrgentTab = onlyUrgent || activeTab === "urgent"
    const scheduleWindow = deriveTimeWindowFromLabels(ts)

    const query: JobSearchQuery = {
      jobType: jobKind ? Number(jobKind) : undefined,
      isRemote: remoteFilter ? remoteFilter === "remote" : undefined,
      keyword: debouncedQ.trim() || undefined,
      provinceCode: provinceCode === "all" ? undefined : provinceCode || undefined,
      districtCode: legacyDistrictCode ? undefined : districtCode || undefined,
      wardCode: legacyDistrictCode ? undefined : districtCode || undefined,
      legacyDistrictCode: legacyDistrictCode || undefined,
      legacyDistrictName: legacyDistrictName || undefined,
      provinceName: selectedProvinceName || undefined,
      districtName: legacyDistrictCode ? undefined : selectedDistrictName || undefined,
      categoryId: selectedCatIds.length === 1 ? selectedCatIds[0] : undefined,
      categoryIds: selectedCatIds.length > 0 ? selectedCatIds : undefined,
      categories: selectedCatIds.length > 0 ? selectedCatIds.join(",") : undefined,
      minSalary: pay === "mid" ? 25000 : pay === "high" ? 40000 : undefined,
      maxSalary: pay === "low" ? 25000 : pay === "mid" ? 40000 : undefined,
      startTime: scheduleWindow.startTime,
      endTime: scheduleWindow.endTime,
      urgent: isUrgentTab ? true : undefined,
      sortBy: isFeaturedTab || sort === "pay" ? "salary" : "createdAt",
      sortOrder: "desc",
      page,
      pageSize: PER,
    }

    const cacheKey = `${user?.id ?? "guest"}:${JSON.stringify(query)}`
    const cached = jobsQueryCacheRef.current.get(cacheKey)
    if (cached) {
      setJobItems(cached.items)
      setTotalCount(cached.totalCount)
      setTotalPages(cached.totalPages)
      setLoading(false)
    } else {
      setLoading(true)
    }

    jobsApi
      .getJobs(query)
      .then((res) => {
        if (!isMounted) return
        if (res && res.items) {
          // Backend đã tự động lọc các tin còn ít nhất 1 ca trống (availableShiftsCount > 0) trước khi phân trang
          const openJobs = res.items.filter((j) => (j.availableShiftsCount ?? 1) > 0)
          const sortedItems = [...openJobs].sort((a, b) => {
            if (a.urgent !== b.urgent) return a.urgent ? -1 : 1
            return 0
          })
          const nextTotalCount = res.totalCount ?? openJobs.length
          const nextTotalPages = Math.max(1, res.totalPages || Math.ceil(nextTotalCount / PER))
          if (sortedItems.length === 0 && nextTotalCount > 0 && page > nextTotalPages) {
            setTotalCount(nextTotalCount)
            setTotalPages(nextTotalPages)
            setPage(nextTotalPages)
            return
          }
          jobsQueryCacheRef.current.set(cacheKey, {
            items: sortedItems,
            totalCount: nextTotalCount,
            totalPages: nextTotalPages,
          })
          setJobItems(sortedItems)
          setTotalCount(nextTotalCount)
          setTotalPages(nextTotalPages)
        }
      })
      .catch((err) => {
        console.warn("API getJobs failed:", err)
        if (!isMounted || cached) return
        setJobItems([])
        setTotalCount(0)
        setTotalPages(1)
      })
      .finally(() => {
        if (isMounted) setLoading(false)
      })

    return () => {
      isMounted = false
    }
  }, [
    debouncedQ,
    provinceCode,
    districtCode,
    legacyDistrictCode,
    legacyDistrictName,
    selectedCatIds,
    onlyUrgent,
    activeTab,
    pay,
    jobKind,
    remoteFilter,
    ts,
    sort,
    page,
    isMapActive,
  ])

  // Xử lý chuyển tab và đồng bộ ?tab= trên hash URL
  const switchTab = (nextTab: "all" | "urgent" | "featured" | "matching" | "saved") => {
    setActiveTab(nextTab)
    setPage(1)
    if (nextTab === "urgent") {
      setOnlyUrgent(true)
      if (sort === "match") setSort("new")
    } else if (nextTab === "featured") {
      setOnlyUrgent(false)
      setSort("pay")
    } else if (nextTab === "matching") {
      setOnlyUrgent(false)
      setSort("match")
    } else {
      setOnlyUrgent(false)
      if (sort === "match") setSort("new")
    }

    const url = new URL(window.location.href)
    const nextParams = url.searchParams
    if (nextTab === "all") {
      nextParams.delete("tab")
      nextParams.delete("urgent")
    } else {
      nextParams.set("tab", nextTab)
      if (nextTab !== "urgent") nextParams.delete("urgent")
    }
    if (url.href !== window.location.href) {
      window.history.replaceState(window.history.state, "", url)
    }
  }

  // Toggle danh mục ngành nghề (chọn nhiều ngành nghề)
  const toggleCategory = (cat: CategoryDto) => {
    setSelectedCatIds((prev) =>
      prev.includes(cat.id) ? prev.filter((id) => id !== cat.id) : [...prev, cat.id]
    )
    setPage(1)
  }

  // Toggle mảng chuỗi
  const toggle = (arr: string[], set: (v: string[]) => void, v: string) => {
    set(arr.includes(v) ? arr.filter((x) => x !== v) : [...arr, v])
    setPage(1)
  }

  // Reset bộ lọc (Đặt lại / Xóa tất cả)
  const clear = () => {
    setQ("")
    setDebouncedQ("")
    setProvinceCode("")
    setDistrictCode("")
    setLegacyDistrictCode("")
    setLegacyDistrictName("")
    setSelectedCatIds([])
    setOnlyUrgent(false)
    if (activeTab === "urgent") setActiveTab("all")
    setPay("")
    setJobKind("")
    setRemoteFilter("")
    setTs([])
    setSh([])
    setPage(1)
  }

  // Submit tìm kiếm từ form
  const handleSearchSubmit = (e?: React.FormEvent) => {
    if (e) e.preventDefault()
    setDebouncedQ(q)
    setPage(1)
    if (q.trim()) {
      saveSearchKeyword(q.trim(), userKey)
    }
  }

  // Toggle lưu tin
  const handleToggleSave = (e: React.MouseEvent, id: number) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      navigate(`/login?next=job/${id}`)
      return
    }
    actions.toggleSave(id)
  }

  // Áp dụng chip gợi ý
  const applyQuickTag = (tagName: string) => {
    setQ(tagName)
    setDebouncedQ(tagName)
    setPage(1)
    saveSearchKeyword(tagName, userKey)
  }

  // Danh sách chip lọc đang áp dụng
  const chips: [string, () => void][] = [
    ...(onlyUrgent
      ? [
          [
            "Chỉ tin tuyển gấp",
            () => {
              setOnlyUrgent(false)
              if (activeTab === "urgent") setActiveTab("all")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : []),
    ...(q
      ? [
          [
            `Từ khóa: "${q}"`,
            () => {
              setQ("")
              setDebouncedQ("")
            },
          ] as [string, () => void],
        ]
      : []),
    ...(legacyDistrictCode
      ? [
          [
            `Khu vực (tên quen): ${legacyDistrictName || legacyDistrictCode}`,
            () => {
              setLegacyDistrictCode("")
              setLegacyDistrictName("")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : districtCode
        ? [
            [
              `Khu vực: ${getDistrictByCode(provinceCode, districtCode)?.name ?? districtCode}`,
              () => {
                setDistrictCode("")
                setPage(1)
              },
            ] as [string, () => void],
          ]
        : provinceCode && provinceCode !== "all"
          ? [
              [
                `Tỉnh/Thành: ${getProvinceByCode(provinceCode)?.name ?? provinceCode}`,
                () => {
                  setProvinceCode("")
                  setDistrictCode("")
                  setLegacyDistrictCode("")
                  setLegacyDistrictName("")
                  setPage(1)
                },
              ] as [string, () => void],
            ]
          : []),
    ...selectedCatIds.map((cid) => {
      const cat = categoriesList.find((c) => c.id === cid)
      const name = cat?.name ?? `Ngành #${cid}`
      return [
        `Ngành: ${name}`,
        () => {
          setSelectedCatIds((prev) => prev.filter((id) => id !== cid))
          setPage(1)
        },
      ] as [string, () => void]
    }),
    ...(jobKind
      ? [
          [
            `Loại hình: ${jobKinds.find(([k]) => k === jobKind)?.[1] ?? jobKind}`,
            () => {
              setJobKind("")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : []),
    ...(remoteFilter === "remote"
      ? [
          [
            "🌐 Làm việc online từ xa",
            () => {
              setRemoteFilter("")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : []),
    ...(pay
      ? [[pays.find((p) => p[0] === pay)![1], () => setPay("")] as [string, () => void]]
      : []),
  ]

  const visibleCats = more ? categoriesList : categoriesList.slice(0, 6)

  // Danh sách công việc phong phú thêm điểm matching
  const enrichedJobItems: (JobSummaryDto & { matchScore?: number | null })[] = useMemo(() => {
    return jobItems.map((j) => {
      const m = matchingMap.get(Number(j.id))
      return {
        ...j,
        matchScore: m?.matchScore ?? j.matchScore,
      }
    })
  }, [jobItems, matchingMap])

  const alertJobIdSet = useMemo(() => new Set(alertJobIds), [alertJobIds])

  // Lọc danh sách AI Matching theo bộ lọc trên trang (hỗ trợ lọc sâu từ thông báo gộp minScore + alertJobs)
  const filteredMatchingJobs = useMemo(() => {
    const filtered = matchingJobs.filter((m) => {
      if (minMatchScore != null && Number(m.matchScore ?? 0) <= minMatchScore) {
        return false
      }
      if (debouncedQ.trim()) {
        const hay = fold(`${m.title} ${m.companyName} ${m.category || ""} ${m.address || ""}`)
        if (!fold(debouncedQ).split(" ").every((w) => hay.includes(w))) return false
      }
      if (selectedCatIds.length > 0) {
        const selectedNames = categoriesList
          .filter((c) => selectedCatIds.includes(c.id))
          .map((c) => fold(c.name))
        const jobCat = fold(m.category || "")
        if (selectedNames.length > 0 && !selectedNames.some((sn) => jobCat.includes(sn) || sn.includes(jobCat))) return false
      }
      if (jobKind && normalizeJobType(m.jobType) !== Number(jobKind)) return false
      if (remoteFilter === "remote" && !m.isRemote) return false
      if (!matchesLocationFilter(m.address)) return false
      if (onlyUrgent && !m.urgent) return false
      const s = Number(m.salaryPerHour || 0)
      if (pay === "low" && s >= 25000) return false
      if (pay === "mid" && (s < 25000 || s > 40000)) return false
      if (pay === "high" && s <= 40000) return false
      return true
    })

    // Ưu tiên đẩy các công việc mới từ đợt thông báo lên đầu (nếu có), sau đó áp dụng tiêu chí sắp xếp người dùng chọn
    return [...filtered].sort((a, b) => {
      if (alertJobIdSet.size > 0) {
        const aAlert = alertJobIdSet.has(Number(a.jobId)) ? 1 : 0
        const bAlert = alertJobIdSet.has(Number(b.jobId)) ? 1 : 0
        if (aAlert !== bAlert) return bAlert - aAlert
      }
      if (sort === "pay") {
        const diff = Number(b.salaryPerHour ?? 0) - Number(a.salaryPerHour ?? 0)
        if (diff !== 0) return diff
      } else if (sort === "new") {
        const diff = Number(b.jobId ?? 0) - Number(a.jobId ?? 0)
        if (diff !== 0) return diff
      }
      return Number(b.matchScore ?? 0) - Number(a.matchScore ?? 0)
    })
  }, [matchingJobs, minMatchScore, alertJobIdSet, sort, debouncedQ, selectedCatIds, categoriesList, onlyUrgent, pay, jobKind, remoteFilter, selectedProvinceName, selectedDistrictName])

  // Lọc danh sách việc làm đã theo dõi (saved)
  const filteredSavedJobs = useMemo(() => {
    let list: Array<{
      id: number
      title: string
      companyName: string
      companyAvatarUrl?: string | null
      salaryPerHour?: number | null
      address: string
      urgent: boolean
      categoryName?: string | null
      isCompanyVerified?: boolean
      verifiedEmployerType?: string | null
      verificationBadgeLabel?: string | null
    }> = []

    if (savedJobs.length > 0) {
      list = savedJobs.map((s) => ({
        id: s.jobId,
        title: s.title,
        companyName: s.companyName,
        companyAvatarUrl: s.companyAvatarUrl,
        salaryPerHour: s.salaryPerHour,
        address: s.address,
        urgent: s.urgent,
        categoryName: s.categoryName,
        isCompanyVerified: Boolean(s.isCompanyVerified),
        verifiedEmployerType: s.verifiedEmployerType ?? null,
        verificationBadgeLabel: s.verificationBadgeLabel ?? null,
      }))
    } else if (saved.length > 0) {
      const allKnown = [...jobItems, ...featuredJobs, ...urgentJobs]
      const matched = allKnown.filter((j) => saved.includes(Number(j.id)))
      list = matched.map((j) => ({
        id: Number(j.id),
        title: j.title,
        companyName: j.companyName,
        companyAvatarUrl: j.companyAvatarUrl,
        salaryPerHour: j.salaryPerHour,
        address: j.address,
        urgent: j.urgent,
        categoryName: j.categoryName,
        isCompanyVerified: Boolean(j.isCompanyVerified),
        verifiedEmployerType: j.verifiedEmployerType ?? null,
        verificationBadgeLabel: j.verificationBadgeLabel ?? null,
      }))
    }

    const map = new Map<number, (typeof list)[0]>()
    for (const item of list) {
      map.set(item.id, item)
    }
    const unique = Array.from(map.values())

    const filtered = unique.filter((j) => {
      if (debouncedQ.trim()) {
        const hay = fold(`${j.title} ${j.companyName} ${j.categoryName || ""} ${j.address || ""}`)
        if (!fold(debouncedQ).split(" ").every((w) => hay.includes(w))) return false
      }
      if (selectedCatIds.length > 0 && j.categoryName) {
        const selectedNames = categoriesList
          .filter((c) => selectedCatIds.includes(c.id))
          .map((c) => fold(c.name))
        const jobCat = fold(j.categoryName)
        if (selectedNames.length > 0 && !selectedNames.some((sn) => jobCat.includes(sn) || sn.includes(jobCat))) return false
      }
      if (!matchesLocationFilter(j.address)) return false
      if (onlyUrgent && !j.urgent) return false
      const s = Number(j.salaryPerHour || 0)
      if (pay === "low" && s >= 25000) return false
      if (pay === "mid" && (s < 25000 || s > 40000)) return false
      if (pay === "high" && s <= 40000) return false
      return true
    })

    return [...filtered].sort((a, b) => {
      if (sort === "pay") {
        const diff = Number(b.salaryPerHour ?? 0) - Number(a.salaryPerHour ?? 0)
        if (diff !== 0) return diff
      }
      return Number(b.id) - Number(a.id)
    })
  }, [savedJobs, saved, jobItems, featuredJobs, urgentJobs, sort, debouncedQ, selectedCatIds, categoriesList, onlyUrgent, pay, selectedProvinceName, selectedDistrictName])

  // Danh sách công việc hiển thị ở Catalog theo tab hiện tại
  const currentCatalogItems = useMemo(() => {
    if (activeTab === "matching") {
      const start = (page - 1) * PER
      return filteredMatchingJobs.slice(start, start + PER).map((m) => ({
        id: Number(m.jobId),
        title: m.title,
        companyName: m.companyName,
        companyAvatarUrl: m.companyAvatarUrl,
        address: m.address || "Hà Nội",
        salaryPerHour: m.salaryPerHour,
        salaryType: (m as any).salaryType,
        salary: (m as any).salary,
        salaryDisplay: (m as any).salaryDisplay,
        urgent: Boolean(m.urgent),
        matchScore: m.matchScore,
        distanceKm: m.distanceKm,
        jobType: m.jobType,
        isRemote: m.isRemote,
        deadline: m.deadline,
        explanation: m.explanation ?? null,
        highlights: alertJobIdSet.has(Number(m.jobId))
          ? ["🔥 Mới phù hợp", ...(m.explanation?.highlights || [])]
          : m.explanation?.highlights || [],
        nextStartTime: m.nextStartTime,
        nextEndTime: m.nextEndTime,
        availableShiftsCount: m.availableShiftsCount,
        categoryName: m.category,
        isCompanyVerified: Boolean(m.isCompanyVerified),
        verifiedEmployerType: m.verifiedEmployerType ?? null,
        verificationBadgeLabel: m.verificationBadgeLabel ?? null,
      }))
    }

    if (activeTab === "saved") {
      const start = (page - 1) * PER
      return filteredSavedJobs.slice(start, start + PER).map((s) => ({
        id: Number(s.id),
        title: s.title,
        companyName: s.companyName,
        companyAvatarUrl: s.companyAvatarUrl,
        address: s.address || "Hà Nội",
        salaryPerHour: s.salaryPerHour,
        salaryType: (s as any).salaryType,
        salary: (s as any).salary,
        salaryDisplay: (s as any).salaryDisplay,
        urgent: Boolean(s.urgent),
        matchScore: matchingMap.get(Number(s.id))?.matchScore ?? null,
        distanceKm: null,
        highlights: [],
        nextStartTime: null,
        nextEndTime: null,
        availableShiftsCount: (s as any).availableShiftsCount,
        categoryName: (s as any).categoryName,
        isCompanyVerified: Boolean(s.isCompanyVerified),
        verifiedEmployerType: s.verifiedEmployerType ?? null,
        verificationBadgeLabel: s.verificationBadgeLabel ?? null,
      }))
    }

    // "all" | "urgent" | "featured"
    return enrichedJobItems.map((j) => ({
      id: Number(j.id),
      title: j.title,
      companyName: j.companyName,
      companyAvatarUrl: j.companyAvatarUrl,
      address: j.address || "Hà Nội",
      salaryPerHour: j.salaryPerHour,
      salaryType: j.salaryType,
      salary: (j as any).salary,
      salaryDisplay: (j as any).salaryDisplay,
      urgent: Boolean(j.urgent),
      matchScore: j.matchScore,
      distanceKm: j.distanceKm,
      jobType: j.jobType,
      isRemote: j.isRemote,
      deadline: j.deadline,
      explanation: matchingMap.get(Number(j.id))?.explanation ?? null,
      highlights: matchingMap.get(Number(j.id))?.explanation?.highlights || [],
      nextStartTime: j.nextStartTime,
      nextEndTime: j.nextEndTime,
      availableShiftsCount: j.availableShiftsCount,
      categoryName: j.categoryName,
      isCompanyVerified: Boolean(j.isCompanyVerified),
      verifiedEmployerType: j.verifiedEmployerType ?? null,
      verificationBadgeLabel: j.verificationBadgeLabel ?? null,
    }))
  }, [activeTab, page, filteredMatchingJobs, filteredSavedJobs, enrichedJobItems, matchingMap])

  // Tổng số lượng và số trang của tab đang hoạt động
  const activeTotalCount = useMemo(() => {
    if (activeTab === "matching") return filteredMatchingJobs.length
    if (activeTab === "saved") return filteredSavedJobs.length
    return totalCount
  }, [activeTab, filteredMatchingJobs.length, filteredSavedJobs.length, totalCount])

  const activeTotalPages = useMemo(() => {
    if (activeTab === "matching") return Math.max(1, Math.ceil(filteredMatchingJobs.length / PER))
    if (activeTab === "saved") return Math.max(1, Math.ceil(filteredSavedJobs.length / PER))
    return totalPages
  }, [activeTab, filteredMatchingJobs.length, filteredSavedJobs.length, totalPages])

  // Metadata hiển thị theo tab
  const tabMeta = useMemo(() => {
    switch (activeTab) {
      case "urgent":
        return {
          title: "Việc làm tuyển gấp",
          countText: `${activeTotalCount} việc làm tuyển gấp đang mở`,
        }
      case "featured":
        return {
          title: "Việc làm nổi bật & đãi ngộ cao",
          countText: `${activeTotalCount} việc làm nổi bật lương hấp dẫn`,
        }
      case "matching":
        return {
          title: "Việc làm gợi ý phù hợp",
          countText: `${activeTotalCount} việc làm khớp với lịch học và hồ sơ`,
        }
      case "saved":
        return {
          title: "Việc làm đã theo dõi",
          countText: `${activeTotalCount} việc làm bạn đang theo dõi`,
        }
      default:
        return {
          title: "Tất cả việc làm",
          countText: `${activeTotalCount} việc làm ${
            debouncedQ || districtCode || selectedCatIds.length > 0 || pay || onlyUrgent
              ? "phù hợp tiêu chí"
              : "đang mở tuyển dụng"
          }`,
        }
    }
  }, [activeTab, activeTotalCount, debouncedQ, districtCode, selectedCatIds, pay, onlyUrgent])

  // Danh sách gợi ý không trùng lặp với danh sách nổi bật
  const suggestedDisplayJobs = useMemo(() => {
    if (matchingJobs.length > 0) return matchingJobs.slice(0, 3)
    const featuredIds = new Set(featuredJobs.slice(0, 3).map((f) => f.id))
    const filtered = (recommendedJobs.length > 0 ? recommendedJobs : enrichedJobItems).filter(
      (j) => !featuredIds.has("id" in j ? j.id : Number((j as any).jobId))
    )
    if (filtered.length >= 3) return filtered.slice(0, 3)
    return (recommendedJobs.length > 0 ? recommendedJobs : enrichedJobItems).slice(0, 3)
  }, [matchingJobs, featuredJobs, recommendedJobs, enrichedJobItems])

  // Danh sách marquee lặp vô tận chạy từ phải qua trái
  const marqueeJobs = useMemo(() => {
    if (urgentJobs.length === 0) return []
    const minNeeded = 8
    const repeatTimes = Math.max(2, Math.ceil(minNeeded / urgentJobs.length))
    const list: (JobSummaryDto & { highlights?: string[]; marqueeKey: string })[] = []
    for (let r = 0; r < repeatTimes * 2; r++) {
      for (let i = 0; i < urgentJobs.length; i++) {
        const u = urgentJobs[i]
        list.push({
          ...u,
          address: u.address || "Hà Nội",
          matchScore: null,
          highlights: [],
          marqueeKey: `${u.id}-${r}-${i}`,
        })
      }
    }
    return list
  }, [urgentJobs])

  // Helper hiển thị logo / avatar công ty đẹp mắt
  const renderJobIcon = (job: { id: number; companyName: string; companyAvatarUrl?: string | null }, size: "sm" | "md" = "md") => {
    if (job.companyAvatarUrl) {
      return (
        <img
          src={job.companyAvatarUrl}
          alt={job.companyName}
          className={`${size === "sm" ? "size-10" : "size-11"} shrink-0 rounded-xl object-cover shadow-2xs`}
        />
      )
    }
    const colors = [
      "from-blue-500 to-indigo-600 text-white",
      "from-rose-500 to-pink-600 text-white",
      "from-amber-500 to-orange-600 text-white",
      "from-emerald-500 to-teal-600 text-white",
      "from-purple-500 to-violet-600 text-white",
    ]
    const color = colors[job.id % colors.length]
    return (
      <div
        className={`grid ${
          size === "sm" ? "size-10 text-sm" : "size-11 text-base"
        } shrink-0 place-items-center rounded-xl bg-gradient-to-br ${color} font-bold shadow-2xs`}
      >
        {job.companyName ? job.companyName.charAt(0).toUpperCase() : "CJ"}
      </div>
    )
  }

  const activeFilterCount =
    (onlyUrgent ? 1 : 0) +
    (jobKind ? 1 : 0) +
    (remoteFilter === "remote" ? 1 : 0) +
    selectedCatIds.length +
    (pay ? 1 : 0)

  const filterGroupsContent = (
    <>
      {/* Tùy chọn nhanh: Tuyển gấp & Online/Từ xa dạng Toggle Switch hiện đại */}
      <FilterGroup title="Tùy chọn nhanh">
        <div className="space-y-2">
          <label
            className={`relative flex cursor-pointer items-center justify-between gap-2 rounded-2xl border px-2.5 py-2.5 transition-all duration-150 select-none ${
              onlyUrgent
                ? "border-rose-200 bg-rose-50/90 text-rose-700 shadow-2xs"
                : "border-rule/80 bg-snow/70 text-navy hover:border-rose-200/80 hover:bg-rose-50/35"
            }`}
          >
            <input
              type="checkbox"
              checked={onlyUrgent}
              onChange={() => {
                const next = !onlyUrgent
                setOnlyUrgent(next)
                if (next) setActiveTab("urgent")
                else if (activeTab === "urgent") setActiveTab("all")
                setPage(1)
              }}
              className="sr-only"
            />
            <span className="flex items-center gap-2.5 min-w-0">
              <span
                className={`grid size-7 shrink-0 place-items-center rounded-xl transition-colors ${
                  onlyUrgent ? "bg-rose-500 text-white shadow-2xs" : "bg-rose-100/85 text-rose-600"
                }`}
              >
                <svg viewBox="0 0 24 24" className="size-3.5" fill="currentColor" aria-hidden="true">
                  <path d="M13 2 3 14h7l-1 8 10-12h-7l1-8z" />
                </svg>
              </span>
              <span className="min-w-0">
                <span className="block text-xs font-bold leading-tight">Tin tuyển gấp</span>
                <span className={`mt-0.5 block text-[10.5px] leading-tight ${onlyUrgent ? "text-rose-600/85" : "text-ink-soft/80"}`}>
                  Cần đi làm sớm
                </span>
              </span>
            </span>
            <span
              aria-hidden="true"
              className={`relative inline-flex h-[18px] w-8 shrink-0 items-center rounded-full transition-colors duration-200 ${
                onlyUrgent ? "bg-rose-500" : "bg-slate-200"
              }`}
            >
              <span
                className={`size-3.5 rounded-full bg-white shadow-xs transition-transform duration-200 ${
                  onlyUrgent ? "translate-x-[16px]" : "translate-x-[2px]"
                }`}
              />
            </span>
          </label>

          <label
            className={`relative flex cursor-pointer items-center justify-between gap-2 rounded-2xl border px-2.5 py-2.5 transition-all duration-150 select-none ${
              remoteFilter === "remote"
                ? "border-emerald-200 bg-emerald-50/90 text-emerald-800 shadow-2xs"
                : "border-rule/80 bg-snow/70 text-navy hover:border-emerald-200/80 hover:bg-emerald-50/35"
            }`}
          >
            <input
              type="checkbox"
              checked={remoteFilter === "remote"}
              onChange={() => {
                setRemoteFilter(remoteFilter === "remote" ? "" : "remote")
                setPage(1)
              }}
              className="sr-only"
            />
            <span className="flex items-center gap-2.5 min-w-0">
              <span
                className={`grid size-7 shrink-0 place-items-center rounded-xl transition-colors ${
                  remoteFilter === "remote"
                    ? "bg-emerald-600 text-white shadow-2xs"
                    : "bg-emerald-100/85 text-emerald-700"
                }`}
              >
                <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2.1" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <circle cx="12" cy="12" r="9" />
                  <path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18" />
                </svg>
              </span>
              <span className="min-w-0">
                <span className="block text-xs font-bold leading-tight">Online / Từ xa</span>
                <span className={`mt-0.5 block text-[10.5px] leading-tight ${remoteFilter === "remote" ? "text-emerald-700/85" : "text-ink-soft/80"}`}>
                  Làm việc linh hoạt
                </span>
              </span>
            </span>
            <span
              aria-hidden="true"
              className={`relative inline-flex h-[18px] w-8 shrink-0 items-center rounded-full transition-colors duration-200 ${
                remoteFilter === "remote" ? "bg-emerald-500" : "bg-slate-200"
              }`}
            >
              <span
                className={`size-3.5 rounded-full bg-white shadow-xs transition-transform duration-200 ${
                  remoteFilter === "remote" ? "translate-x-[16px]" : "translate-x-[2px]"
                }`}
              />
            </span>
          </label>
        </div>
      </FilterGroup>

      <FilterGroup title="Hình thức tuyển dụng">
        {jobKinds.map(([k, l]) => (
          <FilterCheck
            key={k}
            radio
            on={jobKind === k}
            onChange={() => {
              setJobKind(k)
              setPage(1)
            }}
            label={l}
          />
        ))}
      </FilterGroup>

      <FilterGroup title="Ngành nghề">
        {visibleCats.map((c) => {
          const isSelected = selectedCatIds.includes(c.id)
          return (
            <FilterCheck
              key={c.id}
              on={isSelected}
              onChange={() => toggleCategory(c)}
              label={c.name}
              right={
                <span
                  className={`rounded-full px-2 py-0.5 text-[11px] font-bold tabular-nums transition-colors ${
                    isSelected
                      ? "bg-white text-brand shadow-2xs"
                      : "bg-slate-100 text-slate-500"
                  }`}
                >
                  {c.totalActiveJobs}
                </span>
              }
            />
          )
        })}
        {categoriesList.length > 6 && (
          <button
            type="button"
            onClick={() => setMore((prev) => !prev)}
            className="mt-1 inline-flex items-center gap-1 rounded-lg px-2.5 py-1 text-xs font-bold text-brand hover:bg-sky/50 transition cursor-pointer"
          >
            {more ? "Thu gọn" : `+ Xem thêm (${categoriesList.length - 6})`}
          </button>
        )}
      </FilterGroup>

      <FilterGroup title="Mức lương (theo giờ)">
        <p className="px-1 pb-1.5 text-[11px] leading-snug text-ink-soft/75">
          Lọc theo mức quy đổi tương đương (VNĐ/giờ)
        </p>
        {pays.map(([k, l]) => (
          <FilterCheck
            key={k}
            radio
            on={pay === k}
            onChange={() => {
              setPay(pay === k ? "" : k)
              setPage(1)
            }}
            label={l}
          />
        ))}
      </FilterGroup>
    </>
  )

  return (
    <div className="min-h-screen bg-[#F8FAFD] pb-16">
      <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8 pt-6">
        {/* ============================================================== */}
        {/* HERO BANNER - THEO PHONG CÁCH FIGMA MOCKUP                      */}
        {/* ============================================================== */}
        <section className="relative z-30 rounded-[28px] border border-blue-100/70 bg-gradient-to-r from-[#eef4ff] via-[#f1f6ff] to-[#f7faff] p-5 sm:p-8 md:p-10 shadow-xs mb-6 lg:mb-8">
          <div className="relative z-10 max-w-3xl lg:max-w-[750px] xl:max-w-[830px]">
            <h1 className="text-xl sm:text-2xl md:text-3xl lg:text-[28px] xl:text-[32px] font-extrabold tracking-tight text-[#0f172a] whitespace-normal sm:whitespace-nowrap">
              Tìm việc làm part-time phù hợp với sinh viên
              <span className="sr-only"> Việc làm part-time sinh viên</span>
            </h1>
            <p className="mt-2 text-sm sm:text-base text-slate-500 font-medium">
              Hàng ngàn công việc linh hoạt, gần trường, phù hợp lịch học của bạn.
            </p>

            {/* THANH TÌM KIẾM GIỐNG TRANG CHỦ (TỪ KHÓA + TỈNH/THÀNH + PHƯỜNG/XÃ) */}
            <JobSearchBox
              variant="hero"
              value={q}
              onChange={(nextVal) => {
                setQ(nextVal)
                setPage(1)
              }}
              provinceCode={provinceCode}
              districtCode={districtCode}
              onProvinceChange={(p) => {
                setProvinceCode(p)
                setDistrictCode("")
                setLegacyDistrictCode("")
                setLegacyDistrictName("")
                setPage(1)
              }}
              onDistrictChange={(d) => {
                setDistrictCode(d)
                setLegacyDistrictCode("")
                setLegacyDistrictName("")
                setPage(1)
              }}
              onSubmitSearch={(finalKeyword) => {
                setQ(finalKeyword)
                setDebouncedQ(finalKeyword)
                setPage(1)
              }}
              featuredJobs={featuredJobs}
              categories={categoriesList}
              placeholder="Nhập tên công việc, công ty…"
              submitLabel="Tìm kiếm"
            />

            {/* Gợi ý tìm kiếm nhanh */}
            <div className="mt-4 flex flex-wrap items-center gap-2 text-xs">
              <span className="font-medium text-slate-500">Gợi ý tìm kiếm:</span>
              {QUICK_TAGS.map((tag) => (
                <button
                  key={tag}
                  type="button"
                  onClick={() => applyQuickTag(tag)}
                  className="inline-flex items-center rounded-full border border-slate-200/80 bg-white/90 px-3.5 py-1.5 font-medium text-slate-700 shadow-2xs transition hover:bg-white hover:border-brand/40 hover:text-brand hover:shadow-xs active:scale-95 cursor-pointer"
                >
                  <span>{tag}</span>
                </button>
              ))}
            </div>
          </div>

          {/* ẢNH SINH VIÊN BÊN PHẢI (STUDENT BANNER IMAGE) */}
          <div className="pointer-events-none absolute right-0 top-0 bottom-0 hidden w-[380px] xl:w-[490px] lg:block overflow-hidden rounded-r-[28px]">
            <img
              src="/banner-student.jpg?v=4"
              alt="Sinh viên CampusJob"
              className="h-full w-full object-cover object-right-top"
              style={{
                maskImage: "linear-gradient(to left, rgba(0,0,0,1) 66%, rgba(0,0,0,0) 100%)",
                WebkitMaskImage: "linear-gradient(to left, rgba(0,0,0,1) 66%, rgba(0,0,0,0) 100%)",
              }}
            />
          </div>
        </section>

        {/* ============================================================== */}
        {/* MAIN 2-COLUMN LAYOUT (BỘ LỌC CŨ + NỘI DUNG CHÍNH)             */}
        {/* ============================================================== */}
        <div className="grid grid-cols-1 gap-6 lg:gap-8 lg:grid-cols-[260px_1fr] items-start">
          {/* ==================== BỘ LỌC (DESKTOP STICKY SIDEBAR) ==================== */}
          <aside className="hidden lg:flex lg:sticky lg:top-[88px] flex-col lg:max-h-[calc(100vh-104px)] rounded-3xl border border-rule/80 bg-white/95 backdrop-blur-md p-4 sm:p-5 shadow-[0_12px_32px_-20px_rgba(11,26,74,0.18)] overflow-clip">
            <div className="flex shrink-0 items-center justify-between gap-2 pb-3.5 border-b border-rule/60">
              <div className="flex items-center gap-2">
                <span className="grid size-8 shrink-0 place-items-center rounded-xl bg-sky/80 text-brand">
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.1" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3" />
                  </svg>
                </span>
                <h2 className="font-display text-base font-bold text-navy">Bộ lọc</h2>
                {activeFilterCount > 0 && (
                  <span className="grid min-w-5 h-5 place-items-center rounded-full bg-brand px-1.5 text-[11px] font-extrabold text-white tabular-nums">
                    {activeFilterCount}
                  </span>
                )}
              </div>
              <button
                type="button"
                onClick={clear}
                className={`rounded-full px-2.5 py-1 text-[11px] font-bold transition cursor-pointer ${
                  activeFilterCount > 0
                    ? "bg-sky/60 text-brand hover:bg-sky"
                    : "text-ink-soft/75 hover:bg-snow hover:text-navy"
                }`}
              >
                Đặt lại
              </button>
            </div>

            <div
              className="flex-1 overflow-y-auto pr-1 pt-4 space-y-4 custom-scrollbar"
              style={{ overflowAnchor: "none" }}
            >
              {filterGroupsContent}
            </div>
          </aside>

          {/* ==================== NỘI DUNG CHÍNH (RIGHT MAIN CONTENT) ==================== */}
          <main className="space-y-6 sm:space-y-8 min-w-0">
            {/* THANH MỞ BỘ LỌC TRÊN ĐIỆN THOẠI / TABLET NHỎ */}
            <div className="flex items-center justify-between gap-2 lg:hidden">
              <button
                type="button"
                onClick={() => setMobileFilterOpen(true)}
                aria-expanded={mobileFilterOpen}
                aria-controls="mobile-jobs-filter-drawer"
                className={`inline-flex items-center gap-2 rounded-2xl border px-3.5 py-2 text-xs font-bold shadow-2xs transition cursor-pointer ${
                  activeFilterCount > 0
                    ? "border-brand/40 bg-sky/70 text-brand"
                    : "border-rule/80 bg-white text-navy hover:border-brand/40"
                }`}
              >
                <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2.1" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3" />
                </svg>
                <span>Bộ lọc</span>
                {activeFilterCount > 0 && (
                  <span className="grid min-w-5 h-5 place-items-center rounded-full bg-brand px-1.5 text-[11px] font-extrabold text-white tabular-nums">
                    {activeFilterCount}
                  </span>
                )}
              </button>
              {activeFilterCount > 0 && (
                <button
                  type="button"
                  onClick={clear}
                  className="rounded-full px-3 py-1.5 text-xs font-bold text-brand hover:bg-sky/50 transition cursor-pointer"
                >
                  Đặt lại bộ lọc
                </button>
              )}
            </div>
            {/* THANH TAB PHÂN LOẠI CÔNG VIỆC TRÊN CÙNG */}
            <div className="flex flex-wrap items-center gap-2">
              {/* Tab 1: Tất cả việc làm */}
              <button
                type="button"
                onClick={() => switchTab("all")}
                className={`inline-flex items-center gap-1.5 rounded-full px-4 py-2 text-xs sm:text-[13px] font-semibold transition-colors duration-100 cursor-pointer ${
                  activeTab === "all"
                    ? "bg-[#1877F2] text-white shadow-[0_8px_18px_-8px_rgba(24,119,242,0.6)]"
                    : "border border-[#e3e9f6] bg-white text-slate-700 hover:border-[#1877F2]/40 hover:text-[#1877F2]"
                }`}
              >
                <JobsTabIcon name="briefcase" active={activeTab === "all"} />
                <span>Tất cả việc làm</span>
              </button>

              {/* Tab 2: Tuyển gấp */}
              <button
                type="button"
                onClick={() => switchTab("urgent")}
                className={`inline-flex items-center gap-1.5 rounded-full px-4 py-2 text-xs sm:text-[13px] font-semibold transition-colors duration-100 cursor-pointer ${
                  activeTab === "urgent"
                    ? "bg-red-600 text-white shadow-[0_8px_18px_-8px_rgba(220,38,38,0.55)]"
                    : "border border-[#e3e9f6] bg-white text-slate-700 hover:border-red-300 hover:bg-red-50/70 hover:text-red-600"
                }`}
              >
                <JobsTabIcon
                  name="zap"
                  active={activeTab === "urgent"}
                  className={`size-3.5 shrink-0 ${activeTab === "urgent" ? "text-white" : "text-red-500"}`}
                />
                <span>Tuyển gấp</span>
                {urgentJobs.length > 0 && (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                      activeTab === "urgent" ? "bg-white text-red-700" : "bg-red-100 text-red-700"
                    }`}
                  >
                    {urgentJobs.length}
                  </span>
                )}
              </button>

              {/* Tab 3: Nổi bật */}
              <button
                type="button"
                onClick={() => switchTab("featured")}
                className={`inline-flex items-center gap-1.5 rounded-full px-4 py-2 text-xs sm:text-[13px] font-semibold transition-colors duration-100 cursor-pointer ${
                  activeTab === "featured"
                    ? "bg-amber-500 text-white shadow-[0_8px_18px_-8px_rgba(245,158,11,0.55)]"
                    : "border border-[#e3e9f6] bg-white text-slate-700 hover:border-amber-300 hover:bg-amber-50/70 hover:text-amber-600"
                }`}
              >
                <JobsTabIcon
                  name="flame"
                  active={activeTab === "featured"}
                  className={`size-3.5 shrink-0 ${activeTab === "featured" ? "text-white" : "text-amber-500"}`}
                />
                <span>Nổi bật</span>
              </button>

              {/* Tab 4: Gợi ý cho bạn */}
              <button
                type="button"
                onClick={() => switchTab("matching")}
                className={`inline-flex items-center gap-1.5 rounded-full px-4 py-2 text-xs sm:text-[13px] font-semibold transition-colors duration-100 cursor-pointer ${
                  activeTab === "matching"
                    ? "bg-purple-600 text-white shadow-[0_8px_18px_-8px_rgba(147,51,234,0.55)]"
                    : "border border-[#e3e9f6] bg-white text-slate-700 hover:border-purple-300 hover:bg-purple-50/70 hover:text-purple-600"
                }`}
              >
                <JobsTabIcon
                  name="trend"
                  active={activeTab === "matching"}
                  className={`size-3.5 shrink-0 ${activeTab === "matching" ? "text-white" : "text-purple-600"}`}
                />
                <span>Gợi ý cho bạn</span>
                {matchingJobs.length > 0 && (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                      activeTab === "matching" ? "bg-white text-purple-700" : "bg-purple-100 text-purple-700"
                    }`}
                  >
                    {matchingJobs.length}
                  </span>
                )}
              </button>

              {/* Tab 5: Theo dõi */}
              <button
                type="button"
                onClick={() => switchTab("saved")}
                className={`inline-flex items-center gap-1.5 rounded-full px-4 py-2 text-xs sm:text-[13px] font-semibold transition-colors duration-100 cursor-pointer ${
                  activeTab === "saved"
                    ? "bg-rose-600 text-white shadow-[0_8px_18px_-8px_rgba(225,29,72,0.55)]"
                    : "border border-[#e3e9f6] bg-white text-slate-700 hover:border-rose-300 hover:bg-rose-50/70 hover:text-rose-600"
                }`}
              >
                <JobsTabIcon
                  name="heart"
                  active={activeTab === "saved"}
                  className={`size-3.5 shrink-0 ${activeTab === "saved" ? "text-white" : "text-rose-500"}`}
                />
                <span>Theo dõi</span>
                {saved.length > 0 && (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                      activeTab === "saved" ? "bg-white text-rose-700" : "bg-rose-100 text-rose-700"
                    }`}
                  >
                    {saved.length}
                  </span>
                )}
              </button>
            </div>

            {/* NHẮC NHỞ HOÀN THIỆN VỊ TRÍ / LỊCH NHẬN VIỆC CHO MATCHING */}
            {activeTab === "matching" &&
              (() => {
                const missingLoc = matchingJobs.some((m) => m.explanation?.isSeekerLocationMissing)
                const missingSched = matchingJobs.some((m) => m.explanation?.isSeekerScheduleMissing)
                if (!missingLoc && !missingSched) return null
                const title =
                  missingLoc && missingSched
                    ? "📍 Bạn chưa thiết lập vị trí nơi ở và lịch mong muốn nhận việc"
                    : missingLoc
                      ? "📍 Bạn chưa thiết lập địa chỉ & tọa độ nơi ở"
                      : "⏰ Bạn chưa thiết lập lịch mong muốn nhận việc"
                const desc =
                  missingLoc && missingSched
                    ? "Hệ thống đang tạm bỏ qua tiêu chí khoảng cách và lịch nhận việc để không chấm lệch điểm. Hoàn thiện cả hai để nhận gợi ý sát nhu cầu hơn."
                    : missingLoc
                      ? "Hệ thống đang tạm bỏ qua tiêu chí khoảng cách để không loại nhầm việc làm quanh bạn. Cập nhật vị trí để nhận gợi ý gần bạn và lọc bán kính chính xác hơn."
                      : "Hệ thống đang tạm bỏ qua tiêu chí lịch nhận việc để không bơm điểm ảo. Chọn khung giờ mong muốn nhận việc để gợi ý ca làm khớp nhất."
                return (
                  <div
                    role="status"
                    className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-amber-200 bg-amber-50/90 px-4 py-3 text-sm text-amber-950 shadow-2xs"
                  >
                    <div className="min-w-0 flex-1">
                      <p className="font-semibold text-amber-950">{title}</p>
                      <p className="mt-0.5 text-xs leading-relaxed text-amber-900/90">{desc}</p>
                    </div>
                    <div className="flex flex-wrap items-center gap-2">
                      {missingLoc && (
                        <a
                          href="/account"
                          className="shrink-0 rounded-full bg-amber-600 px-4 py-1.5 text-xs font-bold text-white hover:bg-amber-700 transition"
                        >
                          Cập nhật vị trí ↗
                        </a>
                      )}
                      {missingSched && (
                        <a
                          href="/schedule"
                          className="shrink-0 rounded-full border border-amber-400 bg-white px-4 py-1.5 text-xs font-bold text-amber-900 hover:bg-amber-100 transition"
                        >
                          Cập nhật lịch nhận việc ↗
                        </a>
                      )}
                    </div>
                  </div>
                )
              })()}

            {/* BANNER LỌC TỪ THÔNG BÁO VIỆC LÀM PHÙ HỢP CAO */}
            {activeTab === "matching" && minMatchScore != null && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-orange-200 bg-gradient-to-r from-orange-50 via-amber-50/70 to-purple-50/60 px-4 py-3 text-sm shadow-2xs">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="inline-flex items-center gap-1 rounded-full bg-orange-500 px-2.5 py-0.5 text-xs font-bold text-white">
                    🔥 Thông báo việc mới
                  </span>
                  <span className="font-semibold text-navy">
                    Đang lọc: Việc làm phù hợp &gt; {minMatchScore}%
                  </span>
                  <span className="text-xs text-slate-600">
                    ({filteredMatchingJobs.length} việc đang tuyển
                    {alertJobIds.length > 0
                      ? ` • ${filteredMatchingJobs.filter((j) => alertJobIdSet.has(Number(j.jobId))).length} việc mới từ thông báo`
                      : ""}
                    )
                  </span>
                </div>
                <div className="flex items-center gap-2">
                  <a
                    href="/preferences"
                    className="rounded-full border border-orange-300 bg-white px-3 py-1 text-xs font-semibold text-orange-700 hover:bg-orange-50 transition"
                  >
                    Chỉnh ngưỡng
                  </a>
                  <button
                    type="button"
                    onClick={() => {
                      setMinMatchScore(null)
                      setAlertJobIds([])
                      setPage(1)
                      navigate("/jobs?tab=matching")
                    }}
                    className="rounded-full bg-navy px-3 py-1 text-xs font-semibold text-white hover:bg-slate-800 transition cursor-pointer"
                  >
                    Xem tất cả
                  </button>
                </div>
              </div>
            )}

            {/* CHIPS LỌC ĐANG ÁP DỤNG */}
            {chips.length > 0 && (
              <div className="flex flex-wrap items-center gap-2 text-sm bg-blue-50/60 p-3 rounded-2xl border border-blue-100">
                <span className="text-xs font-semibold text-slate-500">Đang lọc theo:</span>
                {chips.map(([l, rm]) => (
                  <button
                    key={l}
                    type="button"
                    onClick={rm}
                    className="inline-flex items-center gap-1.5 rounded-full border border-blue-200 bg-white px-3 py-1 text-xs font-semibold text-blue-700 shadow-2xs hover:bg-blue-50 transition cursor-pointer"
                  >
                    <span>{l}</span>
                    <span aria-hidden="true" className="text-slate-400 font-bold hover:text-red-500">
                      ×
                    </span>
                    <span className="sr-only">Bỏ lọc</span>
                  </button>
                ))}
                <button
                  type="button"
                  onClick={clear}
                  className="ml-auto text-xs font-bold text-blue-600 hover:underline cursor-pointer"
                >
                  Xóa tất cả
                </button>
              </div>
            )}

            {/* BANNER THEO TAB KHI KHÔNG Ở TAB "TẤT CẢ" */}
            {activeTab === "urgent" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-red-200 bg-red-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-red-900 text-sm">Việc làm tuyển gấp trong ngày</div>
                  <div className="text-red-700">Các vị trí cần nhân sự đi làm ngay hôm nay hoặc ca gần nhất. Ưu tiên duyệt nhanh.</div>
                </div>
                <span className="rounded-full bg-red-100 px-3 py-1 font-bold text-red-800 shrink-0">
                  Tuyển dụng gấp
                </span>
              </div>
            )}

            {activeTab === "featured" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-amber-200 bg-amber-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-amber-900 text-sm">Việc làm nổi bật & lương cao</div>
                  <div className="text-amber-700">Các vị trí được quan tâm nhiều nhất, mức thu nhập tốt và môi trường làm việc minh bạch.</div>
                </div>
                <span className="rounded-full bg-amber-100 px-3 py-1 font-bold text-amber-800 shrink-0">
                  Lương thưởng hấp dẫn
                </span>
              </div>
            )}

            {activeTab === "matching" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-purple-200 bg-purple-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-purple-900 text-sm">Gợi ý việc làm phù hợp theo hồ sơ của bạn</div>
                  <div className="text-purple-700">Thuật toán phân tích lịch học rảnh, khoảng cách di chuyển và ngành nghề bạn quan tâm.</div>
                </div>
                {user && (
                  <div className="flex items-center gap-2 shrink-0">
                    <a
                      href="/schedule"
                      className="rounded-xl bg-emerald-600 px-3.5 py-1.5 font-bold text-white shadow-2xs hover:bg-emerald-700 transition"
                    >
                      Lịch rảnh
                    </a>
                    <a
                      href="/preferences"
                      className="rounded-xl border border-purple-300 bg-white px-3.5 py-1.5 font-bold text-purple-700 shadow-2xs hover:bg-purple-50 transition"
                    >
                      Trọng số gợi ý
                    </a>
                  </div>
                )}
              </div>
            )}

            {activeTab === "saved" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-rose-900 text-sm">Việc làm đã lưu & đang theo dõi</div>
                  <div className="text-rose-700">Danh sách các công việc bạn đã lưu để theo dõi trạng thái hoặc chuẩn bị nộp hồ sơ.</div>
                </div>
                <span className="rounded-full bg-rose-100 px-3 py-1 font-bold text-rose-800 shrink-0">
                  {filteredSavedJobs.length} đã lưu
                </span>
              </div>
            )}

            {/* ============================================================== */}
            {/* KHỐI SHOWCASE: CHỈ HIỂN THỊ KHI Ở TAB "TẤT CẢ" CHẾ ĐỘ DANH SÁCH */}
            {/* ============================================================== */}
            {activeTab === "all" && !isMapActive && (
              <>
                {/* KHỐI 1: CÔNG VIỆC TUYỂN GẤP (MARQUEE RANDOM CHẠY PHẢI QUA TRÁI) */}
                <section className="rounded-3xl border border-red-100 bg-[#fff5f5] p-5 sm:p-6 shadow-2xs overflow-hidden">
                  <div className="flex items-center justify-between pb-3.5">
                    <div className="flex flex-wrap items-center gap-2">
                      <h2 className="text-lg font-bold text-slate-900">Công việc tuyển gấp</h2>
                      <span className="hidden sm:inline-flex items-center rounded-full bg-red-100/90 px-2.5 py-0.5 text-[11px] font-semibold text-red-700">
                        Chạy tự động • Di chuột để dừng
                      </span>
                    </div>
                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        title="Xáo trộn ngẫu nhiên danh sách việc tuyển gấp"
                        onClick={() => setUrgentJobs((prev) => shuffleArray(prev))}
                        className="inline-flex items-center gap-1.5 rounded-full border border-red-200/90 bg-white/90 px-3 py-1 text-xs font-semibold text-red-600 hover:bg-white hover:shadow-2xs transition active:scale-95 cursor-pointer"
                      >
                        <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                          <path d="M16 3h5v5M4 20L21 3M21 16v5h-5M15 15l6 6M4 4l5 5"/>
                        </svg>
                        <span className="hidden sm:inline">Trộn ngẫu nhiên</span>
                      </button>
                      <button
                        type="button"
                        onClick={() => switchTab("urgent")}
                        className="flex items-center gap-1 text-xs font-bold text-red-600 hover:text-red-700 cursor-pointer ml-1"
                      >
                        <span>Xem tất cả</span>
                        <span>→</span>
                      </button>
                    </div>
                  </div>

                  {/* TRACK MARQUEE CHẠY TỪ PHẢI QUA TRÁI */}
                  <div className="relative overflow-hidden py-1.5">
                    {/* Lớp mờ gradient hai bên mép */}
                    <div className="pointer-events-none absolute left-0 top-0 bottom-0 z-10 w-6 sm:w-10 bg-gradient-to-r from-[#fff5f5] to-transparent" />
                    <div className="pointer-events-none absolute right-0 top-0 bottom-0 z-10 w-6 sm:w-10 bg-gradient-to-l from-[#fff5f5] to-transparent" />

                    {marqueeJobs.length > 0 ? (
                      <div
                        className="animate-marquee-rtl flex items-stretch gap-4"
                        style={previewState ? { animationPlayState: "paused" } : undefined}
                      >
                        {marqueeJobs.map((job) => (
                          <div key={job.marqueeKey} className="w-[285px] sm:w-[365px] shrink-0">
                            <HomeStyleJobCard
                              job={job}
                              onHoverStart={handleCardHoverStart}
                              onHoverEnd={scheduleClosePreview}
                              isPreviewActive={previewState?.job.id === job.id}
                            />
                          </div>
                        ))}
                      </div>
                    ) : (
                      <div className="py-6 text-center text-sm text-slate-500">
                        {loadingUrgent
                          ? "Đang tải các việc làm tuyển gấp..."
                          : "Hiện chưa có việc làm tuyển gấp nào đang mở."}
                      </div>
                    )}
                  </div>
                </section>

                {/* KHỐI 2: HAI KHỐI 50% - 50% (NỔI BẬT & GỢI Ý CHO BẠN) */}
                <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
                  {/* KHỐI NỔI BẬT (LEFT) */}
                  <section className="rounded-3xl border border-slate-200/80 bg-white p-4 sm:p-6 shadow-sm">
                    <div className="flex items-center justify-between pb-3 border-b border-slate-100">
                      <div className="flex items-center gap-2">
                        <h2 className="text-base font-bold text-slate-900">Công việc nổi bật</h2>
                      </div>
                      <button
                        type="button"
                        onClick={() => switchTab("featured")}
                        className="flex items-center gap-1 text-xs font-bold text-[#1877F2] hover:underline cursor-pointer"
                      >
                        <span>Xem tất cả</span>
                        <span>→</span>
                      </button>
                    </div>

                    <div className="divide-y divide-slate-100">
                      {(featuredJobs.length > 0 ? featuredJobs.slice(0, 3) : enrichedJobItems.slice(0, 3)).map((job) => (
                        <a
                          key={job.id}
                          href={`/job/${job.id}`}
                          className="group flex items-center justify-between gap-3 py-3.5 hover:bg-slate-50/70 rounded-xl px-2 transition-colors cursor-pointer"
                        >
                          <div className="flex items-center gap-3 min-w-0">
                            {renderJobIcon(job, "sm")}
                            <div className="min-w-0">
                              <div
                                onMouseEnter={(e) =>
                                  handleCardHoverStart(
                                    job,
                                    e.currentTarget.closest("a")?.getBoundingClientRect() ??
                                      e.currentTarget.getBoundingClientRect(),
                                  )
                                }
                                onMouseLeave={scheduleClosePreview}
                                className="font-bold text-sm text-slate-900 hover:text-[#1877F2] transition truncate"
                              >
                                {job.title}
                              </div>
                              <div className="text-xs text-slate-500 truncate">{job.companyName}</div>
                            </div>
                          </div>
                          <div className="flex items-center gap-3 shrink-0">
                            <div className="text-right">
                              <div className="font-bold text-sm text-[#059669]">
                                {(job as any).salaryDisplay || formatShiftSalaryVi((job as any).salary ?? job.salaryPerHour, (job as any).salaryType, job.title)}
                              </div>
                              <div className="flex items-center justify-end gap-1 text-xs text-slate-500 truncate max-w-[130px]">
                                <svg viewBox="0 0 24 24" className="size-3 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2">
                                  <path strokeLinecap="round" strokeLinejoin="round" d="M12 21c-4.418-5.373-7-8.988-7-12a7 7 0 1 1 14 0c0 3.012-2.582 6.627-7 12z" />
                                  <circle cx="12" cy="9" r="2.5" />
                                </svg>
                                <span className="truncate">{(job.address || (job as any).district || "Hà Nội").split(",").slice(-2).join(",").trim() || job.address || "Hà Nội"}</span>
                              </div>
                            </div>
                            <button
                              type="button"
                              onClick={(e) => handleToggleSave(e, job.id)}
                              className="size-7 grid place-items-center rounded-full text-slate-400 hover:text-rose-500 hover:bg-rose-50 transition"
                            >
                              <svg
                                viewBox="0 0 24 24"
                                className="size-4"
                                fill={saved.includes(job.id) ? "#EF4444" : "none"}
                                stroke={saved.includes(job.id) ? "#EF4444" : "currentColor"}
                                strokeWidth="2"
                              >
                                <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                              </svg>
                            </button>
                          </div>
                        </a>
                      ))}
                    </div>
                  </section>

                  {/* KHỐI GỢI Ý CHO BẠN (RIGHT) */}
                  <section className="rounded-3xl border border-slate-200/80 bg-white p-4 sm:p-6 shadow-sm">
                    <div className="flex items-center justify-between pb-3 border-b border-slate-100">
                      <div className="flex items-center gap-2">
                        <h2 className="text-base font-bold text-slate-900">Công việc gợi ý cho bạn</h2>
                      </div>
                      <button
                        type="button"
                        onClick={() => switchTab("matching")}
                        className="flex items-center gap-1 text-xs font-bold text-[#1877F2] hover:underline cursor-pointer"
                      >
                        <span>Xem tất cả</span>
                        <span>→</span>
                      </button>
                    </div>

                    <div className="divide-y divide-slate-100">
                      {suggestedDisplayJobs.map((item) => {
                        const id = "jobId" in item ? Number(item.jobId) : Number(item.id)
                        const title = item.title
                        const company = item.companyName
                        const avatar = "companyAvatarUrl" in item ? item.companyAvatarUrl : undefined
                        const salary = (item as any).salaryDisplay || formatShiftSalaryVi((item as any).salary ?? item.salaryPerHour, (item as any).salaryType, item.title)
                        const address = item.address || "Hà Nội"
                        const matchScore = "matchScore" in item ? item.matchScore : undefined

                        return (
                          <a
                            key={id}
                            href={`/job/${id}`}
                            className="group flex items-center justify-between gap-3 py-3.5 hover:bg-slate-50/70 rounded-xl px-2 transition-colors cursor-pointer"
                          >
                            <div className="flex items-center gap-3 min-w-0">
                              {avatar ? (
                                <img
                                  src={avatar}
                                  alt={company}
                                  className="size-10 rounded-xl object-cover shrink-0 shadow-2xs"
                                />
                              ) : (
                                <div className="grid size-10 text-sm shrink-0 place-items-center rounded-xl bg-gradient-to-br from-purple-500 to-indigo-600 font-bold text-white shadow-2xs">
                                  {company ? company.charAt(0).toUpperCase() : "CJ"}
                                </div>
                              )}
                              <div className="min-w-0">
                                <div className="flex items-center gap-1.5">
                                  <span
                                    onMouseEnter={(e) =>
                                      handleCardHoverStart(
                                        {
                                          id,
                                          title,
                                          companyName: company,
                                          companyAvatarUrl: avatar,
                                          address,
                                          salaryPerHour: item.salaryPerHour,
                                          salaryType: (item as any).salaryType,
                                          salary: (item as any).salary,
                                          salaryDisplay: (item as any).salaryDisplay,
                                          urgent: Boolean(item.urgent),
                                          matchScore,
                                        },
                                        e.currentTarget.closest("a")?.getBoundingClientRect() ??
                                          e.currentTarget.getBoundingClientRect(),
                                      )
                                    }
                                    onMouseLeave={scheduleClosePreview}
                                    className="font-bold text-sm text-slate-900 hover:text-[#1877F2] transition truncate"
                                  >
                                    {title}
                                  </span>
                                  {matchScore != null && matchScore > 0 && (
                                    <span className="inline-flex shrink-0 items-center rounded-full bg-purple-100 px-1.5 py-0.2 text-[10px] font-bold text-purple-700">
                                      {Math.round(matchScore)}%
                                    </span>
                                  )}
                                </div>
                                <div className="text-xs text-slate-500 truncate">{company}</div>
                              </div>
                            </div>
                            <div className="flex items-center gap-3 shrink-0">
                              <div className="text-right">
                                <div className="font-bold text-sm text-[#059669]">{salary}</div>
                                <div className="flex items-center justify-end gap-1 text-xs text-slate-500 truncate max-w-[130px]">
                                  <svg viewBox="0 0 24 24" className="size-3 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2">
                                    <path strokeLinecap="round" strokeLinejoin="round" d="M12 21c-4.418-5.373-7-8.988-7-12a7 7 0 1 1 14 0c0 3.012-2.582 6.627-7 12z" />
                                    <circle cx="12" cy="9" r="2.5" />
                                  </svg>
                                  <span className="truncate">{(address || "Hà Nội").split(",").slice(-2).join(",").trim() || address || "Hà Nội"}</span>
                                </div>
                              </div>
                              <button
                                type="button"
                                onClick={(e) => handleToggleSave(e, id)}
                                className="size-7 grid place-items-center rounded-full text-slate-400 hover:text-rose-500 hover:bg-rose-50 transition"
                              >
                                <svg
                                  viewBox="0 0 24 24"
                                  className="size-4"
                                  fill={saved.includes(id) ? "#EF4444" : "none"}
                                  stroke={saved.includes(id) ? "#EF4444" : "currentColor"}
                                  strokeWidth="2"
                                >
                                  <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                                </svg>
                              </button>
                            </div>
                          </a>
                        )
                      })}
                    </div>
                  </section>
                </div>
              </>
            )}

            {/* ============================================================== */}
            {/* KHỐI 3: DANH SÁCH VIỆC LÀM ĐẦY ĐỦ / KẾT QUẢ TÌM KIẾM           */}
            {/* ============================================================== */}
            <section className="pt-2">
              <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
                <div>
                  <h2 className="text-lg sm:text-xl font-bold text-slate-900">
                    {tabMeta.title}
                  </h2>
                  <p className="mt-0.5 text-xs sm:text-sm text-slate-500 font-medium">
                    <span data-testid="jobs-active-count-text">
                      {isMapActive && mapAppliedScopeLabel
                        ? `${activeTotalCount} việc làm còn chỗ (${mapAppliedScopeLabel})`
                        : tabMeta.countText}
                    </span>
                    <span
                      data-testid="jobs-page-badge"
                      className="ml-2.5 rounded-lg bg-slate-100 px-2.5 py-0.5 font-mono text-xs font-semibold text-slate-600"
                    >
                      Trang {page} / {activeTotalPages}
                    </span>
                  </p>
                </div>

                <div className="flex flex-wrap items-center gap-2.5">
                  {isPublicDiscoveryTab && (
                    <div role="group" aria-label="Kiểu xem" className="inline-flex rounded-xl border border-slate-200 bg-white p-0.5 shadow-2xs">
                      {([["list", "☰ Danh sách"], ["map", "🗺 Bản đồ"]] as const).map(([mode, label]) => (
                        <button
                          key={mode}
                          type="button"
                          data-testid={`jobs-view-${mode}`}
                          aria-pressed={viewMode === mode}
                          onClick={() => changeViewMode(mode)}
                          className={`cursor-pointer rounded-[10px] px-3 py-1.5 text-xs font-bold transition ${
                            viewMode === mode ? "bg-[#1847c6] text-white" : "text-[#1847c6] hover:bg-slate-50"
                          }`}
                        >
                          {label}
                        </button>
                      ))}
                    </div>
                  )}

                  <span className="text-xs text-slate-500">Sắp xếp:</span>
                  <select
                    value={sort}
                    onChange={(e) => {
                      setSort(e.target.value)
                      setPage(1)
                    }}
                    className="rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 outline-none cursor-pointer hover:border-slate-300"
                  >
                    <option value="new">Mới nhất</option>
                    <option value="pay">Lương cao nhất</option>
                    {activeTab === "matching" && <option value="match">Phù hợp nhất</option>}
                  </select>
                </div>
              </div>

              {isMapActive ? (
                <div
                  data-testid="jobs-map-split-view"
                  className="space-y-6"
                >
                  {/* BẢN ĐỒ TO RÕ TOÀN CHIỀU RỘNG PHÍA TRÊN */}
                  <div ref={mapSectionRef}>
                    <JobMapExplorer
                      explorerRef={mapExplorerRef}
                      initialJourney={initialJourney}
                      filters={mapDiscoveryFilters}
                      sortBy={mapSortBy}
                      sortOrder="desc"
                      page={page}
                      pageSize={PER}
                      onPageChange={setPage}
                      hoveredJobId={hoveredMapJobId}
                      visibleListJobIds={currentCatalogItems.map((j) => j.id)}
                      onDiscoverySnapshot={handleMapDiscoverySnapshot}
                      onJourneyEvaluationChange={setJourneyEvaluation}
                      onAdminAreaSelect={(sel: AdminAreaSelectionChange) => {
                        setProvinceCode(sel.provinceCode === "all" ? "" : sel.provinceCode)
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
                      }}
                      heightClassName="h-[580px] lg:h-[660px]"
                    />
                  </div>

                  {/* DANH SÁCH VIỆC LÀM DẠNG LƯỚI RỘNG RÃI NGAY BÊN DƯỚI BẢN ĐỒ */}
                  <div className="space-y-4">
                    {currentCatalogItems.length === 0 ? (
                      <div className="rounded-3xl border border-dashed border-slate-200 bg-white p-10 text-center shadow-xs">
                        <h3 className="text-base font-bold text-slate-900">
                          {page > 1
                            ? `Trang ${page} hiện không còn việc làm phù hợp`
                            : "Không có việc làm tại chỗ khớp điều kiện trong vùng đang chọn"}
                        </h3>
                        <p className="mt-1.5 text-xs text-slate-500">
                          {page > 1
                            ? "Danh sách kết quả có thể vừa thay đổi. Bạn có thể quay về trang trước để xem các tin còn tuyển."
                            : "Bạn có thể kéo bản đồ sang khu vực khác rồi bấm “Tìm trong khung bản đồ này” hoặc nới bộ lọc."}
                        </p>
                        <div className="mt-4 flex flex-wrap items-center justify-center gap-2">
                          {page > 1 && (
                            <button
                              type="button"
                              data-testid="jobs-prev-page"
                              aria-label="Trang trước"
                              onClick={() => setPage((p) => Math.max(1, p - 1))}
                              className="inline-flex items-center gap-1 rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-bold text-slate-800 hover:bg-slate-50 transition cursor-pointer"
                            >
                              ← Trang trước
                            </button>
                          )}
                          <button
                            type="button"
                            onClick={clear}
                            className="inline-flex items-center gap-2 rounded-xl bg-slate-900 px-5 py-2 text-xs font-bold text-white hover:bg-slate-800 transition cursor-pointer"
                          >
                            Đặt lại bộ lọc
                          </button>
                        </div>
                      </div>
                    ) : (
                      <>
                        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                          {currentCatalogItems.map((job) => {
                            const journeyEval = journeyEvaluationMap.get(job.id)
                            return (
                              <div
                                key={job.id}
                                data-testid={`split-job-card-${job.id}`}
                                onMouseEnter={() => setHoveredMapJobId(job.id)}
                                onMouseLeave={() => setHoveredMapJobId(null)}
                                className="flex flex-col gap-1.5"
                              >
                                <div className="shrink-0">
                                  <HomeStyleJobCard
                                    job={job}
                                    onShowRoute={(jobId) => {
                                      mapExplorerRef.current?.openJourneyForJob(jobId)
                                      mapSectionRef.current?.scrollIntoView({ behavior: "smooth", block: "start" })
                                    }}
                                    onHoverStart={handleCardHoverStart}
                                    onHoverEnd={scheduleClosePreview}
                                    isPreviewActive={previewState?.job.id === job.id}
                                  />
                                </div>
                                {journeyEval && journeyEvaluation && (
                                  <JourneyVerdictCard
                                    evaluation={journeyEval}
                                    travelMode={journeyEvaluation.travelMode}
                                    compact
                                    onShowRoute={(occurrence) => {
                                      mapExplorerRef.current?.showRoute(job.id, occurrence)
                                      mapSectionRef.current?.scrollIntoView({ behavior: "smooth", block: "start" })
                                    }}
                                  />
                                )}
                              </div>
                            )
                          })}
                        </div>

                        <div className="flex items-center justify-between border-t border-slate-200/80 pt-3">
                          <button
                            type="button"
                            data-testid="jobs-prev-page"
                            aria-label="Trang trước"
                            disabled={page <= 1}
                            onClick={() => setPage((p) => Math.max(1, p - 1))}
                            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-bold text-slate-700 shadow-2xs hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                          >
                            ← Trang trước
                          </button>
                          <div className="flex items-center gap-1 text-xs font-semibold text-slate-600">
                            <span>Trang</span>
                            <span className="font-bold text-slate-900">{page}</span>
                            <span>/</span>
                            <span>{activeTotalPages}</span>
                          </div>
                          <button
                            type="button"
                            data-testid="jobs-next-page"
                            aria-label="Trang sau"
                            disabled={page >= activeTotalPages}
                            onClick={() => setPage((p) => Math.min(activeTotalPages, p + 1))}
                            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-bold text-slate-700 shadow-2xs hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                          >
                            Trang sau →
                          </button>
                        </div>
                      </>
                    )}
                  </div>
                </div>
              ) : activeTab === "matching" && !user ? (
                <div className="rounded-3xl border border-dashed border-purple-200 bg-white p-10 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-purple-50 grid place-items-center text-purple-600 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <circle cx="12" cy="12" r="9" />
                      <circle cx="12" cy="12" r="5" />
                      <circle cx="12" cy="12" r="1" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Vui lòng đăng nhập để sử dụng tính năng gợi ý việc làm phù hợp
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Hệ thống cần biết lịch rảnh học tập và tiêu chí công việc của bạn để đưa ra những gợi ý chính xác nhất.
                  </p>
                  <a
                    href="/login?next=jobs?tab=matching"
                    className="mt-5 inline-flex items-center gap-2 rounded-xl bg-purple-600 px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-purple-700 transition"
                  >
                    <span>Đăng nhập ngay</span>
                    <span>→</span>
                  </a>
                </div>
              ) : activeTab === "saved" && !user ? (
                <div className="rounded-3xl border border-dashed border-rose-200 bg-white p-10 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-rose-50 grid place-items-center text-rose-500 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <path strokeLinecap="round" strokeLinejoin="round" d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Vui lòng đăng nhập để xem danh sách việc làm đã theo dõi
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Đăng nhập giúp bạn đồng bộ danh sách việc làm đã thả tim trên mọi thiết bị.
                  </p>
                  <a
                    href="/login?next=jobs?tab=saved"
                    className="mt-5 inline-flex items-center gap-2 rounded-xl bg-rose-600 px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-rose-700 transition"
                  >
                    <span>Đăng nhập ngay</span>
                    <span>→</span>
                  </a>
                </div>
              ) : activeTab === "saved" && user && currentCatalogItems.length === 0 ? (
                <div className="rounded-3xl border border-dashed border-slate-200 bg-white p-12 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-slate-100 grid place-items-center text-slate-400 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <path strokeLinecap="round" strokeLinejoin="round" d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Bạn chưa theo dõi việc làm nào
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Hãy bấm vào nút "Lưu tin" ở bất kỳ tin tuyển dụng nào để theo dõi tại đây.
                  </p>
                  <button
                    type="button"
                    onClick={() => switchTab("all")}
                    className="mt-5 inline-flex items-center gap-2 rounded-xl bg-[#1877F2] px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-blue-700 transition cursor-pointer"
                  >
                    <span>Khám phá việc làm ngay</span>
                    <span>→</span>
                  </button>
                </div>
              ) : activeTab === "matching" && user && loadingMatching ? (
                <div className="grid gap-4 sm:grid-cols-2" aria-busy="true">
                  {[1, 2, 3, 4].map((i) => (
                    <div key={i} className="h-44 rounded-3xl border border-[#e3e9f6] bg-white p-5 animate-pulse">
                      <div className="h-5 w-3/4 rounded bg-slate-200" />
                      <div className="mt-3 h-4 w-1/2 rounded bg-slate-100" />
                      <div className="mt-6 h-4 w-1/3 rounded bg-slate-100" />
                    </div>
                  ))}
                </div>
              ) : activeTab === "matching" && user && matchingError ? (
                <div role="alert" className="rounded-3xl border border-rose-200 bg-rose-50/70 p-10 text-center shadow-xs">
                  <h3 className="text-base font-bold text-rose-800">{matchingError}</h3>
                  <button
                    type="button"
                    onClick={() => setMatchingReloadKey((k) => k + 1)}
                    className="mt-4 inline-flex items-center gap-2 rounded-xl bg-rose-600 px-5 py-2 text-xs font-bold text-white hover:bg-rose-700 transition cursor-pointer"
                  >
                    Thử lại
                  </button>
                </div>
              ) : activeTab === "matching" && user && currentCatalogItems.length === 0 ? (
                <div className="rounded-3xl border border-dashed border-purple-200 bg-white p-12 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-purple-50 grid place-items-center text-purple-600 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <circle cx="12" cy="12" r="9" />
                      <circle cx="12" cy="12" r="5" />
                      <circle cx="12" cy="12" r="1" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Chưa có công việc khớp với bộ lọc và lịch học hiện tại
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Bạn có thể mở thêm khung giờ nhận việc trong tuần hoặc nới lỏng các tiêu chí lọc để xem thêm việc làm.
                  </p>
                  <div className="mt-5 flex flex-wrap items-center justify-center gap-3">
                    <a
                      href="/schedule"
                      className="inline-flex items-center gap-1.5 rounded-xl bg-emerald-600 px-5 py-2.5 text-xs font-bold text-white hover:bg-emerald-700 transition"
                    >
                      <span>Cập nhật khung giờ rảnh</span>
                    </a>
                    <a
                      href="/preferences"
                      className="inline-flex items-center gap-1.5 rounded-xl border border-purple-300 bg-white px-5 py-2.5 text-xs font-bold text-purple-700 hover:bg-purple-50 transition"
                    >
                      <span>Chỉnh tiêu chí</span>
                    </a>
                    <button
                      type="button"
                      onClick={clear}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-5 py-2.5 text-xs font-bold text-slate-700 hover:bg-slate-50 transition cursor-pointer"
                    >
                      <span>Xóa bộ lọc</span>
                    </button>
                  </div>
                </div>
              ) : currentCatalogItems.length === 0 ? (
                <div className="rounded-3xl border border-dashed border-slate-200 bg-white p-12 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-slate-100 grid place-items-center text-slate-400 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <circle cx="11" cy="11" r="7" />
                      <path strokeLinecap="round" strokeLinejoin="round" d="m21 21-4.35-4.35" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    {page > 1 ? `Trang ${page} hiện không còn việc làm phù hợp` : "Không tìm thấy việc làm phù hợp"}
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    {page > 1
                      ? "Danh sách kết quả có thể vừa thay đổi. Bạn có thể quay lại trang trước để xem các tin còn tuyển."
                      : "Hãy thử tìm kiếm với từ khóa khác hoặc điều chỉnh lại các tiêu chí trong bộ lọc."}
                  </p>
                  <div className="mt-5 flex flex-wrap items-center justify-center gap-2">
                    {page > 1 && (
                      <button
                        type="button"
                        data-testid="jobs-prev-page"
                        aria-label="Trang trước"
                        onClick={() => setPage((p) => Math.max(1, p - 1))}
                        className="inline-flex items-center gap-1 rounded-xl border border-slate-300 bg-white px-5 py-2.5 text-sm font-bold text-slate-800 hover:bg-slate-50 transition cursor-pointer"
                      >
                        ← Trang trước
                      </button>
                    )}
                    <button
                      type="button"
                      onClick={clear}
                      className="inline-flex items-center gap-2 rounded-xl bg-slate-900 px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-slate-800 transition cursor-pointer"
                    >
                      <span>Đặt lại bộ lọc</span>
                    </button>
                  </div>
                </div>
              ) : (
                <>
                  {/* GRID CÁC VIỆC LÀM (CATALOG CARDS - GIỐNG Ô TRANG HOME) */}
                  <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                    {currentCatalogItems.map((job) => (
                      <HomeStyleJobCard
                        key={job.id}
                        job={job}
                        onHoverStart={handleCardHoverStart}
                        onHoverEnd={scheduleClosePreview}
                        isPreviewActive={previewState?.job.id === job.id}
                      />
                    ))}
                  </div>

                  {/* PHÂN TRANG (PAGINATION) */}
                  <div className="mt-8 flex items-center justify-between border-t border-slate-200/80 pt-4">
                    <button
                      type="button"
                      aria-label="Trang trước"
                      disabled={page <= 1}
                      onClick={() => setPage((p) => Math.max(1, p - 1))}
                      className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-bold text-slate-700 shadow-2xs hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                    >
                      ← Trang trước
                    </button>
                    <div className="flex items-center gap-1 text-xs font-semibold text-slate-600">
                      <span>Trang</span>
                      <span className="font-bold text-slate-900">{page}</span>
                      <span>/</span>
                      <span>{activeTotalPages}</span>
                    </div>
                    <button
                      type="button"
                      aria-label="Trang sau"
                      disabled={page >= activeTotalPages}
                      onClick={() => setPage((p) => Math.min(activeTotalPages, p + 1))}
                      className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-bold text-slate-700 shadow-2xs hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                    >
                      Trang sau →
                    </button>
                  </div>
                </>
              )}
            </section>
          </main>
        </div>
      </div>

      {/* ==================== MOBILE FILTER DRAWER (< lg) ==================== */}
      {mobileFilterOpen && (
        <div
          id="mobile-jobs-filter-drawer"
          role="dialog"
          aria-modal="true"
          aria-label="Bộ lọc tìm kiếm việc làm"
          className="fixed inset-0 z-50 flex items-end sm:items-center sm:justify-center lg:hidden"
        >
          <div
            className="fixed inset-0 bg-slate-900/45 backdrop-blur-xs"
            onClick={() => setMobileFilterOpen(false)}
            aria-hidden="true"
          />
          <div className="relative z-10 flex w-full max-h-[85vh] flex-col rounded-t-3xl sm:max-w-md sm:rounded-3xl border border-rule/80 bg-white shadow-2xl overflow-hidden">
            <div className="flex shrink-0 items-center justify-between gap-2 border-b border-rule/60 px-5 py-4">
              <div className="flex items-center gap-2">
                <span className="grid size-8 shrink-0 place-items-center rounded-xl bg-sky/80 text-brand">
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.1" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3" />
                  </svg>
                </span>
                <h2 className="font-display text-base font-bold text-navy">Bộ lọc</h2>
                {activeFilterCount > 0 && (
                  <span className="grid min-w-5 h-5 place-items-center rounded-full bg-brand px-1.5 text-[11px] font-extrabold text-white tabular-nums">
                    {activeFilterCount}
                  </span>
                )}
              </div>
              <div className="flex items-center gap-1.5">
                <button
                  type="button"
                  onClick={clear}
                  className={`rounded-full px-2.5 py-1 text-xs font-bold transition cursor-pointer ${
                    activeFilterCount > 0
                      ? "bg-sky/60 text-brand hover:bg-sky"
                      : "text-ink-soft/75 hover:bg-snow hover:text-navy"
                  }`}
                >
                  Đặt lại
                </button>
                <button
                  type="button"
                  onClick={() => setMobileFilterOpen(false)}
                  aria-label="Đóng bộ lọc"
                  className="grid size-8 place-items-center rounded-full text-slate-500 hover:bg-slate-100 hover:text-navy transition cursor-pointer"
                >
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M18 6 6 18M6 6l12 12" />
                  </svg>
                </button>
              </div>
            </div>

            <div className="flex-1 overflow-y-auto px-5 py-4 space-y-4 custom-scrollbar">
              {filterGroupsContent}
            </div>

            <div className="shrink-0 border-t border-rule/60 bg-white px-5 py-3.5">
              <button
                type="button"
                onClick={() => setMobileFilterOpen(false)}
                className="w-full rounded-2xl bg-brand py-2.5 text-sm font-bold text-white shadow-xs hover:bg-brand/90 active:scale-[0.99] transition cursor-pointer"
              >
                Xem kết quả{activeTotalCount > 0 ? ` (${activeTotalCount})` : ""}
              </button>
            </div>
          </div>
        </div>
      )}

      {previewState && (
        <JobQuickPreviewPopover
          job={previewState.job}
          detail={previewDetail}
          loading={previewLoading}
          position={previewState.position}
          onMouseEnter={keepPreviewOpen}
          onMouseLeave={scheduleClosePreview}
        />
      )}
    </div>
  )
}
