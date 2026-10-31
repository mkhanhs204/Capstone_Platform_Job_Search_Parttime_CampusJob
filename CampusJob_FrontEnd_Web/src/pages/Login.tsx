import { useState } from "react"
import { actions } from "../store"
import { authApi, mapBackendRoleToFrontend, getErrorMessage } from "../api"
import { AuthLayout, Button, Field, NoteBar, PasswordField } from "../components/ui"
import GoogleSignIn from "../components/GoogleSignIn"
import type { AuthTokensResultDto } from "../api"

export default function Login({ next }: { next: string | null }) {
  const [email, setEmail] = useState("")
  const [password, setPassword] = useState("")
  const [remember, setRemember] = useState(false)
  const [role, setRole] = useState<"seeker" | "recruiter" | "manager" | "admin">("seeker")
  const [errors, setErrors] = useState<{ email?: string; password?: string }>({})
  const [formError, setFormError] = useState("")
  const [pending, setPending] = useState(false)
  const [done, setDone] = useState(false)

  function completeLogin(authResult: AuthTokensResultDto) {
    actions.setAuthSession(authResult)
    setDone(true)
    const userRole = mapBackendRoleToFrontend(authResult.user.role)
    const destinations: Record<string, string> = {
      schedule: "#/schedule", applications: "#/applications", saved: "#/applications?tab=saved",
      preferences: "#/preferences", notifications: "#/notifications", account: "#/account", me: "#/me",
    }
    const target = userRole === "recruiter" ? "#/r" : userRole === "admin" ? "#/a"
      : userRole === "manager" ? "#/m" : next?.startsWith("job/") ? `#/${next}`
      : (next && destinations[next]) || "#/me"
    window.location.hash = target
  }

  async function submit(e: React.FormEvent) {
    e.preventDefault()
    if (pending) return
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

      // 2. Lưu phiên đăng nhập & Access Token vào Store
      actions.setAuthSession(authResult)
      setDone(true)

      const userRole = mapBackendRoleToFrontend(authResult.user?.role)
      const map: Record<string, string> = {
        schedule: "#/schedule",
        applications: "#/applications",
        saved: "#/applications?tab=saved",
        preferences: "#/preferences",
        notifications: "#/notifications",
        account: "#/account",
        me: "#/me",
      }
      const target =
        userRole === "recruiter"
          ? "#/r"
          : userRole === "admin"
          ? "#/a"
          : userRole === "manager"
          ? "#/m"
          : next?.startsWith("job/")
          ? `#/${next}`
          : (next && map[next]) || "#/me"

      setTimeout(() => (window.location.hash = target), 800)
    } catch (err: any) {
      // Nếu kết nối backend thất bại do offline hoặc tài khoản demo, hỗ trợ đăng nhập demo nhanh
      const msg = getErrorMessage(err)
      if (msg.includes("Không thể kết nối đến máy chủ")) {
        const blockedMsg = actions.login(email, role)
        if (blockedMsg) return setFormError(blockedMsg)
        setDone(true)
        const map: Record<string, string> = {
          schedule: "#/schedule",
          applications: "#/applications",
          saved: "#/applications?tab=saved",
          preferences: "#/preferences",
          notifications: "#/notifications",
          account: "#/account",
          me: "#/me",
        }
        const target =
          role === "recruiter"
            ? "#/r"
            : role === "admin"
            ? "#/a"
            : role === "manager"
            ? "#/m"
            : next?.startsWith("job/")
            ? `#/${next}`
            : (next && map[next]) || "#/me"
        setTimeout(() => (window.location.hash = target), 800)
        return
      }
      setFormError(msg)
    } finally {
      setPending(false)
    }
  }

  const features = [
    ["Tìm kiếm và theo dõi cơ hội phù hợp", "Khám phá việc làm part-time, trợ giảng và ca làm linh hoạt theo thời khóa biểu sinh viên."],
    ["Quản lý hồ sơ và hoạt động tài khoản", "Theo dõi tiến độ ứng tuyển, lịch phỏng vấn và trạng thái phê duyệt hồ sơ theo thời gian thực."],
    ["Truy cập chức năng theo vai trò của bạn", "Hệ thống tự động phân quyền Người tìm việc, Nhà tuyển dụng hoặc Quản trị viên sau khi xác thực."],
  ]

  return (
    <AuthLayout
      left={
        <>
          <p className="mb-5 text-xs font-semibold uppercase tracking-[0.18em] text-brand">CJS · CampusJob System</p>
          <h1 className="font-display text-4xl font-bold leading-[1.1] tracking-tight sm:text-5xl">Chào mừng bạn quay trở lại</h1>
          <p className="mt-5 max-w-md text-lg leading-relaxed text-ink-soft">Đăng nhập để tiếp tục sử dụng các chức năng của CJS và quản lý hoạt động trên tài khoản của bạn.</p>
          <ol className="mt-10 divide-y divide-rule border-y border-rule">
            {features.map(([t, d], i) => (
              <li key={t} className="flex gap-5 py-5">
                <span className="font-display text-2xl leading-none text-sun-deep">{i + 1}</span>
                <div>
                  <h3 className="font-semibold">{t}</h3>
                  <p className="mt-1 text-sm leading-relaxed text-ink-soft">{d}</p>
                </div>
              </li>
            ))}
          </ol>
          <div className="mt-6"><NoteBar>Hệ thống bảo mật tài khoản chuẩn CJS. Thông tin phiên làm việc và xác thực đăng nhập được mã hóa an toàn.</NoteBar></div>
        </>
      }
    >
      <h2 className="font-display text-3xl font-bold tracking-tight">Đăng nhập</h2>
      <p className="mt-1.5 text-sm text-ink-soft">Nhập thông tin tài khoản để tiếp tục.</p>
      {next && !done && <p className="mt-4 rounded-2xl bg-sky px-4 py-2.5 text-sm">Bạn cần đăng nhập để sử dụng chức năng này.</p>}

      {done ? (
        <div className="mt-8 rounded-3xl border border-brand/30 bg-sky p-6">
          <p className="font-display text-xl">Đăng nhập thành công</p>
          <p className="mt-2 text-sm text-ink-soft">Đang chuyển bạn đến không gian làm việc của người tìm việc…</p>
          <a href="#/me" className="mt-5 inline-block text-sm font-semibold text-brand underline underline-offset-4">Vào hồ sơ của tôi</a>
        </div>
      ) : (
        <><form onSubmit={submit} noValidate className="mt-7 space-y-5">
          {formError && <p role="alert" className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger">{formError}</p>}
          <div role="radiogroup" aria-label="Vai trò đăng nhập (bản demo)" className="grid grid-cols-2 sm:grid-cols-4 gap-1 rounded-full bg-mist p-1 text-sm font-semibold">
            {([["seeker", "Sinh viên"], ["recruiter", "Nhà tuyển dụng"], ["manager", "Quản lý"], ["admin", "Quản trị"]] as const).map(([k, t]) => (
              <button key={k} type="button" role="radio" aria-checked={role === k} onClick={() => setRole(k)} className={`rounded-full py-2 transition-colors ${role === k ? "bg-white text-brand shadow" : "text-ink-soft"}`}>{t}</button>
            ))}
          </div>
          <Field label="Tên đăng nhập hoặc Email *" type="text" autoComplete="username" placeholder="Nhập tên đăng nhập hoặc email" value={email} onChange={(e) => setEmail(e.target.value)} error={errors.email} />
          <PasswordField label="Mật khẩu *" autoComplete="current-password" placeholder="Nhập mật khẩu" value={password} onChange={(e) => setPassword(e.target.value)} error={errors.password} />
          <div className="flex items-center justify-between text-sm">
            <label className="flex cursor-pointer items-center gap-2">
              <input type="checkbox" checked={remember} onChange={(e) => setRemember(e.target.checked)} className="size-4 accent-[var(--color-brand)]" />
              Ghi nhớ đăng nhập
            </label>
            <a href="#/forgot" className="font-medium underline-offset-4 hover:text-brand hover:underline">Quên mật khẩu?</a>
          </div>
          <Button type="submit" disabled={pending} className="w-full">{pending ? "Đang đăng nhập…" : "Đăng nhập →"}</Button>
        </form>
        <GoogleSignIn onSuccess={completeLogin} disabled={pending} /></>
      )}

      <p className="mt-6 text-center text-sm text-ink-soft">
        Chưa có tài khoản? <a href="#/register" className="font-semibold text-brand underline underline-offset-4">Đăng ký ngay</a>
      </p>
      <p className="mt-5 text-center text-xs leading-relaxed text-ink-soft">Hệ thống tự động nhận diện quyền hạn sinh viên, giảng viên hoặc đơn vị tuyển dụng tương ứng với tài khoản.</p>
    </AuthLayout>
  )
}
