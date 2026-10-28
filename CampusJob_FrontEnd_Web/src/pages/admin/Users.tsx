import { useState } from "react"
import { AdminShell, roleLabel, statusLabel } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Empty, Modal, areaCls } from "../../components/seeker"
import { Button, Field, PasswordField } from "../../components/ui"
import { aactions, useStore, type AcctStatus, type SysUser } from "../../store"

const settable: AcctStatus[] = ["ACTIVE", "SUSPENDED", "BLOCKED", "DEACTIVATED"]
const needReason = (s: AcctStatus) => s === "SUSPENDED" || s === "BLOCKED"
const roles: SysUser["role"][] = ["JOBSEEKER", "RECRUITER", "MANAGER"]
const mail = /^\S+@\S+\.\S+$/

export default function Users() {
  const { admin: a } = useStore()
  const [q, setQ] = useState("")
  const [role, setRole] = useState<"" | SysUser["role"]>("")
  const [st, setSt] = useState<"" | AcctStatus>("")
  const [page, setPage] = useState(1)
  const [view, setView] = useState<number | null>(null)
  const [mode, setMode] = useState<null | "create" | "edit" | "status">(null)

  const list = a.users.filter((u) => (!role || u.role === role) && (!st || u.status === st) && `${u.name} ${u.username} ${u.email}`.toLowerCase().includes(q.trim().toLowerCase()))
  const per = 6
  const pages = Math.max(1, Math.ceil(list.length / per))
  const p = Math.min(page, pages)
  const rows = list.slice((p - 1) * per, p * per)
  const target = a.users.find((u) => u.id === view)

  return (
    <AdminShell active="users" title="Quản lý người dùng" intro="Quản trị tài khoản Sinh viên, Nhà tuyển dụng và Quản lý. Tài khoản System Admin không hiển thị và không thể chỉnh sửa." action={<Button variant="accent" onClick={() => { setView(null); setMode("create") }}>Tạo tài khoản</Button>}>
      <div className="mb-5 flex flex-wrap gap-3">
        <input aria-label="Tìm tài khoản" placeholder="Tìm theo tên, tên đăng nhập, email…" value={q} onChange={(e) => { setQ(e.target.value); setPage(1) }} className={`${areaCls} !w-full sm:!w-72`} />
        <select aria-label="Lọc vai trò" value={role} onChange={(e) => { setRole(e.target.value as typeof role); setPage(1) }} className={`${areaCls} !w-auto`}>
          <option value="">Mọi vai trò</option>{roles.map((r) => <option key={r} value={r}>{roleLabel[r]}</option>)}
        </select>
        <select aria-label="Lọc trạng thái" value={st} onChange={(e) => { setSt(e.target.value as typeof st); setPage(1) }} className={`${areaCls} !w-auto`}>
          <option value="">Mọi trạng thái</option>{(Object.keys(statusLabel) as AcctStatus[]).map((s) => <option key={s} value={s}>{statusLabel[s][0]}</option>)}
        </select>
      </div>

      {rows.length ? (
        <Card className="!p-0 overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[640px] text-left text-sm">
              <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-5 py-3">Tài khoản</th><th>Vai trò</th><th>Ngày tạo</th><th>Trạng thái</th><th className="px-5 text-right">Thao tác</th></tr></thead>
              <tbody className="divide-y divide-rule">
                {rows.map((u) => (
                  <tr key={u.id}>
                    <td className="px-5 py-3"><span className="block font-semibold">{u.name}</span><span className="text-xs text-ink-soft">{u.username} · {u.email}</span></td>
                    <td>{roleLabel[u.role]}</td><td>{u.created}</td><td><Pill t={statusLabel[u.status]} /></td>
                    <td className="px-5 text-right"><button onClick={() => { setView(u.id); setMode(null) }} className="font-semibold text-brand hover:underline">Chi tiết</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      ) : <Empty title="Không tìm thấy tài khoản" text="Thử bỏ bớt bộ lọc hoặc đổi từ khóa." href="#/a/users" cta="Xóa bộ lọc" />}

      {pages > 1 && (
        <div className="mt-5 flex items-center justify-center gap-3 text-sm">
          <Button variant="ghost" className="!px-4 !py-1.5" disabled={p === 1} onClick={() => setPage(p - 1)}>Trước</Button>
          <span>Trang {p}/{pages}</span>
          <Button variant="ghost" className="!px-4 !py-1.5" disabled={p === pages} onClick={() => setPage(p + 1)}>Sau</Button>
        </div>
      )}

      {target && !mode && (
        <Modal title="Chi tiết tài khoản" onClose={() => setView(null)}>
          <div className="flex items-center justify-between gap-3"><p className="font-display text-xl font-bold text-navy">{target.name}</p><Pill t={statusLabel[target.status]} /></div>
          <dl className="mt-4 grid gap-3 text-sm sm:grid-cols-2">
            {[["Tên đăng nhập", target.username], ["Vai trò", roleLabel[target.role]], ["Email", target.email], ["Điện thoại", target.phone || "—"], ["Ngày tạo", target.created], ["Thông tin hồ sơ", target.detail]].map(([k, v]) => <div key={k}><dt className="text-ink-soft">{k}</dt><dd className="font-medium">{v}</dd></div>)}
          </dl>
          {target.reason && <p className="mt-4 rounded-2xl bg-snow p-3 text-sm"><b>Lý do gần nhất:</b> {target.reason}</p>}
          <div className="mt-6 flex justify-end gap-3"><Button variant="ghost" onClick={() => setMode("edit")}>Chỉnh sửa</Button><Button onClick={() => setMode("status")}>Đổi trạng thái</Button></div>
        </Modal>
      )}
      {mode === "create" && <CreateForm onClose={() => setMode(null)} />}
      {mode === "edit" && target && <EditForm u={target} onClose={() => setMode(null)} />}
      {mode === "status" && target && <StatusForm u={target} onClose={() => setMode(null)} />}
    </AdminShell>
  )
}

function CreateForm({ onClose }: { onClose: () => void }) {
  const [f, setF] = useState({ username: "", name: "", email: "", phone: "", role: "JOBSEEKER" as SysUser["role"], status: "ACTIVE" as AcctStatus, pw: "" })
  const [e, setE] = useState<Record<string, string>>({})
  const submit = (ev: React.FormEvent) => {
    ev.preventDefault()
    const n: Record<string, string> = {}
    if (!/^[a-z0-9._]{3,}$/i.test(f.username)) n.username = "Ít nhất 3 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới."
    if (!f.name.trim()) n.name = "Vui lòng nhập họ tên."
    if (!mail.test(f.email)) n.email = "Email chưa đúng định dạng."
    if (f.phone && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    if (f.pw.length < 8) n.pw = "Mật khẩu ban đầu cần ít nhất 8 ký tự."
    if (!Object.keys(n).length) { const err = aactions.createUser({ username: f.username, name: f.name.trim(), email: f.email, phone: f.phone, role: f.role, status: f.status }); if (err) n[err.includes("Email") ? "email" : "username"] = err; else return onClose() }
    setE(n)
  }
  return (
    <Modal title="Tạo tài khoản" onClose={onClose}>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        <Field label="Tên đăng nhập *" value={f.username} onChange={(x) => setF({ ...f, username: x.target.value })} error={e.username} />
        <Field label="Họ và tên *" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email *" type="email" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <label className="block"><span className="mb-1.5 block text-sm font-semibold">Vai trò</span><select value={f.role} onChange={(x) => setF({ ...f, role: x.target.value as SysUser["role"] })} className={areaCls}>{roles.map((r) => <option key={r} value={r}>{roleLabel[r]}</option>)}</select></label>
        <label className="block"><span className="mb-1.5 block text-sm font-semibold">Trạng thái ban đầu</span><select value={f.status} onChange={(x) => setF({ ...f, status: x.target.value as AcctStatus })} className={areaCls}>{(["ACTIVE", "PENDING_VERIFICATION"] as const).map((s) => <option key={s} value={s}>{statusLabel[s][0]}</option>)}</select></label>
        <div className="sm:col-span-2"><PasswordField label="Mật khẩu ban đầu *" autoComplete="new-password" value={f.pw} onChange={(x) => setF({ ...f, pw: x.target.value })} error={e.pw} /></div>
        <div className="flex justify-end gap-3 sm:col-span-2"><Button type="button" variant="ghost" onClick={onClose}>Hủy</Button><Button type="submit">Tạo tài khoản</Button></div>
      </form>
    </Modal>
  )
}

function EditForm({ u, onClose }: { u: SysUser; onClose: () => void }) {
  const [f, setF] = useState({ name: u.name, phone: u.phone, email: u.email, role: u.role })
  const [e, setE] = useState<Record<string, string>>({})
  const submit = (ev: React.FormEvent) => {
    ev.preventDefault()
    const n: Record<string, string> = {}
    if (!f.name.trim()) n.name = "Vui lòng nhập họ tên."
    if (!mail.test(f.email)) n.email = "Email chưa đúng định dạng."
    if (f.phone && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    if (!Object.keys(n).length) { const err = aactions.editUser(u.id, { ...f, name: f.name.trim() }); if (err) n.email = err; else return onClose() }
    setE(n)
  }
  return (
    <Modal title="Chỉnh sửa tài khoản" onClose={onClose}>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        <Field label="Tên đăng nhập" value={u.username} disabled hint="Không thể thay đổi." />
        <Field label="Họ và tên *" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email *" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <label className="block sm:col-span-2"><span className="mb-1.5 block text-sm font-semibold">Vai trò</span><select value={f.role} onChange={(x) => setF({ ...f, role: x.target.value as SysUser["role"] })} className={areaCls}>{roles.map((r) => <option key={r} value={r}>{roleLabel[r]}</option>)}</select></label>
        <div className="flex justify-end gap-3 sm:col-span-2"><Button type="button" variant="ghost" onClick={onClose}>Hủy</Button><Button type="submit">Lưu thay đổi</Button></div>
      </form>
    </Modal>
  )
}

function StatusForm({ u, onClose }: { u: SysUser; onClose: () => void }) {
  const options = settable.filter((s) => s !== u.status)
  const [s, setS] = useState<AcctStatus>(options[0])
  const [reason, setReason] = useState("")
  const [err, setErr] = useState("")
  const go = () => {
    if (needReason(s) && !reason.trim()) return setErr("Vui lòng nhập lý do khi chặn hoặc tạm khóa.")
    aactions.setStatus(u.id, s, reason.trim())
    onClose()
  }
  return (
    <Modal title="Đổi trạng thái tài khoản" onClose={onClose}>
      <p className="text-sm text-ink-soft"><b className="text-ink">{u.name}</b> · {roleLabel[u.role]} · hiện {statusLabel[u.status][0].toLowerCase()}</p>
      <div role="radiogroup" className="mt-4 grid gap-2">
        {options.map((o) => (
          <label key={o} className={`flex cursor-pointer items-center gap-3 rounded-2xl border-2 px-4 py-2.5 text-sm font-medium ${s === o ? "border-brand bg-sky" : "border-rule"}`}>
            <input type="radio" name="st" checked={s === o} onChange={() => setS(o)} className="accent-[var(--color-brand)]" />{statusLabel[o][0]}
          </label>
        ))}
      </div>
      <label className="mt-4 block"><span className="mb-1.5 block text-sm font-semibold">Lý do {needReason(s) ? "*" : "(không bắt buộc)"}</span><textarea rows={3} value={reason} onChange={(x) => setReason(x.target.value)} className={areaCls} /></label>
      {err && <p role="alert" className="mt-2 text-xs text-danger">{err}</p>}
      {(s === "BLOCKED" || s === "SUSPENDED") && <p className="mt-3 rounded-2xl bg-pink px-4 py-2.5 text-sm font-semibold text-[#b4235a]">Người dùng sẽ không thể đăng nhập sau khi bạn xác nhận.</p>}
      <div className="mt-6 flex justify-end gap-3"><Button variant="ghost" onClick={onClose}>Hủy</Button><Button onClick={go}>Xác nhận</Button></div>
    </Modal>
  )
}
