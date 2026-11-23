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
    description?: string | null
}

// Dữ liệu gửi khi tạo hoặc cập nhật gói.
export interface SaveManagerPackagePayload {
    name: string
    price: number
    normalPostLimit: number | null
    urgentPostLimit: number | null
    isActive: boolean
    description?: string | null
}

const BASE_PATH = "/manager/packages"
const DESC_STORAGE_KEY = "cjs_package_descriptions_v1"

function getSavedDescriptions(): Record<number, string> {
    try {
        const raw = localStorage.getItem(DESC_STORAGE_KEY)
        if (!raw) return {}
        const parsed = JSON.parse(raw)
        return parsed && typeof parsed === "object" ? parsed : {}
    } catch {
        return {}
    }
}

function setSavedDescription(id: number, description?: string | null): void {
    try {
        const map = getSavedDescriptions()
        const trimmed = description?.trim()
        if (trimmed) {
            map[id] = trimmed
        } else {
            delete map[id]
        }
        localStorage.setItem(DESC_STORAGE_KEY, JSON.stringify(map))
    } catch {
        // ignore storage quota errors
    }
}

function removeSavedDescription(id: number): void {
    try {
        const map = getSavedDescriptions()
        delete map[id]
        localStorage.setItem(DESC_STORAGE_KEY, JSON.stringify(map))
    } catch {
        // ignore
    }
}

function enrichWithDescription(dto: ManagerPackageDto): ManagerPackageDto {
    if (dto.description && dto.description.trim()) {
        setSavedDescription(dto.id, dto.description)
        return dto
    }
    const map = getSavedDescriptions()
    return {
        ...dto,
        description: map[dto.id] ?? dto.description ?? null,
    }
}

export const managerPackagesApi = {
    // 1. Lấy danh sách gói, gồm cả đang bán và đang ẩn.
    async getPackages(): Promise<ManagerPackageDto[]> {
        const { data } = await apiClient.get<ManagerPackageDto[]>(
            BASE_PATH,
        )

        return Array.isArray(data) ? data.map(enrichWithDescription) : []
    },

    // 2. Lấy chi tiết một gói.
    async getPackageDetail(id: number): Promise<ManagerPackageDto> {
        const { data } = await apiClient.get<ManagerPackageDto>(
            `${BASE_PATH}/${id}`,
        )

        return enrichWithDescription(data)
    },

    // 3. Tạo gói mới.
    async createPackage(
        payload: SaveManagerPackagePayload,
    ): Promise<ManagerPackageDto> {
        const cleanDesc = payload.description?.trim() || null
        const { data } = await apiClient.post<ManagerPackageDto>(
            BASE_PATH,
            {
                ...payload,
                name: payload.name.trim(),
                description: cleanDesc,
            },
        )

        setSavedDescription(data.id, cleanDesc)
        return enrichWithDescription({ ...data, description: cleanDesc })
    },

    // 4. Cập nhật gói.
    async updatePackage(
        id: number,
        payload: SaveManagerPackagePayload,
    ): Promise<ManagerPackageDto> {
        const cleanDesc = payload.description?.trim() || null
        const { data } = await apiClient.put<ManagerPackageDto>(
            `${BASE_PATH}/${id}`,
            {
                ...payload,
                name: payload.name.trim(),
                description: cleanDesc,
            },
        )

        setSavedDescription(id, cleanDesc)
        return enrichWithDescription({ ...data, description: cleanDesc })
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

        return enrichWithDescription(data)
    },

    // 6. Xóa gói chưa có giao dịch mua.
    async deletePackage(id: number): Promise<void> {
        await apiClient.delete(`${BASE_PATH}/${id}`)
        removeSavedDescription(id)
    },
}
