import { useState } from "react"
import { ManagerShell, ReasonModal } from "../../components/manager"
import { roleLabel, statusLabel } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Empty, areaCls } from "../../components/seeker"
import { Button } from "../../components/ui"
import { mactions, useStore, type SysUser } from "../../store"

export default function MUsers() {
  const { admin: a } = useStore()
  const [q, setQ] = useState("")
  const [role, setRole] = useState("")
  const [act, setAct] = useState<null | { u: SysUser; block: boolean }>(null)
  const list = a.users.filter((u) => u.role !== "MANAGER" && (!role || u.role === role) && `${u.name} ${u.username} ${u.email}`.toLowerCase().includes(q.trim().toLowerCase()))
  return (
    <ManagerShell active="users" title="Giám sát người dùng" intro="Theo dõi tài khoản Sinh viên và Nhà tuyển dụng; chặn hoặc bỏ chặn khi có vi phạm.">
      <div className="mb-5 flex flex-wrap gap-3">
        <input aria-label="Tìm tài khoản" placeholder="Tìm theo tên, email…" value={q} onChange={(e) => setQ(e.target.value)} className={`${areaCls} !w-full sm:!w-72`} />
        <select aria-label="Lọc vai trò" value={role} onChange={(e) => setRole(e.target.value)} className={`${areaCls} !w-auto`}><option value="">Mọi vai trò</option><option value="JOBSEEKER">Sinh viên</option><option value="RECRUITER">Nhà tuyển dụng</option></select>
      </div>
      {list.length ? (
        <Card className="!p-0 overflow-hidden"><div className="overflow-x-auto"><table className="w-full min-w-[620px] text-left text-sm">
          <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-5 py-3">Tài khoản</th><th>Vai trò</th><th>Trạng thái</th><th className="px-5 text-right">Thao tác</th></tr></thead>
          <tbody className="divide-y divide-rule">{list.map((u) => (
            <tr key={u.id}>
              <td className="px-5 py-3"><span className="block font-semibold">{u.name}</span><span className="text-xs text-ink-soft">{u.email}{u.reason ? ` · ${u.reason}` : ""}</span></td>
              <td>{roleLabel[u.role]}</td><td><Pill t={statusLabel[u.status]} /></td>
              <td className="px-5 text-right">{u.status === "BLOCKED" ? <button className="font-semibold text-brand hover:underline" onClick={() => setAct({ u, block: false })}>Bỏ chặn</button> : u.status === "ACTIVE" ? <button className="font-semibold text-danger hover:underline" onClick={() => setAct({ u, block: true })}>Chặn</button> : <span className="text-ink-soft">—</span>}</td>
            </tr>))}</tbody></table></div></Card>
      ) : <Empty title="Không tìm thấy tài khoản" text="Thử đổi từ khóa tìm kiếm." href="/manager/users" cta="Xóa bộ lọc" />}
      {act && <ReasonModal title={act.block ? `Chặn ${act.u.name}` : `Bỏ chặn ${act.u.name}`} danger={act.block} onClose={() => setAct(null)} onSubmit={(v) => mactions.setUser(act.u.id, act.block ? "BLOCKED" : "ACTIVE", v)} />}
    </ManagerShell>
  )
}
