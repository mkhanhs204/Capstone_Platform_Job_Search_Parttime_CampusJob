import { useCallback, useEffect, useRef, useState } from "react"
import {
  formatUtcDateTimeVi,
  getErrorMessage,
  jobSeekersApi,
  type MyReviewItemDto,
  type MyReviewsResponseDto,
} from "../../api"
import ReportIncidentModal from "../../components/ReportIncidentModal"
import { Card, SafeAvatar, initials } from "../../components/seeker"
import { Button } from "../../components/ui"

type StatusFilter = "ALL" | "VISIBLE" | "DISPUTED" | "HIDDEN"

function isProjectJobType(jobType: number | string): boolean {
  if (typeof jobType === "number") return jobType === 3
  const norm = String(jobType).trim().toUpperCase()
  return norm === "PROJECTDEADLINE" || norm === "PROJECT_DEADLINE" || norm === "3"
}

import type { MyReviewsSummaryDto } from "../../api"

export default function SeekerReviewsTab({
  highlightReviewId,
  onSummaryChange,
}: {
  highlightReviewId?: number | null
  onSummaryChange?: (summary: MyReviewsSummaryDto) => void
}) {
  const [statusFilter, setStatusFilter] = useState<StatusFilter>("ALL")
  const [showRules, setShowRules] = useState(false)
  const [data, setData] = useState<MyReviewsResponseDto | null>(null)
  const [pageNumber, setPageNumber] = useState(1)
  const [loading, setLoading] = useState(true)
  const [loadingMore, setLoadingMore] = useState(false)
  const [error, setError] = useState("")
  const [reportTarget, setReportTarget] = useState<MyReviewItemDto | null>(null)
  const onSummaryChangeRef = useRef(onSummaryChange)
  onSummaryChangeRef.current = onSummaryChange

  const loadReviews = useCallback(async (filter: StatusFilter, page = 1, append = false) => {
    if (append) {
      setLoadingMore(true)
    } else {
      setLoading(true)
    }
    setError("")
    try {
      const res = await jobSeekersApi.getMyReviews({
        pageNumber: page,
        pageSize: 20,
        statusFilter: filter,
      })
      setData((prev) => {
        if (!append || !prev) return res
        const seen = new Set(prev.items.map((item) => item.reviewId))
        return {
          ...res,
          items: [...prev.items, ...res.items.filter((item) => !seen.has(item.reviewId))],
        }
      })
      setPageNumber(page)
      if (res?.summary) {
        onSummaryChangeRef.current?.(res.summary)
      }
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setLoading(false)
      setLoadingMore(false)
    }
  }, [])

  useEffect(() => {
    void loadReviews(statusFilter, 1, false)
  }, [statusFilter, loadReviews])

  const summary = data?.summary
  const items = data?.items ?? []

  const filterTabs: Array<{ id: StatusFilter; label: string; count?: number }> = [
    { id: "ALL", label: "Tất cả", count: summary ? summary.visibleCount + summary.disputedCount + summary.hiddenCount : undefined },
    { id: "VISIBLE", label: "Đang hiển thị", count: summary?.visibleCount },
    { id: "DISPUTED", label: "Đang khiếu nại", count: summary?.disputedCount },
    { id: "HIDDEN", label: "Đã ẩn", count: summary?.hiddenCount },
  ]

  return (
    <div className="space-y-5">
      {/* 3 Thẻ KPI Uy tín */}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <div className="rounded-2xl border border-emerald-200/80 bg-emerald-50/60 p-4">
          <span className="block text-xs font-semibold text-emerald-900/80">
            Công việc hoàn thành
          </span>
          <p className="mt-1.5 font-display text-2xl font-extrabold tabular-nums text-[#12793a]">
            {summary?.completedCountAllTime ?? 0}
            <span className="ml-1 text-xs font-semibold">việc</span>
          </p>
          <p className="mt-0.5 text-[11px] text-emerald-900/65">Toàn thời gian</p>
        </div>

        <div className="rounded-2xl border border-rose-200/80 bg-rose-50/60 p-4">
          <span className="block text-xs font-semibold text-rose-900/80">
            Vắng mặt (12 tháng)
          </span>
          <p className="mt-1.5 font-display text-2xl font-extrabold tabular-nums text-[#b4235a]">
            {summary?.noShowCountLast12Months ?? 0}
            <span className="ml-1 text-xs font-semibold">lần</span>
          </p>
          <p className="mt-0.5 text-[11px] text-rose-900/65">12 tháng gần nhất</p>
        </div>

        <div className="rounded-2xl border border-amber-200/80 bg-amber-50/60 p-4">
          <span className="block text-xs font-semibold text-amber-900/80">
            Đánh giá (Online / Dự án)
          </span>
          <p className="mt-1.5 font-display text-2xl font-extrabold tabular-nums text-[#b88700]">
            {summary?.averageRating ? (
              <>
                ★ {summary.averageRating.toFixed(1)}
                <span className="ml-1 text-xs font-semibold text-amber-900/70">
                  ({summary.totalReviewsCount} lượt)
                </span>
              </>
            ) : (
              <span className="text-base font-bold text-ink-soft">Chưa có</span>
            )}
          </p>
          <p className="mt-0.5 text-[11px] text-amber-900/65">Toàn thời gian</p>
        </div>
      </div>

      {/* Danh sách đánh giá */}
      <Card
        title="Đánh giá từ Nhà tuyển dụng"
        aside={
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => setShowRules((v) => !v)}
              className="inline-flex items-center gap-1 rounded-full border border-rule bg-snow px-2.5 py-1 text-[11px] font-semibold text-ink-soft hover:border-brand/40 hover:text-brand transition cursor-pointer"
              aria-expanded={showRules}
            >
              <span>ⓘ</span>
              <span>Quy tắc</span>
            </button>
            <Button
              type="button"
              variant="ghost"
              onClick={() => void loadReviews(statusFilter)}
              disabled={loading}
              className="!px-3.5 !py-1.5 !text-xs"
            >
              {loading ? "Đang tải..." : "Làm mới"}
            </Button>
          </div>
        }
      >
        {showRules && (
          <div className="mb-4 rounded-xl border border-brand/20 bg-sky/40 px-3.5 py-2.5 text-xs leading-relaxed text-navy/90">
            Đánh giá sao chỉ áp dụng cho công việc <strong>Dự án / Freelance / Online</strong> (trong 14 ngày sau hoàn thành). Việc theo ca trực tiếp được ghi nhận qua số ca hoàn thành &amp; vắng mặt. Nếu gặp đánh giá sai sự thật, bạn có thể bấm <strong>Khiếu nại đánh giá</strong> (1 lần/đánh giá) để tạm ẩn trong lúc QTV xác minh.
          </div>
        )}
        {/* Bộ lọc trạng thái */}
        <div className="mb-4 flex flex-wrap gap-2">
          {filterTabs.map((ft) => (
            <button
              key={ft.id}
              type="button"
              onClick={() => setStatusFilter(ft.id)}
              className={`rounded-full px-3.5 py-1.5 text-xs font-semibold transition cursor-pointer ${
                statusFilter === ft.id
                  ? "bg-navy text-white shadow-xs"
                  : "border border-rule bg-white text-ink-soft hover:border-brand/40 hover:text-brand"
              }`}
            >
              {ft.label}
              {ft.count !== undefined && (
                <span className="ml-1.5 opacity-80">({ft.count})</span>
              )}
            </button>
          ))}
        </div>

        {error && (
          <div className="mb-4 rounded-xl border border-danger/30 bg-danger/10 px-4 py-3 text-xs font-semibold text-danger">
            {error}
          </div>
        )}

        {loading ? (
          <div className="space-y-3">
            {[1, 2].map((i) => (
              <div key={i} className="h-28 animate-pulse rounded-2xl border border-rule bg-snow" />
            ))}
          </div>
        ) : items.length === 0 ? (
          <div className="rounded-2xl border border-dashed border-rule bg-snow/70 px-6 py-10 text-center">
            <div className="mx-auto grid size-12 place-items-center rounded-2xl bg-white text-2xl text-[#b88700] shadow-xs">
              ★
            </div>
            <p className="mt-3 font-display text-base font-bold text-navy">
              {statusFilter === "ALL"
                ? "Chưa có đánh giá nào từ Nhà tuyển dụng"
                : "Không có đánh giá nào thuộc trạng thái này"}
            </p>
            <p className="mx-auto mt-1 max-w-md text-xs leading-relaxed text-ink-soft">
              Đánh giá sao chỉ áp dụng cho công việc Dự án / Freelance / Online. Việc theo ca trực tiếp được ghi nhận qua chỉ số hoàn thành &amp; vắng mặt ở trên.
            </p>
          </div>
        ) : (
          <div className="space-y-3.5">
            {items.map((item) => {
              const isHighlighted = highlightReviewId === item.reviewId
              const isDisputedActive = !item.isHidden && (item.disputeStatus === "PENDING" || item.disputeStatus === "IN_REVIEW")
              const isDisputeRejected = !item.isHidden && item.disputeStatus === "REJECTED"
              const isProject = isProjectJobType(item.jobType)

              return (
                <article
                  key={item.reviewId}
                  className={`rounded-2xl border p-4 transition ${
                    item.isHidden
                      ? "border-slate-200 bg-slate-50/75 opacity-85"
                      : isHighlighted
                        ? "border-brand bg-sky/20 ring-2 ring-brand/25"
                        : "border-rule bg-white hover:border-brand/30"
                  }`}
                >
                  {/* Header: Công ty + Loại việc + Ngày */}
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div className="flex min-w-0 flex-1 items-start gap-3">
                      <SafeAvatar
                        src={item.companyLogoUrl}
                        alt={item.companyName || "Logo công ty"}
                        className="size-10 shrink-0 rounded-xl border border-rule bg-snow object-cover"
                        fallback={
                          <span className="grid size-10 shrink-0 place-items-center rounded-xl border border-rule bg-snow text-xs font-bold text-navy">
                            {initials(item.companyName)}
                          </span>
                        }
                      />
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <h4 className="truncate text-sm font-bold text-navy">
                            {item.companyName}
                          </h4>
                          {item.isCompanyVerified && (
                            <span
                              className="inline-flex shrink-0 items-center rounded-full bg-emerald-50 px-1.5 py-0.5 text-[10px] font-bold text-emerald-700 ring-1 ring-inset ring-emerald-200"
                              title="Nhà tuyển dụng đã xác thực"
                            >
                              ✓ Đã xác thực
                            </span>
                          )}
                          {(isProject || item.isRemote) && (
                            <span className="inline-flex shrink-0 items-center rounded-full bg-indigo-50 px-2 py-0.5 text-[10px] font-semibold text-indigo-700">
                              {isProject && item.isRemote
                                ? "Dự án / Online"
                                : isProject
                                  ? "Dự án"
                                  : "Online"}
                            </span>
                          )}
                        </div>
                        <p className="mt-0.5 truncate text-xs font-medium text-ink-soft" title={item.jobTitle}>
                          {item.jobTitle}
                        </p>
                      </div>
                    </div>

                    <div className="flex shrink-0 flex-col items-end gap-1">
                      <span className="font-mono text-[11px] text-ink-soft">
                        {formatUtcDateTimeVi(item.createdAtUtc)}
                      </span>
                      {item.isHidden ? (
                        <span className="inline-flex items-center rounded-full border border-slate-300 bg-slate-100 px-2.5 py-0.5 text-[11px] font-semibold text-slate-600">
                          Đã ẩn bởi Quản trị viên
                        </span>
                      ) : isDisputedActive ? (
                        <span className="inline-flex items-center rounded-full border border-amber-300 bg-amber-50 px-2.5 py-0.5 text-[11px] font-semibold text-amber-800">
                          Đang xác minh khiếu nại
                        </span>
                      ) : (
                        <span className="inline-flex items-center rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700">
                          Đang hiển thị
                        </span>
                      )}
                    </div>
                  </div>

                  {/* Body: Sao + Comment */}
                  <div className="mt-3 space-y-2">
                    <div className="flex items-center gap-2">
                      <span className="text-base tracking-tight text-[#b88700]" aria-label={`${item.rating} trên 5 sao`}>
                        {"★".repeat(item.rating)}
                        {"☆".repeat(Math.max(0, 5 - item.rating))}
                      </span>
                      <span className="text-xs font-bold text-[#b88700]">
                        {item.rating}/5 sao
                      </span>
                    </div>

                    {item.comment ? (
                      <blockquote className="rounded-xl border-l-4 border-brand/50 bg-snow px-3.5 py-2.5 text-xs leading-relaxed text-ink whitespace-pre-wrap break-words">
                        {item.comment}
                      </blockquote>
                    ) : (
                      <p className="text-xs italic text-ink-soft">
                        (Nhà tuyển dụng chỉ chấm sao, không để lại nhận xét bằng lời)
                      </p>
                    )}

                    {/* Trạng thái tranh chấp / đã ẩn */}
                    {isDisputedActive && (
                      <p className="rounded-xl border border-amber-200 bg-amber-50/75 px-3 py-1.5 text-xs text-amber-900">
                        Đang tạm ẩn khỏi NTD &amp; AI trong lúc Quản trị viên xác minh.
                      </p>
                    )}

                    {item.isHidden && (
                      <p className="text-[11.5px] text-slate-500">
                        Không tính vào điểm uy tín trên hồ sơ.
                      </p>
                    )}

                    {isDisputeRejected && (
                      <div className="rounded-xl border border-slate-200 bg-slate-50 px-3.5 py-2 text-xs text-slate-600">
                        Khiếu nại của bạn đã được Quản trị viên xem xét và kết luận chưa đủ căn cứ để ẩn đánh giá.
                        {item.disputeResolutionNote && (
                          <span className="block mt-0.5 italic text-slate-500">
                            Ghi chú QTV: "{item.disputeResolutionNote}"
                          </span>
                        )}
                      </div>
                    )}
                  </div>

                  {/* Footer Action */}
                  <div className="mt-3 flex flex-wrap items-center justify-end gap-2 border-t border-rule/60 pt-2.5">
                    {item.canReport ? (
                      <button
                        type="button"
                        onClick={() => setReportTarget(item)}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-rule bg-white px-3 py-1.5 text-xs font-semibold text-ink-soft hover:border-rose-300 hover:bg-rose-50 hover:text-danger transition cursor-pointer"
                      >
                        <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                          <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
                          <line x1="4" y1="22" x2="4" y2="15" />
                        </svg>
                        Khiếu nại đánh giá
                      </button>
                    ) : isDisputeRejected ? (
                      <span className="text-[11px] font-medium text-ink-soft">
                        Đã khiếu nại (không đủ căn cứ)
                      </span>
                    ) : null}
                  </div>
                </article>
              )
            })}
            {data?.hasMore && (
              <div className="pt-2 text-center">
                <Button
                  type="button"
                  variant="ghost"
                  disabled={loadingMore}
                  onClick={() => void loadReviews(statusFilter, pageNumber + 1, true)}
                  className="!px-5 !py-2 !text-xs font-semibold text-brand"
                >
                  {loadingMore ? "Đang tải thêm..." : "Xem thêm đánh giá"}
                </Button>
              </div>
            )}
          </div>
        )}
      </Card>

      {/* Modal Khiếu nại đánh giá */}
      <ReportIncidentModal
        isOpen={Boolean(reportTarget)}
        onClose={() => setReportTarget(null)}
        targetType="REVIEW"
        targetId={reportTarget?.reviewId ?? 0}
        targetTitle={
          reportTarget
            ? `${reportTarget.companyName} · ★ ${reportTarget.rating}/5`
            : "Đánh giá từ Nhà tuyển dụng"
        }
        targetSubtitle={
          reportTarget
            ? `${reportTarget.jobTitle}${reportTarget.comment ? ` — "${reportTarget.comment.slice(0, 90)}"` : ""}`
            : undefined
        }
        onSuccess={() => {
          setReportTarget(null)
          void loadReviews(statusFilter)
        }}
      />
    </div>
  )
}
