import { apiClient } from "./client"

export type AdminRole = "ADMIN" | "MANAGER" | "RECRUITER" | "JOBSEEKER"
export type AccountStatus = "ACTIVE" | "PENDING_VERIFICATION" | "SUSPENDED" | "BLOCKED" | "DEACTIVATED"
export type Params = Record<string, string | number | boolean | undefined>
export interface CandidateScoringSettings {
  requiredWeight: number
  preferredWeight: number
  generalCriterionPassThreshold?: number
  priorityReviewThreshold: number
  enforceRequiredCriteria: boolean
}
export interface Page<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasNextPage: boolean
  hasPreviousPage: boolean
}
export interface CursorPage<T> {
  items: T[]
  hasMore: boolean
  nextAfterId: number | null
}
export interface SystemLogPageDto {
  items: SystemLog[]
  totalCount: number
  pageNumber: number
  pageSize: number
  totalPages: number
  hasNextPage: boolean
  hasPreviousPage: boolean
  hasMore: boolean
  nextAfterId: number | null
}
export interface AdminUser {
  id: string
  username: string
  fullName: string | null
  email: string
  role: AdminRole
  accountStatus: AccountStatus
  createdAtUtc: string
}
export interface AdminUserDetail extends AdminUser {
  phoneNumber: string | null
  dateOfBirth: string | null
  gender: string | null
  avatarUrl: string | null
  emailVerifiedAtUtc: string | null
  updatedAtUtc: string
  lastLoginAtUtc?: string | null
  recruiterProfile?: {
    companyName: string
    representativeName: string | null
    companyAddress: string | null
  } | null
}
export interface CreateUser {
  username: string
  email: string
  fullName: string
  password: string
  role: Exclude<AdminRole, "ADMIN">
  phoneNumber?: string
}
export interface DashboardData {
  period: { fromDate: string ; toDate: string }
  generatedAtUtc: string
  totalUsers: number
  activeUsers: number
  newUsers: number
  previousNewUsers?: number
  roleDistribution: {
    role: AdminRole
    totalUsers: number
    activeUsers: number
    newUsers: number
  }[]
  accountGrowth: { date: string ; newUsers: number ; newJobSeekers?: number ; newRecruiters?: number }[]
  activeUserTrend?: { date: string ; activeUsers: number }[]
  recentActivities: {
    id: number
    actorUserId: string | null
    eventType: string
    createdAtUtc: string
    actorDisplayName?: string | null
    message?: string | null
  }[]
  latestBackup: {
    id: number
    backupName: string
    status: string
    createdAtUtc: string
  } | null
}
export interface SystemLog {
  id: number
  eventType: string
  category: number | string
  level: number | string
  message: string
  actorUserId: string | null
  actorDisplayName: string | null
  traceId: string | null
  statusCode: number | null
  createdAtUtc: string
}
export interface AdminReportData {
  period: { fromDate: string; toDate: string }
  generatedAtUtc: string
  timeZone: string
  totalUsers: number
  activeUsers: number
  newUsers: number
  previousNewUsers: number
  roleDistribution: DashboardData["roleDistribution"]
  statusDistribution: { status: AccountStatus; count: number }[]
  growthFromDate: string
  growthToDate: string
  growth: { date: string; newUsers: number; newJobSeekers: number; newRecruiters: number }[]
  successfulLogins: number
  accountStatusChanges: number
  systemErrors: number
}
export interface AnalyticsActivityPoint {
  date: string
  newUsers: number
  jobsPosted: number
  applications: number
  completedApplications: number
  reportsCreated: number
  transactions: number
  revenue: number
}
export interface OperationalStatisticsData {
  period: { fromDate: string; toDate: string }
  generatedAtUtc: string
  historicalDataAsOfUtc?: string | null
  role?: string | null
  activeUsers: number
  previousActiveUsers?: number
  newUsers: number
  jobsPosted: number
  applications: number
  completedApplications: number
  completionRate: number
  reportsCreated: number
  transactions: number
  paidTransactions: number
  revenue: number
  activity?: AnalyticsActivityPoint[] | null
  weeklyActivity?: AnalyticsActivityPoint[] | null
  reportDistribution?: { targetType: string | null; count: number }[] | null
}
export interface ManagerDashboardData {
  period: { fromDate: string; toDate: string }
  generatedAtUtc: string
  attention: {
    pendingModerationJobs: number
    unresolvedReports: number
    usersPendingVerification: number
    unverifiedRecruiters: number
    pendingJobs?: {
      id: number
      title: string | null
      recruiterId: string | null
      createdAtUtc: string
    }[] | null
    recentReports?: {
      id: number
      targetType: string | null
      targetId: string | null
      reason: string | null
      status: string | null
      createdAtUtc: string
    }[] | null
  }
  statistics: OperationalStatisticsData
}
export interface JobPostingPerformanceItem {
  jobId: number
  title: string | null
  recruiterId: string | null
  companyName: string | null
  categoryId: number
  categoryName: string | null
  status: string | number
  isHidden: boolean
  createdAtUtc: string
  expiredAtUtc: string | null
  vacancies: number
  applications: number
  selectedApplications: number
  hiredApplications: number
  completedApplications: number
  views?: number | null
  viewToApplicationRate?: number | null
  hiringRate: number
}
export interface JobPostingPerformanceData {
  period: { fromDate: string; toDate: string }
  generatedAtUtc: string
  viewTrackingAvailable: boolean
  views?: number | null
  viewToApplicationRate?: number | null
  totalJobs: number
  expiredJobs: number
  applications: number
  selectedApplications: number
  hiredApplications: number
  completedApplications: number
  hiringRate: number
  activity?: {
    date: string
    applications: number
    hiredApplications: number
    views?: number | null
  }[] | null
  weeklyActivity?: {
    date: string
    applications: number
    hiredApplications: number
    views?: number | null
  }[] | null
  jobs: Page<JobPostingPerformanceItem>
}
export interface SystemLogDetail extends SystemLog {
  source: string | null
  requestMethod: string | null
  requestPath: string | null
  durationMilliseconds: number | null
  detailsJson: string | null
}
export interface LogReport {
  fromDate: string
  toDate: string
  timeZone: string
  generatedAtUtc: string
  totalEvents: number
  failedLogins: number
  errorEvents: number
  securityEvents: number
  dataChanges: number
  byCategory: { name: string ; count: number }[]
  byLevel: { name: string ; count: number }[]
  topEventTypes: { name: string ; count: number }[]
  dailyTrend: { date: string ; count: number }[]
}
export type PolicyScope = "JOB" | "POST" | "COMMENT" | "REVIEW" | "ALL"
export interface ModerationSummary {
  totalPolicies: number
  activePolicies: number
  actionsLast7Days: number
  actionsPrevious7Days: number
  flaggedContent: number
  pendingContent: number
  highConfidencePending: number
}
export type PolicyAction = "FLAG" | "HIDE" | "PENDING_REVIEW"
export interface PolicyInput {
  ruleName: string
  ruleScope: PolicyScope
  confidenceThreshold: number
  moderationAction: PolicyAction
  isActive: boolean
}
export interface Policy extends PolicyInput {
  id: number
  createdAtUtc: string
  updatedAtUtc: string
}
export interface Backup {
  id: number
  backupName: string
  status: string
  requestedByUserId: string | null
  reason: string | null
  createdAtUtc: string
  startedAtUtc: string | null
  completedAtUtc: string | null
  sizeBytes: number | null
  sha256: string | null
  errorMessage: string | null
  attemptCount: number
}
export interface Restore {
  id: number
  backupId: number
  backupName: string | null
  status: string
  requestedByUserId: string | null
  reason: string | null
  requestedAtUtc: string
  startedAtUtc: string | null
  completedAtUtc: string | null
  targetDatabase: string | null
  errorMessage: string | null
}
export interface BackupSummary {
  totalBackups: number
  completedBackups: number
  pendingBackups: number
  hasRunningOperations: boolean
  latestBackup: Backup | null
  latestRestore: Restore | null
  generatedAtUtc: string
}

const get = async <T>(url: string, params?: Params, signal?: AbortSignal) =>
  (
    await apiClient.get<T>(url, {
      params:
        params &&
        Object.fromEntries(
          Object.entries(params).filter(
            ([, value]) => value !== undefined && value !== "",
          ),
        ),
      signal,
    })
  ).data
const userPath = (id: string) => "/users/" + encodeURIComponent(id)

export const adminApi = {
  candidateScoringSettings: (signal?: AbortSignal) =>
    get<CandidateScoringSettings>("/admin/candidate-scoring-settings", undefined, signal),
  updateCandidateScoringSettings: async (settings: CandidateScoringSettings) =>
    (await apiClient.put<CandidateScoringSettings>("/admin/candidate-scoring-settings", settings)).data,
  adminReport: (params: Params, signal?: AbortSignal) =>
    get<AdminReportData>("/admin/reports", params, signal),
  dashboard: (params: Params, signal?: AbortSignal) =>
    get<DashboardData>("/dashboards/system-admin", params, signal),
  managerDashboard: (params: Params, signal?: AbortSignal) =>
    get<ManagerDashboardData>("/dashboards/manager", params, signal),
  operationalStatistics: (params: Params, signal?: AbortSignal) =>
    get<OperationalStatisticsData>("/analytics/operational-statistics", params, signal),
  operationalStatisticsExport: async (params: Params, signal?: AbortSignal) =>
    (
      await apiClient.get("/analytics/operational-statistics/export", {
        params: Object.fromEntries(
          Object.entries(params).filter(([, value]) => value !== undefined && value !== ""),
        ),
        responseType: "blob",
        signal,
      })
    ).data as Blob,
  jobPostingPerformance: (params: Params, signal?: AbortSignal) =>
    get<JobPostingPerformanceData>("/analytics/job-posting-performance", params, signal),
  jobPostingPerformanceExport: async (params: Params, signal?: AbortSignal) =>
    (
      await apiClient.get("/analytics/job-posting-performance/export", {
        params: Object.fromEntries(
          Object.entries(params).filter(([, value]) => value !== undefined && value !== ""),
        ),
        responseType: "blob",
        signal,
      })
    ).data as Blob,
  users: (params: Params, signal?: AbortSignal) =>
    get<Page<AdminUser>>("/users", params, signal),
  user: (id: string, signal?: AbortSignal) =>
    get<AdminUserDetail>(userPath(id), undefined, signal),
  createUser: async (input: CreateUser) =>
    (await apiClient.post<{ id: string }>("/users", input)).data,
  setUserStatus: (id: string, status: AccountStatus, reason: string) =>
    apiClient.patch(userPath(id) + "/status", { userId: id, status, reason }),
  logs: (params: Params, signal?: AbortSignal) =>
    get<SystemLogPageDto>("/admin/system-logs", params, signal),
  log: (id: number, signal?: AbortSignal) =>
    get<SystemLogDetail>("/admin/system-logs/" + id, undefined, signal),
  logReport: (params: Params, signal?: AbortSignal) =>
    get<LogReport>("/admin/system-reports/system-logs", params, signal),
  policies: (params: Params, signal?: AbortSignal) =>
    get<Page<Policy>>("/admin/ai-moderation-policies", params, signal),
  moderationSummary: (signal?: AbortSignal) =>
    get<ModerationSummary>("/admin/ai-moderation-policies/summary", undefined, signal),
  createPolicy: (input: PolicyInput) =>
    apiClient.post("/admin/ai-moderation-policies", input),
  updatePolicy: (id: number, input: PolicyInput) =>
    apiClient.put("/admin/ai-moderation-policies/" + id, input),
  setPolicyStatus: (id: number, isActive: boolean) =>
    apiClient.patch("/admin/ai-moderation-policies/" + id + "/status", {
      isActive,
    }),
  backups: (params: Params, signal?: AbortSignal) =>
    get<CursorPage<Backup>>("/admin/backups", params, signal),
  backupSummary: (signal?: AbortSignal) =>
    get<BackupSummary>("/admin/backups/summary", undefined, signal),
  backup: (id: number, signal?: AbortSignal) =>
    get<Backup>("/admin/backups/" + id, undefined, signal),
  createBackup: async (backupName: string, reason: string) =>
    (
      await apiClient.post<{ backupId: number ; status: string }>(
        "/admin/backups",
        { backupName, reason },
      )
    ).data,
  restores: (params: Params, signal?: AbortSignal) =>
    get<CursorPage<Restore>>("/admin/restores", params, signal),
  restore: (id: number, signal?: AbortSignal) =>
    get<Restore>("/admin/restores/" + id, undefined, signal),
  createRestore: async (backupId: number, reason: string, applyToPrimary: boolean = false) =>
    (
      await apiClient.post<{
        restoreId: number
        targetDatabase: string
        status: string
      }>("/admin/restores", { backupId, reason, applyToPrimary })
    ).data,
}
