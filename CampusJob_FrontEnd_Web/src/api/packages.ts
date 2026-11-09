import { apiClient } from "./client"

export type PaymentOrderStatus = "PENDING" | "PAID" | "CANCELLED" | "FAILED"

export interface PublicPackageDto {
  id: number
  name: string
  description?: string | null
  price: number
  normalPostLimit: number | null
  urgentPostLimit: number | null
}

export interface RecruiterQuotaDto {
  recruiterId: string
  normalPostsRemaining: number
  urgentPostsRemaining: number
}

export interface PurchasePackageResponseDto {
  purchaseId: number
  recruiterId: string
  packageId: number
  packageName: string
  orderCode: number
  pricePaid: number
  status: PaymentOrderStatus | string
  checkoutUrl: string
  qrCode: string
  purchasedAtUtc: string
  normalPostLimit: number | null
  urgentPostLimit: number | null
}

export interface PaymentStatusDto {
  purchaseId: number
  orderCode: number
  status: PaymentOrderStatus | string
  pricePaid: number
  purchasedAtUtc: string
  packageId: number
  packageName: string
}

export interface TransactionHistoryItemDto {
  purchaseId: number
  orderCode: number
  recruiterId: string
  packageId: number
  packageName: string
  pricePaid: number
  status: PaymentOrderStatus | string
  normalPostLimit: number | null
  urgentPostLimit: number | null
  purchasedAtUtc: string
}

export interface TransactionHistoryPageDto {
  items: TransactionHistoryItemDto[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export function normalizePaymentStatus(raw?: string | null): PaymentOrderStatus {
  const norm = (raw || "").trim().toUpperCase()
  if (norm === "PAID" || norm === "CANCELLED" || norm === "FAILED" || norm === "PENDING") {
    return norm
  }
  return "PENDING"
}

export const packagesApi = {
  /**
   * Danh sách gói đăng tin đang mở bán (công khai / Nhà tuyển dụng)
   */
  async getActivePackages(): Promise<PublicPackageDto[]> {
    const { data } = await apiClient.get<PublicPackageDto[]>("/Packages")
    return data
  },

  /**
   * Chi tiết một gói đăng tin đang mở bán
   */
  async getActivePackageDetail(id: number): Promise<PublicPackageDto> {
    const { data } = await apiClient.get<PublicPackageDto>(`/Packages/${id}`)
    return data
  },

  /**
   * Số lượt đăng tin còn lại của Nhà tuyển dụng hiện tại
   */
  async getMyQuota(): Promise<RecruiterQuotaDto> {
    const { data } = await apiClient.get<RecruiterQuotaDto>("/Recruiters/me/quota")
    return data
  },

  /**
   * Tạo phiên thanh toán mua gói đăng tin qua PayOS
   */
  async createCheckout(payload: {
    packageId: number
    returnUrl?: string
    cancelUrl?: string
  }): Promise<PurchasePackageResponseDto> {
    const { data } = await apiClient.post<PurchasePackageResponseDto>("/Payments/create-checkout", payload)
    return data
  },

  /**
   * Kiểm tra trạng thái đơn hàng thanh toán theo orderCode
   */
  async getPaymentStatus(orderCode: number): Promise<PaymentStatusDto> {
    const { data } = await apiClient.get<PaymentStatusDto>(`/Payments/${orderCode}/status`)
    return data
  },

  /**
   * Hủy đơn hàng thanh toán đang ở trạng thái PENDING
   */
  async cancelPayment(orderCode: number): Promise<{ success: boolean; message: string }> {
    const { data } = await apiClient.post<{ success: boolean; message: string }>(`/Payments/${orderCode}/cancel`)
    return data
  },

  /**
   * Lịch sử giao dịch mua gói của Nhà tuyển dụng hiện tại
   */
  async getTransactionHistory(params: {
    status?: PaymentOrderStatus
    pageNumber?: number
    pageSize?: number
  } = {}): Promise<TransactionHistoryPageDto> {
    const query: Record<string, string | number> = {
      pageNumber: params.pageNumber ?? 1,
      pageSize: params.pageSize ?? 10,
    }
    if (params.status) query.status = params.status
    const { data } = await apiClient.get<TransactionHistoryPageDto>("/Payments/history", { params: query })
    return data
  },
}

