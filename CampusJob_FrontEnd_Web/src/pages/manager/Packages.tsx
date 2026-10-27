import { useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Pill } from "../../components/recruiter"
import { Card, Modal } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { mactions, useStore, type Pkg } from "../../store"

const blank = { name: "", price: 0, normal: 1, urgent: 0, days: 30, note: "", popular: false }

export default function MPackages() {
  const { manager: m, recruiter: r } = useStore()
  const [f, setF] = useState<null | (typeof blank & { id?: string })>(null)
  const [e, setE] = useState<Record<string, string>>({})
  const [del, setDel] = useState<Pkg | null>(null)
  const used = (p: Pkg) => r.purchases.some((x) => x.pkg === p.name) || m.tx.some((x) => x.pkg === p.name)
  const save = (ev: React.FormEvent) => {
    ev.preventDefault()
    const n: Record<string, string> = {}
    if (!f!.name.trim()) n.name = "Vui lòng nhập tên gói."
    else if (m.pkgs.some((p) => p.id !== f!.id && p.name.toLowerCase() === f!.name.trim().toLowerCase())) n.name = "Tên gói đã tồn tại."
    if (!(f!.price > 0)) n.price = "Giá phải lớn hơn 0."
    if (!(f!.normal >= 0) || !(f!.urgent >= 0) || f!.normal + f!.urgent < 1) n.normal = "Gói cần ít nhất 1 lượt đăng."
    if (!(f!.days >= 1)) n.days = "Thời hạn tối thiểu 1 ngày."
    setE(n)
    if (!Object.keys(n).length) { mactions.savePkg({ ...f!, name: f!.name.trim() }); setF(null) }
  }
  return (
    <ManagerShell active="packages" title="Quản lý gói đăng tin" intro="Tạo, chỉnh sửa, ẩn hoặc xóa gói. Gói đã có giao dịch chỉ có thể ẩn." action={<Button variant="accent" onClick={() => { setE({}); setF(blank) }}>Tạo gói mới</Button>}>
      <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
        {m.pkgs.map((p) => (
          <Card key={p.id}>
            <div className="flex items-start justify-between gap-2"><p className="font-display text-xl font-bold text-navy">{p.name}</p>{p.hidden && <Pill t={["Đang ẩn", "bg-mist text-ink-soft"]} />}</div>
            <p className="mt-1 font-display text-2xl font-extrabold text-brand">{p.price.toLocaleString("vi-VN")}đ</p>
            <p className="mt-2 text-sm text-ink-soft">{p.normal} tin thường · {p.urgent} tin gấp · {p.days} ngày</p>
            <p className="mt-1 text-sm">{p.note}</p>
            <div className="mt-4 flex flex-wrap gap-2">
              <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => { setE({}); setF({ ...blank, ...p }) }}>Sửa</Button>
              <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => mactions.hidePkg(p.id)}>{p.hidden ? "Hiện" : "Ẩn"}</Button>
              {!used(p) && <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => setDel(p)}>Xóa</Button>}
            </div>
          </Card>
        ))}
      </div>
      {f && (
        <Modal title={f.id ? "Chỉnh sửa gói" : "Tạo gói mới"} onClose={() => setF(null)}>
          <form onSubmit={save} noValidate className="grid gap-4 sm:grid-cols-2">
            <div className="sm:col-span-2"><Field label="Tên gói *" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} /></div>
            <Field label="Giá (đ) *" type="number" value={String(f.price)} onChange={(x) => setF({ ...f, price: Number(x.target.value) })} error={e.price} />
            <Field label="Thời hạn (ngày) *" type="number" value={String(f.days)} onChange={(x) => setF({ ...f, days: Number(x.target.value) })} error={e.days} />
            <Field label="Số tin thường" type="number" value={String(f.normal)} onChange={(x) => setF({ ...f, normal: Number(x.target.value) })} error={e.normal} />
            <Field label="Số tin gấp" type="number" value={String(f.urgent)} onChange={(x) => setF({ ...f, urgent: Number(x.target.value) })} />
            <div className="sm:col-span-2"><Field label="Mô tả ngắn" value={f.note} onChange={(x) => setF({ ...f, note: x.target.value })} /></div>
            <label className="flex items-center gap-2 text-sm sm:col-span-2"><input type="checkbox" checked={f.popular} onChange={(x) => setF({ ...f, popular: x.target.checked })} className="accent-[var(--color-brand)]" />Đánh dấu phổ biến</label>
            <div className="flex justify-end gap-3 sm:col-span-2"><Button type="button" variant="ghost" onClick={() => setF(null)}>Hủy</Button><Button type="submit">Lưu gói</Button></div>
          </form>
        </Modal>
      )}
      {del && <Modal title="Xóa gói" onClose={() => setDel(null)}><p className="text-sm">Xóa vĩnh viễn gói <b>{del.name}</b>? Thao tác không thể hoàn tác.</p><div className="mt-5 flex justify-end gap-3"><Button variant="ghost" onClick={() => setDel(null)}>Hủy</Button><Button onClick={() => { mactions.deletePkg(del.id); setDel(null) }}>Xóa gói</Button></div></Modal>}
    </ManagerShell>
  )
}
