import { useId, type ReactNode } from "react"
import {
  registrationLimits,
  type RegistrationDetails,
  type RegistrationErrors,
  type RegistrationField,
  type RegistrationKind,
} from "../utils/registration"
import { Field } from "./ui"

const roles = [
  { kind: "seeker", label: "Người tìm việc" },
  { kind: "recruiter", label: "Nhà tuyển dụng" },
] as const

export default function RegistrationFields({
  kind, onKindChange, values, onChange, onBlur, errors, agreeTerms, onAgreeTermsChange, googleEmail, disabled, children,
}: {
  kind: RegistrationKind
  onKindChange: (kind: RegistrationKind) => void
  values: RegistrationDetails
  onChange: (field: RegistrationField, value: string) => void
  onBlur?: (field: RegistrationField) => void
  errors: RegistrationErrors
  agreeTerms: boolean
  onAgreeTermsChange: (agree: boolean) => void
  googleEmail?: string
  disabled?: boolean
  children?: ReactNode
}) {
  const id = useId()
  const isRecruiter = kind === "recruiter"

  function inputProps(field: RegistrationField) {
    return {
      name: field,
      value: values[field],
      error: errors[field],
      maxLength: registrationLimits[field],
      onChange: (event: React.ChangeEvent<HTMLInputElement>) => onChange(field, event.target.value),
      onBlur: () => onBlur?.(field),
    }
  }

  return (
    <fieldset disabled={disabled} className="min-w-0 space-y-4">
      {googleEmail !== undefined && (
        <div className="rounded-xl bg-mist px-4 py-2.5 text-sm">
          <p className="text-xs font-medium text-ink-soft">Email Google</p>
          <p className="break-all text-ink">{googleEmail}</p>
        </div>
      )}

      <fieldset className="min-w-0" aria-describedby={errors.accountType ? `${id}-role-error` : undefined}>
        <legend className="mb-1.5 text-sm font-semibold">Loại tài khoản</legend>
        <div className="grid grid-cols-2 gap-1 rounded-xl bg-mist p-1 text-center text-sm font-semibold">
          {roles.map((role) => (
            <label key={role.kind} className="min-w-0 cursor-pointer has-disabled:cursor-not-allowed">
              <input
                type="radio"
                name={`${id}-accountType`}
                value={role.kind}
                checked={kind === role.kind}
                onChange={() => onKindChange(role.kind)}
                className="peer sr-only"
              />
              <span className="flex min-h-10 items-center justify-center rounded-lg px-2 py-2 text-ink-soft peer-checked:bg-white peer-checked:text-brand peer-checked:shadow-sm peer-focus-visible:outline-2 peer-focus-visible:outline-brand">
                {role.label}
              </span>
            </label>
          ))}
        </div>
        {errors.accountType && <p id={`${id}-role-error`} className="mt-1 text-xs text-danger">{errors.accountType}</p>}
      </fieldset>

      <Field label={isRecruiter ? "Họ tên người liên hệ *" : "Họ và tên *"} autoComplete="name" required {...inputProps("fullName")} />
      {isRecruiter && (
        <Field
          label="Tên hiển thị tuyển dụng *"
          autoComplete="organization"
          hint="Tên cá nhân hoặc đơn vị hiển thị trên tin tuyển dụng."
          required
          {...inputProps("companyName")}
        />
      )}
      {googleEmail === undefined && <Field label="Email *" type="email" autoComplete="email" required {...inputProps("email")} />}
      <Field
        label="Tên đăng nhập *"
        autoComplete="username"
        autoCapitalize="none"
        spellCheck={false}
        hint="4–30 ký tự gồm chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang."
        required
        {...inputProps("username")}
      />
      <Field
        label="Số điện thoại *"
        type="tel"
        autoComplete="tel"
        required
        {...inputProps("phoneNumber")}
      />

      {children}

      <div>
        <label className="flex cursor-pointer items-start gap-2.5 text-sm">
          <input
            type="checkbox"
            name="agreeTerms"
            required
            checked={agreeTerms}
            onChange={(event) => onAgreeTermsChange(event.target.checked)}
            aria-invalid={Boolean(errors.agreeTerms)}
            aria-describedby={errors.agreeTerms ? `${id}-terms-error` : undefined}
            className="mt-0.5 size-4 shrink-0 accent-[var(--color-brand)]"
          />
          <span>
            Tôi đồng ý với <a href="/info/terms" target="_blank" rel="noopener" className="font-medium text-brand underline underline-offset-4">Điều khoản sử dụng</a>{" "}
            và <a href="/info/privacy" target="_blank" rel="noopener" className="font-medium text-brand underline underline-offset-4">Chính sách bảo mật</a>.
          </span>
        </label>
        {errors.agreeTerms && <p id={`${id}-terms-error`} className="mt-1 text-xs text-danger">{errors.agreeTerms}</p>}
      </div>
    </fieldset>
  )
}
