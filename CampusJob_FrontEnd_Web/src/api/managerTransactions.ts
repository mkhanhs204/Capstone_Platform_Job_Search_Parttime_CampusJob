import { apiClient } from "./client"
import type { PaginatedResult } from "./savedJobs"

export type PaymentStatus = "PENDING" | "PAID" | "FAILED" | "CANCELLED"

export interface TransactionSummaryDto {
  totalRevenue: number
  paidCount: number
  pendingCount: number
  cancelledCount: number
  totalCount: number
}

export interface ManagerTransactionItemDto {
  purchaseId: number
  orderCode: number
  recruiterId: string
  companyName: string
  packageId: number
  packageName: string
  pricePaid: number
  status: PaymentStatus | string
  normalPostLimit: number | null
  urgentPostLimit: number | null
  purchasedAtUtc: string
}

export interface ManagerTransactionsResultDto {
  summary: TransactionSummaryDto
  transactions: PaginatedResult<ManagerTransactionItemDto>
}

export interface PackagePurchaseDetailDto {
  id: number
  recruiterId: string
  packageId: number
  packageName: string
  orderCode: number
  status: string
  pricePaid: number
  purchasedAtUtc: string
  normalPostLimit: number | null
  urgentPostLimit: number | null
}

export interface GetManagerTransactionsParams {
  search?: string
  recruiterId?: string
  status?: PaymentStatus | ""
  fromDateUtc?: string
  toDateUtc?: string
  pageNumber?: number
  pageSize?: number
}

const BASE_PATH = "/manager/transactions"

export const managerTransactionsApi = {
  async getTransactions(params?: GetManagerTransactionsParams): Promise<ManagerTransactionsResultDto> {
    const query = new URLSearchParams()
    if (params?.search?.trim()) query.append("search", params.search.trim())
    if (params?.recruiterId?.trim()) query.append("recruiterId", params.recruiterId.trim())
    if (params?.status) query.append("status", params.status)
    if (params?.fromDateUtc) query.append("fromDateUtc", params.fromDateUtc)
    if (params?.toDateUtc) query.append("toDateUtc", params.toDateUtc)
    if (params?.pageNumber) query.append("pageNumber", String(params.pageNumber))
    if (params?.pageSize) query.append("pageSize", String(params.pageSize))

    const qs = query.toString()
    const url = qs ? `${BASE_PATH}?${qs}` : BASE_PATH
    const { data } = await apiClient.get<ManagerTransactionsResultDto>(url)
    return data
  },

  async getTransactionDetail(id: number): Promise<PackagePurchaseDetailDto> {
    const { data } = await apiClient.get<PackagePurchaseDetailDto>(`${BASE_PATH}/${id}`)
    return data
  },

  async exportCsv(params?: Omit<GetManagerTransactionsParams, "pageNumber" | "pageSize">): Promise<Blob> {
    const query = new URLSearchParams()
    if (params?.search?.trim()) query.append("search", params.search.trim())
    if (params?.recruiterId?.trim()) query.append("recruiterId", params.recruiterId.trim())
    if (params?.status) query.append("status", params.status)
    if (params?.fromDateUtc) query.append("fromDateUtc", params.fromDateUtc)
    if (params?.toDateUtc) query.append("toDateUtc", params.toDateUtc)

    const qs = query.toString()
    const url = `${BASE_PATH}/export-csv${qs ? `?${qs}` : ""}`
    const response = await apiClient.get(url, { responseType: "blob" })
    return response.data
  },
}
