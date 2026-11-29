import { useCallback, useEffect, useRef, useState } from "react"
import { authApi, getErrorMessage, type AuthTokensResultDto, type GoogleSignInResult } from "../api"
import { loadGoogleIdentity } from "../api/googleIdentity"
import {
  cleanRegistrationPhone,
  emptyRegistrationDetails,
  getRegistrationServerErrors,
  registrationAccountTypes,
  suggestRegistrationUsername,
  validateRegistrationDetails,
  type RegistrationErrors,
  type RegistrationKind,
} from "../utils/registration"
import RegistrationFields from "./RegistrationFields"
import { Button, Field, PasswordField } from "./ui"

type Continuation = Exclude<GoogleSignInResult, { status: "AUTHENTICATED" }>

export default function GoogleSignIn({
  onSuccess, onContinuationChange, disabled = false, clientType = "WEB", initialKind = "seeker", showDivider = false,
}: {
  onSuccess: (session: AuthTokensResultDto) => void
  onContinuationChange?: (active: boolean) => void
  disabled?: boolean
  clientType?: "WEB" | "MOBILE"
  initialKind?: RegistrationKind
  showDivider?: boolean
}) {
  const button = useRef<HTMLDivElement>(null)
  const heading = useRef<HTMLHeadingElement>(null)
  const props = useRef({ onSuccess, onContinuationChange, initialKind, disabled })
  props.current = { onSuccess, onContinuationChange, initialKind, disabled }
  const requestInFlight = useRef(false)
  const [cycle, setCycle] = useState(0)
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")
  const [continuation, setContinuation] = useState<Continuation | null>(null)
  const [kind, setKind] = useState(initialKind)
  const [details, setDetails] = useState(emptyRegistrationDetails)
  const [registrationErrors, setRegistrationErrors] = useState<RegistrationErrors>({})
  const [password, setPassword] = useState("")
  const [agreeTerms, setAgreeTerms] = useState(false)
  const [otp, setOtp] = useState("")
  const [notice, setNotice] = useState("")
  const [resendCooldown, setResendCooldown] = useState(0)

  useEffect(() => {
    if (resendCooldown <= 0) return
    const timer = window.setInterval(() => {
      setResendCooldown((prev) => (prev <= 1 ? 0 : prev - 1))
    }, 1000)
    return () => window.clearInterval(timer)
  }, [resendCooldown])

  const continuationStatus = continuation?.status
  useEffect(() => {
    if (continuationStatus) heading.current?.focus()
  }, [continuationStatus])

  const accept = useCallback((result: GoogleSignInResult) => {
    if (result.status === "AUTHENTICATED") {
      props.current.onSuccess(result.session)
      return
    }
    button.current?.replaceChildren()
    setContinuation(result)
    if (result.status === "REGISTER_REQUIRED") {
      setKind(props.current.initialKind)
      setDetails({
        ...emptyRegistrationDetails,
        fullName: result.fullName ?? "",
        username: suggestRegistrationUsername(result.email),
      })
    }
    if (result.status === "VERIFY_EMAIL") {
      setResendCooldown(60)
    }
  }, [])

  useEffect(() => {
    let active = true
    let challengeUsed = false
    let google: Awaited<ReturnType<typeof loadGoogleIdentity>> | undefined
    const abort = new AbortController()
    let expires: ReturnType<typeof setTimeout> | undefined
    setLoading(true)
    setError("")
    async function prepare() {
      try {
        google = await loadGoogleIdentity()
        if (!active) return
        const challenge = await authApi.googleChallenge(abort.signal)
        if (!active || !button.current) return
        google.initialize({
          client_id: challenge.clientId,
          nonce: challenge.nonce,
          auto_select: false,
          ux_mode: "popup",
          context: "signin",
          callback: async ({ credential }) => {
            if (!active || challengeUsed || props.current.disabled || requestInFlight.current) return
            challengeUsed = true
            requestInFlight.current = true
            props.current.onContinuationChange?.(true)
            setBusy(true)
            setError("")
            setNotice("")
            if (expires) clearTimeout(expires)
            google?.cancel?.()
            try {
              const result = await authApi.googleLogin(credential, clientType)
              if (active) accept(result)
            } catch (err) {
              if (active) {
                props.current.onContinuationChange?.(false)
                button.current?.replaceChildren()
                setError(getErrorMessage(err))
              }
            } finally {
              requestInFlight.current = false
              if (active) setBusy(false)
            }
          },
        })
        button.current.replaceChildren()
        google.renderButton(button.current, {
          theme: "outline",
          size: "medium",
          text: "signin_with",
          shape: "pill",
          width: Math.min(button.current.clientWidth || 280, 280),
          locale: "vi",
          logo_alignment: "left",
        })

        google.prompt()

        expires = setTimeout(() => {
          challengeUsed = true
          google?.cancel?.()
          button.current?.replaceChildren()
          setError("Phiên chọn tài khoản Google đã hết hạn. Vui lòng thử lại.")
        }, Math.max(0, Date.parse(challenge.expiresAtUtc) - Date.now()))
      } catch (err) {
        if (active) setError(getErrorMessage(err))
      } finally {
        if (active) setLoading(false)
      }
    }
    void prepare()
    return () => {
      active = false
      abort.abort()
      if (expires) clearTimeout(expires)
      google?.cancel?.()
    }
  }, [accept, clientType, cycle])

  function restart() {
    setContinuation(null)
    props.current.onContinuationChange?.(false)
    setDetails(emptyRegistrationDetails)
    setRegistrationErrors({})
    setError("")
    setPassword("")
    setAgreeTerms(false)
    setOtp("")
    setNotice("")
    setResendCooldown(0)
    setCycle(value => value + 1)
  }

  async function complete(event: React.FormEvent) {
    event.preventDefault()
    if (!continuation || disabled || requestInFlight.current) return
    setError("")
    if (continuation.status === "REGISTER_REQUIRED") {
      const errors = validateRegistrationDetails(details, kind, agreeTerms, true)
      setRegistrationErrors(errors)
      if (Object.keys(errors).length > 0) return
    }

    requestInFlight.current = true
    setBusy(true)
    try {
      if (continuation.status === "VERIFY_EMAIL") {
        await authApi.verifyEmailOtp({ email: continuation.email, otpCode: otp.trim() })
        restart()
        setNotice("Email đã được xác nhận. Chọn lại tài khoản Google để đăng nhập.")
      } else {
        const registration = {
          fullName: details.fullName.trim(),
          username: details.username.trim(),
          phoneNumber: cleanRegistrationPhone(details.phoneNumber),
          accountType: registrationAccountTypes[kind],
          companyName: kind === "recruiter" ? details.companyName.trim() : undefined,
          agreeTerms,
        }
        accept(await authApi.completeGoogleLogin({
          ticket: continuation.ticket,
          clientType,
          ...(continuation.status === "REGISTER_REQUIRED" ? registration : { password }),
        }))
        setPassword("")
      }
    } catch (err) {
      const { email, ...errors } = continuation.status === "REGISTER_REQUIRED" ? getRegistrationServerErrors(err) : {}
      setRegistrationErrors(errors)
      setError(email ?? (Object.keys(errors).length ? "" : getErrorMessage(err)))
    } finally {
      requestInFlight.current = false
      setBusy(false)
    }
  }

  async function resendOtp() {
    if (continuation?.status !== "VERIFY_EMAIL" || disabled || requestInFlight.current || resendCooldown > 0) return
    requestInFlight.current = true
    setBusy(true)
    setError("")
    try {
      await authApi.resendOtp({ email: continuation.email })
      setResendCooldown(60)
      setNotice("Đã gửi lại mã xác nhận đến email của bạn.")
    } catch (err) { setError(getErrorMessage(err)) }
    finally {
      requestInFlight.current = false
      setBusy(false)
    }
  }

  return (
    <section className={continuation ? "space-y-4" : "mt-5 space-y-4"} aria-label="Đăng nhập bằng Google" aria-busy={loading || busy}>
      {showDivider && !continuation && !busy && (
        <div className="flex items-center gap-3 text-xs uppercase tracking-widest text-ink-soft"><span className="h-px flex-1 bg-rule" />hoặc<span className="h-px flex-1 bg-rule" /></div>
      )}
      {notice && <p role="status" className="rounded-2xl bg-sky px-4 py-3 text-sm">{notice}</p>}
      {error && <p role="alert" className="rounded-2xl border border-danger/40 px-4 py-3 text-sm text-danger">{error}</p>}

      {!continuation && (
        <div ref={button} className={`flex justify-center ${busy || disabled ? "pointer-events-none opacity-50" : ""}`} inert={busy || disabled} />
      )}

      {loading && <p role="status" className="text-center text-sm text-ink-soft">Đang chuẩn bị đăng nhập Google…</p>}
      {busy && <p role="status" className="text-center text-sm text-ink-soft">Đang xác thực…</p>}
      {continuation && (
        <form onSubmit={complete} noValidate={continuation.status === "REGISTER_REQUIRED"} className="space-y-4">
          <h2 ref={heading} tabIndex={-1} className="font-display text-2xl font-bold tracking-tight focus:outline-none sm:text-3xl">
            {continuation.status === "REGISTER_REQUIRED" ? "Hoàn tất đăng ký bằng Google" : continuation.status === "LINK_REQUIRED" ? "Liên kết tài khoản" : "Xác nhận email"}
          </h2>
          {continuation.status === "REGISTER_REQUIRED" ? (
            <RegistrationFields
              kind={kind}
              onKindChange={(value) => {
                setKind(value)
                setRegistrationErrors((previous) => ({ ...previous, accountType: undefined, companyName: undefined, fullName: undefined }))
              }}
              values={details}
              onChange={(field, value) => {
                setDetails((previous) => ({ ...previous, [field]: value }))
                setRegistrationErrors((previous) => ({ ...previous, [field]: undefined }))
              }}
              errors={registrationErrors}
              agreeTerms={agreeTerms}
              onAgreeTermsChange={(checked) => {
                setAgreeTerms(checked)
                setRegistrationErrors((previous) => ({ ...previous, agreeTerms: undefined }))
              }}
              googleEmail={continuation.email}
              disabled={busy || disabled}
            />
          ) : <p className="break-all text-sm text-ink-soft">{continuation.email}</p>}
          {continuation.status === "LINK_REQUIRED" && <>
            <p className="text-sm text-ink-soft">Email này đã có tài khoản CampusJob. Nhập mật khẩu tài khoản để xác nhận liên kết với Google.</p>
            <PasswordField label="Mật khẩu CampusJob" required disabled={busy || disabled} autoComplete="current-password" value={password} onChange={event => setPassword(event.target.value)} />
            <a href="#/forgot" className="text-sm text-brand underline">Quên mật khẩu?</a>
          </>}
          {continuation.status === "VERIFY_EMAIL" && <>
            <p className="text-sm text-ink-soft">Nhập mã OTP gửi đến email để kích hoạt tài khoản.</p>
            <Field label="Mã xác nhận" required disabled={busy || disabled} autoComplete="one-time-code" inputMode="numeric" pattern="[0-9]{6}" maxLength={6} value={otp} onChange={event => setOtp(event.target.value.replace(/\D/g, ""))} />
            <button type="button" disabled={busy || disabled || resendCooldown > 0} onClick={resendOtp} className="text-sm text-brand underline disabled:opacity-50">
              {resendCooldown > 0 ? `Gửi lại mã OTP (${resendCooldown}s)` : "Gửi lại mã OTP"}
            </button>
          </>}
          <Button type="submit" disabled={busy || disabled} className="w-full">{continuation.status === "REGISTER_REQUIRED" ? "Tạo tài khoản" : continuation.status === "LINK_REQUIRED" ? "Liên kết và đăng nhập" : "Xác nhận email"}</Button>
        </form>
      )}
      {(error || continuation) && (
        <button type="button" disabled={busy || disabled} onClick={restart} className="text-sm text-brand underline disabled:opacity-50">
          {continuation && showDivider ? "Quay lại đăng nhập" : "Chọn lại tài khoản Google"}
        </button>
      )}
    </section>
  )
}
