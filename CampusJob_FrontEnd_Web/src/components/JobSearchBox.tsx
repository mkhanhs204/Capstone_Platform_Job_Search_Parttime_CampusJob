import { useEffect, useMemo, useRef, useState } from "react"
import { categoriesApi, type CategoryDto } from "../api/categories"
import { jobsApi, type JobSummaryDto, type MatchingJobDto } from "../api/jobs"
import { districts } from "../data"
import { useStore } from "../store"
import {
  buildAutocompleteSuggestions,
  buildDiscoverySuggestions,
  clearAllSearchHistory,
  getSearchHistory,
  removeSearchKeyword,
  saveSearchKeyword,
  SEARCH_HISTORY_EVENT,
  splitHighlightParts,
  type SearchHistoryItem,
  type SuggestionBadgeType,
} from "../utils/jobSearchHelper"
import SearchClearButton from "./SearchClearButton"
import { AdministrativeSelect } from "./AdministrativeSelect"

interface JobSearchBoxProps {
  variant?: "hero" | "page" | "header" | "figma"
  value: string
  onChange: (nextValue: string) => void
  area?: string
  onAreaChange?: (nextArea: string) => void
  provinceCode?: string
  districtCode?: string
  onProvinceChange?: (code: string) => void
  onDistrictChange?: (code: string) => void
  onSubmitSearch: (finalKeyword: string, finalArea: string) => void
  featuredJobs?: JobSummaryDto[]
  categories?: CategoryDto[]
  placeholder?: string
  submitLabel?: string
  inputId?: string
}

export function JobSearchBox({
  variant = "page",
  value,
  onChange,
  area = "",
  onAreaChange,
  provinceCode,
  districtCode,
  onProvinceChange,
  onDistrictChange,
  onSubmitSearch,
  featuredJobs: propFeaturedJobs,
  categories: propCategories,
  placeholder,
  submitLabel,
  inputId,
}: JobSearchBoxProps) {
  const state = useStore()
  const userKey = state.user?.id || state.user?.email || "guest"
  const isSeeker = state.user?.role === "seeker"
  const isHero = variant === "hero"
  const isHeader = variant === "header"
  const isFigma = variant === "figma"

  const containerRef = useRef<HTMLDivElement>(null)
  const inputRef = useRef<HTMLInputElement>(null)

  const [isOpen, setIsOpen] = useState(false)
  const [hasOpenedOnce, setHasOpenedOnce] = useState(!isHeader)
  const [history, setHistory] = useState<SearchHistoryItem[]>(() => getSearchHistory(userKey))
  const [showAllHistory, setShowAllHistory] = useState(false)
  const [refreshSeed, setRefreshSeed] = useState(0)
  const [activeIndex, setActiveIndex] = useState(-1)

  const [localFeaturedJobs, setLocalFeaturedJobs] = useState<JobSummaryDto[]>([])
  const [activeJobs, setActiveJobs] = useState<JobSummaryDto[]>([])
  const [localCategories, setLocalCategories] = useState<CategoryDto[]>([])
  const [matchingJobs, setMatchingJobs] = useState<MatchingJobDto[]>([])

  const [liveJobs, setLiveJobs] = useState<JobSummaryDto[]>([])
  const [isTypingSearch, setIsTypingSearch] = useState(false)

  const openDropdown = () => {
    setIsOpen(true)
    if (!hasOpenedOnce) setHasOpenedOnce(true)
  }

  // Đồng bộ lịch sử tìm kiếm khi đổi tài khoản hoặc khi có sự kiện cập nhật lịch sử ở ô tìm kiếm khác
  useEffect(() => {
    const syncHistory = () => {
      setHistory(getSearchHistory(userKey))
    }
    syncHistory()
    window.addEventListener(SEARCH_HISTORY_EVENT, syncHistory)
    return () => window.removeEventListener(SEARCH_HISTORY_EVENT, syncHistory)
  }, [userKey])

  // Tải dữ liệu gợi ý nền (Featured Jobs, Categories, Matching Jobs cho Seeker)
  useEffect(() => {
    if (!hasOpenedOnce) return
    let isMounted = true

    if (!propFeaturedJobs || propFeaturedJobs.length === 0) {
      jobsApi
        .getFeaturedJobs(6)
        .then((res) => {
          if (isMounted && Array.isArray(res)) setLocalFeaturedJobs(res)
        })
        .catch(() => {})
    }

    if (!propCategories || propCategories.length === 0) {
      categoriesApi
        .getCategories()
        .then((res) => {
          if (isMounted && Array.isArray(res)) setLocalCategories(res)
        })
        .catch(() => {})
    }

    jobsApi
      .getJobs({ page: 1, pageSize: 16, sortBy: "createdAt", sortOrder: "desc" })
      .then((res) => {
        if (isMounted && Array.isArray(res?.items)) setActiveJobs(res.items)
      })
      .catch(() => {})

    if (isSeeker && localStorage.getItem("cjs_access_token")) {
      jobsApi
        .getMatchingJobs(8)
        .then((res) => {
          if (isMounted && Array.isArray(res)) setMatchingJobs(res)
        })
        .catch(() => {})
    } else {
      setMatchingJobs([])
    }

    return () => {
      isMounted = false
    }
  }, [hasOpenedOnce, isSeeker, propCategories, propFeaturedJobs])

  // Đóng dropdown khi click ra ngoài
  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(e.target as Node)) {
        setIsOpen(false)
        setActiveIndex(-1)
      }
    }
    document.addEventListener("mousedown", handleClickOutside)
    return () => document.removeEventListener("mousedown", handleClickOutside)
  }, [])

  // Debounce 250ms tìm kiếm gợi ý việc làm trực tiếp khi người dùng đang gõ chữ
  const trimmedValue = value.trim()
  useEffect(() => {
    if (!isOpen || !trimmedValue) {
      setLiveJobs([])
      setIsTypingSearch(false)
      return
    }

    let isMounted = true
    setIsTypingSearch(true)

    const timer = window.setTimeout(() => {
      jobsApi
        .getJobs({
          keyword: trimmedValue,
          page: 1,
          pageSize: 5,
        })
        .then((res) => {
          if (!isMounted) return
          setLiveJobs(res?.items ?? [])
        })
        .catch(() => {
          if (!isMounted) return
          setLiveJobs([])
        })
        .finally(() => {
          if (isMounted) setIsTypingSearch(false)
        })
    }, 250)

    return () => {
      isMounted = false
      window.clearTimeout(timer)
    }
  }, [isOpen, trimmedValue])

  const effectiveFeatured = propFeaturedJobs && propFeaturedJobs.length > 0 ? propFeaturedJobs : localFeaturedJobs
  const effectiveCategories = propCategories && propCategories.length > 0 ? propCategories : localCategories

  // Danh sách gợi ý "Bạn có thể thích / Tìm kiếm thịnh hành" khi ô input trống (100% từ dữ liệu thật)
  const discoverySuggestions = useMemo(
    () =>
      buildDiscoverySuggestions({
        featuredJobs: effectiveFeatured,
        activeJobs,
        matchingJobs,
        categories: effectiveCategories,
        refreshSeed,
        limit: 8,
      }),
    [activeJobs, effectiveCategories, effectiveFeatured, matchingJobs, refreshSeed]
  )

  // Danh sách từ khóa hoàn thiện & việc làm xem nhanh khi đang gõ chữ
  const autocomplete = useMemo(
    () =>
      buildAutocompleteSuggestions({
        query: trimmedValue,
        history,
        apiJobs: liveJobs,
        featuredJobs: effectiveFeatured,
        activeJobs,
        categories: effectiveCategories,
        maxKeywords: 6,
        maxQuickJobs: 4,
      }),
    [activeJobs, effectiveCategories, effectiveFeatured, history, liveJobs, trimmedValue]
  )

  const visibleHistory = showAllHistory ? history : history.slice(0, 5)

  // Danh sách các từ khóa có thể di chuyển bằng phím mũi tên Lên/Xuống
  const navigableKeywords = useMemo(() => {
    if (!trimmedValue) {
      return [
        ...visibleHistory.map((h) => h.keyword),
        ...discoverySuggestions.map((d) => d.keyword),
      ]
    }
    return [
      trimmedValue,
      ...autocomplete.keywords.map((k) => k.keyword),
    ]
  }, [autocomplete.keywords, discoverySuggestions, trimmedValue, visibleHistory])

  const triggerSearch = (kw: string, nextArea: string = area) => {
    const clean = kw.replace(/\s+/g, " ").trim()
    if (clean) {
      const updated = saveSearchKeyword(clean, userKey)
      setHistory(updated)
    }
    onChange(clean)
    setIsOpen(false)
    setActiveIndex(-1)
    onSubmitSearch(clean, nextArea)
  }

  const handleDeleteHistoryItem = (e: React.MouseEvent, kw: string) => {
    e.preventDefault()
    e.stopPropagation()
    const updated = removeSearchKeyword(kw, userKey)
    setHistory(updated)
  }

  const handleClearAllHistory = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    clearAllSearchHistory(userKey)
    setHistory([])
    setShowAllHistory(false)
  }

  const handleFillInputOnly = (e: React.MouseEvent, kw: string) => {
    e.preventDefault()
    e.stopPropagation()
    onChange(kw)
    setActiveIndex(-1)
    inputRef.current?.focus()
  }

  const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (!isOpen && (e.key === "ArrowDown" || e.key === "ArrowUp")) {
      openDropdown()
      return
    }

    if (e.key === "Escape") {
      setIsOpen(false)
      setActiveIndex(-1)
      return
    }

    if (e.key === "ArrowDown") {
      e.preventDefault()
      if (navigableKeywords.length === 0) return
      setActiveIndex((prev) => (prev + 1) % navigableKeywords.length)
      return
    }

    if (e.key === "ArrowUp") {
      e.preventDefault()
      if (navigableKeywords.length === 0) return
      setActiveIndex((prev) => (prev <= 0 ? navigableKeywords.length - 1 : prev - 1))
      return
    }

    if (e.key === "Enter" && activeIndex >= 0 && activeIndex < navigableKeywords.length) {
      e.preventDefault()
      triggerSearch(navigableKeywords[activeIndex], area)
    }
  }

  const renderBadge = (badge?: SuggestionBadgeType) => {
    if (badge === "hot") {
      return (
        <span className="inline-flex shrink-0 items-center gap-0.5 rounded-full bg-[#fff1f2] px-2 py-0.5 text-[11px] font-bold text-[#e11d48]">
          🔥 Hot
        </span>
      )
    }
    if (badge === "urgent") {
      return (
        <span className="inline-flex shrink-0 items-center gap-0.5 rounded-full bg-[#fff7ed] px-2 py-0.5 text-[11px] font-bold text-[#ea580c]">
          ⚡ Tuyển gấp
        </span>
      )
    }
    if (badge === "match") {
      return (
        <span className="inline-flex shrink-0 items-center gap-0.5 rounded-full bg-sky px-2 py-0.5 text-[11px] font-bold text-brand">
          ✨ Hợp bạn
        </span>
      )
    }
    return null
  }

  const renderHighlightedText = (text: string, q: string) => {
    const parts = splitHighlightParts(text, q)
    return (
      <span>
        {parts.map((part, i) =>
          part.highlight ? (
            <strong key={i} className="font-bold text-brand">
              {part.text}
            </strong>
          ) : (
            <span key={i}>{part.text}</span>
          )
        )}
      </span>
    )
  }

  const defaultPlaceholder = isHeader
    ? "Tìm ca làm nhanh…"
    : isHero
      ? "Tên công việc"
      : "Tìm công việc, chức danh, công ty…"

  return (
    <div
      ref={containerRef}
      className={`relative ${
        isHeader
          ? "z-40"
          : isHero
            ? "z-30 mt-5 w-full max-w-none"
            : isFigma
              ? "w-full z-40 mt-6"
              : "w-full z-30 mt-6"
      }`}
    >
      <form
        onSubmit={(e) => {
          e.preventDefault()
          triggerSearch(value, area)
        }}
        className={
          isHeader
            ? "flex w-52 items-center rounded-full border-2 border-rule bg-snow transition-all focus-within:w-64 focus-within:border-brand focus-within:bg-white lg:w-60 lg:focus-within:w-72"
            : isFigma
              ? "flex flex-col md:flex-row items-stretch md:items-center rounded-2xl md:rounded-full bg-white p-2 shadow-md shadow-blue-500/5 border border-slate-200/80 gap-2 transition-all focus-within:ring-2 focus-within:ring-[#1877F2]/20"
              : isHero
                ? "flex w-full flex-col gap-2 rounded-[28px] border border-[#dce6f8] bg-white/95 p-2 shadow-[0_20px_50px_-20px_rgba(29,78,216,0.28),0_4px_16px_-6px_rgba(15,23,42,0.08)] backdrop-blur-md transition-shadow focus-within:border-brand/40 focus-within:ring-2 focus-within:ring-brand/20 sm:flex-row sm:items-center sm:rounded-full"
                : onProvinceChange && onDistrictChange
                  ? "flex flex-col gap-2 rounded-3xl border border-rule bg-white p-2 shadow-sm transition-shadow focus-within:border-brand/50 focus-within:ring-2 focus-within:ring-brand/15 sm:flex-row sm:items-center"
                  : "grid gap-2 rounded-3xl border border-rule bg-white p-2 shadow-sm transition-shadow focus-within:border-brand/50 focus-within:ring-2 focus-within:ring-brand/15 sm:grid-cols-[1fr_auto_auto]"
        }
      >
        <div className="relative flex min-w-0 flex-1 items-center">
          <span
            aria-hidden="true"
            className={`pointer-events-none text-ink-soft/70 ${isHeader ? "pl-3.5" : "pl-4"}`}
          >
            <svg viewBox="0 0 20 20" className={isHeader ? "size-4" : "size-4.5"} fill="none" stroke="currentColor" strokeWidth="2">
              <circle cx="9" cy="9" r="6" />
              <path d="m13.5 13.5 4 4" strokeLinecap="round" />
            </svg>
          </span>
          <input
            id={inputId}
            ref={inputRef}
            value={value}
            onFocus={openDropdown}
            onClick={openDropdown}
            onChange={(e) => {
              onChange(e.target.value)
              openDropdown()
              setActiveIndex(-1)
            }}
            onKeyDown={handleKeyDown}
            placeholder={placeholder ?? defaultPlaceholder}
            aria-label={isHeader ? "Tìm ca làm nhanh" : "Tìm kiếm việc làm"}
            aria-expanded={isOpen}
            aria-autocomplete="list"
            autoComplete="off"
            className={
              isHeader
                ? "min-w-0 flex-1 rounded-full bg-transparent py-2 pl-2 pr-8 text-sm text-navy outline-none placeholder:text-ink-soft/60 focus:outline-none focus-visible:outline-none"
                : isFigma
                  ? "min-w-0 flex-1 bg-transparent py-2 pl-2.5 pr-9 text-sm text-slate-800 placeholder:text-slate-400 outline-none"
                  : `min-w-0 flex-1 bg-transparent py-3 pl-2.5 pr-9 text-[15px] text-navy outline-none placeholder:text-ink-soft/60 focus:outline-none focus-visible:outline-none ${
                      isHero ? "rounded-full" : "rounded-2xl"
                    }`
            }
          />
          {value && (
            <SearchClearButton
              label="Xóa từ khóa tìm kiếm"
              onClear={() => {
                onChange("")
                setActiveIndex(-1)
                openDropdown()
                inputRef.current?.focus()
              }}
            />
          )}
        </div>

        {!isHeader && (
          <>
            {isFigma ? (
              <>
                <div className="hidden md:block h-7 w-px bg-slate-200" />
                <div className="relative flex items-center gap-2 px-3 py-1.5 min-w-[165px]">
                  <svg viewBox="0 0 24 24" className="size-4 shrink-0 text-slate-500" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M20 10c0 6-8 12-8 12s-8-6-8-12a8 8 0 0 1 16 0Z" />
                    <circle cx="12" cy="10" r="3" />
                  </svg>
                  <select
                    aria-label="Khu vực"
                    value={districtCode ? districtCode : provinceCode ?? "01"}
                    onChange={(e) => {
                      const val = e.target.value
                      if (val === "01" || val === "79" || val === "48" || val === "all") {
                        onProvinceChange?.(val)
                        onDistrictChange?.("")
                      } else {
                        onProvinceChange?.("01")
                        onDistrictChange?.(val)
                      }
                    }}
                    className="w-full cursor-pointer appearance-none bg-transparent pr-6 text-sm font-semibold text-slate-700 outline-none"
                  >
                    <option value="01">Hà Nội</option>
                    <option value="Cầu Giấy">Cầu Giấy, Hà Nội</option>
                    <option value="Đống Đa">Đống Đa, Hà Nội</option>
                    <option value="Ba Đình">Ba Đình, Hà Nội</option>
                    <option value="Thanh Xuân">Thanh Xuân, Hà Nội</option>
                    <option value="79">TP. Hồ Chí Minh</option>
                    <option value="48">Đà Nẵng</option>
                    <option value="all">Toàn quốc</option>
                  </select>
                  <svg viewBox="0 0 24 24" className="pointer-events-none absolute right-3 size-4 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round">
                    <path d="m6 9 6 6 6-6" />
                  </svg>
                </div>

                <button
                  type="submit"
                  className="flex shrink-0 items-center justify-center gap-2 rounded-xl md:rounded-full bg-[#1877F2] px-6 py-2.5 text-sm font-bold text-white shadow-xs transition hover:bg-[#166fe5] active:scale-95 cursor-pointer"
                >
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round">
                    <circle cx="11" cy="11" r="8" />
                    <path d="m21 21-4.3-4.3" />
                  </svg>
                  <span>{submitLabel ?? "Tìm việc"}</span>
                </button>
              </>
            ) : onProvinceChange && onDistrictChange ? (
              <AdministrativeSelect
                provinceCode={provinceCode ?? ""}
                districtCode={districtCode ?? ""}
                onProvinceChange={onProvinceChange}
                onDistrictChange={onDistrictChange}
                layout="search-bar"
                provincePlaceholder={isHero ? "Tỉnh/thành" : undefined}
                districtPlaceholder={isHero ? "Phường/xã" : undefined}
              />
            ) : (
              <select
                value={area}
                onChange={(e) => {
                  onAreaChange?.(e.target.value)
                }}
                aria-label="Khu vực"
                className={
                  isHero
                    ? "rounded-full bg-transparent px-3 py-3 text-sm text-ink-soft outline-none focus:outline-none focus-visible:outline-none sm:border-l sm:border-rule"
                    : "bg-transparent px-3 py-2.5 text-sm text-ink outline-none focus:outline-none focus-visible:outline-none sm:border-l sm:border-rule"
                }
              >
                <option value="">{isHero ? "Cả Hà Nội" : "Tất cả khu vực (Hà Nội)"}</option>
                {districts.map((d) => (
                  <option key={d} value={d}>
                    {d}
                  </option>
                ))}
              </select>
            )}

            {!isFigma && (
              <button
                type="submit"
                className={`rounded-full bg-brand px-7 text-sm font-semibold text-white transition-colors hover:bg-[#1741b8] ${
                  isHero ? "py-3.5" : "py-3"
                }`}
              >
                {submitLabel ?? (isHero ? "Tìm việc" : "Tìm kiếm →")}
              </button>
            )}
          </>
        )}
      </form>

      {/* POPUP GỢI Ý & LỊCH SỬ TÌM KIẾM KIỂU TIKTOK */}
      {isOpen && (
        <div
          role="listbox"
          aria-label="Gợi ý và lịch sử tìm kiếm"
          className={`absolute top-full mt-2.5 max-h-[78vh] overflow-y-auto rounded-3xl border border-rule bg-white p-4 shadow-[0_24px_64px_-16px_rgba(15,23,42,0.22)] z-50 ${
            isHeader ? "right-0 w-[min(92vw,540px)]" : "left-0 right-0"
          }`}
        >
          {!trimmedValue ? (
            /* ================= TRẠNG THÁI 1: CHƯA GÕ CHỮ (DISCOVERY MODE) ================= */
            <div className="space-y-5">
              {/* PHẦN 1: LỊCH SỬ TÌM KIẾM GẦN ĐÂY */}
              {history.length > 0 && (
                <div>
                  <div className="mb-2 flex items-center justify-between px-2">
                    <span className="text-xs font-bold uppercase tracking-wider text-ink-soft">
                      Tìm kiếm gần đây
                    </span>
                    <button
                      type="button"
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={handleClearAllHistory}
                      className="text-xs font-semibold text-ink-soft transition-colors hover:text-[#e11d48]"
                    >
                      Xóa tất cả
                    </button>
                  </div>

                  <ul className="space-y-0.5">
                    {visibleHistory.map((item, idx) => {
                      const isActive = activeIndex === idx
                      return (
                        <li key={item.keyword}>
                          <div
                            onMouseDown={(e) => e.preventDefault()}
                            onClick={() => triggerSearch(item.keyword, area)}
                            className={`group flex cursor-pointer items-center justify-between gap-2 rounded-2xl px-3 py-2 text-sm transition-colors ${
                              isActive ? "bg-sky text-brand font-semibold" : "text-navy hover:bg-mist/70"
                            }`}
                          >
                            <div className="flex min-w-0 flex-1 items-center gap-2.5">
                              <span className="text-ink-soft/70" aria-hidden="true">
                                <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                                  <circle cx="10" cy="10" r="7" />
                                  <path d="M10 6.5V10l2.5 1.5" strokeLinecap="round" strokeLinejoin="round" />
                                </svg>
                              </span>
                              <span className="truncate">{item.keyword}</span>
                            </div>

                            <div className="flex items-center gap-1">
                              <button
                                type="button"
                                title="Điền vào ô tìm kiếm"
                                aria-label={`Điền ${item.keyword} vào ô tìm kiếm`}
                                onMouseDown={(e) => e.preventDefault()}
                                onClick={(e) => handleFillInputOnly(e, item.keyword)}
                                className="grid size-6 place-items-center rounded-full text-xs text-ink-soft/60 opacity-0 transition-opacity hover:bg-white hover:text-brand group-hover:opacity-100"
                              >
                                ↖
                              </button>
                              <button
                                type="button"
                                title="Xóa khỏi lịch sử"
                                aria-label={`Xóa ${item.keyword} khỏi lịch sử`}
                                onMouseDown={(e) => e.preventDefault()}
                                onClick={(e) => handleDeleteHistoryItem(e, item.keyword)}
                                className="grid size-6 place-items-center rounded-full text-ink-soft/70 transition-colors hover:bg-white hover:text-[#e11d48]"
                              >
                                ×
                              </button>
                            </div>
                          </div>
                        </li>
                      )
                    })}
                  </ul>

                  {history.length > 5 && (
                    <button
                      type="button"
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={() => setShowAllHistory((prev) => !prev)}
                      className="mt-1.5 w-full rounded-xl py-1.5 text-center text-xs font-semibold text-ink-soft transition-colors hover:bg-mist/50 hover:text-brand"
                    >
                      {showAllHistory ? "Thu gọn lịch sử ∧" : `Xem thêm lịch sử (${history.length - 5}) ∨`}
                    </button>
                  )}
                </div>
              )}

              {/* PHẦN 2: BẠN CÓ THỂ THÍCH / TÌM KIẾM THỊNH HÀNH (TIKTOK STYLE) */}
              <div className={history.length > 0 ? "border-t border-rule pt-4" : ""}>
                <div className="mb-2.5 flex items-center justify-between px-2">
                  <div className="flex items-center gap-1.5">
                    <span className="inline-block size-2 rounded-full bg-[#e11d48]" />
                    <span className="text-xs font-bold uppercase tracking-wider text-navy">
                      {isSeeker && matchingJobs.length > 0
                        ? "Bạn có thể thích • Xu hướng việc làm"
                        : "Tìm kiếm thịnh hành"}
                    </span>
                  </div>
                  {discoverySuggestions.length > 0 && (
                    <button
                      type="button"
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={() => setRefreshSeed((s) => s + 1)}
                      className="inline-flex items-center gap-1 rounded-full px-2.5 py-1 text-xs font-semibold text-brand transition-colors hover:bg-sky"
                    >
                      <span>↻</span> Làm mới
                    </button>
                  )}
                </div>

                {discoverySuggestions.length === 0 ? (
                  <p className="px-2 py-2 text-xs text-ink-soft">
                    Nhập từ khóa công việc, kỹ năng hoặc tên doanh nghiệp để tìm kiếm nhanh.
                  </p>
                ) : (
                  <div className="grid gap-1.5 sm:grid-cols-2">
                    {discoverySuggestions.map((item, idx) => {
                      const navIdx = visibleHistory.length + idx
                      const isActive = activeIndex === navIdx
                      const isTop3 = (item.rank ?? idx + 1) <= 3

                      return (
                        <button
                          key={item.id}
                          type="button"
                          onMouseDown={(e) => e.preventDefault()}
                          onClick={() => triggerSearch(item.keyword, area)}
                          className={`group flex items-start justify-between gap-2 rounded-2xl px-3 py-2.5 text-left transition-colors ${
                            isActive ? "bg-sky ring-1 ring-brand/30" : "hover:bg-mist/70"
                          }`}
                        >
                          <div className="flex min-w-0 flex-1 items-start gap-2.5">
                            <span
                              className={`mt-0.5 inline-flex size-5 shrink-0 items-center justify-center rounded-md text-xs font-extrabold ${
                                idx === 0
                                  ? "bg-[#ffe4e6] text-[#e11d48]"
                                  : idx === 1
                                    ? "bg-[#ffedd5] text-[#ea580c]"
                                    : idx === 2
                                      ? "bg-[#fef3c7] text-[#d97706]"
                                      : "bg-mist text-ink-soft"
                              }`}
                            >
                              {idx + 1}
                            </span>
                            <div className="min-w-0 flex-1">
                              <p
                                className={`truncate text-sm ${
                                  isTop3 ? "font-semibold text-navy" : "font-medium text-ink"
                                } group-hover:text-brand`}
                              >
                                {item.keyword}
                              </p>
                              {item.subtitle && (
                                <p className="mt-0.5 truncate text-[11px] text-ink-soft">
                                  {item.subtitle}
                                </p>
                              )}
                            </div>
                          </div>
                          {renderBadge(item.badge)}
                        </button>
                      )
                    })}
                  </div>
                )}
              </div>
            </div>
          ) : (
            /* ================= TRẠNG THÁI 2: ĐANG GÕ CHỮ (AUTOCOMPLETE MODE) ================= */
            <div className="space-y-4">
              {/* Dòng tìm kiếm trực tiếp với từ khóa đang gõ */}
              <div>
                <button
                  type="button"
                  onMouseDown={(e) => e.preventDefault()}
                  onClick={() => triggerSearch(trimmedValue, area)}
                  className={`flex w-full items-center justify-between gap-3 rounded-2xl px-3 py-2.5 text-left text-sm transition-colors ${
                    activeIndex === 0 ? "bg-sky font-semibold text-brand" : "bg-mist/50 text-navy hover:bg-sky/70"
                  }`}
                >
                  <div className="flex min-w-0 items-center gap-2.5">
                    <span className="grid size-6 shrink-0 place-items-center rounded-full bg-brand text-xs text-white">
                      🔍
                    </span>
                    <span className="truncate">
                      Tìm việc làm với từ khóa <strong className="font-bold text-brand">“{trimmedValue}”</strong>
                    </span>
                  </div>
                  <span className="shrink-0 text-xs font-semibold text-brand">Enter ↵</span>
                </button>

                {/* Danh sách cụm từ khóa tự động hoàn thiện (Autocomplete) */}
                {autocomplete.keywords.length > 0 && (
                  <ul className="mt-1.5 space-y-0.5">
                    {autocomplete.keywords.map((item, idx) => {
                      const navIdx = idx + 1
                      const isActive = activeIndex === navIdx
                      return (
                        <li key={`${item.source}-${item.keyword}`}>
                          <div
                            onMouseDown={(e) => e.preventDefault()}
                            onClick={() => triggerSearch(item.keyword, area)}
                            className={`group flex cursor-pointer items-center justify-between gap-2 rounded-2xl px-3 py-2 text-sm transition-colors ${
                              isActive ? "bg-sky text-brand font-semibold" : "text-navy hover:bg-mist/70"
                            }`}
                          >
                            <div className="flex min-w-0 flex-1 items-center gap-2.5">
                              <span className="text-ink-soft/75" aria-hidden="true">
                                {item.source === "history" ? (
                                  <svg viewBox="0 0 20 20" className="size-4 text-brand" fill="none" stroke="currentColor" strokeWidth="1.8">
                                    <circle cx="10" cy="10" r="7" />
                                    <path d="M10 6.5V10l2.5 1.5" strokeLinecap="round" strokeLinejoin="round" />
                                  </svg>
                                ) : (
                                  <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                                    <circle cx="9" cy="9" r="6" />
                                    <path d="m13.5 13.5 4 4" strokeLinecap="round" />
                                  </svg>
                                )}
                              </span>
                              <span className="truncate">
                                {renderHighlightedText(item.keyword, trimmedValue)}
                              </span>
                            </div>

                            <div className="flex shrink-0 items-center gap-2">
                              {item.hint && (
                                <span className="hidden rounded-full bg-mist px-2 py-0.5 text-[11px] text-ink-soft sm:inline-block">
                                  {item.hint}
                                </span>
                              )}
                              <button
                                type="button"
                                title="Điền từ khóa này lên ô tìm kiếm"
                                onMouseDown={(e) => e.preventDefault()}
                                onClick={(e) => handleFillInputOnly(e, item.keyword)}
                                className="grid size-6 place-items-center rounded-full text-xs text-ink-soft hover:bg-white hover:text-brand"
                              >
                                ↖
                              </button>
                            </div>
                          </div>
                        </li>
                      )
                    })}
                  </ul>
                )}
              </div>

              {/* PHẦN XEM NHANH VIỆC LÀM KHỚP TỪ KHÓA */}
              <div className="border-t border-rule pt-3.5">
                <div className="mb-2 flex items-center justify-between px-2">
                  <span className="text-xs font-bold uppercase tracking-wider text-ink-soft">
                    Việc làm gợi ý nhanh
                  </span>
                  {isTypingSearch && (
                    <span className="animate-pulse text-[11px] font-medium text-brand">
                      Đang tìm...
                    </span>
                  )}
                </div>

                {autocomplete.quickJobs.length === 0 ? (
                  <p className="px-3 py-2 text-xs text-ink-soft">
                    Nhấn <strong>Enter</strong> để xem toàn bộ kết quả cho “{trimmedValue}”.
                  </p>
                ) : (
                  <ul className="space-y-1.5">
                    {autocomplete.quickJobs.map((job) => (
                      <li key={job.id}>
                        <a
                          href={`#/job/${job.id}`}
                          onMouseDown={(e) => e.preventDefault()}
                          onClick={() => {
                            saveSearchKeyword(trimmedValue || job.title, userKey)
                            setIsOpen(false)
                          }}
                          className="group flex items-center justify-between gap-3 rounded-2xl border border-transparent bg-snow/70 px-3.5 py-2.5 transition-all hover:border-brand/30 hover:bg-sky/50"
                        >
                          <div className="min-w-0 flex-1">
                            <div className="flex items-center gap-2">
                              <p className="truncate text-sm font-semibold text-navy group-hover:text-brand">
                                {renderHighlightedText(job.title, trimmedValue)}
                              </p>
                              {job.urgent && (
                                <span className="shrink-0 rounded-full bg-[#fff1f2] px-2 py-0.5 text-[10px] font-bold text-[#e11d48]">
                                  Gấp
                                </span>
                              )}
                            </div>
                            <p className="mt-0.5 truncate text-xs text-ink-soft">
                              {job.companyName} • {job.address}
                            </p>
                          </div>

                          <div className="shrink-0 text-right">
                            <span className="inline-block rounded-full bg-white px-2.5 py-1 text-xs font-bold text-brand shadow-2xs">
                              {job.salaryText}
                            </span>
                          </div>
                        </a>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  )
}
export default JobSearchBox
