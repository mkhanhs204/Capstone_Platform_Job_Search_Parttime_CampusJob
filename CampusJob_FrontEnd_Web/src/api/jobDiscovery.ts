import { apiClient } from "./client"
import type { JobSummaryDto } from "./jobs"
import type { PaginatedResult } from "./savedJobs"

export type JobDiscoveryGeoMode = "AdminArea" | "Viewport" | "Radius"

export interface ViewportBoundsDto {
  minLat: number
  minLng: number
  maxLat: number
  maxLng: number
}

export interface RadiusCenterDto {
  latitude: number
  longitude: number
  radiusKm: number
  centerLabel?: string | null
  originKind?: "campus" | "home" | "gps" | "custom" | string | null
}

export interface JobDiscoveryFilterDto {
  keyword?: string
  categoryIds?: number[]
  jobType?: number | string
  urgent?: boolean
  minSalary?: number
  maxSalary?: number
  salaryType?: string | number
  workDate?: string
  startTime?: string
  endTime?: string
  provinceCode?: string
  provinceName?: string
  wardCode?: string
  districtName?: string
  legacyDistrictCode?: string
  legacyDistrictName?: string
}

export interface SearchJobDiscoveryRequest {
  geoMode?: JobDiscoveryGeoMode
  viewport?: ViewportBoundsDto | null
  radiusCenter?: RadiusCenterDto | null
  filters?: JobDiscoveryFilterDto | null
  zoom?: number
  forceGridMode?: boolean
  maxPointLocations?: number
  sortBy?: string
  sortOrder?: string
  page?: number
  pageSize?: number
  includeMapFeatures?: boolean
}

export interface AppliedDiscoveryScopeDto {
  geoMode: JobDiscoveryGeoMode
  scopeLabel: string
  viewport?: ViewportBoundsDto | null
  provinceCode?: string | null
  provinceName?: string | null
  wardCode?: string | null
  districtName?: string | null
  radiusCenter?: RadiusCenterDto | null
  legacyDistrictCode?: string | null
  legacyDistrictName?: string | null
}

export interface JobDiscoveryTotalsDto {
  locationCount: number
  jobCount: number
  openShiftCount: number
  openVacancies: number
  remoteJobCount: number
}

export interface MapPinJobPreviewDto {
  jobId: number
  title: string
  companyName: string
  jobType: string | number
  urgent: boolean
  isCompanyVerified: boolean
  salaryAmount?: number | null
  salaryType: string | number
  salaryDisplay: string
  openShiftCount: number
  openVacancies: number
}

export interface MapLocationPinDto {
  locationKey: string
  latitude: number
  longitude: number
  label: string
  address: string
  jobCount: number
  openShiftCount: number
  openVacancies: number
  minHourly?: number | null
  primarySalaryDisplay: string
  primaryJobType: string | number
  hasUrgent: boolean
  verifiedAny: boolean
  previewJobs: MapPinJobPreviewDto[]
  distanceKm?: number | null
  primaryLocationSource?: string
  hasVerifiedPin?: boolean
  wardCode?: string | null
  legacyDistrictCode?: string | null
}

export interface MapGridCellDto {
  cellKey: string
  latitude: number
  longitude: number
  minLat: number
  minLng: number
  maxLat: number
  maxLng: number
  jobCount: number
  locationCount: number
  openShiftCount: number
  openVacancies: number
  minHourly?: number | null
  primarySalaryDisplay: string
  hasUrgent: boolean
}

export interface SearchJobDiscoveryResponse {
  mode: "points" | "grid"
  evaluatedAtUtc: string
  appliedScope: AppliedDiscoveryScopeDto
  totals: JobDiscoveryTotalsDto
  locations?: MapLocationPinDto[] | null
  grid?: MapGridCellDto[] | null
  listPage: PaginatedResult<JobSummaryDto>
}

export interface GetLocationJobsRequest {
  locationKey: string
  geoMode?: JobDiscoveryGeoMode
  viewport?: ViewportBoundsDto | null
  radiusCenter?: RadiusCenterDto | null
  filters?: JobDiscoveryFilterDto | null
  sortBy?: string
  sortOrder?: string
}

export interface GetLocationJobsResponse {
  locationKey: string
  latitude: number
  longitude: number
  jobCount: number
  openShiftCount: number
  openVacancies: number
  items: JobSummaryDto[]
}

export interface AreaCountItemDto {
  code: string
  name: string
  provinceCode: string
  secondaryHint?: string | null
  latitude: number
  longitude: number
  jobCount: number
  openShiftCount: number
  openVacancies: number
}

export interface GetAreaCountsResponse {
  level: "ward" | "legacyDistrict" | string
  provinceCode?: string | null
  evaluatedAtUtc: string
  items: AreaCountItemDto[]
}

export interface CampusReferenceDto {
  id: number
  code: string
  universityName: string
  campusName: string
  shortLabel: string
  address: string
  provinceCode: string
  wardCode?: string | null
  legacyDistrictCode?: string | null
  latitude: number
  longitude: number
}

export interface WardReferenceDto {
  code: string
  name: string
  provinceCode: string
  legacyDistrictNames: string[]
}

export interface LegacyDistrictReferenceDto {
  code: string
  name: string
  provinceCode: string
  mappedWardCount: number
  mappedWardNames: string[]
}

export interface GetReferenceAreasResponse {
  campuses: CampusReferenceDto[]
  wards: WardReferenceDto[]
  legacyDistricts: LegacyDistrictReferenceDto[]
}

export interface UiFilterBuildInput {
  keyword?: string
  provinceCode?: string
  provinceName?: string
  districtCode?: string
  districtName?: string
  legacyDistrictCode?: string
  legacyDistrictName?: string
  selectedCatIds?: number[]
  onlyUrgent?: boolean
  pay?: string
  salaryType?: string
  jobKind?: string
  timeSlots?: string[]
  workDate?: string
}

export function deriveTimeWindowFromLabels(timeSlots?: string[]): { startTime?: string; endTime?: string } {
  if (!timeSlots || timeSlots.length === 0 || timeSlots.length >= 3) {
    return {}
  }
  const hasMorning = timeSlots.includes("Buổi sáng")
  const hasAfternoon = timeSlots.includes("Buổi chiều")
  const hasEvening = timeSlots.includes("Buổi tối")

  if (hasMorning && !hasAfternoon && !hasEvening) {
    return { startTime: "06:00:00", endTime: "12:30:00" }
  }
  if (!hasMorning && hasAfternoon && !hasEvening) {
    return { startTime: "12:00:00", endTime: "18:30:00" }
  }
  if (!hasMorning && !hasAfternoon && hasEvening) {
    return { startTime: "17:30:00", endTime: "23:59:59" }
  }
  if (hasMorning && hasAfternoon && !hasEvening) {
    return { startTime: "06:00:00", endTime: "18:30:00" }
  }
  if (!hasMorning && hasAfternoon && hasEvening) {
    return { startTime: "12:00:00", endTime: "23:59:59" }
  }
  return {}
}

// The map dialog uses slugs, while the jobs page uses numeric strings.
function discoveryJobType(kind?: string): number | undefined {
  switch (kind) {
    case "short":
    case "1": return 1
    case "recurring":
    case "2": return 2
    case "project":
    case "3": return 3
    default: return undefined
  }
}

export function buildDiscoveryFilterFromUi(input: UiFilterBuildInput): JobDiscoveryFilterDto {
  const keyword = input.keyword?.trim() || undefined
  const provinceCode = input.provinceCode && input.provinceCode !== "all" ? input.provinceCode : undefined
  const legacyDistrictCode = input.legacyDistrictCode?.trim() || undefined
  // Mã 5 chữ số từ administrative.ts là mã Phường/Xã mới -> gắn vào wardCode (trừ khi đang lọc theo Quận cũ)
  const wardCode = legacyDistrictCode ? undefined : input.districtCode?.trim() || undefined
  const minSalary = input.pay === "mid" ? 25000 : input.pay === "high" ? 40000 : undefined
  const maxSalary = input.pay === "low" ? 25000 : input.pay === "mid" ? 40000 : undefined
  const { startTime, endTime } = deriveTimeWindowFromLabels(input.timeSlots)

  return {
    keyword,
    categoryIds: input.selectedCatIds && input.selectedCatIds.length > 0 ? input.selectedCatIds : undefined,
    jobType: discoveryJobType(input.jobKind),
    urgent: input.onlyUrgent ? true : undefined,
    minSalary,
    maxSalary,
    salaryType: input.salaryType || undefined,
    workDate: input.workDate || undefined,
    startTime,
    endTime,
    provinceCode,
    provinceName: input.provinceName?.trim() || undefined,
    wardCode,
    districtName: legacyDistrictCode ? undefined : input.districtName?.trim() || undefined,
    legacyDistrictCode,
    legacyDistrictName: legacyDistrictCode ? input.legacyDistrictName?.trim() || undefined : undefined,
  }
}

export interface PinGeoJsonFeatureProperties {
  locationKey: string
  label: string
  address: string
  jobCount: number
  openShiftCount: number
  openVacancies: number
  minHourly: number | null
  primarySalaryDisplay: string
  jobTypeTag: string
  hasUrgent: boolean
  verifiedAny: boolean
  hasVerifiedPin: boolean
}

export function normalizeJobTypeTag(jobType: string | number | undefined): "SpecificShift" | "RecurringParttime" | "ProjectDeadline" {
  if (jobType === 2 || jobType === "2" || String(jobType).toLowerCase().includes("recurring")) {
    return "RecurringParttime"
  }
  if (jobType === 3 || jobType === "3" || String(jobType).toLowerCase().includes("project")) {
    return "ProjectDeadline"
  }
  return "SpecificShift"
}

export function buildLocationsGeoJson(locations: MapLocationPinDto[]) {
  return {
    type: "FeatureCollection" as const,
    features: locations.map((loc) => ({
      type: "Feature" as const,
      geometry: {
        type: "Point" as const,
        coordinates: [loc.longitude, loc.latitude] as [number, number],
      },
      properties: {
        locationKey: loc.locationKey,
        label: loc.label,
        address: loc.address,
        jobCount: loc.jobCount,
        openShiftCount: loc.openShiftCount,
        openVacancies: loc.openVacancies,
        minHourly: loc.minHourly ?? null,
        primarySalaryDisplay: loc.primarySalaryDisplay,
        jobTypeTag: normalizeJobTypeTag(loc.primaryJobType),
        hasUrgent: Boolean(loc.hasUrgent),
        verifiedAny: Boolean(loc.verifiedAny),
        hasVerifiedPin: Boolean(loc.hasVerifiedPin),
      } satisfies PinGeoJsonFeatureProperties,
    })),
  }
}

export function buildGridCellsGeoJson(cells: MapGridCellDto[]) {
  return {
    type: "FeatureCollection" as const,
    features: cells.map((cell) => ({
      type: "Feature" as const,
      geometry: {
        type: "Point" as const,
        coordinates: [cell.longitude, cell.latitude] as [number, number],
      },
      properties: {
        cellKey: cell.cellKey,
        minLat: cell.minLat,
        minLng: cell.minLng,
        maxLat: cell.maxLat,
        maxLng: cell.maxLng,
        jobCount: cell.jobCount,
        locationCount: cell.locationCount,
        openShiftCount: cell.openShiftCount,
        openVacancies: cell.openVacancies,
        primarySalaryDisplay: cell.primarySalaryDisplay,
        hasUrgent: Boolean(cell.hasUrgent),
      },
    })),
  }
}

export function buildRadiusCircleGeoJson(centerLat: number, centerLng: number, radiusKm: number, steps = 64) {
  const earthRadiusKm = 6371.0
  const latRad = (centerLat * Math.PI) / 180
  const lngRad = (centerLng * Math.PI) / 180
  const angularDist = radiusKm / earthRadiusKm
  const coords: [number, number][] = []

  for (let i = 0; i <= steps; i++) {
    const bearing = (2 * Math.PI * i) / steps
    const sinLat =
      Math.sin(latRad) * Math.cos(angularDist) +
      Math.cos(latRad) * Math.sin(angularDist) * Math.cos(bearing)
    const ptLat = Math.asin(Math.max(-1, Math.min(1, sinLat)))
    const ptLng =
      lngRad +
      Math.atan2(
        Math.sin(bearing) * Math.sin(angularDist) * Math.cos(latRad),
        Math.cos(angularDist) - Math.sin(latRad) * Math.sin(ptLat),
      )
    coords.push([Number(((ptLng * 180) / Math.PI).toFixed(6)), Number(((ptLat * 180) / Math.PI).toFixed(6))])
  }

  return {
    type: "FeatureCollection" as const,
    features: [
      {
        type: "Feature" as const,
        geometry: {
          type: "Polygon" as const,
          coordinates: [coords],
        },
        properties: { radiusKm },
      },
    ],
  }
}

export function resolveRadiusZoom(radiusKm: number): number {
  if (radiusKm <= 3) return 13.3
  if (radiusKm <= 7) return 12.1
  if (radiusKm <= 10) return 11.5
  return 10.8
}

export function createSequencedRequestTracker() {
  let currentSeq = 0
  let activeController: AbortController | null = null

  return {
    begin(): { seq: number; signal: AbortSignal } {
      if (activeController) {
        activeController.abort()
      }
      currentSeq += 1
      activeController = new AbortController()
      return { seq: currentSeq, signal: activeController.signal }
    },
    isCurrent(seq: number): boolean {
      return seq === currentSeq && activeController !== null && !activeController.signal.aborted
    },
    abortAll(): void {
      currentSeq += 1
      if (activeController) {
        activeController.abort()
        activeController = null
      }
    },
  }
}

export const jobDiscoveryApi = {
  async search(request: SearchJobDiscoveryRequest, signal?: AbortSignal): Promise<SearchJobDiscoveryResponse> {
    const res = await apiClient.post<SearchJobDiscoveryResponse>("/job-discovery/search", request, {
      signal,
    })
    return res.data
  },

  async getLocationJobs(request: GetLocationJobsRequest, signal?: AbortSignal): Promise<GetLocationJobsResponse> {
    const res = await apiClient.post<GetLocationJobsResponse>("/job-discovery/location-jobs", request, {
      signal,
    })
    return res.data
  },

  async getAreaCounts(
    params: {
      provinceCode?: string
      level?: "ward" | "legacyDistrict"
      keyword?: string
      categoryIds?: number[]
      jobType?: number | string
      urgent?: boolean
      minSalary?: number
      maxSalary?: number
      salaryType?: string | number
      workDate?: string
      startTime?: string
      endTime?: string
    },
    signal?: AbortSignal,
  ): Promise<GetAreaCountsResponse> {
    const res = await apiClient.get<GetAreaCountsResponse>("/job-discovery/area-counts", {
      params: {
        ...params,
        categoryIds: params.categoryIds?.length ? params.categoryIds.join(",") : undefined,
      },
      signal,
    })
    return res.data
  },

  async getReferenceAreas(
    params?: { provinceCode?: string; q?: string },
    signal?: AbortSignal,
  ): Promise<GetReferenceAreasResponse> {
    const res = await apiClient.get<GetReferenceAreasResponse>("/job-discovery/reference-areas", {
      params,
      signal,
    })
    return res.data
  },
}
