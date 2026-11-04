import { useState } from "react"
import { AuthLayout, Button, Field, PasswordField, Select } from "../components/ui"
import { authApi, getErrorMessage, getValidationErrors } from "../api"

type Kind = "seeker" | "recruiter"

export default function Register({ initial }: { initial: Kind | null }) {
  const [kind, setKind] = useState<Kind>(initial || "seeker")
  const [step, setStep] = useState(0)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState("")
  const [infoMessage, setInfoMessage] = useState("")
  const [f, setF] = useState<Record<string, string>>({
    year: "1",
    sector: "F&B",
    size: "1–5 nhân viên",
  })
  const [terms, setTerms] = useState(false)
  const [otp, setOtp] = useState("")
  const [pending, setPending] = useState(false)
  const [resending, setResending] = useState(false)

  const set = (k: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => {
    setF({ ...f, [k]: e.target.value })
    if (errors[k]) setErrors((prev) => ({ ...prev, [k]: "" }))
  }
  const v = (k: string) => f[k] ?? ""

  const steps = [
    "Thông tin tài khoản",
    "Xác nhận email",
    kind === "seeker" ? "Hồ sơ ứng tuyển" : "Thông tin doanh nghiệp",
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
    const isValid = check({
      name: !v("name").trim() && (kind === "seeker" ? "Vui lòng nhập họ và tên." : "Vui lòng nhập họ và tên người đại diện."),
      company: kind === "recruiter" && !v("company").trim() && "Vui lòng nhập tên doanh nghiệp / cửa hàng.",
      email: !/^\S+@\S+\.\S+$/.test(v("email")) && "Email chưa đúng định dạng.",
      phone:
        kind === "recruiter" && !v("phone").trim()
          ? "Vui lòng nhập số điện thoại liên hệ."
          : !!v("phone") && !/^(0|\+84)\d{9}$/.test(v("phone").replace(/\s/g, "")) && "Số điện thoại chưa hợp lệ.",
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
      const rawUsername = email.split("@")[0].toLowerCase().replace(/[^a-z0-9_]/g, "")
      const username = rawUsername.length >= 3 ? rawUsername : `user_${Date.now().toString().slice(-4)}`

      await authApi.register({
        fullName: v("name").trim(),
        username,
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

      if (Object.keys(mapped).length > 0) {
        setErrors((prev) => ({ ...prev, ...mapped }))
      }

      const msg = getErrorMessage(err)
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

  function three(e: React.FormEvent) {
    e.preventDefault()
    const ok =
      kind === "seeker"
        ? check({ school: !v("school").trim() && "Vui lòng nhập trường đang theo học." })
        : check({
            company: !v("company").trim() && "Vui lòng nhập tên doanh nghiệp.",
            address: !v("address").trim() && "Vui lòng nhập địa chỉ làm việc.",
          })
    if (ok) setStep(3)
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
              ? "Tạo hồ sơ một lần, khai báo lịch rảnh và nhận gợi ý việc làm khớp với thời khóa biểu."
              : "Đăng tin, duyệt ứng viên sinh viên quanh khu vực và quản lý ca làm trên cùng một nơi."}
          </p>
          <ol className="mt-10">
            {steps.map((t, i) => (
              <li key={t} className={`flex items-center gap-4 border-t border-rule py-4 ${i > step ? "opacity-50" : ""}`}>
                <span className={`grid size-8 shrink-0 place-items-center rounded-full text-sm font-semibold ${i <= step ? "bg-brand text-snow" : "border border-rule"}`}>
                  {i + 1}
                </span>
                <span className={i === step ? "font-semibold" : ""}>{t}</span>
                {i < step && <span className="ml-auto text-xs text-brand">Hoàn tất</span>}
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
              : "Dành cho doanh nghiệp, cửa hàng hoặc cá nhân cần tuyển nhân sự part-time theo ca."}
          </p>

          <form onSubmit={one} noValidate className="space-y-4">
            <Field
              label={kind === "seeker" ? "Họ và tên *" : "Họ và tên người đại diện *"}
              autoComplete="name"
              placeholder={kind === "seeker" ? "Nguyễn Văn A" : "Trần Văn Quản Lý"}
              value={v("name")}
              onChange={set("name")}
              error={errors.name}
            />

            {kind === "recruiter" && (
              <Field
                label="Tên doanh nghiệp / Cửa hàng *"
                placeholder="Ví dụ: Chuỗi Highlands Coffee - Chi nhánh Cầu Giấy"
                value={v("company")}
                onChange={set("company")}
                error={errors.company}
                hint="Tên này sẽ hiển thị công khai trên các tin tuyển dụng của bạn."
              />
            )}

            <Field
              label={kind === "seeker" ? "Email *" : "Email doanh nghiệp / liên hệ *"}
              type="email"
              autoComplete="email"
              placeholder="example@email.com"
              value={v("email")}
              onChange={set("email")}
              error={errors.email}
              hint="Chúng tôi sẽ gửi mã OTP xác nhận đến email này."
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
          <p className="text-sm text-ink-soft">
            Mã gồm 6 chữ số đã được gửi đến <strong className="text-ink">{v("email")}</strong>.
          </p>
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
            {pending ? "Đang xác nhận…" : "Xác nhận & Tiếp tục →"}
          </Button>
          <div className="flex justify-between text-sm">
            <button type="button" onClick={() => setStep(0)} className="text-ink-soft underline-offset-4 hover:underline">
              ← Sửa thông tin
            </button>
            <button
              type="button"
              onClick={handleResendOtp}
              disabled={resending}
              className="font-semibold text-brand underline underline-offset-4 disabled:opacity-50"
            >
              {resending ? "Đang gửi…" : "Gửi lại mã"}
            </button>
          </div>
        </form>
      )}

      {step === 2 && (
        <form onSubmit={three} noValidate className="space-y-4">
          <h2 className="font-display text-3xl font-bold tracking-tight">{steps[2]}</h2>
          <p className="text-sm text-ink-soft">
            {kind === "seeker"
              ? "Thông tin cơ bản để gợi ý việc làm phù hợp. Bạn có thể bổ sung sau."
              : "Thông tin hiển thị với ứng viên trên các tin tuyển dụng."}
          </p>
          {kind === "seeker" ? (
            <>
              <Field label="Trường đang theo học *" value={v("school")} onChange={set("school")} error={errors.school} />
              <Field label="Ngành học" value={v("major")} onChange={set("major")} />
              <Select label="Năm học" value={v("year")} onChange={set("year")}>
                {["1", "2", "3", "4", "5"].map((y) => (
                  <option key={y} value={y}>
                    Năm {y}
                  </option>
                ))}
              </Select>
              <Field label="Khu vực muốn làm việc" placeholder="Ví dụ: Cầu Giấy, Nam Từ Liêm" value={v("area")} onChange={set("area")} />
            </>
          ) : (
            <>
              <Field label="Tên doanh nghiệp / cửa hàng *" value={v("company")} onChange={set("company")} error={errors.company} />
              <Select label="Lĩnh vực hoạt động" value={v("sector")} onChange={set("sector")}>
                {["F&B", "Giáo dục & gia sư", "Bán lẻ", "Sự kiện", "Kho vận & Logistics", "Công nghệ & Dịch vụ", "Khác"].map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </Select>
              <Field
                label="Địa chỉ làm việc / Trụ sở *"
                placeholder="Số nhà, đường, phường, quận, thành phố"
                value={v("address")}
                onChange={set("address")}
                error={errors.address}
              />
              <Select label="Quy mô nhân sự" value={v("size")} onChange={set("size")}>
                {["1–5 nhân viên", "6–20 nhân viên", "20–50 nhân viên", "Trên 50 nhân viên"].map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </Select>
            </>
          )}
          <Button type="submit" className="w-full">
            Hoàn tất đăng ký →
          </Button>
        </form>
      )}

      {step === 3 && (
        <div className="py-4">
          <div className="mb-6 h-1 w-12 bg-sun" />
          <h2 className="font-display text-3xl font-bold leading-tight tracking-tight">Đăng ký thành công</h2>
          <p className="mt-4 text-ink-soft">
            {kind === "seeker"
              ? `Chào ${v("name").split(" ").pop()}, tài khoản của bạn đã sẵn sàng. Hãy khai báo lịch rảnh để nhận gợi ý việc làm.`
              : `Chào ${v("name").split(" ").pop()}, tài khoản nhà tuyển dụng cho "${v("company") || "doanh nghiệp của bạn"}" đã được tạo thành công. Bạn có thể bắt đầu đăng tin tuyển dụng đầu tiên.`}
          </p>
          <div className="mt-8 flex flex-wrap gap-3">
            <a
              href={kind === "recruiter" ? "#/login?next=r" : "#/login?next=schedule"}
              className="inline-flex items-center rounded-full bg-brand px-6 py-3 text-sm font-semibold text-white hover:bg-[#1741b8]"
            >
              {kind === "recruiter" ? "Đăng nhập vào Bảng tin tuyển dụng →" : "Đăng nhập ngay →"}
            </a>
            <a
              href="#/home"
              className="inline-flex items-center rounded-full border-2 border-navy/15 px-6 py-3 text-sm font-semibold hover:border-brand hover:text-brand"
            >
              Về trang chủ
            </a>
          </div>
        </div>
      )}
    </AuthLayout>
  )
}
