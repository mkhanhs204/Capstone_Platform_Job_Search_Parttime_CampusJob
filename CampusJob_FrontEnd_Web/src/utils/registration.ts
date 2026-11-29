import axios from "axios"
import { getErrorMessage, getValidationErrors } from "../api"

export const registrationAccountTypes = { seeker: "JOBSEEKER", recruiter: "RECRUITER" } as const
export type RegistrationKind = keyof typeof registrationAccountTypes

export const registrationLimits = { fullName: 100, companyName: 255, email: 100, username: 30, phoneNumber: 20 }
export type RegistrationField = keyof typeof registrationLimits
export type RegistrationDetails = Record<RegistrationField, string>
export type RegistrationErrors = Partial<Record<RegistrationField | "accountType" | "agreeTerms" | "password" | "confirmPassword", string>>
const registrationFields = Object.keys(registrationLimits) as RegistrationField[]

export const emptyRegistrationDetails: RegistrationDetails = {
  fullName: "",
  companyName: "",
  email: "",
  username: "",
  phoneNumber: "",
}

export function suggestRegistrationUsername(email: string) {
  const prefix = email.split("@")[0].toLowerCase().replace(/[^a-z0-9_.-]/g, "")
  return prefix.length >= 4 ? prefix.slice(0, registrationLimits.username) : ""
}

export function cleanRegistrationPhone(value: string) {
  return value.replace(/[\s-]/g, "")
}

export function validateRegistrationField(field: RegistrationField, input: string, kind: RegistrationKind, google = false) {
  const value = input.trim()
  if (field === "companyName" && kind === "seeker") return undefined
  if (field === "email" && google) return undefined

  const limit = registrationLimits[field]
  if (field !== "username" && value.length > limit) return `Vui lòng nhập tối đa ${limit} ký tự.`

  switch (field) {
    case "fullName":
      if (!value) return kind === "recruiter" ? "Vui lòng nhập họ tên người liên hệ." : "Vui lòng nhập họ và tên."
      break
    case "companyName":
      if (!value) return "Vui lòng nhập tên hiển thị tuyển dụng."
      break
    case "email":
      if (!value) return "Vui lòng nhập email."
      if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value)) return "Email chưa đúng định dạng."
      break
    case "username":
      if (!value) return "Vui lòng nhập tên đăng nhập."
      if (value.length < 4 || value.length > limit) return "Tên đăng nhập phải từ 4–30 ký tự."
      if (!/^[a-zA-Z0-9_.-]+$/.test(value)) return "Chỉ dùng chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang."
      break
    case "phoneNumber": {
      const phone = cleanRegistrationPhone(value)
      if (!phone) return "Vui lòng nhập số điện thoại."
      if (!/^(0|\+84)\d{9}$/.test(phone)) return "Nhập số điện thoại Việt Nam theo dạng 0912345678 hoặc +84912345678."
      break
    }
  }
}

export function validateRegistrationDetails(values: RegistrationDetails, kind: RegistrationKind, agreeTerms: boolean, google = false) {
  const errors: RegistrationErrors = {}
  for (const field of registrationFields) {
    const error = validateRegistrationField(field, values[field], kind, google)
    if (error) errors[field] = error
  }
  if (!agreeTerms) errors.agreeTerms = "Bạn cần đồng ý với điều khoản để tiếp tục."
  return errors
}

export function getRegistrationServerErrors(error: unknown): RegistrationErrors {
  const validation = getValidationErrors(error)
  const errors: RegistrationErrors = {}
  const fields = [...registrationFields, "accountType", "agreeTerms", "password", "confirmPassword"] as const
  for (const field of fields) {
    const message = validation[field.toLowerCase()]
    if (message) errors[field] = message
  }

  if (axios.isAxiosError(error)) {
    const data = error.response?.data
    const code = Number(data?.code ?? data?.Code)
    if (code === 1007) errors.email = getErrorMessage(error)
    if (code === 1008) errors.username = getErrorMessage(error)
    if (code === 1017) errors.phoneNumber = getErrorMessage(error)
  }
  return errors
}
