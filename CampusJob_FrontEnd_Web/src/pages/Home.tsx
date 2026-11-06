import { useEffect, useMemo, useState } from "react"
import { JobCard } from "../components/JobCard"
import { linkBtn } from "../components/ui"
import { useStore } from "../store"
import { districts, jobs } from "../data"
import { AdministrativeSelect } from "../components/AdministrativeSelect"
import { jobsApi, type JobSummaryDto } from "../api/jobs"
import { categoriesApi, type CategoryDto } from "../api/categories"

const img = (id: string, w: number, h: number) => `https://images.unsplash.com/photo-${id}?w=${w}&h=${h}&fit=crop&auto=format`

interface CategoryDisplay {
  id?: number
  name: string
  queryKey: string
  count: number
  bg: string
  fg: string
  photo: string
  alt: string
}

const fallbackCategories: CategoryDisplay[] = [
  { name: "Phục vụ & Barista", queryKey: "Phục vụ", count: 24, bg: "bg-pink", fg: "text-[#b4235a]", photo: "1599549192669-6baac5d32432", alt: "Nhân viên pha chế đang cười" },
  { name: "Bán hàng & Thu ngân", queryKey: "Bán hàng", count: 18, bg: "bg-butter", fg: "text-[#8a6a00]", photo: "1569683236049-bc137196a02a", alt: "Nhân viên bán hàng mặc tạp dề" },
  { name: "Văn phòng & Trợ lý", queryKey: "Văn phòng", count: 11, bg: "bg-ice", fg: "text-brand", photo: "1507206130118-b5907f817163", alt: "Trợ lý văn phòng bên laptop" },
  { name: "Sự kiện & Truyền thông", queryKey: "Sự kiện", count: 9, bg: "bg-mint", fg: "text-[#12793a]", photo: "1560298803-1d998f6b5249", alt: "Nhân viên sự kiện đeo thẻ" },
  { name: "Gia sư & Dạy kèm", queryKey: "Gia sư", count: 15, bg: "bg-lilac", fg: "text-[#5b34c9]", photo: "1649768453000-07c369a51b36", alt: "Gia sư cầm sách" },
  { name: "Giao hàng & Vận hành", queryKey: "Giao hàng", count: 12, bg: "bg-peach", fg: "text-[#b4531a]", photo: "1648577735298-385ccb9755c0", alt: "Bạn trẻ cầm máy ảnh" },
]

const visualPresets = [
  { match: "phục vụ", bg: "bg-pink", fg: "text-[#b4235a]", photo: "1599549192669-6baac5d32432", alt: "Nhân viên pha chế đang cười" },
  { match: "bán hàng", bg: "bg-butter", fg: "text-[#8a6a00]", photo: "1569683236049-bc137196a02a", alt: "Nhân viên bán hàng mặc tạp dề" },
  { match: "văn phòng", bg: "bg-ice", fg: "text-brand", photo: "1507206130118-b5907f817163", alt: "Trợ lý văn phòng bên laptop" },
  { match: "sự kiện", bg: "bg-mint", fg: "text-[#12793a]", photo: "1560298803-1d998f6b5249", alt: "Nhân viên sự kiện đeo thẻ" },
  { match: "gia sư", bg: "bg-lilac", fg: "text-[#5b34c9]", photo: "1649768453000-07c369a51b36", alt: "Gia sư cầm sách" },
  { match: "giao hàng", bg: "bg-peach", fg: "text-[#b4531a]", photo: "1648577735298-385ccb9755c0", alt: "Bạn trẻ cầm máy ảnh" },
]

const chips = [["Phục vụ", "phục vụ"], ["Thu ngân", "thu ngân"], ["Pha chế", "pha chế"], ["Gia sư", "gia sư"], ["Ca tối", "tối"], ["Linh hoạt giờ", "linh hoạt"]]

export default function Home() {
  const { user } = useStore()
  const [q, setQ] = useState("")
  const [provinceCode, setProvinceCode] = useState("01")
  const [districtCode, setDistrictCode] = useState("")

  const [totalJobsCount, setTotalJobsCount] = useState<number>(jobs.length)
  const [featuredJobs, setFeaturedJobs] = useState<JobSummaryDto[]>([])
  const [isLoadingFeatured, setIsLoadingFeatured] = useState(true)
  const [apiCategories, setApiCategories] = useState<CategoryDto[]>([])
  const [, setIsLoadingCategories] = useState(true)

  useEffect(() => {
    let isMounted = true

    // 1. Tải danh sách việc làm nổi bật (Featured Jobs)
    jobsApi.getFeaturedJobs(4)
      .then((data) => {
        if (isMounted && data && data.length > 0) {
          setFeaturedJobs(data)
        }
      })
      .catch((err) => {
        console.warn("Không thể tải danh sách việc nổi bật:", err)
      })
      .finally(() => {
        if (isMounted) setIsLoadingFeatured(false)
      })

    // 2. Tải danh mục ngành nghề (Categories)
    categoriesApi.getCategories()
      .then((data) => {
        if (isMounted && data && data.length > 0) {
          setApiCategories(data)
        }
      })
      .catch((err) => {
        console.warn("Không thể tải danh mục ngành nghề:", err)
      })
      .finally(() => {
        if (isMounted) setIsLoadingCategories(false)
      })

    // 3. Tải tổng số lượng việc làm đang mở (Total Active Jobs)
    jobsApi.getActiveJobsCount()
      .then((count) => {
        if (isMounted && count > 0) {
          setTotalJobsCount(count)
        }
      })
      .catch((err) => {
        console.warn("Không thể lấy tổng số việc làm:", err)
      })

    return () => {
      isMounted = false
    }
  }, [])

  // Ghép nối danh mục thực tế từ backend với preset giao diện màu sắc
  const displayCategories: CategoryDisplay[] = useMemo(() => {
    if (apiCategories.length === 0) return fallbackCategories

    return apiCategories.map((c, index) => {
      const lower = c.name.toLowerCase()
      const found = visualPresets.find((p) => lower.includes(p.match))
      const fallback = visualPresets[index % visualPresets.length]
      const preset = found || fallback

      return {
        id: c.id,
        name: c.name,
        queryKey: c.name,
        count: c.totalActiveJobs,
        bg: preset.bg,
        fg: preset.fg,
        photo: preset.photo,
        alt: preset.alt,
      }
    })
  }, [apiCategories])

  const go = (e: React.FormEvent) => {
    e.preventDefault()
    const p = new URLSearchParams()
    if (q) p.set("q", q)
    if (provinceCode) p.set("province", provinceCode)
    if (districtCode) p.set("district", districtCode)
    window.location.hash = `#/jobs?${p}`
  }

  return (
    <div className="overflow-x-clip">
      <section className="wash relative">
        <div className="mx-auto grid max-w-6xl items-center gap-8 px-5 pb-16 pt-12 lg:grid-cols-[1.1fr_0.9fr] lg:pb-24 lg:pt-16">
          <div className="relative z-10">
            <p className="mb-4 font-hand text-xl text-brand">{totalJobsCount} tin tuyển dụng đang mở</p>
            <h1 className="font-display text-[2.75rem] font-extrabold leading-[1.02] tracking-tight text-navy sm:text-6xl lg:text-[4.25rem]">
              Việc thật,
              <br />
              <span className="grad-text">tương lai sáng.</span>
            </h1>
            <p className="mt-6 max-w-md text-lg leading-relaxed text-ink-soft">
              Tìm việc <span className="marker font-semibold text-navy">part-time khớp lịch học</span>, gần trường và minh bạch mức lương. Tích lũy kinh nghiệm, kiếm thêm thu nhập ngay từ năm nhất.
            </p>

            <form onSubmit={go} className="mt-8 flex max-w-2xl flex-col gap-2 rounded-[28px] bg-white p-2 shadow-[0_24px_60px_-24px_rgba(29,78,216,.45)] sm:flex-row sm:items-center sm:rounded-full">
              <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Vị trí, từ khóa, công ty" aria-label="Từ khóa" className="min-w-0 flex-1 rounded-full px-5 py-3 text-[15px] placeholder:text-ink-soft/60 focus:outline-none" />
              <AdministrativeSelect provinceCode={provinceCode} districtCode={districtCode} onProvinceChange={setProvinceCode} onDistrictChange={setDistrictCode} layout="search-bar" />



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
              Việc thật,
              <br />
              lương thật
            </span>
            <div className="absolute bottom-6 right-0 z-20 rounded-2xl bg-white px-4 py-3 shadow-xl">
              <p className="font-display text-2xl font-extrabold text-brand">{totalJobsCount}</p>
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
          {displayCategories.map((c) => (
            <li key={c.id ?? c.name}>
              <a href={`#/jobs?cat=${encodeURIComponent(c.queryKey)}`} className={`group relative block h-56 overflow-hidden rounded-[28px] ${c.bg} transition-transform duration-300 hover:-translate-y-1.5`}>
                <img src={img(c.photo, 420, 460)} alt={c.alt} loading="lazy" className="absolute bottom-0 right-0 h-[88%] w-[52%] rounded-tl-[36px] object-cover transition-transform duration-500 group-hover:scale-105" />
                <div className="relative flex h-full w-[52%] flex-col justify-between p-6">
                  <div>
                    <h3 className={`font-display text-xl font-bold leading-tight ${c.fg}`}>{c.name}</h3>
                    <p className="mt-1 text-sm text-navy/60">{c.count >= 10 ? `${c.count}+ việc làm` : c.count > 0 ? `${c.count} việc làm` : "Đang mở tuyển"}</p>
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
              ["Tạo hồ sơ", "Khai báo kỹ năng, khu vực và khung giờ rảnh của bạn.", "bg-ice text-brand"],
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

        {isLoadingFeatured ? (
          <div className="grid gap-5 md:grid-cols-2">
            {[1, 2, 3, 4].map((i) => (
              <div key={i} className="animate-pulse rounded-3xl border border-rule bg-white p-5">
                <div className="flex items-start gap-4">
                  <div className="size-14 rounded-2xl bg-mist shrink-0" />
                  <div className="flex-1 space-y-2">
                    <div className="h-5 w-3/4 rounded bg-mist" />
                    <div className="h-4 w-1/2 rounded bg-mist" />
                  </div>
                </div>
                <div className="mt-4 flex gap-2">
                  <div className="h-6 w-20 rounded-full bg-mist" />
                  <div className="h-6 w-24 rounded-full bg-mist" />
                  <div className="h-6 w-28 rounded-full bg-mist" />
                </div>
                <div className="mt-4 flex items-center justify-between">
                  <div className="h-4 w-20 rounded bg-mist" />
                  <div className="h-4 w-24 rounded bg-mist" />
                </div>
              </div>
            ))}
          </div>
        ) : (
          <div className="grid gap-5 md:grid-cols-2">
            {(featuredJobs.length > 0 ? featuredJobs : [jobs[0], jobs[1], jobs[2], jobs[11]]).map((j) => (
              <JobCard key={j.id} j={j} />
            ))}
          </div>
        )}
      </section>

      <section className="px-5 pb-24">
        <div className="relative mx-auto max-w-6xl overflow-hidden rounded-[36px] bg-gradient-to-br from-brand via-[#2a63ff] to-[#19b6e0] px-8 py-14 text-white sm:px-14">
          <div className="absolute -right-10 -top-10 size-56 rounded-full bg-sun/90" />
          <div className="absolute bottom-0 right-24 hidden size-24 rounded-full bg-aqua/80 md:block" />
          <div className="relative grid items-center gap-10 md:grid-cols-[1.2fr_1fr]">
            <div>
              <span className="inline-block -rotate-2 bg-sun px-3 py-1 font-hand text-lg text-navy">
                {user ? "Tiện ích" : "Mới"}
              </span>
              <h2 className="mt-4 font-display text-3xl font-extrabold leading-tight sm:text-4xl">
                {user ? `Chào mừng trở lại, ${user.name}!` : "Mang cơ hội theo bạn mọi nơi"}
              </h2>
              <p className="mt-3 max-w-md text-white/85">
                {user
                  ? user.role === "recruiter"
                    ? "Đăng tin tuyển dụng nhanh chóng, quản lý ứng viên và kết nối sinh viên tiềm năng ngay hôm nay."
                    : "Lưu lại việc làm yêu thích, cập nhật lịch rảnh/bận và nhận gợi ý ca làm khớp thời khóa biểu."
                  : "Tạo tài khoản để lưu việc yêu thích, khai báo lịch rảnh/bận và nhận gợi ý ca làm khớp thời khóa biểu."}
              </p>
              <div className="mt-7 flex flex-wrap gap-3">
                {!user ? (
                  <>
                    <a href="#/register" className={linkBtn("accent")}>Tạo tài khoản miễn phí</a>
                    <a href="#/login" className="inline-flex items-center rounded-full border-2 border-white/60 px-6 py-3 text-sm font-semibold hover:bg-white hover:text-brand">Đăng nhập</a>
                  </>
                ) : user.role === "recruiter" ? (
                  <>
                    <a href="#/r/job/new" className={linkBtn("accent")}>+ Đăng tin tuyển dụng</a>
                    <a href="#/r/jobs" className="inline-flex items-center rounded-full border-2 border-white/60 px-6 py-3 text-sm font-semibold hover:bg-white hover:text-brand">Quản lý tin đăng</a>
                  </>
                ) : (
                  <>
                    <a href="#/jobs" className={linkBtn("accent")}>Khám phá việc làm</a>
                    <a href="#/schedule" className="inline-flex items-center rounded-full border-2 border-white/60 px-6 py-3 text-sm font-semibold hover:bg-white hover:text-brand">Xem lịch cá nhân</a>
                  </>
                )}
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
