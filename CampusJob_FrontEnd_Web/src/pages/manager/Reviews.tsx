import { useCallback, useEffect, useMemo, useState } from "react"
import { ManagerShell, ReasonModal } from "../../components/manager"
import { Stars } from "../../components/recruiter"
import { Button } from "../../components/ui"
import {
  reviewsApi,
  getErrorMessage,
  type ReviewDto,
} from "../../api"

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

  // Trạng thái modal ẩn đánh giá & xử lý
  const [hidingReview, setHidingReview] = useState<ReviewDto | null>(null)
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
  }> = [
    { key: "", label: "Tất cả", count: stats.total },
    { key: "VISIBLE", label: "Đang hiển thị", count: stats.visible, dotColor: "bg-emerald-500" },
    { key: "HIDDEN", label: "Đã ẩn", count: stats.hidden, dotColor: "bg-rose-500" },
  ]

  const starTabs = [
    { key: null, label: "Tất cả sao", count: starCounts.all },
    { key: 5, label: "5 ★", count: starCounts.s5 },
    { key: 4, label: "4 ★", count: starCounts.s4 },
    { key: 3, label: "3 ★", count: starCounts.s3 },
    { key: 2, label: "2 ★", count: starCounts.s2 },
    { key: 1, label: "1 ★", count: starCounts.s1 },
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
      intro="Quản lý các đánh giá của nhà tuyển dụng và ứng viên trực tiếp từ cơ sở dữ liệu. Ẩn các đánh giá vi phạm quy định cộng đồng."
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
                {toast.type === "reject" ? (
                  <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                    <line x1="18" y1="6" x2="6" y2="18" />
                    <line x1="6" y1="6" x2="18" y2="18" />
                  </svg>
                ) : (
                  <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                    <polyline points="20 6 9 17 4 12" />
                  </svg>
                )}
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
              <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <line x1="18" y1="6" x2="6" y2="18" />
                <line x1="6" y1="6" x2="18" y2="18" />
              </svg>
            </button>
          </div>
        </div>
      )}

      {/* Thanh công cụ & Bộ lọc */}
      <div className="mb-6 space-y-3">
        {/* Hàng 1: Tabs trạng thái bên trái + Ô tìm kiếm & Nút làm mới bên phải */}
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="inline-flex flex-wrap items-center gap-1.5 rounded-2xl bg-slate-100/90 p-1.5 border border-slate-200/80 shadow-2xs">
            {statusTabs.map((tab) => {
              const active = statusFilter === tab.key
              return (
                <button
                  key={tab.key}
                  type="button"
                  onClick={() => setStatusFilter(tab.key)}
                  className={`inline-flex items-center gap-2 rounded-xl px-3.5 py-1.5 text-xs font-semibold transition-all cursor-pointer ${
                    active
                      ? "bg-white text-navy font-bold shadow-xs ring-1 ring-slate-900/5"
                      : "text-slate-600 hover:text-navy hover:bg-white/60"
                  }`}
                >
                  {tab.dotColor && <span className={`size-2 rounded-full ${tab.dotColor}`} />}
                  <span>{tab.label}</span>
                  <span
                    className={`rounded-full px-2 py-0.5 text-[11px] font-bold transition-colors ${
                      active ? "bg-brand text-white" : "bg-slate-200/80 text-slate-600"
                    }`}
                  >
                    {tab.count}
                  </span>
                </button>
              )
            })}
          </div>

          <div className="flex items-center gap-2">
            <div className="relative w-full sm:w-72 md:w-80">
              <div className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-3 text-slate-400">
                <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                  <circle cx="11" cy="11" r="8" />
                  <line x1="21" y1="21" x2="16.65" y2="16.65" />
                </svg>
              </div>
              <input
                type="text"
                aria-label="Tìm kiếm đánh giá"
                placeholder="Tìm việc, công ty, ứng viên, nhận xét…"
                value={q}
                onChange={(e) => setQ(e.target.value)}
                className="w-full rounded-2xl border border-slate-200 bg-white py-2 pl-9 pr-9 text-xs font-medium text-navy placeholder:text-slate-400 focus:border-brand focus:outline-none focus:ring-2 focus:ring-brand/15 shadow-2xs transition"
              />
              {q && (
                <button
                  type="button"
                  onClick={() => setQ("")}
                  className="absolute inset-y-0 right-0 flex items-center pr-3 text-slate-400 hover:text-navy cursor-pointer"
                  title="Xóa tìm kiếm"
                >
                  <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                    <line x1="18" y1="6" x2="6" y2="18" />
                    <line x1="6" y1="6" x2="18" y2="18" />
                  </svg>
                </button>
              )}
            </div>

            <button
              type="button"
              onClick={loadReviews}
              disabled={loading}
              className="inline-flex items-center gap-1.5 rounded-2xl border border-slate-200 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 hover:text-brand hover:border-brand/40 shadow-2xs transition cursor-pointer disabled:opacity-50"
              title="Tải lại từ cơ sở dữ liệu"
            >
              <svg
                className={`size-3.5 text-slate-500 ${loading ? "animate-spin text-brand" : ""}`}
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
              >
                <path d="M21.5 2v6h-6M21.34 15.57a10 10 0 1 1-.57-8.38l5.67-5.67" />
              </svg>
              <span className="hidden sm:inline">Làm mới</span>
            </button>
          </div>
        </div>

        {/* Hàng 2: Bộ lọc theo số sao & Thống kê kết quả */}
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-white p-2.5 border border-slate-200/80 shadow-2xs">
          <div className="flex flex-wrap items-center gap-1.5" role="group" aria-label="Bộ lọc số sao">
            <span className="text-[11px] font-bold uppercase tracking-wider text-slate-400 px-2 flex items-center gap-1">
              <svg className="size-3 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" />
              </svg>
              <span>Xếp hạng:</span>
            </span>
            {starTabs.map((s) => {
              const active = starFilter === s.key
              return (
                <button
                  key={String(s.key)}
                  type="button"
                  onClick={() => setStarFilter(s.key)}
                  className={`inline-flex items-center gap-1.5 rounded-xl px-3 py-1.5 text-xs transition-all cursor-pointer ${
                    active
                      ? "bg-brand text-white font-bold shadow-xs ring-1 ring-brand/30"
                      : "bg-slate-50 text-slate-600 hover:text-navy hover:bg-slate-100 border border-slate-200/60 font-medium"
                  }`}
                  aria-pressed={active}
                >
                  <span>{s.label}</span>
                  <span
                    className={`rounded-full px-1.5 py-0.2 text-[10px] font-bold transition-colors ${
                      active ? "bg-white/25 text-white" : "bg-slate-200/70 text-slate-600"
                    }`}
                  >
                    {s.count}
                  </span>
                </button>
              )
            })}
          </div>

          <div className="flex items-center gap-3 px-2 text-xs text-slate-500 font-medium">
            <span>
              Hiển thị <strong className="text-navy font-semibold">{filteredReviews.length}</strong> / {reviews.length} đánh giá
            </span>
            {stats.avg !== "—" && (
              <span className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2 py-0.5 text-xs font-bold text-amber-800 border border-amber-200/60">
                <span className="text-amber-500">★</span>
                <span>TB: {stats.avg}/5</span>
              </span>
            )}
            {hasActiveFilters && (
              <button
                type="button"
                onClick={resetFilters}
                className="text-brand hover:underline font-semibold cursor-pointer"
              >
                Đặt lại bộ lọc
              </button>
            )}
          </div>
        </div>
      </div>

      {/* Thông báo lỗi nếu có */}
      {error && (
        <div className="mb-6 flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/70 p-4 text-xs font-semibold text-rose-800">
          <div className="flex items-center gap-2">
            <svg className="size-4 shrink-0 text-rose-600" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
              <circle cx="12" cy="12" r="10" />
              <line x1="12" y1="8" x2="12" y2="12" />
              <line x1="12" y1="16" x2="12.01" y2="16" />
            </svg>
            <span>{error}</span>
          </div>
          <Button variant="ghost" className="!px-3 !py-1 text-xs" onClick={loadReviews}>
            Thử lại
          </Button>
        </div>
      )}

      {/* Nội dung danh sách đánh giá */}
      {loading ? (
        <div className="rounded-2xl border border-slate-200 bg-white p-12 text-center shadow-xs">
          <svg
            className="mx-auto size-8 animate-spin text-brand"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
          >
            <path d="M21.5 2v6h-6M21.34 15.57a10 10 0 1 1-.57-8.38l5.67-5.67" />
          </svg>
          <p className="mt-3 text-sm font-semibold text-navy">Đang tải đánh giá từ cơ sở dữ liệu...</p>
          <p className="mt-1 text-xs text-slate-500">Hệ thống đang đồng bộ dữ liệu thực tế từ máy chủ.</p>
        </div>
      ) : filteredReviews.length === 0 ? (
        <div className="rounded-2xl border-2 border-dashed border-slate-200 bg-white/70 p-12 text-center">
          <div className="mx-auto flex size-12 items-center justify-center rounded-2xl bg-slate-100 text-slate-400 mb-3">
            <svg className="size-6" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
              <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" />
            </svg>
          </div>
          <p className="font-display text-lg font-bold text-navy">Không tìm thấy đánh giá nào</p>
          <p className="mx-auto mt-1 max-w-sm text-xs text-slate-500">
            {hasActiveFilters
              ? "Không có đánh giá nào thỏa mãn điều kiện lọc và tìm kiếm hiện tại."
              : "Cơ sở dữ liệu hiện tại chưa có đánh giá nào được ghi nhận."}
          </p>
          {hasActiveFilters && (
            <div className="mt-4">
              <Button variant="ghost" className="!px-4 !py-1.5 text-xs font-semibold" onClick={resetFilters}>
                Đặt lại bộ lọc
              </Button>
            </div>
          )}
        </div>
      ) : (
        <div className="grid gap-4">
          {filteredReviews.map((r) => {
            const isHidden = r.isHidden
            return (
              <div
                key={r.id}
                className={`rounded-2xl border p-5 shadow-xs transition hover:shadow-md ${
                  isHidden
                    ? "border-rose-200/80 bg-rose-50/20"
                    : "border-slate-200/90 bg-white"
                }`}
              >
                {/* Hàng 1: ID, Tiêu đề bài viết, Ngày giờ tạo, Đánh giá sao, Trạng thái */}
                <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 pb-3">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="rounded-lg bg-slate-100 px-2 py-0.5 font-mono text-xs font-bold text-slate-700">
                      #{r.id}
                    </span>

                    {r.jobTitle && (
                      <span className="inline-flex items-center gap-1.5 rounded-lg bg-sky-50 px-2.5 py-1 text-xs font-semibold text-sky-800 border border-sky-200/60">
                        <svg className="size-3.5 text-sky-600" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                          <rect x="2" y="7" width="20" height="14" rx="2" ry="2" />
                          <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                        </svg>
                        <span>{r.jobTitle}</span>
                      </span>
                    )}

                    <span className="text-xs text-slate-400 flex items-center gap-1">
                      <svg className="size-3 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                        <circle cx="12" cy="12" r="10" />
                        <polyline points="12 6 12 12 16 14" />
                      </svg>
                      {formatReviewDateTime(r.createdAtUtc)}
                    </span>
                  </div>

                  <div className="flex items-center gap-3">
                    <div className="flex items-center gap-1.5">
                      <Stars value={r.rating} size="sm" />
                      <span className="text-xs font-bold text-amber-700">
                        ({r.rating}/5)
                      </span>
                    </div>

                    {isHidden ? (
                      <span className="inline-flex items-center gap-1.5 rounded-full bg-rose-50 px-2.5 py-0.5 text-xs font-semibold text-rose-700 border border-rose-200">
                        <span className="size-1.5 rounded-full bg-rose-500" />
                        Đã ẩn
                      </span>
                    ) : (
                      <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-2.5 py-0.5 text-xs font-semibold text-emerald-700 border border-emerald-200">
                        <span className="size-1.5 rounded-full bg-emerald-500" />
                        Đang hiển thị
                      </span>
                    )}
                  </div>
                </div>

                {/* Hàng 2: Đối tượng: Nhà tuyển dụng → Ứng viên */}
                <div className="mt-3 flex flex-wrap items-center gap-2 text-xs text-slate-600">
                  <div className="inline-flex items-center gap-1.5 font-medium">
                    <span className="text-slate-400">Nhà tuyển dụng:</span>
                    <span className="font-bold text-navy">
                      {r.companyName || r.recruiterName || r.recruiterId}
                    </span>
                  </div>
                  <span className="text-slate-300">→</span>
                  <div className="inline-flex items-center gap-1.5 font-medium">
                    <span className="text-slate-400">Ứng viên:</span>
                    <span className="font-bold text-navy">
                      {r.jobSeekerName || r.jobSeekerId}
                    </span>
                  </div>
                </div>

                {/* Hàng 3: Khung nhận xét */}
                <div className="mt-3 rounded-xl bg-slate-50/80 p-3 border border-slate-200/60 text-sm text-slate-800 leading-relaxed">
                  {r.comment ? (
                    <p className="italic">“{r.comment}”</p>
                  ) : (
                    <p className="italic text-slate-400 text-xs">
                      (Không có nhận xét bằng văn bản)
                    </p>
                  )}
                </div>

                {/* Hàng 4: Các nút hành động */}
                <div className="mt-4 flex flex-wrap items-center justify-between gap-3 pt-2">
                  <div>
                    {r.jobId > 0 && (
                      <a
                        href={`/#/job/${r.jobId}`}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:text-brand hover:border-brand/40 shadow-2xs transition"
                      >
                        <span>Mở bài viết</span>
                        <svg className="size-3 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                          <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
                          <polyline points="15 3 21 3 21 9" />
                          <line x1="10" y1="14" x2="21" y2="3" />
                        </svg>
                      </a>
                    )}
                  </div>

                  <div className="flex items-center gap-2">
                    {isHidden ? (
                      <Button
                        variant="ghost"
                        className="!px-4 !py-1.5 !text-xs font-semibold !text-emerald-700 hover:!bg-emerald-50 !border !border-emerald-200 shadow-2xs"
                        disabled={togglingId === r.id}
                        onClick={() => handleUnhideReview(r)}
                      >
                        {togglingId === r.id ? "Đang xử lý..." : "Hiện lại"}
                      </Button>
                    ) : (
                      <Button
                        variant="ghost"
                        className="!px-4 !py-1.5 !text-xs font-semibold !text-rose-600 hover:!bg-rose-50 !border !border-rose-200 shadow-2xs"
                        disabled={togglingId === r.id}
                        onClick={() => setHidingReview(r)}
                      >
                        Ẩn đánh giá
                      </Button>
                    )}
                  </div>
                </div>
              </div>
            )
          })}
        </div>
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
          <div className="mb-2 rounded-xl bg-slate-50 p-3 border border-slate-200/80 text-xs text-slate-600 space-y-1">
            <p>
              Đánh giá của <strong>{hidingReview.companyName || hidingReview.recruiterName || "Nhà tuyển dụng"}</strong> dành cho ứng viên <strong>{hidingReview.jobSeekerName || "Ứng viên"}</strong> sẽ bị ẩn khỏi hồ sơ và bài tuyển dụng công khai.
            </p>
          </div>
        </ReasonModal>
      )}
    </ManagerShell>
  )
}
