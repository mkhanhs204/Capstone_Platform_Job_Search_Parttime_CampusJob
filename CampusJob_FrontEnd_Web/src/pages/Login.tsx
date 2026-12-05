import { useEffect, useState } from "react"
import axios from "axios"
import { actions, type LoginMethod } from "../store"
import { authApi, mapBackendRoleToFrontend, getErrorMessage } from "../api"
import {
  AuthLayout,
  Button,
  Field,
  NoteBar,
  PasswordField,
} from "../components/ui"
import GoogleSignIn from "../components/GoogleSignIn"
import type { AuthTokensResultDto } from "../api"
import { adminLoginDestination, managerLoginDestination, navigate } from "../routing"
import type { RegistrationKind } from "../utils/registration"

const loginDestinations = new Set([
  "home", "jobs", "community", "schedule", "applications", "preferences", "notifications", "account", "me",
])

function isAccountNotVerifiedError(err: unknown): boolean {
  if (!axios.isAxiosError(err)) return false
  const data = err.response?.data as { code?: number | string; Code?: number | string } | undefined
  const code = Number(data?.code ?? data?.Code)
  return code === 1005
}

export default function Login({ next, initialKind }: { next: string | null; initialKind: RegistrationKind | null }) {
  const [email, setEmail] = useState("")
  const [password, setPassword] = useState("")
  const [remember, setRemember] = useState(false)
  const [errors, setErrors] = useState<{ email?: string; password?: string }>({})
  const [formError, setFormError] = useState("")
  const [authNotice, setAuthNotice] = useState(() => sessionStorage.getItem("cjs_auth_notice") || "")

  useEffect(() => {
    sessionStorage.removeItem("cjs_auth_notice")
  }, [])

  const [pending, setPending] = useState(false)
  const [done, setDone] = useState(false)
  const [googleContinuation, setGoogleContinuation] = useState(false)
  const nextTarget = next?.replace(/^\//, "") ?? ""
  const [nextPath] = nextTarget.split("?", 1)
  const isRecruiterDeepLink = nextPath === "r" || nextPath.startsWith("r/") || Boolean(next && next.startsWith("r-"))
  const registrationKind = initialKind ?? (isRecruiterDeepLink ? "recruiter" : "seeker")

  // Inline email OTP activation flow when logging into a PENDING_VERIFICATION account
  const [verifyRequired, setVerifyRequired] = useState(false)
  const [verifyEmail, setVerifyEmail] = useState("")
  const [otp, setOtp] = useState("")
  const [verifyError, setVerifyError] = useState("")
  const [verifyInfo, setVerifyInfo] = useState("")
  const [verifying, setVerifying] = useState(false)
  const [resending, setResending] = useState(false)
  const [resendCooldown, setResendCooldown] = useState(0)

  useEffect(() => {
    if (resendCooldown <= 0) return
    const timer = window.setInterval(() => {
      setResendCooldown((prev) => (prev <= 1 ? 0 : prev - 1))
    }, 1000)
    return () => window.clearInterval(timer)
  }, [resendCooldown])

  function completeLogin(authResult: AuthTokensResultDto, loginMethod: LoginMethod = "password") {
    actions.setAuthSession(authResult, loginMethod)
    setDone(true)

    const userRole = mapBackendRoleToFrontend(authResult.user?.role)
    if (userRole === "recruiter" && loginMethod === "google") {
      navigate("/home")
      return
    }

    const destination = nextPath === "saved"
      ? "/applications?tab=saved"
      : loginDestinations.has(nextPath) || /^jobs?\/\d+$/.test(nextPath)
        ? `/${nextTarget}`
        : null
    const target =
      userRole === "recruiter"
        ? (isRecruiterDeepLink ? `/${nextTarget}` : destination ?? "/home")
        : userRole === "admin"
          ? adminLoginDestination(next)
          : userRole === "manager"
            ? destination ?? managerLoginDestination(next)
            : destination ?? "/home"

    navigate(target)
  }

  async function submit(e: React.FormEvent) {
    e.preventDefault()
    if (pending || googleContinuation) return

    const n: typeof errors = {}
    const trimmedInput = email.trim()
    if (!trimmedInput) {
      n.email = "Vui lòng nhập tên đăng nhập hoặc email."
    } else if (trimmedInput.includes("@") && !/^\S+@\S+\.\S+$/.test(trimmedInput)) {
      n.email = "Email chưa đúng định dạng."
    }
    if (!password) n.password = "Vui lòng nhập mật khẩu."

    setErrors(n)
    setFormError("")
    if (Object.keys(n).length) return

    setPending(true)
    try {
      // 1. Gửi request đăng nhập tới ASP.NET Core Backend
      const authResult = await authApi.login({
        usernameOrEmail: trimmedInput,
        email: trimmedInput,
        password,
        clientType: "WEB",
      })

      // 2. Lưu phiên đăng nhập & chuyển trang ngay lập tức
      completeLogin(authResult)
    } catch (err: any) {
      if (isAccountNotVerifiedError(err)) {
        setVerifyRequired(true)
        setVerifyEmail(trimmedInput.includes("@") ? trimmedInput : "")
        setOtp("")
        setVerifyError("")
        setVerifyInfo(
          trimmedInput.includes("@")
            ? `Tài khoản chưa được xác minh email. Nhập mã OTP 6 chữ số đã gửi đến ${trimmedInput} để kích hoạt.`
            : "Tài khoản chưa được xác minh email. Vui lòng nhập email của tài khoản và mã OTP 6 chữ số đã gửi về hộp thư để kích hoạt.",
        )
        setFormError("")
      } else {
        setFormError(getErrorMessage(err))
      }
    } finally {
      setPending(false)
    }
  }

  async function handleVerifyOtp(e: React.FormEvent) {
    e.preventDefault()
    if (verifying) return

    const targetEmail = verifyEmail.trim()
    if (!targetEmail || !/^\S+@\S+\.\S+$/.test(targetEmail)) {
      setVerifyError("Vui lòng nhập email hợp lệ của tài khoản.")
      return
    }
    if (!/^\d{6}$/.test(otp.trim())) {
      setVerifyError("Mã xác nhận (OTP) phải gồm 6 chữ số.")
      return
    }

    setVerifyError("")
    setVerifying(true)
    try {
      await authApi.verifyEmailOtp({
        email: targetEmail,
        otpCode: otp.trim(),
      })

      try {
        const loginIdentifier = email.trim() || targetEmail
        const authResult = await authApi.login({
          usernameOrEmail: loginIdentifier,
          email: loginIdentifier,
          password,
          clientType: "WEB",
        })
        completeLogin(authResult)
      } catch {
        setVerifyRequired(false)
        setOtp("")
        setAuthNotice("Email đã được xác minh thành công! Vui lòng đăng nhập lại.")
      }
    } catch (err) {
      setVerifyError(getErrorMessage(err))
    } finally {
      setVerifying(false)
    }
  }

  async function handleResendOtp() {
    if (resending || resendCooldown > 0) return

    const targetEmail = verifyEmail.trim()
    if (!targetEmail || !/^\S+@\S+\.\S+$/.test(targetEmail)) {
      setVerifyError("Vui lòng nhập email hợp lệ trước khi gửi lại mã OTP.")
      return
    }

    setVerifyError("")
    setResending(true)
    try {
      await authApi.resendOtp({ email: targetEmail })
      setResendCooldown(60)
      setVerifyInfo(
        `Đã gửi lại mã OTP mới đến ${targetEmail}. Vui lòng kiểm tra hộp thư (kể cả mục Thư rác).`,
      )
    } catch (err) {
      setVerifyError(getErrorMessage(err))
    } finally {
      setResending(false)
    }
  }

  const features = [
    [
      "Tìm kiếm và theo dõi cơ hội phù hợp",
      "Khám phá việc làm part-time, trợ giảng và ca làm linh hoạt theo thời khóa biểu sinh viên.",
    ],
    [
      "Quản lý hồ sơ và hoạt động tài khoản",
      "Theo dõi tiến độ ứng tuyển, lịch phỏng vấn và trạng thái phê duyệt hồ sơ theo thời gian thực.",
    ],
    [
      "Truy cập chức năng theo vai trò của bạn",
      "Hệ thống tự động phân quyền Người tìm việc, Nhà tuyển dụng hoặc Quản trị viên sau khi xác thực.",
    ],
  ]

  return (
    <AuthLayout
      left={
        <>
          <p className="mb-5 text-xs font-semibold uppercase tracking-[0.18em] text-brand">
            CJS · CampusJob System
          </p>
          <h1 className="font-display text-4xl font-bold leading-[1.1] tracking-tight sm:text-5xl">
            Chào mừng bạn quay trở lại
          </h1>
          <p className="mt-5 max-w-md text-lg leading-relaxed text-ink-soft">
            Đăng nhập để tiếp tục sử dụng các chức năng của CJS và quản lý hoạt
            động trên tài khoản của bạn.
          </p>
          <ol className="mt-10 divide-y divide-rule border-y border-rule">
            {features.map(([t, d], i) => (
              <li key={t} className="flex gap-5 py-5">
                <span className="font-display text-2xl leading-none text-sun-deep">
                  {i + 1}
                </span>
                <div>
                  <h3 className="font-semibold">{t}</h3>
                  <p className="mt-1 text-sm leading-relaxed text-ink-soft">
                    {d}
                  </p>
                </div>
              </li>
            ))}
          </ol>
          <div className="mt-6">
            <NoteBar>
              Hệ thống bảo mật tài khoản chuẩn CJS. Thông tin phiên làm việc và
              xác thực đăng nhập được mã hóa an toàn.
            </NoteBar>
          </div>
        </>
      }
    >
      {(!googleContinuation || done) && (
        <>
          <h2 className="font-display text-3xl font-bold tracking-tight">Đăng nhập</h2>
          {next && !done && (
            <p className="mt-4 rounded-2xl bg-sky px-4 py-2.5 text-sm">
              Bạn cần đăng nhập để sử dụng chức năng này.
            </p>
          )}
        </>
      )}

      {done ? (
        <div className="mt-8 rounded-3xl border border-brand/30 bg-sky p-6">
          <p className="font-display text-xl">Đăng nhập thành công</p>
          <p className="mt-2 text-sm text-ink-soft">
            Đang chuyển bạn đến không gian làm việc…
          </p>
        </div>
      ) : verifyRequired ? (
        <form onSubmit={handleVerifyOtp} noValidate className="mt-7 space-y-4">
          <div className="rounded-2xl border border-amber-200 bg-amber-50/80 px-4 py-3 text-sm text-amber-900">
            <p className="font-semibold">Kích hoạt tài khoản qua email</p>
            <p className="mt-1 text-xs leading-relaxed text-amber-800">
              {verifyInfo || "Nhập mã OTP 6 chữ số đã được gửi về email để kích hoạt tài khoản."}
            </p>
          </div>
          {verifyError && (
            <p
              role="alert"
              className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger"
            >
              {verifyError}
            </p>
          )}
          <Field
            label="Email tài khoản *"
            type="email"
            autoComplete="email"
            placeholder="Nhập email đăng ký tài khoản"
            value={verifyEmail}
            onChange={(e) => {
              setVerifyEmail(e.target.value)
              if (verifyError) setVerifyError("")
            }}
          />
          <Field
            label="Mã xác nhận (OTP) *"
            inputMode="numeric"
            maxLength={6}
            placeholder="······"
            value={otp}
            onChange={(e) => {
              setOtp(e.target.value.replace(/\D/g, ""))
              if (verifyError) setVerifyError("")
            }}
            style={{ letterSpacing: "0.45em", fontSize: "1.2rem", textAlign: "center" }}
          />
          <Button type="submit" disabled={verifying} className="w-full">
            {verifying ? "Đang xác minh…" : "Xác minh & đăng nhập →"}
          </Button>
          <div className="flex items-center justify-between pt-1 text-sm">
            <button
              type="button"
              disabled={verifying}
              onClick={() => {
                setVerifyRequired(false)
                setVerifyError("")
                setOtp("")
              }}
              className="font-medium text-ink-soft underline-offset-4 hover:text-navy hover:underline cursor-pointer"
            >
              ← Quay lại đăng nhập
            </button>
            <button
              type="button"
              disabled={resending || resendCooldown > 0}
              onClick={handleResendOtp}
              className="font-semibold text-brand underline underline-offset-4 disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
            >
              {resending
                ? "Đang gửi…"
                : resendCooldown > 0
                  ? `Gửi lại mã (${resendCooldown}s)`
                  : "Gửi lại mã OTP"}
            </button>
          </div>
        </form>
      ) : (
        <>
          <form onSubmit={submit} noValidate hidden={googleContinuation} className="mt-7 space-y-5">
            {authNotice && (
              <p
                role="status"
                className="rounded-2xl bg-mint px-4 py-3 text-sm text-navy"
              >
                {authNotice}
              </p>
            )}
            {formError && (
              <p
                role="alert"
                className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger"
              >
                {formError}
              </p>
            )}
            <Field
              label="Tên đăng nhập hoặc Email *"
              type="text"
              autoComplete="username"
              placeholder="Nhập tên đăng nhập hoặc email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              error={errors.email}
            />
            <PasswordField
              label="Mật khẩu *"
              autoComplete="current-password"
              placeholder="Nhập mật khẩu"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              error={errors.password}
            />
            <div className="flex items-center justify-between text-sm">
              <label className="flex cursor-pointer items-center gap-2">
                <input
                  type="checkbox"
                  checked={remember}
                  onChange={(e) => setRemember(e.target.checked)}
                  className="size-4 accent-[var(--color-brand)]"
                />
                Ghi nhớ đăng nhập
              </label>
              <a
                href="/forgot"
                className="font-medium underline-offset-4 hover:text-brand hover:underline"
              >
                Quên mật khẩu?
              </a>
            </div>
            <Button type="submit" disabled={pending} className="w-full">
              {pending ? "Đang đăng nhập…" : "Đăng nhập →"}
            </Button>
          </form>
          <GoogleSignIn
            onSuccess={(session) => completeLogin(session, "google")}
            onContinuationChange={setGoogleContinuation}
            initialKind={registrationKind}
            disabled={pending}
            showDivider
          />
          {!googleContinuation && (
            <p className="mt-6 text-center text-sm text-ink-soft">
              Chưa có tài khoản?{" "}
              <a href={`/register?as=${registrationKind}`} className="font-semibold text-brand underline underline-offset-4">
                Đăng ký ngay
              </a>
            </p>
          )}
        </>
      )}
    </AuthLayout>
  )
}
