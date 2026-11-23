import { useEffect, useRef, useState } from "react"
import { authApi, getErrorMessage, type AuthTokensResultDto, type GoogleSignInResult } from "../api"
import { loadGoogleIdentity } from "../api/googleIdentity"
import { Button, Field, PasswordField } from "./ui"

type Continuation = Exclude<GoogleSignInResult, { status: "AUTHENTICATED" }>

export default function GoogleSignIn({ onSuccess, disabled = false, clientType = "WEB" }: {
  onSuccess: (session: AuthTokensResultDto) => void
  disabled?: boolean
  clientType?: "WEB" | "MOBILE"
}) {
  const button = useRef<HTMLDivElement>(null)
  const success = useRef(onSuccess)
  success.current = onSuccess
  const requestInFlight = useRef(false)
  const [cycle, setCycle] = useState(0)
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")
  const [continuation, setContinuation] = useState<Continuation | null>(null)
  const [fullName, setFullName] = useState("")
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

  function accept(result: GoogleSignInResult) {
    if (result.status === "AUTHENTICATED") {
      success.current(result.session)
      return
    }
    button.current?.replaceChildren()
    setContinuation(result)
    setFullName(result.status === "REGISTER_REQUIRED" ? result.fullName || "" : "")
    if (result.status === "VERIFY_EMAIL") {
      setResendCooldown(60)
    }
  }

  useEffect(() => {
    let active = true
    const abort = new AbortController()
    let expires: ReturnType<typeof setTimeout> | undefined
    setLoading(true)
    setError("")
    async function prepare() {
      try {
        const google = await loadGoogleIdentity()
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
            if (!active || requestInFlight.current) return
            requestInFlight.current = true
            setBusy(true)
            setError("")
            if (expires) clearTimeout(expires)
            try {
              const result = await authApi.googleLogin(credential, clientType)
              if (active) accept(result)
            } catch (err) {
              if (active) {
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
          width: 280,
          locale: "vi",
          logo_alignment: "left",
        })

        // Bật Google One Tap prompt hiển thị trên góc màn hình
        google.prompt((notification) => {
          if (notification?.isNotDisplayed?.()) {
            // One Tap bị ẩn (ví dụ: người dùng đã tắt hoặc đang trong thời gian cooldown)
          }
        })

        expires = setTimeout(() => {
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
    }
  }, [cycle])

  function restart() {
    setContinuation(null)
    setPassword("")
    setAgreeTerms(false)
    setOtp("")
    setNotice("")
    setCycle(value => value + 1)
  }

  async function complete(event: React.FormEvent) {
    event.preventDefault()
    if (!continuation || busy) return
    setBusy(true)
    setError("")
    try {
      if (continuation.status === "VERIFY_EMAIL") {
        await authApi.verifyEmailOtp({ email: continuation.email, otpCode: otp.trim() })
        restart()
        setNotice("Email đã được xác nhận. Chọn lại tài khoản Google để đăng nhập.")
      } else {
        accept(await authApi.completeGoogleLogin({
          ticket: continuation.ticket,
          fullName: fullName.trim(), agreeTerms, password, clientType,
        }))
        setPassword("")
      }
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  async function resendOtp() {
    if (continuation?.status !== "VERIFY_EMAIL" || busy || resendCooldown > 0) return
    setBusy(true)
    setError("")
    try {
      await authApi.resendOtp({ email: continuation.email })
      setResendCooldown(60)
      setNotice("Đã gửi lại mã xác nhận đến email của bạn.")
    } catch (err) { setError(getErrorMessage(err)) }
    finally { setBusy(false) }
  }

  return (
    <section className="mt-5 space-y-4" aria-label="Đăng nhập bằng Google" aria-busy={loading || busy}>
      <div className="flex items-center gap-3 text-xs uppercase tracking-widest text-ink-soft"><span className="h-px flex-1 bg-rule" />hoặc<span className="h-px flex-1 bg-rule" /></div>
      {notice && <p role="status" className="rounded-2xl bg-sky px-4 py-3 text-sm">{notice}</p>}
      {error && <p role="alert" className="rounded-2xl border border-danger/40 px-4 py-3 text-sm text-danger">{error}</p>}
      
      {!continuation && (
        <div className="space-y-2 text-center">
          <p className="text-xs text-ink-soft font-medium">Sign in using Google account:</p>
          <div ref={button} className={`flex justify-center ${busy || disabled ? "pointer-events-none opacity-50" : ""}`} inert={busy || disabled} />
        </div>
      )}

      {loading && <p role="status" className="text-center text-sm text-ink-soft">Đang chuẩn bị đăng nhập Google…</p>}
      {busy && <p role="status" className="text-center text-sm text-ink-soft">Đang xác thực…</p>}
      {continuation && (
        <form onSubmit={complete} className="space-y-4 rounded-2xl border border-rule p-4">
          <h3 className="font-semibold">{continuation.status === "REGISTER_REQUIRED" ? "Tạo tài khoản người tìm việc" : continuation.status === "LINK_REQUIRED" ? "Liên kết tài khoản hiện có" : "Xác nhận email"}</h3>
          <p className="break-all text-sm text-ink-soft">{continuation.email}</p>
          {continuation.status === "REGISTER_REQUIRED" && <>
            <Field label="Họ và tên" required maxLength={100} autoComplete="name" value={fullName} onChange={event => setFullName(event.target.value)} />
            <label className="flex items-start gap-2 text-sm"><input type="checkbox" required checked={agreeTerms} onChange={event => setAgreeTerms(event.target.checked)} className="mt-1 accent-[var(--color-brand)]" /><span>Tôi đồng ý với <a href="#/info/terms" className="text-brand underline">Điều khoản sử dụng</a> và <a href="#/info/privacy" className="text-brand underline">Chính sách bảo mật</a>.</span></label>
          </>}
          {continuation.status === "LINK_REQUIRED" && <>
            <p className="text-sm text-ink-soft">Email này đã có tài khoản CampusJob. Nhập mật khẩu tài khoản để xác nhận liên kết với Google.</p>
            <PasswordField label="Mật khẩu CampusJob" required autoComplete="current-password" value={password} onChange={event => setPassword(event.target.value)} />
            <a href="#/forgot" className="text-sm text-brand underline">Quên mật khẩu?</a>
          </>}
          {continuation.status === "VERIFY_EMAIL" && <>
            <p className="text-sm text-ink-soft">Nhập mã OTP gửi đến email để kích hoạt tài khoản.</p>
            <Field label="Mã xác nhận" required inputMode="numeric" pattern="[0-9]{6}" maxLength={6} value={otp} onChange={event => setOtp(event.target.value.replace(/\D/g, ""))} />
            <button type="button" disabled={busy || resendCooldown > 0} onClick={resendOtp} className="text-sm text-brand underline disabled:opacity-50">
              {resendCooldown > 0 ? `Gửi lại mã OTP (${resendCooldown}s)` : "Gửi lại mã OTP"}
            </button>
          </>}
          <Button type="submit" disabled={busy || disabled} className="w-full">{continuation.status === "REGISTER_REQUIRED" ? "Tạo tài khoản" : continuation.status === "LINK_REQUIRED" ? "Liên kết và đăng nhập" : "Xác nhận email"}</Button>
        </form>
      )}
      {(error || continuation) && <button type="button" disabled={busy || disabled} onClick={restart} className="text-sm text-brand underline">Chọn lại tài khoản Google</button>}
    </section>
  )
}
