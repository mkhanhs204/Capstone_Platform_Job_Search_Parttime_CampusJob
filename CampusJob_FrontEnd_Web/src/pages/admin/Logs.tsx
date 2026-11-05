import { useEffect, useMemo, useRef, useState } from "react"
import { AdminShell } from "../../components/admin"
import SearchClearButton from "../../components/SearchClearButton"
import AdminLogDetailsDrawer from "../../components/AdminLogDetailsDrawer"
import { Card, Toggle, Modal } from "../../components/seeker"
import { Button } from "../../components/ui"
import { validateDateRange } from "./formValidation"
import { adminApi, type Params } from "../../api/admin"
import {
  CursorNav,
  DataState,
  dateRange,
  downloadCsv,
  useAdminQuery,
  vietnamDate,
} from "../../components/adminData"

const categories = ["Hệ thống", "Xác thực", "Thay đổi dữ liệu", "Bảo mật"]
const levels = ["Thông tin", "Cảnh báo", "Lỗi", "Nghiêm trọng"]

export interface EventTypeInfo {
  code: string
  name: string
  category: "Xác thực" | "Hệ thống" | "Sao lưu" | "Kiểm duyệt" | "Bảo mật"
  description: string
}

export const SYSTEM_EVENT_TYPES: EventTypeInfo[] = [
  // Xác thực & Người dùng
  { code: "LOGIN_SUCCESS", name: "Đăng nhập thành công", category: "Xác thực", description: "Người dùng đăng nhập thành công vào hệ thống" },
  { code: "LOGIN_FAILED", name: "Đăng nhập thất bại", category: "Xác thực", description: "Nhập sai email hoặc mật khẩu" },
  { code: "LOGIN_REJECTED", name: "Đăng nhập bị từ chối", category: "Xác thực", description: "Tài khoản bị khóa hoặc chưa được xác thực" },
  { code: "LOGIN_RATE_BLOCKED", name: "Bị chặn do thử quá nhiều", category: "Xác thực", description: "Vượt quá giới hạn số lần đăng nhập sai" },
  { code: "USER_LOGOUT", name: "Đăng xuất", category: "Xác thực", description: "Người dùng chủ động đăng xuất phiên làm việc" },
  { code: "TOKEN_REFRESHED", name: "Làm mới phiên", category: "Xác thực", description: "Cấp phát access token mới qua refresh token" },
  { code: "SESSION_REVOKED", name: "Thu hồi phiên", category: "Xác thực", description: "Hủy bỏ phiên làm việc của người dùng" },
  { code: "EMAIL_VERIFIED", name: "Xác minh Email", category: "Xác thực", description: "Xác thực địa chỉ email thành công qua mã OTP" },
  { code: "USER_CREATED", name: "Đăng ký tài khoản", category: "Xác thực", description: "Tài khoản người dùng mới được tạo thành công" },
  { code: "USER_UPDATED", name: "Cập nhật tài khoản", category: "Xác thực", description: "Thay đổi thông tin hồ sơ tài khoản" },
  { code: "USER_ROLE_CHANGED", name: "Thay đổi vai trò", category: "Xác thực", description: "Phân quyền hoặc đổi vai trò người dùng" },
  { code: "ACCOUNT_STATUS_CHANGED", name: "Đổi trạng thái tài khoản", category: "Xác thực", description: "Khóa, mở khóa hoặc đình chỉ tài khoản" },

  // Hệ thống & Background Worker
  { code: "JOB_STARTED", name: "Tác vụ nền bắt đầu", category: "Hệ thống", description: "Background worker bắt đầu một chu kỳ quét dữ liệu" },
  { code: "JOB_COMPLETED", name: "Tác vụ nền hoàn thành", category: "Hệ thống", description: "Background worker hoàn tất chu kỳ xử lý" },
  { code: "JOB_FAILED", name: "Tác vụ nền gặp lỗi", category: "Hệ thống", description: "Lỗi phát sinh khi thực thi tác vụ nền" },
  { code: "WORKER_STARTED", name: "Khởi động Worker", category: "Hệ thống", description: "Dịch vụ tác vụ nền được khởi động khi chạy app" },
  { code: "SYSTEM_ERROR", name: "Lỗi hệ thống", category: "Hệ thống", description: "Ngoại lệ hoặc lỗi máy chủ (500) không mong muốn" },
  { code: "SYSTEM_WARNING", name: "Cảnh báo hệ thống", category: "Hệ thống", description: "Cảnh báo tài nguyên hoặc tác vụ xử lý bất thường" },
  { code: "SYSTEM_HEALTH_CHECK", name: "Kiểm tra sức khỏe", category: "Hệ thống", description: "Định kỳ kiểm tra trạng thái hoạt động của hệ thống" },
  { code: "SYSTEM_RECOVERED", name: "Hệ thống khôi phục", category: "Hệ thống", description: "Dịch vụ đã hoạt động bình thường trở lại" },
  { code: "EXTERNAL_SERVICE_FAILED", name: "Lỗi dịch vụ bên ngoài", category: "Hệ thống", description: "Lỗi kết nối tích hợp bên thứ ba (AI, SMS, PayOS)" },

  // Sao lưu & Khôi phục
  { code: "BACKUP_REQUESTED", name: "Yêu cầu sao lưu", category: "Sao lưu", description: "Admin gửi yêu cầu sao lưu cơ sở dữ liệu" },
  { code: "BACKUP_STARTED", name: "Bắt đầu sao lưu", category: "Sao lưu", description: "Tiến trình mysqldump tạo bản sao lưu bắt đầu chạy" },
  { code: "BACKUP_COMPLETED", name: "Sao lưu thành công", category: "Sao lưu", description: "Tệp sao lưu .sql.gz đã được tạo và lưu trữ an toàn" },
  { code: "RESTORE_REQUESTED", name: "Yêu cầu khôi phục", category: "Sao lưu", description: "Admin gửi lệnh khôi phục dữ liệu từ bản sao lưu" },
  { code: "RESTORE_STARTED", name: "Bắt đầu khôi phục", category: "Sao lưu", description: "Tiến trình nạp cơ sở dữ liệu từ file sao lưu bắt đầu" },
  { code: "RESTORE_COMPLETED", name: "Khôi phục thành công", category: "Sao lưu", description: "Khôi phục dữ liệu MySQL hoàn tất thành công" },

  // Kiểm duyệt & Chính sách
  { code: "AI_POLICY_CREATED", name: "Tạo chính sách AI", category: "Kiểm duyệt", description: "Thêm luật kiểm duyệt AI tự động mới" },
  { code: "AI_POLICY_UPDATED", name: "Cập nhật chính sách AI", category: "Kiểm duyệt", description: "Thay đổi ngưỡng điểm hoặc hành động kiểm duyệt AI" },
  { code: "AI_POLICY_STATUS_CHANGED", name: "Bật/Tắt chính sách AI", category: "Kiểm duyệt", description: "Kích hoạt hoặc tạm ngưng quy tắc kiểm duyệt AI" },
  { code: "COMMUNITY_POST_FLAGGED", name: "Bài viết bị gắn cờ", category: "Kiểm duyệt", description: "Bài viết cộng đồng vi phạm tiêu chuẩn bị đánh dấu" },
  { code: "POST_VISIBILITY_CHANGED", name: "Thay đổi hiển thị bài viết", category: "Kiểm duyệt", description: "Ẩn hoặc hiển thị lại bài viết cộng đồng" },
  { code: "JOB_UPDATED", name: "Cập nhật tin việc làm", category: "Kiểm duyệt", description: "Thông tin ca làm / tin tuyển dụng được chỉnh sửa" },

  // Bảo mật
  { code: "ACCESS_DENIED", name: "Từ chối truy cập", category: "Bảo mật", description: "Truy cập tài nguyên không đủ quyền (401/403)" },
  { code: "API_RATE_LIMITED", name: "Vượt giới hạn tần suất", category: "Bảo mật", description: "Gửi quá nhiều yêu cầu API trong thời gian ngắn (429)" },
  { code: "SUSPICIOUS_REQUEST", name: "Yêu cầu đáng ngờ", category: "Bảo mật", description: "Phát hiện payload hoặc hành vi truy cập bất thường" },
]

const enumLabel = (value: number | string, labels: string[]) =>
  typeof value === "number" ? (labels[value] ?? String(value)) : value

const levelIndex = (value: number | string): number => {
  if (typeof value === "number") return value
  const upper = String(value).toUpperCase()
  if (upper === "CRITICAL" || value === "Nghiêm trọng") return 3
  if (upper === "ERROR" || value === "Lỗi") return 2
  if (upper === "WARNING" || value === "Cảnh báo") return 1
  const idx = levels.indexOf(String(value))
  return idx >= 0 ? idx : 0
}

const levelBadgeStyle: Record<number, string> = {
  0: "bg-[#EFF6FF] text-[#1D4ED8] border border-[#BFDBFE]",
  1: "bg-[#FEF3C7] text-[#92400E] border border-[#FDE68A]",
  2: "bg-[#FEE2E2] text-[#B91C1C] border border-[#FECACA]",
  3: "bg-[#7F1D1D] text-white border border-[#991B1B]",
}

const categoryDotColor: Record<string, string> = {
  "Hệ thống": "bg-[#2563EB]",
  "Xác thực": "bg-[#0D9488]",
  "Thay đổi dữ liệu": "bg-[#7C3AED]",
  "Bảo mật": "bg-[#D97706]",
}

function splitDateTimeParts(value?: string | null): { time: string; date: string } {
  if (!value) return { time: "—", date: "" }
  const d = new Date(/(?:Z|[+-][0-9]{2}:[0-9]{2})$/i.test(value) ? value : value + "Z")
  if (Number.isNaN(d.getTime())) return { time: "—", date: "" }
  const time = d.toLocaleTimeString("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  })
  const date = d.toLocaleDateString("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh",
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  })
  return { time, date }
}

function isSystemActor(name?: string | null): boolean {
  if (!name) return true
  const lower = name.trim().toLowerCase()
  return (
    lower === "hệ thống" ||
    lower === "system" ||
    lower === "campusjob" ||
    lower === "worker" ||
    lower.includes("worker")
  )
}

function formatActorDisplay(name?: string | null, userId?: string | null): { email: string; isSystem: boolean } {
  if (isSystemActor(name)) {
    return { email: "Hệ thống", isSystem: true }
  }
  const clean = (name || userId || "Hệ thống").trim()
  return { email: clean, isSystem: clean === "Hệ thống" }
}

function CustomFilterDropdown<T extends string>({
  label,
  value,
  options,
  onChange,
}: {
  label: string
  value: T
  options: { value: T; label: string }[]
  onChange: (val: T) => void
}) {
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (ref.current && !ref.current.contains(e.target as Node)) {
        setOpen(false)
      }
    }
    document.addEventListener("mousedown", handleClickOutside)
    return () => document.removeEventListener("mousedown", handleClickOutside)
  }, [])

  const selectedOption = options.find((o) => o.value === value)
  const displayLabel = selectedOption?.label || label

  return (
    <div className="relative" ref={ref}>
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen(!open)}
        className={`inline-flex h-10 items-center justify-between gap-2.5 rounded-lg border bg-white px-3.5 text-sm font-medium transition cursor-pointer ${
          value
            ? "border-[#2563EB] text-[#1D4ED8] bg-[#EFF6FF]/40 shadow-xs ring-2 ring-[#2563EB]/15"
            : open
              ? "border-[#2563EB] text-[#111827] ring-2 ring-[#2563EB]/15"
              : "border-[#E2E8F0] text-[#111827] hover:border-[#CBD5E1] hover:bg-[#F8FAFC]"
        }`}
      >
        <span>{displayLabel}</span>
        <svg
          viewBox="0 0 20 20"
          className={`size-4 shrink-0 text-[#64748B] transition-transform duration-150 ${
            open ? "rotate-180 text-[#2563EB]" : ""
          }`}
          fill="none"
          stroke="currentColor"
          strokeWidth="1.8"
          strokeLinecap="round"
          strokeLinejoin="round"
          aria-hidden="true"
        >
          <path d="m5 7.5 5 5 5-5" />
        </svg>
      </button>

      {open && (
        <div
          role="listbox"
          className="absolute left-0 top-full z-40 mt-1.5 min-w-44 w-max rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xl"
        >
          {options.map((option) => {
            const isSelected = option.value === value
            return (
              <button
                key={option.value}
                type="button"
                role="option"
                aria-selected={isSelected}
                onClick={() => {
                  onChange(option.value)
                  setOpen(false)
                }}
                className={`flex w-full items-center justify-between gap-3 rounded-lg px-3 py-2 text-xs font-medium transition cursor-pointer ${
                  isSelected
                    ? "bg-[#EFF6FF] text-[#1D4ED8] font-semibold"
                    : "text-[#111827] hover:bg-[#F8FAFC]"
                }`}
              >
                <span>{option.label}</span>
                {isSelected && (
                  <svg
                    viewBox="0 0 20 20"
                    className="size-4 shrink-0 text-[#2563EB]"
                    fill="currentColor"
                    aria-hidden="true"
                  >
                    <path
                      fillRule="evenodd"
                      d="M16.704 4.153a.75.75 0 01.143 1.052l-8 10.5a.75.75 0 01-1.127.075l-4.5-4.5a.75.75 0 011.06-1.06l3.894 3.893 7.48-9.817a.75.75 0 011.05-.143z"
                      clipRule="evenodd"
                    />
                  </svg>
                )}
              </button>
            )
          })}
        </div>
      )}
    </div>
  )
}

type SortKey = "time" | "level"
type SortDir = "asc" | "desc"

export default function Logs() {
  const searchInputRef = useRef<HTMLInputElement>(null)
  const eventInputRef = useRef<HTMLInputElement>(null)

  const [draft, setDraft] = useState("")
  const [search, setSearch] = useState("")
  const [category, setCategory] = useState("")
  const [level, setLevel] = useState("")
  const [eventType, setEventType] = useState("")
  const [eventDraft, setEventDraft] = useState("")
  const [fromDate, setFromDate] = useState("")
  const [toDate, setToDate] = useState("")
  const [cursors, setCursors] = useState<(number | undefined)[]>([undefined])
  const [open, setOpen] = useState<number | null>(null)
  const [live, setLive] = useState(false)
  const [sortKey, setSortKey] = useState<SortKey>("time")
  const [sortDir, setSortDir] = useState<SortDir>("desc")
  const [copiedId, setCopiedId] = useState<number | null>(null)
  const [showEventCatalogModal, setShowEventCatalogModal] = useState(false)
  const [catalogSearch, setCatalogSearch] = useState("")
  const [catalogCategory, setCatalogCategory] = useState("ALL")

  const afterId = cursors[cursors.length - 1]
  const dateErrors = validateDateRange({ fromDate, toDate }, "", false)
  const datesValid = Object.keys(dateErrors).length === 0

  const params: Params = {
    search,
    category: category || undefined,
    level: level || undefined,
    eventType,
    afterId,
    limit: 20,
  }

  if (fromDate && datesValid)
    params.fromUtc = new Date(fromDate + "T00:00:00+07:00").toISOString()

  if (toDate && datesValid) {
    const end = new Date(toDate + "T00:00:00+07:00")
    end.setUTCDate(end.getUTCDate() + 1)
    params.toUtc = end.toISOString()
  }

  const query = useAdminQuery(
    (signal) =>
      datesValid
        ? adminApi.logs(params, signal)
        : Promise.reject(new Error("Vui lòng chọn khoảng ngày hợp lệ.")),
    [search, category, level, eventType, fromDate, toDate, afterId],
  )

  useEffect(() => {
    if (!live || cursors.length !== 1) return
    const timer = setInterval(query.reload, 30000)
    return () => clearInterval(timer)
  }, [live, cursors.length, query.reload])

  const sortedItems = useMemo(() => {
    const raw = [...(query.data?.items ?? [])]
    raw.sort((a, b) => {
      let cmp = 0
      if (sortKey === "level") {
        cmp = levelIndex(a.level) - levelIndex(b.level)
      } else {
        const tA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
        const tB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0
        cmp = tA - tB
      }
      if (cmp === 0) {
        cmp = a.id - b.id
      }
      return sortDir === "asc" ? cmp : -cmp
    })
    return raw
  }, [query.data?.items, sortKey, sortDir])

  const toggleSort = (key: SortKey) => {
    if (sortKey === key) {
      setSortDir((prev) => (prev === "asc" ? "desc" : "asc"))
    } else {
      setSortKey(key)
      setSortDir("desc")
    }
  }

  const applyPresetDays = (days: number) => {
    if (days === 0) {
      const today = vietnamDate()
      setFromDate(today)
      setToDate(today)
    } else {
      const r = dateRange(days)
      setFromDate(r.fromDate)
      setToDate(r.toDate)
    }
    setCursors([undefined])
  }

  const clearAllFilters = () => {
    setDraft("")
    setSearch("")
    setEventDraft("")
    setEventType("")
    setCategory("")
    setLevel("")
    setFromDate("")
    setToDate("")
    setCursors([undefined])
  }

  const copyEventCode = async (e: React.MouseEvent, id: number, code: string) => {
    e.stopPropagation()
    try {
      await navigator.clipboard.writeText(code)
      setCopiedId(id)
      setTimeout(() => setCopiedId((curr) => (curr === id ? null : curr)), 1800)
    } catch {
      // ignore
    }
  }

  const selectEventCodeFromCatalog = (code: string) => {
    setEventDraft(code)
    setEventType(code)
    setCursors([undefined])
    setShowEventCatalogModal(false)
  }

  const filteredCatalog = useMemo(() => {
    return SYSTEM_EVENT_TYPES.filter((item) => {
      const matchCategory =
        catalogCategory === "ALL" || item.category === catalogCategory
      const queryText = catalogSearch.trim().toLowerCase()
      const matchSearch =
        !queryText ||
        item.code.toLowerCase().includes(queryText) ||
        item.name.toLowerCase().includes(queryText) ||
        item.description.toLowerCase().includes(queryText)
      return matchCategory && matchSearch
    })
  }, [catalogCategory, catalogSearch])

  const hasFilters = Boolean(
    draft || search || eventDraft || eventType || category || level || fromDate || toDate,
  )

  return (
    <AdminShell
      active="logs"
      title="Nhật ký hệ thống"
      intro="Tra cứu và giám sát chi tiết các sự kiện vận hành, xác thực và bảo mật được hệ thống ghi nhận."
      action={
        <div className="flex flex-wrap items-center gap-3">
          {/* Công tắc tự động làm mới */}
          <div className="flex items-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-medium text-[#64748B]">
            {live && <span className="size-2 rounded-full bg-[#22C55E] animate-pulse" aria-hidden="true" />}
            <span>Tự động làm mới (30s)</span>
            <Toggle on={live} onChange={setLive} label="Tự động làm mới trang đầu mỗi 30 giây" />
          </div>

          <Button
            variant="ghost"
            disabled={query.loading}
            onClick={() => {
              setCursors([undefined])
              query.reload()
            }}
          >
            Làm mới
          </Button>

          {/* Xuất CSV */}
          <button
            type="button"
            disabled={!sortedItems.length}
            onClick={() =>
              downloadCsv("nhat-ky-he-thong-trang-" + cursors.length + ".csv", [
                [
                  "ID",
                  "Thời gian UTC",
                  "Sự kiện",
                  "Danh mục",
                  "Mức độ",
                  "Người thực hiện (Email)",
                  "Nội dung",
                ],
                ...sortedItems.map((log) => [
                  log.id,
                  log.createdAtUtc,
                  log.eventType,
                  enumLabel(log.category, categories),
                  enumLabel(log.level, levels),
                  formatActorDisplay(log.actorDisplayName, log.actorUserId).email,
                  log.message,
                ]),
              ])
            }
            className="inline-flex h-10 items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#111827] transition hover:border-[#CBD5E1] hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
          >
            <svg
              viewBox="0 0 20 20"
              className="size-4 text-[#64748B]"
              fill="none"
              stroke="currentColor"
              strokeWidth="1.8"
              strokeLinecap="round"
              strokeLinejoin="round"
              aria-hidden="true"
            >
              <path d="M10 3v9m0 0-3-3m3 3 3-3M4 14v2a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1v-2" />
            </svg>
            Xuất CSV
          </button>
        </div>
      }
    >
      <Card>
        {/* Bộ lọc 2 hàng đồng bộ, đẹp mắt */}
        <form
          className="space-y-3.5"
          onSubmit={(event) => {
            event.preventDefault()
            setSearch(draft.trim())
            setEventType(eventDraft.trim())
            setCursors([undefined])
          }}
        >
          {/* Hàng 1: Ô tìm kiếm chung + Ô nhập mã sự kiện (có gợi ý datalist & nút tra cứu) + Nút Tìm kiếm */}
          <div className="flex flex-wrap items-center gap-2.5">
            {/* Ô tìm kiếm nội dung / người thực hiện */}
            <div className="relative min-w-64 flex-1">
              <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-[#64748B]">
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <circle cx="11" cy="11" r="7" />
                  <path d="m20 20-3.5-3.5" />
                </svg>
              </span>
              <input
                ref={searchInputRef}
                aria-label="Tìm nhật ký"
                maxLength={255}
                placeholder="Tìm theo nội dung, email người thực hiện, trace ID…"
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-10 pr-10 text-sm text-[#111827] placeholder:text-[#94A3B8] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
              />
              {(draft || search) && (
                <SearchClearButton
                  label="Xóa tìm kiếm nhật ký"
                  onClear={() => {
                    setDraft("")
                    setSearch("")
                    setCursors([undefined])
                    searchInputRef.current?.focus()
                  }}
                />
              )}
            </div>

            {/* Ô nhập mã sự kiện với nút Tra cứu mã & datalist tự động gợi ý */}
            <div className="relative flex w-full sm:w-72 items-center">
              <input
                ref={eventInputRef}
                list="event-codes-datalist"
                aria-label="Mã sự kiện"
                maxLength={100}
                placeholder="Mã sự kiện (VD: LOGIN_SUCCESS)"
                className="h-10 w-full rounded-l-lg border border-r-0 border-[#E2E8F0] bg-white px-3.5 pr-8 font-mono text-xs font-medium text-[#111827] placeholder:font-sans placeholder:text-sm placeholder:text-[#94A3B8] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
                value={eventDraft}
                onChange={(e) => setEventDraft(e.target.value.toUpperCase())}
              />
              <datalist id="event-codes-datalist">
                {SYSTEM_EVENT_TYPES.map((e) => (
                  <option key={e.code} value={e.code}>
                    {e.name}
                  </option>
                ))}
              </datalist>

              {(eventDraft || eventType) && (
                <button
                  type="button"
                  aria-label="Xóa mã sự kiện"
                  onClick={() => {
                    setEventDraft("")
                    setEventType("")
                    setCursors([undefined])
                    eventInputRef.current?.focus()
                  }}
                  className="absolute right-12 text-[#94A3B8] hover:text-[#111827] cursor-pointer"
                >
                  <svg viewBox="0 0 20 20" className="size-4" fill="currentColor">
                    <path fillRule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zM8.28 7.22a.75.75 0 00-1.06 1.06L8.94 10l-1.72 1.72a.75.75 0 101.06 1.06L10 11.06l1.72 1.72a.75.75 0 101.06-1.06L11.06 10l1.72-1.72a.75.75 0 00-1.06-1.06L10 8.94 8.28 7.22z" clipRule="evenodd" />
                  </svg>
                </button>
              )}

              {/* Nút mở bảng tra cứu mã sự kiện */}
              <button
                type="button"
                onClick={() => setShowEventCatalogModal(true)}
                title="Bảng tra cứu mã sự kiện"
                aria-label="Tra cứu mã sự kiện"
                className="inline-flex h-10 items-center justify-center gap-1 whitespace-nowrap rounded-r-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-xs font-semibold text-[#2563EB] transition hover:bg-[#EFF6FF] hover:border-[#2563EB] cursor-pointer shrink-0"
              >
                <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                  <circle cx="10" cy="10" r="7" />
                  <path d="M10 8.5v4M10 6.5h.01" />
                </svg>
                Tra cứu
              </button>
            </div>

            {/* Nút Tìm kiếm */}
            <button
              type="submit"
              className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-5 text-sm font-semibold text-white shadow-xs transition hover:bg-[#1D4ED8] cursor-pointer"
            >
              Tìm kiếm
            </button>

            {hasFilters && (
              <button
                type="button"
                onClick={clearAllFilters}
                className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#64748B] transition hover:border-[#CBD5E1] hover:text-[#111827] cursor-pointer"
              >
                ✕ Xóa bộ lọc
              </button>
            )}
          </div>

          {/* Hàng 2: Dropdown Danh mục, Mức độ, Chọn ngày & Presets */}
          <div className="flex flex-wrap items-center gap-2.5">
            {/* Custom dropdown Danh mục */}
            <CustomFilterDropdown
              label="Tất cả danh mục"
              value={category}
              options={[
                { value: "", label: "Tất cả danh mục" },
                ...categories.map((c, idx) => ({ value: String(idx), label: c })),
              ]}
              onChange={(val) => {
                setCategory(val)
                setCursors([undefined])
              }}
            />

            {/* Custom dropdown Mức độ */}
            <CustomFilterDropdown
              label="Tất cả mức độ"
              value={level}
              options={[
                { value: "", label: "Tất cả mức độ" },
                ...levels.map((l, idx) => ({ value: String(idx), label: l })),
              ]}
              onChange={(val) => {
                setLevel(val)
                setCursors([undefined])
              }}
            />

            {/* Khung chọn ngày */}
            <div className="flex flex-wrap items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1 shadow-2xs">
              <span className="text-xs font-medium text-[#64748B]">Từ</span>
              <input
                aria-label="Từ ngày"
                type="date"
                value={fromDate}
                min="0001-01-02"
                max={toDate || undefined}
                onChange={(e) => {
                  setFromDate(e.target.value)
                  setCursors([undefined])
                }}
                className="h-7 rounded border border-transparent bg-transparent px-1.5 text-xs font-medium text-[#111827] outline-none focus:border-[#2563EB] focus:bg-white"
              />
              <span className="text-xs text-[#94A3B8]">→</span>
              <span className="text-xs font-medium text-[#64748B]">Đến</span>
              <input
                aria-label="Đến ngày"
                type="date"
                value={toDate}
                min={fromDate || undefined}
                onChange={(e) => {
                  setToDate(e.target.value)
                  setCursors([undefined])
                }}
                className="h-7 rounded border border-transparent bg-transparent px-1.5 text-xs font-medium text-[#111827] outline-none focus:border-[#2563EB] focus:bg-white"
              />
            </div>

            {/* Preset ngày nhanh */}
            <div className="flex items-center gap-1 text-xs">
              {[
                [0, "Hôm nay"],
                [7, "7 ngày"],
                [30, "30 ngày"],
              ].map(([d, label]) => (
                <button
                  key={label}
                  type="button"
                  onClick={() => applyPresetDays(Number(d))}
                  className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 font-medium text-[#64748B] transition hover:border-[#CBD5E1] hover:text-[#111827] hover:bg-[#F8FAFC] cursor-pointer"
                >
                  {label}
                </button>
              ))}
            </div>
          </div>

          {(dateErrors.fromDate || dateErrors.toDate) && (
            <p role="alert" className="text-xs font-semibold text-[#B91C1C]">
              {dateErrors.fromDate || dateErrors.toDate}
            </p>
          )}
        </form>

        {/* Thanh Chip lọc nhanh mức độ & Đếm sự kiện */}
        <div className="my-4 flex flex-wrap items-center justify-between gap-3 border-t border-[#E2E8F0] pt-3.5">
          <div className="flex flex-wrap items-center gap-1.5">
            {[
              ["", "Tất cả"],
              ["0", "Thông tin"],
              ["1", "Cảnh báo"],
              ["2", "Lỗi"],
              ["3", "Nghiêm trọng"],
            ].map(([val, text]) => {
              const active = level === val
              return (
                <button
                  key={text}
                  type="button"
                  onClick={() => {
                    setLevel(val)
                    setCursors([undefined])
                  }}
                  className={`rounded-full border px-3.5 py-1 text-xs font-semibold transition cursor-pointer ${
                    active
                      ? "border-[#2563EB] bg-[#2563EB] text-white shadow-xs"
                      : "border-[#E2E8F0] bg-white text-[#64748B] hover:border-[#CBD5E1] hover:text-[#111827]"
                  }`}
                >
                  {text}
                </button>
              )
            })}
          </div>

          <span className="text-xs text-[#64748B]">
            Trang <b className="font-semibold text-[#111827]">{cursors.length}</b> · Hiển thị{" "}
            <b className="font-semibold text-[#111827]">{sortedItems.length}</b> sự kiện
          </span>
        </div>

        <DataState loading={query.loading} error={query.error} retry={query.reload} />

        {query.data && (
          <>
            {sortedItems.length > 0 ? (
              <div className="overflow-x-auto rounded-xl border border-[#E2E8F0] bg-white shadow-2xs">
                <table className="w-full min-w-[900px] text-left text-sm">
                  <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-xs font-semibold uppercase tracking-wide text-[#64748B]">
                    <tr>
                      <th className="w-[130px] whitespace-nowrap px-4 py-3.5">
                        <button
                          type="button"
                          onClick={() => toggleSort("time")}
                          className="inline-flex items-center gap-1 font-semibold uppercase tracking-wide text-[#64748B] hover:text-[#111827] cursor-pointer"
                        >
                          Thời gian
                          <span className="text-[#2563EB]">
                            {sortKey === "time" ? (sortDir === "asc" ? "↑" : "↓") : "↕"}
                          </span>
                        </button>
                      </th>
                      <th className="w-[190px] whitespace-nowrap px-4 py-3.5">Sự kiện</th>
                      <th className="w-[140px] whitespace-nowrap px-4 py-3.5">Danh mục</th>
                      <th className="w-[125px] whitespace-nowrap px-4 py-3.5">
                        <button
                          type="button"
                          onClick={() => toggleSort("level")}
                          className="inline-flex items-center gap-1 font-semibold uppercase tracking-wide text-[#64748B] hover:text-[#111827] cursor-pointer"
                        >
                          Mức độ
                          <span className="text-[#2563EB]">
                            {sortKey === "level" ? (sortDir === "asc" ? "↑" : "↓") : "↕"}
                          </span>
                        </button>
                      </th>
                      <th className="w-[210px] whitespace-nowrap px-4 py-3.5">Người thực hiện (Gmail)</th>
                      <th className="px-4 py-3.5">Nội dung</th>
                      <th className="w-[120px] whitespace-nowrap px-4 py-3.5 text-right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#E2E8F0]">
                    {sortedItems.map((log) => {
                      const catLabel = enumLabel(log.category, categories)
                      const lvlIdx = levelIndex(log.level)
                      const lvlLabel = enumLabel(log.level, levels)
                      const { time, date } = splitDateTimeParts(log.createdAtUtc)
                      const actorInfo = formatActorDisplay(log.actorDisplayName, log.actorUserId)

                      const rowHighlight =
                        lvlIdx >= 2
                          ? "border-l-[3px] border-l-[#DC2626] bg-[#FEF2F2]/30 hover:bg-[#FEF2F2]/60"
                          : lvlIdx === 1
                            ? "border-l-[3px] border-l-[#F59E0B] bg-[#FFFBEB]/30 hover:bg-[#FFFBEB]/60"
                            : "hover:bg-[#F8FAFC]"

                      return (
                        <tr
                          key={log.id}
                          onClick={() => setOpen(log.id)}
                          className={`group cursor-pointer transition-colors ${rowHighlight}`}
                        >
                          {/* Thời gian */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <span className="block font-mono text-xs font-bold text-[#111827]">{time}</span>
                            <span className="block font-mono text-[11px] text-[#64748B]">{date}</span>
                          </td>

                          {/* Mã sự kiện + Nút sao chép */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <div className="inline-flex items-center gap-1.5">
                              <span className="rounded-md bg-[#F1F5F9] px-2.5 py-1 font-mono text-xs font-semibold text-[#1E293B] group-hover:bg-[#EFF6FF] group-hover:text-[#2563EB] transition">
                                {log.eventType}
                              </span>
                              <button
                                type="button"
                                title="Sao chép mã sự kiện"
                                aria-label={`Sao chép mã sự kiện ${log.eventType}`}
                                onClick={(e) => void copyEventCode(e, log.id, log.eventType)}
                                className="rounded p-1 text-[#94A3B8] opacity-0 transition group-hover:opacity-100 hover:bg-[#E2E8F0] hover:text-[#111827] cursor-pointer"
                              >
                                {copiedId === log.id ? (
                                  <span className="text-[11px] font-bold text-[#16A34A]">✓</span>
                                ) : (
                                  <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7">
                                    <rect x="7" y="7" width="10" height="10" rx="1.5" />
                                    <path d="M13 7V4.5A1.5 1.5 0 0 0 11.5 3h-7A1.5 1.5 0 0 0 3 4.5v7A1.5 1.5 0 0 0 4.5 13H7" />
                                  </svg>
                                )}
                              </button>
                            </div>
                          </td>

                          {/* Danh mục */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <span className="inline-flex items-center gap-1.5 rounded-full bg-[#F1F5F9] px-2.5 py-1 text-xs font-medium text-[#475569]">
                              <span className={`size-1.5 rounded-full ${categoryDotColor[catLabel] ?? "bg-[#64748B]"}`} />
                              {catLabel}
                            </span>
                          </td>

                          {/* Mức độ */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <span className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-semibold ${levelBadgeStyle[lvlIdx] ?? levelBadgeStyle[0]}`}>
                              {lvlLabel}
                            </span>
                          </td>

                          {/* Người thực hiện (Gmail) */}
                          <td className="whitespace-nowrap px-4 py-3">
                            {actorInfo.isSystem ? (
                              <span className="inline-flex items-center gap-1.5 rounded-md bg-[#F1F5F9] px-2 py-0.5 text-xs font-medium text-[#64748B]">
                                <svg viewBox="0 0 20 20" className="size-3 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8">
                                  <path d="M3 6h14M3 10h14M3 14h14" />
                                </svg>
                                Hệ thống
                              </span>
                            ) : (
                              <div className="flex items-center gap-2" title={actorInfo.email}>
                                <span className="grid size-6 shrink-0 place-items-center rounded-full bg-[#EFF6FF] text-[10px] font-bold text-[#1D4ED8]">
                                  {actorInfo.email.slice(0, 1).toUpperCase()}
                                </span>
                                <span className="max-w-[170px] truncate font-medium text-xs text-[#111827]">
                                  {actorInfo.email}
                                </span>
                              </div>
                            )}
                          </td>

                          {/* Nội dung tóm tắt */}
                          <td className="min-w-[200px] max-w-sm break-words px-4 py-3 text-xs leading-relaxed text-[#334155]">
                            {log.message}
                          </td>

                          {/* Nút Xem chi tiết */}
                          <td className="whitespace-nowrap px-4 py-3 text-right">
                            <button
                              type="button"
                              onClick={(e) => {
                                e.stopPropagation()
                                setOpen(log.id)
                              }}
                              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-semibold text-[#2563EB] shadow-2xs transition hover:border-[#2563EB] hover:bg-[#EFF6FF] cursor-pointer"
                            >
                              <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.8">
                                <path d="M10 12.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5z" />
                                <path d="M2 10s3-5.5 8-5.5 8 5.5 8 5.5-3 5.5-8 5.5-8-5.5-8-5.5z" />
                              </svg>
                              Xem chi tiết
                            </button>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            ) : (
              <div className="rounded-xl border border-dashed border-[#E2E8F0] bg-[#F8FAFC] p-10 text-center">
                <p className="font-display text-base font-bold text-[#111827]">Không có sự kiện phù hợp</p>
                <p className="mx-auto mt-1 max-w-sm text-xs text-[#64748B]">
                  {hasFilters ? "Thử điều chỉnh từ khóa, mã sự kiện hoặc khoảng ngày tìm kiếm." : "Hiện chưa có bản ghi nhật ký nào."}
                </p>
                {hasFilters && (
                  <button
                    type="button"
                    onClick={clearAllFilters}
                    className="mt-3 inline-block text-xs font-semibold text-[#2563EB] hover:underline cursor-pointer"
                  >
                    Xóa bộ lọc
                  </button>
                )}
              </div>
            )}

            <CursorNav
              cursors={cursors}
              next={query.data.nextAfterId}
              hasMore={query.data.hasMore}
              loading={query.loading}
              onChange={setCursors}
            />
          </>
        )}
      </Card>

      {/* Drawer xem chi tiết nhật ký */}
      {open != null && (
        <AdminLogDetailsDrawer key={open} id={open} onClose={() => setOpen(null)} />
      )}

      {/* Modal Bảng tra cứu Mã sự kiện */}
      {showEventCatalogModal && (
        <Modal title="Bảng tra cứu Mã Sự Kiện (Event Codes)" onClose={() => setShowEventCatalogModal(false)}>
          <div className="space-y-4">
            <p className="text-xs text-[#64748B] leading-relaxed">
              Mã sự kiện là các định danh chuẩn hóa được hệ thống CampusJob tự động ghi vết cho từng thao tác (đăng nhập, sao lưu, thay đổi dữ liệu...). Bạn có thể chọn trực tiếp mã bên dưới để lọc nhanh nhật ký.
            </p>

            {/* Ô tìm kiếm trong modal */}
            <div className="relative">
              <input
                type="text"
                placeholder="Tìm mã sự kiện hoặc ý nghĩa (VD: login, sao lưu, worker)..."
                value={catalogSearch}
                onChange={(e) => setCatalogSearch(e.target.value)}
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3.5 text-xs text-[#111827] placeholder:text-[#94A3B8] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
              />
              <svg viewBox="0 0 20 20" className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-[#94A3B8]" fill="none" stroke="currentColor" strokeWidth="1.8">
                <circle cx="9" cy="9" r="6" />
                <path d="m14 14 3 3" />
              </svg>
            </div>

            {/* Tabs danh mục trong modal */}
            <div className="flex flex-wrap items-center gap-1.5 border-b border-[#E2E8F0] pb-2 text-xs">
              {[
                ["ALL", "Tất cả"],
                ["Xác thực", "Xác thực & Người dùng"],
                ["Hệ thống", "Hệ thống & Worker"],
                ["Sao lưu", "Sao lưu & Khôi phục"],
                ["Kiểm duyệt", "Kiểm duyệt & Bài viết"],
                ["Bảo mật", "Bảo mật"],
              ].map(([catKey, catName]) => {
                const isActive = catalogCategory === catKey
                return (
                  <button
                    key={catKey}
                    type="button"
                    onClick={() => setCatalogCategory(catKey)}
                    className={`rounded-lg px-2.5 py-1 font-semibold transition cursor-pointer ${
                      isActive
                        ? "bg-[#2563EB] text-white"
                        : "bg-[#F8FAFC] text-[#64748B] hover:bg-[#EFF6FF] hover:text-[#2563EB]"
                    }`}
                  >
                    {catName}
                  </button>
                )
              })}
            </div>

            {/* Danh sách các mã sự kiện */}
            <div className="max-h-80 overflow-y-auto space-y-2 pr-1">
              {filteredCatalog.length > 0 ? (
                filteredCatalog.map((ev) => (
                  <div
                    key={ev.code}
                    className="flex items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3 transition hover:border-[#2563EB] hover:bg-[#EFF6FF]/40"
                  >
                    <div className="min-w-0 flex-1">
                      <div className="flex items-center gap-2">
                        <span className="font-mono text-xs font-bold text-[#1E293B]">
                          {ev.code}
                        </span>
                        <span className="rounded-full bg-white border border-[#E2E8F0] px-2 py-0.5 text-[10px] font-medium text-[#64748B]">
                          {ev.category}
                        </span>
                      </div>
                      <p className="mt-1 text-xs font-semibold text-[#111827]">{ev.name}</p>
                      <p className="mt-0.5 text-[11px] text-[#64748B]">{ev.description}</p>
                    </div>

                    <button
                      type="button"
                      onClick={() => selectEventCodeFromCatalog(ev.code)}
                      className="shrink-0 rounded-lg bg-[#2563EB] px-3 py-1.5 text-xs font-semibold text-white shadow-xs transition hover:bg-[#1D4ED8] cursor-pointer"
                    >
                      Chọn lọc mã này
                    </button>
                  </div>
                ))
              ) : (
                <p className="py-6 text-center text-xs text-[#64748B]">
                  Không tìm thấy mã sự kiện phù hợp với từ khóa "{catalogSearch}".
                </p>
              )}
            </div>

            <div className="flex justify-end pt-2 border-t border-[#E2E8F0]">
              <Button variant="ghost" onClick={() => setShowEventCatalogModal(false)}>
                Đóng
              </Button>
            </div>
          </div>
        </Modal>
      )}
    </AdminShell>
  )
}
