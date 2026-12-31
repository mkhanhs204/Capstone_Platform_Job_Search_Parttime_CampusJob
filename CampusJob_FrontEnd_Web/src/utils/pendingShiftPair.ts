/**
 * Cặp ca đang chờ ứng tuyển ca 2. Chỉ giữ trong phiên trình duyệt và không bao giờ giữ tọa độ.
 */
export interface PendingShiftPair {
  userId: string
  primaryApplicationId: number
  primaryTitle: string
  /** Giờ vào và hết ca 1 (HH:mm), để tóm tắt cả hai ca. */
  primaryStart?: string | null
  primaryEnd?: string | null
  secondJobId: number
  secondShiftRef: string
  restMinutes: number
  primaryLeaveAtLocal: string | null
  secondaryLeaveAtLocal: string | null
  savedAt: number
  /** Có khi đã ứng tuyển ca 2 nhưng ghép chưa được, để thử lại. */
  secondaryApplicationId?: number
}

export const PENDING_PAIR_KEY = "cjs:pending-shift-pair"
export const PENDING_PAIR_MAX_AGE_MS = 2 * 60 * 60 * 1000

export function savePendingShiftPair(pair: PendingShiftPair): void {
  // Chép từng trường để không trường lạ nào (nhất là tọa độ) lọt vào bộ nhớ trình duyệt.
  const record: PendingShiftPair = {
    userId: pair.userId,
    primaryApplicationId: pair.primaryApplicationId,
    primaryTitle: pair.primaryTitle,
    ...(pair.primaryStart && { primaryStart: pair.primaryStart }),
    ...(pair.primaryEnd && { primaryEnd: pair.primaryEnd }),
    secondJobId: pair.secondJobId,
    secondShiftRef: pair.secondShiftRef,
    restMinutes: pair.restMinutes,
    primaryLeaveAtLocal: pair.primaryLeaveAtLocal,
    secondaryLeaveAtLocal: pair.secondaryLeaveAtLocal,
    savedAt: pair.savedAt,
    ...(pair.secondaryApplicationId && { secondaryApplicationId: pair.secondaryApplicationId }),
  }
  try {
    sessionStorage.setItem(PENDING_PAIR_KEY, JSON.stringify(record))
  } catch {
    // Trình duyệt chặn lưu trữ thì chỉ mất việc ghép cặp, không ảnh hưởng ứng tuyển.
  }
}

export function clearPendingShiftPair(): void {
  try {
    sessionStorage.removeItem(PENDING_PAIR_KEY)
  } catch {
    // Không có gì để dọn.
  }
}

/** Của tài khoản khác, quá hạn hoặc hỏng thì bỏ luôn. */
export function readPendingShiftPair(userId: string | undefined, now = Date.now()): PendingShiftPair | null {
  if (!userId) return null
  try {
    const raw = sessionStorage.getItem(PENDING_PAIR_KEY)
    if (!raw) return null
    const pair = JSON.parse(raw) as PendingShiftPair
    if (pair?.userId === userId && now - pair.savedAt <= PENDING_PAIR_MAX_AGE_MS && pair.secondJobId > 0) return pair
  } catch {
    // Dữ liệu hỏng: xử lý như không có.
  }
  clearPendingShiftPair()
  return null
}

/** Mã ca trên bản đồ là "slot:N" hoặc "recurring:N". */
export function shiftIdFromRef(shiftRef: string): number {
  return Number(shiftRef.split(":")[1])
}

export function matchesShiftRef(
  application: { jobTimeSlotId?: number | null; jobRecurringShiftId?: number | null },
  shiftRef: string,
): boolean {
  const id = shiftIdFromRef(shiftRef)
  return shiftRef.startsWith("recurring:") ? application.jobRecurringShiftId === id : application.jobTimeSlotId === id
}
