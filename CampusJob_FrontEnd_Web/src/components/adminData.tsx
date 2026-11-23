import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type DependencyList,
  type ReactNode,
} from "react"
import { getErrorMessage } from "../api/client"
import { Button, Field } from "./ui"
import { validateDateRange } from "../utils/formValidation"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"

export const adminInput =
  "rounded-xl border-2 border-rule bg-white px-3 py-2 text-sm text-navy focus:border-brand focus:outline-none"
export const adminCell = "px-4 py-3 text-left text-sm"
export const number = (value: number) => value.toLocaleString("vi-VN")
export const dateTime = (value?: string | null) => {
  if (!value) return "—"
  const date = new Date(
    /(?:Z|[+-][0-9]{2}:[0-9]{2})$/i.test(value) ? value : value + "Z",
  )
  return Number.isNaN(date.getTime())
    ? "—"
    : date.toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })
}
export const roleNames: Record<string, string> = {
  ADMIN: "Quản trị viên",
  MANAGER: "Quản lý",
  RECRUITER: "Nhà tuyển dụng",
  JOBSEEKER: "Sinh viên",
}
export const statusNames: Record<string, string> = {
  ACTIVE: "Hoạt động",
  PENDING_VERIFICATION: "Chờ xác minh",
  SUSPENDED: "Tạm khóa",
  BLOCKED: "Đã chặn",
  DEACTIVATED: "Ngừng hoạt động",
  QUEUED: "Đang chờ",
  CREATING: "Đang sao lưu",
  RUNNING: "Đang khôi phục",
  COMPLETED: "Hoàn tất",
  FAILED: "Thất bại",
  DELETED: "Đã xóa",
}
export function StatusBadge({ value }: { value: string }) {
  value = value.toUpperCase()
  const isPending = ["QUEUED", "CREATING", "RUNNING"].includes(value)
  const tone = ["ACTIVE", "COMPLETED"].includes(value)
    ? "bg-[#DCFCE7] text-[#166534]"
    : ["FAILED", "BLOCKED"].includes(value)
      ? "bg-[#FEE2E2] text-[#B91C1C]"
      : isPending
        ? "bg-[#DBEAFE] text-[#1D4ED8]"
        : ["DELETED", "DEACTIVATED"].includes(value)
          ? "bg-[#F1F5F9] text-[#475569]"
          : "bg-[#FEF3C7] text-[#92400E]"
  return (
    <span
      className={
        "inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-semibold " + tone
      }
    >
      {isPending && (
        <span className="size-3 animate-spin rounded-full border-2 border-current border-t-transparent" aria-hidden="true" />
      )}
      {statusNames[value] ?? value}
    </span>
  )
}

// Dates are calendar days in Vietnam, matching the reporting filters in the UI.
export function vietnamDate(date = new Date()) {
  const parts = new Intl.DateTimeFormat("en", {
    timeZone: "Asia/Ho_Chi_Minh",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).formatToParts(date)
  const part = (name: string) => parts.find((p) => p.type === name)!.value
  return part("year") + "-" + part("month") + "-" + part("day")
}
export function dateRange(days: number) {
  const toDate = vietnamDate()
  const start = new Date(toDate + "T00:00:00+07:00")
  start.setUTCDate(start.getUTCDate() - days + 1)
  return { fromDate: vietnamDate(start), toDate }
}
export function useAdminQuery<T>(
  load: (signal: AbortSignal) => Promise<T>,
  dependencies: DependencyList,
) {
  const loader = useRef(load)
  loader.current = load
  const [revision, setRevision] = useState(0)
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState("")
  const [loading, setLoading] = useState(true)
  const reload = useCallback(() => setRevision((value) => value + 1), [])
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true)
    setError("")
    setData(null)
    void loader
      .current(controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) setData(result)
      })
      .catch((error) => {
        if (!controller.signal.aborted) setError(getErrorMessage(error))
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false)
      })
    return () => controller.abort()
  }, [...dependencies, revision])
  return { data, error, loading, reload }
}
export function DataState({
  loading,
  error,
  retry,
}: {
  loading: boolean
  error: string
  retry: () => void
}) {
  if (error)
    return (
      <div
        role="alert"
        className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-pink p-4 text-sm text-danger"
      >
        <span>{error}</span>
        <Button variant="ghost" onClick={retry}>
          Thử lại
        </Button>
      </div>
    )
  return loading ? (
    <p role="status" className="mb-5 rounded-2xl bg-sky p-4 text-sm text-brand">
      Đang tải dữ liệu…
    </p>
  ) : null
}
export function Metric({
  label,
  value,
  hint,
  tone = "bg-sky",
}: {
  label: string
  value: ReactNode
  hint?: string
  tone?: string
}) {
  return (
    <div className={"rounded-[28px] border-2 border-slate-400/75 p-5 " + tone}>
      <p className="text-sm font-semibold text-navy">{label}</p>
      <p className="mt-2 break-words font-display text-3xl font-extrabold text-navy">
        {value}
      </p>
      {hint && <p className="mt-2 text-xs text-ink-soft">{hint}</p>}
    </div>
  )
}
export function EmptyData({
  children = "Chưa có dữ liệu.",
}: {
  children?: ReactNode
}) {
  return <p className="p-8 text-center text-sm text-ink-soft">{children}</p>
}
export function PageNav({
  page,
  totalPages,
  totalCount,
  loading,
  onChange,
}: {
  page: number
  totalPages: number
  totalCount: number
  loading: boolean
  onChange: (page: number) => void
}) {
  return (
    <div className="mt-4 flex flex-wrap items-center justify-between gap-3 text-sm text-ink-soft">
      <span>
        {number(totalCount)} bản ghi · Trang {page}/{Math.max(1, totalPages)}
      </span>
      <div className="flex gap-2">
        <Button
          variant="ghost"
          disabled={loading || page <= 1}
          onClick={() => onChange(page - 1)}
        >
          Trước
        </Button>
        <Button
          variant="ghost"
          disabled={loading || page >= totalPages}
          onClick={() => onChange(page + 1)}
        >
          Sau
        </Button>
      </div>
    </div>
  )
}
export function CursorNav({
  cursors,
  next,
  hasMore,
  loading,
  onChange,
}: {
  cursors: (number | undefined)[]
  next: number | null
  hasMore: boolean
  loading: boolean
  onChange: (values: (number | undefined)[]) => void
}) {
  return (
    <div className="mt-4 flex items-center justify-between gap-3">
      <span className="text-sm text-ink-soft">Trang {cursors.length}</span>
      <div className="flex gap-2">
        <Button
          variant="ghost"
          disabled={loading || cursors.length <= 1}
          onClick={() => onChange(cursors.slice(0, -1))}
        >
          Trước
        </Button>
        <Button
          variant="ghost"
          disabled={loading || !hasMore || next == null}
          onClick={() => next != null && onChange([...cursors, next])}
        >
          Sau
        </Button>
      </div>
    </div>
  )
}
export function AdminDialog({
  title,
  titleContent,
  onClose,
  children,
  busy = false,
  subtitle,
  footer,
  showCloseLabel = true,
  icon,
  size = "default",
}: {
  title: string
  titleContent?: ReactNode
  onClose: () => void
  children: ReactNode
  busy?: boolean
  subtitle?: string
  footer?: ReactNode
  showCloseLabel?: boolean
  icon?: ReactNode
  size?: "default" | "compact"
}) {
  const close = useRef(onClose)
  close.current = onClose
  useBodyScrollLock(true)
  useEffect(() => {
    const keydown = (event: KeyboardEvent) => {
      if (event.key === "Escape" && !busy) close.current()
    }
    document.addEventListener("keydown", keydown)
    return () => {
      document.removeEventListener("keydown", keydown)
    }
  }, [busy])
  return (
    <div
      className="fixed inset-0 z-50 grid place-items-center overflow-y-auto overscroll-contain bg-navy/50 p-4 backdrop-blur-sm"
      onMouseDown={(event) => {
        if (event.target === event.currentTarget && !busy) onClose()
      }}
    >
      <section
        role="dialog"
        aria-modal="true"
        aria-label={title}
        className={`custom-scrollbar overscroll-contain my-auto max-h-[90vh] w-full overflow-y-auto rounded-[28px] bg-white shadow-2xl ${size === "compact" ? "max-w-[560px] p-5" : "max-w-2xl p-6"}`}
      >
        <div className={`flex items-center justify-between gap-3 ${size === "compact" ? "mb-3.5" : "mb-5"} ${subtitle ? (size === "compact" ? "border-b border-rule pb-3" : "border-b border-rule pb-4") : ""}`}>
          <div className="flex min-w-0 items-center gap-3">
            {icon && <span aria-hidden="true" className={`grid shrink-0 place-items-center rounded-xl bg-sky text-brand ${size === "compact" ? "size-9" : "size-10"}`}>{icon}</span>}
            <div className="min-w-0">
              <h2 className="font-display text-xl font-bold leading-tight text-navy">{titleContent ?? title}</h2>
              {subtitle && <p className="mt-0.5 text-xs text-ink-soft">{subtitle}</p>}
            </div>
          </div>
          <button
            type="button"
            disabled={busy}
            onClick={onClose}
            aria-label="Đóng"
            className="inline-flex shrink-0 items-center gap-2 rounded-full px-3 py-2 text-ink-soft transition-colors hover:bg-mist hover:text-navy cursor-pointer"
          >
            ✕
            {subtitle && showCloseLabel && <span className="text-xs">Đóng</span>}
          </button>
        </div>
        {children}
        {footer && <div className="mt-6 flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4">{footer}</div>}
      </section>
    </div>
  )
}
export function DateFilters({
  fromDate,
  toDate,
  onChange,
}: {
  fromDate: string
  toDate: string
  onChange: (range: { fromDate: string ; toDate: string }) => void
}) {
  const max = vietnamDate()
  const errors = validateDateRange({ fromDate, toDate }, max)
  return (
    <div className="flex flex-wrap gap-3">
        <Field label="Từ ngày"
          type="date"
          required
          value={fromDate}
          max={toDate && toDate < max ? toDate : max}
          min="0001-01-02"
          error={errors.fromDate}
          onChange={(e) => onChange({ fromDate: e.target.value, toDate })}
        />
        <Field label="Đến ngày"
          type="date"
          required
          value={toDate}
          min={fromDate || "0001-01-02"}
          max={max}
          error={errors.toDate}
          hint="Tối đa 366 ngày, không chọn ngày tương lai."
          onChange={(e) => onChange({ fromDate, toDate: e.target.value })}
        />
    </div>
  )
}
export function downloadCsv(filename: string, rows: unknown[][]) {
  const cell = (value: unknown) => {
    let text = String(value ?? "")
    if (/^[\s]*[=+@-]/.test(text)) text = "'" + text
    return '"' + text.replace(/"/g, '""') + '"'
  }
  const url = URL.createObjectURL(
    new Blob(
      ["\uFEFF" + rows.map((row) => row.map(cell).join(",")).join("\r\n")],
      { type: "text/csv;charset=utf-8" },
    ),
  )
  const anchor = document.createElement("a")
  anchor.href = url
  anchor.download = filename
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
