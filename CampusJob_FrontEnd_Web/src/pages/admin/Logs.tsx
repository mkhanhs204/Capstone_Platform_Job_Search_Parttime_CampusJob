import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import { AdminShell, showAdminToast } from "../../components/admin"
import SearchClearButton from "../../components/SearchClearButton"
import AdminLogDetailsDrawer from "../../components/AdminLogDetailsDrawer"
import { Card, Toggle, Modal } from "../../components/seeker"
import { Button } from "../../components/ui"
import { validateDateRange } from "../../utils/formValidation"
import { adminApi, type Params, type SystemLog } from "../../api/admin"
import { parseAppLocation } from "../../routing"
import {
  SYSTEM_EVENT_TYPES,
  findEventTypeInfo,
  httpStatusBadgeClass,
  normalizeLogCategory,
  normalizeLogLevel,
  type EventTypeInfo,
} from "../../utils/adminLogHelpers"
import {
  DataState,
  dateRange,
  downloadCsv,
  useAdminQuery,
  vietnamDate,
} from "../../components/adminData"

export { SYSTEM_EVENT_TYPES, type EventTypeInfo }

function formatVietnamDateTime(value?: string | null): string {
  if (!value) return "—"
  const d = new Date(/(?:Z|[+-][0-9]{2}:[0-9]{2})$/i.test(value) ? value : value + "Z")
  if (Number.isNaN(d.getTime())) return "—"
  return d.toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })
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

type SortDir = "asc" | "desc"
type LevelFilter = "" | "0" | "1" | "2" | "3"
type CategoryFilter = "" | "0" | "1" | "2" | "3"

const VALID_PAGE_SIZES = new Set([10, 20, 50, 100])
const VALID_ENUM_FILTERS = new Set(["0", "1", "2", "3"])

function parseLogUrlState() {
  if (typeof window === "undefined") {
    return {
      search: "",
      eventType: "",
      category: "" as CategoryFilter,
      level: "" as LevelFilter,
      fromDate: "",
      toDate: "",
      page: 1,
      pageSize: 20,
      sortDir: "desc" as SortDir,
    }
  }
  const sp = parseAppLocation(window.location).params
  const rawCategory = sp.get("category") ?? ""
  const rawLevel = sp.get("level") ?? ""
  const rawFrom = sp.get("fromDate") ?? ""
  const rawTo = sp.get("toDate") ?? ""
  const rawPage = Number(sp.get("page") ?? "1")
  const rawSize = Number(sp.get("pageSize") ?? "20")
  const rawSort = (sp.get("sortDir") ?? "").toLowerCase()
  return {
    search: sp.get("search") ?? "",
    eventType: sp.get("eventType") ?? "",
    category: (VALID_ENUM_FILTERS.has(rawCategory) ? rawCategory : "") as CategoryFilter,
    level: (VALID_ENUM_FILTERS.has(rawLevel) ? rawLevel : "") as LevelFilter,
    fromDate: /^\d{4}-\d{2}-\d{2}$/.test(rawFrom) ? rawFrom : "",
    toDate: /^\d{4}-\d{2}-\d{2}$/.test(rawTo) ? rawTo : "",
    page: Number.isInteger(rawPage) && rawPage > 0 ? rawPage : 1,
    pageSize: VALID_PAGE_SIZES.has(rawSize) ? rawSize : 20,
    sortDir: (rawSort === "asc" ? "asc" : "desc") as SortDir,
  }
}

export default function Logs() {
  const searchInputRef = useRef<HTMLInputElement>(null)
  const exportMenuRef = useRef<HTMLDivElement>(null)
  const initial = useMemo(() => parseLogUrlState(), [])

  const [draft, setDraft] = useState(initial.search)
  const [search, setSearch] = useState(initial.search)
  const [eventType, setEventType] = useState(initial.eventType)
  const [category, setCategory] = useState<CategoryFilter>(initial.category)
  const [level, setLevel] = useState<LevelFilter>(initial.level)
  const [fromDate, setFromDate] = useState(initial.fromDate)
  const [toDate, setToDate] = useState(initial.toDate)
  const [page, setPage] = useState(initial.page)
  const [pageSize, setPageSize] = useState(initial.pageSize)
  const [open, setOpen] = useState<number | null>(null)
  const [live, setLive] = useState(false)
  const [sortDir, setSortDir] = useState<SortDir>(initial.sortDir)
  const [copiedId, setCopiedId] = useState<number | null>(null)
  const [showEventCatalogModal, setShowEventCatalogModal] = useState(false)
  const [catalogSearch, setCatalogSearch] = useState("")
  const [catalogCategory, setCatalogCategory] = useState("ALL")
  const [lastSyncedAt, setLastSyncedAt] = useState<string>("")
  const [exportMenuOpen, setExportMenuOpen] = useState(false)
  const [exportingAll, setExportingAll] = useState(false)

  // Đồng bộ URL query <-> state để admin có thể bookmark/chia sẻ bộ lọc
  useEffect(() => {
    const loc = parseAppLocation(window.location)
    if (loc.path !== "admin/logs") return
    const next = new URLSearchParams()
    if (search) next.set("search", search)
    if (eventType) next.set("eventType", eventType)
    if (category) next.set("category", category)
    if (level) next.set("level", level)
    if (fromDate) next.set("fromDate", fromDate)
    if (toDate) next.set("toDate", toDate)
    if (page > 1) next.set("page", String(page))
    if (pageSize !== 20) next.set("pageSize", String(pageSize))
    if (sortDir !== "desc") next.set("sortDir", sortDir)
    const qs = next.toString()
    const targetUrl = "/admin/logs" + (qs ? `?${qs}` : "")
    const currentUrl = window.location.pathname + window.location.search
    if (currentUrl !== targetUrl) {
      window.history.replaceState(null, "", targetUrl)
    }
  }, [search, eventType, category, level, fromDate, toDate, page, pageSize, sortDir])

  useEffect(() => {
    const onPopState = () => {
      if (parseAppLocation(window.location).path !== "admin/logs") return
      const s = parseLogUrlState()
      setDraft(s.search)
      setSearch(s.search)
      setEventType(s.eventType)
      setCategory(s.category)
      setLevel(s.level)
      setFromDate(s.fromDate)
      setToDate(s.toDate)
      setPage(s.page)
      setPageSize(s.pageSize)
      setSortDir(s.sortDir)
    }
    window.addEventListener("popstate", onPopState)
    return () => window.removeEventListener("popstate", onPopState)
  }, [])

  useEffect(() => {
    if (!exportMenuOpen) return
    const onMouseDown = (event: MouseEvent) => {
      if (exportMenuRef.current && !exportMenuRef.current.contains(event.target as Node)) {
        setExportMenuOpen(false)
      }
    }
    document.addEventListener("mousedown", onMouseDown)
    return () => document.removeEventListener("mousedown", onMouseDown)
  }, [exportMenuOpen])

  const dateErrors = validateDateRange({ fromDate, toDate }, "", false)
  const datesValid = Object.keys(dateErrors).length === 0

  const baseFilterParams = useMemo(() => {
    const next: Params = {
      search,
      eventType,
      sortDir,
    }
    if (category !== "") next.category = Number(category)
    if (level !== "") next.level = Number(level)
    if (fromDate && datesValid)
      next.fromUtc = new Date(fromDate + "T00:00:00+07:00").toISOString()
    if (toDate && datesValid) {
      const end = new Date(toDate + "T00:00:00+07:00")
      end.setUTCDate(end.getUTCDate() + 1)
      next.toUtc = end.toISOString()
    }
    return next
  }, [search, eventType, category, level, fromDate, toDate, datesValid, sortDir])

  const params: Params = {
    ...baseFilterParams,
    pageNumber: page,
    pageSize,
  }

  const query = useAdminQuery(
    (signal) =>
      datesValid
        ? adminApi.logs(params, signal)
        : Promise.reject(new Error("Vui lòng chọn khoảng ngày hợp lệ.")),
    [search, eventType, category, level, fromDate, toDate, page, pageSize, sortDir],
  )

  useEffect(() => {
    if (query.data) {
      setLastSyncedAt(
        new Date().toLocaleTimeString("vi-VN", {
          timeZone: "Asia/Ho_Chi_Minh",
          hour: "2-digit",
          minute: "2-digit",
          second: "2-digit",
        }),
      )
    }
  }, [query.data])

  useEffect(() => {
    if (!live || page !== 1) return
    const tick = () => {
      if (!document.hidden) query.reload()
    }
    const timer = setInterval(tick, 30000)
    const onVisibility = () => {
      if (!document.hidden) query.reload()
    }
    document.addEventListener("visibilitychange", onVisibility)
    return () => {
      clearInterval(timer)
      document.removeEventListener("visibilitychange", onVisibility)
    }
  }, [live, page, query.reload])

  const totalCount = query.data?.totalCount ?? 0
  const totalPages = Math.max(1, query.data?.totalPages ?? Math.ceil(totalCount / pageSize))

  useEffect(() => {
    if (query.data && totalCount > 0 && page > totalPages) {
      setPage(totalPages)
    }
  }, [query.data, totalCount, page, totalPages])

  const fromIndex = totalCount === 0 ? 0 : (page - 1) * pageSize + 1
  const toIndex = Math.min(page * pageSize, totalCount)

  const pageNumbers = useMemo(() => {
    if (totalPages <= 7) {
      return Array.from({ length: totalPages }, (_, i) => i + 1)
    }
    const pages: (number | "ellipsis")[] = []
    if (page <= 4) {
      for (let i = 1; i <= 5; i++) pages.push(i)
      pages.push("ellipsis")
      pages.push(totalPages)
    } else if (page >= totalPages - 3) {
      pages.push(1)
      pages.push("ellipsis")
      for (let i = totalPages - 4; i <= totalPages; i++) pages.push(i)
    } else {
      pages.push(1)
      pages.push("ellipsis")
      pages.push(page - 1)
      pages.push(page)
      pages.push(page + 1)
      pages.push("ellipsis")
      pages.push(totalPages)
    }
    return pages
  }, [page, totalPages])

  const { displayedItems, multiPageSortPendingRestart } = useMemo(() => {
    const raw = query.data?.items ?? []
    if (totalPages <= 1) {
      const sorted = [...raw].sort((a, b) => {
        const tA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
        const tB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0
        let cmp = tA - tB
        if (cmp === 0) cmp = a.id - b.id
        return sortDir === "asc" ? cmp : -cmp
      })
      return { displayedItems: sorted, multiPageSortPendingRestart: false }
    }
    // Với dữ liệu nhiều trang, giữ đúng thứ tự trả về từ server; chỉ cảnh báo nếu BE đang chạy bản cũ (chưa hỗ trợ sortDir=asc).
    const looksDescending = raw.length >= 2 && raw[0].id > raw[raw.length - 1].id
    return {
      displayedItems: raw,
      multiPageSortPendingRestart: sortDir === "asc" && looksDescending,
    }
  }, [query.data?.items, sortDir, totalPages])

  const toggleSort = () => {
    setSortDir((prev) => (prev === "asc" ? "desc" : "asc"))
    setPage(1)
  }

  const filterByTrace = useCallback((traceId: string) => {
    const clean = traceId.trim()
    if (!clean) return
    setDraft(clean)
    setSearch(clean)
    setPage(1)
    showAdminToast(`Đang lọc nhật ký theo mã truy vết "${clean.slice(0, 12)}…".`)
  }, [])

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
    setPage(1)
  }

  const clearAllFilters = () => {
    setDraft("")
    setSearch("")
    setEventType("")
    setCategory("")
    setLevel("")
    setFromDate("")
    setToDate("")
    setPage(1)
  }

  const buildCsvRows = (rows: SystemLog[]) => [
    [
      "ID",
      "Thời gian UTC",
      "Thời gian (GMT+7)",
      "Danh mục",
      "Mức độ",
      "Mã sự kiện",
      "Mã HTTP",
      "Mã truy vết",
      "Mã người thực hiện",
      "Người thực hiện",
      "Nội dung",
    ],
    ...rows.map((log) => [
      log.id,
      log.createdAtUtc,
      formatVietnamDateTime(log.createdAtUtc),
      normalizeLogCategory(log.category).label,
      normalizeLogLevel(log.level).label,
      log.eventType,
      log.statusCode ?? "",
      log.traceId ?? "",
      log.actorUserId ?? "",
      formatActorDisplay(log.actorDisplayName, log.actorUserId).email,
      log.message,
    ]),
  ]

  const exportCurrentPageCsv = () => {
    if (!displayedItems.length) return
    downloadCsv(`nhat-ky-he-thong-trang-${page}.csv`, buildCsvRows(displayedItems))
    setExportMenuOpen(false)
  }

  const exportAllFilteredCsv = async () => {
    if (exportingAll || !datesValid) return
    setExportingAll(true)
    setExportMenuOpen(false)
    try {
      const collected: SystemLog[] = []
      const maxPages = 10 // Tối đa 1.000 bản ghi mỗi lần xuất CSV
      for (let p = 1; p <= maxPages; p++) {
        const res = await adminApi.logs({
          ...baseFilterParams,
          pageNumber: p,
          pageSize: 100,
        })
        if (res.items?.length) {
          collected.push(...res.items)
        }
        const total = Math.max(1, res.totalPages ?? Math.ceil((res.totalCount ?? 0) / 100))
        if (!res.items?.length || p >= total) break
      }
      if (!collected.length) {
        showAdminToast("Không có dữ liệu phù hợp để xuất CSV.")
        return
      }
      downloadCsv(`nhat-ky-he-thong-loc-${vietnamDate()}.csv`, buildCsvRows(collected))
      const capped = totalCount > collected.length
      showAdminToast(
        capped
          ? `Đã xuất ${collected.length.toLocaleString("vi-VN")} bản ghi mới nhất (giới hạn 1.000 dòng/lần).`
          : `Đã xuất ${collected.length.toLocaleString("vi-VN")} bản ghi nhật ký ra CSV.`,
      )
    } catch {
      showAdminToast("Không thể xuất toàn bộ nhật ký. Vui lòng thử lại.")
    } finally {
      setExportingAll(false)
    }
  }

  const copyEventCode = async (e: React.MouseEvent, id: number, code: string) => {
    e.stopPropagation()
    try {
      await navigator.clipboard.writeText(code)
      setCopiedId(id)
      showAdminToast(`Đã sao chép mã sự kiện "${code}".`)
      setTimeout(() => setCopiedId((curr) => (curr === id ? null : curr)), 1800)
    } catch {
      // ignore
    }
  }

  const selectEventCodeFromCatalog = (code: string) => {
    setEventType(code)
    setPage(1)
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
    draft || search || eventType || category || level || fromDate || toDate,
  )

  return (
    <AdminShell
      active="logs"
      title="Nhật ký hệ thống"
      intro="Tra cứu và giám sát chi tiết các sự kiện vận hành, xác thực, thay đổi dữ liệu và bảo mật được hệ thống ghi nhận."
      action={
        <div className="flex flex-wrap items-center gap-2.5">
          {/* Công tắc tự động làm mới */}
          <div className="flex h-10 items-center gap-2 rounded-full border border-slate-200/85 bg-slate-50/80 px-4 text-xs font-semibold text-navy shadow-2xs">
            {live && <span className="size-2 rounded-full bg-[#22C55E] animate-pulse" aria-hidden="true" />}
            <span>Tự động làm mới (30s)</span>
            <Toggle on={live} onChange={setLive} label="Tự động làm mới trang đầu mỗi 30 giây" />
          </div>

          {/* Xuất CSV (Trang hiện tại / Tất cả kết quả lọc) */}
          <div ref={exportMenuRef} className="relative">
            <button
              type="button"
              disabled={!displayedItems.length || exportingAll}
              onClick={() => {
                if (totalPages <= 1) {
                  exportCurrentPageCsv()
                } else {
                  setExportMenuOpen((v) => !v)
                }
              }}
              className="inline-flex h-10 items-center justify-center gap-2 rounded-full bg-brand px-4 text-xs font-semibold text-white shadow-[0_8px_20px_-8px_rgba(29,78,216,.7)] transition hover:bg-[#1741b8] disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
            >
              <svg
                viewBox="0 0 20 20"
                className="size-4"
                fill="none"
                stroke="currentColor"
                strokeWidth="1.8"
                strokeLinecap="round"
                strokeLinejoin="round"
                aria-hidden="true"
              >
                <path d="M10 3v9m0 0-3-3m3 3 3-3M4 14v2a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1v-2" />
              </svg>
              <span>{exportingAll ? "Đang xuất CSV…" : "Xuất CSV"}</span>
              {totalPages > 1 && (
                <svg viewBox="0 0 20 20" className="size-3.5 opacity-80" fill="none" stroke="currentColor" strokeWidth="2">
                  <path d="m6 8 4 4 4-4" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              )}
            </button>

            {exportMenuOpen && totalPages > 1 && (
              <div className="absolute right-0 z-30 mt-2 w-64 rounded-2xl border border-slate-200/90 bg-white p-1.5 shadow-xl">
                <button
                  type="button"
                  onClick={exportCurrentPageCsv}
                  className="flex w-full items-center justify-between rounded-xl px-3 py-2 text-left text-xs font-semibold text-navy hover:bg-sky/50 hover:text-brand cursor-pointer"
                >
                  <span>Xuất trang hiện tại</span>
                  <span className="font-mono text-[11px] text-ink-soft">{displayedItems.length} dòng</span>
                </button>
                <button
                  type="button"
                  onClick={() => void exportAllFilteredCsv()}
                  className="mt-0.5 flex w-full items-center justify-between rounded-xl px-3 py-2 text-left text-xs font-semibold text-navy hover:bg-sky/50 hover:text-brand cursor-pointer"
                >
                  <span>Xuất tất cả kết quả lọc</span>
                  <span className="font-mono text-[11px] text-ink-soft">
                    tối đa {Math.min(1000, totalCount).toLocaleString("vi-VN")}
                  </span>
                </button>
              </div>
            )}
          </div>
        </div>
      }
    >
      <Card>
        {/* Bộ lọc 2 hàng phong cách Manager */}
        <form
          className="space-y-3 rounded-2xl bg-snow p-3.5"
          onSubmit={(event) => {
            event.preventDefault()
            setSearch(draft.trim())
            setPage(1)
          }}
        >
          {/* Hàng 1: Ô tìm kiếm chung + Nút Tra cứu mã sự kiện + Nút Tìm kiếm */}
          <div className="flex flex-wrap items-center gap-2.5">
            {/* Ô tìm kiếm nội dung / người thực hiện / trace ID */}
            <div className="relative min-w-64 flex-1">
              <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-ink-soft">
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <circle cx="11" cy="11" r="7" />
                  <path d="m20 20-3.5-3.5" />
                </svg>
              </span>
              <input
                ref={searchInputRef}
                aria-label="Tìm nhật ký"
                maxLength={255}
                placeholder="Tìm theo nội dung, email người thực hiện, mã truy vết…"
                className="h-10 w-full rounded-full border border-slate-200/90 bg-white pl-10 pr-10 text-sm text-navy placeholder:text-ink-soft outline-none transition focus:border-brand focus:ring-2 focus:ring-brand/15"
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
              />
              {(draft || search) && (
                <SearchClearButton
                  label="Xóa tìm kiếm nhật ký"
                  onClear={() => {
                    setDraft("")
                    setSearch("")
                    setPage(1)
                    searchInputRef.current?.focus()
                  }}
                />
              )}
            </div>

            {/* Tra cứu sự kiện: Không có ô nhập text, chỉ dùng nút Tra cứu và Chip hiển thị mã đã chọn */}
            {eventType ? (
              <div className="inline-flex h-10 items-center gap-2 rounded-full border border-brand/30 bg-sky/75 px-3.5 text-xs font-semibold text-navy shadow-2xs">
                <span className="text-ink-soft">Sự kiện:</span>
                <span className="rounded-full bg-white px-2.5 py-0.5 font-mono font-bold text-brand">{eventType}</span>
                <button
                  type="button"
                  onClick={() => setShowEventCatalogModal(true)}
                  className="text-brand hover:underline font-semibold text-xs ml-0.5 cursor-pointer"
                  title="Đổi mã sự kiện khác"
                >
                  Đổi
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setEventType("")
                    setPage(1)
                  }}
                  className="rounded-full p-1 text-ink-soft hover:bg-white hover:text-navy cursor-pointer transition"
                  title="Bỏ lọc mã sự kiện"
                  aria-label="Bỏ lọc mã sự kiện"
                >
                  <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round">
                    <path d="M5 5l10 10M15 5L5 15" />
                  </svg>
                </button>
              </div>
            ) : (
              <button
                type="button"
                onClick={() => setShowEventCatalogModal(true)}
                className="inline-flex h-10 items-center gap-2 rounded-full border border-slate-200/90 bg-white px-4 text-xs font-semibold text-navy shadow-2xs transition hover:border-brand/40 hover:bg-sky/40 cursor-pointer"
              >
                <svg viewBox="0 0 20 20" className="size-4 text-brand" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M4 6h12M4 10h12M4 14h8" />
                </svg>
                <span>Tra cứu mã sự kiện</span>
              </button>
            )}

            {/* Nút Tìm kiếm */}
            <button
              type="submit"
              className="inline-flex h-10 items-center justify-center gap-2 rounded-full bg-brand px-5 text-sm font-semibold text-white shadow-xs transition hover:bg-[#1741b8] cursor-pointer"
            >
              Tìm kiếm
            </button>

            {hasFilters && (
              <button
                type="button"
                onClick={clearAllFilters}
                className="inline-flex h-10 items-center gap-1.5 rounded-full border border-slate-200/90 bg-white px-3.5 text-xs font-semibold text-ink-soft transition hover:border-slate-300 hover:text-navy cursor-pointer"
              >
                ✕ Xóa bộ lọc
              </button>
            )}
          </div>

          {/* Hàng 2: Chọn khoảng ngày, Presets, Nhóm sự kiện & Mức độ */}
          <div className="flex flex-wrap items-center gap-2.5">
            {/* Khung chọn ngày */}
            <div className="flex flex-wrap items-center gap-1.5 rounded-full border border-slate-200/90 bg-white px-3.5 py-1 shadow-2xs">
              <span className="text-xs font-medium text-ink-soft">Từ</span>
              <input
                aria-label="Từ ngày"
                type="date"
                value={fromDate}
                min="0001-01-02"
                max={toDate || undefined}
                onChange={(e) => {
                  setFromDate(e.target.value)
                  setPage(1)
                }}
                className="h-7 rounded-lg border border-transparent bg-transparent px-1.5 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white"
              />
              <span className="text-xs text-slate-400">→</span>
              <span className="text-xs font-medium text-ink-soft">Đến</span>
              <input
                aria-label="Đến ngày"
                type="date"
                value={toDate}
                min={fromDate || undefined}
                onChange={(e) => {
                  setToDate(e.target.value)
                  setPage(1)
                }}
                className="h-7 rounded-lg border border-transparent bg-transparent px-1.5 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white"
              />
            </div>

            {/* Preset ngày nhanh */}
            <div className="flex items-center gap-1.5 text-xs">
              {[
                [0, "Hôm nay"],
                [7, "7 ngày"],
                [30, "30 ngày"],
              ].map(([d, label]) => (
                <button
                  key={label}
                  type="button"
                  onClick={() => applyPresetDays(Number(d))}
                  className="h-9 rounded-full border border-slate-200/90 bg-white px-3 font-semibold text-ink-soft transition hover:border-brand/40 hover:bg-sky/40 hover:text-brand cursor-pointer"
                >
                  {label}
                </button>
              ))}
            </div>

            {/* Lọc theo Danh mục (Category) */}
            <select
              aria-label="Lọc danh mục nhật ký"
              value={category}
              onChange={(e) => {
                setCategory(e.target.value as CategoryFilter)
                setPage(1)
              }}
              className="h-9 rounded-full border border-slate-200/90 bg-white px-3.5 text-xs font-semibold text-navy shadow-2xs outline-none transition focus:border-brand cursor-pointer"
            >
              <option value="">Tất cả danh mục</option>
              <option value="0">Hệ thống</option>
              <option value="1">Xác thực</option>
              <option value="2">Thay đổi dữ liệu</option>
              <option value="3">Bảo mật</option>
            </select>

            {/* Lọc nhanh theo Mức độ (Level) */}
            <div
              role="group"
              aria-label="Lọc theo mức độ sự kiện"
              className="flex flex-wrap items-center gap-1 rounded-full border border-slate-200/90 bg-white p-1 text-xs shadow-2xs"
            >
              {(
                [
                  { value: "", label: "Tất cả" },
                  { value: "0", label: "Thông tin" },
                  { value: "1", label: "Cảnh báo" },
                  { value: "2", label: "Lỗi" },
                  { value: "3", label: "Nghiêm trọng" },
                ] as { value: LevelFilter; label: string }[]
              ).map((opt) => {
                const active = level === opt.value
                return (
                  <button
                    key={opt.value || "all"}
                    type="button"
                    onClick={() => {
                      setLevel(opt.value)
                      setPage(1)
                    }}
                    className={
                      "rounded-full px-2.5 py-1 font-semibold transition cursor-pointer " +
                      (active
                        ? opt.value === "2" || opt.value === "3"
                          ? "bg-[#b4235a] text-white shadow-2xs"
                          : opt.value === "1"
                            ? "bg-amber-500 text-white shadow-2xs"
                            : "bg-brand text-white shadow-2xs"
                        : "text-ink-soft hover:bg-snow hover:text-navy")
                    }
                  >
                    {opt.label}
                  </button>
                )
              })}
            </div>
          </div>

          {(dateErrors.fromDate || dateErrors.toDate) && (
            <p role="alert" className="text-xs font-semibold text-danger">
              {dateErrors.fromDate || dateErrors.toDate}
            </p>
          )}
        </form>

        {/* Đếm sự kiện & trạng thái trang */}
        <div className="my-4 flex flex-wrap items-center justify-between gap-3">
          <div className="flex flex-wrap items-center gap-2 text-xs text-ink-soft">
            <span className="inline-flex items-center gap-1 rounded-full border border-slate-200/85 bg-snow px-3 py-1">
              Trang <b className="font-bold text-navy">{page}</b> /{" "}
              <b className="font-bold text-navy">{totalPages}</b>
            </span>
            <span className="inline-flex items-center gap-1 rounded-full border border-slate-200/85 bg-snow px-3 py-1">
              Tổng <b className="font-bold text-navy">{totalCount.toLocaleString("vi-VN")}</b> sự kiện
            </span>
            {totalCount > 0 && (
              <span className="text-ink-soft">
                (Hiển thị {fromIndex} - {toIndex})
              </span>
            )}
            {lastSyncedAt && (
              <span className="rounded-full bg-slate-100/80 px-2.5 py-0.5 font-mono text-[11px] text-ink-soft">
                Cập nhật {lastSyncedAt}
              </span>
            )}
            {multiPageSortPendingRestart && (
              <span className="rounded-full bg-butter px-2.5 py-0.5 text-[11px] font-semibold text-[#8a6a00]">
                Sắp xếp tăng dần nhiều trang sẽ kích hoạt sau khi khởi động lại API
              </span>
            )}
          </div>
          {hasFilters && (
            <button
              type="button"
              onClick={clearAllFilters}
              className="inline-flex items-center gap-1 text-xs font-semibold text-danger hover:underline cursor-pointer"
            >
              ✕ Xóa bộ lọc
            </button>
          )}
        </div>

        <DataState loading={query.loading} error={query.error} retry={query.reload} />

        {query.data && (
          <>
            {displayedItems.length > 0 ? (
              <div className="overflow-x-auto rounded-[22px] border-2 border-slate-400/75 bg-white">
                <table className="w-full min-w-[740px] text-left text-sm">
                  <thead className="border-b border-slate-200/80 bg-snow text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                    <tr>
                      <th className="w-[92px] whitespace-nowrap px-3 py-3.5">
                        <button
                          type="button"
                          onClick={toggleSort}
                          className="inline-flex items-center gap-1 font-bold uppercase tracking-wider text-ink-soft hover:text-navy cursor-pointer"
                        >
                          Thời gian
                          <span className="text-brand">
                            {sortDir === "asc" ? "↑" : "↓"}
                          </span>
                        </button>
                      </th>
                      <th className="w-[100px] whitespace-nowrap px-2.5 py-3.5">Mức độ</th>
                      <th className="whitespace-nowrap px-3 py-3.5">Sự kiện</th>
                      <th className="whitespace-nowrap px-3 py-3.5">Người thực hiện</th>
                      <th className="px-3 py-3.5">Nội dung & Truy vết</th>
                      <th className="w-[96px] whitespace-nowrap px-3 py-3.5 text-right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {displayedItems.map((log) => {
                      const { time, date } = splitDateTimeParts(log.createdAtUtc)
                      const actorInfo = formatActorDisplay(log.actorDisplayName, log.actorUserId)
                      const levelMeta = normalizeLogLevel(log.level)
                      const categoryMeta = normalizeLogCategory(log.category)
                      const eventInfo = findEventTypeInfo(log.eventType)

                      return (
                        <tr
                          key={log.id}
                          onClick={() => setOpen(log.id)}
                          className={"group cursor-pointer transition-colors hover:bg-sky/25 " + levelMeta.rowAccentClass}
                        >
                          {/* Thời gian */}
                          <td className="whitespace-nowrap px-3 py-3">
                            <span className="block font-mono text-xs font-bold text-navy">{time}</span>
                            <span className="block font-mono text-[11px] text-ink-soft">{date}</span>
                          </td>

                          {/* Mức độ & Danh mục */}
                          <td className="whitespace-nowrap px-2.5 py-3">
                            <span className={"inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold " + levelMeta.badgeClass}>
                              <span className={"size-1.5 rounded-full " + levelMeta.dotClass} aria-hidden="true" />
                              {levelMeta.label}
                            </span>
                            <span className="mt-1 block pl-1 text-[10px] font-medium text-ink-soft">
                              {categoryMeta.label}
                            </span>
                          </td>

                          {/* Mã sự kiện + Tên tiếng Việt + Nút sao chép */}
                          <td className="whitespace-nowrap px-3 py-3">
                            <div className="inline-flex items-center gap-1">
                              <span title={log.eventType} className="max-w-[155px] truncate rounded-full bg-slate-100 px-2.5 py-1 font-mono text-xs font-semibold text-navy group-hover:bg-sky group-hover:text-brand transition">
                                {log.eventType}
                              </span>
                              <button
                                type="button"
                                title="Sao chép mã sự kiện"
                                aria-label={`Sao chép mã sự kiện ${log.eventType}`}
                                onClick={(e) => void copyEventCode(e, log.id, log.eventType)}
                                className="rounded-full p-1 text-slate-400 opacity-0 transition group-hover:opacity-100 hover:bg-slate-200/70 hover:text-navy cursor-pointer"
                              >
                                {copiedId === log.id ? (
                                  <span className="text-[11px] font-bold text-[#12793a]">✓</span>
                                ) : (
                                  <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7">
                                    <rect x="7" y="7" width="10" height="10" rx="1.5" />
                                    <path d="M13 7V4.5A1.5 1.5 0 0 0 11.5 3h-7A1.5 1.5 0 0 0 3 4.5v7A1.5 1.5 0 0 0 4.5 13H7" />
                                  </svg>
                                )}
                              </button>
                            </div>
                            {eventInfo && (
                              <span className="mt-0.5 block max-w-[175px] truncate text-[11px] text-ink-soft" title={eventInfo.name}>
                                {eventInfo.name}
                              </span>
                            )}
                          </td>

                          {/* Người thực hiện */}
                          <td className="whitespace-nowrap px-3 py-3">
                            {actorInfo.isSystem ? (
                              <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-2.5 py-1 text-xs font-semibold text-ink-soft">
                                <svg viewBox="0 0 20 20" className="size-3 text-ink-soft" fill="none" stroke="currentColor" strokeWidth="1.8">
                                  <path d="M3 6h14M3 10h14M3 14h14" />
                                </svg>
                                Hệ thống
                              </span>
                            ) : (
                              <div className="flex items-center gap-1.5" title={actorInfo.email}>
                                <span className="grid size-6 shrink-0 place-items-center rounded-full bg-sky font-display text-[11px] font-bold text-brand">
                                  {actorInfo.email.slice(0, 1).toUpperCase()}
                                </span>
                                <span className="max-w-[125px] xl:max-w-[165px] truncate font-medium text-xs text-navy">
                                  {actorInfo.email}
                                </span>
                              </div>
                            )}
                          </td>

                          {/* Nội dung tóm tắt + HTTP Status + Trace chip */}
                          <td className="min-w-[155px] max-w-[270px] break-words px-3 py-3 text-xs leading-relaxed text-ink-soft">
                            <p className="text-navy/90">
                              {log.message === "Bài viết khớp quy tắc kiểm duyệt tự động." ? "Bài viết bị gắn cờ." : log.message}
                            </p>
                            {(log.statusCode != null || log.traceId) && (
                              <div className="mt-1 flex flex-wrap items-center gap-1.5">
                                {log.statusCode != null && (
                                  <span className={"inline-flex items-center rounded-full px-1.5 py-0.5 font-mono text-[10px] font-bold " + httpStatusBadgeClass(log.statusCode)}>
                                    HTTP {log.statusCode}
                                  </span>
                                )}
                                {log.traceId && (
                                  <button
                                    type="button"
                                    title={`Lọc các sự kiện có mã truy vết: ${log.traceId}`}
                                    onClick={(e) => {
                                      e.stopPropagation()
                                      filterByTrace(log.traceId!)
                                    }}
                                    className="inline-flex max-w-[155px] items-center gap-1 truncate rounded-full border border-slate-200/80 bg-white px-2 py-0.5 font-mono text-[10px] text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-brand cursor-pointer"
                                  >
                                    <span>Truy vết:</span>
                                    <span className="truncate">{log.traceId.slice(0, 10)}</span>
                                  </button>
                                )}
                              </div>
                            )}
                          </td>

                          {/* Nút Xem chi tiết */}
                          <td className="whitespace-nowrap px-3 py-3 text-right">
                            <button
                              type="button"
                              data-log-detail-id={log.id}
                              onClick={(e) => {
                                e.stopPropagation()
                                setOpen(log.id)
                              }}
                              className="inline-flex items-center gap-1 rounded-full border border-slate-200/90 bg-white px-2.5 py-1.5 text-xs font-semibold text-brand shadow-2xs transition hover:border-brand/40 hover:bg-sky/50 cursor-pointer"
                            >
                              <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.8">
                                <path d="M10 12.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5z" />
                                <path d="M2 10s3-5.5 8-5.5 8 5.5 8 5.5-3 5.5-8 5.5-8-5.5-8-5.5z" />
                              </svg>
                              Chi tiết
                            </button>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            ) : (
              <div className="rounded-[24px] border-2 border-dashed border-slate-400/75 bg-snow/70 p-10 text-center">
                <p className="font-display text-base font-bold text-navy">Không có sự kiện phù hợp</p>
                <p className="mx-auto mt-1 max-w-sm text-xs text-ink-soft">
                  {hasFilters ? "Thử điều chỉnh từ khóa, mã sự kiện hoặc khoảng ngày tìm kiếm." : "Hiện chưa có bản ghi nhật ký nào."}
                </p>
                {hasFilters && (
                  <button
                    type="button"
                    onClick={clearAllFilters}
                    className="mt-3 inline-block text-xs font-semibold text-brand hover:underline cursor-pointer"
                  >
                    Xóa bộ lọc
                  </button>
                )}
              </div>
            )}

            {/* Thanh phân trang chuẩn */}
            {totalCount > 0 && (
              <div className="mt-5 flex flex-wrap items-center justify-between gap-4 border-t border-slate-100 pt-4 text-xs">
                {/* Bên trái: Số dòng trên mỗi trang & Thông tin hiển thị */}
                <div className="flex flex-wrap items-center gap-3 text-ink-soft">
                  <div className="flex items-center gap-1.5">
                    <span>Số dòng/trang:</span>
                    <select
                      aria-label="Số dòng trên mỗi trang"
                      value={pageSize}
                      onChange={(e) => {
                        setPageSize(Number(e.target.value))
                        setPage(1)
                      }}
                      className="h-8 rounded-full border border-slate-200/90 bg-white px-3 text-xs font-semibold text-navy outline-none transition focus:border-brand cursor-pointer"
                    >
                      <option value={10}>10</option>
                      <option value={20}>20</option>
                      <option value={50}>50</option>
                      <option value={100}>100</option>
                    </select>
                  </div>
                  <span className="hidden sm:inline text-slate-300">|</span>
                  <span className="text-ink-soft">
                    Hiển thị <b className="font-bold text-navy">{fromIndex}</b> -{" "}
                    <b className="font-bold text-navy">{toIndex}</b> trong tổng số{" "}
                    <b className="font-bold text-navy">{totalCount.toLocaleString("vi-VN")}</b> sự kiện
                  </span>
                </div>

                {/* Bên phải: Cụm nút điều hướng trang */}
                <div className="flex flex-wrap items-center gap-1.5">
                  {/* Nút về trang đầu */}
                  <button
                    type="button"
                    title="Trang đầu"
                    aria-label="Trang đầu"
                    disabled={page <= 1 || query.loading}
                    onClick={() => setPage(1)}
                    className="inline-flex h-8 w-8 items-center justify-center rounded-full border border-slate-200/90 bg-white font-semibold text-ink-soft transition hover:bg-snow hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                  >
                    «
                  </button>

                  {/* Nút trang trước */}
                  <button
                    type="button"
                    title="Trang trước"
                    aria-label="Trang trước"
                    disabled={page <= 1 || query.loading}
                    onClick={() => setPage((p) => Math.max(1, p - 1))}
                    className="inline-flex h-8 items-center justify-center gap-1 rounded-full border border-slate-200/90 bg-white px-3 font-semibold text-ink-soft transition hover:bg-snow hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                  >
                    ‹ Trước
                  </button>

                  {/* Các nút số trang */}
                  {pageNumbers.map((p, idx) =>
                    p === "ellipsis" ? (
                      <span
                        key={`ellipsis-${idx}`}
                        className="inline-flex h-8 w-7 items-center justify-center text-slate-400"
                      >
                        …
                      </span>
                    ) : (
                      <button
                        key={`page-${p}`}
                        type="button"
                        aria-label={`Trang ${p}`}
                        aria-current={p === page ? "page" : undefined}
                        disabled={query.loading}
                        onClick={() => setPage(p)}
                        className={
                          p === page
                            ? "inline-flex h-8 min-w-8 items-center justify-center rounded-full bg-brand px-2.5 font-bold text-white shadow-xs"
                            : "inline-flex h-8 min-w-8 items-center justify-center rounded-full border border-slate-200/90 bg-white px-2.5 font-semibold text-ink-soft transition hover:bg-snow hover:text-navy cursor-pointer"
                        }
                      >
                        {p}
                      </button>
                    ),
                  )}

                  {/* Nút trang sau */}
                  <button
                    type="button"
                    title="Trang sau"
                    aria-label="Trang sau"
                    disabled={page >= totalPages || query.loading}
                    onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                    className="inline-flex h-8 items-center justify-center gap-1 rounded-full border border-slate-200/90 bg-white px-3 font-semibold text-ink-soft transition hover:bg-snow hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                  >
                    Sau ›
                  </button>

                  {/* Nút đến trang cuối */}
                  <button
                    type="button"
                    title="Trang cuối"
                    aria-label="Trang cuối"
                    disabled={page >= totalPages || query.loading}
                    onClick={() => setPage(totalPages)}
                    className="inline-flex h-8 w-8 items-center justify-center rounded-full border border-slate-200/90 bg-white font-semibold text-ink-soft transition hover:bg-snow hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                  >
                    »
                  </button>
                </div>
              </div>
            )}
          </>
        )}
      </Card>

      {/* Drawer xem chi tiết nhật ký */}
      {open != null && (
        <AdminLogDetailsDrawer
          key={open}
          id={open}
          onClose={() => setOpen(null)}
          onFilterTrace={filterByTrace}
        />
      )}

      {/* Modal Bảng tra cứu Mã sự kiện */}
      {showEventCatalogModal && (
        <Modal title="Bảng tra cứu mã sự kiện" onClose={() => setShowEventCatalogModal(false)}>
          <div className="space-y-4">
            <p className="text-xs text-ink-soft leading-relaxed">
              Mã sự kiện là các định danh chuẩn hóa được hệ thống CampusJob tự động ghi vết cho từng thao tác (đăng nhập, sao lưu, thay đổi dữ liệu…). Bạn có thể chọn trực tiếp mã bên dưới để lọc nhanh nhật ký.
            </p>

            {/* Ô tìm kiếm trong modal */}
            <div className="relative">
              <input
                type="text"
                placeholder="Tìm mã sự kiện hoặc mô tả (VD: đăng nhập, sao lưu, hệ thống)…"
                value={catalogSearch}
                onChange={(e) => setCatalogSearch(e.target.value)}
                className="h-10 w-full rounded-full border border-slate-200/90 bg-snow pl-9 pr-4 text-xs text-navy placeholder:text-ink-soft outline-none transition focus:border-brand focus:bg-white focus:ring-2 focus:ring-brand/15"
              />
              <svg viewBox="0 0 20 20" className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-ink-soft" fill="none" stroke="currentColor" strokeWidth="1.8">
                <circle cx="9" cy="9" r="6" />
                <path d="m14 14 3 3" />
              </svg>
            </div>

            {/* Hiển thị sự kiện đang lọc (nếu có) */}
            {eventType && (
              <div className="flex items-center justify-between rounded-2xl border border-brand/25 bg-sky/75 px-3.5 py-2.5">
                <div className="flex items-center gap-2 text-xs">
                  <span className="text-ink-soft">Đang lọc theo:</span>
                  <span className="rounded-full bg-white px-2.5 py-0.5 font-mono font-bold text-brand">{eventType}</span>
                  <span className="text-navy font-medium">({SYSTEM_EVENT_TYPES.find((e) => e.code === eventType)?.name ?? "Sự kiện"})</span>
                </div>
                <button
                  type="button"
                  onClick={() => {
                    setEventType("")
                    setPage(1)
                    setShowEventCatalogModal(false)
                  }}
                  className="rounded-full px-3 py-1 text-xs font-semibold text-danger hover:bg-pink transition cursor-pointer"
                >
                  Bỏ lọc sự kiện này
                </button>
              </div>
            )}

            {/* Tabs danh mục trong modal */}
            <div className="flex flex-wrap items-center gap-1.5 border-b border-slate-100 pb-3 text-xs">
              {[
                ["ALL", "Tất cả"],
                ["Xác thực", "Xác thực & Tài khoản"],
                ["Hệ thống", "Hệ thống & Tác vụ nền"],
                ["Sao lưu", "Sao lưu & Khôi phục"],
                ["Kiểm duyệt", "Kiểm duyệt & Bài viết"],
                ["Ứng tuyển", "Ứng tuyển & Ca làm"],
                ["Thanh toán", "Thanh toán & Gói tin"],
                ["Bảo mật", "Bảo mật"],
              ].map(([catKey, catName]) => {
                const isActive = catalogCategory === catKey
                return (
                  <button
                    key={catKey}
                    type="button"
                    onClick={() => setCatalogCategory(catKey)}
                    className={`rounded-full px-3 py-1.5 font-semibold transition cursor-pointer ${
                      isActive
                        ? "bg-brand text-white shadow-xs"
                        : "bg-snow text-ink-soft hover:bg-sky/50 hover:text-brand"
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
                    className="flex items-center justify-between gap-3 rounded-2xl border border-slate-200/85 bg-snow/75 p-3.5 transition hover:border-brand/40 hover:bg-sky/30"
                  >
                    <div className="min-w-0 flex-1">
                      <div className="flex items-center gap-2">
                        <span className="font-mono text-xs font-bold text-navy">
                          {ev.code}
                        </span>
                        <span className="rounded-full border border-slate-200 bg-white px-2.5 py-0.5 text-[10px] font-semibold text-ink-soft">
                          {ev.category}
                        </span>
                      </div>
                      <p className="mt-1 text-xs font-semibold text-navy">{ev.name}</p>
                      <p className="mt-0.5 text-[11px] text-ink-soft">{ev.description}</p>
                    </div>

                    <button
                      type="button"
                      onClick={(e) => {
                        e.stopPropagation()
                        selectEventCodeFromCatalog(ev.code)
                      }}
                      className={`shrink-0 rounded-full px-3.5 py-1.5 text-xs font-semibold shadow-2xs transition cursor-pointer ${
                        ev.code === eventType
                          ? "bg-navy text-sun"
                          : "bg-brand text-white hover:bg-[#1741b8]"
                      }`}
                    >
                      {ev.code === eventType ? "Đang chọn" : "Chọn lọc mã này"}
                    </button>
                  </div>
                ))
              ) : (
                <p className="py-6 text-center text-xs text-ink-soft">
                  Không tìm thấy mã sự kiện phù hợp với từ khóa "{catalogSearch}".
                </p>
              )}
            </div>

            <div className="flex justify-end border-t border-slate-100 pt-3">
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
