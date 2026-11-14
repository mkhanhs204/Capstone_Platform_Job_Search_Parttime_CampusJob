import { useCallback, useEffect, useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Modal, initials } from "../../components/seeker"
import {
  managerTransactionsApi,
  formatUtcDateVi,
  formatUtcDateTimeVi,
  getErrorMessage,
  type ManagerTransactionItemDto,
  type TransactionSummaryDto,
  type PackagePurchaseDetailDto,
  type PaymentStatus,
} from "../../api"
import { useStore } from "../../store"

type TxIconName =
  | "receipt"
  | "checkCircle"
  | "banknote"
  | "search"
  | "x"
  | "refresh"
  | "download"
  | "eye"
  | "clock"
  | "chevronLeft"
  | "chevronRight"
  | "package"
  | "alertCircle"

function SvgIcon({ name, className = "size-4" }: { name: TxIconName; className?: string }) {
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
    case "receipt":
      return (
        <svg {...props}>
          <path d="M4 2v20l2-1 2 1 2-1 2 1 2-1 2 1 2-1 2 1V2l-2 1-2-1-2 1-2-1-2 1-2-1-2 1Z" />
          <path d="M16 8h-6a2 2 0 1 0 0 4h4a2 2 0 1 1 0 4H8" />
          <path d="M12 17.5v-11" />
        </svg>
      )
    case "checkCircle":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="10" />
          <path d="m9 12 2 2 4-4" />
        </svg>
      )
    case "banknote":
      return (
        <svg {...props}>
          <rect width="20" height="12" x="2" y="6" rx="2" />
          <circle cx="12" cy="12" r="2" />
          <path d="M6 12h.01M18 12h.01" />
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
    case "download":
      return (
        <svg {...props}>
          <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />
          <polyline points="7 10 12 15 17 10" />
          <line x1="12" y1="15" x2="12" y2="3" />
        </svg>
      )
    case "eye":
      return (
        <svg {...props}>
          <path d="M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z" />
          <circle cx="12" cy="12" r="3" />
        </svg>
      )
    case "clock":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="10" />
          <polyline points="12 6 12 12 16 14" />
        </svg>
      )
    case "chevronLeft":
      return (
        <svg {...props}>
          <path d="m15 18-6-6 6-6" />
        </svg>
      )
    case "chevronRight":
      return (
        <svg {...props}>
          <path d="m9 18 6-6-6-6" />
        </svg>
      )
    case "package":
      return (
        <svg {...props}>
          <path d="m7.5 4.27 9 5.15" />
          <path d="M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16Z" />
          <path d="m3.3 7 8.7 5 8.7-5" />
          <path d="M12 22V12" />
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

interface StatusBadgeInfo {
  label: string
  pillCls: string
  dotCls: string
}

const STATUS_BADGE_MAP: Record<string, StatusBadgeInfo> = {
  PAID: {
    label: "Thành công",
    pillCls: "bg-emerald-50 text-emerald-700 border-emerald-200/80",
    dotCls: "bg-emerald-500",
  },
  PENDING: {
    label: "Đang xử lý",
    pillCls: "bg-amber-50 text-amber-800 border-amber-200/80",
    dotCls: "bg-amber-500 animate-pulse",
  },
  FAILED: {
    label: "Thất bại",
    pillCls: "bg-rose-50 text-rose-700 border-rose-200/80",
    dotCls: "bg-rose-500",
  },
  CANCELLED: {
    label: "Đã hủy",
    pillCls: "bg-slate-100 text-slate-600 border-slate-200/80",
    dotCls: "bg-slate-400",
  },
}

function TxStatusBadge({ status }: { status: string }) {
  const cfg = STATUS_BADGE_MAP[status] || {
    label: status,
    pillCls: "bg-slate-100 text-slate-700 border-slate-200",
    dotCls: "bg-slate-400",
  }
  return (
    <span
      className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full border px-2.5 py-0.5 text-xs font-semibold ${cfg.pillCls}`}
    >
      <span className={`size-1.5 rounded-full ${cfg.dotCls}`} />
      <span>{cfg.label}</span>
    </span>
  )
}

const statusOptions: { value: PaymentStatus | ""; label: string; dotCls?: string }[] = [
  { value: "", label: "Tất cả" },
  { value: "PAID", label: "Thành công", dotCls: "bg-emerald-500" },
  { value: "PENDING", label: "Đang xử lý", dotCls: "bg-amber-500" },
  { value: "CANCELLED", label: "Đã hủy", dotCls: "bg-slate-400" },
  { value: "FAILED", label: "Thất bại", dotCls: "bg-rose-500" },
]

const PAGE_SIZE = 8

export default function Transactions() {
  const { manager: m, recruiter: r } = useStore()
  const [q, setQ] = useState("")
  const [debouncedQ, setDebouncedQ] = useState("")
  const [status, setStatus] = useState<PaymentStatus | "">("")
  const [page, setPage] = useState(1)

  const [items, setItems] = useState<ManagerTransactionItemDto[]>([])
  const [summary, setSummary] = useState<TransactionSummaryDto | null>(null)
  const [totalPages, setTotalPages] = useState(1)
  const [totalCount, setTotalCount] = useState(0)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")

  // Detail Modal State
  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [detail, setDetail] = useState<PackagePurchaseDetailDto | null>(null)
  const [detailLoading, setDetailLoading] = useState(false)
  const [detailError, setDetailError] = useState("")

  // Export State
  const [isExporting, setIsExporting] = useState(false)

  // Debounce search input
  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQ(q.trim())
      setPage(1)
    }, 300)
    return () => clearTimeout(timer)
  }, [q])

  // Load transactions from Backend API
  const loadTransactions = useCallback(
    async (targetPage = page) => {
      setLoading(true)
      setError("")
      try {
        const res = await managerTransactionsApi.getTransactions({
          search: debouncedQ || undefined,
          status: status || undefined,
          pageNumber: targetPage,
          pageSize: PAGE_SIZE,
        })

        setItems(res.transactions.items)
        setSummary(res.summary)
        setTotalCount(res.transactions.totalCount)
        const computedPages = Math.max(1, res.transactions.totalPages || Math.ceil(res.transactions.totalCount / PAGE_SIZE))
        setTotalPages(computedPages)
      } catch (err) {
        const msg = getErrorMessage(err)
        setError(msg)
        // Fallback to local store data if API fails or backend is unreachable
        const fallbackAll = [
          ...r.purchases.map((p, idx) => ({
            purchaseId: idx + 100,
            orderCode: Number(p.order.replace(/\D/g, "")) || idx + 100,
            recruiterId: "recruiter-demo",
            companyName: r.company.name || "ABC Coffee",
            packageId: 1,
            packageName: p.pkg,
            pricePaid: p.price,
            status: p.status,
            normalPostLimit: 5,
            urgentPostLimit: 2,
            purchasedAtUtc: new Date().toISOString(),
          })),
          ...m.tx.map((t, idx) => ({
            purchaseId: idx + 1,
            orderCode: Number(t.order.replace(/\D/g, "")) || idx + 1,
            recruiterId: "recruiter-demo",
            companyName: t.recruiter,
            packageId: 1,
            packageName: t.pkg,
            pricePaid: t.price,
            status: t.status,
            normalPostLimit: 5,
            urgentPostLimit: 2,
            purchasedAtUtc: new Date().toISOString(),
          })),
        ]
        const filtered = fallbackAll.filter(
          (t) =>
            (!status || t.status === status) &&
            `${t.orderCode} ${t.companyName}`.toLowerCase().includes(debouncedQ.toLowerCase()),
        )
        const paidItems = filtered.filter((t) => t.status === "PAID")
        setItems(filtered.slice((targetPage - 1) * PAGE_SIZE, targetPage * PAGE_SIZE))
        setTotalCount(filtered.length)
        setTotalPages(Math.max(1, Math.ceil(filtered.length / PAGE_SIZE)))
        setSummary({
          totalCount: filtered.length,
          paidCount: paidItems.length,
          pendingCount: filtered.filter((t) => t.status === "PENDING").length,
          cancelledCount: filtered.filter((t) => t.status === "CANCELLED").length,
          totalRevenue: paidItems.reduce((acc, t) => acc + t.pricePaid, 0),
        })
      } finally {
        setLoading(false)
      }
    },
    [debouncedQ, status, page, r.purchases, r.company.name, m.tx],
  )

  useEffect(() => {
    loadTransactions(page)
  }, [loadTransactions, page])

  // Open transaction detail modal
  const openDetail = async (id: number) => {
    setSelectedId(id)
    setDetail(null)
    setDetailError("")
    setDetailLoading(true)
    try {
      const data = await managerTransactionsApi.getTransactionDetail(id)
      setDetail(data)
    } catch (err) {
      // If API fails, find from loaded items
      const local = items.find((x) => x.purchaseId === id)
      if (local) {
        setDetail({
          id: local.purchaseId,
          recruiterId: local.recruiterId,
          packageId: local.packageId,
          packageName: local.packageName,
          orderCode: local.orderCode,
          status: local.status,
          pricePaid: local.pricePaid,
          purchasedAtUtc: local.purchasedAtUtc,
          normalPostLimit: local.normalPostLimit,
          urgentPostLimit: local.urgentPostLimit,
        })
      } else {
        setDetailError(getErrorMessage(err))
      }
    } finally {
      setDetailLoading(false)
    }
  }

  // Handle Export CSV
  const handleExportCsv = async () => {
    setIsExporting(true)
    try {
      const blob = await managerTransactionsApi.exportCsv({
        search: debouncedQ || undefined,
        status: status || undefined,
      })
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement("a")
      a.href = url
      a.download = `transactions_${new Date().toISOString().slice(0, 10)}.csv`
      document.body.appendChild(a)
      a.click()
      a.remove()
      window.URL.revokeObjectURL(url)
    } catch (err) {
      alert("Không thể xuất file CSV: " + getErrorMessage(err))
    } finally {
      setIsExporting(false)
    }
  }

  const totalTx = summary?.totalCount ?? totalCount
  const paidTx = summary?.paidCount ?? items.filter((x) => x.status === "PAID").length
  const pendingTx = summary?.pendingCount ?? 0
  const cancelledTx = summary?.cancelledCount ?? 0
  const successRate = totalTx > 0 ? Math.round((paidTx / totalTx) * 100) : 0
  const revenueDisplay = (summary?.totalRevenue ?? 0).toLocaleString("vi-VN") + "đ"

  return (
    <ManagerShell
      active="tx"
      title="Theo dõi giao dịch"
      intro="Lịch sử mua gói đăng tin, doanh thu và trạng thái thanh toán của nhà tuyển dụng."
      compactHeader
      action={
        <button
          type="button"
          onClick={handleExportCsv}
          disabled={isExporting || totalCount === 0}
          className="inline-flex items-center gap-1.5 rounded-xl bg-blue-600 px-3.5 py-1.5 text-xs font-semibold text-white shadow-xs hover:bg-blue-700 transition disabled:opacity-50 cursor-pointer"
        >
          <SvgIcon name="download" className="size-3.5" />
          <span>{isExporting ? "Đang xuất..." : "Xuất CSV"}</span>
        </button>
      }
    >
      {/* 3 Thẻ thống kê Bento hiện đại, tương phản cao */}
      <div className="mb-4 grid grid-cols-1 gap-3 sm:grid-cols-3">
        <div className="relative overflow-hidden rounded-2xl border-2 border-slate-400/80 bg-white shadow-2xs">
          <div className="h-[3px] w-full bg-gradient-to-r from-indigo-500 to-blue-400" />
          <div className="flex items-start justify-between gap-3 p-4">
            <div className="min-w-0">
              <p className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                Tổng giao dịch
              </p>
              <p className="mt-1 font-display text-2xl font-bold tracking-tight text-slate-900 tabular-nums">
                {totalTx}
              </p>
              <p className="mt-1 text-xs font-medium text-slate-500">
                {summary
                  ? `${pendingTx} đang xử lý · ${cancelledTx} đã hủy`
                  : "Tổng đơn đã khởi tạo"}
              </p>
            </div>
            <span className="flex size-10 shrink-0 items-center justify-center rounded-xl border border-indigo-200/75 bg-indigo-50 text-indigo-600">
              <SvgIcon name="receipt" className="size-5" />
            </span>
          </div>
        </div>

        <div className="relative overflow-hidden rounded-2xl border-2 border-slate-400/80 bg-white shadow-2xs">
          <div className="h-[3px] w-full bg-gradient-to-r from-emerald-500 to-teal-400" />
          <div className="flex items-start justify-between gap-3 p-4">
            <div className="min-w-0">
              <p className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                Thành công
              </p>
              <p className="mt-1 font-display text-2xl font-bold tracking-tight text-emerald-700 tabular-nums">
                {paidTx}
              </p>
              <p className="mt-1 text-xs font-medium text-emerald-700/85">
                {totalTx > 0 ? `${successRate}% tỷ lệ thanh toán` : "Thanh toán hoàn tất"}
              </p>
            </div>
            <span className="flex size-10 shrink-0 items-center justify-center rounded-xl border border-emerald-200/75 bg-emerald-50 text-emerald-600">
              <SvgIcon name="checkCircle" className="size-5" />
            </span>
          </div>
        </div>

        <div className="relative overflow-hidden rounded-2xl border-2 border-slate-400/80 bg-white shadow-2xs">
          <div className="h-[3px] w-full bg-gradient-to-r from-blue-600 to-cyan-400" />
          <div className="flex items-start justify-between gap-3 p-4">
            <div className="min-w-0">
              <p className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                Tổng doanh thu
              </p>
              <p className="mt-1 font-display text-2xl font-bold tracking-tight text-blue-700 tabular-nums truncate">
                {revenueDisplay}
              </p>
              <p className="mt-1 text-xs font-medium text-slate-500">
                Từ {paidTx} đơn đã thanh toán
              </p>
            </div>
            <span className="flex size-10 shrink-0 items-center justify-center rounded-xl border border-blue-200/75 bg-blue-50 text-blue-600">
              <SvgIcon name="banknote" className="size-5" />
            </span>
          </div>
        </div>
      </div>

      {/* Thanh công cụ lọc 2 tầng hợp nhất */}
      <div className="mb-4 overflow-hidden rounded-2xl border-2 border-slate-400/80 bg-white shadow-2xs">
        <div className="flex flex-wrap items-center justify-between gap-2.5 border-b border-slate-100 bg-slate-50/75 px-3 py-2">
          <div
            role="tablist"
            aria-label="Lọc trạng thái giao dịch"
            className="flex flex-wrap items-center gap-1"
          >
            {statusOptions.map((opt) => {
              const active = status === opt.value
              return (
                <button
                  key={opt.value}
                  type="button"
                  role="tab"
                  aria-selected={active}
                  onClick={() => {
                    setStatus(opt.value)
                    setPage(1)
                  }}
                  className={`inline-flex items-center gap-1.5 rounded-xl px-3.5 py-1.5 text-[13px] sm:text-sm font-semibold transition-all cursor-pointer ${
                    active
                      ? "bg-white text-slate-900 shadow-xs ring-1 ring-slate-200/80"
                      : "text-slate-600 hover:text-slate-900 hover:bg-white/60"
                  }`}
                >
                  {opt.dotCls && <span className={`size-2 rounded-full ${opt.dotCls}`} />}
                  <span>{opt.label}</span>
                </button>
              )
            })}
          </div>

          <div className="flex items-center gap-2 px-1 text-xs text-slate-500 font-medium">
            <span className="inline-flex items-center gap-1 rounded-full border border-slate-200/80 bg-white px-2.5 py-1 text-slate-600">
              <strong className="font-bold text-slate-900 tabular-nums">{totalCount}</strong>
              <span>giao dịch</span>
            </span>
            {(q || status) && (
              <button
                type="button"
                onClick={() => {
                  setQ("")
                  setStatus("")
                  setPage(1)
                }}
                className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-blue-600 hover:bg-blue-50 transition cursor-pointer"
              >
                <SvgIcon name="x" className="size-3" />
                <span>Đặt lại</span>
              </button>
            )}
          </div>
        </div>

        <div className="flex items-center gap-2.5 px-3 py-2.5">
          <div className="relative flex-1">
            <div className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-3 text-slate-400">
              <SvgIcon name="search" className="size-4" />
            </div>
            <input
              type="text"
              aria-label="Tìm giao dịch"
              placeholder="Tìm theo mã đơn hàng hoặc tên nhà tuyển dụng…"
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
        </div>
      </div>

      {/* Thông báo lỗi nếu có */}
      {error && (
        <div className="mb-4 flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/80 px-4 py-3 text-sm text-rose-700">
          <div className="flex items-center gap-2">
            <SvgIcon name="alertCircle" className="size-4 shrink-0" />
            <span>Không thể đồng bộ dữ liệu giao dịch: {error}</span>
          </div>
          <button
            type="button"
            onClick={() => loadTransactions(page)}
            className="shrink-0 font-semibold underline hover:text-rose-900 cursor-pointer"
          >
            Thử lại
          </button>
        </div>
      )}

      {/* Bảng dữ liệu giao dịch rõ ràng, khoảng đệm cột thoáng */}
      <div className="overflow-hidden rounded-2xl border-2 border-slate-400/80 bg-white shadow-2xs">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[680px] text-left text-sm">
            <thead className="border-b border-slate-200/80 bg-slate-50/90 text-[11px] xl:text-[11.5px] font-bold uppercase tracking-wider text-slate-500">
              <tr>
                <th className="py-3 pl-4 pr-2.5 xl:pl-5 xl:pr-4 whitespace-nowrap">Mã đơn</th>
                <th className="px-2.5 py-3 xl:px-4 whitespace-nowrap">Nhà tuyển dụng</th>
                <th className="px-2.5 py-3 xl:px-4 whitespace-nowrap">Gói dịch vụ</th>
                <th className="px-2.5 py-3 xl:px-4 text-right whitespace-nowrap">Số tiền</th>
                <th className="py-3 pl-4 pr-2.5 xl:pl-6 xl:pr-4 whitespace-nowrap">Ngày mua</th>
                <th className="px-2.5 py-3 xl:px-4 whitespace-nowrap">Trạng thái</th>
                <th className="py-3 pl-2.5 pr-4 xl:pl-4 xl:pr-5 text-right whitespace-nowrap">Thao tác</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {loading && items.length === 0 ? (
                <tr>
                  <td colSpan={7} className="px-5 py-12 text-center text-slate-500">
                    <div className="inline-flex items-center gap-2 text-xs font-medium">
                      <div className="size-5 animate-spin rounded-full border-2 border-blue-600 border-t-transparent" />
                      <span>Đang tải dữ liệu giao dịch từ máy chủ...</span>
                    </div>
                  </td>
                </tr>
              ) : items.length > 0 ? (
                items.map((t) => {
                  const companyDisplay =
                    t.companyName && t.companyName !== "string"
                      ? t.companyName
                      : t.recruiterId
                      ? `NTD #${t.recruiterId.slice(0, 8)}`
                      : "Nhà tuyển dụng"

                  return (
                    <tr key={t.purchaseId} className="group hover:bg-slate-50/75 transition-colors">
                      <td className="py-3.5 pl-4 pr-2.5 xl:pl-5 xl:pr-4 whitespace-nowrap">
                        <span className="inline-flex items-center rounded-md border border-slate-200/80 bg-slate-100/80 px-2 py-0.5 font-mono text-xs font-bold text-slate-700">
                          #{t.orderCode || t.purchaseId}
                        </span>
                      </td>
                      <td className="px-2.5 py-3.5 xl:px-4">
                        <div className="flex items-center gap-2.5 min-w-0">
                          <span
                            className={`flex size-7 shrink-0 items-center justify-center rounded-lg text-[11px] font-bold ${avatarColorClass(
                              companyDisplay,
                            )}`}
                          >
                            {initials(companyDisplay)}
                          </span>
                          <span className="font-semibold text-slate-900 leading-snug text-[13px] xl:text-sm">
                            {companyDisplay}
                          </span>
                        </div>
                      </td>
                      <td className="px-2.5 py-3.5 xl:px-4">
                        <div className="flex items-center gap-1.5 text-[13px] font-medium text-slate-700 leading-snug">
                          <SvgIcon name="package" className="size-3.5 shrink-0 text-slate-400 hidden xl:block" />
                          <span>{t.packageName || "Gói dịch vụ"}</span>
                        </div>
                      </td>
                      <td className="px-2.5 py-3.5 xl:px-4 text-right whitespace-nowrap font-bold text-slate-900 tabular-nums text-[13px] xl:text-sm">
                        {t.pricePaid.toLocaleString("vi-VN")}đ
                      </td>
                      <td className="py-3.5 pl-4 pr-2.5 xl:pl-6 xl:pr-4 whitespace-nowrap text-[13px] font-medium text-slate-500 tabular-nums">
                        {formatUtcDateVi(t.purchasedAtUtc)}
                      </td>
                      <td className="px-2.5 py-3.5 xl:px-4 whitespace-nowrap">
                        <TxStatusBadge status={t.status} />
                      </td>
                      <td className="py-3.5 pl-2.5 pr-4 xl:pl-4 xl:pr-5 text-right whitespace-nowrap">
                        <button
                          type="button"
                          onClick={() => openDetail(t.purchaseId)}
                          className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-xs font-semibold text-slate-700 hover:border-blue-300 hover:bg-blue-50/70 hover:text-blue-700 transition cursor-pointer"
                        >
                          <SvgIcon name="eye" className="size-3.5 text-slate-400" />
                          <span>Chi tiết</span>
                        </button>
                      </td>
                    </tr>
                  )
                })
              ) : (
                <tr>
                  <td colSpan={7} className="px-5 py-12 text-center text-sm font-medium text-slate-500">
                    Không có giao dịch nào phù hợp với bộ lọc hiện tại.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>

        {/* Phân trang */}
        {totalPages > 1 && (
          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 bg-slate-50/60 px-5 py-3 text-xs sm:text-[13px] text-slate-500">
            <span>
              Tổng số <strong className="font-bold text-slate-900 tabular-nums">{totalCount}</strong> giao dịch
            </span>
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                disabled={page <= 1 || loading}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-1.5 font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-40 disabled:hover:bg-white transition cursor-pointer"
              >
                <SvgIcon name="chevronLeft" className="size-3.5" />
                <span>Trước</span>
              </button>
              <span className="px-2.5 text-xs font-bold text-slate-700 tabular-nums">
                Trang {page} / {totalPages}
              </span>
              <button
                type="button"
                disabled={page >= totalPages || loading}
                onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-1.5 font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-40 disabled:hover:bg-white transition cursor-pointer"
              >
                <span>Sau</span>
                <SvgIcon name="chevronRight" className="size-3.5" />
              </button>
            </div>
          </div>
        )}
      </div>

      {/* Modal chi tiết giao dịch dạng biên nhận Bento */}
      {selectedId !== null && (
        <Modal
          title={`Chi tiết giao dịch #${detail?.orderCode || selectedId}`}
          onClose={() => {
            setSelectedId(null)
            setDetail(null)
          }}
        >
          {detailLoading ? (
            <div className="py-10 text-center text-slate-500">
              <div className="inline-flex items-center gap-2 text-xs font-medium">
                <div className="size-5 animate-spin rounded-full border-2 border-blue-600 border-t-transparent" />
                <span>Đang tải thông tin chi tiết...</span>
              </div>
            </div>
          ) : detailError ? (
            <div className="flex items-center gap-2 rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-700">
              <SvgIcon name="alertCircle" className="size-4 shrink-0" />
              <span>{detailError}</span>
            </div>
          ) : detail ? (
            <div className="space-y-4">
              {/* Banner tổng quan hóa đơn */}
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-slate-200/80 bg-slate-50/75 p-4">
                <div>
                  <span className="inline-flex items-center rounded-md border border-slate-200 bg-white px-2 py-0.5 font-mono text-[11px] font-bold text-slate-700">
                    Đơn #{detail.orderCode}
                  </span>
                  <p className="mt-1.5 font-display text-2xl font-bold text-slate-900 tabular-nums">
                    {detail.pricePaid.toLocaleString("vi-VN")}đ
                  </p>
                </div>
                <TxStatusBadge status={detail.status} />
              </div>

              {/* Thông số chi tiết */}
              <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2 text-xs">
                <div className="rounded-xl border border-slate-200/80 bg-white p-3">
                  <span className="block text-[11px] font-medium text-slate-400">Gói đăng tin</span>
                  <span className="mt-0.5 block font-bold text-blue-700">{detail.packageName}</span>
                </div>
                <div className="rounded-xl border border-slate-200/80 bg-white p-3">
                  <span className="block text-[11px] font-medium text-slate-400">
                    Quyền lợi đăng tin
                  </span>
                  <span className="mt-0.5 block font-semibold text-slate-800">
                    {detail.normalPostLimit ?? 0} tin thường · {detail.urgentPostLimit ?? 0} tin gấp
                  </span>
                </div>
                <div className="rounded-xl border border-slate-200/80 bg-white p-3">
                  <span className="block text-[11px] font-medium text-slate-400">
                    Mã giao dịch nội bộ
                  </span>
                  <span className="mt-0.5 block font-mono font-bold text-slate-800">
                    TX-{detail.id}
                  </span>
                </div>
                <div className="rounded-xl border border-slate-200/80 bg-white p-3">
                  <span className="block text-[11px] font-medium text-slate-400">
                    Thời gian khởi tạo
                  </span>
                  <span className="mt-0.5 inline-flex items-center gap-1 font-semibold text-slate-800">
                    <SvgIcon name="clock" className="size-3.5 text-slate-400" />
                    <span>{formatUtcDateTimeVi(detail.purchasedAtUtc)}</span>
                  </span>
                </div>
                <div className="rounded-xl border border-slate-200/80 bg-white p-3 sm:col-span-2">
                  <span className="block text-[11px] font-medium text-slate-400">
                    Mã nhà tuyển dụng
                  </span>
                  <span className="mt-0.5 block font-mono text-xs font-medium text-slate-700">
                    {detail.recruiterId}
                  </span>
                </div>
              </div>

              <div className="flex justify-end border-t border-slate-100 pt-3">
                <button
                  type="button"
                  onClick={() => {
                    setSelectedId(null)
                    setDetail(null)
                  }}
                  className="rounded-xl border border-slate-200 bg-white px-5 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50 transition cursor-pointer"
                >
                  Đóng
                </button>
              </div>
            </div>
          ) : null}
        </Modal>
      )}
    </ManagerShell>
  )
}
