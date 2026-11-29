import { useEffect, useState } from "react"
import { authApi, getErrorMessage } from "../api"
import RegistrationFields from "../components/RegistrationFields"
import { AuthLayout, Button, Field, PasswordField, linkBtn } from "../components/ui"
import {
  cleanRegistrationPhone,
  emptyRegistrationDetails,
  getRegistrationServerErrors,
  registrationAccountTypes,
  suggestRegistrationUsername,
  validateRegistrationDetails,
  validateRegistrationField,
  type RegistrationDetails,
  type RegistrationErrors,
  type RegistrationField,
  type RegistrationKind,
} from "../utils/registration"

type AccountDetails = RegistrationDetails & { password: string; confirmPassword: string }
type AccountField = RegistrationField | "password" | "confirmPassword"

const steps = ["Thông tin tài khoản", "Xác nhận email", "Hoàn tất"]

function validatePassword(password: string) {
  if (!password) return "Vui lòng nhập mật khẩu."
  if (password.length < 8 || password.length > 128 || !/\p{Nd}/u.test(password) || !/[^\p{L}\p{Nd}]/u.test(password)) {
    return "Mật khẩu cần 8–128 ký tự, gồm số và ký tự đặc biệt."
  }
}

function validateConfirmation({ password, confirmPassword }: AccountDetails) {
  if (!confirmPassword) return "Vui lòng nhập lại mật khẩu."
  if (confirmPassword !== password) return "Mật khẩu xác nhận chưa khớp."
}

export default function Register({ initial }: { initial: RegistrationKind | null }) {
  const [kind, setKind] = useState<RegistrationKind>(initial ?? "seeker")
  const [step, setStep] = useState(0)
  const [values, setValues] = useState<AccountDetails>({ ...emptyRegistrationDetails, password: "", confirmPassword: "" })
  const [errors, setErrors] = useState<RegistrationErrors>({})
  const [touched, setTouched] = useState<Partial<Record<AccountField, boolean>>>({})
  const [userModifiedUsername, setUserModifiedUsername] = useState(false)
  const [agreeTerms, setAgreeTerms] = useState(false)

  const [pending, setPending] = useState(false)
  const [serverError, setServerError] = useState("")
  const [verificationEmail, setVerificationEmail] = useState("")
  const [otp, setOtp] = useState("")
  const [otpError, setOtpError] = useState("")
  const [otpNotice, setOtpNotice] = useState("")
  const [resending, setResending] = useState(false)
  const [resendCooldown, setResendCooldown] = useState(0)

  useEffect(() => {
    if (resendCooldown <= 0) return
    const timer = window.setTimeout(() => setResendCooldown((remaining) => remaining - 1), 1000)
    return () => window.clearTimeout(timer)
  }, [resendCooldown])

  function validateField(field: AccountField, form: AccountDetails) {
    if (field === "password") return validatePassword(form.password)
    if (field === "confirmPassword") return validateConfirmation(form)
    return validateRegistrationField(field, form[field], kind)
  }

  function changeField(field: AccountField, value: string) {
    const next = { ...values, [field]: value }
    if (field === "username") setUserModifiedUsername(true)
    if (field === "email" && !userModifiedUsername) next.username = suggestRegistrationUsername(value)
    setValues(next)
    setErrors((previous) => {
      const updated = { ...previous }
      if (previous[field] || touched[field]) updated[field] = validateField(field, next)
      if (field === "email" && next.username !== values.username && (touched.username || previous.username)) {
        updated.username = validateField("username", next)
      }
      if (field === "password" && (next.confirmPassword || touched.confirmPassword || previous.confirmPassword)) {
        updated.confirmPassword = validateConfirmation(next)
      }
      return updated
    })
  }

  function blurField(field: AccountField) {
    setTouched((previous) => ({ ...previous, [field]: true }))
    setErrors((previous) => ({ ...previous, [field]: validateField(field, values) }))
  }

  function changeKind(value: RegistrationKind) {
    setKind(value)
    setErrors({})
    setTouched({})
    setServerError("")
  }

  async function submitDetails(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending) return
    setServerError("")

    const fieldErrors = validateRegistrationDetails(values, kind, agreeTerms)
    const passwordError = validatePassword(values.password)
    const confirmationError = validateConfirmation(values)
    if (passwordError) fieldErrors.password = passwordError
    if (confirmationError) fieldErrors.confirmPassword = confirmationError
    setErrors(fieldErrors)
    if (Object.keys(fieldErrors).length > 0) return

    setPending(true)
    try {
      const result = await authApi.register({
        fullName: values.fullName.trim(),
        email: values.email.trim(),
        username: values.username.trim(),
        phoneNumber: cleanRegistrationPhone(values.phoneNumber),
        accountType: registrationAccountTypes[kind],
        companyName: kind === "recruiter" ? values.companyName.trim() : undefined,
        password: values.password,
        confirmPassword: values.confirmPassword,
        agreeTerms,
      })
      setVerificationEmail(result.email)
      setResendCooldown(60)
      setStep(1)
    } catch (error) {
      const fieldErrors = getRegistrationServerErrors(error)
      setErrors(fieldErrors)
      if (Object.keys(fieldErrors).length === 0) setServerError(getErrorMessage(error))
    } finally {
      setPending(false)
    }
  }

  function editDetails() {
    setUserModifiedUsername(true)
    setOtp("")
    setOtpError("")
    setOtpNotice("")
    setServerError("")
    setStep(0)
  }

  async function verifyEmail(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending || resending) return
    if (!/^\d{6}$/.test(otp)) {
      setOtpError("Mã xác nhận gồm 6 chữ số.")
      return
    }
    setOtpError("")
    setOtpNotice("")
    setServerError("")
    setPending(true)
    try {
      await authApi.verifyEmailOtp({ email: verificationEmail, otpCode: otp })
      setValues((previous) => ({ ...previous, password: "", confirmPassword: "" }))
      setStep(2)
    } catch (error) {
      setOtpError(getErrorMessage(error))
    } finally {
      setPending(false)
    }
  }

  async function resendOtp() {
    if (pending || resending || resendCooldown > 0) return
    setResending(true)
    setOtpError("")
    setOtpNotice("")
    setServerError("")
    try {
      await authApi.resendOtp({ email: verificationEmail })
      setResendCooldown(60)
      setOtpNotice("Đã gửi mã xác nhận mới.")
    } catch (error) {
      setServerError(getErrorMessage(error))
    } finally {
      setResending(false)
    }
  }

  return (
    <AuthLayout
      left={
        <>
          <h1 className="font-display text-4xl font-bold leading-[1.1] tracking-tight sm:text-5xl">
            {kind === "seeker" ? "Tìm việc theo lịch của bạn" : "Tìm ứng viên cho ca làm của bạn"}
          </h1>
          <ol className="mt-8 border-b border-rule">
            {steps.map((title, index) => (
              <li
                key={title}
                aria-current={index === step ? "step" : undefined}
                className={`flex items-center gap-4 border-t border-rule py-4 ${index > step ? "text-ink-soft" : ""}`}
              >
                <span aria-hidden="true" className={`grid size-8 shrink-0 place-items-center rounded-full text-sm font-semibold ${index <= step ? "bg-brand text-white" : "border border-rule"}`}>
                  {index < step ? "✓" : index + 1}
                </span>
                <span className={index === step ? "font-semibold" : ""}>{title}</span>
              </li>
            ))}
          </ol>
        </>
      }
    >
      {serverError && (
        <p role="alert" className="mb-5 rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger">
          {serverError}
        </p>
      )}

      {step === 0 && (
        <form onSubmit={submitDetails} noValidate className="space-y-4">
          <h2 className="font-display text-3xl font-bold tracking-tight">Đăng ký</h2>

          <RegistrationFields
            kind={kind}
            onKindChange={changeKind}
            values={values}
            onChange={changeField}
            onBlur={blurField}
            errors={errors}
            agreeTerms={agreeTerms}
            onAgreeTermsChange={(checked) => {
              setAgreeTerms(checked)
              setErrors((previous) => ({ ...previous, agreeTerms: undefined }))
            }}
            disabled={pending}
          >
            <PasswordField
              name="password"
              label="Mật khẩu *"
              autoComplete="new-password"
              maxLength={128}
              required
              value={values.password}
              onChange={(event) => changeField("password", event.target.value)}
              onBlur={() => blurField("password")}
              error={errors.password}
              hint="8–128 ký tự, gồm số và ký tự đặc biệt."
            />
            <PasswordField
              name="confirmPassword"
              label="Xác nhận mật khẩu *"
              autoComplete="new-password"
              maxLength={128}
              required
              value={values.confirmPassword}
              onChange={(event) => changeField("confirmPassword", event.target.value)}
              onBlur={() => blurField("confirmPassword")}
              error={errors.confirmPassword}
            />
          </RegistrationFields>

          <Button type="submit" disabled={pending} className="w-full">
            {pending ? "Đang gửi…" : "Gửi mã xác nhận"}
          </Button>
          <p className="text-center text-sm text-ink-soft">
            Đã có tài khoản?{" "}
            <a href={`#/login?as=${kind}`} className="font-semibold text-brand underline underline-offset-4">
              Đăng nhập
            </a>
          </p>
        </form>
      )}

      {step === 1 && (
        <form onSubmit={verifyEmail} noValidate className="space-y-5">
          <h2 className="font-display text-3xl font-bold tracking-tight">Xác nhận email</h2>
          <p className="rounded-xl bg-sky px-4 py-3 text-sm text-ink-soft">
            Nhập mã 6 chữ số đã gửi đến <strong className="break-all text-ink">{verificationEmail}</strong>.
          </p>
          {otpNotice && <p role="status" className="text-sm text-brand">{otpNotice}</p>}
          <Field
            label="Mã xác nhận (OTP) *"
            autoComplete="one-time-code"
            inputMode="numeric"
            maxLength={6}
            required
            disabled={pending || resending}
            value={otp}
            onChange={(event) => {
              setOtp(event.target.value.replace(/\D/g, ""))
              setOtpError("")
            }}
            error={otpError}
            className="text-center tracking-[0.5em]"
          />
          <Button type="submit" disabled={pending || resending} className="w-full">
            {pending ? "Đang xác nhận…" : "Xác nhận"}
          </Button>
          <div className="flex flex-wrap items-center justify-between gap-3 text-sm">
            <button
              type="button"
              disabled={pending || resending}
              onClick={editDetails}
              className="cursor-pointer text-ink-soft underline underline-offset-4 hover:text-navy disabled:opacity-50"
            >
              Sửa thông tin đăng ký
            </button>
            <button
              type="button"
              onClick={resendOtp}
              disabled={pending || resending || resendCooldown > 0}
              className="cursor-pointer font-semibold text-brand underline underline-offset-4 disabled:opacity-50"
            >
              {resending ? "Đang gửi…" : resendCooldown > 0 ? `Gửi lại mã (${resendCooldown}s)` : "Gửi lại mã"}
            </button>
          </div>
        </form>
      )}

      {step === 2 && (
        <div className="space-y-4">
          <h2 className="font-display text-3xl font-bold tracking-tight">Đăng ký thành công</h2>
          <p className="text-ink-soft">
            Tài khoản <strong className="text-ink">@{values.username.trim()}</strong> đã được kích hoạt.
          </p>
          <div className="flex flex-wrap gap-3 pt-2">
            <a href={kind === "recruiter" ? "#/login?next=r" : "#/login?next=schedule"} className={linkBtn("primary")}>
              Đăng nhập
            </a>
            <a href="#/home" className={linkBtn("ghost")}>Về trang chủ</a>
          </div>
        </div>
      )}
    </AuthLayout>
  )
}
