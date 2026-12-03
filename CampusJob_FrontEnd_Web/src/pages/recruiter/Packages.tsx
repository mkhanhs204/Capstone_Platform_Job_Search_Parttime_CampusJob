import { useEffect, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card, Modal } from "../../components/seeker"
import { ConfirmDialog } from "../../components/ConfirmDialog"
import { Button } from "../../components/ui"
import {
  packagesApi,
  type PublicPackageDto,
  type RecruiterQuotaDto,
  type TransactionHistoryItemDto,
  type TransactionHistoryPageDto,
  normalizePaymentStatus,
  type PaymentOrderStatus,
} from "../../api/packages"
import { getErrorMessage } from "../../api/client"
import { ractions, useStore } from "../../store"

const tone: Record<PaymentOrderStatus, [string, string]> = {
  PENDING: ["Chờ thanh toán", "bg-butter text-[#8a6a00]"],
  PAID: ["Đã thanh toán", "bg-mint text-[#12793a]"],
  CANCELLED: ["Đã hủy", "bg-mist text-ink-soft"],
  FAILED: ["Thất bại", "bg-pink text-[#b4235a]"],
}

const vnd = (n: number) => `${n.toLocaleString("vi-VN")}đ`

interface CheckoutModalData {
  orderCode: number
  packageName: string
  packageDescription?: string | null
  pricePaid: number
  checkoutUrl?: string
  status: PaymentOrderStatus
  normalPostLimit?: number | null
  urgentPostLimit?: number | null
}

export default function Packages() {
  const { recruiter: r } = useStore()

  // Data states
  const [quota, setQuota] = useState<RecruiterQuotaDto>({
    recruiterId: "",
    normalPostsRemaining: r.quota.normal,
    urgentPostsRemaining: r.quota.urgent,
  })
  const [packages, setPackages] = useState<PublicPackageDto[]>([])
  const [historyPage, setHistoryPage] = useState<TransactionHistoryPageDto>({
    items: [],
    pageNumber: 1,
    pageSize: 8,
    totalCount: 0,
    totalPages: 1,
    hasPreviousPage: false,
    hasNextPage: false,
  })

  // Loading states
  const [loadingPackages, setLoadingPackages] = useState(true)
  const [loadingHistory, setLoadingHistory] = useState(true)
  const [purchasingPkgId, setPurchasingPkgId] = useState<number | null>(null)
  const [checkingStatus, setCheckingStatus] = useState(false)
  const [cancellingOrder, setCancellingOrder] = useState(false)

  // Feedback states
  const [statusMessage, setStatusMessage] = useState<{
    type: "success" | "error" | "info"
    text: string
  } | null>(null)

  // Active checkout / pending modal
  const [checkoutModal, setCheckoutModal] = useState<CheckoutModalData | null>(null)
  const [cancelOrderTarget, setCancelOrderTarget] = useState<number | null>(null)

  // 1. Fetch quota
  const loadQuota = async () => {
    try {
      const q = await packagesApi.getMyQuota()
      setQuota(q)
      ractions.fetchQuota?.()
    } catch {
      // Keep store quota
    }
  }

  // 2. Fetch packages
  const loadPackages = async () => {
    try {
      setLoadingPackages(true)
      const list = await packagesApi.getActivePackages()
      setPackages(list)
    } catch (err) {
      console.error("Failed to load active packages:", err)
    } finally {
      setLoadingPackages(false)
    }
  }

  // 3. Fetch transaction history
  const loadHistory = async (page: number = 1) => {
    try {
      setLoadingHistory(true)
      const res = await packagesApi.getTransactionHistory({
        pageNumber: page,
        pageSize: 8,
      })
      setHistoryPage(res)
    } catch (err) {
      console.error("Failed to load transaction history:", err)
    } finally {
      setLoadingHistory(false)
    }
  }

  const PAYMENT_SYNC_STORAGE_KEY = "cjs_payment_sync"

  const broadcastPaymentSync = (orderCode: number, status: PaymentOrderStatus) => {
    try {
      localStorage.setItem(
        PAYMENT_SYNC_STORAGE_KEY,
        JSON.stringify({ orderCode, status, ts: Date.now() }),
      )
    } catch {
      // ignore storage quota/privacy issues
    }
  }

  // Handle PayOS return callback on URL parameters (both window.location.search & hash query)
  useEffect(() => {
    loadQuota()
    loadPackages()
    loadHistory(1)

    const processPayOsCallback = async () => {
      try {
        const searchParams = new URLSearchParams(window.location.search)
        const hash = window.location.hash
        const queryIdx = hash.indexOf("?")
        const hashParams =
          queryIdx !== -1
            ? new URLSearchParams(hash.slice(queryIdx + 1).replace(/\?/g, "&"))
            : new URLSearchParams()

        const orderCodeStr = searchParams.get("orderCode") || hashParams.get("orderCode")
        const cancelParam = (searchParams.get("cancel") || hashParams.get("cancel") || "").toLowerCase()
        const statusParam = (searchParams.get("status") || hashParams.get("status") || "").toUpperCase()
        const isCancelledCallback = cancelParam === "true" || statusParam === "CANCELLED"

        if (!orderCodeStr) return
        const orderCode = parseInt(orderCodeStr, 10)
        if (isNaN(orderCode)) return

        // Clean callback query params from URL so refreshing won't replay
        try {
          window.history.replaceState(null, "", `${window.location.pathname}#/r/packages`)
        } catch {
          // ignore history errors
        }

        if (isCancelledCallback) {
          try {
            await packagesApi.cancelPayment(orderCode)
            setStatusMessage({
              type: "info",
              text: `Đơn hàng #${orderCode} đã được hủy.`,
            })
            broadcastPaymentSync(orderCode, "CANCELLED")
            await loadHistory(1)
            return
          } catch {
            // Fall through to status check in case the order was already paid or cancelled
          }
        }

        const statusDto = await packagesApi.getPaymentStatus(orderCode)
        const normStatus = normalizePaymentStatus(statusDto.status)
        if (normStatus === "PAID") {
          setStatusMessage({
            type: "success",
            text: `Thanh toán đơn hàng #${orderCode} thành công! Lượt đăng tin đã được cộng vào tài khoản của bạn.`,
          })
          broadcastPaymentSync(orderCode, "PAID")
          loadQuota()
          loadHistory(1)
        } else if (normStatus === "CANCELLED") {
          setStatusMessage({
            type: "info",
            text: `Đơn hàng #${orderCode} đã được hủy.`,
          })
          broadcastPaymentSync(orderCode, "CANCELLED")
          loadHistory(1)
        }
      } catch {
        // Ignore error on automatic probe
      }
    }

    void processPayOsCallback()
  }, [])

  // Sync instantly across tabs when PayOS callback completes in the newly opened tab
  useEffect(() => {
    const handleStorage = (ev: StorageEvent) => {
      if (ev.key !== PAYMENT_SYNC_STORAGE_KEY || !ev.newValue) return
      try {
        const data = JSON.parse(ev.newValue) as { orderCode?: number; status?: PaymentOrderStatus }
        if (!data.orderCode || !data.status) return

        setCheckoutModal((prev) =>
          prev && prev.orderCode === data.orderCode ? { ...prev, status: data.status! } : prev,
        )
        if (data.status === "PAID") {
          setStatusMessage({
            type: "success",
            text: `Thanh toán đơn hàng #${data.orderCode} thành công! Lượt đăng tin đã được cộng vào tài khoản của bạn.`,
          })
          loadQuota()
          loadHistory(1)
          setTimeout(() => setCheckoutModal(null), 1200)
        } else if (data.status === "CANCELLED") {
          setStatusMessage({
            type: "info",
            text: `Đơn hàng #${data.orderCode} đã được hủy.`,
          })
          loadHistory(1)
          setTimeout(() => setCheckoutModal(null), 800)
        }
      } catch {
        // ignore malformed storage payload
      }
    }

    window.addEventListener("storage", handleStorage)
    return () => window.removeEventListener("storage", handleStorage)
  }, [])

  // Auto-reconcile active pending modal when user returns to this browser tab
  useEffect(() => {
    if (!checkoutModal || checkoutModal.status !== "PENDING") return
    const activeOrderCode = checkoutModal.orderCode

    const handleReturnFocus = () => {
      if (document.visibilityState === "hidden") return
      packagesApi
        .getPaymentStatus(activeOrderCode)
        .then((res) => {
          const normStatus = normalizePaymentStatus(res.status)
          if (normStatus === "PENDING") return
          setCheckoutModal((prev) =>
            prev && prev.orderCode === activeOrderCode ? { ...prev, status: normStatus } : prev,
          )
          if (normStatus === "PAID") {
            setStatusMessage({
              type: "success",
              text: `Chúc mừng! Đơn hàng #${activeOrderCode} đã thanh toán thành công. Lượt đăng mới đã được cộng vào số dư.`,
            })
            loadQuota()
            loadHistory(1)
            setTimeout(() => setCheckoutModal(null), 1200)
          } else if (normStatus === "CANCELLED") {
            setStatusMessage({
              type: "info",
              text: `Đơn hàng #${activeOrderCode} đã được hủy.`,
            })
            loadHistory(1)
            setTimeout(() => setCheckoutModal(null), 800)
          }
        })
        .catch(() => {})
    }

    window.addEventListener("focus", handleReturnFocus)
    document.addEventListener("visibilitychange", handleReturnFocus)
    return () => {
      window.removeEventListener("focus", handleReturnFocus)
      document.removeEventListener("visibilitychange", handleReturnFocus)
    }
  }, [checkoutModal?.orderCode, checkoutModal?.status])

  // Create checkout session with PayOS
  const handleBuyPackage = async (pkg: PublicPackageDto) => {
    try {
      setPurchasingPkgId(pkg.id)
      setStatusMessage(null)

      const returnUrl = `${window.location.origin}/#/r/packages`
      const cancelUrl = `${window.location.origin}/#/r/packages`

      const res = await packagesApi.createCheckout({
        packageId: pkg.id,
        returnUrl,
        cancelUrl,
      })

      // Open checkout modal
      setCheckoutModal({
        orderCode: res.orderCode,
        packageName: res.packageName,
        packageDescription: pkg.description,
        pricePaid: res.pricePaid,
        checkoutUrl: res.checkoutUrl,
        status: normalizePaymentStatus(res.status),
        normalPostLimit: res.normalPostLimit,
        urgentPostLimit: res.urgentPostLimit,
      })

      // Refresh history list so the new PENDING order appears
      loadHistory(1)

      // If checkoutUrl is present, also open PayOS checkout page in a new tab for seamless UX
      if (res.checkoutUrl) {
        window.open(res.checkoutUrl, "_blank", "noopener,noreferrer")
      }
    } catch (err) {
      setStatusMessage({
        type: "error",
        text: `Không thể tạo phiên thanh toán: ${getErrorMessage(err)}`,
      })
    } finally {
      setPurchasingPkgId(null)
    }
  }

  // Check payment status of an order
  const handleCheckStatus = async (orderCode: number) => {
    try {
      setCheckingStatus(true)
      const res = await packagesApi.getPaymentStatus(orderCode)
      const normStatus = normalizePaymentStatus(res.status)

      if (checkoutModal) {
        setCheckoutModal({
          ...checkoutModal,
          status: normStatus,
        })
      }

      if (normStatus === "PAID") {
        setStatusMessage({
          type: "success",
          text: `Chúc mừng! Đơn hàng #${orderCode} đã thanh toán thành công. Lượt đăng mới đã được cộng vào số dư.`,
        })
        loadQuota()
        loadHistory(historyPage.pageNumber)
        setTimeout(() => setCheckoutModal(null), 1500)
      } else if (normStatus === "CANCELLED") {
        setStatusMessage({
          type: "info",
          text: `Đơn hàng #${orderCode} đã bị hủy.`,
        })
        loadHistory(historyPage.pageNumber)
      } else if (normStatus === "PENDING") {
        setStatusMessage({
          type: "info",
          text: `Đơn hàng #${orderCode} vẫn đang chờ thanh toán. Nếu bạn đã chuyển khoản, hệ thống sẽ tự cập nhật trong ít phút.`,
        })
      } else {
        setStatusMessage({
          type: "error",
          text: `Giao dịch đơn #${orderCode} không thành công.`,
        })
        loadHistory(historyPage.pageNumber)
      }
    } catch (err) {
      setStatusMessage({
        type: "error",
        text: `Không thể kiểm tra trạng thái: ${getErrorMessage(err)}`,
      })
    } finally {
      setCheckingStatus(false)
    }
  }

  // Request cancel order confirmation
  const handleCancelOrder = (orderCode: number) => {
    setCancelOrderTarget(orderCode)
  }

  // Execute confirmed cancel order
  const executeCancelOrder = async () => {
    if (cancelOrderTarget == null) return
    const orderCode = cancelOrderTarget
    try {
      setCancellingOrder(true)
      await packagesApi.cancelPayment(orderCode)
      setCancelOrderTarget(null)
      setStatusMessage({
        type: "info",
        text: `Đã hủy đơn hàng #${orderCode} thành công.`,
      })
      if (checkoutModal) {
        setCheckoutModal({
          ...checkoutModal,
          status: "CANCELLED",
        })
      }
      loadHistory(historyPage.pageNumber)
      setTimeout(() => setCheckoutModal(null), 1000)
    } catch (err) {
      setCancelOrderTarget(null)
      setStatusMessage({
        type: "error",
        text: `Không thể hủy đơn hàng: ${getErrorMessage(err)}`,
      })
    } finally {
      setCancellingOrder(false)
    }
  }

  // Open existing order for status check / retry
  const openOrderModal = (item: TransactionHistoryItemDto) => {
    const matchedPkg = packages.find((p) => p.id === item.packageId)
    setCheckoutModal({
      orderCode: item.orderCode,
      packageName: item.packageName,
      packageDescription: matchedPkg?.description,
      pricePaid: item.pricePaid,
      status: normalizePaymentStatus(item.status),
      normalPostLimit: item.normalPostLimit,
      urgentPostLimit: item.urgentPostLimit,
    })
  }

  return (
    <RecruiterShell
      active="packages"
      title="Gói đăng tin tuyển dụng"
      intro="Mỗi tin đăng tuyển được duyệt sẽ trừ một lượt tương ứng trong số dư của bạn. Thanh toán an toàn và tức thì qua cổng PayOS (VietQR / Chuyển khoản ngân hàng)."
    >
      {/* Alert Banner */}
      {statusMessage && (
        <div
          className={`mb-6 flex items-start justify-between rounded-2xl p-4 text-sm ${
            statusMessage.type === "success"
              ? "border border-mint/30 bg-mint/10 text-[#12793a]"
              : statusMessage.type === "error"
              ? "border border-pink/30 bg-pink/10 text-[#b4235a]"
              : "border border-brand/20 bg-brand/5 text-navy"
          }`}
        >
          <div className="font-medium">{statusMessage.text}</div>
          <button
            type="button"
            onClick={() => setStatusMessage(null)}
            className="ml-3 text-xs font-bold opacity-70 hover:opacity-100"
          >
            Đóng
          </button>
        </div>
      )}

      {/* Quota Cards */}
      <div className="mb-8 grid gap-4 sm:grid-cols-2">
        <div className="rounded-[28px] bg-gradient-to-br from-brand to-[#2a63ff] p-6 text-white shadow-sm">
          <p className="text-sm font-medium text-white/80">Lượt đăng tin thường còn lại</p>
          <div className="mt-2 flex items-baseline gap-2">
            <span className="font-display text-5xl font-extrabold">
              {quota.normalPostsRemaining}
            </span>
            <span className="text-sm text-white/70">lượt</span>
          </div>
          <p className="mt-3 text-xs text-white/60">
            Dùng cho các tin tuyển dụng bán thời gian tiêu chuẩn
          </p>
        </div>

        <div className="rounded-[28px] bg-sun p-6 text-navy shadow-sm">
          <p className="text-sm font-semibold text-navy/70">Lượt đăng tin khẩn còn lại</p>
          <div className="mt-2 flex items-baseline gap-2">
            <span className="font-display text-5xl font-extrabold">
              {quota.urgentPostsRemaining}
            </span>
            <span className="text-sm text-navy/60">lượt</span>
          </div>
          <p className="mt-3 text-xs text-navy/60">
            Tin được gắn nhãn Tuyển gấp và ưu tiên hiển thị hàng đầu trang tìm việc
          </p>
        </div>
      </div>

      {/* Packages Grid */}
      <div className="mb-10">
        <div className="mb-4 flex items-center justify-between">
          <h2 className="font-display text-xl font-bold text-navy">Chọn gói đăng tin</h2>
          <span className="text-xs text-ink-soft">
            {packages.length} gói đang mở bán
          </span>
        </div>

        {loadingPackages ? (
          <div className="grid gap-4 md:grid-cols-3">
            {[1, 2, 3].map((i) => (
              <div
                key={i}
                className="h-72 animate-pulse rounded-[28px] bg-white p-6 shadow-sm"
              />
            ))}
          </div>
        ) : packages.length === 0 ? (
          <div className="rounded-[28px] bg-white p-10 text-center shadow-sm">
            <p className="text-base font-semibold text-navy">
              Hiện chưa có gói đăng tin nào đang mở bán
            </p>
            <p className="mt-1 text-sm text-ink-soft">
              Ban quản lý đang cập nhật danh mục gói dịch vụ. Vui lòng quay lại sau.
            </p>
          </div>
        ) : (
          <div className="grid gap-4 md:grid-cols-3">
            {packages.map((p, idx) => {
              const isPopular = idx === 1 || p.price >= 200000
              const isBuying = purchasingPkgId === p.id
              return (
                <div
                  key={p.id}
                  className={`flex flex-col rounded-[28px] p-6 shadow-sm transition-all hover:shadow-md ${
                    isPopular ? "bg-navy text-white" : "bg-white text-navy"
                  }`}
                >
                  {isPopular && (
                    <span className="mb-2 w-fit rounded-full bg-sun px-3 py-0.5 text-xs font-bold text-navy">
                      Phổ biến nhất
                    </span>
                  )}
                  <h3 className="font-display text-xl font-bold">{p.name}</h3>
                  <p
                    className={`mt-1 text-xs ${
                      isPopular ? "text-white/70" : "text-ink-soft"
                    }`}
                  >
                    Mã dịch vụ #{p.id}
                  </p>

                  {p.description && (
                    <p
                      className={`mt-2.5 rounded-2xl px-3.5 py-2.5 text-xs leading-relaxed ${
                        isPopular ? "bg-white/10 text-white/85" : "bg-snow text-ink-soft"
                      }`}
                    >
                      {p.description}
                    </p>
                  )}

                  <p className="mt-4 font-display text-3xl font-extrabold">
                    {p.price > 0 ? vnd(p.price) : "Miễn phí"}
                  </p>

                  <ul className="mt-5 flex-1 space-y-2 text-sm">
                    <li className="flex items-center gap-2">
                      <span className="text-brand font-bold">✓</span>
                      <span>
                        <b>{p.normalPostLimit ?? 0}</b> lượt đăng tin thường
                      </span>
                    </li>
                    <li className="flex items-center gap-2">
                      <span className="text-brand font-bold">✓</span>
                      <span>
                        {(p.urgentPostLimit ?? 0) > 0 ? (
                          <>
                            <b>{p.urgentPostLimit}</b> lượt đăng tin khẩn
                          </>
                        ) : (
                          <span
                            className={
                              isPopular ? "text-white/50" : "text-ink-soft"
                            }
                          >
                            Không bao gồm tin khẩn
                          </span>
                        )}
                      </span>
                    </li>
                    <li className="flex items-center gap-2">
                      <span className="text-brand font-bold">✓</span>
                      <span>Hạn sử dụng: Không giới hạn thời gian</span>
                    </li>
                  </ul>

                  <Button
                    variant={isPopular ? "accent" : "ghost"}
                    className="mt-6 w-full font-bold"
                    disabled={isBuying}
                    onClick={() => handleBuyPackage(p)}
                  >
                    {isBuying ? "Đang tạo thanh toán..." : "Mua gói ngay"}
                  </Button>
                </div>
              )
            })}
          </div>
        )}
      </div>

      {/* Transaction History */}
      <Card title="Lịch sử giao dịch mua gói">
        {loadingHistory ? (
          <div className="py-8 text-center text-sm text-ink-soft animate-pulse">
            Đang tải lịch sử giao dịch...
          </div>
        ) : historyPage.items.length === 0 ? (
          <div className="py-8 text-center text-sm text-ink-soft">
            Bạn chưa thực hiện giao dịch mua gói nào.
          </div>
        ) : (
          <div>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[620px] text-left text-sm">
                <thead className="text-xs uppercase tracking-wide text-ink-soft">
                  <tr className="border-b border-rule">
                    <th className="pb-3">Mã đơn</th>
                    <th className="pb-3">Gói dịch vụ</th>
                    <th className="pb-3">Quyền lợi</th>
                    <th className="pb-3">Thời gian</th>
                    <th className="pb-3 text-right">Số tiền</th>
                    <th className="pb-3 text-right">Trạng thái</th>
                    <th className="pb-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {historyPage.items.map((item) => {
                    const normStatus = normalizePaymentStatus(item.status)
                    const dateFormatted = new Date(item.purchasedAtUtc).toLocaleString(
                      "vi-VN",
                      {
                        day: "2-digit",
                        month: "2-digit",
                        year: "numeric",
                        hour: "2-digit",
                        minute: "2-digit",
                      }
                    )
                    return (
                      <tr key={item.purchaseId} className="hover:bg-snow/60">
                        <td className="py-3.5 font-mono text-xs font-semibold text-navy">
                          #{item.orderCode}
                        </td>
                        <td className="py-3.5 font-medium text-navy">
                          {item.packageName}
                        </td>
                        <td className="py-3.5 text-xs text-ink-soft">
                          {item.normalPostLimit ?? 0} thường · {item.urgentPostLimit ?? 0} khẩn
                        </td>
                        <td className="py-3.5 text-xs text-ink-soft">
                          {dateFormatted}
                        </td>
                        <td className="py-3.5 text-right font-display font-bold text-navy">
                          {vnd(item.pricePaid)}
                        </td>
                        <td className="py-3.5 text-right">
                          <Pill t={tone[normStatus] || tone.PENDING} />
                        </td>
                        <td className="py-3.5 text-right">
                          {normStatus === "PENDING" ? (
                            <button
                              type="button"
                              onClick={() => openOrderModal(item)}
                              className="text-xs font-semibold text-brand hover:underline"
                            >
                              Thanh toán / Kiểm tra
                            </button>
                          ) : (
                            <button
                              type="button"
                              onClick={() => openOrderModal(item)}
                              className="text-xs text-ink-soft hover:text-navy hover:underline"
                            >
                              Chi tiết
                            </button>
                          )}
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>

            {/* Pagination */}
            {historyPage.totalPages > 1 && (
              <div className="mt-5 flex items-center justify-between border-t border-rule pt-4 text-xs text-ink-soft">
                <span>
                  Trang {historyPage.pageNumber} / {historyPage.totalPages} ({historyPage.totalCount} giao dịch)
                </span>
                <div className="flex gap-2">
                  <Button
                    variant="ghost"
                    className="!px-3 !py-1 text-xs"
                    disabled={!historyPage.hasPreviousPage || loadingHistory}
                    onClick={() => loadHistory(historyPage.pageNumber - 1)}
                  >
                    Trước
                  </Button>
                  <Button
                    variant="ghost"
                    className="!px-3 !py-1 text-xs"
                    disabled={!historyPage.hasNextPage || loadingHistory}
                    onClick={() => loadHistory(historyPage.pageNumber + 1)}
                  >
                    Sau
                  </Button>
                </div>
              </div>
            )}
          </div>
        )}
      </Card>

      {/* PayOS Checkout & Order Details Modal */}
      {checkoutModal && (
        <Modal
          title={
            checkoutModal.status === "PENDING"
              ? "Thanh toán qua PayOS"
              : `Chi tiết đơn hàng #${checkoutModal.orderCode}`
          }
          onClose={() => setCheckoutModal(null)}
        >
          <div className="space-y-4">
            <div className="rounded-2xl bg-snow p-4">
              <div className="flex items-center justify-between">
                <span className="text-xs text-ink-soft">Mã đơn hàng:</span>
                <span className="font-mono text-sm font-bold text-navy">
                  #{checkoutModal.orderCode}
                </span>
              </div>
              <div className="mt-2 flex items-center justify-between">
                <span className="text-xs text-ink-soft">Gói đăng tin:</span>
                <span className="font-semibold text-navy">
                  {checkoutModal.packageName}
                </span>
              </div>
              {checkoutModal.packageDescription && (
                <div className="mt-2 rounded-xl bg-white p-2.5 text-xs text-ink-soft">
                  {checkoutModal.packageDescription}
                </div>
              )}
              <div className="mt-2 flex items-center justify-between">
                <span className="text-xs text-ink-soft">Số tiền thanh toán:</span>
                <span className="font-display text-2xl font-extrabold text-brand">
                  {vnd(checkoutModal.pricePaid)}
                </span>
              </div>
              <div className="mt-2 flex items-center justify-between">
                <span className="text-xs text-ink-soft">Trạng thái:</span>
                <Pill t={tone[checkoutModal.status] || tone.PENDING} />
              </div>
            </div>

            {checkoutModal.status === "PENDING" ? (
              <div className="space-y-3">
                <p className="text-xs text-ink-soft">
                  Hệ thống hỗ trợ thanh toán tự động qua <b>PayOS</b>. Bạn có thể mở cổng thanh toán để quét mã VietQR ngân hàng hoặc thanh toán bằng thẻ. Sau khi thanh toán trên app ngân hàng, bấm nút <b>"Kiểm tra kết quả"</b> bên dưới.
                </p>

                {checkoutModal.checkoutUrl && (
                  <div className="pt-1">
                    <a
                      href={checkoutModal.checkoutUrl}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="flex w-full items-center justify-center gap-2 rounded-2xl bg-brand px-4 py-3 text-center text-sm font-bold text-white shadow-sm transition hover:bg-brand/90"
                    >
                      Mở cổng thanh toán PayOS (VietQR) ↗
                    </a>
                  </div>
                )}

                <div className="flex flex-wrap items-center justify-end gap-2 pt-2">
                  <Button
                    variant="ghost"
                    disabled={cancellingOrder || checkingStatus}
                    className="text-pink hover:bg-pink/10"
                    onClick={() => handleCancelOrder(checkoutModal.orderCode)}
                  >
                    {cancellingOrder ? "Đang hủy..." : "Hủy đơn hàng này"}
                  </Button>
                  <Button
                    disabled={checkingStatus}
                    onClick={() => handleCheckStatus(checkoutModal.orderCode)}
                  >
                    {checkingStatus ? "Đang kiểm tra..." : "Kiểm tra kết quả thanh toán"}
                  </Button>
                </div>
              </div>
            ) : checkoutModal.status === "PAID" ? (
              <div className="rounded-2xl border border-mint/30 bg-mint/10 p-4 text-center text-sm text-[#12793a]">
                <p className="font-bold">Đơn hàng đã được thanh toán thành công!</p>
                <p className="mt-1 text-xs">
                  Số lượt đăng tin đã được cập nhật vào số dư tài khoản của bạn.
                </p>
                <div className="mt-4">
                  <Button onClick={() => setCheckoutModal(null)}>Đóng</Button>
                </div>
              </div>
            ) : (
              <div className="rounded-2xl bg-snow p-4 text-center text-sm text-ink-soft">
                <p>Đơn hàng này hiện ở trạng thái: <b>{tone[checkoutModal.status]?.[0] ?? checkoutModal.status}</b></p>
                <div className="mt-4">
                  <Button variant="ghost" onClick={() => setCheckoutModal(null)}>
                    Đóng
                  </Button>
                </div>
              </div>
            )}
          </div>
        </Modal>
      )}

      <ConfirmDialog
        open={cancelOrderTarget !== null}
        title="Xác nhận hủy đơn thanh toán?"
        description={
          <>
            Bạn có chắc chắn muốn hủy đơn hàng <strong>#{cancelOrderTarget}</strong>?
          </>
        }
        details="Lưu ý: Nếu bạn vừa chuyển khoản qua VietQR PayOS, vui lòng bấm 'Kiểm tra kết quả thanh toán' thay vì hủy đơn để hệ thống đồng bộ lượt đăng tin."
        confirmLabel="Xác nhận hủy đơn"
        cancelLabel="Quay lại"
        tone="danger"
        busy={cancellingOrder}
        onClose={() => setCancelOrderTarget(null)}
        onConfirm={() => void executeCancelOrder()}
      />
    </RecruiterShell>
  )
}
