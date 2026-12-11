import { useEffect, useMemo, useState } from "react"
import { parseAppLocation } from "../../routing"
import { Pill, RecruiterShell } from "../../components/recruiter"
import AdminDropdown from "../../components/AdminDropdown"
import { JobCloseConfirmModal, JobDeleteDraftConfirmModal, JobVisibilityConfirmModal } from "../../components/JobActionModals"
import { Card } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import { ractions, useStore } from "../../store"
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
  const { recruiter } = useStore()
  const initialStatus = parseAppLocation(window.location).params.get("status") || "ALL"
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
  const [profileGateModalOpen, setProfileGateModalOpen] = useState(false)
  const [openMenuJobId, setOpenMenuJobId] = useState<number | null>(null)
  const [showAdvancedFilters, setShowAdvancedFilters] = useState(false)

  useEffect(() => {
    ractions.fetchCompanyProfile().catch(() => {})
  }, [])

  const missingProfileFields = useMemo(() => {
    if (!recruiter.companyProfileLoaded) return []
    const missing: string[] = []
    if (!recruiter.company.name?.trim()) missing.push("Tên đơn vị / người đại diện")
    if (!recruiter.company.address?.trim()) missing.push("Địa chỉ làm việc")
    if (!recruiter.company.hasContactMethod && !recruiter.company.contactPhone?.trim() && !recruiter.company.contactEmail?.trim()) {
      missing.push("Phương thức liên lạc (SĐT hoặc Email)")
    }
    if (!recruiter.company.desc?.trim()) missing.push("Giới thiệu & nhu cầu công việc")
    return missing
  }, [
    recruiter.companyProfileLoaded,
    recruiter.company.name,
    recruiter.company.address,
    recruiter.company.hasContactMethod,
    recruiter.company.contactPhone,
    recruiter.company.contactEmail,
    recruiter.company.desc,
  ])
  const isProfileIncomplete = recruiter.companyProfileLoaded && missingProfileFields.length > 0

  const handleOpenCreateJob = (ev: React.MouseEvent<HTMLAnchorElement>) => {
    if (isProfileIncomplete) {
      ev.preventDefault()
      setProfileGateModalOpen(true)
    }
  }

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
        <a href="/r/new" onClick={handleOpenCreateJob} className={`${linkBtn("primary")} shrink-0`}>
          + Đăng tin mới
        </a>
      }
    >
      {isProfileIncomplete && (
        <div
          role="alert"
          className="mb-5 flex flex-wrap items-center justify-between gap-4 rounded-2xl border-2 border-amber-300 bg-amber-50/90 px-5 py-4 shadow-xs"
        >
          <div className="space-y-1">
            <p className="text-sm font-extrabold text-amber-950">
              ⚠️ Bắt buộc cập nhật hồ sơ nhà tuyển dụng trước khi đăng tin
            </p>
            <p className="text-xs sm:text-sm text-amber-900">
              Bạn cần hoàn thiện đầy đủ các thông tin còn thiếu:{" "}
              <span className="font-bold">{missingProfileFields.join(", ")}</span>.
            </p>
          </div>
          <a
            href="/r/company"
            className="inline-flex shrink-0 items-center gap-1.5 rounded-xl bg-amber-600 px-4 py-2 text-xs sm:text-sm font-bold text-white shadow-xs transition hover:bg-amber-700"
          >
            Cập nhật hồ sơ ngay →
          </a>
        </div>
      )}

      {/* KHỐI BỘ LỌC & TÌM KIẾM GỌN GÀNG */}
      <div className="mb-6 rounded-2xl border border-rule bg-white p-4 shadow-xs space-y-3">
        {/* Hàng 1: Tìm kiếm rộng + Sắp xếp + Nút mở bộ lọc */}
        <div className="flex flex-wrap items-center gap-2.5">
          <form onSubmit={handleSearch} className="relative flex-1 min-w-[220px]">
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
              className="h-10 w-full rounded-xl border border-rule bg-snow pl-9 pr-8 text-[13px] text-navy outline-none focus:border-brand focus:bg-white transition-colors"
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

          <AdminDropdown
            value={sortBy}
            onChange={(val) => setSortBy(val as "NEWEST" | "DEADLINE_ASC" | "MOST_CANDIDATES" | "LOWEST_FILL")}
            ariaLabel="Sắp xếp tin tuyển dụng"
            align="right"
            options={[
              { value: "NEWEST", label: "Sắp xếp: Mới nhất" },
              { value: "DEADLINE_ASC", label: "Sắp hết hạn nộp" },
              { value: "MOST_CANDIDATES", label: "Nhiều ứng viên nhất" },
              { value: "LOWEST_FILL", label: "Thiếu người nhiều nhất" },
            ]}
          />

          {(() => {
            const advCount =
              (visibilityFilter !== "ALL" ? 1 : 0) +
              (modFilter !== "ALL" ? 1 : 0) +
              (jobTypeFilter !== "ALL" ? 1 : 0)
            return (
              <button
                type="button"
                onClick={() => setShowAdvancedFilters((v) => !v)}
                className={`inline-flex h-10 items-center gap-1.5 rounded-xl border px-3.5 text-[13px] font-medium transition-colors cursor-pointer ${
                  showAdvancedFilters || advCount > 0
                    ? "border-brand bg-sky/60 text-brand"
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

        {/* Hàng 2: Tabs trạng thái dạng segmented bar & Thống kê số lượng */}
        <div className="flex flex-wrap items-center justify-between gap-2.5 border-t border-rule/70 pt-3">
          <div className="inline-flex flex-wrap items-center gap-1 rounded-xl bg-slate-100/90 p-1">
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
                className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition-all cursor-pointer ${
                  filter === k
                    ? "bg-white text-navy shadow-xs ring-1 ring-slate-200/80"
                    : "text-ink-soft hover:text-navy"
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
                const isMgrApproved = mgrBadge[0] === "Quản lý đã duyệt"
                const isMgrRejected = mgrBadge[0] === "Quản lý từ chối"
                const isMgrPending = mgrBadge[0] === "Chờ Quản lý duyệt"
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

                // Xác định Badge trạng thái cốt lõi duy nhất (soft badge + status dot, tiết chế màu sắc)
                let primaryBadge: [string, string] = badge
                let statusDotClass = "bg-slate-400"
                if (normStatus === "Draft") {
                  primaryBadge = ["Bản nháp", "bg-slate-100 text-slate-600 ring-1 ring-inset ring-slate-200/80"]
                  statusDotClass = "bg-slate-400"
                } else if (normStatus === "Closed") {
                  primaryBadge = ["Đã đóng", "bg-slate-100 text-slate-600 ring-1 ring-inset ring-slate-200/80"]
                  statusDotClass = "bg-slate-400"
                } else if (isMgrRejected || isAiRejected) {
                  primaryBadge = ["Bị từ chối", "bg-rose-50 text-rose-700 ring-1 ring-inset ring-rose-200/80"]
                  statusDotClass = "bg-rose-500"
                } else if (isExpired) {
                  primaryBadge = ["Đã hết hạn", "bg-slate-100 text-slate-600 ring-1 ring-inset ring-slate-200/80"]
                  statusDotClass = "bg-slate-400"
                } else if (isChangesRequested) {
                  primaryBadge = ["Cần chỉnh sửa", "bg-amber-50 text-amber-700 ring-1 ring-inset ring-amber-200/80"]
                  statusDotClass = "bg-amber-500"
                } else if (isMgrPending) {
                  primaryBadge = ["Chờ duyệt", "bg-amber-50 text-amber-700 ring-1 ring-inset ring-amber-200/80"]
                  statusDotClass = "bg-amber-500"
                } else if (isAiFlaggedPending) {
                  primaryBadge = ["AI cảnh báo", "bg-rose-50 text-rose-700 ring-1 ring-inset ring-rose-200/80"]
                  statusDotClass = "bg-rose-500"
                } else if (isAiScanning) {
                  primaryBadge = ["Đang quét AI", "bg-amber-50 text-amber-700 ring-1 ring-inset ring-amber-200/80"]
                  statusDotClass = "bg-amber-500"
                } else if (normStatus === "Open") {
                  primaryBadge = ["Đang tuyển", "bg-emerald-50 text-emerald-700 ring-1 ring-inset ring-emerald-200/80"]
                  statusDotClass = "bg-emerald-500"
                }

              // Nhận diện đường viền & nền card phân biệt trực quan (viền rõ + viền trái theo trạng thái)
              const cardBorderClass = isChangesRequested
                ? "!border-slate-300/85 border-l-4 !border-l-amber-500 bg-amber-50/15"
                : isMgrRejected
                ? "!border-slate-300/85 border-l-4 !border-l-danger bg-danger/5"
                : normStatus === "Draft"
                ? "border-dashed !border-slate-300 bg-snow/25"
                : isExpired || normStatus === "Closed"
                ? "!border-slate-300/80 bg-white opacity-85"
                : p.urgent
                ? "!border-slate-300/85 border-l-4 !border-l-sun bg-white"
                : "!border-slate-300/85 bg-white"

              return (
                <li key={p.id}>
                  <Card className={`!p-5 !shadow-[0_2px_8px_-2px_rgba(15,23,42,0.08),0_1px_3px_rgba(15,23,42,0.06)] transition-shadow hover:!shadow-[0_8px_20px_-6px_rgba(15,23,42,0.12),0_2px_6px_-1px_rgba(15,23,42,0.06)] ${cardBorderClass}`}>
                    <div className="flex flex-wrap items-start justify-between gap-4">
                      {p.coverImageUrl && (
                        <img
                          key={p.coverImageUrl}
                          src={p.coverImageUrl}
                          alt={`Ảnh bìa tin ${p.title}`}
                          loading="lazy"
                          className="h-20 w-32 shrink-0 rounded-xl border border-slate-200 object-cover"
                          onError={(event) => {
                            event.currentTarget.style.display = "none"
                          }}
                        />
                      )}
                      <div className="min-w-0 flex-1 space-y-2.5">
                        <div className="flex flex-wrap items-center gap-2">
                          <a
                            href={`/r/job/${p.id}`}
                            className="font-display text-[17px] font-semibold text-navy hover:text-brand hover:underline transition-colors"
                          >
                            {p.title}
                          </a>
                          {p.urgent && (
                            <span className="rounded-md bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-800 ring-1 ring-inset ring-amber-200/80">
                              Tuyển gấp
                            </span>
                          )}
                        </div>

                        <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-[13px] tabular-nums text-ink-soft">
                          <span className="inline-flex items-center gap-1.5 whitespace-nowrap text-slate-600">
                            <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <path d="M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.93a2 2 0 0 1-1.66-.9l-.82-1.2A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2Z" />
                            </svg>
                            <span>{p.categoryName}</span>
                          </span>
                          <span className="inline-flex items-center gap-1.5 font-semibold text-slate-900 whitespace-nowrap">
                            <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <rect x="2" y="6" width="20" height="12" rx="2" />
                              <circle cx="12" cy="12" r="2" />
                            </svg>
                            <span>{formatSalary(p.salary, p.salaryType, jobType === JobType.ProjectDeadline)}</span>
                          </span>
                          {p.isRemote ? (
                            <span className="inline-flex items-center gap-1.5 text-slate-600 whitespace-nowrap">
                              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <circle cx="12" cy="12" r="9" />
                                <path d="M3.6 9h16.8M3.6 15h16.8M12 3a13.5 13.5 0 0 1 0 18M12 3a13.5 13.5 0 0 0 0 18" />
                              </svg>
                              <span>Online / Từ xa</span>
                            </span>
                          ) : (
                            <span className="inline-flex items-center gap-1.5 min-w-0 max-w-xs text-slate-600">
                              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <path d="M20 10c0 6-8 12-8 12s-8-6-8-12a8 8 0 0 1 16 0Z" />
                                <circle cx="12" cy="10" r="3" />
                              </svg>
                              <span className="truncate">{p.address}</span>
                            </span>
                          )}
                          {p.expiredAtUtc && (
                            <span
                              className={`inline-flex items-center gap-1.5 whitespace-nowrap ${
                                isExpired
                                  ? "font-medium text-rose-600"
                                  : isNearDeadline
                                  ? "font-medium text-amber-700"
                                  : "text-slate-500"
                              }`}
                            >
                              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 opacity-75" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <rect x="3" y="4" width="18" height="18" rx="2" />
                                <path d="M16 2v4M8 2v4M3 10h18" />
                              </svg>
                              <span>
                                Hạn nộp:{" "}
                                {new Date(p.expiredAtUtc).toLocaleDateString("vi-VN", {
                                  day: "2-digit",
                                  month: "2-digit",
                                  year: "numeric",
                                })}
                                {isNearDeadline && " (Sắp hết hạn)"}
                              </span>
                            </span>
                          )}
                        </div>

                        {/* Thông điệp cảnh báo rõ ràng khi tin gặp sự cố */}
                        {isChangesRequested && (
                          <div className="mt-2 flex items-start gap-2 rounded-xl border border-amber-200 bg-amber-50/80 px-3.5 py-2 text-xs font-medium text-amber-900">
                            <svg viewBox="0 0 24 24" className="mt-0.5 size-4 shrink-0 text-amber-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z" />
                              <path d="M12 9v4M12 17h.01" />
                            </svg>
                            <div>
                              <span>Tin đã xuất bản nhưng <b>đang tạm ngừng hiển thị trên Chợ việc làm</b> do Quản lý yêu cầu điều chỉnh lại nội dung. Vui lòng bấm <b>"Sửa tin ngay"</b> để hoàn tất.</span>
                            </div>
                          </div>
                        )}
                        {isMgrPending && normStatus === "Open" && (
                          <div className="mt-2 flex items-start gap-2 rounded-xl border border-amber-200 bg-amber-50/80 px-3.5 py-2 text-xs font-medium text-amber-800">
                            <svg viewBox="0 0 24 24" className="mt-0.5 size-4 shrink-0 text-amber-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <circle cx="12" cy="12" r="9" />
                              <path d="M12 7v5l3 2" />
                            </svg>
                            <div>
                              <span>Tin đã xuất bản nhưng <b>đang chờ Quản trị viên phê duyệt</b> trước khi hiển thị công khai tới ứng viên.</span>
                            </div>
                          </div>
                        )}
                        {isMgrRejected && (
                          <div className="mt-2 flex items-center gap-2 rounded-xl border border-rose-200 bg-rose-50/80 px-3 py-2 text-xs font-medium text-rose-700">
                            <svg viewBox="0 0 24 24" className="size-4 shrink-0 text-rose-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <circle cx="12" cy="12" r="9" />
                              <path d="m9 9 6 6M15 9l-6 6" />
                            </svg>
                            <span>Tin tuyển dụng đã bị Quản trị viên từ chối phê duyệt và không được hiển thị tới ứng viên.</span>
                          </div>
                        )}
                      </div>

                      {/* Góc phải: Loại hình trung tính + Trạng thái chính có status dot */}
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="inline-flex items-center whitespace-nowrap rounded-full border border-slate-200/80 bg-slate-100/80 px-2.5 py-0.5 text-xs font-medium text-slate-700">
                          {getJobTypeBadge(p.jobType)[0]}
                        </span>
                        <span className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-0.5 text-xs font-semibold ${primaryBadge[1]}`}>
                          <span className={`size-1.5 rounded-full ${statusDotClass}`} aria-hidden="true" />
                          <span>{primaryBadge[0]}</span>
                        </span>
                        {p.isHidden &&
                          normStatus === "Open" &&
                          !isExpired &&
                          !isChangesRequested &&
                          !isMgrPending &&
                          !isMgrRejected &&
                          !isAiScanning &&
                          !isAiRejected && (
                          <span className="inline-flex items-center whitespace-nowrap rounded-full border border-amber-200 bg-amber-50 px-2.5 py-0.5 text-xs font-semibold text-amber-700">
                            Đang ẩn
                          </span>
                        )}
                      </div>
                    </div>

                    {/* Hàng dưới: Thông số gọn & Các nút thao tác phân cấp rõ ràng */}
                    <div className="mt-4 flex flex-wrap items-center justify-between gap-4 border-t border-rule pt-4">
                      {(() => {
                        const vac = (p.totalVacancies && p.totalVacancies > 0) ? p.totalVacancies : (p.vacancies || 1)
                        const confirmed = p.totalConfirmed ?? 0

                        return (
                          <div className="flex flex-wrap items-center gap-x-2.5 gap-y-1.5 text-[13px] tabular-nums text-slate-600">
                            <span className="whitespace-nowrap">
                              Đã tuyển: <b className="font-semibold text-slate-900">{confirmed}/{vac}</b>
                            </span>
                            <span className="text-slate-300" aria-hidden="true">·</span>

                            {jobType === JobType.ProjectDeadline ? (
                              p.deadline ? (
                                (() => {
                                  const diffDays = Math.ceil(
                                    (new Date(p.deadline).getTime() - Date.now()) / (1000 * 60 * 60 * 24)
                                  )
                                  return (
                                    <span className="inline-flex items-center gap-1.5 whitespace-nowrap">
                                      <span>Bàn giao:</span>
                                      <b className="font-semibold text-slate-900">
                                        {new Date(p.deadline).toLocaleDateString("vi-VN")}
                                      </b>
                                      <span
                                        className={`rounded-md px-2 py-0.5 text-[11px] font-medium ring-1 ring-inset ${
                                          diffDays < 0
                                            ? "bg-rose-50 text-rose-700 ring-rose-200/80"
                                            : diffDays <= 3
                                            ? "bg-amber-50 text-amber-800 ring-amber-200/80"
                                            : "bg-white text-slate-600 ring-slate-200"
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
                                <b className="font-semibold text-slate-900">{p.totalRecurringShifts ?? p.totalShifts}</b> nhóm ca định kỳ
                              </span>
                            ) : (
                              <span>
                                <b className="font-semibold text-slate-900">{p.totalShifts}</b> ca làm việc
                              </span>
                            )}
                          </div>
                        )
                      })()}

                      <div className="flex flex-wrap items-center gap-2">
                        {normStatus !== "Draft" && (
                          p.totalApplications > 0 ? (
                            <a
                              href={`/r/candidates?jobId=${p.id}`}
                              className="rounded-full bg-navy px-3.5 py-1.5 text-xs font-bold text-white hover:bg-brand transition-colors"
                            >
                              Duyệt ứng viên ({p.totalApplications})
                            </a>
                          ) : (
                            <a
                              href={`/r/candidates?jobId=${p.id}`}
                              className="rounded-full border border-rule bg-snow px-3.5 py-1.5 text-xs font-semibold text-ink-soft hover:text-navy hover:border-brand transition-colors"
                            >
                              Xem ứng viên (0)
                            </a>
                          )
                        )}

                        {isChangesRequested && !isExpired ? (
                          <a
                            href={`/r/edit/${p.id}`}
                            className="rounded-full bg-amber-500 hover:bg-amber-600 text-white px-4 py-1.5 text-xs font-bold shadow-sm transition-colors"
                          >
                            Sửa tin ngay
                          </a>
                        ) : normStatus === "Draft" ? (
                          <>
                            <a
                              href={`/r/edit/${p.id}`}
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
                            href={`/r/edit/${p.id}`}
                            className="rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
                          >
                            Chỉnh sửa
                          </a>
                        ) : isExpired ? (
                          <button
                            type="button"
                            disabled
                            title="Tin đã quá hạn nhận hồ sơ, không thể chỉnh sửa."
                            className="rounded-full border border-slate-200 bg-slate-100 px-3 py-1.5 text-xs font-medium text-slate-500 cursor-not-allowed inline-flex items-center gap-1.5"
                          >
                            <svg viewBox="0 0 24 24" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <rect x="3" y="11" width="18" height="11" rx="2" />
                              <path d="M7 11V7a5 5 0 0 1 10 0v4" />
                            </svg>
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
            <a href="/r/new" onClick={handleOpenCreateJob} className={linkBtn("accent")}>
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

      {profileGateModalOpen && (
        <div
          role="dialog"
          aria-modal="true"
          aria-labelledby="profile-gate-modal-title"
          className="fixed inset-0 z-50 flex items-center justify-center bg-navy/50 p-4 backdrop-blur-xs"
          onClick={() => setProfileGateModalOpen(false)}
        >
          <div
            className="w-full max-w-md rounded-3xl border border-rule bg-white p-6 shadow-xl space-y-4"
            onClick={(ev) => ev.stopPropagation()}
          >
            <div className="space-y-1.5">
              <span className="inline-flex items-center rounded-full bg-amber-100 px-3 py-1 text-xs font-extrabold text-amber-900">
                Yêu cầu bắt buộc trước khi đăng tin
              </span>
              <h3 id="profile-gate-modal-title" className="font-display text-lg font-extrabold text-navy">
                Hoàn thiện hồ sơ nhà tuyển dụng
              </h3>
              <p className="text-sm text-ink-soft leading-relaxed">
                Bạn cần cập nhật đầy đủ các thông tin dưới đây trong <b>Hồ sơ nhà tuyển dụng</b> thì mới có thể tạo và đăng tin tuyển dụng:
              </p>
            </div>

            <ul className="space-y-2 rounded-2xl border border-amber-200 bg-amber-50/70 p-4 text-sm text-amber-950">
              {missingProfileFields.map((item) => (
                <li key={item} className="flex items-center gap-2 font-semibold">
                  <span className="inline-flex size-5 shrink-0 items-center justify-center rounded-full bg-amber-200 text-xs font-extrabold text-amber-900">
                    !
                  </span>
                  <span>{item}</span>
                </li>
              ))}
            </ul>

            <div className="flex flex-wrap items-center justify-end gap-2.5 pt-2">
              <Button type="button" variant="ghost" onClick={() => setProfileGateModalOpen(false)}>
                Để sau
              </Button>
              <a
                href="/r/company"
                onClick={() => setProfileGateModalOpen(false)}
                className={linkBtn("primary")}
              >
                Cập nhật hồ sơ ngay →
              </a>
            </div>
          </div>
        </div>
      )}
    </RecruiterShell>
  )
}
