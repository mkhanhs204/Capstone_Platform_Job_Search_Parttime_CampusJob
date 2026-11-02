import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import { AdminShell, roleLabel, statusLabel } from "../../components/admin"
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

const PER_PAGE = 6
const settable: Exclude<AcctStatus, "PENDING_VERIFICATION">[] = ["ACTIVE", "SUSPENDED", "BLOCKED", "DEACTIVATED"]
const roles: SysUser["role"][] = ["JOBSEEKER", "RECRUITER", "MANAGER"]
const mail = /^\S+@\S+\.\S+$/

const genderLabel: Record<string, string> = {
  MALE: "Nam",
  FEMALE: "Nữ",
  OTHER: "Khác",
}

const roleBadgeStyle: Record<SysUser["role"], string> = {
  JOBSEEKER: "bg-[#EFF6FF] text-[#1D4ED8]",
  RECRUITER: "bg-[#F5F3FF] text-[#6D28D9]",
  MANAGER: "bg-[#FFF7ED] text-[#C2410C]",
}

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

function SortIcon({ active, dir }: { active: boolean; dir: SortDir }) {
  return (
    <svg
      viewBox="0 0 16 16"
      className={`size-3.5 shrink-0 transition-colors ${active ? "text-[#2563EB]" : "text-[#94A3B8] group-hover:text-[#64748B]"}`}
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

  const [sortKey, setSortKey] = useState<SortKey>("createdAt")
  const [sortDir, setSortDir] = useState<SortDir>("desc")
  const [openMenuId, setOpenMenuId] = useState<string | null>(null)
  const menuRef = useRef<HTMLDivElement | null>(null)

  const [rows, setRows] = useState<UserAccountDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState("")

  const [viewId, setViewId] = useState<string | null>(null)
  const [detail, setDetail] = useState<UserAccountDetailDto | null>(null)
  const [detailLoading, setDetailLoading] = useState(false)
  const [detailError, setDetailError] = useState("")

  const [mode, setMode] = useState<null | "create" | "edit" | "status">(null)

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQ(q.trim())
    }, 300)
    return () => clearTimeout(timer)
  }, [q])

  useEffect(() => {
    if (!openMenuId) return
    const closeMenu = (e: MouseEvent) => {
      if (menuRef.current && e.target instanceof Node && !menuRef.current.contains(e.target)) {
        setOpenMenuId(null)
      }
    }
    document.addEventListener("mousedown", closeMenu)
    return () => document.removeEventListener("mousedown", closeMenu)
  }, [openMenuId])

  const loadUsers = useCallback(
    async (targetPage = page) => {
      setLoading(true)
      setLoadError("")
      try {
        const res = await usersApi.getUsers({
          search: debouncedQ || undefined,
          role: role || undefined,
          status: st || undefined,
          pageNumber: targetPage,
          pageSize: PER_PAGE,
        })
        const computedPages = Math.max(1, res.totalPages || Math.ceil(res.totalCount / PER_PAGE))
        if (targetPage > computedPages && res.totalCount > 0) {
          setPage(computedPages)
          return
        }
        setRows(res.items)
        setTotalCount(res.totalCount)
        setTotalPages(computedPages)
      } catch (err) {
        setLoadError(getErrorMessage(err))
      } finally {
        setLoading(false)
      }
    },
    [debouncedQ, role, st, page],
  )

  useEffect(() => {
    loadUsers(page)
  }, [loadUsers, page])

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
    setOpenMenuId(null)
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
    setOpenMenuId(null)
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
    setOpenMenuId(null)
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
      {/* Thanh tìm kiếm, bộ lọc và nút Tạo tài khoản cùng một hàng */}
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-1 flex-wrap items-center gap-2.5">
          {/* Ô tìm kiếm có icon kính lúp */}
          <div className="relative w-full sm:w-80">
            <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-[#64748B]">
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <circle cx="11" cy="11" r="7" />
                <path d="m20 20-3.5-3.5" />
              </svg>
            </span>
            <input
              aria-label="Tìm tài khoản"
              placeholder="Tìm theo tên, tên đăng nhập, email…"
              value={q}
              onChange={(e) => {
                setQ(e.target.value)
                setPage(1)
              }}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-10 pr-9 text-sm text-[#111827] placeholder:text-[#64748B] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
            />
            {q && (
              <button
                type="button"
                aria-label="Xóa từ khóa tìm kiếm"
                onClick={() => {
                  setQ("")
                  setPage(1)
                }}
                className="absolute right-3 top-1/2 -translate-y-1/2 text-[#64748B] hover:text-[#111827]"
              >
                <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round">
                  <path d="m5 5 10 10M15 5 5 15" />
                </svg>
              </button>
            )}
          </div>

          {/* Select Vai trò với chevron tùy biến */}
          <div className="relative">
            <select
              aria-label="Lọc vai trò"
              value={role}
              onChange={(e) => {
                setRole(e.target.value as typeof role)
                setPage(1)
              }}
              className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
            >
              <option value="">Mọi vai trò</option>
              {roles.map((r) => (
                <option key={r} value={r}>
                  {roleLabel[r]}
                </option>
              ))}
            </select>
            <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="m5 7.5 5 5 5-5" />
            </svg>
          </div>

          {/* Select Trạng thái với chevron tùy biến */}
          <div className="relative">
            <select
              aria-label="Lọc trạng thái"
              value={st}
              onChange={(e) => {
                setSt(e.target.value as typeof st)
                setPage(1)
              }}
              className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
            >
              <option value="">Mọi trạng thái</option>
              {(Object.keys(statusLabel) as AcctStatus[]).map((s) => (
                <option key={s} value={s}>
                  {statusLabel[s][0]}
                </option>
              ))}
            </select>
            <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="m5 7.5 5 5 5-5" />
            </svg>
          </div>

          {/* Nút Xóa bộ lọc khi đang lọc */}
          {hasFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#64748B] transition hover:border-[#CBD5E1] hover:text-[#111827] cursor-pointer"
            >
              <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round">
                <path d="m5 5 10 10M15 5 5 15" />
              </svg>
              Xóa bộ lọc
            </button>
          )}
        </div>

        {/* Nút Tạo tài khoản màu thương hiệu #2563EB */}
        <button
          type="button"
          onClick={() => {
            setViewId(null)
            setDetail(null)
            setMode("create")
          }}
          className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#1D4ED8] cursor-pointer"
        >
          <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
            <path d="M10 4v12M4 10h12" />
          </svg>
          Tạo tài khoản
        </button>
      </div>

      {/* Thanh thông tin tổng số kết quả & ghi chú bảo mật */}
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2 text-xs text-[#64748B]">
        <span>
          {loading && rows.length === 0 ? (
            "Đang tải danh sách tài khoản…"
          ) : (
            <>
              Hiển thị <b className="font-semibold text-[#111827]">{sortedRows.length}</b> /{" "}
              <b className="font-semibold text-[#111827]">{totalCount}</b> tài khoản
            </>
          )}
        </span>
        <span className="inline-flex items-center gap-1.5 text-[#64748B]" title="Tài khoản System Admin được bảo vệ ở tầng hệ thống">
          <svg viewBox="0 0 20 20" className="size-3.5 shrink-0 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.7">
            <circle cx="10" cy="10" r="7.5" />
            <path d="M10 9v4M10 6.5h.01" strokeLinecap="round" />
          </svg>
          Tài khoản System Admin được ẩn để bảo mật hệ thống
        </span>
      </div>

      {loadError && (
        <div role="alert" className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-sm text-[#B91C1C]">
          <span>{loadError}</span>
          <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => loadUsers(page)}>
            Thử lại
          </Button>
        </div>
      )}

      {loading && rows.length === 0 ? (
        <Card className="py-12 text-center text-sm text-[#64748B]">Đang tải danh sách người dùng từ máy chủ…</Card>
      ) : sortedRows.length > 0 ? (
        <Card className="!p-0 overflow-visible">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[680px] text-left text-sm">
              <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-xs font-semibold uppercase tracking-wide text-[#64748B]">
                <tr>
                  <th className="py-3.5 pl-5 pr-4">
                    <button
                      type="button"
                      onClick={() => toggleSort("name")}
                      className="group inline-flex items-center gap-1.5 font-semibold uppercase tracking-wide text-[#64748B] hover:text-[#111827] cursor-pointer"
                    >
                      Tài khoản
                      <SortIcon active={sortKey === "name"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="py-3.5 pr-4">
                    <button
                      type="button"
                      onClick={() => toggleSort("role")}
                      className="group inline-flex items-center gap-1.5 font-semibold uppercase tracking-wide text-[#64748B] hover:text-[#111827] cursor-pointer"
                    >
                      Vai trò
                      <SortIcon active={sortKey === "role"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="py-3.5 pr-4">
                    <button
                      type="button"
                      onClick={() => toggleSort("createdAt")}
                      className="group inline-flex items-center gap-1.5 font-semibold uppercase tracking-wide text-[#64748B] hover:text-[#111827] cursor-pointer"
                    >
                      Ngày tạo
                      <SortIcon active={sortKey === "createdAt"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="py-3.5 pr-4">
                    <button
                      type="button"
                      onClick={() => toggleSort("status")}
                      className="group inline-flex items-center gap-1.5 font-semibold uppercase tracking-wide text-[#64748B] hover:text-[#111827] cursor-pointer"
                    >
                      Trạng thái
                      <SortIcon active={sortKey === "status"} dir={sortDir} />
                    </button>
                  </th>
                  <th className="px-5 py-3.5 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className={`divide-y divide-[#E2E8F0] transition-opacity ${loading ? "opacity-60" : ""}`}>
                {sortedRows.map((u) => {
                  const r = normalizeUserRole(u.role)
                  const s = normalizeUserStatus(u.accountStatus)
                  const displayName = u.fullName || u.username

                  return (
                    <tr
                      key={u.id}
                      onClick={() => openDetail(u.id)}
                      className="cursor-pointer transition-colors hover:bg-[#F8FAFC]"
                    >
                      <td className="max-w-[280px] py-3.5 pl-5 pr-4 sm:max-w-[320px]">
                        <div className="flex items-center gap-3">
                          <span className="grid size-9 shrink-0 place-items-center rounded-full bg-[#DBEAFE] text-xs font-bold text-[#1D4ED8]">
                            {initials(displayName)}
                          </span>
                          <div className="min-w-0 max-w-[200px] sm:max-w-[250px]">
                            <span
                              title={displayName}
                              className="block truncate font-semibold text-[#111827]"
                            >
                              {displayName}
                            </span>
                            <span
                              title={[u.username, u.email].filter(Boolean).join(" · ")}
                              className="block truncate text-xs text-[#64748B]"
                            >
                              {formatAccountSubtext(u.username, u.email)}
                            </span>
                          </div>
                        </div>
                      </td>
                      <td className="py-3.5 pr-4">
                        <span className={`inline-flex items-center rounded-full px-2.5 py-1 text-xs font-semibold ${roleBadgeStyle[r]}`}>
                          {roleLabel[r]}
                        </span>
                      </td>
                      <td className="py-3.5 pr-4 font-mono text-xs text-[#64748B]">
                        {formatUtcDateVi(u.createdAtUtc)}
                      </td>
                      <td className="py-3.5 pr-4">
                        <Pill t={statusLabel[s]} />
                      </td>
                      <td className="px-5 py-3.5 text-right" onClick={(e) => e.stopPropagation()}>
                        <div className="inline-flex items-center justify-end gap-2" ref={openMenuId === u.id ? menuRef : undefined}>
                          <button
                            type="button"
                            onClick={() => openDetail(u.id)}
                            className="font-semibold text-[#2563EB] hover:text-[#1D4ED8] hover:underline cursor-pointer"
                          >
                            Chi tiết
                          </button>
                          <div className="relative">
                            <button
                              type="button"
                              aria-label={`Tùy chọn nhanh cho ${displayName}`}
                              aria-expanded={openMenuId === u.id}
                              onClick={() => setOpenMenuId(openMenuId === u.id ? null : u.id)}
                              className="grid size-8 place-items-center rounded-lg text-[#64748B] transition hover:bg-[#F1F5F9] hover:text-[#111827] cursor-pointer"
                            >
                              <svg viewBox="0 0 20 20" className="size-4" fill="currentColor" aria-hidden="true">
                                <circle cx="4" cy="10" r="1.5" />
                                <circle cx="10" cy="10" r="1.5" />
                                <circle cx="16" cy="10" r="1.5" />
                              </svg>
                            </button>
                            {openMenuId === u.id && (
                              <div
                                role="menu"
                                className="absolute right-0 top-full z-40 mt-1 w-44 rounded-xl border border-[#E2E8F0] bg-white p-1.5 text-left text-xs shadow-lg"
                              >
                                <button
                                  type="button"
                                  role="menuitem"
                                  onClick={() => openDetail(u.id)}
                                  className="flex w-full items-center gap-2 rounded-lg px-3 py-2 font-medium text-[#111827] hover:bg-[#F8FAFC] cursor-pointer"
                                >
                                  Xem hồ sơ chi tiết
                                </button>
                                <button
                                  type="button"
                                  role="menuitem"
                                  onClick={() => void openQuickEdit(u.id)}
                                  className="flex w-full items-center gap-2 rounded-lg px-3 py-2 font-medium text-[#111827] hover:bg-[#F8FAFC] cursor-pointer"
                                >
                                  Chỉnh sửa thông tin
                                </button>
                                <button
                                  type="button"
                                  role="menuitem"
                                  onClick={() => openQuickStatus(u.id)}
                                  className="flex w-full items-center gap-2 rounded-lg px-3 py-2 font-medium text-[#B45309] hover:bg-[#FEF3C7]/50 cursor-pointer"
                                >
                                  Đổi trạng thái / Khóa
                                </button>
                              </div>
                            )}
                          </div>
                        </div>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </Card>
      ) : (
        <div className="rounded-xl border border-dashed border-[#E2E8F0] bg-white p-10 text-center">
          <p className="font-display text-lg font-bold text-[#111827]">Không tìm thấy tài khoản</p>
          <p className="mx-auto mt-1.5 max-w-sm text-sm text-[#64748B]">
            {hasFilters ? "Thử bỏ bớt bộ lọc hoặc đổi từ khóa tìm kiếm." : "Hiện chưa có tài khoản nào trong hệ thống."}
          </p>
          {hasFilters && (
            <button type="button" onClick={clearFilters} className="mt-4 inline-block text-sm font-semibold text-[#2563EB] hover:underline">
              Xóa bộ lọc
            </button>
          )}
        </div>
      )}

      {totalCount > 0 && (
        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 text-sm">
          <span className="text-xs text-[#64748B]">
            Trang <b className="font-semibold text-[#111827]">{page}</b> / {totalPages} · Hiển thị{" "}
            <b className="font-semibold text-[#111827]">{sortedRows.length}</b> /{" "}
            <b className="font-semibold text-[#111827]">{totalCount}</b> tài khoản
          </span>
          {totalPages > 1 && (
            <div className="flex items-center gap-2">
              <Button variant="ghost" className="!px-4 !py-1.5" disabled={page <= 1 || loading} onClick={() => setPage((p) => Math.max(1, p - 1))}>
                Trước
              </Button>
              <Button variant="ghost" className="!px-4 !py-1.5" disabled={page >= totalPages || loading} onClick={() => setPage((p) => Math.min(totalPages, p + 1))}>
                Sau
              </Button>
            </div>
          )}
        </div>
      )}

      {viewId && !mode && (
        <Modal
          title="Chi tiết tài khoản"
          onClose={() => {
            setViewId(null)
            setDetail(null)
          }}
        >
          <div className="flex items-center justify-between gap-3">
            <div className="flex items-center gap-3">
              <span className="grid size-10 shrink-0 place-items-center rounded-full bg-[#DBEAFE] text-sm font-bold text-[#1D4ED8]">
                {initials(activeName)}
              </span>
              <div>
                <p className="font-display text-lg font-bold text-[#111827]">{activeName}</p>
                <span className={`mt-0.5 inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-semibold ${roleBadgeStyle[activeRole]}`}>
                  {roleLabel[activeRole]}
                </span>
              </div>
            </div>
            <Pill t={statusLabel[activeStatus]} />
          </div>

          {detailError && (
            <p role="alert" className="mt-4 rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-sm text-[#B91C1C]">
              {detailError}
            </p>
          )}

          {detailLoading && !detail ? (
            <p className="mt-5 text-sm text-[#64748B]">Đang tải thông tin chi tiết…</p>
          ) : (
            <dl className="mt-5 grid gap-3.5 border-t border-[#E2E8F0] pt-4 text-sm sm:grid-cols-2">
              {[
                ["Tên đăng nhập", activeUsername],
                ["Vai trò", roleLabel[activeRole]],
                ["Email", activeEmail],
                ["Xác thực email", detail?.emailVerifiedAtUtc ? `Đã xác thực (${formatUtcDateVi(detail.emailVerifiedAtUtc)})` : "Chưa xác thực"],
                ["Điện thoại", detail?.phoneNumber || "—"],
                ["Giới tính", (detail?.gender && genderLabel[detail.gender.toUpperCase()]) || "—"],
                ["Ngày sinh", detail?.dateOfBirth ? formatUtcDateVi(detail.dateOfBirth) : "—"],
                ["Ngày tạo", formatUtcDateTimeVi(detail?.createdAtUtc ?? selectedSummary?.createdAtUtc)],
                ["Cập nhật gần nhất", formatUtcDateTimeVi(detail?.updatedAtUtc)],
              ].map(([k, v]) => (
                <div key={k} className="min-w-0">
                  <dt className="text-xs text-[#64748B]">{k}</dt>
                  <dd title={String(v)} className="mt-0.5 truncate font-medium text-[#111827]">{v}</dd>
                </div>
              ))}
            </dl>
          )}

          <div className="mt-6 flex justify-end gap-3 border-t border-[#E2E8F0] pt-4">
            <Button variant="ghost" disabled={detailLoading || !detail} onClick={() => setMode("edit")}>
              Chỉnh sửa
            </Button>
            <Button disabled={detailLoading} onClick={() => setMode("status")}>
              Đổi trạng thái
            </Button>
          </div>
        </Modal>
      )}

      {mode === "create" && (
        <CreateForm
          onClose={() => setMode(null)}
          onCreated={async () => {
            setMode(null)
            setPage(1)
            await Promise.all([loadUsers(1), aactions.fetchUsers()])
          }}
        />
      )}

      {mode === "edit" && detail && (
        <EditForm
          u={detail}
          onClose={() => setMode(null)}
          onSaved={async () => {
            setMode(null)
            await refreshAfterMutation(detail.id)
          }}
        />
      )}

      {mode === "status" && viewId && (
        <StatusForm
          id={viewId}
          name={activeName}
          role={activeRole}
          currentStatus={activeStatus}
          onClose={() => setMode(null)}
          onSaved={async () => {
            setMode(null)
            await refreshAfterMutation(viewId)
          }}
        />
      )}
    </AdminShell>
  )
}

function CreateForm({ onClose, onCreated }: { onClose: () => void; onCreated: () => Promise<void> }) {
  const [f, setF] = useState({
    username: "",
    name: "",
    email: "",
    phone: "",
    role: "JOBSEEKER" as UserAccountRole,
    pw: "",
  })
  const [e, setE] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const submit = async (ev: React.FormEvent) => {
    ev.preventDefault()
    if (submitting) return
    const n: Record<string, string> = {}
    if (!/^[a-z0-9._]{3,50}$/i.test(f.username.trim())) n.username = "Từ 3–50 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới."
    if (!f.name.trim()) n.name = "Vui lòng nhập họ tên."
    if (!mail.test(f.email.trim())) n.email = "Email chưa đúng định dạng."
    if (f.phone.trim() && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    if (f.pw.length < 6) n.pw = "Mật khẩu ban đầu cần ít nhất 6 ký tự."
    setE(n)
    setServerError("")
    if (Object.keys(n).length) return

    setSubmitting(true)
    try {
      await usersApi.createUser({
        username: f.username.trim(),
        email: f.email.trim(),
        fullName: f.name.trim(),
        password: f.pw,
        role: f.role,
        phoneNumber: f.phone.trim() || null,
      })
      await onCreated()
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
    <Modal title="Tạo tài khoản" onClose={onClose}>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        {serverError && (
          <p role="alert" className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-sm text-[#B91C1C] sm:col-span-2">
            {serverError}
          </p>
        )}
        <Field label="Tên đăng nhập *" value={f.username} onChange={(x) => setF({ ...f, username: x.target.value })} error={e.username} />
        <Field label="Họ và tên *" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email *" type="email" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <label className="block">
          <span className="mb-1.5 block text-sm font-semibold">Vai trò</span>
          <select value={f.role} onChange={(x) => setF({ ...f, role: x.target.value as UserAccountRole })} className={areaCls}>
            {roles.map((r) => (
              <option key={r} value={r}>
                {roleLabel[r]}
              </option>
            ))}
          </select>
        </label>
        <Field label="Trạng thái ban đầu" value="Hoạt động" disabled hint="Tài khoản do Admin tạo được kích hoạt ngay." />
        <div className="sm:col-span-2">
          <PasswordField label="Mật khẩu ban đầu *" autoComplete="new-password" value={f.pw} onChange={(x) => setF({ ...f, pw: x.target.value })} error={e.pw} />
        </div>
        <div className="flex justify-end gap-3 sm:col-span-2">
          <Button type="button" variant="ghost" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" disabled={submitting}>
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
  const [e, setE] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const submit = async (ev: React.FormEvent) => {
    ev.preventDefault()
    if (submitting) return
    const n: Record<string, string> = {}
    if (!/^[a-z0-9._]{3,50}$/i.test(f.username.trim())) n.username = "Từ 3–50 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới."
    if (!f.name.trim()) n.name = "Vui lòng nhập họ tên."
    if (!mail.test(f.email.trim())) n.email = "Email chưa đúng định dạng."
    if (f.phone.trim() && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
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
    <Modal title="Chỉnh sửa tài khoản" onClose={onClose}>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        {serverError && (
          <p role="alert" className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-sm text-[#B91C1C] sm:col-span-2">
            {serverError}
          </p>
        )}
        <Field label="Tên đăng nhập *" value={f.username} onChange={(x) => setF({ ...f, username: x.target.value })} error={e.username} />
        <Field label="Họ và tên *" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email *" type="email" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <Field label="Ngày sinh" type="date" value={f.dateOfBirth} onChange={(x) => setF({ ...f, dateOfBirth: x.target.value })} />
        <label className="block">
          <span className="mb-1.5 block text-sm font-semibold">Giới tính</span>
          <select value={f.gender} onChange={(x) => setF({ ...f, gender: x.target.value as "" | UserGender })} className={areaCls}>
            <option value="">Chưa cập nhật</option>
            <option value="MALE">Nam</option>
            <option value="FEMALE">Nữ</option>
            <option value="OTHER">Khác</option>
          </select>
        </label>
        <div className="sm:col-span-2">
          <Field label="Vai trò" value={roleLabel[r]} disabled hint="Vai trò tài khoản không thể thay đổi sau khi tạo." />
        </div>
        <div className="flex justify-end gap-3 sm:col-span-2">
          <Button type="button" variant="ghost" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" disabled={submitting}>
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
  onClose,
  onSaved,
}: {
  id: string
  name: string
  role: UserAccountRole
  currentStatus: UserAccountStatus
  onClose: () => void
  onSaved: () => Promise<void>
}) {
  const options = settable.filter((s) => s !== currentStatus)
  const [s, setS] = useState<Exclude<AcctStatus, "PENDING_VERIFICATION">>(options[0] ?? "ACTIVE")
  const [reason, setReason] = useState("")
  const [err, setErr] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const go = async () => {
    if (submitting) return
    if (!reason.trim()) return setErr("Vui lòng nhập lý do thay đổi trạng thái.")
    setErr("")
    setSubmitting(true)
    try {
      await usersApi.updateUserStatus(id, {
        status: s,
        reason: reason.trim(),
      })
      await onSaved()
    } catch (error) {
      setErr(getErrorMessage(error))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal title="Đổi trạng thái tài khoản" onClose={onClose}>
      <p className="text-sm text-[#64748B]">
        <b className="text-[#111827]">{name}</b> · {roleLabel[role]} · hiện {statusLabel[currentStatus][0].toLowerCase()}
      </p>
      <div role="radiogroup" className="mt-4 grid gap-2">
        {options.map((o) => (
          <label
            key={o}
            className={`flex cursor-pointer items-center gap-3 rounded-xl border px-4 py-2.5 text-sm font-medium ${
              s === o ? "border-[#2563EB] bg-[#EFF6FF]" : "border-[#E2E8F0]"
            }`}
          >
            <input type="radio" name="st" checked={s === o} onChange={() => setS(o)} className="accent-[#2563EB]" />
            {statusLabel[o][0]}
          </label>
        ))}
      </div>
      <label className="mt-4 block">
        <span className="mb-1.5 block text-sm font-semibold">Lý do *</span>
        <textarea
          rows={3}
          placeholder="Nhập lý do thay đổi trạng thái để ghi vào lịch sử kiểm duyệt…"
          value={reason}
          onChange={(x) => setReason(x.target.value)}
          className={areaCls}
        />
      </label>
      {err && (
        <p role="alert" className="mt-2 text-xs text-[#B91C1C]">
          {err}
        </p>
      )}
      {(s === "BLOCKED" || s === "SUSPENDED" || s === "DEACTIVATED") && (
        <p className="mt-3 rounded-xl bg-[#FEF2F2] px-4 py-2.5 text-sm font-semibold text-[#B91C1C]">
          Người dùng sẽ không thể đăng nhập sau khi bạn xác nhận.
        </p>
      )}
      <div className="mt-6 flex justify-end gap-3">
        <Button variant="ghost" disabled={submitting} onClick={onClose}>
          Hủy
        </Button>
        <Button disabled={submitting} onClick={go}>
          {submitting ? "Đang cập nhật…" : "Xác nhận"}
        </Button>
      </div>
    </Modal>
  )
}
