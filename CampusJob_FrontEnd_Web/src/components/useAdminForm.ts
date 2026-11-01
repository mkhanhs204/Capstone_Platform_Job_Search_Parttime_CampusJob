import { useRef, useState, type FormEvent } from "react"
import { getErrorMessage } from "../api/client"
import { apiFieldErrors, type FieldErrors } from "../pages/admin/formValidation"

export default function useAdminForm<T extends object>(initial: T, validator: (form: T) => FieldErrors<T>) {
  const [values, setValues] = useState(initial)
  const [errors, setErrors] = useState<FieldErrors<T>>({})
  const [error, setError] = useState("")
  const [busy, setBusy] = useState(false)
  const touched = useRef(new Set<keyof T>())
  const pending = useRef(false)
  const fields = Object.keys(initial) as (keyof T)[]

  const change = <K extends keyof T>(field: K, value: T[K]) => {
    const next = { ...values, [field]: value }
    setValues(next)
    setError("")
    if (touched.current.has(field)) setErrors(previous => ({ ...previous, [field]: validator(next)[field] }))
    // Confirmation depends on the new password as well as its own value.
    if (field === "next" && touched.current.has("again" as keyof T))
      setErrors(previous => ({ ...previous, again: validator(next)["again" as keyof T] }))
  }
  const blur = (field: keyof T) => {
    touched.current.add(field)
    setErrors(previous => ({ ...previous, [field]: validator(values)[field] ?? previous[field] }))
  }
  const submit = async (event: FormEvent, save: (form: T) => Promise<void>, aliases: Record<string, keyof T> = {}) => {
    event.preventDefault()
    if (pending.current) return
    const nextErrors = validator(values)
    touched.current = new Set(fields)
    setErrors(nextErrors)
    setError("")
    if (Object.keys(nextErrors).length) {
      const first = fields.find(field => nextErrors[field])!
      const control = (event.currentTarget as HTMLFormElement).elements.namedItem(String(first))
      const input = control instanceof RadioNodeList ? control.item(0) : control
      if (input instanceof HTMLElement) input.focus()
      return
    }
    pending.current = true
    setBusy(true)
    try { await save(values) }
    catch (error) {
      const nextErrors = apiFieldErrors<T>(error, fields, aliases)
      setErrors(nextErrors)
      setError(Object.keys(nextErrors).length ? "Vui lòng kiểm tra các trường được đánh dấu." : getErrorMessage(error))
    } finally { pending.current = false; setBusy(false) }
  }
  return { values, errors, error, busy, change, blur, submit }
}
