import { useSyncExternalStore } from "react"
import { getErrorMessage } from "./api/client"
import { navigate } from "./routing"
import {
  authApi,
  mapBackendRoleToFrontend,
  type AuthTokensResultDto,
  savedJobsApi,
  type SavedJobDto,
  schedulesApi,
  type JobSeekerScheduleOverviewDto,
  type AddSpecificBusyDateRequest,
  mapBackendToBusyKeys,
  mapBusyKeysToBackend,
  recruitersApi,
  preferencesApi,
  type JobSeekerPreferencesDto,
  type UpdateJobSeekerPreferencesCommand,
  usersApi,
  normalizeUserRole,
  normalizeUserStatus,
  formatUtcDateVi,
  formatUtcDateTimeVi,
  type UserAccountDto,
  aiModerationPoliciesApi,
  normalizePolicyScope,
  normalizePolicyAction,
  type AIModerationPolicyDto,
  type PolicyModerationAction,
  managerPackagesApi,
  managerTransactionsApi,
  packagesApi,
  notificationsApi,
type NotificationDto,
  reportsApi,
  normalizeReportStatus,
  normalizeReportTargetType,
} from "./api"

export const SLOTS = ["Sáng", "Chiều", "Tối"] as const
export const DAYS = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"] as const

export type AppStatus = "Đã gửi" | "Đã xem hồ sơ" | "Mời phỏng vấn" | "Đã nhận" | "Không phù hợp" | "Đã rút"
export type Application = { jobId: number; status: AppStatus; at: string; cv: string; note: string }
export type Notif = { id: number; title: string; body: string; at: string; read: boolean; href?: string }
export type Exp = { id: number; role: string; org: string; period: string; desc: string }
export type CV = { id: number; name: string; size: string; at: string }

export type PostStatus = "DRAFT" | "OPEN" | "CLOSED"
export type Mod = "PENDING" | "APPROVED" | "CHANGES_REQUESTED" | "REJECTED"
export type Criterion = { id: number; name: string; value: string; required: boolean }
export type Posting = {
  id: number; title: string; cat: string; district: string; address: string; provinceCode?: string; districtCode?: string
  min: number; max: number; unit: "giờ" | "ngày" | "buổi"
  shift: string; days: string; slots: number; urgent: boolean
  desc: string; req: string; status: PostStatus; hidden: boolean; mod: Mod
  created: string; deadline: string; criteria: Criterion[]; modNote?: string
}
export type CandStatus = "PENDING" | "OFFERED" | "ACCEPTED" | "REJECTED" | "COMPLETED" | "NO_SHOW"
export type Candidate = {
  id: number; jobId: number; name: string; school: string; major: string; year: string
  phone: string; email: string; skills: string[]; intro: string; applied: string
  status: CandStatus; seekerJobId?: number; offerAt?: number; review?: { rating: number; comment: string }; cv: string
}
export type Purchase = { order: string; pkg: string; price: number; status: "PENDING" | "PAID" | "CANCELLED" | "FAILED"; at: string }
export type Company = {
  name: string
  address: string
  latitude?: number | null
  longitude?: number | null
  sector: string
  desc: string
  website: string
  contactPhone: string
  contactEmail: string
  hasContactMethod: boolean
  verified: boolean
  employerType?: string | null
  verificationStatus?: string
  verifiedEmployerType?: string | null
  verifiedBadgeLabel?: string | null
  verifiedTaxCode?: string | null
  citizenIdMasked?: string | null
  verifiedFullName?: string | null
  cccdExpiryDate?: string | null
  faceMatchScore?: number | null
  verifiedAtUtc?: string | null
  privacyConsentAtUtc?: string | null
}

export type Pkg = { id: string; name: string; price: number; normal: number; urgent: number; days: number; note: string; popular?: boolean; hidden?: boolean }
const defaultPkgs: Pkg[] = [
  { id: "start", name: "Khởi động", price: 99000, normal: 3, urgent: 0, days: 30, note: "Dành cho cửa hàng tuyển ca lẻ" },
  { id: "boost", name: "Tăng tốc", price: 249000, normal: 10, urgent: 2, days: 60, note: "Phổ biến nhất với quán cà phê và cửa hàng", popular: true },
  { id: "pro", name: "Bứt phá", price: 599000, normal: 30, urgent: 8, days: 90, note: "Cho chuỗi cần tuyển liên tục" },
]



export type ModJob = { key: string; title: string; company: string; cat: string; pay: string; desc: string; req: string; mod: Mod; modNote?: string; created: string }
export type VReport = { id: number; code: string; type: "USER" | "JOB" | "POST" | "COMMENT" | "REVIEW"; target: string; reporter: string; reason: string; detail: string; at: string; status: "PENDING" | "RESOLVED" | "REJECTED" | "IN_REVIEW" | "ACCEPTED"; outcome?: string }
export type Community = { id: number; parent?: number; kind: "POST" | "COMMENT"; author: string; text: string; at: string; reports: number; reasons: string[]; vis: "VISIBLE" | "HIDDEN" | "PENDING_REVIEW"; hideReason?: string }
export type Review = { id: number; reviewer: string; target: string; rating: number; comment: string; at: string; reports: number; hidden: boolean; hideReason?: string }
export type Tx = { order: string; recruiter: string; pkg: string; price: number; status: Purchase["status"]; at: string }
export type Hist = { id: number; at: string; action: string; detail: string }
export type ManagerState = { history: Hist[]; jobs: ModJob[]; reports: VReport[]; community: Community[]; reviews: Review[]; pkgs: Pkg[]; tx: Tx[] }
export type Role = "seeker" | "recruiter" | "admin" | "manager"
export type LoginMethod = "password" | "google"
export type AcctStatus = "PENDING_VERIFICATION" | "ACTIVE" | "SUSPENDED" | "BLOCKED" | "DEACTIVATED"
export type SysUser = { id: string; username: string; name: string; email: string; phone: string; role: "JOBSEEKER" | "RECRUITER" | "MANAGER"; status: AcctStatus; created: string; detail: string; reason?: string }
export type Scope = "JOB" | "POST" | "COMMENT" | "REVIEW" | "ALL"
export type RuleAction = "FLAG" | "HIDE" | "REVIEW" | "PENDING_REVIEW"
export type Rule = {
  id: number
  scope: Scope
  pattern: string
  name?: string
  desc?: string
  threshold?: number
  confidenceThreshold?: number
  action?: RuleAction
  moderationAction?: PolicyModerationAction
  active: boolean
  created: string
}
export type SysLog = { id: number; at: string; actor: string; event: string; type: "USER" | "ADMIN" | "LOGIN" | "DATA" | "ERROR"; detail: string }
export type Backup = { id: number; name: string; status: "CREATING" | "COMPLETED" | "FAILED" | "DELETED"; at: string; size: string }
export type Restore = { id: number; backup: string; status: "RUNNING" | "COMPLETED" | "FAILED"; at: string }
export type AdminState = { users: SysUser[]; rules: Rule[]; logs: SysLog[]; backups: Backup[]; restores: Restore[] }

export type State = {
  manager: ManagerState
  admin: AdminState
  recruiter: { company: Company; companyProfileLoaded: boolean; postings: Posting[]; cands: Candidate[]; quota: { normal: number; urgent: number }; purchases: Purchase[] }
  user: { id?: string; role?: Role; name: string; email: string; phone: string; school: string; major: string; year: string; dateOfBirth?: string; gender?: string; avatarUrl?: string; accountStatus?: string; loginMethod?: LoginMethod } | null
  saved: number[]
  savedItems: SavedJobDto[]
  removedSavedIds: number[]
  savedStatus: "idle" | "loading" | "ready" | "error"
  savedError: string | null
  apps: Application[]
  busy: string[]
  scheduleOverview: JobSeekerScheduleOverviewDto | null
  seekerPreferences: JobSeekerPreferencesDto | null
  prefs: { cats: string[]; districts: string[]; minPay: number; shiftType: string; alert: boolean }
  profile: { intro: string; skills: string[]; exps: Exp[]; cvs: CV[]; defaultCv: number | null }
  profileOwnerId: string | null
  notifs: Notif[]
  unreadNotifs: Notif[]
  unreadNotificationCount: number
  reports: { jobId: number; reason: string; at: string }[]
}

const today = () => new Date().toLocaleDateString("vi-VN")


const crit = (id: number, name: string, value: string, required = false): Criterion => ({ id, name, value, required })
const recruiterSeed: State["recruiter"] = {
  companyProfileLoaded: false,
  company: {
    name: "",
    address: "",
    sector: "F&B",
    desc: "",
    website: "",
    contactPhone: "",
    contactEmail: "",
    hasContactMethod: false,
    verified: false,
    citizenIdMasked: null,
    verifiedFullName: null,
    cccdExpiryDate: null,
    faceMatchScore: null,
    verifiedAtUtc: null,
    privacyConsentAtUtc: null,
  },
  quota: { normal: 5, urgent: 3 },
  postings: [
    { id: 1, title: "Nhân viên phục vụ Part-time", cat: "Phục vụ", district: "Cầu Giấy", address: "25 Trần Thái Tông, Cầu Giấy", min: 25000, max: 30000, unit: "giờ", shift: "Ca tối · 18:00 – 22:00", days: "Thứ 2 – Chủ nhật (4–6 ca/tuần)", slots: 3, urgent: false, desc: "Tiếp đón khách, ghi order bằng máy POS, hỗ trợ pha chế và dọn bàn.", req: "Sinh viên Hà Nội, đúng giờ, làm tối thiểu 4 ca/tuần.", status: "OPEN", hidden: false, mod: "APPROVED", created: "10/02/2026", deadline: "28/02/2026", criteria: [crit(1, "Kinh nghiệm phục vụ", "phục vụ"), crit(2, "Giao tiếp tốt", "giao tiếp", true)] },
    { id: 2, title: "Nhân viên pha chế ca sáng", cat: "Phục vụ", district: "Cầu Giấy", address: "25 Trần Thái Tông, Cầu Giấy", min: 28000, max: 32000, unit: "giờ", shift: "Ca sáng · 07:00 – 11:00", days: "Thứ 2 – Thứ 6", slots: 2, urgent: true, desc: "Pha chế đồ uống theo công thức, giữ quầy bar sạch sẽ.", req: "Ưu tiên có kinh nghiệm pha chế.", status: "OPEN", hidden: false, mod: "APPROVED", created: "12/02/2026", deadline: "25/02/2026", criteria: [crit(3, "Pha chế", "pha chế", true)] },
    { id: 3, title: "Trợ lý vận hành cuối tuần", cat: "Văn phòng", district: "Cầu Giấy", address: "25 Trần Thái Tông, Cầu Giấy", min: 250000, max: 300000, unit: "ngày", shift: "Sáng thứ 7, Chủ nhật", days: "Cuối tuần", slots: 1, urgent: false, desc: "Kiểm kê hàng, hỗ trợ quản lý ca.", req: "Thành thạo Excel cơ bản.", status: "OPEN", hidden: false, mod: "PENDING", created: "15/02/2026", deadline: "05/03/2026", criteria: [crit(4, "Excel", "excel")] },
    { id: 4, title: "Nhân viên thu ngân", cat: "Bán hàng", district: "Cầu Giấy", address: "25 Trần Thái Tông, Cầu Giấy", min: 27000, max: 27000, unit: "giờ", shift: "Ca chiều · 13:00 – 17:00", days: "Thứ 2 – Thứ 6", slots: 1, urgent: false, desc: "", req: "", status: "DRAFT", hidden: false, mod: "PENDING", created: "16/02/2026", deadline: "", criteria: [] },
  ],
  cands: [
    { id: 1, jobId: 1, name: "Lê Thị Hồng Nhung", school: "ĐH Kinh tế Quốc dân", major: "Marketing", year: "2", phone: "0987 112 233", email: "nhung.lth@example.com", skills: ["Giao tiếp", "Phục vụ khách", "Tiếng Anh giao tiếp"], intro: "Từng làm phục vụ quán trà sữa 6 tháng, có thể làm 5 ca tối mỗi tuần.", applied: "14/02/2026", status: "PENDING", cv: "CV_Nhung.pdf" },
    { id: 2, jobId: 1, name: "Phạm Quốc Bảo", school: "ĐH Bách khoa Hà Nội", major: "Công nghệ thông tin", year: "3", phone: "0903 556 781", email: "bao.pq@example.com", skills: ["Làm việc nhóm", "Excel"], intro: "Chưa có kinh nghiệm phục vụ nhưng học nhanh, ở gần quán.", applied: "15/02/2026", status: "PENDING", cv: "CV_Bao.pdf" },
    { id: 3, jobId: 1, name: "Nguyễn Khánh Linh", school: "ĐH Ngoại thương", major: "Kinh tế đối ngoại", year: "1", phone: "0968 441 220", email: "linh.nk@example.com", skills: ["Giao tiếp", "Phục vụ", "Pha chế"], intro: "Đã có kinh nghiệm phục vụ và pha chế cơ bản, làm được cả tuần.", applied: "13/02/2026", status: "ACCEPTED", cv: "CV_Linh.pdf" },
    { id: 4, jobId: 1, name: "Đỗ Minh Tuấn", school: "ĐH Sư phạm Hà Nội", major: "Sư phạm Toán", year: "4", phone: "0912 009 887", email: "tuan.dm@example.com", skills: ["Giao tiếp"], intro: "Muốn làm ca tối để có thu nhập thêm.", applied: "11/02/2026", status: "COMPLETED", cv: "CV_Tuan.pdf", review: undefined },
    { id: 5, jobId: 2, name: "Vũ Thùy Dương", school: "ĐH Hà Nội", major: "Ngôn ngữ Anh", year: "3", phone: "0977 300 412", email: "duong.vt@example.com", skills: ["Pha chế", "Giao tiếp", "Tiếng Anh"], intro: "Đã làm barista 1 năm, thành thạo máy espresso.", applied: "16/02/2026", status: "PENDING", cv: "CV_Duong.pdf" },
    { id: 6, jobId: 2, name: "Trần Anh Khoa", school: "ĐH Công nghiệp Hà Nội", major: "Cơ khí", year: "2", phone: "0932 118 090", email: "khoa.ta@example.com", skills: ["Làm việc nhóm"], intro: "Có thể làm ca sáng từ thứ 2 đến thứ 6.", applied: "16/02/2026", status: "OFFERED", offerAt: Date.now() - 2 * 3600 * 1000, cv: "CV_Khoa.pdf" },
    { id: 7, jobId: 3, name: "Hoàng Gia Hân", school: "ĐH Thương mại", major: "Quản trị kinh doanh", year: "3", phone: "0945 622 710", email: "han.hg@example.com", skills: ["Excel", "Báo cáo", "Giao tiếp"], intro: "Thành thạo Excel, có thể làm cả hai ngày cuối tuần.", applied: "17/02/2026", status: "PENDING", cv: "CV_Han.pdf" },
  ],
  purchases: [
    { order: "CJS-240115-001", pkg: "Khởi động", price: 99000, status: "PAID", at: "15/01/2026" },
    { order: "CJS-240201-014", pkg: "Tăng tốc", price: 249000, status: "PAID", at: "01/02/2026" },
    { order: "CJS-240210-022", pkg: "Tăng tốc", price: 249000, status: "CANCELLED", at: "10/02/2026" },
  ],
}

export function mapUserDtoToSysUser(dto: UserAccountDto): SysUser {
  return {
    id: dto.id,
    username: dto.username,
    name: dto.fullName || dto.username,
    email: dto.email,
    phone: "",
    role: normalizeUserRole(dto.role),
    status: normalizeUserStatus(dto.accountStatus),
    created: formatUtcDateVi(dto.createdAtUtc),
    detail: "",
  }
}


function extractTargetHref(payload: unknown): string | undefined {
  if (!payload) return undefined
  let parsed: any = payload
  if (typeof payload === "string") {
    try {
      parsed = JSON.parse(payload)
    } catch {
      return undefined
    }
  }
  if (!parsed || typeof parsed !== "object") return undefined
  if (typeof parsed.targetUrl === "string" && parsed.targetUrl.trim()) {
    return parsed.targetUrl.trim().replace(/^#\/jobs\/(\d+)$/, "#/job/$1")
  }
  if (typeof parsed.url === "string" && parsed.url.trim()) {
    return parsed.url.trim().replace(/^#\/jobs\/(\d+)$/, "#/job/$1")
  }
  if (parsed.alertMode === "digest" && parsed.minScore != null) {
    const jobIds = Array.isArray(parsed.jobIds) ? parsed.jobIds.join(",") : ""
    return `#/jobs?tab=matching&minScore=${encodeURIComponent(String(parsed.minScore))}${jobIds ? `&alertJobs=${encodeURIComponent(jobIds)}` : ""}`
  }
  if (parsed.jobId != null) {
    return `#/job/${parsed.jobId}`
  }
  return undefined
}

export function mapNotificationDtoToNotif(dto: NotificationDto): Notif {
  return {
    id: dto.id,
    title: dto.title,
    body: dto.content,
    at: formatUtcDateTimeVi(dto.createdAtUtc),
    read: dto.isRead,
    href: extractTargetHref(dto.payload),
  }
}
export function mapPolicyDtoToRule(dto: AIModerationPolicyDto): Rule {
  return {
    id: dto.id,
    scope: normalizePolicyScope(dto.ruleScope),
    pattern: dto.ruleName,
    confidenceThreshold: dto.confidenceThreshold,
    moderationAction: normalizePolicyAction(dto.moderationAction),
    active: dto.isActive,
    created: formatUtcDateVi(dto.createdAtUtc),
  }
}

const adminSeed: AdminState = {
  users: [],
  rules: [],
  logs: [
    { id: 8, at: "17/02/2026 09:12", actor: "admin", event: "Chặn tài khoản", type: "ADMIN", detail: "Tài khoản tuandm chuyển sang BLOCKED. Lý do: gian lận hồ sơ." },
    { id: 7, at: "17/02/2026 08:40", actor: "abccoffee", event: "Đăng nhập thành công", type: "LOGIN", detail: "Đăng nhập từ trình duyệt Chrome, địa chỉ 113.190.x.x." },
    { id: 6, at: "16/02/2026 22:03", actor: "system", event: "Lỗi gửi email", type: "ERROR", detail: "SMTP timeout khi gửi thông báo cho quocbao@example.com. Đã đưa vào hàng chờ gửi lại." },
    { id: 5, at: "16/02/2026 18:20", actor: "bookstore", event: "Tạo tin tuyển dụng", type: "DATA", detail: "Tin “Nhân viên bán sách cuối tuần” được tạo và chờ kiểm duyệt." },
    { id: 4, at: "16/02/2026 11:05", actor: "unknown", event: "Đăng nhập thất bại", type: "LOGIN", detail: "Sai mật khẩu 3 lần liên tiếp cho tài khoản fastship." },
    { id: 3, at: "15/02/2026 20:00", actor: "system", event: "Sao lưu tự động", type: "DATA", detail: "Backup backup_20260215 hoàn tất." },
    { id: 2, at: "15/02/2026 09:30", actor: "admin", event: "Cập nhật quy tắc kiểm duyệt", type: "ADMIN", detail: "Tắt quy tắc #4 (phạm vi REVIEW)." },
    { id: 1, at: "14/02/2026 14:12", actor: "quocbao", event: "Đăng ký tài khoản", type: "USER", detail: "Tài khoản mới ở trạng thái PENDING_VERIFICATION." },
  ],
  backups: [
    { id: 4, name: "backup-2026-10-01-0900", status: "COMPLETED", at: "01/10/2026 09:00", size: "4,82 GB" },
    { id: 3, name: "backup-2026-10-01-0000", status: "COMPLETED", at: "01/10/2026 00:00", size: "4,80 GB" },
    { id: 2, name: "backup-2026-09-30-2100", status: "COMPLETED", at: "30/09/2026 21:00", size: "4,79 GB" },
    { id: 1, name: "backup-2026-09-30-1200", status: "FAILED", at: "30/09/2026 12:00", size: "—" },
  ],
  restores: [
    { id: 2, backup: "backup-2026-09-30-0000", status: "COMPLETED", at: "30/09/2026 14:15" },
    { id: 1, backup: "backup-2026-09-28-0900", status: "COMPLETED", at: "28/09/2026 10:40" },
  ],
}

const managerSeed: ManagerState = {
  history: [],
  pkgs: defaultPkgs,
  jobs: [
    { key: "x1", title: "Nhân viên bán hàng online – nộp phí giữ chỗ", company: "Shop Thời Trang 24h", cat: "Bán hàng", pay: "8.000.000đ/tháng", desc: "Làm tại nhà, thu nhập cao. Ứng viên cần đặt cọc 500.000đ để nhận hàng mẫu.", req: "Không cần kinh nghiệm.", mod: "PENDING", created: "16/02/2026" },
    { key: "x2", title: "Gia sư Toán lớp 9", company: "Trung tâm Sao Mai", cat: "Gia sư", pay: "200.000đ/buổi", desc: "Dạy kèm 2 buổi/tuần tại Thanh Xuân, có giáo trình sẵn.", req: "Sinh viên sư phạm hoặc khối ngành tự nhiên.", mod: "PENDING", created: "17/02/2026" },
    { key: "x3", title: "Phát tờ rơi sự kiện", company: "EventPro Hà Nội", cat: "Sự kiện", pay: "180.000đ/ngày", desc: "Phát tờ rơi tại khu vực Cầu Giấy, 4 giờ/ngày.", req: "Nhanh nhẹn.", mod: "APPROVED", created: "12/02/2026" },
  ],
  reports: [
    { id: 1, code: "VR-0001", type: "JOB", target: "Nhân viên bán hàng online – nộp phí giữ chỗ", reporter: "Phạm Quốc Bảo", reason: "Yêu cầu đặt cọc", detail: "Tin yêu cầu ứng viên chuyển 500.000đ trước khi nhận việc, có dấu hiệu lừa đảo.", at: "16/02/2026", status: "PENDING" },
    { id: 2, code: "VR-0002", type: "USER", target: "fastship (FastShip Express)", reporter: "Lê Thị Hồng Nhung", reason: "Không trả lương đúng hạn", detail: "Đã làm 3 ca nhưng chưa nhận thanh toán sau 2 tuần.", at: "15/02/2026", status: "PENDING" },
    { id: 3, code: "VR-0003", type: "COMMENT", target: "Bình luận của user “nguyenvan99”", reporter: "Hoàng Gia Hân", reason: "Ngôn ngữ xúc phạm", detail: "Bình luận chứa lời lẽ xúc phạm người khác.", at: "14/02/2026", status: "PENDING" },
    { id: 4, code: "VR-0004", type: "REVIEW", target: "Đánh giá của ABC Coffee dành cho Đỗ Minh Tuấn", reporter: "Đỗ Minh Tuấn", reason: "Đánh giá không đúng sự thật", detail: "Nhà tuyển dụng ghi tôi đi trễ nhưng tôi có mặt đúng giờ.", at: "13/02/2026", status: "RESOLVED", outcome: "Từ chối báo cáo: đủ bằng chứng chấm công." },
  ],
  community: [
    { id: 1, kind: "POST", author: "nguyenvan99", text: "Ai muốn kiếm 500k/ngày không? Nhắn mình, không cần kinh nghiệm, đóng phí 200k nhận việc ngay!", at: "17/02/2026", reports: 4, reasons: ["Lừa đảo", "Spam"], vis: "PENDING_REVIEW" },
    { id: 2, kind: "COMMENT", author: "tranthuy", text: "Quán này làm ăn thiếu uy tín, toàn bóc lột sinh viên, chủ quán là đồ vô học.", at: "16/02/2026", reports: 2, reasons: ["Ngôn ngữ xúc phạm"], vis: "PENDING_REVIEW" },
    { id: 3, kind: "POST", author: "minhanh", text: "Chia sẻ kinh nghiệm phỏng vấn part-time quán cà phê: đến sớm 10 phút, mang CMND, hỏi rõ lịch ca.", at: "15/02/2026", reports: 1, reasons: ["Nghi ngờ quảng cáo"], vis: "VISIBLE" },
    { id: 4, kind: "COMMENT", author: "hoang.kd", text: "Link kiếm tiền nhanh: bit.ly/xxxx", at: "12/02/2026", reports: 5, reasons: ["Spam"], vis: "HIDDEN", hideReason: "Chứa đường dẫn spam." },
  ],
  reviews: [
    { id: 1, reviewer: "ABC Coffee", target: "Đỗ Minh Tuấn", rating: 2, comment: "Hay đi trễ và thái độ làm việc chưa tốt.", at: "13/02/2026", reports: 1, hidden: false },
    { id: 2, reviewer: "Nhà sách Tri Thức", target: "Hoàng Gia Hân", rating: 5, comment: "Chăm chỉ, cẩn thận, sẽ mời làm lại.", at: "10/02/2026", reports: 0, hidden: false },
    { id: 3, reviewer: "EventPro Hà Nội", target: "Trần Anh Khoa", rating: 1, comment: "Đồ rác rưởi, đừng thuê thằng này.", at: "08/02/2026", reports: 3, hidden: false },
  ],
  tx: [
    { order: "CJS-240120-004", recruiter: "Nhà sách Tri Thức", pkg: "Khởi động", price: 99000, status: "PAID", at: "20/01/2026" },
    { order: "CJS-240205-009", recruiter: "FastShip Express", pkg: "Bứt phá", price: 599000, status: "PAID", at: "05/02/2026" },
    { order: "CJS-240212-017", recruiter: "EventPro Hà Nội", pkg: "Tăng tốc", price: 249000, status: "FAILED", at: "12/02/2026" },
  ],
}

function emptyProfile(): State["profile"] {
  return { intro: "", skills: [], exps: [], cvs: [], defaultCv: null }
}

function emptyRecruiterState(): State["recruiter"] {
  return {
    company: { ...recruiterSeed.company },
    companyProfileLoaded: false,
    quota: { normal: 0, urgent: 0 },
    postings: [],
    cands: [],
    purchases: [],
  }
}

function emptyAdminState(): AdminState {
  return { users: [], rules: [], logs: [], backups: [], restores: [] }
}

function emptyManagerState(): ManagerState {
  return { history: [], jobs: [], reports: [], community: [], reviews: [], pkgs: [], tx: [] }
}

const initial: State = {
  manager: managerSeed,
  admin: adminSeed,
  recruiter: recruiterSeed,
  user: null,
  saved: [],
  savedItems: [],
  removedSavedIds: [],
  savedStatus: "idle",
  savedError: null,
  apps: [
    { jobId: 9014, status: "Mời phỏng vấn", at: "12/02/2026", cv: "CV_Nguyen_Minh_Anh.pdf", note: "" },
    { jobId: 8992, status: "Đã xem hồ sơ", at: "14/02/2026", cv: "CV_Nguyen_Minh_Anh.pdf", note: "" },
  ],
  busy: [],
  scheduleOverview: null,
  seekerPreferences: null,
  prefs: { cats: ["Phục vụ", "Gia sư"], districts: ["Cầu Giấy"], minPay: 25000, shiftType: "Tất cả", alert: true },
  profile: emptyProfile(),
  profileOwnerId: null,
  notifs: [],
  unreadNotifs: [],
  unreadNotificationCount: 0,
  reports: [],
}

const KEY = "cjs-state-v1"
let state: State = initial
try {
  const raw = localStorage.getItem(KEY)
  if (raw) {
    const parsed = JSON.parse(raw)
    // Clear legacy mock users & mock moderation rules from cached state
    if (Array.isArray(parsed?.admin?.users) && parsed.admin.users.some((u: any) => typeof u?.id === "number")) {
      parsed.admin.users = []
    }
    if (Array.isArray(parsed?.admin?.rules) && parsed.admin.rules.some((r: any) => !r?.moderationAction)) {
      parsed.admin.rules = []
    }
    state = {
      ...initial,
      ...parsed,
      recruiter: { ...initial.recruiter, ...parsed.recruiter, companyProfileLoaded: false },
      savedStatus: "idle",
      savedError: null,
    }
    // Restore only active profile fields from caches written by older versions.
    const cachedProfile = state.profile
    state.profile = {
      intro: cachedProfile?.intro ?? "", skills: cachedProfile?.skills ?? [],
      exps: cachedProfile?.exps ?? [], cvs: cachedProfile?.cvs ?? [],
      defaultCv: cachedProfile?.defaultCv ?? null,
    }
    // Notifications must be reloaded for the authenticated session.
    state.notifs = []
    state.unreadNotifs = []
    state.unreadNotificationCount = 0
    // Old caches did not record ownership, and a missing access token means there is no active session.
    if (!localStorage.getItem("cjs_access_token")) {
      state = { ...state, user: null, profile: emptyProfile(), profileOwnerId: null }
    } else if (!state.user?.id || state.profileOwnerId !== state.user.id) {
      state = { ...state, profile: emptyProfile(), profileOwnerId: state.user?.id ?? null }
    }
  }
} catch {
  /* ignore corrupted storage */
}

const subs = new Set<() => void>()
// Explicit auth sessions are distinct from automatic access-token refreshes.
let authSessionVersion = 0
let savedRequestId = 0
let savedRevision = 0
const savedWrites = new Map<number, symbol>()
let weeklyScheduleSaveSeq = 0
let weeklyScheduleSaveQueue: Promise<void> = Promise.resolve()
let lastConfirmedBusy: string[] | null = null
function invalidateSavedSession() {
  savedRequestId++
  savedRevision++
  savedWrites.clear()
  weeklyScheduleSaveSeq++
  lastConfirmedBusy = null
}
if (typeof window !== "undefined" && typeof window.addEventListener === "function") {
  window.addEventListener("storage", (e: StorageEvent) => {
    if (e.key === "cjs_access_token" && !e.newValue && state.user) {
      update((s) => ({
        ...s,
        user: null,
        saved: [],
        savedItems: [],
        removedSavedIds: [],
      }))
    } else if (e.key === null && state.user) {
      update((s) => ({
        ...s,
        user: null,
        saved: [],
        savedItems: [],
        removedSavedIds: [],
      }))
    }
  })
}
let notificationSession = 0
let notificationRevision = 0
let notificationRequests = new AbortController()
let notificationRefresh: { ownerId: string; session: number; token: string; dirty: boolean; promise: Promise<void> } | null = null

export function update(fn: (s: State) => State) {
  const next = fn(state)
  const ownerId = next.user?.id ?? null
  const accountChanged = ownerId !== (state.user?.id ?? null)
    || next.user?.email !== state.user?.email
    || next.user?.role !== state.user?.role
  if (accountChanged) {
    authSessionVersion++
    invalidateSavedSession()
    notificationSession++
    notificationRevision++
    notificationRequests.abort()
    notificationRequests = new AbortController()
  }
  state = accountChanged || next.profileOwnerId !== ownerId
    ? {
        ...next,
        profile: emptyProfile(),
        profileOwnerId: ownerId,
        recruiter: emptyRecruiterState(),
        admin: emptyAdminState(),
        manager: emptyManagerState(),
        apps: [],
        reports: [],
        saved: [],
        savedItems: [],
        removedSavedIds: [],
        savedStatus: "idle",
        savedError: null,
        scheduleOverview: null,
        seekerPreferences: null,
        busy: [],
        prefs: initial.prefs,
        notifs: [],
        unreadNotifs: [],
        unreadNotificationCount: 0,
      }
    : next
  try {
    localStorage.setItem(KEY, JSON.stringify(state))
  } catch {
    /* storage full or blocked */
  }
  subs.forEach((f) => f())
}

export function useStore(): State {
  return useSyncExternalStore(
    (cb) => {
      subs.add(cb)
      return () => subs.delete(cb)
    },
    () => state,
  )
}

export const actions = {
  getAuthSessionVersion(): number {
    return authSessionVersion
  },
  isCurrentUser(userId: string | undefined): boolean {
    return Boolean(userId && state.user?.id === userId && state.profileOwnerId === userId)
  },
  setAuthSession(tokens: AuthTokensResultDto, loginMethod: LoginMethod = "password") {
    authSessionVersion++
    invalidateSavedSession()
    if (tokens.accessToken) {
      localStorage.setItem("cjs_access_token", tokens.accessToken)
    }
    const u = tokens.user
    const role = mapBackendRoleToFrontend(u.role)
    const demo =
      role === "manager"
        ? { role, name: u.fullName || u.username || "Bùi Khánh Linh", phone: u.phoneNumber || "0988 000 111", school: "", major: "", year: "" }
        : role === "admin"
        ? { role, name: u.fullName || u.username || "Quản trị hệ thống", phone: u.phoneNumber || "", school: "", major: "", year: "" }
        : role === "recruiter"
        ? { role, name: u.fullName || u.username || "Trần Thu Hà", phone: u.phoneNumber || "0243 765 4321", school: "", major: "", year: "" }
        : { role, name: u.fullName || u.username || "", phone: u.phoneNumber || "", school: "", major: "", year: "" }

    update((s) => ({
      ...s,
      removedSavedIds: [],
      savedStatus: "idle",
      savedError: null,
      recruiter: { ...s.recruiter, companyProfileLoaded: false },
      user: {
        ...(s.user?.id === u.id && s.user?.role === role ? s.user : demo),
        id: u.id,
        role,
        name: u.fullName || u.username,
        email: u.email,
        phone: u.phoneNumber || (s.user?.id === u.id ? s.user?.phone : "") || "",
        avatarUrl: u.avatarUrl,
        accountStatus: u.accountStatus,
        loginMethod,
      } as State["user"],
    }))

    actions.fetchNotifications()

    if (role === "seeker") {
      actions.fetchSavedJobs()
      actions.fetchSchedule()
    } else if (role === "recruiter") {
      ractions.fetchCompanyProfile()
      ractions.fetchQuota()
    } else if (role === "manager") {
      mactions.fetchPackages()
      mactions.fetchTransactions()
      mactions.fetchReports()
    } else if (role === "admin") {
      aactions.fetchUsers()
      aactions.fetchModerationPolicies()
    }
  },
  login(email: string, role: Role = "seeker"): string | undefined {
    const acc = state.admin.users.find((u) => u.email.toLowerCase() === email.toLowerCase())
    if (acc && (acc.status === "BLOCKED" || acc.status === "SUSPENDED" || acc.status === "DEACTIVATED")) return acc.status === "DEACTIVATED" ? "Tài khoản đã ngừng hoạt động." : `Tài khoản đang bị ${acc.status === "BLOCKED" ? "chặn" : "tạm khóa"}${acc.reason ? `: ${acc.reason}` : "."} Liên hệ hotro@campusjob.vn để được hỗ trợ.`
    const demo =
      role === "manager"
        ? { role, name: "Bùi Khánh Linh", phone: "0988 000 111", school: "", major: "", year: "" }
        : role === "admin"
        ? { role, name: "Quản trị hệ thống", phone: "", school: "", major: "", year: "" }
        : role === "recruiter"
        ? { role, name: "Trần Thu Hà", phone: "0243 765 4321", school: "", major: "", year: "" }
        : { role, name: "", phone: "", school: "", major: "", year: "" }
    update((s) => ({ ...s, user: { ...(s.user?.role === role ? s.user : demo), role, email } as State["user"] }))
  },
  requestLogout(redirectTo = "/#/home") {
    if (typeof window !== "undefined") {
      window.dispatchEvent(new CustomEvent("cjs-request-logout", { detail: { redirectTo } }))
    }
  },
  async logout(redirectTo = "/#/login") {
    const token = localStorage.getItem("cjs_access_token") ?? undefined
    localStorage.removeItem("cjs_access_token")
    localStorage.removeItem("cjs_user")
    update((s) => ({
      ...s,
      user: null,
      saved: [],
      savedItems: [],
      removedSavedIds: [],
    }))
    if (typeof window !== "undefined") {
      if (window.location?.origin && typeof window.history?.pushState === "function") {
        navigate(redirectTo, true)
      } else {
        window.location.hash = redirectTo.replace(/^\/#/, "#")
      }
    }
    if (token) {
      try {
        await authApi.logout(token)
      } catch {
        // Ignore network errors during logout
      }
    }
  },
  async fetchUserProfile() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      const userId = state.user?.id
      if (!token || !actions.isCurrentUser(userId)) return null
      const p = await authApi.getMyProfile()
      if (!actions.isCurrentUser(userId) || p.id !== userId) return null
      update((s) => ({
        ...s,
        user: s.user
          ? {
              ...s.user,
              name: p.fullName || s.user.name,
              phone: p.phoneNumber || s.user.phone,
              dateOfBirth: p.dateOfBirth ?? s.user.dateOfBirth,
              gender: p.gender ?? s.user.gender,
              avatarUrl: p.avatarUrl ?? s.user.avatarUrl,
            }
          : null,
      }))
      return p
    } catch {
      return null
    }
  },
  async fetchSavedJobs() {
    const owner = state.user?.id
    const session = authSessionVersion
    if (!localStorage.getItem("cjs_access_token") || !actions.isCurrentUser(owner)) return
    // The final writer always refreshes; never publish a snapshot taken during a write.
    if (savedWrites.size > 0) return
    const request = ++savedRequestId
    const revision = savedRevision
    const current = () => session === authSessionVersion && request === savedRequestId
      && revision === savedRevision && savedWrites.size === 0 && actions.isCurrentUser(owner)
      && !!localStorage.getItem("cjs_access_token")
    update(s => ({ ...s, savedStatus: "loading", savedError: null }))
    try {
      const items = new Map<number, SavedJobDto>()
      let page = 1
      while (true) {
        const result = await savedJobsApi.getMySavedJobs(page, 50)
        if (!current()) return
        if (!Array.isArray(result?.items) || (result.hasNextPage && result.items.length === 0))
          throw new Error("Danh sách việc làm đã lưu trả về không hợp lệ. Vui lòng thử lại.")
        const previousSize = items.size
        for (const item of result.items) {
          const id = Number(item.jobId)
          if (!Number.isSafeInteger(id) || id <= 0) throw new Error("Dữ liệu việc làm đã lưu không hợp lệ.")
          items.set(id, item)
        }
        if (!result.hasNextPage) {
          if (Number.isFinite(result.totalCount) && items.size < result.totalCount)
            throw new Error("Chưa tải đủ danh sách việc làm đã lưu. Vui lòng thử lại.")
          break
        }
        if (items.size === previousSize) throw new Error("Danh sách việc làm đã lưu không tiến sang trang tiếp theo.")
        if (result.page != null && result.page !== page) throw new Error("Phân trang việc làm đã lưu không hợp lệ.")
        page++
      }
      if (!current()) return
      const savedItems = [...items.values()]
      const savedIds = savedItems.map(item => Number(item.jobId))
      update(s => ({ ...s, saved: savedIds, savedItems, savedStatus: "ready", savedError: null,
        removedSavedIds: s.removedSavedIds.filter(id => !savedIds.includes(id)),
      }))
    } catch (error) {
      if (!current()) return
      update(s => ({ ...s, savedStatus: "error", savedError: getErrorMessage(error) || "Không thể tải danh sách việc làm đã lưu." }))
    }
  },
  async toggleSave(id: number, forceCurrentSavedState?: boolean) {
    const owner = state.user?.id
    const session = authSessionVersion
    if (!Number.isSafeInteger(id) || id <= 0 || !localStorage.getItem("cjs_access_token")
      || !actions.isCurrentUser(owner) || savedWrites.has(id)) return
    const operation = Symbol()
    savedWrites.set(id, operation)
    savedRevision++
    savedRequestId++
    const current = () => session === authSessionVersion && savedWrites.get(id) === operation
      && actions.isCurrentUser(owner) && !!localStorage.getItem("cjs_access_token")
    const wasSaved = forceCurrentSavedState ?? (state.saved.includes(id) && !state.removedSavedIds.includes(id))
    const previousItem = state.savedItems.find(item => Number(item.jobId) === id)
    const wasRemoved = state.removedSavedIds.includes(id)
    update(s => ({ ...s,
      saved: wasSaved ? s.saved.filter(x => x !== id) : [...new Set([id, ...s.saved])],
      savedItems: wasSaved ? s.savedItems.filter(item => Number(item.jobId) !== id) : s.savedItems,
      removedSavedIds: wasSaved ? [...new Set([...s.removedSavedIds, id])] : s.removedSavedIds.filter(x => x !== id),
      savedStatus: "loading", savedError: null,
    }))
    let writeError: string | null = null
    try {
      if (wasSaved) await savedJobsApi.removeSavedJob(id)
      else await savedJobsApi.saveJob(id)
    } catch (error) {
      if (!current()) return
      writeError = getErrorMessage(error)
      // Roll back only this job; another job's concurrent write must be preserved.
      update(s => ({ ...s,
        saved: wasSaved ? [...new Set([id, ...s.saved])] : s.saved.filter(x => x !== id),
        savedItems: previousItem && !s.savedItems.some(item => Number(item.jobId) === id)
          ? [...s.savedItems, previousItem] : s.savedItems,
        removedSavedIds: wasRemoved ? [...new Set([...s.removedSavedIds, id])] : s.removedSavedIds.filter(x => x !== id),
      }))
    } finally {
      if (current()) {
        savedWrites.delete(id)
        savedRevision++
        savedRequestId++
        if (savedWrites.size === 0) {
          const completionRevision = savedRevision
          await actions.fetchSavedJobs()
          if (session === authSessionVersion && completionRevision === savedRevision && actions.isCurrentUser(owner)
            && writeError && state.savedStatus === "ready")
            update(s => ({ ...s, savedStatus: "error", savedError: writeError }))
        }
      }
    }
  },
  async fetchSchedule() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      const userId = state.user?.id
      if (!token || !actions.isCurrentUser(userId)) return null
      const overview = await schedulesApi.getMySchedule()
      if (!actions.isCurrentUser(userId)) return null
      const busyKeys = mapBackendToBusyKeys(overview)
      lastConfirmedBusy = busyKeys
      update((s) => ({
        ...s,
        scheduleOverview: overview,
        busy: busyKeys,
      }))
      return overview
    } catch {
      return null
    }
  },
  async fetchPreferences() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      const userId = state.user?.id
      if (!token || !actions.isCurrentUser(userId)) return null
      const prefs = await preferencesApi.getMyPreferences()
      if (!actions.isCurrentUser(userId)) return null
      update((s) => ({
        ...s,
        seekerPreferences: prefs,
        prefs: {
          ...s.prefs,
          cats: prefs.preferredCategories.map((c) => c.categoryName),
          minPay: Number(prefs.expectedSalaryMin ?? 0),
        },
      }))
      return prefs
    } catch {
      return null
    }
  },
  async updatePreferences(cmd: UpdateJobSeekerPreferencesCommand) {
    const token = localStorage.getItem("cjs_access_token")
    const userId = state.user?.id
    if (!token || !actions.isCurrentUser(userId)) return null
    const updated = await preferencesApi.updateMyPreferences(cmd)
    if (!actions.isCurrentUser(userId)) return null
    update((s) => ({
      ...s,
      seekerPreferences: updated,
      prefs: {
        ...s.prefs,
        cats: updated.preferredCategories.map((c) => c.categoryName),
        minPay: Number(updated.expectedSalaryMin ?? 0),
      },
    }))
    return updated
  },
  toggleBusy: (k: string): Promise<void> => {
    const nextBusy = state.busy.includes(k) ? state.busy.filter((x) => x !== k) : [...state.busy, k]
    return actions.setBusy(nextBusy)
  },
  clearBusy: (): Promise<void> => {
    return actions.setBusy([])
  },
  setBusy: (busy: string[]): Promise<void> => {
    if (lastConfirmedBusy === null) {
      lastConfirmedBusy = [...state.busy]
    }
    const nextBusy = [...busy]
    update((s) => ({ ...s, busy: nextBusy }))
    return actions.syncWeeklySchedule(nextBusy)
  },
  syncWeeklySchedule(busyKeys?: string[]): Promise<void> {
    const token = localStorage.getItem("cjs_access_token")
    const userId = state.user?.id
    const session = authSessionVersion
    if (!token || !actions.isCurrentUser(userId)) {
      return Promise.reject(new Error("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại."))
    }

    const keys = [...(busyKeys ?? state.busy)]
    const seq = ++weeklyScheduleSaveSeq

    const runSave = async () => {
      // Nếu đã có thao tác lưu mới hơn xếp hàng phía sau, bỏ qua lần ghi cũ để tránh race condition
      if (seq !== weeklyScheduleSaveSeq) return
      if (session !== authSessionVersion || !actions.isCurrentUser(userId) || !localStorage.getItem("cjs_access_token")) {
        return
      }

      try {
        let slots = state.scheduleOverview?.availableGridSlots ?? []
        if (slots.length === 0) {
          const overview = await schedulesApi.getMySchedule()
          if (seq !== weeklyScheduleSaveSeq || session !== authSessionVersion || !actions.isCurrentUser(userId)) {
            return
          }
          slots = overview.availableGridSlots ?? []
          update((s) => ({ ...s, scheduleOverview: overview }))
        }

        const cmd = mapBusyKeysToBackend(keys, slots)
        await schedulesApi.updateWeeklySchedule(cmd)

        if (session === authSessionVersion && actions.isCurrentUser(userId)) {
          lastConfirmedBusy = keys
        }
      } catch (err) {
        // Chỉ rollback nếu không có yêu cầu lưu mới hơn và vẫn thuộc cùng phiên người dùng
        if (seq === weeklyScheduleSaveSeq && session === authSessionVersion && actions.isCurrentUser(userId)) {
          if (lastConfirmedBusy !== null) {
            const rollbackBusy = [...lastConfirmedBusy]
            update((s) => ({ ...s, busy: rollbackBusy }))
          }
        }
        throw err
      }
    }

    const task = weeklyScheduleSaveQueue.then(runSave, runSave)
    weeklyScheduleSaveQueue = task.catch(() => {})
    return task
  },
  async addSpecificBusyDate(req: AddSpecificBusyDateRequest) {
    const item = await schedulesApi.addSpecificBusyDate(req)
    update((s) => ({
      ...s,
      scheduleOverview: s.scheduleOverview
        ? {
            ...s.scheduleOverview,
            specificBusyDates: [item, ...s.scheduleOverview.specificBusyDates],
          }
        : null,
    }))
    return item
  },
  async deleteSpecificBusyDate(id: number) {
    await schedulesApi.deleteSpecificBusyDate(id)
    update((s) => ({
      ...s,
      scheduleOverview: s.scheduleOverview
        ? {
            ...s.scheduleOverview,
            specificBusyDates: s.scheduleOverview.specificBusyDates.filter((x) => x.id !== id),
          }
        : null,
    }))
  },
  apply(jobId: number, cv: string, note: string, title: string) {
    update((s) => ({
      ...s,
      apps: [{ jobId, status: "Đã gửi", at: today(), cv, note }, ...s.apps.filter((a) => a.jobId !== jobId)],
      recruiter: jobId === 9021 && s.user && !s.recruiter.cands.some((c) => c.seekerJobId === jobId)
        ? { ...s.recruiter, cands: [{ id: Math.max(0, ...s.recruiter.cands.map((c) => c.id)) + 1, jobId: 1, seekerJobId: jobId, name: s.user.name, school: s.user.school, major: s.user.major, year: s.user.year, phone: s.user.phone, email: s.user.email, skills: s.profile.skills ?? [], intro: note || "Ứng viên ứng tuyển qua CampusJob.", applied: today(), status: "PENDING" as const, cv }, ...s.recruiter.cands] }
        : s.recruiter,
      notifs: [{ id: Date.now(), title: "Đã gửi hồ sơ ứng tuyển", body: `Hồ sơ của bạn cho vị trí ${title} đã được gửi tới nhà tuyển dụng.`, at: formatUtcDateTimeVi(new Date().toISOString()), read: false, href: "#/applications" }, ...s.notifs],
    }))
  },
  withdraw: (jobId: number) => update((s) => ({ ...s, apps: s.apps.map((a) => (a.jobId === jobId ? { ...a, status: "Đã rút" } : a)) })),
  prefs: (p: Partial<State["prefs"]>) => update((s) => ({ ...s, prefs: { ...s.prefs, ...p } })),
  profile: (p: Partial<State["profile"]>, ownerId: string | undefined = state.user?.id) => {
    if (!actions.isCurrentUser(ownerId)) return
    update((s) => ({ ...s, profile: { ...s.profile, ...p } }))
  },
  account: (u: Partial<NonNullable<State["user"]>>) => update((s) => ({ ...s, user: s.user && { ...s.user, ...u } })),
  addRealtimeNotification(item: { id?: number | string; title: string; body: string; href?: string; timestamp?: string }, ownerId?: string) {
    const id = Number(item.id)
    if (!actions.isCurrentUser(ownerId) || !localStorage.getItem("cjs_access_token") || !Number.isSafeInteger(id) || id <= 0) return
    const sentAt = formatUtcDateTimeVi(item.timestamp || new Date().toISOString())
    update(s => {
      if (s.notifs.some(existing => existing.id === id)) return s
      return { ...s, notifs: [{ id, title: item.title, body: item.body, at: sentAt, read: false, href: item.href }, ...s.notifs],
        unreadNotificationCount: s.unreadNotificationCount + 1 }
    })
  },
  async fetchNotifications(_legacyFilter?: boolean | string) {
    const ownerId = state.user?.id
    const token = localStorage.getItem("cjs_access_token")
    if (!token || !ownerId || !actions.isCurrentUser(ownerId)) return
    const session = notificationSession
    const signal = notificationRequests.signal
    if (notificationRefresh?.ownerId === ownerId && notificationRefresh.session === session && notificationRefresh.token === token) {
      notificationRefresh.dirty = true
      return notificationRefresh.promise
    }
    const refresh = { ownerId, session, token, dirty: false, promise: Promise.resolve() }
    const isCurrent = () => session === notificationSession && actions.isCurrentUser(ownerId)
      && localStorage.getItem("cjs_access_token") === token
    notificationRefresh = refresh
    refresh.promise = (async () => {
      do {
        refresh.dirty = false
        const revision = notificationRevision
        try {
          // Separate pages keep older unread items visible even when the latest 50 are all read.
          const [res, unreadRes, unreadCount] = await Promise.all([
            notificationsApi.getNotifications({ pageNumber: 1, pageSize: 50 }, signal),
            notificationsApi.getNotifications({ isRead: false, pageNumber: 1, pageSize: 50 }, signal),
            notificationsApi.getUnreadCount(signal),
          ])
          if (isCurrent() && !refresh.dirty && revision === notificationRevision) {
            const unique = new Map(res.items.map(dto => [dto.id, mapNotificationDtoToNotif(dto)]))
            const unreadUnique = new Map(unreadRes.items.map(dto => [dto.id, mapNotificationDtoToNotif(dto)]))
            update(s => ({ ...s, notifs: [...unique.values()], unreadNotifs: [...unreadUnique.values()], unreadNotificationCount: unreadCount }))
          }
        } catch {
          // Preserve this session's last confirmed snapshot; polling/focus can retry.
        }
      } while (isCurrent() && refresh.dirty)
    })().finally(() => { if (notificationRefresh === refresh) notificationRefresh = null })
    return refresh.promise
  },
  async read(id: number) {
    const ownerId = state.user?.id
    const session = notificationSession
    const token = localStorage.getItem("cjs_access_token")
    if (!token || !actions.isCurrentUser(ownerId)) return false
    try { await notificationsApi.markAsRead(id, notificationRequests.signal) } catch { return false }
    if (session !== notificationSession || !actions.isCurrentUser(ownerId) || localStorage.getItem("cjs_access_token") !== token) return false
    notificationRevision++
    update(s => ({ ...s, notifs: s.notifs.map(n => n.id === id ? { ...n, read: true } : n),
      unreadNotifs: s.unreadNotifs.filter(n => n.id !== id),
      unreadNotificationCount: Math.max(0, s.unreadNotificationCount - (s.notifs.some(n => n.id === id && !n.read) || s.unreadNotifs.some(n => n.id === id) ? 1 : 0)) }))
    await actions.fetchNotifications()
    return true
  },
  async readAll() {
    const ownerId = state.user?.id
    const session = notificationSession
    const token = localStorage.getItem("cjs_access_token")
    if (!token || !actions.isCurrentUser(ownerId)) return false
    try { await notificationsApi.markAllAsRead(notificationRequests.signal) } catch { return false }
    if (session !== notificationSession || !actions.isCurrentUser(ownerId) || localStorage.getItem("cjs_access_token") !== token) return false
    notificationRevision++
    update(s => ({ ...s, notifs: s.notifs.map(n => ({ ...n, read: true })), unreadNotifs: [], unreadNotificationCount: 0 }))
    await actions.fetchNotifications()
    return true
  },
  report: (jobId: number, reason: string) =>
    update((s) => ({
      ...s,
      reports: [...s.reports, { jobId, reason, at: today() }],
      manager: { ...s.manager, reports: [{ id: s.manager.reports.length + 1, code: `VR-${String(s.manager.reports.length + 1).padStart(4, "0")}`, type: "JOB", target: `Tin tuyển dụng #${jobId}`, reporter: s.user?.name ?? "Sinh viên", reason, detail: `Sinh viên báo cáo tin #${jobId} với lý do: ${reason}.`, at: today(), status: "PENDING" }, ...s.manager.reports] },
    })),
  today,
}

export const roleOf = (u: State["user"]) => u?.role ?? "seeker"
export const OFFER_MS = 12 * 3600 * 1000

const rec = (fn: (r: State["recruiter"]) => State["recruiter"]) => update((s) => ({ ...s, recruiter: fn(s.recruiter) }))

const appOf: Record<CandStatus, AppStatus> = { PENDING: "Đã gửi", OFFERED: "Mời phỏng vấn", ACCEPTED: "Đã nhận", REJECTED: "Không phù hợp", COMPLETED: "Đã nhận", NO_SHOW: "Đã nhận" }

export const ractions = {
  savePosting(p: Posting, publish: boolean): string | null {
    const r = state.recruiter
    const existing = r.postings.find((x) => x.id === p.id)
    const wasOpen = existing?.status === "OPEN"
    if (publish && !wasOpen) {
      if (p.urgent ? r.quota.urgent < 1 : r.quota.normal < 1) return p.urgent ? "Bạn đã hết lượt đăng tin khẩn. Hãy mua thêm gói." : "Bạn đã hết lượt đăng tin thường. Hãy mua thêm gói."
    }
    rec((r) => {
      const next: Posting = { ...p, status: publish ? "OPEN" : existing?.status ?? "DRAFT", mod: publish && !wasOpen ? "PENDING" : p.mod }
      const postings = existing ? r.postings.map((x) => (x.id === p.id ? next : x)) : [next, ...r.postings]
      const quota = publish && !wasOpen ? { ...r.quota, [p.urgent ? "urgent" : "normal"]: r.quota[p.urgent ? "urgent" : "normal"] - 1 } : r.quota
      return { ...r, postings, quota }
    })
    return null
  },
  hide: (id: number) => rec((r) => ({ ...r, postings: r.postings.map((p) => (p.id === id ? { ...p, hidden: !p.hidden } : p)) })),
  close: (id: number) => rec((r) => ({ ...r, postings: r.postings.map((p) => (p.id === id ? { ...p, status: "CLOSED" } : p)) })),
  cand(id: number, patch: Partial<Candidate>) {
    const c = state.recruiter.cands.find((x) => x.id === id)
    update((s) => ({
      ...s,
      recruiter: { ...s.recruiter, cands: s.recruiter.cands.map((x) => (x.id === id ? { ...x, ...patch } : x)) },
      apps: c?.seekerJobId && patch.status ? s.apps.map((a) => (a.jobId === c.seekerJobId ? { ...a, status: appOf[patch.status!] } : a)) : s.apps,
      notifs: c?.seekerJobId && patch.status && patch.status !== "PENDING" ? [{ id: Date.now(), title: "Cập nhật hồ sơ ứng tuyển", body: `Trạng thái hồ sơ của bạn: ${appOf[patch.status]}.`, at: "Vừa xong", read: false, href: "#/applications" }, ...s.notifs] : s.notifs,
      manager: patch.review && c ? { ...s.manager, reviews: [{ id: Math.max(0, ...s.manager.reviews.map((r) => r.id)) + 1, reviewer: s.recruiter.company.name, target: c.name, rating: patch.review.rating, comment: patch.review.comment, at: today(), reports: 0, hidden: false }, ...s.manager.reviews] } : s.manager,
    }))
  },
  company: (c: Partial<Company>) => rec((r) => ({ ...r, company: { ...r.company, ...c } })),
  async fetchCompanyProfile() {
    const user = state.user
    if (user?.role !== "recruiter" || !user.id || !localStorage.getItem("cjs_access_token")) return
    const sessionVersion = authSessionVersion
    try {
      const dto = await recruitersApi.getMyProfile()
      if (sessionVersion !== authSessionVersion || dto.id !== user.id) return
      rec((r) => ({
        ...r,
        companyProfileLoaded: true,
        company: {
          ...r.company,
          name: dto.companyName ?? "",
          address: dto.companyAddress ?? "",
          latitude: dto.latitude ?? null,
          longitude: dto.longitude ?? null,
          desc: dto.description ?? "",
          website: dto.websiteUrl ?? "",
          contactPhone: dto.contactPhone ?? "",
          contactEmail: dto.contactEmail ?? "",
          hasContactMethod: dto.hasContactMethod ?? Boolean(dto.contactPhone || dto.contactEmail),
          verified: Boolean(dto.isVerified),
          employerType: dto.employerType ?? null,
          verificationStatus: dto.verificationStatus ?? (dto.isVerified ? "VERIFIED" : "UNVERIFIED"),
          verifiedEmployerType: dto.verifiedEmployerType ?? null,
          verifiedBadgeLabel: dto.verifiedBadgeLabel ?? null,
          verifiedTaxCode: dto.verifiedTaxCode ?? null,
          citizenIdMasked: dto.citizenIdMasked ?? null,
          verifiedFullName: dto.verifiedFullName ?? null,
          cccdExpiryDate: dto.cccdExpiryDate ?? null,
          faceMatchScore: dto.faceMatchScore ?? null,
          verifiedAtUtc: dto.verifiedAtUtc ?? null,
          privacyConsentAtUtc: dto.privacyConsentAtUtc ?? null,
        },
      }))
    } catch {
      // Keep local state if API fails
    }
  },
  async fetchQuota() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (!token) return
      const q = await packagesApi.getMyQuota()
      rec((r) => ({
        ...r,
        quota: {
          normal: q.normalPostsRemaining,
          urgent: q.urgentPostsRemaining,
        },
      }))
    } catch {
      // Keep local quota if API fails
    }
  },
  buy(pkgId: string): string {
    const pkg = state.manager.pkgs.find((p) => p.id === pkgId)!
    const order = `CJS-${Date.now().toString().slice(-9)}`
    rec((r) => ({ ...r, purchases: [{ order, pkg: pkg.name, price: pkg.price, status: "PENDING", at: today() }, ...r.purchases] }))
    return order
  },
  settle(order: string, status: Purchase["status"]) {
    rec((r) => {
      const pu = r.purchases.find((x) => x.order === order)
      if (!pu || pu.status !== "PENDING") return r
      const pkg = state.manager.pkgs.find((p) => p.name === pu.pkg)
      const quota = status === "PAID" && pkg ? { normal: r.quota.normal + pkg.normal, urgent: r.quota.urgent + pkg.urgent } : r.quota
      return { ...r, quota, purchases: r.purchases.map((x) => (x.order === order ? { ...x, status } : x)) }
    })
  },
}

const adm = (fn: (a: AdminState) => AdminState) => update((s) => ({ ...s, admin: fn(s.admin) }))
const stamp = () => { const d = new Date(); return `${d.toLocaleDateString("vi-VN")} ${d.toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })}` }
const log = (a: AdminState, event: string, detail: string, type: SysLog["type"] = "ADMIN", actor = "admin"): AdminState => ({ ...a, logs: [{ id: Math.max(0, ...a.logs.map((l) => l.id)) + 1, at: stamp(), actor, event, type, detail }, ...a.logs] })

export const backupName = (d = new Date(), kind = "manual") => `backup-${kind}-${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}-${String(d.getHours()).padStart(2, "0")}${String(d.getMinutes()).padStart(2, "0")}`

export const aactions = {
  async fetchUsers() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (!token) return
      const res = await usersApi.getUsers({ pageNumber: 1, pageSize: 100 })
      const mapped = res.items.map(mapUserDtoToSysUser)
      adm((a) => ({ ...a, users: mapped }))
    } catch {
      // Keep current state if API fails
    }
  },
  async fetchModerationPolicies() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (!token) return
      const res = await aiModerationPoliciesApi.getPolicies({ pageNumber: 1, pageSize: 100 })
      const mapped = res.items.map(mapPolicyDtoToRule)
      adm((a) => ({ ...a, rules: mapped }))
    } catch {
      // Keep current state if API fails
    }
  },
  createUser(u: Omit<SysUser, "id" | "created" | "detail">): string | null {
    const a = state.admin
    if (a.users.some((x) => x.username.toLowerCase() === u.username.toLowerCase())) return "Tên đăng nhập đã tồn tại."
    if (a.users.some((x) => x.email.toLowerCase() === u.email.toLowerCase())) return "Email đã được sử dụng."
    adm((a) => log({ ...a, users: [{ ...u, id: `local_${Date.now()}`, created: new Date().toLocaleDateString("vi-VN"), detail: "Tài khoản do quản trị viên tạo" }, ...a.users] }, "Tạo tài khoản", `Tạo tài khoản ${u.username} (${u.role}).`))
    return null
  },
  editUser(id: string, p: Pick<SysUser, "name" | "phone" | "email" | "role">): string | null {
    const a = state.admin
    if (a.users.some((x) => x.id !== id && x.email.toLowerCase() === p.email.toLowerCase())) return "Email đã được sử dụng."
    adm((a) => log({ ...a, users: a.users.map((x) => (x.id === id ? { ...x, ...p } : x)) }, "Cập nhật tài khoản", `Sửa thông tin tài khoản ${a.users.find((x) => x.id === id)?.username}.`))
    return null
  },
  setStatus(id: string, status: AcctStatus, reason: string) {
    adm((a) => log({ ...a, users: a.users.map((x) => (x.id === id ? { ...x, status, reason } : x)) }, "Đổi trạng thái tài khoản", `${a.users.find((x) => x.id === id)?.username} → ${status}${reason ? `. Lý do: ${reason}` : ""}.`))
  },
  saveRule(r: Omit<Rule, "id" | "created"> & { id?: number }) {
    adm((a) => log({ ...a, rules: r.id ? a.rules.map((x) => (x.id === r.id ? { ...x, ...r, id: x.id } : x)) : [{ ...r, id: Math.max(0, ...a.rules.map((x) => x.id)) + 1, created: new Date().toLocaleDateString("vi-VN") }, ...a.rules] }, r.id ? "Cập nhật quy tắc kiểm duyệt" : "Thêm quy tắc kiểm duyệt", `${r.name ? `${r.name} · ` : ""}Phạm vi ${r.scope}, mẫu “${r.pattern}”.`))
  },
  deleteRule(id: number) {
    adm((a) => log({ ...a, rules: a.rules.filter((x) => x.id !== id) }, "Xóa quy tắc kiểm duyệt", `Xóa quy tắc #${id}.`))
  },
  toggleRule(id: number) {
    adm((a) => { const r = a.rules.find((x) => x.id === id)!; return log({ ...a, rules: a.rules.map((x) => (x.id === id ? { ...x, active: !x.active } : x)) }, "Cập nhật quy tắc kiểm duyệt", `${r.active ? "Tắt" : "Bật"} quy tắc #${id}.`) })
  },
  backup(custom?: string): number {
    const id = Math.max(0, ...state.admin.backups.map((b) => b.id)) + 1
    const name = custom || backupName()
    adm((a) => log({ ...a, backups: [{ id, name, status: "CREATING", at: stamp(), size: "—" }, ...a.backups] }, "Tạo bản sao lưu", `Bắt đầu ${name}.`, "DATA"))
    setTimeout(() => adm((a) => log({ ...a, backups: a.backups.map((b) => (b.id === id ? { ...b, status: "COMPLETED", size: "4,83 GB" } : b)) }, "Sao lưu hoàn tất", `${name} hoàn tất.`, "DATA")), 2500)
    return id
  },
  deleteBackup(id: number) {
    adm((a) => log({ ...a, backups: a.backups.map((b) => (b.id === id ? { ...b, status: "DELETED" } : b)) }, "Xóa bản sao lưu", `Xóa ${a.backups.find((b) => b.id === id)?.name}.`, "DATA"))
  },
  restore(backupId: number) {
    const b = state.admin.backups.find((x) => x.id === backupId)
    if (!b || b.status !== "COMPLETED") return
    const id = Math.max(0, ...state.admin.restores.map((r) => r.id)) + 1
    adm((a) => log({ ...a, restores: [{ id, backup: b.name, status: "RUNNING", at: stamp() }, ...a.restores] }, "Khôi phục dữ liệu", `Bắt đầu khôi phục từ ${b.name}.`, "DATA"))
    setTimeout(() => adm((a) => log({ ...a, restores: a.restores.map((r) => (r.id === id ? { ...r, status: "COMPLETED" } : r)) }, "Khôi phục hoàn tất", `Khôi phục từ ${b.name} thành công.`, "DATA")), 3000)
  },
}

const hist = (m: ManagerState, action: string, detail: string): ManagerState => ({ ...m, history: [{ id: Math.max(0, ...m.history.map((h) => h.id)) + 1, at: stamp(), action, detail }, ...m.history] })
const mgr = (fn: (m: ManagerState) => ManagerState, ev?: [string, string]) =>
  update((s) => ({ ...s, manager: ev ? hist(fn(s.manager), ev[0], ev[1]) : fn(s.manager), admin: ev ? log(s.admin, ev[0], ev[1], "ADMIN", "manager") : s.admin }))

export const mactions = {
  decideJob(key: string, mod: Mod, note: string) {
    const ev: [string, string] = ["Kiểm duyệt tin tuyển dụng", `Tin ${key} → ${mod}${note ? `. Lý do: ${note}` : ""}.`]
    if (key.startsWith("p")) {
      const id = Number(key.slice(1))
      update((s) => ({ ...s, manager: hist(s.manager, ev[0], ev[1]), recruiter: { ...s.recruiter, postings: s.recruiter.postings.map((p) => (p.id === id ? { ...p, mod, modNote: note } : p)) }, admin: log(s.admin, ev[0], ev[1], "ADMIN", "manager") }))
    } else mgr((m) => ({ ...m, jobs: m.jobs.map((j) => (j.key === key ? { ...j, mod, modNote: note } : j)) }), ev)
  },
  handleReport(id: number, accept: boolean, action: string, reason: string) {
    mgr((m) => ({ ...m, reports: m.reports.map((r) => (r.id === id ? { ...r, status: accept ? "RESOLVED" : "REJECTED", outcome: accept ? `${action}. ${reason}` : `Từ chối báo cáo. ${reason}` } : r)) }), ["Xử lý báo cáo vi phạm", `Báo cáo #${id}: ${accept ? action : "từ chối"}.`])
  },
  setVis(id: number, vis: Community["vis"], reason: string) {
    mgr((m) => ({ ...m, community: m.community.map((c) => (c.id === id ? { ...c, vis, hideReason: vis === "HIDDEN" ? reason : undefined } : c)) }), ["Kiểm duyệt cộng đồng", `Nội dung #${id} → ${vis}.`])
  },
  setReview(id: number, hidden: boolean, reason: string) {
    mgr((m) => ({ ...m, reviews: m.reviews.map((r) => (r.id === id ? { ...r, hidden, hideReason: hidden ? reason : undefined } : r)) }), ["Kiểm duyệt đánh giá", `Đánh giá #${id} ${hidden ? "bị ẩn" : "được hiện lại"}.`])
  },
  setUser(id: string, status: AcctStatus, reason: string) {
    update((s) => ({ ...s, manager: hist(s.manager, "Đổi trạng thái tài khoản", `${s.admin.users.find((x) => x.id === id)?.username} → ${status}. ${reason}`), admin: log({ ...s.admin, users: s.admin.users.map((x) => (x.id === id ? { ...x, status, reason } : x)) }, "Quản lý đổi trạng thái tài khoản", `${s.admin.users.find((x) => x.id === id)?.username} → ${status}. Lý do: ${reason}.`, "ADMIN", "manager") }))
  },
  async fetchTransactions() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (!token) return
      const res = await managerTransactionsApi.getTransactions({ pageNumber: 1, pageSize: 50 })
      mgr((m) => ({
        ...m,
        tx: res.transactions.items.map((t) => ({
          order: t.orderCode ? `#${t.orderCode}` : `TX-${t.purchaseId}`,
          recruiter: t.companyName && t.companyName !== "string" ? t.companyName : (t.recruiterId ? `NTD #${t.recruiterId.slice(0, 8)}` : "Nhà tuyển dụng"),
          pkg: t.packageName || "Gói dịch vụ",
          price: t.pricePaid,
          status: (t.status as Purchase["status"]) || "PENDING",
          at: formatUtcDateVi(t.purchasedAtUtc),
        })),
      }))
    } catch {
      // Keep local tx if API fails
    }
  },
  async fetchPackages() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (!token) return
      const list = await managerPackagesApi.getPackages()
      mgr((m) => ({
        ...m,
        pkgs: list.map((p) => ({
          id: String(p.id),
          name: p.name,
          price: p.price,
          normal: p.normalPostLimit ?? 0,
          urgent: p.urgentPostLimit ?? 0,
          days: 30,
          note: "",
          hidden: !p.isActive,
        })),
      }))
    } catch {
      // Keep local packages if API fails
    }
  },
  savePkg(p: Omit<Pkg, "id"> & { id?: string }) {
    mgr((m) => ({ ...m, pkgs: p.id ? m.pkgs.map((x) => (x.id === p.id ? { ...x, ...p, id: x.id } : x)) : [...m.pkgs, { ...p, id: `p${Date.now()}` }] }), [p.id ? "Cập nhật gói đăng tin" : "Tạo gói đăng tin", p.name])
  },
  hidePkg: (id: string) => mgr((m) => ({ ...m, pkgs: m.pkgs.map((x) => (x.id === id ? { ...x, hidden: !x.hidden } : x)) }), ["Ẩn/hiện gói đăng tin", id]),
  deletePkg: (id: string) => mgr((m) => ({ ...m, pkgs: m.pkgs.filter((x) => x.id !== id) }), ["Xóa gói đăng tin", id]),
  async fetchReports() {
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (!token) return
      const res = await reportsApi.getReports({ limit: 50 })
      const mapped: VReport[] = (res.items || []).map((r) => {
        const type = normalizeReportTargetType(r.targetType) as VReport["type"]
        const status = normalizeReportStatus(r.status)
        return {
          id: r.id,
          code: "VR-" + String(r.id).padStart(4, "0"),
          type,
          target: r.targetTitle || (type + " #" + r.targetId),
          reporter: r.reporterName
            ? (r.reporterName + (r.reporterEmail ? " (" + r.reporterEmail + ")" : ""))
            : (r.reporterEmail || r.reporterId),
          reason: r.reason,
          detail: r.reason,
          at: formatUtcDateVi(r.createdAtUtc),
          status,
        }
      })
      mgr((m) => ({
        ...m,
        reports: mapped,
      }))
      return mapped
    } catch {
      // Keep local reports if API fails
    }
  },
}

const wordsOf = (scope: Scope[]) => state.admin.rules.filter((r) => r.active && scope.includes(r.scope)).flatMap((r) => r.pattern.split("|").map((w) => w.trim()).filter(Boolean))

export const cactions = {
  add(text: string, parent?: number): boolean {
    const hit = wordsOf(["ALL", parent ? "COMMENT" : "POST"]).some((w) => text.toLowerCase().includes(w.toLowerCase()))
    update((s) => ({ ...s, manager: { ...s.manager, community: [{ id: Math.max(0, ...s.manager.community.map((c) => c.id)) + 1, parent, kind: parent ? "COMMENT" : "POST", author: s.user?.name ?? "Ẩn danh", text, at: today(), reports: 0, reasons: hit ? ["AI phát hiện từ khóa nghi vấn"] : [], vis: hit ? "PENDING_REVIEW" : "VISIBLE" }, ...s.manager.community] } }))
    return hit
  },
  report(id: number, reason: string) {
    update((s) => {
      const c = s.manager.community.find((x) => x.id === id)
      if (!c) return s
      const n = s.manager.reports.length + 1
      return { ...s, manager: { ...s.manager, community: s.manager.community.map((x) => (x.id === id ? { ...x, reports: x.reports + 1, reasons: [...x.reasons, reason], vis: x.vis === "VISIBLE" ? "PENDING_REVIEW" : x.vis } : x)), reports: [{ id: n, code: `VR-${String(n).padStart(4, "0")}`, type: c.kind, target: `${c.kind === "POST" ? "Bài viết" : "Bình luận"} của ${c.author}`, reporter: s.user?.name ?? "Sinh viên", reason, detail: c.text, at: today(), status: "PENDING" }, ...s.manager.reports] } }
    })
  },
}
