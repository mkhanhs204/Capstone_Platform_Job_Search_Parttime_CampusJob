import { useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Card } from "../../components/seeker"
import { Button, PasswordField } from "../../components/ui"
import { actions } from "../../store"

export default function Account() {
  const [pw, setPw] = useState({ cur: "", next: "", again: "" })
  const [e, setE] = useState<Record<string, string>>({})
  const [ok, setOk] = useState(false)
  const save = (ev: React.FormEvent) => {
    ev.preventDefault()
    const n: Record<string, string> = {}
    if (pw.cur.length < 6) n.cur = "Vui lòng nhập mật khẩu hiện tại."
    if (pw.next.length < 8) n.next = "Mật khẩu mới cần ít nhất 8 ký tự."
    else if (pw.next === pw.cur) n.next = "Mật khẩu mới phải khác mật khẩu hiện tại."
    if (pw.again !== pw.next) n.again = "Mật khẩu xác nhận chưa khớp."
    setE(n)
    setOk(!Object.keys(n).length)
    if (!Object.keys(n).length) setPw({ cur: "", next: "", again: "" })
  }
  return (
    <ManagerShell active="account" title="Tài khoản" intro="Bảo mật tài khoản quản lý.">
      <div className="space-y-6">
        <Card title="Đổi mật khẩu">
          <form onSubmit={save} noValidate className="grid max-w-md gap-4">
            <PasswordField label="Mật khẩu hiện tại" autoComplete="current-password" value={pw.cur} onChange={(x) => setPw({ ...pw, cur: x.target.value })} error={e.cur} />
            <PasswordField label="Mật khẩu mới" autoComplete="new-password" value={pw.next} onChange={(x) => setPw({ ...pw, next: x.target.value })} error={e.next} />
            <PasswordField label="Nhập lại mật khẩu mới" autoComplete="new-password" value={pw.again} onChange={(x) => setPw({ ...pw, again: x.target.value })} error={e.again} />
            {ok && <p role="status" className="rounded-2xl bg-mint px-4 py-2.5 text-sm font-semibold text-[#12793a]">Đổi mật khẩu thành công.</p>}
            <div><Button type="submit">Cập nhật mật khẩu</Button></div>
          </form>
        </Card>
        <Card><div className="flex flex-wrap items-center justify-between gap-3"><div><p className="font-semibold">Đăng xuất</p><p className="text-sm text-ink-soft">Kết thúc phiên làm việc trên thiết bị này.</p></div><Button variant="ghost" onClick={() => { actions.logout(); window.location.hash = "#/home" }}>Đăng xuất</Button></div></Card>
      </div>
    </ManagerShell>
  )
}
