import { useCallback, useEffect, useMemo, useRef, useState, type MutableRefObject } from "react"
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
  formatShortDateDdMm,
  formatShiftSpanHHmm,
  formatLocalTimeHHmm,
  getJourneyVerdictMeta,
  journeysApi,
  normalizeDepartTimeToApi,
  type EvaluateJourneyResponse,
  type JourneyOccurrenceEvaluationDto,
  type JourneyJobEvaluationDto,
  type JourneyTravelMode,
} from "../../api/journeys"
import { formatShiftSalaryVi, recruitersApi } from "../../api"
import { getTrackAsiaVectorStyleUrl, resolveInitialDiscoveryCamera } from "../../config/mapConfig"
import { GOOGLE_MAPS_TILE_SUBDOMAINS, GOOGLE_MAPS_TILE_URL, isWebGL2Supported, MapErrorBoundary } from "../JobLocationMap"
import { JourneyLaunchButton, JourneyPlannerBar, type JourneyOriginDraft } from "./JourneyPlannerBar"
import { JourneyGuideCard, isJourneyGuideClosed, rememberJourneyGuideClosed } from "./JourneyGuideCard"
import { JourneyVerdictCard } from "./JourneyVerdictCard"
import { JourneyPanel, type JourneyStep } from "./JourneyPanel"
import SchoolSearchInput from "./SchoolSearchInput"
import { getChosenSchool, setChosenSchool, type SchoolChoice } from "../../utils/chosenSchool"
import JourneyAfterShiftFields, { toAfterShiftInput, type JourneyAfterShiftDraft } from "./JourneyAfterShiftFields"
import JourneyShiftComparison from "./JourneyShiftComparison"
import JourneyRoutePanel from "./JourneyRoutePanel"
import type { JourneyLink } from "../../utils/journeyLink"
import { suggestFreeTime } from "../../utils/journeyFreeTime"
import { schedulesApi, type JobSeekerScheduleOverviewDto } from "../../api/schedules"
import { useStore } from "../../store"
import { useJourneyRoutePlan } from "./useJourneyRoutePlan"
import SecondShiftPanel from "./SecondShiftPanel"
import SecondShiftWeekTable from "./SecondShiftWeekTable"
import type { MidStopPlace, PlanJourneyRouteRequest, SecondShiftSuggestionDto } from "../../api/journeys"
import { useSecondShift } from "./useSecondShift"
import { secondShiftApplyKey, useSecondShiftApply } from "./useSecondShiftApply"
import { buildRouteFeatures, getRoutesBounds } from "../../utils/journeyRoutes"

try {
  maplibregl.setWorkerUrl(maplibreglWorker)
} catch {
  // Bỏ qua trong môi trường test không có Web Worker
}

const SOURCE_ID = "cjs-job-locations"
const LAYER_CLUSTERS = "cjs-clusters"
const LAYER_UNCLUSTERED_HALO = "cjs-unclustered-halo"
const LAYER_UNCLUSTERED_CIRCLE = "cjs-unclustered-circle"

/** Mức zoom chuyển từ ô tròn đếm số job sang thẻ tag chi tiết (tên việc + mức lương) */
const DETAIL_TAG_ZOOM = 14
const MAX_VISIBLE_DETAIL_TAGS = 120
const ORANGE_CLUSTER_COLOR = "#ff6300"
const ORANGE_BADGE_PREFIX = "cjs-orange-badge-"

const SOURCE_GRID_ID = "cjs-job-grid"
const LAYER_GRID_CIRCLE = "cjs-grid-circle"

/**
 * Vẽ ảnh vòng tròn cam kèm số lượng màu trắng đậm (HiDPI 2x) trực tiếp bằng Canvas
 * để không bao giờ bị mất số khi font PBF trên máy chủ bản đồ (TrackAsia / Google) lỗi hoặc thiếu glyph 0–9.
 */
function ensureOrangeCountBadge(map: maplibregl.Map, imageId: string) {
  if (!imageId.startsWith(ORANGE_BADGE_PREFIX) || map.hasImage(imageId)) return
  if (typeof document === "undefined") return

  const rawLabel = imageId.slice(ORANGE_BADGE_PREFIX.length).trim() || "1"
  const pixelRatio = 2
  const radius = rawLabel.length >= 3 ? 21.5 : rawLabel.length === 2 ? 18.5 : 16.5
  const pad = 5
  const logicalSize = Math.ceil((radius + pad) * 2)
  const canvas = document.createElement("canvas")
  canvas.width = logicalSize * pixelRatio
  canvas.height = logicalSize * pixelRatio

  const ctx = canvas.getContext("2d")
  if (!ctx) return
  ctx.scale(pixelRatio, pixelRatio)

  const cx = logicalSize / 2
  const cy = logicalSize / 2

  ctx.save()
  ctx.shadowColor = "rgba(15, 23, 42, 0.24)"
  ctx.shadowBlur = 4
  ctx.shadowOffsetX = 0
  ctx.shadowOffsetY = 1.5
  ctx.beginPath()
  ctx.arc(cx, cy, radius, 0, Math.PI * 2)
  ctx.fillStyle = ORANGE_CLUSTER_COLOR
  ctx.fill()
  ctx.restore()

  ctx.beginPath()
  ctx.arc(cx, cy, radius, 0, Math.PI * 2)
  ctx.lineWidth = 1.6
  ctx.strokeStyle = "rgba(255, 255, 255, 0.92)"
  ctx.stroke()

  ctx.fillStyle = "#ffffff"
  ctx.font = `800 ${rawLabel.length >= 3 ? 12.5 : 13.5}px "Be Vietnam Pro", system-ui, -apple-system, sans-serif`
  ctx.textAlign = "center"
  ctx.textBaseline = "middle"
  ctx.fillText(rawLabel, cx, cy + 0.5)

  const imgData = ctx.getImageData(0, 0, canvas.width, canvas.height)
  try {
    map.addImage(imageId, imgData, { pixelRatio })
  } catch {
    // Bỏ qua nếu ảnh đã được đăng ký song song
  }
}

const SOURCE_RADIUS_ID = "cjs-radius-circle"
const LAYER_RADIUS_FILL = "cjs-radius-fill"
const LAYER_RADIUS_LINE = "cjs-radius-line"

const SOURCE_ORIGIN_ID = "cjs-radius-origin"
const SOURCE_JOURNEY_LINK_ID = "cjs-journey-link"
const SOURCE_JOURNEY_ROUTES_ID = "cjs-journey-routes"
const LAYER_JOURNEY_ROUTES_HIT = "cjs-journey-routes-hit"
const LAYER_ORIGIN_POINT = "cjs-radius-origin-point"

const STYLE_LOAD_TIMEOUT_MS = 10_000
const RADIUS_CHOICES = [3, 5, 7, 10] as const

function buildGoogleRasterStyle(glyphsUrl?: string): maplibregl.StyleSpecification {
  return {
    version: 8,
    ...(glyphsUrl ? { glyphs: glyphsUrl } : {}),
    sources: {
      "google-tiles": {
        type: "raster",
        tiles: [...GOOGLE_MAPS_TILE_SUBDOMAINS].map(
          (s) => `${GOOGLE_MAPS_TILE_URL.replace("{s}", s)}&hl=vi&scale=2`,
        ),
        tileSize: 256,
        attribution: "&copy; Google Maps",
      },
    },
    layers: [
      {
        id: "google-tiles-layer",
        type: "raster",
        source: "google-tiles",
        minzoom: 0,
        maxzoom: 22,
      },
    ],
  }
}

export interface AdminAreaSelectionChange {
  provinceCode: string
  wardCode?: string
  wardName?: string
  legacyDistrictCode?: string
  legacyDistrictName?: string
}

export interface FullscreenMapUiState {
  geoMode: JobDiscoveryGeoMode
  originKind: "campus" | "home" | "gps"
  radiusKm: number
  schoolLabel: string | null
  appliedScopeLabel: string
  searching: boolean
  locatingOrigin: boolean
  originNotice: string | null
  campuses: CampusReferenceDto[]
  areaCountLevel: "legacyDistrict" | "ward"
  areaCounts: AreaCountItemDto[]
  suggestedWards: WardReferenceDto[]
  suggestedLegacyDistricts: LegacyDistrictReferenceDto[]
  selectedPinDetail: GetLocationJobsResponse | null
  selectedLocationKey: string | null
  loadingPinDetail: boolean
  mapProvider: "trackasia" | "google"
}

const DEFAULT_DEPART_TIME = "17:15"

export interface JobMapExplorerHandle {
  selectCampus: (campusCode: string, radiusKm?: number) => void
  selectSchool: (school: SchoolChoice, radiusKm?: number) => void
  setRadiusKm: (km: number) => void
  triggerGps: () => void
  startPickHomeOnMap: () => void
  geocodeHomeAddress: (address: string) => Promise<void>
  selectArea: (sel: AdminAreaSelectionChange) => void
  setAreaCountLevel: (level: "legacyDistrict" | "ward") => void
  setAreaSearchQuery: (q: string) => void
  resetScope: () => void
  openJourneyForJob: (jobId: number, shiftRef?: string) => void
  /** Vẽ đường cho một ca đã có kết quả đánh giá, không tính lại. */
  showRoute: (jobId: number, occurrence: JourneyOccurrenceEvaluationDto) => void
  clearJourney: () => void
  clearSelectedPin: () => void
}

declare global {
  interface Window {
    __CJS_FORCE_DISABLE_WEBGL?: boolean
    __CJS_FORCE_GRID_MODE?: boolean
    __CJS_MAP_TEST_API?: {
      triggerViewportMove: (bounds: ViewportBoundsDto, manual?: boolean) => void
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
  // A null snapshot clears the previous area while the viewport is too wide to query.
  onDiscoverySnapshot?: (response: SearchJobDiscoveryResponse | null, locations: MapLocationPinDto[]) => void
  onJourneyEvaluationChange?: (response: EvaluateJourneyResponse | null) => void
  onAdminAreaSelect?: (selection: AdminAreaSelectionChange) => void
  heightClassName?: string
  /** "fullscreen": phủ kín toàn màn hình không viền bo (dùng cho Dialog từ Trang chủ); "embedded": thẻ bo góc trên trang */
  layout?: "embedded" | "fullscreen"
  /** Khoảng trống phía trên cho thanh tìm kiếm nổi (chế độ fullscreen) */
  topOverlayInsetClassName?: string
  /** Khoảng trống phía dưới dành cho Bottom Sheet khi ở chế độ fullscreen */
  bottomInsetClassName?: string
  /** Handle điều khiển từ thanh tìm kiếm hợp nhất ở chế độ fullscreen */
  explorerRef?: MutableRefObject<JobMapExplorerHandle | null>
  /** Việc cần mở thẳng đường đi khi vào bản đồ (từ nút "Xem đường đi" ở trang khác) */
  initialJourney?: JourneyLink | null
  /** Báo trạng thái bản đồ lên UI fullscreen để đồng bộ 1 nguồn duy nhất */
  onFullscreenUiState?: (state: FullscreenMapUiState) => void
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
    code: "fpt-hoa-lac",
    universityName: "Trường Đại học FPT Hà Nội",
    campusName: "Cơ sở Khu CNC Hòa Lạc",
    shortLabel: "ĐH FPT Hà Nội - Hòa Lạc",
    address: "Khu Công nghệ cao Hòa Lạc, Xã Hòa Lạc, Hà Nội",
    provinceCode: "01",
    wardCode: "09988",
    legacyDistrictCode: "276",
    latitude: 21.0131,
    longitude: 105.5262,
  },
  {
    id: 2,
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
    id: 3,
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
    id: 4,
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
  topOverlayInsetClassName = "top-[116px]",
  bottomInsetClassName,
  explorerRef,
  initialJourney,
  onFullscreenUiState,
}: JobMapExplorerProps) {
  const isFullscreen = layout === "fullscreen"
  const effectiveBottomInset = bottomInsetClassName ?? (isFullscreen ? "bottom-20" : "bottom-3")
  const [legendOpen, setLegendOpen] = useState(false)
  const [mapProvider, setMapProvider] = useState<"trackasia" | "google">("google")
  const [styleVersion, setStyleVersion] = useState(0)
  const trackAsiaGlyphsRef = useRef<string | undefined>(undefined)
  const mapContainerRef = useRef<HTMLDivElement | null>(null)
  const mapRef = useRef<maplibregl.Map | null>(null)
  const searchTrackerRef = useRef(createSequencedRequestTracker())
  const locationTrackerRef = useRef(createSequencedRequestTracker())
  const journeyTrackerRef = useRef(createSequencedRequestTracker())
  const manualPendingViewportRef = useRef(false)

  const [geoMode, setGeoMode] = useState<JobDiscoveryGeoMode>("AdminArea")
  const [appliedViewport, setAppliedViewport] = useState<ViewportBoundsDto | null>(null)
  const [pendingViewport, setPendingViewport] = useState<ViewportBoundsDto | null>(null)
  const tooWide = geoMode === "Viewport" && isWideViewport(appliedViewport)
  const pendingTooWide = isWideViewport(pendingViewport)
  const needsConfirmation = geoMode === "Radius" || manualPendingViewportRef.current
  const [currentZoom, setCurrentZoom] = useState<number>(12.0)
  const [showDetailTags, setShowDetailTags] = useState<boolean>(false)
  const showDetailTagsRef = useRef<boolean>(false)
  const [tagViewportVersion, setTagViewportVersion] = useState<number>(0)
  const tagMarkersRef = useRef<
    Map<string, { marker: maplibregl.Marker; root: HTMLDivElement; el: HTMLButtonElement; loc: MapLocationPinDto }>
  >(new Map())

  // Trạng thái Mốc 2: Quanh một điểm (Trường / Nhà-Trọ tạm / GPS) & Hành chính kép (Phường mới / Quận cũ)
  const [campuses, setCampuses] = useState<CampusReferenceDto[]>(DEFAULT_FALLBACK_CAMPUSES)
  const [originKind, setOriginKind] = useState<"campus" | "home" | "gps">("campus")
  const [school, setSchool] = useState<SchoolChoice | null>(getChosenSchool)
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
  const [guideOpen, setGuideOpen] = useState(() => !initialJourney && !isJourneyGuideClosed())
  const dismissGuide = () => {
    rememberJourneyGuideClosed()
    setGuideOpen(false)
  }
  // Đã vào được bảng tính giờ (kể cả mở từ đường dẫn) thì thẻ giới thiệu không cần hiện lại trong phiên này.
  useEffect(() => {
    if (journeyOpen) setGuideOpen(false)
  }, [journeyOpen])
  // Không điền sẵn trường nào: chỉ dùng trường ứng viên đã chọn trong phiên này.
  const [journeyOrigin, setJourneyOrigin] = useState<JourneyOriginDraft | null>(() => {
    const chosen = getChosenSchool()
    return chosen ? { ...chosen, source: "campus" } : null
  })
  const [editingForm, setEditingForm] = useState(false)
  const [secondOpen, setSecondOpen] = useState(false)
  const [pendingOpen, setPendingOpen] = useState<JourneyLink | null>(null)
  // Đường dẫn yêu cầu mở thẳng ca 2: chờ đường ca 1 vẽ xong mới sang bước đó.
  const [secondRequested, setSecondRequested] = useState(false)
  const [pendingRecalc, setPendingRecalc] = useState(false)
  const recalcAfterSearchRef = useRef(false)
  const journeyOneLegOriginRef = useRef<JourneyOriginDraft | null>(null)
  const [pickingJourneyOriginOnMap, setPickingJourneyOriginOnMap] = useState(false)
  const [pickingJourneyDestinationOnMap, setPickingJourneyDestinationOnMap] = useState(false)
  const [journeyAfterShift, setJourneyAfterShift] = useState<JourneyAfterShiftDraft | null>(null)
  const [journeyLinkedJob, setJourneyLinkedJob] = useState<JourneyJobEvaluationDto | null>(null)
  const [journeyWorkDate, setJourneyWorkDate] = useState<string>(() => filters.workDate || getDefaultLocalDateIso())
  const [journeyDepartTime, setJourneyDepartTime] = useState<string>(DEFAULT_DEPART_TIME)
  // Giờ đi được điền theo thời khóa biểu (chỉ đọc) cho tới khi người dùng tự sửa.
  const departTimeTouchedRef = useRef(false)
  const [autoDepartTime, setAutoDepartTime] = useState<string | null>(null)
  const { user } = useStore()
  const isSeeker = Boolean(user && (!user.role || user.role === "seeker"))
  // undefined: đang tải; null: không dùng được.
  const [mySchedule, setMySchedule] = useState<JobSeekerScheduleOverviewDto | null | undefined>(isSeeker ? undefined : null)
  const [pendingRoute, setPendingRoute] = useState<{ jobId: number; occurrence: JourneyOccurrenceEvaluationDto } | null>(null)
  const [askDepart, setAskDepart] = useState<{ jobId: number; occurrence: JourneyOccurrenceEvaluationDto } | null>(null)
  const shownRouteRef = useRef<{ jobId: number; occurrence: JourneyOccurrenceEvaluationDto } | null>(null)
  // Trước mắt chỉ tính cho xe máy. API vẫn nhận "walk" nếu sau này bật lại.
  const journeyTravelMode: JourneyTravelMode = "moto"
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
      const current = school ?? getChosenSchool()
      if (!current) return null
      return {
        latitude: current.latitude,
        longitude: current.longitude,
        radiusKm,
        centerLabel: current.label,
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
  }, [geoMode, originKind, school, radiusKm, homeOrigin, gpsOrigin])

  const fallbackJourneyOrigin = useMemo<JourneyOriginDraft | null>(() => {
    if (activeRadiusCenter) {
      return {
        latitude: activeRadiusCenter.latitude,
        longitude: activeRadiusCenter.longitude,
        label: activeRadiusCenter.centerLabel || "Tâm tìm kiếm đang chọn",
        source: activeRadiusCenter.originKind === "campus" ? "campus" : "radius",
      }
    }
    const current = school ?? getChosenSchool()
    return current ? { ...current, source: "campus" } : null
  }, [activeRadiusCenter, school])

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

  // Đường đi thật của một ca. Không dùng chữ ký đánh giá ở trên vì nó đổi theo vùng bản đồ và bộ lọc.
  const routePlan = useJourneyRoutePlan(
    JSON.stringify([
      journeyOrigin?.latitude,
      journeyOrigin?.longitude,
      journeyDepartTime,
      journeyWorkDate,
      journeyTravelMode,
      journeyBufferMinutes,
      journeyAfterShift,
    ]),
  )
  // Đã vẽ đường thật cho cả hai chặng thì không cần đường nối thẳng A – Việc – B nữa.
  const routedLegs = (routePlan.plan?.legs ?? []).filter((leg) => leg.routes.length > 0)
  const hasTwoRoutedLegs = routedLegs.length >= 2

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
      const afterShiftInput = toAfterShiftInput(journeyAfterShift, targetWorkDate)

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
            ...(afterShiftInput && { afterShift: afterShiftInput }),
          },
          signal,
        )
        if (!journeyTrackerRef.current.isCurrent(seq)) return
        setJourneyLinkedJob(null)
        setJourneyResult(res)
        setJourneyEvalSig(evalSig)
        return res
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
    setEditingForm(false)
    setPendingOpen(null)
    routePlan.close()
    if (journeyAfterShift) leaveJourneyAfterShift()
    setPickingJourneyOriginOnMap(false)
    setPickingJourneyDestinationOnMap(false)
    onJourneyEvaluationChange?.(null)
  }, [journeyAfterShift, leaveJourneyAfterShift, onJourneyEvaluationChange, routePlan.close])

  const journeyHomeDraft: JourneyOriginDraft | null = homeOrigin
    ? { ...homeOrigin, label: "Nhà/Trọ đã chọn", source: "map-pin" }
    : null

  const chooseAfterShift = (direction: JourneyAfterShiftDraft["direction"] | null) => {
    setJourneyError(null)
    if (!direction) {
      if (journeyAfterShift) leaveJourneyAfterShift()
      return
    }
    if (journeyAfterShift?.direction === direction) return
    setPickingJourneyOriginOnMap(false)
    setPickingJourneyDestinationOnMap(false)
    let origin = journeyOrigin
    let destination = journeyAfterShift?.destination ?? null
    if (!journeyAfterShift) {
      journeyOneLegOriginRef.current = journeyOrigin
      origin = journeyOrigin ?? fallbackJourneyOrigin
      destination = journeyHomeDraft
    }
    // Đến trường thì đi từ nhà; đổi qua lại giữa hai chiều là đảo hai đầu.
    if (journeyAfterShift || direction === "home-to-school") [origin, destination] = [destination, origin]
    setJourneyOrigin(origin)
    setJourneyAfterShift({
      direction, destination, mustArriveByAt: "", homeBy: "", deadlineMode: "required", bufferMinutes: 0,
    })
  }
  const prevScopeAndFiltersKeyRef = useRef<string>("")
  const prevParentAreaSigRef = useRef<string>(
    `${filters.provinceCode ?? ""}:${filters.wardCode ?? ""}:${filters.legacyDistrictCode ?? ""}`,
  )

  // Tải danh sách cổng trường & gợi ý khu vực theo tỉnh
  useEffect(() => {
    let active = true
    const prov = effectiveFilters.provinceCode || "all"
    jobDiscoveryApi
      .getReferenceAreas({ provinceCode: prov, q: areaSearchText.trim() || undefined })
      .then((res) => {
        if (!active) return
        if (res.campuses && res.campuses.length > 0 && !areaSearchText.trim()) {
          setCampuses(res.campuses)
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
    const prov = effectiveFilters.provinceCode
    // Area counts require a province. Omitting it on the API defaults to Hà Nội.
    if (!prov || prov === "all") {
      setAreaCounts([])
      return
    }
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
      if (map && mapStatus === "ready" && filters.provinceCode) {
        const preset = resolveInitialDiscoveryCamera(filters.provinceCode)
        map.easeTo({ center: preset.center, zoom: preset.zoom, duration: 500 })
      }
    }
  }, [filters.provinceCode, filters.wardCode, filters.legacyDistrictCode, mapStatus])

  // Reset a nationwide search even when only the mode changed (no new province).
  useEffect(() => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready" || geoMode !== "AdminArea" || effectiveFilters.provinceCode) return
    map.fitBounds([[102, 8], [110, 23.5]], { padding: 30, duration: 450 })
  }, [mapStatus, geoMode, effectiveFilters.provinceCode])

  // Căn camera theo vòng bán kính mỗi khi tâm hoặc bán kính đổi
  useEffect(() => {
    if (geoMode !== "Radius" || !activeRadiusCenter) return
    setPendingViewport(null)
    const map = mapRef.current
    if (map && mapStatus === "ready") {
      map.easeTo({
        center: [activeRadiusCenter.longitude, activeRadiusCenter.latitude],
        zoom: resolveRadiusZoom(activeRadiusCenter.radiusKm),
        duration: 480,
      })
    }
  }, [geoMode, radiusKey, mapStatus])

  // Thực thi truy vấn đồng bộ Bản đồ + Danh sách (có khóa thứ tự chống phản hồi cũ đè phản hồi mới)
  useEffect(() => {
    if (tooWide) {
      searchTrackerRef.current.abortAll()
      locationTrackerRef.current.abortAll()
      setSearching(false)
      setSearchError(null)
      setLoadingPinDetail(false)
      setSelectedPinDetail(null)
      setSelectedLocationKey(null)
      setJourneyLinkedJob(null)
      locationsRef.current = []
      gridCellsRef.current = []
      setLocations([])
      setGridCells([])
      setTotals({ locationCount: 0, jobCount: 0, openShiftCount: 0, openVacancies: 0, remoteJobCount: 0 })
      setAppliedScope({ geoMode: "Viewport", scopeLabel: "Cần phóng to bản đồ" })
      onDiscoverySnapshot?.(null, [])
      return
    }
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

          if (geoMode === "AdminArea" && effectiveFilters.provinceCode && res.locations.length > 0 && mapRef.current && mapStatus === "ready") {
            fitMapToLocations(mapRef.current, res.locations)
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
  }, [scopeAndFiltersKey, filtersKey, radiusKey, geoMode, appliedViewport, tooWide, sortBy, sortOrder, page, pageSize])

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
    if (selectedLocationKey && !tooWide) {
      openLocationPin(selectedLocationKey)
    }
  }, [filtersKey, radiusKey, selectedLocationKey, openLocationPin, tooWide])

  const closeLocationPin = () => {
    locationTrackerRef.current.begin()
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    setLoadingPinDetail(false)
    setPinDetailError(null)
  }

  const handleSelectAreaSuggestion = (sel: AdminAreaSelectionChange) => {
    if (geoMode !== "AdminArea" && sel.provinceCode !== "all" && mapStatus === "ready") {
      const preset = resolveInitialDiscoveryCamera(sel.provinceCode)
      mapRef.current?.easeTo({ center: preset.center, zoom: preset.zoom, duration: 450 })
    }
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

  const handleGeocodeHomeAddress = async (explicitAddress?: string) => {
    const trimmed = (explicitAddress ?? homeAddressDraft).trim()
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

  const handleToggleMapProvider = () => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready") return
    const next: "trackasia" | "google" = mapProvider === "trackasia" ? "google" : "trackasia"
    setMapProvider(next)
    const nextStyle = next === "trackasia" ? getTrackAsiaVectorStyleUrl() : buildGoogleRasterStyle(trackAsiaGlyphsRef.current)
    map.once("style.load", () => {
      try {
        setupDiscoveryLayers(map, locationsRef.current, gridCellsRef.current)
        setStyleVersion((v) => v + 1)
      } catch {
        // Bỏ qua nếu map đã bị gỡ
      }
    })
    map.setStyle(nextStyle)
  }

  const handleZoomDelta = (delta: number, originalEvent: MouseEvent) => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready") return
    map.easeTo({ zoom: Math.max(map.getMinZoom(), Math.min(19, map.getZoom() + delta)), duration: 240 }, { originalEvent })
  }

  const handleSearchInCurrentArea = useCallback(() => {
    if (!pendingViewport) return
    locationTrackerRef.current.abortAll()
    setLoadingPinDetail(false)
    manualPendingViewportRef.current = false
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    setAppliedViewport(pendingViewport)
    setGeoMode("Viewport")
    setPendingViewport(null)
    if (page !== 1) {
      onPageChange(1)
    }
  }, [pendingViewport, page, onPageChange])

  // Tự động tải lại việc làm & ghim trên bản đồ sau khi người dùng dừng kéo/zoom chuột (debounce 380ms)
  useEffect(() => {
    if (!pendingViewport || needsConfirmation) return
    if (pickingHomeOnMap || pickingJourneyOriginOnMap || pickingJourneyDestinationOnMap) return
    const timerId = window.setTimeout(handleSearchInCurrentArea, pendingTooWide ? 0 : 380)

    return () => window.clearTimeout(timerId)
  }, [
    pendingViewport,
    pendingTooWide,
    needsConfirmation,
    handleSearchInCurrentArea,
    pickingHomeOnMap,
    pickingJourneyOriginOnMap,
    pickingJourneyDestinationOnMap,
  ])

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

  const applySchoolRadius = (choice: SchoolChoice, nextRad?: number) => {
    setSelectedLocationKey(null)
    setSelectedPinDetail(null)
    setPendingViewport(null)
    setAppliedViewport(null)
    setPickingHomeOnMap(false)
    setOriginNotice(null)
    setSchool(choice)
    setChosenSchool(choice)
    setOriginKind("campus")
    if (nextRad) setRadiusKm(nextRad)
    setGeoMode("Radius")
    if (page !== 1) onPageChange(1)
    // Danh sách việc đổi theo vùng mới nên đợi tìm xong rồi mới tính lại.
    const moved = activeRadiusCenter?.latitude !== choice.latitude ||
      activeRadiusCenter?.longitude !== choice.longitude || Boolean(nextRad && nextRad !== radiusKm)
    if (journeyResult && moved) recalcAfterSearchRef.current = true
  }

  // Expose imperative handle for Full-Screen Unified Search Bar
  useEffect(() => {
    if (!explorerRef) return
    explorerRef.current = {
      selectCampus: (campusCode: string, nextRad?: number) => {
        const campus = campuses.find((item) => item.code === campusCode)
        if (!campus) return
        applySchoolRadius(
          { latitude: campus.latitude, longitude: campus.longitude, label: campus.shortLabel },
          nextRad,
        )
      },
      selectSchool: applySchoolRadius,
      setRadiusKm: (km: number) => {
        setRadiusKm(km)
        if (page !== 1) onPageChange(1)
      },
      triggerGps: () => {
        handleRequestGpsOrigin()
      },
      startPickHomeOnMap: () => {
        setOriginKind("home")
        setPickingJourneyOriginOnMap(false)
        setPickingJourneyDestinationOnMap(false)
        setPickingHomeOnMap(true)
        setOriginNotice(null)
        setGeoMode("Radius")
      },
      geocodeHomeAddress: async (addr: string) => {
        setHomeAddressDraft(addr)
        await handleGeocodeHomeAddress(addr)
      },
      selectArea: (sel: AdminAreaSelectionChange) => {
        handleSelectAreaSuggestion(sel)
      },
      setAreaCountLevel: (lv: "legacyDistrict" | "ward") => {
        setAreaCountLevel(lv)
      },
      setAreaSearchQuery: (q: string) => {
        setAreaSearchText(q)
      },
      resetScope: () => {
        setOriginNotice(null)
        handleSelectAreaSuggestion({
          provinceCode: effectiveFilters.provinceCode || "all",
        })
      },
      openJourneyForJob: (jobId: number, shiftRef?: string) => {
        void openJourneyForJob({ jobId, shiftRef })
      },
      showRoute: (jobId, occurrence) => showJourneyRoute(jobId, occurrence),
      clearJourney: () => {
        handleClearJourney()
      },
      clearSelectedPin: () => {
        closeLocationPin()
      },
    }
    return () => {
      explorerRef.current = null
    }
  })

  // Đồng bộ trạng thái UI bản đồ lên thanh nổi Full-Screen
  useEffect(() => {
    if (!onFullscreenUiState) return
    onFullscreenUiState({
      geoMode,
      originKind,
      radiusKm,
      schoolLabel: school?.label ?? null,
      appliedScopeLabel: appliedScope.scopeLabel,
      searching,
      locatingOrigin,
      originNotice,
      campuses,
      areaCountLevel,
      areaCounts,
      suggestedWards,
      suggestedLegacyDistricts,
      selectedPinDetail,
      selectedLocationKey,
      loadingPinDetail,
      mapProvider,
    })
  }, [
    onFullscreenUiState,
    geoMode,
    originKind,
    radiusKm,
    school,
    appliedScope.scopeLabel,
    searching,
    locatingOrigin,
    originNotice,
    campuses,
    areaCountLevel,
    areaCounts,
    suggestedWards,
    suggestedLegacyDistricts,
    selectedPinDetail,
    selectedLocationKey,
    loadingPinDetail,
    mapProvider,
  ])

  // Hook phục vụ kiểm thử tự động trên trình duyệt
  useEffect(() => {
    if (typeof window === "undefined") return
    window.__CJS_MAP_TEST_API = {
      triggerViewportMove: (bounds: ViewportBoundsDto, manual = true) => {
        manualPendingViewportRef.current = manual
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

  const selectRouteRef = useRef(routePlan.selectRoute)

  useEffect(() => {
    if (!isSeeker) {
      setMySchedule(null)
      return
    }
    let active = true
    schedulesApi
      .getMySchedule()
      .then((data) => active && setMySchedule(data))
      .catch(() => active && setMySchedule(null))
    return () => {
      active = false
    }
  }, [isSeeker])

  // Ca 2 đã chọn, gắn với ca 1: vẽ lại đúng ca 1 (đổi giờ đi, điểm đi, phương tiện…) thì vẫn giữ ca 2.
  const keptSecondShiftRef = useRef<{ first: string; value: NonNullable<PlanJourneyRouteRequest["secondShift"]> } | null>(null)

  // Điểm Trường và Nhà suy ra từ hành trình đang chọn, dùng khi bận giữa hai ca.
  const toPoint = (place: JourneyOriginDraft | null | undefined) =>
    place ? { latitude: place.latitude, longitude: place.longitude } : undefined
  const direction = journeyAfterShift?.destination ? journeyAfterShift.direction : null
  const schoolPoint = toPoint(direction === "home-to-school" ? journeyAfterShift?.destination
    : direction === "school-to-home" || journeyOrigin?.source === "campus" ? journeyOrigin : null)
  const homePoint = toPoint(direction === "school-to-home" ? journeyAfterShift?.destination
    : direction === "home-to-school" || journeyOrigin?.source !== "campus" ? journeyOrigin : null)

  // Tọa độ chỗ ghé lấy lại mỗi lần vẽ, để đổi điểm trên hành trình thì chặng ghé đổi theo.
  const locateStop = (value: NonNullable<PlanJourneyRouteRequest["secondShift"]>) => {
    if (!value.midStop) return value
    const location = value.midStop.place === "SCHOOL" ? schoolPoint : value.midStop.place === "HOME" ? homePoint : undefined
    if (value.midStop.place !== "STAY" && !location) return { ...value, midStop: undefined }
    return { ...value, midStop: { ...value.midStop, location } }
  }

  const showJourneyRoute = (jobId: number, occurrence: JourneyOccurrenceEvaluationDto) => {
    if (!journeyOrigin) return
    setAskDepart(null)
    shownRouteRef.current = { jobId, occurrence }
    let scheduleTime = autoDepartTime
    if (mySchedule && !departTimeTouchedRef.current && occurrence.startTime) {
      const free = suggestFreeTime(mySchedule, occurrence.workDate, occurrence.startTime)
      const nextTime = free.kind === "suggest" ? free.time : autoDepartTime ? DEFAULT_DEPART_TIME : journeyDepartTime
      scheduleTime = free.kind === "suggest" ? free.time : null
      setAutoDepartTime(scheduleTime)
      // Giờ đi đổi thì phải đợi lượt vẽ sau mới gọi, nếu không đường vừa lấy bị coi là cũ.
      if (nextTime !== journeyDepartTime) {
        setJourneyDepartTime(nextTime)
        setPendingRoute({ jobId, occurrence })
        return
      }
    }
    closeLocationPin()
    setJourneyOpen(true)
    if (!departTimeTouchedRef.current && !scheduleTime && occurrence.startTime &&
      journeyDepartTime >= occurrence.startTime.slice(0, 5)) {
      routePlan.close()
      setAskDepart({ jobId, occurrence })
      return
    }
    // Hạn đến trường là một thời điểm cụ thể nên chỉ gửi khi xem đúng ngày đã nhập hạn.
    const draft = journeyAfterShift?.direction === "home-to-school" && occurrence.workDate !== journeyWorkDate
      ? { ...journeyAfterShift, mustArriveByAt: "" }
      : journeyAfterShift
    const afterShiftInput = toAfterShiftInput(draft, occurrence.workDate)
    if (keptSecondShiftRef.current?.first !== `${jobId}:${occurrence.shiftRef}:${occurrence.workDate}`) {
      keptSecondShiftRef.current = null
    }
    const kept = keptSecondShiftRef.current
    routePlan.open({
      ...(afterShiftInput && { afterShift: afterShiftInput }),
      ...(kept && { secondShift: locateStop(kept.value) }),
      jobId,
      shiftRef: occurrence.shiftRef,
      workDate: occurrence.workDate,
      origin: { latitude: journeyOrigin.latitude, longitude: journeyOrigin.longitude },
      departTime: normalizeDepartTimeToApi(journeyDepartTime),
      travelMode: journeyTravelMode,
      bufferMinutes: journeyBufferMinutes,
    })
  }

  // Một việc được mở thẳng để xem đường: tính một lượt, rõ ca thì vẽ luôn, nhiều ca thì để người dùng chọn.
  const [routeFocus, setRouteFocus] = useState<{ job: JourneyJobEvaluationDto; travelMode: string; shiftRef?: string } | null>(null)

  // Người dùng nhập giờ đi ngay trong panel: đợi giờ mới có hiệu lực rồi mới vẽ lại.
  const applyDepartTime = (time: string) => {
    const target = askDepart ?? shownRouteRef.current
    if (!target || !time) return
    departTimeTouchedRef.current = true
    setAutoDepartTime(null)
    setAskDepart(null)
    setJourneyDepartTime(time)
    setPendingRoute(target)
  }

  const openJourneyForJob = async (target: JourneyLink) => {
    const { jobId, shiftRef, date, start, end } = target
    closeLocationPin()
    setJourneyOpen(true)
    setRouteFocus(null)
    setAskDepart(null)
    routePlan.close()
    if (!journeyOrigin) {
      setEditingForm(true)
      setPendingOpen(target)
      return
    }
    setPendingOpen(null)
    setEditingForm(false)
    setSecondRequested(Boolean(target.second))
    if (shiftRef && date && start) {
      // Đủ ca và ngày thì vẽ luôn, vì bước tính cả danh sách bỏ qua ca đã đủ người.
      changeJourneyWorkDate(date)
      const occurrence = { shiftRef, workDate: date, startTime: start, endTime: end ?? start }
      setPendingRoute({ jobId, occurrence: occurrence as JourneyOccurrenceEvaluationDto })
      return
    }
    const res = await evaluateJourneyNow({ extraJobIds: [jobId] })
    const job = res?.results.find((item) => item.jobId === jobId)
    if (res && job) setRouteFocus({ job, travelMode: res.travelMode, shiftRef })
  }

  const [pendingFocus, setPendingFocus] = useState<{ jobId: number; shiftRef?: string } | null>(null)
  useEffect(() => {
    if (!pendingFocus) return
    setPendingFocus(null)
    void openJourneyForJob(pendingFocus)
  }, [pendingFocus])

  // Đổi điểm đi, giờ đi hay chặng sau ca thì ước lượng trong phần chọn ca không còn đúng.
  useEffect(() => {
    setRouteFocus(null)
    setAskDepart(null)
  }, [journeyOrigin?.latitude, journeyOrigin?.longitude, journeyWorkDate, journeyDepartTime, journeyTravelMode, journeyBufferMinutes, journeyAfterShift])

  useEffect(() => {
    if (!routeFocus) return
    const occurrences = routeFocus.job.occurrences ?? []
    const match = occurrences.find((item) => item.shiftRef === routeFocus.shiftRef) ??
      (occurrences.length === 1 ? occurrences[0] : undefined)
    if (match) {
      setRouteFocus(null)
      showJourneyRoute(routeFocus.job.jobId, match)
    }
  }, [routeFocus])

  // Mở từ đường dẫn: chạy một lần cho mỗi việc, khi bản đồ sẵn sàng hoặc đã xác định là không có bản đồ.
  const initialJourneyRef = useRef("")
  useEffect(() => {
    if (!initialJourney || mapStatus === "initializing" || mySchedule === undefined) return
    const key = JSON.stringify(initialJourney)
    if (initialJourneyRef.current === key) return
    initialJourneyRef.current = key
    void openJourneyForJob(initialJourney)
  }, [initialJourney, mapStatus, mySchedule])

  useEffect(() => {
    if (!pendingOpen || !journeyOrigin) return
    setPendingOpen(null)
    void openJourneyForJob(pendingOpen)
  }, [pendingOpen, journeyOrigin])

  useEffect(() => {
    if (!pendingRecalc) return
    setPendingRecalc(false)
    setEditingForm(false)
    void evaluateJourneyNow()
  }, [pendingRecalc])

  useEffect(() => {
    if (!recalcAfterSearchRef.current) return
    recalcAfterSearchRef.current = false
    setPendingRecalc(true)
  }, [appliedScope])

  // Đổi sang ca đầu khác thì rời danh sách ca 2.
  useEffect(() => {
    setSecondOpen(false)
  }, [routePlan.request?.jobId, routePlan.request?.shiftRef, routePlan.request?.workDate])

  useEffect(() => {
    if (!pendingRoute) return
    setPendingRoute(null)
    showJourneyRoute(pendingRoute.jobId, pendingRoute.occurrence)
    void evaluateJourneyNow({ extraJobIds: [pendingRoute.jobId] })
  }, [pendingRoute])

  // Ca làm thêm: tìm theo ca đang xem; điểm nhà và giờ về lấy từ phần hành trình sau ca.
  const secondShiftHome = journeyAfterShift?.direction === "school-to-home" ? journeyAfterShift.destination : null
  const secondShiftRequest = routePlan.request && {
    first: {
      jobId: routePlan.request.jobId,
      shiftRef: routePlan.request.shiftRef,
      workDate: routePlan.request.workDate,
    },
    travelMode: routePlan.request.travelMode,
    ...(secondShiftHome && {
      home: { latitude: secondShiftHome.latitude, longitude: secondShiftHome.longitude },
      ...(journeyAfterShift?.homeBy && { homeBy: `${journeyAfterShift.homeBy}:00` }),
    }),
  }
  // Điểm Trường và Nhà cũng làm đổi danh sách khi bận giữa hai ca, nên nằm trong dấu nhận diện.
  const secondShiftSignature = secondShiftRequest ? JSON.stringify([secondShiftRequest, schoolPoint, homePoint]) : ""
  const secondShift = useSecondShift(secondShiftSignature)
  const chosenSecondShift = routePlan.request?.secondShift ?? null

  const openWithSecondShift = (value: NonNullable<PlanJourneyRouteRequest["secondShift"]> | null) => {
    if (!routePlan.request) return
    const { jobId, shiftRef, workDate } = routePlan.request
    keptSecondShiftRef.current = value && { first: `${jobId}:${shiftRef}:${workDate}`, value }
    const request = { ...routePlan.request }
    delete request.secondShift
    routePlan.open(value ? { ...request, secondShift: locateStop(value) } : request)
  }

  const [chosenSuggestion, setChosenSuggestion] = useState<SecondShiftSuggestionDto | null>(null)
  const chosenItem = chosenSuggestion && chosenSecondShift &&
    chosenSuggestion.jobId === chosenSecondShift.jobId && chosenSuggestion.shiftRef === chosenSecondShift.shiftRef
    ? chosenSuggestion
    : null

  const secondShiftBody = (restMinutes: number, answers: Record<number, MidStopPlace>) => {
    if (!secondShiftRequest) return null
    const midStops = Object.entries(answers).map(([isoDay, place]) => ({ isoDay: Number(isoDay), place }))
    return {
      ...secondShiftRequest,
      restMinutes,
      ...(midStops.length > 0 && { midStops }),
      ...(midStops.some((stop) => stop.place === "SCHOOL") && { school: schoolPoint }),
      ...(midStops.some((stop) => stop.place === "HOME") && { home: homePoint }),
    }
  }

  const selectSecondShift = (item: SecondShiftSuggestionDto) => {
    const day = item.days.find((value) => value.sampleDate === routePlan.request?.workDate)
    const place = day && secondShift.answers[day.isoDay]
    setChosenSuggestion(item)
    openWithSecondShift({
      jobId: item.jobId,
      shiftRef: item.shiftRef,
      restMinutes: secondShift.restMinutes,
      ...(day?.busyFrom && day.busyTo && place && {
        midStop: { place, busyFrom: `${day.busyFrom}:00`, busyTo: `${day.busyTo}:00` },
      }),
    })
  }

  const weekKey = chosenItem
    ? JSON.stringify([chosenItem.jobId, chosenItem.shiftRef, secondShift.restMinutes, secondShift.answers, secondShiftSignature])
    : ""
  const weekResult = secondShift.week?.key === weekKey ? secondShift.week : null
  const checkWholeWeek = () => {
    const body = secondShiftBody(secondShift.restMinutes, secondShift.answers)
    if (body && chosenItem) {
      secondShift.checkWeek(weekKey, { ...body, second: { jobId: chosenItem.jobId, shiftRef: chosenItem.shiftRef } })
    }
  }

  const findSecondShift = (restMinutes = secondShift.restMinutes, answers = secondShift.answers) => {
    const body = secondShiftBody(restMinutes, answers)
    if (body) secondShift.find(body)
  }
  useEffect(() => {
    if (!secondRequested || (routePlan.status !== "ready" && routePlan.status !== "error")) return
    setSecondRequested(false)
    if (routePlan.status !== "ready" || routePlan.plan?.status !== "OK") return
    setSecondOpen(true)
    if (secondShift.status === "idle") findSecondShift()
  }, [secondRequested, routePlan.status])

  const answerMidStop = (isoDays: number[], place: MidStopPlace) => {
    const answers = { ...secondShift.answers }
    for (const isoDay of isoDays) answers[isoDay] = place
    secondShift.setAnswers(answers)
    findSecondShift(secondShift.restMinutes, answers)
  }
  const resetMidStops = () => {
    secondShift.setAnswers({})
    findSecondShift(secondShift.restMinutes, {})
  }
  const changeSecondShiftRest = (restMinutes: number) => {
    secondShift.setRestMinutes(restMinutes)
    if (secondShift.status !== "idle") findSecondShift(restMinutes)
    if (routePlan.request?.secondShift) {
      openWithSecondShift({ ...routePlan.request.secondShift, restMinutes })
    }
  }

  // Ghép cặp chỉ dành cho ứng viên đã đăng nhập; giờ xuất phát lấy từ đường đang xem.
  const secondShiftApply = useSecondShiftApply()
  const pairInput = isSeeker && user?.id && routePlan.request && chosenSecondShift ? {
    userId: user.id,
    first: {
      jobId: routePlan.request.jobId,
      shiftRef: routePlan.request.shiftRef,
      title: routePlan.plan?.title ?? "ca 1",
      start: routePlan.plan?.shift?.startLocal.slice(11, 16) ?? null,
      end: routePlan.plan?.shift?.endLocal.slice(11, 16) ?? null,
    },
    second: { jobId: chosenSecondShift.jobId, shiftRef: chosenSecondShift.shiftRef },
    restMinutes: chosenSecondShift.restMinutes,
    primaryLeaveAtLocal: routePlan.plan?.latestDepartLocal ?? null,
    secondaryLeaveAtLocal: routePlan.plan?.legs.find(
      (leg) => leg.kind === "BETWEEN_SHIFTS" || leg.kind === "FROM_MID_STOP",
    )?.latestDepartLocal ?? null,
  } : null
  const pairState = pairInput && secondShiftApply.state?.key === secondShiftApplyKey(pairInput)
    ? secondShiftApply.state.status
    : null
  const pairNotice = pairInput && (pairState === "needFirst" || pairState === "error") ? (
    <div data-testid="second-shift-pair-notice" className="mt-2 rounded-xl border border-amber-300 bg-amber-50 p-2">
      <p className="font-semibold text-slate-900">
        {pairState === "needFirst"
          ? "Bạn cần ứng tuyển ca 1 trước để ghép hai ca."
          : "Chưa kiểm tra được đơn ca 1. Vui lòng thử lại."}
      </p>
      <div className="mt-1.5 flex flex-wrap gap-2">
        <button
          type="button"
          data-testid="second-shift-apply-first"
          onClick={() => pairState === "needFirst"
            ? secondShiftApply.applyWithoutPair(pairInput.first.jobId)
            : void secondShiftApply.apply(pairInput)}
          className="cursor-pointer rounded-lg bg-[#1847c6] px-2.5 py-1.5 font-bold text-white"
        >
          {pairState === "needFirst" ? "Ứng tuyển ca 1" : "Thử lại"}
        </button>
        <button
          type="button"
          data-testid="second-shift-apply-only"
          onClick={() => secondShiftApply.applyWithoutPair(pairInput.second.jobId)}
          className="cursor-pointer rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 font-bold text-slate-700"
        >
          Chỉ ứng tuyển ca 2
        </button>
      </div>
    </div>
  ) : null

  const routeShift = routePlan.plan?.shift
  const noteShift = routeShift
    ? { workDate: routeShift.workDate, start: formatLocalTimeHHmm(routeShift.startLocal) }
    : askDepart && { workDate: askDepart.occurrence.workDate, start: askDepart.occurrence.startTime }
  const routeFreeTime = mySchedule && noteShift
    ? suggestFreeTime(mySchedule, noteShift.workDate, noteShift.start)
    : null
  const routeScheduleNote = routeFreeTime?.kind === "conflict"
    ? `Ca này trùng giờ bạn đã đánh dấu bận (${routeFreeTime.from}–${routeFreeTime.to}).`
    : routeFreeTime?.kind === "suggest" && routeFreeTime.time === journeyDepartTime
      ? `Theo lịch của bạn, bạn bận đến ${routeFreeTime.time}.`
      : null

  useEffect(() => {
    const source = mapRef.current?.getSource(SOURCE_JOURNEY_ROUTES_ID) as maplibregl.GeoJSONSource | undefined
    source?.setData(buildRouteFeatures(routePlan.plan?.legs ?? [], routePlan.selected))
  }, [mapStatus, styleVersion, routePlan.plan, routePlan.selected])

  // Chỉ canh khung khi có kết quả mới, không chạy lại khi đổi tuyến.
  useEffect(() => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready" || !routePlan.plan) return
    const bounds = getRoutesBounds(routePlan.plan.legs)
    const { clientWidth, clientHeight } = map.getCanvas()
    if (!bounds || clientWidth <= 120 || clientHeight <= 120) return
    // Cùng mốc với class md: của JourneyPanel: bảng nằm bên trái hay nằm dưới.
    const wide = window.matchMedia("(min-width: 768px)").matches && clientWidth > 560
    map.fitBounds(bounds, {
      padding: {
        top: 40,
        left: wide ? 420 : 40,
        right: 40,
        bottom: wide ? Math.min(110, Math.round(clientHeight * 0.22)) : Math.round(clientHeight * 0.5),
      },
      maxZoom: 16,
      duration: 0,
    })
  }, [routePlan.plan])

  // Nhãn A, Việc, B trên đường thật của hành trình hai chặng.
  useEffect(() => {
    const map = mapRef.current
    if (!map || mapStatus !== "ready" || routedLegs.length < 2) return
    const toShift = routedLegs.find((leg) => leg.kind === "TO_SHIFT")
    if (!toShift) return
    const between = routedLegs.find((leg) => leg.kind === "BETWEEN_SHIFTS" || leg.kind === "FROM_MID_STOP")
    const midStop = routedLegs.find((leg) => leg.kind === "TO_MID_STOP")
    const after = routedLegs.find((leg) => leg.kind === "AFTER_SHIFT")
    const points: [string, number, number][] = [
      ["A", toShift.fromLongitude, toShift.fromLatitude],
      [between ? "Ca 1" : "Việc", toShift.toLongitude, toShift.toLatitude],
    ]
    if (midStop) points.push(["Ghé", midStop.toLongitude, midStop.toLatitude])
    if (between) points.push(["Ca 2", between.toLongitude, between.toLatitude])
    if (after) points.push(["B", after.toLongitude, after.toLatitude])
    const markers = points.map(([text, lng, lat], index) => {
      const label = document.createElement("span")
      label.textContent = text
      label.className = "pointer-events-none rounded-full border border-white bg-indigo-800 px-1.5 py-0.5 text-[10px] font-bold text-white shadow-sm"
      label.setAttribute("aria-hidden", "true")
      label.setAttribute("data-journey-point", index.toString())
      return new maplibregl.Marker({ element: label, offset: [0, -15] }).setLngLat([lng, lat]).addTo(map)
    })
    return () => markers.forEach((marker) => marker.remove())
  }, [mapStatus, routePlan.plan])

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
        style: buildGoogleRasterStyle(trackAsiaGlyphsRef.current),
        center: initialCamera.center,
        zoom: initialCamera.zoom,
        minZoom: 3,
        maxZoom: 19,
        attributionControl: false,
      })
      mapRef.current = map
      if (!isFullscreen) {
        map.addControl(new maplibregl.NavigationControl({ showCompass: false }), "bottom-right")
      }

      if (typeof map.setMissingStyleImageResolver === "function") {
        map.setMissingStyleImageResolver((id) => {
          if (disposed || !map) return
          ensureOrangeCountBadge(map, id)
        })
      }

      map.on("load", () => {
        if (disposed || !map) return
        styleLoaded = true
        window.clearTimeout(timeoutId)
        try {
          trackAsiaGlyphsRef.current = map.getStyle()?.glyphs
          map.resize()
        } catch {
          // Bỏ qua nếu đang unmount
        }
        setupDiscoveryLayers(map, locationsRef.current, gridCellsRef.current)
        const initialZoom = map.getZoom()
        setCurrentZoom(Number(initialZoom.toFixed(2)))
        const initialShowTags = initialZoom >= DETAIL_TAG_ZOOM
        showDetailTagsRef.current = initialShowTags
        setShowDetailTags(initialShowTags)
        setMapStatus("ready")

        if (locationsRef.current.length > 0 && geoMode === "AdminArea" && effectiveFilters.provinceCode) {
          fitMapToLocations(map, locationsRef.current)
        }
      })

      map.on("click", LAYER_JOURNEY_ROUTES_HIT, (e) => {
        if (pickingHomeRef.current || pickingJourneyOriginRef.current || pickingJourneyDestinationRef.current) return
        const properties = e.features?.[0]?.properties
        if (properties) selectRouteRef.current(String(properties.kind), String(properties.routeId))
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
        if (!pickingHomeRef.current) {
          const origTarget = e.originalEvent?.target as HTMLElement | null
          if (origTarget?.closest?.(".cjs-map-tag-root")) {
            return
          }
          if (isFullscreen && map) {
            const hitFeatures = map.queryRenderedFeatures(e.point, {
              layers: [LAYER_CLUSTERS, LAYER_GRID_CIRCLE, LAYER_UNCLUSTERED_CIRCLE].filter(
                (id) => Boolean(map?.getLayer(id)),
              ),
            })
            if (hitFeatures.length === 0) {
              closeLocationPin()
            }
          }
          return
        }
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
          const nextZoom = Math.min(Math.max(expansionZoom, map.getZoom() + 1.5), 16.5)
          map.easeTo({
            center: clusterFeature.geometry.coordinates as [number, number],
            zoom: nextZoom,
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
          if (map && feature?.geometry?.type === "Point" && map.getZoom() < DETAIL_TAG_ZOOM) {
            map.easeTo({
              center: feature.geometry.coordinates as [number, number],
              zoom: Math.max(map.getZoom(), 14.6),
              duration: 420,
            })
          }
          openLocationPinRef.current(locKey)
        }
      }

      map.on("click", LAYER_UNCLUSTERED_CIRCLE, handlePinClick)

      for (const interactiveLayer of [
        LAYER_CLUSTERS,
        LAYER_GRID_CIRCLE,
        LAYER_UNCLUSTERED_CIRCLE,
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

      map.on("zoom", () => {
        if (disposed || !map) return
        const nextShowTags = map.getZoom() >= DETAIL_TAG_ZOOM
        if (showDetailTagsRef.current !== nextShowTags) {
          showDetailTagsRef.current = nextShowTags
          setShowDetailTags(nextShowTags)
          if (nextShowTags) {
            setTagViewportVersion((v) => v + 1)
          }
        }
      })

      map.on("moveend", (ev) => {
        if (disposed || !map) return
        const z = map.getZoom()
        setCurrentZoom(Number(z.toFixed(2)))
        const nextShowTags = z >= DETAIL_TAG_ZOOM
        if (showDetailTagsRef.current !== nextShowTags) {
          showDetailTagsRef.current = nextShowTags
          setShowDetailTags(nextShowTags)
        }
        if (nextShowTags) {
          setTagViewportVersion((v) => v + 1)
        }
        // Only user gestures and explicit zoom controls change the search area.
        if (!ev.originalEvent) return

        const b = map.getBounds()
        manualPendingViewportRef.current = false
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
      for (const entry of tagMarkersRef.current.values()) {
        try {
          entry.marker.remove()
        } catch {
          // Bỏ qua khi đang unmount
        }
      }
      tagMarkersRef.current.clear()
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
  const showJourneyLink = Boolean(journeyLinkedJob && journeyOrigin && journeyDestination && !journeyIsStale && mapStatus === "ready" && !hasTwoRoutedLegs)
  const routeActive = routePlan.status !== "idle" || Boolean(askDepart) || Boolean(routeFocus)
  const journeyStep: JourneyStep = routeActive
    ? secondOpen && routePlan.request ? "second" : "route"
    : journeyResult && !editingForm ? "results" : "form"
  // Đang xem đường mà mở ghim khác thì bảng nhường chỗ cho ngăn chi tiết.
  const panelVisible = journeyOpen && !pickingJourneyOriginOnMap && !pickingJourneyDestinationOnMap &&
    !(routeActive && selectedLocationKey)

  const moveMapTo = (choice: SchoolChoice) => {
    const map = mapRef.current
    if (map && mapStatus === "ready") {
      const { clientHeight } = map.getCanvas()
      const wide = window.matchMedia("(min-width: 768px)").matches
      map.easeTo({
        center: [choice.longitude, choice.latitude],
        zoom: Math.max(map.getZoom(), 13),
        // Bảng nằm bên trái trên màn rộng, nằm dưới trên điện thoại.
        offset: wide ? [200, 0] : [0, -Math.round(clientHeight * 0.3)],
        duration: 480,
      })
    }
  }
  // Đang xem đường thì vẽ lại, đang có kết quả thì tính lại, không phải bấm nút.
  const recalcAfterSchool = () => {
    if (routePlan.status !== "idle" && shownRouteRef.current) setPendingRoute(shownRouteRef.current)
    else if (journeyResult) setPendingRecalc(true)
  }
  const pickOriginSchool = (choice: SchoolChoice) => {
    setJourneyOrigin({ ...choice, source: "campus" })
    setPickingJourneyOriginOnMap(false)
    setJourneyError(null)
    // Ô "Quanh trường" dùng chung trường này, trừ khi đang lọc quanh một trường khác.
    const filteringBySchool = geoMode === "Radius" && originKind === "campus"
    if (!filteringBySchool) setSchool(choice)
    else if (!school) applySchoolRadius(choice)
    moveMapTo(choice)
    recalcAfterSchool()
  }
  const pickDestinationSchool = (choice: SchoolChoice) => {
    if (!journeyAfterShift) return
    setJourneyAfterShift({ ...journeyAfterShift, destination: { ...choice, source: "campus" } })
    setJourneyError(null)
    moveMapTo(choice)
    recalcAfterSchool()
  }

  const leaveRoute = () => {
    routePlan.close()
    setRouteFocus(null)
    setAskDepart(null)
    // Đã rời đường của ca 1 thì không tự nhảy sang ca 2 ở lần xem sau.
    setSecondRequested(false)
  }
  const closeJourneyPanel = () => {
    leaveRoute()
    setPendingOpen(null)
    setJourneyOpen(false)
    setPickingJourneyOriginOnMap(false)
    setPickingJourneyDestinationOnMap(false)
  }
  const openSecondStep = () => {
    setSecondOpen(true)
    if (secondShift.status === "idle") findSecondShift()
  }
  const panelBack = journeyStep === "second"
    ? () => setSecondOpen(false)
    : journeyStep === "route"
      ? leaveRoute
      : journeyStep === "results"
        ? () => setEditingForm(true)
        : undefined

  const routePanelProps = {
    status: routePlan.status,
    plan: routePlan.plan,
    error: routePlan.error,
    request: routePlan.request,
    selected: routePlan.selected,
    scheduleNote: routeScheduleNote,
    scheduleConflict: routeFreeTime?.kind === "conflict",
    originLabel: journeyOrigin?.label,
    departTime: journeyDepartTime,
    onChangeDepartTime: applyDepartTime,
    askDepart: askDepart && {
      title: journeyResult?.results.find((item) => item.jobId === askDepart.jobId)?.title ?? "Đường đi",
      shiftText: `Ca ${formatShiftSpanHHmm(askDepart.occurrence.startTime, askDepart.occurrence.endTime)} · ${formatShortDateDdMm(askDepart.occurrence.workDate)}`,
    },
    chooser: routeFocus && {
      title: routeFocus.job.title,
      content: (
        <JourneyVerdictCard
          evaluation={routeFocus.job}
          travelMode={routeFocus.travelMode}
          onShowRoute={(occurrence) => {
            setRouteFocus(null)
            showJourneyRoute(routeFocus.job.jobId, occurrence)
          }}
          onSwitchWorkDate={(date) => {
            changeJourneyWorkDate(date)
            setPendingFocus({ jobId: routeFocus.job.jobId, shiftRef: routeFocus.shiftRef })
          }}
        />
      ),
    },
    onChangeOrigin: () => {
      leaveRoute()
      setEditingForm(true)
    },
    onSelectRoute: routePlan.selectRoute,
    onRetry: () => routePlan.request && routePlan.open(routePlan.request),
  }

  const launchInsetClassName = isFullscreen ? topOverlayInsetClassName : "top-3"
  // Nhường chỗ cho các dải thông báo nằm cùng mép trên của bản đồ.
  const launchOffsetClassName = showJourneyLink || searchError
    ? "mt-24"
    : tooWide || pendingTooWide || (pendingViewport && needsConfirmation) || (isFullscreen && originNotice)
      ? "mt-14 lg:mt-0"
      : ""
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
  }, [locations, gridCells, responseMode, mapStatus, styleVersion])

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
  }, [geoMode, activeRadiusCenter, journeyOpen, journeyResult, journeyOrigin, mapStatus, styleVersion])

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
  }, [highlightedLocationKey, mapStatus, styleVersion])

  // Render các thẻ tag việc làm dạng speech-bubble trắng khi zoom sâu (zoom >= DETAIL_TAG_ZOOM)
  useEffect(() => {
    const map = mapRef.current
    const registry = tagMarkersRef.current

    if (!map || mapStatus !== "ready" || !showDetailTags || responseMode !== "points" || locations.length === 0) {
      for (const entry of registry.values()) {
        entry.marker.remove()
      }
      registry.clear()
      return
    }

    const bounds = map.getBounds()
    const latPad = Math.max((bounds.getNorth() - bounds.getSouth()) * 0.25, 0.004)
    const lngPad = Math.max((bounds.getEast() - bounds.getWest()) * 0.25, 0.004)
    const minLat = bounds.getSouth() - latPad
    const maxLat = bounds.getNorth() + latPad
    const minLng = bounds.getWest() - lngPad
    const maxLng = bounds.getEast() + lngPad

    const inView: MapLocationPinDto[] = []
    let highlightedPin: MapLocationPinDto | null = null
    for (const loc of locations) {
      if (loc.locationKey === highlightedLocationKey) {
        highlightedPin = loc
      }
      if (loc.latitude >= minLat && loc.latitude <= maxLat && loc.longitude >= minLng && loc.longitude <= maxLng) {
        inView.push(loc)
      }
    }

    let visibleList = inView
    if (visibleList.length > MAX_VISIBLE_DETAIL_TAGS) {
      visibleList = [...visibleList]
        .sort((a, b) => {
          const aHi = a.locationKey === highlightedLocationKey ? 1 : 0
          const bHi = b.locationKey === highlightedLocationKey ? 1 : 0
          if (aHi !== bHi) return bHi - aHi
          if (a.hasUrgent !== b.hasUrgent) return a.hasUrgent ? -1 : 1
          return b.jobCount - a.jobCount || b.openVacancies - a.openVacancies
        })
        .slice(0, MAX_VISIBLE_DETAIL_TAGS)
    }
    if (highlightedPin && !visibleList.some((p) => p.locationKey === highlightedPin!.locationKey)) {
      visibleList = [highlightedPin, ...visibleList]
    }

    const nextKeys = new Set(visibleList.map((loc) => loc.locationKey))

    // Gỡ bỏ các tag đã đi ra khỏi vùng nhìn thấy
    for (const [key, entry] of registry.entries()) {
      if (!nextKeys.has(key)) {
        entry.marker.remove()
        registry.delete(key)
      }
    }

    // Thêm mới hoặc cập nhật nội dung các tag đang nằm trong vùng nhìn thấy
    for (const loc of visibleList) {
      const existing = registry.get(loc.locationKey)
      const primaryTitle =
        loc.jobCount === 1
          ? loc.previewJobs[0]?.title?.trim() || loc.label
          : loc.label
      const primarySalary = loc.primarySalaryDisplay || "Thỏa thuận"

      if (existing) {
        existing.loc = loc
        existing.el.setAttribute("aria-label", `${primaryTitle} - ${primarySalary}`)
        existing.el.title = `${primaryTitle} (${primarySalary})`
        const titleEl = existing.el.querySelector(".cjs-map-tag-title-text")
        if (titleEl && titleEl.textContent !== primaryTitle) {
          titleEl.textContent = primaryTitle
        }
        const salaryEl = existing.el.querySelector(".cjs-map-tag-salary")
        if (salaryEl && salaryEl.textContent !== primarySalary) {
          salaryEl.textContent = primarySalary
        }
        const existingBadge = existing.el.querySelector(".cjs-map-tag-count")
        if (loc.jobCount > 1) {
          if (existingBadge) {
            existingBadge.textContent = String(loc.jobCount)
          } else {
            const badge = document.createElement("span")
            badge.className = "cjs-map-tag-count"
            badge.textContent = String(loc.jobCount)
            existing.el.appendChild(badge)
          }
        } else if (existingBadge) {
          existingBadge.remove()
        }
        continue
      }

      const root = document.createElement("div")
      root.className = "cjs-map-tag-root"

      const pinDot = document.createElement("span")
      pinDot.className = "cjs-map-tag-pin"
      pinDot.setAttribute("aria-hidden", "true")

      const btn = document.createElement("button")
      btn.type = "button"
      btn.className = "cjs-map-tag"
      btn.setAttribute("data-testid", `map-tag-pin-${loc.locationKey}`)
      btn.setAttribute("aria-label", `${primaryTitle} - ${primarySalary}`)
      btn.title = `${primaryTitle} (${primarySalary})`

      const titleRow = document.createElement("span")
      titleRow.className = "cjs-map-tag-title"

      const dotEl = document.createElement("span")
      dotEl.className = "cjs-map-tag-dot"
      dotEl.style.display = "none"
      titleRow.appendChild(dotEl)

      const titleText = document.createElement("span")
      titleText.className = "cjs-map-tag-title-text"
      titleText.textContent = primaryTitle
      titleRow.appendChild(titleText)

      const salaryEl = document.createElement("span")
      salaryEl.className = "cjs-map-tag-salary"
      salaryEl.textContent = primarySalary

      btn.appendChild(titleRow)
      btn.appendChild(salaryEl)

      if (loc.jobCount > 1) {
        const badge = document.createElement("span")
        badge.className = "cjs-map-tag-count"
        badge.textContent = String(loc.jobCount)
        btn.appendChild(badge)
      }

      const handleTagClick = (ev: MouseEvent) => {
        ev.stopPropagation()
        if (pickingHomeRef.current || pickingJourneyOriginRef.current || pickingJourneyDestinationRef.current) return
        openLocationPinRef.current(loc.locationKey)
      }
      btn.addEventListener("click", handleTagClick)
      pinDot.addEventListener("click", handleTagClick)

      root.appendChild(pinDot)
      root.appendChild(btn)

      const marker = new maplibregl.Marker({
        element: root,
        anchor: "center",
        subpixelPositioning: true,
      })
        .setLngLat([loc.longitude, loc.latitude])
        .addTo(map)

      registry.set(loc.locationKey, { marker, root, el: btn, loc })
    }
  }, [showDetailTags, responseMode, locations, mapStatus, tagViewportVersion, highlightedLocationKey])

  // Cập nhật nhanh trạng thái chọn/hover/tuyển gấp/hành trình/chấm tọa độ lên các thẻ tag mà không tạo lại DOM
  const isPickingPointOnMap = pickingHomeOnMap || pickingJourneyOriginOnMap || pickingJourneyDestinationOnMap
  useEffect(() => {
    if (!showDetailTags) return
    for (const [key, entry] of tagMarkersRef.current.entries()) {
      const isActive = key === highlightedLocationKey
      entry.root.classList.toggle("cjs-map-tag-root--active", isActive)
      entry.root.classList.toggle("cjs-map-tag-root--passthrough", isPickingPointOnMap)
      entry.el.classList.toggle("cjs-map-tag--active", isActive)

      const dotEl = entry.el.querySelector(".cjs-map-tag-dot") as HTMLSpanElement | null
      if (!dotEl) continue

      let dotColor: string | null = null
      if (journeyEvaluationMap.size > 0) {
        const verdicts = entry.loc.previewJobs
          .map((p) => journeyEvaluationMap.get(p.jobId)?.summaryVerdict)
          .filter(Boolean)
        if (verdicts.includes("ON_TIME_WITH_BUFFER")) {
          dotColor = "#10b981"
        } else if (verdicts.includes("SHORT_BUFFER")) {
          dotColor = "#f59e0b"
        } else if (verdicts.includes("LATE")) {
          dotColor = "#ef4444"
        }
      }
      if (!dotColor && entry.loc.hasUrgent) {
        dotColor = isActive ? "#fef08a" : "#ef4444"
      }

      // Đã tính được thì dòng lương trên ghim đổi thành câu trả lời; chưa tính thì giữ lương.
      const salaryEl = entry.el.querySelector(".cjs-map-tag-salary")
      const best = ["ON_TIME_WITH_BUFFER", "SHORT_BUFFER", "AT_RISK_LATE", "LATE"]
        .map((verdict) => entry.loc.previewJobs
          .map((preview) => journeyEvaluationMap.get(preview.jobId))
          .find((item) => item?.summaryVerdict === verdict))
        .find(Boolean)
      const text = best
        ? getJourneyVerdictMeta(best.summaryVerdict, false, best.outboundLeg?.basis).label
        : entry.loc.primarySalaryDisplay || "Thỏa thuận"
      if (salaryEl && salaryEl.textContent !== text) salaryEl.textContent = text

      if (dotColor) {
        dotEl.style.display = "inline-block"
        dotEl.style.backgroundColor = dotColor
      } else {
        dotEl.style.display = "none"
      }
    }
  }, [showDetailTags, highlightedLocationKey, journeyEvaluationMap, isPickingPointOnMap, locations, tagViewportVersion])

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
        {/* THANH ĐIỀU KHIỂN CHẾ ĐỘ NHÚNG (embedded trên trang /jobs); CHẾ ĐỘ FULLSCREEN DÙNG THANH TÌM KIẾM HỢP NHẤT NỔI TRÊN BẢN ĐỒ */}
        {!isFullscreen && (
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
                    <SchoolSearchInput
                      testId="map-school-radius"
                      ariaLabel="Trường để tìm việc xung quanh"
                      selectedLabel={school?.label ?? null}
                      onSelect={(choice) => applySchoolRadius(choice)}
                      className="w-[230px]"
                    />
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
                    provinceCode: effectiveFilters.provinceCode || "all",
                  })
                }
                className="shrink-0 inline-flex items-center gap-1 rounded-full border border-slate-200 bg-slate-50 px-2 py-0.5 text-[10px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
              >
                × {effectiveFilters.provinceCode ? "Toàn tỉnh" : "Toàn quốc"}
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
                  : originKind === "campus"
                    ? `Đang giữ kết quả cũ — gõ tên trường rồi chọn để tìm trong ${radiusKm} km.`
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
        )}

        {/* VÙNG CANVAS BẢN ĐỒ CHIẾM TRỌN KHÔNG GIAN CÒN LẠI (Ở FULLSCREEN PHỦ 100% TOÀN MÀN HÌNH!) */}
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

          {/* LỐI VÀO "ĐI CÓ KỊP KHÔNG?": LẦN ĐẦU LÀ THẺ HƯỚNG DẪN, SAU ĐÓ LÀ NÚT LỚN GÓC TRÊN TRÁI */}
          {!journeyOpen && !pickingHomeOnMap && !pickingJourneyOriginOnMap && !pickingJourneyDestinationOnMap && (
            guideOpen && !selectedLocationKey ? (
              <JourneyGuideCard
                className={launchInsetClassName}
                onStart={() => {
                  dismissGuide()
                  setJourneyOpen(true)
                }}
                onClose={dismissGuide}
              />
            ) : (
              <JourneyLaunchButton
                className={`${launchInsetClassName} ${launchOffsetClassName}`}
                onOpen={() => {
                  dismissGuide()
                  setJourneyOpen(true)
                }}
                result={journeyResult}
                isStale={journeyIsStale}
                onClear={handleClearJourney}
              />
            )
          )}

          {/* MỘT BẢNG DUY NHẤT: ĐIỀN → CA TỚI KỊP → ĐƯỜNG ĐI → CA 2 (TỰ ẨN KHI ĐANG CHẤM BẢN ĐỒ) */}
          {panelVisible && (
            <JourneyPanel
              step={journeyStep}
              topInsetClassName={isFullscreen ? topOverlayInsetClassName : "top-3"}
              bottomInsetClassName={effectiveBottomInset}
              onBack={panelBack}
              onClose={closeJourneyPanel}
              onReset={journeyResult ? handleClearJourney : undefined}
            >
              {(journeyStep === "form" || journeyStep === "results") && (
                <JourneyPlannerBar
                  view={journeyStep === "results" ? "results" : "form"}
                  needOrigin={Boolean(pendingOpen) && !journeyOrigin}
                  onPickSchool={pickOriginSchool}
                  onShowRoute={showJourneyRoute}
                  onSwitchWorkDate={(date) => {
                    changeJourneyWorkDate(date)
                    setPendingRecalc(true)
                  }}
                  activeRadiusCenter={activeRadiusCenter}
                  origin={journeyOrigin}
                  onSelectOrigin={(next) => {
                    setJourneyOrigin(next)
                    setPickingJourneyOriginOnMap(false)
                  }}
                  onRequestGpsOrigin={handleRequestGpsOrigin}
                  locatingGps={locatingOrigin}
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
                  afterShiftFields={
                    <JourneyAfterShiftFields
                      draft={journeyAfterShift}
                      onPickSchool={pickDestinationSchool}
                      workDate={journeyWorkDate}
                      home={journeyHomeDraft}
                      mapReady={mapStatus === "ready"}
                      pickingDestination={pickingJourneyDestinationOnMap}
                      onChooseDirection={chooseAfterShift}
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
                  departTimeNote={autoDepartTime === journeyDepartTime ? `Theo lịch của bạn, bạn bận đến ${autoDepartTime}.` : null}
                  onChangeDepartTime={(next) => {
                    departTimeTouchedRef.current = true
                    setAutoDepartTime(null)
                    setJourneyDepartTime(next)
                  }}
                  bufferMinutes={journeyBufferMinutes}
                  onChangeBufferMinutes={setJourneyBufferMinutes}
                  targetCount={journeyCandidateJobIds.length}
                  evaluating={journeyEvaluating}
                  isStale={journeyIsStale}
                  error={journeyError}
                  result={journeyResult}
                  onEvaluate={() => {
                    setEditingForm(false)
                    // Chưa đổi gì thì mở lại kết quả đang có, không gọi lại API.
                    if (!journeyResult || journeyIsStale) void evaluateJourneyNow()
                  }}
                    />
                  )}
              {journeyStep === "second" && routePlan.request && (
                <div className="min-h-0 flex-1 overflow-y-auto p-3">
                  <SecondShiftPanel
                    status={secondShift.status}
                    data={secondShift.data}
                    error={secondShift.error}
                    restMinutes={secondShift.restMinutes}
                    chosen={chosenSecondShift}
                    chosenItem={chosenItem}
                    chosenProblem={Boolean(routePlan.plan?.secondShiftStatusText)}
                    knownPlaces={{ school: Boolean(schoolPoint), home: Boolean(homePoint) }}
                    firstWeekly={routePlan.request.shiftRef.startsWith("recurring:")}
                    hasAnswers={Object.keys(secondShift.answers).length > 0}
                    weekTable={chosenItem && (
                      <SecondShiftWeekTable
                        suggestion={chosenItem}
                        viewedDate={routePlan.request.workDate}
                        status={weekResult?.status ?? "idle"}
                        result={weekResult?.data ?? null}
                        error={weekResult?.error}
                        onCheck={checkWholeWeek}
                      />
                    )}
                    onFind={() => findSecondShift()}
                    onChangeRest={changeSecondShiftRest}
                    onAnswer={answerMidStop}
                    onResetAnswers={resetMidStops}
                    onSelect={selectSecondShift}
                    onRemove={() => openWithSecondShift(null)}
                    onApply={pairInput ? () => void secondShiftApply.apply(pairInput) : undefined}
                    applyNotice={pairNotice}
                  />
                  {chosenSecondShift && <JourneyRoutePanel {...routePanelProps} view="chain" />}
                </div>
              )}
              {journeyStep === "route" && (
                <JourneyRoutePanel
                  {...routePanelProps}
                  secondShiftSlot={routePlan.request && (routePlan.plan?.status === "OK" || secondShift.status !== "idle") ? (
                    <button
                      type="button"
                      data-testid="journey-go-second"
                      onClick={openSecondStep}
                      className="mt-3 w-full cursor-pointer rounded-xl border border-[#1847c6]/30 bg-[#eef4ff] py-2 font-bold text-[#1847c6]"
                    >
                      {chosenSecondShift ? "Ca 2: ứng tuyển hoặc đổi ca" : "Tìm ca 2 cùng ngày"}
                    </button>
                  ) : null}
                />
              )}
            </JourneyPanel>
          )}

          {/* THÔNG BÁO NỔI KHI GPS / GEOCODE BÁO LỖI Ở CHẾ ĐỘ FULLSCREEN (TỰ TẮT ĐƯỢC, KHÔNG CHIẾM TOOLBAR) */}
          {isFullscreen && originNotice && (
            <div className={`pointer-events-none absolute inset-x-4 ${topOverlayInsetClassName} z-35 flex justify-center`}>
              <div className="pointer-events-auto flex max-w-xl items-center gap-2.5 rounded-2xl border border-amber-200 bg-amber-50/95 px-3.5 py-2 text-xs font-semibold text-amber-900 shadow-lg backdrop-blur-md">
                <span className="min-w-0 flex-1 leading-snug">
                  {originNotice}{" "}
                  {typeof window !== "undefined" && !window.isSecureContext && (
                    <a
                      href={`http://localhost:${window.location.port || "8443"}${window.location.pathname}${window.location.search}${window.location.hash}`}
                      className="underline font-extrabold text-[#1847c6] hover:text-blue-800"
                    >
                      Mở bằng localhost →
                    </a>
                  )}
                </span>
                <button
                  type="button"
                  onClick={() => setOriginNotice(null)}
                  className="shrink-0 rounded-full bg-amber-200/60 px-2 py-0.5 text-[11px] font-extrabold text-amber-900 hover:bg-amber-200 cursor-pointer"
                >
                  ×
                </button>
              </div>
            </div>
          )}

          {/* PILL HƯỚNG DẪN KHI ĐANG CHẤM ĐIỂM TRÊN BẢN ĐỒ */}
          {(pickingHomeOnMap || pickingJourneyOriginOnMap || pickingJourneyDestinationOnMap) && (
            <div className={`pointer-events-none absolute inset-x-3 ${isFullscreen ? topOverlayInsetClassName : "top-3"} z-35 flex justify-center`}>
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

          {/* GHI CHÚ ĐƯỜNG NỐI MINH HỌA NỔI GÓC TRÊN */}
          {showJourneyLink && (
            <div
              className={`pointer-events-none absolute ${isFullscreen ? topOverlayInsetClassName : "top-3"} right-3 z-25 flex justify-center ${
                journeyOpen && !pickingJourneyOriginOnMap && !pickingJourneyDestinationOnMap
                  ? "left-3 lg:left-[420px]"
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

          {(tooWide || pendingTooWide) && !pickingHomeOnMap && !pickingJourneyOriginOnMap && !pickingJourneyDestinationOnMap && (
            <div role="status" data-testid="map-zoom-required" className={`pointer-events-none absolute inset-x-3 ${isFullscreen ? topOverlayInsetClassName : "top-3"} z-35 flex justify-center`}>
              <span className="rounded-xl bg-amber-50 px-4 py-2 text-center text-xs font-semibold text-amber-950 shadow">
                {geoMode === "Radius" ? "Vẫn đang lọc theo bán kính. Hãy phóng to để tìm theo vùng mới." : "Khu vực quá rộng. Hãy phóng to hoặc chọn tỉnh/thành phố để tìm việc."}
              </span>
            </div>
          )}
          {pendingViewport && !pendingTooWide && needsConfirmation && !showJourneyLink && !pickingHomeOnMap && !pickingJourneyOriginOnMap && !pickingJourneyDestinationOnMap && (
            <div className={`pointer-events-none absolute inset-x-0 ${isFullscreen ? topOverlayInsetClassName : "top-3"} z-30 flex justify-end px-3 sm:justify-center`}>
              <button
                type="button"
                data-testid="map-search-this-area"
                onClick={handleSearchInCurrentArea}
                className="pointer-events-auto inline-flex items-center gap-2 rounded-full border border-[#ff6300]/50 bg-white px-5 py-2.5 text-sm font-bold text-[#ea580c] shadow-lg transition hover:bg-[#ff6300] hover:text-white cursor-pointer"
              >
                <span>{geoMode === "Radius" ? "Bỏ bán kính và tìm ở vùng này" : "↻ Tìm lại ở bản đồ này"}</span>
              </button>
            </div>
          )}

          {mapStatus === "initializing" && (
            <div className="pointer-events-none absolute inset-0 z-10 grid place-items-center bg-slate-100/75">
              <div className="rounded-2xl bg-white px-4 py-2.5 text-xs font-semibold text-slate-700 shadow-sm">
                Đang khởi tạo bản đồ…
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

          {/* THẺ PREVIEW MINI KHI BẤM GHIM ĐƠN (1 VIỆC) Ở CHẾ ĐỘ FULL-SCREEN — GỌN SẠCH, KHÔNG CHỒNG 2 DANH SÁCH */}
          {isFullscreen && selectedLocationKey && selectedPinDetail && selectedPinDetail.jobCount === 1 && selectedPinDetail.items[0] && (() => {
            const job = selectedPinDetail.items[0]
            const journeyEval = journeyEvaluationMap.get(job.id)
            return (
              <div
                data-testid="map-single-pin-preview"
                className={`absolute inset-x-3 ${effectiveBottomInset} z-30 mx-auto w-full max-w-md rounded-2xl border border-slate-200 bg-white p-3.5 shadow-2xl`}
              >
                <div className="flex items-start justify-between gap-2.5">
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-[11px] font-medium text-slate-400">
                      {job.address}
                      {job.distanceKm != null && <span className="ml-1 font-bold text-slate-600">· {job.distanceKm} km</span>}
                    </p>
                    <a
                      href={`/job/${job.id}`}
                      className="mt-0.5 block truncate text-sm font-extrabold text-slate-900 hover:text-[#1847c6]"
                    >
                      {job.title}
                    </a>
                    <div className="mt-1 flex flex-wrap items-center gap-2 text-xs">
                      <span className="font-extrabold text-emerald-700">{formatJobSalarySummary(job)}</span>
                      <span className="text-slate-400">·</span>
                      <span className="font-medium text-slate-600">{job.companyName}</span>
                      {job.isCompanyVerified && <span className="font-bold text-[#1847c6]">✓</span>}
                    </div>
                  </div>
                  <button
                    type="button"
                    aria-label="Đóng xem nhanh việc làm"
                    onClick={closeLocationPin}
                    className="grid size-7 shrink-0 place-items-center rounded-full border border-slate-200 text-xs font-bold text-slate-500 hover:bg-slate-100 cursor-pointer"
                  >
                    ✕
                  </button>
                </div>

                {journeyEval && journeyResult && (
                  <div className="mt-2.5">
                    <JourneyVerdictCard
                      evaluation={journeyEval}
                      travelMode={journeyResult.travelMode}
                      compact
                      onShowRoute={(occurrence) => showJourneyRoute(job.id, occurrence)}
                      activeRouteKey={routePlan.activeKey}
                      onSwitchWorkDate={(nextDate) => {
                        changeJourneyWorkDate(nextDate)
                        if (!journeyAfterShift) void evaluateJourneyNow({ workDate: nextDate, extraJobIds: [job.id] })
                      }}
                    />
                  </div>
                )}

                <div className="mt-3 flex items-center gap-2">
                  <button
                    type="button"
                    data-testid={`drawer-check-journey-${job.id}`}
                    onClick={() => {
                      setJourneyOpen(true)
                      void evaluateJourneyNow({ extraJobIds: [job.id] })
                    }}
                    className="flex-1 rounded-xl border border-[#1847c6]/30 bg-[#eef4ff] py-1.5 text-xs font-bold text-[#1847c6] hover:bg-[#dfeaff] transition cursor-pointer"
                  >
                    ⏱ Đi có kịp không?
                  </button>
                  <a
                    href={`/job/${job.id}`}
                    className="flex-[1.2] rounded-xl bg-[#1847c6] py-1.5 text-center text-xs font-bold text-white hover:bg-blue-800 transition"
                  >
                    Xem chi tiết →
                  </a>
                </div>
              </div>
            )
          })()}

          {/* NGĂN CHI TIẾT ĐỊA ĐIỂM CHẾ ĐỘ NHÚNG (embedded trên /jobs; ở fullscreen ghim nhiều việc mở ngay trong Bottom Sheet) */}
          {!isFullscreen && selectedLocationKey && (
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
                                href={`/job/${job.id}`}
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
                                href={`/job/${job.id}`}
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
                            onShowRoute={(occurrence) => showJourneyRoute(job.id, occurrence)}
                            activeRouteKey={routePlan.activeKey}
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
          {/* CỤM NÚT ĐIỀU KHIỂN NỔI GÓC PHẢI DƯỚI CHO FULL-SCREEN: ZOOM + GPS 1 CHẠM + ĐỔI NỀN + CHÚ THÍCH */}
          {isFullscreen && mapStatus === "ready" && (
            <div className={`absolute right-4 ${effectiveBottomInset} z-25 flex flex-col items-end gap-2.5`}>
              {legendOpen && (
                <div className="rounded-2xl border border-slate-200 bg-white/95 p-3 text-[11px] text-slate-700 shadow-xl backdrop-blur-md space-y-1.5">
                  <div className="font-extrabold text-slate-900">Chú thích trên bản đồ</div>
                  <div className="flex items-center gap-2">
                    <span className="grid size-4 shrink-0 place-items-center rounded-full bg-[#ff6300] text-[9px] font-extrabold text-white">
                      8
                    </span>
                    <span>Số việc theo mức zoom (bấm để phóng to)</span>
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="rounded border border-slate-300 bg-white px-1.5 py-0.5 text-[9px] font-extrabold text-slate-800 shadow-2xs">
                      35K/giờ
                    </span>
                    <span>Thẻ chi tiết khi phóng to sâu</span>
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="size-2.5 shrink-0 rounded-full bg-[#ef4444]" />
                    <span>Tin tuyển gấp</span>
                  </div>
                  <div className="pt-1 border-t border-slate-100 text-[10px] text-slate-400">
                    Nền bản đồ: {mapProvider === "trackasia" ? "TrackAsia Vector" : "Google Maps"}
                  </div>
                </div>
              )}

              {/* Zoom +/- gọn kiểu Google Maps */}
              <div className="flex flex-col overflow-hidden rounded-full border border-slate-200/95 bg-white/98 shadow-lg">
                <button
                  type="button"
                  aria-label="Phóng to bản đồ"
                  onClick={(e) => handleZoomDelta(1, e.nativeEvent)}
                  className="grid size-10 place-items-center text-base font-bold text-slate-700 hover:bg-slate-100 hover:text-[#1847c6] cursor-pointer"
                  title="Phóng to"
                >
                  +
                </button>
                <button
                  type="button"
                  aria-label="Thu nhỏ bản đồ"
                  onClick={(e) => handleZoomDelta(-1, e.nativeEvent)}
                  className="grid size-10 place-items-center border-t border-slate-100 text-base font-bold text-slate-700 hover:bg-slate-100 hover:text-[#1847c6] cursor-pointer"
                  title="Thu nhỏ"
                >
                  −
                </button>
              </div>

              {/* NÚT GPS 1 CHẠM (LUÔN HIỂN THỊ — CHUẨN GOOGLE MAPS / VIECODAY) */}
              <button
                type="button"
                data-testid="map-use-gps-btn"
                aria-label="Vị trí hiện tại của tôi (GPS)"
                disabled={locatingOrigin}
                onClick={handleRequestGpsOrigin}
                className={`grid size-11 place-items-center rounded-full border shadow-lg transition cursor-pointer ${
                  geoMode === "Radius" && originKind === "gps"
                    ? "border-[#1847c6] bg-[#1847c6] text-white shadow-[0_8px_22px_-4px_rgba(24,71,198,0.55)]"
                    : "border-[#1847c6]/25 bg-white/98 text-[#1847c6] hover:border-[#1847c6] hover:bg-[#eef4ff]"
                }`}
                title={locatingOrigin ? "Đang xác định vị trí của bạn…" : "Vị trí của tôi (1 chạm GPS)"}
              >
                <svg
                  viewBox="0 0 24 24"
                  className={`size-5 ${locatingOrigin ? "animate-spin" : ""}`}
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                >
                  <circle cx="12" cy="12" r="3.2" fill="currentColor" stroke="none" />
                  <circle cx="12" cy="12" r="7.2" />
                  <path d="M12 2v2.5M12 19.5V22M2 12h2.5M19.5 12H22" />
                </svg>
              </button>

              {/* Nút đổi nền TrackAsia ↔ Google Maps */}
              <button
                type="button"
                aria-label="Đổi nguồn bản đồ TrackAsia hoặc Google Maps"
                onClick={handleToggleMapProvider}
                className="grid size-10 place-items-center rounded-full border border-slate-200/95 bg-white/98 text-sm shadow-lg hover:border-[#1847c6] cursor-pointer"
                title={mapProvider === "trackasia" ? "Đang dùng TrackAsia — Bấm đổi sang Google Maps" : "Đang dùng Google Maps — Bấm đổi sang TrackAsia"}
              >
                🗺
              </button>

              {/* Nút Chú thích ? */}
              <button
                type="button"
                aria-label="Chú thích màu ghim bản đồ"
                aria-expanded={legendOpen}
                onClick={() => setLegendOpen((v) => !v)}
                className="grid size-10 place-items-center rounded-full border border-slate-200/95 bg-white/98 text-xs font-extrabold text-slate-700 shadow-lg hover:border-[#1847c6] hover:text-[#1847c6] cursor-pointer"
                title="Chú thích màu ghim"
              >
                ?
              </button>
            </div>
          )}
        </div>

        {/* CHÚ THÍCH HIỂN THỊ BẢN ĐỒ (chỉ hiện thanh chân trang ở chế độ embedded) */}
        {!isFullscreen && (
          <div className="flex flex-wrap items-center justify-between gap-2 border-t border-slate-200/80 bg-slate-50 px-4 py-1.5 text-[11px] text-slate-600">
            <div className="flex flex-wrap items-center gap-3">
              <span className="inline-flex items-center gap-1.5 font-medium">
                <span className="grid size-4 place-items-center rounded-full bg-[#ff6300] text-[9px] font-extrabold text-white">
                  5
                </span>
                Số việc theo mức zoom
              </span>
              <span className="inline-flex items-center gap-1.5 font-medium">
                <span className="rounded border border-slate-300 bg-white px-1.5 py-0.5 text-[9px] font-extrabold text-slate-800">
                  35K/giờ
                </span>
                Zoom sâu để xem thẻ việc &amp; lương
              </span>
            </div>
            <span className="text-[10px] text-slate-400">
              Nền bản đồ © {mapProvider === "google" ? "Google Maps" : "TrackAsia"}
            </span>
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

  // Đường đi thật: tuyến phụ, tuyến đang chọn và một lớp trong suốt rộng để dễ bấm.
  map.addSource(SOURCE_JOURNEY_ROUTES_ID, { type: "geojson", data: { type: "FeatureCollection", features: [] } })
  for (const [id, selected, color, width, opacity] of [
    ["cjs-journey-routes-alt", false, "#94a3b8", 5, 1],
    ["cjs-journey-routes-main", true, ["match", ["get", "kind"], "AFTER_SHIFT", "#0f766e", ["BETWEEN_SHIFTS", "TO_MID_STOP", "FROM_MID_STOP"], "#b45309", "#1847c6"], 6, 1],
    [LAYER_JOURNEY_ROUTES_HIT, null, "#000000", 18, 0],
  ] as const) {
    map.addLayer({
      id,
      type: "line",
      source: SOURCE_JOURNEY_ROUTES_ID,
      ...(selected === null ? {} : { filter: ["==", ["get", "selected"], selected] as maplibregl.FilterSpecification }),
      layout: { "line-cap": "round", "line-join": "round" },
      paint: {
        "line-color": color as maplibregl.ExpressionSpecification | string,
        "line-width": width,
        "line-opacity": opacity,
      },
    })
  }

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

  // Khởi tạo sẵn các badge cam phổ biến (1..20) trên Canvas; mọi số lớn hơn tự sinh qua styleimagemissing
  for (let n = 1; n <= 20; n++) {
    ensureOrangeCountBadge(map, `${ORANGE_BADGE_PREFIX}${n}`)
  }

  // 2. Nguồn Ô lưới (mode = grid) — đồng bộ kiểu vòng tròn cam đếm tổng số việc
  map.addSource(SOURCE_GRID_ID, {
    type: "geojson",
    data: buildGridCellsGeoJson(initialGrid),
  })
  map.addLayer({
    id: LAYER_GRID_CIRCLE,
    type: "symbol",
    source: SOURCE_GRID_ID,
    layout: {
      "icon-image": ["concat", ORANGE_BADGE_PREFIX, ["to-string", ["coalesce", ["get", "jobCount"], 1]]],
      "icon-allow-overlap": true,
      "icon-ignore-placement": true,
    },
  })

  // 3. Nguồn Điểm địa điểm có gộp cụm động theo từng mức zoom (mode = points)
  // Zoom < 14: tất cả cụm & điểm đơn đều hiện vòng tròn cam ghi tổng số việc làm (1, 3, 15, 212...)
  // Zoom >= 14: ẩn vòng tròn cam (maxzoom = 14) và chuyển sang thẻ tag trắng chi tiết (tên việc + lương)
  map.addSource(SOURCE_ID, {
    type: "geojson",
    data: buildLocationsGeoJson(initialLocations),
    cluster: true,
    clusterRadius: 44,
    clusterMaxZoom: DETAIL_TAG_ZOOM - 1,
    clusterProperties: {
      sumJobCount: ["+", ["get", "jobCount"]],
      sumOpenVacancies: ["+", ["get", "openVacancies"]],
      minHourly: ["min", ["coalesce", ["get", "minHourly"], 999999999]],
    },
  })

  map.addLayer({
    id: LAYER_UNCLUSTERED_HALO,
    type: "circle",
    source: SOURCE_ID,
    maxzoom: DETAIL_TAG_ZOOM,
    filter: ["==", ["get", "locationKey"], "__NONE__"],
    paint: {
      "circle-radius": 24,
      "circle-color": "rgba(255, 99, 0, 0.22)",
      "circle-stroke-width": 2.5,
      "circle-stroke-color": "#ff6300",
    },
  })

  map.addLayer({
    id: LAYER_CLUSTERS,
    type: "symbol",
    source: SOURCE_ID,
    maxzoom: DETAIL_TAG_ZOOM,
    filter: ["has", "point_count"],
    layout: {
      "icon-image": [
        "concat",
        ORANGE_BADGE_PREFIX,
        ["to-string", ["coalesce", ["get", "sumJobCount"], ["get", "point_count"], 1]],
      ],
      "icon-allow-overlap": true,
      "icon-ignore-placement": true,
    },
  })

  map.addLayer({
    id: LAYER_UNCLUSTERED_CIRCLE,
    type: "symbol",
    source: SOURCE_ID,
    maxzoom: DETAIL_TAG_ZOOM,
    filter: ["!", ["has", "point_count"]],
    layout: {
      "icon-image": ["concat", ORANGE_BADGE_PREFIX, ["to-string", ["coalesce", ["get", "jobCount"], 1]]],
      "icon-allow-overlap": true,
      "icon-ignore-placement": true,
    },
  })
}

function isWideViewport(bounds: ViewportBoundsDto | null) {
  if (!bounds) return false
  const rad = Math.PI / 180
  const dLat = (bounds.maxLat - bounds.minLat) * rad
  const dLng = (bounds.maxLng - bounds.minLng) * rad
  const a = Math.sin(dLat / 2) ** 2 +
    Math.cos(bounds.minLat * rad) * Math.cos(bounds.maxLat * rad) * Math.sin(dLng / 2) ** 2
  // Keep the existing margin below the backend's 350 km limit.
  return 6371 * 2 * Math.asin(Math.sqrt(Math.min(1, a))) > 340
}

function fitMapToLocations(
  map: maplibregl.Map,
  locations: MapLocationPinDto[],
) {
  if (locations.length === 0) return
  if (locations.length === 1) {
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
  map.fitBounds(bounds, {
    padding: { top: 64, bottom: 72, left: 48, right: 48 },
    maxZoom: 15,
    duration: 500,
  })
}
