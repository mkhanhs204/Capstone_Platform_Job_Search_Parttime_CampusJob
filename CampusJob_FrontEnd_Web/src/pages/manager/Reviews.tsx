import { useCallback, useEffect, useMemo, useState } from "react"
import { ConfirmModal, ManagerShell, ReasonModal } from "../../components/manager"
import { Stars } from "../../components/recruiter"
import { initials } from "../../components/seeker"
import {
  reviewsApi,
  getErrorMessage,
  type ReviewDto,
} from "../../api"

type ReviewIconName =
  | "star"
  | "starFilled"
  | "briefcase"
  | "clock"
  | "search"
  | "x"
  | "refresh"
  | "messageSquare"
  | "externalLink"
  | "arrowRight"
  | "eye"
  | "eyeOff"
  | "check"
  | "alertCircle"

function SvgIcon({ name, className = "size-4" }: { name: ReviewIconName; className?: string }) {
  const props = {
    viewBox: "0 0 24 24",
    fill: "none",
    stroke: "currentColor",
    strokeWidth: 1.85,
    strokeLinecap: "round" as const,
    strokeLinejoin: "round" as const,
    className,
    "aria-hidden": true as const,
  }

  switch (name) {
    case "star":
      return (
        <svg {...props}>
          <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" />
        </svg>
      )
    case "starFilled":
      return (
        <svg viewBox="0 0 24 24" fill="currentColor" className={className} aria-hidden="true">
          <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" />
        </svg>
      )
    case "briefcase":
      return (
        <svg {...props}>
          <rect x="2" y="7" width="20" height="14" rx="2" />
          <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
        </svg>
      )
    case "clock":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="10" />
          <polyline points="12 6 12 12 16 14" />
        </svg>
      )
    case "search":
      return (
        <svg {...props}>
          <circle cx="11" cy="11" r="8" />
          <path d="m21 21-4.3-4.3" />
        </svg>
      )
    case "x":
      return (
        <svg {...props}>
          <path d="M18 6 6 18" />
          <path d="m6 6 12 12" />
        </svg>
      )
    case "refresh":
      return (
        <svg {...props}>
          <path d="M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8" />
          <path d="M21 3v5h-5" />
        </svg>
      )
    case "messageSquare":
      return (
        <svg {...props}>
          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
        </svg>
      )
    case "externalLink":
      return (
        <svg {...props}>
          <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
          <polyline points="15 3 21 3 21 9" />
          <line x1="10" y1="14" x2="21" y2="3" />
        </svg>
      )
    case "arrowRight":
      return (
        <svg {...props}>
          <path d="M5 12h14" />
          <path d="m12 5 7 7-7 7" />
        </svg>
      )
    case "eye":
      return (
        <svg {...props}>
          <path d="M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z" />
          <circle cx="12" cy="12" r="3" />
        </svg>
      )
    case "eyeOff":
      return (
        <svg {...props}>
          <path d="M9.88 9.88a3 3 0 1 0 4.24 4.24" />
          <path d="M10.73 5.08A10.43 10.43 0 0 1 12 5c7 0 10 7 10 7a13.16 13.16 0 0 1-1.67 2.68" />
          <path d="M6.61 6.61A13.526 13.526 0 0 0 2 12s3 7 10 7a9.74 9.74 0 0 0 5.39-1.61" />
          <line x1="2" y1="2" x2="22" y2="22" />
        </svg>
      )
    case "check":
      return (
        <svg {...props}>
          <polyline points="20 6 9 17 4 12" />
        </svg>
      )
    case "alertCircle":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="10" />
          <line x1="12" y1="8" x2="12" y2="12" />
          <line x1="12" y1="16" x2="12.01" y2="16" />
        </svg>
      )
  }
}

const AVATAR_PALETTE = [
  "bg-blue-600 text-white",
  "bg-indigo-600 text-white",
  "bg-emerald-600 text-white",
  "bg-amber-600 text-white",
  "bg-rose-600 text-white",
  "bg-violet-600 text-white",
  "bg-cyan-600 text-white",
]

function avatarColorClass(seed: string): string {
  let hash = 0
  for (let i = 0; i < seed.length; i += 1) {
    hash = (hash * 31 + seed.charCodeAt(i)) >>> 0
  }
  return AVATAR_PALETTE[hash % AVATAR_PALETTE.length]
}

function monogramText(name: string): string {
  const cleaned = name
    .replace(/\([^)]*\)/g, " ")
    .replace(/[^a-zA-ZÀ-ỹ0-9\s]/g, " ")
    .replace(/\s+/g, " ")
    .trim()
  return initials(cleaned || name)
}

// Định dạng ngày giờ chuẩn Việt Nam có đầy đủ giờ, phút, ngày, tháng, năm
function formatReviewDateTime(iso?: string | null): string {
  if (!iso) return "—"
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return iso
  const hours = String(d.getHours()).padStart(2, "0")
  const minutes = String(d.getMinutes()).padStart(2, "0")
  const day = String(d.getDate()).padStart(2, "0")
  const month = String(d.getMonth() + 1).padStart(2, "0")
  const year = d.getFullYear()
  return `${hours}:${minutes}, ${day}/${month}/${year}`
}

export default function Reviews() {
  const [reviews, setReviews] = useState<ReviewDto[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  // Bộ lọc
  const [statusFilter, setStatusFilter] = useState<"" | "VISIBLE" | "HIDDEN">("")
  const [starFilter, setStarFilter] = useState<number | null>(null)
  const [q, setQ] = useState("")

  // Trạng thái modal ẩn / hiện đánh giá & xử lý
  const [hidingReview, setHidingReview] = useState<ReviewDto | null>(null)
  const [unhidingReview, setUnhidingReview] = useState<ReviewDto | null>(null)
  const [togglingId, setTogglingId] = useState<number | null>(null)

  // Toast thông báo nổi trên đầu
  const [toast, setToast] = useState<{
    type: "success" | "reject"
    title: string
    detail?: string
  } | null>(null)

  // Tự động đóng toast sau 3.5 giây
  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), 3500)
    return () => clearTimeout(timer)
  }, [toast])

  // Lấy dữ liệu đánh giá trực tiếp từ database qua API
  const loadReviews = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const data = await reviewsApi.getReviews({ limit: 50 })
      setReviews(data.items || [])
    } catch (err: unknown) {
      const msg = getErrorMessage(err)
      setError(msg || "Không thể tải danh sách đánh giá từ cơ sở dữ liệu.")
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    loadReviews()
  }, [loadReviews])

  // Ẩn đánh giá vi phạm (ghi trực tiếp vào database)
  const handleHideReview = async (review: ReviewDto, reason: string) => {
    setTogglingId(review.id)
    try {
      const updated = await reviewsApi.setVisibility(review.id, true, reason)
      setReviews((prev) => prev.map((r) => (r.id === updated.id ? updated : r)))
      setToast({
        type: "reject",
        title: "Đã ẩn đánh giá vi phạm",
        detail: `Đánh giá #${review.id} đã được ẩn khỏi hệ thống thành công.`,
      })
      setHidingReview(null)
    } catch (err: unknown) {
      const msg = getErrorMessage(err)
      setToast({
        type: "reject",
        title: "Không thể ẩn đánh giá",
        detail: msg || "Đã xảy ra lỗi trong quá trình xử lý.",
      })
    } finally {
      setTogglingId(null)
    }
  }

  // Hiển thị lại đánh giá (ghi trực tiếp vào database)
  const handleUnhideReview = async (review: ReviewDto) => {
    setTogglingId(review.id)
    try {
      const updated = await reviewsApi.setVisibility(review.id, false)
      setReviews((prev) => prev.map((r) => (r.id === updated.id ? updated : r)))
      setToast({
        type: "success",
        title: "Đã hiển thị lại đánh giá",
        detail: `Đánh giá #${review.id} đã được hiển thị công khai bình thường.`,
      })
    } catch (err: unknown) {
      const msg = getErrorMessage(err)
      setToast({
        type: "reject",
        title: "Không thể hiển thị lại",
        detail: msg || "Đã xảy ra lỗi trong quá trình xử lý.",
      })
    } finally {
      setTogglingId(null)
    }
  }

  // Thống kê số lượng tổng quan
  const stats = useMemo(() => {
    const total = reviews.length
    const visible = reviews.filter((r) => !r.isHidden).length
    const hidden = reviews.filter((r) => r.isHidden).length
    const avg =
      total > 0
        ? (reviews.reduce((acc, r) => acc + (r.rating || 0), 0) / total).toFixed(1)
        : "—"
    return { total, visible, hidden, avg }
  }, [reviews])

  // Thống kê số lượng theo sao dựa trên tab trạng thái hiện tại
  const starCounts = useMemo(() => {
    const base = reviews.filter((r) => {
      if (statusFilter === "VISIBLE") return !r.isHidden
      if (statusFilter === "HIDDEN") return r.isHidden
      return true
    })
    return {
      all: base.length,
      s5: base.filter((r) => r.rating === 5).length,
      s4: base.filter((r) => r.rating === 4).length,
      s3: base.filter((r) => r.rating === 3).length,
      s2: base.filter((r) => r.rating === 2).length,
      s1: base.filter((r) => r.rating === 1).length,
    }
  }, [reviews, statusFilter])

  // Danh sách đánh giá đã lọc
  const filteredReviews = useMemo(() => {
    return reviews.filter((r) => {
      if (statusFilter === "VISIBLE" && r.isHidden) return false
      if (statusFilter === "HIDDEN" && !r.isHidden) return false
      if (starFilter !== null && r.rating !== starFilter) return false
      if (q.trim()) {
        const needle = q.trim().toLowerCase()
        const inJob = r.jobTitle?.toLowerCase().includes(needle)
        const inRecruiter =
          r.companyName?.toLowerCase().includes(needle) ||
          r.recruiterName?.toLowerCase().includes(needle) ||
          r.recruiterId?.toLowerCase().includes(needle)
        const inSeeker =
          r.jobSeekerName?.toLowerCase().includes(needle) ||
          r.jobSeekerId?.toLowerCase().includes(needle)
        const inComment = r.comment?.toLowerCase().includes(needle)
        const inId = String(r.id).includes(needle)
        if (!inJob && !inRecruiter && !inSeeker && !inComment && !inId) return false
      }
      return true
    })
  }, [reviews, statusFilter, starFilter, q])

  const statusTabs: Array<{
    key: "" | "VISIBLE" | "HIDDEN"
    label: string
    count: number
    dotColor?: string
    countActiveCls: string
  }> = [
    {
      key: "",
      label: "Tất cả",
      count: stats.total,
      countActiveCls: "bg-blue-50 text-blue-700 border border-blue-200/70",
    },
    {
      key: "VISIBLE",
      label: "Đang hiển thị",
      count: stats.visible,
      dotColor: "bg-emerald-500",
      countActiveCls: "bg-emerald-50 text-emerald-700 border border-emerald-200/70",
    },
    {
      key: "HIDDEN",
      label: "Đã ẩn",
      count: stats.hidden,
      dotColor: "bg-rose-500",
      countActiveCls: "bg-rose-50 text-rose-700 border border-rose-200/70",
    },
  ]

  const starTabs = [
    { key: null as number | null, label: "Tất cả", count: starCounts.all, isAll: true },
    { key: 5, label: "5", count: starCounts.s5, isAll: false },
    { key: 4, label: "4", count: starCounts.s4, isAll: false },
    { key: 3, label: "3", count: starCounts.s3, isAll: false },
    { key: 2, label: "2", count: starCounts.s2, isAll: false },
    { key: 1, label: "1", count: starCounts.s1, isAll: false },
  ]

  const hasActiveFilters = statusFilter !== "" || starFilter !== null || q.trim() !== ""

  const resetFilters = () => {
    setStatusFilter("")
    setStarFilter(null)
    setQ("")
  }

  return (
    <ManagerShell
      active="reviews"
      title="Đánh giá & nhận xét"
      intro="Quản lý các đánh giá của nhà tuyển dụng dành cho ứng viên và kiểm duyệt nội dung hiển thị."
      compactHeader
      action={
        stats.avg !== "—" ? (
          <div className="hidden sm:inline-flex items-center gap-1.5 rounded-full border border-amber-200/80 bg-amber-50 px-3 py-1.5 text-xs font-semibold text-amber-800 shadow-2xs">
            <SvgIcon name="starFilled" className="size-3.5 text-amber-500" />
            <span className="tabular-nums">
              TB: <strong className="font-bold text-amber-900">{stats.avg}/5</strong> ·{" "}
              {stats.total} đánh giá
            </span>
          </div>
        ) : undefined
      }
    >
      {/* Toast thông báo nổi trên đầu */}
      {toast && (
        <div className="fixed top-6 left-1/2 -translate-x-1/2 z-[100] w-full max-w-md px-4 pointer-events-auto transition-all animate-in fade-in slide-in-from-top-4 duration-300">
          <div
            className={`flex items-start justify-between gap-3 rounded-2xl p-4 shadow-2xl border backdrop-blur-md transition-all ${
              toast.type === "reject"
                ? "bg-white/95 border-rose-300 text-rose-950 ring-4 ring-rose-500/10"
                : "bg-white/95 border-emerald-300 text-emerald-950 ring-4 ring-emerald-500/10"
            }`}
          >
            <div className="flex items-start gap-3 min-w-0">
              <span
                className={`mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full text-white shadow-xs ${
                  toast.type === "reject" ? "bg-rose-500" : "bg-emerald-600"
                }`}
              >
                <SvgIcon name={toast.type === "reject" ? "x" : "check"} className="size-4" />
              </span>
              <div className="min-w-0 flex-1">
                <p className="text-sm font-bold leading-snug">{toast.title}</p>
                {toast.detail && (
                  <p className="mt-1 text-xs font-medium text-slate-600 leading-relaxed line-clamp-3">
                    {toast.detail}
                  </p>
                )}
              </div>
            </div>
            <button
              type="button"
              onClick={() => setToast(null)}
              className="rounded-lg p-1 text-slate-400 hover:text-slate-700 hover:bg-slate-100 transition cursor-pointer shrink-0"
              title="Đóng thông báo"
            >
              <SvgIcon name="x" className="size-4" />
            </button>
          </div>
        </div>
      )}

      {/* Thanh công cụ lọc 2 tầng hợp nhất */}
      <div className="mb-4 overflow-hidden rounded-2xl border-2 border-slate-400/80 bg-white shadow-2xs">
        {/* Tầng 1: Tabs trạng thái & Đếm kết quả */}
        <div className="flex flex-wrap items-center justify-between gap-2.5 border-b border-slate-100 bg-slate-50/75 px-3 py-2">
          <div
            role="tablist"
            aria-label="Lọc trạng thái hiển thị"
            className="flex flex-wrap items-center gap-1"
          >
            {statusTabs.map((tab) => {
              const active = statusFilter === tab.key
              return (
                <button
                  key={tab.key}
                  type="button"
                  role="tab"
                  aria-selected={active}
                  onClick={() => setStatusFilter(tab.key)}
                  className={`inline-flex items-center gap-2 rounded-xl px-3.5 py-1.5 text-[13px] sm:text-sm xl:text-[15px] font-semibold transition-all cursor-pointer ${
                    active
                      ? "bg-white text-slate-900 shadow-xs ring-1 ring-slate-200/80"
                      : "text-slate-600 hover:text-slate-900 hover:bg-white/60"
                  }`}
                >
                  {tab.dotColor && <span className={`size-2 rounded-full ${tab.dotColor}`} />}
                  <span>{tab.label}</span>
                  <span
                    className={`rounded-full px-2 py-0.5 text-xs font-bold tabular-nums transition-colors ${
                      active ? tab.countActiveCls : "bg-slate-200/75 text-slate-600"
                    }`}
                  >
                    {tab.count}
                  </span>
                </button>
              )
            })}
          </div>

          <div className="flex items-center gap-2 px-1 text-xs font-medium text-slate-500">
            <span className="inline-flex items-center gap-1 rounded-full border border-slate-200/80 bg-white px-2.5 py-1 text-slate-600">
              <strong className="font-bold text-slate-900 tabular-nums">
                {filteredReviews.length}
              </strong>
              <span>/ {reviews.length} đánh giá</span>
            </span>
            {hasActiveFilters && (
              <button
                type="button"
                onClick={resetFilters}
                className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-blue-600 hover:bg-blue-50 transition cursor-pointer"
              >
                <SvgIcon name="x" className="size-3" />
                <span>Đặt lại</span>
              </button>
            )}
          </div>
        </div>

        {/* Tầng 2: Ô tìm kiếm rộng rãi & Bộ lọc số sao */}
        <div className="flex flex-wrap lg:flex-nowrap items-center gap-2.5 px-3 py-2.5">
          <div className="relative flex-1 min-w-[230px]">
            <div className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-3 text-slate-400">
              <SvgIcon name="search" className="size-4" />
            </div>
            <input
              type="text"
              aria-label="Tìm kiếm đánh giá"
              placeholder="Tìm việc làm, công ty, ứng viên, nhận xét…"
              value={q}
              onChange={(e) => setQ(e.target.value)}
              className="w-full h-9.5 rounded-xl border border-slate-200/90 bg-slate-50/60 pl-9 pr-9 text-[13.5px] font-medium text-slate-800 placeholder:text-slate-400 focus:border-blue-500 focus:bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/15 transition"
            />
            {q && (
              <button
                type="button"
                onClick={() => setQ("")}
                className="absolute inset-y-0 right-0 flex items-center pr-2.5 text-slate-400 hover:text-slate-700 cursor-pointer"
                title="Xóa tìm kiếm"
              >
                <SvgIcon name="x" className="size-3.5" />
              </button>
            )}
          </div>

          <div
            className="inline-flex flex-wrap items-center gap-1 rounded-xl border border-slate-200/70 bg-slate-100/80 p-1"
            role="group"
            aria-label="Bộ lọc số sao"
          >
            {starTabs.map((s) => {
              const active = starFilter === s.key
              return (
                <button
                  key={String(s.key)}
                  type="button"
                  onClick={() => setStarFilter(s.key)}
                  className={`inline-flex items-center gap-1 rounded-lg px-2.5 py-1.5 text-[12.5px] sm:text-[13px] transition-all cursor-pointer ${
                    active
                      ? "bg-white text-amber-800 font-semibold shadow-2xs ring-1 ring-slate-200/80"
                      : "text-slate-600 hover:text-slate-900 hover:bg-white/60 font-medium"
                  }`}
                  aria-pressed={active}
                >
                  <span>{s.label}</span>
                  {!s.isAll && (
                    <SvgIcon
                      name="starFilled"
                      className={`size-3 ${active ? "text-amber-500" : "text-amber-400"}`}
                    />
                  )}
                  <span
                    className={`rounded-full px-1.5 py-0.5 text-[11px] font-bold tabular-nums transition-colors ${
                      active ? "bg-amber-50 text-amber-800" : "bg-slate-200/75 text-slate-600"
                    }`}
                  >
                    {s.count}
                  </span>
                </button>
              )
            })}
          </div>
        </div>
      </div>

      {/* Thông báo lỗi nếu có */}
      {error && (
        <div className="mb-4 flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/80 px-4 py-3 text-xs sm:text-sm font-medium text-rose-700">
          <div className="flex items-center gap-2">
            <SvgIcon name="alertCircle" className="size-4 shrink-0" />
            <span>{error}</span>
          </div>
          <button
            type="button"
            onClick={loadReviews}
            className="shrink-0 font-semibold underline hover:text-rose-900 cursor-pointer"
          >
            Thử lại
          </button>
        </div>
      )}

      {/* Nội dung danh sách đánh giá */}
      {loading ? (
        <div className="rounded-2xl border-2 border-slate-400/80 bg-white p-12 text-center shadow-2xs">
          <div className="mx-auto size-8 animate-spin rounded-full border-3 border-blue-600 border-t-transparent" />
          <p className="mt-3 text-sm font-semibold text-slate-900">
            Đang tải đánh giá từ cơ sở dữ liệu...
          </p>
          <p className="mt-1 text-xs text-slate-500">
            Hệ thống đang đồng bộ dữ liệu thực tế từ máy chủ.
          </p>
        </div>
      ) : filteredReviews.length === 0 ? (
        <div className="rounded-2xl border-2 border-dashed border-slate-400/75 bg-slate-50/50 p-12 text-center">
          <div className="mx-auto mb-3 flex size-12 items-center justify-center rounded-2xl border border-slate-200/80 bg-white text-slate-400 shadow-2xs">
            <SvgIcon name="star" className="size-6" />
          </div>
          <p className="font-display text-lg font-bold text-slate-900">
            Không tìm thấy đánh giá nào
          </p>
          <p className="mx-auto mt-1 max-w-sm text-xs text-slate-500">
            {hasActiveFilters
              ? "Không có đánh giá nào thỏa mãn điều kiện lọc và tìm kiếm hiện tại."
              : "Cơ sở dữ liệu hiện tại chưa có đánh giá nào được ghi nhận."}
          </p>
          {hasActiveFilters && (
            <button
              type="button"
              onClick={resetFilters}
              className="mt-4 inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50 transition cursor-pointer"
            >
              <SvgIcon name="x" className="size-3.5" />
              <span>Đặt lại bộ lọc</span>
            </button>
          )}
        </div>
      ) : (
        <div className="grid gap-3">
          {filteredReviews.map((r) => {
            const isHidden = r.isHidden
            const recruiterRaw = r.companyName || r.recruiterName
            const recruiterDisplay =
              recruiterRaw || (r.recruiterId ? `Nhà tuyển dụng #${r.recruiterId}` : "Nhà tuyển dụng")
            const seekerDisplay = r.jobSeekerName || (r.jobSeekerId ? `Ứng viên #${r.jobSeekerId}` : "Ứng viên")

            return (
              <article
                key={r.id}
                className={`group relative overflow-hidden rounded-2xl border-2 bg-white shadow-2xs transition-all duration-150 hover:shadow-md ${
                  isHidden
                    ? "border-rose-400/80 hover:border-rose-500"
                    : "border-slate-400/80 hover:border-slate-500"
                }`}
              >
                <div
                  className={`h-[3px] w-full ${
                    isHidden
                      ? "bg-gradient-to-r from-rose-400 to-pink-400"
                      : "bg-gradient-to-r from-emerald-500 to-teal-400"
                  }`}
                />

                <div className="p-4 sm:px-5 sm:py-4">
                  {/* Hàng 1: Ô điểm đánh giá, ID + Job Title + Thời gian, & Badge Trạng thái */}
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div className="flex items-start gap-3 min-w-0 flex-1">
                      <div
                        className={`mt-0.5 flex size-10 shrink-0 flex-col items-center justify-center rounded-xl border ${
                          isHidden
                            ? "border-rose-200/80 bg-rose-50 text-rose-700"
                            : "border-amber-200/80 bg-amber-50 text-amber-800"
                        }`}
                      >
                        <span className="text-[13px] font-bold leading-none tabular-nums">
                          {r.rating}.0
                        </span>
                        <SvgIcon
                          name="starFilled"
                          className={`mt-0.5 size-2.5 ${isHidden ? "text-rose-400" : "text-amber-500"}`}
                        />
                      </div>

                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-1.5 text-xs text-slate-500">
                          <span className="inline-flex items-center rounded-md border border-slate-200/80 bg-slate-100 px-1.5 py-0.5 font-mono text-[11px] font-bold text-slate-700">
                            #{r.id}
                          </span>
                          <span className="inline-flex items-center gap-1 rounded-md border border-sky-200/70 bg-sky-50 px-2 py-0.5 text-[11.5px] font-semibold text-sky-700">
                            <SvgIcon name="briefcase" className="size-3" />
                            <span>Đánh giá ứng viên</span>
                          </span>
                          <span className="inline-flex items-center gap-1 font-medium text-slate-500">
                            <SvgIcon name="clock" className="size-3.5 text-slate-400" />
                            <span>{formatReviewDateTime(r.createdAtUtc)}</span>
                          </span>
                        </div>

                        <h3 className="mt-1 font-display text-[15px] sm:text-base font-bold text-slate-900 leading-snug line-clamp-1">
                          {r.jobTitle || `Đánh giá công việc #${r.jobId}`}
                        </h3>
                      </div>
                    </div>

                    <div className="flex items-center gap-2.5 shrink-0">
                      <div className="hidden sm:flex items-center gap-1.5 rounded-full border border-slate-200/80 bg-slate-50/70 px-2.5 py-1">
                        <Stars value={r.rating} size="sm" />
                        <span className="text-xs font-bold text-amber-700 tabular-nums">
                          ({r.rating}/5)
                        </span>
                      </div>

                      {isHidden ? (
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-rose-200 bg-rose-50 px-2.5 py-1 text-xs font-semibold text-rose-700">
                          <span className="size-1.5 rounded-full bg-rose-500" />
                          <span>Đã ẩn</span>
                        </span>
                      ) : (
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-1 text-xs font-semibold text-emerald-700">
                          <span className="size-1.5 rounded-full bg-emerald-500" />
                          <span>Đang hiển thị</span>
                        </span>
                      )}
                    </div>
                  </div>

                  {/* Hàng 2: 2 cột Bento (Bên đánh giá -> Ứng viên & Nội dung nhận xét) */}
                  <div className="mt-2.5 grid grid-cols-1 lg:grid-cols-12 gap-2.5">
                    {/* Cột trái: Nhà tuyển dụng -> Ứng viên */}
                    <div className="lg:col-span-6 flex items-center justify-between gap-2.5 rounded-xl border border-slate-200/80 bg-slate-50/70 px-3.5 py-2.5">
                      <div className="flex items-center gap-2 min-w-0 flex-1">
                        <span
                          className={`flex size-7 shrink-0 items-center justify-center rounded-lg text-[11px] font-bold ${avatarColorClass(
                            recruiterDisplay,
                          )}`}
                        >
                          {monogramText(recruiterRaw || "NTD")}
                        </span>
                        <div className="min-w-0">
                          <span className="block text-[10.5px] font-semibold uppercase tracking-wider text-slate-400">
                            Nhà tuyển dụng
                          </span>
                          <span className="block truncate text-[13px] font-bold text-slate-900" title={recruiterDisplay}>
                            {recruiterDisplay}
                          </span>
                        </div>
                      </div>

                      <SvgIcon name="arrowRight" className="size-4 shrink-0 text-slate-300" />

                      <div className="flex items-center gap-2 min-w-0 flex-1">
                        <span
                          className={`flex size-7 shrink-0 items-center justify-center rounded-lg text-[11px] font-bold ${avatarColorClass(
                            seekerDisplay,
                          )}`}
                        >
                          {monogramText(seekerDisplay)}
                        </span>
                        <div className="min-w-0">
                          <span className="block text-[10.5px] font-semibold uppercase tracking-wider text-slate-400">
                            Ứng viên
                          </span>
                          <span className="block truncate text-[13px] font-bold text-slate-900" title={seekerDisplay}>
                            {seekerDisplay}
                          </span>
                        </div>
                      </div>
                    </div>

                    {/* Cột phải: Nội dung nhận xét */}
                    <div
                      className={`lg:col-span-6 flex items-start gap-2.5 rounded-xl border px-3.5 py-2.5 ${
                        isHidden
                          ? "border-rose-200/70 bg-rose-50/40"
                          : "border-indigo-200/70 bg-indigo-50/35"
                      }`}
                    >
                      <span
                        className={`mt-0.5 flex size-6 shrink-0 items-center justify-center rounded-lg ${
                          isHidden
                            ? "bg-rose-100 text-rose-600"
                            : "bg-indigo-100 text-indigo-600"
                        }`}
                      >
                        <SvgIcon name="messageSquare" className="size-3.5" />
                      </span>
                      <div className="min-w-0 flex-1">
                        {r.comment ? (
                          <p className="text-[13.5px] font-medium text-slate-800 leading-relaxed">
                            “{r.comment}”
                          </p>
                        ) : (
                          <p className="text-xs italic text-slate-400 leading-relaxed">
                            (Không có nhận xét bằng văn bản)
                          </p>
                        )}
                      </div>
                    </div>
                  </div>

                  {/* Hàng 3: Footer liên kết bài viết & Thao tác ẩn/hiện */}
                  <div className="mt-3 flex flex-wrap items-center justify-between gap-2.5 border-t border-slate-100 pt-2.5">
                    <div>
                      {r.jobId > 0 && (
                        <a
                          href={`/#/job/${r.jobId}`}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 hover:text-slate-900 transition"
                        >
                          <span>Xem tin tuyển dụng</span>
                          <SvgIcon name="externalLink" className="size-3.5 text-slate-400" />
                        </a>
                      )}
                    </div>

                    <div className="flex items-center gap-2">
                      {isHidden ? (
                        <button
                          type="button"
                          disabled={togglingId === r.id}
                          onClick={() => setUnhidingReview(r)}
                          className="inline-flex items-center gap-1.5 rounded-xl border border-emerald-200 bg-emerald-50/70 hover:bg-emerald-100 px-3.5 py-1.5 text-xs font-semibold text-emerald-700 transition disabled:opacity-50 cursor-pointer"
                        >
                          <SvgIcon name="eye" className="size-3.5" />
                          <span>{togglingId === r.id ? "Đang xử lý..." : "Hiện lại"}</span>
                        </button>
                      ) : (
                        <button
                          type="button"
                          disabled={togglingId === r.id}
                          onClick={() => setHidingReview(r)}
                          className="inline-flex items-center gap-1.5 rounded-xl border border-rose-200 bg-rose-50/60 hover:bg-rose-100 px-3.5 py-1.5 text-xs font-semibold text-rose-700 transition disabled:opacity-50 cursor-pointer"
                        >
                          <SvgIcon name="eyeOff" className="size-3.5" />
                          <span>Ẩn đánh giá</span>
                        </button>
                      )}
                    </div>
                  </div>
                </div>
              </article>
            )
          })}
        </div>
      )}

      {/* Popup xác nhận hiện lại đánh giá */}
      {unhidingReview && (
        <ConfirmModal
          title={`Xác nhận hiện lại đánh giá #${unhidingReview.id}`}
          subtitle={`${unhidingReview.companyName || unhidingReview.recruiterName || "Nhà tuyển dụng"} → ${unhidingReview.jobSeekerName || "Ứng viên"}`}
          description="Đánh giá này sẽ được hiển thị công khai trở lại trên hồ sơ ứng viên. Bạn chắc chắn muốn tiếp tục?"
          confirm="Hiện lại đánh giá"
          tone="success"
          loading={togglingId === unhidingReview.id}
          onClose={() => setUnhidingReview(null)}
          onConfirm={async () => {
            await handleUnhideReview(unhidingReview)
            setUnhidingReview(null)
          }}
        />
      )}

      {/* Modal nhập lý do khi ẩn đánh giá vi phạm */}
      {hidingReview && (
        <ReasonModal
          title={`Ẩn đánh giá #${hidingReview.id}`}
          label="Lý do ẩn đánh giá vi phạm"
          confirm="Xác nhận ẩn"
          danger
          onClose={() => setHidingReview(null)}
          onSubmit={(reason) => handleHideReview(hidingReview, reason)}
        >
          <div className="mb-2 rounded-xl border border-slate-200/80 bg-slate-50 p-3 text-xs text-slate-600 space-y-1">
            <p>
              Đánh giá của{" "}
              <strong className="text-slate-900">
                {hidingReview.companyName || hidingReview.recruiterName || "Nhà tuyển dụng"}
              </strong>{" "}
              dành cho ứng viên{" "}
              <strong className="text-slate-900">
                {hidingReview.jobSeekerName || "Ứng viên"}
              </strong>{" "}
              sẽ bị ẩn khỏi hồ sơ và bài tuyển dụng công khai.
            </p>
          </div>
        </ReasonModal>
      )}
    </ManagerShell>
  )
}
