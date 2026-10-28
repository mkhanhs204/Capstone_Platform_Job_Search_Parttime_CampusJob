import { useMemo, useState } from "react"
import { JobCard } from "../components/JobCard"
import { categories, districts, hourly, jobs } from "../data"

const PER = 5
const times = ["Buổi sáng", "Buổi chiều", "Buổi tối"]
const shifts = ["Ca cố định", "Ca linh hoạt"]
const pays = [
  ["low", "Dưới 25.000đ/giờ"],
  ["mid", "25.000 – 40.000đ/giờ"],
  ["high", "Trên 40.000đ/giờ"],
] as const

const fold = (s: string) => s.normalize("NFD").replace(/[̀-ͯ]/g, "").replace(/đ/g, "d").toLowerCase()

export default function Jobs({ params }: { params: URLSearchParams }) {
  const [q, setQ] = useState(params.get("q") ?? "")
  const [area, setArea] = useState(params.get("area") ?? "")
  const [cats, setCats] = useState<string[]>(params.get("cat") ? [params.get("cat")!] : [])
  const [pay, setPay] = useState("")
  const [ts, setTs] = useState<string[]>([])
  const [sh, setSh] = useState<string[]>([])
  const [sort, setSort] = useState("new")
  const [page, setPage] = useState(1)
  const [more, setMore] = useState(false)

  const toggle = (arr: string[], set: (v: string[]) => void, v: string) => {
    set(arr.includes(v) ? arr.filter((x) => x !== v) : [...arr, v])
    setPage(1)
  }

  const list = useMemo(() => {
    let r = jobs.filter((j) => {
      const hay = fold(`${j.title} ${j.company} ${j.tagline} ${j.cat} ${j.district}`)
      if (q && !fold(q).split(" ").every((w) => hay.includes(w))) return false
      if (area && j.district !== area) return false
      if (cats.length && !cats.includes(j.cat)) return false
      if (ts.length && !ts.includes(j.time)) return false
      if (sh.length && !sh.includes(j.shiftType)) return false
      const h = hourly(j)
      if (pay === "low" && h >= 25000) return false
      if (pay === "mid" && (h < 25000 || h > 40000)) return false
      if (pay === "high" && h <= 40000) return false
      return true
    })
    if (sort === "pay") r = [...r].sort((a, b) => hourly(b) - hourly(a))
    return r
  }, [q, area, cats, pay, ts, sh, sort])

  const pages = Math.max(1, Math.ceil(list.length / PER))
  const cur = Math.min(page, pages)
  const shown = list.slice((cur - 1) * PER, cur * PER)

  const chips: [string, () => void][] = [
    ...(q ? [[q, () => setQ("")] as [string, () => void]] : []),
    ...(area ? [[area, () => setArea("")] as [string, () => void]] : []),
    ...cats.map((c) => [c, () => toggle(cats, setCats, c)] as [string, () => void]),
    ...(pay ? [[pays.find((p) => p[0] === pay)![1], () => setPay("")] as [string, () => void]] : []),
    ...ts.map((c) => [c, () => toggle(ts, setTs, c)] as [string, () => void]),
    ...sh.map((c) => [c, () => toggle(sh, setSh, c)] as [string, () => void]),
  ]
  const clear = () => {
    setQ(""); setArea(""); setCats([]); setPay(""); setTs([]); setSh([]); setPage(1)
  }

  const count = (c: string) => jobs.filter((j) => j.cat === c).length
  const visibleCats = more ? categories : categories.slice(0, 5)

  const Group = ({ title, children }: { title: string; children: React.ReactNode }) => (
    <fieldset className="border-t border-rule py-4 first:border-0 first:pt-0">
      <legend className="mb-2.5 text-xs font-semibold uppercase tracking-[0.14em] text-ink-soft">{title}</legend>
      <div className="space-y-2 text-sm">{children}</div>
    </fieldset>
  )
  const Check = ({ on, onChange, label, right, radio }: { on: boolean; onChange: () => void; label: string; right?: React.ReactNode; radio?: boolean }) => (
    <label className="flex cursor-pointer items-center gap-2.5">
      <input type={radio ? "radio" : "checkbox"} checked={on} onChange={onChange} className="size-4 accent-[var(--color-brand)]" />
      <span className="flex-1">{label}</span>
      {right}
    </label>
  )

  return (
    <div className="mx-auto max-w-6xl px-5 py-10">
      <nav className="text-sm text-ink-soft">
        <a href="#/home" className="hover:text-ink">Trang chủ</a> / <span className="text-ink">Việc làm</span>
      </nav>
      <div className="mt-3 flex flex-wrap items-end justify-between gap-3 border-b border-rule pb-6">
        <div>
          <h1 className="font-display text-3xl font-bold tracking-tight sm:text-4xl">Việc làm part-time</h1>
          <p className="mt-1 text-ink-soft">Khám phá các cơ hội việc làm part-time đang tuyển dụng trên CJS.</p>
        </div>
        <span className="text-xs text-ink-soft">Hệ thống cập nhật thời gian thực</span>
      </div>

      <form onSubmit={(e) => { e.preventDefault(); setPage(1) }} className="mt-6 grid gap-2 rounded-3xl border border-rule bg-white p-2 sm:grid-cols-[1fr_auto_auto]">
        <input value={q} onChange={(e) => { setQ(e.target.value); setPage(1) }} placeholder="Tìm công việc, vị trí…" aria-label="Tìm kiếm" className="rounded-2xl px-4 py-3 text-[15px] placeholder:text-ink-soft/60 focus:outline-none" />
        <select value={area} onChange={(e) => { setArea(e.target.value); setPage(1) }} aria-label="Khu vực" className="bg-transparent px-3 text-sm focus:outline-none sm:border-l sm:border-rule">
          <option value="">Hà Nội (Tất cả khu vực)</option>
          {districts.map((d) => <option key={d}>{d}</option>)}
        </select>
        <button className="rounded-full bg-brand px-7 py-3 text-sm font-semibold text-white hover:bg-[#1741b8]">Tìm kiếm →</button>
      </form>

      {chips.length > 0 && (
        <div className="mt-4 flex flex-wrap items-center gap-2 text-sm">
          <span className="text-ink-soft">Bộ lọc đang áp dụng:</span>
          {chips.map(([l, rm]) => (
            <button key={l} onClick={rm} className="rounded-full border border-brand/40 bg-sky px-3 py-1 hover:border-brand">
              {l} <span aria-hidden className="ml-1 text-ink-soft">×</span>
              <span className="sr-only">Bỏ lọc</span>
            </button>
          ))}
          <button onClick={clear} className="ml-2 text-xs font-semibold uppercase tracking-wider underline underline-offset-4 hover:text-brand">Xóa tất cả</button>
        </div>
      )}

      <div className="mt-8 grid gap-8 lg:grid-cols-[250px_1fr]">
        <aside className="h-fit rounded-3xl border border-rule bg-white/60 p-5">
          <div className="mb-4 flex items-center justify-between">
            <h2 className="font-display text-lg">Bộ lọc</h2>
            <button onClick={clear} className="text-xs font-semibold uppercase tracking-wider text-ink-soft hover:text-brand">Xóa tất cả</button>
          </div>
          <Group title="Loại công việc">
            {visibleCats.map((c) => <Check key={c} on={cats.includes(c)} onChange={() => toggle(cats, setCats, c)} label={c} right={<span className="text-xs text-ink-soft">{count(c)}</span>} />)}
            {!more && <button type="button" onClick={() => setMore(true)} className="text-sm font-medium text-brand underline-offset-4 hover:underline">+ Xem thêm (1)</button>}
          </Group>
          <Group title="Mức lương">
            {pays.map(([k, l]) => <Check key={k} radio on={pay === k} onChange={() => { setPay(k); setPage(1) }} label={l} />)}
          </Group>
          <Group title="Thời gian làm việc">
            {times.map((t) => <Check key={t} on={ts.includes(t)} onChange={() => toggle(ts, setTs, t)} label={t} />)}
          </Group>
          <Group title="Ca làm">
            {shifts.map((t) => <Check key={t} on={sh.includes(t)} onChange={() => toggle(sh, setSh, t)} label={t} />)}
          </Group>
          <Group title="Trạng thái tuyển dụng">
            <Check on onChange={() => {}} label="Đang tuyển" />
          </Group>
        </aside>

        <div>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <p className="text-sm">
              <strong>{list.length} việc làm</strong> {q || area || cats.length ? "phù hợp" : "đang tuyển"}
              <span className="ml-2 rounded bg-mist px-2 py-0.5 font-mono text-xs text-ink-soft">Trang {cur} / {pages}</span>
            </p>
            <label className="flex items-center gap-2 text-sm text-ink-soft">
              Sắp xếp:
              <select value={sort} onChange={(e) => setSort(e.target.value)} className="rounded-2xl border border-rule bg-white/70 px-2 py-1.5 text-ink">
                <option value="new">Mới nhất</option>
                <option value="pay">Lương cao nhất</option>
              </select>
            </label>
          </div>

          {shown.length === 0 ? (
            <div className="rounded-3xl border border-dashed border-rule p-12 text-center">
              <p className="font-display text-xl">Chưa có việc làm nào khớp</p>
              <p className="mt-2 text-sm text-ink-soft">Hãy thử bỏ bớt bộ lọc hoặc đổi từ khóa tìm kiếm.</p>
              <button onClick={clear} className="mt-5 text-sm font-semibold text-brand underline underline-offset-4">Xóa tất cả bộ lọc</button>
            </div>
          ) : (
            <div className="space-y-4">{shown.map((j) => <JobCard key={j.id} j={j} />)}</div>
          )}

          {pages > 1 && (
            <div className="mt-8 flex justify-center gap-1.5 text-sm">
              <button disabled={cur === 1} onClick={() => setPage(cur - 1)} className="size-9 rounded-full border border-rule disabled:opacity-40" aria-label="Trang trước">‹</button>
              {Array.from({ length: pages }, (_, i) => i + 1).map((p) => (
                <button key={p} onClick={() => setPage(p)} className={`size-9 rounded-full border ${p === cur ? "border-brand bg-brand text-snow" : "border-rule hover:border-brand"}`}>{p}</button>
              ))}
              <button disabled={cur === pages} onClick={() => setPage(cur + 1)} className="size-9 rounded-full border border-rule disabled:opacity-40" aria-label="Trang sau">›</button>
            </div>
          )}
        </div>
      </div>
    </div>
  )
}
