import { useEffect, useState, useRef } from "react"
import { navigate } from "../../routing"
import { RecruiterShell } from "../../components/recruiter"
import { useAutoDismiss } from "../../utils/recruiterHelpers"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field, Select } from "../../components/ui"
import { TimeInput24h } from "../../components/TimeInput24h"
import LocationPickerModal from "../../components/LocationPickerModal"
import CoverImageCropModal from "../../components/CoverImageCropModal"
import { ConfirmDialog } from "../../components/ConfirmDialog"
import { useUnsavedChangesGuard } from "../../utils/useUnsavedChangesGuard"
import { AiAssistantIllustration, CategorySticker } from "../../components/recruiter/JobFormIllustrations"
import { categories as defaultCategories } from "../../data"
import {
  categoriesApi,
  type CategoryDto,
  formatDaysOfWeekVi,
  getAiModerationBadge,
  getErrorMessage,
  getValidationErrors,
  getManagerModerationBadge,
  type JobLocationOriginPayload,
  JobType,
  normalizeJobStatus,
  normalizeJobType,
  recruitersApi,
  type RecruiterJobDetailDto,
  type SalaryType,
} from "../../api"
import { useStore, ractions } from "../../store"
import { getProjectDeadlineEditErrorField, getProjectDeadlineValidationErrors } from "../../api/errorMessages"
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

const compactInputCls =
  "w-full min-w-0 rounded-xl border-2 border-rule bg-white px-2.5 py-2 text-[13px] font-medium tabular-nums text-ink transition-colors placeholder:text-ink-soft/55 focus:border-brand focus:outline-none disabled:opacity-60 disabled:cursor-not-allowed"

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

interface RecurringShiftFormItem {
  id?: number
  shiftName: string
  daysOfWeek: number[]
  startTime: string
  endTime: string
  startDate: string
  endDate: string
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

function parseDeadline(date: string, time: string): Date | null {
  if (!date) return null
  const value = new Date(`${date}T${time.trim() || "23:59"}`)
  return Number.isNaN(value.getTime()) ? null : value
}

function generateAutoShiftName(startTime: string, endTime: string): string {
  const startHour = Number(startTime.slice(0, 2))
  const endHour = Number(endTime.slice(0, 2))

  let period = "Ca làm việc"
  if (startHour >= 5 && startHour < 12) {
    period = endHour > 16 ? "Ca cả ngày" : "Ca sáng"
  } else if (startHour >= 12 && startHour < 18) {
    period = "Ca chiều"
  } else if (startHour >= 18 && startHour < 23) {
    period = "Ca tối"
  } else {
    period = "Ca đêm"
  }

  const shortStart = toShortTime(startTime)
  const shortEnd = toShortTime(endTime)
  return `${period} (${shortStart} – ${shortEnd})`
}

export default function JobForm({ id }: { id?: number }) {
  const { recruiter: r } = useStore()

  const [categoriesList, setCategoriesList] = useState<CategoryDto[]>([])
  const [loading, setLoading] = useState(Boolean(id))
  const [submitting, setSubmitting] = useState(false)
  const [confirmPublishModal, setConfirmPublishModal] = useState(false)
  const [contactRequiredByApi, setContactRequiredByApi] = useState(false)
  const [existingJob, setExistingJob] = useState<RecruiterJobDetailDto | null>(null)
  const [activeStep, setActiveStep] = useState<"INFO" | "SCHEDULE" | "CRITERIA">("INFO")

  // Form Fields
  const [title, setTitle] = useState("")
  const [categoryId, setCategoryId] = useState<number>(1)
  const [address, setAddress] = useState("")
  const [latitude, setLatitude] = useState<string>("")
  const [longitude, setLongitude] = useState<string>("")
  const [isMapVerified, setIsMapVerified] = useState(false)
  const [locationOrigin, setLocationOrigin] = useState<JobLocationOriginPayload>(() =>
    id ? "Unchanged" : "GeocodedAddress"
  )
  const [isGeocodeFallback, setIsGeocodeFallback] = useState(false)
  const [isMapModalOpen, setIsMapModalOpen] = useState(false)
  const [geocoding, setGeocoding] = useState(false)
  const [geocodeNotice, setGeocodeNotice] = useState("")
  const geocodeSeqRef = useRef(0)

  const invalidateLocationForAddressChange = () => {
    geocodeSeqRef.current += 1
    setLatitude("")
    setLongitude("")
    setIsMapVerified(false)
    setIsGeocodeFallback(false)
    setLocationOrigin("GeocodedAddress")
    setGeocodeNotice("")
  }

  useAutoDismiss(geocodeNotice, () => setGeocodeNotice(""))
  const addressInputRef = useRef<HTMLInputElement>(null)
  const formRef = useRef<HTMLFormElement>(null)
  const msgRef = useRef<HTMLDivElement>(null)
  const stepperRef = useRef<HTMLElement>(null)

  const scrollToMsg = () => {
    setTimeout(() => {
      msgRef.current?.scrollIntoView({ behavior: "smooth", block: "center" })
    }, 60)
  }

  const scrollToFirstError = () => {
    setTimeout(() => {
      const container = formRef.current
      if (!container) return
      const candidates = Array.from(
        container.querySelectorAll<HTMLElement>('[data-field-error="true"], .text-danger')
      )
      const visibleErr = candidates.find((el) => {
        if (el.closest(".hidden")) return false
        return el.offsetParent !== null || el.getClientRects().length > 0
      })
      if (visibleErr) {
        visibleErr.scrollIntoView({ behavior: "smooth", block: "center" })
      } else {
        stepperRef.current?.scrollIntoView({ behavior: "smooth", block: "start" })
      }
    }, 80)
  }

  const handleAutoGeocode = async (overrideAddress?: string) => {
    const raw = typeof overrideAddress === "string" ? overrideAddress : address
    const trimmed = raw.trim()
    if (!trimmed) {
      setErr((prev) => ({ ...prev, address: "Vui lòng nhập địa chỉ cụ thể vào ô bên dưới trước khi lấy tọa độ GPS!" }))
      addressInputRef.current?.focus()
      return
    }
    const reqSeq = ++geocodeSeqRef.current
    setGeocoding(true)
    setGeocodeNotice("")
    try {
      const res = await recruitersApi.geocodeAddress(trimmed)
      if (reqSeq !== geocodeSeqRef.current) return
      if (res && res.isFallback) {
        // Không nạp tọa độ dự phòng (vd: TP.HCM mặc định) vào form và không truyền sang hộp thoại chọn ghim
        setLatitude("")
        setLongitude("")
        setIsMapVerified(false)
        setIsGeocodeFallback(true)
        setLocationOrigin("FallbackCoordinate")
        setGeocodeNotice(
          "Chưa định vị được địa chỉ tự động; vui lòng bấm 'Chọn trên bản đồ' để chấm đúng ghim vị trí làm việc."
        )
      } else if (res && res.latitude && res.longitude) {
        setLatitude(String(res.latitude))
        setLongitude(String(res.longitude))
        setIsMapVerified(false)
        setIsGeocodeFallback(false)
        setLocationOrigin("GeocodedAddress")
        setGeocodeNotice(
          `Đã định vị thành công: ${res.latitude.toFixed(4)}, ${res.longitude.toFixed(4)}${res.formattedAddress ? ` (${res.formattedAddress})` : ""}`
        )
        setErr((prev) => {
          const next = { ...prev }
          delete next.gps
          delete next.address
          return next
        })
      }
    } catch (e) {
      if (reqSeq !== geocodeSeqRef.current) return
      console.warn("Geocoding failed:", e)
      setErr((prev) => ({
        ...prev,
        gps: "Không thể lấy tọa độ tự động. Bạn có thể nhập địa chỉ chi tiết hơn hoặc điền tọa độ thủ công.",
      }))
    } finally {
      if (reqSeq === geocodeSeqRef.current) {
        setGeocoding(false)
      }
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
        geocodeSeqRef.current += 1
        setLatitude(String(lat))
        setLongitude(String(lng))
        setIsMapVerified(true)
        setIsGeocodeFallback(false)
        setLocationOrigin("RecruiterConfirmedPin")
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
  const salaryInputRef = useRef<HTMLInputElement>(null)
  const formatSalaryDisplay = (raw: string): string => {
    const clean = raw.replace(/\D/g, "")
    if (!clean) return ""
    const normalized = clean.replace(/^0+(?=\d)/, "")
    return normalized.replace(/\B(?=(\d{3})+(?!\d))/g, ".")
  }
  const getCursorIndexAfterDigits = (formatted: string, digitCount: number): number => {
    if (digitCount <= 0) return 0
    let idx = 0
    let seen = 0
    while (idx < formatted.length && seen < digitCount) {
      if (/\d/.test(formatted[idx])) seen++
      idx++
    }
    return idx
  }
  const updateSalaryWithCaret = (cleanDigits: string, targetDigitsBeforeCursor: number) => {
    setSalary(cleanDigits)
    if (err.salary) setFieldError("salary", validateSalaryField(cleanDigits, salaryType, scheduleMode))
    const formatted = formatSalaryDisplay(cleanDigits)
    const nextCursor = getCursorIndexAfterDigits(formatted, targetDigitsBeforeCursor)
    requestAnimationFrame(() => {
      const input = salaryInputRef.current
      if (input && document.activeElement === input) {
        input.setSelectionRange(nextCursor, nextCursor)
      }
    })
  }
  const [salaryType, setSalaryType] = useState<SalaryType>("HOURLY")
  const [salaryUnitMenuOpen, setSalaryUnitMenuOpen] = useState(false)
  const salaryUnitMenuRef = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (!salaryUnitMenuOpen) return
    const handlePointerDown = (event: MouseEvent) => {
      if (salaryUnitMenuRef.current && !salaryUnitMenuRef.current.contains(event.target as Node)) {
        setSalaryUnitMenuOpen(false)
      }
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") setSalaryUnitMenuOpen(false)
    }
    document.addEventListener("mousedown", handlePointerDown)
    document.addEventListener("keydown", handleKeyDown)
    return () => {
      document.removeEventListener("mousedown", handlePointerDown)
      document.removeEventListener("keydown", handleKeyDown)
    }
  }, [salaryUnitMenuOpen])
  const [urgent, setUrgent] = useState(false)
  const [desc, setDesc] = useState("")
  const [req, setReq] = useState("")
  const [coverImageUrl, setCoverImageUrl] = useState<string | null>(null)
  const [coverFile, setCoverFile] = useState<File | null>(null)
  const [coverSourceFile, setCoverSourceFile] = useState<File | null>(null)
  const [coverPreviewUrl, setCoverPreviewUrl] = useState<string | null>(null)
  const [coverRemoved, setCoverRemoved] = useState(false)
  const [coverError, setCoverError] = useState("")
  const [coverDragging, setCoverDragging] = useState(false)
  const [cropModalOpen, setCropModalOpen] = useState(false)
  const [cropSourceFile, setCropSourceFile] = useState<File | null>(null)
  const [cropRemoteUrl, setCropRemoteUrl] = useState<string | null>(null)
  const [cropSourcePreviewUrl, setCropSourcePreviewUrl] = useState<string | null>(null)
  const coverInputRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (!coverFile) {
      setCoverPreviewUrl(null)
      return
    }
    const objectUrl = URL.createObjectURL(coverFile)
    setCoverPreviewUrl(objectUrl)
    return () => {
      URL.revokeObjectURL(objectUrl)
    }
  }, [coverFile])

  useEffect(() => {
    if (!cropSourceFile) {
      setCropSourcePreviewUrl(null)
      return
    }
    const objectUrl = URL.createObjectURL(cropSourceFile)
    setCropSourcePreviewUrl(objectUrl)
    return () => {
      URL.revokeObjectURL(objectUrl)
    }
  }, [cropSourceFile])

  const handleSelectCoverFile = (file: File | null | undefined) => {
    if (!file) return
    const allowedTypes = ["image/jpeg", "image/jpg", "image/png", "image/webp"]
    const lowerName = file.name.toLowerCase()
    const hasAllowedExt =
      lowerName.endsWith(".jpg") ||
      lowerName.endsWith(".jpeg") ||
      lowerName.endsWith(".jfif") ||
      lowerName.endsWith(".png") ||
      lowerName.endsWith(".webp")
    if (!allowedTypes.includes(file.type.toLowerCase()) && !hasAllowedExt) {
      setCoverError("Chỉ hỗ trợ ảnh định dạng JPG, PNG hoặc WebP.")
      return
    }
    if (file.size <= 0 || file.size > 10 * 1024 * 1024) {
      setCoverError("Ảnh gốc không được vượt quá 10 MB.")
      return
    }
    setCoverError("")
    setCropRemoteUrl(null)
    setCropSourceFile(file)
    setCropModalOpen(true)
  }

  const handleOpenRecrop = () => {
    setCoverError("")
    if (coverSourceFile) {
      setCropRemoteUrl(null)
      setCropSourceFile(coverSourceFile)
      setCropModalOpen(true)
      return
    }
    if (coverFile) {
      setCropRemoteUrl(null)
      setCropSourceFile(coverFile)
      setCropModalOpen(true)
      return
    }
    if (coverImageUrl && !coverRemoved) {
      setCropSourceFile(null)
      setCropRemoteUrl(coverImageUrl)
      setCropModalOpen(true)
    }
  }

  const handleApplyCroppedCover = (croppedFile: File) => {
    if (croppedFile.size > 5 * 1024 * 1024) {
      setCoverError("Ảnh sau khi cắt vượt quá 5 MB. Vui lòng chọn ảnh nhẹ hơn.")
      setCropModalOpen(false)
      return
    }
    if (cropSourceFile) {
      setCoverSourceFile(cropSourceFile)
    }
    setCoverFile(croppedFile)
    setCoverRemoved(false)
    setCoverError("")
    setCropModalOpen(false)
  }

  const handleRemoveCover = () => {
    setCoverError("")
    if (coverFile) {
      setCoverFile(null)
      setCoverSourceFile(null)
      if (coverInputRef.current) coverInputRef.current.value = ""
      if (!coverImageUrl) setCoverRemoved(false)
      else setCoverRemoved(true)
      return
    }
    if (coverImageUrl) {
      setCoverRemoved(true)
    }
  }

  const activeCoverDisplayUrl = coverPreviewUrl || (!coverRemoved ? coverImageUrl : null)
  const activeCropModalSrc = cropSourcePreviewUrl || cropRemoteUrl
  const [deadlineDate, setDeadlineDate] = useState("")
  const [deadlineTime, setDeadlineTime] = useState("")

  // Shifts (JobTimeSlots)
  const [shifts, setShifts] = useState<ShiftFormItem[]>([])

  // New Shift inputs - Khởi tạo rỗng, không điền sẵn dữ liệu mẫu
  const [newShiftDate, setNewShiftDate] = useState("")
  const [newShiftStart, setNewShiftStart] = useState("")
  const [newShiftEnd, setNewShiftEnd] = useState("")
  const [newShiftVacancies, setNewShiftVacancies] = useState<number | "">("")
  const [editingShiftIndex, setEditingShiftIndex] = useState<number | null>(null)

  // Chế độ loại hình công việc (JobType: 1=SpecificShift, 2=RecurringParttime, 3=ProjectDeadline)
  const [scheduleMode, setScheduleMode] = useState<"SPECIFIC" | "RECURRING" | "DEADLINE">("SPECIFIC")
  const [shiftBatchNotice, setShiftBatchNotice] = useState("")

  useAutoDismiss(shiftBatchNotice, () => setShiftBatchNotice(""))

  // Nhóm ca lặp lại (JobType = RecurringParttime = 2) - Khởi tạo rỗng, không chọn sẵn
  const [recurringShifts, setRecurringShifts] = useState<RecurringShiftFormItem[]>([])
  const [newRecurName, setNewRecurName] = useState("")
  const [newRecurDays, setNewRecurDays] = useState<number[]>([])
  const [newRecurStart, setNewRecurStart] = useState("")
  const [newRecurEnd, setNewRecurEnd] = useState("")
  const [newRecurStartDate, setNewRecurStartDate] = useState("")
  const [newRecurEndDate, setNewRecurEndDate] = useState("")
  const [newRecurVacancies, setNewRecurVacancies] = useState<number | "">("")
  const [editingRecurIndex, setEditingRecurIndex] = useState<number | null>(null)

  // Công việc theo Deadline (JobType = ProjectDeadline = 3) - Khởi tạo rỗng, không chọn sẵn
  const [projectVacancies, setProjectVacancies] = useState<number | "">("")
  const [projectDeadlineDate, setProjectDeadlineDate] = useState("")
  const [projectDeadlineTime, setProjectDeadlineTime] = useState("")
  const [isRemote, setIsRemote] = useState(false)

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
    ractions.fetchCompanyProfile().catch(() => {})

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
            const srcUpper = String(job.locationSource ?? "").toUpperCase()
            setIsMapVerified(srcUpper === "RECRUITER_CONFIRMED_PIN" || srcUpper === "RECRUITERCONFIRMEDPIN")
            setIsGeocodeFallback(srcUpper === "FALLBACK_COORDINATE" || srcUpper === "FALLBACKCOORDINATE")
            setLocationOrigin("Unchanged")
          }
          setSalary(
            job.salary !== undefined && job.salary !== null && !Number.isNaN(Number(job.salary))
              ? String(Math.trunc(Number(job.salary)))
              : ""
          )
          if (job.salaryType !== undefined && job.salaryType !== null) {
            const stUpper = String(job.salaryType).toUpperCase()
            if (stUpper === "PROJECT" || stUpper === "4") setSalaryType("PROJECT")
            else if (stUpper === "SHIFT" || stUpper === "1") setSalaryType("SHIFT")
            else if (stUpper === "DAILY" || stUpper === "2") setSalaryType("DAILY")
            else if (stUpper === "MONTHLY" || stUpper === "3") setSalaryType("MONTHLY")
            else setSalaryType("HOURLY")
          }
          setUrgent(job.urgent)
          setDesc(job.description)
          setReq(job.requirements || "")
          setCoverImageUrl(job.coverImageUrl ?? null)
          setCoverFile(null)
          setCoverSourceFile(null)
          setCoverRemoved(false)
          setCoverError("")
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

          // Load job type, remote, vacancies & deadline
          const normType = normalizeJobType(job.jobType)
          let detectedMode: "SPECIFIC" | "RECURRING" | "DEADLINE" = "SPECIFIC"
          if (
            normType === JobType.RecurringParttime ||
            (job.recurringShifts && job.recurringShifts.length > 0)
          ) {
            detectedMode = "RECURRING"
          } else if (
            normType === JobType.ProjectDeadline ||
            (Boolean(job.deadline) && (!job.shifts || job.shifts.length === 0))
          ) {
            detectedMode = "DEADLINE"
          } else {
            detectedMode = "SPECIFIC"
          }
          setScheduleMode(detectedMode)
          setIsRemote(Boolean(job.isRemote))

          if (detectedMode === "DEADLINE") {
            setSalaryType("PROJECT")
            if (job.vacancies) {
              setProjectVacancies(job.vacancies)
            } else {
              setProjectVacancies("")
            }
            if (job.deadline) {
              const dl = new Date(job.deadline)
              if (!isNaN(dl.getTime())) {
                const dy = dl.getFullYear()
                const dm = String(dl.getMonth() + 1).padStart(2, "0")
                const dd = String(dl.getDate()).padStart(2, "0")
                const dh = String(dl.getHours()).padStart(2, "0")
                const dmin = String(dl.getMinutes()).padStart(2, "0")
                setProjectDeadlineDate(`${dy}-${dm}-${dd}`)
                setProjectDeadlineTime(`${dh}:${dmin}`)
              }
            } else {
              setProjectDeadlineDate("")
              setProjectDeadlineTime("")
            }
          } else {
            setProjectVacancies("")
            setProjectDeadlineDate("")
            setProjectDeadlineTime("")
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

          // Load existing recurring shift groups WITH id and stats preserved!
          if (job.recurringShifts && job.recurringShifts.length > 0) {
            setRecurringShifts(
              job.recurringShifts.map((r) => {
                let days: number[] = [1, 2, 3, 4, 5]
                try {
                  const parsed = JSON.parse(r.daysOfWeek)
                  if (Array.isArray(parsed)) days = parsed.map(Number)
                } catch {
                  days = r.daysOfWeek.split(",").map(Number).filter((n) => !isNaN(n))
                }
                const normalizedDays = Array.from(
                  new Set(days.map((d) => (d === 0 ? 7 : d)).filter((d) => d >= 1 && d <= 7))
                ).sort((a, b) => a - b)
                return {
                  id: r.id,
                  shiftName: r.shiftName,
                  daysOfWeek: normalizedDays.length > 0 ? normalizedDays : [1, 2, 3, 4, 5],
                  startTime: r.startTime.length === 5 ? `${r.startTime}:00` : r.startTime,
                  endTime: r.endTime.length === 5 ? `${r.endTime}:00` : r.endTime,
                  startDate: r.startDate,
                  endDate: r.endDate,
                  vacancies: r.vacancies,
                  confirmedCount: r.confirmedCount,
                  activeOfferedCount: r.activeOfferedCount,
                  totalApplications:
                    r.totalApplications ?? (r.confirmedCount ?? 0) + (r.activeOfferedCount ?? 0),
                  hasApplications:
                    (r.totalApplications ?? 0) > 0 ||
                    (r.confirmedCount ?? 0) > 0 ||
                    (r.activeOfferedCount ?? 0) > 0,
                }
              })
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
    existingJob && (
      existingJob.shifts?.some((s) => s.hasApplications || s.totalApplications > 0) ||
      existingJob.recurringShifts?.some((r) => (r.confirmedCount ?? 0) > 0 || (r.activeOfferedCount ?? 0) > 0) ||
      (existingJob.totalApplications ?? 0) > 0
    )
  )
  const normStatus = existingJob ? normalizeJobStatus(existingJob.status) : null
  const missingProfileFields: string[] = []
  if (r.companyProfileLoaded) {
    if (!r.company.name?.trim()) missingProfileFields.push("Tên đơn vị / người đại diện")
    if (!r.company.address?.trim()) missingProfileFields.push("Địa chỉ làm việc")
    if (!r.company.hasContactMethod && !r.company.contactPhone?.trim() && !r.company.contactEmail?.trim()) {
      missingProfileFields.push("Phương thức liên lạc (SĐT hoặc Email)")
    }
    if (!r.company.desc?.trim()) missingProfileFields.push("Giới thiệu & nhu cầu công việc")
  }
  const needsContactMethod = (!id || normStatus === "Draft") &&
    (contactRequiredByApi || (r.companyProfileLoaded && missingProfileFields.length > 0))
  const isExistingDraft = normStatus === "Draft"
  const isExistingOpenJob = normStatus === "Open"
  const isExistingExpired = Boolean(
    existingJob &&
      !isExistingDraft &&
      (normStatus === "Expired" ||
        (existingJob.expiredAtUtc && new Date(existingJob.expiredAtUtc).getTime() <= Date.now()))
  )
  const isExistingClosedOrExpired = normStatus === "Closed" || isExistingExpired
  const isChangesRequested = existingJob
    ? getManagerModerationBadge(existingJob.managerModerationStatus)[0] === "Cần chỉnh sửa"
    : false
  const isModerationRejected = existingJob
    ? getManagerModerationBadge(existingJob.managerModerationStatus)[0] === "Quản lý từ chối" ||
      getAiModerationBadge(existingJob.aiModerationStatus)[0] === "AI: Từ chối"
    : false
  const isLockedByApplications = isExistingOpenJob && jobHasApplications && !isChangesRequested
  const isRestrictedChangesRequested = isExistingOpenJob && jobHasApplications && isChangesRequested
  const isFormReadOnly = isExistingClosedOrExpired || isLockedByApplications || isModerationRejected
  const isCoreTermsLocked = isFormReadOnly || isRestrictedChangesRequested

  const originalDraft = useRef<{ jobId: number | undefined; snapshot: string } | null>(null)
  const draftSnapshot = JSON.stringify({
    title,
    categoryId: id || categoryId !== (categoriesList[0]?.id ?? 1) ? categoryId : null,
    address,
    latitude,
    longitude,
    locationOrigin,
    isGeocodeFallback,
    salary,
    salaryType,
    urgent,
    desc,
    req,
    coverChanged: Boolean(coverFile) || coverRemoved,
    deadlineDate,
    deadlineTime,
    scheduleMode,
    shifts,
    recurringShifts,
    projectVacancies,
    projectDeadlineDate,
    projectDeadlineTime,
    isRemote,
    criteria,
    newShift: [newShiftDate, newShiftStart, newShiftEnd, newShiftVacancies],
    newRecurringShift: [newRecurName, newRecurDays, newRecurStart, newRecurEnd, newRecurStartDate, newRecurEndDate, newRecurVacancies],
    newCriterion: [newCritName, newCritValue, newCritRequired],
  })

  useEffect(() => {
    if (loading) {
      originalDraft.current = null
    } else if (originalDraft.current === null || originalDraft.current.jobId !== id) {
      originalDraft.current = { jobId: id, snapshot: draftSnapshot }
    }
  }, [draftSnapshot, id, loading])

  useUnsavedChangesGuard(
    !loading && !submitting && !isFormReadOnly &&
    originalDraft.current !== null && originalDraft.current.jobId === id &&
    originalDraft.current.snapshot !== draftSnapshot,
  )
  const totalVacancies =
    scheduleMode === "SPECIFIC"
      ? shifts.reduce((acc, s) => acc + s.vacancies, 0)
      : scheduleMode === "RECURRING"
      ? recurringShifts.reduce((acc, s) => acc + s.vacancies, 0)
      : typeof projectVacancies === "number"
      ? projectVacancies
      : Number(projectVacancies) || 0

  const formatShiftTimeLabel = (startTime: string, endTime: string) =>
    formatShiftTimeRange(startTime, endTime, " - ")

  const getTodayVietnamIsoDate = (): string => {
    const vn = new Date(Date.now() + 7 * 60 * 60 * 1000)
    return vn.toISOString().slice(0, 10)
  }

  const getVietnamShiftStartMs = (isoDate: string, hhmm: string): number => {
    const shortTime = toShortTime(hhmm)
    return Date.parse(`${isoDate}T${shortTime}:00+07:00`)
  }

  const getFirstRecurringDateIso = (
    startDate: string,
    endDate: string,
    daysOfWeek: number[]
  ): string | null => {
    if (!startDate || !endDate || endDate < startDate || daysOfWeek.length === 0) return null
    const daySet = new Set(daysOfWeek.map((d) => (d === 0 ? 7 : d)))
    const firstUtc = new Date(`${startDate}T00:00:00Z`)
    const lastUtc = new Date(`${endDate}T00:00:00Z`)
    const totalDays = Math.floor((lastUtc.getTime() - firstUtc.getTime()) / 86_400_000) + 1
    const maxOffset = Math.min(totalDays - 1, 6)
    for (let offset = 0; offset <= maxOffset; offset++) {
      const cur = new Date(firstUtc.getTime() + offset * 86_400_000)
      const isoDay = ((cur.getUTCDay() + 6) % 7) + 1
      if (daySet.has(isoDay)) {
        return cur.toISOString().slice(0, 10)
      }
    }
    return null
  }

  const areDuplicateRecurringGroups = (
    a: { startDate: string; endDate: string; daysOfWeek: number[]; startTime: string; endTime: string },
    b: { startDate: string; endDate: string; daysOfWeek: number[]; startTime: string; endTime: string }
  ): boolean => {
    const dateRangesOverlap = a.startDate <= b.endDate && b.startDate <= a.endDate
    if (!dateRangesOverlap) return false
    if (toShortTime(a.startTime) !== toShortTime(b.startTime) || toShortTime(a.endTime) !== toShortTime(b.endTime)) {
      return false
    }
    const normDaysA = Array.from(new Set(a.daysOfWeek.map((d) => (d === 0 ? 7 : d)))).sort((x, y) => x - y).join(",")
    const normDaysB = Array.from(new Set(b.daysOfWeek.map((d) => (d === 0 ? 7 : d)))).sort((x, y) => x - y).join(",")
    return normDaysA === normDaysB
  }

  const cancelEditShift = () => {
    setEditingShiftIndex(null)
    setNewShiftDate("")
    setNewShiftStart("")
    setNewShiftEnd("")
    setNewShiftVacancies("")
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  const startEditShift = (index: number) => {
    const target = shifts[index]
    if (!target) return
    if (target.hasApplications) {
      setErr((prev) => ({
        ...prev,
        shift: "Ca làm việc đã có ứng viên nộp đơn nên chỉ được điều chỉnh số lượng chỉ tiêu.",
      }))
      return
    }
    setEditingShiftIndex(index)
    setNewShiftDate(target.workDate)
    setNewShiftStart(toShortTime(target.startTime))
    setNewShiftEnd(toShortTime(target.endTime))
    setNewShiftVacancies(target.vacancies)
    setShiftBatchNotice("")
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  // Shift handlers
  const addShift = () => {
    const isEditingShift = editingShiftIndex !== null && editingShiftIndex >= 0 && editingShiftIndex < shifts.length
    if (!isEditingShift && shifts.length >= 10) {
      setErr((prev) => ({ ...prev, shift: "Mỗi tin tuyển dụng chỉ được thiết lập tối đa 10 ca làm việc." }))
      return
    }
    const todayStr = getTodayVietnamIsoDate()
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
    if (newShiftDate === todayStr && getVietnamShiftStartMs(newShiftDate, normStart) <= Date.now()) {
      setErr((prev) => ({
        ...prev,
        shift: "Giờ bắt đầu ca làm việc trong hôm nay đã trôi qua. Vui lòng chọn khung giờ trong tương lai.",
      }))
      return
    }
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
        shift: `Thời lượng ca làm việc không được vượt quá 10 tiếng (hiện tại: ${formatShiftDurationVi(normStart, normEnd)}).`,
      }))
      return
    }
    const vac = typeof newShiftVacancies === "number" ? newShiftVacancies : Number(newShiftVacancies)
    if (!vac || vac < 1 || !Number.isInteger(vac) || vac > 20) {
      setErr((prev) => ({ ...prev, shift: "Số lượng tuyển mỗi ca phải là số nguyên từ 1 đến 20 người." }))
      return
    }

    // Check overlap with existing shifts across real time intervals (including overnight shifts spilling into the next morning)
    const newInterval = getShiftIntervalMs(newShiftDate, normStart, normEnd)
    const overlapping = shifts.find((s, idx) => {
      if (isEditingShift && idx === editingShiftIndex) return false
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

    if (isEditingShift) {
      const targetIdx = editingShiftIndex
      setShifts((prev) =>
        prev.map((s, idx) =>
          idx === targetIdx
            ? {
                ...s,
                workDate: newShiftDate,
                startTime: normStart,
                endTime: normEnd,
                vacancies: vac,
              }
            : s
        )
      )
      setEditingShiftIndex(null)
      setNewShiftDate("")
      setNewShiftStart("")
      setNewShiftEnd("")
      setNewShiftVacancies("")
      setShiftBatchNotice(`✓ Đã cập nhật Ca ${targetIdx + 1} (${formatWorkDateVi(newShiftDate)}, ${toShortTime(normStart)} – ${toShortTime(normEnd)}).`)
    } else {
      setShifts((prev) => [
        ...prev,
        {
          workDate: newShiftDate,
          startTime: normStart,
          endTime: normEnd,
          vacancies: vac,
        },
      ])
    }
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  const updateShiftVacancies = (index: number, newVac: number) => {
    if (newVac < 1 || newVac > 20 || !Number.isInteger(newVac)) return
    setShifts((prev) =>
      prev.map((s, i) => {
        if (i !== index) return s
        const minVac = Math.max(1, (s.confirmedCount ?? 0) + (s.activeOfferedCount ?? 0))
        return { ...s, vacancies: Math.min(20, Math.max(minVac, newVac)) }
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
    if (editingShiftIndex === index) {
      cancelEditShift()
    } else if (editingShiftIndex !== null && index < editingShiftIndex) {
      setEditingShiftIndex(editingShiftIndex - 1)
    }
    setShifts((prev) => prev.filter((_, i) => i !== index))
  }

  const cancelEditRecurringShift = () => {
    setEditingRecurIndex(null)
    setNewRecurName("")
    setNewRecurVacancies("")
    setNewRecurStart("")
    setNewRecurEnd("")
    setNewRecurStartDate("")
    setNewRecurEndDate("")
    setNewRecurDays([])
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  const startEditRecurringShift = (index: number) => {
    const target = recurringShifts[index]
    if (!target) return
    if (target.hasApplications) {
      setErr((prev) => ({
        ...prev,
        shift: "Nhóm ca đã có ứng viên nộp đơn nên chỉ được điều chỉnh số lượng chỉ tiêu.",
      }))
      return
    }
    setEditingRecurIndex(index)
    setNewRecurName(target.shiftName || "")
    setNewRecurDays(
      Array.from(
        new Set(target.daysOfWeek.map((d) => (d === 0 ? 7 : d)).filter((d) => d >= 1 && d <= 7))
      ).sort((a, b) => a - b)
    )
    setNewRecurStart(toShortTime(target.startTime))
    setNewRecurEnd(toShortTime(target.endTime))
    setNewRecurStartDate(target.startDate.slice(0, 10))
    setNewRecurEndDate(target.endDate.slice(0, 10))
    setNewRecurVacancies(target.vacancies)
    setShiftBatchNotice("")
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  const toggleRecurDay = (day: number) => {
    const normalized = day === 0 ? 7 : day
    setNewRecurDays((prev) =>
      prev.includes(normalized) ? prev.filter((d) => d !== normalized) : [...prev, normalized].sort((a, b) => a - b)
    )
    setShiftBatchNotice("")
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
  }

  const addRecurringShift = () => {
    const isEditingRecur =
      editingRecurIndex !== null && editingRecurIndex >= 0 && editingRecurIndex < recurringShifts.length
    if (!isEditingRecur && recurringShifts.length >= 10) {
      setErr((prev) => ({ ...prev, shift: "Mỗi tin tuyển dụng chỉ được thiết lập tối đa 10 nhóm ca lặp lại." }))
      return
    }
    const normalizedDays = Array.from(
      new Set(newRecurDays.map((d) => (d === 0 ? 7 : d)).filter((d) => d >= 1 && d <= 7))
    ).sort((a, b) => a - b)
    if (normalizedDays.length === 0) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn ít nhất 1 thứ làm việc trong tuần." }))
      return
    }
    if (!newRecurStart || !newRecurEnd) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn giờ bắt đầu và kết thúc." }))
      return
    }
    const normStart = toTimeSpanString(newRecurStart)
    const normEnd = toTimeSpanString(newRecurEnd)
    if (normStart === normEnd) {
      setErr((prev) => ({ ...prev, shift: "Giờ bắt đầu và giờ kết thúc không được trùng nhau." }))
      return
    }
    const duration = getShiftDurationMinutes(normStart, normEnd)
    if (duration < MIN_SHIFT_DURATION_MINUTES) {
      setErr((prev) => ({
        ...prev,
        shift: `Thời lượng ca làm việc tối thiểu phải từ 1 tiếng (hiện tại: ${formatShiftDurationVi(normStart, normEnd)}).`,
      }))
      return
    }
    if (duration > MAX_SHIFT_DURATION_MINUTES) {
      const sShort = toShortTime(normStart)
      const eShort = toShortTime(normEnd)
      const overnightHint = eShort < sShort ? ` (${sShort} → ${eShort} ngày hôm sau)` : ""
      setErr((prev) => ({
        ...prev,
        shift: `Thời lượng ca làm việc không được vượt quá 10 tiếng (hiện tại: ${formatShiftDurationVi(normStart, normEnd)}${overnightHint}).`,
      }))
      return
    }

    const name = newRecurName.trim()
    const finalName = name || generateAutoShiftName(normStart, normEnd)
    if (finalName.length > 100) {
      setErr((prev) => ({ ...prev, shift: "Tên nhóm ca không được vượt quá 100 ký tự." }))
      return
    }

    const todayStr = getTodayVietnamIsoDate()
    if (!newRecurStartDate) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn ngày bắt đầu chu kỳ làm việc." }))
      return
    }
    if (newRecurStartDate < todayStr) {
      setErr((prev) => ({ ...prev, shift: "Ngày bắt đầu chu kỳ không được nằm trong quá khứ." }))
      return
    }
    if (!newRecurEndDate) {
      setErr((prev) => ({ ...prev, shift: "Vui lòng chọn ngày kết thúc chu kỳ làm việc." }))
      return
    }
    if (newRecurEndDate < newRecurStartDate) {
      setErr((prev) => ({ ...prev, shift: "Ngày kết thúc không được trước ngày bắt đầu." }))
      return
    }
    const firstRecurringIso = getFirstRecurringDateIso(newRecurStartDate, newRecurEndDate, normalizedDays)
    if (!firstRecurringIso) {
      setErr((prev) => ({ ...prev, shift: "Khoảng ngày đã chọn phải có ít nhất một buổi làm theo các thứ đã chọn." }))
      return
    }
    if (firstRecurringIso === todayStr && getVietnamShiftStartMs(firstRecurringIso, normStart) <= Date.now()) {
      setErr((prev) => ({
        ...prev,
        shift: "Buổi làm đầu tiên của nhóm ca diễn ra trong hôm nay nhưng giờ bắt đầu đã trôi qua.",
      }))
      return
    }
    const candidateRecur = {
      startDate: newRecurStartDate,
      endDate: newRecurEndDate,
      daysOfWeek: normalizedDays,
      startTime: normStart,
      endTime: normEnd,
    }
    const duplicateRecur = recurringShifts.find((existing, idx) => {
      if (isEditingRecur && idx === editingRecurIndex) return false
      return areDuplicateRecurringGroups(existing, candidateRecur)
    })
    if (duplicateRecur) {
      setErr((prev) => ({
        ...prev,
        shift: `Nhóm ca này trùng hệt lịch (các thứ, khung giờ và giai đoạn) với "${duplicateRecur.shiftName || "nhóm ca đã có"}". Bạn có thể tăng số người cần tuyển trên nhóm ca đó thay vì tạo trùng.`,
      }))
      return
    }
    const vac = typeof newRecurVacancies === "number" ? newRecurVacancies : Number(newRecurVacancies)
    if (!vac || vac < 1 || !Number.isInteger(vac) || vac > 20) {
      setErr((prev) => ({ ...prev, shift: "Số lượng tuyển mỗi nhóm ca phải từ 1 đến 20 người." }))
      return
    }

    if (isEditingRecur) {
      const targetIdx = editingRecurIndex
      setRecurringShifts((prev) =>
        prev.map((r, idx) =>
          idx === targetIdx
            ? {
                ...r,
                shiftName: finalName,
                daysOfWeek: normalizedDays,
                startTime: normStart,
                endTime: normEnd,
                startDate: newRecurStartDate,
                endDate: newRecurEndDate,
                vacancies: vac,
              }
            : r
        )
      )
      setEditingRecurIndex(null)
      setShiftBatchNotice(
        `✓ Đã cập nhật nhóm ca "${finalName}" (${formatDaysOfWeekVi(normalizedDays)}, ${toShortTime(normStart)} – ${toShortTime(normEnd)}).`
      )
    } else {
      setRecurringShifts((prev) => [
        ...prev,
        {
          shiftName: finalName,
          daysOfWeek: normalizedDays,
          startTime: normStart,
          endTime: normEnd,
          startDate: newRecurStartDate,
          endDate: newRecurEndDate,
          vacancies: vac,
        },
      ])
      setShiftBatchNotice(
        `✓ Đã thêm nhóm ca "${finalName}" (${formatDaysOfWeekVi(normalizedDays)}, ${toShortTime(normStart)} – ${toShortTime(normEnd)}).`
      )
    }
    setErr((prev) => {
      const copy = { ...prev }
      delete copy.shift
      return copy
    })
    setNewRecurName("")
    setNewRecurVacancies("")
    setNewRecurStart("")
    setNewRecurEnd("")
    setNewRecurStartDate("")
    setNewRecurEndDate("")
    setNewRecurDays([])
  }

  const removeRecurringShift = (index: number) => {
    const target = recurringShifts[index]
    if (target?.hasApplications) {
      setErr((prev) => ({
        ...prev,
        shift: "Không thể xóa nhóm ca đã có ứng viên nộp đơn (chỉ được phép điều chỉnh chỉ tiêu).",
      }))
      return
    }
    if (editingRecurIndex === index) {
      cancelEditRecurringShift()
    } else if (editingRecurIndex !== null && index < editingRecurIndex) {
      setEditingRecurIndex(editingRecurIndex - 1)
    }
    setRecurringShifts((prev) => prev.filter((_, i) => i !== index))
  }

  const updateRecurringShiftVacancies = (index: number, newVac: number) => {
    if (newVac < 1 || newVac > 20 || !Number.isInteger(newVac)) return
    setRecurringShifts((prev) =>
      prev.map((r, i) => {
        if (i !== index) return r
        const minVac = Math.max(1, (r.confirmedCount ?? 0) + (r.activeOfferedCount ?? 0))
        return { ...r, vacancies: Math.min(20, Math.max(minVac, newVac)) }
      })
    )
  }

  const handleUseCompanyAddress = () => {
    const compAddr = (r?.company?.address ?? "").trim()
    if (compAddr && compAddr.length >= 5) {
      setAddress(compAddr)
      invalidateLocationForAddressChange()
      if (err.address) {
        setErr((prev) => {
          const next = { ...prev }
          delete next.address
          return next
        })
      }
      void handleAutoGeocode(compAddr)
    } else {
      setErr((prev) => ({
        ...prev,
        address: "Hồ sơ của bạn chưa lưu địa chỉ. Vui lòng nhập địa chỉ bên dưới hoặc cập nhật trong Cài đặt hồ sơ.",
      }))
    }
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
    if (trimmedName.length < 2) {
      setErr((prev) => ({ ...prev, crit: "Tên tiêu chí phải có ít nhất 2 ký tự." }))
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
    if (trimmedVal.length < 2) {
      setErr((prev) => ({ ...prev, crit: "Mô tả tiêu chí phải có ít nhất 2 ký tự." }))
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

  const setFieldError = (key: string, message?: string) => {
    setErr((prev) => {
      if (!message) {
        if (!prev[key]) return prev
        const next = { ...prev }
        delete next[key]
        return next
      }
      if (prev[key] === message) return prev
      return { ...prev, [key]: message }
    })
  }

  const validateTitleField = (val: string): string | undefined => {
    const trimmed = val.trim()
    if (!trimmed) return "Vui lòng nhập tiêu đề công việc."
    if (trimmed.length < 5) return "Tiêu đề công việc cần ít nhất 5 ký tự."
    if (trimmed.length > 150) return "Tiêu đề công việc không được vượt quá 150 ký tự."
    return undefined
  }

  const validateDescField = (val: string): string | undefined => {
    const trimmed = val.trim()
    if (trimmed.length < 10) return "Mô tả công việc cần ít nhất 10 ký tự."
    if (trimmed.length > 2000) return "Mô tả công việc không được vượt quá 2000 ký tự."
    return undefined
  }

  const validateReqField = (val: string): string | undefined => {
    if (val.trim().length > 2000) return "Yêu cầu công việc không được vượt quá 2000 ký tự."
    return undefined
  }

  const validateAddressField = (val: string, remote: boolean): string | undefined => {
    const trimmed = val.trim()
    if (remote) {
      if (trimmed.length > 255) return "Địa chỉ không được vượt quá 255 ký tự."
      return undefined
    }
    if (!trimmed) return "Vui lòng nhập địa chỉ làm việc hoặc chọn vị trí trên bản đồ."
    if (trimmed.length < 5) return "Địa chỉ làm việc cần ít nhất 5 ký tự."
    if (trimmed.length > 255) return "Địa chỉ làm việc không được vượt quá 255 ký tự."
    return undefined
  }

  const validateSalaryField = (
    val: string,
    sType: SalaryType,
    sMode: "SPECIFIC" | "RECURRING" | "DEADLINE"
  ): string | undefined => {
    const parsedSalary = val.trim() === "" ? null : Number(val)
    if (parsedSalary === null) return "Vui lòng nhập mức lương."
    if (Number.isNaN(parsedSalary) || parsedSalary < 0) return "Mức lương phải là số dương hợp lệ."
    if (!Number.isInteger(parsedSalary)) return "Mức lương phải là số nguyên (không có phần thập phân)."

    const bounds = {
      HOURLY: { min: 10000, max: 1000000, text: "theo giờ phải nằm trong khoảng từ 10.000 đến 1.000.000 VNĐ." },
      SHIFT: { min: 50000, max: 5000000, text: "theo ca phải nằm trong khoảng từ 50.000 đến 5.000.000 VNĐ." },
      DAILY: { min: 100000, max: 10000000, text: "theo ngày phải nằm trong khoảng từ 100.000 đến 10.000.000 VNĐ." },
      MONTHLY: { min: 1000000, max: 50000000, text: "theo tháng phải nằm trong khoảng từ 1.000.000 đến 50.000.000 VNĐ." },
      PROJECT: { min: 50000, max: 100000000, text: "theo dự án phải nằm trong khoảng từ 50.000 đến 100.000.000 VNĐ." },
    }[sType] || { min: 10000, max: 1000000, text: "theo giờ phải nằm trong khoảng từ 10.000 đến 1.000.000 VNĐ." }

    if (parsedSalary < bounds.min || parsedSalary > bounds.max) {
      return `Mức lương ${bounds.text}`
    }

    if (sMode === "SPECIFIC" && (sType === "MONTHLY" || sType === "PROJECT")) {
      return "Việc làm theo ca cụ thể không hỗ trợ mức lương theo tháng hoặc theo dự án."
    }
    if (sMode === "RECURRING" && sType === "PROJECT") {
      return "Việc làm Part-time định kỳ không hỗ trợ mức lương theo dự án."
    }
    if (sMode === "DEADLINE" && sType !== "PROJECT") {
      return "Công việc Dự án / Freelance chỉ hỗ trợ mức lương theo dự án (VNĐ/dự án)."
    }
    return undefined
  }

  const validateScheduleStepField = (): string | undefined => {
    if (scheduleMode === "SPECIFIC") {
      if (editingShiftIndex !== null) {
        return `Bạn đang chỉnh sửa dở Ca ${editingShiftIndex + 1}. Vui lòng bấm "Lưu ca" hoặc "Hủy sửa" trước khi tiếp tục.`
      }
      if (shifts.length === 0) return "Vui lòng thêm ít nhất 1 ca làm việc cụ thể."
      if (shifts.length > 10) return "Mỗi tin tuyển dụng chỉ được thiết lập tối đa 10 ca làm việc."
      for (const s of shifts) {
        if (!s.vacancies || s.vacancies < 1 || s.vacancies > 20 || !Number.isInteger(s.vacancies)) {
          return "Số lượng tuyển mỗi ca phải là số nguyên từ 1 đến 20 người."
        }
      }
      const intervals = shifts
        .map((s) => ({ shift: s, ...getShiftIntervalMs(s.workDate, s.startTime, s.endTime) }))
        .sort((a, b) => a.startMs - b.startMs)
      for (let i = 0; i < intervals.length - 1; i++) {
        if (intervals[i].startMs < intervals[i + 1].endMs && intervals[i + 1].startMs < intervals[i].endMs) {
          const s1 = intervals[i].shift
          const s2 = intervals[i + 1].shift
          return `Hai ca làm việc bị trùng khung giờ (${formatWorkDateVi(s1.workDate)} ${formatShiftTimeLabel(s1.startTime, s1.endTime)} và ${formatWorkDateVi(s2.workDate)} ${formatShiftTimeLabel(s2.startTime, s2.endTime)}).`
        }
      }
      return undefined
    }
    if (scheduleMode === "RECURRING") {
      if (editingRecurIndex !== null) {
        return `Bạn đang chỉnh sửa dở nhóm ca #${editingRecurIndex + 1}. Vui lòng bấm "Lưu nhóm ca" hoặc "Hủy sửa" trước khi tiếp tục.`
      }
      if (recurringShifts.length === 0) return "Vui lòng thêm ít nhất 1 nhóm ca làm việc định kỳ."
      if (recurringShifts.length > 10) return "Mỗi tin tuyển dụng chỉ được thiết lập tối đa 10 nhóm ca lặp lại."
      for (const r of recurringShifts) {
        if (r.shiftName.trim().length > 100) return "Tên nhóm ca không được vượt quá 100 ký tự."
        if (!r.daysOfWeek || r.daysOfWeek.length === 0) return "Vui lòng chọn ít nhất 1 ngày làm việc trong tuần cho mỗi nhóm ca."
        if (!r.startDate || !r.endDate || r.endDate < r.startDate) return "Ngày kết thúc chu kỳ làm việc không được nhỏ hơn ngày bắt đầu."
        if (!r.vacancies || r.vacancies < 1 || r.vacancies > 20 || !Number.isInteger(r.vacancies)) {
          return "Số lượng tuyển mỗi nhóm ca phải là số nguyên từ 1 đến 20 người."
        }
      }
      return undefined
    }
    const pVac = typeof projectVacancies === "number" ? projectVacancies : Number(projectVacancies)
    if (!pVac || pVac < 1 || !Number.isInteger(pVac) || pVac > 20) {
      return "Vui lòng nhập số lượng người cần tuyển (từ 1 đến 20 người)."
    }
    return undefined
  }

  const validateProjectDeadlineField = (): string | undefined => {
    if (scheduleMode !== "DEADLINE") return undefined
    if (!projectDeadlineDate) return "Vui lòng chọn ngày hạn chót bàn giao kết quả."
    const delivery = parseDeadline(projectDeadlineDate, projectDeadlineTime)
    if (!delivery) return "Định dạng ngày giờ bàn giao không hợp lệ."
    if (delivery.getTime() <= Date.now()) return "Hạn chót bàn giao phải lớn hơn thời điểm hiện tại."
    return undefined
  }

  const validateDeadlineField = (dDate: string, dTime: string): string | undefined => {
    if (!dDate) return "Vui lòng chọn hạn đóng nhận hồ sơ."
    const d = parseDeadline(dDate, dTime)
    if (!d) return "Định dạng ngày giờ hạn nộp không hợp lệ."
    if (d.getTime() <= Date.now()) return "Hạn đóng nhận hồ sơ phải lớn hơn thời điểm hiện tại."
    const refMs =
      isExistingOpenJob && existingJob?.createdAtUtc
        ? new Date(existingJob.createdAtUtc).getTime()
        : Date.now()
    const maxLifetimeMs = refMs + 60 * 24 * 60 * 60 * 1000
    if (d.getTime() > maxLifetimeMs) {
      return "Hạn đóng nhận hồ sơ không được vượt quá 60 ngày kể từ ngày đăng tin."
    }
    if (scheduleMode === "SPECIFIC" && shifts.length > 0) {
      const todayStr = getTodayVietnamIsoDate()
      const relevantShifts = shifts.filter((s) => !s.id || s.workDate >= todayStr)
      if (relevantShifts.length > 0) {
        const earliest = relevantShifts
          .map((s) => ({ shift: s, startMs: getVietnamShiftStartMs(s.workDate, s.startTime) }))
          .sort((a, b) => a.startMs - b.startMs)[0]
        if (earliest && d.getTime() > earliest.startMs) {
          const formattedEarliest = earliest.shift.workDate.split("-").reverse().join("/")
          return `Hạn đóng nhận hồ sơ không được sau giờ bắt đầu ca sớm nhất (${toShortTime(earliest.shift.startTime)} ngày ${formattedEarliest}).`
        }
      }
    } else if (scheduleMode === "RECURRING" && recurringShifts.length > 0) {
      const todayStr = getTodayVietnamIsoDate()
      const relevantGroups = recurringShifts.filter((r) => !r.id || r.startDate >= todayStr)
      if (relevantGroups.length > 0) {
        const earliest = relevantGroups
          .map((r) => {
            const firstIso = getFirstRecurringDateIso(r.startDate, r.endDate, r.daysOfWeek) ?? r.startDate
            return { firstIso, startTime: r.startTime, startMs: getVietnamShiftStartMs(firstIso, r.startTime) }
          })
          .sort((a, b) => a.startMs - b.startMs)[0]
        if (earliest && d.getTime() > earliest.startMs) {
          const formattedEarliest = earliest.firstIso.split("-").reverse().join("/")
          return `Hạn đóng nhận hồ sơ không được sau buổi làm đầu tiên của lịch lặp (${toShortTime(earliest.startTime)} ngày ${formattedEarliest}).`
        }
      }
    } else if (scheduleMode === "DEADLINE") {
      const delivery = parseDeadline(projectDeadlineDate, projectDeadlineTime)
      if (delivery && d.getTime() >= delivery.getTime()) {
        return "Hạn đóng nhận hồ sơ phải trước hạn hoàn thành bàn giao dự án."
      }
    }
    return undefined
  }

  const validateCurrentStepAndAdvance = () => {
    if (activeStep === "INFO") {
      const stepErr: Record<string, string> = {}
      const titleErr = validateTitleField(title)
      if (titleErr) stepErr.title = titleErr
      const descErr = validateDescField(desc)
      if (descErr) stepErr.desc = descErr
      const reqErr = validateReqField(req)
      if (reqErr) stepErr.req = reqErr
      const addrErr = validateAddressField(address, isRemote)
      if (addrErr) stepErr.address = addrErr
      const salErr = validateSalaryField(salary, salaryType, scheduleMode)
      if (salErr) stepErr.salary = salErr

      if (Object.keys(stepErr).length > 0) {
        setErr((prev) => ({ ...prev, ...stepErr }))
        scrollToFirstError()
        return
      }
      setActiveStep("SCHEDULE")
      window.scrollTo({ top: 0, behavior: "smooth" })
      return
    }
    if (activeStep === "SCHEDULE") {
      const shiftErr = validateScheduleStepField()
      const projectDeadlineErr = validateProjectDeadlineField()
      setFieldError("shift", shiftErr)
      setFieldError("projectDeadline", projectDeadlineErr)
      if (shiftErr || projectDeadlineErr) {
        scrollToFirstError()
        return
      }
      setActiveStep("CRITERIA")
      window.scrollTo({ top: 0, behavior: "smooth" })
    }
  }

  const submit = async (publish: boolean, skipPublishConfirm = false) => {
    if (publish && needsContactMethod) return
    if (submitting) return
    const n: Record<string, string> = {}
    const titleErr = validateTitleField(title)
    if (titleErr) n.title = titleErr
    const descErr = validateDescField(desc)
    if (descErr) n.desc = descErr
    const reqErr = validateReqField(req)
    if (reqErr) n.req = reqErr
    if (!isRestrictedChangesRequested) {
      const addrErr = validateAddressField(address, isRemote)
      if (addrErr) n.address = addrErr
      const salErr = validateSalaryField(salary, salaryType, scheduleMode)
      if (salErr) n.salary = salErr
    }

    let parsedLat: number | null = null
    let parsedLng: number | null = null
    if (!isRemote) {
      const hasLat = latitude.trim() !== ""
      const hasLng = longitude.trim() !== ""
      if (hasLat !== hasLng) {
        if (!isRestrictedChangesRequested) {
          n.gps = "Vui lòng nhập đầy đủ cả Vĩ độ (Latitude) và Kinh độ (Longitude), hoặc để trống cả hai."
        }
      } else if (hasLat && hasLng) {
        parsedLat = Number(latitude)
        parsedLng = Number(longitude)
        if (!isRestrictedChangesRequested) {
          if (Number.isNaN(parsedLat) || parsedLat < -90 || parsedLat > 90) {
            n.gps = "Vĩ độ (Latitude) phải nằm trong khoảng từ -90 đến 90."
          } else if (Number.isNaN(parsedLng) || parsedLng < -180 || parsedLng > 180) {
            n.gps = "Kinh độ (Longitude) phải nằm trong khoảng từ -180 đến 180."
          }
        }
      }
    }

    if (!isRestrictedChangesRequested) {
      const shiftErr = validateScheduleStepField()
      if (shiftErr) n.shift = shiftErr

      const projectDeadlineErr = validateProjectDeadlineField()
      if (projectDeadlineErr) n.projectDeadline = projectDeadlineErr

      const deadlineErr = validateDeadlineField(deadlineDate, deadlineTime)
      if (deadlineErr) n.deadline = deadlineErr
    }

    if (criteria.length > 5) {
      n.crit = "Tối đa 5 tiêu chí sàng lọc AI cho mỗi tin tuyển dụng."
    } else if (criteria.length > 0) {
      const seenCriteriaNames = new Set<string>()
      for (let i = 0; i < criteria.length; i++) {
        const cName = criteria[i].criterionName.trim()
        const cValue = criteria[i].criterionValue.trim()
        if (cName.length < 2 || cName.length > 150) {
          n.crit = `Tiêu chí #${i + 1}: Tên tiêu chí phải từ 2 đến 150 ký tự.`
          break
        }
        const normalizedName = cName.toLowerCase()
        if (seenCriteriaNames.has(normalizedName)) {
          n.crit = `Tiêu chí #${i + 1}: Tên tiêu chí "${cName}" bị trùng lặp.`
          break
        }
        seenCriteriaNames.add(normalizedName)
        if (cValue.length < 2 || cValue.length > 500) {
          n.crit = `Tiêu chí #${i + 1}: Giá trị yêu cầu phải từ 2 đến 500 ký tự.`
          break
        }
      }
    }

    if (isExistingClosedOrExpired) {
      setMsg("Tin tuyển dụng này đã đóng hoặc đã hết hạn nên không thể chỉnh sửa nội dung.")
      scrollToMsg()
      return
    }
    if (isModerationRejected) {
      setMsg("Tin tuyển dụng đã bị từ chối kiểm duyệt nên không thể chỉnh sửa nội dung.")
      scrollToMsg()
      return
    }
    if (isLockedByApplications) {
      setMsg("Tin tuyển dụng đã có ứng viên nộp hồ sơ nên không thể chỉnh sửa. Bạn chỉ có thể quản lý ứng viên hoặc đóng tin.")
      scrollToMsg()
      return
    }

    if (publish && (!id || normStatus === "Draft")) {
      if (urgent && (r?.quota?.urgent ?? 0) <= 0) {
        setMsg("Bạn đã hết lượt đăng tin tuyển gấp (Số dư: 0). Vui lòng mua thêm gói tin hoặc chuyển về tin thường.")
        scrollToMsg()
        return
      }
      if (!urgent && (r?.quota?.normal ?? 0) <= 0) {
        setMsg("Bạn đã hết lượt đăng tin tiêu chuẩn (Số dư: 0). Vui lòng mua thêm gói tin hoặc bấm 'Lưu bản nháp'.")
        scrollToMsg()
        return
      }
    }

    setErr(n)
    if (Object.keys(n).length > 0) {
      if (n.title || n.salary || n.address || n.gps || n.desc || n.req) {
        setActiveStep("INFO")
      } else if (n.shift || n.projectDeadline) {
        setActiveStep("SCHEDULE")
      } else if (n.crit) {
        setActiveStep("CRITERIA")
      }
      scrollToFirstError()
      return
    }

    if (publish && (!id || normStatus === "Draft") && !skipPublishConfirm) {
      setConfirmPublishModal(true)
      return
    }

    setConfirmPublishModal(false)
    setSubmitting(true)
    setMsg("")

    // Chuyển đổi hạn chót (Ngày + Giờ:Phút) sang UTC ISO string
    const expiredIso = parseDeadline(deadlineDate, deadlineTime)?.toISOString() ?? null

    const jobTypeNumeric =
      scheduleMode === "SPECIFIC" ? 1 : scheduleMode === "RECURRING" ? 2 : 3

    const projectDeadlineIso = scheduleMode === "DEADLINE"
      ? parseDeadline(projectDeadlineDate, projectDeadlineTime)?.toISOString() ?? null
      : null

    const finalAddress = isRemote
      ? (address.trim() || "Làm việc trực tuyến (Online)")
      : address.trim()

    const parsedSalary = salary.trim() === "" ? null : Number(salary)

    const payloadCommon = {
      jobType: jobTypeNumeric,
      categoryId,
      title: title.trim(),
      description: desc.trim(),
      requirements: req.trim() || null,
      urgent,
      address: finalAddress,
      latitude: isRemote && !parsedLat ? undefined : (parsedLat ?? undefined),
      longitude: isRemote && !parsedLng ? undefined : (parsedLng ?? undefined),
      locationOrigin,
      isGeocodeFallback,
      salary: parsedSalary,
      salaryType: salaryType,
      expiredAtUtc:
        isRestrictedChangesRequested && existingJob
          ? (existingJob.expiredAtUtc ?? expiredIso)
          : expiredIso,
      publishNow: publish,
      vacancies: jobTypeNumeric === 3 ? (projectVacancies ? Number(projectVacancies) : 1) : undefined,
      deadline:
        isRestrictedChangesRequested && existingJob
          ? (existingJob.deadline ?? projectDeadlineIso)
          : projectDeadlineIso,
      isRemote: Boolean(isRemote),
      shifts:
        jobTypeNumeric === 1
          ? shifts.map((s) => ({
              id: s.id,
              workDate: s.workDate,
              startTime: s.startTime.length === 5 ? `${s.startTime}:00` : s.startTime,
              endTime: s.endTime.length === 5 ? `${s.endTime}:00` : s.endTime,
              vacancies: s.vacancies,
            }))
          : [],
      recurringShifts:
        jobTypeNumeric === 2
          ? recurringShifts.map((r) => ({
              id: r.id,
              shiftName: r.shiftName,
              daysOfWeek: JSON.stringify(r.daysOfWeek),
              startTime: r.startTime.length === 5 ? `${r.startTime}:00` : r.startTime,
              endTime: r.endTime.length === 5 ? `${r.endTime}:00` : r.endTime,
              startDate: r.startDate,
              endDate: r.endDate,
              vacancies: r.vacancies,
            }))
          : [],
    }

    const updateCriteria = criteria.map(({ id, criterionName, criterionValue, isRequired }) => ({
      id, criterionName, criterionValue, isRequired,
    }))

    try {
      if (id) {
        const shouldHoldForCover = Boolean(coverFile) && (publish || !isExistingDraft)
        const shouldHoldForCoverRemoval = Boolean(!coverFile && coverRemoved && coverImageUrl) && (publish || !isExistingDraft)
        await recruitersApi.updateJob(id, {
          ...payloadCommon,
          publishNow: publish,
          hasPendingCoverImage: shouldHoldForCover,
          hasPendingCoverRemoval: shouldHoldForCoverRemoval,
          candidateCriteria: updateCriteria,
        })
        if (coverFile) {
          const uploaded = await recruitersApi.uploadJobCover(id, coverFile)
          setCoverImageUrl(uploaded.coverImageUrl)
          setCoverFile(null)
          setCoverRemoved(false)
        } else if (coverRemoved && coverImageUrl) {
          await recruitersApi.removeJobCover(id)
          setCoverImageUrl(null)
          setCoverRemoved(false)
        }
        if (publish && isExistingDraft) {
          void ractions.fetchQuota()
        }
        navigate(`/r/job/${id}`, false, { skipUnsavedConfirmation: true })
      } else {
        const hasPendingCoverImage = publish && Boolean(coverFile)
        const created: any = await recruitersApi.createJob({
          ...payloadCommon,
          publishNow: publish,
          hasPendingCoverImage,
          candidateCriteria: updateCriteria.map(({ criterionName, criterionValue, isRequired }) => ({
            criterionName, criterionValue, isRequired,
          })),
        })
        let finalManagerStatus = String(created?.managerModerationStatus ?? "").toUpperCase()
        let moderationSummary: string | null | undefined = null
        if (coverFile && created?.jobId) {
          try {
            const uploaded = await recruitersApi.uploadJobCover(created.jobId, coverFile)
            if (uploaded?.managerModerationStatus) {
              finalManagerStatus = String(uploaded.managerModerationStatus).toUpperCase()
            }
            moderationSummary = uploaded?.moderationSummary
          } catch (uploadErr) {
            setMsg(`Tin tuyển dụng đã được tạo và đang tạm giữ kiểm duyệt, nhưng tải ảnh bìa thất bại: ${getErrorMessage(uploadErr)}`)
            navigate(`/r/edit/${created.jobId}`, false, { skipUnsavedConfirmation: true })
            return
          }
        }
        if (publish) {
          void ractions.fetchQuota()
        }
        try {
          const flashText = !publish
            ? `Đã lưu bản nháp "${title.trim()}" thành công.`
            : finalManagerStatus === "PENDING" || finalManagerStatus === "1"
            ? moderationSummary
              ? `Tin "${title.trim()}" đang được giữ lại để Quản lý duyệt/từ chối. (${moderationSummary})`
              : `Tin "${title.trim()}" đang được giữ lại để Quản lý kiểm duyệt (nội dung/ảnh bìa cần xem xét) trước khi hiển thị công khai.`
            : coverFile
            ? `Đã đăng tin tuyển dụng "${title.trim()}" thành công! AI đã kiểm duyệt nội dung và ảnh bìa hợp lệ.`
            : `Đã đăng tin tuyển dụng "${title.trim()}" thành công!`
          sessionStorage.setItem("recruiter_jobs_flash", flashText)
        } catch {
          // ignore storage access issues
        }
        navigate("/r/jobs", false, { skipUnsavedConfirmation: true })
      }
    } catch (e) {
      const error = getErrorMessage(e)
      const code = (e as any)?.response?.data?.code ?? (e as any)?.response?.data?.Code
      if (Number(code) === 4026 || Number(code) === 4027) {
        setContactRequiredByApi(true)
        formRef.current?.scrollIntoView({ block: "start" })
        return
      }
      const field = getProjectDeadlineEditErrorField(code)
      const deadlineErrors = id && scheduleMode === "DEADLINE" ? getProjectDeadlineValidationErrors(getValidationErrors(e)) : {}
      if (field) deadlineErrors[field] = error
      if (Object.keys(deadlineErrors).length > 0) {
        setErr(previous => ({ ...previous, ...deadlineErrors }))
      }
      setMsg(Object.values(deadlineErrors).join(" ") || error)
      scrollToMsg()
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

  if (!id && r.companyProfileLoaded && missingProfileFields.length > 0) {
    const profileChecklist = [
      { label: "Tên đơn vị / người đại diện", ok: Boolean(r.company.name?.trim()) },
      { label: "Địa chỉ làm việc", ok: Boolean(r.company.address?.trim()) },
      {
        label: "Phương thức liên lạc (SĐT hoặc Email)",
        ok: Boolean(r.company.hasContactMethod || r.company.contactPhone?.trim() || r.company.contactEmail?.trim()),
      },
      { label: "Giới thiệu & nhu cầu công việc", ok: Boolean(r.company.desc?.trim()) },
    ]
    return (
      <RecruiterShell
        active="new"
        title="Đăng tin tuyển dụng mới"
        intro="Hoàn thiện hồ sơ nhà tuyển dụng trước khi đăng tin để ứng viên nắm rõ thông tin đơn vị và liên hệ sau khi chốt ca."
        action={
          <a
            href="/r/jobs"
            className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors shadow-sm shrink-0"
          >
            ← Danh sách tin
          </a>
        }
      >
        <div
          role="alert"
          className="mx-auto max-w-2xl rounded-3xl border-2 border-amber-200 bg-white p-8 shadow-sm space-y-6"
        >
          <div className="space-y-2 text-center">
            <span className="inline-flex items-center rounded-full bg-amber-100 px-3.5 py-1 text-xs font-extrabold text-amber-900">
              ⚠️ Yêu cầu bắt buộc trước khi đăng tin
            </span>
            <h2 className="font-display text-2xl font-extrabold text-navy">
              Bắt buộc cập nhật hồ sơ nhà tuyển dụng mới có thể đăng tin
            </h2>
            <p className="text-sm text-ink-soft leading-relaxed">
              Vui lòng điền đầy đủ thông tin công khai trong <b>Hồ sơ nhà tuyển dụng</b>. Sau khi lưu hồ sơ, bạn có thể tạo và đăng tin tuyển dụng ngay lập tức.
            </p>
          </div>

          <ul className="space-y-2.5 rounded-2xl border border-rule bg-snow/70 p-5 text-sm">
            {profileChecklist.map((item) => (
              <li key={item.label} className="flex items-center justify-between gap-3">
                <span className={item.ok ? "font-medium text-ink" : "font-bold text-amber-950"}>
                  {item.label}
                </span>
                <span
                  className={`inline-flex shrink-0 items-center rounded-full px-2.5 py-0.5 text-xs font-bold ${
                    item.ok
                      ? "bg-emerald-100 text-emerald-800"
                      : "bg-amber-100 text-amber-900"
                  }`}
                >
                  {item.ok ? "✓ Đã cập nhật" : "! Chưa cập nhật"}
                </span>
              </li>
            ))}
          </ul>

          <div className="flex flex-wrap items-center justify-center gap-3 pt-1">
            <a
              href="/r/company"
              className="inline-flex items-center gap-2 rounded-full bg-brand px-6 py-3 text-sm font-bold text-white shadow-md transition hover:bg-brand-dark"
            >
              Cập nhật hồ sơ nhà tuyển dụng ngay →
            </a>
            <a
              href="/r/jobs"
              className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-5 py-3 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
            >
              Quay lại
            </a>
          </div>
        </div>
      </RecruiterShell>
    )
  }

  return (
    <RecruiterShell
      active={id ? "jobs" : "new"}
      title={id ? `Chỉnh sửa: ${existingJob?.title || title}` : "Đăng tin tuyển dụng mới"}
      intro="Nhập thông tin chi tiết về vị trí, lịch làm việc, yêu cầu đối với ứng viên và tiêu chí sàng lọc tự động bằng AI."
      action={
        <div className="flex items-center gap-4">
          <img
            src="/illustrations/hero-post-job.png"
            alt="Kết nối ứng viên và nhà tuyển dụng CampusJob"
            className="hidden md:block h-32 lg:h-36 w-auto object-contain select-none"
          />
          <a
            href={id ? `/r/job/${id}` : "/r/jobs"}
            className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors shadow-sm shrink-0"
          >
            {id ? "← Quay lại chi tiết tin" : "← Danh sách tin"}
          </a>
        </div>
      }
    >
      <form
        ref={formRef}
        onSubmit={(e) => {
          e.preventDefault()
          void submit(true)
        }}
        className="space-y-6"
      >
        {needsContactMethod && (
          <div role="status" className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm">
            <p className="text-amber-900">
              {missingProfileFields.length > 0
                ? `Vui lòng cập nhật đầy đủ hồ sơ nhà tuyển dụng trước khi đăng tin (${missingProfileFields.join(", ")}).`
                : "Vui lòng cập nhật đầy đủ hồ sơ nhà tuyển dụng (địa chỉ, phương thức liên lạc và phần giới thiệu) trước khi đăng tin."}
            </p>
            <a href="/r/company?section=contact" className="font-semibold text-brand underline underline-offset-4">
              Cập nhật hồ sơ nhà tuyển dụng
            </a>
          </div>
        )}
        {msg && (
          <div
            ref={msgRef}
            className="flex items-center justify-between rounded-2xl border border-danger/30 bg-danger/10 p-4 text-sm font-semibold text-danger"
          >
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

        {existingJob &&
          getManagerModerationBadge(existingJob.managerModerationStatus)[0] === "Cần chỉnh sửa" &&
          !isRestrictedChangesRequested && (
          <div className="rounded-2xl border border-amber-300 bg-amber-50 p-4 text-xs space-y-1.5">
            <p className="font-bold text-amber-900 text-sm">
              Tin tuyển dụng đang được Quản lý yêu cầu chỉnh sửa
            </p>
            <p className="text-amber-900 leading-relaxed">
              Vui lòng cập nhật lại nội dung tin theo ghi chú bên dưới rồi bấm <b>Lưu cập nhật tin</b> để gửi duyệt lại. <b>Lượt đăng tin (quota) của bạn vẫn được giữ nguyên</b> — bạn sẽ không bị trừ thêm lượt khi sửa tin này.
            </p>
            {existingJob.moderationReason && (
              <div className="rounded-xl border border-amber-300/80 bg-white/85 px-3 py-2 text-ink leading-relaxed">
                <span className="font-bold text-amber-900">Ghi chú từ Quản lý: </span>
                <span>{existingJob.moderationReason}</span>
              </div>
            )}
          </div>
        )}

        {isModerationRejected && (
          <div className="rounded-2xl border border-danger/30 bg-danger/10 p-4 text-xs space-y-2">
            <div className="flex items-center gap-2 font-bold text-danger text-sm">
              <span>⛔</span>
              <span>Tin tuyển dụng đã bị từ chối kiểm duyệt</span>
            </div>
            {existingJob?.moderationReason && (
              <div className="rounded-xl border border-danger/25 bg-white/85 px-3 py-2 text-ink leading-relaxed">
                <span className="font-bold text-danger">Lý do từ chối: </span>
                <span>{existingJob.moderationReason}</span>
              </div>
            )}
            <p className="text-ink leading-relaxed">
              Tin tuyển dụng này đã bị từ chối thẳng nên không thể chỉnh sửa lại. Lượt đăng tin đã được hoàn lại vào số dư của bạn (nếu tin bị từ chối khi đang chờ duyệt) và hệ thống đã ghi nhận 1 lần cảnh cáo vi phạm (đủ 5 lần tài khoản sẽ bị tự động khóa). Vui lòng tạo tin tuyển dụng mới tuân thủ đúng chính sách hệ thống.
            </p>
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
                href={`/r/job/${id}`}
                className="inline-flex items-center gap-1 font-bold text-brand hover:underline"
              >
                ← Quay lại trang chi tiết tin tuyển dụng
              </a>
            </div>
          </div>
        )}

        {isLockedByApplications && (
          <div className="rounded-2xl border border-amber-300 bg-amber-50 p-4 text-xs space-y-2">
            <div className="flex items-center gap-2 font-bold text-amber-900 text-sm">
              <span>🔒</span>
              <span>Tin tuyển dụng đã khóa chỉnh sửa do đã có ứng viên nộp hồ sơ</span>
            </div>
            <p className="text-amber-800 leading-relaxed">
              Để đảm bảo công bằng và giữ nguyên cam kết thông tin công việc với các ứng viên đã ứng tuyển, hệ thống không cho phép thay đổi nội dung, ca làm việc hoặc hạn nộp. Bạn có thể duyệt ứng viên hoặc đóng tin nếu đã tuyển đủ.
            </p>
          </div>
        )}

        {isRestrictedChangesRequested && (
          <div className="rounded-2xl border border-orange-300 bg-orange-50 p-4 text-xs space-y-1.5">
            <div className="flex items-center gap-2 font-bold text-orange-900 text-sm">
              <span>✏️</span>
              <span>Tin đang được yêu cầu chỉnh sửa (Chế độ giới hạn do đã có ứng viên)</span>
            </div>
            <p className="text-orange-800 leading-relaxed">
              Để bảo vệ quyền lợi ứng viên đã ứng tuyển, bạn chỉ có thể chỉnh sửa <strong>Tiêu đề, Mô tả công việc và Yêu cầu</strong> rồi bấm <b>Lưu cập nhật tin</b>; các điều kiện cốt lõi (ngành nghề, lương, địa điểm, ca làm, hạn nộp) đã được khóa. Ứng viên đang ứng tuyển sẽ nhận được thông báo khi nội dung được cập nhật.
            </p>
          </div>
        )}

        <div className="pb-24 lg:pb-0 space-y-5">
          {/* Thanh điều hướng 3 bước thông minh (Create: Bước 1-2-3 + Progress | Edit: 3 Tab phân mục) */}
          {(() => {
            const isEditMode = Boolean(id && !isExistingDraft)
            const isInfoDone =
              title.trim().length >= 5 &&
              desc.trim().length >= 10 &&
              Number(salary) > 0 &&
              (isRemote || address.trim().length >= 5)
            const isScheduleDone =
              scheduleMode === "SPECIFIC"
                ? shifts.length > 0
                : scheduleMode === "RECURRING"
                ? recurringShifts.length > 0
                : Boolean(projectDeadlineDate.trim())
            const completionPct =
              (isInfoDone ? 50 : Math.min(40, [title.trim().length >= 5, desc.trim().length >= 10, Number(salary) > 0, isRemote || address.trim().length >= 5].filter(Boolean).length * 10)) +
              (isScheduleDone ? 40 : 0) +
              (criteria.length > 0 || activeStep === "CRITERIA" ? 10 : 0)

            const stepItems = [
              {
                key: "INFO" as const,
                step: "1",
                label: "Thông tin & Địa điểm",
                sub: "Tiêu đề, lương, mô tả",
                isComplete: isInfoDone,
                errorCount: [err.title, err.salary, err.address, err.gps, err.desc, err.req].filter(Boolean).length,
                icon: (
                  <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
                    <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
                    <path d="M14 2v6h6M16 13H8M16 17H8M10 9H8" />
                  </svg>
                ),
              },
              {
                key: "SCHEDULE" as const,
                step: "2",
                label: scheduleMode === "DEADLINE" ? "Hạn bàn giao & Chỉ tiêu" : "Lịch làm việc & Ca",
                sub:
                  scheduleMode === "SPECIFIC"
                    ? `${shifts.length} ca · ${totalVacancies} người`
                    : scheduleMode === "RECURRING"
                    ? `${recurringShifts.length} nhóm ca · ${totalVacancies} người`
                    : `${totalVacancies} người`,
                isComplete: isScheduleDone,
                errorCount: [err.shift, err.projectDeadline].filter(Boolean).length,
                icon: (
                  <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
                    <rect x="3" y="4" width="18" height="18" rx="2" />
                    <path d="M16 2v4M8 2v4M3 10h18" />
                  </svg>
                ),
              },
              {
                key: "CRITERIA" as const,
                step: "3",
                label: "Tiêu chí sàng lọc AI",
                sub: `${criteria.length}/5 tiêu chí`,
                isComplete: criteria.length > 0,
                errorCount: err.crit ? 1 : 0,
                icon: (
                  <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
                    <path d="M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9L12 3z" />
                  </svg>
                ),
              },
            ]

            return (
              <nav
                ref={stepperRef}
                aria-label="Các bước đăng tin tuyển dụng"
                className="rounded-2xl border border-rule bg-white p-2 shadow-2xs space-y-2"
              >
                <div className="grid grid-cols-1 sm:grid-cols-3 gap-2">
                  {stepItems.map((tab) => {
                    const isActive = activeStep === tab.key
                    const showDoneCheck = !isEditMode && tab.isComplete && !isActive && tab.errorCount === 0
                    return (
                      <button
                        key={tab.key}
                        type="button"
                        onClick={() => setActiveStep(tab.key)}
                        className={`flex items-center justify-between gap-2 rounded-xl px-3.5 py-2.5 text-left transition-all duration-200 cursor-pointer ${
                          isActive
                            ? "bg-brand text-white shadow-sm"
                            : showDoneCheck
                            ? "bg-emerald-50/70 text-navy border border-emerald-200/80 hover:bg-emerald-50"
                            : "bg-snow/70 text-navy hover:bg-sky/30"
                        }`}
                      >
                        <div className="flex items-center gap-2.5 min-w-0">
                          <span
                            className={`inline-flex size-6 shrink-0 items-center justify-center rounded-full text-xs font-extrabold transition-colors ${
                              isActive
                                ? "bg-white text-brand"
                                : showDoneCheck
                                ? "bg-[#12793a] text-white"
                                : "bg-white border border-rule text-navy"
                            }`}
                          >
                            {isEditMode ? tab.icon : showDoneCheck ? "✓" : tab.step}
                          </span>
                          <div className="min-w-0">
                            <span className="block truncate text-xs sm:text-sm font-bold">{tab.label}</span>
                            <span
                              className={`block truncate text-[11px] ${
                                isActive ? "text-white/85" : "text-ink-soft"
                              }`}
                            >
                              {tab.sub}
                            </span>
                          </div>
                        </div>
                        {tab.errorCount > 0 && (
                          <span className="shrink-0 rounded-full bg-danger px-2 py-0.5 text-[10px] font-extrabold text-white">
                            {tab.errorCount} lỗi
                          </span>
                        )}
                      </button>
                    )
                  })}
                </div>
                {!isEditMode && (
                  <div className="px-1 pt-0.5">
                    <div className="h-1 w-full overflow-hidden rounded-full bg-snow">
                      <div
                        className={`h-full rounded-full transition-all duration-500 ${
                          completionPct >= 90 ? "bg-[#12793a]" : "bg-brand"
                        }`}
                        style={{ width: `${Math.max(completionPct, 12)}%` }}
                      />
                    </div>
                  </div>
                )}
              </nav>
            )
          })()}

          <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_320px] xl:grid-cols-[minmax(0,1fr)_360px] items-start">
            {/* ===================== CỘT CHÍNH (MAIN CONTENT) ===================== */}
            <div className="space-y-6 min-w-0">
              <fieldset disabled={isFormReadOnly} className="space-y-6 min-w-0">
              {/* 1. Thông tin vị trí & Loại hình tuyển dụng */}
              <div id="sec-info" className={activeStep === "INFO" ? "animate-in fade-in slide-in-from-bottom-1 duration-200" : "hidden"}>
              <Card title="1. Thông tin vị trí & Hình thức tuyển dụng">
                <div className="space-y-5">
                  {/* ẢNH BÌA / ẢNH MINH HỌA NƠI LÀM VIỆC */}
                  <div>
                    <div className="mb-1.5 flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <span className="text-sm font-semibold text-navy">
                          Ảnh bìa tin tuyển dụng
                        </span>
                        <span className="rounded-full bg-mist px-2 py-0.5 text-[11px] font-semibold text-ink-soft">
                          Tùy chọn
                        </span>
                      </div>
                      <span className="text-[11px] text-ink-soft">
                        JPG, PNG, WebP · Tối đa 5 MB
                      </span>
                    </div>

                    <input
                      ref={coverInputRef}
                      type="file"
                      accept="image/jpeg,image/png,image/webp,.jpg,.jpeg,.jfif,.png,.webp"
                      className="hidden"
                      onChange={(e) => {
                        handleSelectCoverFile(e.target.files?.[0])
                        e.target.value = ""
                      }}
                    />

                    {activeCoverDisplayUrl ? (
                      <div className="overflow-hidden rounded-2xl border-2 border-rule bg-snow transition-colors">
                        <div className="relative aspect-[16/9] max-h-64 w-full overflow-hidden bg-slate-100">
                          <img
                            src={activeCoverDisplayUrl}
                            alt="Xem trước ảnh bìa tin tuyển dụng"
                            className="h-full w-full object-cover"
                          />
                        </div>
                        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-rule/80 bg-white px-3.5 py-2.5">
                          <div className="min-w-0 flex-1 text-xs text-ink-soft">
                            {coverFile ? (
                              <span className="block truncate font-medium text-navy">
                                {coverFile.name}{" "}
                                <span className="font-normal text-ink-soft">
                                  ({(coverFile.size / (1024 * 1024) >= 1
                                    ? `${(coverFile.size / (1024 * 1024)).toFixed(2)} MB`
                                    : `${Math.max(1, Math.round(coverFile.size / 1024))} KB`)})
                                </span>
                              </span>
                            ) : (
                              <span className="block truncate">
                                Ảnh minh họa hiển thị trên thẻ tin và trang chi tiết công việc.
                              </span>
                            )}
                          </div>
                          <div className="flex items-center gap-2 shrink-0">
                            <button
                              type="button"
                              disabled={isFormReadOnly}
                              onClick={handleOpenRecrop}
                              className="inline-flex items-center gap-1.5 rounded-xl border border-brand/30 bg-sky/50 px-3 py-1.5 text-xs font-bold text-brand transition hover:bg-sky cursor-pointer disabled:opacity-40 disabled:pointer-events-none disabled:cursor-not-allowed"
                            >
                              <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <path d="M6 2v14a2 2 0 0 0 2 2h14" />
                                <path d="M18 22V8a2 2 0 0 0-2-2H2" />
                              </svg>
                              Căn chỉnh
                            </button>
                            <button
                              type="button"
                              disabled={isFormReadOnly}
                              onClick={() => coverInputRef.current?.click()}
                              className="inline-flex items-center gap-1.5 rounded-xl border border-rule bg-snow px-3 py-1.5 text-xs font-bold text-navy transition hover:border-brand hover:bg-sky/50 hover:text-brand cursor-pointer disabled:opacity-40 disabled:pointer-events-none disabled:cursor-not-allowed"
                            >
                              <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />
                                <polyline points="17 8 12 3 7 8" />
                                <line x1="12" y1="3" x2="12" y2="15" />
                              </svg>
                              Đổi ảnh
                            </button>
                            <button
                              type="button"
                              disabled={isFormReadOnly}
                              onClick={handleRemoveCover}
                              className="inline-flex items-center gap-1.5 rounded-xl border border-rose-200 bg-rose-50/70 px-3 py-1.5 text-xs font-bold text-danger transition hover:bg-rose-100 cursor-pointer disabled:opacity-40 disabled:pointer-events-none disabled:cursor-not-allowed"
                            >
                              <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <polyline points="3 6 5 6 21 6" />
                                <path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6" />
                                <path d="M10 11v6M14 11v6" />
                                <path d="M9 6V4a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2" />
                              </svg>
                              Xóa ảnh
                            </button>
                          </div>
                        </div>
                      </div>
                    ) : (
                      <div
                        role="button"
                        tabIndex={0}
                        onClick={() => coverInputRef.current?.click()}
                        onKeyDown={(e) => {
                          if (e.key === "Enter" || e.key === " ") {
                            e.preventDefault()
                            coverInputRef.current?.click()
                          }
                        }}
                        onDragOver={(e) => {
                          e.preventDefault()
                          setCoverDragging(true)
                        }}
                        onDragLeave={() => setCoverDragging(false)}
                        onDrop={(e) => {
                          e.preventDefault()
                          setCoverDragging(false)
                          handleSelectCoverFile(e.dataTransfer.files?.[0])
                        }}
                        className={`group flex flex-col items-center justify-center rounded-2xl border-2 border-dashed px-5 py-6 text-center transition-all duration-200 cursor-pointer ${
                          coverDragging
                            ? "border-brand bg-sky/50 ring-4 ring-brand/10"
                            : "border-rule bg-snow/70 hover:border-brand/55 hover:bg-white"
                        }`}
                      >
                        <span className="mb-2.5 grid size-11 place-items-center rounded-2xl bg-white text-brand ring-1 ring-rule shadow-2xs transition-transform duration-200 group-hover:scale-105 group-hover:bg-sky/60">
                          <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <rect x="3" y="5" width="18" height="14" rx="2.5" />
                            <circle cx="8.5" cy="10.5" r="1.5" />
                            <path d="m21 15-4.5-4.5a2 2 0 0 0-2.8 0L7 17" />
                          </svg>
                        </span>
                        <p className="text-sm font-bold text-navy group-hover:text-brand transition-colors">
                          Chọn ảnh bìa tin tuyển dụng hoặc kéo thả vào đây
                        </p>
                        <p className="mt-1 text-xs text-ink-soft">
                          Ảnh minh họa rõ nét về công việc, môi trường làm việc hoặc sản phẩm giúp tin nổi bật hơn · Khuyên dùng tỷ lệ 16:9
                        </p>
                      </div>
                    )}

                    {coverRemoved && coverImageUrl && !coverFile && (
                      <div className="mt-2 flex items-center justify-between rounded-xl border border-amber-200 bg-amber-50/80 px-3 py-1.5 text-xs text-amber-900">
                        <span>Ảnh bìa cũ sẽ bị xóa khi bạn lưu thay đổi.</span>
                        <button
                          type="button"
                          onClick={() => setCoverRemoved(false)}
                          className="font-bold text-brand hover:underline cursor-pointer"
                        >
                          Hoàn tác
                        </button>
                      </div>
                    )}

                    {coverError && (
                      <p className="mt-1.5 text-xs font-semibold text-danger">
                        {coverError}
                      </p>
                    )}
                  </div>

                  <div className="grid gap-4 pt-4 sm:grid-cols-2 [&_:is(input,select)]:block [&_:is(input,select)]:h-13">
                    <div className="min-w-0">
                      <Field
                        label="Tiêu đề công việc *"
                        placeholder="Nhập tiêu đề công việc..."
                        maxLength={150}
                        value={title}
                        onChange={(e) => {
                          const val = e.target.value
                          setTitle(val)
                          if (err.title) setFieldError("title", validateTitleField(val))
                        }}
                        onBlur={() => setFieldError("title", validateTitleField(title))}
                        error={err.title}
                      />
                    </div>

                    <div className="relative min-w-0 [&_select]:truncate sm:[&_label]:truncate sm:[&_label]:pr-12">
                      <Select
                        label="Ngành nghề tuyển dụng *"
                        value={categoryId}
                        disabled={isRestrictedChangesRequested}
                        onChange={(e) => setCategoryId(Number(e.target.value))}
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
                      </Select>
                      <div className="pointer-events-none absolute -top-2 right-1" aria-hidden="true">
                        <CategorySticker
                          categoryName={
                            categoriesList.find((c) => c.id === categoryId)?.name ||
                            defaultCategories[categoryId - 1] ||
                            ""
                          }
                        />
                      </div>
                    </div>
                  </div>

                  {/* KHỐI CHỌN LOẠI HÌNH TUYỂN DỤNG CỐT LÕI */}
                  <div>
                    <div className="mb-2.5 flex flex-wrap items-center justify-between gap-2">
                      <span className="text-sm font-semibold text-navy">
                        Hình thức & Loại hình tuyển dụng *
                      </span>
                      {Boolean(id && !isExistingDraft) && (
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-amber-200/90 bg-amber-50 px-2.5 py-0.5 text-[11px] font-semibold text-amber-700">
                          <svg viewBox="0 0 24 24" className="size-3" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <rect x="5" y="11" width="14" height="10" rx="2" />
                            <path d="M8 11V7a4 4 0 0 1 8 0v4" />
                          </svg>
                          Cố định theo bài đăng gốc
                        </span>
                      )}
                    </div>
                    <div
                      role="radiogroup"
                      aria-label="Hình thức & Loại hình tuyển dụng"
                      className="grid grid-cols-1 gap-2.5 sm:grid-cols-3"
                    >
                      {[
                        {
                          id: "SPECIFIC" as const,
                          label: "Theo ca cụ thể",
                          desc: "Chọn từng ngày và khung giờ lẻ",
                          icon: (
                            <svg viewBox="0 0 24 24" className="size-[18px]" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <rect x="3" y="4.5" width="18" height="16.5" rx="2.5" />
                              <path d="M8 2.5v4M16 2.5v4M3 9.5h18" />
                              <path d="m9.5 14.5 1.8 1.8 3.5-3.6" />
                            </svg>
                          ),
                        },
                        {
                          id: "RECURRING" as const,
                          label: "Part-time định kỳ",
                          desc: "Lịch lặp lại cố định theo tuần",
                          icon: (
                            <svg viewBox="0 0 24 24" className="size-[18px]" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <path d="m17 2 4 4-4 4" />
                              <path d="M3 11v-1a4 4 0 0 1 4-4h14" />
                              <path d="m7 22-4-4 4-4" />
                              <path d="M21 13v1a4 4 0 0 1-4 4H3" />
                            </svg>
                          ),
                        },
                        {
                          id: "DEADLINE" as const,
                          label: "Dự án / Freelance",
                          desc: "Bàn giao theo hạn chót (deadline)",
                          icon: (
                            <svg viewBox="0 0 24 24" className="size-[18px]" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <path d="M5 22h14M5 2h14" />
                              <path d="M17 22v-4.172a2 2 0 0 0-.586-1.414L12 12l-4.414 4.414A2 2 0 0 0 7 17.828V22" />
                              <path d="M7 2v4.172a2 2 0 0 0 .586 1.414L12 12l4.414-4.414A2 2 0 0 0 17 6.172V2" />
                            </svg>
                          ),
                        },
                      ].map((tab) => {
                        const active = scheduleMode === tab.id
                        const isLocked = Boolean(id && !isExistingDraft) && !active
                        return (
                          <button
                            key={tab.id}
                            type="button"
                            role="radio"
                            aria-checked={active}
                            disabled={isLocked}
                            title={
                              isLocked
                                ? "Loại hình công việc đã cố định theo bài đăng ban đầu, không thể thay đổi khi chỉnh sửa."
                                : undefined
                            }
                            onClick={() => {
                              if (isLocked) return
                              setScheduleMode(tab.id)
                              if (tab.id === "DEADLINE") {
                                setSalaryType("PROJECT")
                              } else if (tab.id === "SPECIFIC") {
                                if (salaryType === "PROJECT" || salaryType === "MONTHLY") {
                                  setSalaryType("HOURLY")
                                }
                              } else if (tab.id === "RECURRING") {
                                if (salaryType === "PROJECT") {
                                  setSalaryType("HOURLY")
                                }
                              }
                              setShiftBatchNotice("")
                              setEditingShiftIndex(null)
                              setEditingRecurIndex(null)
                              setNewShiftDate("")
                              setNewShiftStart("")
                              setNewShiftEnd("")
                              setNewShiftVacancies("")
                              setNewRecurName("")
                              setNewRecurDays([])
                              setNewRecurStart("")
                              setNewRecurEnd("")
                              setNewRecurStartDate("")
                              setNewRecurEndDate("")
                              setNewRecurVacancies("")
                            }}
                            className={`group relative flex flex-col items-start rounded-2xl border-2 p-3.5 text-left transition-all duration-200 ${
                              active
                                ? "border-brand bg-gradient-to-br from-sky/55 via-white to-white shadow-[0_10px_24px_-14px_rgba(29,78,216,0.45)] ring-4 ring-brand/[0.08] cursor-default"
                                : isLocked
                                ? "border-rule/70 bg-slate-50/80 opacity-60 cursor-not-allowed"
                                : "border-rule/90 bg-snow/70 hover:-translate-y-[1px] hover:border-brand/45 hover:bg-white hover:shadow-[0_8px_20px_-14px_rgba(11,26,74,0.2)] cursor-pointer"
                            }`}
                          >
                            <div className="mb-2.5 flex w-full items-center justify-between gap-2">
                              <span
                                className={`grid size-9 shrink-0 place-items-center rounded-xl transition-all duration-200 ${
                                  active
                                    ? "bg-brand text-white shadow-[0_6px_14px_-6px_rgba(29,78,216,0.85)]"
                                    : isLocked
                                    ? "bg-slate-200/70 text-slate-400"
                                    : "bg-white text-brand ring-1 ring-rule/80 group-hover:bg-sky/70 group-hover:ring-brand/25"
                                }`}
                              >
                                {tab.icon}
                              </span>

                              {active ? (
                                <span className="grid size-5 shrink-0 place-items-center rounded-full bg-brand text-white shadow-2xs">
                                  <svg viewBox="0 0 24 24" className="size-3" fill="none" stroke="currentColor" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                    <path d="M20 6 9 17l-5-5" />
                                  </svg>
                                </span>
                              ) : isLocked ? (
                                <span className="grid size-5 shrink-0 place-items-center rounded-full bg-slate-200/80 text-slate-400">
                                  <svg viewBox="0 0 24 24" className="size-3" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                    <rect x="5" y="11" width="14" height="10" rx="2" />
                                    <path d="M8 11V7a4 4 0 0 1 8 0v4" />
                                  </svg>
                                </span>
                              ) : (
                                <span className="size-5 shrink-0 rounded-full border-2 border-rule bg-white transition-colors duration-200 group-hover:border-brand/50" />
                              )}
                            </div>

                            <span
                              className={`text-[13.5px] font-bold leading-snug tracking-[-0.01em] transition-colors ${
                                active
                                  ? "text-brand"
                                  : isLocked
                                  ? "text-slate-400"
                                  : "text-navy group-hover:text-brand"
                              }`}
                            >
                              {tab.label}
                            </span>
                            <span
                              className={`mt-1 text-[11.5px] leading-relaxed ${
                                isLocked ? "text-slate-400/85" : "text-ink-soft/85"
                              }`}
                            >
                              {tab.desc}
                            </span>
                          </button>
                        )
                      })}
                    </div>
                  </div>

                  {/* KHỐI MỨC LƯƠNG & ĐƠN VỊ TÍNH (THÍCH ỨNG THEO LOẠI HÌNH) */}
                  <div>
                    <span className="mb-1.5 block text-sm font-semibold text-navy">
                      {scheduleMode === "DEADLINE" ? "Thù lao trọn gói & Đơn vị tính *" : "Mức lương & Đơn vị tính *"}
                    </span>
                    <div
                      className={`group flex items-center rounded-2xl border-2 bg-snow transition-all duration-150 ${
                        err.salary
                          ? "border-danger ring-2 ring-danger/10 bg-danger/[0.02]"
                          : "border-rule focus-within:border-brand focus-within:bg-white focus-within:ring-2 focus-within:ring-brand/20 hover:border-brand/40"
                      }`}
                    >
                      {/* Ô nhập số tiền */}
                      <input
                        ref={salaryInputRef}
                        type="text"
                        inputMode="numeric"
                        autoComplete="off"
                        disabled={isRestrictedChangesRequested}
                        placeholder={
                          scheduleMode === "DEADLINE"
                            ? "Ví dụ: 2.500.000 (thù lao trọn gói khi bàn giao)..."
                            : salaryType === "SHIFT"
                            ? "Ví dụ: 150.000 (cho ca 4 tiếng)..."
                            : salaryType === "HOURLY"
                            ? "Ví dụ: 25.000 (từ 20.000 - 50.000/giờ)..."
                            : salaryType === "DAILY"
                            ? "Ví dụ: 250.000..."
                            : salaryType === "MONTHLY"
                            ? "Ví dụ: 3.500.000..."
                            : "Nhập số tiền..."
                        }
                        value={formatSalaryDisplay(salary)}
                        onKeyDown={(e) => {
                          if (e.key !== "Backspace") return
                          const input = e.currentTarget
                          const start = input.selectionStart
                          const end = input.selectionEnd
                          if (start === null || end === null || start !== end || start <= 0) return
                          if (input.value[start - 1] !== ".") return
                          e.preventDefault()
                          const digitsBeforeDot = input.value.slice(0, start - 1).replace(/\D/g, "").length
                          if (digitsBeforeDot <= 0) return
                          const currentDigits = salary.replace(/\D/g, "")
                          const nextRaw =
                            currentDigits.slice(0, digitsBeforeDot - 1) + currentDigits.slice(digitsBeforeDot)
                          const cleanDigits = nextRaw.replace(/^0+(?=\d)/, "")
                          const leadingZerosRemoved = nextRaw.length - cleanDigits.length
                          updateSalaryWithCaret(
                            cleanDigits,
                            Math.max(0, digitsBeforeDot - 1 - leadingZerosRemoved)
                          )
                        }}
                        onChange={(e) => {
                          const rawInput = e.target.value
                          const cursorPos = e.target.selectionStart ?? rawInput.length
                          const rawDigitsBeforeCursor = rawInput.slice(0, cursorPos).replace(/\D/g, "").length
                          const allDigits = rawInput.replace(/\D/g, "").slice(0, 12)
                          const cleanDigits = allDigits.replace(/^0+(?=\d)/, "")
                          const leadingZerosRemoved = allDigits.length - cleanDigits.length
                          const targetDigits = Math.min(
                            cleanDigits.length,
                            Math.max(0, rawDigitsBeforeCursor - leadingZerosRemoved)
                          )
                          updateSalaryWithCaret(cleanDigits, targetDigits)
                        }}
                        onBlur={() => setFieldError("salary", validateSalaryField(salary, salaryType, scheduleMode))}
                        className="w-full flex-1 border-0 bg-transparent pl-4 pr-1.5 py-3 text-[15px] font-semibold tabular-nums text-ink placeholder:font-normal placeholder:text-ink-soft/45 focus:outline-none focus:ring-0"
                      />

                      {/* Ký hiệu tiền tệ Suffix VNĐ */}
                      <span className="select-none pr-3 text-xs font-bold text-ink-soft/75 uppercase tracking-wide">
                        VNĐ
                      </span>

                      {/* Đường kẻ dọc ngăn cách */}
                      <div className="h-6 w-px bg-rule shrink-0" />

                      {/* Dropdown Đơn vị tính hoặc Nhãn cố định nếu là DEADLINE */}
                      {scheduleMode === "DEADLINE" ? (
                        <div className="shrink-0 px-1.5 py-1.5">
                          <span className="inline-flex items-center rounded-xl bg-sky/70 px-3 py-2 text-xs font-bold tracking-wide text-brand select-none whitespace-nowrap">
                            / Dự án
                          </span>
                        </div>
                      ) : (() => {
                        const unitOptions: { value: SalaryType; label: string; desc: string }[] =
                          scheduleMode === "SPECIFIC"
                            ? [
                                { value: "HOURLY", label: "/ Giờ", desc: "Tính theo mỗi giờ làm" },
                                { value: "SHIFT", label: "/ Ca", desc: "Trả trọn gói theo ca" },
                                { value: "DAILY", label: "/ Ngày", desc: "Tính theo ngày công" },
                              ]
                            : [
                                { value: "HOURLY", label: "/ Giờ", desc: "Tính theo mỗi giờ làm" },
                                { value: "SHIFT", label: "/ Ca", desc: "Trả trọn gói theo ca" },
                                { value: "DAILY", label: "/ Ngày", desc: "Tính theo ngày công" },
                                { value: "MONTHLY", label: "/ Tháng", desc: "Lương cố định hàng tháng" },
                              ]
                        const activeUnit =
                          unitOptions.find((opt) => opt.value === salaryType) ?? unitOptions[0]
                        return (
                          <div ref={salaryUnitMenuRef} className="relative shrink-0 px-1.5 py-1.5">
                            <button
                              type="button"
                              disabled={isRestrictedChangesRequested}
                              aria-haspopup="listbox"
                              aria-expanded={salaryUnitMenuOpen}
                              aria-label="Chọn đơn vị tính lương"
                              onClick={() => setSalaryUnitMenuOpen((prev) => !prev)}
                              className={`inline-flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-bold tracking-wide transition-all duration-150 cursor-pointer disabled:opacity-60 disabled:cursor-not-allowed ${
                                salaryUnitMenuOpen
                                  ? "bg-sky text-brand ring-1 ring-brand/25"
                                  : "bg-transparent text-navy hover:bg-sky/60 hover:text-brand"
                              }`}
                            >
                              <span className="whitespace-nowrap">{activeUnit.label}</span>
                              <svg
                                viewBox="0 0 20 20"
                                className={`size-3.5 transition-transform duration-200 ${
                                  salaryUnitMenuOpen ? "rotate-180 text-brand" : "text-ink-soft"
                                }`}
                                fill="none"
                                stroke="currentColor"
                                strokeWidth="2.2"
                                strokeLinecap="round"
                                strokeLinejoin="round"
                                aria-hidden="true"
                              >
                                <path d="m5.5 7.5 4.5 4.5 4.5-4.5" />
                              </svg>
                            </button>

                            {salaryUnitMenuOpen && (
                              <div
                                role="listbox"
                                aria-label="Đơn vị tính lương"
                                className="absolute right-0 top-[calc(100%+8px)] z-40 w-52 overflow-hidden rounded-2xl border border-rule bg-white p-1.5 shadow-[0_18px_40px_-14px_rgba(11,26,74,0.24)] ring-1 ring-navy/[0.04]"
                              >
                                <div className="px-2.5 pb-1.5 pt-1 text-[10px] font-bold uppercase tracking-wider text-ink-soft/75">
                                  Đơn vị tính lương
                                </div>
                                <div className="space-y-0.5">
                                  {unitOptions.map((opt) => {
                                    const selected = salaryType === opt.value
                                    return (
                                      <button
                                        key={opt.value}
                                        type="button"
                                        role="option"
                                        aria-selected={selected}
                                        onClick={() => {
                                          setSalaryType(opt.value)
                                          setSalaryUnitMenuOpen(false)
                                          if (salary.trim() !== "" || err.salary) {
                                            setFieldError(
                                              "salary",
                                              validateSalaryField(salary, opt.value, scheduleMode)
                                            )
                                          }
                                        }}
                                        className={`flex w-full items-center justify-between gap-2 rounded-xl px-2.5 py-2 text-left transition-colors duration-150 cursor-pointer ${
                                          selected
                                            ? "bg-sky/75 text-brand"
                                            : "text-navy hover:bg-snow hover:text-brand"
                                        }`}
                                      >
                                        <div className="min-w-0">
                                          <div className="text-xs font-bold leading-tight">{opt.label}</div>
                                          <div
                                            className={`mt-0.5 text-[11px] leading-tight ${
                                              selected ? "text-brand/75" : "text-ink-soft/80"
                                            }`}
                                          >
                                            {opt.desc}
                                          </div>
                                        </div>
                                        {selected && (
                                          <span className="grid size-5 shrink-0 place-items-center rounded-full bg-brand text-white shadow-2xs">
                                            <svg
                                              viewBox="0 0 24 24"
                                              className="size-3"
                                              fill="none"
                                              stroke="currentColor"
                                              strokeWidth="3"
                                              strokeLinecap="round"
                                              strokeLinejoin="round"
                                              aria-hidden="true"
                                            >
                                              <path d="M20 6 9 17l-5-5" />
                                            </svg>
                                          </span>
                                        )}
                                      </button>
                                    )
                                  })}
                                </div>
                              </div>
                            )}
                          </div>
                        )
                      })()}
                    </div>

                    {/* Khu vực phản hồi lỗi / ghi chú dự án */}
                    {(err.salary || scheduleMode === "DEADLINE") && (
                      <div className="mt-2 flex items-center">
                        {err.salary ? (
                          <span className="text-xs font-semibold text-danger flex items-center gap-1">
                            ⚠️ {err.salary}
                          </span>
                        ) : (
                          <span className="text-xs text-ink-soft">
                            Thù lao khoán trọn gói cho toàn bộ sản phẩm hoàn thành trước hạn nộp.
                          </span>
                        )}
                      </div>
                    )}
                  </div>

                  <div>
                    {/* Tùy chọn làm việc Online / Từ xa NỔI BẬT & ĐIỀU HƯỚNG NGẮN GỌN */}
                    <div
                      onClick={() => {
                        if (isRestrictedChangesRequested) return
                        const next = !isRemote
                        setIsRemote(next)
                        if (next && err.address) {
                          setErr((prev) => {
                            const copy = { ...prev }
                            delete copy.address
                            return copy
                          })
                        }
                      }}
                      className={`mb-3.5 rounded-2xl border-2 p-3.5 transition-all duration-200 select-none ${
                        isRestrictedChangesRequested ? "opacity-60 cursor-not-allowed " : "cursor-pointer "
                      }${
                        isRemote
                          ? "border-emerald-500 bg-emerald-50 shadow-sm ring-2 ring-emerald-500/20"
                          : "border-sky/50 bg-sky/15 hover:border-brand/60 hover:bg-sky/25"
                      }`}
                    >
                      <div className="flex items-center justify-between gap-3">
                        <div className="flex items-start gap-3">
                          <span className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-white text-lg shadow-2xs border border-rule mt-0.5">
                            🌐
                          </span>
                          <div>
                            <div className="flex items-center gap-2">
                              <span className="text-sm font-bold text-navy">
                                Làm việc Online / Từ xa
                              </span>
                              {isRemote ? (
                                <span className="rounded-full bg-emerald-600 px-2 py-0.5 text-[10px] font-bold text-white uppercase tracking-wider">
                                  Đang bật
                                </span>
                              ) : (
                                <span className="rounded-full bg-slate-200/80 px-2 py-0.5 text-[10px] font-semibold text-ink-soft">
                                  Tùy chọn
                                </span>
                              )}
                            </div>
                            <p className="text-xs text-ink-soft mt-1 leading-relaxed">
                              Làm việc qua Internet, không cần có mặt trực tiếp.{" "}
                              <strong className={isRemote ? "text-emerald-800 font-semibold" : "text-navy font-semibold"}>
                                Khi chọn, bạn không cần nhập địa chỉ làm việc.
                              </strong>
                            </p>
                          </div>
                        </div>

                        {/* Switch toggle visually indicating state */}
                        <div className="shrink-0 pl-2">
                          <div
                            className={`relative inline-flex h-6 w-11 items-center rounded-full transition-colors duration-200 ease-in-out ${
                              isRemote ? "bg-emerald-600" : "bg-slate-300"
                            }`}
                          >
                            <span
                              className={`inline-block size-4 transform rounded-full bg-white transition duration-200 ease-in-out shadow-xs ${
                                isRemote ? "translate-x-6" : "translate-x-1"
                              }`}
                            />
                          </div>
                        </div>
                      </div>
                    </div>

                    {!isRemote && (
                      /* KHỐI NHẬP ĐỊA CHỈ KHI LÀM TẠI CHỖ (KẾT HỢP ĐỀ XUẤT 1 + ĐỀ XUẤT 2) */
                      <div className="animate-in fade-in duration-200">
                        {/* Hàng nhãn + nút lấy địa chỉ hồ sơ */}
                        <div className="flex items-center justify-between mb-1.5 flex-wrap gap-2">
                          <span className="text-sm font-semibold text-navy">Địa chỉ nơi làm việc *</span>
                          <button
                            type="button"
                            disabled={isRestrictedChangesRequested}
                            onClick={handleUseCompanyAddress}
                            className="inline-flex items-center gap-1 rounded-xl border border-rule bg-snow hover:bg-mist px-2.5 py-1 text-xs font-semibold text-navy transition cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed"
                            title="Tự động điền địa chỉ bạn đã đăng ký trong hồ sơ vào tin tuyển dụng này"
                          >
                            <span>📍</span>
                            <span>Lấy Địa chỉ trong hồ sơ</span>
                          </button>
                        </div>

                        {/* Ô nhập địa chỉ + Nút mở bản đồ nổi bật (Đề xuất 2) */}
                        <div className="flex gap-2 items-center flex-col sm:flex-row">
                          <div className="relative flex-1 w-full">
                            <input
                              ref={addressInputRef}
                              data-testid="job-form-address-input"
                              type="text"
                              disabled={isRestrictedChangesRequested}
                              placeholder="Số nhà, tên đường, phường/xã, quận/huyện..."
                              maxLength={255}
                              value={address}
                              onChange={(e) => {
                                const nextVal = e.target.value
                                const changedMeaningfully = nextVal.trim() !== address.trim()
                                setAddress(nextVal)
                                if (changedMeaningfully) {
                                  invalidateLocationForAddressChange()
                                }
                                if (err.address) setErr((prev) => { const n = { ...prev }; delete n.address; return n })
                              }}
                              onBlur={() => {
                                setFieldError("address", validateAddressField(address, isRemote))
                                if (address.trim().length >= 5 && (!latitude || !longitude)) {
                                  void handleAutoGeocode()
                                }
                              }}
                              className={`${areaCls} !py-2.5 text-sm disabled:opacity-60 disabled:cursor-not-allowed ${err.address ? "!border-danger" : ""}`}
                            />
                          </div>

                          <button
                            type="button"
                            data-testid="job-form-open-map-btn"
                            disabled={isRestrictedChangesRequested}
                            onClick={() => setIsMapModalOpen(true)}
                            className="w-full sm:w-auto inline-flex items-center justify-center gap-1.5 rounded-xl bg-brand text-white hover:bg-brand-hover px-4 py-2.5 text-xs font-bold shadow-xs hover:shadow transition cursor-pointer shrink-0 disabled:opacity-50 disabled:cursor-not-allowed"
                            title="Mở bản đồ tương tác để chọn chính xác vị trí cơ sở làm việc"
                          >
                            <span>🗺️</span>
                            <span>Chọn trên bản đồ</span>
                            <span className="rounded-md bg-white/20 px-1.5 py-0.5 text-[10px] font-extrabold uppercase tracking-wide">
                              Khuyên dùng
                            </span>
                          </button>
                        </div>
                        {err.address && <p className="text-xs font-semibold text-danger mt-1">{err.address}</p>}

                        {/* Thông điệp điều hướng khuyên chọn bản đồ */}
                        <p className="mt-1 text-[11px] text-ink-soft leading-snug">
                          💡 Bạn có thể nhập địa chỉ để hệ thống tự tìm tọa độ, hoặc bấm <strong className="text-navy">"Chọn trên bản đồ"</strong> để ghim vị trí chính xác nhất, giúp ứng viên tìm thấy địa điểm làm việc dễ dàng.
                        </p>

                        {/* Thẻ đánh giá độ chính xác vị trí & Nudge kiểm tra (Đề xuất 1) */}
                        {latitude && longitude && (
                          isMapVerified ? (
                            /* Trạng thái 1: Đã xác thực ghim trực tiếp trên bản đồ (Chính xác 100%) */
                            <div
                              data-testid="job-form-verified-badge"
                              className="mt-2.5 flex items-center justify-between gap-3 rounded-2xl border border-emerald-300 bg-emerald-50/80 px-3.5 py-2.5 text-xs text-emerald-950"
                            >
                              <div className="flex items-start gap-2.5 min-w-0">
                                <span className="shrink-0 mt-0.5 rounded-full bg-emerald-600 px-2 py-0.5 text-[10px] font-bold text-white uppercase tracking-wider">
                                  ✓ Đã xác thực bản đồ
                                </span>
                                <div className="min-w-0">
                                  <span className="truncate block font-semibold text-emerald-950">
                                    {address || "Đã định vị bản đồ"}
                                  </span>
                                  <span className="text-[10px] text-emerald-700/90 font-medium">
                                    Vị trí chuẩn xác cao ({Number(latitude).toFixed(4)}, {Number(longitude).toFixed(4)})
                                  </span>
                                </div>
                              </div>
                              <div className="flex items-center gap-2 shrink-0">
                                <button
                                  type="button"
                                  disabled={isCoreTermsLocked}
                                  onClick={() => setIsMapModalOpen(true)}
                                  className="font-bold text-emerald-800 hover:text-emerald-950 hover:underline cursor-pointer disabled:opacity-40 disabled:pointer-events-none disabled:cursor-not-allowed disabled:no-underline"
                                >
                                  Đổi vị trí
                                </button>
                                <span className="text-emerald-300">·</span>
                                <button
                                  type="button"
                                  disabled={isCoreTermsLocked}
                                  onClick={() => {
                                    setLatitude("")
                                    setLongitude("")
                                    setIsMapVerified(false)
                                    setIsGeocodeFallback(false)
                                    setLocationOrigin("GeocodedAddress")
                                    setGeocodeNotice("")
                                  }}
                                  className="font-semibold text-danger hover:underline cursor-pointer disabled:opacity-40 disabled:pointer-events-none disabled:cursor-not-allowed disabled:no-underline"
                                >
                                  Xóa
                                </button>
                              </div>
                            </div>
                          ) : (
                            /* Trạng thái 2: Tọa độ tự động ước tính từ văn bản (Khuyến khích kiểm tra bản đồ) */
                            <div className="mt-2.5 flex flex-col sm:flex-row sm:items-center justify-between gap-2.5 rounded-2xl border border-amber-300 bg-amber-50/90 p-3 text-xs text-amber-950">
                              <div className="flex items-start gap-2.5 min-w-0">
                                <span className="shrink-0 mt-0.5 rounded-full bg-amber-600 px-2 py-0.5 text-[10px] font-bold text-white uppercase tracking-wider">
                                  📍 Vị trí ước tính
                                </span>
                                <div className="min-w-0">
                                  <span className="truncate block font-semibold text-navy">
                                    {address || "Đã ước tính vị trí"}
                                  </span>
                                  <span className="text-[11px] text-amber-800 leading-snug">
                                    Tọa độ tự động có thể bị lệch số nhà/ngõ. Bạn nên kiểm tra lại trên bản đồ để ứng viên tìm đúng địa điểm.
                                  </span>
                                </div>
                              </div>
                              <div className="flex items-center gap-2 shrink-0 self-end sm:self-center">
                                <button
                                  type="button"
                                  onClick={() => setIsMapModalOpen(true)}
                                  className="inline-flex items-center gap-1 rounded-xl bg-amber-600 hover:bg-amber-700 text-white px-3 py-1.5 text-xs font-bold transition shadow-2xs cursor-pointer"
                                >
                                  <span>🗺️</span>
                                  <span>Kiểm tra trên bản đồ</span>
                                </button>
                                <button
                                  type="button"
                                  onClick={() => {
                                    setLatitude("")
                                    setLongitude("")
                                    setIsMapVerified(false)
                                    setIsGeocodeFallback(false)
                                    setLocationOrigin("GeocodedAddress")
                                    setGeocodeNotice("")
                                  }}
                                  className="text-xs font-semibold text-danger hover:underline cursor-pointer px-1"
                                >
                                  Xóa
                                </button>
                              </div>
                            </div>
                          )
                        )}
                      </div>
                    )}
                    {geocodeNotice && (
                      <p
                        data-testid="job-form-geocode-notice"
                        className={`mt-2 rounded-xl border px-3 py-1.5 text-xs font-semibold ${
                          isGeocodeFallback
                            ? "border-amber-300 bg-amber-50 text-amber-900"
                            : "border-emerald-200 bg-mint/40 text-[#12793a]"
                        }`}
                      >
                        {isGeocodeFallback ? `⚠️ ${geocodeNotice}` : `✓ ${geocodeNotice}`}
                      </p>
                    )}
                  </div>

                  <label className="block">
                    <div className="mb-1.5">
                      <span className="text-sm font-semibold text-navy">Mô tả công việc & Nhiệm vụ *</span>
                    </div>
                    <textarea
                      rows={4}
                      maxLength={2000}
                      placeholder="Mô tả các công việc cụ thể ứng viên sẽ thực hiện..."
                      value={desc}
                      onChange={(e) => {
                        const val = e.target.value
                        setDesc(val)
                        if (err.desc) setFieldError("desc", validateDescField(val))
                      }}
                      onBlur={() => setFieldError("desc", validateDescField(desc))}
                      className={areaCls}
                    />
                    {err.desc && <span className="mt-1 block text-xs text-danger">{err.desc}</span>}
                  </label>

                  <label className="block">
                    <div className="mb-1.5">
                      <span className="text-sm font-semibold text-navy">Yêu cầu đối với ứng viên</span>
                    </div>
                    <textarea
                      rows={3}
                      maxLength={2000}
                      placeholder="Ví dụ: Biết sử dụng máy POS, có thể làm tối thứ Sáu."
                      value={req}
                      onChange={(e) => {
                        const val = e.target.value
                        setReq(val)
                        if (err.req) setFieldError("req", validateReqField(val))
                      }}
                      onBlur={() => setFieldError("req", validateReqField(req))}
                      className={areaCls}
                    />
                    {err.req && <span className="mt-1 block text-xs text-danger">{err.req}</span>}
                  </label>
                </div>
              </Card>
            </div>

            {/* 2. Lịch làm việc */}
            <div id="sec-shifts" className={activeStep === "SCHEDULE" ? "animate-in fade-in slide-in-from-bottom-1 duration-200" : "hidden"}>
              <fieldset
                disabled={isRestrictedChangesRequested}
                className={isRestrictedChangesRequested ? "opacity-75 pointer-events-none min-w-0" : "min-w-0"}
              >
              <Card
                title={
                  scheduleMode === "SPECIFIC"
                    ? "2. Lịch làm việc & Ca làm"
                    : scheduleMode === "RECURRING"
                    ? "2. Lịch làm việc & Chu kỳ tuần"
                    : "2. Hạn hoàn thành & Bàn giao sản phẩm"
                }
                aside={
                  <span className="rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand">
                    {scheduleMode === "SPECIFIC"
                      ? `${shifts.length} ca · ${totalVacancies} người`
                      : scheduleMode === "RECURRING"
                      ? `${recurringShifts.length} nhóm ca · ${totalVacancies} người`
                      : `Dự án / Freelance · ${totalVacancies} người`}
                  </span>
                }
              >
                {isRestrictedChangesRequested && (
                  <div className="mb-4 rounded-xl border border-butter bg-butter/20 p-3 text-xs font-semibold text-[#8a6a00]">
                    🔒 Lịch làm việc, ca làm và số lượng tuyển đã khóa vì tin đã có ứng viên nộp đơn.
                  </div>
                )}
                {err.shift && (
                  <p
                    data-field-error="true"
                    className="mb-4 rounded-xl border border-danger/40 bg-danger/10 px-3.5 py-2.5 text-xs font-bold text-danger animate-in fade-in duration-150"
                  >
                    ⚠️ {err.shift}
                  </p>
                )}

                {/* Hướng dẫn giải thích cơ chế hình thức làm việc đã chọn */}
                <div className="mb-4 rounded-xl border border-sky/40 bg-sky/15 p-3.5 text-xs text-navy">
                  <div className="flex items-start gap-2.5">
                    <span className="text-base leading-none">💡</span>
                    <div className="space-y-1">
                      <p className="font-semibold text-slate-800">
                        {scheduleMode === "SPECIFIC" && "Hình thức đã chọn: Làm việc theo từng ca hoặc buổi làm việc độc lập"}
                        {scheduleMode === "RECURRING" && "Hình thức đã chọn: Làm việc theo lịch trình lặp lại cố định các ngày trong tuần"}
                        {scheduleMode === "DEADLINE" && "Hình thức đã chọn: Giao khoán khối lượng công việc theo thời hạn bàn giao sản phẩm"}
                      </p>
                      <p className="text-[11px] text-ink-soft leading-relaxed">
                        {scheduleMode === "SPECIFIC" && "Mỗi ca có ngày làm việc và khung giờ bắt đầu – kết thúc riêng biệt. Nhà tuyển dụng quản lý sĩ số, theo dõi sự có mặt thực tế và có thể xác nhận hoàn thành hoặc báo vắng mặt (No-show) sau khi từng ca kết thúc."}
                        {scheduleMode === "RECURRING" && "Ca làm việc diễn ra đều đặn theo chu kỳ tuần trong suốt thời gian diễn ra công việc (kỳ làm việc). Ứng viên nộp hồ sơ một lần cho toàn bộ chu kỳ và cam kết tham gia theo lịch đã thỏa thuận."}
                        {scheduleMode === "DEADLINE" && "Không ràng buộc khung giờ làm việc mỗi ngày. Ứng viên chủ động phân bổ thời gian thực hiện, kết quả được đánh giá và nghiệm thu dựa trên sản phẩm cuối cùng nộp trước thời hạn chót."}
                      </p>
                    </div>
                  </div>
                </div>

                {/* CHẾ ĐỘ 1: THEO CA LẺ */}
                {scheduleMode === "SPECIFIC" && (
                  <div className={`rounded-2xl border p-3.5 transition-colors ${editingShiftIndex !== null ? "border-brand/50 bg-sky/35" : "border-sky/60 bg-sky/20"}`}>
                    {editingShiftIndex !== null && (
                      <div className="mb-3 flex flex-wrap items-center justify-between gap-2 rounded-xl border border-brand/25 bg-white/90 px-3 py-2 text-xs">
                        <span className="font-bold text-brand">
                          ✏️ Đang chỉnh sửa Ca {editingShiftIndex + 1} — thay đổi thông tin rồi bấm &quot;Lưu ca&quot;
                        </span>
                        <button
                          type="button"
                          onClick={cancelEditShift}
                          className="font-semibold text-ink-soft hover:text-danger hover:underline cursor-pointer"
                        >
                          Hủy sửa
                        </button>
                      </div>
                    )}
                    <div className="grid grid-cols-2 gap-2.5 md:grid-cols-[minmax(136px,1.25fr)_minmax(124px,1.1fr)_minmax(124px,1.1fr)_minmax(136px,1.2fr)] md:items-end">
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">Ngày làm việc <span className="text-danger">*</span></label>
                        <input
                          type="date"
                          min={getTodayVietnamIsoDate()}
                          value={newShiftDate}
                          onChange={(e) => {
                            setNewShiftDate(e.target.value)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">Bắt đầu <span className="text-danger">*</span></label>
                        <TimeInput24h
                          value={newShiftStart}
                          ariaLabel="Giờ bắt đầu ca"
                          onChange={(nextVal) => {
                            setNewShiftStart(nextVal)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">Kết thúc <span className="text-danger">*</span></label>
                        <TimeInput24h
                          value={newShiftEnd}
                          ariaLabel="Giờ kết thúc ca"
                          onChange={(nextVal) => {
                            setNewShiftEnd(nextVal)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">Số lượng <span className="text-danger">*</span></label>
                        <div className="flex items-stretch gap-2">
                          <input
                            type="number"
                            min={1}
                            max={20}
                            placeholder="VD: 2"
                            value={newShiftVacancies}
                            onChange={(e) => {
                              setNewShiftVacancies(e.target.value === "" ? "" : Math.max(1, Number(e.target.value)))
                              setErr((prev) => {
                                const copy = { ...prev }
                                delete copy.shift
                                return copy
                              })
                            }}
                            className={`${compactInputCls} flex-1`}
                          />
                          <Button
                            type="button"
                            onClick={addShift}
                            className="!py-2 !px-3 text-xs whitespace-nowrap shrink-0"
                          >
                            {editingShiftIndex !== null ? "Lưu ca" : "+ Thêm"}
                          </Button>
                        </div>
                      </div>
                    </div>
                    {(() => {
                      if (!newShiftStart || !newShiftEnd) return null
                      const s = toShortTime(newShiftStart)
                      const e = toShortTime(newShiftEnd)
                      if (s === e) {
                        return (
                          <p className="mt-2 rounded-xl border border-amber-300 bg-amber-50 px-3 py-1.5 text-xs font-semibold text-amber-900">
                            ⚠️ Giờ bắt đầu và kết thúc không được trùng nhau.
                          </p>
                        )
                      }
                      const mins = getShiftDurationMinutes(s, e)
                      const durText = formatShiftDurationVi(s, e)
                      if (mins < MIN_SHIFT_DURATION_MINUTES) {
                        return (
                          <p className="mt-2 rounded-xl border border-amber-300 bg-amber-50 px-3 py-1.5 text-xs font-semibold text-amber-900">
                            ⚠️ Thời lượng ca hiện tại là <b>{durText}</b> (tối thiểu 1 tiếng).
                          </p>
                        )
                      }
                      if (mins > MAX_SHIFT_DURATION_MINUTES) {
                        return (
                          <p className="mt-2 rounded-xl border border-amber-300 bg-amber-50 px-3 py-1.5 text-xs font-medium text-amber-900">
                            ⚠️ Thời lượng <b>{durText}</b> ({s} → {e}{e < s ? " ngày hôm sau" : ""}) vượt mức tối đa <b>10 tiếng/ca</b>.
                          </p>
                        )
                      }
                      if (e < s) {
                        return (
                          <p className="mt-2 rounded-xl border border-indigo-200 bg-indigo-50 px-3 py-1.5 text-xs font-medium text-indigo-800">
                            🌙 Ca qua đêm ({durText}): {s} → {e} {getOvernightEndPeriodVi(e)}
                            {newShiftDate ? ` (${getNextWorkDateShortVi(newShiftDate)})` : ""}
                          </p>
                        )
                      }
                      return (
                        <p className="mt-2 rounded-xl border border-emerald-200 bg-emerald-50/70 px-3 py-1.5 text-xs font-medium text-emerald-800">
                          ⏱ Khung giờ 24h: <b>{s} → {e}</b> (Thời lượng: <b>{durText}</b>)
                        </p>
                      )
                    })()}
                  </div>
                )}

                {/* CHẾ ĐỘ 2: LẶP THEO TUẦN / NHÓM CA CỐ ĐỊNH */}
                {scheduleMode === "RECURRING" && (
                  <div className={`rounded-2xl border p-3.5 space-y-3 transition-colors ${editingRecurIndex !== null ? "border-brand/50 bg-sky/35" : "border-sky/60 bg-sky/20"}`}>
                    {editingRecurIndex !== null && (
                      <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-brand/25 bg-white/90 px-3 py-2 text-xs">
                        <span className="font-bold text-brand">
                          ✏️ Đang chỉnh sửa {recurringShifts[editingRecurIndex]?.shiftName || `Nhóm ${editingRecurIndex + 1}`} — thay đổi thông tin rồi bấm &quot;Lưu nhóm ca&quot;
                        </span>
                        <button
                          type="button"
                          onClick={cancelEditRecurringShift}
                          className="font-semibold text-ink-soft hover:text-danger hover:underline cursor-pointer"
                        >
                          Hủy sửa
                        </button>
                      </div>
                    )}
                    <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-4">
                      <div className="sm:col-span-2">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">
                          Tên nhóm ca <span className="font-normal text-[11px] text-ink-soft">(Tùy chọn)</span>
                        </label>
                        <input
                          type="text"
                          maxLength={100}
                          placeholder="VD: Ca sáng, Barista... (để trống tự đặt theo giờ)"
                          value={newRecurName}
                          onChange={(e) => {
                            setNewRecurName(e.target.value)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={`${areaCls} !py-1.5 text-sm bg-white`}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">Từ ngày *</label>
                        <input
                          type="date"
                          min={getTodayVietnamIsoDate()}
                          value={newRecurStartDate}
                          onChange={(e) => {
                            setNewRecurStartDate(e.target.value)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">Đến ngày *</label>
                        <input
                          type="date"
                          min={newRecurStartDate || getTodayVietnamIsoDate()}
                          value={newRecurEndDate}
                          onChange={(e) => {
                            setNewRecurEndDate(e.target.value)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                    </div>

                    <div className="flex flex-wrap items-center gap-1.5">
                      <span className="text-xs font-semibold text-navy mr-1">Các thứ làm việc:</span>
                      {[
                        { d: 1, label: "T2" },
                        { d: 2, label: "T3" },
                        { d: 3, label: "T4" },
                        { d: 4, label: "T5" },
                        { d: 5, label: "T6" },
                        { d: 6, label: "T7" },
                        { d: 7, label: "CN" },
                      ].map((item) => {
                        const active = newRecurDays.includes(item.d)
                        return (
                          <button
                            key={item.d}
                            type="button"
                            onClick={() => toggleRecurDay(item.d)}
                            className={`rounded-lg px-2.5 py-1 text-xs font-bold transition cursor-pointer ${
                              active
                                ? "bg-brand text-white shadow-2xs"
                                : "border border-rule bg-white text-ink-soft hover:text-navy"
                            }`}
                          >
                            {item.label}
                          </button>
                        )
                      })}
                    </div>

                    <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-[minmax(132px,1.25fr)_minmax(132px,1.25fr)_minmax(88px,0.8fr)_auto] sm:items-end">
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1 whitespace-nowrap">Giờ bắt đầu *</label>
                        <TimeInput24h
                          value={newRecurStart}
                          ariaLabel="Giờ bắt đầu ca định kỳ"
                          onChange={(nextVal) => {
                            setNewRecurStart(nextVal)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1 whitespace-nowrap">Giờ kết thúc *</label>
                        <TimeInput24h
                          value={newRecurEnd}
                          ariaLabel="Giờ kết thúc ca định kỳ"
                          onChange={(nextVal) => {
                            setNewRecurEnd(nextVal)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1 whitespace-nowrap">Chỉ tiêu (người) *</label>
                        <input
                          type="number"
                          min={1}
                          max={20}
                          placeholder="VD: 2"
                          value={newRecurVacancies}
                          onChange={(e) =>
                            setNewRecurVacancies(e.target.value === "" ? "" : Math.max(1, Number(e.target.value)))
                          }
                          className={compactInputCls}
                        />
                      </div>
                      <div>
                        <Button
                          type="button"
                          onClick={addRecurringShift}
                          className="w-full !py-2.5 !px-4 text-xs font-bold whitespace-nowrap shadow-xs hover:shadow transition"
                        >
                          {editingRecurIndex !== null ? "Lưu nhóm ca" : "+ Thêm nhóm ca"}
                        </Button>
                      </div>
                    </div>
                    {(() => {
                      if (!newRecurStart || !newRecurEnd) return null
                      const s = toShortTime(newRecurStart)
                      const e = toShortTime(newRecurEnd)
                      if (s === e) {
                        return (
                          <p className="mt-1 rounded-xl border border-amber-300 bg-amber-50 px-3 py-1.5 text-xs font-semibold text-amber-900">
                            ⚠️ Giờ bắt đầu và kết thúc không được trùng nhau.
                          </p>
                        )
                      }
                      const mins = getShiftDurationMinutes(s, e)
                      const durText = formatShiftDurationVi(s, e)
                      if (mins < MIN_SHIFT_DURATION_MINUTES) {
                        return (
                          <p className="mt-1 rounded-xl border border-amber-300 bg-amber-50 px-3 py-1.5 text-xs font-semibold text-amber-900">
                            ⚠️ Thời lượng ca hiện tại là <b>{durText}</b> (tối thiểu 1 tiếng).
                          </p>
                        )
                      }
                      if (mins > MAX_SHIFT_DURATION_MINUTES) {
                        return (
                          <p className="mt-1 rounded-xl border border-amber-300 bg-amber-50 px-3 py-1.5 text-xs font-medium text-amber-900">
                            ⚠️ Thời lượng <b>{durText}</b> ({s} → {e}{e < s ? " ngày hôm sau" : ""}) vượt mức tối đa <b>10 tiếng/ca</b>.
                          </p>
                        )
                      }
                      if (e < s) {
                        return (
                          <p className="mt-1 rounded-xl border border-indigo-200 bg-indigo-50 px-3 py-1.5 text-xs font-medium text-indigo-800">
                            🌙 Ca qua đêm ({durText}): <b>{s} → {e}</b> {getOvernightEndPeriodVi(e)}
                          </p>
                        )
                      }
                      return (
                        <p className="mt-1 rounded-xl border border-emerald-200 bg-emerald-50/70 px-3 py-1.5 text-xs font-medium text-emerald-800">
                          ⏱ Khung giờ 24h: <b>{s} → {e}</b> (Thời lượng: <b>{durText}</b>)
                        </p>
                      )
                    })()}
                  </div>
                )}

                {/* CHẾ ĐỘ 3: THEO DEADLINE / DỰ ÁN */}
                {scheduleMode === "DEADLINE" && (
                  <div className="rounded-2xl border border-sky/60 bg-sky/20 p-3.5 space-y-3">
                    <div className="flex items-center gap-1.5 text-xs text-brand font-semibold">
                      <span>📦</span>
                      <span>Hạn hoàn thành & bàn giao toàn bộ sản phẩm dự án</span>
                    </div>
                    <div className="grid gap-2.5 sm:grid-cols-3 sm:items-end">
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">
                          Ngày hoàn thành bàn giao *
                        </label>
                        <input
                          type="date"
                          min={getTodayVietnamIsoDate()}
                          value={projectDeadlineDate}
                          aria-label="Ngày bàn giao"
                          aria-invalid={Boolean(err.projectDeadline)}
                          aria-describedby={err.projectDeadline ? "job-project-deadline-error" : undefined}
                          onChange={(e) => {
                            setProjectDeadlineDate(e.target.value)
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.projectDeadline
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">
                          Giờ chót bàn giao
                        </label>
                        <TimeInput24h
                          value={projectDeadlineTime}
                          ariaLabel="Giờ chót bàn giao"
                          ariaInvalid={Boolean(err.projectDeadline)}
                          ariaDescribedBy={err.projectDeadline ? "job-project-deadline-error" : undefined}
                          includeMinute59
                          onChange={(nextVal) => {
                            setProjectDeadlineTime(nextVal)
                            setErr(({ projectDeadline: _projectDeadline, ...remaining }) => remaining)
                          }}
                          className={compactInputCls}
                        />
                      </div>
                      <div className="min-w-0">
                        <label className="block text-xs font-semibold text-ink-soft mb-1">
                          Chỉ tiêu tuyển (Số người) *
                        </label>
                        <input
                          type="number"
                          min={Math.max(1, existingJob?.totalConfirmed ?? 0)}
                          max={20}
                          placeholder="VD: 2"
                          value={projectVacancies}
                          onChange={(e) => {
                            const minProj = Math.max(1, existingJob?.totalConfirmed ?? 0)
                            setProjectVacancies(e.target.value === "" ? "" : Math.max(minProj, Number(e.target.value)))
                            setErr((prev) => {
                              const copy = { ...prev }
                              delete copy.shift
                              return copy
                            })
                          }}
                          className={compactInputCls}
                        />
                      </div>
                    </div>
                    {err.projectDeadline && (
                      <p id="job-project-deadline-error" role="alert" data-field-error="true" className="text-xs font-semibold text-danger">{err.projectDeadline}</p>
                    )}
                  </div>
                )}

                {shiftBatchNotice && !err.shift && (
                  <p className="mt-2 rounded-xl border border-emerald-200 bg-mint/30 px-3 py-1.5 text-xs font-semibold text-[#12793a]">
                    {shiftBatchNotice}
                  </p>
                )}

                {/* DANH SÁCH HIỂN THỊ THEO LOẠI HÌNH */}
                {scheduleMode === "SPECIFIC" && (
                  shifts.length > 0 ? (
                    <div className="mt-4 divide-y divide-rule rounded-2xl border border-rule bg-white">
                      {shifts.map((s, index) => {
                        const minVac = Math.max(1, (s.confirmedCount ?? 0) + (s.activeOfferedCount ?? 0))
                        const overnight = isOvernightShift(s.startTime, s.endTime)
                        const night = isNightShift(s.startTime, s.endTime)
                        const isRowEditing = editingShiftIndex === index
                        return (
                          <div
                            key={s.id ?? `new-${index}`}
                            className={`flex flex-wrap sm:flex-nowrap items-center justify-between gap-3 px-4 py-3 transition-colors ${isRowEditing ? "bg-sky/35" : "hover:bg-snow/40"}`}
                          >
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
                            <div className="flex shrink-0 items-center gap-4 ml-auto">
                              <label className="flex shrink-0 items-center gap-2 text-xs text-navy whitespace-nowrap">
                                <span className="text-ink-soft">Chỉ tiêu:</span>
                                <input
                                  type="number"
                                  min={minVac}
                                  max={20}
                                  value={s.vacancies}
                                  onChange={(e) => updateShiftVacancies(index, Number(e.target.value))}
                                  className="w-16 rounded-lg border border-rule bg-snow px-2 py-1 text-center text-xs font-bold text-navy tabular-nums"
                                />
                                <span className="text-ink-soft">người</span>
                              </label>
                              <div className="flex items-center justify-end gap-3 shrink-0 whitespace-nowrap">
                                {s.hasApplications ? (
                                  <span
                                    className="text-xs text-ink-soft"
                                    title="Ca đã có ứng viên nộp đơn nên chỉ được điều chỉnh số lượng chỉ tiêu"
                                  >
                                    Đã khóa
                                  </span>
                                ) : (
                                  <>
                                    <button
                                      type="button"
                                      onClick={() => (isRowEditing ? cancelEditShift() : startEditShift(index))}
                                      className="text-xs font-semibold text-brand hover:underline cursor-pointer"
                                    >
                                      {isRowEditing ? "Hủy" : "Sửa"}
                                    </button>
                                    <button
                                      type="button"
                                      onClick={() => removeShift(index)}
                                      className="text-xs font-semibold text-danger hover:underline cursor-pointer"
                                    >
                                      Xóa ca
                                    </button>
                                  </>
                                )}
                              </div>
                            </div>
                          </div>
                        )
                      })}
                    </div>
                  ) : (
                    <div className="mt-4 flex flex-col sm:flex-row items-center justify-center gap-4 rounded-2xl border border-dashed border-sky bg-sky/10 p-5 text-center sm:text-left">
                      <img
                        src="/illustrations/empty-schedule.png"
                        alt="Lịch làm việc đang trống"
                        className="h-28 w-auto object-contain select-none"
                      />
                      <div className="space-y-1 max-w-sm">
                        <p className="text-sm font-bold text-navy">Lịch trống chờ lấp đầy</p>
                        <p className="text-xs text-ink-soft leading-relaxed">
                          Chưa có ca làm việc nào. Hãy chọn ngày, khung giờ, số lượng cần tuyển và bấm <b>"+ Thêm"</b> ở phía trên để tạo ca đầu tiên.
                        </p>
                      </div>
                    </div>
                  )
                )}

                {scheduleMode === "RECURRING" && (
                  recurringShifts.length > 0 ? (
                    <div className="mt-4 divide-y divide-rule rounded-2xl border border-rule bg-white">
                      {recurringShifts.map((r, index) => {
                        const minVac = Math.max(1, (r.confirmedCount ?? 0) + (r.activeOfferedCount ?? 0))
                        const isRowEditing = editingRecurIndex === index
                        return (
                          <div
                            key={r.id ?? `new-recur-${index}`}
                            className={`flex flex-wrap sm:flex-nowrap items-center justify-between gap-3 px-4 py-3 transition-colors ${isRowEditing ? "bg-sky/35" : "hover:bg-snow/40"}`}
                          >
                            <div className="flex flex-wrap items-center gap-2.5 min-w-0">
                              <span className="inline-flex shrink-0 items-center justify-center rounded-lg bg-purple-100 px-2.5 py-1 text-xs font-bold text-purple-800">
                                {r.shiftName || `Nhóm ${index + 1}`}
                              </span>
                              <span className="font-semibold text-xs text-navy">
                                Lịch: {formatDaysOfWeekVi(r.daysOfWeek)}
                              </span>
                              <span className="text-xs text-ink-soft whitespace-nowrap">
                                {toShortTime(r.startTime)} – {toShortTime(r.endTime)}
                              </span>
                              <span className="text-xs text-ink-soft">
                                ({formatWorkDateVi(r.startDate)} → {formatWorkDateVi(r.endDate)})
                              </span>
                              {r.hasApplications && (
                                <span
                                  className="shrink-0 rounded-full bg-butter/50 px-2.5 py-0.5 text-[11px] font-semibold text-[#8a6a00] whitespace-nowrap"
                                  title={`Đã tuyển: ${r.confirmedCount ?? 0} · Đang đề nghị: ${r.activeOfferedCount ?? 0} (Chỉ tiêu tối thiểu: ${minVac})`}
                                >
                                  Đã có {r.totalApplications ?? 1} đơn
                                </span>
                              )}
                            </div>
                            <div className="flex shrink-0 items-center gap-4 ml-auto">
                              <label className="flex shrink-0 items-center gap-2 text-xs text-navy whitespace-nowrap">
                                <span className="text-ink-soft">Chỉ tiêu:</span>
                                <input
                                  type="number"
                                  min={minVac}
                                  max={20}
                                  value={r.vacancies}
                                  onChange={(e) => updateRecurringShiftVacancies(index, Number(e.target.value))}
                                  className="w-16 rounded-lg border border-rule bg-snow px-2 py-1 text-center text-xs font-bold text-navy tabular-nums"
                                />
                                <span className="text-ink-soft">người</span>
                              </label>
                              <div className="flex items-center justify-end gap-3 shrink-0 whitespace-nowrap">
                                {r.hasApplications ? (
                                  <span
                                    className="text-xs text-ink-soft"
                                    title="Nhóm ca đã có ứng viên nộp đơn nên chỉ được điều chỉnh chỉ tiêu"
                                  >
                                    Đã khóa
                                  </span>
                                ) : (
                                  <>
                                    <button
                                      type="button"
                                      onClick={() => (isRowEditing ? cancelEditRecurringShift() : startEditRecurringShift(index))}
                                      className="text-xs font-semibold text-brand hover:underline cursor-pointer"
                                    >
                                      {isRowEditing ? "Hủy" : "Sửa"}
                                    </button>
                                    <button
                                      type="button"
                                      onClick={() => removeRecurringShift(index)}
                                      className="text-xs font-semibold text-danger hover:underline cursor-pointer"
                                    >
                                      Xóa nhóm
                                    </button>
                                  </>
                                )}
                              </div>
                            </div>
                          </div>
                        )
                      })}
                    </div>
                  ) : (
                    <div className="mt-4 flex flex-col sm:flex-row items-center justify-center gap-4 rounded-2xl border border-dashed border-sky bg-sky/10 p-5 text-center sm:text-left">
                      <img
                        src="/illustrations/empty-schedule.png"
                        alt="Chưa có nhóm ca lặp lại"
                        className="h-28 w-auto object-contain select-none"
                      />
                      <div className="space-y-1 max-w-sm">
                        <p className="text-sm font-bold text-navy">Lịch tuần đang chờ thiết lập</p>
                        <p className="text-xs text-ink-soft leading-relaxed">
                          Chưa có nhóm ca lặp lại nào được tạo. Hãy chọn thứ trong tuần, khung giờ và bấm <b>"+ Thêm nhóm ca"</b> ở trên.
                        </p>
                      </div>
                    </div>
                  )
                )}

                {scheduleMode === "DEADLINE" && (
                  <div className="mt-4 rounded-2xl border border-rule bg-white p-4 space-y-3">
                    <div className="flex flex-wrap items-center justify-between gap-2 border-b border-rule pb-3">
                      <div className="flex items-center gap-2">
                        <span className="rounded-lg bg-amber-100 px-2.5 py-1 text-xs font-bold text-amber-800">
                          Dự án theo hạn chót bàn giao
                        </span>
                        {isRemote && (
                          <span className="rounded-full bg-emerald-100 text-emerald-800 px-2.5 py-0.5 text-xs font-semibold">
                            Làm việc trực tuyến (Online)
                          </span>
                        )}
                      </div>
                      <div className="text-xs font-bold text-navy">
                        Chỉ tiêu:{" "}
                        <span className="text-brand font-extrabold text-sm">
                          {projectVacancies ? `${projectVacancies} người` : "Chưa nhập"}
                        </span>
                      </div>
                    </div>
                    <div className="grid gap-2 sm:grid-cols-2 text-xs text-ink-soft">
                      <div>
                        <span className="font-semibold text-navy">Hạn chót bàn giao kết quả: </span>
                        {projectDeadlineDate
                          ? `${formatWorkDateVi(projectDeadlineDate)}${projectDeadlineTime ? ` (${projectDeadlineTime})` : ""}`
                          : "Chưa chọn"}
                      </div>
                      <div>
                        <span className="font-semibold text-navy">Địa điểm: </span>
                        {isRemote ? "🌐 Làm việc trực tuyến (Online)" : address || "Chưa nhập địa chỉ"}
                      </div>
                    </div>
                  </div>
                )}
              </Card>
              </fieldset>
            </div>

            {/* 3. Tiêu chí sàng lọc CV tự động bằng AI */}
            <div id="sec-criteria" className={activeStep === "CRITERIA" ? "animate-in fade-in slide-in-from-bottom-1 duration-200" : "hidden"}>
              <Card
                title="3. Tiêu chí sàng lọc AI"
                aside={
                  <span className="inline-flex items-center gap-1 rounded-full bg-violet-100 px-3 py-1 text-xs font-bold text-violet-700">
                    ✨ {criteria.length}/5 tiêu chí
                  </span>
                }
              >
                {jobHasApplications ? (
                  <div className="mb-3 rounded-xl border border-butter bg-butter/20 p-3 text-xs font-semibold text-[#8a6a00]">
                    🔒 Bộ tiêu chí AI đã khóa vì tin đã có ứng viên nộp đơn.
                  </div>
                ) : (
                  /* Form thêm tiêu chí mới */
                  <div className="rounded-2xl border border-violet-200 bg-violet-50/50 p-3.5">
                    <div className="space-y-3">
                      <p className="text-xs leading-relaxed text-ink-soft">
                        Mỗi tiêu chí chỉ nên nêu <b className="text-navy">một điều</b>. Tuổi, khu vực, số ca vắng, số việc đã làm
                        do hệ thống xét. Giới tính, hôn nhân, dân tộc, tôn giáo, quê quán bạn tự xem và không tính điểm.
                        AI chỉ nhận hồ sơ đã che thông tin cá nhân, khi ứng viên đồng ý.
                      </p>
                      <div className="grid gap-3 sm:grid-cols-3">
                        <div className="sm:col-span-2">
                          <Field
                            label="Tên tiêu chí *"
                            placeholder="VD: Giao tiếp tiếng Anh, Có xe máy..."
                            maxLength={150}
                            value={newCritName}
                            onChange={(e) => {
                              setNewCritName(e.target.value)
                              setErr((prev) => {
                                if (!prev.crit) return prev
                                const copy = { ...prev }
                                delete copy.crit
                                return copy
                              })
                            }}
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
                              {newCritRequired ? "Bắt buộc" : "Ưu tiên"}
                            </span>
                          </label>
                        </div>
                      </div>

                      <div className="flex flex-wrap sm:flex-nowrap items-end gap-2.5">
                        <div className="flex-1 w-full">
                          <div className="mb-1 flex items-center justify-between text-xs font-semibold text-ink-soft">
                            <span>Mô tả yêu cầu cụ thể *</span>
                            <span className="text-[11px] font-normal">{newCritValue.length}/500</span>
                          </div>
                          <textarea
                            rows={2}
                            maxLength={500}
                            placeholder="VD: Giao tiếp cơ bản được với khách nước ngoài"
                            value={newCritValue}
                            onChange={(e) => {
                              setNewCritValue(e.target.value)
                              setErr((prev) => {
                                if (!prev.crit) return prev
                                const copy = { ...prev }
                                delete copy.crit
                                return copy
                              })
                            }}
                            className={`${areaCls} !py-1.5 text-sm bg-white`}
                          />
                        </div>
                        <Button
                          type="button"
                          onClick={addCriterion}
                          disabled={criteria.length >= 5}
                          className="!py-2 !px-3.5 text-xs whitespace-nowrap shrink-0"
                        >
                          {criteria.length >= 5 ? "Tối đa 5" : "+ Thêm"}
                        </Button>
                      </div>
                    </div>
                    {err.crit && <p className="mt-2 text-xs font-semibold text-danger">⚠️ {err.crit}</p>}
                  </div>
                )}

                {/* Danh sách tiêu chí đã tạo */}
                {criteria.length > 0 && (
                  <div className="mt-3 divide-y divide-rule rounded-2xl border border-rule bg-white">
                    {criteria.map((c, index) => (
                      <div key={c.id ?? `crit-${index}`} className="flex items-start justify-between p-3">
                        <div className="space-y-0.5">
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
                            className="text-xs font-semibold text-danger hover:underline ml-4 cursor-pointer"
                          >
                            Xóa
                          </button>
                        )}
                      </div>
                    ))}
                  </div>
                )}

                {criteria.length === 0 && (
                  <div className="mt-4 flex flex-col sm:flex-row items-center justify-between gap-4 rounded-2xl border border-dashed border-sky bg-sky/10 p-4">
                    <div className="space-y-1 text-center sm:text-left">
                      <p className="text-sm font-bold text-navy">Trợ lý AI sẵn sàng sàng lọc hồ sơ</p>
                      <p className="text-xs text-ink-soft leading-relaxed">
                        Thêm tối đa 5 tiêu chí (bắt buộc hoặc ưu tiên) để hệ thống tự động đối chiếu CV, kỹ năng và kinh nghiệm của ứng viên khi nộp đơn.
                      </p>
                    </div>
                    <AiAssistantIllustration />
                  </div>
                )}
              </Card>
            </div>
              </fieldset>

            {/* Điều hướng nhanh giữa 3 bước (chỉ hiện khi Đăng tin mới hoặc sửa Bản nháp) */}
            {(!id || isExistingDraft) && (
            <div className="flex items-center justify-between gap-3 rounded-2xl border border-rule bg-white px-4 py-3 shadow-2xs">
              <button
                type="button"
                disabled={activeStep === "INFO"}
                onClick={() => {
                  setActiveStep((prev) => (prev === "CRITERIA" ? "SCHEDULE" : "INFO"))
                  window.scrollTo({ top: 0, behavior: "smooth" })
                }}
                className="inline-flex items-center gap-1.5 rounded-xl border border-rule bg-snow px-3.5 py-2 text-xs font-bold text-navy hover:border-brand hover:text-brand disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer transition"
              >
                ← Bước trước
              </button>
              <span className="text-xs font-semibold text-ink-soft">
                Bước {activeStep === "INFO" ? "1" : activeStep === "SCHEDULE" ? "2" : "3"} / 3
              </span>
              <button
                type="button"
                disabled={activeStep === "CRITERIA"}
                onClick={validateCurrentStepAndAdvance}
                className="inline-flex items-center gap-1.5 rounded-xl bg-brand px-4 py-2 text-xs font-bold text-white hover:bg-brand-hover disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer transition"
              >
                Bước tiếp theo →
              </button>
            </div>
            )}
          </div>

          {/* ===================== CỘT PHẢI (STICKY PUBLISHING SIDEBAR) ===================== */}
          <div className="space-y-5 min-w-0 lg:sticky lg:top-20">
            {/* Card Xuất bản tin tuyển dụng */}
            <Card title="Xuất bản tin tuyển dụng">
              <div className="space-y-4">
                {/* Thông tin số dư lượt đăng hoặc chế độ sửa */}
                {!id || isExistingDraft ? (
                  <div className="rounded-2xl border border-rule/80 bg-snow/80 p-3 space-y-2">
                    <div className="flex items-center justify-between">
                      <span className="text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                        Hạn ngạch khả dụng
                      </span>
                      <a
                        href="/r/packages"
                        className="text-xs font-semibold text-brand hover:underline"
                      >
                        + Mua thêm
                      </a>
                    </div>
                    <div className="grid grid-cols-2 gap-2">
                      <div className="flex items-center justify-between rounded-xl border border-emerald-200/80 bg-emerald-50/70 px-3 py-2">
                        <span className="text-xs font-semibold text-emerald-900">Tin thường</span>
                        <b className="text-sm font-extrabold text-emerald-700">{r?.quota?.normal ?? 0}</b>
                      </div>
                      <div className="flex items-center justify-between rounded-xl border border-rose-200/80 bg-rose-50/70 px-3 py-2">
                        <span className="text-xs font-semibold text-rose-900">Tin gấp</span>
                        <b className="text-sm font-extrabold text-rose-700">{r?.quota?.urgent ?? 0}</b>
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
                  className={`relative rounded-2xl border-2 p-3.5 transition-all duration-200 ${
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
                      disabled={isExistingOpenJob || isFormReadOnly}
                      onChange={(e) => {
                        setUrgent(e.target.checked)
                        setMsg("")
                      }}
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
                {(!id || isExistingDraft) && (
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
                        <span>Bạn đã hết lượt đăng tin thường (Số dư: 0 lượt). Vui lòng mua thêm gói tin hoặc lưu bản nháp.</span>
                      </div>
                    )
                  )
                )}

                {/* Hạn đóng nhận hồ sơ ứng tuyển (Bắt buộc) */}
                <div>
                  <div className="mb-1 flex items-center justify-between">
                    <label className="block text-xs font-bold text-navy flex items-center gap-1">
                      <span>⏰</span>
                      <span>Hạn đóng nhận hồ sơ *</span>
                    </label>
                    <span className="text-[10px] text-danger font-bold bg-danger/10 px-1.5 py-0.5 rounded">
                      Bắt buộc
                    </span>
                  </div>
                  <p className="text-[11px] text-ink-soft mb-2 leading-snug">
                    Sau thời điểm này, tin tuyển dụng sẽ tự động đóng nhận thêm ứng viên mới.
                  </p>
                  <div className="grid grid-cols-[minmax(0,1.25fr)_minmax(0,1fr)] gap-2">
                    <div className="min-w-0">
                      <input
                        type="date"
                        min={getTodayVietnamIsoDate()}
                        value={deadlineDate}
                        aria-label="Ngày đóng nhận hồ sơ"
                        aria-invalid={Boolean(err.deadline)}
                        aria-describedby={err.deadline ? "job-recruitment-deadline-error" : undefined}
                        onChange={(e) => {
                          const nextDate = e.target.value
                          const nextTime = deadlineTime || "23:59"
                          setDeadlineDate(nextDate)
                          if (!deadlineTime) setDeadlineTime("23:59")
                          if (err.deadline) setFieldError("deadline", validateDeadlineField(nextDate, nextTime))
                        }}
                        onBlur={() => setFieldError("deadline", validateDeadlineField(deadlineDate, deadlineTime))}
                        disabled={isCoreTermsLocked}
                        className={compactInputCls}
                        title="Ngày hết hạn nhận hồ sơ"
                      />
                    </div>
                    <div className="min-w-0">
                      <TimeInput24h
                        value={deadlineTime}
                        ariaLabel="Giờ chót nhận hồ sơ"
                        ariaInvalid={Boolean(err.deadline)}
                        ariaDescribedBy={err.deadline ? "job-recruitment-deadline-error" : undefined}
                        includeMinute59
                        onChange={(nextTime) => {
                          setDeadlineTime(nextTime)
                          if (err.deadline) setFieldError("deadline", validateDeadlineField(deadlineDate, nextTime))
                        }}
                        onBlur={() => setFieldError("deadline", validateDeadlineField(deadlineDate, deadlineTime))}
                        disabled={!deadlineDate || isCoreTermsLocked}
                        className={compactInputCls}
                        title="Giờ chót nhận hồ sơ"
                      />
                    </div>
                  </div>
                  {err.deadline && (
                    <p
                      id="job-recruitment-deadline-error"
                      role="alert"
                      data-field-error="true"
                      className="mt-1.5 rounded-lg border border-danger/30 bg-danger/10 px-2.5 py-1 text-xs font-semibold text-danger"
                    >
                      ⚠️ {err.deadline}
                    </p>
                  )}
                  {!isCoreTermsLocked && deadlineDate && shifts.length > 0 && scheduleMode === "SPECIFIC" && deadlineDate > [...shifts.map((s) => s.workDate)].sort()[0] && (
                    <p className="mt-1.5 rounded-lg border border-danger/30 bg-danger/10 px-2.5 py-1 text-[11px] font-semibold text-danger leading-tight">
                      ⚠️ Hạn đóng nhận hồ sơ không được muộn hơn ngày diễn ra ca làm việc sớm nhất ({[...shifts.map((s) => s.workDate)].sort()[0].split("-").reverse().join("/")}).
                    </p>
                  )}
                  {!isCoreTermsLocked && deadlineDate && recurringShifts.length > 0 && scheduleMode === "RECURRING" && deadlineDate > [...recurringShifts.map((r) => r.startDate)].sort()[0] && (
                    <p className="mt-1.5 rounded-lg border border-danger/30 bg-danger/10 px-2.5 py-1 text-[11px] font-semibold text-danger leading-tight">
                      ⚠️ Hạn đóng nhận hồ sơ không được muộn hơn ngày bắt đầu chu kỳ làm việc ({[...recurringShifts.map((r) => r.startDate)].sort()[0].split("-").reverse().join("/")}).
                    </p>
                  )}
                </div>

                {/* Cụm nút bấm hành động duy nhất trên trang */}
                <div className="space-y-2 pt-2">
                  <Button
                    type="submit"
                    disabled={submitting || isFormReadOnly || needsContactMethod}
                    className="w-full !py-2.5 text-sm font-bold shadow-md hover:shadow-lg transition"
                  >
                    {submitting
                      ? "Đang xử lý..."
                      : isModerationRejected
                      ? "⛔ Bị từ chối - Khóa chỉnh sửa"
                      : normStatus === "Closed"
                      ? "🔒 Tin đã đóng - Khóa chỉnh sửa"
                      : isExistingExpired
                      ? "🔒 Đã hết hạn nộp - Khóa chỉnh sửa"
                      : isLockedByApplications
                      ? "🔒 Đã có ứng viên - Khóa chỉnh sửa"
                      : id
                      ? isExistingOpenJob
                        ? "Lưu cập nhật tin"
                        : "Xuất bản tin tuyển dụng"
                      : "Đăng tin tuyển dụng ngay"}
                  </Button>

                  {!isExistingOpenJob && !isFormReadOnly && (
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
                      href={id ? `/r/job/${id}` : "/r/jobs"}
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
        </div>

        {/* Sticky Action Bar cho Mobile / Tablet (< lg) */}
        <div className="lg:hidden fixed bottom-0 inset-x-0 z-30 border-t border-rule bg-white/95 backdrop-blur-md px-4 py-3 shadow-[0_-4px_16px_rgba(15,23,42,0.08)]">
          <div className="mx-auto flex max-w-4xl items-center justify-between gap-2.5">
            <div className="min-w-0">
              <p className="truncate text-xs font-bold text-navy">
                {title.trim() || "Tin tuyển dụng mới"}
              </p>
              <p className="text-[11px] text-ink-soft">
                {totalVacancies} chỉ tiêu · {criteria.length}/5 tiêu chí AI
              </p>
            </div>
            <div className="flex items-center gap-2 shrink-0">
              {!isExistingOpenJob && !isFormReadOnly && (
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => void submit(false)}
                  disabled={submitting}
                  className="!py-2 !px-3 text-xs font-semibold"
                >
                  Lưu nháp
                </Button>
              )}
              <Button
                type="submit"
                disabled={submitting || isFormReadOnly || needsContactMethod}
                className="!py-2 !px-4 text-xs font-bold shadow-sm"
              >
                {submitting
                  ? "Đang xử lý..."
                  : isFormReadOnly
                  ? "Đã khóa"
                  : id
                  ? isExistingOpenJob
                    ? "Lưu cập nhật"
                    : "Xuất bản"
                  : "Đăng tin"}
              </Button>
            </div>
          </div>
        </div>
      </form>

      {/* Modal Chọn vị trí & Bản đồ */}
      <LocationPickerModal
        isOpen={isMapModalOpen}
        onClose={() => setIsMapModalOpen(false)}
        onConfirm={(loc) => {
          if (loc.isFallback) {
            setIsMapVerified(false)
            setIsGeocodeFallback(true)
            setLocationOrigin("FallbackCoordinate")
            setGeocodeNotice("Không thể xác nhận tọa độ dự phòng. Vui lòng chọn ghim thật trên bản đồ.")
            return
          }
          geocodeSeqRef.current += 1
          if (loc.address) setAddress(loc.address)
          setLatitude(String(loc.latitude))
          setLongitude(String(loc.longitude))
          setIsMapVerified(true)
          setIsGeocodeFallback(false)
          setLocationOrigin("RecruiterConfirmedPin")
          setGeocodeNotice(`Đã định vị thành công: ${loc.latitude.toFixed(4)}, ${loc.longitude.toFixed(4)}`)
          setErr((prev) => {
            const next = { ...prev }
            delete next.gps
            delete next.address
            return next
          })
        }}
        initialAddress={address}
        initialLatitude={latitude && !isGeocodeFallback ? Number(latitude) : null}
        initialLongitude={longitude && !isGeocodeFallback ? Number(longitude) : null}
        title="Chọn vị trí làm việc trên bản đồ"
      />

      {/* Modal Căn chỉnh / Cắt ảnh bìa kiểu Facebook */}
      <CoverImageCropModal
        open={cropModalOpen}
        imageSrc={activeCropModalSrc}
        fileName={cropSourceFile?.name || coverFile?.name || "cover-image.jpg"}
        aspectRatio={16 / 9}
        onCancel={() => {
          setCropModalOpen(false)
          setCropSourceFile(null)
          setCropRemoteUrl(null)
        }}
        onApply={handleApplyCroppedCover}
      />

      {/* Modal Xác nhận xuất bản tin & trừ Quota */}
      <ConfirmDialog
        open={confirmPublishModal}
        title="Xác nhận đăng tin tuyển dụng?"
        description={
          <>
            Tin <strong>"{title.trim() || "Chưa đặt tiêu đề"}"</strong> sẽ được xuất bản và đưa vào hệ thống kiểm duyệt AI.
          </>
        }
        details={
          <ul className="list-disc pl-4 space-y-1">
            <li>
              Hạn mức sử dụng:{" "}
              <strong>{urgent ? "1 lượt Tin tuyển gấp (Urgent)" : "1 lượt Tin thường (Normal)"}</strong>.
            </li>
            <li>
              Số dư còn lại sau khi đăng:{" "}
              <strong>
                {urgent
                  ? `${Math.max(0, (r?.quota?.urgent ?? 0) - 1)} lượt gấp`
                  : `${Math.max(0, (r?.quota?.normal ?? 0) - 1)} lượt thường`}
              </strong>
              .
            </li>
            <li>
              Sau khi có ứng viên đầu tiên nộp đơn, nội dung chính và bộ tiêu chí sàng lọc AI sẽ bị khóa để đảm bảo công bằng.
            </li>
          </ul>
        }
        confirmLabel="Xác nhận đăng tin"
        cancelLabel="Xem lại"
        tone="primary"
        busy={submitting}
        onClose={() => setConfirmPublishModal(false)}
        onConfirm={() => void submit(true, true)}
      />
    </RecruiterShell>
  )
}
