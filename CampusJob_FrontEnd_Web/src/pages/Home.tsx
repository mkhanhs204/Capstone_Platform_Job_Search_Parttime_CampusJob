import { useState } from "react"
import { JobCard } from "../components/JobCard"
import { linkBtn } from "../components/ui"
import { districts, jobs } from "../data"

const img = (id: string, w: number, h: number) => `https://images.unsplash.com/photo-${id}?w=${w}&h=${h}&fit=crop&auto=format`

const cats = [
  { n: "Phục vụ & Barista", c: 24, k: "Phục vụ", bg: "bg-pink", fg: "text-[#b4235a]", photo: "1599549192669-6baac5d32432", alt: "Nhân viên pha chế đang cười" },
  { n: "Bán hàng & Thu ngân", c: 18, k: "Bán hàng", bg: "bg-butter", fg: "text-[#8a6a00]", photo: "1569683236049-bc137196a02a", alt: "Nhân viên bán hàng mặc tạp dề" },
  { n: "Văn phòng & Trợ lý", c: 11, k: "Văn phòng", bg: "bg-ice", fg: "text-brand", photo: "1507206130118-b5907f817163", alt: "Trợ lý văn phòng bên laptop" },
  { n: "Sự kiện & Truyền thông", c: 9, k: "Sự kiện", bg: "bg-mint", fg: "text-[#12793a]", photo: "1560298803-1d998f6b5249", alt: "Nhân viên sự kiện đeo thẻ" },
  { n: "Gia sư & Dạy kèm", c: 15, k: "Gia sư", bg: "bg-lilac", fg: "text-[#5b34c9]", photo: "1649768453000-07c369a51b36", alt: "Gia sư cầm sách" },
  { n: "Giao hàng & Vận hành", c: 12, k: "Giao hàng", bg: "bg-peach", fg: "text-[#b4531a]", photo: "1648577735298-385ccb9755c0", alt: "Bạn trẻ cầm máy ảnh" },
] as const

const chips = [["Part-time", ""], ["Gần trường", ""], ["Ca tối", "tối"], ["Gia sư", "gia sư"], ["Phục vụ", "phục vụ"], ["Linh hoạt giờ", "linh hoạt"]]

export default function Home() {
  const [q, setQ] = useState("")
  const [area, setArea] = useState("")

  const go = (e: React.FormEvent) => {
    e.preventDefault()
    const p = new URLSearchParams()
    if (q) p.set("q", q)
    if (area) p.set("area", area)
    window.location.hash = `#/jobs?${p}`
  }

  return (
    <div className="overflow-x-clip">
      <section className="wash relative">
        <div className="mx-auto grid max-w-6xl items-center gap-8 px-5 pb-16 pt-12 lg:grid-cols-[1.1fr_0.9fr] lg:pb-24 lg:pt-16">
          <div className="relative z-10">
            <p className="mb-4 font-hand text-xl text-brand">{jobs.length} tin đang tuyển tại Hà Nội</p>
            <h1 className="font-display text-[2.75rem] font-extrabold leading-[1.02] tracking-tight text-navy sm:text-6xl lg:text-[4.25rem]">
              Việc thật,
              <br />
              <span className="grad-text">tương lai sáng.</span>
            </h1>
            <p className="mt-6 max-w-md text-lg leading-relaxed text-ink-soft">
              Tìm việc <span className="marker font-semibold text-navy">part-time khớp lịch học</span>, gần trường và minh bạch mức lương. Tích lũy kinh nghiệm, kiếm thêm thu nhập ngay từ năm nhất.
            </p>

            <form onSubmit={go} className="mt-8 flex max-w-xl flex-col gap-2 rounded-[28px] bg-white p-2 shadow-[0_24px_60px_-24px_rgba(29,78,216,.45)] sm:flex-row sm:items-center sm:rounded-full">
              <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Vị trí, từ khóa, công ty" aria-label="Từ khóa" className="min-w-0 flex-1 rounded-full px-5 py-3 text-[15px] placeholder:text-ink-soft/60 focus:outline-none" />
              <select value={area} onChange={(e) => setArea(e.target.value)} aria-label="Khu vực" className="rounded-full bg-transparent px-3 py-3 text-sm text-ink-soft focus:outline-none sm:border-l sm:border-rule">
                <option value="">Cả Hà Nội</option>
                {districts.map((d) => <option key={d}>{d}</option>)}
              </select>
              <button className="rounded-full bg-brand px-7 py-3.5 text-sm font-semibold text-white transition-colors hover:bg-[#1741b8]">Tìm việc</button>
            </form>

            <div className="mt-5 flex max-w-xl flex-wrap gap-2">
              {chips.map(([t, k], i) => (
                <a key={t} href={`#/jobs${k ? `?q=${encodeURIComponent(k)}` : ""}`} className={`rounded-full px-4 py-1.5 text-sm font-medium transition-colors ${i === 0 ? "bg-brand text-white" : "bg-white/80 text-ink-soft hover:bg-white hover:text-brand"}`}>
                  {t}
                </a>
              ))}
            </div>
          </div>

          <div className="relative mx-auto w-full max-w-md lg:max-w-none">
            <div className="absolute -right-6 top-6 size-72 rounded-full bg-sun/80 blur-[2px] sm:size-96" />
            <div className="absolute -left-4 bottom-4 size-40 rounded-full bg-aqua/50 blur-2xl" />
            <img src={img("1759852692971-a2abc6799cbd", 700, 860)} alt="Sinh viên mỉm cười với ba lô trên sân trường" className="relative z-10 mx-auto h-[420px] w-[78%] rounded-t-[999px] rounded-b-[36px] bg-sky object-cover sm:h-[520px]" />
            <span className="floaty absolute -left-2 bottom-24 z-20 w-40 -rotate-6 bg-butter p-3 font-hand text-[15px] leading-snug text-navy shadow-lg" style={{ ["--r" as string]: "-6deg" }}>
              Cùng lớp,
              <br />
              cơ hội lớn hơn.
            </span>
            <span className="floaty absolute -right-1 top-10 z-20 rotate-6 rounded-3xl bg-aqua px-5 py-3 font-display text-lg font-extrabold uppercase leading-tight text-navy shadow-lg" style={{ ["--r" as string]: "6deg" }}>
              Người tốt,
              <br />
              việc tốt
            </span>
            <div className="absolute bottom-6 right-0 z-20 rounded-2xl bg-white px-4 py-3 shadow-xl">
              <p className="font-display text-2xl font-extrabold text-brand">{jobs.length}</p>
              <p className="text-xs text-ink-soft">tin đang tuyển</p>
            </div>
          </div>
        </div>
      </section>

      <section className="mx-auto max-w-6xl px-5 py-20">
        <div className="mb-10 flex flex-wrap items-end justify-between gap-3">
          <div>
            <h2 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">Khám phá theo ngành nghề</h2>
            <p className="mt-2 text-ink-soft">Chọn loại việc hợp kỹ năng, sở thích và thời khóa biểu của bạn.</p>
          </div>
          <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">Xem tất cả ngành nghề →</a>
        </div>
        <ul className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
          {cats.map((c) => (
            <li key={c.n}>
              <a href={`#/jobs?cat=${encodeURIComponent(c.k)}`} className={`group relative block h-56 overflow-hidden rounded-[28px] ${c.bg} transition-transform duration-300 hover:-translate-y-1.5`}>
                <img src={img(c.photo, 420, 460)} alt={c.alt} loading="lazy" className="absolute bottom-0 right-0 h-[88%] w-[52%] rounded-tl-[36px] object-cover transition-transform duration-500 group-hover:scale-105" />
                <div className="relative flex h-full w-[52%] flex-col justify-between p-6">
                  <div>
                    <h3 className={`font-display text-xl font-bold leading-tight ${c.fg}`}>{c.n}</h3>
                    <p className="mt-1 text-sm text-navy/60">{c.c}+ việc làm</p>
                  </div>
                  <span className="grid size-10 place-items-center rounded-full bg-white text-lg text-navy shadow-sm transition-transform group-hover:translate-x-1">→</span>
                </div>
              </a>
            </li>
          ))}
        </ul>
      </section>

      <section className="relative overflow-hidden bg-snow">
        <div className="mx-auto max-w-6xl px-5 py-20">
          <div className="flex flex-wrap items-end justify-between gap-4">
            <div>
              <h2 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">
                Bắt đầu chỉ với <span className="grad-text">3 bước</span>
              </h2>
              <p className="mt-2 text-ink-soft">Mất vài phút để tìm ca làm tiếp theo của bạn.</p>
            </div>
            <span className="rotate-3 rounded-2xl bg-aqua/70 px-4 py-2 font-hand text-lg text-navy">đơn giản, rõ ràng</span>
          </div>
          <ol className="mt-12 grid gap-6 md:grid-cols-3">
            {[
              ["Tạo hồ sơ", "Cho chúng tôi biết trường, kỹ năng và khung giờ rảnh của bạn.", "bg-ice text-brand"],
              ["Tìm & ứng tuyển", "Lọc theo quận, mức lương, ca làm rồi ứng tuyển chỉ với một chạm.", "bg-butter text-[#8a6a00]"],
              ["Đi làm & phát triển", "Nhận lịch phỏng vấn, đi làm và tích lũy kinh nghiệm thực tế.", "bg-mint text-[#12793a]"],
            ].map(([t, d, cl], i) => (
              <li key={t} className="relative rounded-[28px] bg-white p-7 shadow-[0_20px_50px_-30px_rgba(29,78,216,.4)]">
                <span className={`grid size-14 place-items-center rounded-full font-display text-2xl font-extrabold ${cl}`}>{i + 1}</span>
                <h3 className="mt-5 font-display text-xl font-bold text-navy">{t}</h3>
                <p className="mt-2 leading-relaxed text-ink-soft">{d}</p>
                {i < 2 && <span className="absolute -right-5 top-12 z-10 hidden font-hand text-3xl text-brand/40 md:block">⟶</span>}
              </li>
            ))}
          </ol>
        </div>
      </section>

      <section className="mx-auto max-w-6xl px-5 py-20">
        <div className="mb-10 flex flex-wrap items-end justify-between gap-3">
          <div>
            <h2 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">Việc làm nổi bật hôm nay</h2>
            <p className="mt-2 text-ink-soft">Được kiểm duyệt, minh bạch lương và hỗ trợ xếp ca linh hoạt.</p>
          </div>
          <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">Xem tất cả việc làm →</a>
        </div>
        <div className="grid gap-5 md:grid-cols-2">
          {[jobs[0], jobs[1], jobs[2], jobs[11]].map((j) => <JobCard key={j.id} j={j} />)}
        </div>
      </section>

      <section className="px-5 pb-24">
        <div className="relative mx-auto max-w-6xl overflow-hidden rounded-[36px] bg-gradient-to-br from-brand via-[#2a63ff] to-[#19b6e0] px-8 py-14 text-white sm:px-14">
          <div className="absolute -right-10 -top-10 size-56 rounded-full bg-sun/90" />
          <div className="absolute bottom-0 right-24 hidden size-24 rounded-full bg-aqua/80 md:block" />
          <div className="relative grid items-center gap-10 md:grid-cols-[1.2fr_1fr]">
            <div>
              <span className="inline-block -rotate-2 bg-sun px-3 py-1 font-hand text-lg text-navy">Mới</span>
              <h2 className="mt-4 font-display text-3xl font-extrabold leading-tight sm:text-4xl">Mang cơ hội theo bạn mọi nơi</h2>
              <p className="mt-3 max-w-md text-white/85">Tạo tài khoản để lưu việc yêu thích, khai báo lịch rảnh/bận và nhận gợi ý ca làm khớp thời khóa biểu.</p>
              <div className="mt-7 flex flex-wrap gap-3">
                <a href="#/register" className={linkBtn("accent")}>Tạo tài khoản miễn phí</a>
                <a href="#/login" className="inline-flex items-center rounded-full border-2 border-white/60 px-6 py-3 text-sm font-semibold hover:bg-white hover:text-brand">Đăng nhập</a>
              </div>
            </div>
            <div className="relative hidden h-60 md:block">
              <img src={img("1649768453000-07c369a51b36", 360, 420)} alt="Sinh viên cười với sách" loading="lazy" className="absolute left-4 top-0 h-48 w-40 -rotate-6 rounded-lg border-[6px] border-white object-cover shadow-xl" />
              <img src={img("1507206130118-b5907f817163", 360, 420)} alt="Sinh viên làm việc với laptop" loading="lazy" className="absolute bottom-0 right-4 h-48 w-40 rotate-6 rounded-lg border-[6px] border-white object-cover shadow-xl" />
              <span className="absolute left-0 top-44 font-hand text-xl text-white">Cơ hội ở khắp nơi</span>
            </div>
          </div>
        </div>
      </section>
    </div>
  )
}
