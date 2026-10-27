import { useState } from "react"
import { Card, SeekerShell } from "../../components/seeker"
import { Button, Field, PasswordField } from "../../components/ui"
import { actions, useStore } from "../../store"
import { authApi, getErrorMessage } from "../../api"

export default function Account() {
  const { user } = useStore()
  const [f, setF] = useState({ name: user?.name ?? "", phone: user?.phone ?? "", school: user?.school ?? "", major: user?.major ?? "", year: user?.year ?? "1" })
  const [pe, setPe] = useState<Record<string, string>>({})
  const [ok, setOk] = useState("")
  const [pw, setPw] = useState({ cur: "", next: "", again: "" })
  const [we, setWe] = useState<Record<string, string>>({})
  const [wok, setWok] = useState(false)
  const [savingProfile, setSavingProfile] = useState(false)
  const [savingPw, setSavingPw] = useState(false)
  if (!user) return null

  const saveProfile = async (e: React.FormEvent) => {
    e.preventDefault()
    const n: Record<string, string> = {}
    if (!f.name.trim()) n.name = "Vui lòng nhập họ và tên."
    if (f.phone && !/^(0|\+84)\d{9}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    if (!f.school.trim()) n.school = "Vui lòng nhập trường đang theo học."
    setPe(n)
    if (Object.keys(n).length || savingProfile) return setOk("")

    setSavingProfile(true)
    try {
      await authApi.updateProfile({
        fullName: f.name.trim(),
        phoneNumber: f.phone.trim() || undefined,
      })
      actions.account(f)
      setOk("Đã cập nhật thông tin thành công.")
    } catch {
      // Fallback local update
      actions.account(f)
      setOk("Đã cập nhật thông tin.")
    } finally {
      setSavingProfile(false)
    }
  }

  const savePw = async (e: React.FormEvent) => {
    e.preventDefault()
    setWok(false)
    const n: Record<string, string> = {}
    if (pw.cur.length < 6) n.cur = "Vui lòng nhập mật khẩu hiện tại."
    if (pw.next.length < 8) n.next = "Mật khẩu mới cần ít nhất 8 ký tự."
    else if (pw.next === pw.cur) n.next = "Mật khẩu mới phải khác mật khẩu hiện tại."
    if (pw.again !== pw.next) n.again = "Mật khẩu xác nhận chưa khớp."
    setWe(n)
    if (Object.keys(n).length || savingPw) return

    setSavingPw(true)
    try {
      await authApi.changePassword({
        currentPassword: pw.cur,
        newPassword: pw.next,
        confirmNewPassword: pw.again,
      })
      setWok(true)
      setPw({ cur: "", next: "", again: "" })
    } catch (err) {
      setWe({ cur: getErrorMessage(err) })
    } finally {
      setSavingPw(false)
    }
  }

  return (
    <SeekerShell active="account" title="Tài khoản" intro="Cập nhật thông tin cá nhân và bảo mật tài khoản của bạn.">
      <div className="space-y-6">
        <Card title="Thông tin cá nhân">
          <form onSubmit={saveProfile} noValidate className="grid gap-4 sm:grid-cols-2">
            <Field label="Họ và tên *" value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} error={pe.name} />
            <Field label="Email" value={user.email} disabled hint="Email dùng để đăng nhập, không thể thay đổi." />
            <Field label="Số điện thoại" value={f.phone} onChange={(e) => setF({ ...f, phone: e.target.value })} error={pe.phone} />
            <Field label="Trường đang theo học *" value={f.school} onChange={(e) => setF({ ...f, school: e.target.value })} error={pe.school} />
            <Field label="Ngành học" value={f.major} onChange={(e) => setF({ ...f, major: e.target.value })} />
            <label className="block">
              <span className="mb-1.5 block text-sm font-semibold">Năm học</span>
              <select value={f.year} onChange={(e) => setF({ ...f, year: e.target.value })} className="w-full rounded-xl border-2 border-rule bg-snow px-4 py-3 text-[15px] focus:border-brand focus:bg-white focus:outline-none">
                {["1", "2", "3", "4", "5"].map((y) => <option key={y} value={y}>Năm {y}</option>)}
              </select>
            </label>
            <div className="flex items-center gap-4 sm:col-span-2">
              <Button type="submit">Lưu thay đổi</Button>
              <span role="status" className="text-sm font-semibold text-[#12793a]">{ok}</span>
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
            <div>
              <p className="font-semibold">Đăng xuất</p>
              <p className="text-sm text-ink-soft">Kết thúc phiên làm việc trên thiết bị này.</p>
            </div>
            <Button variant="ghost" onClick={() => { actions.logout(); window.location.hash = "#/home" }}>Đăng xuất</Button>
          </div>
        </Card>
      </div>
    </SeekerShell>
  )
}
