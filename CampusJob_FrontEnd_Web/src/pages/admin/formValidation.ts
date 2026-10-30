import axios from "axios"

export type FieldErrors<T> = Partial<Record<keyof T, string>>

export const requiredText = (value: string, label: string, max: number, required = true) => {
  if (required && !value.trim()) return `Vui lòng nhập ${label}.`
  if (value.trim().length > max) return `${label[0].toUpperCase() + label.slice(1)} không được quá ${max} ký tự.`
  return undefined
}

export function validatePolicy(form: {
  ruleName: string; ruleScope: string; confidenceThreshold: string | number; moderationAction: string; isActive: boolean
}) {
  const errors: FieldErrors<typeof form> = {}
  const name = requiredText(form.ruleName, "tên quy tắc", 150)
  if (name) errors.ruleName = name
  if (!["JOB", "POST", "COMMENT", "REVIEW", "ALL"].includes(form.ruleScope)) errors.ruleScope = "Vui lòng chọn phạm vi hợp lệ."
  const raw = String(form.confidenceThreshold).trim()
  const threshold = Number(raw)
  if (!raw || !Number.isFinite(threshold)) errors.confidenceThreshold = "Vui lòng nhập ngưỡng tin cậy."
  else if (threshold < 0 || threshold > 100) errors.confidenceThreshold = "Ngưỡng tin cậy phải từ 0 đến 100."
  else if (Math.round(threshold * 100) / 100 !== threshold) errors.confidenceThreshold = "Chỉ nhập tối đa 2 chữ số thập phân."
  if (!["FLAG", "HIDE", "PENDING_REVIEW"].includes(form.moderationAction)) errors.moderationAction = "Vui lòng chọn hành động hợp lệ."
  if (typeof form.isActive !== "boolean") errors.isActive = "Trạng thái quy tắc không hợp lệ."
  return errors
}

export function validateBackup(form: { name: string; reason: string }) {
  const errors: FieldErrors<typeof form> = {}
  const name = requiredText(form.name, "tên bản sao lưu", 255)
  const reason = requiredText(form.reason, "lý do", 500, false)
  if (name) errors.name = name
  if (reason) errors.reason = reason
  return errors
}

export function validateRestore(form: { reason: string; confirm: string }) {
  const errors: FieldErrors<typeof form> = {}
  const reason = requiredText(form.reason, "lý do khôi phục", 500)
  if (reason) errors.reason = reason
  if (form.confirm !== "KHOI PHUC") errors.confirm = "Vui lòng nhập chính xác KHOI PHUC để xác nhận."
  return errors
}

export function validateStatus(form: { status: string; reason: string }) {
  const errors: FieldErrors<typeof form> = {}
  if (!["ACTIVE", "PENDING_VERIFICATION", "SUSPENDED", "BLOCKED", "DEACTIVATED"].includes(form.status)) errors.status = "Vui lòng chọn trạng thái hợp lệ."
  const reason = requiredText(form.reason, "lý do", 1000)
  if (reason) errors.reason = reason
  return errors
}

export function validatePasswordChange(form: { cur: string; next: string; again: string }) {
  const errors: FieldErrors<typeof form> = {}
  if (!form.cur.trim()) errors.cur = "Vui lòng nhập mật khẩu hiện tại."
  if (!form.next.trim() || form.next.length < 8 || !/\p{Nd}/u.test(form.next) || !/[^\p{L}\p{Nd}]/u.test(form.next))
    errors.next = "Mật khẩu mới cần ít nhất 8 ký tự, gồm số và ký tự đặc biệt."
  else if (form.next === form.cur) errors.next = "Mật khẩu mới phải khác mật khẩu hiện tại."
  if (!form.again) errors.again = "Vui lòng nhập lại mật khẩu mới."
  else if (form.again !== form.next) errors.again = "Mật khẩu xác nhận chưa khớp."
  return errors
}

export function validateDateRange(form: { fromDate: string; toDate: string }, today: string, reporting = true) {
  const errors: FieldErrors<typeof form> = {}
  const parse = (value: string) => {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value <= "0001-01-01" || value >= "9999-12-31") return NaN
    const time = Date.parse(value + "T00:00:00Z")
    return Number.isFinite(time) && new Date(time).toISOString().slice(0, 10) === value ? time : NaN
  }
  const from = parse(form.fromDate)
  const to = parse(form.toDate)
  if ((reporting || form.fromDate) && !Number.isFinite(from)) errors.fromDate = "Vui lòng nhập ngày bắt đầu hợp lệ."
  if ((reporting || form.toDate) && !Number.isFinite(to)) errors.toDate = "Vui lòng nhập ngày kết thúc hợp lệ."
  if (Number.isFinite(from) && Number.isFinite(to) && from > to) errors.toDate = "Ngày kết thúc phải từ ngày bắt đầu trở đi."
  if (reporting && Number.isFinite(to) && form.toDate > today) errors.toDate = "Ngày kết thúc không được ở tương lai."
  if (reporting && Number.isFinite(from) && Number.isFinite(to) && (to - from) / 86400000 >= 366)
    errors.toDate = "Khoảng thời gian không được quá 366 ngày."
  return errors
}

export function apiFieldErrors<T extends object>(error: unknown, fields: readonly (keyof T)[], aliases: Record<string, keyof T> = {}): FieldErrors<T> {
  if (!axios.isAxiosError(error)) return {}
  const data = error.response?.data
  if (!data || typeof data !== "object") return {}
  const errors: FieldErrors<T> = {}
  const map = data.errors ?? data.Errors
  if (map && typeof map === "object") {
    for (const [key, messages] of Object.entries(map)) {
      const name = key.split(".").pop()!.toLowerCase()
      const field = aliases[name] ?? fields.find(field => String(field).toLowerCase() === name)
      const message = Array.isArray(messages) ? messages.find(value => typeof value === "string") : messages
      if (field && typeof message === "string" && message.trim()) errors[field] = message
    }
  }
  const code = Number(data.code ?? data.Code)
  if (code === 1012 && fields.includes("cur" as keyof T)) errors["cur" as keyof T] = "Mật khẩu hiện tại không chính xác."
  if (code === 1013 && fields.includes("next" as keyof T)) errors["next" as keyof T] = "Mật khẩu mới phải khác mật khẩu hiện tại."
  if (code === 7501 && fields.includes("name" as keyof T)) errors["name" as keyof T] = "Tên bản sao lưu này đã được sử dụng."
  return errors
}
