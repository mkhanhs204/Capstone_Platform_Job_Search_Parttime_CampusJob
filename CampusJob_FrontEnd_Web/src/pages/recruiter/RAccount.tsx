import { useState } from "react"
import { RecruiterShell } from "../../components/recruiter"
import { Card } from "../../components/seeker"
import { Button, Field, PasswordField } from "../../components/ui"
import { actions, useStore } from "../../store"

export default function RAccount() {
  const { user } = useStore()
  const [f, setF] = useState({ name: user?.name ?? "", phone: user?.phone ?? "" })
  const [pe, setPe] = useState<Record<string, string>>({})
  const [ok, setOk] = useState(false)
  const [pw, setPw] = useState({ cur: "", next: "", again: "" })
  const [we, setWe] = useState<Record<string, string>>({})
  const [wok, setWok] = useState(false)
  if (!user) return null

  const saveProfile = (e: React.FormEvent) => {
    e.preventDefault()
    const n: Record<string, string> = {}
    if (!f.name.trim()) n.name = "Vui lòng nhập họ và tên."
    if (f.phone && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    setPe(n)
    setOk(!Object.keys(n).length)
    if (!Object.keys(n).length) actions.account(f)
  }
  const savePw = (e: React.FormEvent) => {
    e.preventDefault()
    const n: Record<string, string> = {}
    if (pw.cur.length < 6) n.cur = "Vui lòng nhập mật khẩu hiện tại."
    if (pw.next.length < 8) n.next = "Mật khẩu mới cần ít nhất 8 ký tự."
    else if (pw.next === pw.cur) n.next = "Mật khẩu mới phải khác mật khẩu hiện tại."
    if (pw.again !== pw.next) n.again = "Mật khẩu xác nhận chưa khớp."
    setWe(n)
    setWok(!Object.keys(n).length)
    if (!Object.keys(n).length) setPw({ cur: "", next: "", again: "" })
  }

  return (
    <RecruiterShell active="account" title="Tài khoản" intro="Thông tin người phụ trách tuyển dụng và bảo mật.">
      <div className="space-y-6">
        <Card title="Thông tin người phụ trách">
          <form onSubmit={saveProfile} noValidate className="grid gap-4 sm:grid-cols-2">
            <Field label="Họ và tên *" value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} error={pe.name} />
            <Field label="Email" value={user.email} disabled hint="Email dùng để đăng nhập, không thể thay đổi." />
            <Field label="Số điện thoại" value={f.phone} onChange={(e) => setF({ ...f, phone: e.target.value })} error={pe.phone} />
            <div className="flex items-center gap-4 sm:col-span-2">
              <Button type="submit">Lưu thay đổi</Button>
              <span role="status" className="text-sm font-semibold text-[#12793a]">{ok ? "Đã cập nhật thông tin." : ""}</span>
            </div>
          </form>
        </Card>
        <Card title="Đổi mật khẩu">
          <form onSubmit={savePw} noValidate className="grid max-w-md gap-4">
            <PasswordField label="Mật khẩu hiện tại" autoComplete="current-password" value={pw.cur} onChange={(e) => setPw({ ...pw, cur: e.target.value })} error={we.cur} />
            <PasswordField label="Mật khẩu mới" autoComplete="new-password" value={pw.next} onChange={(e) => setPw({ ...pw, next: e.target.value })} error={we.next} />
            <PasswordField label="Nhập lại mật khẩu mới" autoComplete="new-password" value={pw.again} onChange={(e) => setPw({ ...pw, again: e.target.value })} error={we.again} />
            {wok && <p role="status" className="rounded-2xl bg-mint px-4 py-2.5 text-sm font-semibold text-[#12793a]">Đổi mật khẩu thành công.</p>}
            <div><Button type="submit">Cập nhật mật khẩu</Button></div>
          </form>
        </Card>
        <Card>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div><p className="font-semibold">Đăng xuất</p><p className="text-sm text-ink-soft">Kết thúc phiên làm việc trên thiết bị này.</p></div>
            <Button variant="ghost" onClick={() => { actions.logout(); window.location.hash = "#/home" }}>Đăng xuất</Button>
          </div>
        </Card>
      </div>
    </RecruiterShell>
  )
}
