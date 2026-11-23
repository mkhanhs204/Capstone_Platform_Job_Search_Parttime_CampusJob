import { useEffect, useState } from "react"
import { AuthLayout, Button, Field, NoteBar, PasswordField } from "../components/ui"
import { authApi, getErrorMessage, getValidationErrors } from "../api"

type Step = "email" | "sent" | "reset" | "done"

export default function Forgot() {
  const [step, setStep] = useState<Step>("email")
  const [email, setEmail] = useState("")
  const [otpCode, setOtpCode] = useState("")
  const [err, setErr] = useState("")
  const [serverError, setServerError] = useState("")
  const [infoMessage, setInfoMessage] = useState("")
  const [pw, setPw] = useState("")
  const [pw2, setPw2] = useState("")
  const [pwErr, setPwErr] = useState<{ a?: string; b?: string; otp?: string }>({})
  const [wait, setWait] = useState(60)
  const [pending, setPending] = useState(false)

  useEffect(() => {
    if ((step !== "sent" && step !== "reset") || wait <= 0) return
    const t = setTimeout(() => setWait(wait - 1), 1000)
    return () => clearTimeout(t)
  }, [step, wait])

  const rules = [
    ["Tối thiểu 8 ký tự (khuyến nghị 12 ký tự)", pw.length >= 8],
    ["Bao gồm ít nhất một chữ số (0–9)", /\d/.test(pw)],
    ["Bao gồm ít nhất một ký tự đặc biệt (!, @, #, $, ...)", /[^\p{L}\p{Nd}]/u.test(pw)],
  ] as const
  const isStrongPassword = (p: string) => p.length >= 8 && p.length <= 128 && /\d/.test(p) && /[^\p{L}\p{Nd}]/u.test(p)
  const strength = rules.filter((r) => r[1]).length + (pw.length >= 12 ? 1 : 0)
  const label = ["Chưa nhập", "Yếu", "Trung bình", "Mạnh"][pw ? Math.min(3, Math.max(1, strength)) : 0]

  const steps = [
    ["Xác nhận tài khoản", "Nhập email tài khoản CJS"],
    ["Đặt lại mật khẩu", "Nhập mã OTP & mật khẩu mới an toàn"],
  ]
  const cur = step === "email" || step === "sent" ? 0 : 1

  async function sendEmail(e: React.FormEvent) {
    e.preventDefault()
    if (!/^\S+@\S+\.\S+$/.test(email.trim())) return setErr("Vui lòng nhập email đã đăng ký đúng định dạng.")
    setErr("")
    setServerError("")
    setInfoMessage("")
    setPending(true)

    try {
      await authApi.forgotPassword({ email: email.trim() })
      setWait(60)
      setStep("sent")
    } catch (error) {
      setServerError(getErrorMessage(error))
    } finally {
      setPending(false)
    }
  }

  async function handleResendInstructions() {
    if (wait > 0 || pending) return
    setPending(true)
    setServerError("")
    setInfoMessage("")
    try {
      await authApi.forgotPassword({ email: email.trim() })
      setWait(60)
      setInfoMessage("Đã gửi lại mã OTP đặt lại mật khẩu đến email của bạn.")
    } catch (error) {
      setServerError(getErrorMessage(error))
    } finally {
      setPending(false)
    }
  }

  async function reset(e: React.FormEvent) {
    e.preventDefault()
    setServerError("")
    const n: typeof pwErr = {}
    if (!otpCode.trim() || !/^\d{6}$/.test(otpCode.trim())) n.otp = "Vui lòng nhập mã OTP gồm 6 chữ số đã gửi về email."
    if (!pw) n.a = "Vui lòng nhập mật khẩu mới."
    else if (!isStrongPassword(pw)) n.a = "Mật khẩu cần tối thiểu 8 ký tự, bao gồm ít nhất 1 chữ số và 1 ký tự đặc biệt (VD: @, #, $, !)."
    if (pw !== pw2) n.b = "Mật khẩu xác nhận chưa khớp."
    setPwErr(n)
    if (Object.keys(n).length || pending) return

    setPending(true)
    try {
      await authApi.resetPassword({
        email: email.trim(),
        otpCode: otpCode.trim(),
        newPassword: pw,
        confirmNewPassword: pw2,
      })
      setStep("done")
    } catch (error) {
      const fieldErrors = getValidationErrors(error)
      if (fieldErrors.newpassword) {
        setPwErr((prev) => ({
          ...prev,
          a: fieldErrors.newpassword.includes("special character") || fieldErrors.newpassword.includes("at least 8")
            ? "Mật khẩu cần tối thiểu 8 ký tự, bao gồm chữ số và ký tự đặc biệt."
            : fieldErrors.newpassword,
        }))
      }
      if (fieldErrors.otpcode) {
        setPwErr((prev) => ({ ...prev, otp: fieldErrors.otpcode }))
      }

      setServerError(getErrorMessage(error))
    } finally {
      setPending(false)
    }
  }

  const back = <a href="#/login" className="block text-center text-sm font-medium underline-offset-4 hover:text-brand hover:underline">← Quay lại đăng nhập</a>

  return (
    <AuthLayout
      left={
        <>
          <p className="mb-5 text-xs font-semibold uppercase tracking-[0.18em] text-brand">CJS · CampusJob</p>
          <h1 className="font-display text-4xl font-bold leading-[1.1] tracking-tight sm:text-5xl">{cur === 0 ? "Khôi phục mật khẩu" : "Đặt lại mật khẩu"}</h1>
          <p className="mt-5 max-w-md text-lg leading-relaxed text-ink-soft">
            {cur === 0 ? "Nhập email đã đăng ký với CJS. Chúng tôi sẽ gửi hướng dẫn để bạn đặt lại mật khẩu." : "Tạo mật khẩu mới cho tài khoản CJS của bạn."}
          </p>
          <ol className="mt-10 space-y-0">
            {steps.map(([t, d], i) => {
              const state = step === "done" || i < cur ? "Hoàn tất" : i === cur ? "Hiện tại" : "Tiếp theo"
              return (
                <li key={t} className={`flex items-start gap-4 border-t border-rule py-5 ${i > cur ? "opacity-55" : ""}`}>
                  <span className={`grid size-8 shrink-0 place-items-center rounded-full text-sm font-semibold ${i <= cur ? "bg-brand text-snow" : "border border-rule"}`}>{i + 1}</span>
                  <div className="flex-1">
                    <h3 className="font-semibold">{t}</h3>
                    <p className="text-sm text-ink-soft">{d}</p>
                  </div>
                  <span className="rounded bg-mist px-2 py-0.5 text-[10px] font-semibold uppercase tracking-wider">{state}</span>
                </li>
              )
            })}
          </ol>
          <ul className="mt-4 space-y-4 border-t border-rule pt-6 text-sm">
            <li><strong className="block">Bảo mật tài khoản đa lớp</strong><span className="text-ink-soft">Liên kết xác thực an toàn chỉ gửi về email hợp lệ đã được xác minh trên hệ thống.</span></li>
            <li><strong className="block">Thời hạn mã OTP 5 phút</strong><span className="text-ink-soft">Mã khôi phục có hiệu lực giới hạn 5 phút nhằm bảo vệ thông tin cá nhân.</span></li>
            <li><strong className="block">Không chia sẻ thông tin</strong><span className="text-ink-soft">CJS không bao giờ yêu cầu bạn cung cấp mật khẩu qua điện thoại hoặc tin nhắn.</span></li>
          </ul>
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

      {step === "email" && (
        <form onSubmit={sendEmail} noValidate className="space-y-5">
          <h2 className="font-display text-3xl font-bold tracking-tight">Quên mật khẩu</h2>
          <p className="text-sm text-ink-soft">Nhập email để nhận mã xác nhận đặt lại mật khẩu.</p>
          <Field label="Email *" type="email" placeholder="student@university.edu.vn" value={email} onChange={(e) => setEmail(e.target.value)} error={err} />
          <Button type="submit" disabled={pending} className="w-full">{pending ? "Đang gửi…" : "Gửi hướng dẫn →"}</Button>
          {back}
        </form>
      )}

      {step === "sent" && (
        <div className="space-y-5">
          <h2 className="font-display text-3xl font-bold tracking-tight">Mã OTP đã được gửi</h2>
          <p className="text-sm text-ink-soft">Vui lòng kiểm tra hộp thư của bạn để lấy mã OTP đặt lại mật khẩu.</p>
          <div className="rounded-2xl border border-rule bg-snow p-4">
            <p className="text-xs text-ink-soft">Email nhận hướng dẫn:</p>
            <p className="font-semibold break-all">{email}</p>
          </div>
          <NoteBar><strong className="text-ink">Lưu ý bảo mật:</strong> Mã OTP có hiệu lực trong 5 phút. Không chia sẻ mã này cho bất kỳ ai.</NoteBar>
          <Button className="w-full" onClick={() => setStep("reset")}>Tiếp tục nhập mã OTP & mật khẩu mới →</Button>
          <p className="text-center text-xs text-ink-soft">
            {wait > 0 ? `Gửi lại mã (${wait}s)` : <button type="button" onClick={handleResendInstructions} disabled={pending} className="font-semibold text-brand underline underline-offset-4">Gửi lại mã</button>}
          </p>
          <div className="border-t border-rule pt-4">{back}</div>
        </div>
      )}

      {step === "reset" && (
        <form onSubmit={reset} noValidate className="space-y-5">
          <h2 className="font-display text-3xl font-bold tracking-tight">Tạo mật khẩu mới</h2>
          <p className="text-sm text-ink-soft">Nhập mã OTP 6 số nhận được từ email và thiết lập mật khẩu mới.</p>
          <div className="flex items-center justify-between gap-2 text-sm">
            <p className="truncate"><span className="text-ink-soft">Tài khoản thao tác:</span> <strong>{email}</strong></p>
            <button
              type="button"
              onClick={() => {
                setOtpCode("")
                setPwErr({})
                setServerError("")
                setInfoMessage("")
                setStep("email")
              }}
              className="shrink-0 text-xs font-semibold text-brand underline underline-offset-4"
            >
              Đổi email
            </button>
          </div>
          
          <Field
            label="Mã xác nhận (OTP 6 số) *"
            placeholder="······"
            maxLength={6}
            value={otpCode}
            onChange={(e) => setOtpCode(e.target.value.replace(/\D/g, ""))}
            error={pwErr.otp}
            style={{ letterSpacing: "0.3em", fontSize: "1.25rem", textAlign: "center" }}
          />

          <PasswordField label="Mật khẩu mới *" placeholder="Nhập mật khẩu mới" autoComplete="new-password" value={pw} onChange={(e) => setPw(e.target.value)} error={pwErr.a} />
          <div>
            <div className="flex gap-1">{[1, 2, 3].map((i) => <span key={i} className={`h-1 flex-1 rounded ${pw && strength >= i ? (strength === 1 ? "bg-danger" : "bg-brand") : "bg-rule"}`} />)}</div>
            <p className="mt-1 text-right text-xs text-ink-soft">Độ mạnh: {label}</p>
          </div>
          <ul className="space-y-1.5 text-sm">
            {rules.map(([t, ok]) => (
              <li key={t} className={`flex items-center gap-2 ${ok ? "text-brand" : "text-ink-soft"}`}>
                <span className={`size-3.5 rounded-full border ${ok ? "border-brand bg-brand" : "border-ink-soft/50"}`} />{t}
              </li>
            ))}
          </ul>
          <PasswordField label="Xác nhận mật khẩu mới *" placeholder="Nhập lại mật khẩu mới" autoComplete="new-password" value={pw2} onChange={(e) => setPw2(e.target.value)} error={pwErr.b} />
          <Button type="submit" disabled={pending} className="w-full">{pending ? "Đang cập nhật…" : "Đặt lại mật khẩu →"}</Button>
          <p className="text-center text-xs text-ink-soft">
            {wait > 0 ? `Gửi lại mã OTP (${wait}s)` : <button type="button" onClick={handleResendInstructions} disabled={pending} className="font-semibold text-brand underline underline-offset-4">Gửi lại mã OTP</button>}
          </p>
          {back}
        </form>
      )}

      {step === "done" && (
        <div className="space-y-5 text-center">
          <p className="inline-block rounded-full bg-sky px-3 py-1 text-[11px] font-semibold uppercase tracking-widest text-brand">Hoàn tất quy trình 2/2 bước</p>
          <h2 className="font-display text-3xl font-bold tracking-tight">Đặt lại mật khẩu thành công</h2>
          <p className="text-sm leading-relaxed text-ink-soft">Mật khẩu của bạn đã được cập nhật thành công. Hãy đăng nhập bằng mật khẩu mới để tiếp tục sử dụng hệ thống.</p>
          <dl className="space-y-2 rounded-2xl bg-snow p-4 text-left text-sm">
            <div className="flex justify-between gap-3"><dt className="text-ink-soft">Tài khoản</dt><dd className="font-medium break-all">{email}</dd></div>
            <div className="flex justify-between gap-3"><dt className="text-ink-soft">Trạng thái</dt><dd className="font-medium">Mật khẩu mới đã lưu</dd></div>
            <div className="flex justify-between gap-3"><dt className="text-ink-soft">Thời gian</dt><dd className="font-mono">Vừa xong · {new Date().toLocaleTimeString("vi-VN")}</dd></div>
          </dl>
          <a href="#/login" className="inline-flex w-full items-center justify-center rounded-2xl bg-brand px-5 py-3 text-sm font-semibold text-snow hover:bg-navy">Đăng nhập ngay →</a>
          <a href="#/home" className="block text-sm underline underline-offset-4">Quay lại trang chủ CJS</a>
          <NoteBar>Vì lý do bảo mật, tất cả các phiên đăng nhập trước đó trên các thiết bị khác đã được tự động đăng xuất.</NoteBar>
        </div>
      )}
    </AuthLayout>
  )
}
