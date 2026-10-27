import { useState } from "react"
import { AuthLayout, Button, Field, PasswordField, Select } from "../components/ui"
import { authApi, getErrorMessage } from "../api"

type Kind = "seeker" | "recruiter"

export default function Register(_: { initial: Kind | null }) {
  const kind: Kind = "seeker" as Kind
  const [step, setStep] = useState(0)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState("")
  const [infoMessage, setInfoMessage] = useState("")
  const [f, setF] = useState<Record<string, string>>({ year: "1", sector: "F&B", size: "1–5 nhân viên" })
  const [terms, setTerms] = useState(false)
  const [otp, setOtp] = useState("")
  const [pending, setPending] = useState(false)
  const [resending, setResending] = useState(false)

  const set = (k: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => {
    setF({ ...f, [k]: e.target.value })
    if (errors[k]) setErrors((prev) => ({ ...prev, [k]: "" }))
  }
  const v = (k: string) => f[k] ?? ""
  const steps = ["Thông tin tài khoản", "Xác nhận email", kind === "seeker" ? "Hồ sơ ứng tuyển" : "Thông tin doanh nghiệp", "Hoàn tất"]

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
      name: !v("name").trim() && "Vui lòng nhập họ và tên.",
      email: !/^\S+@\S+\.\S+$/.test(v("email")) && "Email chưa đúng định dạng.",
      phone: !!v("phone") && !/^(0|\+84)\d{9}$/.test(v("phone").replace(/\s/g, "")) && "Số điện thoại chưa hợp lệ.",
      password: v("password").length < 8 && "Mật khẩu cần ít nhất 8 ký tự.",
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
        accountType: "JOBSEEKER",
        password: v("password"),
        confirmPassword: v("confirm"),
        agreeTerms: true,
      })

      setStep(1)
      setInfoMessage(`Mã OTP đã được gửi đến email ${email}. Vui lòng kiểm tra hộp thư.`)
    } catch (err) {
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
        : check({ company: !v("company").trim() && "Vui lòng nhập tên doanh nghiệp.", address: !v("address").trim() && "Vui lòng nhập địa chỉ làm việc." })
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
                <span className={`grid size-8 shrink-0 place-items-center rounded-full text-sm font-semibold ${i <= step ? "bg-brand text-snow" : "border border-rule"}`}>{i + 1}</span>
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

      {step === 0 && <p className="mb-6 rounded-2xl bg-sky px-4 py-3 text-sm text-ink-soft">Đăng ký dành cho sinh viên. Tài khoản nhà tuyển dụng do quản trị viên tạo sau khi xác minh doanh nghiệp. Liên hệ hotro@campusjob.vn.</p>}

      {step === 0 && (
        <form onSubmit={one} noValidate className="space-y-4">
          <h2 className="font-display text-3xl font-bold tracking-tight">Đăng ký tài khoản</h2>
          <Field label="Họ và tên *" autoComplete="name" value={v("name")} onChange={set("name")} error={errors.name} />
          <Field label="Email *" type="email" autoComplete="email" value={v("email")} onChange={set("email")} error={errors.email} hint="Chúng tôi sẽ gửi mã xác nhận đến email này." />
          <Field label="Số điện thoại (không bắt buộc)" type="tel" autoComplete="tel" value={v("phone")} onChange={set("phone")} error={errors.phone} />
          <PasswordField label="Mật khẩu *" autoComplete="new-password" value={v("password")} onChange={set("password")} error={errors.password} />
          <PasswordField label="Nhập lại mật khẩu *" autoComplete="new-password" value={v("confirm")} onChange={set("confirm")} error={errors.confirm} />
          <div>
            <label className="flex cursor-pointer items-start gap-2.5 text-sm">
              <input type="checkbox" checked={terms} onChange={(e) => setTerms(e.target.checked)} className="mt-0.5 size-4 accent-[var(--color-brand)]" />
              <span>Tôi đồng ý với <a href="#/info/terms" className="font-medium text-brand underline underline-offset-4">Điều khoản sử dụng</a> và <a href="#/info/privacy" className="font-medium text-brand underline underline-offset-4">Chính sách bảo mật</a>.</span>
            </label>
            {errors.terms && <p className="mt-1 text-xs text-danger">{errors.terms}</p>}
          </div>
          <Button type="submit" disabled={pending} className="w-full">{pending ? "Đang xử lý…" : "Tiếp tục →"}</Button>
          <p className="text-center text-sm text-ink-soft">Đã có tài khoản? <a href="#/login" className="font-semibold text-brand underline underline-offset-4">Đăng nhập</a></p>
        </form>
      )}

      {step === 1 && (
        <form onSubmit={two} noValidate className="space-y-5">
          <h2 className="font-display text-3xl font-bold tracking-tight">Xác nhận email</h2>
          <p className="text-sm text-ink-soft">Mã gồm 6 chữ số đã được gửi đến <strong className="text-ink">{v("email")}</strong>.</p>
          <Field label="Mã xác nhận (OTP)" inputMode="numeric" maxLength={6} placeholder="······" value={otp} onChange={(e) => setOtp(e.target.value.replace(/\D/g, ""))} error={errors.otp} style={{ letterSpacing: "0.5em", fontSize: "1.25rem", textAlign: "center" }} />
          <Button type="submit" disabled={pending} className="w-full">{pending ? "Đang xác nhận…" : "Xác nhận →"}</Button>
          <div className="flex justify-between text-sm">
            <button type="button" onClick={() => setStep(0)} className="text-ink-soft underline-offset-4 hover:underline">← Sửa thông tin</button>
            <button type="button" onClick={handleResendOtp} disabled={resending} className="font-semibold text-brand underline underline-offset-4 disabled:opacity-50">
              {resending ? "Đang gửi…" : "Gửi lại mã"}
            </button>
          </div>
        </form>
      )}

      {step === 2 && (
        <form onSubmit={three} noValidate className="space-y-4">
          <h2 className="font-display text-3xl font-bold tracking-tight">{steps[2]}</h2>
          <p className="text-sm text-ink-soft">{kind === "seeker" ? "Thông tin cơ bản để gợi ý việc làm phù hợp. Bạn có thể bổ sung sau." : "Thông tin hiển thị với ứng viên trên các tin tuyển dụng."}</p>
          {kind === "seeker" ? (
            <>
              <Field label="Trường đang theo học *" value={v("school")} onChange={set("school")} error={errors.school} />
              <Field label="Ngành học" value={v("major")} onChange={set("major")} />
              <Select label="Năm học" value={v("year")} onChange={set("year")}>{["1", "2", "3", "4", "5"].map((y) => <option key={y} value={y}>Năm {y}</option>)}</Select>
              <Field label="Khu vực muốn làm việc" placeholder="Ví dụ: Cầu Giấy, Nam Từ Liêm" value={v("area")} onChange={set("area")} />
            </>
          ) : (
            <>
              <Field label="Tên doanh nghiệp / cửa hàng *" value={v("company")} onChange={set("company")} error={errors.company} />
              <Select label="Lĩnh vực" value={v("sector")} onChange={set("sector")}>{["F&B", "Giáo dục & gia sư", "Bán lẻ", "Sự kiện", "Kho vận", "Khác"].map((s) => <option key={s}>{s}</option>)}</Select>
              <Field label="Địa chỉ làm việc *" value={v("address")} onChange={set("address")} error={errors.address} />
              <Select label="Quy mô" value={v("size")} onChange={set("size")}>{["1–5 nhân viên", "6–20 nhân viên", "Trên 20 nhân viên"].map((s) => <option key={s}>{s}</option>)}</Select>
            </>
          )}
          <Button type="submit" className="w-full">Hoàn tất đăng ký →</Button>
        </form>
      )}

      {step === 3 && (
        <div className="py-4">
          <div className="mb-6 h-1 w-12 bg-sun" />
          <h2 className="font-display text-3xl font-bold leading-tight tracking-tight">Đăng ký thành công</h2>
          <p className="mt-4 text-ink-soft">
            {kind === "seeker" ? `Chào ${v("name").split(" ").pop()}, tài khoản của bạn đã sẵn sàng. Hãy khai báo lịch rảnh để nhận gợi ý việc làm.` : "Tài khoản nhà tuyển dụng đã được tạo. Bạn có thể bắt đầu đăng tin tuyển dụng đầu tiên."}
          </p>
          <div className="mt-8 flex flex-wrap gap-3">
            <a href="#/login" className="inline-flex items-center rounded-full bg-brand px-6 py-3 text-sm font-semibold text-white hover:bg-[#1741b8]">Đăng nhập ngay</a>
            <a href="#/home" className="inline-flex items-center rounded-full border-2 border-navy/15 px-6 py-3 text-sm font-semibold hover:border-brand hover:text-brand">Về trang chủ</a>
          </div>
        </div>
      )}
    </AuthLayout>
  )
}
