import { useState } from "react"
import { RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { categories } from "../../data"
import { AdministrativeSelect } from "../../components/AdministrativeSelect"
import { getDistrictByCode } from "../../data/administrative"
import { ractions, useStore, type Posting } from "../../store"

export default function JobForm({ id }: { id?: number }) {
  const { recruiter: r } = useStore()
  const ex = id ? r.postings.find((p) => p.id === id) : undefined
  const [f, setF] = useState<Posting>(
    ex ?? {
      id: Math.max(0, ...r.postings.map((p) => p.id)) + 1,
      title: "",
      cat: categories[0],
      district: "Cầu Giấy",
      provinceCode: "01",
      districtCode: "005",
      address: r.company.address || "",
      min: 25000,
      max: 30000,
      unit: "giờ",
      shift: "",
      days: "",
      slots: 1,
      urgent: false,
      desc: "",
      req: "",
      status: "DRAFT",
      hidden: false,
      mod: "PENDING",
      created: new Date().toLocaleDateString("vi-VN"),
      deadline: "",
      criteria: [],
    },
  )
  const [err, setErr] = useState<Record<string, string>>({})
  const [msg, setMsg] = useState("")
  const isOpen = ex?.status === "OPEN"
  const set = <K extends keyof Posting>(k: K, v: Posting[K]) => setF((p) => ({ ...p, [k]: v }))

  if (id && !ex) return <RecruiterShell active="jobs" title="Không tìm thấy tin"><a href="#/r/jobs" className="font-semibold text-brand">← Quay lại danh sách</a></RecruiterShell>

  const submit = (publish: boolean) => {
    const n: Record<string, string> = {}
    if (!f.title.trim()) n.title = "Vui lòng nhập tiêu đề."
    if (!f.districtCode) n.district = "Vui lòng chọn Quận / Huyện."
    if (!f.address.trim()) n.address = "Vui lòng nhập địa chỉ làm việc chi tiết."
    if (publish || isOpen) {
      if (f.desc.trim().length < 20) n.desc = "Mô tả công việc cần ít nhất 20 ký tự."
      if (!f.shift.trim()) n.shift = "Vui lòng nhập ca làm việc."
    }
    if (f.min <= 0) n.min = "Mức lương phải lớn hơn 0."
    if (f.max < f.min) n.max = "Mức tối đa phải không nhỏ hơn mức tối thiểu."
    if (f.slots < 1) n.slots = "Cần tuyển ít nhất 1 người."
    setErr(n)
    if (Object.keys(n).length) return setMsg("")
    const e = ractions.savePosting({ ...f, title: f.title.trim(), mod: f.mod === "CHANGES_REQUESTED" ? "PENDING" : f.mod }, publish)
    if (e) return setMsg(e)
    window.location.hash = id && !publish ? `#/r/job/${f.id}` : "#/r/jobs"
  }

  return (
    <RecruiterShell active="jobs" title={id ? "Chỉnh sửa tin" : "Đăng tin tuyển dụng"} intro={isOpen ? "Chỉnh sửa tin đang tuyển không tốn thêm lượt đăng." : `Đăng tin sẽ dùng 1 lượt ${f.urgent ? "tin khẩn" : "tin thường"} (còn ${f.urgent ? r.quota.urgent : r.quota.normal}).`}>
      <form noValidate onSubmit={(e) => e.preventDefault()} className="space-y-6">
        <Card title="Thông tin chung & Địa điểm làm việc">
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="sm:col-span-2">
              <Field label="Tiêu đề *" value={f.title} onChange={(e) => set("title", e.target.value)} error={err.title} placeholder="VD: Nhân viên phục vụ quán cà phê Part-time" />
            </div>

            <div className="sm:col-span-2">
              <label className="block">
                <span className="mb-1.5 block text-sm font-semibold">Ngành nghề tuyển dụng</span>
                <select value={f.cat} onChange={(e) => set("cat", e.target.value)} className={areaCls}>
                  {categories.map((c) => <option key={c}>{c}</option>)}
                </select>
              </label>
            </div>

            {/* Bộ chọn địa giới hành chính 2 cấp chuẩn */}
            <div className="sm:col-span-2">
              <AdministrativeSelect
                provinceCode={f.provinceCode ?? "01"}
                districtCode={f.districtCode ?? "005"}
                provinceLabel="Tỉnh / Thành phố *"
                districtLabel="Quận / Huyện *"
                onProvinceChange={(code) => setF((p) => ({ ...p, provinceCode: code, districtCode: "" }))}
                onDistrictChange={(code) => {
                  const d = getDistrictByCode(f.provinceCode ?? "01", code)
                  setF((p) => ({
                    ...p,
                    districtCode: code,
                    district: d ? d.name.replace(/^Quận |^Huyện |^Thị xã |^Thành phố /, "") : "",
                  }))
                }}
                error={{
                  district: err.district,
                }}
              />
            </div>

            {/* Cấp 3: Địa chỉ chi tiết (nhập tự do: số nhà, tên đường, phường/xã, mốc địa điểm) */}
            <div className="sm:col-span-2">
              <Field
                label="Địa chỉ chi tiết (Cấp 3 - Số nhà, tên đường, phường/xã) *"
                value={f.address}
                onChange={(e) => set("address", e.target.value)}
                placeholder="VD: Số 241 Xuân Thủy, Phường Dịch Vọng Hậu (hoặc Tòa nhà Indochina)"
                error={err.address}
                hint="Nhập cụ thể số nhà, ngõ ngách, tên đường để sinh viên dễ dàng định vị khi đi làm."
              />
            </div>

            <label className="block sm:col-span-2">
              <span className="mb-1.5 block text-sm font-semibold">Mô tả công việc *</span>
              <textarea rows={4} value={f.desc} onChange={(e) => set("desc", e.target.value)} className={areaCls} placeholder="Mô tả các đầu việc chính cần thực hiện trong ca..." />
              {err.desc && <span className="mt-1 block text-xs text-danger">{err.desc}</span>}
            </label>

            <label className="block sm:col-span-2">
              <span className="mb-1.5 block text-sm font-semibold">Yêu cầu ứng viên</span>
              <textarea rows={3} value={f.req} onChange={(e) => set("req", e.target.value)} className={areaCls} placeholder="Kỹ năng, thái độ, cam kết thời gian làm việc..." />
            </label>
          </div>
        </Card>

        <Card title="Lương và thời gian">
          <div className="grid gap-4 sm:grid-cols-3">
            <Field label="Lương tối thiểu (đ)" type="number" min={0} value={f.min} onChange={(e) => set("min", Number(e.target.value))} error={err.min} />
            <Field label="Lương tối đa (đ)" type="number" min={0} value={f.max} onChange={(e) => set("max", Number(e.target.value))} error={err.max} />
            <label className="block"><span className="mb-1.5 block text-sm font-semibold">Tính theo</span>
              <select value={f.unit} onChange={(e) => set("unit", e.target.value as Posting["unit"])} className={areaCls}>{["giờ", "buổi", "ngày"].map((u) => <option key={u}>{u}</option>)}</select></label>
            <div className="sm:col-span-2"><Field label="Ca làm việc *" placeholder="VD: Ca tối · 18:00 – 22:00" value={f.shift} onChange={(e) => set("shift", e.target.value)} error={err.shift} /></div>
            <Field label="Số lượng cần tuyển" type="number" min={1} value={f.slots} onChange={(e) => set("slots", Number(e.target.value))} error={err.slots} />
            <div className="sm:col-span-2"><Field label="Ngày làm" placeholder="VD: Thứ 2 – Thứ 6" value={f.days} onChange={(e) => set("days", e.target.value)} /></div>
            <Field label="Hạn nhận hồ sơ" placeholder="dd/mm/yyyy" value={f.deadline} onChange={(e) => set("deadline", e.target.value)} />
          </div>
          <label className="mt-5 flex cursor-pointer items-center gap-3 text-sm">
            <input type="checkbox" disabled={isOpen} checked={f.urgent} onChange={(e) => set("urgent", e.target.checked)} className="size-4 accent-[var(--color-brand)]" />
            <span><b>Tuyển gấp</b> – dùng 1 lượt tin khẩn, được ưu tiên hiển thị.</span>
          </label>
        </Card>
        {msg && <p role="alert" className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger">{msg} <a href="#/r/packages" className="font-semibold underline">Mua gói</a></p>}
        <div className="flex flex-wrap gap-3">
          {!isOpen && <Button onClick={() => submit(true)}>Đăng tin</Button>}
          <Button variant={isOpen ? "primary" : "ghost"} onClick={() => submit(false)}>{isOpen ? "Lưu thay đổi" : "Lưu bản nháp"}</Button>
          <a href="#/r/jobs" className="self-center px-3 text-sm font-semibold text-ink-soft hover:text-brand">Hủy</a>
        </div>
      </form>
    </RecruiterShell>
  )
}
