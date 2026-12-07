import { useEffect } from "react"

/**
 * Shared helpers for Recruiter job posting & candidate lifecycle pages.
 */

export function useAutoDismiss(message: string, clear: () => void, delayMs = 4500) {
  useEffect(() => {
    if (!message) return
    const timer = window.setTimeout(clear, delayMs)
    return () => window.clearTimeout(timer)
  }, [message, delayMs])
}

export function formatAiMatchPercentage(percentage: number): string {
  return `${percentage.toLocaleString("vi-VN", { maximumFractionDigits: 2 })}%`
}

export function formatJobSalary(
  salary?: number | null,
  salaryType?: string | unknown,
  isProject?: boolean
): string {
  if (!salary) return "Thỏa thuận"
  const st = String(salaryType ?? "").toUpperCase()
  const unit =
    st === "PROJECT" ||
    st === "4" ||
    (isProject && (st === "DAILY" || st === "2" || st === "SHIFT" || st === "1"))
      ? "VNĐ/dự án"
      : st === "SHIFT" || st === "1"
      ? "VNĐ/ca"
      : st === "DAILY" || st === "2"
      ? "VNĐ/ngày"
      : st === "MONTHLY" || st === "3"
      ? "VNĐ/tháng"
      : "VNĐ/giờ"
  return `${Number(salary).toLocaleString("vi-VN")} ${unit}`
}

export function getJobActionPermissions(params: {
  normStatus: string
  isExpired: boolean
  isChangesRequested: boolean
  isMgrPending: boolean
  isMgrRejected: boolean
  isAiScanning: boolean
  isAiRejected?: boolean
}) {
  const {
    normStatus,
    isExpired,
    isChangesRequested,
    isMgrPending,
    isMgrRejected,
    isAiScanning,
    isAiRejected = false,
  } = params
  const canToggleVisibility =
    normStatus === "Open" &&
    !isExpired &&
    !isChangesRequested &&
    !isMgrPending &&
    !isMgrRejected &&
    !isAiScanning &&
    !isAiRejected
  const canCloseJob =
    normStatus === "Open" &&
    !isExpired &&
    !isChangesRequested &&
    !isMgrPending &&
    !isMgrRejected &&
    !isAiScanning &&
    !isAiRejected
  return {
    canToggleVisibility,
    canCloseJob,
  }
}

export function getStarRatingLabel(rating: number): string {
  if (rating >= 5) return "Xuất sắc"
  if (rating === 4) return "Tốt"
  if (rating === 3) return "Đạt yêu cầu"
  if (rating === 2) return "Cần cải thiện"
  return "Không hài lòng"
}

export function validateCriterionInput(params: {
  name: string
  value: string
  existingNames: string[]
  maxCount?: number
  editingIndex?: number | null
}): string | null {
  const maxCount = params.maxCount ?? 5
  const trimmedName = params.name.trim()
  const trimmedValue = params.value.trim()

  if (params.editingIndex === null && params.existingNames.length >= maxCount) {
    return `Mỗi tin tuyển dụng chỉ tối đa ${maxCount} tiêu chí sàng lọc AI.`
  }
  if (!trimmedName || !trimmedValue) {
    return "Vui lòng nhập đầy đủ Tên tiêu chí và Mô tả yêu cầu cụ thể."
  }
  if (trimmedName.length < 2) {
    return "Tên tiêu chí cần ít nhất 2 ký tự."
  }
  if (trimmedName.length > 150) {
    return "Tên tiêu chí tối đa 150 ký tự."
  }
  if (trimmedValue.length < 2) {
    return "Mô tả yêu cầu cụ thể cần ít nhất 2 ký tự."
  }
  if (trimmedValue.length > 500) {
    return "Mô tả yêu cầu cụ thể tối đa 500 ký tự."
  }
  const lowerName = trimmedName.toLowerCase()
  const duplicate = params.existingNames.some(
    (n, idx) => idx !== params.editingIndex && n.trim().toLowerCase() === lowerName
  )
  if (duplicate) {
    return `Tiêu chí "${trimmedName}" đã tồn tại trong danh sách.`
  }
  return null
}
