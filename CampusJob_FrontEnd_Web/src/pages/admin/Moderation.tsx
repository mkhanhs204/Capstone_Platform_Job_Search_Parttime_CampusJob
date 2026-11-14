import { useCallback, useEffect, useMemo, useState } from "react"
import { AdminShell, showAdminToast } from "../../components/admin"
import AdminDropdown, { type DropdownOption } from "../../components/AdminDropdown"
import { Card, Modal, Toggle } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import {
  aiModerationPoliciesApi,
  getErrorMessage,
  normalizePolicyScope,
  normalizePolicyAction,
  formatUtcDateVi,
  type AIModerationPolicyDto,
  type PolicyScope,
  type PolicyModerationAction,
} from "../../api"
import { adminApi, type ModerationSummary } from "../../api/admin"
import { aactions } from "../../store"

const scopeBadgeConfig: Record<PolicyScope, { label: string; bg: string; text: string; border: string }> = {
  ALL: { label: "Tất cả nội dung", bg: "bg-sky", text: "text-brand", border: "border-blue-200/90" },
  JOB: { label: "Tin tuyển dụng", bg: "bg-[#e0ecff]", text: "text-[#1e40af]", border: "border-blue-200/90" },
  POST: { label: "Bài viết", bg: "bg-mint/75", text: "text-[#12793a]", border: "border-emerald-200/90" },
  COMMENT: { label: "Bình luận", bg: "bg-butter", text: "text-[#8a6a00]", border: "border-amber-200/90" },
  REVIEW: { label: "Đánh giá", bg: "bg-lilac", text: "text-[#5b34c9]", border: "border-violet-200/90" },
}

const actionBadgeConfig: Record<PolicyModerationAction, { label: string; bg: string; text: string; border: string }> = {
  PENDING_REVIEW: {
    label: "Chờ người duyệt",
    bg: "bg-snow",
    text: "text-navy",
    border: "border-rule",
  },
  FLAG: {
    label: "Cảnh báo tài khoản",
    bg: "bg-peach/80",
    text: "text-[#b45309]",
    border: "border-orange-200/90",
  },
  HIDE: {
    label: "Tự động ẩn / Chặn",
    bg: "bg-pink/80",
    text: "text-[#b4235a]",
    border: "border-rose-200/90",
  },
}

const actionDescription: Record<PolicyModerationAction, string> = {
  PENDING_REVIEW: "chuyển vào hàng đợi chờ Quản lý duyệt thủ công",
  FLAG: "tự động gắn cờ cảnh báo tài khoản người đăng (vi phạm quá 5 lần sẽ bị khóa vĩnh viễn)",
  HIDE: "tự động ẩn nội dung khỏi danh sách hiển thị công khai",
}

type SortBy = "active_newest" | "threshold_desc" | "threshold_asc" | "name_asc"

export default function Moderation() {
  const [q, setQ] = useState("")
  const [debouncedQ, setDebouncedQ] = useState("")
  const [scope, setScope] = useState<"" | PolicyScope>("")
  const [actionFilter, setActionFilter] = useState<"" | PolicyModerationAction>("")
  const [activeFilter, setActiveFilter] = useState<"" | "true" | "false">("")
  const [sortBy, setSortBy] = useState<SortBy>("active_newest")
  const [page, setPage] = useState(1)
  const PAGE_SIZE = 6

  const [rows, setRows] = useState<AIModerationPolicyDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [togglingId, setTogglingId] = useState<number | null>(null)
  const [summary, setSummary] = useState<ModerationSummary | null>(null)

  const [edit, setEdit] = useState<AIModerationPolicyDto | "new" | null>(null)

  const scopeFilterOptions: DropdownOption<"" | PolicyScope>[] = useMemo(
    () => [
      { value: "", label: "Mọi phạm vi" },
      { value: "ALL", label: "Tất cả nội dung" },
      { value: "JOB", label: "Tin tuyển dụng" },
      { value: "POST", label: "Bài viết" },
      { value: "COMMENT", label: "Bình luận" },
      { value: "REVIEW", label: "Đánh giá" },
    ],
    [],
  )

  const actionFilterOptions: DropdownOption<"" | PolicyModerationAction>[] = useMemo(
    () => [
      { value: "", label: "Mọi hành động" },
      { value: "HIDE", label: "Tự động ẩn / Chặn" },
      { value: "FLAG", label: "Cảnh báo tài khoản" },
      { value: "PENDING_REVIEW", label: "Chờ người duyệt" },
    ],
    [],
  )

  const statusFilterOptions: DropdownOption<"" | "true" | "false">[] = useMemo(
    () => [
      { value: "", label: "Mọi trạng thái" },
      { value: "true", label: "Đang bật", dotColor: "bg-[#22C55E]" },
      { value: "false", label: "Đang tắt", dotColor: "bg-[#94A3B8]" },
    ],
    [],
  )

  const sortOptions: DropdownOption<SortBy>[] = useMemo(
    () => [
      { value: "active_newest", label: "Sắp xếp: Mới nhất" },
      { value: "threshold_desc", label: "Ngưỡng AI: Cao → Thấp" },
      { value: "threshold_asc", label: "Ngưỡng AI: Thấp → Cao" },
      { value: "name_asc", label: "Tên quy tắc: A → Z" },
    ],
    [],
  )

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQ(q.trim())
    }, 300)
    return () => clearTimeout(timer)
  }, [q])

  const loadSummary = useCallback(async () => {
    try {
      const res = await adminApi.moderationSummary()
      setSummary(res)
    } catch {
      // ignore
    }
  }, [])

  const loadPolicies = useCallback(
    async (targetPage = page) => {
      setLoading(true)
      setErrorMsg("")
      try {
        const res = await aiModerationPoliciesApi.getPolicies({
          search: debouncedQ || undefined,
          scope: scope || undefined,
          isActive: activeFilter === "" ? undefined : activeFilter === "true",
          pageNumber: targetPage,
          pageSize: PAGE_SIZE,
        })
        const computedPages = Math.max(1, res.totalPages || Math.ceil(res.totalCount / PAGE_SIZE))
        if (targetPage > computedPages && res.totalCount > 0) {
          setPage(computedPages)
          return
        }
        setRows(res.items)
        setTotalCount(res.totalCount)
        setTotalPages(computedPages)
      } catch (err) {
        setErrorMsg(getErrorMessage(err))
      } finally {
        setLoading(false)
      }
    },
    [debouncedQ, scope, activeFilter, page],
  )

  useEffect(() => {
    loadPolicies(page)
  }, [loadPolicies, page])

  useEffect(() => {
    loadSummary()
  }, [loadSummary])

  const visibleRows = useMemo(() => {
    const filtered = actionFilter
      ? rows.filter((r) => normalizePolicyAction(r.moderationAction) === actionFilter)
      : [...rows]

    filtered.sort((a, b) => {
      // Ưu tiên quy tắc đang bật
      if (a.isActive !== b.isActive) {
        return a.isActive ? -1 : 1
      }
      if (sortBy === "threshold_desc") {
        return b.confidenceThreshold - a.confidenceThreshold || b.id - a.id
      }
      if (sortBy === "threshold_asc") {
        return a.confidenceThreshold - b.confidenceThreshold || b.id - a.id
      }
      if (sortBy === "name_asc") {
        return a.ruleName.localeCompare(b.ruleName, "vi")
      }
      const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
      const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0
      return timeB - timeA || b.id - a.id
    })

    return filtered
  }, [rows, actionFilter, sortBy])

  const activeCount = useMemo(() => rows.filter((r) => r.isActive).length, [rows])
  const inactiveCount = useMemo(() => rows.filter((r) => !r.isActive).length, [rows])

  // Phân trang
  const fromIndex = totalCount === 0 ? 0 : (page - 1) * PAGE_SIZE + 1
  const toIndex = totalCount === 0 ? 0 : (page - 1) * PAGE_SIZE + rows.length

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

  const handleToggle = async (policy: AIModerationPolicyDto, targetState?: boolean) => {
    if (togglingId === policy.id) return
    const nextActive = targetState !== undefined ? targetState : !policy.isActive
    const prevActive = policy.isActive
    setErrorMsg("")
    setTogglingId(policy.id)

    // Optimistic UI update
    setRows((prev) => prev.map((x) => (x.id === policy.id ? { ...x, isActive: nextActive } : x)))
    showAdminToast(
      `Đã ${nextActive ? "bật" : "tắt"} quy tắc “${policy.ruleName}”.`,
      "success",
      {
        label: "Hoàn tác",
        onAction: () => {
          void handleToggle(policy, prevActive)
        },
      }
    )

    try {
      await aiModerationPoliciesApi.updatePolicyStatus(policy.id, nextActive)
      if (activeFilter !== "") {
        await loadPolicies(page)
      }
      loadSummary()
      aactions.fetchModerationPolicies()
    } catch (err) {
      // Rollback on error
      setRows((prev) => prev.map((x) => (x.id === policy.id ? { ...x, isActive: prevActive } : x)))
      setErrorMsg(getErrorMessage(err))
    } finally {
      setTogglingId(null)
    }
  }

  const clearFilters = () => {
    setQ("")
    setDebouncedQ("")
    setScope("")
    setActionFilter("")
    setActiveFilter("")
    setPage(1)
  }

  const hasFilters = Boolean(q.trim() || scope || actionFilter || activeFilter)

  return (
    <AdminShell
      active="moderation"
      title="Quy tắc AI"
      intro="Quản lý quy tắc và ngưỡng độ tin cậy AI để tự động sàng lọc nội dung. Tài khoản bị cảnh báo vi phạm quá 5 lần sẽ tự động bị khóa vĩnh viễn."
    >
      {/* KPI Stats Cards - Pastel Bento đồng bộ Admin & Manager */}
      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {/* Card 1: Tổng quy tắc AI */}
        <div className="flex min-h-40 flex-col justify-between rounded-[28px] border-2 border-blue-400/80 bg-sky p-5 transition-all hover:shadow-[0_18px_40px_-28px_rgba(29,78,216,.45)]">
          <div>
            <div className="flex items-center justify-between gap-2">
              <span className="text-sm font-semibold text-navy">Tổng quy tắc AI</span>
              <span className="grid size-9 shrink-0 place-items-center rounded-2xl bg-white/75 text-brand">
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                  <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
                  <path d="m9 12 2 2 4-4" />
                </svg>
              </span>
            </div>
            <div className="mt-3 flex flex-wrap items-baseline gap-2">
              <p className="font-display text-4xl font-extrabold leading-none text-navy">
                {summary?.totalPolicies ?? totalCount}
              </p>
              <span className="rounded-full bg-white/80 px-3 py-1 text-xs font-bold text-brand">
                quy tắc
              </span>
            </div>
          </div>
          <p className="mt-3 text-xs leading-5 text-ink-soft">
            Hệ thống kiểm duyệt tự động nền tảng
          </p>
        </div>

        {/* Card 2: Đang kích hoạt */}
        <div className="flex min-h-40 flex-col justify-between rounded-[28px] border-2 border-emerald-500/70 bg-mint/60 p-5 transition-all hover:shadow-[0_18px_40px_-28px_rgba(29,78,216,.45)]">
          <div>
            <div className="flex items-center justify-between gap-2">
              <span className="text-sm font-semibold text-navy">Đang kích hoạt</span>
              <span className="grid size-9 shrink-0 place-items-center rounded-2xl bg-white/75 text-[#12793a]">
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                  <path d="M22 12h-4l-3 9L9 3l-3 9H2" />
                </svg>
              </span>
            </div>
            <div className="mt-3 flex flex-wrap items-baseline gap-2">
              <p className="font-display text-4xl font-extrabold leading-none text-navy">
                {summary?.activePolicies ?? activeCount}
              </p>
              <span className="inline-flex items-center gap-1.5 rounded-full bg-white/80 px-3 py-1 text-xs font-bold text-[#12793a]">
                <span className="relative flex h-2 w-2">
                  <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-400 opacity-75" />
                  <span className="relative inline-flex h-2 w-2 rounded-full bg-[#12793a]" />
                </span>
                Đang quét 24/7
              </span>
            </div>
          </div>
          <p className="mt-3 text-xs leading-5 text-ink-soft">
            Ưu tiên xử lý tự động trong luồng dữ liệu
          </p>
        </div>

        {/* Card 3: Tác vụ kiểm duyệt 7 ngày */}
        <div className="flex min-h-40 flex-col justify-between rounded-[28px] border-2 border-violet-400/80 bg-lilac p-5 transition-all hover:shadow-[0_18px_40px_-28px_rgba(29,78,216,.45)]">
          <div>
            <div className="flex items-center justify-between gap-2">
              <span className="text-sm font-semibold text-navy">Tác vụ 7 ngày qua</span>
              <span className="grid size-9 shrink-0 place-items-center rounded-2xl bg-white/75 text-[#5b34c9]">
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                  <polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2" />
                </svg>
              </span>
            </div>
            <div className="mt-3 flex flex-wrap items-baseline gap-2">
              <p className="font-display text-4xl font-extrabold leading-none text-navy">
                {summary ? summary.actionsLast7Days : inactiveCount}
              </p>
              <span className="rounded-full bg-white/80 px-3 py-1 text-xs font-bold text-[#5b34c9]">
                {summary ? "lượt xử lý" : "tạm tắt"}
              </span>
            </div>
          </div>
          <p className="mt-3 text-xs leading-5 text-ink-soft">
            {summary
              ? summary.actionsLast7Days >= summary.actionsPrevious7Days
                ? `▲ Tăng so với 7 ngày trước (${summary.actionsPrevious7Days} lượt)`
                : `▼ Giảm so với 7 ngày trước (${summary.actionsPrevious7Days} lượt)`
              : "Có thể kích hoạt lại bất kỳ lúc nào"}
          </p>
        </div>

        {/* Card 4: Nội dung gắn cờ & chờ duyệt */}
        <div className="flex min-h-40 flex-col justify-between rounded-[28px] border-2 border-amber-500/75 bg-butter p-5 transition-all hover:shadow-[0_18px_40px_-28px_rgba(29,78,216,.45)]">
          <div>
            <div className="flex items-center justify-between gap-2">
              <span className="text-sm font-semibold text-navy">Nội dung cảnh báo</span>
              <span className="grid size-9 shrink-0 place-items-center rounded-2xl bg-white/75 text-[#8a6a00]">
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                  <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
                  <line x1="4" y1="22" x2="4" y2="15" />
                </svg>
              </span>
            </div>
            <div className="mt-3 flex flex-wrap items-baseline gap-2">
              <p className="font-display text-3xl sm:text-4xl font-extrabold leading-none text-navy">
                {summary ? summary.flaggedContent : "Tự động"}
              </p>
              <span className="rounded-full bg-white/80 px-3 py-1 text-xs font-bold text-[#8a6a00]">
                {summary ? "mục vi phạm" : "bảo vệ"}
              </span>
            </div>
          </div>
          <p className="mt-3 text-xs leading-5 text-ink-soft">
            {summary?.pendingContent
              ? `${summary.pendingContent} mục chờ duyệt thủ công`
              : "Ngưỡng tin cậy khuyến nghị từ 75% – 95%"}
          </p>
        </div>
      </div>

      {/* Toolbar: Search, Filters & Add Rule Button */}
      <div className="mb-6 rounded-[24px] border-2 border-slate-400/80 bg-white p-4 shadow-[0_14px_32px_-26px_rgba(29,78,216,.35)]">
        {/* Hàng 1: Ô tìm kiếm mở rộng & Nút Thêm quy tắc mới */}
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="relative flex-1">
            <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-ink-soft">
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                <circle cx="11" cy="11" r="7" />
                <path d="m20 20-3.5-3.5" />
              </svg>
            </span>
            <input
              aria-label="Tìm quy tắc"
              placeholder="Tìm kiếm theo tên quy tắc kiểm duyệt…"
              maxLength={100}
              value={q}
              onChange={(e) => {
                setQ(e.target.value)
                setPage(1)
              }}
              className="h-10 w-full rounded-full border border-slate-200/90 bg-snow/80 pl-10 pr-9 text-sm text-navy placeholder:text-ink-soft outline-none transition focus:border-brand focus:bg-white focus:ring-2 focus:ring-brand/15"
            />
            {q && (
              <button
                type="button"
                aria-label="Xóa từ khóa tìm kiếm"
                onClick={() => {
                  setQ("")
                  setPage(1)
                }}
                className="absolute right-3 top-1/2 -translate-y-1/2 text-ink-soft hover:text-navy cursor-pointer"
              >
                <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
                  <path d="m5 5 10 10M15 5 5 15" />
                </svg>
              </button>
            )}
          </div>

          <button
            type="button"
            onClick={() => setEdit("new")}
            className="inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-full bg-brand px-5 text-sm font-semibold text-white shadow-[0_8px_20px_-8px_rgba(29,78,216,.7)] transition hover:bg-[#1741b8] cursor-pointer"
          >
            <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round">
              <path d="M10 4v12M4 10h12" />
            </svg>
            Thêm quy tắc mới
          </button>
        </div>

        {/* Hàng 2: Bộ lọc (bên trái) và Sắp xếp (bên phải) */}
        <div className="mt-3.5 flex flex-col gap-3 border-t border-rule pt-3.5 md:flex-row md:items-center md:justify-between">
          {/* Cụm bộ lọc bên trái */}
          <div className="flex flex-wrap items-center gap-2.5">
            <span className="hidden sm:inline-flex items-center gap-1.5 text-xs font-semibold text-ink-soft mr-0.5">
              <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                <path d="M2.5 5h15M5 10h10M7.5 15h5" />
              </svg>
              Bộ lọc:
            </span>

            {/* Dropdown Phạm vi */}
            <AdminDropdown
              ariaLabel="Lọc phạm vi"
              value={scope}
              onChange={(val) => {
                setScope(val)
                setPage(1)
              }}
              options={scopeFilterOptions}
              menuWidth="w-56"
            />

            {/* Dropdown Hành động */}
            <AdminDropdown
              ariaLabel="Lọc hành động"
              value={actionFilter}
              onChange={(val) => {
                setActionFilter(val)
              }}
              options={actionFilterOptions}
              menuWidth="w-56"
            />

            {/* Dropdown Trạng thái */}
            <AdminDropdown
              ariaLabel="Lọc trạng thái"
              value={activeFilter}
              onChange={(val) => {
                setActiveFilter(val)
                setPage(1)
              }}
              options={statusFilterOptions}
              menuWidth="w-48"
            />

            {/* Nút Xóa bộ lọc */}
            {hasFilters && (
              <button
                type="button"
                onClick={clearFilters}
                className="inline-flex h-10 items-center gap-1.5 rounded-full border border-rose-200/90 bg-pink/40 px-3.5 text-xs font-semibold text-[#b4235a] transition hover:bg-pink/70 cursor-pointer"
              >
                <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
                  <path d="m5 5 10 10M15 5 5 15" />
                </svg>
                Xóa bộ lọc
              </button>
            )}
          </div>

          {/* Cụm Sắp xếp bên phải */}
          <div className="flex items-center gap-2 shrink-0 self-end md:self-auto">
            <AdminDropdown
              ariaLabel="Sắp xếp quy tắc"
              value={sortBy}
              onChange={(val) => setSortBy(val)}
              options={sortOptions}
              menuWidth="w-56"
            />
          </div>
        </div>
      </div>

      {errorMsg && (
        <div role="alert" className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-pink/40 px-4 py-3 text-sm text-[#b4235a]">
          <span>{errorMsg}</span>
          <button
            type="button"
            onClick={() => void loadPolicies(page)}
            className="rounded-full bg-white px-3.5 py-1 text-xs font-semibold text-[#b4235a] shadow-2xs transition hover:bg-rose-50 cursor-pointer"
          >
            Thử lại
          </button>
        </div>
      )}

      {/* Danh sách quy tắc */}
      {loading && rows.length === 0 ? (
        <Card className="py-16 text-center text-sm text-ink-soft">
          <div className="mx-auto mb-3 grid size-10 place-items-center rounded-full bg-sky text-brand">
            <svg viewBox="0 0 24 24" className="size-5 animate-spin" fill="none" stroke="currentColor" strokeWidth="2">
              <path d="M21 12a9 9 0 0 0-9-9 9.75 9.75 0 0 0-6.74 2.74L3 8" strokeLinecap="round" />
            </svg>
          </div>
          Đang tải danh sách quy tắc kiểm duyệt AI từ hệ thống…
        </Card>
      ) : visibleRows.length > 0 ? (
        <div className="space-y-3.5">
          {visibleRows.map((r) => {
            const sc = normalizePolicyScope(r.ruleScope)
            const act = normalizePolicyAction(r.moderationAction)
            const scopeConf = scopeBadgeConfig[sc] || scopeBadgeConfig.ALL
            const actionConf = actionBadgeConfig[act] || actionBadgeConfig.PENDING_REVIEW

            return (
              <div
                key={r.id}
                className={`group relative overflow-hidden rounded-[24px] border-2 p-5 transition-all duration-200 ${
                  r.isActive
                    ? "border-slate-400/80 bg-white shadow-[0_12px_30px_-24px_rgba(29,78,216,.28)] hover:border-brand/60 hover:shadow-[0_18px_40px_-26px_rgba(29,78,216,.4)]"
                    : "border-slate-300 bg-snow/80 opacity-80 hover:opacity-100"
                }`}
              >
                <div className="grid items-center gap-4 lg:grid-cols-[minmax(0,1.8fr)_minmax(240px,1.2fr)_auto]">
                  {/* Cột trái: Tên quy tắc + Badges + Mô tả */}
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <p className="font-display text-base font-bold text-navy sm:text-lg">
                        {r.ruleName}
                      </p>

                      {/* Scope Badge */}
                      <span
                        className={`inline-flex items-center rounded-lg border px-2.5 py-0.5 text-xs font-semibold ${scopeConf.bg} ${scopeConf.text} ${scopeConf.border}`}
                      >
                        {scopeConf.label}
                      </span>

                      {/* Action Badge */}
                      <span
                        className={`inline-flex items-center rounded-lg border px-2.5 py-0.5 text-xs font-semibold ${actionConf.bg} ${actionConf.text} ${actionConf.border}`}
                      >
                        {actionConf.label}
                      </span>

                      {/* Status indicator */}
                      {r.isActive ? (
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-emerald-300/75 bg-mint px-2.5 py-0.5 text-[11px] font-bold text-[#12793a]">
                          <span className="size-1.5 rounded-full bg-[#12793a]" />
                          Đang bật
                        </span>
                      ) : (
                        <span className="inline-flex items-center rounded-full border border-slate-300/80 bg-mist px-2.5 py-0.5 text-[11px] font-semibold text-ink-soft">
                          Đã tắt
                        </span>
                      )}
                    </div>

                    <p className="mt-1.5 text-xs leading-relaxed text-ink-soft sm:text-sm">
                      Khi AI phát hiện vi phạm đạt ngưỡng tin cậy, hệ thống sẽ{" "}
                      <span className="font-semibold text-navy">{actionDescription[act]}</span>.
                    </p>

                    <div className="mt-2 flex items-center gap-2 text-[11px] text-ink-soft">
                      <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.8">
                        <rect x="3" y="4" width="14" height="13" rx="2" strokeLinecap="round" />
                        <path d="M16 2v4M4 2v4M3 8h14" strokeLinecap="round" />
                      </svg>
                      <span>Khởi tạo lúc {formatUtcDateVi(r.createdAtUtc)}</span>
                      <span>·</span>
                      <span className="font-mono font-semibold text-navy">Mã quy tắc: #{r.id}</span>
                    </div>
                  </div>

                  {/* Cột giữa: Thanh đo Ngưỡng tin cậy AI */}
                  <div className="flex flex-col justify-center rounded-2xl border border-rule bg-snow px-4 py-3">
                    <div className="flex items-center justify-between text-xs">
                      <span className="font-medium text-ink-soft">Ngưỡng tin cậy AI:</span>
                      <span className="font-mono text-sm font-extrabold text-brand">
                        {r.confidenceThreshold}%
                      </span>
                    </div>
                    <div className="mt-2 h-2 w-full overflow-hidden rounded-full bg-mist">
                      <div
                        className={`h-full rounded-full transition-all duration-300 ${
                          r.confidenceThreshold >= 85
                            ? "bg-gradient-to-r from-brand to-[#4f46e5]"
                            : r.confidenceThreshold >= 70
                            ? "bg-gradient-to-r from-[#12793a] to-brand"
                            : "bg-gradient-to-r from-amber-500 to-orange-500"
                        }`}
                        style={{ width: `${Math.min(100, Math.max(0, r.confidenceThreshold))}%` }}
                      />
                    </div>
                    <p className="mt-1 text-[11px] text-ink-soft">
                      Độ tin cậy ≥ {r.confidenceThreshold}% sẽ tự động áp dụng hành động
                    </p>
                  </div>

                  {/* Cột phải: Nút Sửa & Công tắc Bật/Tắt */}
                  <div className="flex items-center justify-end gap-3 lg:pl-2">
                    <button
                      type="button"
                      onClick={() => setEdit(r)}
                      className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-snow px-4 py-2 text-xs font-semibold text-navy shadow-2xs transition hover:border-brand/50 hover:bg-sky/70 hover:text-brand cursor-pointer"
                    >
                      <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                        <path d="M13.5 3.5a2.1 2.1 0 0 1 3 3L6 17l-4 1 1-4Z" />
                      </svg>
                      Sửa
                    </button>
                    <Toggle
                      on={r.isActive}
                      onChange={() => void handleToggle(r)}
                      label={`Bật quy tắc ${r.ruleName}`}
                    />
                  </div>
                </div>
              </div>
            )
          })}
        </div>
      ) : (
        <div className="rounded-[24px] border-2 border-dashed border-slate-400/75 bg-snow/70 p-12 text-center">
          <div className="mx-auto mb-3 grid size-12 place-items-center rounded-2xl bg-sky text-brand">
            <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
              <path d="m9 12 2 2 4-4" />
            </svg>
          </div>
          <p className="font-display text-lg font-bold text-navy">
            Không tìm thấy quy tắc kiểm duyệt nào
          </p>
          <p className="mx-auto mt-1.5 max-w-sm text-sm text-ink-soft">
            {hasFilters
              ? "Thử bỏ bớt bộ lọc hoặc thay đổi từ khóa tìm kiếm để xem kết quả khác."
              : "Chưa có quy tắc kiểm duyệt AI nào trong hệ thống. Nhấn “Thêm quy tắc mới” để khởi tạo."}
          </p>
          {hasFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="mt-4 inline-flex items-center gap-1.5 text-sm font-semibold text-brand hover:underline cursor-pointer"
            >
              <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
                <path d="m5 5 10 10M15 5 5 15" />
              </svg>
              Xóa bộ lọc tìm kiếm
            </button>
          )}
        </div>
      )}

      {/* Phân trang hoàn chỉnh (Rich Pagination) */}
      {totalCount > 0 && (
        <div className="mt-6 flex flex-wrap items-center justify-between gap-4 rounded-[24px] border-2 border-slate-400/80 bg-white px-5 py-3.5 shadow-[0_14px_32px_-26px_rgba(29,78,216,.35)] text-xs">
          {/* Bên trái: Thông tin số lượng hiển thị */}
          <div className="text-ink-soft">
            Hiển thị <b className="font-semibold text-navy">{fromIndex}</b> -{" "}
            <b className="font-semibold text-navy">{toIndex}</b> trong tổng số{" "}
            <b className="font-semibold text-navy">{totalCount.toLocaleString("vi-VN")}</b> quy tắc AI
          </div>

          {/* Bên phải: Cụm nút điều hướng trang */}
          <div className="flex flex-wrap items-center gap-1">
            {/* Nút về trang đầu */}
            <button
              type="button"
              title="Trang đầu"
              aria-label="Trang đầu"
              disabled={page <= 1 || loading}
              onClick={() => setPage(1)}
              className="inline-flex h-8 w-8 items-center justify-center rounded-xl border border-rule bg-snow/70 font-medium text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
            >
              «
            </button>

            {/* Nút trang trước */}
            <button
              type="button"
              title="Trang trước"
              aria-label="Trang trước"
              disabled={page <= 1 || loading}
              onClick={() => setPage((p) => Math.max(1, p - 1))}
              className="inline-flex h-8 items-center justify-center gap-1 rounded-xl border border-rule bg-snow/70 px-2.5 font-medium text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
            >
              ‹ Trước
            </button>

            {/* Các nút số trang */}
            {pageNumbers.map((p, idx) =>
              p === "ellipsis" ? (
                <span
                  key={`ellipsis-${idx}`}
                  className="inline-flex h-8 w-7 items-center justify-center text-ink-soft"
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
                      ? "inline-flex h-8 min-w-8 items-center justify-center rounded-xl bg-brand px-2.5 font-bold text-white shadow-[0_6px_14px_-6px_rgba(29,78,216,.65)]"
                      : "inline-flex h-8 min-w-8 items-center justify-center rounded-xl border border-rule bg-snow/70 px-2.5 font-medium text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy cursor-pointer"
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
              disabled={page >= totalPages || loading}
              onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
              className="inline-flex h-8 items-center justify-center gap-1 rounded-xl border border-rule bg-snow/70 px-2.5 font-medium text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
            >
              Sau ›
            </button>

            {/* Nút đến trang cuối */}
            <button
              type="button"
              title="Trang cuối"
              aria-label="Trang cuối"
              disabled={page >= totalPages || loading}
              onClick={() => setPage(totalPages)}
              className="inline-flex h-8 w-8 items-center justify-center rounded-xl border border-rule bg-snow/70 font-medium text-ink-soft transition hover:border-brand/40 hover:bg-sky/50 hover:text-navy disabled:cursor-not-allowed disabled:opacity-40 cursor-pointer"
            >
              »
            </button>
          </div>
        </div>
      )}

      <p className="mt-4 text-xs text-ink-soft">
        * Lưu ý: Tắt một quy tắc không hoàn tác các kết quả kiểm duyệt đã xử lý trước đó.
      </p>

      {/* Modal Form Thêm / Sửa quy tắc */}
      {edit && (
        <PolicyForm
          policy={edit === "new" ? null : edit}
          onClose={() => setEdit(null)}
          onSaved={async (isNew) => {
            setEdit(null)
            const nextPage = isNew ? 1 : page
            if (isNew) setPage(1)
            await Promise.all([loadPolicies(nextPage), aactions.fetchModerationPolicies()])
            loadSummary()
            showAdminToast(
              isNew
                ? "Đã thêm quy tắc kiểm duyệt mới thành công."
                : "Đã cập nhật quy tắc kiểm duyệt thành công."
            )
          }}
        />
      )}
    </AdminShell>
  )
}

const modalScopeOptions: DropdownOption<PolicyScope>[] = [
  { value: "ALL", label: "Tất cả nội dung" },
  { value: "JOB", label: "Tin tuyển dụng" },
  { value: "POST", label: "Bài viết" },
  { value: "COMMENT", label: "Bình luận" },
  { value: "REVIEW", label: "Đánh giá" },
]

const modalActionOptions: DropdownOption<PolicyModerationAction>[] = [
  { value: "PENDING_REVIEW", label: "Chờ Quản lý duyệt thủ công" },
  { value: "FLAG", label: "Cảnh báo tài khoản người đăng (quá 5 lần khóa vĩnh viễn)" },
  { value: "HIDE", label: "Tự động ẩn nội dung" },
]

function PolicyForm({
  policy,
  onClose,
  onSaved,
}: {
  policy: AIModerationPolicyDto | null
  onClose: () => void
  onSaved: (isNew: boolean) => Promise<void>
}) {
  const [ruleName, setRuleName] = useState(policy?.ruleName ?? "")
  const [scope, setScope] = useState<PolicyScope>(policy ? normalizePolicyScope(policy.ruleScope) : "ALL")
  const [threshold, setThreshold] = useState(String(policy?.confidenceThreshold ?? 80))
  const [action, setAction] = useState<PolicyModerationAction>(policy ? normalizePolicyAction(policy.moderationAction) : "PENDING_REVIEW")
  const [active, setActive] = useState(policy?.isActive ?? true)

  const [errors, setErrors] = useState<{ ruleName?: string; threshold?: string }>({})
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const save = async (e: React.FormEvent) => {
    e.preventDefault()
    if (submitting) return

    const n: typeof errors = {}
    const trimmedName = ruleName.trim()
    if (!trimmedName) n.ruleName = "Vui lòng nhập tên quy tắc kiểm duyệt."
    else if (trimmedName.length > 150) n.ruleName = "Tên quy tắc không vượt quá 150 ký tự."

    const numThreshold = Number(threshold)
    if (threshold.trim() === "" || Number.isNaN(numThreshold) || numThreshold < 0 || numThreshold > 100) {
      n.threshold = "Ngưỡng độ tin cậy phải nằm trong khoảng từ 0 đến 100."
    } else if (Math.round(numThreshold * 100) !== numThreshold * 100) {
      n.threshold = "Ngưỡng độ tin cậy chỉ hỗ trợ tối đa 2 chữ số thập phân."
    }

    setErrors(n)
    setServerError("")
    if (Object.keys(n).length) return

    setSubmitting(true)
    try {
      const payload = {
        ruleName: trimmedName,
        ruleScope: scope,
        confidenceThreshold: numThreshold,
        moderationAction: action,
        isActive: active,
      }
      if (policy) {
        await aiModerationPoliciesApi.updatePolicy(policy.id, payload)
        await onSaved(false)
      } else {
        await aiModerationPoliciesApi.createPolicy(payload)
        await onSaved(true)
      }
    } catch (err) {
      setServerError(getErrorMessage(err))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal title={policy ? "Sửa quy tắc kiểm duyệt" : "Thêm quy tắc kiểm duyệt"} onClose={onClose}>
      <form onSubmit={save} noValidate className="space-y-4">
        {serverError && (
          <p role="alert" className="rounded-2xl border border-rose-200 bg-pink/40 px-4 py-3 text-sm text-[#b4235a]">
            {serverError}
          </p>
        )}

        <Field
          label="Tên quy tắc / Chính sách *"
          placeholder="Ví dụ: Phát hiện lừa đảo & thu phí đặt cọc"
          maxLength={150}
          value={ruleName}
          onChange={(e) => setRuleName(e.target.value)}
          error={errors.ruleName}
        />

        <div className="grid gap-4 sm:grid-cols-2">
          <div>
            <span className="mb-1.5 block text-sm font-semibold text-navy">Phạm vi áp dụng</span>
            <AdminDropdown
              ariaLabel="Phạm vi áp dụng"
              value={scope}
              onChange={(val) => setScope(val)}
              options={modalScopeOptions}
              className="w-full"
            />
          </div>

          <Field
            label="Ngưỡng độ tin cậy AI (%) *"
            type="number"
            min={0}
            max={100}
            step="0.01"
            placeholder="80"
            value={threshold}
            onChange={(e) => setThreshold(e.target.value)}
            error={errors.threshold}
          />
        </div>

        <div>
          <span className="mb-1.5 block text-sm font-semibold text-navy">Hành động khi AI phát hiện</span>
          <AdminDropdown
            ariaLabel="Hành động khi AI phát hiện"
            value={action}
            onChange={(val) => setAction(val)}
            options={modalActionOptions}
            className="w-full"
          />
        </div>

        <label className="flex items-center justify-between rounded-2xl border border-rule bg-snow/80 p-3.5 text-sm font-semibold text-navy">
          <span>Kích hoạt quy tắc ngay</span>
          <Toggle on={active} onChange={setActive} label="Kích hoạt" />
        </label>

        <div className="flex justify-end gap-3 pt-2">
          <Button type="button" variant="ghost" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? "Đang lưu…" : "Lưu quy tắc"}
          </Button>
        </div>
      </form>
    </Modal>
  )
}
