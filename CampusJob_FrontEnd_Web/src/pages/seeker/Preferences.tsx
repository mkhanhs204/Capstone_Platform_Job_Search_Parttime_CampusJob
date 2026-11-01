import { useEffect, useMemo, useState } from "react"
import { Card, Chip, SeekerShell, Toggle } from "../../components/seeker"
import { categories as fallbackCategoryNames, jobs } from "../../data"
import { actions, useStore } from "../../store"
import {
  preferencesApi,
  type CategoryOptionDto,
  type JobSeekerPreferencesDto,
  type UpdateJobSeekerPreferencesCommand,
} from "../../api"

export default function Preferences() {
  const { prefs, user } = useStore()

  // API State
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [feedback, setFeedback] = useState<{ type: "success" | "error"; text: string } | null>(null)

  // Form Fields
  const [availableCategories, setAvailableCategories] = useState<CategoryOptionDto[]>([])
  const [selectedCategoryIds, setSelectedCategoryIds] = useState<number[]>([])
  const [hasMinSalary, setHasMinSalary] = useState<boolean>(true)
  const [minSalary, setMinSalary] = useState<number>(25000)
  const [maxDistanceKm, setMaxDistanceKm] = useState<number>(10)
  const [weightDistance, setWeightDistance] = useState<number>(1.0)
  const [weightSalary, setWeightSalary] = useState<number>(1.0)
  const [weightCategory, setWeightCategory] = useState<number>(1.0)
  const [alertEnabled, setAlertEnabled] = useState<boolean>(prefs.alert ?? true)

  // 1. Fetch preferences from Backend API on mount
  useEffect(() => {
    let isMounted = true
    setLoading(true)

    preferencesApi
      .getMyPreferences()
      .then((data: JobSeekerPreferencesDto) => {
        if (!isMounted) return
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
        setWeightDistance(Number(data.weightDistance) || 1.0)
        setWeightSalary(Number(data.weightSalary) || 1.0)
        setWeightCategory(Number(data.weightCategory) || 1.0)

        // Đồng bộ store
        actions.setSeekerPreferences?.(data)
      })
      .catch((err) => {
        console.warn("Không thể tải tiêu chí tìm việc từ API, sử dụng dữ liệu cục bộ:", err)
        // Fallback danh mục có sẵn
        const mockOpts: CategoryOptionDto[] = fallbackCategoryNames.map((name, idx) => ({
          categoryId: idx + 1,
          name,
          description: null,
        }))
        setAvailableCategories(mockOpts)
        setSelectedCategoryIds(
          mockOpts.filter((o) => prefs.cats.includes(o.name)).map((o) => o.categoryId)
        )
        setMinSalary(prefs.minPay || 25000)
      })
      .finally(() => {
        if (isMounted) setLoading(false)
      })

    return () => {
      isMounted = false
    }
  }, [])

  // Tính toán tỷ lệ phần trăm trọng số
  const totalWeight = useMemo(() => {
    return Number((weightDistance + weightSalary + weightCategory).toFixed(2))
  }, [weightDistance, weightSalary, weightCategory])

  const weightRatios = useMemo(() => {
    if (totalWeight <= 0) return { dist: 0, sal: 0, cat: 0 }
    return {
      dist: Math.round((weightDistance / totalWeight) * 100),
      sal: Math.round((weightSalary / totalWeight) * 100),
      cat: Math.round((weightCategory / totalWeight) * 100),
    }
  }, [weightDistance, weightSalary, weightCategory, totalWeight])

  // Toggle Category selection
  const handleToggleCategory = (catId: number) => {
    setSelectedCategoryIds((prev) =>
      prev.includes(catId) ? prev.filter((id) => id !== catId) : [...prev, catId]
    )
  }

  // Khôi phục mặc định
  const handleResetDefaults = () => {
    setMaxDistanceKm(10)
    setHasMinSalary(true)
    setMinSalary(25000)
    setWeightDistance(1.0)
    setWeightSalary(1.0)
    setWeightCategory(1.0)
    setFeedback({ type: "success", text: "Đã đặt lại các thông số về mặc định (chưa lưu)." })
  }

  // Submit Save
  const handleSave = async (e?: React.FormEvent) => {
    if (e) e.preventDefault()
    if (totalWeight <= 0) {
      setFeedback({
        type: "error",
        text: "Tổng của 3 trọng số phải lớn hơn 0 để thuật toán có thể tính điểm gợi ý.",
      })
      return
    }

    setSaving(true)
    setFeedback(null)

    const command: UpdateJobSeekerPreferencesCommand = {
      expectedSalaryMin: hasMinSalary ? minSalary : null,
      maxDistanceKm,
      weightDistance,
      weightSalary,
      weightCategory,
      preferredCategoryIds: selectedCategoryIds,
    }

    try {
      const res = await preferencesApi.updateMyPreferences(command)
      actions.setSeekerPreferences?.(res)
      actions.prefs({
        cats: res.preferredCategories.map((c) => c.categoryName),
        minPay: res.expectedSalaryMin ? Number(res.expectedSalaryMin) : 0,
        alert: alertEnabled,
      })
      setFeedback({ type: "success", text: "Đã lưu cài đặt tiêu chí tìm việc thành công!" })
    } catch (err: any) {
      console.error("Lỗi khi lưu preferences:", err)
      // Thử fallback lưu local nếu API gặp lỗi
      actions.prefs({
        minPay: hasMinSalary ? minSalary : 0,
        alert: alertEnabled,
      })
      const msg =
        err?.response?.data?.message ||
        "Lưu vào máy chủ thất bại, đã ghi nhận tạm thời trong phiên làm việc."
      setFeedback({ type: "error", text: msg })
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

  // Đếm nhanh số việc mock phù hợp để hiển thị preview
  const matchingJobsCount = useMemo(() => {
    return jobs.filter((j) => {
      const catMatch =
        selectedCategoryNames.length === 0 || selectedCategoryNames.includes(j.cat)
      const payMatch = !hasMinSalary || j.max >= minSalary
      return catMatch && payMatch
    }).length
  }, [selectedCategoryNames, hasMinSalary, minSalary])

  const searchParams = new URLSearchParams()
  if (selectedCategoryNames[0]) searchParams.set("cat", selectedCategoryNames[0])

  return (
    <SeekerShell
      active="preferences"
      title="Tiêu chí tìm việc"
      intro="Tùy chỉnh mong muốn về mức lương, khoảng cách di chuyển và mức độ ưu tiên để thuật toán AI gợi ý các ca làm việc phù hợp nhất với bạn."
      action={
        <button
          type="button"
          onClick={handleResetDefaults}
          disabled={loading || saving}
          className="text-xs font-semibold text-ink-soft hover:text-brand hover:underline"
        >
          Khôi phục mặc định
        </button>
      }
    >
      <form onSubmit={handleSave} className="grid gap-6 xl:grid-cols-[1fr_280px]">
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
                      {minSalary.toLocaleString("vi-VN")}đ/giờ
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
                <div className="flex items-center justify-between">
                  <div>
                    <p className="text-sm font-semibold text-navy">Bán kính di chuyển tối đa</p>
                    <p className="text-xs text-ink-soft">
                      Khoảng cách từ địa chỉ/trường học của bạn đến nơi làm việc
                    </p>
                  </div>
                  <span className="font-display font-bold text-brand">
                    {maxDistanceKm} km
                  </span>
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

          {/* 3. Trọng số thuật toán Matching Score */}
          <Card
            title="Trọng số ưu tiên gợi ý việc làm (AI Matching)"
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
            <p className="text-xs text-ink-soft mb-4">
              Kéo thanh trượt để báo cho hệ thống biết yếu tố nào là quan trọng nhất với bạn (0.0: Không ưu tiên, 3.0: Rất ưu tiên).
            </p>

            {/* Thanh tỷ lệ trực quan */}
            {totalWeight > 0 ? (
              <div className="mb-6 space-y-1.5">
                <div className="flex h-3 w-full overflow-hidden rounded-full bg-mist">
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
                <div className="flex justify-between text-[11px] text-ink-soft">
                  <span className="flex items-center gap-1">
                    <span className="size-2 rounded-full bg-brand" />
                    Khoảng cách: <strong>{weightRatios.dist}%</strong>
                  </span>
                  <span className="flex items-center gap-1">
                    <span className="size-2 rounded-full bg-[#12793a]" />
                    Lương thưởng: <strong>{weightRatios.sal}%</strong>
                  </span>
                  <span className="flex items-center gap-1">
                    <span className="size-2 rounded-full bg-[#5b34c9]" />
                    Ngành nghề: <strong>{weightRatios.cat}%</strong>
                  </span>
                </div>
              </div>
            ) : (
              <p className="mb-4 text-xs font-bold text-red-600">
                ⚠️ Tổng các trọng số phải lớn hơn 0 để hệ thống có thể tính điểm gợi ý.
              </p>
            )}

            <div className="space-y-4">
              {/* Trọng số khoảng cách */}
              <div className="rounded-2xl border border-rule p-3.5">
                <div className="flex items-center justify-between text-sm">
                  <span className="font-semibold text-navy flex items-center gap-1.5">
                    📍 Gần vị trí của tôi
                  </span>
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
              </div>

              {/* Trọng số lương */}
              <div className="rounded-2xl border border-rule p-3.5">
                <div className="flex items-center justify-between text-sm">
                  <span className="font-semibold text-navy flex items-center gap-1.5">
                    💰 Lương cao
                  </span>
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
              </div>

              {/* Trọng số ngành nghề */}
              <div className="rounded-2xl border border-rule p-3.5">
                <div className="flex items-center justify-between text-sm">
                  <span className="font-semibold text-navy flex items-center gap-1.5">
                    🏷️ Đúng ngành nghề yêu thích
                  </span>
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
              </div>
            </div>
          </Card>

          {/* 4. Thông báo việc mới */}
          <Card>
            <div className="flex items-center gap-4">
              <div className="flex-1">
                <p className="font-semibold text-navy">Báo khi có việc làm mới phù hợp</p>
                <p className="text-sm text-ink-soft">
                  Tự động gửi thông báo khi có công việc mới đạt Match Score cao theo các tiêu chí trên.
                </p>
              </div>
              <Toggle
                on={alertEnabled}
                onChange={setAlertEnabled}
                label="Báo việc mới"
              />
            </div>
          </Card>

          {/* Nút Submit chính */}
          <div className="flex items-center justify-end gap-3 pt-2">
            <button
              type="submit"
              disabled={loading || saving || totalWeight <= 0}
              className={`rounded-full px-8 py-3.5 text-sm font-semibold text-white shadow-md transition-all ${
                loading || saving || totalWeight <= 0
                  ? "bg-ink-soft/40 cursor-not-allowed"
                  : "bg-brand hover:bg-[#1741b8] hover:shadow-lg active:scale-95"
              }`}
            >
              {saving ? "Đang lưu cài đặt..." : "Lưu cài đặt tiêu chí"}
            </button>
          </div>
        </div>

        {/* Cột Aside Tóm tắt */}
        <aside className="h-fit rounded-[28px] bg-gradient-to-br from-brand via-[#2a63ff] to-[#19b6e0] p-6 text-white xl:sticky xl:top-24 shadow-xl">
          <p className="text-sm font-medium text-white/80">Tóm tắt cấu hình</p>
          <div className="mt-4 space-y-3 border-b border-white/20 pb-4 text-xs">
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
                {hasMinSalary ? `${minSalary.toLocaleString("vi-VN")}đ/giờ` : "Không yêu cầu"}
              </p>
            </div>
            <div>
              <span className="text-white/70">Bán kính:</span>
              <p className="font-semibold">Trong vòng {maxDistanceKm} km</p>
            </div>
            <div>
              <span className="text-white/70">Ưu tiên hàng đầu:</span>
              <p className="font-semibold">
                {weightDistance >= weightSalary && weightDistance >= weightCategory
                  ? "📍 Gần vị trí di chuyển"
                  : weightSalary >= weightCategory
                  ? "💰 Thu nhập cao"
                  : "🏷️ Đúng chuyên môn ngành nghề"}
              </p>
            </div>
          </div>

          <div className="mt-4">
            <p className="text-xs text-white/75">Ước tính hiện có</p>
            <p className="font-display text-4xl font-extrabold">{matchingJobsCount}</p>
            <p className="text-xs text-white/75">tin phù hợp trên hệ thống</p>
          </div>

          <a
            href={`#/jobs?${searchParams}`}
            className="mt-5 inline-flex w-full items-center justify-center rounded-full bg-sun px-5 py-3 text-sm font-semibold text-navy hover:bg-[#ffdd4d] transition-colors"
          >
            Xem danh sách việc này →
          </a>
        </aside>
      </form>
    </SeekerShell>
  )
}
