import { useCallback, useEffect, useMemo, useState } from "react"
import { JobCard } from "../components/JobCard"
import { JobSearchBox } from "../components/JobSearchBox"
import { linkBtn } from "../components/ui"
import { jobsApi, type JobSummaryDto, type MatchingJobDto } from "../api/jobs"
import { categoriesApi, type CategoryDto } from "../api/categories"
import { actions, useStore } from "../store"

interface CategoryDisplay {
  id?: number
  name: string
  queryKey: string
  count: number
  bg: string
  fg: string
  photo: string
  alt: string
}

const fallbackCategories: CategoryDisplay[] = [
  {
    name: "F&B - Nhà hàng & Quán cà phê",
    queryKey: "F&B",
    count: 24,
    bg: "bg-pink",
    fg: "text-[#b4235a]",
    photo: "/images/categories/fnb.png",
    alt: "Nhân viên pha chế rót sữa vào latte",
  },
  {
    name: "Gia sư & Dạy kèm",
    queryKey: "Gia sư",
    count: 15,
    bg: "bg-lilac",
    fg: "text-[#5b34c9]",
    photo: "/images/categories/tutor.png",
    alt: "Gia sư giảng bài bên bảng hình học",
  },
  {
    name: "Bán hàng & Thu ngân",
    queryKey: "Bán hàng",
    count: 18,
    bg: "bg-butter",
    fg: "text-[#8a6a00]",
    photo: "/images/categories/retail.png",
    alt: "Nhân viên thu ngân quét mã vạch",
  },
  {
    name: "Lễ tân & Sự kiện",
    queryKey: "Sự kiện",
    count: 9,
    bg: "bg-mint",
    fg: "text-[#12793a]",
    photo: "/images/categories/event.png",
    alt: "Nhân viên lễ tân sự kiện đón khách",
  },
  {
    name: "Văn phòng & Nhập liệu",
    queryKey: "Văn phòng",
    count: 11,
    bg: "bg-ice",
    fg: "text-brand",
    photo: "/images/categories/office.png",
    alt: "Nhân viên văn phòng làm việc với bảng tính",
  },
  {
    name: "Giao hàng & Logistics",
    queryKey: "Giao hàng",
    count: 12,
    bg: "bg-peach",
    fg: "text-[#b4531a]",
    photo: "/images/categories/delivery.png",
    alt: "Nhân viên giao hàng bê kiện hàng",
  },
  {
    name: "Marketing & Sáng tạo nội dung",
    queryKey: "Marketing",
    count: 8,
    bg: "bg-lilac",
    fg: "text-[#5b34c9]",
    photo: "/images/categories/marketing.png",
    alt: "Nhân viên sáng tạo nội dung bên laptop",
  },
  {
    name: "Thiết kế đồ họa & Media",
    queryKey: "Thiết kế",
    count: 7,
    bg: "bg-ice",
    fg: "text-brand",
    photo: "/images/categories/design.png",
    alt: "Nhân viên thiết kế vẽ trên bảng cảm ứng",
  },
]

const visualPresets = [
  {
    matches: ["f&b", "nhà hàng", "cà phê", "phục vụ", "barista"],
    bg: "bg-pink",
    fg: "text-[#b4235a]",
    photo: "/images/categories/fnb.png",
    alt: "Nhân viên pha chế rót sữa vào latte",
  },
  {
    matches: ["gia sư", "dạy kèm", "trợ giảng"],
    bg: "bg-lilac",
    fg: "text-[#5b34c9]",
    photo: "/images/categories/tutor.png",
    alt: "Gia sư giảng bài bên bảng hình học",
  },
  {
    matches: ["bán hàng", "thu ngân", "cửa hàng"],
    bg: "bg-butter",
    fg: "text-[#8a6a00]",
    photo: "/images/categories/retail.png",
    alt: "Nhân viên thu ngân quét mã vạch",
  },
  {
    matches: ["lễ tân", "sự kiện", "pg", "pb"],
    bg: "bg-mint",
    fg: "text-[#12793a]",
    photo: "/images/categories/event.png",
    alt: "Nhân viên lễ tân sự kiện đón khách",
  },
  {
    matches: ["văn phòng", "nhập liệu", "hành chính", "trợ lý"],
    bg: "bg-ice",
    fg: "text-brand",
    photo: "/images/categories/office.png",
    alt: "Nhân viên văn phòng làm việc với bảng tính",
  },
  {
    matches: ["giao hàng", "logistics", "vận hành", "kho"],
    bg: "bg-peach",
    fg: "text-[#b4531a]",
    photo: "/images/categories/delivery.png",
    alt: "Nhân viên giao hàng bê kiện hàng",
  },
  {
    matches: ["marketing", "sáng tạo", "nội dung", "content", "truyền thông"],
    bg: "bg-lilac",
    fg: "text-[#5b34c9]",
    photo: "/images/categories/marketing.png",
    alt: "Nhân viên sáng tạo nội dung bên laptop",
  },
  {
    matches: ["thiết kế", "đồ họa", "media", "quay dựng", "design"],
    bg: "bg-ice",
    fg: "text-brand",
    photo: "/images/categories/design.png",
    alt: "Nhân viên thiết kế vẽ trên bảng cảm ứng",
  },
]

type QuickFilterId = "schedule" | "nearby" | "evening" | "urgent"

const quickFilters: { id: QuickFilterId; label: string }[] = [
  { id: "schedule", label: "Khớp lịch rảnh" },
  { id: "nearby", label: "Gần trường" },
  { id: "evening", label: "Ca tối" },
  { id: "urgent", label: "Tuyển gấp" },
]

function QuickFilterIcon({ id, active }: { id: QuickFilterId; active: boolean }) {
  if (id === "schedule" && active) {
    return (
      <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
        <path d="m4 10 4 4 8-8" strokeLinecap="round" strokeLinejoin="round" />
      </svg>
    )
  }

  if (id === "schedule") {
    return (
      <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true">
        <rect x="3" y="4.5" width="14" height="12" rx="2" />
        <path d="M6.5 2.5v4M13.5 2.5v4M3.5 8h13" strokeLinecap="round" />
      </svg>
    )
  }

  if (id === "nearby") {
    return (
      <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true">
        <path d="M16 8.2c0 4.1-6 9-6 9s-6-4.9-6-9a6 6 0 1 1 12 0Z" />
        <circle cx="10" cy="8" r="2" />
      </svg>
    )
  }

  if (id === "evening") {
    return (
      <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true">
        <path d="M14.5 12.8A6 6 0 0 1 7.2 5.5a6 6 0 1 0 7.3 7.3Z" strokeLinecap="round" strokeLinejoin="round" />
      </svg>
    )
  }

  return (
    <svg viewBox="0 0 20 20" className="size-4" fill="currentColor" aria-hidden="true">
      <path d="M11.3 2.3a.75.75 0 0 1 .7.95L10.6 8h3.65a.75.75 0 0 1 .58 1.22l-6.3 7.7a.75.75 0 0 1-1.3-.68L8.65 11.5H5a.75.75 0 0 1-.58-1.22l6.3-7.7a.75.75 0 0 1 .58-.28Z" />
    </svg>
  )
}

const fallbackUrgentJobs: JobSummaryDto[] = [
  {
    id: 9021,
    title: "Nhân viên pha chế",
    companyName: "Góc Mộc Café",
    categoryId: 1,
    categoryName: "Phục vụ & Barista",
    address: "Hà Nội",
    latitude: 21.0368,
    longitude: 105.7829,
    salaryPerHour: 32000,
    urgent: true,
    nextStartTime: "17:00",
    nextEndTime: "21:00",
    availableShiftsCount: 2,
    isSaved: false,
    createdAtUtc: new Date().toISOString(),
  },
  {
    id: 9018,
    title: "Nhân viên phục vụ",
    companyName: "Bếp Mùa",
    categoryId: 1,
    categoryName: "Phục vụ",
    address: "Hà Nội",
    latitude: 21.0285,
    longitude: 105.8542,
    salaryPerHour: 30000,
    urgent: true,
    nextStartTime: "18:00",
    nextEndTime: "22:00",
    availableShiftsCount: 3,
    isSaved: false,
    createdAtUtc: new Date().toISOString(),
  },
  {
    id: 9005,
    title: "Thu ngân ca tối",
    companyName: "Mây Mart",
    categoryId: 2,
    categoryName: "Bán hàng & Thu ngân",
    address: "Hà Nội",
    latitude: 21.0031,
    longitude: 105.8201,
    salaryPerHour: 33000,
    urgent: true,
    nextStartTime: "17:30",
    nextEndTime: "21:30",
    availableShiftsCount: 1,
    isSaved: false,
    createdAtUtc: new Date().toISOString(),
  },
  {
    id: 9032,
    title: "Trợ giảng Tiếng Anh",
    companyName: "Apollo Junior",
    categoryId: 3,
    categoryName: "Gia sư & Trợ giảng",
    address: "Hà Nội",
    latitude: 21.0168,
    longitude: 105.8129,
    salaryPerHour: 45000,
    urgent: true,
    nextStartTime: "18:00",
    nextEndTime: "20:30",
    availableShiftsCount: 2,
    isSaved: false,
    createdAtUtc: new Date().toISOString(),
  },
  {
    id: 9044,
    title: "Điều phối sự kiện",
    companyName: "Nova Event",
    categoryId: 5,
    categoryName: "Sự kiện",
    address: "TP.HCM",
    latitude: 10.7769,
    longitude: 106.7009,
    salaryPerHour: 40000,
    urgent: true,
    nextStartTime: "14:00",
    nextEndTime: "20:00",
    availableShiftsCount: 4,
    isSaved: false,
    createdAtUtc: new Date().toISOString(),
  },
  {
    id: 9051,
    title: "Cộng tác viên nhập liệu",
    companyName: "FPT Retail",
    categoryId: 6,
    categoryName: "Văn phòng",
    address: "TP.HCM",
    latitude: 10.7829,
    longitude: 106.6952,
    salaryPerHour: 32000,
    urgent: true,
    nextStartTime: "13:00",
    nextEndTime: "18:00",
    availableShiftsCount: 2,
    isSaved: false,
    createdAtUtc: new Date().toISOString(),
  },
]

const URGENT_CARD_STEP_MS = 3800

function interleaveAndRotateByClock(jobs: JobSummaryDto[], clockMs: number): JobSummaryDto[] {
  if (jobs.length <= 1) return jobs

  // 1. Đan xen (round-robin) theo công ty / ngành nghề để các tin cùng công ty không bị nằm cạnh nhau
  const buckets = new Map<string, JobSummaryDto[]>()
  for (const job of jobs) {
    const key = (job.companyName || job.categoryName || String(job.id)).trim().toLowerCase()
    const bucket = buckets.get(key)
    if (bucket) {
      bucket.push(job)
    } else {
      buckets.set(key, [job])
    }
  }

  const bucketList = Array.from(buckets.values())
  const interleaved: JobSummaryDto[] = []
  let added = true
  let round = 0
  while (added) {
    added = false
    for (const bucket of bucketList) {
      if (round < bucket.length) {
        interleaved.push(bucket[round])
        added = true
      }
    }
    round++
  }

  // 2. Xoay vị trí bắt đầu theo đồng hồ trên máy (mỗi 3 giây đổi 1 vị trí) để mỗi lần mở trang thấy nhóm tin khác nhau
  const startIndex = Math.floor(clockMs / URGENT_CARD_STEP_MS) % interleaved.length
  if (startIndex === 0) return interleaved
  return [...interleaved.slice(startIndex), ...interleaved.slice(0, startIndex)]
}

const urgentLogoTint: Record<string, string> = {
  "Phục vụ": "bg-pink text-[#b4235a]",
  "Bán hàng": "bg-butter text-[#8a6a00]",
  "Gia sư": "bg-lilac text-[#5b34c9]",
  "Giao hàng": "bg-mint text-[#12793a]",
  "Sự kiện": "bg-ice text-brand",
  "Văn phòng": "bg-peach text-[#b4531a]",
}

function UrgentJobAvatar({ job }: { job: JobSummaryDto }) {
  const [imgError, setImgError] = useState(false)
  const avatar = job.companyAvatarUrl
  const category = job.categoryName || "Việc làm"
  const initials = job.companyName
    ? job.companyName
        .split(" ")
        .map((w) => w[0])
        .join("")
        .slice(0, 2)
        .toUpperCase()
    : "CJ"

  if (avatar && !imgError) {
    return (
      <img
        src={avatar}
        alt={job.companyName}
        onError={() => setImgError(true)}
        className="size-12 shrink-0 rounded-2xl border border-rule object-cover"
      />
    )
  }

  const matchedTint =
    Object.entries(urgentLogoTint).find(([k]) =>
      category.toLowerCase().includes(k.toLowerCase())
    )?.[1] ?? "bg-sky text-brand"

  return (
    <span
      className={`grid size-12 shrink-0 place-items-center rounded-2xl font-display text-base font-bold ${matchedTint}`}
    >
      {initials}
    </span>
  )
}

function formatUrgentLocation(address?: string | null): string {
  if (!address) return "Hà Nội"
  const parts = address.split(",").map((s) => s.trim()).filter(Boolean)
  const last = parts[parts.length - 1] || address
  return last.replace(/^(Thành phố|Tỉnh)\s+/i, "").trim() || "Hà Nội"
}

function UrgentJobCard({ job, index }: { job: JobSummaryDto; index: number }) {
  const { saved, user } = useStore()
  const isSaved = saved.includes(job.id) || Boolean(job.isSaved)

  const payDisplay = job.salaryPerHour
    ? `${Number(job.salaryPerHour).toLocaleString("vi-VN")} đ/giờ`
    : "Lương thỏa thuận"

  const matchPercent =
    job.matchScore != null && Number(job.matchScore) > 0
      ? Math.round(Number(job.matchScore) > 1 ? Number(job.matchScore) : Number(job.matchScore) * 100)
      : null

  const shiftTime =
    job.nextStartTime && job.nextEndTime
      ? `${String(job.nextStartTime).slice(0, 5)}–${String(job.nextEndTime).slice(0, 5)}`
      : index === 0
        ? "17:00–21:00"
        : index === 1
          ? "18:00–22:00"
          : "17:30–21:30"

  const locationDisplay = formatUrgentLocation(job.address)

  const handleToggleSave = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      window.location.hash = `#/login?next=job/${job.id}`
      return
    }
    actions.toggleSave(job.id)
  }

  return (
    <a
      href={`#/job/${job.id}`}
      className="group relative flex items-start gap-3.5 rounded-[20px] border border-[#dce5f5] bg-white p-4 shadow-[0_8px_24px_-18px_rgba(15,23,42,0.14)] transition-all duration-200 hover:-translate-y-0.5 hover:border-brand/40 hover:shadow-[0_14px_30px_-16px_rgba(29,78,216,0.22)]"
    >
      <UrgentJobAvatar job={job} />

      <div className="min-w-0 flex-1">
        <div className="flex items-start justify-between gap-2">
          <h3
            className="truncate font-display text-[16px] font-bold leading-snug text-navy transition-colors group-hover:text-brand"
            title={job.title}
          >
            {job.title}
          </h3>
          <button
            type="button"
            onClick={handleToggleSave}
            title={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
            aria-label={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
            className={`-mr-1 -mt-0.5 grid size-7 shrink-0 place-items-center rounded-lg transition-colors ${
              isSaved ? "text-brand" : "text-ink-soft hover:bg-mist/70 hover:text-navy"
            }`}
          >
            <svg
              viewBox="0 0 24 24"
              className="size-4.5"
              fill={isSaved ? "currentColor" : "none"}
              stroke="currentColor"
              strokeWidth={1.8}
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                d="M6.5 4.75A1.75 1.75 0 0 1 8.25 3h7.5A1.75 1.75 0 0 1 17.5 4.75v15.19a.6.6 0 0 1-.9.52L12 17.75l-4.6 2.71a.6.6 0 0 1-.9-.52V4.75Z"
              />
            </svg>
          </button>
        </div>

        <p className="mt-0.5 truncate text-[13px] text-ink-soft">{job.companyName}</p>

        <div className="mt-2 flex flex-wrap items-center gap-1.5">
          <p className="font-display text-[16px] font-extrabold leading-tight text-brand">
            {payDisplay}
          </p>
          {matchPercent != null && (
            <span className="inline-flex items-center rounded-full border border-emerald-200 bg-emerald-50 px-2 py-0.5 text-[11px] font-bold text-emerald-700">
              {matchPercent}% phù hợp
            </span>
          )}
        </div>

        <div className="mt-1.5 flex items-center gap-1.5 text-[12.5px] font-medium text-ink-soft">
          <svg
            viewBox="0 0 20 20"
            className="size-4 shrink-0 text-ink-soft/85"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.7"
            aria-hidden="true"
          >
            <circle cx="10" cy="10" r="7" />
            <path d="M10 6.5V10l2.3 1.5" strokeLinecap="round" strokeLinejoin="round" />
          </svg>
          <span className="truncate">
            {shiftTime} <span className="mx-0.5">·</span> {locationDisplay}
          </span>
        </div>
      </div>
    </a>
  )
}

function HomeIllustration() {
  return (
    <div
      role="img"
      aria-label="Lịch làm việc linh hoạt cùng gợi ý việc làm gần trường"
      className="relative mx-auto aspect-[1.2] w-full max-w-[520px]"
    >
      <div className="absolute left-1/2 top-1/2 aspect-square w-[88%] -translate-x-1/2 -translate-y-1/2 rounded-full bg-gradient-to-br from-[#d9e9ff] via-[#e9f3ff] to-[#dff5ec]" />
      <div className="absolute left-1/2 top-[45%] aspect-square w-[60%] -translate-x-1/2 -translate-y-1/2 rounded-full bg-white/50 blur-3xl" />
      <svg viewBox="25 25 475 370" className="relative h-full w-full" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="calendarTop" x1="135" y1="55" x2="405" y2="141" gradientUnits="userSpaceOnUse">
            <stop stopColor="#4F8BFF" />
            <stop offset="1" stopColor="#2457E6" />
          </linearGradient>
          <linearGradient id="calendarBody" x1="135" y1="141" x2="405" y2="333" gradientUnits="userSpaceOnUse">
            <stop stopColor="#FFFFFF" />
            <stop offset="1" stopColor="#F2F6FD" />
          </linearGradient>
          <linearGradient id="ringFill" x1="0" y1="38" x2="0" y2="94" gradientUnits="userSpaceOnUse">
            <stop stopColor="#FFFFFF" />
            <stop offset="1" stopColor="#D5E2F7" />
          </linearGradient>
          <linearGradient id="yellowPill" x1="287" y1="168" x2="356" y2="192" gradientUnits="userSpaceOnUse">
            <stop stopColor="#FFE07A" />
            <stop offset="1" stopColor="#F8C537" />
          </linearGradient>
          <linearGradient id="mintPill" x1="181" y1="215" x2="253" y2="238" gradientUnits="userSpaceOnUse">
            <stop stopColor="#9BEACB" />
            <stop offset="1" stopColor="#5BD3A6" />
          </linearGradient>
          <linearGradient id="pinFill" x1="378" y1="190" x2="468" y2="308" gradientUnits="userSpaceOnUse">
            <stop stopColor="#7BE6B9" />
            <stop offset="1" stopColor="#24B37A" />
          </linearGradient>
          <linearGradient id="baseFill" x1="390" y1="304" x2="456" y2="331" gradientUnits="userSpaceOnUse">
            <stop stopColor="#FFE58A" />
            <stop offset="1" stopColor="#F1C232" />
          </linearGradient>
          <linearGradient id="caseFill" x1="56" y1="282" x2="104" y2="330" gradientUnits="userSpaceOnUse">
            <stop stopColor="#5B93FF" />
            <stop offset="1" stopColor="#2A5FE8" />
          </linearGradient>
          <filter id="calendarShadow" x="80" y="18" width="370" height="350" colorInterpolationFilters="sRGB" filterUnits="userSpaceOnUse">
            <feDropShadow dx="0" dy="18" stdDeviation="16" floodColor="#2A55B8" floodOpacity=".20" />
          </filter>
          <filter id="floatShadow" x="15" y="235" width="235" height="150" colorInterpolationFilters="sRGB" filterUnits="userSpaceOnUse">
            <feDropShadow dx="0" dy="12" stdDeviation="10" floodColor="#24407A" floodOpacity=".20" />
          </filter>
          <filter id="pinShadow" x="360" y="180" width="130" height="170" colorInterpolationFilters="sRGB" filterUnits="userSpaceOnUse">
            <feDropShadow dx="0" dy="8" stdDeviation="7" floodColor="#1B7A52" floodOpacity=".22" />
          </filter>
        </defs>

        <ellipse cx="275" cy="362" rx="180" ry="18" fill="#9EC3F0" fillOpacity=".35" />
        <g filter="url(#calendarShadow)">
          <rect x="135" y="55" width="270" height="278" rx="27" fill="url(#calendarBody)" />
          <path d="M135 82c0-14.912 12.088-27 27-27h216c14.912 0 27 12.088 27 27v59H135V82Z" fill="url(#calendarTop)" />
          <path d="M135 141h270" stroke="#C9D9F5" strokeWidth="2" />
          <path d="M169 38c-9 0-15 8-15 18v20c0 10 6 18 15 18s15-8 15-18V56c0-10-6-18-15-18Zm88 0c-9 0-15 8-15 18v20c0 10 6 18 15 18s15-8 15-18V56c0-10-6-18-15-18Zm88 0c-9 0-15 8-15 18v20c0 10 6 18 15 18s15-8 15-18V56c0-10-6-18-15-18Z" fill="url(#ringFill)" stroke="#C3D5F4" strokeWidth="2.5" />
          <path d="M163 158h215M163 205h215M163 252h215M213 158v141M267 158v141M321 158v141" stroke="#DCE5F3" strokeWidth="2" />
          <rect x="287" y="168" width="69" height="24" rx="8" fill="url(#yellowPill)" />
          <rect x="181" y="215" width="72" height="23" rx="8" fill="url(#mintPill)" />
          <rect x="273" y="262" width="76" height="23" rx="8" fill="#DCE8FF" />
          <circle cx="188" cy="180" r="4.5" fill="#CFDBEE" />
          <circle cx="240" cy="180" r="4.5" fill="#CFDBEE" />
          <circle cx="347" cy="228" r="4.5" fill="#CFDBEE" />
          <circle cx="188" cy="274" r="4.5" fill="#CFDBEE" />
          <circle cx="240" cy="274" r="4.5" fill="#CFDBEE" />
        </g>

        <g filter="url(#floatShadow)" transform="rotate(-7 122 311)">
          <rect x="43" y="269" width="171" height="82" rx="19" fill="white" fillOpacity=".96" stroke="#E3ECFA" strokeWidth="1.5" />
          <rect x="56" y="282" width="48" height="48" rx="13" fill="url(#caseFill)" />
          <path d="M67 299h26v17H67v-17Zm5 0v-3.5a3.5 3.5 0 0 1 3.5-3.5h9a3.5 3.5 0 0 1 3.5 3.5V299m-21 7h26" stroke="#FFFFFF" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" />
          <rect x="115" y="291" width="72" height="9" rx="4.5" fill="#9FB0CE" />
          <rect x="115" y="307" width="53" height="8" rx="4" fill="#CFDAEC" />
        </g>

        <g filter="url(#pinShadow)">
          <path d="M390 316c5-8 17-12 33-12s28 4 33 12c5 8-10 15-33 15s-38-7-33-15Z" fill="#E2B02A" />
          <ellipse cx="423" cy="313" rx="36" ry="9" fill="url(#baseFill)" />
          <path d="M423 190c-25 0-45 19-45 44 0 31 45 74 45 74s45-43 45-74c0-25-20-44-45-44Z" fill="url(#pinFill)" />
          <path d="M405 205c6-6 14-9 22-9" stroke="#FFFFFF" strokeOpacity=".55" strokeWidth="5" strokeLinecap="round" />
          <circle cx="423" cy="234" r="14" fill="#F0FFF8" />
        </g>
      </svg>
    </div>
  )
}

export default function Home() {
  const { user } = useStore()
  const [q, setQ] = useState("")
  const [provinceCode, setProvinceCode] = useState("")
  const [districtCode, setDistrictCode] = useState("")
  const [activeQuickFilters, setActiveQuickFilters] = useState<Record<QuickFilterId, boolean>>({
    schedule: false,
    nearby: false,
    evening: false,
    urgent: false,
  })

  const [totalJobsCount, setTotalJobsCount] = useState<number>(0)
  const [urgentJobs, setUrgentJobs] = useState<JobSummaryDto[]>([])
  const [isLoadingUrgent, setIsLoadingUrgent] = useState(true)
  const [mountClockMs] = useState<number>(() => Date.now())
  const [urgentStepIndex, setUrgentStepIndex] = useState<number>(0)
  const [isUrgentHovered, setIsUrgentHovered] = useState<boolean>(false)
  const [matchingJobs, setMatchingJobs] = useState<MatchingJobDto[]>([])
  const [isLoadingMatching, setIsLoadingMatching] = useState(false)
  const [matchingStepIndex, setMatchingStepIndex] = useState<number>(0)
  const [isMatchingHovered, setIsMatchingHovered] = useState<boolean>(false)
  const [featuredJobs, setFeaturedJobs] = useState<JobSummaryDto[]>([])
  const [isLoadingFeatured, setIsLoadingFeatured] = useState(true)
  const [featuredError, setFeaturedError] = useState<string | null>(null)
  const [apiCategories, setApiCategories] = useState<CategoryDto[]>([])
  const [, setIsLoadingCategories] = useState(true)
  const [showAllCategories, setShowAllCategories] = useState(false)

  const loadFeaturedJobs = useCallback(async () => {
    setIsLoadingFeatured(true)
    setFeaturedError(null)
    try {
      const data = await jobsApi.getFeaturedJobs(6)
      setFeaturedJobs(Array.isArray(data) ? data : [])
    } catch (err) {
      console.warn("Không thể tải danh sách việc nổi bật:", err)
      setFeaturedJobs([])
      setFeaturedError("Không thể kết nối máy chủ để tải việc làm nổi bật.")
    } finally {
      setIsLoadingFeatured(false)
    }
  }, [])

  useEffect(() => {
    let isMounted = true

    // 1. Tải toàn bộ danh sách Tin tuyển gấp (Urgent Jobs) để chạy băng chuyền đan xen
    jobsApi.getJobs({ urgent: true, page: 1, pageSize: 100 })
      .then((res) => {
        if (!isMounted) return
        const urgentList = res?.items ?? []
        if (urgentList.length >= 6) {
          setUrgentJobs(urgentList)
          return
        }
        return jobsApi.getJobs({ page: 1, pageSize: 24 }).then((allRes) => {
          if (!isMounted) return
          const allItems = allRes?.items ?? []
          const merged = [...urgentList]
          for (const item of allItems) {
            if (merged.length >= 12) break
            if (!merged.some((x) => x.id === item.id)) {
              merged.push({ ...item, urgent: true })
            }
          }
          setUrgentJobs(merged.length > 0 ? merged : fallbackUrgentJobs)
        })
      })
      .catch((err) => {
        console.warn("Không thể tải danh sách tin tuyển gấp:", err)
        if (isMounted) setUrgentJobs(fallbackUrgentJobs)
      })
      .finally(() => {
        if (isMounted) setIsLoadingUrgent(false)
      })

    // 2. Tải danh sách việc làm nổi bật thật từ API (/api/jobs/featured)
    void loadFeaturedJobs()

    // 3. Tải danh mục ngành nghề (Categories)
    categoriesApi.getCategories()
      .then((data) => {
        if (isMounted && data && data.length > 0) {
          setApiCategories(data)
        }
      })
      .catch((err) => {
        console.warn("Không thể tải danh mục ngành nghề:", err)
      })
      .finally(() => {
        if (isMounted) setIsLoadingCategories(false)
      })

    // 4. Tải tổng số lượng việc làm đang mở (Total Active Jobs)
    jobsApi.getActiveJobsCount()
      .then((count) => {
        if (isMounted && count >= 0) {
          setTotalJobsCount(count)
        }
      })
      .catch((err) => {
        console.warn("Không thể lấy tổng số việc làm:", err)
      })

    return () => {
      isMounted = false
    }
  }, [loadFeaturedJobs])

  // Tải danh sách AI Matching khi ứng viên đã đăng nhập
  useEffect(() => {
    let isMounted = true
    if (!user || (user.role && user.role !== "seeker")) {
      setMatchingJobs([])
      return
    }

    setIsLoadingMatching(true)
    jobsApi.getMatchingJobs(24)
      .then((data) => {
        if (isMounted && Array.isArray(data)) {
          setMatchingJobs(data)
        }
      })
      .catch((err) => {
        console.warn("Không thể tải danh sách việc làm AI Matching:", err)
      })
      .finally(() => {
        if (isMounted) setIsLoadingMatching(false)
      })

    return () => {
      isMounted = false
    }
  }, [user?.id, user?.role])

  // Ghép nối danh mục thực tế từ backend với preset giao diện màu sắc & minh họa
  const displayCategories: CategoryDisplay[] = useMemo(() => {
    if (apiCategories.length === 0) return fallbackCategories

    const mapped: CategoryDisplay[] = apiCategories.map((c, index) => {
      const lower = c.name.toLowerCase()
      const found = visualPresets.find((p) => p.matches.some((m) => lower.includes(m)))
      const fallback = visualPresets[index % visualPresets.length]
      const preset = found || fallback

      return {
        id: c.id,
        name: c.name,
        queryKey: c.name,
        count: c.totalActiveJobs,
        bg: preset.bg,
        fg: preset.fg,
        photo: preset.photo,
        alt: preset.alt,
      }
    })

    for (const extra of fallbackCategories) {
      if (mapped.length >= 8) break
      const exists = mapped.some(
        (m) =>
          m.photo === extra.photo ||
          m.name.toLowerCase() === extra.name.toLowerCase()
      )
      if (!exists) {
        mapped.push(extra)
      }
    }

    return mapped
  }, [apiCategories])

  const visibleCategories = useMemo(() => {
    return showAllCategories ? displayCategories : displayCategories.slice(0, 8)
  }, [displayCategories, showAllCategories])

  const effectiveUrgentJobs = useMemo(() => {
    const baseList = urgentJobs.length > 0 ? urgentJobs : fallbackUrgentJobs
    const rotated = interleaveAndRotateByClock(baseList, mountClockMs)
    if (rotated.length === 0) return []
    const padded = [...rotated]
    while (padded.length < 6) {
      padded.push(...rotated)
    }
    return padded
  }, [urgentJobs, mountClockMs])

  useEffect(() => {
    if (isLoadingUrgent || isUrgentHovered || effectiveUrgentJobs.length <= 1) return

    const intervalTimer = setInterval(() => {
      setUrgentStepIndex((prev) => prev + 1)
    }, URGENT_CARD_STEP_MS)

    return () => {
      clearInterval(intervalTimer)
    }
  }, [isLoadingUrgent, isUrgentHovered, effectiveUrgentJobs.length])

  const visibleUrgentStepCards = useMemo(() => {
    const len = effectiveUrgentJobs.length
    if (len === 0) return []
    return [-2, -1, 0, 1, 2, 3, 4].map((offset) => {
      const streamId = urgentStepIndex + offset
      const idx = ((streamId % len) + len) % len
      return {
        streamId,
        job: effectiveUrgentJobs[idx],
        slotIndex: idx,
        offset,
      }
    })
  }, [effectiveUrgentJobs, urgentStepIndex])

  const effectiveMatchingJobs = useMemo(() => {
    if (matchingJobs.length === 0) return []
    const mapped: JobSummaryDto[] = matchingJobs.map((m) => ({
      id: m.jobId,
      title: m.title,
      companyName: m.companyName,
      companyAvatarUrl: m.companyAvatarUrl,
      categoryId: 0,
      categoryName: m.category || "Việc làm",
      address: m.address || m.category || "Hà Nội",
      latitude: 0,
      longitude: 0,
      salaryPerHour: m.salaryPerHour,
      salaryType: (m as any).salaryType,
      salary: (m as any).salary,
      salaryDisplay: (m as any).salaryDisplay,
      urgent: Boolean(m.urgent),
      distanceKm: m.distanceKm,
      nextStartTime: m.nextStartTime,
      nextEndTime: m.nextEndTime,
      availableShiftsCount: m.availableShiftsCount ?? 1,
      matchScore: m.matchScore,
      isSaved: false,
      createdAtUtc: new Date().toISOString(),
    }))
    const rotated = interleaveAndRotateByClock(mapped, mountClockMs + 1900)
    if (rotated.length === 0) return []
    const padded = [...rotated]
    while (padded.length < 6) {
      padded.push(...rotated)
    }
    return padded
  }, [matchingJobs, mountClockMs])

  useEffect(() => {
    if (isLoadingMatching || isMatchingHovered || effectiveMatchingJobs.length <= 1) return

    const intervalTimer = setInterval(() => {
      setMatchingStepIndex((prev) => prev + 1)
    }, URGENT_CARD_STEP_MS)

    return () => {
      clearInterval(intervalTimer)
    }
  }, [isLoadingMatching, isMatchingHovered, effectiveMatchingJobs.length])

  const visibleMatchingStepCards = useMemo(() => {
    const len = effectiveMatchingJobs.length
    if (len === 0) return []
    return [-2, -1, 0, 1, 2, 3, 4].map((offset) => {
      const streamId = matchingStepIndex + offset
      const idx = ((streamId % len) + len) % len
      return {
        streamId,
        job: effectiveMatchingJobs[idx],
        slotIndex: idx,
        offset,
      }
    })
  }, [effectiveMatchingJobs, matchingStepIndex])

  const handleSearchSubmit = (finalKeyword: string) => {
    const p = new URLSearchParams()
    if (finalKeyword) p.set("q", finalKeyword)
    if (provinceCode) p.set("province", provinceCode)
    if (districtCode) p.set("district", districtCode)
    if (activeQuickFilters.urgent) p.set("urgent", "1")
    else if (activeQuickFilters.schedule || activeQuickFilters.nearby) p.set("tab", "matching")
    if (activeQuickFilters.evening) p.set("time", "evening")
    window.location.hash = `#/jobs${p.toString() ? `?${p}` : ""}`
  }

  return (
    <div className="overflow-x-clip">
      {/* HERO SECTION */}
      <section className="hero-wash relative">
        <div className="mx-auto grid w-full max-w-6xl items-center gap-8 px-5 pb-10 pt-10 lg:grid-cols-[1.2fr_0.8fr] lg:gap-6 lg:pb-12 lg:pt-12">
          <div className="relative z-20">
            <h1 className="font-display text-[2.75rem] font-extrabold leading-[1.04] tracking-tight text-navy sm:text-6xl lg:text-[4.25rem]">
              Việc thật,
              <br />
              <span className="grad-text">tương lai sáng.</span>
            </h1>
            <p className="mt-4 max-w-xl text-base leading-relaxed text-ink-soft sm:text-lg">
              <span className="block">Tìm việc part-time gần trường, khớp lịch học.</span>
              <span className="block">Xem ca làm và mức lương trước khi ứng tuyển.</span>
            </p>

            <JobSearchBox
              variant="hero"
              value={q}
              onChange={setQ}
              provinceCode={provinceCode}
              districtCode={districtCode}
              onProvinceChange={setProvinceCode}
              onDistrictChange={setDistrictCode}
              onSubmitSearch={handleSearchSubmit}
              featuredJobs={featuredJobs}
              categories={apiCategories}
              inputId="home-job-search"
            />

            <div className="mt-4 flex w-full flex-wrap gap-2.5">
              {quickFilters.map(({ id, label }) => {
                const active = activeQuickFilters[id]
                const urgent = id === "urgent"
                return (
                  <button
                    key={id}
                    type="button"
                    aria-pressed={active}
                    onClick={() => setActiveQuickFilters((filters) => ({ ...filters, [id]: !filters[id] }))}
                    className={`inline-flex items-center gap-1.5 rounded-full border px-3.5 py-1.5 text-xs font-semibold shadow-[0_2px_8px_-4px_rgba(15,23,42,0.12)] transition-colors sm:text-sm ${urgent
                      ? active
                        ? "border-[#f5b5b5] bg-[#ffe7e7] text-[#d92d20]"
                        : "border-[#ffd4d4] bg-[#fff2f2] text-[#e5322d] hover:bg-[#ffe7e7]"
                      : active
                        ? "border-brand/30 bg-[#e6efff] text-brand"
                        : "border-[#e3e9f4] bg-white text-[#3c4a6e] hover:border-brand/30 hover:text-brand"
                      }`}
                  >
                    <QuickFilterIcon id={id} active={active} />
                    {label}
                  </button>
                )
              })}
            </div>
          </div>

          <HomeIllustration />
        </div>
      </section>

      {/* SECTION 1 (ƯU TIÊN SỐ 1): VIỆC LÀM TUYỂN GẤP */}
      {(isLoadingUrgent || effectiveUrgentJobs.length > 0) && (
        <section className="mx-auto max-w-6xl px-5 pt-7 pb-10">
          <div className="mb-4 flex items-center justify-between gap-4">
            <div className="flex items-center gap-3">
              <span
                className="h-6 w-1.5 shrink-0 rounded-full bg-[#f05248]"
                aria-hidden="true"
              />
              <h2 className="font-display text-xl font-extrabold tracking-tight text-navy sm:text-2xl">
                Việc làm tuyển gấp
              </h2>
            </div>
            <a
              href="#/jobs?urgent=1"
              className="inline-flex items-center gap-1.5 text-sm font-bold text-brand transition-colors hover:text-[#1741b8] hover:underline"
            >
              Xem tất cả <span aria-hidden="true">→</span>
            </a>
          </div>

          {isLoadingUrgent ? (
            <div className="grid gap-4 md:grid-cols-3">
              {[1, 2, 3].map((i) => (
                <div key={i} className="h-[132px] animate-pulse rounded-[20px] border border-[#dce5f5] bg-white p-4" />
              ))}
            </div>
          ) : (
            <div
              className="urgent-stage overflow-hidden py-2 -my-2"
              onMouseEnter={() => setIsUrgentHovered(true)}
              onMouseLeave={() => setIsUrgentHovered(false)}
            >
              <div className="flex items-center">
                {visibleUrgentStepCards.map(({ streamId, job, slotIndex, offset }) => {
                  const isMain = offset === 0 || offset === 1 || offset === 2
                  const isLeftSmall = offset === -1
                  const isRightSmall = offset === 3
                  const isHidden = offset <= -2 || offset >= 4

                  const slotWidth = isMain
                    ? "var(--urgent-big-w)"
                    : isLeftSmall || isRightSmall
                      ? "var(--urgent-small-w)"
                      : "0px"

                  const slotMarginRight =
                    isMain || isLeftSmall ? "var(--urgent-gap)" : "0px"

                  const cardScale = isMain
                    ? "scale(1)"
                    : isLeftSmall || isRightSmall
                      ? "scale(var(--urgent-small-scale))"
                      : "scale(0)"

                  const cardOpacity = isMain
                    ? 1
                    : isLeftSmall || isRightSmall
                      ? 0.4
                      : 0

                  return (
                    <div
                      key={streamId}
                      aria-hidden={!isMain}
                      className={`urgent-slot ${isHidden ? "pointer-events-none" : ""}`}
                      style={{
                        width: slotWidth,
                        marginRight: slotMarginRight,
                      }}
                    >
                      <div
                        className="urgent-slot-card"
                        style={{
                          transform: cardScale,
                          opacity: cardOpacity,
                        }}
                      >
                        <UrgentJobCard job={job} index={slotIndex} />
                      </div>
                    </div>
                  )
                })}
              </div>
            </div>
          )}
        </section>
      )}

      {/* SECTION 2 (ƯU TIÊN SỐ 2): GỢI Ý VIỆC LÀM PHÙ HỢP VỚI BẠN (AI MATCHING - NỀN MỀM FULL-BLEED) */}
      {(!user || !user.role || user.role === "seeker") && (
        <section className="border-y border-[#e4ecf8] bg-gradient-to-b from-[#f7faff] via-[#f2f7ff]/60 to-white py-10">
          <div className="mx-auto max-w-6xl px-5">
            <div className="mb-6 flex flex-col justify-between gap-4 lg:flex-row lg:items-end">
              <div className="min-w-0">
                <div className="mb-2 inline-flex items-center gap-1.5 rounded-full border border-brand/15 bg-white px-3 py-1 text-xs font-bold text-brand shadow-[0_2px_8px_-4px_rgba(29,78,216,0.18)]">
                  <svg
                    viewBox="0 0 20 20"
                    className="size-3.5 text-brand"
                    fill="currentColor"
                    aria-hidden="true"
                  >
                    <path d="M10 2.25a.75.75 0 0 1 .71.51l1.23 3.63 3.63 1.23a.75.75 0 0 1 0 1.42l-3.63 1.23-1.23 3.63a.75.75 0 0 1-1.42 0L8.06 10.27 4.43 9.04a.75.75 0 0 1 0-1.42l3.63-1.23 1.23-3.63a.75.75 0 0 1 .71-.51ZM15.5 12.5a.5.5 0 0 1 .47.33l.58 1.62 1.62.58a.5.5 0 0 1 0 .94l-1.62.58-.58 1.62a.5.5 0 0 1-.94 0l-.58-1.62-1.62-.58a.5.5 0 0 1 0-.94l1.62-.58.58-1.62a.5.5 0 0 1 .47-.33Z" />
                  </svg>
                  AI Matching · Cá nhân hóa theo 4 trọng số
                </div>

                <div className="flex items-center gap-3">
                  <span
                    className="h-6 w-1.5 shrink-0 rounded-full bg-gradient-to-b from-brand to-[#16c79a]"
                    aria-hidden="true"
                  />
                  <h2 className="font-display text-xl font-extrabold tracking-tight text-navy sm:text-2xl">
                    Việc làm phù hợp nhất với bạn
                  </h2>
                </div>

                <p className="mt-1.5 pl-4.5 text-[13.5px] leading-relaxed text-ink-soft">
                  Tự động chấm điểm theo khung giờ nhận việc, khoảng cách di chuyển, mức lương kỳ vọng và ngành nghề yêu thích.
                </p>
              </div>

              <div className="flex shrink-0 flex-wrap items-center gap-2.5">
                {user && (
                  <>
                    <a
                      href="#/schedule"
                      className="inline-flex items-center gap-1.5 rounded-full border border-[#dce5f5] bg-white px-3.5 py-2 text-xs font-semibold text-[#3c4a6e] shadow-[0_2px_8px_-4px_rgba(15,23,42,0.1)] transition-colors hover:border-brand/35 hover:text-brand"
                    >
                      <svg
                        viewBox="0 0 20 20"
                        className="size-3.5 text-emerald-600"
                        fill="none"
                        stroke="currentColor"
                        strokeWidth="1.8"
                        aria-hidden="true"
                      >
                        <circle cx="10" cy="10" r="7" />
                        <path d="M10 6.2V10l2.4 1.5" strokeLinecap="round" strokeLinejoin="round" />
                      </svg>
                      Khung giờ nhận việc
                    </a>
                    <a
                      href="#/preferences"
                      className="inline-flex items-center gap-1.5 rounded-full border border-[#dce5f5] bg-white px-3.5 py-2 text-xs font-semibold text-[#3c4a6e] shadow-[0_2px_8px_-4px_rgba(15,23,42,0.1)] transition-colors hover:border-brand/35 hover:text-brand"
                    >
                      <svg
                        viewBox="0 0 20 20"
                        className="size-3.5 text-brand"
                        fill="none"
                        stroke="currentColor"
                        strokeWidth="1.8"
                        aria-hidden="true"
                      >
                        <path d="M3.5 6h8M14.5 6h2M3.5 14h2M8.5 14h8" strokeLinecap="round" />
                        <circle cx="13" cy="6" r="1.8" />
                        <circle cx="7" cy="14" r="1.8" />
                      </svg>
                      Chỉnh trọng số AI
                    </a>
                  </>
                )}
                <a
                  href="#/jobs?tab=matching"
                  className="inline-flex items-center gap-1.5 rounded-full bg-brand px-4 py-2 text-xs font-bold text-white shadow-[0_6px_16px_-6px_rgba(29,78,216,0.45)] transition-colors hover:bg-[#1741b8] sm:text-sm"
                >
                  Xem tất cả {matchingJobs.length > 0 ? `(${matchingJobs.length}+)` : ""} <span aria-hidden="true">→</span>
                </a>
              </div>
            </div>

            {!user ? (
              <div className="flex flex-col items-center justify-between gap-6 rounded-3xl border border-brand/20 bg-white p-6 sm:p-8 shadow-xs md:flex-row">
                <div className="space-y-2">
                  <p className="font-display text-lg font-bold text-navy">
                    Đăng nhập để xem điểm % phù hợp cho từng ca làm
                  </p>
                  <div className="flex flex-wrap gap-4 text-xs font-medium text-ink-soft">
                    <span className="flex items-center gap-1 text-emerald-700">
                      <span className="text-sm">✓</span> Khớp 100% thời khóa biểu
                    </span>
                    <span className="flex items-center gap-1 text-emerald-700">
                      <span className="text-sm">✓</span> Bán kính gần trường / nơi ở
                    </span>
                    <span className="flex items-center gap-1 text-emerald-700">
                      <span className="text-sm">✓</span> Tối ưu theo mức lương kỳ vọng
                    </span>
                  </div>
                </div>
                <a
                  href="#/login"
                  className="shrink-0 rounded-full bg-brand px-7 py-3 text-sm font-semibold text-white shadow-xs hover:bg-[#1741b8] transition-colors"
                >
                  Đăng nhập ngay →
                </a>
              </div>
            ) : isLoadingMatching ? (
              <div className="grid gap-4 md:grid-cols-3">
                {[1, 2, 3].map((i) => (
                  <div key={i} className="h-[132px] animate-pulse rounded-[20px] border border-rule bg-white p-4" />
                ))}
              </div>
            ) : visibleMatchingStepCards.length > 0 ? (
              <div
                className="urgent-stage overflow-hidden py-2 -my-2"
                onMouseEnter={() => setIsMatchingHovered(true)}
                onMouseLeave={() => setIsMatchingHovered(false)}
              >
                <div className="flex items-center">
                  {visibleMatchingStepCards.map(({ streamId, job, slotIndex, offset }) => {
                    const isMain = offset === 0 || offset === 1 || offset === 2
                    const isLeftSmall = offset === -1
                    const isRightSmall = offset === 3
                    const isHidden = offset <= -2 || offset >= 4

                    const slotWidth = isMain
                      ? "var(--urgent-big-w)"
                      : isLeftSmall || isRightSmall
                        ? "var(--urgent-small-w)"
                        : "0px"

                    const slotMarginRight =
                      isMain || isLeftSmall ? "var(--urgent-gap)" : "0px"

                    const cardScale = isMain
                      ? "scale(1)"
                      : isLeftSmall || isRightSmall
                        ? "scale(var(--urgent-small-scale))"
                        : "scale(0)"

                    const cardOpacity = isMain
                      ? 1
                      : isLeftSmall || isRightSmall
                        ? 0.4
                        : 0

                    return (
                      <div
                        key={streamId}
                        aria-hidden={!isMain}
                        className={`urgent-slot ${isHidden ? "pointer-events-none" : ""}`}
                        style={{
                          width: slotWidth,
                          marginRight: slotMarginRight,
                        }}
                      >
                        <div
                          className="urgent-slot-card"
                          style={{
                            transform: cardScale,
                            opacity: cardOpacity,
                          }}
                        >
                          <UrgentJobCard job={job} index={slotIndex} />
                        </div>
                      </div>
                    )
                  })}
                </div>
              </div>
            ) : (
              <div className="flex flex-col items-center justify-between gap-4 rounded-3xl border border-dashed border-brand/30 bg-white p-6 sm:flex-row">
                <div>
                  <p className="font-display text-lg font-bold text-navy">
                    Chưa tìm thấy ca làm khớp hoàn toàn với bộ tiêu chí hiện tại
                  </p>
                  <p className="mt-1 text-sm text-ink-soft">
                    Hãy mở rộng thêm khung giờ nhận việc hoặc tăng bán kính di chuyển để AI gợi ý nhiều việc làm hơn.
                  </p>
                </div>
                <div className="flex flex-wrap gap-2 shrink-0">
                  <a
                    href="#/schedule"
                    className="rounded-full bg-emerald-600 px-5 py-2.5 text-xs font-bold text-white hover:bg-emerald-700"
                  >
                    + Mở thêm giờ nhận việc
                  </a>
                  <a
                    href="#/preferences"
                    className="rounded-full border border-brand/40 bg-white px-5 py-2.5 text-xs font-bold text-brand hover:bg-sky"
                  >
                    Chỉnh tiêu chí & bán kính
                  </a>
                </div>
              </div>
            )}
          </div>
        </section>
      )}

      {/* SECTION 3: KHÁM PHÁ THEO NGÀNH NGHỀ (TỐI ƯU 8 MỤC ĐẦU + NÚT MỞ RỘNG) */}
      <section className="mx-auto max-w-6xl px-5 py-16">
        <div className="mb-8 flex flex-wrap items-end justify-between gap-3">
          <div>
            <h2 className="font-display text-2xl font-extrabold tracking-tight text-navy sm:text-3xl">Khám phá theo ngành nghề</h2>
            <p className="mt-1.5 text-sm text-ink-soft">Chọn loại việc hợp kỹ năng, sở thích và thời khóa biểu của bạn.</p>
          </div>
          <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">Xem tất cả việc làm →</a>
        </div>
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {visibleCategories.map((c) => (
            <li key={c.id ?? c.name}>
              <a
                href={`#/jobs?cat=${encodeURIComponent(c.queryKey)}`}
                className={`group relative block h-44 overflow-hidden rounded-[22px] ${c.bg} transition-transform duration-300 hover:-translate-y-1`}
              >
                <img
                  src={c.photo}
                  alt={c.alt}
                  loading="lazy"
                  className="pointer-events-none absolute bottom-0 right-1 h-[92%] w-[52%] object-contain object-bottom transition-transform duration-500 group-hover:scale-105"
                />
                <div className="relative flex h-full w-[62%] flex-col justify-between p-4">
                  <div>
                    <h3 className={`font-display text-[15px] font-bold leading-snug ${c.fg}`}>
                      {c.name}
                    </h3>
                    <p className="mt-1 text-xs font-medium text-navy/65">
                      {c.count >= 10 ? `${c.count}+ việc làm` : c.count > 0 ? `${c.count} việc làm` : "Đang mở tuyển"}
                    </p>
                  </div>
                  <span className="grid size-8 place-items-center rounded-full bg-white text-sm text-navy shadow-sm transition-transform group-hover:translate-x-1">
                    →
                  </span>
                </div>
              </a>
            </li>
          ))}
        </ul>

        {displayCategories.length > 8 && (
          <div className="mt-8 text-center">
            <button
              type="button"
              onClick={() => setShowAllCategories(!showAllCategories)}
              className="inline-flex items-center gap-2 rounded-full border border-rule bg-white px-6 py-2.5 text-sm font-semibold text-navy shadow-2xs hover:border-brand hover:text-brand transition-all"
            >
              {showAllCategories ? "Thu gọn danh mục ↑" : `+ Xem thêm ${displayCategories.length - 8} ngành nghề khác ↓`}
            </button>
          </div>
        )}
      </section>

      {/* SECTION 4: BẮT ĐẦU VỚI 3 BƯỚC */}
      <section className="relative overflow-hidden bg-snow">
        <div className="mx-auto max-w-6xl px-5 py-20">
          <div className="flex flex-wrap items-end justify-between gap-4">
            <div>
              <h2 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">
                Bắt đầu chỉ với <span className="grad-text">3 bước</span>
              </h2>
              <p className="mt-2 text-ink-soft">Mất vài phút để tìm ca làm tiếp theo của bạn.</p>
            </div>
            <span className="rotate-3 rounded-2xl bg-aqua/70 px-4 py-2 font-hand text-lg text-navy">đơn giản, rõ ràng</span>
          </div>
          <ol className="mt-12 grid gap-6 md:grid-cols-3">
            {[
              ["Tạo hồ sơ", "Khai báo kỹ năng, khu vực và khung giờ rảnh của bạn.", "bg-ice text-brand"],
              ["Tìm & ứng tuyển", "Lọc theo quận, mức lương, ca làm rồi ứng tuyển chỉ với một chạm.", "bg-butter text-[#8a6a00]"],
              ["Đi làm & phát triển", "Nhận lịch phỏng vấn, đi làm và tích lũy kinh nghiệm thực tế.", "bg-mint text-[#12793a]"],
            ].map(([t, d, cl], i) => (
              <li key={t} className="relative rounded-[28px] bg-white p-7 shadow-[0_20px_50px_-30px_rgba(29,78,216,.4)]">
                <span className={`grid size-14 place-items-center rounded-full font-display text-2xl font-extrabold ${cl}`}>{i + 1}</span>
                <h3 className="mt-5 font-display text-xl font-bold text-navy">{t}</h3>
                <p className="mt-2 leading-relaxed text-ink-soft">{d}</p>
                {i < 2 && <span className="absolute -right-5 top-12 z-10 hidden font-hand text-3xl text-brand/40 md:block">⟶</span>}
              </li>
            ))}
          </ol>
        </div>
      </section>

      {/* SECTION 5: VIỆC LÀM NỔI BẬT HÔM NAY */}
      <section className="mx-auto max-w-6xl px-5 py-16">
        <div className="mb-8 flex flex-wrap items-end justify-between gap-4">
          <div>
            <div className="mb-2 inline-flex items-center gap-2 rounded-full border border-emerald-200/80 bg-emerald-50/80 px-3 py-1 text-xs font-bold text-emerald-700">
              <span className="size-2 rounded-full bg-emerald-500" />
              {totalJobsCount > 0 ? `${totalJobsCount} việc đang tuyển` : "Đang mở tuyển hôm nay"}
            </div>
            <div className="flex items-center gap-3">
              <span
                className="h-6 w-1.5 shrink-0 rounded-full bg-brand"
                aria-hidden="true"
              />
              <h2 className="font-display text-2xl font-extrabold tracking-tight text-navy sm:text-3xl">
                Việc làm nổi bật hôm nay
              </h2>
            </div>
            <p className="mt-1.5 pl-4.5 text-sm text-ink-soft">
              Được kiểm duyệt, minh bạch mức lương và hỗ trợ xếp ca linh hoạt.
            </p>
          </div>
          <a
            href="#/jobs"
            className="inline-flex items-center gap-1.5 rounded-full border border-[#dce5f5] bg-white px-4 py-2 text-xs font-bold text-brand shadow-[0_2px_8px_-4px_rgba(15,23,42,0.1)] transition-colors hover:border-brand/40 hover:bg-[#eef4ff] sm:text-sm"
          >
            Xem tất cả việc làm <span aria-hidden="true">→</span>
          </a>
        </div>

        {isLoadingFeatured ? (
          <div className="grid gap-5 md:grid-cols-2">
            {[1, 2, 3, 4].map((i) => (
              <div key={i} className="animate-pulse rounded-3xl border border-rule bg-white p-5">
                <div className="flex items-start gap-4">
                  <div className="size-14 rounded-2xl bg-mist shrink-0" />
                  <div className="flex-1 space-y-2">
                    <div className="h-5 w-3/4 rounded bg-mist" />
                    <div className="h-4 w-1/2 rounded bg-mist" />
                  </div>
                </div>
                <div className="mt-4 flex gap-2">
                  <div className="h-6 w-20 rounded-full bg-mist" />
                  <div className="h-6 w-24 rounded-full bg-mist" />
                  <div className="h-6 w-28 rounded-full bg-mist" />
                </div>
                <div className="mt-4 flex items-center justify-between">
                  <div className="h-4 w-20 rounded bg-mist" />
                  <div className="h-4 w-24 rounded bg-mist" />
                </div>
              </div>
            ))}
          </div>
        ) : featuredError ? (
          <div className="rounded-3xl border border-rule bg-white p-8 text-center">
            <p className="text-ink-soft">{featuredError}</p>
            <button
              type="button"
              onClick={() => void loadFeaturedJobs()}
              className="mt-4 inline-flex items-center rounded-full bg-brand px-5 py-2.5 text-sm font-semibold text-white transition-colors hover:bg-[#1741b8]"
            >
              Thử tải lại
            </button>
          </div>
        ) : featuredJobs.length === 0 ? (
          <div className="rounded-3xl border border-rule bg-white p-8 text-center">
            <p className="text-ink-soft">Hiện chưa có việc làm nổi bật nào đang mở tuyển.</p>
          </div>
        ) : (
          <div className="grid gap-5 md:grid-cols-2">
            {featuredJobs.map((j) => (
              <JobCard key={j.id} j={j} />
            ))}
          </div>
        )}
      </section>

      {/* SECTION 6: BANNER CHÂN TRANG (TỐI ƯU MINH HỌA & KHÔNG LỖI ẢNH) */}
      <section className="px-5 pb-24">
        <div className="relative mx-auto max-w-6xl overflow-hidden rounded-[36px] bg-gradient-to-br from-brand via-[#2a63ff] to-[#19b6e0] px-8 py-14 text-white sm:px-14">
          <div className="absolute -right-10 -top-10 size-56 rounded-full bg-sun/90" />
          <div className="absolute bottom-0 right-24 hidden size-24 rounded-full bg-aqua/80 md:block" />
          <div className="relative grid items-center gap-10 md:grid-cols-[1.2fr_1fr]">
            <div>
              <span className="inline-block -rotate-2 bg-sun px-3 py-1 font-hand text-lg text-navy">
                {user ? "Tiện ích" : "Mới"}
              </span>
              <h2 className="mt-4 font-display text-3xl font-extrabold leading-tight sm:text-4xl">
                {user ? `Chào mừng trở lại, ${user.name}!` : "Mang cơ hội theo bạn mọi nơi"}
              </h2>
              <p className="mt-3 max-w-md text-white/85">
                {user
                  ? user.role === "recruiter"
                    ? "Đăng tin tuyển dụng nhanh chóng, quản lý ứng viên và kết nối sinh viên tiềm năng ngay hôm nay."
                    : "Lưu lại việc làm yêu thích, cập nhật lịch rảnh/bận và nhận gợi ý ca làm khớp thời khóa biểu."
                  : "Tạo tài khoản để lưu việc yêu thích, khai báo lịch rảnh/bận và nhận gợi ý ca làm khớp thời khóa biểu."}
              </p>
              <div className="mt-7 flex flex-wrap gap-3">
                {!user ? (
                  <>
                    <a href="#/register" className={linkBtn("accent")}>Tạo tài khoản miễn phí</a>
                    <a href="#/login" className="inline-flex items-center rounded-full border-2 border-white/60 px-6 py-3 text-sm font-semibold hover:bg-white hover:text-brand">Đăng nhập</a>
                  </>
                ) : user.role === "recruiter" ? (
                  <>
                    <a href="#/r/job/new" className={linkBtn("accent")}>+ Đăng tin tuyển dụng</a>
                    <a href="#/r/jobs" className="inline-flex items-center rounded-full border-2 border-white/60 px-6 py-3 text-sm font-semibold hover:bg-white hover:text-brand">Quản lý tin đăng</a>
                  </>
                ) : (
                  <>
                    <a href="#/jobs" className={linkBtn("accent")}>Khám phá việc làm</a>
                    <a href="#/schedule" className="inline-flex items-center rounded-full border-2 border-white/60 px-6 py-3 text-sm font-semibold hover:bg-white hover:text-brand">Xem lịch cá nhân</a>
                  </>
                )}
              </div>
            </div>

            {/* MINH HỌA TRỰC QUAN GÓC PHẢI - THIẾT KẾ GLASSMORPHISM CHẮC CHẮN */}
            <div className="relative hidden h-64 md:flex flex-col justify-center items-end pr-4">
              <div className="w-72 rounded-2xl bg-white/15 backdrop-blur-md border border-white/30 p-4 shadow-2xl transform -rotate-3 hover:rotate-0 transition-all duration-300">
                <div className="flex items-center gap-3.5">
                  <span className="grid size-11 place-items-center rounded-xl bg-sun text-navy font-bold text-xl shadow-xs">
                    ⚡
                  </span>
                  <div>
                    <p className="text-[11px] font-bold text-sun uppercase tracking-wider">Tin tuyển thật</p>
                    <p className="text-sm font-bold text-white">100% Doanh nghiệp xác thực</p>
                  </div>
                </div>
              </div>

              <div className="w-72 rounded-2xl bg-white/20 backdrop-blur-md border border-white/35 p-4 shadow-2xl transform rotate-3 -mt-3 hover:rotate-0 transition-all duration-300">
                <div className="flex items-center gap-3.5">
                  <span className="grid size-11 place-items-center rounded-xl bg-aqua text-navy font-bold text-xl shadow-xs">
                    ⏰
                  </span>
                  <div>
                    <p className="text-[11px] font-bold text-aqua uppercase tracking-wider">Khớp lịch 100%</p>
                    <p className="text-sm font-bold text-white">Đi làm không trùng giờ học</p>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>
    </div>
  )
}
