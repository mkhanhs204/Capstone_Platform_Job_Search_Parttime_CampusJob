import { useEffect, useMemo, useState } from "react"
import { JobCard } from "../../components/JobCard"
import { Card, Empty, Modal, SeekerShell } from "../../components/seeker"
import { Button } from "../../components/ui"
import { jobs, payText, type Job } from "../../data"
import { actions, useStore, type AppStatus } from "../../store"
import { applicationsApi, getErrorMessage, type ApplicationDto } from "../../api"

const legacyTone: Record<AppStatus, string> = {
  "Đã gửi": "bg-sky text-brand",
  "Đã xem hồ sơ": "bg-lilac text-[#5b34c9]",
  "Mời phỏng vấn": "bg-amber-100 text-amber-800 border border-amber-300",
  "Đã nhận": "bg-mint text-[#12793a]",
  "Không phù hợp": "bg-pink text-[#b4235a]",
  "Đã rút": "bg-mist text-ink-soft",
}

function getStatusBadge(status: string) {
  const norm = status.toUpperCase()
  if (norm.includes("OFFER")) {
    return { label: "Mời nhận việc (12h)", cls: "bg-amber-100 text-amber-800 border border-amber-300 font-bold" }
  }
  if (norm.includes("CONFIRM")) {
    return { label: "Đã xác nhận nhận ca", cls: "bg-emerald-100 text-emerald-800 border border-emerald-300 font-bold" }
  }
  if (norm.includes("COMPLETE")) {
    return { label: "Đã hoàn thành ca", cls: "bg-blue-100 text-blue-800 border border-blue-300 font-bold" }
  }
  if (norm.includes("REJECT") || norm.includes("KHÔNG PHÙ HỢP")) {
    return { label: "Không phù hợp", cls: "bg-rose-100 text-rose-700 border border-rose-200" }
  }
  if (norm.includes("NOSHOW") || norm.includes("VẮNG")) {
    return { label: "Vắng mặt không phép", cls: "bg-red-200 text-red-900 border border-red-300 font-extrabold" }
  }
  if (norm.includes("WITHDRAW") || norm.includes("RÚT")) {
    return { label: "Đã rút hồ sơ", cls: "bg-mist text-ink-soft" }
  }
  return { label: "Đang chờ duyệt", cls: "bg-sky text-brand border border-sky-200" }
}

const PAGE_SIZE = 6

export default function Applications({ initialTab }: { initialTab: "applied" | "saved" }) {
  const { user, apps, saved, savedItems } = useStore()
  const [tab, setTab] = useState(initialTab)
  const [wd, setWd] = useState<{ id: number; isServer: boolean } | null>(null)

  // Real backend applications
  const [serverApps, setServerApps] = useState<ApplicationDto[]>([])
  const [loadingApps, setLoadingApps] = useState(false)
  const [actionLoadingId, setActionLoadingId] = useState<number | null>(null)
  const [toastMsg, setToastMsg] = useState<string | null>(null)

  // Search & Filter state for Saved Jobs (SRS Mục 5.7)
  const [searchQuery, setSearchQuery] = useState("")
  const [selectedCat, setSelectedCat] = useState("all")
  const [minPayFilter, setMinPayFilter] = useState(0)
  const [sortOrder, setSortOrder] = useState<"newest" | "salary-desc" | "salary-asc" | "title">("newest")
  const [currentPage, setCurrentPage] = useState(1)

  const loadServerApplications = () => {
    if (!user?.id) return
    setLoadingApps(true)
    applicationsApi
      .getMyApplications(user.id)
      .then((data) => setServerApps(data))
      .catch((err) => console.warn("Could not load backend applications:", err))
      .finally(() => setLoadingApps(false))
  }

  useEffect(() => {
    actions.fetchSavedJobs()
  }, [])

  useEffect(() => {
    if (tab === "applied") {
      loadServerApplications()
    }
  }, [tab, user?.id])

  const showToast = (msg: string) => {
    setToastMsg(msg)
    setTimeout(() => setToastMsg(null), 3500)
  }

  const handleAcceptOffer = async (appId: number) => {
    setActionLoadingId(appId)
    try {
      await applicationsApi.acceptOffer(appId)
      showToast("✓ Đã đồng ý nhận việc thành công! Ca làm đã được xác nhận vào lịch của bạn.")
      loadServerApplications()
    } catch (err) {
      alert(getErrorMessage(err))
    } finally {
      setActionLoadingId(null)
    }
  }

  const handleRejectOffer = async (appId: number) => {
    if (!window.confirm("Bạn có chắc chắn muốn từ chối lời mời làm việc này không?")) return
    setActionLoadingId(appId)
    try {
      await applicationsApi.rejectOffer(appId)
      showToast("Đã từ chối lời mời làm việc.")
      loadServerApplications()
    } catch (err) {
      alert(getErrorMessage(err))
    } finally {
      setActionLoadingId(null)
    }
  }

  const handleConfirmWithdraw = async () => {
    if (!wd) return
    if (wd.isServer && user?.id) {
      try {
        await applicationsApi.withdraw(wd.id, user.id)
        showToast("Đã rút hồ sơ ứng tuyển thành công.")
        loadServerApplications()
      } catch (err) {
        alert(getErrorMessage(err))
      }
    } else {
      actions.withdraw(wd.id)
      showToast("Đã rút hồ sơ ứng tuyển.")
    }
    setWd(null)
  }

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

    if (selectedCat !== "all") {
      list = list.filter((j) => j.cat === selectedCat)
    }

    if (minPayFilter > 0) {
      list = list.filter((j) => (j.maxPay || j.minPay) >= minPayFilter)
    }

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
      return b.id - a.id
    })

    return list
  }, [allSavedJobs, searchQuery, selectedCat, minPayFilter, sortOrder])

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

  const appliedCount = serverApps.length > 0 ? serverApps.length : apps.length

  return (
    <SeekerShell active="applications" title="Ứng tuyển & Đã lưu" intro="Theo dõi trạng thái hồ sơ và quay lại những tin bạn đã đánh dấu.">
      {/* Toast thông báo */}
      {toastMsg && (
        <div className="mb-4 rounded-2xl bg-emerald-600 px-4 py-3 text-sm font-semibold text-white shadow-lg flex items-center justify-between">
          <span>{toastMsg}</span>
          <button onClick={() => setToastMsg(null)} className="text-white/80 hover:text-white">✕</button>
        </div>
      )}

      <div role="tablist" className="mb-6 flex gap-2">
        {([["applied", `Đã ứng tuyển (${appliedCount})`], ["saved", `Đã lưu (${allSavedJobs.length})`]] as const).map(([k, l]) => (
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
      {tab === "applied" && (
        <div>
          {loadingApps ? (
            <div className="space-y-4">
              {[1, 2, 3].map((i) => (
                <div key={i} className="h-32 animate-pulse rounded-2xl border border-rule bg-white p-5" />
              ))}
            </div>
          ) : serverApps.length > 0 ? (
            <ul className="space-y-4">
              {serverApps.map((a) => {
                const badge = getStatusBadge(a.status)
                const isOffered = a.status.toUpperCase() === "OFFERED"
                const isPending = a.status.toUpperCase() === "PENDING"
                const isLoadingAction = actionLoadingId === a.id

                return (
                  <li key={a.id}>
                    <Card className={`!p-5 transition-all ${isOffered ? "border-2 border-amber-400 bg-amber-50/30 shadow-md" : ""}`}>
                      <div className="flex flex-wrap items-start justify-between gap-3">
                        <div>
                          <a
                            href={a.jobId ? `#/job/${a.jobId}` : undefined}
                            className="font-display text-lg font-semibold hover:text-brand text-navy"
                          >
                            {a.jobTitle || `Công việc #${a.jobId}`}
                          </a>
                          <p className="mt-0.5 text-sm text-ink-soft">
                            {a.companyName ? <span className="font-medium text-ink">{a.companyName} · </span> : null}
                            Lương: <strong className="text-brand">{Number(a.salaryPerHour).toLocaleString("vi-VN")}đ/giờ</strong>
                          </p>
                        </div>
                        <span className={`rounded-full px-3 py-1 text-xs ${badge.cls}`}>{badge.label}</span>
                      </div>

                      {/* Thông tin ca làm việc đã ứng tuyển */}
                      <div className="mt-3 flex flex-wrap items-center gap-x-5 gap-y-2 rounded-xl bg-snow px-3.5 py-2 text-xs font-medium text-ink">
                        <span>
                          📅 Ca làm: {new Date(a.workDate).toLocaleDateString("vi-VN", { weekday: "short", day: "2-digit", month: "2-digit", year: "numeric" })}
                        </span>
                        <span className="font-mono">
                          ⏰ {a.startTime.slice(0, 5)} - {a.endTime.slice(0, 5)}
                        </span>
                        <span className="text-ink-soft">
                          Nộp ngày {new Date(a.createdAtUtc).toLocaleDateString("vi-VN")}
                        </span>
                      </div>

                      {/* BANNER ĐẶC BIỆT KHI CÓ OFFER 12H */}
                      {isOffered && (
                        <div className="mt-4 rounded-xl border border-amber-300 bg-amber-50 p-4">
                          <div className="flex flex-wrap items-center justify-between gap-3">
                            <div>
                              <p className="font-semibold text-amber-900 flex items-center gap-2">
                                <span>🎉</span> Chúc mừng! Nhà tuyển dụng đã gửi lời mời nhận việc cho ca này.
                              </p>
                              <p className="mt-1 text-xs text-amber-800">
                                Vui lòng phản hồi trong vòng 12 giờ. Sau thời hạn này, lời mời sẽ tự động hết hạn và vị trí được chuyển cho ứng viên khác.
                                {a.offerExpiresAtUtc && (
                                  <span className="block mt-0.5 font-mono font-semibold">
                                    Hạn chót: {new Date(a.offerExpiresAtUtc).toLocaleString("vi-VN")}
                                  </span>
                                )}
                              </p>
                            </div>

                            <div className="flex items-center gap-2">
                              <Button
                                variant="primary"
                                onClick={() => handleAcceptOffer(a.id)}
                                disabled={isLoadingAction}
                                className="!bg-emerald-600 hover:!bg-emerald-700 !text-white text-xs px-4 py-2"
                              >
                                {isLoadingAction ? "Đang xử lý..." : "✓ Đồng ý nhận việc"}
                              </Button>
                              <Button
                                variant="ghost"
                                onClick={() => handleRejectOffer(a.id)}
                                disabled={isLoadingAction}
                                className="!border !border-rose-300 !text-rose-600 hover:!bg-rose-50 text-xs px-3 py-2"
                              >
                                Từ chối
                              </Button>
                            </div>
                          </div>
                        </div>
                      )}

                      {/* Nút rút hồ sơ cho trạng thái PENDING */}
                      {isPending && (
                        <div className="mt-3 flex justify-end">
                          <button
                            onClick={() => setWd({ id: a.id, isServer: true })}
                            className="text-xs font-semibold text-danger hover:underline"
                          >
                            Rút hồ sơ ứng tuyển
                          </button>
                        </div>
                      )}
                    </Card>
                  </li>
                )
              })}
            </ul>
          ) : apps.length > 0 ? (
            /* Fallback danh sách từ Mock Store nếu chưa có dữ liệu backend */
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
                        <span className={`rounded-full px-3 py-1 text-xs font-bold ${legacyTone[a.status] || "bg-sky text-brand"}`}>
                          {a.status}
                        </span>
                      </div>
                      <div className="mt-4 flex flex-wrap items-center gap-x-6 gap-y-2 text-sm text-ink-soft">
                        <span>Nộp ngày {a.at}</span>
                        <span>CV: {a.cv}</span>
                        {a.status === "Mời phỏng vấn" && (
                          <span className="font-semibold text-[#8a6a00]">Nhà tuyển dụng đang chờ bạn xác nhận lịch</span>
                        )}
                        {active && (
                          <button
                            onClick={() => setWd({ id: j.id, isServer: false })}
                            className="ml-auto font-semibold text-danger hover:underline"
                          >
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
          )}
        </div>
      )}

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
                    {hasActiveFilters && (
                      <button
                        type="button"
                        onClick={handleResetFilters}
                        className="font-semibold text-brand hover:underline"
                      >
                        Đặt lại bộ lọc
                      </button>
                    )}
                  </div>
                  <div>
                    Trang {currentPage} / {totalPages}
                  </div>
                </div>
              </div>

              {/* Lưới thẻ công việc */}
              <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
                {paginatedJobs.map((j) => (
                  <JobCard key={j.id} j={j} />
                ))}
              </div>

              {/* Phân trang */}
              {totalPages > 1 && (
                <nav aria-label="Phân trang tin đã lưu" className="flex items-center justify-between gap-2 border-t border-rule pt-4">
                  <p className="text-xs text-ink-soft">
                    Đang xem {(currentPage - 1) * PAGE_SIZE + 1} – {Math.min(currentPage * PAGE_SIZE, totalItems)} trên {totalItems} tin
                  </p>
                  <div className="flex items-center gap-1">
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
          <p className="text-ink-soft">Nhà tuyển dụng sẽ không còn xem xét hồ sơ của bạn cho ca làm việc này.</p>
          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={() => setWd(null)}>
              Giữ lại
            </Button>
            <Button onClick={handleConfirmWithdraw}>
              Xác nhận rút
            </Button>
          </div>
        </Modal>
      )}
    </SeekerShell>
  )
}
