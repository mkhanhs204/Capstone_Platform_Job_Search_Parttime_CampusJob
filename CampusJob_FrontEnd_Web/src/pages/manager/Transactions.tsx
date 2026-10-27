import { useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Pill } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { useStore, type Purchase } from "../../store"

const st: Record<Purchase["status"], [string, string]> = { PAID: ["Thành công", "bg-mint text-[#12793a]"], PENDING: ["Đang xử lý", "bg-butter text-[#8a6a00]"], FAILED: ["Thất bại", "bg-pink text-[#b4235a]"], CANCELLED: ["Đã hủy", "bg-mist text-ink-soft"] }

export default function Transactions() {
  const { manager: m, recruiter: r } = useStore()
  const [f, setF] = useState("")
  const [q, setQ] = useState("")
  const all = [...r.purchases.map((p) => ({ order: p.order, recruiter: r.company.name, pkg: p.pkg, price: p.price, status: p.status, at: p.at })), ...m.tx]
  const list = all.filter((t) => (!f || t.status === f) && `${t.order} ${t.recruiter}`.toLowerCase().includes(q.trim().toLowerCase()))
  const rev = all.filter((t) => t.status === "PAID").reduce((s, t) => s + t.price, 0)
  return (
    <ManagerShell active="tx" title="Theo dõi giao dịch" intro="Lịch sử mua gói đăng tin của nhà tuyển dụng.">
      <div className="mb-5 grid grid-cols-2 gap-4 sm:grid-cols-3">
        {[["Tổng giao dịch", all.length], ["Thành công", all.filter((t) => t.status === "PAID").length], ["Doanh thu", `${rev.toLocaleString("vi-VN")}đ`]].map(([l, v]) => <div key={l} className="rounded-[28px] bg-white p-5"><p className="font-display text-2xl font-extrabold text-navy">{v}</p><p className="text-sm text-ink-soft">{l}</p></div>)}
      </div>
      <div className="mb-5 flex flex-wrap gap-3">
        <input aria-label="Tìm giao dịch" placeholder="Tìm theo mã đơn hoặc nhà tuyển dụng…" value={q} onChange={(e) => setQ(e.target.value)} className={`${areaCls} !w-full sm:!w-72`} />
        <select aria-label="Lọc trạng thái" value={f} onChange={(e) => setF(e.target.value)} className={`${areaCls} !w-auto`}><option value="">Mọi trạng thái</option>{(Object.keys(st) as Purchase["status"][]).map((k) => <option key={k} value={k}>{st[k][0]}</option>)}</select>
      </div>
      <Card className="!p-0 overflow-hidden"><div className="overflow-x-auto"><table className="w-full min-w-[640px] text-left text-sm">
        <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-5 py-3">Mã đơn</th><th>Nhà tuyển dụng</th><th>Gói</th><th>Số tiền</th><th>Ngày</th><th className="pr-5">Trạng thái</th></tr></thead>
        <tbody className="divide-y divide-rule">{list.map((t) => <tr key={t.order}><td className="px-5 py-3 font-semibold">{t.order}</td><td>{t.recruiter}</td><td>{t.pkg}</td><td>{t.price.toLocaleString("vi-VN")}đ</td><td>{t.at}</td><td className="pr-5"><Pill t={st[t.status]} /></td></tr>)}
        {!list.length && <tr><td colSpan={6} className="px-5 py-8 text-center text-ink-soft">Không có giao dịch phù hợp.</td></tr>}</tbody></table></div></Card>
    </ManagerShell>
  )
}
