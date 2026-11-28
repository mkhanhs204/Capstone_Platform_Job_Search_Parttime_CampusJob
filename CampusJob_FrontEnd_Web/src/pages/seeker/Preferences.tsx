import { useCallback, useEffect, useMemo, useState } from "react"
import { Card, Chip, SeekerShell, Toggle } from "../../components/seeker"
import { ConfirmDialog } from "../../components/ConfirmDialog"
import { useUnsavedChangesGuard } from "../../utils/useUnsavedChangesGuard"
import { actions, useStore } from "../../store"
import {
  getErrorMessage,
  jobSeekersApi,
  jobsApi,
  type CategoryOptionDto,
  type UpdateJobSeekerPreferencesCommand,
} from "../../api"
import { FRONTEND_DAYS, HOURLY_SLOTS, normalizeBusyKeys } from "../../api/scheduleMapper"

export default function Preferences() {
  const { user, busy: rawBusy } = useStore()
  const userId = user?.id

  // API State
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const [confirmResetOpen, setConfirmResetOpen] = useState(false)
  const [initialSnapshot, setInitialSnapshot] = useState<string | null>(null)
  const [feedback, setFeedback] = useState<{ type: "success" | "error"; text: string } | null>(null)
  const [apiMatchCount, setApiMatchCount] = useState<number | null>(null)

  // Form Fields
  const [availableCategories, setAvailableCategories] = useState<CategoryOptionDto[]>([])
  const [selectedCategoryIds, setSelectedCategoryIds] = useState<number[]>([])
  const [hasMinSalary, setHasMinSalary] = useState<boolean>(true)
  const [minSalary, setMinSalary] = useState<number>(25000)
  const [maxDistanceKm, setMaxDistanceKm] = useState<number>(10)
  const [weightDistance, setWeightDistance] = useState<number>(1.0)
  const [weightSalary, setWeightSalary] = useState<number>(1.0)
  const [weightCategory, setWeightCategory] = useState<number>(1.0)
  const [weightSchedule, setWeightSchedule] = useState<number>(1.5)
  const [alertEnabled, setAlertEnabled] = useState<boolean>(false)
  const [alertThreshold, setAlertThreshold] = useState<number>(80)
  const [currentAddress, setCurrentAddress] = useState<string | null>(null)

  // Tính tổng số giờ nhận việc trong tuần từ Lịch cá nhân
  const availableHoursCount = useMemo(() => {
    const busySet = new Set(normalizeBusyKeys(rawBusy))
    const totalSlots = FRONTEND_DAYS.length * HOURLY_SLOTS.length // 112
    let busyCount = 0
    for (const d of FRONTEND_DAYS) {
      for (const s of HOURLY_SLOTS) {
        if (busySet.has(`${d}-${s.timeStr}`)) busyCount++
      }
    }
    return totalSlots - busyCount
  }, [rawBusy])

  // 1. Fetch preferences, schedule & matching jobs from Backend API on mount
  const loadPreferencesData = useCallback(() => {
    let isMounted = true
    setLoading(true)
    setLoadError(null)

    actions.fetchSchedule()

    const savedScheduleWeight = userId
      ? localStorage.getItem(`cjs_weight_schedule_${userId}`)
      : null

    actions
      .fetchPreferences()
      .then((data) => {
        if (!isMounted) return
        if (!data) throw new Error("Không thể tải tiêu chí tìm việc từ máy chủ.")
        setAvailableCategories(data.availableCategories || [])
        setSelectedCategoryIds(data.preferredCategories.map((c) => c.categoryId))

        if (data.expectedSalaryMin != null && data.expectedSalaryMin > 0) {
          setHasMinSalary(true)
          setMinSalary(Number(data.expectedSalaryMin))
        } else {
          setHasMinSalary(false)
          setMinSalary(25000)
        }

        setMaxDistanceKm(Number(data.maxDistanceKm) || 10)
        setWeightDistance(Number(data.weightDistance ?? 1.0))
        setWeightSalary(Number(data.weightSalary ?? 1.0))
        setWeightCategory(Number(data.weightCategory ?? 1.0))
        if (data.weightSchedule != null) {
          setWeightSchedule(Number(data.weightSchedule))
        } else if (savedScheduleWeight !== null && !isNaN(Number(savedScheduleWeight))) {
          setWeightSchedule(Number(savedScheduleWeight))
        }
        setAlertEnabled(Boolean(data.highMatchAlertEnabled ?? false))
        const rawThreshold = Number(data.highMatchAlertThreshold ?? 80)
        const clampedThreshold = Number.isFinite(rawThreshold) ? Math.min(95, Math.max(50, Math.round(rawThreshold))) : 80
        setAlertThreshold(clampedThreshold)
        const loadedHasSalary = data.expectedSalaryMin != null && data.expectedSalaryMin > 0
        const loadedMinSal = loadedHasSalary ? Number(data.expectedSalaryMin) : 25000
        const loadedMaxDist = Number(data.maxDistanceKm) || 10
        const loadedWd = Number(data.weightDistance ?? 1.0)
        const loadedWs = Number(data.weightSalary ?? 1.0)
        const loadedWc = Number(data.weightCategory ?? 1.0)
        const loadedWsch =
          data.weightSchedule != null
            ? Number(data.weightSchedule)
            : savedScheduleWeight !== null && !isNaN(Number(savedScheduleWeight))
              ? Number(savedScheduleWeight)
              : 1.5
        const loadedCats = data.preferredCategories.map((c) => c.categoryId).sort((a, b) => a - b)
        setInitialSnapshot(
          JSON.stringify({
            selectedCategoryIds: loadedCats,
            hasMinSalary: loadedHasSalary,
            minSalary: loadedMinSal,
            maxDistanceKm: loadedMaxDist,
            weightDistance: loadedWd,
            weightSalary: loadedWs,
            weightCategory: loadedWc,
            weightSchedule: loadedWsch,
            alertEnabled: Boolean(data.highMatchAlertEnabled ?? false),
            alertThreshold: clampedThreshold,
          })
        )
      })
      .catch(() => {
        if (!isMounted) return
        setAvailableCategories([])
        setLoadError("Không thể tải danh mục và tiêu chí tìm việc từ máy chủ. Vui lòng thử lại.")
      })
      .finally(() => {
        if (isMounted) setLoading(false)
      })

    jobsApi
      .getMatchingJobs(50)
      .then((list) => {
        if (isMounted && Array.isArray(list)) {
          setApiMatchCount(list.length)
        }
      })
      .catch(() => {
        if (isMounted) setApiMatchCount(null)
      })

    jobSeekersApi
      .getMyProfile()
      .then((ws) => {
        if (isMounted && ws?.address) {
          setCurrentAddress(ws.address)
        }
      })
      .catch(() => {})

    return () => {
      isMounted = false
    }
  }, [userId])

  useEffect(() => {
    return loadPreferencesData()
  }, [loadPreferencesData])

  // Tính toán tỷ lệ phần trăm của cả 4 trọng số (Khoảng cách, Lương, Ngành nghề, Khớp lịch)
  const totalWeight = useMemo(() => {
    return Number((weightDistance + weightSalary + weightCategory + weightSchedule).toFixed(2))
  }, [weightDistance, weightSalary, weightCategory, weightSchedule])

  const weightRatios = useMemo(() => {
    if (totalWeight <= 0) return { dist: 0, sal: 0, cat: 0, sched: 0 }
    const raw = [
      { key: "dist" as const, val: weightDistance },
      { key: "sal" as const, val: weightSalary },
      { key: "cat" as const, val: weightCategory },
      { key: "sched" as const, val: weightSchedule },
    ]
    const rounded: Record<"dist" | "sal" | "cat" | "sched", number> = {
      dist: weightDistance > 0 ? Math.round((weightDistance / totalWeight) * 100) : 0,
      sal: weightSalary > 0 ? Math.round((weightSalary / totalWeight) * 100) : 0,
      cat: weightCategory > 0 ? Math.round((weightCategory / totalWeight) * 100) : 0,
      sched: weightSchedule > 0 ? Math.round((weightSchedule / totalWeight) * 100) : 0,
    }
    const sum = rounded.dist + rounded.sal + rounded.cat + rounded.sched
    const diff = 100 - sum
    if (diff !== 0) {
      // Chỉ bù phần dư làm tròn vào trọng số khác 0 lớn nhất -> trọng số = 0 luôn hiển thị 0%
      const nonZero = raw.filter((r) => r.val > 0).sort((a, b) => b.val - a.val)
      if (nonZero.length > 0) {
        rounded[nonZero[0].key] = Math.max(0, rounded[nonZero[0].key] + diff)
      }
    }
    return rounded
  }, [weightDistance, weightSalary, weightCategory, weightSchedule, totalWeight])

  // Xác định yếu tố ưu tiên hàng đầu trong 4 yếu tố
  const topPriorityLabel = useMemo(() => {
    const items = [
      { val: weightSchedule, label: "⏰ Khớp khung giờ nhận việc" },
      { val: weightDistance, label: "📍 Gần vị trí di chuyển" },
      { val: weightSalary, label: "💰 Thu nhập cao" },
      { val: weightCategory, label: "🏷️ Đúng chuyên môn ngành nghề" },
    ]
    items.sort((a, b) => b.val - a.val)
    return items[0].label
  }, [weightDistance, weightSalary, weightCategory, weightSchedule])

  // Toggle Category selection
  const handleToggleCategory = (catId: number) => {
    setSelectedCategoryIds((prev) =>
      prev.includes(catId) ? prev.filter((id) => id !== catId) : [...prev, catId]
    )
  }

  const currentSnapshot = useMemo(
    () =>
      JSON.stringify({
        selectedCategoryIds: [...selectedCategoryIds].sort((a, b) => a - b),
        hasMinSalary,
        minSalary,
        maxDistanceKm,
        weightDistance,
        weightSalary,
        weightCategory,
        weightSchedule,
        alertEnabled,
        alertThreshold,
      }),
    [
      selectedCategoryIds,
      hasMinSalary,
      minSalary,
      maxDistanceKm,
      weightDistance,
      weightSalary,
      weightCategory,
      weightSchedule,
      alertEnabled,
      alertThreshold,
    ]
  )

  const isDirty = Boolean(!loading && !saving && initialSnapshot && currentSnapshot !== initialSnapshot)
  useUnsavedChangesGuard(isDirty)

  // Khôi phục mặc định khớp Backend (GetMyPreferencesHandler: 10km, ExpectedSalaryMin=null, 4 trọng số=1.0, không chọn ngành, alert=false/80%)
  const handleResetDefaults = () => {
    setConfirmResetOpen(true)
  }

  const executeResetDefaults = () => {
    setConfirmResetOpen(false)
    setMaxDistanceKm(10)
    setHasMinSalary(false)
    setMinSalary(25000)
    setSelectedCategoryIds([])
    setWeightDistance(1.0)
    setWeightSalary(1.0)
    setWeightCategory(1.0)
    setWeightSchedule(1.0)
    setAlertEnabled(false)
    setAlertThreshold(80)
    setFeedback({ type: "success", text: "Đã đặt lại các thông số về mặc định (chưa lưu)." })
  }

  // Submit Save
  const handleSave = async (e?: React.FormEvent) => {
    if (e) e.preventDefault()
    if (totalWeight <= 0) {
      setFeedback({
        type: "error",
        text: "Tổng của 4 trọng số phải lớn hơn 0 để thuật toán có thể tính điểm gợi ý.",
      })
      return
    }

    setSaving(true)
    setFeedback(null)

    if (userId) {
      localStorage.setItem(`cjs_weight_schedule_${userId}`, String(weightSchedule))
    }

    const command: UpdateJobSeekerPreferencesCommand = {
      expectedSalaryMin: hasMinSalary ? minSalary : null,
      maxDistanceKm,
      weightDistance,
      weightSalary,
      weightCategory,
      weightSchedule,
      highMatchAlertEnabled: alertEnabled,
      highMatchAlertThreshold: alertThreshold,
      preferredCategoryIds: selectedCategoryIds,
    }

    try {
      const res = await actions.updatePreferences(command)
      if (!res || !actions.isCurrentUser(userId)) return
      setInitialSnapshot(currentSnapshot)
      actions.prefs({ alert: alertEnabled })
      setFeedback({ type: "success", text: "Đã lưu cài đặt tiêu chí tìm việc thành công!" })
      jobsApi
        .getMatchingJobs(50)
        .then((list) => {
          if (Array.isArray(list)) setApiMatchCount(list.length)
        })
        .catch(() => {})
    } catch (err: any) {
      if (!actions.isCurrentUser(userId)) return
      console.error("Lỗi khi lưu preferences:", err)
      setFeedback({ type: "error", text: getErrorMessage(err) })
    } finally {
      setSaving(false)
      setTimeout(() => {
        setFeedback((prev) => (prev?.type === "success" ? null : prev))
      }, 4000)
    }
  }

  // Tên các ngành nghề đã chọn
  const selectedCategoryNames = useMemo(() => {
    return availableCategories
      .filter((c) => selectedCategoryIds.includes(c.categoryId))
      .map((c) => c.name)
  }, [availableCategories, selectedCategoryIds])

  // Đếm số việc phù hợp thực tế từ API (không dùng mock src/data khi API trả 0 việc)
  const matchingJobsCount = apiMatchCount ?? 0

  const searchParams = new URLSearchParams()
  if (selectedCategoryNames[0]) searchParams.set("cat", selectedCategoryNames[0])

  return (
    <SeekerShell
      active="preferences"
      title="Tiêu chí tìm việc"
      intro="Tùy chỉnh mong muốn về mức lương, khoảng cách di chuyển, khung giờ nhận việc và mức độ ưu tiên để AI gợi ý các ca làm phù hợp nhất."
      action={
        <button
          type="button"
          onClick={handleResetDefaults}
          disabled={loading || saving}
          className="text-xs font-semibold text-ink-soft hover:text-brand hover:underline cursor-pointer"
        >
          Khôi phục mặc định
        </button>
      }
    >
      <form onSubmit={handleSave} className="grid gap-6 xl:grid-cols-[1fr_296px]">
        <div className="space-y-6">
          {/* Banner thông báo */}
          {feedback && (
            <div
              className={`rounded-2xl p-4 text-sm font-medium flex items-center justify-between transition-all ${
                feedback.type === "success"
                  ? "bg-mint/30 text-[#12793a] border border-mint"
                  : "bg-red-50 text-red-700 border border-red-200"
              }`}
            >
              <span>{feedback.text}</span>
              <button
                type="button"
                onClick={() => setFeedback(null)}
                className="text-xs opacity-70 hover:opacity-100 font-bold ml-2"
              >
                ✕
              </button>
            </div>
          )}

          {/* 1. Ngành nghề quan tâm */}
          <Card
            title="Ngành nghề quan tâm"
            aside={
              <span className="text-xs text-ink-soft">
                Đã chọn: <strong className="text-brand">{selectedCategoryIds.length}</strong> ngành
              </span>
            }
          >
            <p className="mb-3 text-xs text-ink-soft">
              Chọn các ngành nghề bạn muốn nhận gợi ý việc làm (chọn nhiều).
            </p>
            {loading ? (
              <div className="flex flex-wrap gap-2">
                {[1, 2, 3, 4, 5, 6].map((i) => (
                  <div key={i} className="h-9 w-24 rounded-full bg-mist animate-pulse" />
                ))}
              </div>
            ) : loadError ? (
              <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-rose-200 bg-rose-50 px-3.5 py-2.5 text-xs font-medium text-rose-700">
                <span>{loadError}</span>
                <button
                  type="button"
                  onClick={() => loadPreferencesData()}
                  className="rounded-lg bg-rose-600 px-3 py-1 font-bold text-white hover:bg-rose-700 transition cursor-pointer"
                >
                  Thử lại
                </button>
              </div>
            ) : availableCategories.length === 0 ? (
              <p className="text-xs text-ink-soft">Hiện chưa có danh mục ngành nghề nào từ máy chủ.</p>
            ) : (
              <div className="flex flex-wrap gap-2">
                {availableCategories.map((c) => {
                  const isSelected = selectedCategoryIds.includes(c.categoryId)
                  return (
                    <Chip
                      key={c.categoryId}
                      on={isSelected}
                      onClick={() => handleToggleCategory(c.categoryId)}
                    >
                      {c.name}
                    </Chip>
                  )
                })}
              </div>
            )}
          </Card>

          {/* 2. Tiêu chí Lương & Bán kính di chuyển */}
          <Card title="Mức lương & Khoảng cách di chuyển">
            <div className="space-y-6">
              {/* Lương tối thiểu */}
              <div>
                <div className="flex items-center justify-between">
                  <label className="text-sm font-semibold text-navy flex items-center gap-2 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={hasMinSalary}
                      onChange={(e) => setHasMinSalary(e.target.checked)}
                      className="size-4 accent-[var(--color-brand)] rounded"
                    />
                    Yêu cầu mức lương tối thiểu
                  </label>
                  {hasMinSalary && (
                    <span className="font-display font-bold text-brand">
                      {minSalary.toLocaleString("vi-VN")} VNĐ/giờ
                    </span>
                  )}
                </div>

                {hasMinSalary && (
                  <div className="mt-3">
                    <input
                      type="range"
                      min={20000}
                      max={100000}
                      step={5000}
                      value={minSalary}
                      onChange={(e) => setMinSalary(Number(e.target.value))}
                      className="w-full accent-[var(--color-brand)]"
                    />
                    <div className="flex justify-between text-[11px] text-ink-soft mt-1">
                      <span>20.000đ/h</span>
                      <span>50.000đ/h</span>
                      <span>100.000đ/h</span>
                    </div>
                  </div>
                )}
              </div>

              <div className="border-t border-rule pt-5">
                {/* Bán kính di chuyển */}
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div>
                    <p className="text-sm font-semibold text-navy">Bán kính di chuyển tối đa</p>
                    <p className="mt-0.5 text-xs text-ink-soft">
                      📍 Tâm điểm:{" "}
                      <strong className="text-ink">
                        {currentAddress || "Chưa thiết lập địa chỉ nơi ở"}
                      </strong>{" "}
                      ·{" "}
                      <a href="#/account" className="font-semibold text-brand hover:underline">
                        Đổi vị trí ↗
                      </a>
                    </p>
                  </div>
                  <span className="font-display font-bold text-brand">{maxDistanceKm} km</span>
                </div>

                <div className="mt-3">
                  <input
                    type="range"
                    min={1}
                    max={50}
                    step={1}
                    value={maxDistanceKm}
                    onChange={(e) => setMaxDistanceKm(Number(e.target.value))}
                    className="w-full accent-[var(--color-brand)]"
                  />
                  <div className="flex justify-between text-[11px] text-ink-soft mt-1">
                    <span>1 km</span>
                    <span>15 km</span>
                    <span>30 km</span>
                    <span>50 km</span>
                  </div>
                </div>
              </div>
            </div>
          </Card>

          {/* 3. Trọng số thuật toán Matching Score (2x2 Grid) */}
          <Card
            title="Trọng số ưu tiên gợi ý việc làm"
            aside={
              <span
                className={`text-xs font-semibold px-2.5 py-1 rounded-full ${
                  totalWeight > 0 ? "bg-brand/10 text-brand" : "bg-red-100 text-red-600"
                }`}
              >
                Tổng trọng số: {totalWeight}
              </span>
            }
          >
            {/* Thanh tỷ lệ trực quan 4 yếu tố */}
            {totalWeight > 0 ? (
              <div className="mb-5 space-y-2">
                <div className="flex h-3 w-full overflow-hidden rounded-full bg-mist">
                  <div
                    style={{ width: `${weightRatios.sched}%` }}
                    className="bg-amber-500 transition-all duration-300"
                    title={`Khớp khung giờ: ${weightRatios.sched}%`}
                  />
                  <div
                    style={{ width: `${weightRatios.dist}%` }}
                    className="bg-brand transition-all duration-300"
                    title={`Khoảng cách: ${weightRatios.dist}%`}
                  />
                  <div
                    style={{ width: `${weightRatios.sal}%` }}
                    className="bg-[#12793a] transition-all duration-300"
                    title={`Mức lương: ${weightRatios.sal}%`}
                  />
                  <div
                    style={{ width: `${weightRatios.cat}%` }}
                    className="bg-[#5b34c9] transition-all duration-300"
                    title={`Ngành nghề: ${weightRatios.cat}%`}
                  />
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] text-ink-soft">
                  <span className="flex items-center gap-1">
                    <span className="size-2 rounded-full bg-amber-500" />
                    Khớp lịch: <strong className="text-navy">{weightRatios.sched}%</strong>
                  </span>
                  <span className="flex items-center gap-1">
                    <span className="size-2 rounded-full bg-brand" />
                    Khoảng cách: <strong className="text-navy">{weightRatios.dist}%</strong>
                  </span>
                  <span className="flex items-center gap-1">
                    <span className="size-2 rounded-full bg-[#12793a]" />
                    Lương thưởng: <strong className="text-navy">{weightRatios.sal}%</strong>
                  </span>
                  <span className="flex items-center gap-1">
                    <span className="size-2 rounded-full bg-[#5b34c9]" />
                    Ngành nghề: <strong className="text-navy">{weightRatios.cat}%</strong>
                  </span>
                </div>
              </div>
            ) : (
              <p className="mb-4 text-xs font-bold text-red-600">
                ⚠️ Tổng các trọng số phải lớn hơn 0 để hệ thống có thể tính điểm gợi ý.
              </p>
            )}

            <div className="grid gap-3.5 sm:grid-cols-2">
              {/* Trọng số 1: Khớp khung giờ nhận việc */}
              <div className="rounded-2xl border border-amber-200/80 bg-amber-50/35 p-3.5">
                <div className="flex items-center justify-between gap-2 text-sm">
                  <span className="font-semibold text-navy">⏰ Khớp khung giờ</span>
                  <span className="font-bold text-amber-700">{weightSchedule.toFixed(1)}</span>
                </div>
                <input
                  type="range"
                  min={0.0}
                  max={3.0}
                  step={0.1}
                  value={weightSchedule}
                  onChange={(e) => setWeightSchedule(Number(e.target.value))}
                  className="mt-2 w-full accent-amber-500"
                />
                <div className="mt-1 flex items-center justify-between text-[11px] text-ink-soft">
                  <span>Đang bật {availableHoursCount}h/tuần</span>
                  <a href="#/schedule" className="font-semibold text-amber-800 hover:underline">
                    Chỉnh lịch →
                  </a>
                </div>
              </div>

              {/* Trọng số 2: Khoảng cách */}
              <div className="rounded-2xl border border-rule bg-snow/50 p-3.5">
                <div className="flex items-center justify-between text-sm">
                  <span className="font-semibold text-navy">📍 Gần vị trí của tôi</span>
                  <span className="font-bold text-brand">{weightDistance.toFixed(1)}</span>
                </div>
                <input
                  type="range"
                  min={0.0}
                  max={3.0}
                  step={0.1}
                  value={weightDistance}
                  onChange={(e) => setWeightDistance(Number(e.target.value))}
                  className="mt-2 w-full accent-[var(--color-brand)]"
                />
                <p className="mt-1 text-[11px] text-ink-soft">Trong bán kính {maxDistanceKm} km</p>
              </div>

              {/* Trọng số 3: Mức lương */}
              <div className="rounded-2xl border border-rule bg-snow/50 p-3.5">
                <div className="flex items-center justify-between text-sm">
                  <span className="font-semibold text-navy">💰 Mức lương cao</span>
                  <span className="font-bold text-[#12793a]">{weightSalary.toFixed(1)}</span>
                </div>
                <input
                  type="range"
                  min={0.0}
                  max={3.0}
                  step={0.1}
                  value={weightSalary}
                  onChange={(e) => setWeightSalary(Number(e.target.value))}
                  className="mt-2 w-full accent-[#12793a]"
                />
                <p className="mt-1 text-[11px] text-ink-soft">
                  {hasMinSalary ? `Từ ${minSalary.toLocaleString("vi-VN")} VNĐ/giờ` : "Mọi mức lương"}
                </p>
              </div>

              {/* Trọng số 4: Ngành nghề */}
              <div className="rounded-2xl border border-rule bg-snow/50 p-3.5">
                <div className="flex items-center justify-between text-sm">
                  <span className="font-semibold text-navy">🏷️ Đúng ngành nghề</span>
                  <span className="font-bold text-[#5b34c9]">{weightCategory.toFixed(1)}</span>
                </div>
                <input
                  type="range"
                  min={0.0}
                  max={3.0}
                  step={0.1}
                  value={weightCategory}
                  onChange={(e) => setWeightCategory(Number(e.target.value))}
                  className="mt-2 w-full accent-[#5b34c9]"
                />
                <p className="mt-1 text-[11px] text-ink-soft">
                  {selectedCategoryIds.length > 0
                    ? `${selectedCategoryIds.length} ngành đã chọn`
                    : "Tất cả ngành nghề"}
                </p>
              </div>
            </div>
          </Card>

          {/* 4. Thông báo việc mới */}
          <Card>
            <div className="flex items-center gap-4">
              <div className="flex-1">
                <p className="font-semibold text-navy">Báo khi có việc làm mới phù hợp</p>
                <p className="text-sm text-ink-soft">
                  Hệ thống tự động quét ngầm và gửi thông báo chuông (cùng Push Notification trên điện thoại) khi có việc làm mới vượt ngưỡng phù hợp bạn chọn.
                </p>
              </div>
              <Toggle on={alertEnabled} onChange={setAlertEnabled} label="Báo việc mới" />
            </div>

            {alertEnabled && (
              <div className="mt-4 rounded-2xl border border-brand/20 bg-brand/5 p-4 space-y-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <p className="text-sm font-semibold text-navy">
                      Ngưỡng điểm Match Score tối thiểu
                    </p>
                    <p className="text-xs text-ink-soft">
                      Chỉ báo khi công việc đạt mức độ phù hợp <strong>trên {alertThreshold}%</strong>.
                    </p>
                  </div>
                  <span className="inline-flex items-center rounded-full bg-brand px-3 py-1 text-sm font-bold text-white shadow-xs">
                    &gt; {alertThreshold}%
                  </span>
                </div>

                <input
                  type="range"
                  min={50}
                  max={95}
                  step={5}
                  value={alertThreshold}
                  onChange={(e) => setAlertThreshold(Number(e.target.value))}
                  aria-label="Ngưỡng điểm Match Score tối thiểu"
                  className="w-full accent-brand"
                />

                <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                  <span className="text-ink-soft">50% (Nhiều tin hơn)</span>
                  <div className="flex flex-wrap gap-1.5">
                    {[70, 80, 85, 90].map((preset) => (
                      <button
                        key={preset}
                        type="button"
                        onClick={() => setAlertThreshold(preset)}
                        className={`rounded-full px-2.5 py-1 text-xs font-semibold transition cursor-pointer ${
                          alertThreshold === preset
                            ? "bg-navy text-white"
                            : "bg-white text-ink-soft border border-rule hover:border-brand hover:text-brand"
                        }`}
                      >
                        &gt; {preset}%
                      </button>
                    ))}
                  </div>
                  <span className="text-ink-soft">95% (Rất sát)</span>
                </div>

                <p className="text-[11px] text-ink-soft leading-relaxed">
                  💡 Nếu có nhiều công việc mới cùng vượt ngưỡng trong một đợt quét, hệ thống sẽ tự động gộp thành 1 thông báo để tránh làm phiền — bấm vào để mở ngay danh sách đã lọc sẵn.
                </p>
              </div>
            )}
          </Card>
        </div>

        {/* Cột Aside Tóm tắt (Liên kết trực tiếp với Lịch cá nhân & Nút Lưu ghim cố định) */}
        <aside className="h-fit rounded-[28px] bg-gradient-to-br from-brand via-[#2a63ff] to-[#19b6e0] p-6 text-white xl:sticky xl:top-24 shadow-xl">
          <p className="text-sm font-medium text-white/80">Tóm tắt cấu hình</p>
          <div className="mt-4 space-y-3 border-b border-white/20 pb-4 text-xs">
            {/* Liên kết nhanh sang trang Khung giờ nhận việc */}
            <div className="rounded-2xl bg-white/15 p-3 backdrop-blur-xs">
              <div className="flex items-center justify-between">
                <span className="text-white/80">Khung giờ nhận việc:</span>
                <a
                  href="#/schedule"
                  className="font-bold text-sun hover:underline"
                >
                  Chỉnh lịch →
                </a>
              </div>
              <p className="mt-1 font-display text-sm font-bold text-white">
                ⏰ {availableHoursCount} giờ / tuần
              </p>
            </div>

            <div>
              <span className="text-white/70">Ngành nghề:</span>
              <p className="font-semibold truncate">
                {selectedCategoryNames.length > 0
                  ? selectedCategoryNames.join(", ")
                  : "Tất cả các ngành"}
              </p>
            </div>
            <div>
              <span className="text-white/70">Lương tối thiểu:</span>
              <p className="font-semibold">
                {hasMinSalary ? `${minSalary.toLocaleString("vi-VN")} VNĐ/giờ` : "Không yêu cầu"}
              </p>
            </div>
            <div>
              <span className="text-white/70">Bán kính:</span>
              <p className="font-semibold">Trong vòng {maxDistanceKm} km</p>
            </div>
            <div>
              <span className="text-white/70">Ưu tiên hàng đầu:</span>
              <p className="font-semibold">{topPriorityLabel}</p>
            </div>
            <div>
              <span className="text-white/70">Cảnh báo việc mới:</span>
              <p className="font-semibold">
                {alertEnabled ? `🔔 Bật (phù hợp > ${alertThreshold}%)` : "🔕 Đang tắt"}
              </p>
            </div>
          </div>

          <div className="mt-4">
            <p className="text-xs text-white/75">Ước tính hiện có</p>
            <p className="font-display text-4xl font-extrabold">{matchingJobsCount}</p>
            <p className="text-xs text-white/75">tin phù hợp trên hệ thống</p>
          </div>

          {/* Cụm nút hành động chính ở cột phải (Sticky - luôn nhìn thấy khi cuộn trang) */}
          <div className="mt-5 space-y-2.5">
            <button
              type="submit"
              disabled={loading || saving || totalWeight <= 0}
              className={`w-full rounded-full py-3.5 text-sm font-bold shadow-lg transition-all flex items-center justify-center gap-2 cursor-pointer ${
                loading || saving || totalWeight <= 0
                  ? "bg-white/40 text-white/70 cursor-not-allowed"
                  : "bg-sun text-navy hover:bg-[#ffdd4d] active:scale-[0.98]"
              }`}
            >
              {saving ? "⏳ Đang lưu cài đặt..." : "💾 Lưu cài đặt tiêu chí"}
            </button>

            <a
              href="#/jobs?tab=matching"
              className="inline-flex w-full items-center justify-center rounded-full border border-white/35 bg-white/10 px-4 py-2.5 text-xs font-semibold text-white hover:bg-white/20 transition-colors"
            >
              Xem danh sách việc này →
            </a>
          </div>

          {/* Phản hồi trạng thái lưu ngay trên thẻ Tóm tắt */}
          {feedback && (
            <div
              className={`mt-3 rounded-2xl p-2.5 text-xs font-medium text-center ${
                feedback.type === "success"
                  ? "bg-emerald-500/30 text-white border border-emerald-300/40"
                  : "bg-red-500/30 text-white border border-red-300/40"
              }`}
            >
              {feedback.type === "success" ? "✓ " : "⚠ "} {feedback.text}
            </div>
          )}
        </aside>
      </form>

      <ConfirmDialog
        open={confirmResetOpen}
        title="Khôi phục tiêu chí về mặc định?"
        description="Toàn bộ ngành nghề đã chọn, mức lương kỳ vọng, 4 trọng số và cài đặt cảnh báo việc làm khớp cao sẽ được đặt lại về giá trị mặc định."
        details="Lưu ý: Thay đổi mới chỉ có hiệu lực trên máy chủ sau khi bạn bấm 'Lưu cài đặt tiêu chí'."
        confirmLabel="Khôi phục mặc định"
        cancelLabel="Hủy"
        tone="warning"
        onClose={() => setConfirmResetOpen(false)}
        onConfirm={executeResetDefaults}
      />
    </SeekerShell>
  )
}
