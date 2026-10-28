import { useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card, Modal } from "../../components/seeker"
import { Button } from "../../components/ui"
import { ractions, useStore, type Purchase } from "../../store"

const tone: Record<Purchase["status"], [string, string]> = {
  PENDING: ["Chờ thanh toán", "bg-butter text-[#8a6a00]"],
  PAID: ["Đã thanh toán", "bg-mint text-[#12793a]"],
  CANCELLED: ["Đã hủy", "bg-mist text-ink-soft"],
  FAILED: ["Thất bại", "bg-pink text-[#b4235a]"],
}
const vnd = (n: number) => `${n.toLocaleString("vi-VN")}đ`

export default function Packages() {
  const { recruiter: r, manager } = useStore()
  const packages = manager.pkgs.filter((p) => !p.hidden)
  const [order, setOrder] = useState<string | null>(null)
  const cur = r.purchases.find((p) => p.order === order)
  const finish = (s: Purchase["status"]) => { ractions.settle(order!, s); setOrder(null) }

  return (
    <RecruiterShell active="packages" title="Gói đăng tin" intro="Mỗi tin đăng dùng một lượt trong gói. Thanh toán qua cổng PayOS.">
      <div className="mb-6 grid gap-4 sm:grid-cols-2">
        <div className="rounded-[28px] bg-gradient-to-br from-brand to-[#2a63ff] p-6 text-white">
          <p className="text-sm text-white/75">Lượt đăng tin thường còn lại</p>
          <p className="font-display text-5xl font-extrabold">{r.quota.normal}</p>
        </div>
        <div className="rounded-[28px] bg-sun p-6 text-navy">
          <p className="text-sm text-navy/70">Lượt đăng tin khẩn còn lại</p>
          <p className="font-display text-5xl font-extrabold">{r.quota.urgent}</p>
        </div>
      </div>

      <div className="grid gap-4 md:grid-cols-3">
        {packages.map((p) => (
          <div key={p.id} className={`flex flex-col rounded-[28px] p-6 ${p.popular ? "bg-navy text-white" : "bg-white"}`}>
            {p.popular && <span className="mb-2 w-fit rounded-full bg-sun px-3 py-0.5 text-xs font-bold text-navy">Được chọn nhiều</span>}
            <h3 className="font-display text-xl font-bold">{p.name}</h3>
            <p className={`mt-1 text-sm ${p.popular ? "text-white/70" : "text-ink-soft"}`}>{p.note}</p>
            <p className="mt-4 font-display text-3xl font-extrabold">{vnd(p.price)}</p>
            <ul className="mt-4 flex-1 space-y-1.5 text-sm">
              <li>{p.normal} lượt tin thường</li>
              <li>{p.urgent ? `${p.urgent} lượt tin khẩn` : "Không gồm tin khẩn"}</li>
              <li>Hiệu lực {p.days} ngày</li>
            </ul>
            <Button variant={p.popular ? "accent" : "ghost"} className="mt-6" onClick={() => setOrder(ractions.buy(p.id))}>Mua gói</Button>
          </div>
        ))}
      </div>

      <Card title="Lịch sử giao dịch" className="mt-8">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[520px] text-left text-sm">
            <thead className="text-xs uppercase tracking-wide text-ink-soft"><tr><th className="pb-3">Mã đơn</th><th className="pb-3">Gói</th><th className="pb-3">Ngày</th><th className="pb-3 text-right">Số tiền</th><th className="pb-3 text-right">Trạng thái</th></tr></thead>
            <tbody className="divide-y divide-rule">
              {r.purchases.map((p) => (
                <tr key={p.order}>
                  <td className="py-3 font-mono text-xs">{p.order}</td><td>{p.pkg}</td><td>{p.at}</td><td className="text-right">{vnd(p.price)}</td>
                  <td className="text-right">{p.status === "PENDING" ? <button onClick={() => setOrder(p.order)} className="font-semibold text-brand hover:underline">Tiếp tục thanh toán</button> : <Pill t={tone[p.status]} />}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      {cur && (
        <Modal title="Thanh toán PayOS" onClose={() => setOrder(null)}>
          <p className="text-sm text-ink-soft">Đơn <span className="font-mono">{cur.order}</span> · Gói {cur.pkg}</p>
          <p className="mt-2 font-display text-3xl font-extrabold text-navy">{vnd(cur.price)}</p>
          <p className="mt-4 rounded-2xl bg-snow p-4 text-sm text-ink-soft">Đây là màn mô phỏng cổng thanh toán. Chọn kết quả để xem hệ thống phản ứng thế nào.</p>
          <div className="mt-6 flex flex-wrap justify-end gap-3">
            <Button variant="ghost" onClick={() => finish("CANCELLED")}>Hủy</Button>
            <Button variant="ghost" onClick={() => finish("FAILED")}>Giả lập thất bại</Button>
            <Button onClick={() => finish("PAID")}>Thanh toán thành công</Button>
          </div>
        </Modal>
      )}
    </RecruiterShell>
  )
}
