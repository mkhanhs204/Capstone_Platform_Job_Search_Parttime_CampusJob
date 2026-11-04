import { useEffect, useState } from "react"
import { RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { categories as defaultCategories } from "../../data"
import {
  categoriesApi,
  type CategoryDto,
  getErrorMessage,
  normalizeJobStatus,
  recruitersApi,
  type CreateJobSkillPayload,
  type RecruiterJobDetailDto,
} from "../../api"
import { useStore, ractions } from "../../store"

interface SelectedSkill {
  skillId: number
  skillName: string
  minimumLevel: "BEGINNER" | "INTERMEDIATE" | "ADVANCED"
}

interface ShiftFormItem {
  id?: number
  workDate: string
  startTime: string
  endTime: string
  vacancies: number
  hasApplications?: boolean
  confirmedCount?: number
  activeOfferedCount?: number
  totalApplications?: number
}

interface CriterionFormItem {
  id?: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

const AVAILABLE_SKILLS = [
  { id: 1, name: "Giao tiếp tiếng Anh" },
  { id: 2, name: "Pha chế cơ bản" },
  { id: 3, name: "Tin học văn phòng" },
  { id: 4, name: "Làm việc nhóm" },
]

export default function JobForm({ id }: { id?: number }) {
  const { recruiter: r } = useStore()

  const [categoriesList, setCategoriesList] = useState<CategoryDto[]>([])
  const [loading, setLoading] = useState(Boolean(id))
  const [submitting, setSubmitting] = useState(false)
  const [existingJob, setExistingJob] = useState<RecruiterJobDetailDto | null>(null)

  // Form Fields
  const [title, setTitle] = useState("")
  const [categoryId, setCategoryId] = useState<number>(1)
  const [address, setAddress] = useState(r.company.address || "")
  const [latitude, setLatitude] = useState<string>("")
  const [longitude, setLongitude] = useState<string>("")
  const [salary, setSalary] = useState<string>("25000")
  const [urgent, setUrgent] = useState(false)
  const [desc, setDesc] = useState("")
  const [req, setReq] = useState("")
  const [deadline, setDeadline] = useState("")

  // Skills (JobRequiredSkills)
  const [selectedSkills, setSelectedSkills] = useState<SelectedSkill[]>([])

  // Shifts (JobTimeSlots)
  const tomorrowStr = new Date(Date.now() + 86400000).toISOString().slice(0, 10)
  const [shifts, setShifts] = useState<ShiftFormItem[]>([
    {
      workDate: tomorrowStr,
      startTime: "08:00:00",
      endTime: "12:00:00",
      vacancies: 2,
    },
  ])

  // New Shift inputs
  const [newShiftDate, setNewShiftDate] = useState(tomorrowStr)
  const [newShiftStart, setNewShiftStart] = useState("08:00")
  const [newShiftEnd, setNewShiftEnd] = useState("12:00")
  const [newShiftVacancies, setNewShiftVacancies] = useState(2)

  // AI Screening Criteria
  const [criteria, setCriteria] = useState<CriterionFormItem[]>([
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

  // Load Quota, Categories & Existing Job if edit
  useEffect(() => {
    let active = true

    ractions.fetchQuota().catch(() => {})

    void categoriesApi
      .getCategories()
      .then((cats) => {
        if (!active) return
        if (cats && cats.length > 0) {
          setCategoriesList(cats)
          if (!id) setCategoryId(cats[0].id)
        }
      })
      .catch(() => {
        // fallback
      })

    if (id) {
      setLoading(true)
      void recruitersApi
        .getJobManageDetail(id)
        .then((job) => {
          if (!active) return
          setExistingJob(job)
          setTitle(job.title)
          setCategoryId(job.categoryId)
          setAddress(job.address)
          if (job.latitude !== undefined && job.latitude !== null && job.longitude !== undefined && job.longitude !== null) {
            setLatitude(String(job.latitude))
            setLongitude(String(job.longitude))
          }
          setSalary(job.salary !== undefined && job.salary !== null ? String(job.salary) : "")
          setUrgent(job.urgent)
          setDesc(job.description)
          setReq(job.requirements || "")
          if (job.expiredAtUtc) {
            setDeadline(job.expiredAtUtc.slice(0, 10))
          }

          // Load existing required skills
          if (job.requiredSkills && job.requiredSkills.length > 0) {
            setSelectedSkills(
              job.requiredSkills.map((s) => ({
                skillId: s.skillId,
                skillName:
                  s.skillName ||
                  AVAILABLE_SKILLS.find((sk) => sk.id === s.skillId)?.name ||
                  `Kỹ năng #${s.skillId}`,
                minimumLevel: (s.minimumLevel === 2 || String(s.minimumLevel).toUpperCase() === "ADVANCED"
                  ? "ADVANCED"
                  : s.minimumLevel === 1 || String(s.minimumLevel).toUpperCase() === "INTERMEDIATE"
                  ? "INTERMEDIATE"
                  : "BEGINNER") as "BEGINNER" | "INTERMEDIATE" | "ADVANCED",
              }))
            )
          } else {
            setSelectedSkills([])
          }

          // Load existing shifts WITH id and application stats preserved!
          if (job.shifts && job.shifts.length > 0) {
            setShifts(
              job.shifts.map((s) => ({
                id: s.id,
                workDate: s.workDate.slice(0, 10),
                startTime: s.startTime.length === 5 ? `${s.startTime}:00` : s.startTime,
                endTime: s.endTime.length === 5 ? `${s.endTime}:00` : s.endTime,
                vacancies: s.vacancies,
                hasApplications: s.hasApplications || s.totalApplications > 0,
                confirmedCount: s.confirmedCount,
                activeOfferedCount: s.activeOfferedCount,
                totalApplications: s.totalApplications,
              }))
            )
          }

          // Load existing criteria WITH id preserved!
          if (job.candidateCriteria) {
            setCriteria(
              job.candidateCriteria.map((c) => ({
                id: c.id,
                criterionName: c.criterionName,
                criterionValue: c.criterionValue,
                isRequired: c.isRequired,
              }))
            )
          }
        })
        .catch((e) => {
          if (!active) return
          setMsg(getErrorMessage(e))
        })
        .finally(() => {
          if (active) setLoading(false)
        })
    }

    return () => {
      active = false
    }
  }, [id])

  const jobHasApplications = Boolean(
    existingJob && existingJob.shifts?.some((s) => s.hasApplications || s.totalApplications > 0)
  )
  const isExistingOpenJob = Boolean(existingJob && normalizeJobStatus(existingJob.status) === "Open")

  // Skills handlers
  const toggleSkill = (skill: { id: number; name: string }) => {
    setSelectedSkills((prev) => {
      const exists = prev.find((s) => s.skillId === skill.id)
      if (exists) {
        return prev.filter((s) => s.skillId !== skill.id)
      }
      return [...prev, { skillId: skill.id, skillName: skill.name, minimumLevel: "BEGINNER" }]
    })
  }

  const updateSkillLevel = (skillId: number, level: "BEGINNER" | "INTERMEDIATE" | "ADVANCED") => {
    setSelectedSkills((prev) =>
      prev.map((s) => (s.skillId === skillId ? { ...s, minimumLevel: level } : s))
    )
  }

  const removeSkill = (skillId: number) => {
    setSelectedSkills((prev) => prev.filter((s) => s.skillId !== skillId))
  }

  // Shift handlers
  const addShift = () => {
    const todayStr = new Date().toISOString().slice(0, 10)
    if (!newShiftDate) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn ngày làm việc." }))
      return
    }
    if (newShiftDate < todayStr) {
      setErr((prev) => ({ ...prev, shift: "Ngày làm việc không được nằm trong quá khứ." }))
      return
    }
    if (!newShiftStart || !newShiftEnd) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn giờ bắt đầu và giờ kết thúc." }))
      return
    }
    const normStart = newShiftStart.length === 5 ? `${newShiftStart}:00` : newShiftStart
    const normEnd = newShiftEnd.length === 5 ? `${newShiftEnd}:00` : newShiftEnd
    if (normStart >= normEnd) {
      setErr((prev) => ({ ...prev, shift: "Giờ kết thúc phải lớn hơn giờ bắt đầu trong cùng ngày." }))
      return
    }
    if (newShiftVacancies < 1) {
      setErr((prev) => ({ ...prev, shift: "Số lượng tuyển tối thiểu là 1 người." }))
      return
    }

    // Check overlap with existing shifts on the same date: Start1 < End2 && Start2 < End1
    const overlapping = shifts.find(
      (s) => s.workDate === newShiftDate && s.startTime < normEnd && normStart < s.endTime
    )
    if (overlapping) {
      setErr((prev) => ({
        ...prev,
        shift: `Khung giờ ${normStart.slice(0, 5)} - ${normEnd.slice(0, 5)} bị giao nhau với ca đã có (${overlapping.startTime.slice(0, 5)} - ${overlapping.endTime.slice(0, 5)}) trong ngày ${newShiftDate}.`,
      }))
      return
    }

    setShifts((prev) => [
      ...prev,
      {
        workDate: newShiftDate,
        startTime: normStart,
        endTime: normEnd,
        vacancies: newShiftVacancies,
      },
    ])
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  const updateShiftVacancies = (index: number, newVac: number) => {
    setShifts((prev) =>
      prev.map((s, i) => {
        if (i !== index) return s
        const minVac = Math.max(1, (s.confirmedCount ?? 0) + (s.activeOfferedCount ?? 0))
        return { ...s, vacancies: Math.max(minVac, newVac) }
      })
    )
  }

  const removeShift = (index: number) => {
    const target = shifts[index]
    if (target?.hasApplications) {
      setErr((prev) => ({
        ...prev,
        shift: "Không thể xóa ca làm việc đã có ứng viên nộp đơn (chỉ được phép điều chỉnh số lượng chỉ tiêu).",
      }))
      return
    }
    setShifts((prev) => prev.filter((_, i) => i !== index))
  }

  // Criteria handlers
  const addCriterion = () => {
    if (jobHasApplications) return
    if (criteria.length >= 5) {
      setErr((prev) => ({ ...prev, crit: "Mỗi tin tuyển dụng chỉ được thiết lập tối đa 5 tiêu chí AI." }))
      return
    }
    const trimmedName = newCritName.trim()
    const trimmedVal = newCritValue.trim()
    if (!trimmedName) {
      setErr((prev) => ({ ...prev, crit: "Vui lòng nhập tên tiêu chí." }))
      return
    }
    if (trimmedName.length > 150) {
      setErr((prev) => ({ ...prev, crit: "Tên tiêu chí không được vượt quá 150 ký tự." }))
      return
    }
    if (!trimmedVal) {
      setErr((prev) => ({ ...prev, crit: "Vui lòng nhập mô tả chi tiết tiêu chí để AI đối chiếu." }))
      return
    }
    if (trimmedVal.length > 500) {
      setErr((prev) => ({ ...prev, crit: "Mô tả tiêu chí không được vượt quá 500 ký tự." }))
      return
    }
    const isDuplicate = criteria.some(
      (c) => c.criterionName.trim().toLowerCase() === trimmedName.toLowerCase()
    )
    if (isDuplicate) {
      setErr((prev) => ({ ...prev, crit: `Tiêu chí "${trimmedName}" đã tồn tại trong danh sách.` }))
      return
    }

    setCriteria((prev) => [
      ...prev,
      {
        criterionName: trimmedName,
        criterionValue: trimmedVal,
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
    if (jobHasApplications) return
    setCriteria((prev) => prev.filter((_, i) => i !== index))
  }

  const submit = async (publish: boolean) => {
    const n: Record<string, string> = {}
    if (!title.trim()) n.title = "Vui lòng nhập tiêu đề công việc."
    else if (title.trim().length > 150) n.title = "Tiêu đề công việc không được vượt quá 150 ký tự."

    if (desc.trim().length < 20) n.desc = "Mô tả công việc cần ít nhất 20 ký tự."

    if (!address.trim()) n.address = "Vui lòng nhập địa chỉ làm việc."
    else if (address.trim().length > 255) n.address = "Địa chỉ làm việc không được vượt quá 255 ký tự."

    const parsedSalary = salary.trim() === "" ? null : Number(salary)
    if (parsedSalary !== null && (Number.isNaN(parsedSalary) || parsedSalary < 0)) {
      n.salary = "Mức lương theo giờ phải lớn hơn hoặc bằng 0 (hoặc để trống nếu thỏa thuận)."
    }

    const hasLat = latitude.trim() !== ""
    const hasLng = longitude.trim() !== ""
    let parsedLat: number | null = null
    let parsedLng: number | null = null
    if (hasLat !== hasLng) {
      n.gps = "Vui lòng nhập đầy đủ cả Vĩ độ (Latitude) và Kinh độ (Longitude), hoặc để trống cả hai."
    } else if (hasLat && hasLng) {
      parsedLat = Number(latitude)
      parsedLng = Number(longitude)
      if (Number.isNaN(parsedLat) || parsedLat < -90 || parsedLat > 90) {
        n.gps = "Vĩ độ (Latitude) phải nằm trong khoảng từ -90 đến 90."
      } else if (Number.isNaN(parsedLng) || parsedLng < -180 || parsedLng > 180) {
        n.gps = "Kinh độ (Longitude) phải nằm trong khoảng từ -180 đến 180."
      }
    }

    if (shifts.length === 0) {
      n.shift = "Vui lòng thêm ít nhất 1 ca làm việc cụ thể."
    } else {
      // Check overlap across all shifts on the same date
      const byDate = new Map<string, ShiftFormItem[]>()
      for (const s of shifts) {
        const list = byDate.get(s.workDate) || []
        list.push(s)
        byDate.set(s.workDate, list)
      }
      for (const [dateKey, list] of byDate.entries()) {
        const sorted = [...list].sort((a, b) => a.startTime.localeCompare(b.startTime))
        for (let i = 0; i < sorted.length - 1; i++) {
          if (sorted[i].startTime < sorted[i + 1].endTime && sorted[i + 1].startTime < sorted[i].endTime) {
            n.shift = `Hai ca làm việc trong ngày ${dateKey} bị trùng khung giờ (${sorted[i].startTime.slice(0, 5)}-${sorted[i].endTime.slice(0, 5)} và ${sorted[i + 1].startTime.slice(0, 5)}-${sorted[i + 1].endTime.slice(0, 5)}).`
            break
          }
        }
      }
    }

    if (criteria.length > 5) {
      n.crit = "Tối đa 5 tiêu chí sàng lọc AI cho mỗi tin tuyển dụng."
    }

    setErr(n)
    if (Object.keys(n).length > 0) return

    setSubmitting(true)
    setMsg("")

    const skillsPayload: CreateJobSkillPayload[] = selectedSkills.map((s) => ({
      skillId: s.skillId,
      minimumLevel: s.minimumLevel === "ADVANCED" ? 2 : s.minimumLevel === "INTERMEDIATE" ? 1 : 0,
    }))

    // Convert deadline YYYY-MM-DD to end-of-day UTC ISO string so it is always in the future
    const expiredIso = deadline ? new Date(`${deadline}T23:59:59`).toISOString() : null

    try {
      if (id) {
        // Update Job (preserve shift.id and criterion.id!)
        await recruitersApi.updateJob(id, {
          categoryId,
          title: title.trim(),
          description: desc.trim(),
          requirements: req.trim() || null,
          urgent,
          address: address.trim(),
          latitude: parsedLat,
          longitude: parsedLng,
          salary: parsedSalary,
          expiredAtUtc: expiredIso,
          publishNow: publish,
          requiredSkills: skillsPayload,
          shifts: shifts.map((s) => ({
            id: s.id,
            workDate: s.workDate,
            startTime: s.startTime.length === 5 ? `${s.startTime}:00` : s.startTime,
            endTime: s.endTime.length === 5 ? `${s.endTime}:00` : s.endTime,
            vacancies: s.vacancies,
          })),
          candidateCriteria: criteria.map((c) => ({
            id: c.id,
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
          latitude: parsedLat,
          longitude: parsedLng,
          salary: parsedSalary,
          expiredAtUtc: expiredIso,
          publishNow: publish,
          requiredSkills: skillsPayload,
          shifts: shifts.map((s) => ({
            workDate: s.workDate,
            startTime: s.startTime.length === 5 ? `${s.startTime}:00` : s.startTime,
            endTime: s.endTime.length === 5 ? `${s.endTime}:00` : s.endTime,
            vacancies: s.vacancies,
          })),
          candidateCriteria: criteria.map((c) => ({
            criterionName: c.criterionName,
            criterionValue: c.criterionValue,
            isRequired: c.isRequired,
          })),
        })
      }

      window.location.hash = id ? `#/r/job/${id}` : "#/r/jobs"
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

  return (
    <RecruiterShell
      active="new"
      title={id ? `Chỉnh sửa: ${existingJob?.title || title}` : "Đăng tin tuyển dụng theo ca"}
      intro="Nhập thông tin chi tiết về vị trí, các ca làm việc cụ thể, kỹ năng cần thiết và tiêu chí sàng lọc tự động bằng AI."
    >
      {/* Thanh thông tin Số dư Quota hiện tại (SRS 7.2) */}
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-white px-5 py-3.5 text-sm shadow-sm">
        <div className="flex flex-wrap items-center gap-4">
          <span className="font-semibold text-navy">Số dư lượt đăng tin của bạn:</span>
          <span className="rounded-full bg-mint px-3 py-1 text-xs font-bold text-[#12793a]">
            Lượt tin thường: {r?.quota?.normal ?? 0}
          </span>
          <span className="rounded-full bg-pink/30 px-3 py-1 text-xs font-bold text-[#b4235a]">
            Lượt tin gấp: {r?.quota?.urgent ?? 0}
          </span>
        </div>
        <a href="#/r/packages" className="text-xs font-bold text-brand hover:underline">
          + Mua thêm gói đăng tin
        </a>
      </div>

      <form
        onSubmit={(e) => {
          e.preventDefault()
          void submit(true)
        }}
        className="space-y-6"
      >
        {msg && (
          <div className="rounded-2xl border border-danger/30 bg-danger/10 p-4 text-sm font-semibold text-danger">
            ⚠️ {msg}
          </div>
        )}

        {/* Khối 1: Thông tin cơ bản */}
        <Card title="1. Thông tin chung về vị trí">
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="sm:col-span-2">
              <Field
                label={`Tiêu đề công việc * (${title.length}/150)`}
                placeholder="VD: Tuyển nhân viên phục vụ ca linh hoạt cho quán cà phê"
                maxLength={150}
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                error={err.title}
              />
            </div>

            <div className="sm:col-span-2">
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
            </div>

            <div className="sm:col-span-2">
              <Field
                label={`Địa chỉ nơi làm việc cụ thể * (${address.length}/255)`}
                placeholder="Số nhà, tên đường, phường/xã, quận/huyện, thành phố"
                maxLength={255}
                value={address}
                onChange={(e) => setAddress(e.target.value)}
                error={err.address}
              />
            </div>

            {/* Tọa độ GPS tùy chọn */}
            <div className="sm:col-span-2 rounded-2xl border border-rule bg-snow p-4">
              <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
                <span className="text-xs font-bold uppercase tracking-wider text-ink-soft">
                  📍 Tọa độ GPS bản đồ (Tùy chọn — hỗ trợ tìm việc theo bán kính)
                </span>
                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={() => {
                      setLatitude("10.8411")
                      setLongitude("106.8099")
                    }}
                    className="rounded-lg border border-rule bg-white px-2.5 py-1 text-xs font-semibold text-brand hover:bg-sky"
                  >
                    Mẫu TP.HCM (Khu CNC)
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setLatitude("21.0285")
                      setLongitude("105.8542")
                    }}
                    className="rounded-lg border border-rule bg-white px-2.5 py-1 text-xs font-semibold text-brand hover:bg-sky"
                  >
                    Mẫu Hà Nội
                  </button>
                  {(latitude || longitude) && (
                    <button
                      type="button"
                      onClick={() => {
                        setLatitude("")
                        setLongitude("")
                      }}
                      className="rounded-lg border border-rule bg-white px-2.5 py-1 text-xs font-semibold text-danger hover:bg-red-50"
                    >
                      Xóa tọa độ
                    </button>
                  )}
                </div>
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <input
                  type="number"
                  step="any"
                  placeholder="Vĩ độ / Latitude (-90 đến 90), VD: 10.8411"
                  value={latitude}
                  onChange={(e) => setLatitude(e.target.value)}
                  className={`${areaCls} !py-2 text-xs bg-white`}
                />
                <input
                  type="number"
                  step="any"
                  placeholder="Kinh độ / Longitude (-180 đến 180), VD: 106.8099"
                  value={longitude}
                  onChange={(e) => setLongitude(e.target.value)}
                  className={`${areaCls} !py-2 text-xs bg-white`}
                />
              </div>
              {err.gps && <p className="mt-1.5 text-xs font-semibold text-danger">{err.gps}</p>}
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
              <span className="mb-1.5 block text-sm font-semibold">Yêu cầu khác đối với sinh viên (Tùy chọn)</span>
              <textarea
                rows={3}
                placeholder="Trang phục, tác phong, tính đúng giờ, kỹ năng giao tiếp..."
                value={req}
                onChange={(e) => setReq(e.target.value)}
                className={areaCls}
              />
            </label>

            <Field
              label="Mức lương theo giờ (VNĐ/giờ) — Để trống nếu thỏa thuận"
              type="number"
              min={0}
              step={1000}
              placeholder="VD: 25000"
              value={salary}
              onChange={(e) => setSalary(e.target.value)}
              error={err.salary}
            />

            <Field
              label="Hạn chót nhận hồ sơ (Tùy chọn)"
              type="date"
              min={new Date().toISOString().slice(0, 10)}
              value={deadline}
              onChange={(e) => setDeadline(e.target.value)}
            />
          </div>

          <label className="mt-5 flex cursor-pointer items-center gap-3 rounded-2xl border border-sun/60 bg-sun/15 p-4 text-sm">
            <input
              type="checkbox"
              checked={urgent}
              onChange={(e) => setUrgent(e.target.checked)}
              className="size-4 accent-[var(--color-brand)]"
            />
            <span>
              <b className="text-navy">Đánh dấu Tuyển gấp (Urgent)</b> — Tin được gắn huy hiệu nổi bật và ưu tiên xuất hiện đầu danh sách việc làm (Sử dụng 1 lượt tin gấp khi xuất bản).
            </span>
          </label>
        </Card>

        {/* Khối 2: Kỹ năng yêu cầu */}
        <Card
          title="2. Kỹ năng yêu cầu từ danh mục"
          aside={
            <span className="rounded-full bg-snow px-3 py-1 text-xs font-semibold text-ink-soft">
              Đã chọn {selectedSkills.length} kỹ năng
            </span>
          }
        >
          <p className="mb-4 text-xs text-ink-soft">
            Chọn các kỹ năng cố định từ danh mục hệ thống kèm cấp độ tối thiểu để tự động đối chiếu với hồ sơ sinh viên.
          </p>

          <div className="mb-4">
            <span className="mb-2.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
              Danh mục kỹ năng hệ thống (Bấm để chọn / bỏ chọn):
            </span>
            <div className="flex flex-wrap gap-2.5">
              {AVAILABLE_SKILLS.map((sk) => {
                const isSelected = selectedSkills.some((s) => s.skillId === sk.id)
                return (
                  <button
                    key={sk.id}
                    type="button"
                    onClick={() => toggleSkill(sk)}
                    className={`inline-flex items-center gap-1.5 rounded-full px-4 py-1.5 text-xs font-semibold transition ${
                      isSelected
                        ? "bg-brand text-white shadow-sm"
                        : "border border-rule bg-white text-navy hover:bg-mist"
                    }`}
                  >
                    <span>{isSelected ? "✓" : "+"}</span>
                    <span>{sk.name}</span>
                  </button>
                )
              })}
            </div>
          </div>

          {selectedSkills.length > 0 ? (
            <div className="mt-4 space-y-2.5">
              <span className="block text-xs font-bold uppercase tracking-wider text-ink-soft">
                Cấp độ tối thiểu yêu cầu:
              </span>
              <div className="divide-y divide-rule rounded-2xl border border-rule bg-snow px-4 py-2">
                {selectedSkills.map((sk) => (
                  <div
                    key={sk.skillId}
                    className="flex flex-wrap items-center justify-between gap-3 py-2.5"
                  >
                    <span className="font-semibold text-sm text-navy">{sk.skillName}</span>
                    <div className="flex items-center gap-2.5">
                      <label className="text-xs text-ink-soft">Yêu cầu:</label>
                      <select
                        value={sk.minimumLevel}
                        onChange={(e) =>
                          updateSkillLevel(
                            sk.skillId,
                            e.target.value as "BEGINNER" | "INTERMEDIATE" | "ADVANCED"
                          )
                        }
                        className="rounded-xl border border-rule bg-white px-3 py-1.5 text-xs font-semibold text-navy focus:border-brand focus:outline-none"
                      >
                        <option value="BEGINNER">Cơ bản (Beginner)</option>
                        <option value="INTERMEDIATE">Trung cấp (Intermediate)</option>
                        <option value="ADVANCED">Nâng cao (Advanced)</option>
                      </select>
                      <button
                        type="button"
                        onClick={() => removeSkill(sk.skillId)}
                        className="rounded-lg px-2 py-1 text-xs font-semibold text-danger hover:bg-red-50"
                        title="Xóa kỹ năng này"
                      >
                        Xóa
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </div>
          ) : (
            <div className="rounded-2xl border border-dashed border-rule p-4 text-center text-xs text-ink-soft">
              Chưa chọn kỹ năng nào. Nhấn vào các kỹ năng ở trên nếu công việc có yêu cầu kỹ năng cụ thể.
            </div>
          )}
        </Card>

        {/* Khối 3: Danh sách ca làm việc */}
        <Card
          title="3. Lịch các ca làm việc cụ thể"
          aside={
            <span className="rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand">
              {shifts.length} ca · Tổng chỉ tiêu {shifts.reduce((acc, s) => acc + s.vacancies, 0)} người
            </span>
          }
        >
          <p className="mb-4 text-xs text-ink-soft">
            Mỗi công việc có thể chia thành nhiều ca. Các ca làm việc trong cùng 1 ngày không được trùng khung giờ. Đối với ca đã có sinh viên nộp đơn, ngày/giờ sẽ được khóa cố định và chỉ cho phép điều chỉnh số lượng chỉ tiêu.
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
                <label className="block text-xs font-semibold text-ink-soft mb-1">Số lượng tuyển</label>
                <div className="flex gap-2">
                  <input
                    type="number"
                    min={1}
                    max={100}
                    value={newShiftVacancies}
                    onChange={(e) => setNewShiftVacancies(Number(e.target.value))}
                    className={`${areaCls} !py-1.5 text-sm w-20`}
                  />
                  <Button type="button" onClick={addShift} className="!py-1.5 !px-3 text-xs whitespace-nowrap">
                    Thêm ca
                  </Button>
                </div>
              </div>
            </div>
            {err.shift && <p className="mt-2 text-xs font-semibold text-danger">⚠️ {err.shift}</p>}
          </div>

          {/* Danh sách ca đã tạo */}
          {shifts.length > 0 && (
            <div className="mt-4 divide-y divide-rule rounded-2xl border border-rule bg-white">
              {shifts.map((s, index) => {
                const minVac = Math.max(1, (s.confirmedCount ?? 0) + (s.activeOfferedCount ?? 0))
                return (
                  <div key={s.id ?? `new-${index}`} className="flex flex-wrap items-center justify-between gap-3 p-3.5">
                    <div className="flex flex-wrap items-center gap-3">
                      <span className="rounded-lg bg-sky px-2.5 py-1 text-xs font-bold text-brand">
                        Ca #{index + 1}
                      </span>
                      <span className="font-semibold text-sm text-navy">{s.workDate}</span>
                      <span className="text-xs font-mono text-ink-soft">
                        ⏰ {s.startTime.slice(0, 5)} - {s.endTime.slice(0, 5)}
                      </span>
                      {s.hasApplications && (
                        <span className="rounded-full bg-butter/50 px-2.5 py-0.5 text-[11px] font-bold text-[#8a6a00]">
                          🔒 Đã có {s.totalApplications ?? 1} đơn (Đã chốt: {s.confirmedCount ?? 0}, Giữ chỗ:{" "}
                          {s.activeOfferedCount ?? 0})
                        </span>
                      )}
                    </div>

                    <div className="flex items-center gap-3">
                      <label className="flex items-center gap-1.5 text-xs text-navy">
                        <span>Chỉ tiêu:</span>
                        <input
                          type="number"
                          min={minVac}
                          max={200}
                          value={s.vacancies}
                          onChange={(e) => updateShiftVacancies(index, Number(e.target.value))}
                          className="w-16 rounded-lg border border-rule bg-snow px-2 py-1 text-center text-xs font-bold text-navy"
                        />
                        <span>người</span>
                      </label>

                      {s.hasApplications ? (
                        <span
                          className="text-xs text-ink-soft italic"
                          title="Ca đã có ứng viên nộp đơn nên không thể xóa"
                        >
                          Không thể xóa
                        </span>
                      ) : (
                        <button
                          type="button"
                          onClick={() => removeShift(index)}
                          className="text-xs font-semibold text-danger hover:underline"
                        >
                          Xóa ca
                        </button>
                      )}
                    </div>
                  </div>
                )
              })}
            </div>
          )}
        </Card>

        {/* Khối 4: Tiêu chí sàng lọc ứng viên (Gemini AI Screening Criteria) */}
        <Card
          title="4. Tiêu chí sàng lọc ứng viên bằng Gemini AI"
          aside={
            <span className="inline-flex items-center gap-1 rounded-full bg-violet-100 px-3 py-1 text-xs font-bold text-violet-700">
              ✨ {criteria.length}/5 tiêu chí AI
            </span>
          }
        >
          <p className="mb-4 text-xs text-ink-soft">
            Thiết lập tối đa <b>5 tiêu chí</b> để Gemini AI tự động phân tích CV ứng viên và trả về kết quả đối chiếu (Đạt / Không đạt / Chưa rõ).
          </p>

          {jobHasApplications ? (
            <div className="mb-4 rounded-2xl border border-butter bg-butter/20 p-3.5 text-xs font-semibold text-[#8a6a00]">
              🔒 <b>Bộ tiêu chí AI đã được khóa cố định (Quy tắc BR-23):</b> Tin tuyển dụng này đã có ứng viên nộp hồ sơ nên không thể thêm/sửa/xóa tiêu chí AI nhằm đảm bảo tính công bằng giữa các ứng viên.
            </div>
          ) : (
            /* Form thêm tiêu chí mới */
            <div className="rounded-2xl border border-violet-200 bg-violet-50/50 p-4">
              <h4 className="mb-3 text-sm font-bold text-violet-900">
                + Thêm tiêu chí sàng lọc mới
              </h4>
              <div className="space-y-3">
                <div className="grid gap-3 sm:grid-cols-3">
                  <div className="sm:col-span-2">
                    <label className="block text-xs font-semibold text-ink-soft mb-1">
                      Tên tiêu chí ({newCritName.length}/150) *
                    </label>
                    <input
                      type="text"
                      maxLength={150}
                      placeholder="VD: Kỹ năng ngoại ngữ, Kinh nghiệm Barista, Thái độ làm việc..."
                      value={newCritName}
                      onChange={(e) => setNewCritName(e.target.value)}
                      className={`${areaCls} !py-2 text-sm`}
                    />
                  </div>
                  <div>
                    <label className="block text-xs font-semibold text-ink-soft mb-1">Mức độ ưu tiên</label>
                    <label className="flex items-center gap-2 mt-2 cursor-pointer text-xs font-semibold">
                      <input
                        type="checkbox"
                        checked={newCritRequired}
                        onChange={(e) => setNewCritRequired(e.target.checked)}
                        className="size-4 accent-[var(--color-brand)]"
                      />
                      <span className={newCritRequired ? "text-danger" : "text-ink-soft"}>
                        {newCritRequired ? "Bắt buộc đáp ứng" : "Ưu tiên (Không bắt buộc)"}
                      </span>
                    </label>
                  </div>
                </div>

                <div>
                  <label className="block text-xs font-semibold text-ink-soft mb-1">
                    Mô tả chi tiết tiêu chí để AI Gemini đọc và đối chiếu trong CV ({newCritValue.length}/500) *
                  </label>
                  <textarea
                    rows={2}
                    maxLength={500}
                    placeholder="VD: Ứng viên cần có chứng chỉ IELTS 6.0 trở lên hoặc giao tiếp tiếng Anh cơ bản..."
                    value={newCritValue}
                    onChange={(e) => setNewCritValue(e.target.value)}
                    className={`${areaCls} !py-2 text-sm`}
                  />
                </div>

                <div className="flex justify-end">
                  <Button
                    type="button"
                    onClick={addCriterion}
                    disabled={criteria.length >= 5}
                    className="!py-1.5 !px-4 text-xs"
                  >
                    {criteria.length >= 5 ? "Đã đạt tối đa 5 tiêu chí" : "Thêm tiêu chí AI"}
                  </Button>
                </div>
              </div>
              {err.crit && <p className="mt-2 text-xs font-semibold text-danger">⚠️ {err.crit}</p>}
            </div>
          )}

          {/* Danh sách tiêu chí đã tạo */}
          {criteria.length > 0 && (
            <div className="mt-4 divide-y divide-rule rounded-2xl border border-rule bg-white">
              {criteria.map((c, index) => (
                <div key={c.id ?? `crit-${index}`} className="flex items-start justify-between p-3.5">
                  <div className="space-y-1">
                    <div className="flex items-center gap-2">
                      <span className="font-bold text-sm text-navy">{c.criterionName}</span>
                      <span
                        className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                          c.isRequired
                            ? "bg-red-50 text-danger border border-red-200"
                            : "bg-snow text-ink-soft border border-rule"
                        }`}
                      >
                        {c.isRequired ? "Bắt buộc" : "Ưu tiên"}
                      </span>
                    </div>
                    <p className="text-xs text-ink-soft">{c.criterionValue}</p>
                  </div>
                  {!jobHasApplications && (
                    <button
                      type="button"
                      onClick={() => removeCriterion(index)}
                      className="text-xs font-semibold text-danger hover:underline ml-4"
                    >
                      Xóa
                    </button>
                  )}
                </div>
              ))}
            </div>
          )}
        </Card>

        {/* Nút Submit / Lưu nháp */}
        <div className="flex flex-wrap items-center justify-end gap-3 pt-4">
          <Button
            type="button"
            variant="ghost"
            onClick={() => (window.location.hash = id ? `#/r/job/${id}` : "#/r/jobs")}
            disabled={submitting}
          >
            Hủy bỏ
          </Button>

          {!isExistingOpenJob && (
            <Button
              type="button"
              variant="ghost"
              onClick={() => void submit(false)}
              disabled={submitting}
            >
              {submitting ? "Đang lưu..." : "Lưu bản nháp (Không trừ Quota)"}
            </Button>
          )}

          <Button type="submit" disabled={submitting}>
            {submitting
              ? "Đang xử lý..."
              : id
              ? isExistingOpenJob
                ? "Lưu cập nhật tin tuyển dụng"
                : "Xuất bản tin tuyển dụng"
              : "Đăng tin tuyển dụng ngay"}
          </Button>
        </div>
      </form>
    </RecruiterShell>
  )
}
