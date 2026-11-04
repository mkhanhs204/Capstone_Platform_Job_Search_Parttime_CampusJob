import { useEffect, useState } from "react"
import { RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { categories as defaultCategories, districts } from "../../data"
import {
  categoriesApi,
  type CategoryDto,
  getErrorMessage,
  recruitersApi,
  type CreateJobCriterionPayload,
  type CreateJobShiftPayload,
  type RecruiterJobDetailDto,
} from "../../api"
import { useStore } from "../../store"

export default function JobForm({ id }: { id?: number }) {
  const { recruiter: r } = useStore()

  const [categoriesList, setCategoriesList] = useState<CategoryDto[]>([])
  const [loading, setLoading] = useState(Boolean(id))
  const [submitting, setSubmitting] = useState(false)
  const [existingJob, setExistingJob] = useState<RecruiterJobDetailDto | null>(null)

  // Form Fields
  const [title, setTitle] = useState("")
  const [categoryId, setCategoryId] = useState<number>(1)
  const [district, setDistrict] = useState(districts[0])
  const [address, setAddress] = useState(r.company.address || "")
  const [salary, setSalary] = useState<number>(25000)
  const [urgent, setUrgent] = useState(false)
  const [desc, setDesc] = useState("")
  const [req, setReq] = useState("")
  const [deadline, setDeadline] = useState("")

  // Shifts (JobTimeSlots)
  const [shifts, setShifts] = useState<CreateJobShiftPayload[]>([
    {
      workDate: new Date(Date.now() + 86400000).toISOString().slice(0, 10),
      startTime: "08:00:00",
      endTime: "12:00:00",
      vacancies: 2,
    },
  ])

  // New Shift inputs
  const [newShiftDate, setNewShiftDate] = useState(new Date(Date.now() + 86400000).toISOString().slice(0, 10))
  const [newShiftStart, setNewShiftStart] = useState("08:00")
  const [newShiftEnd, setNewShiftEnd] = useState("12:00")
  const [newShiftVacancies, setNewShiftVacancies] = useState(2)

  // AI Screening Criteria
  const [criteria, setCriteria] = useState<CreateJobCriterionPayload[]>([
    {
      criterionName: "Kinh nghiệm làm việc",
      criterionValue: "Có kinh nghiệm thực tế tối thiểu 3 tháng hoặc đã từng làm công việc tương đương.",
      isRequired: true,
    },
  ])

  // New Criterion inputs
  const [newCritName, setNewCritName] = useState("")
  const [newCritValue, setNewCritValue] = useState("")
  const [newCritRequired, setNewCritRequired] = useState(true)

  const [err, setErr] = useState<Record<string, string>>({})
  const [msg, setMsg] = useState("")

  // Load Categories & Existing Job if edit
  useEffect(() => {
    let active = true

    void categoriesApi.getCategories().then((cats) => {
      if (!active) return
      if (cats && cats.length > 0) {
        setCategoriesList(cats)
        if (!id) setCategoryId(cats[0].id)
      }
    }).catch(() => {
      // fallback
    })

    if (id) {
      setLoading(true)
      void recruitersApi.getJobManageDetail(id).then((job) => {
        if (!active) return
        setExistingJob(job)
        setTitle(job.title)
        setCategoryId(job.categoryId)
        setAddress(job.address)
        setSalary(job.salary ? Number(job.salary) : 25000)
        setUrgent(job.urgent)
        setDesc(job.description)
        setReq(job.requirements || "")
        if (job.expiredAtUtc) {
          setDeadline(job.expiredAtUtc.slice(0, 10))
        }
        if (job.shifts && job.shifts.length > 0) {
          setShifts(
            job.shifts.map((s) => ({
              workDate: s.workDate.slice(0, 10),
              startTime: s.startTime.length === 5 ? `${s.startTime}:00` : s.startTime,
              endTime: s.endTime.length === 5 ? `${s.endTime}:00` : s.endTime,
              vacancies: s.vacancies,
            }))
          )
        }
        if (job.candidateCriteria && job.candidateCriteria.length > 0) {
          setCriteria(
            job.candidateCriteria.map((c) => ({
              criterionName: c.criterionName,
              criterionValue: c.criterionValue,
              isRequired: c.isRequired,
            }))
          )
        }
      }).catch((e) => {
        if (!active) return
        setMsg(getErrorMessage(e))
      }).finally(() => {
        if (active) setLoading(false)
      })
    }

    return () => {
      active = false
    }
  }, [id])

  const addShift = () => {
    if (!newShiftDate) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn ngày làm việc." }))
      return
    }
    if (!newShiftStart || !newShiftEnd) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn giờ bắt đầu và giờ kết thúc." }))
      return
    }
    if (newShiftStart >= newShiftEnd) {
      setErr((prev) => ({ ...prev, shift: "Giờ kết thúc phải lớn hơn giờ bắt đầu." }))
      return
    }
    if (newShiftVacancies < 1) {
      setErr((prev) => ({ ...prev, shift: "Số lượng tuyển tối thiểu là 1 người." }))
      return
    }

    setShifts((prev) => [
      ...prev,
      {
        workDate: newShiftDate,
        startTime: newShiftStart.length === 5 ? `${newShiftStart}:00` : newShiftStart,
        endTime: newShiftEnd.length === 5 ? `${newShiftEnd}:00` : newShiftEnd,
        vacancies: newShiftVacancies,
      },
    ])
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  const removeShift = (index: number) => {
    setShifts((prev) => prev.filter((_, i) => i !== index))
  }

  const addCriterion = () => {
    if (!newCritName.trim()) {
      setErr((prev) => ({ ...prev, crit: "Vui lòng nhập tên tiêu chí." }))
      return
    }
    if (!newCritValue.trim()) {
      setErr((prev) => ({ ...prev, crit: "Vui lòng nhập mô tả chi tiết tiêu chí để AI đối chiếu." }))
      return
    }

    setCriteria((prev) => [
      ...prev,
      {
        criterionName: newCritName.trim(),
        criterionValue: newCritValue.trim(),
        isRequired: newCritRequired,
      },
    ])
    setNewCritName("")
    setNewCritValue("")
    setNewCritRequired(true)
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.crit
      return copy
    })
  }

  const removeCriterion = (index: number) => {
    setCriteria((prev) => prev.filter((_, i) => i !== index))
  }

  const submit = async (publish: boolean) => {
    const n: Record<string, string> = {}
    if (!title.trim()) n.title = "Vui lòng nhập tiêu đề công việc."
    if (desc.trim().length < 20) n.desc = "Mô tả công việc cần ít nhất 20 ký tự."
    if (!address.trim()) n.address = "Vui lòng nhập địa chỉ làm việc."
    if (salary <= 0) n.salary = "Mức lương theo giờ phải lớn hơn 0."
    if (shifts.length === 0) n.shift = "Vui lòng thêm ít nhất 1 ca làm việc cụ thể."

    setErr(n)
    if (Object.keys(n).length > 0) return

    setSubmitting(true)
    setMsg("")

    try {
      if (id) {
        // Update Job
        await recruitersApi.updateJob(id, {
          categoryId,
          title: title.trim(),
          description: desc.trim(),
          requirements: req.trim() || null,
          urgent,
          address: address.trim(),
          salary,
          expiredAtUtc: deadline ? new Date(deadline).toISOString() : null,
          publishNow: publish,
          shifts: shifts.map((s) => ({
            workDate: s.workDate,
            startTime: s.startTime,
            endTime: s.endTime,
            vacancies: s.vacancies,
          })),
          candidateCriteria: criteria.map((c) => ({
            criterionName: c.criterionName,
            criterionValue: c.criterionValue,
            isRequired: c.isRequired,
          })),
        })
      } else {
        // Create Job
        await recruitersApi.createJob({
          categoryId,
          title: title.trim(),
          description: desc.trim(),
          requirements: req.trim() || null,
          urgent,
          address: address.trim(),
          salary,
          expiredAtUtc: deadline ? new Date(deadline).toISOString() : null,
          publishNow: publish,
          shifts: shifts.map((s) => ({
            workDate: s.workDate,
            startTime: s.startTime,
            endTime: s.endTime,
            vacancies: s.vacancies,
          })),
          candidateCriteria: criteria.map((c) => ({
            criterionName: c.criterionName,
            criterionValue: c.criterionValue,
            isRequired: c.isRequired,
          })),
        })
      }

      window.location.hash = "#/r/jobs"
    } catch (e) {
      setMsg(getErrorMessage(e))
    } finally {
      setSubmitting(false)
    }
  }

  if (loading) {
    return (
      <RecruiterShell active="jobs" title="Đang tải dữ liệu...">
        <div className="py-20 text-center text-ink-soft">Đang nạp thông tin tin tuyển dụng...</div>
      </RecruiterShell>
    )
  }

  const isOpen = existingJob?.status === "Open"

  return (
    <RecruiterShell
      active="jobs"
      title={id ? "Chỉnh sửa tin tuyển dụng" : "Đăng tin tuyển dụng theo ca"}
      intro={
        id
          ? `Mã công việc: #${id} • Trạng thái: ${existingJob?.status || "Draft"}`
          : "Thiết lập các ca làm việc và tiêu chí sàng lọc AI để tuyển đúng sinh viên."
      }
    >
      <form noValidate onSubmit={(e) => e.preventDefault()} className="space-y-6">
        {/* Khối 1: Thông tin chung */}
        <Card title="1. Thông tin chung & Địa điểm">
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="sm:col-span-2">
              <Field
                label="Tiêu đề công việc *"
                placeholder="VD: Tuyển nhân viên phục vụ ca linh hoạt cho quán cà phê"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                error={err.title}
              />
            </div>

            <label className="block">
              <span className="mb-1.5 block text-sm font-semibold">Ngành nghề tuyển dụng *</span>
              <select
                value={categoryId}
                onChange={(e) => setCategoryId(Number(e.target.value))}
                className={areaCls}
              >
                {categoriesList.length > 0
                  ? categoriesList.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.name}
                      </option>
                    ))
                  : defaultCategories.map((c, i) => (
                      <option key={c} value={i + 1}>
                        {c}
                      </option>
                    ))}
              </select>
            </label>

            <label className="block">
              <span className="mb-1.5 block text-sm font-semibold">Khu vực quận / huyện</span>
              <select
                value={district}
                onChange={(e) => setDistrict(e.target.value)}
                className={areaCls}
              >
                {districts.map((d) => (
                  <option key={d}>{d}</option>
                ))}
              </select>
            </label>

            <div className="sm:col-span-2">
              <Field
                label="Địa chỉ nơi làm việc cụ thể *"
                placeholder="VD: Số 123 Đường Cầu Giấy, Phường Quan Hoa, Quận Cầu Giấy, Hà Nội"
                value={address}
                onChange={(e) => setAddress(e.target.value)}
                error={err.address}
              />
            </div>

            <label className="block sm:col-span-2">
              <span className="mb-1.5 block text-sm font-semibold">Mô tả công việc & Nhiệm vụ *</span>
              <textarea
                rows={4}
                placeholder="Mô tả cụ thể các nhiệm vụ sinh viên sẽ thực hiện trong ca làm việc..."
                value={desc}
                onChange={(e) => setDesc(e.target.value)}
                className={areaCls}
              />
              {err.desc && <span className="mt-1 block text-xs text-danger">{err.desc}</span>}
            </label>

            <label className="block sm:col-span-2">
              <span className="mb-1.5 block text-sm font-semibold">Yêu cầu khác đối với sinh viên</span>
              <textarea
                rows={3}
                placeholder="Trang phục, tác phong, tính đúng giờ, kỹ năng giao tiếp..."
                value={req}
                onChange={(e) => setReq(e.target.value)}
                className={areaCls}
              />
            </label>

            <Field
              label="Mức lương theo giờ (VNĐ/giờ) *"
              type="number"
              min={10000}
              step={1000}
              value={salary}
              onChange={(e) => setSalary(Number(e.target.value))}
              error={err.salary}
            />

            <Field
              label="Hạn chót nhận hồ sơ"
              type="date"
              value={deadline}
              onChange={(e) => setDeadline(e.target.value)}
            />
          </div>

          <label className="mt-5 flex cursor-pointer items-center gap-3 text-sm">
            <input
              type="checkbox"
              checked={urgent}
              onChange={(e) => setUrgent(e.target.checked)}
              className="size-4 accent-[var(--color-brand)]"
            />
            <span>
              <b>Tuyển gấp</b> — Tin được gắn huy hiệu nổi bật và ưu tiên xuất hiện đầu danh sách việc làm.
            </span>
          </label>
        </Card>

        {/* Khối 2: Danh sách ca làm việc (JobTimeSlots) */}
        <Card
          title={`2. Ca làm việc cụ thể (JobTimeSlots) — ${shifts.length} ca`}
          aside={
            <span className="text-xs font-semibold text-ink-soft">
              Tổng chỉ tiêu: {shifts.reduce((acc, s) => acc + s.vacancies, 0)} sinh viên
            </span>
          }
        >
          <p className="mb-4 text-xs text-ink-soft">
            Mỗi công việc có thể chia thành nhiều ca trong ngày hoặc trong tuần. Sinh viên sẽ nộp đơn vào từng ca cụ thể.
          </p>

          {/* Form thêm ca nhanh */}
          <div className="rounded-2xl border border-rule bg-snow p-4">
            <h4 className="mb-3 text-sm font-bold text-navy">+ Thêm ca làm việc mới</h4>
            <div className="grid gap-3 sm:grid-cols-4 sm:items-end">
              <div>
                <label className="block text-xs font-semibold text-ink-soft mb-1">Ngày làm việc</label>
                <input
                  type="date"
                  min={new Date().toISOString().slice(0, 10)}
                  value={newShiftDate}
                  onChange={(e) => setNewShiftDate(e.target.value)}
                  className={`${areaCls} !py-1.5 text-sm`}
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-ink-soft mb-1">Bắt đầu</label>
                <input
                  type="time"
                  value={newShiftStart}
                  onChange={(e) => setNewShiftStart(e.target.value)}
                  className={`${areaCls} !py-1.5 text-sm`}
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-ink-soft mb-1">Kết thúc</label>
                <input
                  type="time"
                  value={newShiftEnd}
                  onChange={(e) => setNewShiftEnd(e.target.value)}
                  className={`${areaCls} !py-1.5 text-sm`}
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-ink-soft mb-1">Cần tuyển (người)</label>
                <div className="flex gap-2">
                  <input
                    type="number"
                    min={1}
                    value={newShiftVacancies}
                    onChange={(e) => setNewShiftVacancies(Number(e.target.value))}
                    className={`${areaCls} !py-1.5 text-sm w-20`}
                  />
                  <Button variant="ghost" onClick={addShift} className="!py-1.5 text-xs">
                    Thêm ca
                  </Button>
                </div>
              </div>
            </div>
            {err.shift && <p className="mt-2 text-xs font-semibold text-danger">{err.shift}</p>}
          </div>

          {/* Danh sách ca đã thêm */}
          {shifts.length > 0 ? (
            <div className="mt-4 divide-y divide-rule rounded-2xl border border-rule bg-white">
              {shifts.map((s, idx) => (
                <div key={idx} className="flex flex-wrap items-center justify-between gap-3 p-3.5">
                  <div className="flex items-center gap-3">
                    <span className="grid size-8 place-items-center rounded-xl bg-sky font-mono text-xs font-bold text-brand">
                      #{idx + 1}
                    </span>
                    <div>
                      <p className="text-sm font-bold text-navy">
                        {new Date(s.workDate).toLocaleDateString("vi-VN", {
                          weekday: "short",
                          day: "2-digit",
                          month: "2-digit",
                          year: "numeric",
                        })}
                      </p>
                      <p className="text-xs text-ink-soft font-mono">
                        ⏰ {s.startTime.slice(0, 5)} - {s.endTime.slice(0, 5)}
                      </p>
                    </div>
                  </div>
                  <div className="flex items-center gap-3">
                    <span className="rounded-full bg-mint px-3 py-1 text-xs font-bold text-[#12793a]">
                      Chỉ tiêu: {s.vacancies} người
                    </span>
                    <button
                      type="button"
                      onClick={() => removeShift(idx)}
                      className="rounded-lg p-1.5 text-ink-soft hover:bg-danger/10 hover:text-danger"
                      title="Xóa ca làm này"
                    >
                      <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2">
                        <path d="M3 6h18m-2 0v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />
                      </svg>
                    </button>
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <p className="mt-4 text-center text-xs text-danger">Chưa có ca làm việc nào. Bắt buộc thêm ít nhất 1 ca.</p>
          )}
        </Card>

        {/* Khối 3: Tiêu chí sàng lọc AI */}
        <Card
          title={`3. Tiêu chí Sàng lọc Tự động AI (Gemini Screening) — ${criteria.length} tiêu chí`}
          aside={
            <span className="rounded-full bg-lilac/70 px-3 py-1 text-xs font-bold text-[#5b34c9]">
              ✨ AI Powered
            </span>
          }
        >
          <p className="mb-4 text-xs text-ink-soft">
            Khi sinh viên nộp đơn, mô hình AI Gemini sẽ tự động đọc CV và hồ sơ để chấm từng tiêu chí này theo các nhãn
            <b> MATCH</b>, <b>NO_MATCH</b> hoặc <b>UNKNOWN</b> kèm phân tích khách quan cho bạn.
          </p>

          {/* Form thêm tiêu chí */}
          <div className="rounded-2xl border border-rule bg-snow p-4">
            <h4 className="mb-3 text-sm font-bold text-navy">+ Thêm tiêu chí sàng lọc</h4>
            <div className="space-y-3">
              <div className="grid gap-3 sm:grid-cols-[1fr_auto]">
                <Field
                  label="Tên tiêu chí"
                  placeholder="VD: Kỹ năng ngoại ngữ, Kinh nghiệm Barista, Thái độ làm việc..."
                  value={newCritName}
                  onChange={(e) => setNewCritName(e.target.value)}
                />
                <label className="flex items-center gap-2 pb-2 text-sm font-semibold">
                  <input
                    type="checkbox"
                    checked={newCritRequired}
                    onChange={(e) => setNewCritRequired(e.target.checked)}
                    className="size-4 accent-[var(--color-brand)]"
                  />
                  <span>Bắt buộc (Mandatory)</span>
                </label>
              </div>

              <div>
                <label className="block text-xs font-semibold text-ink-soft mb-1">
                  Mô tả mong muốn chi tiết (để AI đối chiếu CV)
                </label>
                <div className="flex gap-2">
                  <input
                    type="text"
                    placeholder="VD: Có ít nhất 6 tháng kinh nghiệm pha chế hoặc chứng chỉ Barista chuyên nghiệp."
                    value={newCritValue}
                    onChange={(e) => setNewCritValue(e.target.value)}
                    className={`${areaCls} !py-1.5 text-sm flex-1`}
                  />
                  <Button variant="ghost" onClick={addCriterion} className="!py-1.5 text-xs">
                    Thêm tiêu chí
                  </Button>
                </div>
              </div>
            </div>
            {err.crit && <p className="mt-2 text-xs font-semibold text-danger">{err.crit}</p>}
          </div>

          {/* Danh sách tiêu chí đã thêm */}
          {criteria.length > 0 && (
            <div className="mt-4 space-y-2">
              {criteria.map((c, idx) => (
                <div
                  key={idx}
                  className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-white p-3.5"
                >
                  <div className="min-w-0 flex-1">
                    <div className="flex items-center gap-2">
                      <span className="font-bold text-navy text-sm">{c.criterionName}</span>
                      <span
                        className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                          c.isRequired ? "bg-pink text-[#b4235a]" : "bg-sky text-brand"
                        }`}
                      >
                        {c.isRequired ? "Bắt buộc" : "Ưu tiên"}
                      </span>
                    </div>
                    <p className="mt-1 text-xs text-ink-soft leading-relaxed">🎯 {c.criterionValue}</p>
                  </div>
                  <button
                    type="button"
                    onClick={() => removeCriterion(idx)}
                    className="rounded-lg p-1.5 text-ink-soft hover:bg-danger/10 hover:text-danger"
                    title="Xóa tiêu chí này"
                  >
                    <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2">
                      <path d="M3 6h18m-2 0v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />
                    </svg>
                  </button>
                </div>
              ))}
            </div>
          )}
        </Card>

        {msg && (
          <p role="alert" className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger font-medium">
            ⚠️ {msg}
          </p>
        )}

        {/* Action Buttons */}
        <div className="flex flex-wrap items-center gap-3 pt-2">
          {!isOpen && (
            <Button disabled={submitting} onClick={() => submit(true)}>
              {submitting ? "Đang xử lý..." : "Xuất bản tin ngay (Open)"}
            </Button>
          )}

          <Button
            variant={isOpen ? "primary" : "ghost"}
            disabled={submitting}
            onClick={() => submit(false)}
          >
            {submitting ? "Đang lưu..." : isOpen ? "Lưu thay đổi" : "Lưu bản nháp (Draft)"}
          </Button>

          <a href="#/r/jobs" className="self-center px-4 py-2 text-sm font-semibold text-ink-soft hover:text-brand">
            Hủy bỏ
          </a>
        </div>
      </form>
    </RecruiterShell>
  )
}
