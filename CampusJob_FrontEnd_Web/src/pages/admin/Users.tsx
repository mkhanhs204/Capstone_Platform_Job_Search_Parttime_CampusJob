import { useCallback, useEffect, useId, useMemo, useRef, useState } from "react"
import { AdminShell, roleLabel, showAdminToast, statusLabel } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Modal, areaCls, initials } from "../../components/seeker"
import { Button, Field, PasswordField } from "../../components/ui"
import {
  usersApi,
  getErrorMessage,
  normalizeUserRole,
  normalizeUserStatus,
  formatUtcDateVi,
  formatUtcDateTimeVi,
  type UserAccountDto,
  type UserAccountDetailDto,
  type UserAccountRole,
  type UserAccountStatus,
  type UserGender,
} from "../../api"
import { aactions, type AcctStatus, type SysUser } from "../../store"

const DEFAULT_PAGE_SIZE = 10
const PAGE_SIZE_OPTIONS = [5, 10, 20, 50] as const
const settable: Exclude<AcctStatus, "PENDING_VERIFICATION">[] = ["ACTIVE", "SUSPENDED", "BLOCKED", "DEACTIVATED"]
const roles: SysUser["role"][] = ["JOBSEEKER", "RECRUITER", "MANAGER"]
const mail = /^\S+@\S+\.\S+$/

const genderLabel: Record<string, string> = {
  MALE: "Nam",
  FEMALE: "Nữ",
  OTHER: "Khác",
}

const roleBadgeStyle: Record<SysUser["role"], string> = {
  JOBSEEKER: "bg-sky text-brand",
  RECRUITER: "bg-lilac text-[#5b34c9]",
  MANAGER: "bg-butter text-[#8a6a00]",
}

const roleDotStyle: Record<SysUser["role"], string> = {
  JOBSEEKER: "bg-brand",
  RECRUITER: "bg-[#7c3aed]",
  MANAGER: "bg-[#d97706]",
}

const statusDotStyle: Record<AcctStatus, string> = {
  ACTIVE: "bg-emerald-500",
  PENDING_VERIFICATION: "bg-amber-500",
  SUSPENDED: "bg-amber-500",
  BLOCKED: "bg-rose-500",
  DEACTIVATED: "bg-slate-400",
}

type FormSelectOption<T extends string> = {
  value: T
  label: string
  dotColor?: string
}

function FormSelectDropdown<T extends string>({
  label,
  value,
  options,
  onChange,
  hint,
  error,
}: {
  label: string
  value: T
  options: FormSelectOption<T>[]
  onChange: (val: T) => void
  hint?: string
  error?: string
}) {
  const [open, setOpen] = useState(false)
  const [openUp, setOpenUp] = useState(false)
  const rootRef = useRef<HTMLDivElement>(null)
  const triggerRef = useRef<HTMLButtonElement>(null)
  const labelId = useId()
  const listboxId = useId()
  const descId = error || hint ? `${listboxId}-desc` : undefined

  const selectedOption = options.find((o) => o.value === value) ?? options[0]

  useEffect(() => {
    if (!open) return
    const handleOutside = (e: Event) => {
      if (e.target instanceof Node && !rootRef.current?.contains(e.target)) {
        setOpen(false)
      }
    }
    const handleEscape = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.preventDefault()
        e.stopPropagation()
        setOpen(false)
        triggerRef.current?.focus()
      }
    }
    document.addEventListener("pointerdown", handleOutside)
    document.addEventListener("focusin", handleOutside)
    window.addEventListener("keydown", handleEscape, true)
    return () => {
      document.removeEventListener("pointerdown", handleOutside)
      document.removeEventListener("focusin", handleOutside)
      window.removeEventListener("keydown", handleEscape, true)
    }
  }, [open])

  const toggleMenu = () => {
    if (!open && rootRef.current) {
      const rect = rootRef.current.getBoundingClientRect()
      const spaceBelow = window.innerHeight - rect.bottom
      const estimatedHeight = options.length * 40 + 20
      setOpenUp(spaceBelow < estimatedHeight && rect.top > spaceBelow)
    }
    setOpen((prev) => !prev)
  }

  const handleKeyDown = (e: React.KeyboardEvent<HTMLButtonElement>) => {
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault()
      if (!open) {
        toggleMenu()
        return
      }
      const currentIdx = options.findIndex((o) => o.value === value)
      const delta = e.key === "ArrowDown" ? 1 : -1
      const nextIdx = (currentIdx + delta + options.length) % options.length
      onChange(options[nextIdx].value)
    }
  }

  return (
    <div className="block" ref={rootRef}>
      <span id={labelId} className="mb-1.5 block text-sm font-semibold text-ink">
        {label}
      </span>
      <div className="relative">
        <button
          ref={triggerRef}
          type="button"
          aria-labelledby={labelId}
          aria-haspopup="listbox"
          aria-expanded={open}
          aria-controls={open ? listboxId : undefined}
          aria-describedby={descId}
          onClick={toggleMenu}
          onKeyDown={handleKeyDown}
          className={`flex w-full items-center justify-between gap-2.5 rounded-xl border-2 px-3.5 py-2.5 text-left text-sm leading-5 text-ink transition-all cursor-pointer focus:outline-none focus-visible:outline-none ${
            error
              ? "border-danger bg-snow focus-visible:ring-4 focus-visible:ring-danger/10"
              : open
                ? "border-brand bg-white ring-4 ring-brand/10"
                : "border-rule bg-snow hover:border-slate-300 hover:bg-white focus-visible:border-brand focus-visible:bg-white focus-visible:ring-4 focus-visible:ring-brand/10"
          }`}
        >
          <span className="flex min-w-0 items-center gap-2.5">
            {selectedOption?.dotColor && (
              <span className={`size-2.5 shrink-0 rounded-full ${selectedOption.dotColor}`} aria-hidden="true" />
            )}
            <span className="truncate font-medium">{selectedOption?.label}</span>
          </span>
          <svg
            viewBox="0 0 20 20"
            className={`size-4 shrink-0 transition-transform duration-150 ${
              open ? "rotate-180 text-brand" : "text-ink-soft"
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
            id={listboxId}
            role="listbox"
            aria-labelledby={labelId}
            className={`absolute left-0 z-40 w-full rounded-2xl border border-slate-200/90 bg-white p-1.5 shadow-[0_18px_40px_-12px_rgba(15,23,42,0.2)] ring-1 ring-slate-900/5 ${
              openUp ? "bottom-full mb-2" : "top-full mt-2"
            }`}
          >
            {options.map((option) => {
              const isSelected = option.value === value
              return (
                <button
                  key={option.value || "__empty"}
                  type="button"
                  role="option"
                  aria-selected={isSelected}
                  onClick={() => {
                    onChange(option.value)
                    setOpen(false)
                    triggerRef.current?.focus()
                  }}
                  className={`flex w-full items-center justify-between gap-2.5 rounded-xl px-3 py-2 text-left text-sm transition-colors cursor-pointer ${
                    isSelected
                      ? "bg-sky/80 font-semibold text-brand"
                      : "font-medium text-navy hover:bg-snow"
                  }`}
                >
                  <span className="flex min-w-0 items-center gap-2.5">
                    {option.dotColor && (
                      <span className={`size-2 shrink-0 rounded-full ${option.dotColor}`} aria-hidden="true" />
                    )}
                    <span className="truncate">{option.label}</span>
                  </span>
                  {isSelected && (
                    <svg
                      viewBox="0 0 20 20"
                      className="size-4 shrink-0 text-brand"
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
      {error ? (
        <span id={descId} className="mt-1 block text-xs text-danger">
          {error}
        </span>
      ) : hint ? (
        <span id={descId} className="mt-1 block text-xs text-ink-soft">
          {hint}
        </span>
      ) : null}
    </div>
  )
}

const roleSelectOptions: FormSelectOption<UserAccountRole>[] = roles.map((r) => ({
  value: r,
  label: roleLabel[r],
  dotColor: roleDotStyle[r],
}))

const genderSelectOptions: FormSelectOption<"" | UserGender>[] = [
  { value: "", label: "Chưa cập nhật" },
  { value: "MALE", label: "Nam" },
  { value: "FEMALE", label: "Nữ" },
  { value: "OTHER", label: "Khác" },
]

type SortKey = "name" | "role" | "createdAt" | "status"
type SortDir = "asc" | "desc"

function shortenMiddleOrEnd(text: string, max = 16) {
  const clean = text.trim()
  if (clean.length <= max) return clean
  return `${clean.slice(0, max)}...`
}

function formatAccountSubtext(username: string, email: string) {
  if (!email) return shortenMiddleOrEnd(username, 22)
  if (!username) return shortenMiddleOrEnd(email, 28)
  return `${shortenMiddleOrEnd(username, 15)} · ${shortenMiddleOrEnd(email, 26)}`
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
        className={`inline-flex h-10 items-center justify-between gap-2.5 rounded-full border px-4 text-sm font-semibold transition cursor-pointer ${
          value
            ? "border-brand/40 bg-sky/55 text-brand shadow-2xs ring-2 ring-brand/10"
            : open
              ? "border-brand bg-white text-navy ring-2 ring-brand/15"
              : "border-slate-200/90 bg-slate-50/70 text-navy hover:border-slate-300 hover:bg-white"
        }`}
      >
        <span>{displayLabel}</span>
        <svg
          viewBox="0 0 20 20"
          className={`size-4 shrink-0 text-ink-soft transition-transform duration-150 ${
            open ? "rotate-180 text-brand" : ""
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
          className="absolute left-0 top-full z-40 mt-1.5 min-w-48 w-max rounded-2xl border border-slate-200/85 bg-white p-1.5 shadow-xl"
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
                className={`flex w-full items-center justify-between gap-3 rounded-xl px-3.5 py-2 text-xs font-semibold transition cursor-pointer ${
                  isSelected
                    ? "bg-sky text-brand"
                    : "text-navy hover:bg-snow"
                }`}
              >
                <span>{option.label}</span>
                {isSelected && (
                  <svg
                    viewBox="0 0 20 20"
                    className="size-4 shrink-0 text-brand"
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

const roleFilterOptions: { value: "" | SysUser["role"]; label: string }[] = [
  { value: "", label: "Mọi vai trò" },
  { value: "JOBSEEKER", label: "Sinh viên" },
  { value: "RECRUITER", label: "Nhà tuyển dụng" },
  { value: "MANAGER", label: "Quản lý" },
]

const statusFilterOptions: { value: "" | AcctStatus; label: string }[] = [
  { value: "", label: "Mọi trạng thái" },
  { value: "ACTIVE", label: "Hoạt động" },
  { value: "PENDING_VERIFICATION", label: "Chờ xác minh" },
  { value: "SUSPENDED", label: "Tạm khóa" },
  { value: "BLOCKED", label: "Đã chặn" },
  { value: "DEACTIVATED", label: "Vô hiệu" },
]

function SortIcon({ active, dir }: { active: boolean; dir: SortDir }) {
  return (
    <svg
      viewBox="0 0 16 16"
      className={`size-3.5 shrink-0 transition-colors ${active ? "text-brand" : "text-slate-400 group-hover:text-ink-soft"}`}
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {active ? (
        dir === "asc" ? (
          <path d="m4.5 9.5 3.5-3.5 3.5 3.5" />
        ) : (
          <path d="m4.5 6.5 3.5 3.5 3.5-3.5" />
        )
      ) : (
        <>
          <path d="m5 6 3-3 3 3" />
          <path d="m5 10 3 3 3-3" />
        </>
      )}
    </svg>
  )
}

export default function Users() {
  const [q, setQ] = useState("")
  const [debouncedQ, setDebouncedQ] = useState("")
  const [role, setRole] = useState<"" | UserAccountRole>("")
  const [st, setSt] = useState<"" | UserAccountStatus>("")
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(DEFAULT_PAGE_SIZE)

  const [sortKey, setSortKey] = useState<SortKey>("createdAt")
  const [sortDir, setSortDir] = useState<SortDir>("desc")

  const [rows, setRows] = useState<UserAccountDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState("")
  const requestSeqRef = useRef(0)

  const [viewId, setViewId] = useState<string | null>(null)
  const [detail, setDetail] = useState<UserAccountDetailDto | null>(null)
  const [detailLoading, setDetailLoading] = useState(false)
  const [detailError, setDetailError] = useState("")

  const [mode, setMode] = useState<null | "create" | "edit" | "status">(null)

  useEffect(() => {
    const trimmed = q.trim()
    if (trimmed === debouncedQ) return
    const timer = setTimeout(() => {
      setDebouncedQ(trimmed)
      setPage(1)
    }, 300)
    return () => clearTimeout(timer)
  }, [q, debouncedQ])

  const loadUsers = useCallback(
    async (targetPage = page, targetPageSize = pageSize) => {
      const seq = ++requestSeqRef.current
      setLoading(true)
      setLoadError("")
      try {
        const res = await usersApi.getUsers({
          search: debouncedQ || undefined,
          role: role || undefined,
          status: st || undefined,
          pageNumber: targetPage,
          pageSize: targetPageSize,
        })
        if (seq !== requestSeqRef.current) return
        const computedPages = Math.max(1, res.totalPages || Math.ceil(res.totalCount / targetPageSize))
        if (targetPage > computedPages && res.totalCount > 0) {
          setPage(computedPages)
          return
        }
        setRows(res.items)
        setTotalCount(res.totalCount)
        setTotalPages(computedPages)
      } catch (err) {
        if (seq !== requestSeqRef.current) return
        setLoadError(getErrorMessage(err))
      } finally {
        if (seq === requestSeqRef.current) {
          setLoading(false)
        }
      }
    },
    [debouncedQ, role, st, page, pageSize],
  )

  useEffect(() => {
    void loadUsers(page, pageSize)
  }, [loadUsers, page, pageSize])

  const fromIndex = totalCount === 0 ? 0 : (page - 1) * pageSize + 1
  const toIndex = totalCount === 0 ? 0 : Math.min(page * pageSize, totalCount)

  const pageNumbers = useMemo<(number | "ellipsis")[]>(() => {
    if (totalPages <= 7) {
      return Array.from({ length: totalPages }, (_, i) => i + 1)
    }
    const pages: (number | "ellipsis")[] = []
    if (page <= 4) {
      for (let i = 1; i <= 5; i++) pages.push(i)
      pages.push("ellipsis", totalPages)
    } else if (page >= totalPages - 3) {
      pages.push(1, "ellipsis")
      for (let i = totalPages - 4; i <= totalPages; i++) pages.push(i)
    } else {
      pages.push(1, "ellipsis", page - 1, page, page + 1, "ellipsis", totalPages)
    }
    return pages
  }, [page, totalPages])

  const sortedRows = useMemo(() => {
    const indexed = rows.map((item, idx) => ({ item, idx }))
    indexed.sort((a, b) => {
      let cmp = 0
      if (sortKey === "name") {
        const nameA = (a.item.fullName || a.item.username || "").toLowerCase()
        const nameB = (b.item.fullName || b.item.username || "").toLowerCase()
        cmp = nameA.localeCompare(nameB, "vi")
      } else if (sortKey === "role") {
        const roleA = roleLabel[normalizeUserRole(a.item.role)] || ""
        const roleB = roleLabel[normalizeUserRole(b.item.role)] || ""
        cmp = roleA.localeCompare(roleB, "vi")
      } else if (sortKey === "status") {
        const stA = statusLabel[normalizeUserStatus(a.item.accountStatus)]?.[0] || ""
        const stB = statusLabel[normalizeUserStatus(b.item.accountStatus)]?.[0] || ""
        cmp = stA.localeCompare(stB, "vi")
      } else {
        const timeA = a.item.createdAtUtc ? new Date(a.item.createdAtUtc).getTime() : 0
        const timeB = b.item.createdAtUtc ? new Date(b.item.createdAtUtc).getTime() : 0
        cmp = timeA - timeB
        if (cmp === 0) {
          cmp = a.idx - b.idx
        }
      }
      return sortDir === "asc" ? cmp : -cmp
    })
    return indexed.map((entry) => entry.item)
  }, [rows, sortKey, sortDir])

  const toggleSort = (key: SortKey) => {
    if (sortKey === key) {
      setSortDir((prev) => (prev === "asc" ? "desc" : "asc"))
    } else {
      setSortKey(key)
      setSortDir(key === "createdAt" ? "desc" : "asc")
    }
  }

  const openDetail = useCallback(async (id: string) => {
    setViewId(id)
    setMode(null)
    setDetail(null)
    setDetailError("")
    setDetailLoading(true)
    try {
      const dto = await usersApi.getUserDetail(id)
      setDetail(dto)
    } catch (err) {
      setDetailError(getErrorMessage(err))
    } finally {
      setDetailLoading(false)
    }
  }, [])

  const openQuickEdit = useCallback(async (id: string) => {
    setViewId(id)
    setDetail(null)
    setDetailError("")
    setDetailLoading(true)
    try {
      const dto = await usersApi.getUserDetail(id)
      setDetail(dto)
      setMode("edit")
    } catch (err) {
      setDetailError(getErrorMessage(err))
      setMode(null)
    } finally {
      setDetailLoading(false)
    }
  }, [])

  const openQuickStatus = useCallback((id: string) => {
    setViewId(id)
    setMode("status")
  }, [])

  const refreshAfterMutation = useCallback(
    async (reloadDetailId?: string) => {
      await Promise.all([
        loadUsers(page),
        aactions.fetchUsers(),
        reloadDetailId ? usersApi.getUserDetail(reloadDetailId).then(setDetail).catch(() => {}) : Promise.resolve(),
      ])
    },
    [loadUsers, page],
  )

  const clearFilters = () => {
    setQ("")
    setDebouncedQ("")
    setRole("")
    setSt("")
    setPage(1)
  }

  const hasFilters = Boolean(q.trim() || role || st)
  const selectedSummary = rows.find((u) => u.id === viewId)
  const activeRole = normalizeUserRole(detail?.role ?? selectedSummary?.role)
  const activeStatus = normalizeUserStatus(detail?.accountStatus ?? selectedSummary?.accountStatus)
  const activeName = (detail?.fullName ?? selectedSummary?.fullName) || (detail?.username ?? selectedSummary?.username) || ""
  const activeUsername = detail?.username ?? selectedSummary?.username ?? ""
  const activeEmail = detail?.email ?? selectedSummary?.email ?? ""

  return (
    <AdminShell
      active="users"
      title="Quản lý người dùng"
      intro="Quản trị tài khoản Sinh viên, Nhà tuyển dụng và Quản lý."
    >
      {/* Thanh tìm kiếm, bộ lọc và nút Tạo tài khoản phong cách Manager */}
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-[24px] border-2 border-slate-400/80 bg-white p-3.5 shadow-[0_14px_32px_-26px_rgba(29,78,216,.35)]">
        <div className="flex flex-1 flex-wrap items-center gap-2.5">
          {/* Ô tìm kiếm có icon kính lúp */}
          <div className="relative w-full sm:w-80">
            <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-ink-soft">
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <circle cx="11" cy="11" r="7" />
                <path d="m20 20-3.5-3.5" />
              </svg>
            </span>
            <input
              aria-label="Tìm tài khoản"
              placeholder="Tìm theo tên, tên đăng nhập, email…"
              value={q}
              onChange={(e) => setQ(e.target.value)}
              className="h-10 w-full rounded-full border border-slate-200/90 bg-slate-50/70 pl-10 pr-9 text-sm text-navy placeholder:text-ink-soft outline-none transition focus:border-brand focus:bg-white focus:ring-2 focus:ring-brand/15"
            />
            {q && (
              <button
                type="button"
                aria-label="Xóa từ khóa tìm kiếm"
                onClick={() => {
                  setQ("")
                  setDebouncedQ("")
                  setPage(1)
                }}
                className="absolute right-3 top-1/2 -translate-y-1/2 text-ink-soft hover:text-navy cursor-pointer"
              >
                <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round">
                  <path d="m5 5 10 10M15 5 5 15" />
                </svg>
              </button>
            )}
          </div>

          {/* Dropdown Lọc vai trò */}
          <CustomFilterDropdown
            label="Mọi vai trò"
            value={role}
            options={roleFilterOptions}
            onChange={(val) => {
              setRole(val as typeof role)
              setPage(1)
            }}
          />

          {/* Dropdown Lọc trạng thái */}
          <CustomFilterDropdown
            label="Mọi trạng thái"
            value={st}
            options={statusFilterOptions}
            onChange={(val) => {
              setSt(val as typeof st)
              setPage(1)
            }}
          />

          {/* Nút Xóa bộ lọc khi đang lọc */}
          {hasFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="inline-flex h-10 items-center gap-1.5 rounded-full border border-slate-200/90 bg-white px-3.5 text-xs font-semibold text-ink-soft transition hover:border-slate-300 hover:bg-snow hover:text-navy cursor-pointer"
            >
              <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round">
                <path d="m5 5 10 10M15 5 5 15" />
              </svg>
              Xóa bộ lọc
            </button>
          )}
        </div>

        {/* Nút Tạo tài khoản */}
        <button
          type="button"
          onClick={() => {
            setViewId(null)
            setDetail(null)
            setMode("create")
          }}
          className="inline-flex h-10 items-center justify-center gap-2 rounded-full bg-brand px-5 text-sm font-semibold text-white shadow-[0_8px_20px_-8px_rgba(29,78,216,.7)] transition hover:bg-[#1741b8] cursor-pointer"
        >
          <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
            <path d="M10 4v12M4 10h12" />
          </svg>
          Tạo tài khoản
        </button>
      </div>

      {/* Thanh thông tin tổng số kết quả */}
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2 text-xs text-ink-soft">
        <span className="inline-flex items-center gap-1.5 rounded-full border border-slate-200/85 bg-snow px-3 py-1 font-medium">
          {loading && rows.length === 0 ? (
            "Đang tải danh sách tài khoản…"
          ) : (
            <>
              Tổng cộng <b className="font-bold text-navy tabular-nums">{totalCount.toLocaleString("vi-VN")}</b> tài khoản
              {totalPages > 1 && (
                <>
                  <span className="text-slate-300" aria-hidden="true">·</span>
                  <span>
                    Trang <b className="font-bold text-navy tabular-nums">{page}</b>/{totalPages}
                  </span>
                </>
              )}
            </>
          )}
        </span>
      </div>

      {loadError && (
        <div role="alert" className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/80 px-4 py-3 text-sm text-danger">
          <span>{loadError}</span>
          <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => loadUsers(page)}>
            Thử lại
          </Button>
        </div>
      )}

      {loading && rows.length === 0 ? (
        <Card className="py-12 text-center text-sm text-ink-soft">Đang tải danh sách người dùng từ máy chủ…</Card>
      ) : sortedRows.length > 0 ? (
        <Card className="!p-0 overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[680px] text-left text-sm">
              <thead className="border-b border-slate-200/80 bg-snow text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                <tr>
                  <th className="py-3.5 pl-4 pr-3">
                    <button
                      type="button"
                      onClick={() => toggleSort("name")}
                      className="group inline-flex items-center gap-1.5 font-bold uppercase tracking-wider text-ink-soft hover:text-navy cursor-pointer"
                    >
                      Tài khoản
                      <SortIcon active={sortKey === "name"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="py-3.5 pr-3">
                    <button
                      type="button"
                      onClick={() => toggleSort("role")}
                      className="group inline-flex items-center gap-1.5 font-bold uppercase tracking-wider text-ink-soft hover:text-navy cursor-pointer"
                    >
                      Vai trò
                      <SortIcon active={sortKey === "role"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="py-3.5 pr-3">
                    <button
                      type="button"
                      onClick={() => toggleSort("createdAt")}
                      className="group inline-flex items-center gap-1.5 font-bold uppercase tracking-wider text-ink-soft hover:text-navy cursor-pointer"
                    >
                      Ngày tạo
                      <SortIcon active={sortKey === "createdAt"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="py-3.5 pr-3">
                    <button
                      type="button"
                      onClick={() => toggleSort("status")}
                      className="group inline-flex items-center gap-1.5 font-bold uppercase tracking-wider text-ink-soft hover:text-navy cursor-pointer"
                    >
                      Trạng thái
                      <SortIcon active={sortKey === "status"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="pl-3 pr-4 py-3.5 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className={`divide-y divide-slate-100 transition-opacity ${loading ? "opacity-60" : ""}`}>
                {sortedRows.map((u) => {
                  const r = normalizeUserRole(u.role)
                  const s = normalizeUserStatus(u.accountStatus)
                  const displayName = u.fullName || u.username

                  return (
                    <tr
                      key={u.id}
                      onClick={() => openDetail(u.id)}
                      className="group cursor-pointer transition-colors hover:bg-sky/25"
                    >
                      <td className="py-3.5 pl-4 pr-3">
                        <div className="flex items-center gap-2.5">
                          <span className={`grid size-9 shrink-0 place-items-center rounded-full font-display text-xs font-bold ${roleBadgeStyle[r]}`}>
                            {initials(displayName)}
                          </span>
                          <div className="min-w-0 max-w-[175px] xl:max-w-[235px]">
                            <span
                              title={displayName}
                              className="block truncate font-semibold text-navy"
                            >
                              {displayName}
                            </span>
                            <span
                              title={[u.username, u.email].filter(Boolean).join(" · ")}
                              className="block truncate text-xs text-ink-soft"
                            >
                              {formatAccountSubtext(u.username, u.email)}
                            </span>
                          </div>
                        </div>
                      </td>
                      <td className="py-3.5 pr-3 whitespace-nowrap">
                        <span className={`inline-flex items-center rounded-full px-3 py-1 text-xs font-bold ${roleBadgeStyle[r]}`}>
                          {roleLabel[r]}
                        </span>
                      </td>
                      <td className="py-3.5 pr-3 whitespace-nowrap font-mono text-xs text-ink-soft">
                        {formatUtcDateVi(u.createdAtUtc)}
                      </td>
                      <td className="py-3.5 pr-3 whitespace-nowrap">
                        <Pill t={statusLabel[s]} />
                      </td>
                      <td className="whitespace-nowrap pl-3 pr-4 py-3.5 text-right" onClick={(e) => e.stopPropagation()}>
                        {(() => {
                          const isRestricted = s === "BLOCKED" || s === "SUSPENDED" || s === "DEACTIVATED"
                          return (
                            <div className="inline-flex items-center gap-0.5 rounded-full border border-rule bg-snow/90 p-1 transition-colors group-hover:border-slate-200 group-hover:bg-white">
                              {/* Xem chi tiết */}
                              <button
                                type="button"
                                onClick={() => openDetail(u.id)}
                                title="Xem hồ sơ chi tiết"
                                className="inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-semibold text-brand transition-colors hover:bg-sky/80 cursor-pointer"
                              >
                                <svg viewBox="0 0 20 20" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                  <path d="M10 4.5C6 4.5 2.73 7 1.5 10c1.23 3 4.5 5.5 8.5 5.5s7.27-2.5 8.5-5.5c-1.23-3-4.5-5.5-8.5-5.5Z" />
                                  <circle cx="10" cy="10" r="2.5" />
                                </svg>
                                <span>Chi tiết</span>
                              </button>

                              <span className="h-3.5 w-px shrink-0 bg-rule" aria-hidden="true" />

                              {/* Chỉnh sửa */}
                              <button
                                type="button"
                                onClick={() => void openQuickEdit(u.id)}
                                title="Chỉnh sửa thông tin tài khoản"
                                className="inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-semibold text-navy/80 transition-colors hover:bg-mist/80 hover:text-navy cursor-pointer"
                              >
                                <svg viewBox="0 0 20 20" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                  <path d="M13.5 3.5a2.1 2.1 0 0 1 3 3L6 17l-4 1 1-4Z" />
                                </svg>
                                <span>Sửa</span>
                              </button>

                              <span className="h-3.5 w-px shrink-0 bg-rule" aria-hidden="true" />

                              {/* Đổi trạng thái / Khóa / Mở khóa */}
                              <button
                                type="button"
                                onClick={() => openQuickStatus(u.id)}
                                title={isRestricted ? "Mở khóa / Cập nhật trạng thái" : "Đổi trạng thái / Khóa tài khoản"}
                                className={`inline-flex w-[92px] shrink-0 items-center justify-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-1.5 text-xs font-semibold transition-colors cursor-pointer ${
                                  isRestricted
                                    ? "bg-mint/75 text-[#12793a] hover:bg-mint"
                                    : "text-ink-soft hover:bg-butter hover:text-[#8a6a00]"
                                }`}
                              >
                                <svg viewBox="0 0 20 20" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                  <rect x="4" y="9" width="12" height="8" rx="2" />
                                  <path d={isRestricted ? "M7 9V6a3 3 0 0 1 6 0" : "M7 9V6a3 3 0 0 1 6 0v3"} />
                                </svg>
                                <span>{isRestricted ? "Mở khóa" : "Khóa"}</span>
                              </button>
                            </div>
                          )
                        })()}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>

          {/* Thanh phân trang chuẩn đồng bộ Admin */}
          {totalCount > 0 && (
            <nav
              aria-label="Phân trang danh sách tài khoản"
              className="flex flex-wrap items-center justify-between gap-4 border-t border-slate-200/80 bg-snow/60 px-4 py-3.5 text-xs sm:px-5"
            >
              {/* Bên trái: Số dòng/trang & Phạm vi hiển thị */}
              <div className="flex flex-wrap items-center gap-3 text-ink-soft">
                <div className="flex items-center gap-1.5">
                  <span>Số dòng/trang:</span>
                  <div className="relative">
                    <select
                      aria-label="Số dòng trên mỗi trang"
                      value={pageSize}
                      disabled={loading}
                      onChange={(e) => {
                        setPageSize(Number(e.target.value))
                        setPage(1)
                      }}
                      className="h-8 appearance-none rounded-full border border-slate-200/90 bg-white pl-3 pr-7 text-xs font-semibold text-navy outline-none transition hover:border-slate-300 focus:border-brand focus:ring-2 focus:ring-brand/15 disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
                    >
                      {PAGE_SIZE_OPTIONS.map((size) => (
                        <option key={size} value={size}>
                          {size}
                        </option>
                      ))}
                    </select>
                    <svg
                      viewBox="0 0 20 20"
                      className="pointer-events-none absolute right-2 top-1/2 size-3.5 -translate-y-1/2 text-ink-soft"
                      fill="none"
                      stroke="currentColor"
                      strokeWidth="1.8"
                      strokeLinecap="round"
                      strokeLinejoin="round"
                      aria-hidden="true"
                    >
                      <path d="m5 7.5 5 5 5-5" />
                    </svg>
                  </div>
                </div>
                <span className="hidden sm:inline text-slate-300" aria-hidden="true">|</span>
                <span className="text-ink-soft">
                  Hiển thị{" "}
                  <b className="font-bold text-navy tabular-nums">
                    {fromIndex === toIndex ? fromIndex : `${fromIndex}–${toIndex}`}
                  </b>{" "}
                  trong tổng số{" "}
                  <b className="font-bold text-navy tabular-nums">{totalCount.toLocaleString("vi-VN")}</b> tài khoản
                </span>
              </div>

              {/* Bên phải: Cụm nút điều hướng trang */}
              <div className="flex flex-wrap items-center gap-1.5">
                <button
                  type="button"
                  title="Trang đầu"
                  aria-label="Trang đầu"
                  disabled={page <= 1 || loading}
                  onClick={() => setPage(1)}
                  className="inline-flex h-8 w-8 items-center justify-center rounded-full border border-slate-200/90 bg-white font-semibold text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                >
                  «
                </button>
                <button
                  type="button"
                  title="Trang trước"
                  aria-label="Trang trước"
                  disabled={page <= 1 || loading}
                  onClick={() => setPage((p) => Math.max(1, p - 1))}
                  className="inline-flex h-8 items-center justify-center gap-1 rounded-full border border-slate-200/90 bg-white px-3 font-semibold text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                >
                  ‹ Trước
                </button>

                {pageNumbers.map((p, idx) =>
                  p === "ellipsis" ? (
                    <span
                      key={`ellipsis-${idx}`}
                      className="inline-flex h-8 w-7 items-center justify-center text-slate-400 select-none"
                    >
                      …
                    </span>
                  ) : (
                    <button
                      key={`page-${p}`}
                      type="button"
                      aria-label={`Trang ${p}`}
                      aria-current={p === page ? "page" : undefined}
                      disabled={loading}
                      onClick={() => setPage(p)}
                      className={
                        p === page
                          ? "inline-flex h-8 min-w-8 items-center justify-center rounded-full bg-brand px-2.5 font-bold text-white shadow-[0_6px_14px_-6px_rgba(29,78,216,.65)] tabular-nums"
                          : "inline-flex h-8 min-w-8 items-center justify-center rounded-full border border-slate-200/90 bg-white px-2.5 font-semibold text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer tabular-nums"
                      }
                    >
                      {p}
                    </button>
                  ),
                )}

                <button
                  type="button"
                  title="Trang sau"
                  aria-label="Trang sau"
                  disabled={page >= totalPages || loading}
                  onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                  className="inline-flex h-8 items-center justify-center gap-1 rounded-full border border-slate-200/90 bg-white px-3 font-semibold text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                >
                  Sau ›
                </button>
                <button
                  type="button"
                  title="Trang cuối"
                  aria-label="Trang cuối"
                  disabled={page >= totalPages || loading}
                  onClick={() => setPage(totalPages)}
                  className="inline-flex h-8 w-8 items-center justify-center rounded-full border border-slate-200/90 bg-white font-semibold text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
                >
                  »
                </button>
              </div>
            </nav>
          )}
        </Card>
      ) : (
        <div className="rounded-[28px] border-2 border-dashed border-slate-400/75 bg-snow/70 p-10 text-center">
          <p className="font-display text-lg font-bold text-navy">Không tìm thấy tài khoản</p>
          <p className="mx-auto mt-1.5 max-w-sm text-sm text-ink-soft">
            {hasFilters ? "Thử bỏ bớt bộ lọc hoặc đổi từ khóa tìm kiếm." : "Hiện chưa có tài khoản nào trong hệ thống."}
          </p>
          {hasFilters && (
            <button type="button" onClick={clearFilters} className="mt-4 inline-block text-sm font-semibold text-brand hover:underline cursor-pointer">
              Xóa bộ lọc
            </button>
          )}
        </div>
      )}

      {viewId && !mode && (
        <UserDetailModal
          detail={detail}
          loading={detailLoading}
          error={detailError}
          activeRole={activeRole}
          activeStatus={activeStatus}
          activeName={activeName}
          activeUsername={activeUsername}
          activeEmail={activeEmail}
          fallbackCreatedAt={selectedSummary?.createdAtUtc}
          onClose={() => {
            setViewId(null)
            setDetail(null)
          }}
          onEdit={() => setMode("edit")}
          onToggleStatus={() => setMode("status")}
        />
      )}

      {mode === "create" && (
        <CreateForm
          onClose={() => {
            setMode(null)
            setViewId(null)
          }}
          onCreated={async (created) => {
            setMode(null)
            setViewId(null)
            setPage(1)
            await Promise.all([loadUsers(1), aactions.fetchUsers()])
            showAdminToast(
              created?.verificationEmailSent === false
                ? "Đã tạo tài khoản (chờ xác minh email), nhưng chưa gửi được email OTP. Người dùng có thể bấm Gửi lại mã khi đăng nhập."
                : "Đã tạo tài khoản và gửi mã xác minh đến email người dùng.",
            )
          }}
        />
      )}

      {mode === "edit" && detail && (
        <EditForm
          u={detail}
          onClose={() => {
            setMode(null)
            setViewId(null)
            setDetail(null)
          }}
          onSaved={async () => {
            const id = detail.id
            setMode(null)
            setViewId(null)
            setDetail(null)
            await refreshAfterMutation(id)
            showAdminToast("Đã cập nhật thông tin tài khoản thành công.")
          }}
        />
      )}

      {mode === "status" && viewId && (
        <StatusForm
          id={viewId}
          name={activeName}
          role={activeRole}
          currentStatus={activeStatus}
          emailVerified={detail?.id === viewId ? Boolean(detail.emailVerifiedAtUtc) : undefined}
          onClose={() => {
            setMode(null)
            setViewId(null)
          }}
          onSaved={async () => {
            const id = viewId
            setMode(null)
            setViewId(null)
            await refreshAfterMutation(id)
            showAdminToast("Đã cập nhật trạng thái tài khoản thành công.")
          }}
        />
      )}
    </AdminShell>
  )
}

type CreateFieldKey = "username" | "name" | "email" | "phone" | "pw"

function UserDetailModal({
  detail,
  loading,
  error,
  activeRole,
  activeStatus,
  activeName,
  activeUsername,
  activeEmail,
  fallbackCreatedAt,
  onClose,
  onEdit,
  onToggleStatus,
}: {
  detail: UserAccountDetailDto | null
  loading: boolean
  error: string
  activeRole: UserAccountRole
  activeStatus: UserAccountStatus
  activeName: string
  activeUsername: string
  activeEmail: string
  fallbackCreatedAt?: string
  onClose: () => void
  onEdit: () => void
  onToggleStatus: () => void
}) {
  const [copiedKey, setCopiedKey] = useState<"username" | "email" | "phone" | null>(null)
  const [avatarFailed, setAvatarFailed] = useState(false)

  useEffect(() => {
    setAvatarFailed(false)
  }, [detail?.avatarUrl])

  const copyValue = async (key: "username" | "email" | "phone", value?: string | null) => {
    if (!value) return
    try {
      await navigator.clipboard.writeText(value)
      setCopiedKey(key)
      window.setTimeout(() => setCopiedKey((curr) => (curr === key ? null : curr)), 1800)
    } catch {
      // ignore clipboard errors when denied
    }
  }

  const isLocked =
    activeStatus === "SUSPENDED" || activeStatus === "BLOCKED" || activeStatus === "DEACTIVATED"
  const [statusText, statusCls] = statusLabel[activeStatus] ?? ["Hoạt động", "bg-[#DCFCE7] text-[#166534]"]
  const verifiedDate = detail?.emailVerifiedAtUtc ? formatUtcDateVi(detail.emailVerifiedAtUtc) : null
  const genderText = detail?.gender ? (genderLabel[detail.gender.toUpperCase()] ?? detail.gender) : ""
  const dobText = detail?.dateOfBirth ? formatUtcDateVi(detail.dateOfBirth) : ""
  const createdText = formatUtcDateTimeVi(detail?.createdAtUtc ?? fallbackCreatedAt)
  const updatedText = detail?.updatedAtUtc ? formatUtcDateTimeVi(detail.updatedAtUtc) : "—"

  return (
    <Modal title="Chi tiết tài khoản" onClose={onClose} className="max-w-[540px] !p-6">
      {/* Thẻ nhận diện tài khoản */}
      <div className="flex items-start justify-between gap-3 rounded-2xl border border-slate-200/85 bg-gradient-to-br from-slate-50/90 via-white to-sky/35 p-4">
        <div className="flex min-w-0 items-center gap-3.5">
          {detail?.avatarUrl && !avatarFailed ? (
            <img
              src={detail.avatarUrl}
              alt={activeName}
              onError={() => setAvatarFailed(true)}
              className="size-13 shrink-0 rounded-2xl object-cover shadow-xs ring-2 ring-white"
            />
          ) : (
            <span
              className={`grid size-13 shrink-0 place-items-center rounded-2xl font-display text-base font-bold shadow-xs ring-2 ring-white ${roleBadgeStyle[activeRole]}`}
            >
              {initials(activeName)}
            </span>
          )}
          <div className="min-w-0">
            <p title={activeName} className="truncate font-display text-lg font-bold leading-snug text-navy">
              {activeName}
            </p>
            <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
              <span
                className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-[11px] font-bold ${roleBadgeStyle[activeRole]}`}
              >
                <span className={`size-1.5 rounded-full ${roleDotStyle[activeRole]}`} aria-hidden="true" />
                {roleLabel[activeRole]}
              </span>
              {activeUsername && (
                <button
                  type="button"
                  onClick={() => void copyValue("username", activeUsername)}
                  title="Sao chép tên đăng nhập"
                  className="inline-flex max-w-[180px] items-center gap-1 rounded-md border border-slate-200/80 bg-white/90 px-2 py-0.5 font-mono text-[11px] font-medium text-slate-600 transition-colors hover:border-brand/40 hover:text-brand cursor-pointer"
                >
                  <span className="truncate">@{activeUsername}</span>
                  {copiedKey === "username" ? (
                    <svg viewBox="0 0 16 16" className="size-3 shrink-0 text-emerald-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <path d="m3.5 8.5 3 3 6-6.5" />
                    </svg>
                  ) : (
                    <svg viewBox="0 0 16 16" className="size-3 shrink-0 opacity-60" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <rect x="5.5" y="5.5" width="7.5" height="7.5" rx="1.5" />
                      <path d="M10.5 5.5V4A1.5 1.5 0 0 0 9 2.5H4A1.5 1.5 0 0 0 2.5 4v5A1.5 1.5 0 0 0 4 10.5h1.5" />
                    </svg>
                  )}
                </button>
              )}
            </div>
          </div>
        </div>
        <span
          className={`inline-flex shrink-0 items-center gap-1.5 rounded-full px-3 py-1 text-xs font-semibold ${statusCls}`}
        >
          <span className={`size-1.5 rounded-full ${statusDotStyle[activeStatus]}`} aria-hidden="true" />
          {statusText}
        </span>
      </div>

      {error && (
        <p role="alert" className="mt-3.5 rounded-2xl border border-rose-200 bg-rose-50 px-4 py-2.5 text-sm text-danger">
          {error}
        </p>
      )}

      {loading && !detail ? (
        <div className="mt-4 space-y-3 animate-pulse" aria-label="Đang tải thông tin chi tiết">
          <div className="h-[138px] rounded-2xl border border-slate-200/80 bg-slate-50/80" />
          <div className="h-[64px] rounded-2xl border border-slate-200/70 bg-slate-50/80" />
        </div>
      ) : (
        <>
          {/* Nhóm 1: Thông tin liên hệ & cá nhân */}
          <div className="mt-4 overflow-hidden rounded-2xl border border-slate-200/85 bg-white">
            <div className="flex items-center gap-2 border-b border-slate-100 bg-slate-50/70 px-4 py-2">
              <svg viewBox="0 0 20 20" className="size-3.5 text-slate-400" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <circle cx="10" cy="6.5" r="3" />
                <path d="M4 16.5c.8-3 2.8-4.5 6-4.5s5.2 1.5 6 4.5" />
              </svg>
              <span className="text-[11px] font-bold uppercase tracking-wider text-slate-500">
                Thông tin liên hệ & cá nhân
              </span>
            </div>

            {/* Email + Trạng thái xác thực */}
            <div className="flex flex-wrap items-center justify-between gap-2.5 border-b border-slate-100 px-4 py-3">
              <div className="flex min-w-0 items-center gap-2.5">
                <span className="grid size-8 shrink-0 place-items-center rounded-xl bg-sky/60 text-brand">
                  <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <rect x="2.5" y="4.5" width="15" height="11" rx="2" />
                    <path d="m3.5 6 6.5 4.75L16.5 6" />
                  </svg>
                </span>
                <div className="min-w-0">
                  <p className="text-[11px] font-medium text-ink-soft">Email</p>
                  <div className="flex items-center gap-1.5">
                    <p title={activeEmail} className="truncate text-sm font-semibold text-navy">
                      {activeEmail || "—"}
                    </p>
                    {activeEmail && (
                      <button
                        type="button"
                        onClick={() => void copyValue("email", activeEmail)}
                        title="Sao chép email"
                        className="rounded-md p-1 text-slate-400 transition-colors hover:bg-slate-100 hover:text-brand cursor-pointer"
                      >
                        {copiedKey === "email" ? (
                          <svg viewBox="0 0 16 16" className="size-3.5 text-emerald-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <path d="m3.5 8.5 3 3 6-6.5" />
                          </svg>
                        ) : (
                          <svg viewBox="0 0 16 16" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <rect x="5.5" y="5.5" width="7.5" height="7.5" rx="1.5" />
                            <path d="M10.5 5.5V4A1.5 1.5 0 0 0 9 2.5H4A1.5 1.5 0 0 0 2.5 4v5A1.5 1.5 0 0 0 4 10.5h1.5" />
                          </svg>
                        )}
                      </button>
                    )}
                  </div>
                </div>
              </div>

              {verifiedDate ? (
                <span className="inline-flex shrink-0 items-center gap-1 rounded-full border border-emerald-200/90 bg-emerald-50 px-2.5 py-1 text-[11px] font-semibold text-emerald-700">
                  <svg viewBox="0 0 16 16" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <circle cx="8" cy="8" r="6" />
                    <path d="m5.5 8.2 1.7 1.7 3.3-3.5" />
                  </svg>
                  Đã xác thực · {verifiedDate}
                </span>
              ) : (
                <span className="inline-flex shrink-0 items-center gap-1 rounded-full border border-amber-200/90 bg-amber-50 px-2.5 py-1 text-[11px] font-semibold text-amber-700">
                  <svg viewBox="0 0 16 16" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <circle cx="8" cy="8" r="6" />
                    <path d="M8 5.2v3.1l2 1.2" />
                  </svg>
                  Chưa xác thực
                </span>
              )}
            </div>

            {/* 3 cột cân đối: Số điện thoại | Giới tính | Ngày sinh */}
            <dl className="grid grid-cols-1 divide-y divide-slate-100 sm:grid-cols-3 sm:divide-x sm:divide-y-0">
              <div className="min-w-0 px-4 py-3">
                <dt className="flex items-center gap-1.5 text-[11px] font-medium text-ink-soft">
                  <svg viewBox="0 0 16 16" className="size-3.5 text-slate-400" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M3.5 2.5h2.2l1.1 2.7-1.4 1.1a7.4 7.4 0 0 0 4.3 4.3l1.1-1.4 2.7 1.1v2.2a1.2 1.2 0 0 1-1.2 1.2A10.3 10.3 0 0 1 2.3 3.7a1.2 1.2 0 0 1 1.2-1.2Z" />
                  </svg>
                  Số điện thoại
                </dt>
                <dd className="mt-1 flex items-center gap-1 truncate text-[13px]">
                  {detail?.phoneNumber ? (
                    <>
                      <span className="truncate font-semibold tabular-nums text-navy">{detail.phoneNumber}</span>
                      <button
                        type="button"
                        onClick={() => void copyValue("phone", detail.phoneNumber)}
                        title="Sao chép số điện thoại"
                        className="rounded p-0.5 text-slate-400 transition-colors hover:bg-slate-100 hover:text-brand cursor-pointer"
                      >
                        {copiedKey === "phone" ? (
                          <svg viewBox="0 0 16 16" className="size-3 text-emerald-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <path d="m3.5 8.5 3 3 6-6.5" />
                          </svg>
                        ) : (
                          <svg viewBox="0 0 16 16" className="size-3" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <rect x="5.5" y="5.5" width="7.5" height="7.5" rx="1.5" />
                            <path d="M10.5 5.5V4A1.5 1.5 0 0 0 9 2.5H4A1.5 1.5 0 0 0 2.5 4v5A1.5 1.5 0 0 0 4 10.5h1.5" />
                          </svg>
                        )}
                      </button>
                    </>
                  ) : (
                    <span className="text-slate-400">Chưa cập nhật</span>
                  )}
                </dd>
              </div>

              <div className="min-w-0 px-4 py-3">
                <dt className="flex items-center gap-1.5 text-[11px] font-medium text-ink-soft">
                  <svg viewBox="0 0 16 16" className="size-3.5 text-slate-400" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <circle cx="8" cy="5.5" r="2.5" />
                    <path d="M3.5 13.5c.7-2.2 2.2-3.5 4.5-3.5s3.8 1.3 4.5 3.5" />
                  </svg>
                  Giới tính
                </dt>
                <dd className="mt-1 truncate text-[13px]">
                  {genderText ? (
                    <span className="font-semibold text-navy">{genderText}</span>
                  ) : (
                    <span className="text-slate-400">Chưa cập nhật</span>
                  )}
                </dd>
              </div>

              <div className="min-w-0 px-4 py-3">
                <dt className="flex items-center gap-1.5 text-[11px] font-medium text-ink-soft">
                  <svg viewBox="0 0 16 16" className="size-3.5 text-slate-400" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <rect x="2.5" y="3.5" width="11" height="10" rx="1.5" />
                    <path d="M5.5 2v2.5M10.5 2v2.5M2.5 6.8h11" />
                  </svg>
                  Ngày sinh
                </dt>
                <dd className="mt-1 truncate text-[13px]">
                  {dobText ? (
                    <span className="font-semibold tabular-nums text-navy">{dobText}</span>
                  ) : (
                    <span className="text-slate-400">Chưa cập nhật</span>
                  )}
                </dd>
              </div>
            </dl>
          </div>

          {/* Nhóm 2: Lịch sử thời gian */}
          <dl className="mt-3 grid gap-3 rounded-2xl border border-slate-200/75 bg-slate-50/75 px-4 py-3 sm:grid-cols-2">
            <div className="flex items-center gap-2.5 min-w-0">
              <span className="grid size-8 shrink-0 place-items-center rounded-xl bg-white text-slate-500 ring-1 ring-slate-200/80">
                <svg viewBox="0 0 16 16" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <circle cx="8" cy="8" r="5.5" />
                  <path d="M8 5v3.2l2.1 1.3" />
                </svg>
              </span>
              <div className="min-w-0">
                <dt className="text-[11px] font-medium text-ink-soft">Ngày tạo tài khoản</dt>
                <dd className="mt-0.5 truncate text-[13px] font-semibold tabular-nums text-navy">
                  {createdText}
                </dd>
              </div>
            </div>

            <div className="flex items-center gap-2.5 min-w-0">
              <span className="grid size-8 shrink-0 place-items-center rounded-xl bg-white text-slate-500 ring-1 ring-slate-200/80">
                <svg viewBox="0 0 16 16" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M13 8a5 5 0 1 1-1.4-3.5" />
                  <path d="M13 3.2v2.4h-2.4" />
                </svg>
              </span>
              <div className="min-w-0">
                <dt className="text-[11px] font-medium text-ink-soft">Cập nhật gần nhất</dt>
                <dd className="mt-0.5 truncate text-[13px] font-semibold tabular-nums text-navy">
                  {updatedText}
                </dd>
              </div>
            </div>
          </dl>
        </>
      )}

      {/* Thanh hành động */}
      <div className="mt-5 flex flex-wrap items-center justify-between gap-2.5 border-t border-slate-100 pt-4">
        <button
          type="button"
          onClick={onClose}
          className="rounded-full px-3.5 py-2 text-sm font-semibold text-ink-soft transition-colors hover:bg-slate-100 hover:text-navy cursor-pointer"
        >
          Đóng
        </button>
        <div className="flex items-center gap-2.5">
          <Button
            type="button"
            variant="ghost"
            className="!px-4 !py-2.5"
            disabled={loading || !detail}
            onClick={onEdit}
          >
            <svg viewBox="0 0 16 16" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M11.3 2.5a1.5 1.5 0 0 1 2.2 2.2l-7.5 7.5-3 .8.8-3 7.5-7.5Z" />
            </svg>
            Chỉnh sửa
          </Button>
          <button
            type="button"
            disabled={loading}
            onClick={onToggleStatus}
            className={`inline-flex items-center justify-center gap-1.5 rounded-full px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition cursor-pointer disabled:cursor-not-allowed disabled:opacity-50 ${
              isLocked
                ? "bg-[#12793a] hover:bg-[#0f6430]"
                : "bg-rose-600 hover:bg-rose-700"
            }`}
          >
            {isLocked ? (
              <svg viewBox="0 0 16 16" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3" y="7" width="10" height="6.5" rx="1.5" />
                <path d="M5.5 7V5a2.5 2.5 0 0 1 4.7-1.2" />
              </svg>
            ) : (
              <svg viewBox="0 0 16 16" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3" y="7" width="10" height="6.5" rx="1.5" />
                <path d="M5.5 7V5a2.5 2.5 0 0 1 5 0v2" />
              </svg>
            )}
            {isLocked ? "Mở khóa tài khoản" : "Khóa tài khoản"}
          </button>
        </div>
      </div>
    </Modal>
  )
}
type EditFieldKey = "username" | "name" | "email" | "phone"

function validateCreateField(field: CreateFieldKey, value: string): string {
  if (field === "username") {
    return /^[a-z0-9._]{4,30}$/i.test(value.trim())
      ? ""
      : "Từ 4–30 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới."
  }
  if (field === "name") {
    return value.trim() ? "" : "Vui lòng nhập họ tên."
  }
  if (field === "email") {
    return mail.test(value.trim()) ? "" : "Email chưa đúng định dạng."
  }
  if (field === "phone") {
    return !value.trim() || /^(0|\+84)\d{9,10}$/.test(value.replace(/\s/g, ""))
      ? ""
      : "Số điện thoại chưa hợp lệ."
  }
  return value.length >= 8 && /\d/.test(value) && /[^\p{L}\p{N}]/u.test(value)
    ? ""
    : "Mật khẩu ban đầu cần ít nhất 8 ký tự, gồm chữ số và ký tự đặc biệt."
}

function CreateForm({
  onClose,
  onCreated,
}: {
  onClose: () => void
  onCreated: (result?: { verificationEmailSent?: boolean }) => Promise<void>
}) {
  const [f, setF] = useState({
    username: "",
    name: "",
    email: "",
    phone: "",
    role: "JOBSEEKER" as UserAccountRole,
    pw: "",
  })
  const [e, setE] = useState<Partial<Record<CreateFieldKey, string>>>({})
  const [touched, setTouched] = useState<Partial<Record<CreateFieldKey, boolean>>>({})
  const [submitted, setSubmitted] = useState(false)
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const handleFieldChange = (field: CreateFieldKey, value: string) => {
    setF((prev) => ({ ...prev, [field]: value }))
    setServerError("")
    if (touched[field] || submitted || e[field]) {
      const errMsg = validateCreateField(field, value)
      setE((prev) => ({ ...prev, [field]: errMsg || undefined }))
    }
  }

  const handleFieldBlur = (field: CreateFieldKey) => {
    const value = f[field]
    if (!value && !submitted && !touched[field]) return
    setTouched((prev) => ({ ...prev, [field]: true }))
    const errMsg = validateCreateField(field, value)
    setE((prev) => ({ ...prev, [field]: errMsg || undefined }))
  }

  const submit = async (ev: React.FormEvent) => {
    ev.preventDefault()
    if (submitting) return
    setSubmitted(true)
    const fields: CreateFieldKey[] = ["username", "name", "email", "phone", "pw"]
    const n: Partial<Record<CreateFieldKey, string>> = {}
    const nextTouched: Partial<Record<CreateFieldKey, boolean>> = {}
    for (const field of fields) {
      nextTouched[field] = true
      const errMsg = validateCreateField(field, f[field])
      if (errMsg) n[field] = errMsg
    }
    setTouched(nextTouched)
    setE(n)
    setServerError("")
    if (Object.keys(n).length) return

    setSubmitting(true)
    try {
      const created = await usersApi.createUser({
        username: f.username.trim(),
        email: f.email.trim(),
        fullName: f.name.trim(),
        password: f.pw,
        role: f.role,
        phoneNumber: f.phone.trim() || null,
      })
      await onCreated(created)
    } catch (err) {
      const msg = getErrorMessage(err)
      if (/username/i.test(msg)) setE((prev) => ({ ...prev, username: msg }))
      else if (/email/i.test(msg)) setE((prev) => ({ ...prev, email: msg }))
      else setServerError(msg)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal title="Tạo tài khoản" onClose={onClose} className="max-w-[560px] !p-6">
      <form onSubmit={submit} noValidate className="grid gap-3 sm:grid-cols-2">
        {serverError && (
          <p role="alert" className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-sm text-[#B91C1C] sm:col-span-2">
            {serverError}
          </p>
        )}
        <Field
          label="Tên đăng nhập *"
          placeholder="vd: nguyen.van.a"
          className="!px-3.5 !py-2.5 !text-sm"
          value={f.username}
          onChange={(x) => handleFieldChange("username", x.target.value)}
          onBlur={() => handleFieldBlur("username")}
          error={e.username}
        />
        <Field
          label="Họ và tên *"
          placeholder="vd: Nguyễn Văn A"
          className="!px-3.5 !py-2.5 !text-sm"
          value={f.name}
          onChange={(x) => handleFieldChange("name", x.target.value)}
          onBlur={() => handleFieldBlur("name")}
          error={e.name}
        />
        <Field
          label="Email *"
          type="email"
          placeholder="vd: email@campusjob.vn"
          className="!px-3.5 !py-2.5 !text-sm"
          value={f.email}
          onChange={(x) => handleFieldChange("email", x.target.value)}
          onBlur={() => handleFieldBlur("email")}
          error={e.email}
        />
        <Field
          label="Số điện thoại"
          placeholder="vd: 0912345678"
          className="!px-3.5 !py-2.5 !text-sm"
          value={f.phone}
          onChange={(x) => handleFieldChange("phone", x.target.value)}
          onBlur={() => handleFieldBlur("phone")}
          error={e.phone}
        />
        <FormSelectDropdown
          label="Vai trò"
          value={f.role}
          options={roleSelectOptions}
          onChange={(val) => setF({ ...f, role: val })}
        />
        <div className="block">
          <span className="mb-1.5 block text-sm font-semibold text-ink">Trạng thái ban đầu</span>
          <div
            title="Hệ thống sẽ gửi mã OTP kích hoạt đến email người dùng sau khi tạo."
            aria-label="Trạng thái ban đầu: Chờ xác minh email — Hệ thống sẽ gửi mã OTP kích hoạt đến email người dùng sau khi tạo."
            className="flex w-full items-center justify-between gap-2 rounded-xl border-2 border-amber-200/90 bg-amber-50/75 px-3.5 py-2.5 text-sm leading-5 select-none"
          >
            <span className="flex min-w-0 items-center gap-2 font-semibold text-amber-800">
              <span className="size-2 shrink-0 rounded-full bg-amber-500" aria-hidden="true" />
              <span className="truncate">Chờ xác minh email</span>
            </span>
            <svg
              viewBox="0 0 20 20"
              className="size-4 shrink-0 text-amber-700/80"
              fill="none"
              stroke="currentColor"
              strokeWidth="1.7"
              strokeLinecap="round"
              strokeLinejoin="round"
              aria-hidden="true"
            >
              <rect x="2.5" y="4.5" width="15" height="11" rx="2" />
              <path d="m3.5 6 6.5 4.75L16.5 6" />
            </svg>
          </div>
        </div>
        <div className="sm:col-span-2">
          <PasswordField
            label="Mật khẩu ban đầu *"
            autoComplete="new-password"
            placeholder="Nhập mật khẩu ban đầu"
            className="!px-3.5 !py-2.5 !text-sm"
            value={f.pw}
            onChange={(x) => handleFieldChange("pw", x.target.value)}
            onBlur={() => handleFieldBlur("pw")}
            error={e.pw}
          />
        </div>
        <div className="mt-1 flex justify-end gap-2.5 border-t border-slate-100 pt-3.5 sm:col-span-2">
          <Button type="button" variant="ghost" className="!px-5 !py-2.5" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" className="!px-5 !py-2.5" disabled={submitting}>
            {submitting ? "Đang tạo…" : "Tạo tài khoản"}
          </Button>
        </div>
      </form>
    </Modal>
  )
}

function EditForm({ u, onClose, onSaved }: { u: UserAccountDetailDto; onClose: () => void; onSaved: () => Promise<void> }) {
  const initialGender = (u.gender?.toUpperCase() || "") as "" | UserGender
  const [f, setF] = useState({
    username: u.username,
    name: u.fullName || "",
    phone: u.phoneNumber || "",
    email: u.email,
    dateOfBirth: u.dateOfBirth || "",
    gender: initialGender,
  })
  const [e, setE] = useState<Partial<Record<EditFieldKey, string>>>({})
  const [touched, setTouched] = useState<Partial<Record<EditFieldKey, boolean>>>({})
  const [submitted, setSubmitted] = useState(false)
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const handleFieldChange = (field: EditFieldKey, value: string) => {
    setF((prev) => ({ ...prev, [field]: value }))
    setServerError("")
    if (touched[field] || submitted || e[field]) {
      const errMsg = validateCreateField(field, value)
      setE((prev) => ({ ...prev, [field]: errMsg || undefined }))
    }
  }

  const handleFieldBlur = (field: EditFieldKey) => {
    setTouched((prev) => ({ ...prev, [field]: true }))
    const errMsg = validateCreateField(field, f[field])
    setE((prev) => ({ ...prev, [field]: errMsg || undefined }))
  }

  const submit = async (ev: React.FormEvent) => {
    ev.preventDefault()
    if (submitting) return
    setSubmitted(true)
    const fields: EditFieldKey[] = ["username", "name", "email", "phone"]
    const n: Partial<Record<EditFieldKey, string>> = {}
    const nextTouched: Partial<Record<EditFieldKey, boolean>> = {}
    for (const field of fields) {
      nextTouched[field] = true
      const errMsg = validateCreateField(field, f[field])
      if (errMsg) n[field] = errMsg
    }
    setTouched(nextTouched)
    setE(n)
    setServerError("")
    if (Object.keys(n).length) return

    setSubmitting(true)
    try {
      await usersApi.updateUser(u.id, {
        username: f.username.trim(),
        fullName: f.name.trim(),
        email: f.email.trim(),
        phoneNumber: f.phone.trim() || null,
        dateOfBirth: f.dateOfBirth || null,
        gender: f.gender || null,
      })
      await onSaved()
    } catch (err) {
      const msg = getErrorMessage(err)
      if (/username/i.test(msg)) setE((prev) => ({ ...prev, username: msg }))
      else if (/email/i.test(msg)) setE((prev) => ({ ...prev, email: msg }))
      else setServerError(msg)
    } finally {
      setSubmitting(false)
    }
  }

  const r = normalizeUserRole(u.role)

  return (
    <Modal title="Chỉnh sửa tài khoản" onClose={onClose} className="max-w-[560px] !p-6">
      <form onSubmit={submit} noValidate className="grid gap-3 sm:grid-cols-2">
        {serverError && (
          <p role="alert" className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-sm text-[#B91C1C] sm:col-span-2">
            {serverError}
          </p>
        )}
        <Field label="Tên đăng nhập *" className="!px-3.5 !py-2.5 !text-sm" value={f.username} onChange={(x) => handleFieldChange("username", x.target.value)} onBlur={() => handleFieldBlur("username")} error={e.username} />
        <Field label="Họ và tên *" className="!px-3.5 !py-2.5 !text-sm" value={f.name} onChange={(x) => handleFieldChange("name", x.target.value)} onBlur={() => handleFieldBlur("name")} error={e.name} />
        <Field label="Email *" type="email" className="!px-3.5 !py-2.5 !text-sm" value={f.email} onChange={(x) => handleFieldChange("email", x.target.value)} onBlur={() => handleFieldBlur("email")} error={e.email} />
        <Field label="Số điện thoại" className="!px-3.5 !py-2.5 !text-sm" value={f.phone} onChange={(x) => handleFieldChange("phone", x.target.value)} onBlur={() => handleFieldBlur("phone")} error={e.phone} />
        <Field label="Ngày sinh" type="date" className="!px-3.5 !py-2.5 !text-sm" value={f.dateOfBirth} onChange={(x) => setF({ ...f, dateOfBirth: x.target.value })} />
        <FormSelectDropdown
          label="Giới tính"
          value={f.gender}
          options={genderSelectOptions}
          onChange={(val) => setF({ ...f, gender: val })}
        />
        <div className="block sm:col-span-2">
          <span className="mb-1.5 block text-sm font-semibold text-ink">Vai trò</span>
          <div
            title="Vai trò tài khoản không thể thay đổi sau khi tạo."
            aria-label={`Vai trò: ${roleLabel[r]} — Vai trò tài khoản không thể thay đổi sau khi tạo.`}
            className="flex w-full items-center justify-between gap-2 rounded-xl border-2 border-slate-200/90 bg-slate-100/75 px-3.5 py-2.5 text-sm leading-5 select-none"
          >
            <span className="flex min-w-0 items-center gap-2.5 font-semibold text-navy">
              <span className={`size-2.5 shrink-0 rounded-full ${roleDotStyle[r]}`} aria-hidden="true" />
              <span className="truncate">{roleLabel[r]}</span>
            </span>
            <span className="inline-flex shrink-0 items-center gap-1 rounded-full bg-white px-2.5 py-0.5 text-[11px] font-semibold text-ink-soft ring-1 ring-slate-200">
              <svg viewBox="0 0 16 16" className="size-3" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3.5" y="7" width="9" height="6.5" rx="1.5" />
                <path d="M5.5 7V5a2.5 2.5 0 0 1 5 0v2" />
              </svg>
              Cố định
            </span>
          </div>
        </div>
        <div className="mt-1 flex justify-end gap-2.5 border-t border-slate-100 pt-3.5 sm:col-span-2">
          <Button type="button" variant="ghost" className="!px-5 !py-2.5" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" className="!px-5 !py-2.5" disabled={submitting}>
            {submitting ? "Đang lưu…" : "Lưu thay đổi"}
          </Button>
        </div>
      </form>
    </Modal>
  )
}

function StatusForm({
  id,
  name,
  role,
  currentStatus,
  emailVerified,
  onClose,
  onSaved,
}: {
  id: string
  name: string
  role: UserAccountRole
  currentStatus: UserAccountStatus
  emailVerified?: boolean
  onClose: () => void
  onSaved: () => Promise<void>
}) {
  const isLocked = currentStatus === "SUSPENDED" || currentStatus === "BLOCKED" || currentStatus === "DEACTIVATED"
  const [resolvedEmailVerified, setResolvedEmailVerified] = useState<boolean | undefined>(emailVerified)

  useEffect(() => {
    setResolvedEmailVerified(emailVerified)
    if (!isLocked || emailVerified !== undefined) return
    let cancelled = false
    usersApi
      .getUserDetail(id)
      .then((dto) => {
        if (!cancelled) setResolvedEmailVerified(Boolean(dto.emailVerifiedAtUtc))
      })
      .catch(() => {})
    return () => {
      cancelled = true
    }
  }, [id, isLocked, emailVerified])

  const unlockToPending = isLocked && resolvedEmailVerified === false
  const targetStatus: UserAccountStatus = isLocked
    ? (unlockToPending ? "PENDING_VERIFICATION" : "ACTIVE")
    : "BLOCKED"

  const [reason, setReason] = useState("")
  const [err, setErr] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const go = async () => {
    if (submitting) return
    if (!reason.trim()) {
      return setErr(isLocked ? "Vui lòng nhập lý do mở khóa." : "Vui lòng nhập lý do khóa tài khoản.")
    }
    setErr("")
    setSubmitting(true)
    try {
      await usersApi.updateUserStatus(id, {
        status: targetStatus,
        reason: reason.trim(),
      })
      await onSaved()
    } catch (error) {
      setErr(getErrorMessage(error))
    } finally {
      setSubmitting(false)
    }
  }

  const modalTitle = isLocked ? "Mở khóa tài khoản" : "Khóa tài khoản"

  return (
    <Modal title={modalTitle} onClose={onClose}>
      {/* Thông tin tài khoản hiện tại */}
      <div className="flex items-center justify-between rounded-2xl bg-snow p-4 text-sm">
        <div className="min-w-0">
          <p className="font-bold text-navy truncate">{name}</p>
          <p className="text-xs text-ink-soft">{roleLabel[role] ?? role}</p>
        </div>
        <div className="shrink-0 text-right">
          <span className="text-xs text-ink-soft mr-2">Hiện tại:</span>
          <span className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-semibold ${statusLabel[currentStatus]?.[1] ?? "bg-slate-100 text-slate-600"}`}>
            {statusLabel[currentStatus]?.[0] ?? currentStatus}
          </span>
        </div>
      </div>

      {/* Thông báo xác nhận hành động trực tiếp */}
      {isLocked ? (
        <div className="mt-4 flex items-start gap-2.5 rounded-2xl border border-emerald-200 bg-mint/45 p-3.5 text-xs text-[#12793a]">
          <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-[#12793a]" fill="currentColor" aria-hidden="true">
            <path fillRule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zm3.857-9.809a.75.75 0 00-1.214-.882l-3.483 4.79-1.88-1.88a.75.75 0 10-1.06 1.061l2.5 2.5a.75.75 0 001.137-.089l4-5.5z" clipRule="evenodd" />
          </svg>
          <div className="space-y-1">
            <p className="font-bold">Xác nhận mở khóa tài khoản</p>
            <p>
              {unlockToPending ? (
                <>
                  Tài khoản sẽ được chuyển về trạng thái <b>Chờ xác minh</b> (do email chưa được xác thực). Người dùng sẽ nhận được thông báo kèm lý do và cần xác minh email khi đăng nhập.
                </>
              ) : (
                <>
                  Tài khoản sẽ được chuyển về trạng thái <b>Hoạt động</b>. Người dùng sẽ nhận được thông báo kèm lý do và có thể đăng nhập lại ngay sau khi xác nhận.
                </>
              )}
            </p>
          </div>
        </div>
      ) : (
        <div className="mt-4 flex items-start gap-2.5 rounded-2xl border border-rose-200 bg-pink/40 p-3.5 text-xs text-[#b4235a]">
          <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-[#b4235a]" fill="currentColor" aria-hidden="true">
            <path fillRule="evenodd" d="M8.485 2.495c.673-1.167 2.357-1.167 3.03 0l6.28 10.875c.673 1.167-.17 2.625-1.516 2.625H3.72c-1.347 0-2.189-1.458-1.515-2.625L8.485 2.495zM10 5a.75.75 0 01.75.75v3.5a.75.75 0 01-1.5 0v-3.5A.75.75 0 0110 5zm0 9a1 1 0 100-2 1 1 0 000 2z" clipRule="evenodd" />
          </svg>
          <div className="space-y-1">
            <p className="font-bold">Xác nhận khóa tài khoản</p>
            <p>
              Tài khoản sẽ bị <b>Khóa</b>. Người dùng sẽ bị thu hồi phiên đăng nhập hiện tại và nhận thông báo kèm lý do qua email cho đến khi được mở khóa.
            </p>
          </div>
        </div>
      )}

      {/* Ô nhập lý do */}
      <label className="mt-4 block">
        <span className="mb-1.5 block text-sm font-semibold text-navy">
          {isLocked ? "Lý do mở khóa *" : "Lý do khóa tài khoản *"}
        </span>
        <textarea
          rows={3}
          placeholder={
            isLocked
              ? "Nhập lý do mở khóa (ví dụ: Đã xác minh thông tin, hết thời hạn đình chỉ, chấp thuận giải trình)..."
              : "Nhập lý do khóa tài khoản để lưu vết kiểm duyệt (ví dụ: Vi phạm quy định, đăng tin lừa đảo, tài khoản ảo)..."
          }
          value={reason}
          onChange={(x) => {
            setReason(x.target.value)
            if (err && x.target.value.trim()) setErr("")
          }}
          className={areaCls}
        />
      </label>

      {err && (
        <p role="alert" className="mt-2 text-xs font-semibold text-danger">
          {err}
        </p>
      )}

      {/* Nút hành động */}
      <div className="mt-6 flex justify-end gap-3">
        <Button variant="ghost" disabled={submitting} onClick={onClose}>
          Hủy
        </Button>
        <button
          type="button"
          disabled={submitting}
          onClick={go}
          className={`inline-flex h-11 items-center justify-center gap-2 rounded-full px-6 text-sm font-semibold text-white shadow-xs transition cursor-pointer disabled:cursor-not-allowed disabled:opacity-50 ${
            isLocked
              ? "bg-[#12793a] hover:bg-[#0f6430]"
              : "bg-danger hover:brightness-95"
          }`}
        >
          {submitting ? "Đang xử lý…" : isLocked ? "Mở khóa tài khoản" : "Khóa tài khoản"}
        </button>
      </div>
    </Modal>
  )
}
