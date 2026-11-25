import { useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Card } from "../../components/seeker"
import { ConfirmDialog } from "../../components/ConfirmDialog"
import { Button, PasswordField } from "../../components/ui"
import { authApi, getErrorMessage, getValidationErrors } from "../../api"
import { actions } from "../../store"

export default function Account() {
  const [pw, setPw] = useState({ cur: "", next: "", again: "" })
  const [staySignedIn, setStaySignedIn] = useState(true)
  const [e, setE] = useState<Record<string, string>>({})
  const [ok, setOk] = useState("")
  const [saving, setSaving] = useState(false)
  const [confirmPwLogoutOpen, setConfirmPwLogoutOpen] = useState(false)

  const isStrongPassword = (p: string) =>
    p.length >= 8 && p.length <= 128 && /\d/.test(p) && /[^\p{L}\p{Nd}]/u.test(p)

  const save = async (ev?: React.FormEvent, skipConfirm = false) => {
    if (ev) ev.preventDefault()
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

    if (!staySignedIn && !skipConfirm) {
      setConfirmPwLogoutOpen(true)
      return
    }
    setConfirmPwLogoutOpen(false)
    setSaving(true)
    try {
      const res = await authApi.changePassword({
        currentPassword: pw.cur,
        newPassword: pw.next,
        confirmNewPassword: pw.again,
        staySignedIn,
      })
      if (res.accessToken && res.stayedSignedIn) {
        localStorage.setItem("cjs_access_token", res.accessToken)
        setOk(res.message || "Đổi mật khẩu thành công. Các phiên đăng nhập trên thiết bị khác đã được đăng xuất.")
      } else {
        const notice = res.message || "Đổi mật khẩu thành công. Vui lòng đăng nhập lại."
        setOk(notice)
        sessionStorage.setItem("cjs_auth_notice", notice)
        setTimeout(() => {
          localStorage.removeItem("cjs_access_token")
          localStorage.removeItem("cjs_user")
          window.dispatchEvent(new Event("cjs-session-expired"))
        }, 1200)
      }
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
            <label className="flex items-start gap-2.5 text-sm text-ink-soft cursor-pointer">
              <input
                type="checkbox"
                checked={staySignedIn}
                onChange={(ev) => setStaySignedIn(ev.target.checked)}
                className="mt-1 accent-[var(--color-brand)]"
              />
              <span>Duy trì đăng nhập trên thiết bị này (các thiết bị khác sẽ bị đăng xuất)</span>
            </label>
            {ok && <p role="status" className="rounded-2xl bg-mint px-4 py-2.5 text-sm font-semibold text-[#12793a]">{ok}</p>}
            <div><Button type="submit" disabled={saving}>{saving ? "Đang cập nhật..." : "Cập nhật mật khẩu"}</Button></div>
          </form>
        </Card>
        <Card><div className="flex flex-wrap items-center justify-between gap-3"><div><p className="font-semibold">Đăng xuất</p><p className="text-sm text-ink-soft">Kết thúc phiên làm việc trên thiết bị này.</p></div><Button variant="ghost" onClick={() => { actions.requestLogout("/#/home") }}>Đăng xuất</Button></div></Card>
      </div>
      <ConfirmDialog
        open={confirmPwLogoutOpen}
        title="Đổi mật khẩu & đăng xuất toàn bộ thiết bị?"
        description="Bạn đang tắt tùy chọn 'Duy trì đăng nhập trên thiết bị này'. Sau khi đổi mật khẩu, tất cả phiên đăng nhập (bao gồm thiết bị hiện tại) sẽ bị đăng xuất ngay lập tức."
        confirmLabel="Xác nhận đổi mật khẩu"
        cancelLabel="Hủy"
        tone="warning"
        busy={saving}
        onClose={() => setConfirmPwLogoutOpen(false)}
        onConfirm={() => void save(undefined, true)}
      />
    </ManagerShell>
  )
}
