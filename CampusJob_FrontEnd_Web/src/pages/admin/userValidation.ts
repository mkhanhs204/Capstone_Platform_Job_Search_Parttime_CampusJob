import axios from "axios"

export const userFieldNames = ["username", "fullName", "email", "phoneNumber", "role", "password"] as const
export type UserField = typeof userFieldNames[number]
export type UserFormValues = Record<UserField, string>
export type UserFieldErrors = Partial<Record<UserField, string>>

export function validateUserForm(form: UserFormValues, creating: boolean): UserFieldErrors {
  const errors: UserFieldErrors = {}
  const username = form.username.trim()
  const fullName = form.fullName.trim()
  const email = form.email.trim()
  const phone = form.phoneNumber.trim()

  if (!username) errors.username = "Vui lòng nhập tên đăng nhập."
  else if (username.length < 3 || username.length > 50)
    errors.username = "Tên đăng nhập phải từ 3 đến 50 ký tự."
  else if (!/^[a-zA-Z0-9_.-]+$/.test(username))
    errors.username = "Chỉ dùng chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang."

  if (!fullName) errors.fullName = "Vui lòng nhập họ và tên."
  else if (fullName.length > 100 || (fullName.match(/\p{L}/gu)?.length ?? 0) < 2)
    errors.fullName = "Họ và tên cần ít nhất 2 chữ cái và tối đa 100 ký tự."
  else if (!/^[\p{L}\p{M} .’'-]+$/u.test(fullName))
    errors.fullName = "Họ và tên chỉ gồm chữ cái, khoảng trắng, dấu chấm, nháy hoặc gạch ngang."

  if (!email) errors.email = "Vui lòng nhập email."
  else if (email.length > 100) errors.email = "Email không được quá 100 ký tự."
  else if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email))
    errors.email = "Email không đúng định dạng, ví dụ: ten@example.com."

  if (phone && !/^\+?[0-9]{9,15}$/.test(phone))
    errors.phoneNumber = "Số điện thoại phải có 9–15 chữ số, có thể bắt đầu bằng dấu +."

  if (creating) {
    if (!["MANAGER", "JOBSEEKER", "RECRUITER"].includes(form.role))
      errors.role = "Vui lòng chọn vai trò hợp lệ."
    if (!form.password.trim()) errors.password = "Vui lòng nhập mật khẩu."
    else if (form.password.length < 8 || !/\p{Nd}/u.test(form.password) || !/[^\p{L}\p{Nd}]/u.test(form.password))
      errors.password = "Mật khẩu cần ít nhất 8 ký tự, gồm số và ký tự đặc biệt."
  }

  return errors
}

// Keep field validation and uniqueness conflicts beside the relevant input.
export function getUserFieldErrors(error: unknown): UserFieldErrors {
  if (!axios.isAxiosError(error)) return {}
  const data = error.response?.data
  if (!data || typeof data !== "object") return {}
  const errors: UserFieldErrors = {}
  const code = Number(data.code ?? data.Code)
  if (code === 1007) errors.email = "Email này đã được sử dụng."
  if (code === 1008) errors.username = "Tên đăng nhập này đã được sử dụng."

  const map = data.errors ?? data.Errors
  if (map && typeof map === "object") {
    for (const [key, messages] of Object.entries(map)) {
      const field = userFieldNames.find(name => name.toLowerCase() === key.split(".").pop()?.toLowerCase())
      const message = Array.isArray(messages) ? messages.find(value => typeof value === "string") : messages
      if (field && typeof message === "string" && message.trim()) errors[field] = message
    }
  }
  return errors
}
