import { apiClient } from "./client"

// Dữ liệu gói backend trả về.
export interface ManagerPackageDto {
    id: number
    name: string
    price: number
    normalPostLimit: number | null
    urgentPostLimit: number | null
    isActive: boolean
    totalPurchases: number
}

// Dữ liệu gửi khi tạo hoặc cập nhật gói.
export interface SaveManagerPackagePayload {
    name: string
    price: number
    normalPostLimit: number | null
    urgentPostLimit: number | null
    isActive: boolean
}

const BASE_PATH = "/manager/packages"

export const managerPackagesApi = {
    // 1. Lấy danh sách gói, gồm cả đang bán và đang ẩn.
    async getPackages(): Promise<ManagerPackageDto[]> {
        const { data } = await apiClient.get<ManagerPackageDto[]>(
            BASE_PATH,
        )

        return data
    },

    // 2. Lấy chi tiết một gói.
    async getPackageDetail(id: number): Promise<ManagerPackageDto> {
        const { data } = await apiClient.get<ManagerPackageDto>(
            `${BASE_PATH}/${id}`,
        )

        return data
    },

    // 3. Tạo gói mới.
    async createPackage(
        payload: SaveManagerPackagePayload,
    ): Promise<ManagerPackageDto> {
        const { data } = await apiClient.post<ManagerPackageDto>(
            BASE_PATH,
            {
                ...payload,
                name: payload.name.trim(),
            },
        )

        return data
    },

    // 4. Cập nhật gói.
    async updatePackage(
        id: number,
        payload: SaveManagerPackagePayload,
    ): Promise<ManagerPackageDto> {
        const { data } = await apiClient.put<ManagerPackageDto>(
            `${BASE_PATH}/${id}`,
            {
                ...payload,
                name: payload.name.trim(),
            },
        )

        return data
    },

    // 5. Đặt trạng thái bán/ẩn của gói.
    async setPackageVisibility(
        id: number,
        isActive: boolean,
    ): Promise<ManagerPackageDto> {
        const { data } = await apiClient.patch<ManagerPackageDto>(
            `${BASE_PATH}/${id}/visibility`,
            { isActive },
        )

        return data
    },

    // 6. Xóa gói chưa có giao dịch mua.
    async deletePackage(id: number): Promise<void> {
        await apiClient.delete(`${BASE_PATH}/${id}`)
    },
}