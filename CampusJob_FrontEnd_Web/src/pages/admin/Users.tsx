import { useEffect, useState, type ReactNode } from "react"
import { AdminShell, roleLabel, statusLabel } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Empty, Modal, areaCls } from "../../components/seeker"
import { Button, Field, PasswordField } from "../../components/ui"
import { aactions, useStore, type AcctStatus, type SysUser } from "../../store"

const roles: SysUser["role"][] = ["JOBSEEKER", "RECRUITER", "MANAGER"]
const mail = /^\S+@\S+\.\S+$/

const roleTone: Record<SysUser["role"], string> = { JOBSEEKER: "bg-sky text-brand", RECRUITER: "bg-lilac text-[#5b34c9]", MANAGER: "bg-butter text-[#8a6a00]" }
const icons = {
  user: <><circle cx="12" cy="8" r="3.5" /><path d="M5 20c1-4 3.6-6 7-6s6 2 7 6" /></>,
  building: <><path d="M4 20V6l8-3v17M12 9h8v11M8 8h.01M8 12h.01M8 16h.01M16 13h.01M16 17h.01M2 20h20" /></>,
  shield: <><path d="M12 3 5 6v5c0 4.8 2.9 8.2 7 10 4.1-1.8 7-5.2 7-10V6l-7-3Z" /><path d="m9 12 2 2 4-4" /></>,
  eye: <><path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12Z" /><circle cx="12" cy="12" r="3" /></>,
  edit: <><path d="M4 20h4L19 9l-4-4L4 16v4Z" /><path d="m13 7 4 4" /></>,
  lock: <><rect x="5" y="11" width="14" height="9" rx="2" /><path d="M8 11V8a4 4 0 0 1 8 0v3" /></>,
  unlock: <><rect x="5" y="11" width="14" height="9" rx="2" /><path d="M8 11V8a4 4 0 0 1 7.5-2" /></>,
  plus: <><circle cx="9" cy="8" r="3" /><path d="M3.5 19c.8-3.4 2.7-5 5.5-5 1.6 0 2.9.5 3.9 1.6M18 13v6M15 16h6" /></>,
  clock: <><circle cx="12" cy="12" r="8" /><path d="M12 8v4l3 2" /></>,
  search: <><circle cx="11" cy="11" r="6" /><path d="m16 16 4 4" /></>,
  check: <path d="m5 12 4 4 10-10" />,
}
type IconKey = keyof typeof icons
const Ico = ({ n, c = "size-4" }: { n: IconKey; c?: string }) => <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{icons[n]}</svg>
const roleIcon = (r: SysUser["role"]): IconKey => (r === "RECRUITER" ? "building" : r === "MANAGER" ? "shield" : "user")
const stamp = (u: SysUser, h: string) => `${u.created} ${h}`

export default function Users() {
  const { admin: a } = useStore()
  const [q, setQ] = useState("")
  const [role, setRole] = useState<"" | SysUser["role"]>("")
  const [st, setSt] = useState<"" | AcctStatus>("")
  const [page, setPage] = useState(1)
  const [view, setView] = useState<number | null>(null)
  const [mode, setMode] = useState<null | "create" | "edit" | "status">(null)

  const list = a.users.filter((u) => (!role || u.role === role) && (!st || u.status === st) && `${u.name} ${u.username} ${u.email} #USR-${u.id}`.toLowerCase().includes(q.trim().toLowerCase()))
  const per = 5
  const pages = Math.max(1, Math.ceil(list.length / per))
  const p = Math.min(page, pages)
  const rows = list.slice((p - 1) * per, p * per)
  const target = a.users.find((u) => u.id === view)
  const total = a.users.length || 1
  const count = (f: (u: SysUser) => boolean) => a.users.filter(f).length
  const active = count((u) => u.status === "ACTIVE")
  const locked = count((u) => u.status === "BLOCKED" || u.status === "SUSPENDED")
  const pending = count((u) => u.status === "PENDING_VERIFICATION")
  const managers = count((u) => u.role === "MANAGER")
  const pct = (n: number) => `${((n / total) * 100).toLocaleString("vi-VN", { maximumFractionDigits: 1 })}%`
  const open = (id: number, m: typeof mode = null) => { setView(id); setMode(m) }
  const kpis: [string, number, string, IconKey, string][] = [
    ["Hoạt động", active, `${pct(active)} tổng tài khoản`, "check", "bg-mint"],
    ["Đã khóa", locked, "Tạm khóa hoặc bị chặn", "lock", "bg-pink"],
    ["Chờ xác minh", pending, "Chủ yếu tài khoản mới", "clock", "bg-butter"],
    ["Quản lý", managers, `${pct(managers)} tổng tài khoản`, "shield", "bg-lilac"],
  ]

  return (
    <AdminShell active="users" title="Quản lý người dùng" intro="Tạo, cập nhật, khóa tài khoản và kiểm soát quyền theo vai trò Quản lý, Nhà tuyển dụng và Người tìm việc." action={<Button variant="accent" onClick={() => { setView(null); setMode("create") }}><Ico n="plus" />Tạo tài khoản</Button>}>
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {kpis.map(([l, v, s, i, t]) => (
          <div key={l} className={`rounded-[28px] p-5 ${t}`}>
            <div className="flex items-start justify-between"><p className="text-sm font-semibold text-navy">{l}</p><span className="grid size-9 place-items-center rounded-2xl bg-white/70 text-brand"><Ico n={i} /></span></div>
            <p className="mt-2 font-display text-4xl font-extrabold text-navy">{v}</p>
            <p className="mt-1 text-xs text-ink-soft">{s}</p>
          </div>
        ))}
      </div>

      <Card className="mt-6 overflow-hidden !p-0">
        <div className="flex flex-wrap items-center justify-between gap-3 p-5">
          <label className="relative w-full sm:w-80"><span className="pointer-events-none absolute left-4 top-1/2 -translate-y-1/2 text-ink-soft"><Ico n="search" /></span><input aria-label="Tìm tài khoản" placeholder="Tên, email hoặc mã người dùng" value={q} onChange={(e) => { setQ(e.target.value); setPage(1) }} className={`${areaCls} !py-2.5 !pl-11`} /></label>
          <div className="flex flex-wrap gap-2">
            <select aria-label="Lọc vai trò" value={role} onChange={(e) => { setRole(e.target.value as typeof role); setPage(1) }} className="rounded-full border-2 border-rule bg-white px-4 py-2 text-sm font-semibold text-navy focus:border-brand focus:outline-none">
              <option value="">Vai trò: Tất cả</option>{roles.map((r) => <option key={r} value={r}>{roleLabel[r]}</option>)}
            </select>
            <select aria-label="Lọc trạng thái" value={st} onChange={(e) => { setSt(e.target.value as typeof st); setPage(1) }} className="rounded-full border-2 border-rule bg-white px-4 py-2 text-sm font-semibold text-navy focus:border-brand focus:outline-none">
              <option value="">Trạng thái: Tất cả</option>{(Object.keys(statusLabel) as AcctStatus[]).map((s) => <option key={s} value={s}>{statusLabel[s][0]}</option>)}
            </select>
            {(q || role || st) && <button onClick={() => { setQ(""); setRole(""); setSt(""); setPage(1) }} className="rounded-full px-3 text-sm font-semibold text-brand hover:underline">Xóa lọc</button>}
          </div>
        </div>

        {rows.length ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[820px] text-left text-sm">
              <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-5 py-3">Người dùng</th><th>Username</th><th>Vai trò</th><th>Trạng thái</th><th>Thời gian tạo</th><th className="px-5 text-right">Thao tác</th></tr></thead>
              <tbody className="divide-y divide-rule">
                {rows.map((u) => {
                  const lockedU = u.status === "BLOCKED" || u.status === "SUSPENDED"
                  return (
                    <tr key={u.id} className="transition-colors hover:bg-snow">
                      <td className="px-5 py-3.5"><div className="flex items-center gap-3"><span className={`grid size-10 shrink-0 place-items-center rounded-2xl ${roleTone[u.role]}`}><Ico n={roleIcon(u.role)} /></span><span className="min-w-0"><span className="block truncate font-semibold text-navy">{u.name}</span><span className="text-xs text-ink-soft">{u.email}</span></span></div></td>
                      <td><span className="rounded-full bg-snow px-3 py-1 text-xs font-semibold text-ink-soft ring-1 ring-rule">{u.username}</span></td>
                      <td><Pill t={[roleLabel[u.role], roleTone[u.role]]} /></td>
                      <td><Pill t={statusLabel[u.status]} /></td>
                      <td className="text-ink-soft">{stamp(u, "09:42")}</td>
                      <td className="px-5"><div className="flex justify-end gap-1">
                        <button onClick={() => open(u.id)} aria-label={`Xem ${u.name}`} title="Xem chi tiết" className="grid size-9 place-items-center rounded-full text-ink-soft hover:bg-sky hover:text-brand"><Ico n="eye" /></button>
                        <button onClick={() => open(u.id, "edit")} aria-label={`Sửa ${u.name}`} title="Chỉnh sửa" className="grid size-9 place-items-center rounded-full text-ink-soft hover:bg-sky hover:text-brand"><Ico n="edit" /></button>
                        <button onClick={() => open(u.id, "status")} aria-label={`${lockedU ? "Mở khóa" : "Khóa"} ${u.name}`} title={lockedU ? "Mở khóa" : "Khóa tài khoản"} className="grid size-9 place-items-center rounded-full text-ink-soft hover:bg-pink hover:text-[#b4235a]"><Ico n={lockedU ? "unlock" : "lock"} /></button>
                      </div></td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        ) : <div className="p-5"><Empty title="Không tìm thấy tài khoản" text="Thử bỏ bớt bộ lọc hoặc đổi từ khóa." href="#/a/users" cta="Xóa bộ lọc" /></div>}

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-rule px-5 py-4 text-sm">
          <span className="text-ink-soft">Hiển thị {list.length ? (p - 1) * per + 1 : 0}–{Math.min(p * per, list.length)} / {list.length} người dùng</span>
          <div className="flex items-center gap-1.5">
            <button disabled={p === 1} onClick={() => setPage(p - 1)} className="rounded-full border-2 border-rule px-4 py-1.5 font-semibold text-navy hover:border-brand hover:text-brand disabled:opacity-40">Trước</button>
            {Array.from({ length: pages }, (_, i) => i + 1).map((n) => <button key={n} onClick={() => setPage(n)} aria-current={n === p ? "page" : undefined} className={`size-9 rounded-full font-semibold ${n === p ? "bg-brand text-white" : "text-ink-soft hover:bg-mist"}`}>{n}</button>)}
            <button disabled={p === pages} onClick={() => setPage(p + 1)} className="rounded-full border-2 border-rule px-4 py-1.5 font-semibold text-navy hover:border-brand hover:text-brand disabled:opacity-40">Sau</button>
          </div>
        </div>
      </Card>

      {target && !mode && <Detail u={target} onClose={() => setView(null)} onEdit={() => setMode("edit")} onLock={() => setMode("status")} />}
      {mode === "create" && <CreateForm onClose={() => setMode(null)} />}
      {mode === "edit" && target && <EditForm u={target} onClose={() => setMode(null)} />}
      {mode === "status" && target && <StatusForm u={target} onClose={() => setMode(null)} />}
    </AdminShell>
  )
}

function ReadField({ label, value, strong }: { label: string; value: string; strong?: boolean }) {
  return <div><p className="mb-1.5 text-sm font-semibold text-navy">{label}</p><p className={`rounded-xl border-2 border-rule px-4 py-2.5 text-[15px] text-ink ${strong ? "bg-sky" : "bg-snow"}`}>{value || "—"}</p></div>
}
function Section({ title, aside, children }: { title: string; aside?: ReactNode; children: ReactNode }) {
  return <section className="border-t border-rule pt-5 first:border-0 first:pt-0"><div className="mb-4 flex items-center justify-between"><h3 className="text-xs font-bold uppercase tracking-wider text-ink-soft">{title}</h3>{aside}</div>{children}</section>
}

function Detail({ u, onClose, onEdit, onLock }: { u: SysUser; onClose: () => void; onEdit: () => void; onLock: () => void }) {
  useEffect(() => {
    const k = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", k)
    return () => window.removeEventListener("keydown", k)
  }, [onClose])
  const [org = "", place = ""] = u.detail.split(" · ")
  const lockedU = u.status === "BLOCKED" || u.status === "SUSPENDED"
  const sub = u.role === "RECRUITER" ? "Xem thông tin tài khoản và hồ sơ Nhà tuyển dụng" : u.role === "JOBSEEKER" ? "Xem thông tin tài khoản và hồ sơ sinh viên" : "Thông tin tài khoản trên CampusJob"
  const verified = u.status !== "PENDING_VERIFICATION"
  return (
    <div className="fixed inset-0 z-50 grid place-items-center bg-navy/50 p-4 backdrop-blur-sm" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div role="dialog" aria-modal="true" aria-label="Chi tiết tài khoản người dùng" className="flex max-h-[92vh] w-full max-w-2xl flex-col overflow-hidden rounded-[28px] bg-white shadow-2xl">
        <div className="flex items-start justify-between gap-4 border-b border-rule px-7 py-5">
          <div><h2 className="font-display text-2xl font-bold text-navy">Chi tiết tài khoản người dùng</h2><p className="mt-1 text-sm text-ink-soft">{sub}</p></div>
          <button onClick={onClose} className="rounded-full border-2 border-rule px-3 py-1 text-sm font-semibold text-ink-soft hover:border-brand hover:text-brand">Đóng</button>
        </div>
        <div className="space-y-5 overflow-y-auto px-7 py-6">
          <Section title="Thông tin tài khoản" aside={<span className="text-xs font-semibold text-ink-soft">ID: #USR-{String(84900 + u.id)}</span>}>
            <div className="grid gap-4 sm:grid-cols-2">
              <ReadField label="Tên đăng nhập" value={u.username} />
              <ReadField label="Họ và tên" value={u.name} />
              <ReadField label="Email" value={u.email} />
              <ReadField label="Số điện thoại" value={u.phone} />
              <ReadField label="Vai trò" value={roleLabel[u.role]} />
              <ReadField label="Trạng thái" value={statusLabel[u.status][0]} strong />
              {u.role === "JOBSEEKER" && <><ReadField label="Ngày sinh" value="20/10/2004" /><ReadField label="Giới tính" value={u.id % 2 ? "Nữ" : "Nam"} /></>}
            </div>
          </Section>
          {u.role === "RECRUITER" && (
            <Section title="Hồ sơ nhà tuyển dụng">
              <dl className="grid gap-4 rounded-2xl bg-lilac/50 p-5 text-sm sm:grid-cols-2">
                <div><dt className="text-ink-soft">Tên doanh nghiệp</dt><dd className="mt-1 font-semibold text-navy">{org}</dd></div>
                <div><dt className="text-ink-soft">Người đại diện</dt><dd className="mt-1 font-semibold text-navy">{u.name}</dd></div>
                <div className="sm:col-span-2"><dt className="text-ink-soft">Địa chỉ</dt><dd className="mt-1 font-semibold text-navy">{place || "—"}</dd></div>
              </dl>
            </Section>
          )}
          {u.role === "JOBSEEKER" && org && (
            <Section title="Hồ sơ sinh viên">
              <dl className="grid gap-4 rounded-2xl bg-sky/60 p-5 text-sm sm:grid-cols-2">
                <div><dt className="text-ink-soft">Trường</dt><dd className="mt-1 font-semibold text-navy">{org}</dd></div>
                <div><dt className="text-ink-soft">Chuyên ngành</dt><dd className="mt-1 font-semibold text-navy">{place || "—"}</dd></div>
              </dl>
            </Section>
          )}
          <Section title="Thông tin hệ thống">
            <dl className="space-y-2.5 rounded-2xl bg-snow p-5 text-sm ring-1 ring-rule">
              {[["Ngày tạo", stamp(u, "09:42")], ["Cập nhật gần nhất", "05/10/2026 14:20"], ["Đăng nhập gần nhất", "05/10/2026 21:32"]].map(([k, v]) => <div key={k} className="flex justify-between gap-4"><dt className="text-ink-soft">{k}:</dt><dd className="font-semibold text-navy">{v}</dd></div>)}
              <div className="flex justify-between gap-4"><dt className="text-ink-soft">Xác minh email:</dt><dd className={`flex items-center gap-1 font-semibold ${verified ? "text-[#12793a]" : "text-[#8a6a00]"}`}>{verified && <Ico n="check" c="size-3.5" />}{verified ? "Đã xác minh" : "Chưa xác minh"}</dd></div>
              {u.reason && <div className="flex justify-between gap-4"><dt className="text-ink-soft">Lý do khóa:</dt><dd className="text-right font-semibold text-[#b4235a]">{u.reason}</dd></div>}
            </dl>
          </Section>
        </div>
        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-rule bg-snow px-7 py-4">
          <Button variant="ghost" className="!py-2" onClick={onClose}>Đóng</Button>
          <div className="flex gap-2">
            <Button variant="ghost" className="!py-2 !border-[#b4235a]/30 !text-[#b4235a] hover:!border-[#b4235a]" onClick={onLock}>{lockedU ? "Mở khóa" : "Khóa tài khoản"}</Button>
            <Button className="!py-2" onClick={onEdit}>Chỉnh sửa</Button>
          </div>
        </div>
      </div>
    </div>
  )
}

const selCls = `${areaCls} appearance-none bg-[url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%234b5a85' stroke-width='2'%3E%3Cpath d='m6 9 6 6 6-6'/%3E%3C/svg%3E")] bg-[length:18px] bg-[right_14px_center] bg-no-repeat pr-10`
const Sub = ({ children }: { children: ReactNode }) => <p className="-mt-3 mb-5 text-sm text-ink-soft">{children}</p>
const strong = /^(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,}$/

function CreateForm({ onClose }: { onClose: () => void }) {
  const [f, setF] = useState({ username: "", name: "", email: "", phone: "", role: "MANAGER" as SysUser["role"], status: "ACTIVE" as AcctStatus, pw: "" })
  const [e, setE] = useState<Record<string, string>>({})
  const submit = (ev: React.FormEvent) => {
    ev.preventDefault()
    const n: Record<string, string> = {}
    if (!/^[a-z0-9._]{3,}$/i.test(f.username)) n.username = "Ít nhất 3 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới."
    if (!f.name.trim()) n.name = "Vui lòng nhập họ tên."
    if (!mail.test(f.email)) n.email = "Email chưa đúng định dạng."
    if (f.phone && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    if (!strong.test(f.pw)) n.pw = "Mật khẩu chưa đủ mạnh."
    if (!Object.keys(n).length) { const err = aactions.createUser({ username: f.username, name: f.name.trim(), email: f.email, phone: f.phone, role: f.role, status: f.status }); if (err) n[err.includes("Email") ? "email" : "username"] = err; else return onClose() }
    setE(n)
  }
  return (
    <Modal title="Tạo tài khoản mới" onClose={onClose}>
      <Sub>Cấp quyền truy cập CampusJob</Sub>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        <Field label="Tên đăng nhập" placeholder="nam123" value={f.username} onChange={(x) => setF({ ...f, username: x.target.value })} error={e.username} />
        <Field label="Họ và tên" placeholder="Nguyễn Hoàng Nam" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email" type="email" placeholder="ten@campusjob.vn" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" placeholder="0123456789" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <label className="block"><span className="mb-1.5 block text-sm font-semibold">Vai trò</span><select value={f.role} onChange={(x) => setF({ ...f, role: x.target.value as SysUser["role"] })} className={selCls}>{roles.map((r) => <option key={r} value={r}>{roleLabel[r]}</option>)}</select></label>
        <label className="block"><span className="mb-1.5 block text-sm font-semibold">Trạng thái</span><select value={f.status} onChange={(x) => setF({ ...f, status: x.target.value as AcctStatus })} className={selCls}>{(["ACTIVE", "PENDING_VERIFICATION"] as const).map((s) => <option key={s} value={s}>{statusLabel[s][0]}</option>)}</select></label>
        <div className="sm:col-span-2"><PasswordField label="Mật khẩu" autoComplete="new-password" value={f.pw} onChange={(x) => setF({ ...f, pw: x.target.value })} error={e.pw} hint="Tối thiểu 8 ký tự, gồm chữ hoa, số và ký tự đặc biệt." /></div>
        <div className="mt-2 flex justify-between gap-3 sm:col-span-2"><Button type="button" variant="ghost" className="!py-2.5" onClick={onClose}>Hủy</Button><Button type="submit" className="!py-2.5">Tạo tài khoản</Button></div>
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
    <Modal title="Chỉnh sửa tài khoản người dùng" onClose={onClose}>
      <Sub>Chỉnh sửa thông tin tài khoản truy cập CampusJob</Sub>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        <Field label="Tên đăng nhập" value={u.username} disabled hint="Không thể thay đổi tên đăng nhập." />
        <Field label="Họ và tên" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <label className="block"><span className="mb-1.5 block text-sm font-semibold">Vai trò</span><select value={f.role} onChange={(x) => setF({ ...f, role: x.target.value as SysUser["role"] })} className={selCls}>{roles.map((r) => <option key={r} value={r}>{roleLabel[r]}</option>)}</select></label>
        <div className="mt-2 flex justify-between gap-3 sm:col-span-2"><Button type="button" variant="ghost" className="!py-2.5" onClick={onClose}>Hủy</Button><Button type="submit" className="!py-2.5">Lưu thay đổi</Button></div>
      </form>
    </Modal>
  )
}

const lockReasons = ["Vi phạm điều khoản sử dụng", "Đăng tin lừa đảo hoặc sai sự thật", "Spam / quấy rối người dùng khác", "Yêu cầu từ chủ tài khoản", "Khác"]

function StatusForm({ u, onClose }: { u: SysUser; onClose: () => void }) {
  const locked = u.status === "BLOCKED" || u.status === "SUSPENDED"
  const [reason, setReason] = useState(lockReasons[0])
  const [other, setOther] = useState("")
  const [err, setErr] = useState("")
  useEffect(() => {
    const k = (ev: KeyboardEvent) => ev.key === "Escape" && onClose()
    window.addEventListener("keydown", k)
    return () => window.removeEventListener("keydown", k)
  }, [onClose])
  const go = () => {
    if (locked) { aactions.setStatus(u.id, "ACTIVE", ""); return onClose() }
    const r = reason === "Khác" ? other.trim() : reason
    if (!r) return setErr("Vui lòng nhập lý do khóa.")
    aactions.setStatus(u.id, "BLOCKED", r)
    onClose()
  }
  return (
    <div className="fixed inset-0 z-50 grid place-items-center bg-navy/50 p-4 backdrop-blur-sm" onMouseDown={(ev) => ev.target === ev.currentTarget && onClose()}>
      <div role="alertdialog" aria-modal="true" aria-label={locked ? "Mở khóa tài khoản" : "Khóa tài khoản"} className="w-full max-w-md rounded-[28px] bg-white p-7 shadow-2xl">
        <span className={`grid size-12 place-items-center rounded-2xl ${locked ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"}`}><Ico n={locked ? "unlock" : "lock"} c="size-5" /></span>
        <h2 className="mt-4 font-display text-2xl font-bold text-navy">{locked ? "Mở khóa tài khoản?" : "Khóa tài khoản?"}</h2>
        <p className="mt-1 text-sm text-ink-soft">{u.name} · {u.email}</p>
        {locked ? (
          <p className="mt-5 rounded-2xl bg-snow p-4 text-sm text-ink-soft ring-1 ring-rule">Tài khoản sẽ chuyển về trạng thái <b className="text-navy">Hoạt động</b> và có thể đăng nhập lại.{u.reason && <><br />Lý do khóa trước đó: {u.reason}</>}</p>
        ) : (
          <>
            <label className="mt-5 block"><span className="mb-1.5 block text-sm font-semibold">Lý do</span><select value={reason} onChange={(x) => { setReason(x.target.value); setErr("") }} className={selCls}>{lockReasons.map((r) => <option key={r}>{r}</option>)}</select></label>
            {reason === "Khác" && <textarea rows={3} autoFocus placeholder="Nhập lý do cụ thể" value={other} onChange={(x) => { setOther(x.target.value); setErr("") }} className={`${areaCls} mt-3`} />}
            {err && <p role="alert" className="mt-2 text-xs text-danger">{err}</p>}
          </>
        )}
        <div className="mt-6 grid grid-cols-2 gap-3">
          <Button variant="ghost" className="!py-2.5" onClick={onClose}>Hủy</Button>
          <Button className={`!py-2.5 ${locked ? "" : "!bg-[#b4235a] !shadow-[0_8px_20px_-8px_rgba(180,35,90,.7)] hover:!bg-[#9a1d4c]"}`} onClick={go}>{locked ? "Mở khóa" : "Khóa tài khoản"}</Button>
        </div>
      </div>
    </div>
  )
}
