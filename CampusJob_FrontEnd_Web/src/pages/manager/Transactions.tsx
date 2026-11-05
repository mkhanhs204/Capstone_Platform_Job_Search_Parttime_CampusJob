import { useCallback, useEffect, useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Pill } from "../../components/recruiter"
import { Card, Modal, areaCls } from "../../components/seeker"
import { Button } from "../../components/ui"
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
import { useStore, type Purchase } from "../../store"

const statusMap: Record<string, [string, string]> = {
  PAID: ["Thành công", "bg-mint text-[#12793a]"],
  PENDING: ["Đang xử lý", "bg-butter text-[#8a6a00]"],
  FAILED: ["Thất bại", "bg-pink text-[#b4235a]"],
  CANCELLED: ["Đã hủy", "bg-mist text-ink-soft"],
}

const statusOptions: { value: PaymentStatus | ""; label: string }[] = [
  { value: "", label: "Mọi trạng thái" },
  { value: "PAID", label: "Thành công" },
  { value: "PENDING", label: "Đang xử lý" },
  { value: "CANCELLED", label: "Đã hủy" },
  { value: "FAILED", label: "Thất bại" },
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

  const revenueDisplay = (summary?.totalRevenue ?? 0).toLocaleString("vi-VN") + "đ"

  return (
    <ManagerShell active="tx" title="Theo dõi giao dịch" intro="Lịch sử mua gói đăng tin của nhà tuyển dụng.">
      {/* 3 Thẻ thống kê tổng quan */}
      <div className="mb-5 grid grid-cols-2 gap-4 sm:grid-cols-3">
        <div className="rounded-[28px] bg-white p-5 shadow-[0_10px_30px_-15px_rgba(29,78,216,.2)]">
          <p className="font-display text-2xl font-extrabold text-navy">
            {summary?.totalCount ?? totalCount}
          </p>
          <p className="text-sm text-ink-soft">Tổng giao dịch</p>
        </div>
        <div className="rounded-[28px] bg-white p-5 shadow-[0_10px_30px_-15px_rgba(29,78,216,.2)]">
          <p className="font-display text-2xl font-extrabold text-mint">
            {summary?.paidCount ?? items.filter((x) => x.status === "PAID").length}
          </p>
          <p className="text-sm text-ink-soft">Thành công</p>
        </div>
        <div className="col-span-2 sm:col-span-1 rounded-[28px] bg-white p-5 shadow-[0_10px_30px_-15px_rgba(29,78,216,.2)]">
          <p className="font-display text-2xl font-extrabold text-brand">
            {revenueDisplay}
          </p>
          <p className="text-sm text-ink-soft">Doanh thu</p>
        </div>
      </div>

      {/* Thanh tìm kiếm và bộ lọc */}
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-3">
          <input
            aria-label="Tìm giao dịch"
            placeholder="Tìm theo mã đơn hoặc nhà tuyển dụng…"
            value={q}
            onChange={(e) => setQ(e.target.value)}
            className={`${areaCls} !w-full sm:!w-72`}
          />
          <select
            aria-label="Lọc trạng thái"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value as PaymentStatus | "")
              setPage(1)
            }}
            className={`${areaCls} !w-auto`}
          >
            {statusOptions.map((opt) => (
              <option key={opt.value} value={opt.value}>
                {opt.label}
              </option>
            ))}
          </select>
        </div>

        <div className="flex items-center gap-2">
          <Button
            variant="ghost"
            onClick={() => loadTransactions(page)}
            disabled={loading}
            className="!px-4 !py-2 text-xs"
            title="Làm mới dữ liệu"
          >
            {loading ? "Đang tải..." : "Làm mới"}
          </Button>
          <Button
            variant="ghost"
            onClick={handleExportCsv}
            disabled={isExporting || totalCount === 0}
            className="!px-4 !py-2 text-xs"
          >
            {isExporting ? "Đang xuất..." : "Xuất CSV"}
          </Button>
        </div>
      </div>

      {/* Thông báo lỗi nếu có */}
      {error && (
        <div className="mb-4 rounded-2xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
          <div className="flex items-center justify-between">
            <span>Không thể đồng bộ dữ liệu giao dịch: {error}</span>
            <button
              onClick={() => loadTransactions(page)}
              className="font-semibold underline hover:text-red-900"
            >
              Thử lại
            </button>
          </div>
        </div>
      )}

      {/* Bảng dữ liệu giao dịch */}
      <Card className="!p-0 overflow-hidden shadow-[0_20px_50px_-30px_rgba(29,78,216,.25)]">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[640px] text-left text-sm">
            <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft">
              <tr>
                <th className="px-5 py-3">Mã đơn</th>
                <th>Nhà tuyển dụng</th>
                <th>Gói</th>
                <th>Số tiền</th>
                <th>Ngày</th>
                <th>Trạng thái</th>
                <th className="pr-5 text-right">Thao tác</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-rule">
              {loading && items.length === 0 ? (
                <tr>
                  <td colSpan={7} className="px-5 py-12 text-center text-ink-soft">
                    <div className="inline-flex items-center gap-2">
                      <svg className="size-5 animate-spin text-brand" viewBox="0 0 24 24" fill="none">
                        <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" />
                        <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8H4z" />
                      </svg>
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
                  const pillData = statusMap[t.status] || [t.status, "bg-mist text-ink-soft"]

                  return (
                    <tr key={t.purchaseId} className="hover:bg-snow/60 transition-colors">
                      <td className="px-5 py-3.5 font-semibold text-navy">
                        #{t.orderCode || t.purchaseId}
                      </td>
                      <td className="font-medium text-ink">{companyDisplay}</td>
                      <td className="text-ink-soft">{t.packageName || "Gói dịch vụ"}</td>
                      <td className="font-semibold text-navy">
                        {t.pricePaid.toLocaleString("vi-VN")}đ
                      </td>
                      <td className="text-ink-soft">{formatUtcDateVi(t.purchasedAtUtc)}</td>
                      <td>
                        <Pill t={pillData} />
                      </td>
                      <td className="pr-5 text-right">
                        <button
                          onClick={() => openDetail(t.purchaseId)}
                          className="font-semibold text-brand hover:underline"
                        >
                          Chi tiết
                        </button>
                      </td>
                    </tr>
                  )
                })
              ) : (
                <tr>
                  <td colSpan={7} className="px-5 py-10 text-center text-ink-soft">
                    Không có giao dịch phù hợp với bộ lọc hiện tại.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>

        {/* Phân trang */}
        {totalPages > 1 && (
          <div className="flex items-center justify-between border-t border-rule px-5 py-3 text-sm text-ink-soft">
            <span>
              Tổng số <strong className="text-navy">{totalCount}</strong> giao dịch
            </span>
            <div className="flex items-center gap-2">
              <button
                disabled={page <= 1 || loading}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="rounded-lg border border-rule px-3 py-1.5 font-medium hover:bg-mist disabled:opacity-40 disabled:hover:bg-transparent"
              >
                Trước
              </button>
              <span className="px-2 text-xs font-semibold">
                Trang {page} / {totalPages}
              </span>
              <button
                disabled={page >= totalPages || loading}
                onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                className="rounded-lg border border-rule px-3 py-1.5 font-medium hover:bg-mist disabled:opacity-40 disabled:hover:bg-transparent"
              >
                Sau
              </button>
            </div>
          </div>
        )}
      </Card>

      {/* Modal chi tiết giao dịch */}
      {selectedId !== null && (
        <Modal
          title={`Chi tiết giao dịch #${detail?.orderCode || selectedId}`}
          onClose={() => {
            setSelectedId(null)
            setDetail(null)
          }}
        >
          {detailLoading ? (
            <div className="py-10 text-center text-ink-soft">
              <div className="inline-flex items-center gap-2">
                <svg className="size-5 animate-spin text-brand" viewBox="0 0 24 24" fill="none">
                  <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" />
                  <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8H4z" />
                </svg>
                <span>Đang tải thông tin chi tiết...</span>
              </div>
            </div>
          ) : detailError ? (
            <div className="rounded-xl bg-red-50 p-4 text-sm text-red-700">
              {detailError}
            </div>
          ) : detail ? (
            <div className="space-y-4">
              <div className="rounded-2xl bg-snow p-4 space-y-2.5 text-sm">
                <div className="flex justify-between">
                  <span className="text-ink-soft">Mã đơn hàng:</span>
                  <span className="font-semibold text-navy">#{detail.orderCode}</span>
                </div>
                <div className="flex justify-between">
                  <span className="text-ink-soft">Mã giao dịch nội bộ:</span>
                  <span className="font-mono text-ink">TX-{detail.id}</span>
                </div>
                <div className="flex justify-between">
                  <span className="text-ink-soft">Gói đăng tin:</span>
                  <span className="font-semibold text-brand">{detail.packageName}</span>
                </div>
                <div className="flex justify-between">
                  <span className="text-ink-soft">Quyền lợi đăng tin:</span>
                  <span className="font-medium text-ink">
                    {detail.normalPostLimit ?? 0} tin thường, {detail.urgentPostLimit ?? 0} tin gấp
                  </span>
                </div>
                <div className="flex justify-between">
                  <span className="text-ink-soft">Số tiền thanh toán:</span>
                  <span className="font-bold text-lg text-navy">
                    {detail.pricePaid.toLocaleString("vi-VN")}đ
                  </span>
                </div>
                <div className="flex justify-between items-center">
                  <span className="text-ink-soft">Trạng thái:</span>
                  <Pill t={statusMap[detail.status] || [detail.status, "bg-mist text-ink-soft"]} />
                </div>
                <div className="flex justify-between">
                  <span className="text-ink-soft">Thời gian khởi tạo:</span>
                  <span className="text-ink">{formatUtcDateTimeVi(detail.purchasedAtUtc)}</span>
                </div>
                <div className="flex justify-between">
                  <span className="text-ink-soft">Mã nhà tuyển dụng:</span>
                  <span className="font-mono text-xs text-ink-soft">{detail.recruiterId}</span>
                </div>
              </div>

              <div className="flex justify-end pt-2">
                <Button
                  variant="ghost"
                  onClick={() => {
                    setSelectedId(null)
                    setDetail(null)
                  }}
                  className="!px-5 !py-2 text-sm"
                >
                  Đóng
                </Button>
              </div>
            </div>
          ) : null}
        </Modal>
      )}
    </ManagerShell>
  )
}
