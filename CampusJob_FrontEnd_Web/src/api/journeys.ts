import { apiClient } from "./client"

export type JourneyTravelMode = "moto" | "walk"
export type JourneyDirection = "school-to-home" | "home-to-school"
export type JourneyDeadlineMode = "required" | "preferred"

export interface JourneyAfterShiftInputDto {
  direction: JourneyDirection
  destination: JourneyOriginInputDto
  mustArriveByAt?: string | null
  deadlineMode: JourneyDeadlineMode
  bufferMinutes: number
}

export interface JourneyAfterShiftDto {
  direction: JourneyDirection
  destinationLabel: string
  deadlineMode: JourneyDeadlineMode
  mustArriveByAt?: string | null
  bufferMinutes: number
}

export interface JourneyAfterShiftOccurrenceDto {
  shiftEndLocal: string
  arrivalLocal?: string | null
  arrivalLowLocal?: string | null
  arrivalHighLocal?: string | null
  mustArriveByAt?: string | null
  deadlineSlackMinutes?: number | null
  deadlineStatus: "NOT_SET" | "NOT_APPLICABLE_DATE" | "UNKNOWN" | "MET" | "AT_RISK_LATE" | "LATE"
  meetsRequiredConstraints?: boolean | null
  totalTravelMinutes?: number | null
  extraTravelMinutes?: number | null
  extraTravelMeters?: number | null
}

export type JourneyVerdict =
  | "ON_TIME_WITH_BUFFER"
  | "SHORT_BUFFER"
  | "LATE"
  | "AT_RISK_LATE"
  | "NO_ROUTE"
  | "ROUTE_UNAVAILABLE"
  | "NOT_EVALUATED_LIMIT_REACHED"
  | "NO_SHIFT_ON_DATE"
  | "NOT_SHIFT_BASED"
  | "UNAVAILABLE"

export interface JourneyOriginInputDto {
  latitude: number
  longitude: number
  label?: string | null
}

export interface JourneyTargetInputDto {
  jobId: number
  shiftRef?: string | null
}

export interface DayDepartureOverrideDto {
  dayOfWeek: number
  departTime: string
}

export interface EvaluateJourneyRequest {
  targets: JourneyTargetInputDto[]
  origin: JourneyOriginInputDto
  workDate: string // YYYY-MM-DD
  departTime: string // HH:mm:ss
  travelMode: JourneyTravelMode
  bufferMinutes: number
  dayDepartures?: DayDepartureOverrideDto[] | null
  afterShift?: JourneyAfterShiftInputDto
}

export interface JourneyLegEstimateDto {
  status: "OK" | "NO_ROUTE" | "ROUTE_UNAVAILABLE" | "NOT_EVALUATED_LIMIT_REACHED" | string
  durationMin?: number | null
  durationLowMin?: number | null
  durationHighMin?: number | null
  distanceMeters?: number | null
  basis: string
  basisLabel: string
  provider: string
  calculatedAtUtc: string
  qualityReason?: string | null
  fromCache: boolean
}

export interface RecurringScheduleScopeDto {
  checkedDateFrom?: string | null
  checkedDateTo?: string | null
  committedDaysOfWeek: number[]
  committedDayLabels: string[]
  evaluatedDaysOfWeek: number[]
  evaluatedDayLabels: string[]
  uncheckedDaysOfWeek: number[]
  uncheckedDayLabels: string[]
  matchedSessionsCount: number
  evaluatedSessionsCount: number
  totalWeeklySessionsCount: number
  isFullWeeklyScheduleVerified: boolean
  scopeNote: string
}

export interface JourneyOccurrenceEvaluationDto {
  shiftRef: string
  shiftName?: string | null
  workDate: string
  startTime: string
  endTime: string
  isOvernight: boolean
  remainingSlots: number
  departAtLocal: string
  expectedArrivalLocal?: string | null
  expectedArrivalLowLocal?: string | null
  expectedArrivalHighLocal?: string | null
  desiredArrivalLocal: string
  shiftStartLocal: string
  verdict: JourneyVerdict | string
  waitMinutes?: number | null
  bufferSlackMinutes?: number | null
  lateMinutes?: number | null
  reasonText: string
  waitNote?: string | null
  recurringScope?: RecurringScheduleScopeDto | null
  afterShift?: JourneyAfterShiftOccurrenceDto | null
  comparableHourlySalary?: number | null
}

export interface JourneyJobEvaluationDto {
  jobId: number
  title: string
  companyName: string
  address: string
  jobType: string | number
  locationKey?: string | null
  latitude?: number | null
  longitude?: number | null
  summaryVerdict: JourneyVerdict | string
  summaryReason: string
  outboundLeg?: JourneyLegEstimateDto | null
  occurrences: JourneyOccurrenceEvaluationDto[]
  nextAvailableWorkDate?: string | null
  recurringScope?: RecurringScheduleScopeDto | null
  afterShiftLeg?: JourneyLegEstimateDto | null
  salaryLabel?: string | null
}

export interface JourneyBudgetSummaryDto {
  maxUniqueMatrixElements: number
  uniqueDestinationsRequested: number
  uniqueDestinationsEvaluated: number
  uniqueDestinationsSkippedByLimit: number
  cacheHits: number
  providerCalls: number
  matrixElementsPlanned?: number | null
}

export interface EvaluateJourneyResponse {
  evaluatedAtUtc: string
  travelMode: JourneyTravelMode | string
  originLabel: string
  workDate: string
  departTime: string
  bufferMinutes: number
  estimateDisclaimer: string
  results: JourneyJobEvaluationDto[]
  budget: JourneyBudgetSummaryDto
  afterShift?: JourneyAfterShiftDto | null
}

export interface PlanJourneyRouteRequest {
  jobId: number
  shiftRef: string
  workDate: string // YYYY-MM-DD
  origin: JourneyOriginInputDto
  departTime: string // HH:mm:ss
  travelMode: JourneyTravelMode
  bufferMinutes: number
  afterShift?: JourneyAfterShiftInputDto
  secondShift?: { jobId: number; shiftRef: string; restMinutes: number; midStop?: RouteMidStopDto }
}

/** Ứng viên đang ở đâu trong giờ bận giữa hai ca. */
export type MidStopPlace = "SCHOOL" | "HOME" | "STAY"

export interface RouteMidStopDto {
  place: MidStopPlace
  /** "HH:mm:ss" theo ngày làm. */
  busyFrom: string
  busyTo: string
  location?: JourneyOriginInputDto
}

export interface SuggestSecondShiftRequest {
  first: { jobId: number; shiftRef: string; workDate: string }
  travelMode: JourneyTravelMode
  restMinutes: number
  home?: JourneyOriginInputDto
  homeBy?: string
  school?: JourneyOriginInputDto
  midStops?: { isoDay: number; place: MidStopPlace }[]
}

export interface PairDayDto {
  isoDay: number
  dayLabel: string
  sampleDate: string
  hasFirstShift: boolean
  busyFrom?: string | null
  busyTo?: string | null
}

export interface MidStopQuestionDto {
  isoDay: number
  dayLabel: string
  busyFrom: string
  busyTo: string
}

export interface WeeklyCheckRequest extends SuggestSecondShiftRequest {
  second: { jobId: number; shiftRef: string }
}

export interface WeeklyCheckLegDto {
  kind: string
  basis: string
  durationMin?: number | null
  slackMin?: number | null
  status: "OK" | "AMPLE" | "FAIL" | "UNKNOWN" | string
}

export interface WeeklyCheckDayDto {
  isoDay: number
  dayLabel: string
  sampleDate: string
  hasFirstShift: boolean
  verdict: "OK" | "FAIL" | "POSSIBLE" | "UNKNOWN" | string
  legs: WeeklyCheckLegDto[]
}

export interface WeeklyCheckResponse {
  overall: string
  overallText: string
  days: WeeklyCheckDayDto[]
}

export interface SecondShiftSuggestionDto {
  jobId: number
  title: string
  companyName: string
  address: string
  latitude: number
  longitude: number
  shiftRef: string
  shiftName?: string | null
  workDate: string
  startLocal: string
  endLocal: string
  isOvernight: boolean
  remainingSlots: number
  travelMin: number
  travelMeters?: number | null
  slackMin: number
  homeArrivalLocal?: string | null
  addedWorkMinutes: number
  addedTravelMin?: number | null
  laterHomeMin?: number | null
  addedPay?: number | null
  salaryLabel: string
  warnings: string[]
  days: PairDayDto[]
  /** Chỉ có ở việc hằng tuần. */
  endDate?: string | null
  weeklyMinutes?: number | null
  /** Trống khi là khách hoặc chưa khai ngành và lương mong muốn. */
  fitGroup?: "MATCH" | "OTHER" | null
  fitReasons?: string[] | null
}

export interface SuggestSecondShiftResponse {
  status: "OK" | "EMPTY" | "DAY_FULL" | "NOT_SUPPORTED" | "ROUTE_UNAVAILABLE" | string
  statusText?: string | null
  scheduleChecked: boolean
  waitingForAnswer: number
  midStopQuestions: MidStopQuestionDto[]
  estimateDisclaimer: string
  suggestions: SecondShiftSuggestionDto[]
}

export interface JourneySecondShiftDto {
  jobId: number
  title: string
  companyName: string
  address: string
  shiftRef: string
  shiftName?: string | null
  startLocal: string
  endLocal: string
  restMinutes: number
}

export interface JourneyRouteStepDto {
  text: string
  distanceMeters: number
}

export interface JourneyRouteOptionDto {
  routeId: string
  distanceMeters: number
  durationMin: number
  freeFlowMin?: number | null
  arriveLocal: string
  verdict: JourneyVerdict | string
  lateMinutes?: number | null
  reasonText: string
  polyline: string
  steps: JourneyRouteStepDto[]
  deadlineStatus?: "NOT_SET" | "MET" | "LATE" | string | null
  deadlineSlackMinutes?: number | null
}

export interface JourneyRouteLegDto {
  kind: string
  status: "OK" | "NO_ROUTE" | "ROUTE_UNAVAILABLE" | string
  statusText?: string | null
  basis: string
  fallbackReason?: "NOT_CONFIGURED" | "DAILY_LIMIT" | "PROVIDER_ERROR" | string | null
  departLocal: string
  fromLatitude: number
  fromLongitude: number
  toLatitude: number
  toLongitude: number
  routes: JourneyRouteOptionDto[]
  /** Chỉ ở chặng giữa hai ca: giờ rời ca 1 muộn nhất. */
  latestDepartLocal?: string | null
}

export interface JourneyRouteShiftDto {
  shiftRef: string
  shiftName?: string | null
  workDate: string
  startLocal: string
  endLocal: string
  isOvernight: boolean
  recurringScope?: RecurringScheduleScopeDto | null
}

export interface PlanJourneyRouteResponse {
  calculatedAtUtc: string
  jobId: number
  title: string
  companyName: string
  address: string
  status: "OK" | "UNAVAILABLE" | string
  statusText?: string | null
  travelMode: JourneyTravelMode | string
  shift?: JourneyRouteShiftDto | null
  latestDepartLocal?: string | null
  latestDepartPassed: boolean
  legs: JourneyRouteLegDto[]
  finalArrivalLocal?: string | null
  meetsDeadline?: boolean | null
  afterShift?: JourneyAfterShiftDto | null
  secondShift?: JourneySecondShiftDto | null
  secondShiftStatusText?: string | null
}

export interface VerdictBadgeMeta {
  label: string
  icon: string
  badgeClass: string
  borderClass: string
  bgClass: string
}

export const BASELINE_ESTIMATE_DISCLAIMER =
  "Ước tính thông thường (chưa tính biến động giao thông theo giờ)"

// Mặc định là ước tính cơ bản để nơi nào quên truyền nguồn cũng không thể hiện nhầm "Kịp giờ" (BR-JNY-09).
export function getJourneyVerdictMeta(
  verdict: string | undefined,
  twoLegs = false,
  basis: string = "Baseline",
  lateMinutes?: number | null,
): VerdictBadgeMeta {
  const forecast = basis === "Forecast"
  switch (verdict) {
    case "ON_TIME_WITH_BUFFER":
      return {
        label: forecast ? "Kịp giờ" : "Có thể kịp",
        icon: "✓",
        badgeClass: "border-emerald-200 bg-emerald-100 text-emerald-800",
        borderClass: "border-emerald-200",
        bgClass: "bg-emerald-50/70",
      }
    case "SHORT_BUFFER":
      return {
        label: forecast ? "Sát giờ" : "Có thể sát giờ",
        icon: "⚠",
        badgeClass: "border-amber-300 bg-amber-100 text-amber-900",
        borderClass: "border-amber-200",
        bgClass: "bg-amber-50/75",
      }
    case "AT_RISK_LATE":
      return {
        label: "Có nguy cơ trễ ca",
        icon: "⚠",
        badgeClass: "border-orange-300 bg-orange-100 text-orange-900",
        borderClass: "border-orange-200",
        bgClass: "bg-orange-50/75",
      }
    case "LATE":
      return {
        label: forecast ? (lateMinutes ? `Trễ khoảng ${lateMinutes} phút` : "Trễ giờ") : "Có thể trễ",
        icon: "✕",
        badgeClass: "border-red-200 bg-red-100 text-red-700",
        borderClass: "border-red-200",
        bgClass: "bg-red-50/70",
      }
    case "NO_ROUTE":
      return {
        label: "Không có tuyến",
        icon: "⊘",
        badgeClass: "border-slate-300 bg-slate-200 text-slate-700",
        borderClass: "border-slate-200",
        bgClass: "bg-slate-50",
      }
    case "ROUTE_UNAVAILABLE":
      return {
        label: "Chưa tính được",
        icon: "…",
        badgeClass: "border-slate-200 bg-slate-100 text-slate-700",
        borderClass: "border-slate-200",
        bgClass: "bg-slate-50",
      }
    case "NOT_EVALUATED_LIMIT_REACHED":
      return {
        label: twoLegs ? "Vượt giới hạn lượt tính" : "Vượt giới hạn 40 điểm",
        icon: "⋯",
        badgeClass: "border-slate-200 bg-slate-100 text-slate-600",
        borderClass: "border-slate-200",
        bgClass: "bg-slate-50",
      }
    case "NO_SHIFT_ON_DATE":
      return {
        label: "Không có ca ngày này",
        icon: "📅",
        badgeClass: "border-slate-200 bg-slate-100 text-slate-600",
        borderClass: "border-slate-200",
        bgClass: "bg-slate-50/80",
      }
    case "NOT_SHIFT_BASED":
      return {
        label: "Việc theo dự án",
        icon: "📋",
        badgeClass: "border-teal-200 bg-teal-50 text-teal-800",
        borderClass: "border-teal-200",
        bgClass: "bg-teal-50/50",
      }
    default:
      return {
        label: "Hết chỗ / Đã đóng",
        icon: "—",
        badgeClass: "border-slate-200 bg-slate-100 text-slate-500",
        borderClass: "border-slate-200",
        bgClass: "bg-slate-50",
      }
  }
}

function getJourneyRequirementRank(meets?: boolean | null): number {
  return meets === true ? 0 : meets === false ? 2 : 1
}

export function compareJourneyOccurrences(a: JourneyOccurrenceEvaluationDto, b: JourneyOccurrenceEvaluationDto): number {
  const aAfter = a.afterShift
  const bAfter = b.afterShift
  return getJourneyRequirementRank(aAfter?.meetsRequiredConstraints) - getJourneyRequirementRank(bAfter?.meetsRequiredConstraints) ||
    (aAfter?.totalTravelMinutes ?? Number.MAX_SAFE_INTEGER) - (bAfter?.totalTravelMinutes ?? Number.MAX_SAFE_INTEGER) ||
    // Cùng mức đi lại thì ca vào sớm hơn đứng trước (BR-JNY-16).
    (a.shiftStartLocal ?? "").localeCompare(b.shiftStartLocal ?? "")
}

export function getJourneyRequirementMeta(
  after: JourneyAfterShiftOccurrenceDto,
  returnLeg?: JourneyLegEstimateDto | null,
  basis: string = "Baseline",
): VerdictBadgeMeta {
  const forecast = basis === "Forecast"
  if (returnLeg?.status === "NO_ROUTE") {
    return { ...getJourneyVerdictMeta("NO_ROUTE"), label: "Không có tuyến sau ca" }
  }
  if (after.meetsRequiredConstraints === true) {
    return { ...getJourneyVerdictMeta("ON_TIME_WITH_BUFFER"), label: forecast ? "Đạt các mốc bắt buộc" : "Có thể đạt các mốc" }
  }
  if (after.meetsRequiredConstraints === false) {
    return { ...getJourneyVerdictMeta("LATE"), label: forecast ? "Không đạt mốc bắt buộc" : "Có thể không đạt mốc" }
  }
  return { ...getJourneyVerdictMeta("ROUTE_UNAVAILABLE"), label: "Chưa đủ dữ liệu kiểm tra mốc bắt buộc" }
}

export function formatDistanceMetersVi(meters?: number | null): string {
  if (meters == null || !Number.isFinite(meters) || meters < 0) return ""
  if (meters < 1000) return `${Math.round(meters)} m`
  return `${(meters / 1000).toFixed(1)} km`
}

export function formatLegTravelSummary(
  leg?: JourneyLegEstimateDto | null,
  travelMode: JourneyTravelMode | string = "moto",
): string {
  if (!leg) return "Chưa tính được thời gian di chuyển"
  if (leg.status === "NO_ROUTE") {
    return leg.qualityReason || "Không tìm được tuyến phù hợp cho phương tiện này"
  }
  if (leg.status === "NOT_EVALUATED_LIMIT_REACHED") {
    return leg.qualityReason || "Chưa tính do vượt trần 40 địa điểm/lượt"
  }
  if (leg.status !== "OK" || leg.durationMin == null) {
    return leg.qualityReason || "Chưa tính được thời gian di chuyển"
  }

  const modeLabel = travelMode === "walk" ? "đi bộ" : "xe máy"
  const distStr = formatDistanceMetersVi(leg.distanceMeters)
  const distPart = distStr ? ` · ${distStr}` : ""

  const lo = leg.durationLowMin ?? leg.durationMin
  const hi = leg.durationHighMin ?? leg.durationMin
  if (lo < hi) {
    return `${lo}–${hi} phút ${modeLabel}${distPart}`
  }

  return `~${leg.durationMin} phút ${modeLabel}${distPart}`
}

export function formatLocalTimeHHmm(isoLocal?: string | null): string {
  if (!isoLocal) return ""
  const tIdx = isoLocal.indexOf("T")
  if (tIdx >= 0) {
    return isoLocal.slice(tIdx + 1, tIdx + 6)
  }
  return isoLocal.slice(0, 5)
}

export function formatShiftSpanHHmm(startTime?: string | null, endTime?: string | null): string {
  const s = (startTime || "").slice(0, 5)
  const e = (endTime || "").slice(0, 5)
  if (!s && !e) return ""
  return `${s}–${e}`
}

export function formatShortDateDdMm(isoDate?: string | null): string {
  if (!isoDate) return ""
  const parts = isoDate.split("-")
  if (parts.length !== 3) return isoDate
  return `${parts[2]}/${parts[1]}`
}

export function formatJourneyLocalDateTime(timestamp?: string | null): string {
  if (!timestamp) return "Chưa tính được"
  return `${formatLocalTimeHHmm(timestamp)} · ${formatShortDateDdMm(timestamp.split("T")[0])}`
}

export function getAfterShiftDeadlineText(
  after: JourneyAfterShiftOccurrenceDto,
  returnLeg?: JourneyLegEstimateDto | null,
): string {
  if (returnLeg?.status === "NO_ROUTE") return ""
  switch (after.deadlineStatus) {
    case "MET": return after.deadlineSlackMinutes != null && after.deadlineSlackMinutes > 0
      ? `Dự kiến kịp hạn sau ca · dư ${after.deadlineSlackMinutes} phút`
      : "Dự kiến kịp hạn sau ca"
    case "LATE":
    case "AT_RISK_LATE": {
      const late = Math.abs(after.deadlineSlackMinutes ?? 0)
      const detail = late > 0 ? ` · hụt ${late} phút so với mốc cần đến` : ""
      return after.deadlineStatus === "LATE" ? `Không đạt mốc đến sau ca${detail}` : `Có nguy cơ không đạt mốc sau ca${detail}`
    }
    case "NOT_APPLICABLE_DATE": return "Chưa có hạn đến cho ngày làm này"
    case "UNKNOWN": return "Chưa xác định có kịp hạn sau ca"
    default: return ""
  }
}

export function normalizeDepartTimeToApi(hhmm: string): string {
  const trimmed = (hhmm || "17:15").trim()
  if (/^\d{2}:\d{2}:\d{2}$/.test(trimmed)) return trimmed
  if (/^\d{2}:\d{2}$/.test(trimmed)) return `${trimmed}:00`
  return "17:15:00"
}

export function getDefaultLocalDateIso(now: Date = new Date()): string {
  const y = now.getFullYear()
  const m = String(now.getMonth() + 1).padStart(2, "0")
  const d = String(now.getDate()).padStart(2, "0")
  return `${y}-${m}-${d}`
}

export function summarizeJourneyVerdicts(results: JourneyJobEvaluationDto[]) {
  let onTime = 0
  let shortBuffer = 0
  let late = 0
  let noRoute = 0
  let unavailable = 0
  let limitReached = 0

  for (const r of results) {
    switch (r.summaryVerdict) {
      case "ON_TIME_WITH_BUFFER":
        onTime++
        break
      case "SHORT_BUFFER":
        shortBuffer++
        break
      case "LATE":
      case "AT_RISK_LATE":
        late++
        break
      case "NO_ROUTE":
        noRoute++
        break
      case "ROUTE_UNAVAILABLE":
        unavailable++
        break
      case "NOT_EVALUATED_LIMIT_REACHED":
        limitReached++
        break
      default:
        break
    }
  }

  return { onTime, shortBuffer, late, noRoute, unavailable, limitReached }
}

export const journeysApi = {
  async planRoute(request: PlanJourneyRouteRequest, signal?: AbortSignal): Promise<PlanJourneyRouteResponse> {
    const res = await apiClient.post<PlanJourneyRouteResponse>("/journeys/route-plan", request, { signal })
    return res.data
  },

  async suggestSecondShift(request: SuggestSecondShiftRequest, signal?: AbortSignal): Promise<SuggestSecondShiftResponse> {
    const res = await apiClient.post<SuggestSecondShiftResponse>("/journeys/second-shift-suggestions", request, { signal })
    return res.data
  },

  async checkWeeklyPair(request: WeeklyCheckRequest, signal?: AbortSignal): Promise<WeeklyCheckResponse> {
    const res = await apiClient.post<WeeklyCheckResponse>("/journeys/weekly-check", request, { signal })
    return res.data
  },

  async evaluate(
    request: EvaluateJourneyRequest,
    signal?: AbortSignal,
  ): Promise<EvaluateJourneyResponse> {
    const res = await apiClient.post<EvaluateJourneyResponse>("/journeys/evaluate", request, {
      signal,
    })
    return res.data
  },
}
