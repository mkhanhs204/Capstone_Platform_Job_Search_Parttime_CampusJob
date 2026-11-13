import { useEffect, useMemo, useState } from "react"
import { JobCardInput } from "../components/JobCard"
import { JobSearchBox } from "../components/JobSearchBox"
import { hourly } from "../data"
import { getDistrictByCode, getProvinceByCode } from "../data/administrative"
import {
  categoriesApi,
  formatShiftSalaryVi,
  jobsApi,
  savedJobsApi,
  type CategoryDto,
  type JobSearchQuery,
  type JobSummaryDto,
  type MatchingJobDto,
  type SavedJobDto,
} from "../api"
import { normalizeJobType } from "../api/recruiters"
import { actions, useStore } from "../store"
import { saveSearchKeyword } from "../utils/jobSearchHelper"

const PER = 6
const jobKinds = [
  ["", "Tất cả loại hình"],
  ["1", "Theo ca cụ thể"],
  ["2", "Part-time định kỳ theo tuần"],
  ["3", "Dự án / Freelance"],
] as const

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

const QUICK_TAGS = ["Phục vụ", "Bán hàng", "Gia sư", "Nhập liệu", "Sự kiện"]

function shuffleArray<T>(array: T[]): T[] {
  const arr = [...array]
  for (let i = arr.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[arr[i], arr[j]] = [arr[j], arr[i]]
  }
  return arr
}

export default function Jobs({ params }: { params: URLSearchParams }) {
  const { user, saved } = useStore()
  const userKey = user?.id || user?.email || "guest"

  const initialTab =
    params.get("tab") === "matching"
      ? "matching"
      : params.get("urgent") === "1" || params.get("urgent") === "true"
        ? "urgent"
        : params.get("tab") === "featured"
          ? "featured"
          : params.get("tab") === "saved"
            ? "saved"
            : "all"

  const initialQ = params.get("q") ?? ""
  const [activeTab, setActiveTab] = useState<"all" | "urgent" | "featured" | "matching" | "saved">(initialTab)
  const [q, setQ] = useState(initialQ)
  const [debouncedQ, setDebouncedQ] = useState(initialQ)
  const [provinceCode, setProvinceCode] = useState(
    params.get("province") ?? (params.get("area") ? "01" : "01")
  )
  const [districtCode, setDistrictCode] = useState(params.get("district") ?? "")
  const parseCatParams = (sp: URLSearchParams) => {
    const rawIds = sp.get("categories") ?? sp.get("categoryIds") ?? sp.get("category") ?? sp.get("categoryId")
    const rawCatName = sp.get("cat") ?? ""
    const ids: number[] = []
    const names: string[] = []

    if (rawIds) {
      for (const p of rawIds.split(",")) {
        const num = Number(p.trim())
        if (!isNaN(num) && num > 0) {
          if (!ids.includes(num)) ids.push(num)
        } else if (p.trim() && !names.includes(p.trim())) {
          names.push(p.trim())
        }
      }
    }
    if (rawCatName) {
      for (const p of rawCatName.split(",")) {
        if (p.trim() && !names.includes(p.trim())) names.push(p.trim())
      }
    }
    return { ids, names }
  }

  const initialCats = parseCatParams(params)
  const [selectedCatIds, setSelectedCatIds] = useState<number[]>(initialCats.ids)
  const [pendingCatNames, setPendingCatNames] = useState<string[]>(initialCats.names)
  const [onlyUrgent, setOnlyUrgent] = useState<boolean>(initialTab === "urgent")
  const [pay, setPay] = useState("")
  const [ts, setTs] = useState<string[]>(() =>
    params.get("time") === "evening" ? ["Buổi tối"] : []
  )
  const [sh, setSh] = useState<string[]>([])
  const [sort, setSort] = useState(initialTab === "matching" ? "match" : "new")
  const [jobKind, setJobKind] = useState("")
  const [remoteFilter, setRemoteFilter] = useState("")
  const [page, setPage] = useState(1)
  const [more, setMore] = useState(false)

  const [categoriesList, setCategoriesList] = useState<CategoryDto[]>([])
  const [jobItems, setJobItems] = useState<JobSummaryDto[]>([])
  const [matchingJobs, setMatchingJobs] = useState<MatchingJobDto[]>([])
  const [urgentJobs, setUrgentJobs] = useState<JobSummaryDto[]>([])
  const [featuredJobs, setFeaturedJobs] = useState<JobSummaryDto[]>([])
  const [recommendedJobs, setRecommendedJobs] = useState<JobSummaryDto[]>([])
  const [savedJobs, setSavedJobs] = useState<SavedJobDto[]>([])
  const [loadingSaved, setLoadingSaved] = useState(false)
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)

  // Tải danh sách việc làm đã lưu nếu đã đăng nhập
  useEffect(() => {
    let isMounted = true
    if (!user) {
      setSavedJobs([])
      return
    }
    setLoadingSaved(true)
    savedJobsApi
      .getMySavedJobs(1, 100)
      .then((res) => {
        if (isMounted && res?.items) {
          setSavedJobs(res.items)
        }
      })
      .catch((err) => {
        console.warn("Lỗi tải danh sách việc đã lưu:", err)
      })
      .finally(() => {
        if (isMounted) setLoadingSaved(false)
      })
    return () => {
      isMounted = false
    }
  }, [user?.id, activeTab, saved.length])

  // Tải dữ liệu thật cho 3 khối: Tuyển gấp (Random), Nổi bật, Gợi ý
  useEffect(() => {
    let isMounted = true

    // 1. Tải danh sách TUYỂN GẤP thật và xáo trộn ngẫu nhiên (Random)
    jobsApi
      .getJobs({ urgent: true, pageSize: 20 })
      .then((res) => {
        if (!isMounted) return
        if (res?.items && res.items.length > 0) {
          setUrgentJobs(shuffleArray(res.items))
        }
      })
      .catch((err) => console.warn("Lỗi tải tin tuyển gấp:", err))

    // 2. Tải danh sách NỔI BẬT thật
    jobsApi
      .getFeaturedJobs(6)
      .then((res) => {
        if (!isMounted) return
        if (Array.isArray(res) && res.length > 0) {
          setFeaturedJobs(res)
        } else {
          jobsApi
            .getJobs({ sortBy: "salary", sortOrder: "desc", pageSize: 6 })
            .then((fb) => {
              if (isMounted && fb?.items) setFeaturedJobs(fb.items)
            })
            .catch(() => {})
        }
      })
      .catch((err) => console.warn("Lỗi tải tin nổi bật:", err))

    // 3. Tải danh sách GỢI Ý thật
    jobsApi
      .getJobs({ page: 1, pageSize: 6, sortBy: "createdAt", sortOrder: "desc" })
      .then((res) => {
        if (!isMounted) return
        if (res?.items) setRecommendedJobs(res.items)
      })
      .catch((err) => console.warn("Lỗi tải tin gợi ý:", err))

    return () => {
      isMounted = false
    }
  }, [])

  // Lưu từ khóa tìm kiếm khi có thay đổi URL
  useEffect(() => {
    const urlQuery = params.get("q")?.trim()
    if (urlQuery) {
      saveSearchKeyword(urlQuery, userKey)
    }
  }, [params, userKey])

  // Debounce từ khóa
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
          : params.get("tab") === "featured"
            ? "featured"
            : params.get("tab") === "saved"
              ? "saved"
              : "all"
    setActiveTab(t)
    setOnlyUrgent(t === "urgent")
    setTs(params.get("time") === "evening" ? ["Buổi tối"] : [])
    if (t === "matching") setSort("match")

    const paramQ = params.get("q") ?? ""
    if (paramQ !== q) {
      setQ(paramQ)
      setDebouncedQ(paramQ)
      setPage(1)
    }

    const parsed = parseCatParams(params)
    if (parsed.ids.length > 0 || parsed.names.length > 0) {
      if (parsed.names.length > 0) {
        setPendingCatNames(parsed.names)
      }
      if (parsed.ids.length > 0) {
        setSelectedCatIds(parsed.ids)
      }
      setPage(1)
    }
  }, [params.toString()])

  // Tải danh mục ngành nghề từ backend
  useEffect(() => {
    let isMounted = true
    categoriesApi
      .getCategories()
      .then((data) => {
        if (isMounted && data && data.length > 0) {
          setCategoriesList(data)
          const parsed = parseCatParams(params)
          const matchedIds = [...parsed.ids]
          for (const name of parsed.names) {
            const found = data.find(
              (c) =>
                c.name.toLowerCase() === name.toLowerCase() ||
                c.name.toLowerCase().includes(name.toLowerCase()) ||
                name.toLowerCase().includes(c.name.toLowerCase())
            )
            if (found && !matchedIds.includes(found.id)) {
              matchedIds.push(found.id)
            }
          }
          if (matchedIds.length > 0) {
            setSelectedCatIds(matchedIds)
            if (matchedIds.some((id) => data.findIndex((c) => c.id === id) >= 6)) {
              setMore(true)
            }
          }
        }
      })
      .catch(() => {})
    return () => {
      isMounted = false
    }
  }, [params])

  // Map tên danh mục đang chờ sang ID khi categoriesList sẵn sàng
  useEffect(() => {
    if (pendingCatNames.length > 0 && categoriesList.length > 0) {
      const addedIds: number[] = []
      for (const name of pendingCatNames) {
        const found = categoriesList.find(
          (c) =>
            c.name.toLowerCase() === name.toLowerCase() ||
            c.name.toLowerCase().includes(name.toLowerCase()) ||
            name.toLowerCase().includes(c.name.toLowerCase())
        )
        if (found && !selectedCatIds.includes(found.id) && !addedIds.includes(found.id)) {
          addedIds.push(found.id)
        }
      }
      if (addedIds.length > 0) {
        setSelectedCatIds((prev) => Array.from(new Set([...prev, ...addedIds])))
        setPendingCatNames([])
        if (addedIds.some((id) => categoriesList.findIndex((c) => c.id === id) >= 6)) {
          setMore(true)
        }
      }
    }
  }, [pendingCatNames, categoriesList, selectedCatIds])

  // Tải danh sách AI Matching nếu đăng nhập với vai trò seeker
  useEffect(() => {
    let isMounted = true
    if (!user || (user.role && user.role !== "seeker")) {
      setMatchingJobs([])
      return
    }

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

    return () => {
      isMounted = false
    }
  }, [user?.id, user?.role])

  // Map tra cứu AI Matching theo jobId
  const matchingMap = useMemo(() => {
    const map = new Map<number, MatchingJobDto>()
    for (const m of matchingJobs) {
      map.set(Number(m.jobId), m)
    }
    return map
  }, [matchingJobs])

  // Tải danh sách việc làm chính
  useEffect(() => {
    let isMounted = true
    setLoading(true)

    const selectedDist = getDistrictByCode(provinceCode, districtCode)
    const distName = selectedDist
      ? selectedDist.name.replace(/^Quận |^Huyện |^Thị xã |^Thành phố |^Phường |^Xã /, "")
      : ""

    const isFeaturedTab = activeTab === "featured"
    const isUrgentTab = onlyUrgent || activeTab === "urgent"

    const query: JobSearchQuery = {
      jobType: jobKind ? Number(jobKind) : undefined,
      isRemote: remoteFilter ? remoteFilter === "remote" : undefined,
      keyword: debouncedQ.trim() || undefined,
      provinceCode: provinceCode === "all" ? undefined : provinceCode || undefined,
      districtCode: districtCode || undefined,
      categoryId: selectedCatIds.length === 1 ? selectedCatIds[0] : undefined,
      categoryIds: selectedCatIds.length > 0 ? selectedCatIds : undefined,
      categories: selectedCatIds.length > 0 ? selectedCatIds.join(",") : undefined,
      minSalary: pay === "mid" ? 25000 : pay === "high" ? 40000 : undefined,
      maxSalary: pay === "low" ? 25000 : pay === "mid" ? 40000 : undefined,
      urgent: isUrgentTab ? true : undefined,
      sortBy: isFeaturedTab || sort === "pay" ? "salary" : "createdAt",
      sortOrder: "desc",
      page,
      pageSize: PER,
    }

    jobsApi
      .getJobs(query)
      .then((res) => {
        if (!isMounted) return
        if (res && res.items) {
          // Backend đã tự động lọc các tin còn ít nhất 1 ca trống (availableShiftsCount > 0) trước khi phân trang
          const openJobs = res.items.filter((j) => (j.availableShiftsCount ?? 1) > 0)
          const sortedItems = [...openJobs].sort((a, b) => {
            if (a.urgent !== b.urgent) return a.urgent ? -1 : 1
            return 0
          })
          setJobItems(sortedItems)
          setTotalCount(res.totalCount ?? openJobs.length)
          setTotalPages(Math.max(1, res.totalPages || Math.ceil((res.totalCount ?? openJobs.length) / PER)))
        }
      })
      .catch((err) => {
        console.warn("API getJobs failed:", err)
        if (!isMounted) return
        setJobItems([])
        setTotalCount(0)
        setTotalPages(1)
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
    selectedCatIds,
    onlyUrgent,
    activeTab,
    pay,
    jobKind,
    remoteFilter,
    sort,
    page,
  ])

  // Xử lý chuyển tab
  const switchTab = (nextTab: "all" | "urgent" | "featured" | "matching" | "saved") => {
    setActiveTab(nextTab)
    setPage(1)
    if (nextTab === "urgent") {
      setOnlyUrgent(true)
      if (sort === "match") setSort("new")
    } else if (nextTab === "featured") {
      setOnlyUrgent(false)
      setSort("pay")
    } else if (nextTab === "matching") {
      setOnlyUrgent(false)
      setSort("match")
    } else {
      setOnlyUrgent(false)
      if (sort === "match") setSort("new")
    }
  }

  // Toggle danh mục ngành nghề (chọn nhiều ngành nghề)
  const toggleCategory = (cat: CategoryDto) => {
    setSelectedCatIds((prev) =>
      prev.includes(cat.id) ? prev.filter((id) => id !== cat.id) : [...prev, cat.id]
    )
    setPage(1)
  }

  // Toggle mảng chuỗi
  const toggle = (arr: string[], set: (v: string[]) => void, v: string) => {
    set(arr.includes(v) ? arr.filter((x) => x !== v) : [...arr, v])
    setPage(1)
  }

  // Reset bộ lọc (Đặt lại / Xóa tất cả)
  const clear = () => {
    setQ("")
    setDebouncedQ("")
    setProvinceCode("01")
    setDistrictCode("")
    setSelectedCatIds([])
    setOnlyUrgent(false)
    if (activeTab === "urgent") setActiveTab("all")
    setPay("")
    setJobKind("")
    setRemoteFilter("")
    setTs([])
    setSh([])
    setPage(1)
  }

  // Submit tìm kiếm từ form
  const handleSearchSubmit = (e?: React.FormEvent) => {
    if (e) e.preventDefault()
    setDebouncedQ(q)
    setPage(1)
    if (q.trim()) {
      saveSearchKeyword(q.trim(), userKey)
    }
  }

  // Toggle lưu tin
  const handleToggleSave = (e: React.MouseEvent, id: number) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      window.location.hash = `#/login?next=job/${id}`
      return
    }
    actions.toggleSave(id)
  }

  // Áp dụng chip gợi ý
  const applyQuickTag = (tagName: string) => {
    setQ(tagName)
    setDebouncedQ(tagName)
    setPage(1)
    saveSearchKeyword(tagName, userKey)
  }

  // Danh sách chip lọc đang áp dụng
  const chips: [string, () => void][] = [
    ...(onlyUrgent
      ? [
          [
            "Chỉ tin tuyển gấp",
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
      : provinceCode && provinceCode !== "01" && provinceCode !== "all"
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
    ...selectedCatIds.map((cid) => {
      const cat = categoriesList.find((c) => c.id === cid)
      const name = cat?.name ?? `Ngành #${cid}`
      return [
        `Ngành: ${name}`,
        () => {
          setSelectedCatIds((prev) => prev.filter((id) => id !== cid))
          setPage(1)
        },
      ] as [string, () => void]
    }),
    ...(jobKind
      ? [
          [
            `Loại hình: ${jobKinds.find(([k]) => k === jobKind)?.[1] ?? jobKind}`,
            () => {
              setJobKind("")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : []),
    ...(remoteFilter === "remote"
      ? [
          [
            "🌐 Làm việc online từ xa",
            () => {
              setRemoteFilter("")
              setPage(1)
            },
          ] as [string, () => void],
        ]
      : []),
    ...(pay
      ? [[pays.find((p) => p[0] === pay)![1], () => setPay("")] as [string, () => void]]
      : []),
  ]

  const visibleCats = more ? categoriesList : categoriesList.slice(0, 6)

  // Danh sách công việc phong phú thêm điểm matching
  const enrichedJobItems: (JobSummaryDto & { matchScore?: number | null })[] = useMemo(() => {
    return jobItems.map((j) => {
      const m = matchingMap.get(Number(j.id))
      return {
        ...j,
        matchScore: m?.matchScore ?? j.matchScore,
      }
    })
  }, [jobItems, matchingMap])

  // Lọc danh sách AI Matching theo bộ lọc trên trang
  const filteredMatchingJobs = useMemo(() => {
    return matchingJobs.filter((m) => {
      if (debouncedQ.trim()) {
        const hay = fold(`${m.title} ${m.companyName} ${m.category || ""} ${m.address || ""}`)
        if (!fold(debouncedQ).split(" ").every((w) => hay.includes(w))) return false
      }
      if (selectedCatIds.length > 0) {
        const selectedNames = categoriesList
          .filter((c) => selectedCatIds.includes(c.id))
          .map((c) => fold(c.name))
        const jobCat = fold(m.category || "")
        if (selectedNames.length > 0 && !selectedNames.some((sn) => jobCat.includes(sn) || sn.includes(jobCat))) return false
      }
      if (jobKind && normalizeJobType(m.jobType) !== Number(jobKind)) return false
      if (remoteFilter === "remote" && !m.isRemote) return false
      if (onlyUrgent && !m.urgent) return false
      const s = Number(m.salaryPerHour || 0)
      if (pay === "low" && s >= 25000) return false
      if (pay === "mid" && (s < 25000 || s > 40000)) return false
      if (pay === "high" && s <= 40000) return false
      return true
    })
  }, [matchingJobs, debouncedQ, selectedCatIds, categoriesList, onlyUrgent, pay, jobKind, remoteFilter])

  // Lọc danh sách việc làm đã theo dõi (saved)
  const filteredSavedJobs = useMemo(() => {
    let list: Array<{
      id: number
      title: string
      companyName: string
      companyAvatarUrl?: string | null
      salaryPerHour?: number | null
      address: string
      urgent: boolean
      categoryName?: string | null
    }> = []

    if (savedJobs.length > 0) {
      list = savedJobs.map((s) => ({
        id: s.jobId,
        title: s.title,
        companyName: s.companyName,
        companyAvatarUrl: s.companyAvatarUrl,
        salaryPerHour: s.salaryPerHour,
        address: s.address,
        urgent: s.urgent,
        categoryName: s.categoryName,
      }))
    } else if (saved.length > 0) {
      const allKnown = [...jobItems, ...featuredJobs, ...urgentJobs]
      const matched = allKnown.filter((j) => saved.includes(Number(j.id)))
      list = matched.map((j) => ({
        id: Number(j.id),
        title: j.title,
        companyName: j.companyName,
        companyAvatarUrl: j.companyAvatarUrl,
        salaryPerHour: j.salaryPerHour,
        address: j.address,
        urgent: j.urgent,
        categoryName: j.categoryName,
      }))
    }

    const map = new Map<number, (typeof list)[0]>()
    for (const item of list) {
      map.set(item.id, item)
    }
    const unique = Array.from(map.values())

    return unique.filter((j) => {
      if (debouncedQ.trim()) {
        const hay = fold(`${j.title} ${j.companyName} ${j.categoryName || ""} ${j.address || ""}`)
        if (!fold(debouncedQ).split(" ").every((w) => hay.includes(w))) return false
      }
      if (selectedCatIds.length > 0 && j.categoryName) {
        const selectedNames = categoriesList
          .filter((c) => selectedCatIds.includes(c.id))
          .map((c) => fold(c.name))
        const jobCat = fold(j.categoryName)
        if (selectedNames.length > 0 && !selectedNames.some((sn) => jobCat.includes(sn) || sn.includes(jobCat))) return false
      }
      if (onlyUrgent && !j.urgent) return false
      const s = Number(j.salaryPerHour || 0)
      if (pay === "low" && s >= 25000) return false
      if (pay === "mid" && (s < 25000 || s > 40000)) return false
      if (pay === "high" && s <= 40000) return false
      return true
    })
  }, [savedJobs, saved, jobItems, featuredJobs, urgentJobs, debouncedQ, selectedCatIds, categoriesList, onlyUrgent, pay])

  // Danh sách công việc hiển thị ở Catalog theo tab hiện tại
  const currentCatalogItems = useMemo(() => {
    if (activeTab === "matching") {
      const start = (page - 1) * PER
      return filteredMatchingJobs.slice(start, start + PER).map((m) => ({
        id: Number(m.jobId),
        title: m.title,
        companyName: m.companyName,
        companyAvatarUrl: m.companyAvatarUrl,
        address: m.address || "Hà Nội",
        salaryPerHour: m.salaryPerHour,
        salaryType: (m as any).salaryType,
        salary: (m as any).salary,
        salaryDisplay: (m as any).salaryDisplay,
        urgent: Boolean(m.urgent),
        matchScore: m.matchScore,
        distanceKm: m.distanceKm,
        highlights: m.explanation?.highlights || [],
        nextStartTime: m.nextStartTime,
        nextEndTime: m.nextEndTime,
      }))
    }

    if (activeTab === "saved") {
      const start = (page - 1) * PER
      return filteredSavedJobs.slice(start, start + PER).map((s) => ({
        id: Number(s.id),
        title: s.title,
        companyName: s.companyName,
        companyAvatarUrl: s.companyAvatarUrl,
        address: s.address || "Hà Nội",
        salaryPerHour: s.salaryPerHour,
        urgent: Boolean(s.urgent),
        matchScore: matchingMap.get(Number(s.id))?.matchScore ?? null,
        distanceKm: null,
        highlights: [],
        nextStartTime: null,
        nextEndTime: null,
      }))
    }

    // "all" | "urgent" | "featured"
    return enrichedJobItems.map((j) => ({
      id: Number(j.id),
      title: j.title,
      companyName: j.companyName,
      companyAvatarUrl: j.companyAvatarUrl,
      address: j.address || "Hà Nội",
      salaryPerHour: j.salaryPerHour,
      urgent: Boolean(j.urgent),
      matchScore: j.matchScore,
      distanceKm: j.distanceKm,
      highlights: matchingMap.get(Number(j.id))?.explanation?.highlights || [],
      nextStartTime: j.nextStartTime,
      nextEndTime: j.nextEndTime,
    }))
  }, [activeTab, page, filteredMatchingJobs, filteredSavedJobs, enrichedJobItems, matchingMap])

  // Tổng số lượng và số trang của tab đang hoạt động
  const activeTotalCount = useMemo(() => {
    if (activeTab === "matching") return filteredMatchingJobs.length
    if (activeTab === "saved") return filteredSavedJobs.length
    return totalCount
  }, [activeTab, filteredMatchingJobs.length, filteredSavedJobs.length, totalCount])

  const activeTotalPages = useMemo(() => {
    if (activeTab === "matching") return Math.max(1, Math.ceil(filteredMatchingJobs.length / PER))
    if (activeTab === "saved") return Math.max(1, Math.ceil(filteredSavedJobs.length / PER))
    return totalPages
  }, [activeTab, filteredMatchingJobs.length, filteredSavedJobs.length, totalPages])

  // Metadata hiển thị theo tab
  const tabMeta = useMemo(() => {
    switch (activeTab) {
      case "urgent":
        return {
          title: "Việc làm tuyển gấp",
          countText: `${activeTotalCount} việc làm tuyển gấp đang mở`,
        }
      case "featured":
        return {
          title: "Việc làm nổi bật & đãi ngộ cao",
          countText: `${activeTotalCount} việc làm nổi bật lương hấp dẫn`,
        }
      case "matching":
        return {
          title: "Việc làm gợi ý phù hợp (AI Matching)",
          countText: `${activeTotalCount} việc làm khớp với lịch học và hồ sơ`,
        }
      case "saved":
        return {
          title: "Việc làm đã theo dõi",
          countText: `${activeTotalCount} việc làm bạn đang theo dõi`,
        }
      default:
        return {
          title: "Tất cả việc làm",
          countText: `${activeTotalCount} việc làm ${
            debouncedQ || districtCode || selectedCatIds.length > 0 || pay || onlyUrgent
              ? "phù hợp tiêu chí"
              : "đang mở tuyển dụng"
          }`,
        }
    }
  }, [activeTab, activeTotalCount, debouncedQ, districtCode, selectedCatIds, pay, onlyUrgent])

  // Danh sách gợi ý không trùng lặp với danh sách nổi bật
  const suggestedDisplayJobs = useMemo(() => {
    if (matchingJobs.length > 0) return matchingJobs.slice(0, 3)
    const featuredIds = new Set(featuredJobs.slice(0, 3).map((f) => f.id))
    const filtered = (recommendedJobs.length > 0 ? recommendedJobs : enrichedJobItems).filter(
      (j) => !featuredIds.has("id" in j ? j.id : Number((j as any).jobId))
    )
    if (filtered.length >= 3) return filtered.slice(0, 3)
    return (recommendedJobs.length > 0 ? recommendedJobs : enrichedJobItems).slice(0, 3)
  }, [matchingJobs, featuredJobs, recommendedJobs, enrichedJobItems])

  // Danh sách marquee lặp vô tận chạy từ phải qua trái
  const marqueeJobs = useMemo(() => {
    if (urgentJobs.length === 0) return []
    const minNeeded = 8
    const repeatTimes = Math.max(2, Math.ceil(minNeeded / urgentJobs.length))
    const list: (JobSummaryDto & { marqueeKey: string })[] = []
    for (let r = 0; r < repeatTimes * 2; r++) {
      for (let i = 0; i < urgentJobs.length; i++) {
        list.push({
          ...urgentJobs[i],
          marqueeKey: `${urgentJobs[i].id}-${r}-${i}`,
        })
      }
    }
    return list
  }, [urgentJobs])

  // Helper hiển thị logo / avatar công ty đẹp mắt
  const renderJobIcon = (job: { id: number; companyName: string; companyAvatarUrl?: string | null }, size: "sm" | "md" = "md") => {
    if (job.companyAvatarUrl) {
      return (
        <img
          src={job.companyAvatarUrl}
          alt={job.companyName}
          className={`${size === "sm" ? "size-10" : "size-11"} shrink-0 rounded-xl object-cover shadow-2xs`}
        />
      )
    }
    const colors = [
      "from-blue-500 to-indigo-600 text-white",
      "from-rose-500 to-pink-600 text-white",
      "from-amber-500 to-orange-600 text-white",
      "from-emerald-500 to-teal-600 text-white",
      "from-purple-500 to-violet-600 text-white",
    ]
    const color = colors[job.id % colors.length]
    return (
      <div
        className={`grid ${
          size === "sm" ? "size-10 text-sm" : "size-11 text-base"
        } shrink-0 place-items-center rounded-xl bg-gradient-to-br ${color} font-bold shadow-2xs`}
      >
        {job.companyName ? job.companyName.charAt(0).toUpperCase() : "CJ"}
      </div>
    )
  }

  // Helper render Group và Check theo bộ lọc cũ
  const Group = ({ title, children }: { title: string; children: React.ReactNode }) => (
    <fieldset className="border-t border-rule/70 py-3.5 first:border-0 first:pt-0">
      <legend className="mb-2 text-xs font-bold uppercase tracking-wider text-slate-500">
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
    <label className="flex cursor-pointer items-center gap-2.5 select-none">
      <input
        type={radio ? "radio" : "checkbox"}
        checked={on}
        onChange={onChange}
        className="size-4 accent-[var(--color-brand)] cursor-pointer"
      />
      <span className="flex-1 text-slate-700">{label}</span>
      {right}
    </label>
  )

  return (
    <div className="min-h-screen bg-[#F8FAFD] pb-16">
      <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8 pt-6">
        {/* ============================================================== */}
        {/* HERO BANNER - THEO PHONG CÁCH FIGMA MOCKUP                      */}
        {/* ============================================================== */}
        <section className="relative z-30 rounded-[28px] border border-blue-100/70 bg-gradient-to-r from-[#eef4ff] via-[#f1f6ff] to-[#f7faff] p-6 sm:p-8 md:p-10 shadow-xs mb-8">
          <div className="relative z-10 max-w-3xl lg:max-w-[640px] xl:max-w-[700px]">
            <h1 className="text-xl sm:text-2xl md:text-3xl lg:text-[28px] xl:text-[32px] font-extrabold tracking-tight text-[#0f172a] whitespace-normal sm:whitespace-nowrap">
              Tìm việc làm part-time phù hợp với sinh viên
              <span className="sr-only"> Việc làm part-time sinh viên</span>
            </h1>
            <p className="mt-2 text-sm sm:text-base text-slate-500 font-medium">
              Hàng ngàn công việc linh hoạt, gần trường, phù hợp lịch học của bạn.
            </p>

            {/* THANH TÌM KIẾM DẠNG VIÊN THUỐC TRẮNG (CAPSULE SEARCH BAR VỚI LỊCH SỬ & THỊNH HÀNH) */}
            <JobSearchBox
              variant="figma"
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
              placeholder="Tìm công việc, chức danh, công ty..."
              submitLabel="Tìm việc"
            />

            {/* Gợi ý tìm kiếm nhanh */}
            <div className="mt-4 flex flex-wrap items-center gap-2 text-xs">
              <span className="font-medium text-slate-500">Gợi ý tìm kiếm:</span>
              {QUICK_TAGS.map((tag) => (
                <button
                  key={tag}
                  type="button"
                  onClick={() => applyQuickTag(tag)}
                  className="inline-flex items-center rounded-full border border-slate-200/80 bg-white/90 px-3.5 py-1.5 font-medium text-slate-700 shadow-2xs transition hover:bg-white hover:border-brand/40 hover:text-brand hover:shadow-xs active:scale-95 cursor-pointer"
                >
                  <span>{tag}</span>
                </button>
              ))}
            </div>
          </div>

          {/* ẢNH SINH VIÊN BÊN PHẢI (STUDENT BANNER IMAGE) */}
          <div className="pointer-events-none absolute right-0 top-0 bottom-0 hidden w-[350px] lg:block overflow-hidden rounded-r-[28px]">
            <img
              src="/banner-student.jpg"
              alt="Sinh viên CampusJob"
              className="h-full w-full object-cover object-left-top"
              style={{
                maskImage: "linear-gradient(to left, rgba(0,0,0,1) 60%, rgba(0,0,0,0) 100%)",
                WebkitMaskImage: "linear-gradient(to left, rgba(0,0,0,1) 60%, rgba(0,0,0,0) 100%)",
              }}
            />
          </div>
        </section>

        {/* ============================================================== */}
        {/* MAIN 2-COLUMN LAYOUT (BỘ LỌC CŨ + NỘI DUNG CHÍNH)             */}
        {/* ============================================================== */}
        <div className="grid grid-cols-1 gap-8 lg:grid-cols-[260px_1fr] items-start">
          {/* ==================== BỘ LỌC CŨ (STICKY SIDEBAR) ==================== */}
          <aside className="sticky top-[88px] flex flex-col max-h-[calc(100vh-104px)] rounded-3xl border border-rule/80 bg-white/95 backdrop-blur-md p-5 shadow-sm overflow-hidden">
            <div className="flex shrink-0 items-center justify-between pb-3 border-b border-slate-100">
              <h2 className="font-display text-lg font-bold text-slate-900">Bộ lọc</h2>
              <button
                onClick={clear}
                className="text-xs font-semibold uppercase tracking-wider text-ink-soft hover:text-brand cursor-pointer"
              >
                Đặt lại
              </button>
            </div>

            <div className="flex-1 overflow-y-auto pr-1.5 pt-3 space-y-3.5 custom-scrollbar">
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
                      className="size-4 accent-red-600 cursor-pointer"
                    />
                    <span className="size-1.5 rounded-full bg-red-500 animate-pulse" />
                    <span>Chỉ hiện tin tuyển gấp</span>
                  </span>
                </label>
              </Group>

              <Group title="Hình thức & Loại hình tuyển dụng">
                {jobKinds.map(([k, l]) => (
                  <Check
                    key={k}
                    radio
                    on={jobKind === k}
                    onChange={() => {
                      setJobKind(k)
                      setPage(1)
                    }}
                    label={l}
                  />
                ))}
              </Group>

              <Group title="Làm việc online từ xa">
                <label className={`flex cursor-pointer items-center justify-between gap-2.5 rounded-2xl border px-3 py-2.5 text-xs font-bold transition ${
                  remoteFilter === "remote"
                    ? "border-emerald-300 bg-emerald-50 text-emerald-800 shadow-2xs"
                    : "border-slate-200 bg-slate-50 text-slate-700 hover:bg-slate-100"
                }`}>
                  <span className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={remoteFilter === "remote"}
                      onChange={() => {
                        setRemoteFilter(remoteFilter === "remote" ? "" : "remote")
                        setPage(1)
                      }}
                      className="size-4 accent-emerald-600 cursor-pointer"
                    />
                    <span className={`size-1.5 rounded-full ${remoteFilter === "remote" ? "bg-emerald-500 animate-pulse" : "bg-slate-400"}`} />
                    <span>Làm việc online từ xa</span>
                  </span>
                </label>
              </Group>

              <Group title="Ngành nghề">
                {visibleCats.map((c) => (
                  <Check
                    key={c.id}
                    on={selectedCatIds.includes(c.id)}
                    onChange={() => toggleCategory(c)}
                    label={c.name}
                    right={<span className="text-xs text-ink-soft">{c.totalActiveJobs}</span>}
                  />
                ))}
                {categoriesList.length > 6 && !more && (
                  <button
                    type="button"
                    onClick={() => setMore(true)}
                    className="text-xs font-semibold text-brand underline-offset-4 hover:underline cursor-pointer"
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
            </div>
          </aside>

          {/* ==================== NỘI DUNG CHÍNH (RIGHT MAIN CONTENT) ==================== */}
          <main className="space-y-8 min-w-0">
            {/* THANH TAB PHÂN LOẠI CÔNG VIỆC TRÊN CÙNG */}
            <div className="flex flex-wrap items-center gap-2">
              {/* Tab 1: Tất cả việc làm */}
              <button
                type="button"
                onClick={() => switchTab("all")}
                className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs sm:text-sm font-bold transition-all cursor-pointer ${
                  activeTab === "all"
                    ? "bg-[#1877F2] text-white shadow-xs"
                    : "border border-slate-200/80 bg-white text-slate-700 hover:bg-slate-50"
                }`}
              >
                <span>Tất cả việc làm</span>
              </button>

              {/* Tab 2: Tuyển gấp */}
              <button
                type="button"
                onClick={() => switchTab("urgent")}
                className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs sm:text-sm font-bold transition-all cursor-pointer ${
                  activeTab === "urgent"
                    ? "bg-red-600 text-white shadow-xs"
                    : "border border-slate-200/80 bg-white text-slate-700 hover:bg-red-50 hover:text-red-600"
                }`}
              >
                <span>Tuyển gấp</span>
                {urgentJobs.length > 0 && (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                      activeTab === "urgent" ? "bg-white text-red-700" : "bg-red-100 text-red-700"
                    }`}
                  >
                    {urgentJobs.length}
                  </span>
                )}
              </button>

              {/* Tab 3: Nổi bật */}
              <button
                type="button"
                onClick={() => switchTab("featured")}
                className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs sm:text-sm font-bold transition-all cursor-pointer ${
                  activeTab === "featured"
                    ? "bg-amber-500 text-white shadow-xs"
                    : "border border-slate-200/80 bg-white text-slate-700 hover:bg-amber-50 hover:text-amber-600"
                }`}
              >
                <span>Nổi bật</span>
              </button>

              {/* Tab 4: Gợi ý cho bạn */}
              <button
                type="button"
                onClick={() => switchTab("matching")}
                className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs sm:text-sm font-bold transition-all cursor-pointer ${
                  activeTab === "matching"
                    ? "bg-purple-600 text-white shadow-xs"
                    : "border border-slate-200/80 bg-white text-slate-700 hover:bg-purple-50 hover:text-purple-600"
                }`}
              >
                <span>Gợi ý cho bạn</span>
                {matchingJobs.length > 0 && (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                      activeTab === "matching" ? "bg-white text-purple-700" : "bg-purple-100 text-purple-700"
                    }`}
                  >
                    {matchingJobs.length}
                  </span>
                )}
              </button>

              {/* Tab 5: Theo dõi */}
              <button
                type="button"
                onClick={() => switchTab("saved")}
                className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs sm:text-sm font-bold transition-all cursor-pointer ${
                  activeTab === "saved"
                    ? "bg-rose-600 text-white shadow-xs"
                    : "border border-slate-200/80 bg-white text-slate-700 hover:bg-rose-50 hover:text-rose-600"
                }`}
              >
                <span>Theo dõi</span>
                {saved.length > 0 && (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                      activeTab === "saved" ? "bg-white text-rose-700" : "bg-rose-100 text-rose-700"
                    }`}
                  >
                    {saved.length}
                  </span>
                )}
              </button>
            </div>

            {/* CHIPS LỌC ĐANG ÁP DỤNG */}
            {chips.length > 0 && (
              <div className="flex flex-wrap items-center gap-2 text-sm bg-blue-50/60 p-3 rounded-2xl border border-blue-100">
                <span className="text-xs font-semibold text-slate-500">Đang lọc theo:</span>
                {chips.map(([l, rm]) => (
                  <button
                    key={l}
                    type="button"
                    onClick={rm}
                    className="inline-flex items-center gap-1.5 rounded-full border border-blue-200 bg-white px-3 py-1 text-xs font-semibold text-blue-700 shadow-2xs hover:bg-blue-50 transition cursor-pointer"
                  >
                    <span>{l}</span>
                    <span aria-hidden="true" className="text-slate-400 font-bold hover:text-red-500">
                      ×
                    </span>
                    <span className="sr-only">Bỏ lọc</span>
                  </button>
                ))}
                <button
                  type="button"
                  onClick={clear}
                  className="ml-auto text-xs font-bold text-blue-600 hover:underline cursor-pointer"
                >
                  Xóa tất cả
                </button>
              </div>
            )}

            {/* BANNER THEO TAB KHI KHÔNG Ở TAB "TẤT CẢ" */}
            {activeTab === "urgent" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-red-200 bg-red-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-red-900 text-sm">Việc làm tuyển gấp trong ngày</div>
                  <div className="text-red-700">Các vị trí cần nhân sự đi làm ngay hôm nay hoặc ca gần nhất. Ưu tiên duyệt nhanh.</div>
                </div>
                <span className="rounded-full bg-red-100 px-3 py-1 font-bold text-red-800 shrink-0">
                  Tuyển dụng gấp
                </span>
              </div>
            )}

            {activeTab === "featured" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-amber-200 bg-amber-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-amber-900 text-sm">Việc làm nổi bật & lương cao</div>
                  <div className="text-amber-700">Các vị trí được quan tâm nhiều nhất, mức thu nhập tốt và môi trường làm việc minh bạch.</div>
                </div>
                <span className="rounded-full bg-amber-100 px-3 py-1 font-bold text-amber-800 shrink-0">
                  Lương thưởng hấp dẫn
                </span>
              </div>
            )}

            {activeTab === "matching" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-purple-200 bg-purple-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-purple-900 text-sm">Gợi ý AI Matching theo hồ sơ của bạn</div>
                  <div className="text-purple-700">Thuật toán phân tích lịch học rảnh, khoảng cách di chuyển và ngành nghề bạn quan tâm.</div>
                </div>
                {user && (
                  <div className="flex items-center gap-2 shrink-0">
                    <a
                      href="#/schedule"
                      className="rounded-xl bg-emerald-600 px-3.5 py-1.5 font-bold text-white shadow-2xs hover:bg-emerald-700 transition"
                    >
                      Lịch rảnh
                    </a>
                    <a
                      href="#/preferences"
                      className="rounded-xl border border-purple-300 bg-white px-3.5 py-1.5 font-bold text-purple-700 shadow-2xs hover:bg-purple-50 transition"
                    >
                      Trọng số AI
                    </a>
                  </div>
                )}
              </div>
            )}

            {activeTab === "saved" && (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/70 p-4 text-xs">
                <div>
                  <div className="font-bold text-rose-900 text-sm">Việc làm đã lưu & đang theo dõi</div>
                  <div className="text-rose-700">Danh sách các công việc bạn đã lưu để theo dõi trạng thái hoặc chuẩn bị nộp hồ sơ.</div>
                </div>
                <span className="rounded-full bg-rose-100 px-3 py-1 font-bold text-rose-800 shrink-0">
                  {filteredSavedJobs.length} đã lưu
                </span>
              </div>
            )}

            {/* ============================================================== */}
            {/* KHỐI SHOWCASE: CHỈ HIỂN THỊ KHI Ở TAB "TẤT CẢ VIỆC LÀM"        */}
            {/* ============================================================== */}
            {activeTab === "all" && (
              <>
                {/* KHỐI 1: CÔNG VIỆC TUYỂN GẤP (MARQUEE RANDOM CHẠY PHẢI QUA TRÁI) */}
                <section className="rounded-3xl border border-red-100 bg-[#fff5f5] p-5 sm:p-6 shadow-2xs overflow-hidden">
                  <div className="flex items-center justify-between pb-3.5">
                    <div className="flex flex-wrap items-center gap-2">
                      <h2 className="text-lg font-bold text-slate-900">Công việc tuyển gấp</h2>
                      <span className="hidden sm:inline-flex items-center rounded-full bg-red-100/90 px-2.5 py-0.5 text-[11px] font-semibold text-red-700">
                        Chạy tự động • Di chuột để dừng
                      </span>
                    </div>
                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        title="Xáo trộn ngẫu nhiên danh sách việc tuyển gấp"
                        onClick={() => setUrgentJobs((prev) => shuffleArray(prev))}
                        className="inline-flex items-center gap-1.5 rounded-full border border-red-200/90 bg-white/90 px-3 py-1 text-xs font-semibold text-red-600 hover:bg-white hover:shadow-2xs transition active:scale-95 cursor-pointer"
                      >
                        <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                          <path d="M16 3h5v5M4 20L21 3M21 16v5h-5M15 15l6 6M4 4l5 5"/>
                        </svg>
                        <span className="hidden sm:inline">Trộn ngẫu nhiên</span>
                      </button>
                      <button
                        type="button"
                        onClick={() => switchTab("urgent")}
                        className="flex items-center gap-1 text-xs font-bold text-red-600 hover:text-red-700 cursor-pointer ml-1"
                      >
                        <span>Xem tất cả</span>
                        <span>→</span>
                      </button>
                    </div>
                  </div>

                  {/* TRACK MARQUEE CHẠY TỪ PHẢI QUA TRÁI */}
                  <div className="relative overflow-hidden py-1">
                    {/* Lớp mờ gradient hai bên mép */}
                    <div className="pointer-events-none absolute left-0 top-0 bottom-0 z-10 w-6 sm:w-10 bg-gradient-to-r from-[#fff5f5] to-transparent" />
                    <div className="pointer-events-none absolute right-0 top-0 bottom-0 z-10 w-6 sm:w-10 bg-gradient-to-l from-[#fff5f5] to-transparent" />

                    {marqueeJobs.length > 0 ? (
                      <div className="animate-marquee-rtl flex items-center gap-4">
                        {marqueeJobs.map((job) => (
                          <a
                            key={job.marqueeKey}
                            href={`#/job/${job.id}`}
                            className="group relative flex w-[285px] shrink-0 flex-col justify-between rounded-2xl border border-red-100/80 bg-white p-4 shadow-2xs transition-all duration-200 hover:-translate-y-1 hover:border-red-300 hover:shadow-md cursor-pointer select-none"
                          >
                            <div>
                              <div className="flex items-start gap-3">
                                {renderJobIcon(job, "md")}
                                <div className="min-w-0 flex-1">
                                  <div
                                    className="font-bold text-[13px] leading-snug text-slate-900 group-hover:text-[#1877F2] transition truncate"
                                    title={job.title}
                                  >
                                    {job.title}
                                  </div>
                                  <div className="mt-1 inline-flex items-center gap-1 rounded bg-red-50 px-1.5 py-0.5 text-[10px] font-bold text-red-600">
                                    <span className="size-1.5 rounded-full bg-red-500 animate-pulse" />
                                    <span>Tuyển gấp</span>
                                  </div>
                                  <div className="mt-1 truncate text-xs text-slate-500 font-medium">
                                    {job.companyName}
                                  </div>
                                </div>
                                <button
                                  type="button"
                                  onClick={(e) => handleToggleSave(e, job.id)}
                                  className="size-7 grid place-items-center rounded-full text-slate-400 hover:text-rose-500 hover:bg-rose-50 transition shrink-0"
                                  aria-label="Lưu việc làm"
                                >
                                  <svg
                                    viewBox="0 0 24 24"
                                    className="size-4"
                                    fill={saved.includes(job.id) ? "#EF4444" : "none"}
                                    stroke={saved.includes(job.id) ? "#EF4444" : "currentColor"}
                                    strokeWidth="2"
                                  >
                                    <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                                  </svg>
                                </button>
                              </div>
                            </div>

                            <div className="mt-3.5 pt-3 border-t border-slate-100 flex flex-col gap-1 text-xs">
                              <div className="font-bold text-sm text-[#059669]">
                                {(job as any).salaryDisplay || formatShiftSalaryVi((job as any).salary ?? job.salaryPerHour, (job as any).salaryType, job.title)}
                              </div>
                              <div className="flex items-center gap-1.5 text-slate-500 truncate">
                                <svg className="size-3.5 shrink-0 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor">
                                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M17.657 16.657L13.414 20.9a1.998 1.998 0 01-2.827 0l-4.244-4.243a8 8 0 1111.314 0z" />
                                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M15 11a3 3 0 11-6 0 3 3 0 016 0z" />
                                </svg>
                                <span className="truncate">{job.address}</span>
                              </div>
                              <div className="flex items-center gap-1.5 text-slate-500 truncate">
                                <svg className="size-3.5 shrink-0 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor">
                                  <circle cx="12" cy="12" r="9" strokeWidth={1.8} />
                                  <path strokeWidth={1.8} strokeLinecap="round" d="M12 7v5l3 2" />
                                </svg>
                                <span className="truncate">
                                  {job.nextStartTime && job.nextEndTime
                                    ? `Ca làm (${job.nextStartTime.slice(0, 5)} – ${job.nextEndTime.slice(0, 5)})`
                                    : "Ca linh hoạt"}
                                </span>
                              </div>
                            </div>
                          </a>
                        ))}
                      </div>
                    ) : (
                      <div className="py-6 text-center text-sm text-slate-500">
                        Đang tải các việc làm tuyển gấp...
                      </div>
                    )}
                  </div>
                </section>

                {/* KHỐI 2: HAI KHỐI 50% - 50% (NỔI BẬT & GỢI Ý CHO BẠN) */}
                <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
                  {/* KHỐI NỔI BẬT (LEFT) */}
                  <section className="rounded-3xl border border-slate-200/80 bg-white p-6 shadow-sm">
                    <div className="flex items-center justify-between pb-3 border-b border-slate-100">
                      <div className="flex items-center gap-2">
                        <h2 className="text-base font-bold text-slate-900">Công việc nổi bật</h2>
                      </div>
                      <button
                        type="button"
                        onClick={() => switchTab("featured")}
                        className="flex items-center gap-1 text-xs font-bold text-[#1877F2] hover:underline cursor-pointer"
                      >
                        <span>Xem tất cả</span>
                        <span>→</span>
                      </button>
                    </div>

                    <div className="divide-y divide-slate-100">
                      {(featuredJobs.length > 0 ? featuredJobs.slice(0, 3) : enrichedJobItems.slice(0, 3)).map((job) => (
                        <a
                          key={job.id}
                          href={`#/job/${job.id}`}
                          className="group flex items-center justify-between gap-3 py-3.5 hover:bg-slate-50/70 rounded-xl px-2 transition-colors cursor-pointer"
                        >
                          <div className="flex items-center gap-3 min-w-0">
                            {renderJobIcon(job, "sm")}
                            <div className="min-w-0">
                              <div className="font-bold text-sm text-slate-900 group-hover:text-[#1877F2] transition truncate">
                                {job.title}
                              </div>
                              <div className="text-xs text-slate-500 truncate">{job.companyName}</div>
                            </div>
                          </div>
                          <div className="flex items-center gap-3 shrink-0">
                            <div className="text-right">
                              <div className="font-bold text-sm text-[#059669]">
                                {(job as any).salaryDisplay || formatShiftSalaryVi((job as any).salary ?? job.salaryPerHour, (job as any).salaryType, job.title)}
                              </div>
                              <div className="flex items-center justify-end gap-1 text-xs text-slate-500 truncate max-w-[130px]">
                                <svg viewBox="0 0 24 24" className="size-3 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2">
                                  <path strokeLinecap="round" strokeLinejoin="round" d="M12 21c-4.418-5.373-7-8.988-7-12a7 7 0 1 1 14 0c0 3.012-2.582 6.627-7 12z" />
                                  <circle cx="12" cy="9" r="2.5" />
                                </svg>
                                <span className="truncate">{(job.address || (job as any).district || "Hà Nội").split(",").slice(-2).join(",").trim() || job.address || "Hà Nội"}</span>
                              </div>
                            </div>
                            <button
                              type="button"
                              onClick={(e) => handleToggleSave(e, job.id)}
                              className="size-7 grid place-items-center rounded-full text-slate-400 hover:text-rose-500 hover:bg-rose-50 transition"
                            >
                              <svg
                                viewBox="0 0 24 24"
                                className="size-4"
                                fill={saved.includes(job.id) ? "#EF4444" : "none"}
                                stroke={saved.includes(job.id) ? "#EF4444" : "currentColor"}
                                strokeWidth="2"
                              >
                                <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                              </svg>
                            </button>
                          </div>
                        </a>
                      ))}
                    </div>
                  </section>

                  {/* KHỐI GỢI Ý CHO BẠN (RIGHT) */}
                  <section className="rounded-3xl border border-slate-200/80 bg-white p-6 shadow-sm">
                    <div className="flex items-center justify-between pb-3 border-b border-slate-100">
                      <div className="flex items-center gap-2">
                        <h2 className="text-base font-bold text-slate-900">Công việc gợi ý cho bạn</h2>
                      </div>
                      <button
                        type="button"
                        onClick={() => switchTab("matching")}
                        className="flex items-center gap-1 text-xs font-bold text-[#1877F2] hover:underline cursor-pointer"
                      >
                        <span>Xem tất cả</span>
                        <span>→</span>
                      </button>
                    </div>

                    <div className="divide-y divide-slate-100">
                      {suggestedDisplayJobs.map((item) => {
                        const id = "jobId" in item ? Number(item.jobId) : Number(item.id)
                        const title = item.title
                        const company = item.companyName
                        const avatar = "companyAvatarUrl" in item ? item.companyAvatarUrl : undefined
                        const salary = (item as any).salaryDisplay || formatShiftSalaryVi((item as any).salary ?? item.salaryPerHour, (item as any).salaryType, item.title)
                        const address = item.address || "Hà Nội"
                        const matchScore = "matchScore" in item ? item.matchScore : undefined

                        return (
                          <a
                            key={id}
                            href={`#/job/${id}`}
                            className="group flex items-center justify-between gap-3 py-3.5 hover:bg-slate-50/70 rounded-xl px-2 transition-colors cursor-pointer"
                          >
                            <div className="flex items-center gap-3 min-w-0">
                              {avatar ? (
                                <img
                                  src={avatar}
                                  alt={company}
                                  className="size-10 rounded-xl object-cover shrink-0 shadow-2xs"
                                />
                              ) : (
                                <div className="grid size-10 text-sm shrink-0 place-items-center rounded-xl bg-gradient-to-br from-purple-500 to-indigo-600 font-bold text-white shadow-2xs">
                                  {company ? company.charAt(0).toUpperCase() : "CJ"}
                                </div>
                              )}
                              <div className="min-w-0">
                                <div className="flex items-center gap-1.5">
                                  <span className="font-bold text-sm text-slate-900 group-hover:text-[#1877F2] transition truncate">
                                    {title}
                                  </span>
                                  {matchScore && (
                                    <span className="inline-flex shrink-0 items-center rounded-full bg-purple-100 px-1.5 py-0.2 text-[10px] font-bold text-purple-700">
                                      {Math.round(matchScore)}%
                                    </span>
                                  )}
                                </div>
                                <div className="text-xs text-slate-500 truncate">{company}</div>
                              </div>
                            </div>
                            <div className="flex items-center gap-3 shrink-0">
                              <div className="text-right">
                                <div className="font-bold text-sm text-[#059669]">{salary}</div>
                                <div className="flex items-center justify-end gap-1 text-xs text-slate-500 truncate max-w-[130px]">
                                  <svg viewBox="0 0 24 24" className="size-3 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2">
                                    <path strokeLinecap="round" strokeLinejoin="round" d="M12 21c-4.418-5.373-7-8.988-7-12a7 7 0 1 1 14 0c0 3.012-2.582 6.627-7 12z" />
                                    <circle cx="12" cy="9" r="2.5" />
                                  </svg>
                                  <span className="truncate">{(address || "Hà Nội").split(",").slice(-2).join(",").trim() || address || "Hà Nội"}</span>
                                </div>
                              </div>
                              <button
                                type="button"
                                onClick={(e) => handleToggleSave(e, id)}
                                className="size-7 grid place-items-center rounded-full text-slate-400 hover:text-rose-500 hover:bg-rose-50 transition"
                              >
                                <svg
                                  viewBox="0 0 24 24"
                                  className="size-4"
                                  fill={saved.includes(id) ? "#EF4444" : "none"}
                                  stroke={saved.includes(id) ? "#EF4444" : "currentColor"}
                                  strokeWidth="2"
                                >
                                  <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                                </svg>
                              </button>
                            </div>
                          </a>
                        )
                      })}
                    </div>
                  </section>
                </div>
              </>
            )}

            {/* ============================================================== */}
            {/* KHỐI 3: DANH SÁCH VIỆC LÀM ĐẦY ĐỦ / KẾT QUẢ TÌM KIẾM           */}
            {/* ============================================================== */}
            <section className="pt-2">
              <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
                <div>
                  <h2 className="text-lg sm:text-xl font-bold text-slate-900">
                    {tabMeta.title}
                  </h2>
                  <p className="mt-0.5 text-xs sm:text-sm text-slate-500 font-medium">
                    {tabMeta.countText}
                    <span className="ml-2.5 rounded-lg bg-slate-100 px-2.5 py-0.5 font-mono text-xs font-semibold text-slate-600">
                      Trang {page} / {activeTotalPages}
                    </span>
                  </p>
                </div>

                <div className="flex items-center gap-2">
                  <span className="text-xs text-slate-500">Sắp xếp:</span>
                  <select
                    value={sort}
                    onChange={(e) => {
                      setSort(e.target.value)
                      setPage(1)
                    }}
                    className="rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 outline-none cursor-pointer hover:border-slate-300"
                  >
                    <option value="new">Mới nhất</option>
                    <option value="pay">Lương cao nhất</option>
                    {activeTab === "matching" && <option value="match">Phù hợp nhất (AI)</option>}
                  </select>
                </div>
              </div>

              {/* Xử lý các trường hợp đặc biệt: chưa đăng nhập hoặc danh sách rỗng */}
              {activeTab === "matching" && !user ? (
                <div className="rounded-3xl border border-dashed border-purple-200 bg-white p-10 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-purple-50 grid place-items-center text-purple-600 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <circle cx="12" cy="12" r="9" />
                      <circle cx="12" cy="12" r="5" />
                      <circle cx="12" cy="12" r="1" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Vui lòng đăng nhập để sử dụng tính năng gợi ý AI Matching
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Hệ thống AI cần biết lịch rảnh học tập và tiêu chí công việc của bạn để đưa ra những gợi ý chính xác nhất.
                  </p>
                  <a
                    href="#/login?next=jobs?tab=matching"
                    className="mt-5 inline-flex items-center gap-2 rounded-xl bg-purple-600 px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-purple-700 transition"
                  >
                    <span>Đăng nhập ngay</span>
                    <span>→</span>
                  </a>
                </div>
              ) : activeTab === "saved" && !user ? (
                <div className="rounded-3xl border border-dashed border-rose-200 bg-white p-10 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-rose-50 grid place-items-center text-rose-500 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <path strokeLinecap="round" strokeLinejoin="round" d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Vui lòng đăng nhập để xem danh sách việc làm đã theo dõi
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Đăng nhập giúp bạn đồng bộ danh sách việc làm đã thả tim trên mọi thiết bị.
                  </p>
                  <a
                    href="#/login?next=jobs?tab=saved"
                    className="mt-5 inline-flex items-center gap-2 rounded-xl bg-rose-600 px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-rose-700 transition"
                  >
                    <span>Đăng nhập ngay</span>
                    <span>→</span>
                  </a>
                </div>
              ) : activeTab === "saved" && user && currentCatalogItems.length === 0 ? (
                <div className="rounded-3xl border border-dashed border-slate-200 bg-white p-12 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-slate-100 grid place-items-center text-slate-400 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <path strokeLinecap="round" strokeLinejoin="round" d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Bạn chưa theo dõi việc làm nào
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Hãy bấm vào nút "Lưu tin" ở bất kỳ tin tuyển dụng nào để theo dõi tại đây.
                  </p>
                  <button
                    type="button"
                    onClick={() => switchTab("all")}
                    className="mt-5 inline-flex items-center gap-2 rounded-xl bg-[#1877F2] px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-blue-700 transition cursor-pointer"
                  >
                    <span>Khám phá việc làm ngay</span>
                    <span>→</span>
                  </button>
                </div>
              ) : activeTab === "matching" && user && currentCatalogItems.length === 0 ? (
                <div className="rounded-3xl border border-dashed border-purple-200 bg-white p-12 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-purple-50 grid place-items-center text-purple-600 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <circle cx="12" cy="12" r="9" />
                      <circle cx="12" cy="12" r="5" />
                      <circle cx="12" cy="12" r="1" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Chưa có công việc khớp với bộ lọc và lịch học hiện tại
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Bạn có thể mở thêm khung giờ nhận việc trong tuần hoặc nới lỏng các tiêu chí lọc để xem thêm việc làm.
                  </p>
                  <div className="mt-5 flex flex-wrap items-center justify-center gap-3">
                    <a
                      href="#/schedule"
                      className="inline-flex items-center gap-1.5 rounded-xl bg-emerald-600 px-5 py-2.5 text-xs font-bold text-white hover:bg-emerald-700 transition"
                    >
                      <span>Cập nhật khung giờ rảnh</span>
                    </a>
                    <a
                      href="#/preferences"
                      className="inline-flex items-center gap-1.5 rounded-xl border border-purple-300 bg-white px-5 py-2.5 text-xs font-bold text-purple-700 hover:bg-purple-50 transition"
                    >
                      <span>Chỉnh tiêu chí AI</span>
                    </a>
                    <button
                      type="button"
                      onClick={clear}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-5 py-2.5 text-xs font-bold text-slate-700 hover:bg-slate-50 transition cursor-pointer"
                    >
                      <span>Xóa bộ lọc</span>
                    </button>
                  </div>
                </div>
              ) : currentCatalogItems.length === 0 ? (
                <div className="rounded-3xl border border-dashed border-slate-200 bg-white p-12 text-center shadow-xs">
                  <div className="mx-auto size-12 rounded-2xl bg-slate-100 grid place-items-center text-slate-400 mb-4">
                    <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2">
                      <circle cx="11" cy="11" r="7" />
                      <path strokeLinecap="round" strokeLinejoin="round" d="m21 21-4.35-4.35" />
                    </svg>
                  </div>
                  <h3 className="text-lg font-bold text-slate-900">
                    Không tìm thấy việc làm phù hợp
                  </h3>
                  <p className="mt-2 text-sm text-slate-500 max-w-md mx-auto">
                    Hãy thử tìm kiếm với từ khóa khác hoặc điều chỉnh lại các tiêu chí trong bộ lọc.
                  </p>
                  <button
                    type="button"
                    onClick={clear}
                    className="mt-5 inline-flex items-center gap-2 rounded-xl bg-slate-900 px-6 py-2.5 text-sm font-bold text-white shadow-xs hover:bg-slate-800 transition cursor-pointer"
                  >
                    <span>Đặt lại bộ lọc</span>
                  </button>
                </div>
              ) : (
                <>
                  {/* GRID CÁC VIỆC LÀM (CATALOG CARDS) */}
                  <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                    {currentCatalogItems.map((job) => {
                      const isSaved = saved.includes(Number(job.id))
                      return (
                        <a
                          key={job.id}
                          href={`#/job/${job.id}`}
                          className="group relative flex flex-col justify-between rounded-3xl border border-slate-200/80 bg-white p-5 shadow-2xs transition-all duration-200 hover:-translate-y-1 hover:border-blue-300 hover:shadow-md cursor-pointer"
                        >
                          <div>
                            {/* Badges */}
                            <div className="mb-3 flex flex-wrap items-center gap-1.5">
                              {job.urgent && (
                                <span className="inline-flex items-center gap-1.5 rounded-full bg-red-600 px-2.5 py-0.5 text-[11px] font-bold text-white shadow-2xs">
                                  <span className="size-1.5 rounded-full bg-white animate-pulse" />
                                  <span>Tuyển gấp</span>
                                </span>
                              )}
                              {activeTab === "featured" && (
                                <span className="inline-flex items-center gap-1 rounded-full bg-amber-500 px-2.5 py-0.5 text-[11px] font-bold text-white shadow-2xs">
                                  <span>Nổi bật</span>
                                </span>
                              )}
                              {job.matchScore != null && job.matchScore > 0 && (
                                <span className="inline-flex items-center gap-1 rounded-full bg-purple-50 border border-purple-200 px-2.5 py-0.5 text-[11px] font-bold text-purple-700">
                                  <span>
                                    {Math.round(job.matchScore > 1 ? job.matchScore : job.matchScore * 100)}% phù hợp
                                  </span>
                                </span>
                              )}
                              {job.distanceKm != null && job.distanceKm > 0 && (
                                <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-semibold text-slate-600">
                                  <svg viewBox="0 0 24 24" className="size-2.5 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2">
                                    <path strokeLinecap="round" strokeLinejoin="round" d="M12 21c-4.418-5.373-7-8.988-7-12a7 7 0 1 1 14 0c0 3.012-2.582 6.627-7 12z" />
                                    <circle cx="12" cy="9" r="2.5" />
                                  </svg>
                                  <span>Cách {job.distanceKm.toFixed(1)}km</span>
                                </span>
                              )}
                            </div>

                            <div className="flex items-start gap-3.5">
                              {job.companyAvatarUrl ? (
                                <img
                                  src={job.companyAvatarUrl}
                                  alt={job.companyName}
                                  className="size-11 shrink-0 rounded-2xl object-cover border border-slate-100 shadow-2xs"
                                />
                              ) : (
                                <div className="grid size-11 shrink-0 place-items-center rounded-2xl bg-gradient-to-br from-blue-500 to-indigo-600 text-white font-bold text-sm shadow-2xs">
                                  {job.companyName
                                    ? job.companyName
                                        .split(" ")
                                        .map((w) => w[0])
                                        .join("")
                                        .slice(0, 2)
                                        .toUpperCase()
                                    : "CJ"}
                                </div>
                              )}

                              <div className="min-w-0 flex-1">
                                <div className="flex items-start justify-between gap-2">
                                  <h3 className="font-bold text-sm sm:text-base text-slate-900 group-hover:text-[#1877F2] transition line-clamp-1">
                                    {job.title}
                                  </h3>
                                  <button
                                    type="button"
                                    onClick={(e) => handleToggleSave(e, Number(job.id))}
                                    className="size-8 grid place-items-center rounded-full text-slate-400 hover:text-rose-500 hover:bg-rose-50 transition shrink-0"
                                    aria-label="Lưu việc làm"
                                  >
                                    <svg
                                      viewBox="0 0 24 24"
                                      className="size-4.5"
                                      fill={isSaved ? "#EF4444" : "none"}
                                      stroke={isSaved ? "#EF4444" : "currentColor"}
                                      strokeWidth="2"
                                    >
                                      <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                                    </svg>
                                  </button>
                                </div>
                                <div className="text-xs text-slate-500 font-medium truncate mt-0.5">
                                  {job.companyName || "Doanh nghiệp"}
                                </div>
                              </div>
                            </div>

                            {/* Highlights nếu có */}
                            {job.highlights && job.highlights.length > 0 && (
                              <div className="mt-3 flex flex-wrap gap-1.5">
                                {job.highlights.slice(0, 2).map((h, idx) => (
                                  <span
                                    key={idx}
                                    className="inline-flex items-center gap-1 rounded-md bg-purple-50 border border-purple-100 px-2 py-0.5 text-[11px] text-purple-700 font-medium"
                                  >
                                    <svg viewBox="0 0 24 24" className="size-3 shrink-0 text-purple-600" fill="none" stroke="currentColor" strokeWidth="2.5">
                                      <polyline points="20 6 9 17 4 12" />
                                    </svg>
                                    <span>{h}</span>
                                  </span>
                                ))}
                              </div>
                            )}
                          </div>

                          <div className="mt-4 pt-3 border-t border-slate-100 flex flex-wrap items-center justify-between gap-2 text-xs">
                            <div className="font-bold text-sm text-[#059669]">
                              {(job as any).salaryDisplay || formatShiftSalaryVi((job as any).salary ?? job.salaryPerHour, (job as any).salaryType, job.title)}
                            </div>
                            <div className="flex items-center gap-1 text-slate-500 truncate max-w-[200px]">
                              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2">
                                <path strokeLinecap="round" strokeLinejoin="round" d="M12 21c-4.418-5.373-7-8.988-7-12a7 7 0 1 1 14 0c0 3.012-2.582 6.627-7 12z" />
                                <circle cx="12" cy="9" r="2.5" />
                              </svg>
                              <span className="truncate">{job.address || "Hà Nội"}</span>
                            </div>
                          </div>
                        </a>
                      )
                    })}
                  </div>

                  {/* PHÂN TRANG (PAGINATION) */}
                  <div className="mt-8 flex items-center justify-between border-t border-slate-200/80 pt-4">
                    <button
                      type="button"
                      aria-label="Trang trước"
                      disabled={page <= 1}
                      onClick={() => setPage((p) => Math.max(1, p - 1))}
                      className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-bold text-slate-700 shadow-2xs hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                    >
                      ← Trang trước
                    </button>
                    <div className="flex items-center gap-1 text-xs font-semibold text-slate-600">
                      <span>Trang</span>
                      <span className="font-bold text-slate-900">{page}</span>
                      <span>/</span>
                      <span>{activeTotalPages}</span>
                    </div>
                    <button
                      type="button"
                      aria-label="Trang sau"
                      disabled={page >= activeTotalPages}
                      onClick={() => setPage((p) => Math.min(activeTotalPages, p + 1))}
                      className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-bold text-slate-700 shadow-2xs hover:bg-slate-50 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                    >
                      Trang sau →
                    </button>
                  </div>
                </>
              )}
            </section>
          </main>
        </div>
      </div>
    </div>
  )
}
