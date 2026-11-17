import { useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Card } from "../../components/seeker"
import { Button, PasswordField } from "../../components/ui"
import { authApi, getErrorMessage, getValidationErrors } from "../../api"
import { actions } from "../../store"

export default function Account() {
  const [pw, setPw] = useState({ cur: "", next: "", again: "" })
  const [e, setE] = useState<Record<string, string>>({})
  const [ok, setOk] = useState("")
  const [saving, setSaving] = useState(false)

  const isStrongPassword = (p: string) =>
    p.length >= 8 && /\d/.test(p) && /[^a-zA-Z0-9]/.test(p)

  const save = async (ev: React.FormEvent) => {
    ev.preventDefault()
    setOk("")
    const n: Record<string, string> = {}
    if (!pw.cur) n.cur = "Vui lòng nhập mật khẩu hiện tại."
    if (!pw.next) n.next = "Vui lòng nhập mật khẩu mới."
    else if (!isStrongPassword(pw.next)) {
      n.next = "Mật khẩu mới cần ít nhất 8 ký tự, bao gồm ít nhất 1 chữ số và 1 ký tự đặc biệt (VD: @, #, $, !)."
    } else if (pw.next === pw.cur) {
      n.next = "Mật khẩu mới phải khác mật khẩu hiện tại."
    }
    if (pw.again !== pw.next) n.again = "Mật khẩu xác nhận chưa khớp."
    setE(n)
    if (Object.keys(n).length || saving) return

    setSaving(true)
    try {
      const res = await authApi.changePassword({
        currentPassword: pw.cur,
        newPassword: pw.next,
        confirmNewPassword: pw.again,
        staySignedIn: true,
      })
      if (res.accessToken && res.stayedSignedIn) {
        localStorage.setItem("cjs_access_token", res.accessToken)
      }
      setOk(res.message || "Đổi mật khẩu thành công.")
      setPw({ cur: "", next: "", again: "" })
      setTimeout(() => setOk(""), 5000)
    } catch (err) {
      const fieldErrors = getValidationErrors(err)
      if (fieldErrors.currentpassword) {
        setE({ cur: fieldErrors.currentpassword })
      } else if (fieldErrors.newpassword) {
        setE({ next: fieldErrors.newpassword })
      } else if (fieldErrors.confirmnewpassword) {
        setE({ again: fieldErrors.confirmnewpassword })
      } else {
        setE({ cur: getErrorMessage(err) })
      }
    } finally {
      setSaving(false)
    }
  }

  return (
    <ManagerShell active="account" title="Tài khoản" intro="Bảo mật tài khoản quản lý.">
      <div className="space-y-6">
        <Card title="Đổi mật khẩu">
          <form onSubmit={save} noValidate className="grid max-w-md gap-4">
            <PasswordField label="Mật khẩu hiện tại" autoComplete="current-password" value={pw.cur} onChange={(x) => setPw({ ...pw, cur: x.target.value })} error={e.cur} />
            <PasswordField label="Mật khẩu mới" hint="Ít nhất 8 ký tự, gồm số và ký tự đặc biệt." autoComplete="new-password" value={pw.next} onChange={(x) => setPw({ ...pw, next: x.target.value })} error={e.next} />
            <PasswordField label="Nhập lại mật khẩu mới" autoComplete="new-password" value={pw.again} onChange={(x) => setPw({ ...pw, again: x.target.value })} error={e.again} />
            {ok && <p role="status" className="rounded-2xl bg-mint px-4 py-2.5 text-sm font-semibold text-[#12793a]">{ok}</p>}
            <div><Button type="submit" disabled={saving}>{saving ? "Đang cập nhật..." : "Cập nhật mật khẩu"}</Button></div>
          </form>
        </Card>
        <Card><div className="flex flex-wrap items-center justify-between gap-3"><div><p className="font-semibold">Đăng xuất</p><p className="text-sm text-ink-soft">Kết thúc phiên làm việc trên thiết bị này.</p></div><Button variant="ghost" onClick={() => { actions.logout(); window.location.hash = "#/home" }}>Đăng xuất</Button></div></Card>
      </div>
    </ManagerShell>
  )
}
