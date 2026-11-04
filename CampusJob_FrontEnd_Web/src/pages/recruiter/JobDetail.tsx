import { useEffect, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import {
  getAiModerationBadge,
  getErrorMessage,
  getJobStatusBadge,
  getManagerModerationBadge,
  getProficiencyLabel,
  normalizeJobStatus,
  recruitersApi,
  type JobCriteriaManagementDto,
  type JobCriterionInputDto,
  type RecruiterJobDetailDto,
} from "../../api"

export default function RJobDetail({ id }: { id: number }) {
  const [job, setJob] = useState<RecruiterJobDetailDto | null>(null)
  const [criteriaMgmt, setCriteriaMgmt] = useState<JobCriteriaManagementDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [togglingHide, setTogglingHide] = useState(false)

  // Inline AI Criteria Editor state (Task 10.03)
  const [editingCriteria, setEditingCriteria] = useState(false)
  const [draftCriteria, setDraftCriteria] = useState<JobCriterionInputDto[]>([])
  const [newCritName, setNewCritName] = useState("")
  const [newCritValue, setNewCritValue] = useState("")
  const [newCritRequired, setNewCritRequired] = useState(true)
  const [critSaving, setCritSaving] = useState(false)
  const [critError, setCritError] = useState("")
  const [critSuccess, setCritSuccess] = useState("")

  const loadJobData = async () => {
    setLoading(true)
    setErrorMsg("")
    try {
      const [detailData, criteriaData] = await Promise.all([
        recruitersApi.getJobManageDetail(id),
        recruitersApi.getJobCriteria(id).catch(() => null),
      ])
      setJob(detailData)
      if (criteriaData) {
        setCriteriaMgmt(criteriaData)
      }
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void loadJobData()
  }, [id])

  const handleToggleVisibility = async () => {
    if (!job) return
    setTogglingHide(true)
    try {
      const res = await recruitersApi.toggleJobVisibility(job.id, !job.isHidden)
      setJob((prev) => (prev ? { ...prev, isHidden: res.isHidden } : prev))
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setTogglingHide(false)
    }
  }

  const startEditCriteria = () => {
    const source =
      criteriaMgmt?.criteria?.map((c) => ({
        id: c.id,
        criterionName: c.criterionName,
        criterionValue: c.criterionValue,
        isRequired: c.isRequired,
      })) ||
      job?.candidateCriteria?.map((c) => ({
        id: c.id,
        criterionName: c.criterionName,
        criterionValue: c.criterionValue,
        isRequired: c.isRequired,
      })) ||
      []
    setDraftCriteria(source)
    setCritError("")
    setCritSuccess("")
    setEditingCriteria(true)
  }

  const addDraftCriterion = () => {
    if (draftCriteria.length >= 5) {
      setCritError("Tối đa 5 tiêu chí sàng lọc AI cho mỗi tin tuyển dụng.")
      return
    }
    const name = newCritName.trim()
    const val = newCritValue.trim()
    if (!name) {
      setCritError("Vui lòng nhập tên tiêu chí.")
      return
    }
    if (name.length > 150) {
      setCritError("Tên tiêu chí tối đa 150 ký tự.")
      return
    }
    if (!val) {
      setCritError("Vui lòng nhập mô tả tiêu chí.")
      return
    }
    if (val.length > 500) {
      setCritError("Mô tả tiêu chí tối đa 500 ký tự.")
      return
    }
    if (draftCriteria.some((c) => c.criterionName.trim().toLowerCase() === name.toLowerCase())) {
      setCritError(`Tiêu chí "${name}" đã tồn tại.`)
      return
    }
    setDraftCriteria((prev) => [
      ...prev,
      { criterionName: name, criterionValue: val, isRequired: newCritRequired },
    ])
    setNewCritName("")
    setNewCritValue("")
    setNewCritRequired(true)
    setCritError("")
  }

  const removeDraftCriterion = (idx: number) => {
    setDraftCriteria((prev) => prev.filter((_, i) => i !== idx))
  }

  const saveCriteria = async () => {
    if (!job) return
    setCritSaving(true)
    setCritError("")
    setCritSuccess("")
    try {
      const updated = await recruitersApi.updateJobCriteria(job.id, draftCriteria)
      setCriteriaMgmt(updated)
      setJob((prev) =>
        prev
          ? {
              ...prev,
              candidateCriteria: updated.criteria.map((c) => ({
                id: c.id,
                criterionName: c.criterionName,
                criterionValue: c.criterionValue,
                isRequired: c.isRequired,
              })),
            }
          : prev
      )
      setEditingCriteria(false)
      setCritSuccess("Đã cập nhật bộ tiêu chí sàng lọc AI thành công.")
    } catch (e) {
      setCritError(getErrorMessage(e))
    } finally {
      setCritSaving(false)
    }
  }

  if (loading) {
    return (
      <RecruiterShell active="jobs" title="Chi tiết tin tuyển dụng">
        <div className="py-20 text-center text-ink-soft">Đang tải thông tin chi tiết tin tuyển dụng...</div>
      </RecruiterShell>
    )
  }

  if (errorMsg || !job) {
    return (
      <RecruiterShell active="jobs" title="Không tìm thấy tin">
        <div className="py-10 text-center">
          <p className="text-danger mb-4 font-semibold">
            {errorMsg || "Tin tuyển dụng không tồn tại hoặc đã bị xóa."}
          </p>
          <a href="#/r/jobs" className="font-semibold text-brand hover:underline">
            ← Quay lại danh sách tin
          </a>
        </div>
      </RecruiterShell>
    )
  }

  const normStatus = normalizeJobStatus(job.status)
  const badge = getJobStatusBadge(job.status)
  const aiBadge = getAiModerationBadge(job.aiModerationStatus)
  const mgrBadge = getManagerModerationBadge(job.managerModerationStatus)
  const isEditable = normStatus === "Draft" || normStatus === "Open"

  const totalVacancies = job.shifts.reduce((acc, s) => acc + s.vacancies, 0)
  const totalConfirmed = job.shifts.reduce((acc, s) => acc + s.confirmedCount, 0)
  const totalApplications = job.shifts.reduce((acc, s) => acc + s.totalApplications, 0)
  const fillPct =
    totalVacancies > 0 ? Math.min(100, Math.round((totalConfirmed / totalVacancies) * 100)) : 0

  const criteriaLocked = criteriaMgmt ? criteriaMgmt.isLocked : totalApplications > 0 || !isEditable
  const criteriaList =
    criteriaMgmt?.criteria ||
    job.candidateCriteria.map((c) => ({
      ...c,
      matchedCount: 0,
      noMatchCount: 0,
      unknownCount: 0,
    }))

  return (
    <RecruiterShell
      active="jobs"
      title={job.title}
      intro={`Mã tin #${job.id} · Ngành nghề: ${job.categoryName}`}
      action={
        <div className="flex flex-wrap items-center gap-2.5">
          <a
            href="#/r/jobs"
            className="rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
          >
            ← Danh sách tin
          </a>
          <button
            type="button"
            disabled={togglingHide}
            onClick={() => void handleToggleVisibility()}
            className="rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
          >
            {job.isHidden ? "Hiện tin" : "Ẩn tin"}
          </button>
          {isEditable && (
            <a
              href={`#/r/edit/${job.id}`}
              className="rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
            >
              Chỉnh sửa tin
            </a>
          )}
          <a href={`#/r/candidates?jobId=${job.id}`} className={linkBtn("accent")}>
            Duyệt ứng viên ({totalApplications})
          </a>
        </div>
      }
    >
      {critSuccess && (
        <div className="mb-6 rounded-2xl border border-emerald-200 bg-mint/40 p-4 text-sm font-bold text-[#12793a]">
          ✓ {critSuccess}
        </div>
      )}

      {/* 4 THẺ CHỈ SỐ NHANH (KEY METRICS BAR) */}
      <div className="mb-6 grid grid-cols-2 gap-4 sm:grid-cols-4">
        {/* Thẻ 1: Tổng số ca làm */}
        <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
          <span className="block text-xs font-medium text-ink-soft">Tổng số ca làm</span>
          <div className="mt-1.5 flex items-baseline gap-1.5">
            <span className="font-display text-2xl font-extrabold text-navy">
              {job.shifts.length}
            </span>
            <span className="text-xs font-semibold text-ink-soft">ca</span>
          </div>
        </div>

        {/* Thẻ 2: Tổng chỉ tiêu cần tuyển */}
        <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
          <span className="block text-xs font-medium text-ink-soft">Tổng chỉ tiêu cần tuyển</span>
          <div className="mt-1.5 flex items-baseline gap-1.5">
            <span className="font-display text-2xl font-extrabold text-navy">
              {totalVacancies}
            </span>
            <span className="text-xs font-semibold text-ink-soft">nhân sự</span>
          </div>
        </div>

        {/* Thẻ 3: Đã chốt ca & % lấp đầy */}
        <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
          <span className="block text-xs font-medium text-ink-soft">Đã chốt ca</span>
          <div className="mt-1.5 flex items-baseline justify-between">
            <div className="flex items-baseline gap-1.5">
              <span className="font-display text-2xl font-extrabold text-[#12793a]">
                {totalConfirmed}
              </span>
              <span className="text-xs font-semibold text-ink-soft">/ {totalVacancies}</span>
            </div>
            <span className="rounded-md bg-mint/60 px-2 py-0.5 text-xs font-bold text-[#12793a]">
              {fillPct}%
            </span>
          </div>
        </div>

        {/* Thẻ 4: Hồ sơ ứng tuyển */}
        <a
          href={`#/r/candidates?jobId=${job.id}`}
          className="group rounded-2xl border border-rule bg-white p-4 shadow-sm transition hover:border-brand hover:shadow-md"
        >
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-ink-soft group-hover:text-brand">
              Hồ sơ ứng tuyển
            </span>
            <span className="text-xs font-bold text-brand group-hover:translate-x-0.5 transition-transform">
              Duyệt →
            </span>
          </div>
          <div className="mt-1.5 flex items-baseline gap-1.5">
            <span className="font-display text-2xl font-extrabold text-brand">
              {totalApplications}
            </span>
            <span className="text-xs font-semibold text-ink-soft">hồ sơ</span>
          </div>
        </a>
      </div>

      {/* BỐ CỤC 2 CỘT CÂN ĐỐI */}
      <div className="grid gap-6 xl:grid-cols-[1fr_360px] items-start">
        {/* CỘT TRÁI (2/3): Bảng Ca làm việc, Tiêu chí AI, Nội dung chi tiết */}
        <div className="space-y-6">
          {/* 1. Bảng tiến độ ca làm việc */}
          <Card
            title={`Danh sách Ca làm việc (${job.shifts.length} ca)`}
            aside={
              <span className="text-xs font-semibold text-ink-soft">
                Tiến độ: <b className="text-navy">{totalConfirmed}</b> / <b>{totalVacancies}</b> chỉ tiêu ({fillPct}%)
              </span>
            }
          >
            {totalVacancies > 0 && (
              <div className="mb-4 space-y-1.5">
                <div className="h-2 w-full overflow-hidden rounded-full bg-mist">
                  <div
                    className="h-full rounded-full bg-[#12793a] transition-all"
                    style={{ width: `${fillPct}%` }}
                  />
                </div>
              </div>
            )}
            {job.shifts.length > 0 ? (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead>
                    <tr className="border-b border-rule text-xs font-bold uppercase text-ink-soft">
                      <th className="py-3 px-2">#</th>
                      <th className="py-3 px-3">Ngày làm việc</th>
                      <th className="py-3 px-3">Khung giờ</th>
                      <th className="py-3 px-3 text-center">Chỉ tiêu</th>
                      <th className="py-3 px-3 text-center">Đã chốt</th>
                      <th className="py-3 px-3 text-center">Chờ Offer</th>
                      <th className="py-3 px-3 text-center">Còn trống</th>
                      <th className="py-3 px-3 text-right">Ứng viên</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-rule font-medium">
                    {job.shifts.map((s, idx) => {
                      const available = Math.max(0, s.vacancies - s.confirmedCount - s.activeOfferedCount)
                      return (
                        <tr key={s.id} className="hover:bg-snow/60">
                          <td className="py-3.5 px-2 font-mono text-xs text-ink-soft">#{idx + 1}</td>
                          <td className="py-3.5 px-3 font-semibold text-navy">
                            {new Date(s.workDate).toLocaleDateString("vi-VN", {
                              weekday: "short",
                              day: "2-digit",
                              month: "2-digit",
                              year: "numeric",
                            })}
                          </td>
                          <td className="py-3.5 px-3 font-mono text-xs text-ink-soft">
                            {s.startTime.slice(0, 5)} – {s.endTime.slice(0, 5)}
                          </td>
                          <td className="py-3.5 px-3 text-center font-bold text-navy">{s.vacancies}</td>
                          <td className="py-3.5 px-3 text-center font-bold text-[#12793a]">{s.confirmedCount}</td>
                          <td className="py-3.5 px-3 text-center font-bold text-[#8a6a00]">{s.activeOfferedCount}</td>
                          <td className="py-3.5 px-3 text-center">
                            <span
                              className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                                available > 0 ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"
                              }`}
                            >
                              {available > 0 ? `Còn ${available}` : "Đã đủ"}
                            </span>
                          </td>
                          <td className="py-3.5 px-3 text-right">
                            <a
                              href={`#/r/candidates?jobId=${job.id}&shiftId=${s.id}`}
                              className="inline-block rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                            >
                              {s.totalApplications} đơn →
                            </a>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            ) : (
              <p className="text-sm text-ink-soft">Chưa có ca làm việc nào.</p>
            )}
          </Card>

          {/* 2. Tiêu chí sàng lọc AI */}
          <Card
            title={`Tiêu chí Sàng lọc AI (${criteriaList.length}/5)`}
            aside={
              !criteriaLocked && !editingCriteria ? (
                <button
                  type="button"
                  onClick={startEditCriteria}
                  className="rounded-full border border-rule bg-white px-3.5 py-1 text-xs font-bold text-brand hover:border-brand transition-colors"
                >
                  Chỉnh sửa tiêu chí
                </button>
              ) : undefined
            }
          >
            {criteriaLocked && (
              <div className="mb-4 rounded-xl border border-butter bg-butter/15 px-3.5 py-2.5 text-xs text-[#8a6a00]">
                {criteriaMgmt?.lockReason ||
                  "Bộ tiêu chí AI đã được khóa cố định vì tin tuyển dụng đã có ứng viên nộp đơn."}
              </div>
            )}

            {editingCriteria ? (
              <div className="space-y-4">
                <div className="rounded-2xl border border-rule bg-snow p-4 space-y-3">
                  <h4 className="text-sm font-bold text-navy">
                    Thêm tiêu chí mới ({draftCriteria.length}/5)
                  </h4>
                  <div className="grid gap-3 sm:grid-cols-3">
                    <div className="sm:col-span-2">
                      <input
                        type="text"
                        maxLength={150}
                        placeholder="Tên tiêu chí (VD: Giao tiếp tiếng Anh, Kinh nghiệm pha chế...)"
                        value={newCritName}
                        onChange={(e) => setNewCritName(e.target.value)}
                        className={`${areaCls} !py-2 text-xs`}
                      />
                    </div>
                    <label className="flex items-center gap-2 cursor-pointer text-xs font-semibold">
                      <input
                        type="checkbox"
                        checked={newCritRequired}
                        onChange={(e) => setNewCritRequired(e.target.checked)}
                        className="size-4 accent-[var(--color-brand)]"
                      />
                      <span className={newCritRequired ? "text-danger" : "text-ink-soft"}>
                        {newCritRequired ? "Tiêu chí bắt buộc" : "Tiêu chí ưu tiên"}
                      </span>
                    </label>
                  </div>
                  <textarea
                    rows={2}
                    maxLength={500}
                    placeholder="Mô tả chi tiết để AI đối chiếu với CV của ứng viên..."
                    value={newCritValue}
                    onChange={(e) => setNewCritValue(e.target.value)}
                    className={`${areaCls} !py-2 text-xs`}
                  />
                  <div className="flex justify-end">
                    <Button
                      type="button"
                      onClick={addDraftCriterion}
                      disabled={draftCriteria.length >= 5}
                      className="!py-1.5 !px-3.5 text-xs"
                    >
                      + Thêm tiêu chí
                    </Button>
                  </div>
                </div>

                {critError && <p className="text-xs font-semibold text-danger">⚠️ {critError}</p>}

                {draftCriteria.length > 0 ? (
                  <div className="divide-y divide-rule rounded-2xl border border-rule bg-white">
                    {draftCriteria.map((c, idx) => (
                      <div key={c.id ?? `draft-${idx}`} className="flex items-start justify-between p-3.5">
                        <div className="space-y-1">
                          <div className="flex items-center gap-2">
                            <span className="font-bold text-sm text-navy">{c.criterionName}</span>
                            <span
                              className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
                                c.isRequired
                                  ? "bg-pink/40 text-[#b4235a]"
                                  : "bg-snow text-ink-soft border border-rule"
                              }`}
                            >
                              {c.isRequired ? "Bắt buộc" : "Ưu tiên"}
                            </span>
                          </div>
                          <p className="text-xs text-ink-soft">{c.criterionValue}</p>
                        </div>
                        <button
                          type="button"
                          onClick={() => removeDraftCriterion(idx)}
                          className="text-xs font-bold text-danger hover:underline ml-3"
                        >
                          Xóa
                        </button>
                      </div>
                    ))}
                  </div>
                ) : (
                  <p className="text-xs text-ink-soft">Chưa có tiêu chí nào trong danh sách.</p>
                )}

                <div className="flex justify-end gap-2 pt-2">
                  <Button
                    type="button"
                    variant="ghost"
                    onClick={() => setEditingCriteria(false)}
                    disabled={critSaving}
                    className="!py-1.5 text-xs"
                  >
                    Hủy
                  </Button>
                  <Button
                    type="button"
                    onClick={() => void saveCriteria()}
                    disabled={critSaving}
                    className="!py-1.5 text-xs"
                  >
                    {critSaving ? "Đang lưu..." : "Lưu thay đổi"}
                  </Button>
                </div>
              </div>
            ) : criteriaList.length > 0 ? (
              <div className="space-y-3">
                {criteriaList.map((c) => (
                  <div
                    key={c.id}
                    className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-rule bg-snow/60 p-4"
                  >
                    <div className="min-w-0 flex-1 space-y-1">
                      <div className="flex flex-wrap items-center gap-2.5">
                        <span className="font-bold text-navy text-sm">{c.criterionName}</span>
                        <span
                          className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
                            c.isRequired
                              ? "bg-pink/40 text-[#b4235a]"
                              : "bg-white text-ink-soft border border-rule"
                          }`}
                        >
                          {c.isRequired ? "Bắt buộc" : "Ưu tiên"}
                        </span>
                      </div>
                      <p className="text-xs text-ink-soft leading-relaxed">{c.criterionValue}</p>
                    </div>

                    {/* Chỉ hiển thị số liệu thống kê khi tin đã có ứng viên nộp đơn */}
                    {totalApplications > 0 && (
                      <div className="flex flex-wrap items-center gap-2 text-xs font-semibold">
                        <span className="rounded-lg bg-mint/70 px-2.5 py-1 text-[#12793a]">
                          Đạt: {c.matchedCount ?? 0}
                        </span>
                        <span className="rounded-lg bg-pink/60 px-2.5 py-1 text-[#b4235a]">
                          Không đạt: {c.noMatchCount ?? 0}
                        </span>
                        {(c.unknownCount ?? 0) > 0 && (
                          <span className="rounded-lg bg-butter/60 px-2.5 py-1 text-[#8a6a00]">
                            Chưa rõ: {c.unknownCount}
                          </span>
                        )}
                      </div>
                    )}
                  </div>
                ))}
              </div>
            ) : (
              <p className="text-sm text-ink-soft">
                Tin tuyển dụng này chưa thiết lập tiêu chí sàng lọc AI.
              </p>
            )}
          </Card>

          {/* 3. Nội dung mô tả công việc */}
          <Card title="Mô tả & Yêu cầu công việc">
            <div className="space-y-5">
              <div>
                <span className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                  Mô tả nhiệm vụ
                </span>
                <p className="whitespace-pre-line text-sm leading-relaxed text-ink">
                  {job.description || "Chưa có mô tả."}
                </p>
              </div>

              {job.requirements && (
                <div className="border-t border-rule pt-4">
                  <span className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                    Yêu cầu đối với sinh viên
                  </span>
                  <p className="whitespace-pre-line text-sm leading-relaxed text-ink">
                    {job.requirements}
                  </p>
                </div>
              )}
            </div>
          </Card>
        </div>

        {/* CỘT PHẢI (1/3): Thông tin tổng quan & Kỹ năng yêu cầu */}
        <div className="space-y-6">
          {/* 4. Thông tin tổng quan & Kiểm duyệt */}
          <Card title="Thông tin tin đăng" aside={<Pill t={badge} />}>
            <div className="space-y-4 text-sm">
              <div className="flex flex-wrap gap-2">
                {job.urgent && (
                  <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">
                    Tuyển gấp
                  </span>
                )}
                {job.isHidden && (
                  <span className="rounded-full bg-mist px-3 py-1 text-xs font-bold text-ink-soft">
                    Đang ẩn
                  </span>
                )}
              </div>

              <div className="space-y-3 rounded-2xl border border-rule bg-snow p-4 text-xs">
                <div className="flex items-center justify-between">
                  <span className="text-ink-soft">Mức thù lao</span>
                  <b className="text-sm text-[#12793a]">
                    {job.salary ? `${job.salary.toLocaleString("vi-VN")} đ/giờ` : "Thỏa thuận"}
                  </b>
                </div>

                <div className="flex items-center justify-between">
                  <span className="text-ink-soft">Ngày đăng tin</span>
                  <b className="text-navy">
                    {new Date(job.createdAtUtc).toLocaleDateString("vi-VN")}
                  </b>
                </div>

                {job.expiredAtUtc && (
                  <div className="flex items-center justify-between">
                    <span className="text-ink-soft">Hạn nhận hồ sơ</span>
                    <b className="text-navy">
                      {new Date(job.expiredAtUtc).toLocaleDateString("vi-VN")}
                    </b>
                  </div>
                )}

                <div className="border-t border-rule pt-2.5">
                  <span className="block text-ink-soft mb-1">Địa điểm làm việc</span>
                  <p className="font-semibold text-navy leading-relaxed">{job.address}</p>
                  {job.latitude !== undefined && job.longitude !== undefined && (
                    <span className="mt-1 block font-mono text-[11px] text-ink-soft">
                      GPS: {job.latitude}, {job.longitude}
                    </span>
                  )}
                </div>
              </div>

              {normStatus !== "Draft" && (
                <div className="space-y-2.5 border-t border-rule pt-4 text-xs">
                  <span className="block font-bold uppercase tracking-wider text-ink-soft">
                    Trạng thái kiểm duyệt
                  </span>
                  <div className="flex items-center justify-between">
                    <span className="text-ink-soft">Kiểm duyệt AI</span>
                    <Pill t={aiBadge} />
                  </div>
                  <div className="flex items-center justify-between">
                    <span className="text-ink-soft">Phê duyệt</span>
                    <Pill t={mgrBadge} />
                  </div>
                </div>
              )}
            </div>
          </Card>

          {/* 5. Kỹ năng yêu cầu */}
          <Card title={`Kỹ năng yêu cầu (${job.requiredSkills?.length || 0})`}>
            {job.requiredSkills && job.requiredSkills.length > 0 ? (
              <div className="space-y-2.5">
                {job.requiredSkills.map((sk) => (
                  <div
                    key={sk.skillId}
                    className="flex items-center justify-between rounded-xl border border-rule bg-snow px-3.5 py-2.5 text-xs"
                  >
                    <span className="font-bold text-navy">
                      {sk.skillName || `Kỹ năng #${sk.skillId}`}
                    </span>
                    <span className="rounded-md bg-sky px-2.5 py-1 font-bold text-brand">
                      {getProficiencyLabel(sk.minimumLevel)}
                    </span>
                  </div>
                ))}
              </div>
            ) : (
              <p className="text-xs text-ink-soft">
                Không bắt buộc kỹ năng chuyên môn cụ thể.
              </p>
            )}
          </Card>
        </div>
      </div>
    </RecruiterShell>
  )
}
