import { useEffect, useMemo, useRef, useState } from "react"

import { AdminShell } from "../../components/admin"
import SearchClearButton from "../../components/SearchClearButton"
import AdminLogDetailsDrawer from "../../components/AdminLogDetailsDrawer"

import { Card, Toggle } from "../../components/seeker"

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
  0: "bg-[#EFF6FF] text-[#1D4ED8]",
  1: "bg-[#FEF3C7] text-[#92400E]",
  2: "bg-[#FEE2E2] text-[#B91C1C]",
  3: "bg-[#B91C1C] text-white",
}

const categoryDotColor: Record<string, string> = {
  "Hệ thống": "bg-[#2563EB]",
  "Xác thực": "bg-[#0D9488]",
  "Thay đổi dữ liệu": "bg-[#6D28D9]",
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
    (signal) => datesValid ? adminApi.logs(params, signal) : Promise.reject(new Error("Vui lòng chọn khoảng ngày hợp lệ.")),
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
        // Thứ tự ổn định theo ID khi nhiều sự kiện trùng giây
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

  const hasFilters = Boolean(draft || search || eventDraft || eventType || category || level || fromDate || toDate)

  return (
    <AdminShell
      active="logs"
      title="Nhật ký hệ thống"
      intro="Tra cứu và giám sát các sự kiện vận hành, xác thực và bảo mật được hệ thống ghi nhận."
      action={
        <div className="flex flex-wrap items-center gap-3">
          {/* Công tắc Tự động làm mới (30s) đặt cạnh nút Làm mới */}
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

          {/* Nút Xuất CSV dạng viền để giữ Tìm kiếm làm CTA chính duy nhất */}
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
                  "Người thực hiện",
                  "Nội dung",
                ],
                ...sortedItems.map((log) => [
                  log.id,
                  log.createdAtUtc,
                  log.eventType,
                  enumLabel(log.category, categories),
                  enumLabel(log.level, levels),
                  log.actorDisplayName || log.actorUserId,
                  log.message,
                ]),
              ])
            }
            className="inline-flex h-10 items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#111827] transition hover:border-[#CBD5E1] hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
          >
            <svg viewBox="0 0 20 20" className="size-4 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M10 3v9m0 0-3-3m3 3 3-3M4 14v2a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1v-2" />
            </svg>
            Xuất CSV
          </button>
        </div>
      }
    >
      <Card>
        {/* Bộ lọc gọn 2 hàng đều nhau, tất cả control cao 40px (h-10) */}
        <form
          className="space-y-3"
          onSubmit={(event) => {
            event.preventDefault()
            setSearch(draft.trim())
            setEventType(eventDraft.trim())
            setCursors([undefined])
          }}
        >
          {/* Hàng 1: Ô tìm kiếm nội dung (rộng nhất) + Mã sự kiện + Nút Tìm kiếm (CTA chính) */}
          <div className="flex flex-wrap items-center gap-2.5">
            <div className="relative min-w-60 flex-1">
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
                placeholder="Tìm theo nội dung nhật ký, người thực hiện…"
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-10 pr-10 text-sm text-[#111827] placeholder:text-[#64748B] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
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

            <div className="relative w-full sm:w-52">
              <input
                ref={eventInputRef}
                aria-label="Mã sự kiện"
                maxLength={100}
                placeholder="Mã sự kiện (VD: JOB_...)"
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3.5 pr-9 font-mono text-xs text-[#111827] placeholder:font-sans placeholder:text-sm placeholder:text-[#64748B] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
                value={eventDraft}
                onChange={(e) => setEventDraft(e.target.value)}
              />
              {(eventDraft || eventType) && (
                <SearchClearButton
                  label="Xóa mã sự kiện"
                  onClear={() => {
                    setEventDraft("")
                    setEventType("")
                    setCursors([undefined])
                    eventInputRef.current?.focus()
                  }}
                />
              )}
            </div>

            <button
              type="submit"
              className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-5 text-sm font-semibold text-white transition-colors hover:bg-[#1D4ED8] cursor-pointer"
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

          {/* Hàng 2: Danh mục, Mức độ, Khoảng ngày (Từ ngày - Đến ngày) và Preset nhanh */}
          <div className="flex flex-wrap items-center gap-2.5 pt-0.5">
            {/* Select Danh mục */}
            <div className="relative">
              <select
                aria-label="Danh mục"
                className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
                value={category}
                onChange={(e) => {
                  setCategory(e.target.value)
                  setCursors([undefined])
                }}
              >
                <option value="">Tất cả danh mục</option>
                {categories.map((label, index) => (
                  <option key={label} value={index}>
                    {label}
                  </option>
                ))}
              </select>
              <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="m5 7.5 5 5 5-5" />
              </svg>
            </div>

            {/* Select Mức độ */}
            <div className="relative">
              <select
                aria-label="Mức độ"
                className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
                value={level}
                onChange={(e) => {
                  setLevel(e.target.value)
                  setCursors([undefined])
                }}
              >
                <option value="">Tất cả mức độ</option>
                {levels.map((label, index) => (
                  <option key={label} value={index}>
                    {label}
                  </option>
                ))}
              </select>
              <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="m5 7.5 5 5 5-5" />
              </svg>
            </div>

            {/* Nhóm Từ ngày – Đến ngày gom chung trong 1 control cao 40px */}
            <div className="flex flex-wrap items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1">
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
              <span className="text-xs text-[#64748B]">→</span>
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

            {/* Preset khoảng thời gian nhanh */}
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
                  className="h-8 rounded-lg border border-[#E2E8F0] bg-white px-2.5 font-medium text-[#64748B] transition hover:border-[#CBD5E1] hover:text-[#111827] cursor-pointer"
                >
                  {label}
                </button>
              ))}
            </div>
          </div>

          {(dateErrors.fromDate || dateErrors.toDate) && (
            <p role="alert" className="text-xs text-[#B91C1C]">
              {dateErrors.fromDate || dateErrors.toDate}
            </p>
          )}
        </form>

        {/* Thanh Chip lọc nhanh theo Mức độ & Tổng số kết quả trên trang */}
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
                  className={`rounded-full border px-3 py-1 text-xs font-semibold transition cursor-pointer ${
                    active
                      ? "border-[#2563EB] bg-[#2563EB] text-white"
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

        <DataState
          loading={query.loading}
          error={query.error}
          retry={query.reload}
        />

        {query.data && (
          <>
            {sortedItems.length > 0 ? (
              <div className="overflow-x-auto rounded-xl border border-[#E2E8F0]">
                <table className="w-full min-w-[780px] text-left text-sm">
                  <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-xs font-semibold uppercase tracking-wide text-[#64748B]">
                    <tr>
                      <th className="w-[145px] whitespace-nowrap px-4 py-3">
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
                      <th className="w-[180px] whitespace-nowrap px-4 py-3">Sự kiện</th>
                      <th className="w-[140px] whitespace-nowrap px-4 py-3">Danh mục</th>
                      <th className="w-[125px] whitespace-nowrap px-4 py-3">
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
                      <th className="w-[135px] whitespace-nowrap px-4 py-3">Người thực hiện</th>
                      <th className="px-4 py-3">Nội dung</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#E2E8F0]">
                    {sortedItems.map((log) => {
                      const catLabel = enumLabel(log.category, categories)
                      const lvlIdx = levelIndex(log.level)
                      const lvlLabel = enumLabel(log.level, levels)
                      const { time, date } = splitDateTimeParts(log.createdAtUtc)
                      const rowHighlight =
                        lvlIdx >= 2
                          ? "border-l-[3px] border-l-[#DC2626] bg-[#FEF2F2]/45 hover:bg-[#FEF2F2]/80"
                          : lvlIdx === 1
                            ? "border-l-[3px] border-l-[#F59E0B] bg-[#FFFBEB]/40 hover:bg-[#FFFBEB]/80"
                            : "hover:bg-[#F8FAFC]"

                      return (
                        <tr
                          key={log.id}
                          onClick={() => setOpen(log.id)}
                          className={`group cursor-pointer transition-colors ${rowHighlight}`}
                        >
                          {/* Thời gian: giờ lớn rõ ràng, ngày nhỏ xám bên dưới, không gãy chữ */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <span className="block font-mono text-xs font-semibold text-[#111827]">{time}</span>
                            <span className="block font-mono text-[11px] text-[#64748B]">{date}</span>
                          </td>

                          {/* Mã sự kiện monospace trung tính + nút sao chép */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <div className="inline-flex items-center gap-1.5">
                              <button
                                type="button"
                                aria-haspopup="dialog"
                                aria-expanded={open === log.id}
                                data-log-detail-id={log.id}
                                onClick={(e) => {
                                  e.stopPropagation()
                                  setOpen(log.id)
                                }}
                                className="rounded-md bg-[#F1F5F9] px-2.5 py-1 font-mono text-xs font-semibold text-[#334155] transition group-hover:bg-[#EFF6FF] group-hover:text-[#2563EB] cursor-pointer"
                              >
                                {log.eventType}
                              </button>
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

                          {/* Danh mục: tag trung tính kèm chấm màu */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <span className="inline-flex items-center gap-1.5 rounded-full bg-[#F1F5F9] px-2.5 py-1 text-xs font-medium text-[#475569]">
                              <span className={`size-1.5 rounded-full ${categoryDotColor[catLabel] ?? "bg-[#64748B]"}`} />
                              {catLabel}
                            </span>
                          </td>

                          {/* Mức độ: badge màu theo mức độ */}
                          <td className="whitespace-nowrap px-4 py-3">
                            <span className={`inline-flex items-center rounded-full px-2.5 py-1 text-xs font-semibold ${levelBadgeStyle[lvlIdx] ?? levelBadgeStyle[0]}`}>
                              {lvlLabel}
                            </span>
                          </td>

                          {/* Người thực hiện */}
                          <td className="whitespace-nowrap px-4 py-3 text-xs font-medium text-[#111827]">
                            {log.actorDisplayName || log.actorUserId || "Hệ thống"}
                          </td>

                          {/* Nội dung */}
                          <td className="min-w-[240px] max-w-md break-words px-4 py-3 text-xs leading-relaxed text-[#334155]">
                            {log.message}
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
                  {hasFilters ? "Thử điều chỉnh từ khóa, mức độ hoặc khoảng ngày tìm kiếm." : "Hiện chưa có bản ghi nhật ký nào."}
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
      {open != null && (
        <AdminLogDetailsDrawer key={open} id={open} onClose={() => setOpen(null)} />
      )}
    </AdminShell>
  )
}
