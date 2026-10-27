import { useRef, useState } from "react"
import { areaCls, Card, initials, Modal, SeekerShell, Toggle } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { actions, useStore } from "../../store"

const tabs = ["Tổng quan", "Kỹ năng & kinh nghiệm", "CV", "Xem trước"] as const

export default function Me() {
  const { user, profile } = useStore()
  const [tab, setTab] = useState<(typeof tabs)[number]>("Tổng quan")
  const [intro, setIntro] = useState(profile.intro)
  const [saved, setSaved] = useState(false)
  const [skill, setSkill] = useState("")
  const [exp, setExp] = useState({ role: "", org: "", period: "", desc: "" })
  const [expErr, setExpErr] = useState("")
  const [del, setDel] = useState<null | { kind: "exp" | "cv"; id: number; label: string }>(null)
  const file = useRef<HTMLInputElement>(null)
  const [cvErr, setCvErr] = useState("")

  if (!user) return null

  const checks = [
    ["Giới thiệu bản thân", profile.intro.trim().length >= 40],
    ["Ít nhất 3 kỹ năng", profile.skills.length >= 3],
    ["Một kinh nghiệm", profile.exps.length >= 1],
    ["Tải lên CV", profile.cvs.length >= 1],
    ["Thông tin liên hệ", !!user.phone && !!user.school],
  ] as const
  const pct = checks.filter((c) => c[1]).length * 20

  const saveIntro = () => {
    if (intro.length > 500) return
    actions.profile({ intro })
    setSaved(true)
    setTimeout(() => setSaved(false), 1800)
  }
  const addSkill = (e: React.FormEvent) => {
    e.preventDefault()
    const s = skill.trim()
    if (s && !profile.skills.some((x) => x.toLowerCase() === s.toLowerCase())) actions.profile({ skills: [...profile.skills, s] })
    setSkill("")
  }
  const addExp = (e: React.FormEvent) => {
    e.preventDefault()
    if (!exp.role.trim() || !exp.org.trim()) return setExpErr("Vui lòng nhập vị trí và đơn vị.")
    setExpErr("")
    actions.profile({ exps: [{ id: Date.now(), ...exp }, ...profile.exps] })
    setExp({ role: "", org: "", period: "", desc: "" })
  }
  const upload = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0]
    e.target.value = ""
    if (!f) return
    if (!/\.(pdf|docx?)$/i.test(f.name)) return setCvErr("Chỉ hỗ trợ tệp PDF, DOC hoặc DOCX.")
    if (f.size > 5 * 1024 * 1024) return setCvErr("Tệp vượt quá 5 MB.")
    setCvErr("")
    const cv = { id: Date.now(), name: f.name, size: `${Math.max(1, Math.round(f.size / 1024))} KB`, at: actions.today() }
    actions.profile({ cvs: [cv, ...profile.cvs], defaultCv: profile.defaultCv ?? cv.id })
  }
  const confirmDel = () => {
    if (!del) return
    if (del.kind === "exp") actions.profile({ exps: profile.exps.filter((x) => x.id !== del.id) })
    else {
      const cvs = profile.cvs.filter((x) => x.id !== del.id)
      actions.profile({ cvs, defaultCv: profile.defaultCv === del.id ? (cvs[0]?.id ?? null) : profile.defaultCv })
    }
    setDel(null)
  }

  return (
    <SeekerShell active="me" title="Hồ sơ của tôi" intro="Hồ sơ càng đầy đủ, nhà tuyển dụng càng dễ tìm thấy và tin tưởng bạn.">
      <Card className="mb-6 overflow-hidden !p-0">
        <div className="h-20 bg-gradient-to-r from-brand via-[#2a63ff] to-aqua" />
        <div className="flex flex-wrap items-end gap-5 px-6 pb-6">
          <span className="-mt-9 grid size-20 place-items-center rounded-3xl border-4 border-white bg-sun font-display text-2xl font-extrabold text-navy">{initials(user.name)}</span>
          <div className="min-w-0 flex-1 pt-3">
            <p className="font-display text-xl font-bold text-navy">{user.name}</p>
            <p className="text-sm text-ink-soft">{user.major} · Năm {user.year} · {user.school}</p>
          </div>
          <div className="flex items-center gap-3 rounded-2xl bg-snow px-4 py-3">
            <Toggle on={profile.published} onChange={(v) => actions.profile({ published: v })} label="Công khai hồ sơ" />
            <div>
              <p className="text-sm font-semibold">{profile.published ? "Đang công khai" : "Đang ẩn"}</p>
              <p className="text-xs text-ink-soft">{profile.published ? "Nhà tuyển dụng có thể tìm thấy bạn" : "Chỉ bạn nhìn thấy hồ sơ"}</p>
            </div>
          </div>
        </div>
      </Card>

      <div role="tablist" className="mb-6 flex gap-2 overflow-x-auto">
        {tabs.map((t) => (
          <button key={t} role="tab" aria-selected={tab === t} onClick={() => setTab(t)} className={`shrink-0 whitespace-nowrap rounded-full px-5 py-2 text-sm font-semibold transition-colors ${tab === t ? "bg-navy text-white" : "bg-white text-ink-soft hover:text-brand"}`}>
            {t}
          </button>
        ))}
      </div>

      {tab === "Tổng quan" && (
        <div className="grid gap-6 xl:grid-cols-[1fr_300px]">
          <Card title="Giới thiệu bản thân">
            <textarea value={intro} onChange={(e) => setIntro(e.target.value)} rows={6} className={areaCls} aria-label="Giới thiệu bản thân" placeholder="Hãy giới thiệu ngắn gọn về bản thân, thế mạnh và mục tiêu công việc." />
            <div className="mt-3 flex items-center justify-between text-xs">
              <span className={intro.length > 500 ? "text-danger" : "text-ink-soft"}>{intro.length}/500 ký tự</span>
              <div className="flex items-center gap-3">
                {saved && <span className="font-semibold text-[#12793a]">Đã lưu</span>}
                <Button onClick={saveIntro} disabled={intro.length > 500} className="!px-5 !py-2">Lưu giới thiệu</Button>
              </div>
            </div>
          </Card>
          <Card title="Độ hoàn thiện">
            <p className="font-display text-4xl font-extrabold text-brand">{pct}%</p>
            <div className="mt-3 h-2.5 overflow-hidden rounded-full bg-mist"><div className="h-full rounded-full bg-gradient-to-r from-brand to-aqua transition-all" style={{ width: `${pct}%` }} /></div>
            <ul className="mt-4 space-y-2 text-sm">
              {checks.map(([l, ok]) => (
                <li key={l} className={`flex items-center gap-2 ${ok ? "text-ink" : "text-ink-soft"}`}>
                  <span className={`grid size-5 place-items-center rounded-full text-[11px] font-bold ${ok ? "bg-mint text-[#12793a]" : "border border-rule"}`}>{ok ? "✓" : ""}</span>
                  {l}
                </li>
              ))}
            </ul>
          </Card>
        </div>
      )}

      {tab === "Kỹ năng & kinh nghiệm" && (
        <div className="space-y-6">
          <Card title="Kỹ năng">
            <ul className="flex flex-wrap gap-2">
              {profile.skills.map((s) => (
                <li key={s} className="flex items-center gap-1 rounded-full bg-sky py-1.5 pl-4 pr-2 text-sm font-medium text-brand">
                  {s}
                  <button aria-label={`Xóa kỹ năng ${s}`} onClick={() => actions.profile({ skills: profile.skills.filter((x) => x !== s) })} className="grid size-6 place-items-center rounded-full hover:bg-white">×</button>
                </li>
              ))}
              {!profile.skills.length && <li className="text-sm text-ink-soft">Chưa có kỹ năng nào.</li>}
            </ul>
            <form onSubmit={addSkill} className="mt-4 flex gap-2">
              <input value={skill} onChange={(e) => setSkill(e.target.value)} maxLength={30} placeholder="Ví dụ: Pha chế, Photoshop" aria-label="Thêm kỹ năng" className={areaCls} />
              <Button type="submit" className="shrink-0">Thêm</Button>
            </form>
          </Card>

          <Card title="Kinh nghiệm làm việc">
            <ul className="space-y-3">
              {profile.exps.map((x) => (
                <li key={x.id} className="flex items-start justify-between gap-4 rounded-2xl bg-snow p-4">
                  <div>
                    <p className="font-semibold">{x.role} <span className="font-normal text-ink-soft">· {x.org}</span></p>
                    {x.period && <p className="text-xs text-ink-soft">{x.period}</p>}
                    {x.desc && <p className="mt-1.5 text-sm text-ink-soft">{x.desc}</p>}
                  </div>
                  <button onClick={() => setDel({ kind: "exp", id: x.id, label: x.role })} className="shrink-0 text-sm font-semibold text-danger hover:underline">Xóa</button>
                </li>
              ))}
              {!profile.exps.length && <li className="text-sm text-ink-soft">Chưa có kinh nghiệm. Hoạt động câu lạc bộ, tình nguyện cũng được tính.</li>}
            </ul>
            <form onSubmit={addExp} className="mt-5 grid gap-3 border-t border-rule pt-5 sm:grid-cols-2">
              <Field label="Vị trí *" value={exp.role} onChange={(e) => setExp({ ...exp, role: e.target.value })} />
              <Field label="Đơn vị *" value={exp.org} onChange={(e) => setExp({ ...exp, org: e.target.value })} />
              <Field label="Thời gian" placeholder="09/2025 – 12/2025" value={exp.period} onChange={(e) => setExp({ ...exp, period: e.target.value })} />
              <Field label="Mô tả ngắn" value={exp.desc} onChange={(e) => setExp({ ...exp, desc: e.target.value })} />
              {expErr && <p className="text-xs text-danger sm:col-span-2">{expErr}</p>}
              <div className="sm:col-span-2"><Button type="submit" variant="ghost">Thêm kinh nghiệm</Button></div>
            </form>
          </Card>
        </div>
      )}

      {tab === "CV" && (
        <Card title="Quản lý CV" aside={<Button onClick={() => file.current?.click()} className="!px-5 !py-2">Tải CV lên</Button>}>
          <input ref={file} type="file" accept=".pdf,.doc,.docx" onChange={upload} className="hidden" />
          {cvErr && <p role="alert" className="mb-3 rounded-2xl bg-danger/5 px-4 py-2.5 text-sm text-danger">{cvErr}</p>}
          <ul className="space-y-3">
            {profile.cvs.map((c) => (
              <li key={c.id} className="flex flex-wrap items-center gap-4 rounded-2xl bg-snow p-4">
                <span className="grid size-11 place-items-center rounded-xl bg-peach text-xs font-bold text-[#b4531a]">{c.name.split(".").pop()?.toUpperCase().slice(0, 4)}</span>
                <div className="min-w-0 flex-1">
                  <p className="truncate font-semibold">{c.name}</p>
                  <p className="text-xs text-ink-soft">{c.size} · tải lên {c.at}</p>
                </div>
                {profile.defaultCv === c.id ? (
                  <span className="rounded-full bg-mint px-3 py-1 text-xs font-semibold text-[#12793a]">CV mặc định</span>
                ) : (
                  <button onClick={() => actions.profile({ defaultCv: c.id })} className="text-sm font-semibold text-brand hover:underline">Đặt làm mặc định</button>
                )}
                <button onClick={() => setDel({ kind: "cv", id: c.id, label: c.name })} className="text-sm font-semibold text-danger hover:underline">Xóa</button>
              </li>
            ))}
            {!profile.cvs.length && <li className="text-sm text-ink-soft">Bạn chưa tải CV nào. Hỗ trợ PDF, DOC, DOCX tối đa 5 MB.</li>}
          </ul>
        </Card>
      )}

      {tab === "Xem trước" && (
        <div>
          <p className="mb-3 text-sm text-ink-soft">Đây là hồ sơ nhà tuyển dụng nhìn thấy khi bạn ứng tuyển{profile.published ? " hoặc khi họ tìm kiếm ứng viên" : ""}.</p>
          <Card className="mx-auto max-w-2xl">
            <div className="flex items-center gap-4">
              <span className="grid size-16 place-items-center rounded-2xl bg-sun font-display text-xl font-extrabold text-navy">{initials(user.name)}</span>
              <div>
                <p className="font-display text-xl font-bold text-navy">{user.name}</p>
                <p className="text-sm text-ink-soft">{user.major} · Năm {user.year} · {user.school}</p>
              </div>
              <span className={`ml-auto rounded-full px-3 py-1 text-xs font-semibold ${profile.published ? "bg-mint text-[#12793a]" : "bg-mist text-ink-soft"}`}>{profile.published ? "Công khai" : "Đang ẩn"}</span>
            </div>
            <p className="mt-5 text-sm leading-relaxed">{profile.intro || "Chưa có phần giới thiệu."}</p>
            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">Kỹ năng</h3>
            <ul className="mt-2 flex flex-wrap gap-2">{profile.skills.map((s) => <li key={s} className="rounded-full bg-sky px-3 py-1 text-sm font-medium text-brand">{s}</li>)}</ul>
            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">Kinh nghiệm</h3>
            <ul className="mt-2 space-y-2 text-sm">{profile.exps.map((x) => <li key={x.id}><strong>{x.role}</strong> · {x.org} <span className="text-ink-soft">{x.period}</span></li>)}</ul>
            <div className="mt-6 flex flex-wrap items-center gap-3 border-t border-rule pt-5">
              <Button onClick={() => actions.profile({ published: !profile.published })} variant={profile.published ? "ghost" : "primary"}>{profile.published ? "Ẩn hồ sơ" : "Công khai hồ sơ"}</Button>
            </div>
          </Card>
        </div>
      )}

      {del && (
        <Modal title="Xác nhận xóa" onClose={() => setDel(null)}>
          <p className="text-ink-soft">Bạn có chắc muốn xóa <strong className="text-ink">{del.label}</strong>? Thao tác này không thể hoàn tác.</p>
          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={() => setDel(null)}>Hủy</Button>
            <Button onClick={confirmDel} className="!bg-danger !shadow-none hover:!bg-[#b42318]">Xóa</Button>
          </div>
        </Modal>
      )}
    </SeekerShell>
  )
}
