import { useEffect, useState, useRef } from "react"
import { RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import LocationPickerModal from "../../components/LocationPickerModal"
import { categories as defaultCategories } from "../../data"
import {
  categoriesApi,
  type CategoryDto,
  getErrorMessage,
  normalizeJobStatus,
  recruitersApi,
  type CreateJobSkillPayload,
  type RecruiterJobDetailDto,
  type SalaryType,
} from "../../api"
import { useStore, ractions } from "../../store"
import {
  formatShiftDurationVi,
  formatShiftTimeRange,
  formatWorkDateVi,
  getNextWorkDateShortVi,
  getOvernightEndPeriodVi,
  getShiftDurationMinutes,
  getShiftIntervalMs,
  isNightShift,
  isOvernightShift,
  MAX_SHIFT_DURATION_MINUTES,
  MIN_SHIFT_DURATION_MINUTES,
  toShortTime,
  toTimeSpanString,
} from "../../utils/shiftTimeHelper"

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
  const [address, setAddress] = useState("")
  const [latitude, setLatitude] = useState<string>("")
  const [longitude, setLongitude] = useState<string>("")
  const [showGps, setShowGps] = useState(false)
  const [isMapModalOpen, setIsMapModalOpen] = useState(false)
  const [geocoding, setGeocoding] = useState(false)
  const [geocodeNotice, setGeocodeNotice] = useState("")
  const addressInputRef = useRef<HTMLInputElement>(null)

  const handleAutoGeocode = async (overrideAddress?: string) => {
    const raw = typeof overrideAddress === "string" ? overrideAddress : address
    const trimmed = raw.trim()
    if (!trimmed) {
      setErr((prev) => ({ ...prev, address: "Vui lòng nhập địa chỉ cụ thể vào ô bên dưới trước khi lấy tọa độ GPS!" }))
      addressInputRef.current?.focus()
      return
    }
    setGeocoding(true)
    setGeocodeNotice("")
    try {
      const res = await recruitersApi.geocodeAddress(trimmed)
      if (res && res.latitude && res.longitude) {
        setLatitude(String(res.latitude))
        setLongitude(String(res.longitude))
        setShowGps(true)
        setGeocodeNotice(`Đã định vị thành công: ${res.latitude.toFixed(4)}, ${res.longitude.toFixed(4)}${res.formattedAddress ? ` (${res.formattedAddress})` : ""}`)
        setErr((prev) => {
          const next = { ...prev }
          delete next.gps
          delete next.address
          return next
        })
      }
    } catch (e) {
      console.warn("Geocoding failed:", e)
      setErr((prev) => ({
        ...prev,
        gps: "Không thể lấy tọa độ tự động. Bạn có thể nhập địa chỉ chi tiết hơn hoặc điền tọa độ thủ công.",
      }))
    } finally {
      setGeocoding(false)
    }
  }

  const handleGetDeviceLocation = () => {
    if (!navigator.geolocation) {
      setErr((prev) => ({ ...prev, gps: "Trình duyệt không hỗ trợ định vị GPS thiết bị." }))
      return
    }
    setGeocoding(true)
    setGeocodeNotice("")
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        const lat = pos.coords.latitude
        const lng = pos.coords.longitude
        setLatitude(String(lat))
        setLongitude(String(lng))
        setShowGps(true)
        setGeocodeNotice(`Đã lấy vị trí GPS thiết bị: ${lat.toFixed(4)}, ${lng.toFixed(4)}`)
        setErr((prev) => {
          const next = { ...prev }
          delete next.gps
          return next
        })
        setGeocoding(false)
      },
      (err) => {
        console.warn("Device geolocation error:", err)
        setErr((prev) => ({ ...prev, gps: "Không thể lấy vị trí từ thiết bị (vui lòng cho phép quyền truy cập GPS)." }))
        setGeocoding(false)
      },
      { timeout: 8000, enableHighAccuracy: true }
    )
  }
  const [salary, setSalary] = useState<string>("")
  const [salaryType, setSalaryType] = useState<SalaryType>("HOURLY")
  const [urgent, setUrgent] = useState(false)
  const [desc, setDesc] = useState("")
  const [req, setReq] = useState("")
  const [deadlineDate, setDeadlineDate] = useState("")
  const [deadlineTime, setDeadlineTime] = useState("23:59")

  // Skills (JobRequiredSkills)
  const [selectedSkills, setSelectedSkills] = useState<SelectedSkill[]>([])

  // Shifts (JobTimeSlots)
  const [shifts, setShifts] = useState<ShiftFormItem[]>([])

  // New Shift inputs - Khởi tạo rỗng, không điền sẵn dữ liệu mẫu
  const [newShiftDate, setNewShiftDate] = useState("")
  const [newShiftStart, setNewShiftStart] = useState("")
  const [newShiftEnd, setNewShiftEnd] = useState("")
  const [newShiftVacancies, setNewShiftVacancies] = useState<number | "">("")

  // AI Screening Criteria
  const [criteria, setCriteria] = useState<CriterionFormItem[]>([])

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
            setShowGps(true)
          }
          setSalary(job.salary !== undefined && job.salary !== null ? String(job.salary) : "")
          if (job.salaryType !== undefined && job.salaryType !== null) {
            const stUpper = String(job.salaryType).toUpperCase()
            if (stUpper === "SHIFT" || stUpper === "1") setSalaryType("SHIFT")
            else if (stUpper === "DAILY" || stUpper === "2") setSalaryType("DAILY")
            else if (stUpper === "MONTHLY" || stUpper === "3") setSalaryType("MONTHLY")
            else setSalaryType("HOURLY")
          }
          setUrgent(job.urgent)
          setDesc(job.description)
          setReq(job.requirements || "")
          if (job.expiredAtUtc) {
            const expDate = new Date(job.expiredAtUtc)
            if (!isNaN(expDate.getTime())) {
              const y = expDate.getFullYear()
              const m = String(expDate.getMonth() + 1).padStart(2, "0")
              const d = String(expDate.getDate()).padStart(2, "0")
              const hh = String(expDate.getHours()).padStart(2, "0")
              const mm = String(expDate.getMinutes()).padStart(2, "0")
              setDeadlineDate(`${y}-${m}-${d}`)
              setDeadlineTime(`${hh}:${mm}`)
            }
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
  const normStatus = existingJob ? normalizeJobStatus(existingJob.status) : null
  const isExistingOpenJob = normStatus === "Open"
  const isExistingClosedOrExpired = normStatus === "Closed" || normStatus === "Expired"
  const totalVacancies = shifts.reduce((acc, s) => acc + s.vacancies, 0)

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

  const formatShiftTimeLabel = (startTime: string, endTime: string) =>
    formatShiftTimeRange(startTime, endTime, " - ")

  // Shift handlers
  const addShift = () => {
    if (shifts.length >= 50) {
      setErr((prev) => ({ ...prev, shift: "Mỗi tin tuyển dụng chỉ được thiết lập tối đa 50 ca làm việc." }))
      return
    }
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
    const normStart = toTimeSpanString(newShiftStart)
    const normEnd = toTimeSpanString(newShiftEnd)
    if (normStart === normEnd) {
      setErr((prev) => ({ ...prev, shift: "Giờ bắt đầu và giờ kết thúc không được trùng nhau." }))
      return
    }
    const durationMinutes = getShiftDurationMinutes(normStart, normEnd)
    if (durationMinutes < MIN_SHIFT_DURATION_MINUTES) {
      setErr((prev) => ({ ...prev, shift: "Thời lượng ca làm việc tối thiểu phải từ 1 tiếng (60 phút) trở lên." }))
      return
    }
    if (durationMinutes > MAX_SHIFT_DURATION_MINUTES) {
      setErr((prev) => ({
        ...prev,
        shift: `Thời lượng ca làm việc không được vượt quá 12 tiếng (hiện tại: ${formatShiftDurationVi(normStart, normEnd)}).`,
      }))
      return
    }
    const vac = typeof newShiftVacancies === "number" ? newShiftVacancies : Number(newShiftVacancies)
    if (!vac || vac < 1 || !Number.isInteger(vac) || vac > 100) {
      setErr((prev) => ({ ...prev, shift: "Số lượng tuyển mỗi ca phải là số nguyên từ 1 đến 100 người." }))
      return
    }

    // Check overlap with existing shifts across real time intervals (including overnight shifts spilling into the next morning)
    const newInterval = getShiftIntervalMs(newShiftDate, normStart, normEnd)
    const overlapping = shifts.find((s) => {
      const existingInterval = getShiftIntervalMs(s.workDate, s.startTime, s.endTime)
      return newInterval.startMs < existingInterval.endMs && existingInterval.startMs < newInterval.endMs
    })
    if (overlapping) {
      setErr((prev) => ({
        ...prev,
        shift: `Khung giờ ${formatShiftTimeLabel(normStart, normEnd)} (${formatWorkDateVi(newShiftDate)}) bị giao nhau với ca đã có ${formatShiftTimeLabel(overlapping.startTime, overlapping.endTime)} (${formatWorkDateVi(overlapping.workDate)}).`,
      }))
      return
    }

    setShifts((prev) => [
      ...prev,
      {
        workDate: newShiftDate,
        startTime: normStart,
        endTime: normEnd,
        vacancies: vac,
      },
    ])
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
    setNewShiftStart("")
    setNewShiftEnd("")
    setNewShiftVacancies("")
  }

  const updateShiftVacancies = (index: number, newVac: number) => {
    if (newVac < 1 || newVac > 100 || !Number.isInteger(newVac)) return
    setShifts((prev) =>
      prev.map((s, i) => {
        if (i !== index) return s
        const minVac = Math.max(1, (s.confirmedCount ?? 0) + (s.activeOfferedCount ?? 0))
        return { ...s, vacancies: Math.min(100, Math.max(minVac, newVac)) }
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
    else if (title.trim().length < 5) n.title = "Tiêu đề công việc cần ít nhất 5 ký tự."
    else if (title.trim().length > 150) n.title = "Tiêu đề công việc không được vượt quá 150 ký tự."

    if (desc.trim().length < 10) n.desc = "Mô tả công việc cần ít nhất 10 ký tự."
    else if (desc.trim().length > 2000) n.desc = "Mô tả công việc không được vượt quá 2000 ký tự."

    if (req.trim().length > 2000) n.req = "Yêu cầu công việc không được vượt quá 2000 ký tự."

    if (!address.trim()) n.address = "Vui lòng nhập địa chỉ làm việc."
    else if (address.trim().length < 5) n.address = "Địa chỉ làm việc cần ít nhất 5 ký tự."
    else if (address.trim().length > 255) n.address = "Địa chỉ làm việc không được vượt quá 255 ký tự."

    const parsedSalary = salary.trim() === "" ? null : Number(salary)
    if (parsedSalary !== null) {
      if (Number.isNaN(parsedSalary) || parsedSalary < 0) {
        n.salary = "Mức lương phải lớn hơn hoặc bằng 0 (hoặc để trống nếu thỏa thuận)."
      } else if (!Number.isInteger(parsedSalary)) {
        n.salary = "Mức lương phải là số nguyên (không có phần thập phân)."
      } else {
        const bounds = {
          HOURLY: { min: 10000, max: 1000000, text: "theo giờ phải nằm trong khoảng từ 10.000 đến 1.000.000 VNĐ." },
          SHIFT: { min: 50000, max: 5000000, text: "theo ca phải nằm trong khoảng từ 50.000 đến 5.000.000 VNĐ." },
          DAILY: { min: 100000, max: 10000000, text: "theo ngày phải nằm trong khoảng từ 100.000 đến 10.000.000 VNĐ." },
          MONTHLY: { min: 1000000, max: 50000000, text: "theo tháng phải nằm trong khoảng từ 1.000.000 đến 50.000.000 VNĐ." },
        }[salaryType] || { min: 10000, max: 1000000, text: "theo giờ phải nằm trong khoảng từ 10.000 đến 1.000.000 VNĐ." }

        if (parsedSalary < bounds.min || parsedSalary > bounds.max) {
          n.salary = `Mức lương ${bounds.text}`
        }
      }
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
    } else if (shifts.length > 50) {
      n.shift = "Mỗi tin tuyển dụng chỉ được thiết lập tối đa 50 ca làm việc."
    } else {
      for (const s of shifts) {
        if (!s.vacancies || s.vacancies < 1 || s.vacancies > 100 || !Number.isInteger(s.vacancies)) {
          n.shift = "Số lượng tuyển mỗi ca phải là số nguyên từ 1 đến 100 người."
          break
        }
      }
      if (!n.shift) {
        // Check overlap across all shifts using real time intervals (including overnight shifts)
        const intervals = shifts
          .map((s) => ({
            shift: s,
            ...getShiftIntervalMs(s.workDate, s.startTime, s.endTime),
          }))
          .sort((a, b) => a.startMs - b.startMs)

        for (let i = 0; i < intervals.length - 1; i++) {
          if (intervals[i].startMs < intervals[i + 1].endMs && intervals[i + 1].startMs < intervals[i].endMs) {
            const s1 = intervals[i].shift
            const s2 = intervals[i + 1].shift
            n.shift = `Hai ca làm việc bị trùng khung giờ (${formatWorkDateVi(s1.workDate)} ${formatShiftTimeLabel(s1.startTime, s1.endTime)} và ${formatWorkDateVi(s2.workDate)} ${formatShiftTimeLabel(s2.startTime, s2.endTime)}).`
            break
          }
        }
      }
    }

    if (criteria.length > 5) {
      n.crit = "Tối đa 5 tiêu chí sàng lọc AI cho mỗi tin tuyển dụng."
    }

    if (isExistingClosedOrExpired) {
      setMsg("Tin tuyển dụng này đã đóng hoặc đã hết hạn nên không thể chỉnh sửa nội dung.")
      return
    }

    if (!id && publish) {
      if (urgent && (r?.quota?.urgent ?? 0) <= 0) {
        setMsg("Bạn đã hết lượt đăng tin tuyển gấp (Số dư: 0). Vui lòng mua thêm gói tin hoặc chuyển về tin thường.")
        return
      }
      if (!urgent && (r?.quota?.normal ?? 0) <= 0) {
        setMsg("Bạn đã hết lượt đăng tin tiêu chuẩn (Số dư: 0). Vui lòng mua thêm gói tin hoặc bấm 'Lưu bản nháp'.")
        return
      }
    }

    setErr(n)
    if (Object.keys(n).length > 0) return

    setSubmitting(true)
    setMsg("")

    const skillsPayload: CreateJobSkillPayload[] = selectedSkills.map((s) => ({
      skillId: s.skillId,
      minimumLevel: s.minimumLevel === "ADVANCED" ? 2 : s.minimumLevel === "INTERMEDIATE" ? 1 : 0,
    }))

    // Chuyển đổi hạn chót (Ngày + Giờ:Phút) sang UTC ISO string
    let expiredIso: string | null = null
    if (deadlineDate) {
      const time = deadlineTime && deadlineTime.trim() ? deadlineTime.trim() : "23:59"
      const d = new Date(`${deadlineDate}T${time.length === 5 ? `${time}:00` : time}`)
      if (!isNaN(d.getTime())) {
        if (d.getTime() <= Date.now()) {
          setErr((prev) => ({ ...prev, deadline: "Hạn chót nhận hồ sơ phải lớn hơn thời điểm hiện tại." }))
          setMsg("Hạn chót nhận hồ sơ phải lớn hơn thời điểm hiện tại.")
          setSubmitting(false)
          return
        }
        if (shifts.length > 0) {
          const sortedShiftDates = shifts.map((s) => s.workDate).sort()
          const earliestShiftDate = sortedShiftDates[0]
          if (deadlineDate > earliestShiftDate) {
            const formattedEarliest = earliestShiftDate.split("-").reverse().join("/")
            setErr((prev) => ({
              ...prev,
              deadline: `Hạn nhận hồ sơ không nên muộn hơn ngày diễn ra ca làm việc sớm nhất (${formattedEarliest}).`,
            }))
            setMsg(`Hạn chót nhận hồ sơ không nên muộn hơn ngày diễn ra ca làm việc sớm nhất (${formattedEarliest}).`)
            setSubmitting(false)
            return
          }
        }
        expiredIso = d.toISOString()
      }
    }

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
          salaryType: salaryType,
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
          salaryType: salaryType,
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
      action={
        <a
          href={id ? `#/r/job/${id}` : "#/r/jobs"}
          className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors shadow-sm"
        >
          {id ? "← Quay lại chi tiết tin" : "← Danh sách tin"}
        </a>
      }
    >
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void submit(true)
        }}
        className="space-y-6"
      >
        {msg && (
          <div className="flex items-center justify-between rounded-2xl border border-danger/30 bg-danger/10 p-4 text-sm font-semibold text-danger">
            <span>⚠️ {msg}</span>
            <button
              type="button"
              onClick={() => setMsg("")}
              className="text-xs font-bold text-danger hover:underline ml-3"
            >
              Đóng
            </button>
          </div>
        )}

        {isExistingClosedOrExpired && (
          <div className="rounded-2xl border border-amber-300 bg-amber-50 p-4 text-xs space-y-2">
            <div className="flex items-center gap-2 font-bold text-amber-900 text-sm">
              <span>⚠️</span>
              <span>Tin tuyển dụng đã đóng hoặc đã hết hạn</span>
            </div>
            <p className="text-amber-800 leading-relaxed">
              Tin tuyển dụng này hiện đang ở trạng thái <b>{normStatus === "Closed" ? "Đã đóng" : "Đã hết hạn"}</b> nên không thể chỉnh sửa hoặc cập nhật nội dung theo quy định hệ thống.
            </p>
            <div className="pt-1">
              <a
                href={`#/r/job/${id}`}
                className="inline-flex items-center gap-1 font-bold text-brand hover:underline"
              >
                ← Quay lại trang chi tiết tin tuyển dụng
              </a>
            </div>
          </div>
        )}

        <div className="grid gap-6 xl:grid-cols-[1fr_360px] items-start">
          {/* ===================== CỘT CHÍNH (MAIN CONTENT ~ 68%) ===================== */}
          <div className="space-y-6">
            {/* 1. Thông tin chung về vị trí */}
            <div id="sec-info">
              <Card title="1. Thông tin chung về vị trí">
                <div className="space-y-4">
                  <Field
                    label="Tiêu đề công việc *"
                    right={<span className="text-xs font-normal text-ink-soft">{title.length}/150</span>}
                    placeholder="Nhập tiêu đề công việc..."
                    maxLength={150}
                    value={title}
                    onChange={(e) => setTitle(e.target.value)}
                    error={err.title}
                  />

                  <div className="grid gap-4 sm:grid-cols-2">
                    <label className="block">
                      <span className="mb-1.5 block text-sm font-semibold text-navy">Ngành nghề tuyển dụng *</span>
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

                    <div>
                      <span className="mb-1.5 block text-sm font-semibold text-navy">Mức lương & Đơn vị tính</span>
                      <div
                        className={`group flex items-center rounded-2xl border-2 bg-snow transition-all duration-150 ${
                          err.salary
                            ? "border-danger ring-2 ring-danger/10 bg-danger/[0.02]"
                            : "border-rule focus-within:border-brand focus-within:bg-white focus-within:ring-4 focus-within:ring-brand/10 hover:border-brand/40"
                        }`}
                      >
                        {/* Ô nhập số tiền */}
                        <input
                          type="number"
                          min={0}
                          step={1000}
                          placeholder="Nhập mức lương (VD: 35.000)..."
                          value={salary}
                          onChange={(e) => setSalary(e.target.value)}
                          className="w-full flex-1 border-0 bg-transparent pl-4 pr-1.5 py-3 text-[15px] font-semibold text-ink placeholder:font-normal placeholder:text-ink-soft/45 focus:outline-none focus:ring-0"
                        />

                        {/* Ký hiệu tiền tệ Suffix VNĐ */}
                        <span className="select-none pr-3 text-xs font-bold text-ink-soft/75 uppercase tracking-wide">
                          VNĐ
                        </span>

                        {/* Đường kẻ dọc ngăn cách thanh mảnh */}
                        <div className="h-6 w-px bg-rule shrink-0" />

                        {/* Dropdown Đơn vị tính liền mạch */}
                        <div className="relative shrink-0 pr-2">
                          <select
                            value={salaryType}
                            onChange={(e) => setSalaryType(e.target.value as SalaryType)}
                            className="cursor-pointer appearance-none border-0 bg-transparent py-3 pl-3 pr-7 text-xs font-bold uppercase tracking-wider text-navy focus:outline-none focus:ring-0"
                          >
                            <option value="HOURLY">/ Giờ</option>
                            <option value="SHIFT">/ Ca</option>
                            <option value="DAILY">/ Ngày</option>
                            <option value="MONTHLY">/ Tháng</option>
                          </select>
                          <span className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-[10px] text-ink-soft font-bold">
                            ▼
                          </span>
                        </div>
                      </div>

                      {/* Khu vực phản hồi và hướng dẫn */}
                      <div className="mt-2 min-h-[1.5rem] flex items-center">
                        {err.salary ? (
                          <span className="text-xs font-semibold text-danger flex items-center gap-1">
                            ⚠️ {err.salary}
                          </span>
                        ) : (
                          <span className="text-xs text-ink-soft flex items-center gap-1">
                            💡 Để trống nếu mức lương thỏa thuận trực tiếp khi phỏng vấn.
                          </span>
                        )}
                      </div>
                    </div>
                  </div>

                  <div>
                    <div className="flex items-center justify-between mb-1.5 flex-wrap gap-2">
                      <span className="text-sm font-semibold text-navy">Địa chỉ nơi làm việc cụ thể *</span>
                      <div className="flex items-center gap-2">
                        <button
                          type="button"
                          onClick={() => setIsMapModalOpen(true)}
                          className="inline-flex items-center gap-1.5 rounded-xl bg-brand/10 hover:bg-brand/20 px-3 py-1.5 text-xs font-bold text-brand transition active:scale-95 shadow-2xs cursor-pointer"
                          title="Mở bản đồ chọn vị trí và tọa độ"
                        >
                          <span>🗺️</span>
                          <span>Mở bản đồ chọn vị trí</span>
                        </button>
                        <span className="text-xs font-normal text-ink-soft">{address.length}/255</span>
                      </div>
                    </div>
                    <input
                      ref={addressInputRef}
                      type="text"
                      placeholder="Số nhà, tên đường, phường/xã, quận/huyện, thành phố (Ví dụ: Đại học FPT, Hà Nội)"
                      maxLength={255}
                      value={address}
                      onChange={(e) => {
                        setAddress(e.target.value)
                        if (err.address) setErr((prev) => { const n = { ...prev }; delete n.address; return n })
                      }}
                      onBlur={() => {
                        if (address.trim().length >= 5 && (!latitude || !longitude)) {
                          void handleAutoGeocode()
                        }
                      }}
                      className={`${areaCls} !py-2.5 text-sm ${err.address ? "!border-danger" : ""}`}
                    />
                    {err.address && <p className="text-xs font-semibold text-danger mt-1">{err.address}</p>}

                    {/* Card vị trí đã ghim trên bản đồ */}
                    {latitude && longitude ? (
                      <div className="mt-3 rounded-2xl border border-mint/80 bg-mint/20 p-4 transition-all shadow-2xs">
                        <div className="flex items-start justify-between gap-3 flex-wrap sm:flex-nowrap">
                          <div className="space-y-1.5 flex-1 min-w-0">
                            <div className="flex items-center gap-2 flex-wrap">
                              <span className="inline-flex items-center gap-1 rounded-full bg-[#12793a] px-2.5 py-0.5 text-[10px] font-bold text-white uppercase tracking-wider shadow-2xs">
                                <span>✓</span> Đã ghim bản đồ
                              </span>
                            </div>
                            <p className="text-xs text-navy font-semibold leading-relaxed truncate">
                              📍 {address || "Chưa có địa chỉ chi tiết"}
                            </p>
                            <p className="text-[11px] text-ink-soft">
                              Hệ thống sẽ dùng tọa độ này để hiển thị trên bản đồ và gợi ý cho sinh viên lân cận theo bán kính.
                            </p>
                          </div>
                          <div className="flex items-center gap-2 shrink-0">
                            <Button
                              type="button"
                              variant="ghost"
                              onClick={() => setIsMapModalOpen(true)}
                              className="!py-1.5 !px-3 text-xs font-bold border border-brand/40 bg-white text-brand hover:bg-brand/10 transition cursor-pointer"
                            >
                              🗺️ Đổi vị trí
                            </Button>
                            <button
                              type="button"
                              onClick={() => {
                                setLatitude("")
                                setLongitude("")
                                setGeocodeNotice("")
                              }}
                              className="rounded-xl border border-red-200 bg-white px-2.5 py-1.5 text-xs font-semibold text-danger hover:bg-red-50 transition cursor-pointer"
                              title="Xóa tọa độ đã ghim"
                            >
                              Xóa
                            </button>
                          </div>
                        </div>
                      </div>
                    ) : (
                      <div className="mt-3 flex items-center justify-between rounded-2xl border border-dashed border-rule bg-snow/80 p-3.5 text-xs text-ink-soft">
                        <div className="flex items-center gap-2">
                          <span className="text-base">📍</span>
                          <span>Chưa ghim tọa độ GPS. Hãy mở bản đồ để sinh viên tìm thấy tin nhanh hơn theo bán kính.</span>
                        </div>
                        <button
                          type="button"
                          onClick={() => setIsMapModalOpen(true)}
                          className="shrink-0 font-bold text-brand hover:underline cursor-pointer ml-2"
                        >
                          Ghim trên bản đồ →
                        </button>
                      </div>
                    )}

                    {/* Tùy chọn nâng cao: Chỉnh sửa tọa độ thủ công */}
                    <div className="mt-2 text-right">
                      <button
                        type="button"
                        onClick={() => setShowGps(!showGps)}
                        className="text-[11px] text-ink-soft hover:text-navy hover:underline transition cursor-pointer inline-flex items-center gap-1"
                      >
                        <span>{showGps ? "▲" : "▼"}</span>
                        <span>{showGps ? "Thu gọn chỉnh sửa tọa độ thủ công" : "Tùy chọn nâng cao: Nhập tọa độ thủ công"}</span>
                      </button>
                    </div>

                    {showGps && (
                      <div className="mt-2 rounded-2xl border border-rule bg-snow p-3.5 space-y-2 text-xs">
                        <p className="text-[11px] text-ink-soft">
                          Bạn có thể tự nhập trực tiếp số vĩ độ và kinh độ nếu có tọa độ chính xác:
                        </p>
                        <div className="grid gap-3 sm:grid-cols-2">
                          <div>
                            <label className="block text-[11px] font-semibold text-ink-soft mb-1">Vĩ độ (Latitude, -90 đến 90)</label>
                            <input
                              type="number"
                              step="any"
                              placeholder="VD: 21.0134"
                              value={latitude}
                              onChange={(e) => setLatitude(e.target.value)}
                              className={`${areaCls} !py-2 text-xs bg-white`}
                            />
                          </div>
                          <div>
                            <label className="block text-[11px] font-semibold text-ink-soft mb-1">Kinh độ (Longitude, -180 đến 180)</label>
                            <input
                              type="number"
                              step="any"
                              placeholder="VD: 105.5253"
                              value={longitude}
                              onChange={(e) => setLongitude(e.target.value)}
                              className={`${areaCls} !py-2 text-xs bg-white`}
                            />
                          </div>
                        </div>
                        {err.gps && <p className="text-xs font-semibold text-danger">{err.gps}</p>}
                      </div>
                    )}
                  </div>

                  <label className="block">
                    <div className="flex items-center justify-between mb-1.5">
                      <span className="text-sm font-semibold text-navy">Mô tả công việc & Nhiệm vụ *</span>
                      <span className="text-xs font-normal text-ink-soft">{desc.length}/2000</span>
                    </div>
                    <textarea
                      rows={4}
                      maxLength={2000}
                      placeholder="Mô tả cụ thể các nhiệm vụ sinh viên sẽ thực hiện trong ca làm việc (tối thiểu 10 ký tự, tối đa 2000 ký tự)..."
                      value={desc}
                      onChange={(e) => setDesc(e.target.value)}
                      className={areaCls}
                    />
                    {err.desc && <span className="mt-1 block text-xs text-danger">{err.desc}</span>}
                  </label>

                  <label className="block">
                    <div className="flex items-center justify-between mb-1.5">
                      <span className="text-sm font-semibold text-navy">Yêu cầu khác đối với sinh viên</span>
                      <span className="text-xs font-normal text-ink-soft">{req.length}/2000</span>
                    </div>
                    <textarea
                      rows={3}
                      maxLength={2000}
                      placeholder="Trang phục, tác phong, tính đúng giờ, kỹ năng giao tiếp (tối đa 2000 ký tự)..."
                      value={req}
                      onChange={(e) => setReq(e.target.value)}
                      className={areaCls}
                    />
                    {err.req && <span className="mt-1 block text-xs text-danger">{err.req}</span>}
                  </label>
                </div>
              </Card>
            </div>

            {/* 2. Kỹ năng yêu cầu từ danh mục */}
            <div id="sec-skills">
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
                    Chọn kỹ năng từ danh mục:
                  </span>
                  <div className="flex flex-wrap gap-2">
                    {AVAILABLE_SKILLS.map((sk) => {
                      const isSelected = selectedSkills.some((s) => s.skillId === sk.id)
                      return (
                        <button
                          key={sk.id}
                          type="button"
                          onClick={() => toggleSkill(sk)}
                          className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1.5 text-xs font-semibold transition ${
                            isSelected
                              ? "bg-brand text-white shadow-sm ring-2 ring-brand/20"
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
                    <div className="divide-y divide-rule rounded-2xl border border-rule bg-snow px-4 py-1.5">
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
                              <option value="BEGINNER">Cơ bản</option>
                              <option value="INTERMEDIATE">Trung cấp</option>
                              <option value="ADVANCED">Nâng cao</option>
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
            </div>

            {/* 3. Lịch các ca làm việc cụ thể */}
            <div id="sec-shifts">
              <Card
                title="3. Lịch các ca làm việc cụ thể"
                aside={
                  <span className="rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand">
                    {shifts.length} ca · Tuyển {totalVacancies} người
                  </span>
                }
              >
                <p className="mb-4 text-xs text-ink-soft">
                  Mỗi công việc có thể chia thành nhiều ca. Các ca làm việc trong cùng 1 ngày không được trùng khung giờ. Đối với ca đã có sinh viên nộp đơn, ngày/giờ sẽ được khóa cố định và chỉ cho phép điều chỉnh số lượng chỉ tiêu.
                </p>

                {/* Form thêm ca nhanh */}
                <div className="rounded-2xl border border-sky/60 bg-sky/20 p-4">
                  <h4 className="mb-3 text-xs font-bold uppercase tracking-wider text-navy">+ Thêm ca làm việc mới</h4>
                  <div className="grid gap-3 sm:grid-cols-4 sm:items-end">
                    <div>
                      <label className="block text-xs font-semibold text-ink-soft mb-1">Ngày làm việc</label>
                      <input
                        type="date"
                        min={new Date().toISOString().slice(0, 10)}
                        value={newShiftDate}
                        onChange={(e) => {
                          setNewShiftDate(e.target.value)
                          setErr((prev) => {
                            const copy = { ...prev }
                            delete copy.shift
                            return copy
                          })
                        }}
                        className={`${areaCls} !py-1.5 text-sm bg-white`}
                      />
                    </div>
                    <div>
                      <label className="block text-xs font-semibold text-ink-soft mb-1">Bắt đầu</label>
                      <input
                        type="time"
                        value={newShiftStart}
                        onChange={(e) => {
                          setNewShiftStart(e.target.value)
                          setErr((prev) => {
                            const copy = { ...prev }
                            delete copy.shift
                            return copy
                          })
                        }}
                        className={`${areaCls} !py-1.5 text-sm bg-white`}
                      />
                    </div>
                    <div>
                      <label className="block text-xs font-semibold text-ink-soft mb-1">Kết thúc</label>
                      <input
                        type="time"
                        value={newShiftEnd}
                        onChange={(e) => {
                          setNewShiftEnd(e.target.value)
                          setErr((prev) => {
                            const copy = { ...prev }
                            delete copy.shift
                            return copy
                          })
                        }}
                        className={`${areaCls} !py-1.5 text-sm bg-white`}
                      />
                    </div>
                    <div>
                      <label className="block text-xs font-semibold text-ink-soft mb-1">Số lượng tuyển</label>
                      <div className="flex gap-2">
                        <input
                          type="number"
                          min={1}
                          max={100}
                          placeholder="Số người"
                          value={newShiftVacancies}
                          onChange={(e) => {
                            setNewShiftVacancies(e.target.value === "" ? "" : Math.max(1, Number(e.target.value)))
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={`${areaCls} !py-1.5 !px-2.5 text-sm placeholder:text-xs flex-1 min-w-0 bg-white`}
                        />
                        <Button
                          type="button"
                          onClick={addShift}
                          className="!py-1.5 !px-3 text-xs whitespace-nowrap shrink-0"
                        >
                          Thêm ca
                        </Button>
                      </div>
                    </div>
                  </div>
                  {(() => {
                    if (err.shift) {
                      return (
                        <p className="mt-2.5 rounded-xl border border-danger/30 bg-danger/10 px-3 py-2 text-xs font-semibold text-danger">
                          ⚠️ {err.shift}
                        </p>
                      )
                    }
                    if (!newShiftStart || !newShiftEnd) return null
                    const s = toShortTime(newShiftStart)
                    const e = toShortTime(newShiftEnd)
                    if (s === e) {
                      return (
                        <p className="mt-2.5 rounded-xl border border-amber-300 bg-amber-50 px-3 py-2 text-xs font-semibold text-amber-900">
                          ⚠️ Giờ bắt đầu và giờ kết thúc không được trùng nhau.
                        </p>
                      )
                    }
                    const mins = getShiftDurationMinutes(s, e)
                    const durText = formatShiftDurationVi(s, e)
                    if (mins < MIN_SHIFT_DURATION_MINUTES) {
                      return (
                        <p className="mt-2.5 rounded-xl border border-amber-300 bg-amber-50 px-3 py-2 text-xs font-semibold text-amber-900">
                          ⚠️ Thời lượng ca hiện tại là <b>{durText}</b> (tối thiểu phải từ 1 tiếng trở lên).
                        </p>
                      )
                    }
                    if (mins > MAX_SHIFT_DURATION_MINUTES) {
                      return (
                        <p className="mt-2.5 rounded-xl border border-amber-300 bg-amber-50 px-3 py-2 text-xs font-medium text-amber-900 leading-relaxed">
                          ⚠️ Khoảng thời gian <b>{s} → {e}{e < s ? ` ${getOvernightEndPeriodVi(e)}` : ""}</b> kéo dài tới{" "}
                          <b>{durText}</b> (tối đa chỉ cho phép <b>12 tiếng/ca</b>). Hãy kiểm tra lại xem bạn có nhập ngược Giờ bắt đầu và Giờ kết thúc không.
                        </p>
                      )
                    }
                    if (e < s) {
                      return (
                        <p className="mt-2.5 rounded-xl border border-indigo-200 bg-indigo-50 px-3 py-2 text-xs font-medium text-indigo-800">
                          🌙 <b>Ca làm qua đêm ({durText}):</b> Bắt đầu lúc <b>{s}</b> và kết thúc lúc{" "}
                          <b>
                            {e} {getOvernightEndPeriodVi(e)}
                            {newShiftDate ? ` (${getNextWorkDateShortVi(newShiftDate)})` : ""}
                          </b>
                          .
                        </p>
                      )
                    }
                    return null
                  })()}
                </div>

                {/* Danh sách ca đã tạo — Bố cục 1 dòng chia cột cố định, thẳng hàng tuyệt đối */}
                {shifts.length > 0 ? (
                  <div className="mt-4 divide-y divide-rule rounded-2xl border border-rule bg-white">
                    {shifts.map((s, index) => {
                      const minVac = Math.max(1, (s.confirmedCount ?? 0) + (s.activeOfferedCount ?? 0))
                      const overnight = isOvernightShift(s.startTime, s.endTime)
                      const night = isNightShift(s.startTime, s.endTime)
                      return (
                        <div
                          key={s.id ?? `new-${index}`}
                          className="flex flex-wrap sm:flex-nowrap items-center justify-between gap-3 px-4 py-3 hover:bg-snow/40 transition-colors"
                        >
                          {/* Cụm trái: Thứ tự ca, Ngày, Giờ, Nhãn gọn */}
                          <div className="flex flex-wrap items-center gap-3 min-w-0">
                            <span className="inline-flex w-14 shrink-0 items-center justify-center rounded-lg bg-sky py-1 text-xs font-bold text-brand">
                              Ca {index + 1}
                            </span>

                            <span className="w-24 shrink-0 font-semibold text-sm text-navy tabular-nums">
                              {formatWorkDateVi(s.workDate)}
                            </span>

                            <span className="shrink-0 text-xs text-ink-soft whitespace-nowrap">
                              <span className="font-mono font-semibold tabular-nums">
                                {toShortTime(s.startTime)} – {toShortTime(s.endTime)}
                              </span>
                              {overnight && (
                                <span className="ml-1 font-sans font-medium text-indigo-700">
                                  ({getOvernightEndPeriodVi(s.endTime)})
                                </span>
                              )}
                            </span>

                            {night && (
                              <span className="shrink-0 rounded-full bg-indigo-50 border border-indigo-200 px-2.5 py-0.5 text-[11px] font-semibold text-indigo-700 whitespace-nowrap">
                                {overnight ? "Ca qua đêm" : "Ca đêm"}
                              </span>
                            )}

                            {s.hasApplications && (
                              <span
                                className="shrink-0 rounded-full bg-butter/50 px-2.5 py-0.5 text-[11px] font-semibold text-[#8a6a00] whitespace-nowrap"
                                title={`Đã tuyển: ${s.confirmedCount ?? 0} · Đang đề nghị: ${s.activeOfferedCount ?? 0} (Chỉ tiêu tối thiểu: ${minVac})`}
                              >
                                Đã có {s.totalApplications ?? 1} đơn
                              </span>
                            )}
                          </div>

                          {/* Cụm phải: Chỉ tiêu & Hành động cố định độ rộng, không bao giờ gãy dòng */}
                          <div className="flex shrink-0 items-center gap-4 ml-auto">
                            <label className="flex shrink-0 items-center gap-2 text-xs text-navy whitespace-nowrap">
                              <span className="text-ink-soft">Chỉ tiêu:</span>
                              <input
                                type="number"
                                min={minVac}
                                max={100}
                                value={s.vacancies}
                                onChange={(e) => updateShiftVacancies(index, Number(e.target.value))}
                                className="w-16 rounded-lg border border-rule bg-snow px-2 py-1 text-center text-xs font-bold text-navy tabular-nums"
                              />
                              <span className="text-ink-soft">người</span>
                            </label>

                            <div className="w-16 text-right shrink-0 whitespace-nowrap">
                              {s.hasApplications ? (
                                <span
                                  className="text-xs text-ink-soft"
                                  title="Ca đã có ứng viên nộp đơn nên chỉ được điều chỉnh số lượng chỉ tiêu"
                                >
                                  Đã khóa
                                </span>
                              ) : (
                                <button
                                  type="button"
                                  onClick={() => removeShift(index)}
                                  className="text-xs font-semibold text-danger hover:underline cursor-pointer"
                                >
                                  Xóa ca
                                </button>
                              )}
                            </div>
                          </div>
                        </div>
                      )
                    })}
                  </div>
                ) : (
                  <div className="mt-4 rounded-2xl border border-dashed border-rule p-4 text-center text-xs text-ink-soft">
                    Chưa có ca làm việc nào. Vui lòng chọn ngày, giờ và bấm <b>"+ Thêm ca"</b> ở trên.
                  </div>
                )}
              </Card>
            </div>

            {/* 4. Tiêu chí sàng lọc CV tự động bằng AI */}
            <div id="sec-criteria">
              <Card
                title="4. Tiêu chí sàng lọc CV tự động bằng AI"
                aside={
                  <span className="inline-flex items-center gap-1 rounded-full bg-violet-100 px-3 py-1 text-xs font-bold text-violet-700">
                    ✨ {criteria.length}/5 tiêu chí AI
                  </span>
                }
              >
                <p className="mb-4 text-xs text-ink-soft">
                  Thiết lập tối đa <b>5 tiêu chí</b> để Trợ lý AI tự động phân tích CV ứng viên và trả về kết quả đối chiếu (Đạt / Không đạt / Chưa rõ).
                </p>

                {jobHasApplications ? (
                  <div className="mb-4 rounded-2xl border border-butter bg-butter/20 p-3.5 text-xs font-semibold text-[#8a6a00]">
                    🔒 <b>Bộ tiêu chí AI đã được khóa:</b> Tin tuyển dụng này đã có ứng viên nộp hồ sơ nên không thể thêm/sửa/xóa tiêu chí nhằm đảm bảo tính công bằng giữa các ứng viên.
                  </div>
                ) : (
                  /* Form thêm tiêu chí mới */
                  <div className="rounded-2xl border border-violet-200 bg-violet-50/50 p-4">
                    <h4 className="mb-3 text-xs font-bold uppercase tracking-wider text-violet-900">
                      + Thêm tiêu chí sàng lọc mới
                    </h4>
                    <div className="space-y-3">
                      <div className="grid gap-3 sm:grid-cols-3">
                        <div className="sm:col-span-2">
                          <Field
                            label="Tên tiêu chí *"
                            right={<span className="text-xs font-normal text-ink-soft">{newCritName.length}/150</span>}
                            placeholder="Nhập tên tiêu chí..."
                            maxLength={150}
                            value={newCritName}
                            onChange={(e) => setNewCritName(e.target.value)}
                          />
                        </div>
                        <div>
                          <label className="block text-xs font-semibold text-ink-soft mb-1">Mức độ ưu tiên</label>
                          <label className="flex items-center gap-2 mt-3.5 cursor-pointer text-xs font-semibold">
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
                        <div className="mb-1.5 flex items-center justify-between text-xs font-semibold text-ink-soft">
                          <span>Mô tả yêu cầu cụ thể *</span>
                          <span className="font-normal">{newCritValue.length}/500</span>
                        </div>
                        <textarea
                          rows={2}
                          maxLength={500}
                          placeholder="Nhập mô tả chi tiết yêu cầu đối với tiêu chí này..."
                          value={newCritValue}
                          onChange={(e) => setNewCritValue(e.target.value)}
                          className={`${areaCls} !py-2 text-sm bg-white`}
                        />
                      </div>

                      <div className="flex justify-end">
                        <Button
                          type="button"
                          onClick={addCriterion}
                          disabled={criteria.length >= 5}
                          className="!py-1.5 !px-4 text-xs"
                        >
                          {criteria.length >= 5 ? "Đã đạt tối đa 5 tiêu chí" : "Thêm tiêu chí"}
                        </Button>
                      </div>
                    </div>
                    {err.crit && <p className="mt-2 text-xs font-semibold text-danger">⚠️ {err.crit}</p>}
                  </div>
                )}

                {/* Danh sách tiêu chí đã tạo */}
                {criteria.length > 0 ? (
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
                ) : (
                  <div className="mt-4 rounded-2xl border border-dashed border-rule p-4 text-center text-xs text-ink-soft">
                    Chưa thiết lập tiêu chí nào. Bạn có thể thêm tiêu chí ở trên hoặc để trống nếu công việc không có tiêu chí sàng lọc đặc thù.
                  </div>
                )}
              </Card>
            </div>
          </div>

          {/* ===================== CỘT PHẢI (STICKY PUBLISHING SIDEBAR ~ 32%) ===================== */}
          <div className="space-y-5 xl:sticky xl:top-20">
            {/* Card Xuất bản tin tuyển dụng */}
            <Card title="Xuất bản tin tuyển dụng">
              <div className="space-y-4">
                {/* Thông tin số dư lượt đăng hoặc chế độ sửa */}
                {!id ? (
                  <div className="rounded-2xl border border-rule/80 bg-snow/80 p-3.5 space-y-2.5">
                    <div className="flex items-center justify-between">
                      <span className="text-xs font-bold uppercase tracking-wider text-ink-soft">
                        Hạn ngạch khả dụng
                      </span>
                      <a
                        href="#/r/packages"
                        className="text-xs font-semibold text-brand hover:underline"
                      >
                        + Mua thêm
                      </a>
                    </div>
                    <div className="grid grid-cols-2 gap-2 text-center">
                      <div className="rounded-xl border border-emerald-200/80 bg-emerald-50/70 p-2.5">
                        <span className="block text-[11px] font-semibold text-emerald-800">
                          Tin thường
                        </span>
                        <b className="mt-0.5 block text-lg font-extrabold text-emerald-700">
                          {r?.quota?.normal ?? 0}
                        </b>
                        <span className="text-[10px] text-emerald-600">lượt khả dụng</span>
                      </div>
                      <div className="rounded-xl border border-rose-200/80 bg-rose-50/70 p-2.5">
                        <span className="block text-[11px] font-semibold text-rose-800">
                          Tin gấp
                        </span>
                        <b className="mt-0.5 block text-lg font-extrabold text-rose-700">
                          {r?.quota?.urgent ?? 0}
                        </b>
                        <span className="text-[10px] text-rose-600">lượt khả dụng</span>
                      </div>
                    </div>
                  </div>
                ) : (
                  <div className="rounded-2xl border border-sky/60 bg-sky/20 p-3.5 text-xs text-navy">
                    <div className="flex items-center gap-1.5 font-bold mb-1">
                      <span>ℹ️ Chế độ chỉnh sửa</span>
                    </div>
                    <p className="text-[11px] text-ink-soft leading-relaxed">
                      Cập nhật thông tin trực tiếp, không tính thêm lượt đăng tin của gói.
                    </p>
                  </div>
                )}

                {/* Đánh dấu Tin tuyển gấp */}
                <div
                  className={`rounded-2xl border-2 p-3.5 transition-all duration-200 ${
                    isExistingOpenJob
                      ? "cursor-not-allowed border-rule bg-snow/70 opacity-80"
                      : urgent
                      ? "border-rose-500 bg-gradient-to-r from-rose-50 via-orange-50/50 to-rose-50 shadow-md ring-2 ring-rose-300/50"
                      : "border-rose-200/80 bg-rose-50/30 hover:border-rose-300 hover:bg-rose-50/60"
                  }`}
                >
                  <label
                    className={`flex items-center gap-3 select-none ${
                      isExistingOpenJob ? "cursor-not-allowed" : "cursor-pointer"
                    }`}
                  >
                    <input
                      type="checkbox"
                      checked={urgent}
                      disabled={isExistingOpenJob}
                      onChange={(e) => setUrgent(e.target.checked)}
                      className="size-5 rounded border-2 border-rose-300 text-rose-600 accent-rose-600 focus:ring-rose-500 disabled:cursor-not-allowed cursor-pointer shrink-0"
                    />
                    <div className="flex items-center gap-2 flex-1 min-w-0">
                      {/* Ngọn lửa SVG sắc nét, chuẩn UI chuyên nghiệp */}
                      <svg
                        viewBox="0 0 24 24"
                        className={`size-5 shrink-0 transition-transform duration-200 ${
                          urgent ? "scale-110 fill-rose-600 text-rose-600" : "fill-rose-500 text-rose-500"
                        }`}
                        aria-hidden="true"
                      >
                        <path
                          fillRule="evenodd"
                          d="M12.963 2.286a.75.75 0 0 0-1.071-.136 9.742 9.742 0 0 0-3.539 6.176 7.547 7.547 0 0 1-1.708-1.349.75.75 0 0 0-1.227.671C5.642 12.188 7.375 17 12 17c.338 0 .67-.025.996-.073a5.556 5.556 0 0 1-.806-2.427c-.035-.357.2-.676.549-.738a5.215 5.215 0 0 0 2.91-1.745c.243-.298.24-.73-.02-.999a4.42 4.42 0 0 1-1.042-1.928.75.75 0 0 0-.91-.565c-.389.096-.78.147-1.177.153a7.587 7.587 0 0 1 1.707-4.144.75.75 0 0 0-.244-1.248Z"
                          clipRule="evenodd"
                        />
                        <path d="M15.82 8.76a.75.75 0 0 0-.974.225 6.22 6.22 0 0 0-.756 1.637.75.75 0 0 0 1.25.755c.343-.377.625-.806.837-1.272a.75.75 0 0 0-.357-1.345Z" />
                        <path
                          fillRule="evenodd"
                          d="M12 18.5c-3.59 0-6.5-2.91-6.5-6.5 0-1.26.36-2.43.98-3.42C5.55 10.37 5 12.38 5 14.5 5 18.64 8.13 22 12 22s7-3.36 7-7.5c0-1.22-.29-2.38-.81-3.4-.64 1.13-1.6 2.06-2.77 2.68.05.24.08.48.08.72 0 3.59-2.91 6.5-6.5 6.5Z"
                          clipRule="evenodd"
                        />
                      </svg>
                      <span
                        className={`text-sm font-bold whitespace-nowrap transition-colors ${
                          urgent ? "text-rose-800" : "text-navy"
                        }`}
                      >
                        Tin tuyển gấp
                      </span>
                      <span
                        className={`rounded-full px-2 py-0.5 text-[10px] font-extrabold uppercase tracking-wider shrink-0 transition-colors ${
                          urgent
                            ? "bg-rose-600 text-white shadow-sm"
                            : "bg-rose-100 text-rose-700"
                        }`}
                      >
                        Ưu tiên
                      </span>
                    </div>
                  </label>
                  {isExistingOpenJob && (
                    <p className="mt-1.5 pl-8 text-[11px] text-amber-700 italic">
                      🔒 Cố định loại tin khi bài đăng đang mở.
                    </p>
                  )}
                </div>

                {/* Cảnh báo thiếu lượt đăng tin trực quan */}
                {!id && (
                  urgent ? (
                    (r?.quota?.urgent ?? 0) <= 0 && (
                      <div className="rounded-xl border border-rose-200 bg-rose-50/80 p-2.5 text-[11px] font-semibold text-rose-700 flex items-start gap-1.5">
                        <span className="shrink-0">⚠️</span>
                        <span>Bạn đã hết lượt đăng tin gấp (Số dư: 0 lượt). Vui lòng mua thêm gói tin hoặc chuyển sang tin thường.</span>
                      </div>
                    )
                  ) : (
                    (r?.quota?.normal ?? 0) <= 0 && (
                      <div className="rounded-xl border border-amber-200 bg-amber-50/80 p-2.5 text-[11px] font-semibold text-amber-800 flex items-start gap-1.5">
                        <span className="shrink-0">⚠️</span>
                        <span>Bạn đã hết lượt tin tiêu chuẩn (Số dư: 0 lượt). Vui lòng mua thêm gói tin hoặc lưu bản nháp.</span>
                      </div>
                    )
                  )
                )}

                {/* Hạn chót nhận hồ sơ (Ngày & Giờ:Phút) */}
                <div>
                  <label className="block text-xs font-semibold text-ink-soft mb-1.5">
                    Hạn chót nhận hồ sơ
                  </label>
                  <div className="grid grid-cols-[1.5fr_1fr] gap-2">
                    <div>
                      <input
                        type="date"
                        min={new Date().toISOString().slice(0, 10)}
                        value={deadlineDate}
                        onChange={(e) => {
                          setDeadlineDate(e.target.value)
                          if (!deadlineTime) setDeadlineTime("23:59")
                          setErr((prev) => {
                            const copy = { ...prev }
                            delete copy.deadline
                            return copy
                          })
                        }}
                        className={`${areaCls} !py-2 text-xs sm:text-sm bg-white w-full`}
                        title="Ngày hết hạn nhận hồ sơ"
                      />
                    </div>
                    <div>
                      <input
                        type="time"
                        value={deadlineTime}
                        onChange={(e) => {
                          setDeadlineTime(e.target.value)
                          setErr((prev) => {
                            const copy = { ...prev }
                            delete copy.deadline
                            return copy
                          })
                        }}
                        disabled={!deadlineDate}
                        className={`${areaCls} !py-2 text-xs sm:text-sm bg-white w-full disabled:opacity-50 disabled:cursor-not-allowed`}
                        title="Giờ chót nhận hồ sơ"
                      />
                    </div>
                  </div>
                  {err.deadline && (
                    <span className="mt-1 block text-xs font-semibold text-danger">{err.deadline}</span>
                  )}
                  {deadlineDate && shifts.length > 0 && deadlineDate > [...shifts.map((s) => s.workDate)].sort()[0] && (
                    <p className="mt-1.5 text-[11px] font-semibold text-amber-700">
                      ⚠️ Lưu ý: Hạn nhận hồ sơ đang muộn hơn ngày ca làm việc sớm nhất ({[...shifts.map((s) => s.workDate)].sort()[0].split("-").reverse().join("/")}).
                    </p>
                  )}
                  {deadlineDate && (
                    <div className="mt-1.5 flex items-center justify-end text-[11px] text-ink-soft">
                      <button
                        type="button"
                        onClick={() => {
                          setDeadlineDate("")
                          setDeadlineTime("23:59")
                          setErr((prev) => {
                            const copy = { ...prev }
                            delete copy.deadline
                            return copy
                          })
                        }}
                        className="text-danger hover:underline text-[10px] font-semibold"
                      >
                        Xóa hạn nộp
                      </button>
                    </div>
                  )}
                </div>

                {/* Cụm nút bấm hành động duy nhất trên trang */}
                <div className="space-y-2 pt-2">
                  <Button
                    type="submit"
                    disabled={submitting || isExistingClosedOrExpired}
                    className="w-full !py-2.5 text-sm font-bold shadow-md hover:shadow-lg transition"
                  >
                    {submitting
                      ? "Đang xử lý..."
                      : isExistingClosedOrExpired
                      ? "Không thể sửa tin đã đóng/hết hạn"
                      : id
                      ? isExistingOpenJob
                        ? "Lưu cập nhật tin"
                        : "Xuất bản tin tuyển dụng"
                      : "Đăng tin tuyển dụng ngay"}
                  </Button>

                  {!isExistingOpenJob && !isExistingClosedOrExpired && (
                    <Button
                      type="button"
                      variant="ghost"
                      onClick={() => void submit(false)}
                      disabled={submitting}
                      className="w-full !py-2 text-xs font-semibold"
                    >
                      {submitting ? "Đang lưu..." : "Lưu bản nháp"}
                    </Button>
                  )}

                  <div className="text-center pt-1">
                    <a
                      href={id ? `#/r/job/${id}` : "#/r/jobs"}
                      className="text-xs text-ink-soft hover:text-navy hover:underline transition"
                    >
                      Hủy bỏ
                    </a>
                  </div>
                </div>
              </div>
            </Card>
          </div>
        </div>
      </form>

      {/* Modal Chọn vị trí & Bản đồ */}
      <LocationPickerModal
        isOpen={isMapModalOpen}
        onClose={() => setIsMapModalOpen(false)}
        onConfirm={(loc) => {
          if (loc.address) setAddress(loc.address)
          setLatitude(String(loc.latitude))
          setLongitude(String(loc.longitude))
          setGeocodeNotice(`Đã định vị thành công: ${loc.latitude.toFixed(4)}, ${loc.longitude.toFixed(4)}`)
          setErr((prev) => {
            const next = { ...prev }
            delete next.gps
            delete next.address
            return next
          })
        }}
        initialAddress={address}
        initialLatitude={latitude ? Number(latitude) : null}
        initialLongitude={longitude ? Number(longitude) : null}
        title="Chọn vị trí làm việc trên bản đồ"
      />
    </RecruiterShell>
  )
}
