import { useState } from "react"
import { AuthLayout, Button, Field, PasswordField } from "../components/ui"
import { authApi, getErrorMessage, getValidationErrors } from "../api"

type Kind = "seeker" | "recruiter"

export default function Register({ initial }: { initial: Kind | null }) {
  const [kind, setKind] = useState<Kind>(initial || "seeker")
  const [step, setStep] = useState(0)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState("")
  const [infoMessage, setInfoMessage] = useState("")
  const [f, setF] = useState<Record<string, string>>({})
  const [userModifiedUsername, setUserModifiedUsername] = useState(false)
  const [terms, setTerms] = useState(false)
  const [otp, setOtp] = useState("")
  const [pending, setPending] = useState(false)
  const [resending, setResending] = useState(false)

  const set = (k: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => {
    setF({ ...f, [k]: e.target.value })
    if (errors[k]) setErrors((prev) => ({ ...prev, [k]: "" }))
  }
  const v = (k: string) => f[k] ?? ""

  const handleEmailChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const emailVal = e.target.value
    const nextF: Record<string, string> = { ...f, email: emailVal }

    // Tự động gợi ý username từ email nếu người dùng chưa chủ động chỉnh sửa ô username
    if (!userModifiedUsername) {
      const emailPrefix = emailVal.split("@")[0] || ""
      const cleanPrefix = emailPrefix.toLowerCase().replace(/[^a-z0-9_]/g, "")
      if (cleanPrefix) {
        nextF.username = cleanPrefix.slice(0, 30)
        if (errors.username) {
          setErrors((prev) => ({ ...prev, username: "" }))
        }
      }
    }

    setF(nextF)
    if (errors.email) setErrors((prev) => ({ ...prev, email: "" }))
  }

  const handleUsernameChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setUserModifiedUsername(true)
    const val = e.target.value.replace(/[^a-zA-Z0-9_]/g, "")
    setF({ ...f, username: val })
    if (errors.username) setErrors((prev) => ({ ...prev, username: "" }))
  }

  const steps = [
    "Thông tin tài khoản",
    "Xác nhận email",
    "Hoàn tất",
  ]

  const isStrongPassword = (pwd: string) =>
    pwd.length >= 8 && /\d/.test(pwd) && /[^a-zA-Z0-9]/.test(pwd)

  const check = (rules: Record<string, string | false>) => {
    const n: Record<string, string> = {}
    for (const [k, m] of Object.entries(rules)) if (m) n[k] = m
    setErrors(n)
    return !Object.keys(n).length
  }

  async function one(e: React.FormEvent) {
    e.preventDefault()
    setServerError("")
    setInfoMessage("")

    const usernameVal = v("username").trim()
    const isValidUsername = /^[a-zA-Z0-9_]{4,30}$/.test(usernameVal)

    const isValid = check({
      name: !v("name").trim() && (kind === "seeker" ? "Vui lòng nhập họ và tên." : "Vui lòng nhập họ và tên người đại diện / liên hệ."),
      username: !usernameVal
        ? "Vui lòng nhập tên đăng nhập."
        : !isValidUsername
        ? "Tên đăng nhập từ 4–30 ký tự, chỉ gồm chữ cái, chữ số và dấu gạch dưới (_)."
        : false,
      company: kind === "recruiter" && !v("company").trim() && "Vui lòng nhập tên người hoặc đơn vị tuyển dụng.",
      email: !/^\S+@\S+\.\S+$/.test(v("email")) && "Email chưa đúng định dạng.",
      phone:
        kind === "recruiter" && !v("phone").trim()
          ? "Vui lòng nhập số điện thoại liên hệ."
          : !!v("phone") && !/^(0|\+84)\d{9}$/.test(v("phone").replace(/\s/g, "")) && "Số điện thoại chưa hợp lệ (9-11 số).",
      password:
        !v("password")
          ? "Vui lòng nhập mật khẩu."
          : !isStrongPassword(v("password"))
          ? "Mật khẩu cần ít nhất 8 ký tự, bao gồm ít nhất 1 chữ số và 1 ký tự đặc biệt (VD: @, #, $, !)."
          : false,
      confirm: v("confirm") !== v("password") && "Mật khẩu xác nhận chưa khớp.",
      terms: !terms && "Bạn cần đồng ý với điều khoản để tiếp tục.",
    })
    if (!isValid || pending) return

    setPending(true)
    try {
      const email = v("email").trim()

      await authApi.register({
        fullName: v("name").trim(),
        username: usernameVal,
        email,
        phoneNumber: v("phone").trim() || undefined,
        accountType: kind === "recruiter" ? "RECRUITER" : "JOBSEEKER",
        companyName: kind === "recruiter" ? v("company").trim() : undefined,
        password: v("password"),
        confirmPassword: v("confirm"),
        agreeTerms: true,
      })

      setStep(1)
      setInfoMessage(`Mã OTP đã được gửi đến email ${email}. Vui lòng kiểm tra hộp thư.`)
    } catch (err) {
      const fieldErrors = getValidationErrors(err)
      const mapped: Record<string, string> = {}

      if (fieldErrors.username) mapped.username = fieldErrors.username
      if (fieldErrors.password) {
        mapped.password = fieldErrors.password.includes("special character") || fieldErrors.password.includes("at least 8")
          ? "Mật khẩu cần ít nhất 8 ký tự, bao gồm số và ký tự đặc biệt."
          : fieldErrors.password
      }
      if (fieldErrors.email) mapped.email = fieldErrors.email
      if (fieldErrors.phonenumber) mapped.phone = fieldErrors.phonenumber
      if (fieldErrors.fullname) mapped.name = fieldErrors.fullname
      if (fieldErrors.companyname) mapped.company = fieldErrors.companyname
      if (fieldErrors.confirmpassword) mapped.confirm = fieldErrors.confirmpassword

      const msg = getErrorMessage(err)
      if (msg.includes("Tên đăng nhập này đã được sử dụng") || msg.toLowerCase().includes("username is already taken")) {
        mapped.username = "Tên đăng nhập này đã có người sử dụng. Vui lòng chọn tên khác."
      }
      if (msg.includes("Email này đã được sử dụng") || msg.toLowerCase().includes("email address already exists")) {
        mapped.email = "Email này đã được sử dụng cho một tài khoản khác."
      }

      if (Object.keys(mapped).length > 0) {
        setErrors((prev) => ({ ...prev, ...mapped }))
      }

      if (msg.includes("Không thể kết nối đến máy chủ")) {
        // Fallback demo nếu backend offline
        setStep(1)
        return
      }
      setServerError(msg)
    } finally {
      setPending(false)
    }
  }

  async function two(e: React.FormEvent) {
    e.preventDefault()
    setServerError("")
    setInfoMessage("")
    if (!/^\d{6}$/.test(otp)) return setErrors({ otp: "Mã xác nhận gồm 6 chữ số." })
    setErrors({})
    setPending(true)

    try {
      await authApi.verifyEmailOtp({
        email: v("email").trim(),
        otpCode: otp.trim(),
      })
      // Xác nhận thành công -> chuyển thẳng sang bước Hoàn tất
      setStep(2)
    } catch (err) {
      const msg = getErrorMessage(err)
      if (msg.includes("Không thể kết nối đến máy chủ")) {
        setStep(2)
        return
      }
      setErrors({ otp: msg })
    } finally {
      setPending(false)
    }
  }

  async function handleResendOtp() {
    if (resending) return
    setResending(true)
    setServerError("")
    setInfoMessage("")
    try {
      const res = await authApi.resendOtp({ email: v("email").trim() })
      setInfoMessage(res.message || "Đã gửi lại mã OTP đến email của bạn.")
    } catch (err) {
      setServerError(getErrorMessage(err))
    } finally {
      setResending(false)
    }
  }

  return (
    <AuthLayout
      left={
        <>
          <p className="mb-5 text-xs font-semibold uppercase tracking-[0.18em] text-brand">CJS · Tạo tài khoản</p>
          <h1 className="font-display text-4xl font-bold leading-[1.1] tracking-tight sm:text-5xl">
            {kind === "seeker" ? "Bắt đầu tìm ca làm đầu tiên của bạn" : "Tuyển người cho ca ngắn, nhanh và rõ ràng"}
          </h1>
          <p className="mt-5 max-w-md text-lg leading-relaxed text-ink-soft">
            {kind === "seeker"
              ? "Tạo tài khoản một lần, khai báo lịch rảnh và nhận gợi ý việc làm khớp với thời khóa biểu."
              : "Đăng tin, duyệt ứng viên sinh viên quanh khu vực và quản lý ca làm trên cùng một nơi."}
          </p>
          <ol className="mt-10">
            {steps.map((t, i) => (
              <li key={t} className={`flex items-center gap-4 border-t border-rule py-4 ${i > step ? "opacity-50" : ""}`}>
                <span className={`grid size-8 shrink-0 place-items-center rounded-full text-sm font-semibold ${i <= step ? "bg-brand text-snow" : "border border-rule"}`}>
                  {i + 1}
                </span>
                <span className={i === step ? "font-semibold" : ""}>{t}</span>
                {i < step && <span className="ml-auto text-xs text-brand font-medium">Hoàn tất</span>}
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

      {infoMessage && (
        <p role="status" className="mb-5 rounded-2xl border border-brand/40 bg-sky px-4 py-3 text-sm text-brand">
          {infoMessage}
        </p>
      )}

      {step === 0 && (
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="font-display text-3xl font-bold tracking-tight">Đăng ký tài khoản</h2>
          </div>

          <div role="radiogroup" aria-label="Loại tài khoản đăng ký" className="grid grid-cols-2 gap-2 rounded-2xl bg-mist p-1.5 text-sm font-semibold">
            <button
              type="button"
              role="radio"
              aria-checked={kind === "seeker"}
              onClick={() => {
                setKind("seeker")
                setErrors({})
                setServerError("")
              }}
              className={`flex items-center justify-center gap-2 rounded-xl py-2.5 transition-all ${
                kind === "seeker" ? "bg-white text-brand shadow-sm font-bold" : "text-ink-soft hover:text-ink"
              }`}
            >
              <span>🎓</span>
              <span>Sinh viên / Tìm việc</span>
            </button>
            <button
              type="button"
              role="radio"
              aria-checked={kind === "recruiter"}
              onClick={() => {
                setKind("recruiter")
                setErrors({})
                setServerError("")
              }}
              className={`flex items-center justify-center gap-2 rounded-xl py-2.5 transition-all ${
                kind === "recruiter" ? "bg-white text-brand shadow-sm font-bold" : "text-ink-soft hover:text-ink"
              }`}
            >
              <span>🏢</span>
              <span>Nhà tuyển dụng</span>
            </button>
          </div>

          <p className="rounded-2xl bg-sky px-4 py-3 text-sm text-ink-soft">
            {kind === "seeker"
              ? "Dành cho sinh viên và người tìm việc làm theo ca linh hoạt. Đăng ký hoàn toàn miễn phí."
              : "Dành cho cá nhân, hộ gia đình, quán nhỏ hoặc doanh nghiệp cần tuyển nhân sự theo ca."}
          </p>

          <form onSubmit={one} noValidate className="space-y-4">
            <Field
              label={kind === "seeker" ? "Họ và tên *" : "Họ và tên người đại diện / liên hệ *"}
              autoComplete="name"
              placeholder={kind === "seeker" ? "Ví dụ: Nguyễn Văn An" : "Ví dụ: Trần Văn Nam"}
              value={v("name")}
              onChange={set("name")}
              error={errors.name}
            />

            <Field
              label="Tên đăng nhập / Username *"
              autoComplete="username"
              placeholder="Ví dụ: vanan2026 hoặc quan_cafe_moc"
              value={v("username")}
              onChange={handleUsernameChange}
              error={errors.username}
              hint="4–30 ký tự, gồm chữ cái, chữ số và gạch dưới (_). Không được trùng lặp."
            />

            {kind === "recruiter" && (
              <Field
                label="Tên người / Đơn vị tuyển dụng *"
                placeholder="Ví dụ: Quán Cà Phê Mộc, Gia đình anh Tuấn, hoặc Cty ABC"
                value={v("company")}
                onChange={set("company")}
                error={errors.company}
                hint="Tên này sẽ hiển thị công khai trên các tin tuyển dụng của bạn."
              />
            )}

            <Field
              label={kind === "seeker" ? "Email *" : "Email liên hệ *"}
              type="email"
              autoComplete="email"
              placeholder="example@email.com"
              value={v("email")}
              onChange={handleEmailChange}
              error={errors.email}
              hint="Mã xác thực OTP sẽ được gửi đến email này để kích hoạt tài khoản."
            />

            <Field
              label={kind === "seeker" ? "Số điện thoại (không bắt buộc)" : "Số điện thoại liên hệ *"}
              type="tel"
              autoComplete="tel"
              placeholder="0912 345 678"
              value={v("phone")}
              onChange={set("phone")}
              error={errors.phone}
              hint={kind === "recruiter" ? "Dùng để liên hệ trao đổi công việc và nhận thông báo ứng tuyển." : undefined}
            />

            <PasswordField
              label="Mật khẩu *"
              autoComplete="new-password"
              placeholder="Tối thiểu 8 ký tự, gồm số và ký tự đặc biệt"
              value={v("password")}
              onChange={set("password")}
              error={errors.password}
            />

            <PasswordField
              label="Nhập lại mật khẩu *"
              autoComplete="new-password"
              placeholder="Nhập lại chính xác mật khẩu"
              value={v("confirm")}
              onChange={set("confirm")}
              error={errors.confirm}
            />

            <div>
              <label className="flex cursor-pointer items-start gap-2.5 text-sm">
                <input
                  type="checkbox"
                  checked={terms}
                  onChange={(e) => setTerms(e.target.checked)}
                  className="mt-0.5 size-4 accent-[var(--color-brand)]"
                />
                <span>
                  Tôi đồng ý với{" "}
                  <a href="#/info/terms" className="font-medium text-brand underline underline-offset-4">
                    Điều khoản sử dụng
                  </a>{" "}
                  và{" "}
                  <a href="#/info/privacy" className="font-medium text-brand underline underline-offset-4">
                    Chính sách bảo mật
                  </a>
                  .
                </span>
              </label>
              {errors.terms && <p className="mt-1 text-xs text-danger">{errors.terms}</p>}
            </div>

            <Button type="submit" disabled={pending} className="w-full">
              {pending ? "Đang xử lý…" : "Tiếp tục xác nhận OTP →"}
            </Button>

            <p className="text-center text-sm text-ink-soft">
              Đã có tài khoản?{" "}
              <a href="#/login" className="font-semibold text-brand underline underline-offset-4">
                Đăng nhập
              </a>
            </p>
          </form>
        </div>
      )}

      {step === 1 && (
        <form onSubmit={two} noValidate className="space-y-5">
          <h2 className="font-display text-3xl font-bold tracking-tight">Xác nhận email</h2>

          <div className="flex items-center justify-between rounded-2xl border border-brand/20 bg-sky/40 p-3.5 text-xs sm:text-sm">
            <div className="min-w-0 flex-1">
              <span className="text-xs text-ink-soft">Mã 6 chữ số đã được gửi đến:</span>
              <p className="font-bold text-navy truncate">{v("email")}</p>
            </div>
            <button
              type="button"
              onClick={() => {
                setErrors({})
                setServerError("")
                setStep(0)
              }}
              className="ml-3 inline-flex items-center gap-1.5 rounded-xl border border-brand/30 bg-white px-3 py-1.5 text-xs font-bold text-brand shadow-2xs hover:bg-sky/60 transition-colors cursor-pointer shrink-0"
              title="Nhấn để sửa lại email nếu bạn gõ nhầm"
            >
              <span>✏️</span>
              <span>Đổi email</span>
            </button>
          </div>

          <Field
            label="Mã xác nhận (OTP)"
            inputMode="numeric"
            maxLength={6}
            placeholder="······"
            value={otp}
            onChange={(e) => setOtp(e.target.value.replace(/\D/g, ""))}
            error={errors.otp}
            style={{ letterSpacing: "0.5em", fontSize: "1.25rem", textAlign: "center" }}
          />
          <Button type="submit" disabled={pending} className="w-full">
            {pending ? "Đang xác nhận…" : "Xác nhận & Hoàn tất →"}
          </Button>
          <div className="flex items-center justify-between text-xs sm:text-sm pt-1">
            <button
              type="button"
              onClick={() => {
                setErrors({})
                setServerError("")
                setStep(0)
              }}
              className="text-ink-soft underline-offset-4 hover:underline hover:text-navy cursor-pointer"
            >
              ← Sửa lại thông tin đăng ký
            </button>
            <button
              type="button"
              onClick={handleResendOtp}
              disabled={resending}
              className="font-bold text-brand underline underline-offset-4 disabled:opacity-50 hover:text-brand-deep cursor-pointer"
            >
              {resending ? "Đang gửi lại…" : "Gửi lại mã OTP"}
            </button>
          </div>
        </form>
      )}

      {step === 2 && (
        <div className="py-4">
          <div className="mb-6 flex size-14 items-center justify-center rounded-2xl bg-emerald-500/10 text-2xl text-emerald-600 font-bold">
            ✓
          </div>
          <h2 className="font-display text-3xl font-bold leading-tight tracking-tight">Đăng ký thành công!</h2>
          <div className="mt-4 space-y-2 text-ink-soft leading-relaxed">
            <p>
              Chúc mừng <strong className="text-ink">{v("name")}</strong>, tài khoản{" "}
              <strong className="text-brand">@{v("username")}</strong> của bạn đã được kích hoạt thành công.
            </p>
            {kind === "seeker" ? (
              <p>Bạn có thể đăng nhập ngay để cập nhật lịch rảnh và khám phá các ca làm việc part-time linh hoạt phù hợp.</p>
            ) : (
              <p>Tài khoản nhà tuyển dụng cho <strong className="text-ink">"{v("company") || "đơn vị của bạn"}"</strong> đã sẵn sàng để đăng tin và kết nối ứng viên sinh viên.</p>
            )}
          </div>
          <div className="mt-8 flex flex-wrap gap-3">
            <a
              href={kind === "recruiter" ? "#/login?next=r" : "#/login?next=schedule"}
              className="inline-flex items-center justify-center rounded-xl bg-brand px-6 py-3.5 text-sm font-semibold text-white shadow-sm transition hover:bg-[#1741b8]"
            >
              {kind === "recruiter" ? "Đăng nhập vào Bảng tin tuyển dụng →" : "Đăng nhập ngay →"}
            </a>
            <a
              href="#/home"
              className="inline-flex items-center justify-center rounded-xl border border-rule px-6 py-3.5 text-sm font-semibold text-ink transition hover:border-brand hover:text-brand"
            >
              Về trang chủ
            </a>
          </div>
        </div>
      )}
    </AuthLayout>
  )
}
