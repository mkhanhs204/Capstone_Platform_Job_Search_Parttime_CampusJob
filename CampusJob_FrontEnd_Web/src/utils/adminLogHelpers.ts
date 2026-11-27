export interface EventTypeInfo {
  code: string
  name: string
  category:
    | "Xác thực"
    | "Hệ thống"
    | "Sao lưu"
    | "Kiểm duyệt"
    | "Ứng tuyển"
    | "Thanh toán"
    | "Bảo mật"
  description: string
}

/**
 * Danh mục mã sự kiện đồng bộ trực tiếp với các producer ghi vào bảng `system_logs` ở Backend.
 */
export const SYSTEM_EVENT_TYPES: EventTypeInfo[] = [
  // 1. Xác thực & Tài khoản
  { code: "LOGIN_SUCCESS", name: "Đăng nhập thành công", category: "Xác thực", description: "Người dùng đăng nhập thành công bằng email/mật khẩu hoặc tài khoản Google" },
  { code: "LOGIN_FAILED", name: "Đăng nhập thất bại", category: "Xác thực", description: "Nhập sai email hoặc mật khẩu" },
  { code: "LOGIN_REJECTED", name: "Đăng nhập bị từ chối", category: "Xác thực", description: "Tài khoản bị khóa, tạm ngưng hoặc chưa được kích hoạt" },
  { code: "USER_LOGOUT", name: "Đăng xuất", category: "Xác thực", description: "Người dùng chủ động đăng xuất khỏi phiên làm việc hiện tại" },
  { code: "TOKEN_REFRESHED", name: "Làm mới phiên", category: "Xác thực", description: "Gia hạn phiên đăng nhập thành công bằng mã làm mới phiên" },
  { code: "EMAIL_VERIFIED", name: "Xác thực email", category: "Xác thực", description: "Xác minh địa chỉ email thành công thông qua mã OTP" },
  { code: "PASSWORD_CHANGED", name: "Đổi mật khẩu", category: "Xác thực", description: "Người dùng thay đổi mật khẩu tài khoản thành công" },
  { code: "PASSWORD_RESET", name: "Đặt lại mật khẩu", category: "Xác thực", description: "Khôi phục hoặc đặt lại mật khẩu mới qua liên kết hoặc mã OTP" },
  { code: "USER_CREATED", name: "Tạo tài khoản", category: "Xác thực", description: "Tài khoản người dùng mới được khởi tạo trên hệ thống" },
  { code: "USER_DELETED", name: "Xóa tài khoản", category: "Xác thực", description: "Tài khoản người dùng bị xóa khỏi hệ thống" },
  { code: "USER_ROLE_CHANGED", name: "Thay đổi vai trò", category: "Xác thực", description: "Phân quyền quản trị hoặc thay đổi vai trò tài khoản (Quản trị viên, Quản lý, Nhà tuyển dụng, Sinh viên)" },
  { code: "ACCOUNT_STATUS_CHANGED", name: "Đổi trạng thái tài khoản", category: "Xác thực", description: "Kích hoạt, tạm khóa, chặn hoặc vô hiệu hóa tài khoản người dùng" },

  // 2. Hệ thống & Tác vụ nền
  { code: "SYSTEM_ERROR", name: "Lỗi hệ thống", category: "Hệ thống", description: "Lỗi máy chủ (HTTP 500) hoặc ngoại lệ hệ thống chưa được xử lý" },
  { code: "WORKER_STARTED", name: "Khởi động tiến trình nền", category: "Hệ thống", description: "Tiến trình chạy nền (Kiểm duyệt AI, Gửi thông báo, Sàng lọc ứng viên) được khởi động" },
  { code: "JOB_STARTED", name: "Bắt đầu tác vụ nền", category: "Hệ thống", description: "Tác vụ nền bắt đầu chu kỳ quét và xử lý nghiệp vụ" },
  { code: "JOB_COMPLETED", name: "Hoàn tất tác vụ nền", category: "Hệ thống", description: "Tác vụ nền hoàn tất chu kỳ xử lý dữ liệu" },
  { code: "JOB_FAILED", name: "Tác vụ nền gặp lỗi", category: "Hệ thống", description: "Phát sinh lỗi trong quá trình thực thi tác vụ nền" },
  { code: "JOB_CANCELLED", name: "Tác vụ nền bị hủy", category: "Hệ thống", description: "Tác vụ nền dừng theo yêu cầu của hệ thống" },
  { code: "EXTERNAL_SERVICE_FAILED", name: "Lỗi dịch vụ bên ngoài", category: "Hệ thống", description: "Kết nối dịch vụ tích hợp bên thứ ba thất bại (Gemini AI, Resend, TrackAsia)" },
  { code: "UNVERIFIED_ACCOUNTS_PRUNED", name: "Dọn tài khoản chưa kích hoạt", category: "Hệ thống", description: "Hệ thống tự động xóa định kỳ các tài khoản quá hạn chưa xác minh email" },

  // 3. Sao lưu & Khôi phục dữ liệu
  { code: "BACKUP_REQUESTED", name: "Yêu cầu sao lưu", category: "Sao lưu", description: "Quản trị viên gửi yêu cầu tạo bản sao lưu cơ sở dữ liệu MySQL" },
  { code: "BACKUP_STARTED", name: "Bắt đầu sao lưu", category: "Sao lưu", description: "Tiến trình sao lưu bắt đầu tạo tệp nén cơ sở dữ liệu (.sql.gz)" },
  { code: "BACKUP_COMPLETED", name: "Sao lưu thành công", category: "Sao lưu", description: "Tệp sao lưu cơ sở dữ liệu đã được tạo và lưu trữ an toàn" },
  { code: "BACKUP_FAILED", name: "Sao lưu thất bại", category: "Sao lưu", description: "Tiến trình sao lưu gặp lỗi kỹ thuật hoặc vượt quá thời gian cho phép" },
  { code: "BACKUP_INTERRUPTED", name: "Sao lưu bị gián đoạn", category: "Sao lưu", description: "Tiến trình sao lưu bị gián đoạn khi dịch vụ khởi động lại hoặc bị hủy" },
  { code: "BACKUP_LEASE_LOST", name: "Sao lưu quá hạn giữ khóa", category: "Sao lưu", description: "Tiến trình sao lưu mất quyền giữ khóa hoặc vượt quá thời gian xử lý" },
  { code: "BACKUP_RECOVERY_FAILED", name: "Phục hồi sao lưu quá hạn", category: "Sao lưu", description: "Các tác vụ sao lưu quá hạn vượt quá số lần thử lại tối đa" },
  { code: "RESTORE_REQUESTED", name: "Yêu cầu khôi phục", category: "Sao lưu", description: "Quản trị viên gửi yêu cầu khôi phục cơ sở dữ liệu từ tệp sao lưu" },
  { code: "RESTORE_STARTED", name: "Bắt đầu khôi phục", category: "Sao lưu", description: "Tiến trình nạp dữ liệu từ bản sao lưu bắt đầu thực thi" },
  { code: "RESTORE_COMPLETED", name: "Khôi phục thành công", category: "Sao lưu", description: "Cơ sở dữ liệu đã được khôi phục nguyên vẹn" },
  { code: "RESTORE_FAILED", name: "Khôi phục thất bại", category: "Sao lưu", description: "Tiến trình khôi phục cơ sở dữ liệu gặp lỗi" },
  { code: "RESTORE_INTERRUPTED", name: "Khôi phục bị gián đoạn", category: "Sao lưu", description: "Tiến trình khôi phục bị gián đoạn giữa chừng" },
  { code: "RESTORE_LEASE_LOST", name: "Khôi phục quá hạn giữ khóa", category: "Sao lưu", description: "Tiến trình khôi phục mất quyền giữ khóa hoặc vượt quá thời gian xử lý" },
  { code: "RESTORE_RECOVERY_FAILED", name: "Phục hồi tác vụ khôi phục quá hạn", category: "Sao lưu", description: "Đánh dấu thất bại cho tác vụ khôi phục đã quá hạn xử lý" },

  // 4. Kiểm duyệt & Báo cáo vi phạm
  { code: "MODERATION_ACTION", name: "Quyết định kiểm duyệt", category: "Kiểm duyệt", description: "Quản trị viên hoặc Quản lý thực hiện duyệt, từ chối hoặc ẩn nội dung" },
  { code: "COMMUNITY_POST_FLAGGED", name: "Bài viết bị gắn cờ", category: "Kiểm duyệt", description: "Bài viết cộng đồng vi phạm quy tắc và bị gắn cờ cảnh báo tự động" },
  { code: "AI_MODERATION_RESULT", name: "Kết quả kiểm duyệt AI", category: "Kiểm duyệt", description: "Hệ thống AI chấm điểm và ghi nhận trạng thái kiểm duyệt nội dung" },
  { code: "AI_MODERATION_FAILED", name: "Lỗi kiểm duyệt AI (Gemini)", category: "Kiểm duyệt", description: "Gemini AI gặp sự cố khi kiểm duyệt tin tuyển dụng hoặc bài viết cộng đồng; nội dung tự động chuyển sang hàng chờ kiểm duyệt của Quản lý" },
  { code: "AI_POLICY_CREATED", name: "Tạo quy tắc kiểm duyệt AI", category: "Kiểm duyệt", description: "Thêm mới quy tắc hoặc ngưỡng kiểm duyệt AI tự động" },
  { code: "AI_POLICY_UPDATED", name: "Cập nhật quy tắc kiểm duyệt AI", category: "Kiểm duyệt", description: "Thay đổi ngưỡng độ tin cậy, phạm vi hoặc hành động kiểm duyệt AI" },
  { code: "AI_POLICY_DELETED", name: "Xóa quy tắc kiểm duyệt AI", category: "Kiểm duyệt", description: "Xóa bỏ một quy tắc kiểm duyệt AI khỏi hệ thống" },
  { code: "REPORT_CREATED", name: "Báo cáo vi phạm mới", category: "Kiểm duyệt", description: "Người dùng gửi báo cáo vi phạm đối với bài viết, tin tuyển dụng hoặc đánh giá" },
  { code: "REPORT_STATUS_CHANGED", name: "Đổi trạng thái báo cáo", category: "Kiểm duyệt", description: "Cập nhật tiến độ xử lý báo cáo vi phạm (Đang xử lý, Đã giải quyết)" },
  { code: "POST_VISIBILITY_CHANGED", name: "Thay đổi hiển thị bài viết", category: "Kiểm duyệt", description: "Ẩn hoặc hiển thị lại bài viết trên diễn đàn cộng đồng" },
  { code: "REVIEW_VISIBILITY_CHANGED", name: "Thay đổi hiển thị đánh giá", category: "Kiểm duyệt", description: "Ẩn hoặc hiển thị lại đánh giá của người dùng" },
  { code: "JOB_MODERATION_CHANGED", name: "Duyệt tin tuyển dụng", category: "Kiểm duyệt", description: "Quản lý duyệt, yêu cầu chỉnh sửa hoặc từ chối tin tuyển dụng" },

  // 5. Ứng tuyển & Ca làm việc (Audit thay đổi DB từ Application & ApplicationStatusHistory)
  { code: "APPLICATION_CREATED", name: "Nộp hồ sơ ứng tuyển", category: "Ứng tuyển", description: "Sinh viên nộp đơn ứng tuyển vào ca làm việc của tin tuyển dụng" },
  { code: "APPLICATION_STATUS_CHANGED", name: "Đổi trạng thái ứng tuyển", category: "Ứng tuyển", description: "Hồ sơ ứng tuyển chuyển trạng thái (chờ duyệt, từ chối, vắng mặt, rút đơn, hoàn tất)" },
  { code: "OFFER_SENT", name: "Gửi lời mời nhận việc", category: "Ứng tuyển", description: "Nhà tuyển dụng gửi lời mời nhận việc kèm thời hạn phản hồi cho ứng viên" },
  { code: "OFFER_CONFIRMED", name: "Xác nhận nhận việc", category: "Ứng tuyển", description: "Ứng viên đồng ý nhận việc và xác nhận ca làm" },
  { code: "SHIFT_ASSIGNMENT_CANCELLED", name: "Hủy phân công do trùng ca", category: "Ứng tuyển", description: "Tự động hủy phân công ca làm do trùng lịch với công việc khác đã nhận" },

  // 6. Thanh toán & Gói dịch vụ
  { code: "PAYMENT_STATUS_CHANGED", name: "Đổi trạng thái thanh toán", category: "Thanh toán", description: "Trạng thái đơn thanh toán chuyển sang Đã thanh toán hoặc Đã hủy" },
  { code: "PAYMENT_EVENT_RECORDED", name: "Ghi nhận sự kiện thanh toán", category: "Thanh toán", description: "Sự kiện thanh toán từ cổng PayOS được lưu vết trong sổ giao dịch" },
  { code: "POSTING_QUOTA_CHANGED", name: "Thay đổi hạn mức đăng tin", category: "Thanh toán", description: "Cộng số lượt đăng tin thường/gấp khi mua gói hoặc trừ khi đăng tin" },
  { code: "PAYMENT_WEBHOOK_URL_VERIFIED", name: "Xác thực địa chỉ Webhook", category: "Thanh toán", description: "Cổng PayOS gửi yêu cầu xác thực đường dẫn nhận thông báo thanh toán" },
  { code: "PAYMENT_WEBHOOK_RECEIVED", name: "Tiếp nhận thông báo thanh toán", category: "Thanh toán", description: "Hệ thống tiếp nhận thông báo giao dịch gửi về từ PayOS" },
  { code: "PAYMENT_WEBHOOK_DUPLICATE", name: "Thông báo thanh toán trùng lặp", category: "Thanh toán", description: "Bỏ qua thông báo giao dịch từ PayOS bị trùng hoặc đã xử lý trước đó" },
  { code: "PAYMENT_WEBHOOK_PROCESSED", name: "Xử lý xong thông báo thanh toán", category: "Thanh toán", description: "Hoàn tất đối soát trạng thái thanh toán và cộng hạn mức đăng tin" },
  { code: "PAYMENT_WEBHOOK_REJECTED", name: "Từ chối thông báo thanh toán", category: "Thanh toán", description: "Chữ ký xác thực từ PayOS không hợp lệ hoặc dữ liệu bị giả mạo" },
  { code: "PAYMENT_WEBHOOK_FAILED", name: "Lỗi xử lý thông báo thanh toán", category: "Thanh toán", description: "Quá trình xử lý giao dịch gặp sự cố và đã tự động hoàn tác dữ liệu" },

  // 7. Bảo mật hệ thống
  { code: "ACCESS_DENIED", name: "Từ chối truy cập", category: "Bảo mật", description: "Yêu cầu bị từ chối do chưa đăng nhập (401) hoặc không đủ quyền truy cập (403)" },
  { code: "RATE_LIMITED", name: "Vượt giới hạn tần suất", category: "Bảo mật", description: "Yêu cầu bị chặn (429) do gửi quá nhiều lượt trong thời gian ngắn" },
  { code: "ANOMALY_SPAM_DETECTED", name: "Phát hiện hành vi gửi tin bất thường", category: "Bảo mật", description: "Hệ thống bảo mật phát hiện hành vi bất thường vượt ngưỡng và tự động tạm khóa tài khoản" },
]

const EVENT_TYPE_MAP = new Map(SYSTEM_EVENT_TYPES.map((item) => [item.code, item]))

export function findEventTypeInfo(code?: string | null): EventTypeInfo | undefined {
  if (!code) return undefined
  return EVENT_TYPE_MAP.get(code.trim().toUpperCase())
}

export type CanonicalLogLevel = "INFORMATION" | "WARNING" | "ERROR" | "CRITICAL"
export type CanonicalLogCategory = "SYSTEM" | "AUTHENTICATION" | "DATA_CHANGE" | "SECURITY"

export interface LogLevelMeta {
  key: CanonicalLogLevel
  code: string
  label: string
  badgeClass: string
  dotClass: string
  rowAccentClass: string
}

const LEVEL_META: Record<CanonicalLogLevel, LogLevelMeta> = {
  INFORMATION: {
    key: "INFORMATION",
    code: "INFO",
    label: "Thông tin",
    badgeClass: "bg-slate-100 text-ink-soft",
    dotClass: "bg-slate-400",
    rowAccentClass: "",
  },
  WARNING: {
    key: "WARNING",
    code: "WARN",
    label: "Cảnh báo",
    badgeClass: "bg-butter text-[#8a6a00]",
    dotClass: "bg-amber-500",
    rowAccentClass: "border-l-[3px] border-l-amber-400",
  },
  ERROR: {
    key: "ERROR",
    code: "ERROR",
    label: "Lỗi",
    badgeClass: "bg-pink/80 text-[#b4235a]",
    dotClass: "bg-[#b4235a]",
    rowAccentClass: "border-l-[3px] border-l-[#e11d48] bg-rose-50/30",
  },
  CRITICAL: {
    key: "CRITICAL",
    code: "CRIT",
    label: "Nghiêm trọng",
    badgeClass: "bg-[#b4235a] text-white",
    dotClass: "bg-white",
    rowAccentClass: "border-l-[3px] border-l-[#9f1239] bg-rose-50/55",
  },
}

/** Chuẩn hóa giá trị `level` dạng số (0..3) hoặc chuỗi từ API sang metadata hiển thị. */
export function normalizeLogLevel(value?: number | string | null): LogLevelMeta {
  if (typeof value === "number") {
    if (value === 1) return LEVEL_META.WARNING
    if (value === 2) return LEVEL_META.ERROR
    if (value === 3) return LEVEL_META.CRITICAL
    return LEVEL_META.INFORMATION
  }
  const normalized = String(value ?? "")
    .trim()
    .toUpperCase()
  if (normalized === "1" || normalized === "WARNING" || normalized === "WARN") return LEVEL_META.WARNING
  if (normalized === "2" || normalized === "ERROR") return LEVEL_META.ERROR
  if (normalized === "3" || normalized === "CRITICAL" || normalized === "CRIT") return LEVEL_META.CRITICAL
  return LEVEL_META.INFORMATION
}

export interface LogCategoryMeta {
  key: CanonicalLogCategory
  label: string
  badgeClass: string
}

const CATEGORY_META: Record<CanonicalLogCategory, LogCategoryMeta> = {
  SYSTEM: {
    key: "SYSTEM",
    label: "Hệ thống",
    badgeClass: "bg-slate-100 text-ink-soft",
  },
  AUTHENTICATION: {
    key: "AUTHENTICATION",
    label: "Xác thực",
    badgeClass: "bg-sky/75 text-brand",
  },
  DATA_CHANGE: {
    key: "DATA_CHANGE",
    label: "Dữ liệu",
    badgeClass: "bg-lilac/80 text-[#5b34c9]",
  },
  SECURITY: {
    key: "SECURITY",
    label: "Bảo mật",
    badgeClass: "bg-butter text-[#8a6a00]",
  },
}

/** Chuẩn hóa giá trị `category` dạng số (0..3) hoặc chuỗi từ API sang metadata hiển thị. */
export function normalizeLogCategory(value?: number | string | null): LogCategoryMeta {
  if (typeof value === "number") {
    if (value === 1) return CATEGORY_META.AUTHENTICATION
    if (value === 2) return CATEGORY_META.DATA_CHANGE
    if (value === 3) return CATEGORY_META.SECURITY
    return CATEGORY_META.SYSTEM
  }
  const normalized = String(value ?? "")
    .trim()
    .toUpperCase()
    .replace(/_/g, "")
  if (normalized === "1" || normalized === "AUTHENTICATION") return CATEGORY_META.AUTHENTICATION
  if (normalized === "2" || normalized === "DATACHANGE") return CATEGORY_META.DATA_CHANGE
  if (normalized === "3" || normalized === "SECURITY") return CATEGORY_META.SECURITY
  return CATEGORY_META.SYSTEM
}

export interface LogDiffRow {
  field: string
  before: string
  after: string
  changed: boolean
}

export interface ParsedLogDetails {
  ipAddress: string | null
  reason: string | null
  errorCode: string | null
  entity: string | null
  targetId: string | null
  operation: string | null
  diffRows: LogDiffRow[]
  exception: {
    type: string
    innerType: string | null
    databaseErrorCode: string | number | null
    providerErrorNumber: string | number | null
    stackTrace: string | null
  } | null
  rawObject: unknown
}

function formatScalarValue(value: unknown): string {
  if (value === undefined) return "—"
  if (value === null) return "null"
  if (typeof value === "string") return value
  if (typeof value === "number" || typeof value === "boolean") return String(value)
  try {
    return JSON.stringify(value)
  } catch {
    return String(value)
  }
}

function isPlainRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value)
}

/** Phân tích `detailsJson` của bản ghi AuditLog để trích xuất IP, lý do, exception và bảng diff Before → After. */
export function parseLogDetails(detailsJson?: string | null): ParsedLogDetails {
  const empty: ParsedLogDetails = {
    ipAddress: null,
    reason: null,
    errorCode: null,
    entity: null,
    targetId: null,
    operation: null,
    diffRows: [],
    exception: null,
    rawObject: detailsJson ?? null,
  }
  if (!detailsJson || !detailsJson.trim()) return empty

  let parsed: unknown
  try {
    parsed = JSON.parse(detailsJson)
  } catch {
    return empty
  }
  if (!isPlainRecord(parsed)) {
    return { ...empty, rawObject: parsed }
  }

  const data = isPlainRecord(parsed.data) ? parsed.data : null
  const before = data && isPlainRecord(data.before) ? data.before : null
  const after = data && isPlainRecord(data.after) ? data.after : null

  const diffRows: LogDiffRow[] = []
  if (before || after) {
    const keys = new Set<string>([
      ...(before ? Object.keys(before) : []),
      ...(after ? Object.keys(after) : []),
    ])
    for (const field of keys) {
      const bVal = before ? before[field] : undefined
      const aVal = after ? after[field] : undefined
      const bText = formatScalarValue(bVal)
      const aText = formatScalarValue(aVal)
      diffRows.push({
        field,
        before: bText,
        after: aText,
        changed: bText !== aText,
      })
    }
  }

  const exceptionType = typeof parsed.exceptionType === "string" ? parsed.exceptionType : null
  const stackTrace = typeof parsed.stackTrace === "string" ? parsed.stackTrace : null
  const exception =
    exceptionType || stackTrace
      ? {
          type: exceptionType || "Exception",
          innerType: typeof parsed.innerExceptionType === "string" ? parsed.innerExceptionType : null,
          databaseErrorCode:
            typeof parsed.databaseErrorCode === "string" || typeof parsed.databaseErrorCode === "number"
              ? parsed.databaseErrorCode
              : null,
          providerErrorNumber:
            typeof parsed.providerErrorNumber === "string" || typeof parsed.providerErrorNumber === "number"
              ? parsed.providerErrorNumber
              : null,
          stackTrace,
        }
      : null

  const reasonCandidate =
    (typeof parsed.reason === "string" && parsed.reason.trim()) ||
    (data && typeof data.reason === "string" && data.reason.trim()) ||
    null

  return {
    ipAddress: typeof parsed.ipAddress === "string" && parsed.ipAddress.trim() ? parsed.ipAddress.trim() : null,
    reason: reasonCandidate,
    errorCode: data && typeof data.errorCode === "string" ? data.errorCode : null,
    entity: data && typeof data.entity === "string" ? data.entity : null,
    targetId: data && data.targetId != null ? String(data.targetId) : null,
    operation: data && typeof data.operation === "string" ? data.operation : null,
    diffRows,
    exception,
    rawObject: parsed,
  }
}

export function httpStatusBadgeClass(statusCode?: number | null): string {
  if (statusCode == null) return "bg-slate-100 text-ink-soft"
  if (statusCode >= 500) return "bg-pink/80 text-[#b4235a]"
  if (statusCode >= 400) return "bg-butter text-[#8a6a00]"
  if (statusCode >= 200 && statusCode < 300) return "bg-mint/75 text-[#12793a]"
  return "bg-sky/75 text-brand"
}
