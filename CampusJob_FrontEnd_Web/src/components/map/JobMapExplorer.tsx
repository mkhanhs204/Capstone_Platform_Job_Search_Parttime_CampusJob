import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import * as maplibregl from "maplibre-gl"
import maplibreglWorker from "maplibre-gl/dist/maplibre-gl-worker.mjs?url"
import "maplibre-gl/dist/maplibre-gl.css"
import {
  buildGridCellsGeoJson,
  buildLocationsGeoJson,
  buildRadiusCircleGeoJson,
  createSequencedRequestTracker,
  jobDiscoveryApi,
  normalizeJobTypeTag,
  resolveRadiusZoom,
  type AppliedDiscoveryScopeDto,
  type AreaCountItemDto,
  type CampusReferenceDto,
  type GetLocationJobsResponse,
  type JobDiscoveryFilterDto,
  type JobDiscoveryGeoMode,
  type JobDiscoveryTotalsDto,
  type LegacyDistrictReferenceDto,
  type MapGridCellDto,
  type MapLocationPinDto,
  type RadiusCenterDto,
  type SearchJobDiscoveryResponse,
  type ViewportBoundsDto,
  type WardReferenceDto,
} from "../../api/jobDiscovery"
import type { JobSummaryDto } from "../../api/jobs"
import {
  getDefaultLocalDateIso,
  journeysApi,
  normalizeDepartTimeToApi,
  type EvaluateJourneyResponse,
  type JourneyJobEvaluationDto,
  type JourneyTravelMode,
} from "../../api/journeys"
import { formatShiftSalaryVi, recruitersApi } from "../../api"
import { getTrackAsiaVectorStyleUrl, resolveInitialDiscoveryCamera } from "../../config/mapConfig"
import { isWebGL2Supported, MapErrorBoundary } from "../JobLocationMap"
import { JourneyPlannerBar, JourneyPlannerTrigger, type JourneyOriginDraft } from "./JourneyPlannerBar"
import { JourneyVerdictCard } from "./JourneyVerdictCard"
import JourneyAfterShiftFields, { type JourneyAfterShiftDraft } from "./JourneyAfterShiftFields"
import JourneyShiftComparison from "./JourneyShiftComparison"

try {
  maplibregl.setWorkerUrl(maplibreglWorker)
} catch {
  // Bỏ qua trong môi trường test không có Web Worker
}

const SOURCE_ID = "cjs-job-locations"
const LAYER_CLUSTERS = "cjs-clusters"
const LAYER_CLUSTER_COUNT = "cjs-cluster-count"
const LAYER_UNCLUSTERED_HALO = "cjs-unclustered-halo"
const LAYER_UNCLUSTERED_CIRCLE = "cjs-unclustered-circle"
const LAYER_UNCLUSTERED_LABEL = "cjs-unclustered-label"

const SOURCE_GRID_ID = "cjs-job-grid"
const LAYER_GRID_CIRCLE = "cjs-grid-circle"
const LAYER_GRID_COUNT = "cjs-grid-count"

const SOURCE_RADIUS_ID = "cjs-radius-circle"
const LAYER_RADIUS_FILL = "cjs-radius-fill"
const LAYER_RADIUS_LINE = "cjs-radius-line"

const SOURCE_ORIGIN_ID = "cjs-radius-origin"
const SOURCE_JOURNEY_LINK_ID = "cjs-journey-link"
const LAYER_ORIGIN_POINT = "cjs-radius-origin-point"

const STYLE_LOAD_TIMEOUT_MS = 10_000
const RADIUS_CHOICES = [3, 7, 10] as const

export interface AdminAreaSelectionChange {
  provinceCode: string
  wardCode?: string
  wardName?: string
  legacyDistrictCode?: string
  legacyDistrictName?: string
}

declare global {
  interface Window {
    __CJS_FORCE_DISABLE_WEBGL?: boolean
    __CJS_FORCE_GRID_MODE?: boolean
    __CJS_MAP_TEST_API?: {
      triggerViewportMove: (bounds: ViewportBoundsDto) => void
      selectLocationPin: (locationKey: string) => void
      setCustomOrigin: (lat: number, lng: number, label: string, radiusKm?: number) => void
    }
  }
}

export interface JobMapExplorerProps {
  filters: JobDiscoveryFilterDto
  sortBy: string
  sortOrder: "asc" | "desc"
  page: number
  pageSize: number
  onPageChange: (nextPage: number) => void
  hoveredJobId?: number | null
  visibleListJobIds?: number[]
  onDiscoverySnapshot?: (response: SearchJobDiscoveryResponse, locations: MapLocationPinDto[]) => void
  onJourneyEvaluationChange?: (response: EvaluateJourneyResponse | null) => void
  onAdminAreaSelect?: (selection: AdminAreaSelectionChange) => void
  heightClassName?: string
  /** "fullscreen": phủ kín toàn màn hình không viền bo (dùng cho Dialog từ Trang chủ); "embedded": thẻ bo góc trên trang */
  layout?: "embedded" | "fullscreen"
  /** Khoảng trống phía dưới dành cho Bottom Sheet khi ở chế độ fullscreen */
  bottomInsetClassName?: string
}

function canRenderWebGlMap(): boolean {
  if (typeof window === "undefined") return false
  if (window.__CJS_FORCE_DISABLE_WEBGL === true) return false
  return isWebGL2Supported()
}

function formatJobSalarySummary(job: JobSummaryDto): string {
  const rawDisplay = (job as unknown as { salaryDisplay?: string }).salaryDisplay
  if (rawDisplay) return rawDisplay
  const rawSalary = (job as unknown as { salary?: number | null }).salary ?? job.salaryPerHour
  return formatShiftSalaryVi(rawSalary ?? undefined, (job as unknown as { salaryType?: string | number }).salaryType, job.title)
}

function formatJobTypeBadge(jobType: string | number | undefined): { text: string; bg: string; fg: string } {
  const tag = normalizeJobTypeTag(jobType)
  if (tag === "RecurringParttime") {
    return { text: "Lịch cố định tuần", bg: "bg-purple-100", fg: "text-purple-700" }
  }
  if (tag === "ProjectDeadline") {
    return { text: "Theo dự án", bg: "bg-emerald-100", fg: "text-emerald-700" }
  }
  return { text: "Ca lẻ linh hoạt", bg: "bg-blue-100", fg: "text-blue-700" }
}

const DEFAULT_FALLBACK_CAMPUSES: CampusReferenceDto[] = [
  {
    id: 1,
    code: "vnu-xuan-thuy",
    universityName: "Đại học Quốc gia Hà Nội",
    campusName: "Cơ sở 144 Xuân Thủy",
    shortLabel: "ĐHQGHN - Cổng Xuân Thủy",
    address: "144 Xuân Thủy, Cầu Giấy, Hà Nội",
    provinceCode: "01",
    wardCode: "00166",
    legacyDistrictCode: "005",
    latitude: 21.0375,
    longitude: 105.7845,
  },
  {
    id: 2,
    code: "hvnh-chua-boc",
    universityName: "Học viện Ngân hàng",
    campusName: "Trụ sở chính 12 Chùa Bộc",
    shortLabel: "HV Ngân hàng - Chùa Bộc",
    address: "12 Chùa Bộc, Đống Đa, Hà Nội",
    provinceCode: "01",
    legacyDistrictCode: "006",
    latitude: 21.0091,
    longitude: 105.8286,
  },
  {
    id: 3,
    code: "hust-giai-phong",
    universityName: "Đại học Bách khoa Hà Nội",
    campusName: "Cổng Giải Phóng",
    shortLabel: "ĐH Bách khoa HN - Giải Phóng",
    address: "Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội",
    provinceCode: "01",
    legacyDistrictCode: "007",
    latitude: 21.0051,
    longitude: 105.8433,
  },
]

export function JobMapExplorer({
  filters,
  sortBy,
  sortOrder,
  page,
  pageSize,
  onPageChange,
  hoveredJobId,
  visibleListJobIds,
  onDiscoverySnapshot,
  onJourneyEvaluationChange,
  onAdminAreaSelect,
  heightClassName = "h-[640px]",
  layout = "embedded",
  bottomInsetClassName,
}: JobMapExplorerProps) {
  const isFullscreen = layout === "fullscreen"
  const effectiveBottomInset = bottomInsetClassName ?? (isFullscreen ? "bottom-20" : "bottom-3")
  const [legendOpen, setLegendOpen] = useState(false)
  const mapContainerRef = useRef<HTMLDivElement | null>(null)
  const mapRef = useRef<maplibregl.Map | null>(null)
  const searchTrackerRef = useRef(createSequencedRequestTracker())
  const locationTrackerRef = useRef(createSequencedRequestTracker())
  const journeyTrackerRef = useRef(createSequencedRequestTracker())
  const suppressNextMovePromptRef = useRef(false)

  const [geoMode, setGeoMode] = useState<JobDiscoveryGeoMode>("AdminArea")
  const [appliedViewport, setAppliedViewport] = useState<ViewportBoundsDto | null>(null)
  const [pendingViewport, setPendingViewport] = useState<ViewportBoundsDto | null>(null)
  const [currentZoom, setCurrentZoom] = useState<number>(12.0)

  // Trạng thái Mốc 2: Quanh một điểm (Trường / Nhà-Trọ tạm / GPS) & Hành chính kép (Phường mới / Quận cũ)
  const [campuses, setCampuses] = useState<CampusReferenceDto[]>(DEFAULT_FALLBACK_CAMPUSES)
  const [originKind, setOriginKind] = useState<"campus" | "home" | "gps">("campus")
  const [selectedCampusCode, setSelectedCampusCode] = useState<string>("vnu-xuan-thuy")
  const [radiusKm, setRadiusKm] = useState<number>(3)
  const [homeOrigin, setHomeOrigin] = useState<{ latitude: number; longitude: number; label: string } | null>(null)
  const [gpsOrigin, setGpsOrigin] = useState<{ latitude: number; longitude: number; label: string } | null>(null)
  const [pickingHomeOnMap, setPickingHomeOnMap] = useState(false)
  const [homeAddressDraft, setHomeAddressDraft] = useState("")
  const [locatingOrigin, setLocatingOrigin] = useState(false)
  const [originNotice, setOriginNotice] = useState<string | null>(null)

  // Ghi đè khu vực cục bộ khi component cha không truyền onAdminAreaSelect (ví dụ trong Dialog nhanh)
  const [localAreaOverride, setLocalAreaOverride] = useState<AdminAreaSelectionChange | null>(null)
  const [areaSearchText, setAreaSearchText] = useState("")
  const [areaSuggestionsOpen, setAreaSuggestionsOpen] = useState(false)
  const [suggestedWards, setSuggestedWards] = useState<WardReferenceDto[]>([])
  const [suggestedLegacyDistricts, setSuggestedLegacyDistricts] = useState<LegacyDistrictReferenceDto[]>([])
  const [areaCountLevel, setAreaCountLevel] = useState<"legacyDistrict" | "ward">("legacyDistrict")
  const [areaCounts, setAreaCounts] = useState<AreaCountItemDto[]>([])

  const [responseMode, setResponseMode] = useState<"points" | "grid">("points")
  const [appliedScope, setAppliedScope] = useState<AppliedDiscoveryScopeDto>({
    geoMode: "AdminArea",
    scopeLabel: filters.provinceName || "Toàn quốc",
  })
  const [totals, setTotals] = useState<JobDiscoveryTotalsDto>({
    locationCount: 0,
    jobCount: 0,
    openShiftCount: 0,
    openVacancies: 0,
    remoteJobCount: 0,
  })
  const [locations, setLocations] = useState<MapLocationPinDto[]>([])
  const [gridCells, setGridCells] = useState<MapGridCellDto[]>([])
  const locationsRef = useRef<MapLocationPinDto[]>([])
  const gridCellsRef = useRef<MapGridCellDto[]>([])

  const [searching, setSearching] = useState(true)
  const [searchError, setSearchError] = useState<string | null>(null)

  const [mapStatus, setMapStatus] = useState<"initializing" | "ready" | "fallback">(() =>
    canRenderWebGlMap() ? "initializing" : "fallback",
  )
  const [mapRetryCount, setMapRetryCount] = useState(0)

  const [selectedLocationKey, setSelectedLocationKey] = useState<string | null>(null)
  const [selectedPinDetail, setSelectedPinDetail] = useState<GetLocationJobsResponse | null>(null)
  const [loadingPinDetail, setLoadingPinDetail] = useState(false)
  const [pinDetailError, setPinDetailError] = useState<string | null>(null)

  // Trạng thái Mốc 3: Đánh giá hành trình 1 chặng tới ca làm (chỉ lưu tạm trong phiên xem)
  const [journeyOpen, setJourneyOpen] = useState(false)
  const [journeyOrigin, setJourneyOrigin] = useState<JourneyOriginDraft | null>(() => {
    const first = DEFAULT_FALLBACK_CAMPUSES[0]
    return first
      ? { latitude: first.latitude, longitude: first.longitude, label: first.shortLabel, source: "campus" }
      : null
  })
  const journeyOneLegOriginRef = useRef<JourneyOriginDraft | null>(null)
  const [pickingJourneyOriginOnMap, setPickingJourneyOriginOnMap] = useState(false)
  const [pickingJourneyDestinationOnMap, setPickingJourneyDestinationOnMap] = useState(false)
  const [journeyAfterShift, setJourneyAfterShift] = useState<JourneyAfterShiftDraft | null>(null)
  const [journeyLinkedJob, setJourneyLinkedJob] = useState<JourneyJobEvaluationDto | null>(null)
  const [journeyWorkDate, setJourneyWorkDate] = useState<string>(() => filters.workDate || getDefaultLocalDateIso())
  const [journeyDepartTime, setJourneyDepartTime] = useState<string>("17:15")
  const [journeyTravelMode, setJourneyTravelMode] = useState<JourneyTravelMode>("moto")
  const [journeyBufferMinutes, setJourneyBufferMinutes] = useState<number>(10)
  const [journeyEvaluating, setJourneyEvaluating] = useState(false)
  const [journeyError, setJourneyError] = useState<string | null>(null)
  const [journeyResult, setJourneyResult] = useState<EvaluateJourneyResponse | null>(null)
  const [journeyEvalSig, setJourneyEvalSig] = useState<string>("")

  // Kết hợp bộ lọc từ cha với lựa chọn hành chính cục bộ (nếu có)
  const effectiveFilters = useMemo<JobDiscoveryFilterDto>(() => {
    if (!localAreaOverride) return filters
    return {
      ...filters,
      provinceCode: localAreaOverride.provinceCode || filters.provinceCode,
      wardCode: localAreaOverride.wardCode,
      districtName: localAreaOverride.wardName,
      legacyDistrictCode: localAreaOverride.legacyDistrictCode,
      legacyDistrictName: localAreaOverride.legacyDistrictName,
    }
  }, [filters, localAreaOverride])

  const activeRadiusCenter = useMemo<RadiusCenterDto | null>(() => {
    if (geoMode !== "Radius") return null
    if (originKind === "campus") {
      const campus = campuses.find((c) => c.code === selectedCampusCode) ?? campuses[0]
      if (!campus) return null
      return {
        latitude: campus.latitude,
        longitude: campus.longitude,
        radiusKm,
        centerLabel: campus.shortLabel,
        originKind: "campus",
      }
    }
    if (originKind === "home") {
      return homeOrigin
        ? {
            latitude: homeOrigin.latitude,
            longitude: homeOrigin.longitude,
            radiusKm,
            centerLabel: homeOrigin.label,
            originKind: "home",
          }
        : null
    }
    if (originKind === "gps") {
      return gpsOrigin
        ? {
            latitude: gpsOrigin.latitude,
            longitude: gpsOrigin.longitude,
            radiusKm,
            centerLabel: gpsOrigin.label,
            originKind: "gps",
          }
        : null
    }
    return null
  }, [geoMode, originKind, campuses, selectedCampusCode, radiusKm, homeOrigin, gpsOrigin])

  const fallbackJourneyOrigin = useMemo<JourneyOriginDraft | null>(() => {
    if (activeRadiusCenter) {
      return {
        latitude: activeRadiusCenter.latitude,
        longitude: activeRadiusCenter.longitude,
        label: activeRadiusCenter.centerLabel || "Tâm tìm kiếm đang chọn",
        source: activeRadiusCenter.originKind === "campus" ? "campus" : "radius",
      }
    }
    const campus = campuses.find((item) => item.code === selectedCampusCode) ?? campuses[0]
    return campus
      ? { latitude: campus.latitude, longitude: campus.longitude, label: campus.shortLabel, source: "campus" }
      : null
  }, [activeRadiusCenter, campuses, selectedCampusCode])

  const filtersKey = useMemo(() => JSON.stringify(effectiveFilters), [effectiveFilters])
  const radiusKey = useMemo(() => JSON.stringify(activeRadiusCenter), [activeRadiusCenter])
  const scopeAndFiltersKey = useMemo(
    () => JSON.stringify({ geoMode, appliedViewport, activeRadiusCenter, effectiveFilters }),
    [geoMode, appliedViewport, activeRadiusCenter, effectiveFilters],
  )

  const changeJourneyWorkDate = (date: string) => {
    if (date === journeyWorkDate) return
    setJourneyWorkDate(date)
    if (journeyAfterShift?.mustArriveByAt) {
      setJourneyAfterShift({ ...journeyAfterShift, mustArriveByAt: "" })
    }
    setJourneyError(null)
  }

  useEffect(() => {
    if (filters.workDate) changeJourneyWorkDate(filters.workDate)
  }, [filters.workDate])

  // Tự đồng bộ điểm xuất phát hành trình khi người dùng đổi tâm tìm kiếm bán kính (nếu chưa chấm điểm đi riêng)
  useEffect(() => {
    if (!journeyAfterShift && geoMode === "Radius" && activeRadiusCenter) {
      setJourneyOrigin((prev) => prev?.source === "map-pin" ? prev : fallbackJourneyOrigin)
    }
  }, [geoMode, radiusKey])

  // Tập các jobId hiển thị trên danh sách + bản đồ + ngăn ghim để đánh giá 1 lượt
  const journeyCandidateJobIds = useMemo<number[]>(() => {
    const ordered: number[] = []
    const seen = new Set<number>()
    const addId = (id?: number) => {
      if (id && id > 0 && !seen.has(id)) {
        seen.add(id)
        ordered.push(id)
      }
    }
    if (selectedPinDetail?.items) {
      for (const j of selectedPinDetail.items) addId(j.id)
    }
    if (visibleListJobIds) {
      for (const id of visibleListJobIds) addId(id)
    }
    for (const loc of locations) {
      for (const preview of loc.previewJobs) addId(preview.jobId)
    }
    return ordered.slice(0, 120)
  }, [selectedPinDetail, visibleListJobIds, locations])

  const buildJourneySignature = useCallback(
    (origin: JourneyOriginDraft | null, workDate: string) =>
      JSON.stringify({
        scope: appliedScope,
        filters: filtersKey,
        origin: origin ? { lat: origin.latitude, lng: origin.longitude } : null,
        workDate,
        departTime: journeyDepartTime,
        travelMode: journeyTravelMode,
        bufferMinutes: journeyBufferMinutes,
        afterShift: journeyAfterShift,
      }),
    [appliedScope, filtersKey, journeyDepartTime, journeyTravelMode, journeyBufferMinutes, journeyAfterShift],
  )
  const currentJourneySig = buildJourneySignature(journeyOrigin, journeyWorkDate)

  const journeyIsStale = Boolean(journeyResult && journeyEvalSig !== currentJourneySig)

  // P2: Khi người dùng đổi phương tiện, giờ, ngày hoặc điểm đi (journeyIsStale = true),
  // ẩn ngay kết luận cũ trên từng thẻ việc ở cả cột trái (Jobs.tsx) lẫn ngăn chi tiết ghim cho đến khi có kết quả mới.
  const journeyEvaluationMap = useMemo(() => {
    const map = new Map<number, JourneyJobEvaluationDto>()
    if (journeyResult?.results && !journeyIsStale) {
      for (const item of journeyResult.results) {
        map.set(item.jobId, item)
      }
    }
    return map
  }, [journeyResult, journeyIsStale])

  useEffect(() => {
    onJourneyEvaluationChange?.(journeyIsStale ? null : journeyResult)
  }, [journeyResult, journeyIsStale, onJourneyEvaluationChange])

  const evaluateJourneyNow = useCallback(
    async (overrides?: { workDate?: string; extraJobIds?: number[]; origin?: JourneyOriginDraft }) => {
      const effectiveOrigin = overrides?.origin ?? journeyOrigin
      if (!effectiveOrigin) {
        setJourneyError("Vui lòng chọn điểm xuất phát (cổng trường hoặc chấm trên bản đồ).")
        return
      }
      if (journeyAfterShift && !journeyAfterShift.destination) {
        setJourneyError("Vui lòng chọn điểm đến sau ca.")
        return
      }

      const targetIds: number[] = []
      const seen = new Set<number>()
      for (const id of [...(overrides?.extraJobIds ?? []), ...journeyCandidateJobIds]) {
        if (id > 0 && !seen.has(id)) {
          seen.add(id)
          targetIds.push(id)
        }
      }
      if (targetIds.length === 0) {
        setJourneyError("Chưa có việc làm nào trong vùng đang chọn để tính thời gian di chuyển.")
        return
      }

      const targetWorkDate = overrides?.workDate ?? journeyWorkDate
      if (!targetWorkDate || !journeyDepartTime) {
        setJourneyError("Vui lòng chọn ngày làm việc và giờ xuất phát.")
        return
      }
      const evalSig = buildJourneySignature(effectiveOrigin, targetWorkDate)
      const destination = journeyAfterShift?.destination

      const { seq, signal } = journeyTrackerRef.current.begin()
      setJourneyEvaluating(true)
      setJourneyError(null)

      try {
        const res = await journeysApi.evaluate(
          {
            targets: targetIds.slice(0, 120).map((jobId) => ({ jobId })),
            origin: {
              latitude: effectiveOrigin.latitude,
              longitude: effectiveOrigin.longitude,
              label: journeyAfterShift
                ? journeyAfterShift.direction === "home-to-school" ? "Nhà/Trọ" : "Trường"
                : effectiveOrigin.label,
            },
            workDate: targetWorkDate,
            departTime: normalizeDepartTimeToApi(journeyDepartTime),
            travelMode: journeyTravelMode,
            bufferMinutes: journeyBufferMinutes,
            ...(journeyAfterShift && destination && { afterShift: {
              direction: journeyAfterShift.direction,
              destination: { latitude: destination.latitude, longitude: destination.longitude },
              mustArriveByAt: journeyAfterShift.mustArriveByAt || null,
              deadlineMode: journeyAfterShift.deadlineMode,
              bufferMinutes: journeyAfterShift.bufferMinutes,
            } }),
          },
          signal,
        )
        if (!journeyTrackerRef.current.isCurrent(seq)) return
        setJourneyLinkedJob(null)
        setJourneyResult(res)
        setJourneyEvalSig(evalSig)
      } catch (err: unknown) {
        if (!journeyTrackerRef.current.isCurrent(seq)) return
        const isCanceled =
          (err as { name?: string; code?: string })?.name === "CanceledError" ||
          (err as { code?: string })?.code === "ERR_CANCELED"
        if (isCanceled) return
        const response = (err as { response?: { data?: { message?: string; errors?: Record<string, string[]> } } })?.response?.data
        const msg =
          Object.values(response?.errors ?? {}).flat()[0] ||
          response?.message ||
          (err as { message?: string })?.message ||
          "Chưa tính được thời gian di chuyển. Vui lòng thử lại."
        setJourneyError(msg)
      } finally {
        if (journeyTrackerRef.current.isCurrent(seq)) {
          setJourneyEvaluating(false)
        }
      }
    },
    [
      buildJourneySignature,
      journeyAfterShift,
      journeyOrigin,
      journeyCandidateJobIds,
      journeyWorkDate,
      journeyDepartTime,
      journeyTravelMode,
      journeyBufferMinutes,
    ],
  )

  const leaveJourneyAfterShift = useCallback(() => {
    const oneLegOrigin = journeyOneLegOriginRef.current
    journeyOneLegOriginRef.current = null
    setJourneyOrigin((current) => oneLegOrigin ?? current ?? fallbackJourneyOrigin)
    setJourneyAfterShift(null)
    setPickingJourneyDestinationOnMap(false)
  }, [fallbackJourneyOrigin])

  const handleClearJourney = useCallback(() => {
    journeyTrackerRef.current.begin()
    setJourneyEvaluating(false)
    setJourneyError(null)
    setJourneyResult(null)
    setJourneyEvalSig("")
    setJourneyLinkedJob(null)
    if (journeyAfterShift) leaveJourneyAfterShift()
    setPickingJourneyOriginOnMap(false)
    setPickingJourneyDestinationOnMap(false)
    onJourneyEvaluationChange?.(null)
  }, [journeyAfterShift, leaveJourneyAfterShift, onJourneyEvaluationChange])

  const journeyHomeDraft: JourneyOriginDraft | null = homeOrigin
    ? { ...homeOrigin, label: "Nhà/Trọ đã chọn", source: "map-pin" }
    : null

  const toggleJourneyAfterShift = () => {
    setJourneyError(null)
    if (journeyAfterShift) {
      leaveJourneyAfterShift()
      return
    }
    journeyOneLegOriginRef.current = journeyOrigin
    if (!journeyOrigin) setJourneyOrigin(fallbackJourneyOrigin)
    setJourneyAfterShift({
      direction: "school-to-home", destination: journeyHomeDraft, mustArriveByAt: "", deadlineMode: "required", bufferMinutes: 0,
    })
  }

  const reverseJourney = () => {
    if (!journeyAfterShift) return
    setPickingJourneyOriginOnMap(false)
    setPickingJourneyDestinationOnMap(false)
    setJourneyError(null)
    setJourneyOrigin(journeyAfterShift.destination)
    setJourneyAfterShift({
      ...journeyAfterShift,
      direction: journeyAfterShift.direction === "school-to-home" ? "home-to-school" : "school-to-home",
      destination: journeyOrigin,
      mustArriveByAt: "",
      deadlineMode: "required",
      bufferMinutes: 0,
    })
  }
  const prevScopeAndFiltersKeyRef = useRef<string>("")
  const prevParentAreaSigRef = useRef<string>(
    `${filters.provinceCode ?? ""}:${filters.wardCode ?? ""}:${filters.legacyDistrictCode ?? ""}`,
  )

  // Tải danh sách cổng trường & gợi ý khu vực theo tỉnh
  useEffect(() => {
    let active = true
    const prov = effectiveFilters.provinceCode && effectiveFilters.provinceCode !== "all" ? effectiveFilters.provinceCode : "01"
    jobDiscoveryApi
      .getReferenceAreas({ provinceCode: prov, q: areaSearchText.trim() || undefined })
      .then((res) => {
        if (!active) return
        if (res.campuses && res.campuses.length > 0 && !areaSearchText.trim()) {
          setCampuses(res.campuses)
          if (!res.campuses.some((c) => c.code === selectedCampusCode)) {
            setSelectedCampusCode(res.campuses[0].code)
          }
        }
        setSuggestedWards(res.wards ?? [])
        setSuggestedLegacyDistricts(res.legacyDistricts ?? [])
      })
      .catch(() => {
        // Giữ danh mục cổng trường mặc định khi offline/mock test
      })
    return () => {
      active = false
    }
  }, [effectiveFilters.provinceCode, areaSearchText])

  // Tải số lượng đếm theo Khu vực (area-counts) khi đang ở chế độ AdminArea
  useEffect(() => {
    if (geoMode !== "AdminArea") return
    let active = true
    const prov = effectiveFilters.provinceCode && effectiveFilters.provinceCode !== "all" ? effectiveFilters.provinceCode : "01"
    jobDiscoveryApi
      .getAreaCounts({
        provinceCode: prov,
        level: areaCountLevel,
        keyword: effectiveFilters.keyword,
        categoryIds: effectiveFilters.categoryIds,
        jobType: effectiveFilters.jobType,
        urgent: effectiveFilters.urgent,
        minSalary: effectiveFilters.minSalary,
        maxSalary: effectiveFilters.maxSalary,
        salaryType: effectiveFilters.salaryType,
        workDate: effectiveFilters.workDate,
        startTime: effectiveFilters.startTime,
        endTime: effectiveFilters.endTime,
      })
      .then((res) => {
        if (active && res?.items) {
          setAreaCounts(res.items)
        }
      })
      .catch(() => {
        if (active) setAreaCounts([])
      })
    return () => {
      active = false
    }
  }, [
    geoMode,
    areaCountLevel,
    effectiveFilters.provinceCode,
    effectiveFilters.keyword,
    effectiveFilters.categoryIds,
    effectiveFilters.jobType,
    effectiveFilters.urgent,
    effectiveFilters.minSalary,
    effectiveFilters.maxSalary,
    effectiveFilters.salaryType,
    effectiveFilters.workDate,
    effectiveFilters.startTime,
    effectiveFilters.endTime,
  ])

  // Khi người dùng đổi Tỉnh/Phường/Quận cũ từ thanh lọc bên ngoài (Jobs.tsx), quay về chế độ AdminArea
  useEffect(() => {
    const nextSig = `${filters.provinceCode ?? ""}:${filters.wardCode ?? ""}:${filters.legacyDistrictCode ?? ""}`
    if (prevParentAreaSigRef.current !== nextSig) {
      prevParentAreaSigRef.current = nextSig
      setLocalAreaOverride(null)
      setGeoMode("AdminArea")
      setAppliedViewport(null)
      setPendingViewport(null)
      setSelectedLocationKey(null)
      setSelectedPinDetail(null)

      const map = mapRef.current
      if (map && mapStatus === "ready") {
        const preset = resolveInitialDiscoveryCamera(filters.provinceCode)
        suppressNextMovePromptRef.current = true
        map.easeTo({ center: preset.center, zoom: preset.zoom, duration: 500 })
      }
    }
  }, [filters.provinceCode, filters.wardCode, filters.legacyDistrictCode, mapStatus])

  // Căn camera theo vòng bán kính mỗi khi tâm hoặc bán kính đổi
  useEffect(() => {
    if (geoMode !== "Radius" || !activeRadiusCenter) return
    const map = mapRef.current
    if (map && mapStatus === "ready") {
      suppressNextMovePromptRef.current = true
      map.easeTo({
        center: [activeRadiusCenter.longitude, activeRadiusCenter.latitude],
        zoom: resolveRadiusZoom(activeRadiusCenter.radiusKm),
        duration: 480,
      })
    }
  }, [geoMode, radiusKey, mapStatus])

  // Thực thi truy vấn đồng bộ Bản đồ + Danh sách (có khóa thứ tự chống phản hồi cũ đè phản hồi mới)
  useEffect(() => {
    // P2-6: Khi ở chế độ Nhà / Trọ hoặc GPS nhưng người dùng chưa có tọa độ tâm ->
    // giữ nguyên kết quả trước đó và KHÔNG tự động chạy tìm quanh cổng trường.
    if (geoMode === "Radius" && !activeRadiusCenter) {
      setSearching(false)
      return
    }

    const { seq, signal } = searchTrackerRef.current.begin()
    const scopeOrFilterChanged =
      prevScopeAndFiltersKeyRef.current !== scopeAndFiltersKey ||
      (locationsRef.current.length === 0 && gridCellsRef.current.length === 0)
    const includeMapFeatures = scopeOrFilterChanged || page === 1
    const forceGrid = typeof window !== "undefined" && window.__CJS_FORCE_GRID_MODE === true

    setSearching(true)
    setSearchError(null)

    jobDiscoveryApi
      .search(
        {
          geoMode,
          viewport: geoMode === "Viewport" ? appliedViewport : null,
          radiusCenter: geoMode === "Radius" ? activeRadiusCenter : null,
          filters: JSON.parse(filtersKey) as JobDiscoveryFilterDto,
          zoom: currentZoom,
          forceGridMode: forceGrid || undefined,
          sortBy,
          sortOrder,
          page,
          pageSize,
          includeMapFeatures,
        },
        signal,
      )
      .then((res) => {
        if (!searchTrackerRef.current.isCurrent(seq)) return

        prevScopeAndFiltersKeyRef.current = scopeAndFiltersKey
        const nextMode = res.mode === "grid" ? "grid" : "points"
        setResponseMode(nextMode)
        setAppliedScope(res.appliedScope)
        setTotals(res.totals)

        if (nextMode === "grid") {
          const nextGrid = res.grid ?? gridCellsRef.current
          if (res.grid) {
            gridCellsRef.current = res.grid
            setGridCells(res.grid)
          }
          locationsRef.current = []
          setLocations([])
          onDiscoverySnapshot?.(res, [])
          return
        }

        gridCellsRef.current = []
        setGridCells([])

        const nextLocations = res.locations ?? locationsRef.current
        if (res.locations) {
          locationsRef.current = res.locations
          setLocations(res.locations)

          if (geoMode === "AdminArea" && res.locations.length > 0 && mapRef.current && mapStatus === "ready") {
            fitMapToLocations(mapRef.current, res.locations, () => {
              suppressNextMovePromptRef.current = true
            })
          }
        }

        onDiscoverySnapshot?.(res, nextLocations)
      })
      .catch((err: unknown) => {
        if (!searchTrackerRef.current.isCurrent(seq)) return
        const isCanceled =
          (err as { name?: string; code?: string })?.name === "CanceledError" ||
          (err as { code?: string })?.code === "ERR_CANCELED"
        if (isCanceled) return

        const msg =
          (err as { response?: { data?: { message?: string } }; message?: string })?.response?.data?.message ||
          (err as { message?: string })?.message ||
          "Không thể tải dữ liệu việc làm trong vùng đã chọn."
        setSearchError(msg)
      })
      .finally(() => {
        if (searchTrackerRef.current.isCurrent(seq)) {
          setSearching(false)
        }
      })
  }, [scopeAndFiltersKey, filtersKey, radiusKey, geoMode, appliedViewport, sortBy, sortOrder, page, pageSize])

  const openLocationPin = useCallback(
    (locationKey: string) => {
      setSelectedLocationKey(locationKey)
      setLoadingPinDetail(true)
      setPinDetailError(null)

      const effectivePinGeoMode =
        geoMode === "Radius" && !activeRadiusCenter ? appliedScope.geoMode : geoMode
      const effectivePinViewport =
        effectivePinGeoMode === "Viewport"
          ? (geoMode === "Viewport" ? appliedViewport : appliedScope.viewport ?? null)
          : null
      const effectivePinRadius =
        effectivePinGeoMode === "Radius"
          ? (activeRadiusCenter ?? appliedScope.radiusCenter ?? null)
          : null

      const { seq, signal } = locationTrackerRef.current.begin()
      jobDiscoveryApi
        .getLocationJobs(
          {
            locationKey,
            geoMode: effectivePinGeoMode,
            viewport: effectivePinViewport,
            radiusCenter: effectivePinRadius,
            filters: JSON.parse(filtersKey) as JobDiscoveryFilterDto,
            sortBy,
            sortOrder,
          },
          signal,
        )
        .then((res) => {
          if (!locationTrackerRef.current.isCurrent(seq)) return
          setSelectedPinDetail(res)
        })
        .catch((err: unknown) => {
          if (!locationTrackerRef.current.isCurrent(seq)) return
          const isCanceled =
            (err as { name?: string; code?: string })?.name === "CanceledError" ||
            (err as { code?: string })?.code === "ERR_CANCELED"
          if (isCanceled) return
          setPinDetailError("Không thể tải danh sách việc làm tại địa điểm này.")
        })
        .finally(() => {
          if (locationTrackerRef.current.isCurrent(seq)) {
            setLoadingPinDetail(false)
          }
        })
    },
    [geoMode, appliedViewport, activeRadiusCenter, filtersKey, sortBy, sortOrder],
  )

  useEffect(() => {
    if (selectedLocationKey) {
      openLocationPin(selectedLocationKey)
    }
  }, [filtersKey, radiusKey, selectedLocationKey, openLocationPin])

  const closeLocationPin = () => {
    locationTrackerRef.current.begin()
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    setLoadingPinDetail(false)
    setPinDetailError(null)
  }

  const handleSelectAreaSuggestion = (sel: AdminAreaSelectionChange) => {
    setGeoMode("AdminArea")
    setAppliedViewport(null)
    setPendingViewport(null)
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    setAreaSuggestionsOpen(false)
    setAreaSearchText("")
    if (page !== 1) onPageChange(1)

    if (onAdminAreaSelect) {
      setLocalAreaOverride(null)
      onAdminAreaSelect(sel)
    } else {
      setLocalAreaOverride(sel)
    }
  }

  const handleActivateRadiusMode = () => {
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    setPendingViewport(null)
    setAppliedViewport(null)
    setGeoMode("Radius")
    if (page !== 1) onPageChange(1)
  }

  const handleRequestGpsOrigin = () => {
    if (typeof window !== "undefined" && !window.isSecureContext) {
      setOriginNotice(
        "Định vị trình duyệt chỉ hoạt động trên HTTPS hoặc http://localhost (không hoạt động khi mở qua IP mạng LAN http://192.168.x.x). Hãy mở bằng http://localhost:8443 hoặc chấm vị trí trên bản đồ.",
      )
      return
    }
    if (typeof navigator === "undefined" || !navigator.geolocation) {
      setOriginNotice("Trình duyệt này không hỗ trợ định vị vị trí.")
      return
    }

    const applyGpsCoords = (pos: GeolocationPosition) => {
      const lat = Number(pos.coords.latitude.toFixed(5))
      const lng = Number(pos.coords.longitude.toFixed(5))
      setGpsOrigin({ latitude: lat, longitude: lng, label: "Vị trí hiện tại của bạn" })
      setOriginKind("gps")
      setPickingHomeOnMap(false)
      setGeoMode("Radius")
      setLocatingOrigin(false)
      if (page !== 1) onPageChange(1)
    }

    const reportGeolocationFailure = (err: GeolocationPositionError) => {
      setLocatingOrigin(false)
      if (err.code === 1) {
        setOriginNotice(
          "Quyền vị trí bị từ chối (mã 1): Hãy kiểm tra biểu tượng cài đặt bên trái thanh URL trình duyệt HOẶC bật dịch vụ Vị trí của Windows (Settings → Privacy & security → Location).",
        )
        return
      }
      if (err.code === 2) {
        setOriginNotice(
          "Đã cấp quyền nhưng máy không xác định được tọa độ (mã 2 — thường gặp trên máy bàn dùng mạng dây LAN, tắt Wi-Fi/GPS). Bạn có thể bấm 'Nhà / Trọ → Chấm trên bản đồ'.",
        )
        return
      }
      setOriginNotice(
        "Quá thời gian chờ định vị thiết bị (mã 3). Bạn có thể thử lại hoặc bấm 'Nhà / Trọ → Chấm trên bản đồ' để chọn nhanh.",
      )
    }

    setLocatingOrigin(true)
    setOriginNotice(null)

    // Thử độ chính xác cao trước; nếu máy tính không có chip GPS (lỗi mã 2 hoặc 3) thì tự động hạ xuống định vị mạng/Wi-Fi
    navigator.geolocation.getCurrentPosition(
      applyGpsCoords,
      (firstErr) => {
        if (firstErr.code === 1) {
          reportGeolocationFailure(firstErr)
          return
        }
        navigator.geolocation.getCurrentPosition(applyGpsCoords, reportGeolocationFailure, {
          enableHighAccuracy: false,
          timeout: 8000,
          maximumAge: 300_000,
        })
      },
      { enableHighAccuracy: true, timeout: 5000, maximumAge: 60_000 },
    )
  }

  const handleGeocodeHomeAddress = async () => {
    const trimmed = homeAddressDraft.trim()
    if (trimmed.length < 4) {
      setOriginNotice("Vui lòng nhập tên đường/khu trọ cụ thể hơn hoặc bấm 'Chấm trên bản đồ'.")
      return
    }
    setLocatingOrigin(true)
    setOriginNotice(null)
    try {
      const res = await recruitersApi.geocodeAddress(trimmed)
      if (res.isFallback) {
        setOriginNotice("Chưa có khóa geocode tự động — vui lòng bấm 'Chấm trên bản đồ' để đặt vị trí Nhà/Trọ chính xác.")
      } else {
        setHomeOrigin({
          latitude: Number(res.latitude.toFixed(5)),
          longitude: Number(res.longitude.toFixed(5)),
          label: `Nhà/Trọ (${trimmed})`,
        })
        setOriginKind("home")
        setGeoMode("Radius")
        if (page !== 1) onPageChange(1)
      }
    } catch {
      setOriginNotice("Không tìm được địa chỉ này. Hãy thử bấm 'Chấm trên bản đồ' để chọn trực tiếp.")
    } finally {
      setLocatingOrigin(false)
    }
  }

  const handleSearchInCurrentArea = useCallback(() => {
    if (!pendingViewport) return
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    setAppliedViewport(pendingViewport)
    setGeoMode("Viewport")
    setPendingViewport(null)
    if (page !== 1) {
      onPageChange(1)
    }
  }, [pendingViewport, page, onPageChange])

  const handleResetToAdminArea = useCallback(() => {
    setGeoMode("AdminArea")
    setAppliedViewport(null)
    setPendingViewport(null)
    setPickingHomeOnMap(false)
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    if (page !== 1) {
      onPageChange(1)
    }
  }, [page, onPageChange])

  // Hook phục vụ kiểm thử tự động trên trình duyệt
  useEffect(() => {
    if (typeof window === "undefined") return
    window.__CJS_MAP_TEST_API = {
      triggerViewportMove: (bounds: ViewportBoundsDto) => {
        setPendingViewport(bounds)
      },
      selectLocationPin: (locationKey: string) => {
        openLocationPin(locationKey)
      },
      setCustomOrigin: (lat: number, lng: number, label: string, nextRad?: number) => {
        setHomeOrigin({ latitude: lat, longitude: lng, label })
        setOriginKind("home")
        if (nextRad) setRadiusKm(nextRad)
        setGeoMode("Radius")
      },
    }
    return () => {
      delete window.__CJS_MAP_TEST_API
    }
  }, [openLocationPin])

  const pickingHomeRef = useRef(pickingHomeOnMap)
  useEffect(() => {
    pickingHomeRef.current = pickingHomeOnMap
  }, [pickingHomeOnMap])

  const pickingJourneyOriginRef = useRef(pickingJourneyOriginOnMap)
  const pickingJourneyDestinationRef = useRef(pickingJourneyDestinationOnMap)
  useEffect(() => {
    pickingJourneyOriginRef.current = pickingJourneyOriginOnMap
    pickingJourneyDestinationRef.current = pickingJourneyDestinationOnMap
  }, [pickingJourneyOriginOnMap, pickingJourneyDestinationOnMap])

  const openLocationPinRef = useRef(openLocationPin)
  useEffect(() => {
    openLocationPinRef.current = openLocationPin
  }, [openLocationPin])

  // Khởi tạo MapLibre GL JS + TrackAsia Vector Style (an toàn tuyệt đối với React StrictMode)
  useEffect(() => {
    if (!canRenderWebGlMap()) {
      setMapStatus("fallback")
      return
    }

    const container = mapContainerRef.current
    if (!container) return

    setMapStatus("initializing")
    const initialCamera = resolveInitialDiscoveryCamera(effectiveFilters.provinceCode)
    let map: maplibregl.Map | null = null
    let styleLoaded = false
    let disposed = false

    const timeoutId = window.setTimeout(() => {
      if (!disposed && !styleLoaded) {
        setMapStatus("fallback")
      }
    }, STYLE_LOAD_TIMEOUT_MS)

    try {
      map = new maplibregl.Map({
        container,
        style: getTrackAsiaVectorStyleUrl(),
        center: initialCamera.center,
        zoom: initialCamera.zoom,
        minZoom: 4.5,
        maxZoom: 19,
        attributionControl: false,
      })
      mapRef.current = map
      map.addControl(
        new maplibregl.NavigationControl({ showCompass: false }),
        isFullscreen ? "top-right" : "bottom-right",
      )

      map.on("load", () => {
        if (disposed || !map) return
        styleLoaded = true
        window.clearTimeout(timeoutId)
        try {
          map.resize()
        } catch {
          // Bỏ qua nếu đang unmount
        }
        setupDiscoveryLayers(map, locationsRef.current, gridCellsRef.current)
        setMapStatus("ready")

        if (locationsRef.current.length > 0 && geoMode === "AdminArea") {
          fitMapToLocations(map, locationsRef.current, () => {
            suppressNextMovePromptRef.current = true
          })
        }
      })

      map.on("click", (e) => {
        if (pickingJourneyDestinationRef.current) {
          setJourneyAfterShift((current) => current && ({
            ...current,
            destination: {
              latitude: Number(e.lngLat.lat.toFixed(5)),
              longitude: Number(e.lngLat.lng.toFixed(5)),
              label: current.direction === "home-to-school" ? "Trường đã chấm" : "Nhà/Trọ đã chấm",
              source: "map-pin",
            },
          }))
          setPickingJourneyDestinationOnMap(false)
          return
        }
        if (pickingJourneyOriginRef.current) {
          const lat = Number(e.lngLat.lat.toFixed(5))
          const lng = Number(e.lngLat.lng.toFixed(5))
          setJourneyOrigin({
            latitude: lat,
            longitude: lng,
            label: "Điểm đi đã chấm",
            source: "map-pin",
          })
          setPickingJourneyOriginOnMap(false)
          return
        }
        if (!pickingHomeRef.current) return
        const lat = Number(e.lngLat.lat.toFixed(5))
        const lng = Number(e.lngLat.lng.toFixed(5))
        setHomeOrigin({
          latitude: lat,
          longitude: lng,
          label: `Nhà/Trọ đã chấm (${lat.toFixed(3)}, ${lng.toFixed(3)})`,
        })
        setOriginKind("home")
        setPickingHomeOnMap(false)
        setOriginNotice(null)
        setGeoMode("Radius")
      })

      map.on("click", LAYER_CLUSTERS, async (e) => {
        if (!map || pickingHomeRef.current || pickingJourneyOriginRef.current || pickingJourneyDestinationRef.current) return
        const features = map.queryRenderedFeatures(e.point, { layers: [LAYER_CLUSTERS] })
        const clusterFeature = features[0]
        const clusterId = clusterFeature?.properties?.cluster_id
        const source = map.getSource(SOURCE_ID) as maplibregl.GeoJSONSource | undefined
        if (clusterId == null || !source || clusterFeature.geometry.type !== "Point") return

        try {
          const expansionZoom = await source.getClusterExpansionZoom(Number(clusterId))
          suppressNextMovePromptRef.current = true
          map.easeTo({
            center: clusterFeature.geometry.coordinates as [number, number],
            zoom: Math.min(expansionZoom, 17),
            duration: 420,
          })
        } catch {
          // Bỏ qua nếu cụm vừa đổi trạng thái
        }
      })

      map.on("click", LAYER_GRID_CIRCLE, (e) => {
        if (!map || pickingHomeRef.current || pickingJourneyOriginRef.current || pickingJourneyDestinationRef.current) return
        const f = e.features?.[0]
        if (!f?.properties) return
        const minLat = Number(f.properties.minLat)
        const minLng = Number(f.properties.minLng)
        const maxLat = Number(f.properties.maxLat)
        const maxLng = Number(f.properties.maxLng)
        if (Number.isFinite(minLat) && Number.isFinite(maxLat)) {
          suppressNextMovePromptRef.current = true
          map.fitBounds(
            [
              [minLng, minLat],
              [maxLng, maxLat],
            ],
            { padding: 48, maxZoom: 16, duration: 450 },
          )
        }
      })

      const handlePinClick = (e: maplibregl.MapLayerMouseEvent) => {
        if (pickingHomeRef.current || pickingJourneyOriginRef.current || pickingJourneyDestinationRef.current) return
        const feature = e.features?.[0]
        const locKey = feature?.properties?.locationKey as string | undefined
        if (locKey) {
          openLocationPinRef.current(locKey)
        }
      }

      map.on("click", LAYER_UNCLUSTERED_CIRCLE, handlePinClick)
      map.on("click", LAYER_UNCLUSTERED_LABEL, handlePinClick)

      for (const interactiveLayer of [
        LAYER_CLUSTERS,
        LAYER_GRID_CIRCLE,
        LAYER_UNCLUSTERED_CIRCLE,
        LAYER_UNCLUSTERED_LABEL,
      ]) {
        map.on("mouseenter", interactiveLayer, () => {
          if (map && !pickingHomeRef.current && !pickingJourneyOriginRef.current && !pickingJourneyDestinationRef.current) {
            map.getCanvas().style.cursor = "pointer"
          }
        })
        map.on("mouseleave", interactiveLayer, () => {
          if (map && !pickingHomeRef.current && !pickingJourneyOriginRef.current && !pickingJourneyDestinationRef.current) {
            map.getCanvas().style.cursor = ""
          }
        })
      }

      map.on("moveend", (ev) => {
        if (disposed || !map) return
        setCurrentZoom(Number(map.getZoom().toFixed(2)))
        if (suppressNextMovePromptRef.current) {
          suppressNextMovePromptRef.current = false
          return
        }
        if (!ev.originalEvent) return

        const b = map.getBounds()
        setPendingViewport({
          minLat: Number(b.getSouth().toFixed(5)),
          minLng: Number(b.getWest().toFixed(5)),
          maxLat: Number(b.getNorth().toFixed(5)),
          maxLng: Number(b.getEast().toFixed(5)),
        })
      })

      map.getCanvas().addEventListener("webglcontextlost", (ev) => {
        if (disposed) return
        ev.preventDefault()
        setMapStatus("fallback")
      })
    } catch (err) {
      if (!disposed) {
        console.warn("Không thể khởi tạo MapLibre:", err)
        window.clearTimeout(timeoutId)
        setMapStatus("fallback")
      }
    }

    const resizeObserver = new ResizeObserver(() => {
      if (!disposed) {
        mapRef.current?.resize()
      }
    })
    resizeObserver.observe(container)

    return () => {
      disposed = true
      window.clearTimeout(timeoutId)
      resizeObserver.disconnect()
      if (map) {
        try {
          map.remove()
        } catch {
          // Bỏ qua lỗi dọn WebGL khi unmount
        }
      }
      if (mapRef.current === map) {
        mapRef.current = null
      }
    }
  }, [mapRetryCount])

  // Đổi con trỏ chữ thập khi đang chấm vị trí Nhà/Trọ hoặc điểm xuất phát hành trình trên bản đồ
  useEffect(() => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready") return
    map.getCanvas().style.cursor = pickingHomeOnMap || pickingJourneyOriginOnMap || pickingJourneyDestinationOnMap ? "crosshair" : ""
  }, [pickingHomeOnMap, pickingJourneyOriginOnMap, pickingJourneyDestinationOnMap, mapStatus])

  const journeyDestination = journeyAfterShift?.destination ?? null
  const showJourneyLink = Boolean(journeyLinkedJob && journeyOrigin && journeyDestination && !journeyIsStale && mapStatus === "ready")
  useEffect(() => {
    const source = mapRef.current?.getSource(SOURCE_JOURNEY_LINK_ID) as maplibregl.GeoJSONSource | undefined
    if (!source) return
    if (!showJourneyLink || !journeyOrigin || !journeyDestination || journeyLinkedJob?.latitude == null || journeyLinkedJob.longitude == null) {
      source.setData({ type: "FeatureCollection", features: [] })
      return
    }

    const positions: [number, number][] = [
      [journeyOrigin.longitude, journeyOrigin.latitude],
      [journeyLinkedJob.longitude, journeyLinkedJob.latitude],
      [journeyDestination.longitude, journeyDestination.latitude],
    ]
    source.setData({
      type: "FeatureCollection",
      features: [{ type: "Feature", geometry: { type: "LineString", coordinates: positions }, properties: {} }],
    })
    const map = mapRef.current
    if (!map) return
    map.resize()
    const markers = positions.map((position, index) => {
      const label = document.createElement("span")
      label.textContent = ["A", "Việc", "B"][index]
      label.className = "pointer-events-none rounded-full border border-white bg-indigo-800 px-1.5 py-0.5 text-[10px] font-bold text-white shadow-sm"
      label.setAttribute("aria-hidden", "true")
      label.setAttribute("data-journey-point", index.toString())
      return new maplibregl.Marker({ element: label, offset: [0, -15] }).setLngLat(position).addTo(map)
    })
    const bounds = positions.reduce((area, position) => area.extend(position), new maplibregl.LngLatBounds())
    if (map.getCanvas().clientHeight > 68 && map.getCanvas().clientWidth > 68) {
      suppressNextMovePromptRef.current = true
      map.fitBounds(bounds, { padding: 34, maxZoom: 16, duration: 0 })
    }
    return () => markers.forEach((marker) => marker.remove())
  }, [mapStatus, showJourneyLink, journeyOrigin, journeyDestination, journeyLinkedJob])

  // Cập nhật dữ liệu GeoJSON (points vs grid + vòng tròn bán kính) vào MapLibre
  useEffect(() => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready") return

    const pointSource = map.getSource(SOURCE_ID) as maplibregl.GeoJSONSource | undefined
    if (pointSource) {
      pointSource.setData(buildLocationsGeoJson(responseMode === "points" ? locations : []))
    }

    const gridSource = map.getSource(SOURCE_GRID_ID) as maplibregl.GeoJSONSource | undefined
    if (gridSource) {
      gridSource.setData(buildGridCellsGeoJson(responseMode === "grid" ? gridCells : []))
    }
  }, [locations, gridCells, responseMode, mapStatus])

  useEffect(() => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready") return
    const radiusSource = map.getSource(SOURCE_RADIUS_ID) as maplibregl.GeoJSONSource | undefined
    const originSource = map.getSource(SOURCE_ORIGIN_ID) as maplibregl.GeoJSONSource | undefined

    if (geoMode === "Radius" && activeRadiusCenter) {
      radiusSource?.setData(
        buildRadiusCircleGeoJson(
          activeRadiusCenter.latitude,
          activeRadiusCenter.longitude,
          activeRadiusCenter.radiusKm,
        ),
      )
      originSource?.setData({
        type: "FeatureCollection",
        features: [
          {
            type: "Feature",
            geometry: {
              type: "Point",
              coordinates: [activeRadiusCenter.longitude, activeRadiusCenter.latitude],
            },
            properties: { label: activeRadiusCenter.centerLabel ?? "Tâm tìm kiếm" },
          },
        ],
      })
    } else if ((journeyOpen || journeyResult) && journeyOrigin) {
      radiusSource?.setData({ type: "FeatureCollection", features: [] })
      originSource?.setData({
        type: "FeatureCollection",
        features: [
          {
            type: "Feature",
            geometry: {
              type: "Point",
              coordinates: [journeyOrigin.longitude, journeyOrigin.latitude],
            },
            properties: { label: journeyOrigin.label },
          },
        ],
      })
    } else {
      radiusSource?.setData({ type: "FeatureCollection", features: [] })
      originSource?.setData({ type: "FeatureCollection", features: [] })
    }
  }, [geoMode, activeRadiusCenter, journeyOpen, journeyResult, journeyOrigin, mapStatus])

  const highlightedLocationKey = useMemo(() => {
    if (selectedLocationKey) return selectedLocationKey
    if (!hoveredJobId) return null
    const hit = locations.find((loc) => loc.previewJobs.some((p) => p.jobId === hoveredJobId))
    return hit?.locationKey ?? null
  }, [selectedLocationKey, hoveredJobId, locations])

  useEffect(() => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready" || !map.getLayer(LAYER_UNCLUSTERED_HALO)) return
    map.setFilter(
      LAYER_UNCLUSTERED_HALO,
      highlightedLocationKey
        ? ["all", ["!", ["has", "point_count"]], ["==", ["get", "locationKey"], highlightedLocationKey]]
        : ["==", ["get", "locationKey"], "__NONE__"],
    )
  }, [highlightedLocationKey, mapStatus])

  const handleRetryMap = () => {
    setMapStatus(canRenderWebGlMap() ? "initializing" : "fallback")
    setMapRetryCount((c) => c + 1)
  }

  return (
    <MapErrorBoundary
      fallback={
        <div
          data-testid="map-webgl-fallback"
          className="rounded-3xl border border-amber-200 bg-amber-50/70 p-6 text-sm text-amber-950"
        >
          <p className="font-bold">Bản đồ gặp sự cố hiển thị trên thiết bị này.</p>
          <p className="mt-1 text-xs text-amber-800">
            Danh sách công việc và các bộ lọc bên cạnh vẫn hoạt động đầy đủ trên vùng bạn đã chọn.
          </p>
        </div>
      }
    >
      <div
        data-testid="job-map-explorer"
        className={
          isFullscreen
            ? `relative flex flex-col overflow-hidden bg-white ${heightClassName}`
            : `relative flex flex-col overflow-hidden rounded-3xl border border-[#dbe4f3] bg-white shadow-sm ${heightClassName}`
        }
      >
        {/* THANH ĐIỀU KHIỂN GỌN ĐẦU BẢN ĐỒ: PHẠM VI + TÌM VỊ TRÍ + NÚT TÍNH GIỜ TỚI CA */}
        <div className="z-30 shrink-0 border-b border-slate-200/80 bg-white px-3.5 py-2 text-xs">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-2 min-w-0 flex-1">
              <div
                role="group"
                aria-label="Phạm vi tìm kiếm địa lý"
                className="inline-flex shrink-0 rounded-full border border-slate-200 bg-slate-100/80 p-0.5"
              >
                <button
                  type="button"
                  data-testid="scope-mode-admin"
                  aria-pressed={geoMode === "AdminArea"}
                  onClick={handleResetToAdminArea}
                  className={`rounded-full px-2.5 py-1 text-[11px] font-bold transition cursor-pointer ${
                    geoMode === "AdminArea"
                      ? "bg-[#1847c6] text-white shadow-2xs"
                      : "text-slate-600 hover:text-slate-900"
                  }`}
                >
                  🏛️ Khu vực
                </button>
                <button
                  type="button"
                  data-testid="scope-mode-radius"
                  aria-pressed={geoMode === "Radius"}
                  onClick={handleActivateRadiusMode}
                  className={`rounded-full px-2.5 py-1 text-[11px] font-bold transition cursor-pointer ${
                    geoMode === "Radius"
                      ? "bg-[#1847c6] text-white shadow-2xs"
                      : "text-slate-600 hover:text-slate-900"
                  }`}
                >
                  🎯 Quanh Trường / Nhà
                </button>
              </div>

              {/* KHI Ở CHẾ ĐỘ THEO KHU VỰC: GỢI Ý SONG SONG PHƯỜNG MỚI & QUẬN CŨ */}
              {geoMode === "AdminArea" && (
                <div className="relative min-w-[210px] flex-1 max-w-md">
                  <input
                    type="search"
                    data-testid="map-dual-area-input"
                    value={areaSearchText}
                    onFocus={() => setAreaSuggestionsOpen(true)}
                    onChange={(e) => {
                      setAreaSearchText(e.target.value)
                      setAreaSuggestionsOpen(true)
                    }}
                    placeholder="🔍 Tìm Phường mới hoặc Quận cũ (Cầu Giấy, Ngọc Hà)…"
                    className="h-8 w-full rounded-full border border-slate-200 bg-slate-50 px-3.5 text-[11px] font-medium text-slate-800 outline-none focus:border-[#1847c6] focus:bg-white"
                  />

                  {areaSuggestionsOpen && (areaSearchText.trim().length > 0 || suggestedLegacyDistricts.length > 0) && (
                    <div
                      data-testid="map-dual-area-dropdown"
                      className="absolute right-0 left-0 top-[calc(100%+4px)] z-50 max-h-64 overflow-y-auto rounded-2xl border border-slate-200 bg-white p-2 shadow-xl"
                    >
                      <div className="mb-1 flex items-center justify-between gap-2 px-2 text-[10px] font-extrabold uppercase tracking-wider text-slate-400">
                        <span className="truncate">Gợi ý Quận cũ &amp; Phường/Xã mới</span>
                        <button
                          type="button"
                          onClick={() => setAreaSuggestionsOpen(false)}
                          className="shrink-0 whitespace-nowrap text-slate-400 hover:text-slate-700 cursor-pointer"
                        >
                          Đóng ×
                        </button>
                      </div>

                      {suggestedLegacyDistricts.slice(0, 5).map((ld) => (
                        <button
                          key={`leg-${ld.code}`}
                          type="button"
                          data-testid={`suggest-legacy-${ld.code}`}
                          onClick={() =>
                            handleSelectAreaSuggestion({
                              provinceCode: ld.provinceCode,
                              legacyDistrictCode: ld.code,
                              legacyDistrictName: ld.name,
                            })
                          }
                          className="flex w-full items-center justify-between gap-2 rounded-xl px-2.5 py-1.5 text-left hover:bg-amber-50/70 cursor-pointer"
                        >
                          <div className="min-w-0">
                            <div className="truncate font-bold text-slate-900">
                              Khu vực {ld.name} <span className="text-[10px] font-semibold text-amber-700">(tên quen)</span>
                            </div>
                            {ld.mappedWardCount > 0 && (
                              <div className="truncate text-[10px] text-slate-500">
                                Gồm {ld.mappedWardCount} phường mới: {ld.mappedWardNames.slice(0, 3).join(", ")}
                              </div>
                            )}
                          </div>
                          <span className="shrink-0 rounded-md bg-amber-100 px-1.5 py-0.5 text-[10px] font-bold text-amber-800">
                            Quận cũ
                          </span>
                        </button>
                      ))}

                      {suggestedWards.slice(0, 6).map((w) => (
                        <button
                          key={`ward-${w.code}`}
                          type="button"
                          data-testid={`suggest-ward-${w.code}`}
                          onClick={() =>
                            handleSelectAreaSuggestion({
                              provinceCode: w.provinceCode,
                              wardCode: w.code,
                              wardName: w.name,
                            })
                          }
                          className="flex w-full items-center justify-between gap-2 rounded-xl px-2.5 py-1.5 text-left hover:bg-blue-50/70 cursor-pointer"
                        >
                          <div className="min-w-0">
                            <div className="truncate font-bold text-slate-900">{w.name}</div>
                            {w.legacyDistrictNames.length > 0 && (
                              <div className="truncate text-[10px] text-slate-500">
                                Trước đây thuộc {w.legacyDistrictNames.join(", ")}
                              </div>
                            )}
                          </div>
                          <span className="shrink-0 rounded-md bg-blue-50 px-1.5 py-0.5 text-[10px] font-bold text-[#1847c6]">
                            Phường mới
                          </span>
                        </button>
                      ))}
                    </div>
                  )}
                </div>
              )}

              {/* KHI Ở CHẾ ĐỘ QUANH MỘT ĐIỂM: CHỌN BÁN KÍNH + ĐIỂM TÂM GỌN TRÊN CÙNG HÀNG */}
              {geoMode === "Radius" && (
                <div className="flex flex-wrap items-center gap-1.5">
                  <div className="inline-flex rounded-full border border-slate-200 bg-slate-50 p-0.5">
                    {RADIUS_CHOICES.map((km) => (
                      <button
                        key={km}
                        type="button"
                        data-testid={`map-radius-${km}`}
                        aria-pressed={radiusKm === km}
                        onClick={() => {
                          setRadiusKm(km)
                          if (page !== 1) onPageChange(1)
                        }}
                        className={`rounded-full px-2.5 py-0.5 text-[11px] font-extrabold transition cursor-pointer ${
                          radiusKm === km
                            ? "bg-[#1847c6] text-white"
                            : "text-slate-700 hover:text-[#1847c6]"
                        }`}
                      >
                        {km} km
                      </button>
                    ))}
                  </div>

                  <div className="inline-flex rounded-full border border-slate-200 bg-slate-50 p-0.5">
                    <button
                      type="button"
                      data-testid="origin-kind-campus"
                      onClick={() => {
                        setOriginKind("campus")
                        setPickingHomeOnMap(false)
                        if (page !== 1) onPageChange(1)
                      }}
                      className={`rounded-full px-2 py-0.5 text-[11px] font-bold cursor-pointer ${
                        originKind === "campus" ? "bg-white text-[#1847c6] shadow-2xs" : "text-slate-600"
                      }`}
                    >
                      🏫 Trường
                    </button>
                    <button
                      type="button"
                      data-testid="origin-kind-home"
                      onClick={() => {
                        setOriginKind("home")
                        if (!homeOrigin) setPickingHomeOnMap(true)
                      }}
                      className={`rounded-full px-2 py-0.5 text-[11px] font-bold cursor-pointer ${
                        originKind === "home" ? "bg-white text-[#1847c6] shadow-2xs" : "text-slate-600"
                      }`}
                    >
                      🏠 Nhà/Trọ
                    </button>
                    <button
                      type="button"
                      data-testid="map-use-gps-btn"
                      disabled={locatingOrigin}
                      onClick={handleRequestGpsOrigin}
                      className={`rounded-full px-2 py-0.5 text-[11px] font-bold cursor-pointer ${
                        originKind === "gps" ? "bg-white text-[#1847c6] shadow-2xs" : "text-slate-600"
                      }`}
                    >
                      📍 GPS
                    </button>
                  </div>

                  {originKind === "campus" && (
                    <select
                      aria-label="Chọn cơ sở hoặc cổng trường đại học"
                      data-testid="map-campus-select"
                      value={selectedCampusCode}
                      onChange={(e) => {
                        setSelectedCampusCode(e.target.value)
                        if (page !== 1) onPageChange(1)
                      }}
                      className="h-7 max-w-[230px] rounded-full border border-slate-200 bg-white px-2.5 text-[11px] font-bold text-slate-800 outline-none focus:border-[#1847c6]"
                    >
                      {campuses.map((c) => (
                        <option key={c.code} value={c.code}>
                          {c.shortLabel}
                        </option>
                      ))}
                    </select>
                  )}

                  {originKind === "home" && (
                    <div className="flex flex-wrap items-center gap-1.5">
                      <button
                        type="button"
                        data-testid="map-pick-home-btn"
                        onClick={() => setPickingHomeOnMap((v) => !v)}
                        className={`rounded-full border px-2.5 py-0.5 text-[11px] font-bold cursor-pointer ${
                          pickingHomeOnMap
                            ? "border-emerald-600 bg-emerald-600 text-white"
                            : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
                        }`}
                      >
                        {pickingHomeOnMap ? "Đang chờ chấm…" : "📍 Chấm bản đồ"}
                      </button>
                      <input
                        type="text"
                        value={homeAddressDraft}
                        onChange={(e) => setHomeAddressDraft(e.target.value)}
                        onKeyDown={(e) => {
                          if (e.key === "Enter") {
                            e.preventDefault()
                            void handleGeocodeHomeAddress()
                          }
                        }}
                        placeholder="Nhập ngõ/đường trọ…"
                        className="h-7 w-36 rounded-full border border-slate-200 bg-white px-2.5 text-[11px] outline-none focus:border-[#1847c6]"
                      />
                      <button
                        type="button"
                        disabled={locatingOrigin}
                        onClick={() => void handleGeocodeHomeAddress()}
                        className="rounded-full bg-slate-800 px-2.5 py-0.5 text-[11px] font-bold text-white hover:bg-slate-700 cursor-pointer"
                      >
                        Tìm
                      </button>
                    </div>
                  )}
                </div>
              )}
            </div>

            {/* NÚT BẬT NGĂN NỔI TÍNH GIỜ TỚI CA (ĐẶT NGAY BÊN PHẢI HÀNG 1 — KHÔNG TẠO THÊM TẦNG TOOLBAR!) */}
            <JourneyPlannerTrigger
              isOpen={journeyOpen}
              onToggleOpen={() => {
                setJourneyOpen((v) => !v)
                setPickingJourneyOriginOnMap(false)
                setPickingJourneyDestinationOnMap(false)
              }}
              result={journeyResult}
              isStale={journeyIsStale}
              onClear={handleClearJourney}
            />
          </div>

          {/* DÒNG 2 MẢNH: TRẠNG THÁI VÙNG ĐANG TÍNH + BONG BÓNG KHU VỰC / GHI CHÚ BÁN KÍNH */}
          <div className="mt-1.5 flex items-center gap-2 overflow-x-auto border-t border-slate-100 pt-1.5">
            <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full bg-[#eef4ff] px-2.5 py-0.5 text-[11px] font-bold text-[#1847c6]">
              <span className="size-1.5 rounded-full bg-[#1847c6]" aria-hidden="true" />
              <span data-testid="map-applied-scope-label">Vùng đang tính: {appliedScope.scopeLabel}</span>
            </span>

            <span data-testid="map-totals-summary" className="shrink-0 text-[11px] font-semibold text-slate-700">
              {searching
                ? "Đang đồng bộ…"
                : `${totals.jobCount} tin · ${totals.locationCount} địa điểm · ${totals.openVacancies} chỗ trống`}
            </span>

            {responseMode === "grid" && (
              <span
                data-testid="map-mode-grid-badge"
                className="shrink-0 rounded-full bg-orange-100 px-2 py-0.5 text-[10px] font-extrabold text-orange-800"
              >
                Lưới mật độ ({gridCells.length} ô)
              </span>
            )}

            {(geoMode === "Viewport" ||
              geoMode === "Radius" ||
              Boolean(effectiveFilters.wardCode || effectiveFilters.legacyDistrictCode)) && (
              <button
                type="button"
                data-testid="map-reset-scope-btn"
                onClick={() =>
                  handleSelectAreaSuggestion({
                    provinceCode: effectiveFilters.provinceCode || "01",
                  })
                }
                className="shrink-0 inline-flex items-center gap-1 rounded-full border border-slate-200 bg-slate-50 px-2 py-0.5 text-[10px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                × Toàn tỉnh
              </button>
            )}

            {totals.remoteJobCount > 0 && (
              <span
                data-testid="map-remote-chip"
                className="shrink-0 inline-flex items-center gap-1 rounded-full border border-emerald-200 bg-emerald-50 px-2 py-0.5 text-[10px] font-bold text-emerald-700"
                title="Các việc làm trực tuyến không gắn ghim địa lý cố định"
              >
                🌐 +{totals.remoteJobCount} Online
              </span>
            )}

            {geoMode === "Radius" && (
              <span
                data-testid="map-crow-flies-note"
                className="shrink-0 rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-semibold text-slate-500"
              >
                📏 Đường chim bay
              </span>
            )}

            {geoMode === "Radius" && !activeRadiusCenter && (
              <span
                data-testid="map-awaiting-origin-prompt"
                className="shrink-0 text-[11px] font-semibold text-[#1847c6]"
              >
                {originKind === "home"
                  ? `Đang giữ kết quả cũ — bấm bản đồ hoặc nhập địa chỉ Nhà/Trọ để tìm trong ${radiusKm} km.`
                  : `Đang giữ kết quả cũ — cấp quyền vị trí để tìm quanh bạn trong ${radiusKm} km.`}
              </span>
            )}

            {originNotice && (
              <span className="shrink-0 inline-flex items-center gap-1.5 text-[11px] font-semibold text-amber-700">
                <span>{originNotice}</span>
                {typeof window !== "undefined" && !window.isSecureContext && (
                  <a
                    href={`http://localhost:${window.location.port || "8443"}${window.location.pathname}${window.location.search}${window.location.hash}`}
                    className="underline font-extrabold text-[#1847c6] hover:text-blue-800"
                  >
                    Mở bằng localhost →
                  </a>
                )}
              </span>
            )}

            {geoMode === "AdminArea" && areaCounts.length > 0 && (
              <>
                <span className="h-3.5 w-px shrink-0 bg-slate-200" aria-hidden="true" />
                <button
                  type="button"
                  data-testid="toggle-area-count-level"
                  onClick={() => setAreaCountLevel((lv) => (lv === "legacyDistrict" ? "ward" : "legacyDistrict"))}
                  className="shrink-0 rounded-full border border-slate-200 bg-slate-50 px-2 py-0.5 text-[10px] font-extrabold text-slate-600 hover:border-[#1847c6] cursor-pointer"
                  title="Đổi hiển thị đếm theo Quận cũ quen thuộc hoặc Phường/Xã mới"
                >
                  {areaCountLevel === "legacyDistrict" ? "Quận cũ ⇄" : "Phường mới ⇄"}
                </button>

                {areaCounts.slice(0, 6).map((ac) => {
                  const isSelected =
                    areaCountLevel === "legacyDistrict"
                      ? effectiveFilters.legacyDistrictCode === ac.code
                      : effectiveFilters.wardCode === ac.code
                  return (
                    <button
                      key={`${areaCountLevel}-${ac.code}`}
                      type="button"
                      data-testid={`area-count-chip-${areaCountLevel}-${ac.code}`}
                      title={ac.secondaryHint ?? ac.name}
                      onClick={() =>
                        handleSelectAreaSuggestion(
                          areaCountLevel === "legacyDistrict"
                            ? {
                                provinceCode: ac.provinceCode,
                                legacyDistrictCode: isSelected ? undefined : ac.code,
                                legacyDistrictName: isSelected ? undefined : ac.name,
                              }
                            : {
                                provinceCode: ac.provinceCode,
                                wardCode: isSelected ? undefined : ac.code,
                                wardName: isSelected ? undefined : ac.name,
                              },
                        )
                      }
                      className={`shrink-0 rounded-full border px-2.5 py-0.5 text-[10px] font-bold transition cursor-pointer ${
                        isSelected
                          ? "border-[#1847c6] bg-[#eef4ff] text-[#1847c6]"
                          : "border-slate-200 bg-white text-slate-700 hover:border-[#1847c6]"
                      }`}
                    >
                      {ac.name} · <span className="text-[#1847c6]">{ac.jobCount}</span>
                    </button>
                  )
                })}
              </>
            )}
          </div>
        </div>

        {/* VÙNG CANVAS BẢN ĐỒ CHIẾM TRỌN KHÔNG GIAN CÒN LẠI (KHÔNG BAO GIỜ BỊ TOOLBAR ĐÈ BẸP!) */}
        <div className="relative min-h-0 flex-1 bg-slate-100">
          <div
            style={{
              position: "absolute",
              inset: 0,
              visibility: mapStatus === "fallback" ? "hidden" : "visible",
            }}
          >
            <div ref={mapContainerRef} style={{ width: "100%", height: "100%" }} />
          </div>

          {/* NGĂN NỔI BÊN TRÁI CHO TÍNH GIỜ TỚI CA (OVERLAY — TỰ THU KHI ĐANG CHẤM BẢN ĐỒ) */}
          <JourneyPlannerBar
            isOpen={journeyOpen}
            onToggleOpen={() => {
              setJourneyOpen((v) => !v)
              setPickingJourneyOriginOnMap(false)
              setPickingJourneyDestinationOnMap(false)
            }}
            campuses={campuses}
            activeRadiusCenter={activeRadiusCenter}
            origin={journeyOrigin}
            onSelectOrigin={(next) => {
              setJourneyOrigin(next)
              setPickingJourneyOriginOnMap(false)
            }}
            pickingOriginOnMap={pickingJourneyOriginOnMap}
            onTogglePickOriginOnMap={() => {
              setPickingHomeOnMap(false)
              setPickingJourneyDestinationOnMap(false)
              setPickingJourneyOriginOnMap((v) => !v)
            }}
            afterShiftEnabled={Boolean(journeyAfterShift)}
            homeDeparture={journeyAfterShift?.direction === "home-to-school"}
            homeOrigin={journeyHomeDraft}
            readyToEvaluate={!journeyAfterShift || Boolean(journeyAfterShift.destination)}
            suspendedForMapPick={pickingJourneyOriginOnMap || pickingJourneyDestinationOnMap}
            bottomInsetClassName={effectiveBottomInset}
            afterShiftFields={
              <JourneyAfterShiftFields
                draft={journeyAfterShift}
                campuses={campuses}
                workDate={journeyWorkDate}
                home={journeyHomeDraft}
                mapReady={mapStatus === "ready"}
                pickingDestination={pickingJourneyDestinationOnMap}
                onToggle={toggleJourneyAfterShift}
                onReverse={reverseJourney}
                onChange={(draft) => {
                  setJourneyAfterShift(draft)
                  setJourneyError(null)
                }}
                onPickDestination={() => {
                  setPickingHomeOnMap(false)
                  setPickingJourneyOriginOnMap(false)
                  setPickingJourneyDestinationOnMap((v) => !v)
                }}
              />
            }
            afterShiftResults={journeyResult?.afterShift && !journeyIsStale && (
              <JourneyShiftComparison
                key={journeyResult.evaluatedAtUtc}
                result={journeyResult}
                onShowJobOnMap={(job) => {
                  closeLocationPin()
                  setJourneyLinkedJob(job)
                }}
                mapReady={mapStatus === "ready"}
              />
            )}
            workDate={journeyWorkDate}
            onChangeWorkDate={changeJourneyWorkDate}
            departTime={journeyDepartTime}
            onChangeDepartTime={setJourneyDepartTime}
            travelMode={journeyTravelMode}
            onChangeTravelMode={setJourneyTravelMode}
            bufferMinutes={journeyBufferMinutes}
            onChangeBufferMinutes={setJourneyBufferMinutes}
            targetCount={journeyCandidateJobIds.length}
            evaluating={journeyEvaluating}
            isStale={journeyIsStale}
            error={journeyError}
            result={journeyResult}
            onEvaluate={() => void evaluateJourneyNow()}
            onClear={handleClearJourney}
          />

          {/* PILL HƯỚNG DẪN KHI ĐANG CHẤM ĐIỂM TRÊN BẢN ĐỒ */}
          {(pickingHomeOnMap || pickingJourneyOriginOnMap || pickingJourneyDestinationOnMap) && (
            <div className="pointer-events-none absolute inset-x-3 top-3 z-30 flex justify-center">
              <div className="pointer-events-auto inline-flex items-center gap-2 rounded-full bg-[#1847c6] px-4 py-1.5 text-xs font-bold text-white shadow-lg">
                <span>
                  📍{" "}
                  {pickingJourneyDestinationOnMap
                    ? "Bấm lên bản đồ để chọn điểm đến sau ca"
                    : pickingJourneyOriginOnMap
                      ? "Bấm lên bản đồ để chọn điểm xuất phát"
                      : "Bấm lên bản đồ để đặt vị trí Nhà/Trọ"}
                </span>
                <button
                  type="button"
                  onClick={() => {
                    setPickingHomeOnMap(false)
                    setPickingJourneyOriginOnMap(false)
                    setPickingJourneyDestinationOnMap(false)
                  }}
                  className="rounded-full bg-white/20 px-2 py-0.5 text-[11px] hover:bg-white/30 cursor-pointer"
                >
                  Hủy
                </button>
              </div>
            </div>
          )}

          {/* GHI CHÚ ĐƯỜNG NỐI MINH HỌA NỔI GÓC TRÊN (KHÔNG ĐẨY BẢN ĐỒ, KHÔNG ĐÈ NGĂN TRÁI HOẶC CHIP ĐÁY) */}
          {showJourneyLink && (
            <div
              className={`pointer-events-none absolute top-3 right-3 z-25 flex justify-center ${
                journeyOpen && !pickingJourneyOriginOnMap && !pickingJourneyDestinationOnMap
                  ? "left-3 lg:left-[384px]"
                  : "left-3"
              }`}
            >
              <div className="pointer-events-auto flex max-w-2xl flex-wrap items-center gap-2 rounded-2xl border border-indigo-200 bg-white/95 px-3.5 py-2 text-xs text-slate-700 shadow-lg backdrop-blur-md">
                <p data-testid="journey-link-disclaimer" className="min-w-0 flex-1 break-words font-medium">
                  A ({journeyAfterShift?.direction === "home-to-school" ? "Nhà/Trọ" : "Trường"}) →{" "}
                  <strong>{journeyLinkedJob?.title}</strong> → B ({journeyResult?.afterShift?.destinationLabel}).
                  Đường nối minh họa thứ tự, không phải chỉ đường.
                </p>
                <button
                  type="button"
                  data-testid="journey-hide-link"
                  onClick={() => setJourneyLinkedJob(null)}
                  className="shrink-0 rounded-lg border border-indigo-200 bg-indigo-50 px-2.5 py-1 text-[11px] font-bold text-indigo-800 hover:bg-indigo-100 cursor-pointer"
                >
                  Ẩn đường nối
                </button>
              </div>
            </div>
          )}

          {pendingViewport && !showJourneyLink && !pickingHomeOnMap && !pickingJourneyOriginOnMap && !pickingJourneyDestinationOnMap && (
            <div className="pointer-events-none absolute inset-x-0 top-3 z-20 flex justify-center px-3">
              <button
                type="button"
                data-testid="map-search-this-area"
                onClick={handleSearchInCurrentArea}
                className="pointer-events-auto inline-flex items-center gap-2 rounded-full border border-[#1847c6]/30 bg-white px-4 py-2 text-xs font-bold text-[#1847c6] shadow-lg transition hover:bg-[#1847c6] hover:text-white cursor-pointer"
              >
                <span>↻ Tìm trong khung bản đồ này</span>
              </button>
            </div>
          )}

          {mapStatus === "initializing" && (
            <div className="pointer-events-none absolute inset-0 z-10 grid place-items-center bg-slate-100/75">
              <div className="rounded-2xl bg-white px-4 py-2.5 text-xs font-semibold text-slate-700 shadow-sm">
                Đang khởi tạo bản đồ TrackAsia…
              </div>
            </div>
          )}

          {/* FALLBACK KHI THIẾT BỊ KHÔNG DỰNG ĐƯỢC WEBGL HOẶC LỖI TẢI NỀN (BR-JMAP-06) */}
          {mapStatus === "fallback" && (
            <div
              data-testid="map-webgl-fallback"
              className="relative z-10 flex h-full flex-col justify-between overflow-y-auto bg-slate-50 p-5"
            >
              <div className="rounded-2xl border border-amber-200 bg-white p-5 shadow-2xs">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <h3 className="text-sm font-bold text-slate-900">
                      Không thể hiển thị nền bản đồ tương tác trên trình duyệt này
                    </h3>
                    <p className="mt-1 text-xs text-slate-600">
                      Bạn vẫn xem được đầy đủ <strong>{totals.jobCount} tin tuyển dụng</strong> ({totals.openVacancies}{" "}
                      chỗ trống) trong vùng <strong>{appliedScope.scopeLabel}</strong> ở danh sách bên cạnh và theo từng
                      địa điểm dưới đây.
                    </p>
                  </div>
                  <button
                    type="button"
                    data-testid="map-retry-button"
                    onClick={handleRetryMap}
                    className="rounded-xl bg-[#1847c6] px-3.5 py-2 text-xs font-bold text-white hover:bg-blue-800 transition cursor-pointer"
                  >
                    Thử tải lại bản đồ
                  </button>
                </div>
              </div>

              {responseMode === "points" && locations.length > 0 && (
                <div className="mt-4 space-y-2">
                  <p className="text-xs font-bold uppercase tracking-wide text-slate-500">
                    Các địa điểm tuyển dụng trong vùng ({locations.length})
                  </p>
                  <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
                    {locations.slice(0, 12).map((loc) => (
                      <button
                        key={loc.locationKey}
                        type="button"
                        data-testid={`fallback-pin-${loc.locationKey}`}
                        onClick={() => openLocationPin(loc.locationKey)}
                        className="flex items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white p-3 text-left text-xs hover:border-[#1847c6] transition cursor-pointer"
                      >
                        <div className="min-w-0">
                          <div className="truncate font-bold text-slate-900">{loc.label}</div>
                          <div className="truncate text-[11px] text-slate-500">{loc.address}</div>
                        </div>
                        <span className="shrink-0 rounded-full bg-blue-50 px-2.5 py-1 font-bold text-[#1847c6]">
                          {loc.primarySalaryDisplay}
                        </span>
                      </button>
                    ))}
                  </div>
                </div>
              )}

              {responseMode === "grid" && gridCells.length > 0 && (
                <div className="mt-4 space-y-2">
                  <p className="text-xs font-bold uppercase tracking-wide text-slate-500">
                    Ô lưới mật độ việc làm ({gridCells.length})
                  </p>
                  <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
                    {gridCells.slice(0, 12).map((cell) => (
                      <div
                        key={cell.cellKey}
                        data-testid={`fallback-grid-${cell.cellKey}`}
                        className="flex items-center justify-between gap-2 rounded-xl border border-orange-200 bg-white p-3 text-xs"
                      >
                        <div>
                          <div className="font-bold text-slate-900">{cell.primarySalaryDisplay}</div>
                          <div className="text-[11px] text-slate-500">
                            {cell.locationCount} địa điểm · {cell.openVacancies} chỗ trống
                          </div>
                        </div>
                        <span className="rounded-full bg-orange-100 px-2.5 py-1 font-extrabold text-orange-800">
                          {cell.jobCount}
                        </span>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </div>
          )}

          {searchError && (
            <div
              role="alert"
              className="absolute inset-x-4 top-14 z-20 rounded-2xl border border-red-200 bg-red-50 px-4 py-2.5 text-xs font-semibold text-red-700 shadow-sm"
            >
              {searchError}
            </div>
          )}

          {/* THANH CHỌN NHANH ĐỊA ĐIỂM HOẶC Ô LƯỚI TRÊN BẢN ĐỒ (chỉ hiện ở chế độ embedded; fullscreen nhường chỗ sạch cho Bottom Sheet) */}
          {!isFullscreen && responseMode === "points" && locations.length > 0 && mapStatus === "ready" && !selectedLocationKey && (
            <div
              aria-label="Địa điểm tuyển dụng nổi bật trên bản đồ"
              className="pointer-events-none absolute inset-x-3 bottom-3 z-10 flex gap-2 overflow-x-auto pb-1"
            >
              {locations.slice(0, 6).map((loc) => (
                <button
                  key={loc.locationKey}
                  type="button"
                  data-testid={`map-pin-chip-${loc.locationKey}`}
                  onClick={() => {
                    openLocationPin(loc.locationKey)
                    if (mapRef.current) {
                      suppressNextMovePromptRef.current = true
                      mapRef.current.easeTo({
                        center: [loc.longitude, loc.latitude],
                        zoom: Math.max(mapRef.current.getZoom(), 15.5),
                        duration: 380,
                      })
                    }
                  }}
                  className="pointer-events-auto shrink-0 rounded-2xl border border-slate-200/90 bg-white/95 px-3 py-1.5 text-left text-xs shadow-md backdrop-blur-xs transition hover:border-[#1847c6] cursor-pointer"
                >
                  <div className="flex items-center gap-1.5 font-bold text-slate-900">
                    {loc.hasUrgent && <span className="text-red-600">⚡</span>}
                    <span className="max-w-[155px] truncate">{loc.label}</span>
                    {loc.verifiedAny && <span className="text-[#1847c6]">✓</span>}
                  </div>
                  <div className="flex items-center gap-1.5 text-[11px] font-semibold text-emerald-700">
                    <span>
                      {loc.primarySalaryDisplay} · {loc.openVacancies} chỗ
                    </span>
                    {loc.distanceKm != null && (
                      <span className="rounded bg-slate-100 px-1 text-[10px] font-bold text-slate-600">
                        {loc.distanceKm.toFixed(1)} km
                      </span>
                    )}
                  </div>
                </button>
              ))}
            </div>
          )}

          {!isFullscreen && responseMode === "grid" && gridCells.length > 0 && mapStatus === "ready" && (
            <div
              aria-label="Ô lưới mật độ tuyển dụng"
              className="pointer-events-none absolute inset-x-3 bottom-3 z-10 flex gap-2 overflow-x-auto pb-1"
            >
              {gridCells.slice(0, 6).map((cell) => (
                <button
                  key={cell.cellKey}
                  type="button"
                  data-testid={`map-grid-chip-${cell.cellKey}`}
                  onClick={() => {
                    if (mapRef.current) {
                      suppressNextMovePromptRef.current = true
                      mapRef.current.fitBounds(
                        [
                          [cell.minLng, cell.minLat],
                          [cell.maxLng, cell.maxLat],
                        ],
                        { padding: 48, maxZoom: 16, duration: 420 },
                      )
                    }
                  }}
                  className="pointer-events-auto shrink-0 rounded-2xl border border-orange-200 bg-white/95 px-3 py-1.5 text-left text-xs shadow-md backdrop-blur-xs hover:border-orange-500 cursor-pointer"
                >
                  <div className="font-bold text-slate-900">{cell.primarySalaryDisplay}</div>
                  <div className="text-[11px] text-orange-700 font-semibold">
                    {cell.locationCount} địa điểm · {cell.openVacancies} chỗ trống
                  </div>
                </button>
              ))}
            </div>
          )}

          {/* NGĂN CHI TIẾT ĐỊA ĐIỂM KHI BẤM VÀO GHIM ĐƠN HOẶC GHIM NHIỀU TIN (BR-JMAP-05) */}
          {selectedLocationKey && (
            <div
              data-testid="map-location-drawer"
              className={`absolute inset-x-3 ${effectiveBottomInset} z-30 mx-auto flex max-h-[54%] max-w-2xl flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl`}
            >
              <div className="flex items-start justify-between gap-3 border-b border-slate-100 px-4 py-3">
                <div className="min-w-0">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="rounded-full bg-[#eef4ff] px-2.5 py-0.5 text-[11px] font-extrabold text-[#1847c6]">
                      {selectedPinDetail
                        ? `${selectedPinDetail.jobCount} tin · ${selectedPinDetail.openVacancies} chỗ trống`
                        : "Đang tải địa điểm…"}
                    </span>
                    {(() => {
                      const activePin = locations.find((l) => l.locationKey === selectedLocationKey)
                      if (!activePin) return null
                      return activePin.hasVerifiedPin ? (
                        <span className="rounded-full bg-emerald-50 px-2 py-0.5 text-[10px] font-bold text-emerald-700">
                          📍 Đã xác nhận ghim
                        </span>
                      ) : (
                        <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-medium text-slate-600">
                          Vị trí theo địa chỉ đăng ký
                        </span>
                      )
                    })()}
                  </div>
                  <p className="mt-1 truncate text-xs text-slate-500">
                    {selectedPinDetail?.items[0]?.address ??
                      locations.find((l) => l.locationKey === selectedLocationKey)?.address ??
                      ""}
                  </p>
                </div>
                <button
                  type="button"
                  aria-label="Đóng chi tiết địa điểm"
                  onClick={closeLocationPin}
                  className="rounded-full border border-slate-200 px-2.5 py-1 text-xs font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
                >
                  Đóng ×
                </button>
              </div>

              <div className="divide-y divide-slate-100 overflow-y-auto px-4 py-2">
                {loadingPinDetail ? (
                  <p className="py-6 text-center text-xs font-medium text-slate-500">
                    Đang tải đúng các tin khớp bộ lọc tại địa điểm này…
                  </p>
                ) : pinDetailError ? (
                  <p className="py-5 text-center text-xs font-semibold text-red-600">{pinDetailError}</p>
                ) : !selectedPinDetail || selectedPinDetail.items.length === 0 ? (
                  <p className="py-5 text-center text-xs text-slate-500">
                    Không còn tin nào tại địa điểm này khớp với bộ lọc hiện tại.
                  </p>
                ) : (
                  selectedPinDetail.items.map((job) => {
                    const badge = formatJobTypeBadge(job.jobType)
                    const journeyEval = journeyEvaluationMap.get(job.id)
                    return (
                      <div
                        key={job.id}
                        data-testid={`drawer-job-item-${job.id}`}
                        className="py-3 space-y-2"
                      >
                        <div className="flex items-center justify-between gap-3">
                          <div className="min-w-0">
                            <div className="flex flex-wrap items-center gap-1.5">
                              {job.urgent && (
                                <span className="rounded-full bg-red-100 px-2 py-0.5 text-[10px] font-extrabold text-red-700">
                                  GẤP
                                </span>
                              )}
                              <span className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${badge.bg} ${badge.fg}`}>
                                {badge.text}
                              </span>
                              <a
                                href={`#/job/${job.id}`}
                                className="truncate text-sm font-bold text-slate-900 hover:text-[#1847c6]"
                              >
                                {job.title}
                              </a>
                            </div>
                            <div className="mt-0.5 flex flex-wrap items-center gap-2 text-xs text-slate-500">
                              <span className="truncate font-medium">{job.companyName}</span>
                              {job.isCompanyVerified && (
                                <span className="font-semibold text-[#1847c6]">✓ Đã xác minh</span>
                              )}
                              <span>• Còn {job.availableShiftsCount} ca/nhóm nhận đơn</span>
                              {job.distanceKm != null && (
                                <span className="font-semibold text-slate-700">• Cách {job.distanceKm} km</span>
                              )}
                            </div>
                          </div>

                          <div className="flex shrink-0 flex-col items-end gap-1.5">
                            <span className="text-sm font-extrabold text-emerald-700">
                              {formatJobSalarySummary(job)}
                            </span>
                            <div className="flex items-center gap-1.5">
                              {!journeyEval && (
                                <button
                                  type="button"
                                  data-testid={`drawer-check-journey-${job.id}`}
                                  onClick={() => {
                                    setJourneyOpen(true)
                                    void evaluateJourneyNow({ extraJobIds: [job.id] })
                                  }}
                                  className="rounded-lg border border-[#1847c6]/30 bg-[#eef4ff] px-2.5 py-1 text-[11px] font-bold text-[#1847c6] hover:bg-[#dce8ff] transition cursor-pointer"
                                >
                                  ⏱ Kịp ca?
                                </button>
                              )}
                              <a
                                href={`#/job/${job.id}`}
                                className="rounded-lg bg-[#1847c6] px-3 py-1 text-[11px] font-bold text-white hover:bg-blue-800 transition"
                              >
                                Xem tin →
                              </a>
                            </div>
                          </div>
                        </div>

                        {journeyEval && journeyResult && (
                          <JourneyVerdictCard
                            evaluation={journeyEval}
                            travelMode={journeyResult.travelMode}
                            onSwitchWorkDate={(nextDate) => {
                              changeJourneyWorkDate(nextDate)
                              if (!journeyAfterShift) void evaluateJourneyNow({ workDate: nextDate, extraJobIds: [job.id] })
                            }}
                          />
                        )}
                      </div>
                    )
                  })
                )}
              </div>
            </div>
          )}
          {/* CHÚ THÍCH MÀU GỌN DẠNG NÚT NỔI ? CHO CHẾ ĐỘ FULL-SCREEN (TIẾT KIỆM KHÔNG GIAN BẢN ĐỒ) */}
          {isFullscreen && mapStatus === "ready" && (
            <div className={`absolute right-3 ${effectiveBottomInset} z-20 flex flex-col items-end gap-2`}>
              {legendOpen && (
                <div className="rounded-2xl border border-slate-200 bg-white/95 p-3 text-[11px] text-slate-700 shadow-xl backdrop-blur-md space-y-1.5">
                  <div className="font-extrabold text-slate-900">Chú thích màu ghim</div>
                  <div className="flex items-center gap-2">
                    <span className="size-2.5 rounded-full bg-[#1847c6]" /> Ca lẻ linh hoạt
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="size-2.5 rounded-full bg-[#7c3aed]" /> Cố định tuần
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="size-2.5 rounded-full bg-[#059669]" /> Theo dự án
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="size-2.5 rounded-full bg-[#ea580c]" /> Cụm / Ô lưới nhiều việc
                  </div>
                  <div className="pt-1 border-t border-slate-100 text-[10px] text-slate-400">
                    Nền bản đồ © TrackAsia
                  </div>
                </div>
              )}
              <button
                type="button"
                aria-label="Chú thích màu ghim bản đồ"
                aria-expanded={legendOpen}
                onClick={() => setLegendOpen((v) => !v)}
                className="grid size-9 place-items-center rounded-full border border-slate-200 bg-white/95 text-xs font-extrabold text-slate-700 shadow-lg backdrop-blur-xs hover:border-[#1847c6] hover:text-[#1847c6] cursor-pointer"
                title="Chú thích màu ghim"
              >
                ?
              </button>
            </div>
          )}
        </div>

        {/* CHÚ THÍCH MÀU LOẠI CÔNG VIỆC (chỉ hiện thanh chân trang ở chế độ embedded) */}
        {!isFullscreen && (
          <div className="flex flex-wrap items-center justify-between gap-2 border-t border-slate-200/80 bg-slate-50 px-4 py-1.5 text-[11px] text-slate-600">
            <div className="flex flex-wrap items-center gap-3">
              <span className="inline-flex items-center gap-1 font-medium">
                <span className="size-2.5 rounded-full bg-[#1847c6]" /> Ca lẻ
              </span>
              <span className="inline-flex items-center gap-1 font-medium">
                <span className="size-2.5 rounded-full bg-[#7c3aed]" /> Cố định tuần
              </span>
              <span className="inline-flex items-center gap-1 font-medium">
                <span className="size-2.5 rounded-full bg-[#059669]" /> Dự án
              </span>
              <span className="inline-flex items-center gap-1 font-medium">
                <span className="size-2.5 rounded-full bg-[#ea580c]" /> Cụm / Ô lưới nhiều việc
              </span>
            </div>
            <span className="text-[10px] text-slate-400">Nền bản đồ © TrackAsia</span>
          </div>
        )}
      </div>
    </MapErrorBoundary>
  )
}

function setupDiscoveryLayers(
  map: maplibregl.Map,
  initialLocations: MapLocationPinDto[],
  initialGrid: MapGridCellDto[],
) {
  if (map.getSource(SOURCE_ID)) return

  map.addSource(SOURCE_JOURNEY_LINK_ID, { type: "geojson", data: { type: "FeatureCollection", features: [] } })
  map.addLayer({
    id: "cjs-journey-link-line",
    type: "line",
    source: SOURCE_JOURNEY_LINK_ID,
    paint: { "line-color": "#4338ca", "line-width": 3, "line-dasharray": [2, 2] },
  })

  // 1. Nguồn vòng tròn bán kính & điểm tâm (Trường / Nhà / GPS)
  map.addSource(SOURCE_RADIUS_ID, {
    type: "geojson",
    data: { type: "FeatureCollection", features: [] },
  })
  map.addLayer({
    id: LAYER_RADIUS_FILL,
    type: "fill",
    source: SOURCE_RADIUS_ID,
    paint: {
      "fill-color": "#2563eb",
      "fill-opacity": 0.08,
    },
  })
  map.addLayer({
    id: LAYER_RADIUS_LINE,
    type: "line",
    source: SOURCE_RADIUS_ID,
    paint: {
      "line-color": "#1847c6",
      "line-width": 2,
      "line-dasharray": [3, 2],
    },
  })

  map.addSource(SOURCE_ORIGIN_ID, {
    type: "geojson",
    data: { type: "FeatureCollection", features: [] },
  })
  map.addLayer({
    id: LAYER_ORIGIN_POINT,
    type: "circle",
    source: SOURCE_ORIGIN_ID,
    paint: {
      "circle-radius": 8,
      "circle-color": "#0f172a",
      "circle-stroke-width": 3,
      "circle-stroke-color": "#ffffff",
    },
  })

  // 2. Nguồn Ô lưới (mode = grid)
  map.addSource(SOURCE_GRID_ID, {
    type: "geojson",
    data: buildGridCellsGeoJson(initialGrid),
  })
  map.addLayer({
    id: LAYER_GRID_CIRCLE,
    type: "circle",
    source: SOURCE_GRID_ID,
    paint: {
      "circle-color": ["step", ["get", "jobCount"], "#ea580c", 10, "#dc2626", 30, "#991b1b"],
      "circle-radius": ["step", ["get", "jobCount"], 22, 10, 27, 30, 32],
      "circle-stroke-width": 3,
      "circle-stroke-color": "#ffffff",
      "circle-opacity": 0.92,
    },
  })
  map.addLayer({
    id: LAYER_GRID_COUNT,
    type: "symbol",
    source: SOURCE_GRID_ID,
    layout: {
      "text-field": ["to-string", ["get", "jobCount"]],
      "text-font": ["DIN Pro Bold", "Arial Unicode MS Bold"],
      "text-size": 13,
      "text-allow-overlap": true,
    },
    paint: {
      "text-color": "#ffffff",
    },
  })

  // 3. Nguồn Điểm địa điểm có gộp cụm client (mode = points)
  map.addSource(SOURCE_ID, {
    type: "geojson",
    data: buildLocationsGeoJson(initialLocations),
    cluster: true,
    clusterRadius: 50,
    clusterMaxZoom: 14,
    clusterProperties: {
      sumJobCount: ["+", ["get", "jobCount"]],
      sumOpenVacancies: ["+", ["get", "openVacancies"]],
      minHourly: ["min", ["coalesce", ["get", "minHourly"], 999999999]],
    },
  })

  map.addLayer({
    id: LAYER_CLUSTERS,
    type: "circle",
    source: SOURCE_ID,
    filter: ["has", "point_count"],
    paint: {
      "circle-color": ["step", ["get", "sumJobCount"], "#ea580c", 10, "#dc2626", 30, "#991b1b"],
      "circle-radius": ["step", ["get", "sumJobCount"], 20, 10, 25, 30, 30],
      "circle-stroke-width": 3,
      "circle-stroke-color": "#ffffff",
    },
  })

  map.addLayer({
    id: LAYER_CLUSTER_COUNT,
    type: "symbol",
    source: SOURCE_ID,
    filter: ["has", "point_count"],
    layout: {
      "text-field": ["to-string", ["get", "sumJobCount"]],
      "text-font": ["DIN Pro Bold", "Arial Unicode MS Bold"],
      "text-size": 13,
      "text-allow-overlap": true,
    },
    paint: {
      "text-color": "#ffffff",
    },
  })

  map.addLayer({
    id: LAYER_UNCLUSTERED_HALO,
    type: "circle",
    source: SOURCE_ID,
    filter: ["==", ["get", "locationKey"], "__NONE__"],
    paint: {
      "circle-radius": 18,
      "circle-color": "rgba(24, 71, 198, 0.22)",
      "circle-stroke-width": 2,
      "circle-stroke-color": "#1847c6",
    },
  })

  map.addLayer({
    id: LAYER_UNCLUSTERED_CIRCLE,
    type: "circle",
    source: SOURCE_ID,
    filter: ["!", ["has", "point_count"]],
    paint: {
      "circle-color": [
        "case",
        ["==", ["get", "hasUrgent"], true],
        "#dc2626",
        ["==", ["get", "jobTypeTag"], "RecurringParttime"],
        "#7c3aed",
        ["==", ["get", "jobTypeTag"], "ProjectDeadline"],
        "#059669",
        "#1847c6",
      ],
      "circle-radius": ["case", [">", ["get", "jobCount"], 1], 10, 8],
      "circle-stroke-width": 2.5,
      "circle-stroke-color": "#ffffff",
    },
  })

  map.addLayer({
    id: LAYER_UNCLUSTERED_LABEL,
    type: "symbol",
    source: SOURCE_ID,
    filter: ["!", ["has", "point_count"]],
    minzoom: 12.2,
    layout: {
      "text-field": ["get", "primarySalaryDisplay"],
      "text-font": ["DIN Pro Bold", "Arial Unicode MS Bold"],
      "text-size": 11.5,
      "text-offset": [0, -1.5],
      "text-anchor": "bottom",
      "text-allow-overlap": false,
      "text-optional": true,
      "text-padding": 3,
    },
    paint: {
      "text-color": "#0f172a",
      "text-halo-color": "#ffffff",
      "text-halo-width": 2,
    },
  })
}

function fitMapToLocations(
  map: maplibregl.Map,
  locations: MapLocationPinDto[],
  markProgrammaticMove: () => void,
) {
  if (locations.length === 0) return
  if (locations.length === 1) {
    markProgrammaticMove()
    map.easeTo({
      center: [locations[0].longitude, locations[0].latitude],
      zoom: 14.8,
      duration: 450,
    })
    return
  }

  const bounds = new maplibregl.LngLatBounds()
  for (const loc of locations) {
    bounds.extend([loc.longitude, loc.latitude])
  }
  markProgrammaticMove()
  map.fitBounds(bounds, {
    padding: { top: 64, bottom: 72, left: 48, right: 48 },
    maxZoom: 15,
    duration: 500,
  })
}
