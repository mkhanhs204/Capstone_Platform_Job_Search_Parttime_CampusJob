import { useState } from "react"
import { Card, Chip, SeekerShell, Toggle } from "../../components/seeker"
import { categories, districts, jobs } from "../../data"
import { actions, useStore } from "../../store"

const toggle = (arr: string[], v: string) => (arr.includes(v) ? arr.filter((x) => x !== v) : [...arr, v])

export default function Preferences() {
  const { prefs } = useStore()
  const [saved, setSaved] = useState(false)
  const count = jobs.filter((j) => (!prefs.cats.length || prefs.cats.includes(j.cat)) && (!prefs.districts.length || prefs.districts.includes(j.district)) && j.max >= prefs.minPay && (prefs.shiftType === "Tất cả" || j.shiftType === prefs.shiftType)).length
  const q = new URLSearchParams()
  if (prefs.cats[0]) q.set("cat", prefs.cats[0])
  if (prefs.districts[0]) q.set("area", prefs.districts[0])

  const save = () => {
    setSaved(true)
    setTimeout(() => setSaved(false), 1800)
  }

  return (
    <SeekerShell active="preferences" title="Tiêu chí tìm việc" intro="Cho CampusJob biết bạn muốn làm gì, ở đâu và mức lương mong muốn để gợi ý chính xác hơn.">
      <div className="grid gap-6 xl:grid-cols-[1fr_280px]">
        <div className="space-y-6">
          <Card title="Ngành nghề quan tâm">
            <div className="flex flex-wrap gap-2">{categories.map((c) => <Chip key={c} on={prefs.cats.includes(c)} onClick={() => { actions.prefs({ cats: toggle(prefs.cats, c) }); save() }}>{c}</Chip>)}</div>
          </Card>
          <Card title="Khu vực làm việc">
            <div className="flex flex-wrap gap-2">{districts.map((d) => <Chip key={d} on={prefs.districts.includes(d)} onClick={() => { actions.prefs({ districts: toggle(prefs.districts, d) }); save() }}>{d}</Chip>)}</div>
          </Card>
          <Card title="Mức lương và loại ca">
            <label className="block text-sm font-semibold">
              Lương tối thiểu: <span className="text-brand">{prefs.minPay.toLocaleString("vi-VN")}đ/giờ</span>
              <input type="range" min={20000} max={100000} step={5000} value={prefs.minPay} onChange={(e) => { actions.prefs({ minPay: Number(e.target.value) }); save() }} className="mt-3 w-full accent-[var(--color-brand)]" />
            </label>
            <div className="mt-5 flex flex-wrap gap-2">
              {["Tất cả", "Ca cố định", "Ca linh hoạt"].map((s) => <Chip key={s} on={prefs.shiftType === s} onClick={() => { actions.prefs({ shiftType: s }); save() }}>{s}</Chip>)}
            </div>
          </Card>
          <Card>
            <div className="flex items-center gap-4">
              <div className="flex-1">
                <p className="font-semibold">Báo khi có việc mới phù hợp</p>
                <p className="text-sm text-ink-soft">Nhận thông báo trong hệ thống khi có tin khớp tiêu chí của bạn.</p>
              </div>
              <Toggle on={prefs.alert} onChange={(v) => { actions.prefs({ alert: v }); save() }} label="Báo việc mới" />
            </div>
          </Card>
        </div>

        <aside className="h-fit rounded-[28px] bg-gradient-to-br from-brand to-[#2a63ff] p-6 text-white xl:sticky xl:top-24">
          <p className="text-sm text-white/75">Hiện có</p>
          <p className="font-display text-5xl font-extrabold">{count}</p>
          <p className="text-sm text-white/75">tin phù hợp với tiêu chí</p>
          <a href={`#/jobs?${q}`} className="mt-5 inline-flex w-full items-center justify-center rounded-full bg-sun px-5 py-3 text-sm font-semibold text-navy hover:bg-[#ffdd4d]">Xem các tin này →</a>
          <p role="status" className="mt-3 h-4 text-center text-xs text-white/80">{saved ? "Đã lưu thay đổi" : ""}</p>
        </aside>
      </div>
    </SeekerShell>
  )
}
