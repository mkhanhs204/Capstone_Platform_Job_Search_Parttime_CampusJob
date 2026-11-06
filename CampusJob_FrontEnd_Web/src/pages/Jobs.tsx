import { useEffect, useState } from "react"
import { JobCard } from "../components/JobCard"
import { JobSearchBox } from "../components/JobSearchBox"
import { hourly, jobs as mockJobs } from "../data"
import { categoriesApi, jobsApi, type CategoryDto, type JobSearchQuery, type JobSummaryDto } from "../api"
import { useStore } from "../store"
import { saveSearchKeyword } from "../utils/jobSearchHelper"

const PER = 6
const times = ["Buổi sáng", "Buổi chiều", "Buổi tối"]
const shifts = ["Ca cố định", "Ca linh hoạt"]
const pays = [
  ["low", "Dưới 25.000đ/giờ"],
  ["mid", "25.000 – 40.000đ/giờ"],
  ["high", "Trên 40.000đ/giờ"],
] as const

const fold = (s: string) => s.normalize("NFD").replace(/[̀-ͯ]/g, "").replace(/đ/g, "d").toLowerCase()

export default function Jobs({ params }: { params: URLSearchParams }) {
  const state = useStore()
  const userKey = state.user?.id || state.user?.email || "guest"

  const initialQ = params.get("q") ?? ""
  const [q, setQ] = useState(initialQ)
  const [debouncedQ, setDebouncedQ] = useState(initialQ)
  const [area, setArea] = useState(params.get("area") ?? "")
  const [selectedCatId, setSelectedCatId] = useState<number | undefined>(undefined)
  const [selectedCatName, setSelectedCatName] = useState<string>(params.get("cat") ?? "")
  const [pay, setPay] = useState("")
  const [ts, setTs] = useState<string[]>([])
  const [sh, setSh] = useState<string[]>([])
  const [sort, setSort] = useState("new")
  const [page, setPage] = useState(1)
  const [more, setMore] = useState(false)

  const [categoriesList, setCategoriesList] = useState<CategoryDto[]>([])
  const [jobItems, setJobItems] = useState<JobSummaryDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)

  // Lưu từ khóa từ URL vào lịch sử nếu người dùng điều hướng từ link có sẵn ?q=...
  useEffect(() => {
    const urlQuery = params.get("q")?.trim()
    if (urlQuery) {
      saveSearchKeyword(urlQuery, userKey)
    }
  }, [params, userKey])

  // Debounce từ khóa lọc danh sách việc làm để mượt mà khi người dùng đang gõ
  useEffect(() => {
    if (!q.trim()) {
      setDebouncedQ("")
      return
    }
    const timer = window.setTimeout(() => {
      setDebouncedQ(q)
    }, 250)
    return () => window.clearTimeout(timer)
  }, [q])

  // 1. Tải danh sách ngành nghề thực tế từ backend
  useEffect(() => {
    let isMounted = true
    categoriesApi.getCategories().then((data) => {
      if (isMounted && data && data.length > 0) {
        setCategoriesList(data)
        // Nếu URL có param cat, map sang categoryId
        const initialCatName = params.get("cat")
        if (initialCatName) {
          const found = data.find((c) => c.name.toLowerCase() === initialCatName.toLowerCase())
          if (found) {
            setSelectedCatId(found.id)
            setSelectedCatName(found.name)
          }
        }
      }
    }).catch(() => {
      // ignore
    })
    return () => { isMounted = false }
  }, [params])

  // 2. Tải danh sách việc làm theo bộ lọc và phân trang từ API
  useEffect(() => {
    let isMounted = true
    setLoading(true)

    const query: JobSearchQuery = {
      keyword: debouncedQ.trim() || (area ? area : undefined),
      categoryId: selectedCatId,
      minSalary: pay === "mid" ? 25000 : pay === "high" ? 40000 : undefined,
      maxSalary: pay === "low" ? 25000 : pay === "mid" ? 40000 : undefined,
      sortBy: sort === "pay" ? "salary" : "createdAt",
      sortOrder: "desc",
      page,
      pageSize: PER,
    }

    jobsApi.getJobs(query)
      .then((res) => {
        if (!isMounted) return
        if (res && res.items) {
          setJobItems(res.items)
          setTotalCount(res.totalCount)
          setTotalPages(Math.max(1, res.totalPages))
        }
      })
      .catch((err) => {
        console.warn("API getJobs failed, falling back to local data:", err)
        if (!isMounted) return
        // Fallback demo local filtering
        let r = mockJobs.filter((j) => {
          const hay = fold(`${j.title} ${j.company} ${j.tagline} ${j.cat} ${j.district}`)
          if (debouncedQ && !fold(debouncedQ).split(" ").every((w) => hay.includes(w))) return false
          if (area && j.district !== area) return false
          if (selectedCatName && j.cat !== selectedCatName) return false
          if (ts.length && !ts.includes(j.time)) return false
          if (sh.length && !sh.includes(j.shiftType)) return false
          const h = hourly(j)
          if (pay === "low" && h >= 25000) return false
          if (pay === "mid" && (h < 25000 || h > 40000)) return false
          if (pay === "high" && h <= 40000) return false
          return true
        })
        if (sort === "pay") r = [...r].sort((a, b) => hourly(b) - hourly(a))
        const p = Math.max(1, Math.ceil(r.length / PER))
        const cur = Math.min(page, p)
        setJobItems(r.slice((cur - 1) * PER, cur * PER) as unknown as JobSummaryDto[])
        setTotalCount(r.length)
        setTotalPages(p)
      })
      .finally(() => {
        if (isMounted) setLoading(false)
      })

    return () => { isMounted = false }
  }, [debouncedQ, area, selectedCatId, selectedCatName, pay, ts, sh, sort, page])

  const toggleCategory = (cat: CategoryDto) => {
    if (selectedCatId === cat.id) {
      setSelectedCatId(undefined)
      setSelectedCatName("")
    } else {
      setSelectedCatId(cat.id)
      setSelectedCatName(cat.name)
    }
    setPage(1)
  }

  const toggle = (arr: string[], set: (v: string[]) => void, v: string) => {
    set(arr.includes(v) ? arr.filter((x) => x !== v) : [...arr, v])
    setPage(1)
  }

  const chips: [string, () => void][] = [
    ...(q ? [[`Từ khóa: "${q}"`, () => { setQ(""); setDebouncedQ("") }] as [string, () => void]] : []),
    ...(area ? [[`Khu vực: ${area}`, () => setArea("")] as [string, () => void]] : []),
    ...(selectedCatName ? [[`Ngành: ${selectedCatName}`, () => { setSelectedCatId(undefined); setSelectedCatName("") }] as [string, () => void]] : []),
    ...(pay ? [[pays.find((p) => p[0] === pay)![1], () => setPay("")] as [string, () => void]] : []),
    ...ts.map((c) => [c, () => toggle(ts, setTs, c)] as [string, () => void]),
    ...sh.map((c) => [c, () => toggle(sh, setSh, c)] as [string, () => void]),
  ]

  const clear = () => {
    setQ("")
    setDebouncedQ("")
    setArea("")
    setSelectedCatId(undefined)
    setSelectedCatName("")
    setPay("")
    setTs([])
    setSh([])
    setPage(1)
  }

  const visibleCats = more ? categoriesList : categoriesList.slice(0, 6)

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
          <h1 className="font-display text-3xl font-bold tracking-tight sm:text-4xl">Việc làm part-time sinh viên</h1>
          <p className="mt-1 text-ink-soft">Khám phá các cơ hội việc làm theo ca linh hoạt phù hợp lịch học.</p>
        </div>
        <span className="text-xs text-ink-soft font-mono">Dữ liệu thời gian thực</span>
      </div>

      <JobSearchBox
        variant="page"
        value={q}
        onChange={(nextVal) => {
          setQ(nextVal)
          setPage(1)
        }}
        area={area}
        onAreaChange={(nextArea) => {
          setArea(nextArea)
          setPage(1)
        }}
        onSubmitSearch={(finalKeyword, finalArea) => {
          setQ(finalKeyword)
          setDebouncedQ(finalKeyword)
          setArea(finalArea)
          setPage(1)
        }}
        categories={categoriesList}
      />

      {chips.length > 0 && (
        <div className="mt-4 flex flex-wrap items-center gap-2 text-sm">
          <span className="text-ink-soft">Bộ lọc đang áp dụng:</span>
          {chips.map(([l, rm]) => (
            <button
              key={l}
              onClick={rm}
              className="inline-flex items-center gap-1 rounded-full border border-brand/40 bg-sky px-3 py-1 hover:border-brand text-xs font-medium"
            >
              {l} <span aria-hidden className="text-ink-soft">×</span>
              <span className="sr-only">Bỏ lọc</span>
            </button>
          ))}
          <button
            onClick={clear}
            className="ml-2 text-xs font-semibold uppercase tracking-wider underline underline-offset-4 hover:text-brand"
          >
            Xóa tất cả
          </button>
        </div>
      )}

      <div className="mt-8 grid gap-8 lg:grid-cols-[260px_1fr]">
        <aside className="h-fit rounded-3xl border border-rule bg-white/60 p-5">
          <div className="mb-4 flex items-center justify-between">
            <h2 className="font-display text-lg font-bold">Bộ lọc</h2>
            <button
              onClick={clear}
              className="text-xs font-semibold uppercase tracking-wider text-ink-soft hover:text-brand"
            >
              Đặt lại
            </button>
          </div>

          <Group title="Ngành nghề">
            {visibleCats.map((c) => (
              <Check
                key={c.id}
                on={selectedCatId === c.id}
                onChange={() => toggleCategory(c)}
                label={c.name}
                right={<span className="text-xs text-ink-soft">{c.totalActiveJobs}</span>}
              />
            ))}
            {categoriesList.length > 6 && !more && (
              <button
                type="button"
                onClick={() => setMore(true)}
                className="text-xs font-semibold text-brand underline-offset-4 hover:underline"
              >
                + Xem thêm ({categoriesList.length - 6})
              </button>
            )}
          </Group>

          <Group title="Mức lương theo giờ">
            {pays.map(([k, l]) => (
              <Check
                key={k}
                radio
                on={pay === k}
                onChange={() => {
                  setPay(pay === k ? "" : k)
                  setPage(1)
                }}
                label={l}
              />
            ))}
          </Group>

          <Group title="Khung giờ làm việc">
            {times.map((t) => (
              <Check key={t} on={ts.includes(t)} onChange={() => toggle(ts, setTs, t)} label={t} />
            ))}
          </Group>

          <Group title="Loại ca làm">
            {shifts.map((t) => (
              <Check key={t} on={sh.includes(t)} onChange={() => toggle(sh, setSh, t)} label={t} />
            ))}
          </Group>
        </aside>

        <div>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <p className="text-sm">
              <strong>{totalCount} việc làm</strong> {q || area || selectedCatId || pay ? "phù hợp" : "đang mở tuyển dụng"}
              <span className="ml-2 rounded bg-mist px-2 py-0.5 font-mono text-xs text-ink-soft">
                Trang {page} / {totalPages}
              </span>
            </p>
            <label className="flex items-center gap-2 text-sm text-ink-soft">
              Sắp xếp:
              <select
                value={sort}
                onChange={(e) => {
                  setSort(e.target.value)
                  setPage(1)
                }}
                className="rounded-2xl border border-rule bg-white px-3 py-1.5 text-sm font-medium text-ink focus:outline-none"
              >
                <option value="new">Mới nhất</option>
                <option value="pay">Lương cao nhất</option>
              </select>
            </label>
          </div>

          {loading ? (
            <div className="space-y-4">
              {[1, 2, 3, 4].map((i) => (
                <div key={i} className="h-36 animate-pulse rounded-3xl border border-rule bg-white p-5" />
              ))}
            </div>
          ) : jobItems.length === 0 ? (
            <div className="rounded-3xl border border-dashed border-rule p-12 text-center">
              <p className="font-display text-xl font-bold">Không tìm thấy công việc phù hợp</p>
              <p className="mt-2 text-sm text-ink-soft">
                Hãy thử bỏ bớt bộ lọc hoặc tìm kiếm với từ khóa khác.
              </p>
              <button
                onClick={clear}
                className="mt-5 text-sm font-semibold text-brand underline underline-offset-4"
              >
                Xóa tất cả bộ lọc
              </button>
            </div>
          ) : (
            <div className="space-y-4">
              {jobItems.map((j) => (
                <JobCard key={j.id} j={j} />
              ))}
            </div>
          )}

          {totalPages > 1 && (
            <div className="mt-8 flex justify-center items-center gap-1.5 text-sm">
              <button
                disabled={page === 1}
                onClick={() => setPage(page - 1)}
                className="size-9 rounded-full border border-rule disabled:opacity-40 flex items-center justify-center hover:border-brand"
                aria-label="Trang trước"
              >
                ‹
              </button>
              {Array.from({ length: totalPages }, (_, i) => i + 1).map((p) => (
                <button
                  key={p}
                  onClick={() => setPage(p)}
                  className={`size-9 rounded-full border flex items-center justify-center font-medium ${
                    p === page ? "border-brand bg-brand text-white font-bold" : "border-rule hover:border-brand"
                  }`}
                >
                  {p}
                </button>
              ))}
              <button
                disabled={page === totalPages}
                onClick={() => setPage(page + 1)}
                className="size-9 rounded-full border border-rule disabled:opacity-40 flex items-center justify-center hover:border-brand"
                aria-label="Trang sau"
              >
                ›
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  )
}
