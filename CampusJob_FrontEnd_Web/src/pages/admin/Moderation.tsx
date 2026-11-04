import { useCallback, useEffect, useMemo, useState } from "react"
import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Modal, Toggle, areaCls } from "../../components/seeker"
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
import { aactions } from "../../store"

const PER_PAGE = 8

const scopes: [PolicyScope, string][] = [
  ["ALL", "Tất cả nội dung"],
  ["JOB", "Tin tuyển dụng"],
  ["POST", "Bài viết"],
  ["COMMENT", "Bình luận"],
  ["REVIEW", "Đánh giá"],
]

const scopeLabel: Record<PolicyScope, string> = {
  ALL: "Tất cả nội dung",
  JOB: "Tin tuyển dụng",
  POST: "Bài viết",
  COMMENT: "Bình luận",
  REVIEW: "Đánh giá",
}

const actionOptions: [PolicyModerationAction, string][] = [
  ["PENDING_REVIEW", "Chờ Quản lý duyệt thủ công"],
  ["FLAG", "Gắn cờ cảnh báo vi phạm"],
  ["HIDE", "Tự động ẩn nội dung"],
]

const actionPill: Record<PolicyModerationAction, [string, string]> = {
  PENDING_REVIEW: ["Chờ duyệt thủ công", "bg-[#FEF3C7] text-[#92400E]"],
  FLAG: ["Gắn cờ cảnh báo", "bg-[#FFEDD5] text-[#C2410C]"],
  HIDE: ["Tự động ẩn / Chặn", "bg-[#FEE2E2] text-[#B91C1C]"],
}

const actionDescription: Record<PolicyModerationAction, string> = {
  PENDING_REVIEW: "chuyển vào hàng đợi chờ quản lý duyệt thủ công",
  FLAG: "tự động gắn cờ cảnh báo trên nội dung",
  HIDE: "tự động ẩn nội dung khỏi danh sách công khai",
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

  const [rows, setRows] = useState<AIModerationPolicyDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [togglingId, setTogglingId] = useState<number | null>(null)
  const [toast, setToast] = useState<{ policyId: number; ruleName: string; previousActive: boolean; currentActive: boolean } | null>(null)

  const [edit, setEdit] = useState<AIModerationPolicyDto | "new" | null>(null)

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQ(q.trim())
    }, 300)
    return () => clearTimeout(timer)
  }, [q])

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

  const visibleRows = useMemo(() => {
    const filtered = actionFilter
      ? rows.filter((r) => normalizePolicyAction(r.moderationAction) === actionFilter)
      : [...rows]

    filtered.sort((a, b) => {
      // Luôn ưu tiên quy tắc đang bật lên trước quy tắc đã tắt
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

  const handleToggle = async (policy: AIModerationPolicyDto, targetState?: boolean) => {
    if (togglingId === policy.id) return
    const nextActive = targetState !== undefined ? targetState : !policy.isActive
    const prevActive = policy.isActive
    setErrorMsg("")
    setTogglingId(policy.id)

    // Optimistic UI update
    setRows((prev) => prev.map((x) => (x.id === policy.id ? { ...x, isActive: nextActive } : x)))
    setToast({
      policyId: policy.id,
      ruleName: policy.ruleName,
      previousActive: prevActive,
      currentActive: nextActive,
    })

    try {
      await aiModerationPoliciesApi.updatePolicyStatus(policy.id, nextActive)
      if (activeFilter !== "") {
        await loadPolicies(page)
      }
      aactions.fetchModerationPolicies()
    } catch (err) {
      // Rollback on error
      setRows((prev) => prev.map((x) => (x.id === policy.id ? { ...x, isActive: prevActive } : x)))
      setToast(null)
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
      title="Kiểm duyệt nội dung"
      intro="Quản lý quy tắc và ngưỡng độ tin cậy AI để tự động sàng lọc bài viết, bình luận, tin tuyển dụng và đánh giá."
    >
      {/* Thanh tóm tắt tổng quan tình trạng quy tắc */}
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-white px-4 py-3">
        <div className="flex flex-wrap items-center gap-4 text-xs sm:text-sm">
          <span className="font-semibold text-[#111827]">
            Tổng cộng <b className="font-mono text-[#2563EB]">{totalCount}</b> quy tắc AI
          </span>
          <span className="h-4 w-px bg-[#E2E8F0]" />
          <span className="inline-flex items-center gap-1.5 text-[#64748B]">
            <span className="size-2 rounded-full bg-[#22C55E]" />
            <b className="font-semibold text-[#111827]">{activeCount}</b> đang bật
          </span>
          <span className="inline-flex items-center gap-1.5 text-[#64748B]">
            <span className="size-2 rounded-full bg-[#CBD5E1]" />
            <b className="font-semibold text-[#111827]">{inactiveCount}</b> đang tắt
          </span>
        </div>
        <span className="text-xs text-[#64748B]">
          Quy tắc đang bật được ưu tiên hiển thị lên đầu danh sách
        </span>
      </div>

      {/* Thanh tìm kiếm, bộ lọc và nút Thêm quy tắc cùng hàng */}
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-1 flex-wrap items-center gap-2.5">
          {/* Ô tìm kiếm có icon kính lúp */}
          <div className="relative w-full sm:w-72">
            <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-[#64748B]">
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <circle cx="11" cy="11" r="7" />
                <path d="m20 20-3.5-3.5" />
              </svg>
            </span>
            <input
              aria-label="Tìm quy tắc"
              placeholder="Tìm theo tên quy tắc…"
              maxLength={100}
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

          {/* Select Phạm vi */}
          <div className="relative">
            <select
              aria-label="Lọc phạm vi"
              value={scope}
              onChange={(e) => {
                setScope(e.target.value as typeof scope)
                setPage(1)
              }}
              className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
            >
              <option value="">Mọi phạm vi</option>
              {scopes.map(([k, l]) => (
                <option key={k} value={k}>
                  {l}
                </option>
              ))}
            </select>
            <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="m5 7.5 5 5 5-5" />
            </svg>
          </div>

          {/* Select Hành động */}
          <div className="relative">
            <select
              aria-label="Lọc hành động"
              value={actionFilter}
              onChange={(e) => setActionFilter(e.target.value as typeof actionFilter)}
              className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
            >
              <option value="">Mọi hành động</option>
              {actionOptions.map(([k]) => (
                <option key={k} value={k}>
                  {actionPill[k][0]}
                </option>
              ))}
            </select>
            <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="m5 7.5 5 5 5-5" />
            </svg>
          </div>

          {/* Select Trạng thái */}
          <div className="relative">
            <select
              aria-label="Lọc trạng thái"
              value={activeFilter}
              onChange={(e) => {
                setActiveFilter(e.target.value as typeof activeFilter)
                setPage(1)
              }}
              className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
            >
              <option value="">Mọi trạng thái</option>
              <option value="true">Đang bật</option>
              <option value="false">Đang tắt</option>
            </select>
            <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="m5 7.5 5 5 5-5" />
            </svg>
          </div>

          {/* Select Sắp xếp */}
          <div className="relative">
            <select
              aria-label="Sắp xếp quy tắc"
              value={sortBy}
              onChange={(e) => setSortBy(e.target.value as SortBy)}
              className="h-10 appearance-none rounded-lg border border-[#E2E8F0] bg-white pl-3.5 pr-9 text-sm font-medium text-[#111827] outline-none transition hover:border-[#CBD5E1] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 cursor-pointer"
            >
              <option value="active_newest">Sắp xếp: Mới nhất</option>
              <option value="threshold_desc">Ngưỡng AI: Cao → Thấp</option>
              <option value="threshold_asc">Ngưỡng AI: Thấp → Cao</option>
              <option value="name_asc">Tên quy tắc: A → Z</option>
            </select>
            <svg viewBox="0 0 20 20" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="m5 7.5 5 5 5-5" />
            </svg>
          </div>

          {/* Nút Xóa bộ lọc */}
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

        {/* Nút Thêm quy tắc màu thương hiệu #2563EB */}
        <button
          type="button"
          onClick={() => setEdit("new")}
          className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#1D4ED8] cursor-pointer"
        >
          <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
            <path d="M10 4v12M4 10h12" />
          </svg>
          Thêm quy tắc
        </button>
      </div>

      {/* Phản hồi khi bật/tắt quy tắc kèm nút Hoàn tác */}
      {toast && (
        <div
          role="status"
          className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-2.5 text-xs sm:text-sm text-[#1E3A8A]"
        >
          <span>
            Đã <b>{toast.currentActive ? "bật" : "tắt"}</b> quy tắc <b>“{toast.ruleName}”</b>.
          </span>
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={() => {
                const target = rows.find((r) => r.id === toast.policyId)
                if (target) void handleToggle(target, toast.previousActive)
              }}
              className="font-semibold text-[#2563EB] underline underline-offset-2 hover:text-[#1D4ED8] cursor-pointer"
            >
              Hoàn tác
            </button>
            <button
              type="button"
              aria-label="Đóng thông báo"
              onClick={() => setToast(null)}
              className="text-[#64748B] hover:text-[#111827] cursor-pointer"
            >
              ✕
            </button>
          </div>
        </div>
      )}

      {errorMsg && (
        <div role="alert" className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-sm text-[#B91C1C]">
          <span>{errorMsg}</span>
          <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => loadPolicies(page)}>
            Thử lại
          </Button>
        </div>
      )}

      {loading && rows.length === 0 ? (
        <Card className="py-12 text-center text-sm text-[#64748B]">Đang tải danh sách quy tắc kiểm duyệt từ máy chủ…</Card>
      ) : visibleRows.length > 0 ? (
        <ul className={`space-y-2.5 transition-opacity ${loading ? "opacity-60" : ""}`}>
          {visibleRows.map((r) => {
            const sc = normalizePolicyScope(r.ruleScope)
            const act = normalizePolicyAction(r.moderationAction)
            return (
              <li key={r.id}>
                <Card
                  className={`!px-5 !py-3.5 transition-all ${
                    r.isActive ? "bg-white hover:border-[#CBD5E1]" : "bg-[#F8FAFC] opacity-70"
                  }`}
                >
                  <div className="grid items-center gap-4 md:grid-cols-[minmax(0,1.6fr)_minmax(220px,1fr)_auto]">
                    {/* Cột trái: Tên quy tắc + Phạm vi + Mô tả giải thích */}
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        <p className="font-display text-[15px] font-bold text-[#111827]">{r.ruleName}</p>
                        <span className="rounded-full bg-[#EFF6FF] px-2.5 py-0.5 text-xs font-semibold text-[#1D4ED8]">
                          {scopeLabel[sc]}
                        </span>
                        {!r.isActive && (
                          <span className="rounded-full bg-[#F1F5F9] px-2 py-0.5 text-[11px] font-semibold text-[#475569]">
                            Đã tắt
                          </span>
                        )}
                      </div>
                      <p className="mt-1 text-xs leading-relaxed text-[#64748B]">
                        Khi AI phát hiện vi phạm đạt ngưỡng tin cậy, hệ thống sẽ {actionDescription[act]} · Tạo ngày {formatUtcDateVi(r.createdAtUtc)}
                      </p>
                    </div>

                    {/* Cột giữa: Ngưỡng AI nổi bật + Hành động theo mức độ nghiêm trọng */}
                    <div className="flex flex-wrap items-center gap-2.5 md:justify-end">
                      <div className="flex items-center gap-2 rounded-lg bg-[#F1F5F9] px-3 py-1.5 text-xs font-semibold text-[#334155]">
                        <span>Ngưỡng AI ≥ <b className="font-mono text-[#111827]">{r.confidenceThreshold}%</b></span>
                        <span className="h-1.5 w-12 overflow-hidden rounded-full bg-[#CBD5E1]">
                          <span
                            className="block h-full rounded-full bg-[#2563EB]"
                            style={{ width: `${Math.min(100, Math.max(0, r.confidenceThreshold))}%` }}
                          />
                        </span>
                      </div>
                      <Pill t={actionPill[act]} />
                    </div>

                    {/* Cột phải: Nút Sửa có viền + Công tắc Bật/Tắt */}
                    <div className="flex items-center justify-end gap-3">
                      <button
                        type="button"
                        onClick={() => setEdit(r)}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-semibold text-[#2563EB] transition hover:border-[#BFDBFE] hover:bg-[#EFF6FF] cursor-pointer"
                      >
                        <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                          <path d="M13.5 3.5a2.1 2.1 0 0 1 3 3L6 17l-4 1 1-4Z" />
                        </svg>
                        Sửa
                      </button>
                      <Toggle on={r.isActive} onChange={() => void handleToggle(r)} label={`Bật quy tắc ${r.ruleName}`} />
                    </div>
                  </div>
                </Card>
              </li>
            )
          })}
        </ul>
      ) : (
        <div className="rounded-xl border border-dashed border-[#E2E8F0] bg-white p-10 text-center">
          <p className="font-display text-lg font-bold text-[#111827]">Không tìm thấy quy tắc kiểm duyệt</p>
          <p className="mx-auto mt-1.5 max-w-sm text-sm text-[#64748B]">
            {hasFilters
              ? "Thử bỏ bớt bộ lọc hoặc đổi từ khóa tìm kiếm."
              : "Chưa có quy tắc kiểm duyệt AI nào trong hệ thống. Nhấn “Thêm quy tắc” để khởi tạo."}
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
            <b className="font-semibold text-[#111827]">{visibleRows.length}</b> /{" "}
            <b className="font-semibold text-[#111827]">{totalCount}</b> quy tắc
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

      <p className="mt-3 text-xs text-[#64748B]">Tắt một quy tắc không hoàn tác các kết quả kiểm duyệt trước đó.</p>

      {edit && (
        <PolicyForm
          policy={edit === "new" ? null : edit}
          onClose={() => setEdit(null)}
          onSaved={async (isNew) => {
            setEdit(null)
            const nextPage = isNew ? 1 : page
            if (isNew) setPage(1)
            await Promise.all([loadPolicies(nextPage), aactions.fetchModerationPolicies()])
          }}
        />
      )}
    </AdminShell>
  )
}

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
          <p role="alert" className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-sm text-[#B91C1C]">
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
          <label className="block">
            <span className="mb-1.5 block text-sm font-semibold">Phạm vi áp dụng</span>
            <select value={scope} onChange={(e) => setScope(e.target.value as PolicyScope)} className={areaCls}>
              {scopes.map(([k, l]) => (
                <option key={k} value={k}>
                  {l}
                </option>
              ))}
            </select>
          </label>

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

        <label className="block">
          <span className="mb-1.5 block text-sm font-semibold">Hành động khi AI phát hiện</span>
          <select value={action} onChange={(e) => setAction(e.target.value as PolicyModerationAction)} className={areaCls}>
            {actionOptions.map(([k, l]) => (
              <option key={k} value={k}>
                {l}
              </option>
            ))}
          </select>
        </label>

        <label className="flex items-center justify-between pt-1 text-sm font-semibold">
          Kích hoạt ngay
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
