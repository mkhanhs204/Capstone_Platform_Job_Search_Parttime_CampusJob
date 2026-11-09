import { useEffect, useMemo, useState } from "react"
import { JobCard, type JobCardInput } from "../components/JobCard"
import { JobSearchBox } from "../components/JobSearchBox"
import { hourly, jobs as mockJobs } from "../data"
import { getDistrictByCode, getProvinceByCode } from "../data/administrative"
import {
  categoriesApi,
  jobsApi,
  type CategoryDto,
  type JobSearchQuery,
  type JobSummaryDto,
  type MatchingJobDto,
} from "../api"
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

const fold = (s: string) =>
  s
    .normalize("NFD")
    .replace(/[̀-ͯ]/g, "")
    .replace(/đ/g, "d")
    .toLowerCase()

export default function Jobs({ params }: { params: URLSearchParams }) {
  const { user } = useStore()
  const userKey = user?.id || user?.email || "guest"

  const initialTab =
    params.get("tab") === "matching"
      ? "matching"
      : params.get("urgent") === "1" || params.get("urgent") === "true"
        ? "urgent"
        : "all"

  const initialQ = params.get("q") ?? ""
  const [activeTab, setActiveTab] = useState<"all" | "urgent" | "matching">(initialTab)
  const [q, setQ] = useState(initialQ)
  const [debouncedQ, setDebouncedQ] = useState(initialQ)
  const [provinceCode, setProvinceCode] = useState(
    params.get("province") ?? (params.get("area") ? "01" : "01")
  )
  const [districtCode, setDistrictCode] = useState(params.get("district") ?? "")
  const [selectedCatId, setSelectedCatId] = useState<number | undefined>(undefined)
  const [selectedCatName, setSelectedCatName] = useState<string>(params.get("cat") ?? "")
  const [onlyUrgent, setOnlyUrgent] = useState<boolean>(initialTab === "urgent")
  const [pay, setPay] = useState("")
  const [ts, setTs] = useState<string[]>([])
  const [sh, setSh] = useState<string[]>([])
  const [sort, setSort] = useState(initialTab === "matching" ? "match" : "new")
  const [page, setPage] = useState(1)
  const [more, setMore] = useState(false)

  const [categoriesList, setCategoriesList] = useState<CategoryDto[]>([])
  const [jobItems, setJobItems] = useState<JobSummaryDto[]>([])
  const [matchingJobs, setMatchingJobs] = useState<MatchingJobDto[]>([])
  const [loadingMatching, setLoadingMatching] = useState(false)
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

  // Đồng bộ khi URL params thay đổi
  useEffect(() => {
    const t =
      params.get("tab") === "matching"
        ? "matching"
        : params.get("urgent") === "1" || params.get("urgent") === "true"
          ? "urgent"
          : "all"
    setActiveTab(t)
    setOnlyUrgent(t === "urgent")
    if (t === "matching") setSort("match")
  }, [params.toString()])

  // 1. Tải danh sách ngành nghề thực tế từ backend
  useEffect(() => {
    let isMounted = true
    categoriesApi
      .getCategories()
      .then((data) => {
        if (isMounted && data && data.length > 0) {
          setCategoriesList(data)
          const initialCatName = params.get("cat")
          if (initialCatName) {
            const found = data.find(
              (c) =>
                c.name.toLowerCase() === initialCatName.toLowerCase() ||
                c.name.toLowerCase().includes(initialCatName.toLowerCase())
            )
            if (found) {
              setSelectedCatId(found.id)
              setSelectedCatName(found.name)
            }
          }
        }
      })
      .catch(() => {
        // ignore
      })
    return () => {
      isMounted = false
    }
  }, [params])

  // 2. Tải danh sách AI Matching cho ứng viên để hiển thị điểm % phù hợp & tab AI Matching
  useEffect(() => {
    let isMounted = true
    if (!user || (user.role && user.role !== "seeker")) {
      setMatchingJobs([])
      return
    }

    setLoadingMatching(true)
    jobsApi
      .getMatchingJobs(50)
      .then((data) => {
        if (isMounted && Array.isArray(data)) {
          setMatchingJobs(data)
        }
      })
      .catch((err) => {
        console.warn("Không thể tải danh sách AI Matching:", err)
      })
      .finally(() => {
        if (isMounted) setLoadingMatching(false)
      })

    return () => {
      isMounted = false
    }
  }, [user?.id, user?.role])

  // Bản đồ tra cứu nhanh điểm AI Matching theo jobId
  const matchingMap = useMemo(() => {
    const map = new Map<number, MatchingJobDto>()
    for (const m of matchingJobs) {
      map.set(Number(m.jobId), m)
    }
    return map
  }, [matchingJobs])

  // 3. Tải danh sách việc làm theo bộ lọc và phân trang từ API
  useEffect(() => {
    let isMounted = true
    setLoading(true)

    const selectedDist = getDistrictByCode(provinceCode, districtCode)
    const distName = selectedDist
      ? selectedDist.name.replace(/^Quận |^Huyện |^Thị xã |^Thành phố |^Phường |^Xã /, "")
      : ""

    const query: JobSearchQuery = {
      keyword: debouncedQ.trim() || undefined,
      provinceCode: provinceCode || undefined,
      districtCode: districtCode || undefined,
      categoryId: selectedCatId,
      minSalary: pay === "mid" ? 25000 : pay === "high" ? 40000 : undefined,
      maxSalary: pay === "low" ? 25000 : pay === "mid" ? 40000 : undefined,
      urgent: onlyUrgent || activeTab === "urgent" ? true : undefined,
      sortBy: sort === "pay" ? "salary" : "createdAt",
      sortOrder: "desc",
      page,
      pageSize: PER,
    }

    jobsApi
      .getJobs(query)
      .then((res) => {
        if (!isMounted) return
        if (res && res.items) {
          // Luôn đảm bảo tin tuyển gấp được ưu tiên lên đầu
          const sortedItems = [...res.items].sort((a, b) => {
            if (a.urgent !== b.urgent) return a.urgent ? -1 : 1
            return 0
          })
          setJobItems(sortedItems)
          setTotalCount(res.totalCount)
          setTotalPages(Math.max(1, res.totalPages))
        }
      })
      .catch((err) => {
        console.warn("API getJobs failed, falling back to local data:", err)
        if (!isMounted) return
        let r = mockJobs.filter((j) => {
          const hay = fold(`${j.title} ${j.company} ${j.tagline} ${j.cat} ${j.district}`)
          if (debouncedQ && !fold(debouncedQ).split(" ").every((w) => hay.includes(w))) return false
          if (distName && !fold(j.district).includes(fold(distName))) return false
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

    return () => {
      isMounted = false
    }
  }, [
    debouncedQ,
    provinceCode,
    districtCode,
    selectedCatId,
    selectedCatName,
    onlyUrgent,
    activeTab,
    pay,
    ts,
    sh,
    sort,
    page,
  ])

  // Lọc danh sách AI Matching theo các bộ lọc trên trang khi đang ở tab "matching" hoặc sort === "match"
  const filteredMatchingJobs = useMemo(() => {
    return matchingJobs.filter((m) => {
      if (debouncedQ.trim()) {
        const hay = fold(`${m.title} ${m.companyName} ${m.category} ${m.address ?? ""}`)
        if (!fold(debouncedQ).split(" ").every((w) => hay.includes(w))) return false
      }
      if (selectedCatName) {
        const jobCat = fold(m.category || "")
        const targetCat = fold(selectedCatName)
        if (!jobCat.includes(targetCat) && !targetCat.includes(jobCat)) return false
      }
      if (onlyUrgent && !m.urgent) return false
      const s = Number(m.salaryPerHour || 0)
      if (pay === "low" && s >= 25000) return false
      if (pay === "mid" && (s < 25000 || s > 40000)) return false
      if (pay === "high" && s <= 40000) return false
      return true
    })
  }, [matchingJobs, debouncedQ, selectedCatName, onlyUrgent, pay])

  // Gắn thêm điểm AI Matching & highlights vào danh sách việc làm chung
  const enrichedJobItems: JobCardInput[] = useMemo(() => {
    const list = jobItems.map((j) => {
      const m = matchingMap.get(Number(j.id))
      if (!m) return j
      return {
        ...j,
        matchScore: m.matchScore,
        distanceKm: j.distanceKm ?? m.distanceKm,
        highlights: m.explanation?.highlights ?? [],
      }
    })
    return list
  }, [jobItems, matchingMap])

  // Tách nhóm Tin tuyển gấp ưu tiên và các tin còn lại khi xem tab "all"
  const urgentItemsInCurrentPage = useMemo(
    () =>
      enrichedJobItems.filter((j) =>
        "urgent" in j ? Boolean(j.urgent) : false
      ),
    [enrichedJobItems]
  )
  const regularItemsInCurrentPage = useMemo(
    () =>
      enrichedJobItems.filter((j) =>
        "urgent" in j ? !j.urgent : true
      ),
    [enrichedJobItems]
  )

  const switchTab = (nextTab: "all" | "urgent" | "matching") => {
    setActiveTab(nextTab)
    setPage(1)
    if (nextTab === "urgent") {
      setOnlyUrgent(true)
      if (sort === "match") setSort("new")
    } else if (nextTab === "matching") {
      setOnlyUrgent(false)
      setSort("match")
    } else {
      setOnlyUrgent(false)
      if (sort === "match") setSort("new")
    }
  }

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
    ...(onlyUrgent
      ? [
          [
            "🚨 Chỉ tin tuyển gấp",
            () => {
              setOnlyUrgent(false)
              if (activeTab === "urgent") setActiveTab("all")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : []),
    ...(q
      ? [
          [
            `Từ khóa: "${q}"`,
            () => {
              setQ("")
              setDebouncedQ("")
            },
          ] as [string, () => void],
        ]
      : []),
    ...(districtCode
      ? [
          [
            `Khu vực: ${getDistrictByCode(provinceCode, districtCode)?.name ?? districtCode}`,
            () => {
              setDistrictCode("")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : provinceCode && provinceCode !== "01"
        ? [
            [
              `Tỉnh/Thành: ${getProvinceByCode(provinceCode)?.name ?? provinceCode}`,
              () => {
                setProvinceCode("01")
                setDistrictCode("")
                setPage(1)
              },
            ] as [string, () => void],
          ]
        : []),
    ...(selectedCatName
      ? [
          [
            `Ngành: ${selectedCatName}`,
            () => {
              setSelectedCatId(undefined)
              setSelectedCatName("")
            },
          ] as [string, () => void],
        ]
      : []),
    ...(pay
      ? [[pays.find((p) => p[0] === pay)![1], () => setPay("")] as [string, () => void]]
      : []),
    ...ts.map((c) => [c, () => toggle(ts, setTs, c)] as [string, () => void]),
    ...sh.map((c) => [c, () => toggle(sh, setSh, c)] as [string, () => void]),
  ]

  const clear = () => {
    setQ("")
    setDebouncedQ("")
    setProvinceCode("01")
    setDistrictCode("")
    setSelectedCatId(undefined)
    setSelectedCatName("")
    setOnlyUrgent(false)
    if (activeTab === "urgent") setActiveTab("all")
    setPay("")
    setTs([])
    setSh([])
    setPage(1)
  }

  const visibleCats = more ? categoriesList : categoriesList.slice(0, 6)

  const Group = ({ title, children }: { title: string; children: React.ReactNode }) => (
    <fieldset className="border-t border-rule py-4 first:border-0 first:pt-0">
      <legend className="mb-2.5 text-xs font-semibold uppercase tracking-[0.14em] text-ink-soft">
        {title}
      </legend>
      <div className="space-y-2 text-sm">{children}</div>
    </fieldset>
  )

  const Check = ({
    on,
    onChange,
    label,
    right,
    radio,
  }: {
    on: boolean
    onChange: () => void
    label: string
    right?: React.ReactNode
    radio?: boolean
  }) => (
    <label className="flex cursor-pointer items-center gap-2.5">
      <input
        type={radio ? "radio" : "checkbox"}
        checked={on}
        onChange={onChange}
        className="size-4 accent-[var(--color-brand)]"
      />
      <span className="flex-1">{label}</span>
      {right}
    </label>
  )

  const isMatchingMode = activeTab === "matching" || sort === "match"

  return (
    <div className="mx-auto max-w-6xl px-5 py-10">
      <nav className="text-sm text-ink-soft">
        <a href="#/home" className="hover:text-ink">
          Trang chủ
        </a>{" "}
        / <span className="text-ink">Việc làm</span>
      </nav>
      <div className="mt-3 flex flex-wrap items-end justify-between gap-3 border-b border-rule pb-6">
        <div>
          <h1 className="font-display text-3xl font-bold tracking-tight sm:text-4xl">
            Việc làm part-time sinh viên
          </h1>
          <p className="mt-1 text-ink-soft">
            Ưu tiên hiển thị tin tuyển gấp và gợi ý ca làm khớp lịch học bằng AI Matching.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {user?.role === "seeker" && (
            <>
              <a
                href="#/schedule"
                className="inline-flex items-center gap-1 rounded-full border border-emerald-300 bg-emerald-50 px-3.5 py-1.5 text-xs font-bold text-emerald-800 hover:bg-emerald-100"
              >
                ⏰ Khung giờ nhận việc
              </a>
              <a
                href="#/preferences"
                className="inline-flex items-center gap-1 rounded-full border border-brand/30 bg-sky/70 px-3.5 py-1.5 text-xs font-bold text-brand hover:bg-sky"
              >
                🎯 Trọng số AI
              </a>
            </>
          )}
        </div>
      </div>

      <JobSearchBox
        variant="page"
        value={q}
        onChange={(nextVal) => {
          setQ(nextVal)
          setPage(1)
        }}
        provinceCode={provinceCode}
        districtCode={districtCode}
        onProvinceChange={(p) => {
          setProvinceCode(p)
          setDistrictCode("")
          setPage(1)
        }}
        onDistrictChange={(d) => {
          setDistrictCode(d)
          setPage(1)
        }}
        onSubmitSearch={(finalKeyword) => {
          setQ(finalKeyword)
          setDebouncedQ(finalKeyword)
          setPage(1)
        }}
        categories={categoriesList}
      />

      {/* THANH CHUYỂN NHANH CHẾ ĐỘ XEM: TẤT CẢ | TUYỂN GẤP | AI MATCHING */}
      <div className="mt-6 flex flex-wrap items-center justify-between gap-3">
        <div className="inline-flex flex-wrap items-center gap-1.5 rounded-2xl border border-rule bg-white p-1.5 shadow-2xs">
          <button
            type="button"
            onClick={() => switchTab("all")}
            className={`rounded-xl px-4 py-2 text-xs font-bold transition-all ${
              activeTab === "all" && sort !== "match"
                ? "bg-navy text-white shadow-xs"
                : "text-ink-soft hover:bg-snow hover:text-ink"
            }`}
          >
            📋 Tất cả việc làm
          </button>
          <button
            type="button"
            onClick={() => switchTab("urgent")}
            className={`inline-flex items-center gap-1.5 rounded-xl px-4 py-2 text-xs font-bold transition-all ${
              activeTab === "urgent"
                ? "bg-red-600 text-white shadow-xs"
                : "text-red-700 hover:bg-red-50"
            }`}
          >
            <span className="size-2 rounded-full bg-current animate-pulse" />
            🚨 Tin tuyển gấp ưu tiên
          </button>
          <button
            type="button"
            onClick={() => switchTab("matching")}
            className={`inline-flex items-center gap-1.5 rounded-xl px-4 py-2 text-xs font-bold transition-all ${
              isMatchingMode
                ? "bg-brand text-white shadow-xs"
                : "text-brand hover:bg-sky"
            }`}
          >
            ✨ Gợi ý phù hợp (AI Matching)
            {matchingJobs.length > 0 && (
              <span
                className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                  isMatchingMode ? "bg-white text-brand" : "bg-brand/10 text-brand"
                }`}
              >
                {matchingJobs.length}
              </span>
            )}
          </button>
        </div>
      </div>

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

          <Group title="Mức độ ưu tiên">
            <label className="flex cursor-pointer items-center justify-between gap-2.5 rounded-2xl border border-red-200 bg-red-50/70 px-3 py-2.5 text-xs font-bold text-red-700">
              <span className="flex items-center gap-2">
                <input
                  type="checkbox"
                  checked={onlyUrgent}
                  onChange={() => {
                    const next = !onlyUrgent
                    setOnlyUrgent(next)
                    if (next) setActiveTab("urgent")
                    else if (activeTab === "urgent") setActiveTab("all")
                    setPage(1)
                  }}
                  className="size-4 accent-red-600"
                />
                🚨 Chỉ hiện tin tuyển gấp
              </span>
            </label>
          </Group>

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
              <Check
                key={t}
                on={ts.includes(t)}
                onChange={() => toggle(ts, setTs, t)}
                label={t}
              />
            ))}
          </Group>

          <Group title="Loại ca làm">
            {shifts.map((t) => (
              <Check
                key={t}
                on={sh.includes(t)}
                onChange={() => toggle(sh, setSh, t)}
                label={t}
              />
            ))}
          </Group>
        </aside>

        <div>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <p className="text-sm">
              {isMatchingMode ? (
                <>
                  <strong>{filteredMatchingJobs.length} việc làm</strong> phù hợp theo{" "}
                  <span className="font-semibold text-brand">AI Matching</span>
                </>
              ) : (
                <>
                  <strong>{totalCount} việc làm</strong>{" "}
                  {q || districtCode || selectedCatId || pay || onlyUrgent
                    ? "phù hợp"
                    : "đang mở tuyển dụng"}
                  <span className="ml-2 rounded bg-mist px-2 py-0.5 font-mono text-xs text-ink-soft">
                    Trang {page} / {totalPages}
                  </span>
                </>
              )}
            </p>
            <label className="flex items-center gap-2 text-sm text-ink-soft">
              Sắp xếp:
              <select
                value={sort}
                onChange={(e) => {
                  const val = e.target.value
                  setSort(val)
                  if (val === "match") setActiveTab("matching")
                  else if (activeTab === "matching") setActiveTab("all")
                  setPage(1)
                }}
                className="rounded-2xl border border-rule bg-white px-3 py-1.5 text-sm font-medium text-ink focus:outline-none"
              >
                <option value="new">Ưu tiên tuyển gấp & Mới nhất</option>
                <option value="match">✨ Độ phù hợp (AI Matching)</option>
                <option value="pay">Lương cao nhất</option>
              </select>
            </label>
          </div>

          {/* CHẾ ĐỘ XEM AI MATCHING */}
          {isMatchingMode ? (
            <div>
              <div className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-brand/25 bg-gradient-to-r from-sky/80 via-white to-emerald-50/70 px-4 py-3 text-xs">
                <div className="flex items-center gap-2 text-navy">
                  <span className="text-base">✨</span>
                  <span>
                    Xếp hạng theo <strong>4 trọng số AI</strong> (Khớp lịch, Khoảng cách, Lương, Ngành nghề) và tự động ẩn ca trùng lịch đã chốt.
                  </span>
                </div>
                <div className="flex items-center gap-2">
                  <a
                    href="#/schedule"
                    className="font-bold text-emerald-700 underline underline-offset-2 hover:text-emerald-900"
                  >
                    Chỉnh lịch nhận việc →
                  </a>
                  <span className="text-rule">|</span>
                  <a
                    href="#/preferences"
                    className="font-bold text-brand underline underline-offset-2 hover:text-navy"
                  >
                    Chỉnh trọng số →
                  </a>
                </div>
              </div>

              {!user ? (
                <div className="rounded-3xl border border-dashed border-brand/40 bg-white p-10 text-center">
                  <p className="font-display text-xl font-bold text-navy">
                    Vui lòng đăng nhập để sử dụng AI Matching
                  </p>
                  <p className="mt-2 text-sm text-ink-soft">
                    Hệ thống cần biết Khung giờ nhận việc và Tiêu chí của bạn để tính điểm % phù hợp.
                  </p>
                  <a
                    href="#/login?next=jobs"
                    className="mt-5 inline-flex rounded-full bg-brand px-6 py-2.5 text-sm font-semibold text-white hover:bg-[#1741b8]"
                  >
                    Đăng nhập ngay →
                  </a>
                </div>
              ) : loadingMatching ? (
                <div className="space-y-4">
                  {[1, 2, 3].map((i) => (
                    <div
                      key={i}
                      className="h-36 animate-pulse rounded-3xl border border-rule bg-white p-5"
                    />
                  ))}
                </div>
              ) : filteredMatchingJobs.length === 0 ? (
                <div className="rounded-3xl border border-dashed border-rule bg-white p-12 text-center">
                  <p className="font-display text-xl font-bold text-navy">
                    Chưa có công việc khớp với bộ lọc hiện tại
                  </p>
                  <p className="mt-2 text-sm text-ink-soft">
                    Hãy thử mở rộng khung giờ nhận việc, tăng bán kính tìm kiếm hoặc xóa bớt bộ lọc.
                  </p>
                  <div className="mt-5 flex flex-wrap justify-center gap-3">
                    <a
                      href="#/schedule"
                      className="rounded-full bg-emerald-600 px-5 py-2.5 text-xs font-bold text-white hover:bg-emerald-700"
                    >
                      ⏰ Mở thêm khung giờ nhận việc
                    </a>
                    <a
                      href="#/preferences"
                      className="rounded-full border border-brand/40 bg-white px-5 py-2.5 text-xs font-bold text-brand hover:bg-sky"
                    >
                      🎯 Điều chỉnh tiêu chí & bán kính
                    </a>
                  </div>
                </div>
              ) : (
                <div className="space-y-4">
                  {filteredMatchingJobs.map((m) => (
                    <JobCard key={m.jobId} j={m} />
                  ))}
                </div>
              )}
            </div>
          ) : loading ? (
            <div className="space-y-4">
              {[1, 2, 3, 4].map((i) => (
                <div
                  key={i}
                  className="h-36 animate-pulse rounded-3xl border border-rule bg-white p-5"
                />
              ))}
            </div>
          ) : enrichedJobItems.length === 0 ? (
            <div className="rounded-3xl border border-dashed border-rule p-12 text-center">
              <p className="font-display text-xl font-bold">
                Không tìm thấy công việc phù hợp
              </p>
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
            <div className="space-y-6">
              {/* KHỐI 1 (ƯU TIÊN CAO NHẤT): TIN TUYỂN GẤP */}
              {urgentItemsInCurrentPage.length > 0 && (
                <div className="rounded-3xl border border-red-200/80 bg-red-50/35 p-4 sm:p-5">
                  <div className="mb-3 flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <span className="inline-flex items-center gap-1.5 rounded-full bg-red-600 px-3 py-1 text-xs font-bold text-white">
                        <span className="size-1.5 rounded-full bg-white animate-ping" />
                        🚨 Tin tuyển gấp ưu tiên ({urgentItemsInCurrentPage.length})
                      </span>
                      <span className="text-xs text-ink-soft hidden sm:inline">
                        Cần người đi làm ngay · Duyệt hồ sơ nhanh
                      </span>
                    </div>
                  </div>
                  <div className="space-y-4">
                    {urgentItemsInCurrentPage.map((j, idx) => (
                      <JobCard key={"id" in j ? j.id : idx} j={j} />
                    ))}
                  </div>
                </div>
              )}

              {/* KHỐI 2: CÁC TIN TUYỂN DỤNG KHÁC */}
              {regularItemsInCurrentPage.length > 0 && (
                <div className="space-y-4">
                  {urgentItemsInCurrentPage.length > 0 && (
                    <div className="flex items-center gap-2 pt-2">
                      <h3 className="text-xs font-bold uppercase tracking-wider text-ink-soft">
                        Các tin tuyển dụng khác ({regularItemsInCurrentPage.length})
                      </h3>
                      <div className="h-px flex-1 bg-rule" />
                    </div>
                  )}
                  {regularItemsInCurrentPage.map((j, idx) => (
                    <JobCard key={"id" in j ? j.id : idx} j={j} />
                  ))}
                </div>
              )}
            </div>
          )}

          {!isMatchingMode && totalPages > 1 && (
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
                    p === page
                      ? "border-brand bg-brand text-white font-bold"
                      : "border-rule hover:border-brand"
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
