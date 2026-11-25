import { useEffect, useMemo, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { JobCloseConfirmModal, JobDeleteDraftConfirmModal, JobVisibilityConfirmModal } from "../../components/JobActionModals"
import { Card } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import {
  formatJobSalary as formatSalary,
  getJobActionPermissions,
  useAutoDismiss,
} from "../../utils/recruiterHelpers"
import {
  getAiModerationBadge,
  getErrorMessage,
  getJobStatusBadge,
  getJobTypeBadge,
  getManagerModerationBadge,
  JobType,
  normalizeJobStatus,
  normalizeJobType,
  recruitersApi,
  type RecruiterJobSummaryDto,
  type RecruiterJobModerationFilter,
} from "../../api"

export default function RJobs() {
  const initialStatus = new URLSearchParams(window.location.hash.split("?")[1] || "").get("status") || "ALL"
  const [filter, setFilter] = useState<string>(initialStatus)
  const [visibilityFilter, setVisibilityFilter] = useState<"ALL" | "VISIBLE" | "HIDDEN">("ALL")
  const [modFilter, setModFilter] = useState<RecruiterJobModerationFilter | "ALL">("ALL")
  const [jobTypeFilter, setJobTypeFilter] = useState<"ALL" | JobType>("ALL")
  const [sortBy, setSortBy] = useState<"NEWEST" | "DEADLINE_ASC" | "MOST_CANDIDATES" | "LOWEST_FILL">("NEWEST")
  const [keyword, setKeyword] = useState("")
  const [page, setPage] = useState(1)
  const [searchKeyword, setSearchKeyword] = useState("")
  const [reloadVersion, setReloadVersion] = useState(0)

  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [jobs, setJobs] = useState<RecruiterJobSummaryDto[]>([])
  const [loadError, setLoadError] = useState("")
  const [totalPages, setTotalPages] = useState(1)
  const [totalCount, setTotalCount] = useState(0)

  const [actionJobId, setActionJobId] = useState<number | null>(null)
  const [actionLoading, setActionLoading] = useState(false)
  const [successMsg, setSuccessMsg] = useState(() => {
    try {
      const flash = sessionStorage.getItem("recruiter_jobs_flash")
      if (flash) {
        sessionStorage.removeItem("recruiter_jobs_flash")
        return flash
      }
    } catch {
      // ignore storage access issues
    }
    return ""
  })
  const [confirmModal, setConfirmModal] = useState<{ job: RecruiterJobSummaryDto; nextHidden: boolean } | null>(null)
  const [confirmCloseModal, setConfirmCloseModal] = useState<RecruiterJobSummaryDto | null>(null)
  const [confirmDeleteDraftModal, setConfirmDeleteDraftModal] = useState<RecruiterJobSummaryDto | null>(null)
  const [openMenuJobId, setOpenMenuJobId] = useState<number | null>(null)
  const [showAdvancedFilters, setShowAdvancedFilters] = useState(false)

  useAutoDismiss(successMsg, () => setSuccessMsg(""))

  const needsClientFilteringOrSort = jobTypeFilter !== "ALL" || sortBy !== "NEWEST"

  useEffect(() => {
    const controller = new AbortController()
    setLoading(true)
    setLoadError("")

    const baseQuery = {
      keyword: searchKeyword || undefined,
      status: filter !== "ALL" ? filter : undefined,
      isHidden: visibilityFilter === "ALL" ? undefined : visibilityFilter === "HIDDEN",
      moderationFilter: modFilter === "ALL" ? undefined : modFilter,
    }

    recruitersApi.getMyJobs({
      ...baseQuery,
      pageNumber: needsClientFilteringOrSort ? 1 : page,
      pageSize: needsClientFilteringOrSort ? 50 : 8,
    }, controller.signal).then(async (result) => {
      if (controller.signal.aborted) return
      let allItems = result.items || []
      if (needsClientFilteringOrSort && (result.totalPages || 1) > 1) {
        const maxPages = Math.min(result.totalPages || 1, 10)
        const extraPages = await Promise.all(
          Array.from({ length: maxPages - 1 }, (_, idx) =>
            recruitersApi
              .getMyJobs({ ...baseQuery, pageNumber: idx + 2, pageSize: 50 }, controller.signal)
              .then((r) => r.items || [])
              .catch(() => [] as RecruiterJobSummaryDto[]),
          ),
        )
        if (controller.signal.aborted) return
        const seen = new Set(allItems.map((j) => j.id))
        for (const pageItems of extraPages) {
          for (const item of pageItems) {
            if (!seen.has(item.id)) {
              seen.add(item.id)
              allItems.push(item)
            }
          }
        }
      }
      setJobs(allItems)
      setTotalCount(result.totalCount ?? allItems.length)
      if (!needsClientFilteringOrSort) {
        setTotalPages(result.totalPages || 1)
        if (page > result.totalPages) setPage(Math.max(1, result.totalPages))
      }
    }).catch((error) => {
      if (!controller.signal.aborted) setLoadError(getErrorMessage(error))
    }).finally(() => {
      if (!controller.signal.aborted) setLoading(false)
    })

    return () => controller.abort()
  }, [filter, visibilityFilter, modFilter, page, searchKeyword, reloadVersion, needsClientFilteringOrSort])

  useEffect(() => {
    const nextKeyword = keyword.trim()
    if (nextKeyword === searchKeyword) return
    const timer = setTimeout(() => {
      setPage(1)
      setSearchKeyword(nextKeyword)
    }, 350)
    return () => clearTimeout(timer)
  }, [keyword, searchKeyword])

  useEffect(() => {
    const handleClickOutside = () => setOpenMenuJobId(null)
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") setOpenMenuJobId(null)
    }
    if (openMenuJobId !== null) {
      window.addEventListener("click", handleClickOutside)
      window.addEventListener("keydown", handleKeyDown)
      return () => {
        window.removeEventListener("click", handleClickOutside)
        window.removeEventListener("keydown", handleKeyDown)
      }
    }
  }, [openMenuJobId])

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault()
    setPage(1)
    setSearchKeyword(keyword.trim())
  }

  const resetAllFilters = () => {
    setFilter("ALL")
    setVisibilityFilter("ALL")
    setModFilter("ALL")
    setJobTypeFilter("ALL")
    setSortBy("NEWEST")
    setKeyword("")
    setSearchKeyword("")
    setPage(1)
  }

  const displayedJobs = useMemo(() => {
    let list = [...jobs]
    if (jobTypeFilter !== "ALL") {
      list = list.filter((j) => normalizeJobType(j.jobType) === jobTypeFilter)
    }
    const getFillRatio = (j: RecruiterJobSummaryDto) => {
      const total = j.totalVacancies || j.vacancies || 0
      return total > 0 ? (j.totalConfirmed ?? 0) / total : 1
    }
    const getDeadlineMs = (j: RecruiterJobSummaryDto) => {
      const raw = j.expiredAtUtc || j.deadline
      if (!raw) return Number.MAX_SAFE_INTEGER
      const ms = Date.parse(raw)
      return Number.isNaN(ms) ? Number.MAX_SAFE_INTEGER : ms
    }
    list.sort((a, b) => {
      if (sortBy === "DEADLINE_ASC") {
        return getDeadlineMs(a) - getDeadlineMs(b)
      }
      if (sortBy === "MOST_CANDIDATES") {
        return (b.totalApplications ?? 0) - (a.totalApplications ?? 0)
      }
      if (sortBy === "LOWEST_FILL") {
        return getFillRatio(a) - getFillRatio(b)
      }
      return (Date.parse(b.createdAtUtc) || 0) - (Date.parse(a.createdAtUtc) || 0)
    })
    return list
  }, [jobs, jobTypeFilter, sortBy])

  const effectiveTotalPages = needsClientFilteringOrSort
    ? Math.max(1, Math.ceil(displayedJobs.length / 8))
    : totalPages
  const effectiveTotalCount = needsClientFilteringOrSort
    ? displayedJobs.length
    : totalCount
  const safePage = Math.min(page, effectiveTotalPages)
  const pagedJobs = needsClientFilteringOrSort
    ? displayedJobs.slice((safePage - 1) * 8, safePage * 8)
    : displayedJobs

  const activeFilterChips = useMemo(() => {
    const chips: { key: string; label: string; onRemove: () => void }[] = []
    const statusLabels: Record<string, string> = {
      Open: "Trạng thái: Đang tuyển",
      Draft: "Trạng thái: Bản nháp",
      Closed: "Trạng thái: Đã đóng",
      Expired: "Trạng thái: Hết hạn",
    }
    if (filter !== "ALL") {
      chips.push({
        key: "status",
        label: statusLabels[filter] ?? `Trạng thái: ${filter}`,
        onRemove: () => { setFilter("ALL"); setPage(1) },
      })
    }
    if (visibilityFilter !== "ALL") {
      chips.push({
        key: "visibility",
        label: visibilityFilter === "VISIBLE" ? "Hiển thị: Đang hiển thị" : "Hiển thị: Đang ẩn",
        onRemove: () => { setVisibilityFilter("ALL"); setPage(1) },
      })
    }
    const modLabels: Record<string, string> = {
      ChangesRequested: "Kiểm duyệt: Cần chỉnh sửa",
      Pending: "Kiểm duyệt: Chờ duyệt",
      Approved: "Kiểm duyệt: Đã phê duyệt",
      Rejected: "Kiểm duyệt: Bị từ chối",
    }
    if (modFilter !== "ALL") {
      chips.push({
        key: "mod",
        label: modLabels[modFilter] ?? `Kiểm duyệt: ${modFilter}`,
        onRemove: () => { setModFilter("ALL"); setPage(1) },
      })
    }
    const jobTypeLabels: Record<string, string> = {
      [JobType.SpecificShift]: "Loại hình: Theo ca cụ thể",
      [JobType.RecurringParttime]: "Loại hình: Part-time định kỳ",
      [JobType.ProjectDeadline]: "Loại hình: Dự án / Freelance",
    }
    if (jobTypeFilter !== "ALL") {
      chips.push({
        key: "jobType",
        label: jobTypeLabels[jobTypeFilter] ?? `Loại hình: ${jobTypeFilter}`,
        onRemove: () => setJobTypeFilter("ALL"),
      })
    }
    const sortLabels: Record<string, string> = {
      DEADLINE_ASC: "Sắp xếp: Sắp hết hạn nộp",
      MOST_CANDIDATES: "Sắp xếp: Nhiều ứng viên nhất",
      LOWEST_FILL: "Sắp xếp: Tỷ lệ tuyển thấp nhất",
    }
    if (sortBy !== "NEWEST") {
      chips.push({
        key: "sort",
        label: sortLabels[sortBy] ?? sortBy,
        onRemove: () => setSortBy("NEWEST"),
      })
    }
    if (searchKeyword) {
      chips.push({
        key: "keyword",
        label: `Từ khóa: "${searchKeyword}"`,
        onRemove: () => { setKeyword(""); setSearchKeyword(""); setPage(1) },
      })
    }
    return chips
  }, [filter, visibilityFilter, modFilter, jobTypeFilter, sortBy, searchKeyword])

  const handleConfirmToggleHide = async () => {
    if (!confirmModal) return
    const { job, nextHidden } = confirmModal
    setActionJobId(job.id)
    setActionLoading(true)
    setErrorMsg("")
    setSuccessMsg("")
    try {
      await recruitersApi.toggleJobVisibility(job.id, nextHidden)
      setSuccessMsg(
        nextHidden
          ? `Đã tạm ẩn tin "${job.title}". Tin sẽ không xuất hiện trên bảng tin tìm việc.`
          : `Đã mở lại hiển thị tin "${job.title}" thành công.`
      )
      setConfirmModal(null)
      setReloadVersion((version) => version + 1)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
      setConfirmModal(null)
    } finally {
      setActionLoading(false)
      setActionJobId(null)
    }
  }

  const handleConfirmCloseJob = async () => {
    if (!confirmCloseModal) return
    const job = confirmCloseModal
    setActionJobId(job.id)
    setActionLoading(true)
    setErrorMsg("")
    setSuccessMsg("")
    try {
      await recruitersApi.closeJob(job.id)
      setSuccessMsg(`Đã đóng tin tuyển dụng "${job.title}" thành công.`)
      setConfirmCloseModal(null)
      setReloadVersion((version) => version + 1)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
      setConfirmCloseModal(null)
    } finally {
      setActionLoading(false)
      setActionJobId(null)
    }
  }

  const handleConfirmDeleteDraft = async () => {
    if (!confirmDeleteDraftModal) return
    const job = confirmDeleteDraftModal
    setActionJobId(job.id)
    setActionLoading(true)
    setErrorMsg("")
    setSuccessMsg("")
    try {
      await recruitersApi.deleteDraftJob(job.id)
      setSuccessMsg(`Đã xóa bản nháp "${job.title}" thành công.`)
      setConfirmDeleteDraftModal(null)
      setReloadVersion((version) => version + 1)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
      setConfirmDeleteDraftModal(null)
    } finally {
      setActionLoading(false)
      setActionJobId(null)
    }
  }

  return (
    <RecruiterShell
      active="jobs"
      title="Tin tuyển dụng"
      intro="Quản lý danh sách tin đăng, theo dõi số lượng hồ sơ ứng tuyển và điều chỉnh trạng thái hiển thị."
      action={
        <a href="#/r/new" className={`${linkBtn("accent")} shrink-0`}>
          + Đăng tin mới
        </a>
      }
    >
      {/* KHỐI BỘ LỌC & TÌM KIẾM GỌN GÀNG */}
      <div className="mb-6 rounded-2xl border border-rule bg-white p-3.5 shadow-sm space-y-3">
        {/* Hàng 1: Tìm kiếm rộng + Sắp xếp + Nút mở bộ lọc */}
        <div className="flex flex-wrap items-center gap-2.5">
          <form onSubmit={handleSearch} className="relative flex-1 min-w-[240px]">
            <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-ink-soft">
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
                <circle cx="11" cy="11" r="6" />
                <path d="m16 16 4 4" />
              </svg>
            </span>
            <input
              type="text"
              placeholder="Tìm theo tiêu đề tin tuyển dụng..."
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
              className="h-9 w-full rounded-xl border border-rule bg-snow pl-9 pr-8 text-xs text-navy outline-none focus:border-brand focus:bg-white transition-colors"
            />
            {keyword && (
              <button
                type="button"
                onClick={() => {
                  setKeyword("")
                  setPage(1)
                  setSearchKeyword("")
                }}
                title="Xóa từ khóa"
                aria-label="Xóa từ khóa"
                className="absolute right-2.5 top-1/2 -translate-y-1/2 flex size-4 items-center justify-center rounded-full bg-white text-ink-soft hover:bg-rule hover:text-ink text-[10px] font-bold cursor-pointer"
              >
                ×
              </button>
            )}
          </form>

          <select
            value={sortBy}
            onChange={(e) => setSortBy(e.target.value as "NEWEST" | "DEADLINE_ASC" | "MOST_CANDIDATES" | "LOWEST_FILL")}
            aria-label="Sắp xếp tin tuyển dụng"
            className="h-9 rounded-xl border border-rule bg-snow px-3 py-0 text-xs font-semibold leading-9 text-navy outline-none focus:border-brand focus:bg-white transition-colors cursor-pointer"
          >
            <option value="NEWEST">Sắp xếp: Mới nhất</option>
            <option value="DEADLINE_ASC">Sắp hết hạn nộp</option>
            <option value="MOST_CANDIDATES">Nhiều ứng viên nhất</option>
            <option value="LOWEST_FILL">Thiếu người nhiều nhất</option>
          </select>

          {(() => {
            const advCount =
              (visibilityFilter !== "ALL" ? 1 : 0) +
              (modFilter !== "ALL" ? 1 : 0) +
              (jobTypeFilter !== "ALL" ? 1 : 0)
            return (
              <button
                type="button"
                onClick={() => setShowAdvancedFilters((v) => !v)}
                className={`inline-flex h-9 items-center gap-1.5 rounded-xl border px-3.5 text-xs font-semibold transition-colors cursor-pointer ${
                  showAdvancedFilters || advCount > 0
                    ? "border-brand bg-sky/40 text-brand"
                    : "border-rule bg-white text-ink-soft hover:border-brand hover:text-navy"
                }`}
              >
                <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                  <polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3" />
                </svg>
                <span>Bộ lọc{advCount > 0 ? ` (${advCount})` : ""}</span>
              </button>
            )
          })()}
        </div>

        {/* Hàng 2: Tabs trạng thái & Thống kê số lượng */}
        <div className="flex flex-wrap items-center justify-between gap-2.5 border-t border-rule/70 pt-2.5">
          <div className="flex flex-wrap gap-1.5">
            {[
              ["ALL", "Tất cả"],
              ["Open", "Đang tuyển"],
              ["Draft", "Bản nháp"],
              ["Closed", "Đã đóng"],
              ["Expired", "Hết hạn"],
            ].map(([k, l]) => (
              <button
                key={k}
                type="button"
                aria-pressed={filter === k}
                onClick={() => {
                  setFilter(k)
                  setPage(1)
                }}
                className={`rounded-full px-3.5 py-1.5 text-xs font-semibold transition-colors cursor-pointer ${
                  filter === k
                    ? "bg-navy text-white shadow-xs"
                    : "bg-snow text-ink-soft hover:bg-mist hover:text-navy"
                }`}
              >
                {l}
              </button>
            ))}
          </div>

          {!loading && (
            <span className="text-xs text-ink-soft">
              Hiển thị <b className="text-navy">{pagedJobs.length}</b> / <b className="text-navy">{effectiveTotalCount}</b> tin
            </span>
          )}
        </div>

        {/* Bộ lọc nâng cao (Hiển thị, Kiểm duyệt, Loại hình) */}
        {showAdvancedFilters && (
          <div className="grid grid-cols-1 gap-2.5 border-t border-rule/70 pt-2.5 sm:grid-cols-3">
            <select
              value={visibilityFilter}
              onChange={(e) => {
                setVisibilityFilter(e.target.value as "ALL" | "VISIBLE" | "HIDDEN")
                setPage(1)
              }}
              className="h-9 w-full rounded-xl border border-rule bg-snow px-3 py-0 text-xs font-semibold leading-9 text-navy outline-none focus:border-brand focus:bg-white transition-colors cursor-pointer"
            >
              <option value="ALL">Hiển thị: Tất cả</option>
              <option value="VISIBLE">Đang hiển thị</option>
              <option value="HIDDEN">Đang ẩn</option>
            </select>

            <select
              value={modFilter}
              onChange={(e) => {
                setModFilter(e.target.value as RecruiterJobModerationFilter | "ALL")
                setPage(1)
              }}
              className="h-9 w-full rounded-xl border border-rule bg-snow px-3 py-0 text-xs font-semibold leading-9 text-navy outline-none focus:border-brand focus:bg-white transition-colors cursor-pointer"
            >
              <option value="ALL">Kiểm duyệt: Tất cả</option>
              <option value="ChangesRequested">Cần chỉnh sửa</option>
              <option value="Pending">Chờ duyệt</option>
              <option value="Approved">Đã phê duyệt</option>
              <option value="Rejected">Bị từ chối</option>
            </select>

            <select
              value={jobTypeFilter}
              onChange={(e) => {
                const raw = e.target.value
                setJobTypeFilter(raw === "ALL" ? "ALL" : (Number(raw) as JobType))
                setPage(1)
              }}
              aria-label="Lọc theo loại hình công việc"
              className="h-9 w-full rounded-xl border border-rule bg-snow px-3 py-0 text-xs font-semibold leading-9 text-navy outline-none focus:border-brand focus:bg-white transition-colors cursor-pointer"
            >
              <option value="ALL">Loại hình: Tất cả</option>
              <option value={JobType.SpecificShift}>Theo ca cụ thể</option>
              <option value={JobType.RecurringParttime}>Part-time định kỳ</option>
              <option value={JobType.ProjectDeadline}>Dự án / Freelance</option>
            </select>
          </div>
        )}

        {activeFilterChips.length > 0 && (
          <div className="mt-3 pt-3 border-t border-rule/70 flex flex-wrap items-center gap-2">
            <span className="text-[11px] font-semibold text-ink-soft">Đang lọc:</span>
            {activeFilterChips.map((chip) => (
              <span
                key={chip.key}
                className="inline-flex items-center gap-1.5 rounded-full bg-sky/35 border border-sky/60 px-2.5 py-1 text-[11px] font-semibold text-navy"
              >
                <span>{chip.label}</span>
                <button
                  type="button"
                  onClick={chip.onRemove}
                  aria-label={`Gỡ bộ lọc ${chip.label}`}
                  className="flex size-3.5 items-center justify-center rounded-full hover:bg-navy/10 text-[10px] font-bold"
                >
                  ×
                </button>
              </span>
            ))}
            <button
              type="button"
              onClick={resetAllFilters}
              className="ml-auto text-[11px] font-bold text-brand hover:underline"
            >
              Xóa tất cả
            </button>
          </div>
        )}
      </div>

      {successMsg && (
        <div className="mb-6 flex items-center justify-between rounded-2xl border border-emerald-200 bg-mint/40 p-4 text-sm font-semibold text-[#12793a]">
          <div className="flex items-center gap-2">
            <span>✓</span>
            <span>{successMsg}</span>
          </div>
          <button
            type="button"
            onClick={() => setSuccessMsg("")}
            className="text-xs font-bold text-[#12793a]/70 hover:text-[#12793a]"
          >
            ✕
          </button>
        </div>
      )}

      {errorMsg && (
        <div className="mb-6 flex items-center justify-between gap-3 rounded-2xl border border-danger/30 bg-danger/10 p-4 text-sm text-danger font-medium">
          <span>⚠️ {errorMsg}</span>
          <button
            type="button"
            onClick={() => setErrorMsg("")}
            className="shrink-0 text-xs font-bold text-danger/70 hover:text-danger cursor-pointer"
          >
            ✕
          </button>
        </div>
      )}

      {loading ? (
        <div className="space-y-4">
          {[1, 2, 3].map((idx) => (
            <div
              key={idx}
              className="rounded-3xl border border-rule bg-white p-5 shadow-sm animate-pulse space-y-3"
            >
              <div className="flex items-center justify-between gap-4">
                <div className="h-5 w-1/2 rounded-lg bg-snow" />
                <div className="h-6 w-24 rounded-full bg-snow" />
              </div>
              <div className="h-4 w-2/3 rounded-lg bg-snow" />
              <div className="h-4 w-1/3 rounded-lg bg-snow" />
            </div>
          ))}
        </div>
      ) : loadError ? (
        <Card>
          <div role="alert" className="space-y-3 py-6 text-center">
            <h2 className="font-semibold text-navy">Không tải được danh sách tin</h2>
            <p className="text-sm text-danger">{loadError}</p>
            <Button type="button" onClick={() => setReloadVersion((version) => version + 1)}>Thử lại</Button>
          </div>
        </Card>
      ) : pagedJobs.length > 0 ? (
          <div className="space-y-4">
            <ul className="space-y-4">
              {pagedJobs.map((p) => {
                const normStatus = normalizeJobStatus(p.status)
                const jobType = normalizeJobType(p.jobType)
                const badge = getJobStatusBadge(p.status)
                const aiBadge = getAiModerationBadge(p.aiModerationStatus)
                const mgrBadge = getManagerModerationBadge(p.managerModerationStatus)
                // Trạng thái kiểm duyệt
                const isChangesRequested = mgrBadge[0] === "Cần chỉnh sửa"
                const isMgrApproved = mgrBadge[0] === "Quản trị đã duyệt"
                const isMgrRejected = mgrBadge[0] === "Quản trị từ chối"
                const isMgrPending = mgrBadge[0] === "Chờ Quản trị duyệt"
                const isAiFlagged = aiBadge[0] === "AI: Gắn cờ"
                const isAiFlaggedPending = isAiFlagged && !isMgrApproved
                const isAiScanning = aiBadge[0] === "AI: Đang quét"
                const isAiRejected = aiBadge[0] === "AI: Từ chối"

                const isEditable =
                  !isMgrRejected &&
                  !isAiRejected &&
                  (normStatus === "Draft" ||
                    (normStatus === "Open" && ((p.totalApplications ?? 0) === 0 || isChangesRequested)))

                const isExpired =
                  normStatus !== "Draft" &&
                  Boolean(
                    normStatus === "Expired" ||
                      (p.expiredAtUtc && new Date(p.expiredAtUtc).getTime() < Date.now())
                  )
                const isNearDeadline = Boolean(
                  p.expiredAtUtc &&
                    !isExpired &&
                    new Date(p.expiredAtUtc).getTime() - Date.now() < 3 * 86400000
                )

                const { canToggleVisibility, canCloseJob } = getJobActionPermissions({
                  normStatus,
                  isExpired,
                  isChangesRequested,
                  isMgrPending,
                  isMgrRejected,
                  isAiScanning,
                  isAiRejected,
                })

                // Xác định Badge trạng thái cốt lõi duy nhất (tránh nhạt nhòa, không mâu thuẫn)
                let primaryBadge: [string, string] = badge
                if (normStatus === "Draft") {
                  primaryBadge = ["Bản nháp", "bg-mist text-ink-soft"]
                } else if (normStatus === "Closed") {
                  primaryBadge = ["Đã đóng", "bg-pink text-[#b4235a]"]
                } else if (isExpired) {
                  primaryBadge = ["Đã hết hạn", "bg-danger/10 text-danger border border-danger/20 font-semibold"]
                } else if (isChangesRequested) {
                  primaryBadge = ["⚠️ Tạm giữ: Cần chỉnh sửa", "bg-amber-100 text-amber-900 border border-amber-300 font-bold"]
                } else if (isMgrRejected || isAiRejected) {
                  primaryBadge = ["⛔ Bị từ chối", "bg-danger text-white font-bold"]
                } else if (isMgrPending) {
                  primaryBadge = ["⏳ Tạm giữ: Chờ duyệt", "bg-butter text-[#8a6a00] font-semibold"]
                } else if (isAiFlaggedPending) {
                  primaryBadge = ["⚠️ AI cảnh báo", "bg-pink text-[#b4235a] font-semibold"]
                } else if (isAiScanning) {
                  primaryBadge = ["🤖 Đang quét AI", "bg-butter text-[#8a6a00] font-semibold"]
                } else if (normStatus === "Open") {
                  primaryBadge = ["Đang tuyển", "bg-mint text-[#12793a] font-bold"]
                }

              // Nhận diện đường viền & nền card phân biệt trực quan
              const cardBorderClass = isChangesRequested
                ? "border-l-4 !border-l-amber-500 bg-amber-50/15"
                : isMgrRejected
                ? "border-l-4 !border-l-danger bg-danger/5"
                : normStatus === "Draft"
                ? "border-dashed border-rule bg-snow/25"
                : isExpired || normStatus === "Closed"
                ? "border-rule bg-white opacity-85"
                : p.urgent
                ? "border-l-4 !border-l-sun border-rule bg-white"
                : "border-rule bg-white"

              return (
                <li key={p.id}>
                  <Card className={`!p-5 transition-shadow hover:shadow-md ${cardBorderClass}`}>
                    <div className="flex flex-wrap items-start justify-between gap-4">
                      {p.coverImageUrl && (
                        <img
                          key={p.coverImageUrl}
                          src={p.coverImageUrl}
                          alt={`Ảnh bìa tin ${p.title}`}
                          loading="lazy"
                          className="h-20 w-32 shrink-0 rounded-2xl border border-rule object-cover"
                          onError={(event) => {
                            event.currentTarget.style.display = "none"
                          }}
                        />
                      )}
                      <div className="min-w-0 flex-1 space-y-2">
                        <div className="flex flex-wrap items-center gap-2">
                          <a
                            href={`#/r/job/${p.id}`}
                            className="font-display text-lg font-bold text-navy hover:text-brand hover:underline transition-colors"
                          >
                            {p.title}
                          </a>
                          {p.urgent && (
                            <span className="rounded-full bg-sun px-2.5 py-0.5 text-[11px] font-bold text-navy">
                              Tuyển gấp
                            </span>
                          )}
                        </div>

                        <div className="flex flex-wrap items-center gap-x-2.5 gap-y-1 text-xs text-ink-soft">
                          <span className="font-semibold text-navy">{p.categoryName}</span>
                          <span>·</span>
                          <span className="font-bold text-[#12793a]">
                            {formatSalary(p.salary, p.salaryType, jobType === JobType.ProjectDeadline)}
                          </span>
                          <span>·</span>
                          {p.isRemote ? (
                            <span className="rounded-md bg-emerald-50 text-emerald-700 border border-emerald-200 px-2 py-0.5 text-[11px] font-semibold">
                              Online / Từ xa
                            </span>
                          ) : (
                            <span className="truncate max-w-xs">{p.address}</span>
                          )}
                          {p.expiredAtUtc && (
                            <>
                              <span>·</span>
                              <span
                                className={
                                  isExpired
                                    ? "font-semibold text-danger"
                                    : isNearDeadline
                                    ? "font-semibold text-amber-800"
                                    : "text-ink-soft"
                                }
                              >
                                Hạn nộp:{" "}
                                {new Date(p.expiredAtUtc).toLocaleDateString("vi-VN", {
                                  day: "2-digit",
                                  month: "2-digit",
                                  year: "numeric",
                                })}
                                {isNearDeadline && " (Sắp hết hạn)"}
                              </span>
                            </>
                          )}
                        </div>

                        {/* Thông điệp cảnh báo rõ ràng khi tin gặp sự cố */}
                        {isChangesRequested && (
                          <div className="mt-2 flex items-start gap-2 rounded-xl border border-amber-300 bg-amber-100/60 px-3.5 py-2 text-xs font-medium text-amber-900">
                            <span className="text-sm">⚠️</span>
                            <div>
                              <span>Tin đã xuất bản nhưng <b>đang tạm ngừng hiển thị trên Chợ việc làm</b> do Quản trị viên yêu cầu điều chỉnh lại nội dung. Vui lòng bấm <b>"Sửa tin ngay"</b> để hoàn tất.</span>
                            </div>
                          </div>
                        )}
                        {isMgrPending && normStatus === "Open" && (
                          <div className="mt-2 flex items-start gap-2 rounded-xl border border-amber-200 bg-amber-50 px-3.5 py-2 text-xs font-medium text-amber-800">
                            <span className="text-sm">⏳</span>
                            <div>
                              <span>Tin đã xuất bản nhưng <b>đang chờ Quản trị viên phê duyệt</b> trước khi hiển thị công khai tới ứng viên.</span>
                            </div>
                          </div>
                        )}
                        {isMgrRejected && (
                          <div className="mt-2 flex items-center gap-2 rounded-xl border border-danger/20 bg-danger/10 px-3 py-1.5 text-xs font-medium text-danger">
                            <span>⛔</span>
                            <span>Tin tuyển dụng đã bị Quản trị viên từ chối phê duyệt và không được hiển thị tới ứng viên.</span>
                          </div>
                        )}
                      </div>

                      {/* Góc phải: Loại hình + Trạng thái chính */}
                      <div className="flex flex-wrap items-center gap-2">
                        <Pill t={getJobTypeBadge(p.jobType)} />
                        <Pill t={primaryBadge} />
                        {p.isHidden && !isChangesRequested && !isMgrPending && !isMgrRejected && (
                          <span className="rounded-full bg-amber-50 text-amber-800 border border-amber-200 px-3 py-1 text-xs font-bold">
                            Đang ẩn
                          </span>
                        )}
                      </div>
                    </div>

                    {/* Hàng dưới: Thống kê ca làm, Tiến độ tuyển & Các nút thao tác phân cấp rõ ràng */}
                    <div className="mt-4 flex flex-wrap items-center justify-between gap-4 border-t border-rule pt-4">
                      {(() => {
                        const vac = (p.totalVacancies && p.totalVacancies > 0) ? p.totalVacancies : (p.vacancies || 1)
                        const confirmed = p.totalConfirmed ?? 0

                        return (
                          <div className="flex flex-wrap items-center gap-2 sm:gap-3 text-xs text-ink-soft">
                            <span>
                              Đã tuyển: <b className="text-navy">{confirmed}/{vac}</b>
                            </span>

                            <span>·</span>

                            {jobType === JobType.ProjectDeadline ? (
                              p.deadline ? (
                                (() => {
                                  const diffDays = Math.ceil(
                                    (new Date(p.deadline).getTime() - Date.now()) / (1000 * 60 * 60 * 24)
                                  )
                                  return (
                                    <span className="inline-flex items-center gap-1.5">
                                      <span>Bàn giao:</span>
                                      <b className="text-navy">
                                        {new Date(p.deadline).toLocaleDateString("vi-VN")}
                                      </b>
                                      <span
                                        className={`rounded-md px-2 py-0.5 text-[11px] font-bold ${
                                          diffDays < 0
                                            ? "bg-danger/10 text-danger"
                                            : diffDays <= 3
                                            ? "bg-amber-100 text-amber-800"
                                            : "bg-indigo-50 text-indigo-700"
                                        }`}
                                      >
                                        {diffDays > 0
                                          ? `Còn ${diffDays} ngày`
                                          : diffDays === 0
                                          ? "Hạn chót hôm nay"
                                          : `Quá hạn ${Math.abs(diffDays)} ngày`}
                                      </span>
                                    </span>
                                  )
                                })()
                              ) : (
                                <span>Giao việc theo hạn chót</span>
                              )
                            ) : jobType === JobType.RecurringParttime ? (
                              <span>
                                <b className="text-navy">{p.totalRecurringShifts ?? p.totalShifts}</b> nhóm ca định kỳ
                              </span>
                            ) : (
                              <span>
                                <b className="text-navy">{p.totalShifts}</b> ca làm việc
                              </span>
                            )}
                          </div>
                        )
                      })()}

                      <div className="flex flex-wrap items-center gap-2">
                        {normStatus !== "Draft" && (
                          p.totalApplications > 0 ? (
                            <a
                              href={`#/r/candidates?jobId=${p.id}`}
                              className="rounded-full bg-navy px-3.5 py-1.5 text-xs font-bold text-white hover:bg-brand transition-colors"
                            >
                              Duyệt ứng viên ({p.totalApplications})
                            </a>
                          ) : (
                            <a
                              href={`#/r/candidates?jobId=${p.id}`}
                              className="rounded-full border border-rule bg-snow px-3.5 py-1.5 text-xs font-semibold text-ink-soft hover:text-navy hover:border-brand transition-colors"
                            >
                              Xem ứng viên (0)
                            </a>
                          )
                        )}

                        {isChangesRequested && !isExpired ? (
                          <a
                            href={`#/r/edit/${p.id}`}
                            className="rounded-full bg-amber-500 hover:bg-amber-600 text-white px-4 py-1.5 text-xs font-bold shadow-sm transition-colors"
                          >
                            Sửa tin ngay
                          </a>
                        ) : normStatus === "Draft" ? (
                          <>
                            <a
                              href={`#/r/edit/${p.id}`}
                              className="rounded-full bg-navy hover:bg-brand text-white px-3.5 py-1.5 text-xs font-bold transition-colors"
                            >
                              Tiếp tục soạn
                            </a>
                            <button
                              type="button"
                              onClick={() => setConfirmDeleteDraftModal(p)}
                              className="rounded-full border border-danger/30 bg-white px-3 py-1.5 text-xs font-semibold text-danger hover:bg-danger/10 transition-colors"
                            >
                              Xóa nháp
                            </button>
                          </>
                        ) : isEditable && !isExpired ? (
                          <a
                            href={`#/r/edit/${p.id}`}
                            className="rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
                          >
                            Chỉnh sửa
                          </a>
                        ) : isExpired ? (
                          <button
                            type="button"
                            disabled
                            title="Tin đã quá hạn nhận hồ sơ, không thể chỉnh sửa."
                            className="rounded-full border border-slate-200 bg-slate-100 px-3 py-1.5 text-xs font-semibold text-slate-400 cursor-not-allowed inline-flex items-center gap-1 opacity-70"
                          >
                            <span>🔒</span>
                            <span>Đã hết hạn nộp</span>
                          </button>
                        ) : null}

                        {/* Nút menu ba chấm (Thao tác khác) gom các action quản trị trạng thái */}
                        {(canToggleVisibility || canCloseJob) && (
                          <div className="relative">
                            <button
                              type="button"
                              title="Thao tác khác"
                              aria-label="Thao tác khác"
                              onClick={(e) => {
                                e.stopPropagation()
                                setOpenMenuJobId(openMenuJobId === p.id ? null : p.id)
                              }}
                              className={`flex size-7 items-center justify-center rounded-full border transition-colors ${
                                openMenuJobId === p.id
                                  ? "border-navy bg-navy text-white shadow-sm"
                                  : "border-rule bg-white text-ink-soft hover:border-navy hover:text-navy hover:bg-snow/60"
                              }`}
                            >
                              <svg viewBox="0 0 24 24" className="size-4" fill="currentColor" aria-hidden="true">
                                <circle cx="5" cy="12" r="1.8" />
                                <circle cx="12" cy="12" r="1.8" />
                                <circle cx="19" cy="12" r="1.8" />
                              </svg>
                            </button>

                            {/* Menu Dropdown */}
                            {openMenuJobId === p.id && (
                              <div
                                onClick={(e) => e.stopPropagation()}
                                className="absolute right-0 top-full mt-2 z-30 w-48 rounded-2xl border border-rule bg-white p-1.5 shadow-xl animate-in fade-in zoom-in-95 duration-100"
                              >
                                {canToggleVisibility && (
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setOpenMenuJobId(null)
                                      setConfirmModal({ job: p, nextHidden: !p.isHidden })
                                    }}
                                    className="flex w-full items-center gap-2 rounded-xl px-3 py-2 text-left text-xs font-medium text-navy hover:bg-snow transition-colors"
                                  >
                                    <span>{p.isHidden ? "👁️" : "👁️‍🗨️"}</span>
                                    <span>{p.isHidden ? "Mở hiển thị tin" : "Tạm ẩn tin"}</span>
                                  </button>
                                )}

                                {canToggleVisibility && canCloseJob && (
                                  <div className="my-1 border-t border-rule" />
                                )}

                                {canCloseJob && (
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setOpenMenuJobId(null)
                                      setConfirmCloseModal(p)
                                    }}
                                    className="flex w-full items-center gap-2 rounded-xl px-3 py-2 text-left text-xs font-semibold text-danger hover:bg-danger/10 transition-colors"
                                  >
                                    <span>🛑</span>
                                    <span>Đóng tin tuyển dụng</span>
                                  </button>
                                )}
                              </div>
                            )}
                          </div>
                        )}
                      </div>
                    </div>
                  </Card>
                </li>
              )
            })}
          </ul>

          {/* Phân trang */}
          <div className="flex flex-wrap items-center justify-between gap-3 pt-4 text-sm text-ink-soft">
            <span>
              Hiển thị <b>{pagedJobs.length}</b> / <b>{effectiveTotalCount}</b> tin tuyển dụng
            </span>

            <div className="flex items-center gap-2">
              <Button
                variant="ghost"
                disabled={safePage <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="!py-1 !px-3 text-xs"
              >
                Trang trước
              </Button>
              <span className="font-bold text-navy text-xs">
                {safePage} / {effectiveTotalPages}
              </span>
              <Button
                variant="ghost"
                disabled={safePage >= effectiveTotalPages}
                onClick={() => setPage((p) => p + 1)}
                className="!py-1 !px-3 text-xs"
              >
                Trang sau
              </Button>
            </div>
          </div>
        </div>
      ) : (
        <div className="rounded-3xl border border-dashed border-sky bg-white p-8 text-center shadow-2xs space-y-4">
          <div className="space-y-1.5 max-w-md mx-auto">
            <h3 className="font-display text-lg font-extrabold text-navy">
              Không tìm thấy tin tuyển dụng nào
            </h3>
            <p className="text-xs sm:text-sm text-ink-soft leading-relaxed">
              {keyword || filter !== "ALL" || visibilityFilter !== "ALL" || modFilter !== "ALL" || jobTypeFilter !== "ALL" || sortBy !== "NEWEST"
                ? "Không có tin nào khớp với bộ lọc hoặc từ khóa hiện tại. Bạn có thể xóa bộ lọc hoặc tạo tin mới."
                : "Bạn chưa có tin tuyển dụng nào. Hãy đăng tin đầu tiên để tiếp cận hàng nghìn ứng viên!"}
            </p>
          </div>
          <div className="flex flex-wrap items-center justify-center gap-3 pt-1">
            <a href="#/r/new" className={linkBtn("accent")}>
              + Tạo tin tuyển dụng ngay
            </a>
          </div>
          {(keyword || filter !== "ALL" || visibilityFilter !== "ALL" || modFilter !== "ALL" || jobTypeFilter !== "ALL" || sortBy !== "NEWEST") && (
            <div className="flex justify-center">
              <button
                type="button"
                onClick={resetAllFilters}
                className="rounded-full border border-rule bg-white px-4 py-1.5 text-xs font-semibold text-brand hover:border-brand hover:bg-snow transition-colors"
              >
                ↺ Đặt lại tất cả bộ lọc
              </button>
            </div>
          )}
        </div>
      )}
      <JobVisibilityConfirmModal
        open={Boolean(confirmModal)}
        jobTitle={confirmModal?.job.title ?? ""}
        nextHidden={Boolean(confirmModal?.nextHidden)}
        loading={actionLoading}
        onClose={() => setConfirmModal(null)}
        onConfirm={() => void handleConfirmToggleHide()}
      />

      <JobCloseConfirmModal
        open={Boolean(confirmCloseModal)}
        jobTitle={confirmCloseModal?.title ?? ""}
        loading={actionLoading && actionJobId === confirmCloseModal?.id}
        onClose={() => setConfirmCloseModal(null)}
        onConfirm={() => void handleConfirmCloseJob()}
      />

      <JobDeleteDraftConfirmModal
        open={Boolean(confirmDeleteDraftModal)}
        jobTitle={confirmDeleteDraftModal?.title ?? ""}
        loading={actionLoading && actionJobId === confirmDeleteDraftModal?.id}
        onClose={() => setConfirmDeleteDraftModal(null)}
        onConfirm={() => void handleConfirmDeleteDraft()}
      />
    </RecruiterShell>
  )
}
