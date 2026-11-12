import { useEffect, useRef, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card, Empty } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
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
} from "../../api"

export default function RJobs() {
  const [filter, setFilter] = useState<string>("ALL")
  const [visibilityFilter, setVisibilityFilter] = useState<"ALL" | "VISIBLE" | "HIDDEN">("ALL")
  const [modFilter, setModFilter] = useState<string>("ALL")
  const [keyword, setKeyword] = useState("")
  const [page, setPage] = useState(1)
  const [pageSize] = useState(8)

  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [jobs, setJobs] = useState<RecruiterJobSummaryDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)

  const [actionJobId, setActionJobId] = useState<number | null>(null)
  const [actionLoading, setActionLoading] = useState(false)
  const [successMsg, setSuccessMsg] = useState("")
  const [confirmModal, setConfirmModal] = useState<{ job: RecruiterJobSummaryDto; nextHidden: boolean } | null>(null)
  const [confirmCloseModal, setConfirmCloseModal] = useState<RecruiterJobSummaryDto | null>(null)
  const [openMenuJobId, setOpenMenuJobId] = useState<number | null>(null)

  const fetchJobs = async (kwOverride?: string) => {
    setLoading(true)
    setErrorMsg("")
    try {
      const activeKw = kwOverride !== undefined ? kwOverride : keyword
      const res = await recruitersApi.getMyJobs({
        pageNumber: page,
        pageSize,
        keyword: activeKw.trim() || undefined,
        status: filter !== "ALL" ? filter : undefined,
        isHidden:
          visibilityFilter === "HIDDEN"
            ? true
            : visibilityFilter === "VISIBLE"
            ? false
            : undefined,
      })
      setJobs(res.items || [])
      setTotalCount(res.totalCount || 0)
      setTotalPages(res.totalPages || 1)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void fetchJobs()
  }, [filter, visibilityFilter, page])

  const isInitialMount = useRef(true)
  useEffect(() => {
    if (isInitialMount.current) {
      isInitialMount.current = false
      return
    }
    const timer = setTimeout(() => {
      setPage(1)
      void fetchJobs(keyword)
    }, 350)
    return () => clearTimeout(timer)
  }, [keyword])

  useEffect(() => {
    const handleClickOutside = () => setOpenMenuJobId(null)
    if (openMenuJobId !== null) {
      window.addEventListener("click", handleClickOutside)
      return () => window.removeEventListener("click", handleClickOutside)
    }
  }, [openMenuJobId])

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault()
    setPage(1)
    void fetchJobs()
  }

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
      await fetchJobs()
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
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
      await fetchJobs()
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setActionLoading(false)
      setActionJobId(null)
    }
  }

  const formatSalary = (salary?: number | null, salaryType?: string | unknown, isProject?: boolean) => {
    if (!salary) return "Thỏa thuận"
    const st = String(salaryType ?? "").toUpperCase()
    const unit =
      st === "PROJECT" || st === "4" || (isProject && (st === "DAILY" || st === "2" || st === "SHIFT" || st === "1"))
        ? "VNĐ/dự án"
        : st === "SHIFT" || st === "1"
        ? "VNĐ/ca"
        : st === "DAILY" || st === "2"
        ? "VNĐ/ngày"
        : st === "MONTHLY" || st === "3"
        ? "VNĐ/tháng"
        : "VNĐ/giờ"
    return `${salary.toLocaleString("vi-VN")} ${unit}`
  }

  return (
    <RecruiterShell
      active="jobs"
      title="Tin tuyển dụng"
      intro="Quản lý danh sách tin đăng, theo dõi số lượng hồ sơ ứng tuyển và điều chỉnh trạng thái hiển thị."
      action={
        <a href="#/r/new" className={linkBtn("accent")}>
          + Đăng tin mới
        </a>
      }
    >
      {/* KHỐI BỘ LỌC GỌN GÀNG */}
      <div className="mb-6 rounded-3xl border border-rule bg-white p-4 shadow-sm">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex flex-wrap gap-2">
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
                className={`rounded-full px-4 py-1.5 text-xs font-semibold transition-colors ${
                  filter === k
                    ? "bg-navy text-white"
                    : "bg-snow text-ink-soft hover:text-navy"
                }`}
              >
                {l}
              </button>
            ))}
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <select
              value={visibilityFilter}
              onChange={(e) => {
                setVisibilityFilter(e.target.value as "ALL" | "VISIBLE" | "HIDDEN")
                setPage(1)
              }}
              className="rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-ink-soft outline-none"
            >
              <option value="ALL">Hiển thị: Tất cả</option>
              <option value="VISIBLE">Đang hiển thị</option>
              <option value="HIDDEN">Đang ẩn</option>
            </select>

            <select
              value={modFilter}
              onChange={(e) => {
                setModFilter(e.target.value)
                setPage(1)
              }}
              className="rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-ink-soft outline-none"
            >
              <option value="ALL">Kiểm duyệt: Tất cả</option>
              <option value="CHANGES_REQUESTED">⚠️ Cần chỉnh sửa</option>
              <option value="PENDING">⏳ Chờ duyệt</option>
              <option value="APPROVED">✓ Đã phê duyệt</option>
              <option value="REJECTED">⛔ Bị từ chối</option>
            </select>

            <form onSubmit={handleSearch} className="flex gap-2">
              <div className="relative flex items-center">
                <input
                  type="text"
                  placeholder="Tìm theo tiêu đề..."
                  value={keyword}
                  onChange={(e) => setKeyword(e.target.value)}
                  className="rounded-full border border-rule bg-white pl-4 pr-8 py-1.5 text-xs outline-none focus:border-brand"
                />
                {keyword && (
                  <button
                    type="button"
                    onClick={() => {
                      setKeyword("")
                      setPage(1)
                      void fetchJobs("")
                    }}
                    title="Xóa từ khóa"
                    className="absolute right-2.5 flex size-4 items-center justify-center rounded-full bg-snow text-ink-soft hover:bg-rule hover:text-ink text-[10px] font-bold"
                  >
                    ✕
                  </button>
                )}
              </div>
              <Button type="submit" variant="ghost" className="!py-1.5 !px-3.5 text-xs">
                Tìm
              </Button>
            </form>
          </div>
        </div>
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
        <div className="mb-6 rounded-2xl bg-danger/10 p-4 text-sm text-danger font-medium">
          ⚠️ {errorMsg}
        </div>
      )}

      {/* Lọc hiển thị chuẩn xác: Tab "Đang tuyển" chỉ chứa tin thực sự đang hoạt động công khai */}
      {(() => {
        const displayedJobs = jobs.filter((p) => {
          const normStatus = normalizeJobStatus(p.status)
          const mgrBadge = getManagerModerationBadge(p.managerModerationStatus)
          const aiBadge = getAiModerationBadge(p.aiModerationStatus)
          const isChangesRequested = mgrBadge[0] === "Cần chỉnh sửa"
          const isMgrRejected = mgrBadge[0] === "Quản trị từ chối"
          const isMgrPending = mgrBadge[0] === "Chờ Quản trị duyệt"
          const isAiFlagged = aiBadge[0] === "AI: Gắn cờ"
          const isAiScanning = aiBadge[0] === "AI: Đang quét"

          // 1. Tab "Đang tuyển": Chỉ lấy tin thực sự đang hoạt động bình thường, sinh viên thấy và nộp hồ sơ được
          if (filter === "Open") {
            if (isChangesRequested || isMgrRejected || isMgrPending || isAiScanning || isAiFlagged) {
              return false
            }
          }

          // 2. Dropdown bộ lọc Kiểm duyệt
          if (modFilter === "CHANGES_REQUESTED" && !isChangesRequested) return false
          if (modFilter === "PENDING" && !isMgrPending && !isAiScanning) return false
          if (modFilter === "APPROVED" && (isChangesRequested || isMgrRejected || isMgrPending || isAiFlagged || isAiScanning)) return false
          if (modFilter === "REJECTED" && !isMgrRejected) return false

          return true
        })

        return loading ? (
          <div className="py-20 text-center text-ink-soft">Đang tải danh sách tin tuyển dụng...</div>
        ) : displayedJobs.length > 0 ? (
          <div className="space-y-4">
            <ul className="space-y-4">
              {displayedJobs.map((p) => {
                const normStatus = normalizeJobStatus(p.status)
                const jobType = normalizeJobType(p.jobType)
                const badge = getJobStatusBadge(p.status)
                const aiBadge = getAiModerationBadge(p.aiModerationStatus)
                const mgrBadge = getManagerModerationBadge(p.managerModerationStatus)
                const isEditable = normStatus === "Draft" || normStatus === "Open"

                const isExpired = Boolean(
                  normStatus === "Expired" ||
                    (p.expiredAtUtc && new Date(p.expiredAtUtc).getTime() < Date.now())
                )
                const isNearDeadline = Boolean(
                  p.expiredAtUtc &&
                    !isExpired &&
                    new Date(p.expiredAtUtc).getTime() - Date.now() < 3 * 86400000
                )
                // Trạng thái kiểm duyệt
                const isChangesRequested = mgrBadge[0] === "Cần chỉnh sửa"
                const isMgrRejected = mgrBadge[0] === "Quản trị từ chối"
                const isMgrPending = mgrBadge[0] === "Chờ Quản trị duyệt"
                const isAiFlagged = aiBadge[0] === "AI: Gắn cờ"
                const isAiScanning = aiBadge[0] === "AI: Đang quét"

                const canToggleVisibility =
                  normStatus === "Open" &&
                  !isExpired &&
                  !isChangesRequested &&
                  !isMgrRejected &&
                  !isMgrPending &&
                  !isAiScanning
                // Dieu kien dong tin tuyen dung (chi ap dung cho tin Open hop le, chua het han va khong bi tam giu kiem duyet)
                const canCloseJob =
                  normStatus === "Open" &&
                  !isExpired &&
                  !isChangesRequested &&
                  !isMgrPending &&
                  !isMgrRejected &&
                  !isAiScanning

                // Xác định Badge trạng thái cốt lõi duy nhất (tránh nhạt nhòa, không mâu thuẫn)
                let primaryBadge: [string, string] = badge
                if (normStatus === "Draft") {
                  primaryBadge = ["Bản nháp", "bg-mist text-ink-soft"]
                } else if (isExpired) {
                  primaryBadge = ["Đã hết hạn", "bg-danger/10 text-danger border border-danger/20 font-semibold"]
                } else if (normStatus === "Closed") {
                  primaryBadge = ["Đã đóng", "bg-pink text-[#b4235a]"]
                } else if (isChangesRequested) {
                  primaryBadge = ["⚠️ Tạm giữ: Cần chỉnh sửa", "bg-amber-100 text-amber-900 border border-amber-300 font-bold"]
                } else if (isMgrRejected) {
                  primaryBadge = ["⛔ Bị từ chối", "bg-danger text-white font-bold"]
                } else if (isMgrPending) {
                  primaryBadge = ["⏳ Tạm giữ: Chờ duyệt", "bg-butter text-[#8a6a00] font-semibold"]
                } else if (isAiFlagged) {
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
                : "border-rule bg-white"

              return (
                <li key={p.id}>
                  <Card className={`!p-5 transition-shadow hover:shadow-md ${cardBorderClass}`}>
                    <div className="flex flex-wrap items-start justify-between gap-4">
                      {p.coverImageUrl && (
                        <img
                          key={p.coverImageUrl}
                          src={p.coverImageUrl}
                          alt=""
                          loading="lazy"
                          className="h-16 w-28 shrink-0 rounded-xl border border-rule object-cover"
                          onError={(event) => { event.currentTarget.style.display = "none" }}
                        />
                      )}
                      <div className="min-w-0 flex-1 space-y-2">
                        <div>
                          <a
                            href={`#/r/job/${p.id}`}
                            className={`font-display text-lg font-bold hover:underline transition-colors ${
                              p.urgent
                                ? "text-[#b42318] hover:text-[#912018]"
                                : "text-navy hover:text-brand"
                            }`}
                          >
                            {p.title}
                          </a>
                        </div>

                        <div className="flex flex-wrap items-center gap-x-3 gap-y-1.5 text-xs text-ink-soft">
                          <span className="font-semibold text-navy">{p.categoryName}</span>
                          <span>·</span>
                          <span className="inline-flex items-center gap-1 rounded-md bg-emerald-50 px-2 py-0.5 font-bold text-[#12793a] border border-emerald-200">
                            💰 {formatSalary(p.salary, p.salaryType, jobType === JobType.ProjectDeadline)}
                          </span>
                          <span>·</span>
                          <span>{p.address}</span>
                          {p.expiredAtUtc && (
                            <span
                              className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
                                isExpired
                                  ? "bg-danger/10 text-danger border border-danger/20"
                                  : isNearDeadline
                                  ? "bg-amber-50 text-amber-800 border border-amber-200"
                                  : "bg-snow text-ink-soft border border-rule"
                              }`}
                            >
                              📅 Hạn nộp:{" "}
                              {new Date(p.expiredAtUtc).toLocaleDateString("vi-VN", {
                                day: "2-digit",
                                month: "2-digit",
                                year: "numeric",
                              })}
                              {isNearDeadline && " (Sắp hết hạn)"}
                            </span>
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
                              <span>Tin đã xuất bản nhưng <b>đang chờ Quản trị viên phê duyệt</b> trước khi hiển thị công khai tới sinh viên.</span>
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

                      {/* Nhóm trạng thái tối giản, minh bạch */}
                      <div className="flex flex-wrap items-center gap-2">
                        {p.urgent && (
                          <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">
                            Tuyển gấp
                          </span>
                        )}
                        <Pill t={getJobTypeBadge(p.jobType)} />
                        {p.isRemote && (
                          <span className="rounded-full bg-emerald-50 text-emerald-800 border border-emerald-200 px-2.5 py-0.5 text-xs font-bold">
                            Online / Từ xa
                          </span>
                        )}
                        <Pill t={primaryBadge} />
                        {p.isHidden && !isChangesRequested && !isMgrPending && !isMgrRejected && (
                          <span className="rounded-full bg-amber-50 text-amber-800 border border-amber-200 px-3 py-1 text-xs font-bold">
                            👁️‍🗨️ Đang ẩn
                          </span>
                        )}
                      </div>
                    </div>

                    {/* Hàng dưới: Thống kê ca làm, Tiến độ tuyển & Các nút thao tác phân cấp rõ ràng */}
                    <div className="mt-4 flex flex-wrap items-center justify-between gap-4 border-t border-rule pt-4">
                      {(() => {
                        const vac = jobType === JobType.ProjectDeadline ? (p.vacancies || 1) : p.totalVacancies
                        const confirmed = p.totalConfirmed ?? 0
                        const fillPct = vac > 0 ? Math.min(100, Math.round((confirmed / vac) * 100)) : 0
                        const isDone = confirmed >= vac && vac > 0

                        return (
                          <div className="flex flex-wrap items-center gap-2 sm:gap-3 text-xs text-ink-soft">
                            {/* Tiến độ tuyển dụng trực quan */}
                            <div className="inline-flex items-center gap-1.5 rounded-lg bg-snow border border-rule/80 px-2.5 py-1">
                              <span className="text-ink-soft">Đã tuyển:</span>
                              <b className={isDone ? "text-[#12793a]" : "text-navy"}>
                                {confirmed}/{vac}
                              </b>
                              <span
                                className={`text-[10px] font-bold rounded px-1.5 py-0.2 ${
                                  isDone ? "bg-mint text-[#12793a]" : "bg-sky text-brand"
                                }`}
                              >
                                {fillPct}%
                              </span>
                            </div>

                            <span>·</span>

                            {jobType === JobType.ProjectDeadline ? (
                              p.deadline ? (
                                (() => {
                                  const diffDays = Math.ceil(
                                    (new Date(p.deadline).getTime() - Date.now()) / (1000 * 60 * 60 * 24)
                                  )
                                  return (
                                    <span className="inline-flex items-center gap-1 font-semibold text-navy">
                                      <span>⏳ Hạn bàn giao:</span>
                                      <b className="text-indigo-800">
                                        {new Date(p.deadline).toLocaleDateString("vi-VN")}
                                      </b>
                                      <span
                                        className={`text-[10px] font-bold rounded px-1.5 py-0.2 ${
                                          diffDays <= 3 ? "bg-amber-100 text-amber-800" : "bg-indigo-50 text-indigo-700"
                                        }`}
                                      >
                                        {diffDays > 0 ? `Còn ${diffDays} ngày` : "Đã đến hạn"}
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

                        {isChangesRequested ? (
                          <a
                            href={`#/r/edit/${p.id}`}
                            className="rounded-full bg-amber-500 hover:bg-amber-600 text-white px-4 py-1.5 text-xs font-bold shadow-sm transition-colors"
                          >
                            Sửa tin ngay
                          </a>
                        ) : normStatus === "Draft" ? (
                          <a
                            href={`#/r/edit/${p.id}`}
                            className="rounded-full bg-navy hover:bg-brand text-white px-3.5 py-1.5 text-xs font-bold transition-colors"
                          >
                            Tiếp tục soạn
                          </a>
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
                              <span className="text-sm font-bold leading-none select-none tracking-tighter">•••</span>
                            </button>

                            {/* Menu Dropdown nổi lên phía trên */}
                            {openMenuJobId === p.id && (
                              <div
                                onClick={(e) => e.stopPropagation()}
                                className="absolute right-0 bottom-full mb-2 z-30 w-48 rounded-2xl border border-rule bg-white p-1.5 shadow-xl animate-in fade-in zoom-in-95 duration-100"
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
              Hiển thị <b>{displayedJobs.length}</b> tin tuyển dụng
            </span>

            <div className="flex items-center gap-2">
              <Button
                variant="ghost"
                disabled={page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="!py-1 !px-3 text-xs"
              >
                Trang trước
              </Button>
              <span className="font-bold text-navy text-xs">
                {page} / {totalPages || 1}
              </span>
              <Button
                variant="ghost"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
                className="!py-1 !px-3 text-xs"
              >
                Trang sau
              </Button>
            </div>
          </div>
        </div>
      ) : (
        <div className="space-y-4">
          <Empty
            title="Không tìm thấy tin tuyển dụng nào"
            text={
              keyword || filter !== "ALL" || visibilityFilter !== "ALL" || modFilter !== "ALL"
                ? "Không có tin nào khớp với bộ lọc hoặc từ khóa hiện tại."
                : "Bạn chưa có tin tuyển dụng nào."
            }
            href="#/r/new"
            cta="Đăng tin tuyển dụng mới ngay"
          />
          {(keyword || filter !== "ALL" || visibilityFilter !== "ALL" || modFilter !== "ALL") && (
            <div className="flex justify-center">
              <button
                type="button"
                onClick={() => {
                  setKeyword("")
                  setFilter("ALL")
                  setVisibilityFilter("ALL")
                  setModFilter("ALL")
                  setPage(1)
                  void fetchJobs("")
                }}
                className="rounded-full border border-rule bg-white px-4 py-1.5 text-xs font-semibold text-brand hover:border-brand hover:bg-snow transition-colors"
              >
                ↺ Đặt lại tất cả bộ lọc
              </button>
            </div>
          )}
        </div>
      )
    })()}
      {/* Hộp thoại xác nhận Ẩn / Hiện tin */}
      {confirmModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-navy/40 p-4 backdrop-blur-sm">
          <div className="w-full max-w-md rounded-3xl bg-white p-6 shadow-2xl">
            <div className="flex items-center gap-3">
              <span className="flex size-10 items-center justify-center rounded-2xl bg-amber-100 text-xl text-amber-800">
                {confirmModal.nextHidden ? "👁️‍🗨️" : "✨"}
              </span>
              <div>
                <h3 className="font-display text-base font-bold text-navy">
                  {confirmModal.nextHidden ? "Xác nhận tạm ẩn tin" : "Xác nhận mở hiển thị tin"}
                </h3>
                <p className="text-xs text-ink-soft">
                  {confirmModal.job.title}
                </p>
              </div>
            </div>

            <p className="mt-4 text-xs leading-relaxed text-ink">
              {confirmModal.nextHidden
                ? "Tin tuyển dụng sẽ tạm thời không xuất hiện trên bảng tin tìm việc và ngừng tiếp nhận thêm hồ sơ ứng tuyển mới. Bạn có thể mở lại hiển thị bất cứ lúc nào."
                : "Tin tuyển dụng sẽ được hiển thị công khai trở lại trên bảng tin để các ứng viên sinh viên tiếp tục nộp hồ sơ."}
            </p>

            <div className="mt-6 flex justify-end gap-3">
              <Button
                variant="ghost"
                disabled={actionLoading}
                onClick={() => setConfirmModal(null)}
                className="!text-xs"
              >
                Hủy bỏ
              </Button>
              <Button
                variant={confirmModal.nextHidden ? "primary" : "accent"}
                disabled={actionLoading}
                onClick={() => void handleConfirmToggleHide()}
                className="!text-xs font-bold"
              >
                {actionLoading
                  ? "Đang xử lý..."
                  : confirmModal.nextHidden
                  ? "Tạm ẩn tin"
                  : "Mở hiển thị"}
              </Button>
            </div>
          </div>
        </div>
      )}

      {/* Hộp thoại xác nhận Đóng tin */}
      {confirmCloseModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-navy/40 p-4 backdrop-blur-sm">
          <div className="w-full max-w-md rounded-3xl bg-white p-6 shadow-2xl">
            <div className="flex items-center gap-3">
              <span className="flex size-10 items-center justify-center rounded-2xl bg-danger/10 text-xl text-danger">
                🛑
              </span>
              <div>
                <h3 className="font-display text-base font-bold text-navy">
                  Xác nhận đóng tin tuyển dụng
                </h3>
                <p className="text-xs text-ink-soft">
                  {confirmCloseModal.title}
                </p>
              </div>
            </div>

            <p className="mt-4 text-xs leading-relaxed text-ink">
              Khi đóng tin, tin tuyển dụng sẽ ngừng nhận thêm hồ sơ mới từ ứng viên sinh viên. Toàn bộ danh sách ứng viên và ca làm việc hiện tại vẫn được bảo toàn nguyên vẹn để bạn tiếp tục duyệt hồ sơ. Thao tác này không thể hoàn tác.
            </p>

            <div className="mt-6 flex justify-end gap-3">
              <Button
                variant="ghost"
                disabled={actionLoading}
                onClick={() => setConfirmCloseModal(null)}
                className="!text-xs"
              >
                Hủy bỏ
              </Button>
              <Button
                variant="primary"
                disabled={actionLoading}
                onClick={() => void handleConfirmCloseJob()}
                className="!bg-danger !text-white hover:!bg-danger/90 !text-xs font-bold"
              >
                {actionLoading && actionJobId === confirmCloseModal.id
                  ? "Đang xử lý..."
                  : "Đóng tin tuyển dụng"}
              </Button>
            </div>
          </div>
        </div>
      )}
    </RecruiterShell>
  )
}
