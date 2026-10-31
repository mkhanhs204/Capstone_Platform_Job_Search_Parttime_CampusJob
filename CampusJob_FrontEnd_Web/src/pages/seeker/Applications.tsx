import { useEffect, useMemo, useState } from "react"
import { JobCard } from "../../components/JobCard"
import { Card, Empty, Modal, SeekerShell } from "../../components/seeker"
import { Button } from "../../components/ui"
import { jobs, payText, type Job } from "../../data"
import { actions, useStore, type AppStatus } from "../../store"

const tone: Record<AppStatus, string> = {
  "Đã gửi": "bg-sky text-brand",
  "Đã xem hồ sơ": "bg-lilac text-[#5b34c9]",
  "Mời phỏng vấn": "bg-butter text-[#8a6a00]",
  "Đã nhận": "bg-mint text-[#12793a]",
  "Không phù hợp": "bg-pink text-[#b4235a]",
  "Đã rút": "bg-mist text-ink-soft",
}

const PAGE_SIZE = 6

export default function Applications({ initialTab }: { initialTab: "applied" | "saved" }) {
  const { apps, saved, savedItems } = useStore()
  const [tab, setTab] = useState(initialTab)
  const [wd, setWd] = useState<number | null>(null)

  // Search & Filter state for Saved Jobs (SRS Mục 5.7)
  const [searchQuery, setSearchQuery] = useState("")
  const [selectedCat, setSelectedCat] = useState("all")
  const [minPayFilter, setMinPayFilter] = useState(0)
  const [sortOrder, setSortOrder] = useState<"newest" | "salary-desc" | "salary-asc" | "title">("newest")
  const [currentPage, setCurrentPage] = useState(1)

  useEffect(() => {
    actions.fetchSavedJobs()
  }, [])

  // Map saved IDs to Job objects
  const allSavedJobs: Job[] = useMemo(() => {
    return saved
      .map((id) => {
        const mock = jobs.find((j) => j.id === id)
        if (mock) return mock
        const serverItem = savedItems.find((s) => Number(s.jobId) === id)
        if (serverItem) {
          return {
            id: Number(serverItem.jobId),
            title: serverItem.title,
            company: serverItem.companyName,
            cat: "Việc làm",
            district: serverItem.address.split(",")[0] || "Hà Nội",
            minPay: serverItem.salaryPerHour || 25000,
            maxPay: serverItem.salaryPerHour || 30000,
            unit: "giờ" as const,
            shift: "Linh hoạt",
            shiftType: "Part-time",
            time: "Ca linh hoạt",
            days: "Thỏa thuận",
            address: serverItem.address,
            desc: "",
            req: "",
            urgent: serverItem.urgent,
            posted: new Date(serverItem.savedAtUtc).toLocaleDateString("vi-VN"),
            slots: 1,
          }
        }
        return null
      })
      .filter((j): j is Job => j !== null)
  }, [saved, savedItems])

  // Extract distinct categories from saved jobs for filter dropdown
  const availableCategories = useMemo(() => {
    const cats = new Set<string>()
    allSavedJobs.forEach((j) => {
      if (j.cat) cats.add(j.cat)
    })
    return Array.from(cats)
  }, [allSavedJobs])

  // Reset page when filter changes
  useEffect(() => {
    setCurrentPage(1)
  }, [searchQuery, selectedCat, minPayFilter, sortOrder])

  // Filter & Sort saved jobs
  const filteredSavedJobs = useMemo(() => {
    let list = [...allSavedJobs]

    // 1. Text search
    if (searchQuery.trim()) {
      const q = searchQuery.toLowerCase().trim()
      list = list.filter(
        (j) =>
          j.title.toLowerCase().includes(q) ||
          j.company.toLowerCase().includes(q) ||
          j.address.toLowerCase().includes(q) ||
          j.cat.toLowerCase().includes(q)
      )
    }

    // 2. Category filter
    if (selectedCat !== "all") {
      list = list.filter((j) => j.cat === selectedCat)
    }

    // 3. Min pay filter
    if (minPayFilter > 0) {
      list = list.filter((j) => (j.maxPay || j.minPay) >= minPayFilter)
    }

    // 4. Sort
    list.sort((a, b) => {
      if (sortOrder === "salary-desc") {
        return (b.maxPay || b.minPay) - (a.maxPay || a.minPay)
      }
      if (sortOrder === "salary-asc") {
        return (a.minPay || a.maxPay) - (b.minPay || b.maxPay)
      }
      if (sortOrder === "title") {
        return a.title.localeCompare(b.title, "vi")
      }
      // "newest" - sort by id descending as proxy for recent saves
      return b.id - a.id
    })

    return list
  }, [allSavedJobs, searchQuery, selectedCat, minPayFilter, sortOrder])

  // Pagination calculation
  const totalItems = filteredSavedJobs.length
  const totalPages = Math.max(1, Math.ceil(totalItems / PAGE_SIZE))
  const paginatedJobs = useMemo(() => {
    const start = (currentPage - 1) * PAGE_SIZE
    return filteredSavedJobs.slice(start, start + PAGE_SIZE)
  }, [filteredSavedJobs, currentPage])

  const hasActiveFilters = searchQuery.trim() !== "" || selectedCat !== "all" || minPayFilter > 0 || sortOrder !== "newest"

  const handleResetFilters = () => {
    setSearchQuery("")
    setSelectedCat("all")
    setMinPayFilter(0)
    setSortOrder("newest")
    setCurrentPage(1)
  }

  return (
    <SeekerShell active="applications" title="Ứng tuyển & Đã lưu" intro="Theo dõi trạng thái hồ sơ và quay lại những tin bạn đã đánh dấu.">
      <div role="tablist" className="mb-6 flex gap-2">
        {([["applied", `Đã ứng tuyển (${apps.length})`], ["saved", `Đã lưu (${allSavedJobs.length})`]] as const).map(([k, l]) => (
          <button
            key={k}
            role="tab"
            aria-selected={tab === k}
            onClick={() => setTab(k)}
            className={`rounded-full px-5 py-2 text-sm font-semibold transition-colors ${
              tab === k ? "bg-navy text-white shadow-sm" : "bg-white text-ink-soft hover:text-brand"
            }`}
          >
            {l}
          </button>
        ))}
      </div>

      {/* TAB 1: ĐÃ ỨNG TUYỂN */}
      {tab === "applied" &&
        (apps.length ? (
          <ul className="space-y-4">
            {apps.map((a) => {
              const j = jobs.find((x) => x.id === a.jobId)
              if (!j) return null
              const active = a.status !== "Đã rút" && a.status !== "Không phù hợp" && a.status !== "Đã nhận"
              return (
                <li key={a.jobId}>
                  <Card className="!p-5">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div>
                        <a href={`#/job/${j.id}`} className="font-display text-lg font-semibold hover:text-brand">
                          {j.title}
                        </a>
                        <p className="text-sm text-ink-soft">
                          {j.company} · {j.district} · {payText(j)}
                        </p>
                      </div>
                      <span className={`rounded-full px-3 py-1 text-xs font-bold ${tone[a.status]}`}>{a.status}</span>
                    </div>
                    <div className="mt-4 flex flex-wrap items-center gap-x-6 gap-y-2 text-sm text-ink-soft">
                      <span>Nộp ngày {a.at}</span>
                      <span>CV: {a.cv}</span>
                      {a.status === "Mời phỏng vấn" && (
                        <span className="font-semibold text-[#8a6a00]">Nhà tuyển dụng đang chờ bạn xác nhận lịch</span>
                      )}
                      {active && (
                        <button onClick={() => setWd(j.id)} className="ml-auto font-semibold text-danger hover:underline">
                          Rút hồ sơ
                        </button>
                      )}
                    </div>
                  </Card>
                </li>
              )
            })}
          </ul>
        ) : (
          <Empty
            title="Bạn chưa ứng tuyển vị trí nào"
            text="Tìm một ca làm khớp lịch và gửi hồ sơ chỉ với vài thao tác."
            href="#/jobs"
            cta="Khám phá việc làm →"
          />
        ))}

      {/* TAB 2: ĐÃ LƯU (SAVED JOBS WITH SEARCH, FILTERS & PAGINATION - SRS MỤC 5.7) */}
      {tab === "saved" && (
        <div>
          {allSavedJobs.length === 0 ? (
            <Empty
              title="Chưa có tin nào được lưu"
              text="Nhấn biểu tượng bookmark “Lưu tin” trên trang việc làm hoặc chi tiết để xem lại sau."
              href="#/jobs"
              cta="Khám phá việc làm ngay →"
            />
          ) : (
            <div className="space-y-5">
              {/* Thanh Tìm kiếm & Lọc nhanh */}
              <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
                <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  {/* Ô tìm kiếm text */}
                  <div className="relative sm:col-span-2 lg:col-span-1">
                    <input
                      type="text"
                      placeholder="Tìm theo tên việc, công ty..."
                      value={searchQuery}
                      onChange={(e) => setSearchQuery(e.target.value)}
                      className="w-full rounded-xl border border-rule py-2 pl-9 pr-8 text-sm text-ink placeholder:text-ink-soft focus:border-brand focus:outline-none"
                    />
                    <span className="pointer-events-none absolute left-3 top-2.5 text-ink-soft">🔍</span>
                    {searchQuery && (
                      <button
                        type="button"
                        onClick={() => setSearchQuery("")}
                        className="absolute right-2.5 top-2.5 text-xs text-ink-soft hover:text-ink"
                        title="Xóa tìm kiếm"
                      >
                        ✕
                      </button>
                    )}
                  </div>

                  {/* Lọc ngành nghề */}
                  <div>
                    <select
                      value={selectedCat}
                      onChange={(e) => setSelectedCat(e.target.value)}
                      className="w-full rounded-xl border border-rule bg-white px-3 py-2 text-sm text-ink focus:border-brand focus:outline-none"
                    >
                      <option value="all">Tất cả ngành nghề</option>
                      {availableCategories.map((c) => (
                        <option key={c} value={c}>
                          {c}
                        </option>
                      ))}
                    </select>
                  </div>

                  {/* Lọc mức lương tối thiểu */}
                  <div>
                    <select
                      value={minPayFilter}
                      onChange={(e) => setMinPayFilter(Number(e.target.value))}
                      className="w-full rounded-xl border border-rule bg-white px-3 py-2 text-sm text-ink focus:border-brand focus:outline-none"
                    >
                      <option value={0}>Mọi mức lương</option>
                      <option value={20000}>Từ 20.000đ/giờ</option>
                      <option value={25000}>Từ 25.000đ/giờ</option>
                      <option value={30000}>Từ 30.000đ/giờ</option>
                      <option value={35000}>Từ 35.000đ/giờ</option>
                    </select>
                  </div>

                  {/* Sắp xếp */}
                  <div>
                    <select
                      value={sortOrder}
                      onChange={(e) => setSortOrder(e.target.value as any)}
                      className="w-full rounded-xl border border-rule bg-white px-3 py-2 text-sm text-ink focus:border-brand focus:outline-none"
                    >
                      <option value="newest">Mới lưu gần đây</option>
                      <option value="salary-desc">Lương: Cao đến thấp</option>
                      <option value="salary-asc">Lương: Thấp đến cao</option>
                      <option value="title">Tên việc (A – Z)</option>
                    </select>
                  </div>
                </div>

                {/* Dòng tóm tắt kết quả lọc */}
                <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-rule/60 pt-3 text-xs text-ink-soft">
                  <div className="flex items-center gap-2">
                    <span>
                      Hiển thị <strong>{paginatedJobs.length}</strong> / <strong>{totalItems}</strong> tin phù hợp
                      {totalItems !== allSavedJobs.length && ` (trong tổng số ${allSavedJobs.length} tin đã lưu)`}
                    </span>
                  </div>
                  {hasActiveFilters && (
                    <button
                      type="button"
                      onClick={handleResetFilters}
                      className="font-semibold text-brand hover:underline"
                    >
                      Đặt lại bộ lọc ✕
                    </button>
                  )}
                </div>
              </div>

              {/* Danh sách tin đã lưu */}
              {totalItems === 0 ? (
                <div className="rounded-2xl border-2 border-dashed border-rule bg-white p-8 text-center">
                  <p className="font-semibold text-ink">Không tìm thấy tin đã lưu phù hợp</p>
                  <p className="mt-1 text-sm text-ink-soft">
                    Hãy thử thay đổi từ khóa tìm kiếm hoặc mức lọc lương/ngành nghề.
                  </p>
                  <button
                    type="button"
                    onClick={handleResetFilters}
                    className="mt-3 inline-block rounded-full bg-snow px-4 py-2 text-xs font-semibold text-brand hover:bg-sky"
                  >
                    Xóa bộ lọc
                  </button>
                </div>
              ) : (
                <ul className="grid gap-4 md:grid-cols-2">
                  {paginatedJobs.map((j) => (
                    <li key={j.id} className="relative flex flex-col justify-between">
                      <JobCard j={j} />
                      <div className="mt-2 flex items-center justify-between px-3">
                        <button
                          type="button"
                          onClick={() => actions.toggleSave(j.id)}
                          className="text-xs font-semibold text-danger hover:underline"
                        >
                          ✕ Bỏ lưu việc này
                        </button>
                        <a
                          href={`#/job/${j.id}`}
                          className="text-xs font-semibold text-brand hover:underline"
                        >
                          Ứng tuyển ngay →
                        </a>
                      </div>
                    </li>
                  ))}
                </ul>
              )}

              {/* Phân trang UI (Pagination Controls) */}
              {totalPages > 1 && (
                <nav
                  aria-label="Phân trang tin đã lưu"
                  className="mt-6 flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4 text-sm"
                >
                  <p className="text-xs text-ink-soft">
                    Trang <strong>{currentPage}</strong> trên <strong>{totalPages}</strong>
                  </p>
                  <div className="flex items-center gap-1.5">
                    <button
                      type="button"
                      disabled={currentPage <= 1}
                      onClick={() => setCurrentPage((p) => Math.max(1, p - 1))}
                      className="rounded-lg border border-rule px-3 py-1.5 text-xs font-semibold text-ink transition-colors hover:bg-mist disabled:cursor-not-allowed disabled:opacity-40"
                    >
                      ← Trước
                    </button>
                    {Array.from({ length: totalPages }, (_, i) => i + 1).map((p) => {
                      const isCurrent = p === currentPage
                      return (
                        <button
                          key={p}
                          type="button"
                          aria-current={isCurrent ? "page" : undefined}
                          onClick={() => setCurrentPage(p)}
                          className={`size-8 rounded-lg text-xs font-bold transition-all ${
                            isCurrent
                              ? "bg-brand text-white shadow-sm"
                              : "border border-rule text-ink hover:bg-mist"
                          }`}
                        >
                          {p}
                        </button>
                      )
                    })}
                    <button
                      type="button"
                      disabled={currentPage >= totalPages}
                      onClick={() => setCurrentPage((p) => Math.min(totalPages, p + 1))}
                      className="rounded-lg border border-rule px-3 py-1.5 text-xs font-semibold text-ink transition-colors hover:bg-mist disabled:cursor-not-allowed disabled:opacity-40"
                    >
                      Sau →
                    </button>
                  </div>
                </nav>
              )}
            </div>
          )}
        </div>
      )}

      {/* Modal Rút hồ sơ */}
      {wd !== null && (
        <Modal title="Rút hồ sơ ứng tuyển" onClose={() => setWd(null)}>
          <p className="text-ink-soft">Nhà tuyển dụng sẽ không còn xem xét hồ sơ của bạn cho vị trí này.</p>
          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={() => setWd(null)}>
              Giữ lại
            </Button>
            <Button
              onClick={() => {
                actions.withdraw(wd)
                setWd(null)
              }}
            >
              Xác nhận rút
            </Button>
          </div>
        </Modal>
      )}
    </SeekerShell>
  )
}
