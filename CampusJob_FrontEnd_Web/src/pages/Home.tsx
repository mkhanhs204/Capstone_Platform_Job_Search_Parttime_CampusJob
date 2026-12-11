import { useCallback, useEffect, useMemo, useState, type ReactNode } from "react"
import { navigate } from "../routing"
import {
  HomeStyleJobCard,
  initialsOf,
  JobQuickPreviewPopover,
  useJobQuickPreview,
  type HomeStyleJobItem,
} from "../components/HomeStyleJobCard"
import { JobSearchBox } from "../components/JobSearchBox"
import { JobSearchMapDialog } from "../components/JobSearchMapDialog"
import { linkBtn } from "../components/ui"
import { jobsApi, type JobSummaryDto, type MatchingJobDto } from "../api/jobs"
import { categoriesApi, type CategoryDto } from "../api/categories"
import { useStore } from "../store"

/* =====================================================================
 * ICONS (lucide-style, stroke 2, 24x24)
 * ===================================================================== */

type IconName =
  | "utensils" | "cap" | "cart" | "calendar-check" | "monitor" | "package" | "megaphone" | "palette"
  | "users" | "building" | "briefcase" | "star" | "file-user" | "search" | "handshake" | "shield"
  | "calendar" | "award" | "headset" | "pin" | "clock" | "heart" | "arrow-right" | "chevron-left"
  | "chevron-right" | "play" | "zap" | "sparkles" | "verified" | "quote" | "flame" | "trend"

const ICONS: Record<IconName, ReactNode> = {
  utensils: (<><path d="M3 2v7c0 1.1.9 2 2 2h4a2 2 0 0 0 2-2V2" /><path d="M7 2v20" /><path d="M21 15V2a5 5 0 0 0-5 5v6c0 1.1.9 2 2 2h3Zm0 0v7" /></>),
  cap: (<><path d="M21.42 10.922a1 1 0 0 0-.019-1.838L12.83 5.18a2 2 0 0 0-1.66 0L2.6 9.08a1 1 0 0 0 0 1.832l8.57 3.908a2 2 0 0 0 1.66 0z" /><path d="M22 10v6" /><path d="M6 12.5V16a6 3 0 0 0 12 0v-3.5" /></>),
  cart: (<><circle cx="8" cy="21" r="1" /><circle cx="19" cy="21" r="1" /><path d="M2.05 2.05h2l2.66 12.42a2 2 0 0 0 2 1.58h9.78a2 2 0 0 0 1.95-1.57l1.65-7.43H5.12" /></>),
  "calendar-check": (<><rect x="3" y="4" width="18" height="18" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /><path d="m9 16 2 2 4-4" /></>),
  monitor: (<><rect x="2" y="3" width="20" height="14" rx="2" /><path d="M8 21h8M12 17v4" /></>),
  package: (<><path d="M11 21.73a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73z" /><path d="M12 22V12" /><path d="m3.3 7 8.7 5 8.7-5" /><path d="m7.5 4.27 9 5.15" /></>),
  megaphone: (<><path d="m3 11 18-5v12L3 14v-3z" /><path d="M11.6 16.8a3 3 0 1 1-5.8-1.6" /></>),
  palette: (<><path d="M12 22a10 10 0 1 1 10-10c0 2.5-2 3.5-4 3.5h-2a2 2 0 0 0-1 3.75A1.3 1.3 0 0 1 14 22z" /><circle cx="13.5" cy="6.5" r="1" fill="currentColor" /><circle cx="17.5" cy="10.5" r="1" fill="currentColor" /><circle cx="6.5" cy="12.5" r="1" fill="currentColor" /><circle cx="8.5" cy="7.5" r="1" fill="currentColor" /></>),
  users: (<><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M22 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" /></>),
  building: (<><path d="M6 22V4a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v18Z" /><path d="M6 12H4a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2h2" /><path d="M18 9h2a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-2" /><path d="M10 6h4M10 10h4M10 14h4M10 18h4" /></>),
  briefcase: (<><rect x="2" y="7" width="20" height="14" rx="2" /><path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" /></>),
  star: (<path d="M11.525 2.295a.53.53 0 0 1 .95 0l2.31 4.679a2.123 2.123 0 0 0 1.595 1.16l5.166.756a.53.53 0 0 1 .294.904l-3.736 3.638a2.123 2.123 0 0 0-.611 1.878l.882 5.14a.53.53 0 0 1-.771.56l-4.618-2.428a2.122 2.122 0 0 0-1.973 0L6.396 21.01a.53.53 0 0 1-.77-.56l.881-5.139a2.122 2.122 0 0 0-.611-1.879L2.16 9.795a.53.53 0 0 1 .294-.906l5.165-.755a2.122 2.122 0 0 0 1.597-1.16z" />),
  "file-user": (<><path d="M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7Z" /><path d="M14 2v4a2 2 0 0 0 2 2h4" /><path d="M8 13h8M8 17h5" /></>),
  search: (<><circle cx="11" cy="11" r="8" /><path d="m21 21-4.3-4.3" /></>),
  handshake: (<><path d="m11 17 2 2a1 1 0 1 0 3-3" /><path d="m14 14 2.5 2.5a1 1 0 1 0 3-3l-3.88-3.88a3 3 0 0 0-4.24 0l-.88.88a1 1 0 1 1-3-3l2.81-2.81a5.79 5.79 0 0 1 7.06-.87l.47.28a2 2 0 0 0 1.42.25L21 4" /><path d="m21 3 1 11h-2" /><path d="M3 3 2 14l6.5 6.5a1 1 0 1 0 3-3" /><path d="M3 4h8" /></>),
  shield: (<><path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" /><path d="m9 12 2 2 4-4" /></>),
  calendar: (<><rect x="3" y="4" width="18" height="18" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /><path d="M8 14h.01M12 14h.01M16 14h.01M8 18h.01M12 18h.01M16 18h.01" /></>),
  award: (<><circle cx="12" cy="8" r="6" /><path d="M15.477 12.89 17 22l-5-3-5 3 1.523-9.11" /></>),
  headset: (<><path d="M3 11h3a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-5Zm0 0a9 9 0 1 1 18 0m0 0v5a2 2 0 0 1-2 2h-1a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2h3Z" /><path d="M21 16v2a4 4 0 0 1-4 4h-5" /></>),
  pin: (<><path d="M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0" /><circle cx="12" cy="10" r="3" /></>),
  clock: (<><circle cx="12" cy="12" r="10" /><path d="M12 6v6l4 2" /></>),
  heart: (<path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />),
  "arrow-right": (<><path d="M5 12h14" /><path d="m12 5 7 7-7 7" /></>),
  "chevron-left": (<path d="m15 18-6-6 6-6" />),
  "chevron-right": (<path d="m9 18 6-6-6-6" />),
  play: (<><circle cx="12" cy="12" r="10" /><path d="m10 8 6 4-6 4z" fill="currentColor" /></>),
  zap: (<path d="M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z" />),
  sparkles: (<path d="M9.937 15.5A2 2 0 0 0 8.5 14.063l-6.135-1.582a.5.5 0 0 1 0-.962L8.5 9.936A2 2 0 0 0 9.937 8.5l1.582-6.135a.5.5 0 0 1 .963 0L14.063 8.5A2 2 0 0 0 15.5 9.937l6.135 1.581a.5.5 0 0 1 0 .964L15.5 14.063a2 2 0 0 0-1.437 1.437l-1.582 6.135a.5.5 0 0 1-.963 0z" />),
  verified: (<path d="M3.85 8.62a4 4 0 0 1 4.78-4.77 4 4 0 0 1 6.74 0 4 4 0 0 1 4.78 4.78 4 4 0 0 1 0 6.74 4 4 0 0 1-4.77 4.78 4 4 0 0 1-6.75 0 4 4 0 0 1-4.78-4.77 4 4 0 0 1 0-6.76Z" />),
  quote: (<><path d="M16 3a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2 1 1 0 0 1 1 1v1a2 2 0 0 1-2 2 1 1 0 0 0-1 1v2a1 1 0 0 0 1 1 6 6 0 0 0 6-6V5a2 2 0 0 0-2-2z" /><path d="M5 3a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2 1 1 0 0 1 1 1v1a2 2 0 0 1-2 2 1 1 0 0 0-1 1v2a1 1 0 0 0 1 1 6 6 0 0 0 6-6V5a2 2 0 0 0-2-2z" /></>),
  flame: (<path d="M8.5 14.5A2.5 2.5 0 0 0 11 12c0-1.38-.5-2-1-3-1.072-2.143-.224-4.054 2-6 .5 2.5 2 4.9 4 6.5 2 1.6 3 3.5 3 5.5a7 7 0 1 1-14 0c0-1.153.433-2.294 1-3a2.5 2.5 0 0 0 2.5 2.5z" />),
  trend: (<><path d="M16 7h6v6" /><path d="m22 7-8.5 8.5-5-5L2 17" /></>),
}

function Icon({ name, className = "size-5", filled = false, strokeWidth = 2 }: { name: IconName; className?: string; filled?: boolean; strokeWidth?: number }) {
  return (
    <svg
      viewBox="0 0 24 24"
      className={className}
      fill={filled ? "currentColor" : "none"}
      stroke="currentColor"
      strokeWidth={strokeWidth}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {ICONS[name]}
    </svg>
  )
}

/* =====================================================================
 * DATA
 * ===================================================================== */

interface CategoryDisplay {
  id?: number
  name: string
  queryKey: string
  count: number
  bg: string
  fg: string
  chip: string
  icon: IconName
  photo: string
  alt: string
}

type CategoryPreset = Omit<CategoryDisplay, "id" | "name" | "queryKey" | "count"> & { matches: string[] }

const visualPresets: CategoryPreset[] = [
  { matches: ["f&b", "nhà hàng", "cà phê", "phục vụ", "barista"], icon: "utensils", bg: "bg-[#ffe4ec]", fg: "text-[#b4235a]", chip: "text-[#e0457b]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053149/campusjob/categories/fnb.png", alt: "Nhân viên pha chế rót sữa vào latte" },
  { matches: ["gia sư", "dạy kèm", "trợ giảng"], icon: "cap", bg: "bg-[#ece4ff]", fg: "text-[#5b34c9]", chip: "text-[#7a55e6]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053153/campusjob/categories/tutor.png", alt: "Gia sư giảng bài bên bảng hình học" },
  { matches: ["bán hàng", "thu ngân", "cửa hàng"], icon: "cart", bg: "bg-[#fff3c4]", fg: "text-[#8a6a00]", chip: "text-[#d39b00]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053155/campusjob/categories/retail.png", alt: "Nhân viên thu ngân quét mã vạch" },
  { matches: ["lễ tân", "sự kiện", "pg", "pb"], icon: "calendar-check", bg: "bg-[#dcf7e3]", fg: "text-[#12793a]", chip: "text-[#1f9d55]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053158/campusjob/categories/event.png", alt: "Nhân viên lễ tân sự kiện đón khách" },
  { matches: ["văn phòng", "nhập liệu", "hành chính", "trợ lý"], icon: "monitor", bg: "bg-[#dcecff]", fg: "text-[#1d4ed8]", chip: "text-[#2f6bff]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053161/campusjob/categories/office.png", alt: "Nhân viên văn phòng làm việc với bảng tính" },
  { matches: ["giao hàng", "logistics", "vận hành", "kho"], icon: "package", bg: "bg-[#ffe6d2]", fg: "text-[#b4531a]", chip: "text-[#e07a2e]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053164/campusjob/categories/delivery.png", alt: "Nhân viên giao hàng bê kiện hàng" },
  { matches: ["marketing", "sáng tạo", "nội dung", "content", "truyền thông"], icon: "megaphone", bg: "bg-[#ece4ff]", fg: "text-[#5b34c9]", chip: "text-[#7a55e6]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053167/campusjob/categories/marketing.png", alt: "Nhân viên sáng tạo nội dung bên laptop" },
  { matches: ["thiết kế", "đồ họa", "media", "quay dựng", "design"], icon: "palette", bg: "bg-[#dcecff]", fg: "text-[#1d4ed8]", chip: "text-[#2f6bff]", photo: "https://res.cloudinary.com/ninewtt2/image/upload/f_auto,q_auto,w_480,c_limit/v1795053170/campusjob/categories/design.png", alt: "Nhân viên thiết kế vẽ trên bảng cảm ứng" },
]

const fallbackCategoryNames: Array<[string, string, number]> = [
  ["F&B - Nhà hàng & Quán cà phê", "F&B", 24],
  ["Gia sư & Dạy kèm", "Gia sư", 15],
  ["Bán hàng & Thu ngân", "Bán hàng", 18],
  ["Lễ tân & Sự kiện", "Sự kiện", 9],
  ["Văn phòng & Nhập liệu", "Văn phòng", 11],
  ["Giao hàng & Logistics", "Giao hàng", 12],
  ["Marketing & Sáng tạo nội dung", "Marketing", 8],
  ["Thiết kế đồ họa & Media", "Thiết kế", 7],
]

const fallbackCategories: CategoryDisplay[] = fallbackCategoryNames.map(([name, queryKey, count], i) => {
  const { matches: _m, ...preset } = visualPresets[i]
  return { name, queryKey, count, ...preset }
})

const fallbackJobs: JobSummaryDto[] = [
  { id: 9021, title: "Nhân viên phục vụ quán cà phê", companyName: "Góc Mộc Café", categoryId: 1, categoryName: "Phục vụ & Barista", address: "Cầu Giấy, Hà Nội", latitude: 0, longitude: 0, salaryPerHour: 25000, urgent: true, nextStartTime: "13:00", nextEndTime: "18:00", availableShiftsCount: 2, isSaved: false, createdAtUtc: new Date().toISOString() },
  { id: 9018, title: "Nhân viên bán hàng (Part-time)", companyName: "Mây Mart", categoryId: 2, categoryName: "Bán hàng & Thu ngân", address: "Đống Đa, Hà Nội", latitude: 0, longitude: 0, salaryPerHour: 30000, urgent: true, nextStartTime: "17:00", nextEndTime: "22:00", availableShiftsCount: 3, isSaved: false, createdAtUtc: new Date().toISOString() },
  { id: 9005, title: "Phụ bếp quán ăn", companyName: "Bếp Nhà Mì", categoryId: 1, categoryName: "Phục vụ", address: "Thanh Xuân, Hà Nội", latitude: 0, longitude: 0, salaryPerHour: 27000, urgent: true, nextStartTime: "06:00", nextEndTime: "11:00", availableShiftsCount: 1, isSaved: false, createdAtUtc: new Date().toISOString() },
]

/**
 * Số liệu marketing hiển thị ở thanh thống kê.
 * "Việc làm đang tuyển" và "Ngành nghề" được lấy trực tiếp từ API; các số còn lại có thể chỉnh tại đây.
 */
const MARKETING_STATS = {
  students: "10.000+",
  recruiters: "500+",
  satisfaction: "98%",
}

const testimonials = [
  {
    name: "Nguyễn Thùy Linh",
    school: "Sinh viên FPT University",
    quote: "Mình đã tìm được công việc part-time gần trường, thời gian linh hoạt và môi trường làm việc rất thân thiện!",
    avatar: "/images/home/testimonial-avatar.jpg",
  },
  {
    name: "Trần Minh Đức",
    school: "Sinh viên ĐH Bách khoa Hà Nội",
    quote: "Ca làm và mức lương hiển thị rõ ràng ngay từ đầu, mình sắp xếp đi làm mà không ảnh hưởng tới lịch học.",
  },
  {
    name: "Lê Hoàng Mai",
    school: "Sinh viên ĐH Kinh tế Quốc dân",
    quote: "Nhà tuyển dụng phản hồi rất nhanh. Chỉ sau 2 ngày ứng tuyển mình đã được nhận vào làm cuối tuần.",
  },
  {
    name: "Phạm Quốc Bảo",
    school: "Sinh viên ĐH Công nghệ - ĐHQGHN",
    quote: "Tính năng gợi ý việc theo lịch rảnh cực kỳ tiện, không phải lọc thủ công từng tin nữa.",
  },
]

type JobTab = "urgent" | "featured" | "newest" | "matching"

/* =====================================================================
 * HELPERS
 * ===================================================================== */

/** Xáo trộn ngẫu nhiên và đan xen theo công ty để các tin cùng nhà tuyển dụng không đứng cạnh nhau */
function shuffleAndInterleaveJobs(jobs: JobSummaryDto[]): JobSummaryDto[] {
  if (jobs.length <= 1) return jobs
  const shuffled = [...jobs]
  for (let i = shuffled.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[shuffled[i], shuffled[j]] = [shuffled[j], shuffled[i]]
  }
  const buckets = new Map<string, JobSummaryDto[]>()
  for (const job of shuffled) {
    const key = (job.companyName || String(job.id)).trim().toLowerCase()
    const bucket = buckets.get(key)
    if (bucket) bucket.push(job)
    else buckets.set(key, [job])
  }
  const bucketList = Array.from(buckets.values())
  const result: JobSummaryDto[] = []
  let round = 0
  let added = true
  while (added) {
    added = false
    for (const bucket of bucketList) {
      if (round < bucket.length) {
        result.push(bucket[round])
        added = true
      }
    }
    round++
  }
  return result
}

const logoTints = [
  "bg-[#ffe4ec] text-[#e0457b]",
  "bg-[#fff1e6] text-[#ee6c1f]",
  "bg-[#e6f0ff] text-[#2f6bff]",
  "bg-[#e6f8ec] text-[#1f9d55]",
  "bg-[#efe8ff] text-[#7a55e6]",
]

/* =====================================================================
 * SUB COMPONENTS
 * ===================================================================== */

function SectionTitle({ children, subtitle, action }: { children: ReactNode; subtitle?: string; action?: ReactNode }) {
  return (
    <div className="mb-5 flex flex-wrap items-end justify-between gap-3">
      <div>
        <div className="flex items-center gap-3">
          <span className="h-7 w-1.5 shrink-0 rounded-full bg-brand" aria-hidden="true" />
          <h2 className="font-display text-2xl font-extrabold tracking-tight text-navy sm:text-[1.7rem]">{children}</h2>
        </div>
        {subtitle && <p className="mt-1.5 pl-[18px] text-sm text-ink-soft">{subtitle}</p>}
      </div>
      {action}
    </div>
  )
}

function StoreBadge({ store }: { store: "apple" | "google" }) {
  return (
    <span
      role="link"
      aria-disabled="true"
      title="Sắp ra mắt"
      className="inline-flex cursor-default items-center gap-2.5 rounded-xl bg-black px-4 py-2 text-white shadow-lg ring-1 ring-white/20"
    >
      {store === "apple" ? (
        <svg viewBox="0 0 24 24" className="size-6" fill="currentColor" aria-hidden="true">
          <path d="M16.37 12.6c-.02-2.2 1.8-3.26 1.88-3.31-1.03-1.5-2.62-1.7-3.18-1.73-1.35-.14-2.64.8-3.33.8-.69 0-1.74-.78-2.87-.76-1.47.02-2.83.86-3.59 2.18-1.53 2.66-.39 6.59 1.1 8.75.73 1.05 1.6 2.24 2.73 2.2 1.1-.05 1.51-.71 2.84-.71 1.32 0 1.7.71 2.86.69 1.18-.02 1.93-1.07 2.65-2.13.84-1.22 1.18-2.4 1.2-2.46-.03-.01-2.3-.88-2.32-3.5ZM14.2 6.15c.6-.73 1.01-1.75.9-2.76-.87.04-1.92.58-2.54 1.31-.56.65-1.05 1.68-.92 2.67.97.08 1.96-.49 2.56-1.22Z" />
        </svg>
      ) : (
        <svg viewBox="0 0 24 24" className="size-6" aria-hidden="true">
          <path fill="#34A853" d="M3.6 2.2 13.4 12l-9.8 9.8c-.36-.2-.6-.6-.6-1.07V3.27c0-.47.24-.87.6-1.07Z" />
          <path fill="#FBBC04" d="m16.7 15.3-3.3-3.3 3.3-3.3 3.74 2.15c.75.43.75 1.87 0 2.3L16.7 15.3Z" />
          <path fill="#4285F4" d="M16.7 15.3 13.4 12l-9.8 9.8c.32.18.73.18 1.1-.03l12-6.47Z" />
          <path fill="#EA4335" d="M16.7 8.7 4.7 2.23c-.37-.21-.78-.21-1.1-.03L13.4 12l3.3-3.3Z" />
        </svg>
      )}
      <span className="flex flex-col leading-none">
        <span className="text-[9px] font-medium uppercase tracking-wide text-white/75">{store === "apple" ? "Tải về trên" : "Tải về trên"}</span>
        <span className="mt-0.5 text-[15px] font-semibold">{store === "apple" ? "App Store" : "Google Play"}</span>
      </span>
    </span>
  )
}

/** Mã QR minh họa (trang trí) – thay bằng ảnh QR thật khi có link tải ứng dụng */
function DecorativeQr() {
  const size = 21
  const cells: Array<[number, number]> = []
  let seed = 7
  const rand = () => {
    seed = (seed * 9301 + 49297) % 233280
    return seed / 233280
  }
  const inFinder = (x: number, y: number) =>
    (x < 8 && y < 8) || (x >= size - 8 && y < 8) || (x < 8 && y >= size - 8)
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      if (!inFinder(x, y) && rand() > 0.52) cells.push([x, y])
    }
  }
  const finder = (ox: number, oy: number) => (
    <g key={`${ox}-${oy}`}>
      <rect x={ox} y={oy} width="7" height="7" fill="#0a1a4a" />
      <rect x={ox + 1} y={oy + 1} width="5" height="5" fill="#fff" />
      <rect x={ox + 2} y={oy + 2} width="3" height="3" fill="#0a1a4a" />
    </g>
  )
  return (
    <svg viewBox={`-1 -1 ${size + 2} ${size + 2}`} className="size-full" shapeRendering="crispEdges" aria-hidden="true">
      <rect x="-1" y="-1" width={size + 2} height={size + 2} fill="#fff" />
      {cells.map(([x, y]) => (
        <rect key={`${x}-${y}`} x={x} y={y} width="1" height="1" fill="#0a1a4a" />
      ))}
      {finder(0, 0)}
      {finder(size - 7, 0)}
      {finder(0, size - 7)}
    </svg>
  )
}

function PhoneMockup({ className = "", children }: { className?: string; children: ReactNode }) {
  return (
    <div className={`absolute w-[150px] rounded-[28px] bg-[#0f172a] p-[6px] shadow-[0_25px_50px_-12px_rgba(10,26,74,0.55)] ${className}`}>
      <div className="relative h-[290px] overflow-hidden rounded-[22px] bg-white">
        <div className="absolute left-1/2 top-1.5 z-10 h-4 w-14 -translate-x-1/2 rounded-full bg-[#0f172a]" />
        {children}
      </div>
    </div>
  )
}

function StepIllustration({ step }: { step: 1 | 2 | 3 }) {
  if (step === 1) {
    return (
      <img
        src="/images/home/step-1-profile.jpg"
        alt=""
        aria-hidden="true"
        className="h-[88px] w-auto max-w-[116px] object-contain mix-blend-multiply"
      />
    )
  }

  if (step === 2) {
    return (
      <svg viewBox="16 10 112 74" className="h-[84px] w-auto max-w-[126px]" aria-hidden="true">
        <defs>
          <linearGradient id="step2Bar" x1="0" y1="0" x2="1" y2="0">
            <stop offset="0%" stopColor="#1d4ed8" />
            <stop offset="100%" stopColor="#3b82f6" />
          </linearGradient>
        </defs>
        <ellipse cx="70" cy="48" rx="46" ry="32" fill="#eef4ff" />
        {/* Browser window */}
        <rect x="20" y="14" width="88" height="66" rx="8" fill="#ffffff" stroke="#bfdbfe" strokeWidth="1.5" />
        <path d="M20 22a8 8 0 0 1 8-8h72a8 8 0 0 1 8 8v6H20v-6Z" fill="url(#step2Bar)" />
        <circle cx="29" cy="21" r="2.1" fill="#ffffff" opacity="0.9" />
        <circle cx="36" cy="21" r="2.1" fill="#bfdbfe" opacity="0.9" />
        <circle cx="43" cy="21" r="2.1" fill="#93c5fd" opacity="0.9" />
        {/* Row 1 */}
        <rect x="28" y="34" width="16" height="16" rx="5" fill="#dbeafe" />
        <circle cx="36" cy="40" r="3" fill="#60a5fa" />
        <path d="M31 47c1.5-2.5 8.5-2.5 10 0" fill="#60a5fa" />
        <rect x="50" y="36" width="32" height="4.5" rx="2.2" fill="#cbd5e1" />
        <rect x="50" y="43" width="22" height="3.5" rx="1.7" fill="#e2e8f0" />
        {/* Row 2 */}
        <rect x="28" y="55" width="16" height="16" rx="5" fill="#dbeafe" />
        <circle cx="36" cy="61" r="3" fill="#60a5fa" />
        <path d="M31 68c1.5-2.5 8.5-2.5 10 0" fill="#60a5fa" />
        <rect x="50" y="57" width="30" height="4.5" rx="2.2" fill="#cbd5e1" />
        <rect x="50" y="64" width="20" height="3.5" rx="1.7" fill="#e2e8f0" />
        {/* Magnifying glass */}
        <line x1="108" y1="60" x2="122" y2="76" stroke="#1e3a8a" strokeWidth="6" strokeLinecap="round" />
        <circle cx="96" cy="47" r="18" fill="#ffffff" fillOpacity="0.65" stroke="#2563eb" strokeWidth="4" />
        <path d="M87 41a11 11 0 0 1 11-5" fill="none" stroke="#93c5fd" strokeWidth="2.5" strokeLinecap="round" />
      </svg>
    )
  }

  return (
    <svg viewBox="22 6 88 80" className="h-[88px] w-auto max-w-[116px]" aria-hidden="true">
      <ellipse cx="68" cy="48" rx="40" ry="34" fill="#eef4ff" />
      {/* Clipboard */}
      <g transform="rotate(4 72 48)">
        <rect x="44" y="14" width="56" height="68" rx="8" fill="#2563eb" />
        <rect x="60" y="9" width="24" height="10" rx="4" fill="#1e3a8a" />
        <circle cx="72" cy="13" r="2" fill="#93c5fd" />
        <rect x="50" y="21" width="44" height="55" rx="4" fill="#ffffff" />
        {/* Checklist items */}
        <path d="M56 32l3 3 6-6" fill="none" stroke="#2563eb" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />
        <rect x="69" y="30" width="19" height="4" rx="2" fill="#dbeafe" />
        <path d="M56 48l3 3 6-6" fill="none" stroke="#2563eb" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />
        <rect x="69" y="46" width="19" height="4" rx="2" fill="#dbeafe" />
        <path d="M56 64l3 3 6-6" fill="none" stroke="#2563eb" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />
        <rect x="69" y="62" width="16" height="4" rx="2" fill="#dbeafe" />
      </g>
      {/* Hand checking */}
      <path d="M32 38c8-3 15 0 19 4l4 5c2 2-1 6-4 5l-5-3-2 7c-2 4-8 4-11 0l-5-11c-1-3 1-6 4-7Z" fill="#fdba74" />
      <rect x="26" y="47" width="14" height="22" rx="5" fill="#93c5fd" opacity="0.65" />
    </svg>
  )
}

/* =====================================================================
 * PAGE
 * ===================================================================== */

export default function Home() {
  const { user, recruiter } = useStore()
  const isSeekerOrGuest = !user || !user.role || user.role === "seeker"
  const missingRecruiterFields = user?.role === "recruiter" && user.loginMethod === "google" && recruiter.companyProfileLoaded
    ? [
        !recruiter.company.name.trim() && "tên hiển thị tuyển dụng",
        !recruiter.company.address.trim() && "địa chỉ làm việc",
        !recruiter.company.hasContactMethod && "phương thức liên lạc",
      ].filter(Boolean)
    : []

  const [q, setQ] = useState("")
  const [provinceCode, setProvinceCode] = useState("")
  const [districtCode, setDistrictCode] = useState("")
  const [showSearchMap, setShowSearchMap] = useState(false)

  const [totalJobsCount, setTotalJobsCount] = useState(0)
  const [apiCategories, setApiCategories] = useState<CategoryDto[]>([])
  const [showAllCategories, setShowAllCategories] = useState(false)

  const [urgentJobs, setUrgentJobs] = useState<JobSummaryDto[]>([])
  const [featuredJobs, setFeaturedJobs] = useState<JobSummaryDto[]>([])
  const [newestJobs, setNewestJobs] = useState<JobSummaryDto[]>([])
  const [matchingJobs, setMatchingJobs] = useState<MatchingJobDto[]>([])
  const [loading, setLoading] = useState<Record<JobTab, boolean>>({ urgent: true, featured: true, newest: true, matching: false })
  const [activeTab, setActiveTab] = useState<JobTab>("urgent")
  const [jobTrackIndex, setJobTrackIndex] = useState(1)
  const [jobTransition, setJobTransition] = useState(true)
  const [isJobsPaused, setIsJobsPaused] = useState(false)

  const {
    previewState,
    previewDetail,
    previewLoading,
    closePreviewImmediately,
    scheduleClosePreview,
    keepPreviewOpen,
    handleCardHoverStart,
  } = useJobQuickPreview()

  const [testimonialIndex, setTestimonialIndex] = useState(0)

  const selectTab = useCallback(
    (nextTab: JobTab) => {
      closePreviewImmediately()
      setJobTransition(false)
      setJobTrackIndex(1)
      setActiveTab(nextTab)
    },
    [closePreviewImmediately],
  )

  const setTabLoading = useCallback((tab: JobTab, value: boolean) => {
    setLoading((prev) => ({ ...prev, [tab]: value }))
  }, [])

  useEffect(() => {
    let alive = true

    jobsApi
      .getJobs({ urgent: true, page: 1, pageSize: 100 })
      .then((res) => alive && setUrgentJobs(shuffleAndInterleaveJobs(res?.items ?? [])))
      .catch((err) => console.warn("Không thể tải tin tuyển gấp:", err))
      .finally(() => alive && setTabLoading("urgent", false))

    jobsApi
      .getFeaturedJobs(24)
      .then((data) => alive && setFeaturedJobs(Array.isArray(data) ? data : []))
      .catch((err) => console.warn("Không thể tải việc làm nổi bật:", err))
      .finally(() => alive && setTabLoading("featured", false))

    jobsApi
      .getJobs({ page: 1, pageSize: 24, sortBy: "createdAt", sortOrder: "desc" })
      .then((res) => {
        if (!alive) return
        setNewestJobs(res?.items ?? [])
        if (typeof res?.totalCount === "number") setTotalJobsCount(res.totalCount)
      })
      .catch((err) => console.warn("Không thể tải việc làm mới nhất:", err))
      .finally(() => alive && setTabLoading("newest", false))

    categoriesApi
      .getCategories()
      .then((data) => alive && Array.isArray(data) && data.length > 0 && setApiCategories(data))
      .catch((err) => console.warn("Không thể tải danh mục ngành nghề:", err))

    return () => {
      alive = false
    }
  }, [setTabLoading])

  const [matchingError, setMatchingError] = useState("")
  const [matchingRetryKey, setMatchingRetryKey] = useState(0)

  useEffect(() => {
    let alive = true
    if (!user || (user.role && user.role !== "seeker")) {
      setMatchingJobs([])
      setMatchingError("")
      return
    }
    setTabLoading("matching", true)
    setMatchingError("")
    jobsApi
      .getMatchingJobs(24)
      .then((data) => alive && Array.isArray(data) && setMatchingJobs(data))
      .catch((err) => {
        console.warn("Không thể tải việc làm phù hợp:", err)
        if (alive) {
          setMatchingJobs([])
          setMatchingError("Không thể tải danh sách việc làm phù hợp lúc này.")
        }
      })
      .finally(() => alive && setTabLoading("matching", false))
    return () => {
      alive = false
    }
  }, [user?.id, user?.role, matchingRetryKey, setTabLoading])

  // Nếu chưa có tin tuyển gấp thì tự chuyển sang tab có dữ liệu
  useEffect(() => {
    if (activeTab === "urgent" && !loading.urgent && urgentJobs.length === 0) {
      if (featuredJobs.length > 0) selectTab("featured")
      else if (newestJobs.length > 0) selectTab("newest")
    }
  }, [activeTab, loading.urgent, urgentJobs.length, featuredJobs.length, newestJobs.length, selectTab])

  useEffect(() => {
    const timer = setInterval(() => setTestimonialIndex((i) => (i + 1) % testimonials.length), 6500)
    return () => clearInterval(timer)
  }, [testimonialIndex])

  const displayCategories: CategoryDisplay[] = useMemo(() => {
    if (apiCategories.length === 0) return fallbackCategories
    const mapped: CategoryDisplay[] = apiCategories.map((c, index) => {
      const lower = c.name.toLowerCase()
      const found = visualPresets.find((p) => p.matches.some((m) => lower.includes(m)))
      const { matches: _m, ...preset } = found || visualPresets[index % visualPresets.length]
      return { id: c.id, name: c.name, queryKey: c.name, count: c.totalActiveJobs, ...preset }
    })
    for (const extra of fallbackCategories) {
      if (mapped.length >= 8) break
      if (!mapped.some((m) => m.photo === extra.photo || m.name.toLowerCase() === extra.name.toLowerCase())) mapped.push(extra)
    }
    return mapped
  }, [apiCategories])

  const visibleCategories = showAllCategories ? displayCategories : displayCategories.slice(0, 8)

  const matchingAsSummary: HomeStyleJobItem[] = useMemo(
    () =>
      matchingJobs.map((m) => ({
        id: m.jobId,
        title: m.title,
        companyName: m.companyName,
        companyAvatarUrl: m.companyAvatarUrl,
        categoryId: 0,
        categoryName: m.category || "Việc làm",
        address: m.address || "Hà Nội",
        latitude: 0,
        longitude: 0,
        salaryPerHour: m.salaryPerHour,
        salaryType: m.salaryType,
        salary: m.salary,
        salaryDisplay: m.salaryDisplay,
        urgent: Boolean(m.urgent),
        distanceKm: m.distanceKm,
        jobType: m.jobType,
        isRemote: Boolean(m.isRemote),
        deadline: m.deadline ?? null,
        nextStartTime: m.nextStartTime,
        nextEndTime: m.nextEndTime,
        availableShiftsCount: m.availableShiftsCount ?? 1,
        matchScore: m.matchScore,
        explanation: m.explanation ?? null,
        highlights: m.explanation?.highlights ?? [],
        isSaved: false,
        isCompanyVerified: Boolean(m.isCompanyVerified),
        verifiedEmployerType: m.verifiedEmployerType ?? null,
        verificationBadgeLabel: m.verificationBadgeLabel ?? null,
        createdAtUtc: new Date().toISOString(),
      }) as HomeStyleJobItem),
    [matchingJobs],
  )

  const tabs: Array<{ key: JobTab; label: string; icon?: IconName; href: string }> = [
    { key: "urgent", label: "Tuyển gấp", icon: "zap", href: "/jobs?urgent=1" },
    { key: "featured", label: "Nổi bật", icon: "flame", href: "/jobs" },
    { key: "newest", label: "Mới nhất", icon: "sparkles", href: "/jobs" },
    ...(user && user.role === "seeker"
      ? [{ key: "matching" as JobTab, label: "Phù hợp với bạn", icon: "trend" as IconName, href: "/jobs?tab=matching" }]
      : []),
  ]

  const jobsByTab: Record<JobTab, HomeStyleJobItem[]> = {
    urgent: urgentJobs,
    featured: featuredJobs,
    newest: newestJobs,
    matching: matchingAsSummary,
  }

  const isTabLoading = loading[activeTab]
  const tabJobs = jobsByTab[activeTab]
  const activeTabHref = tabs.find((t) => t.key === activeTab)?.href ?? "/jobs"

  const tabPages = useMemo(() => {
    const pages: HomeStyleJobItem[][] = []
    for (let i = 0; i < tabJobs.length; i += 6) {
      pages.push(tabJobs.slice(i, i + 6))
    }
    return pages
  }, [tabJobs])

  const tabSlides = useMemo(() => {
    if (tabPages.length <= 1) return tabPages
    return [tabPages[tabPages.length - 1], ...tabPages, tabPages[0]]
  }, [tabPages])

  const effectiveTrackIndex =
    tabPages.length <= 1
      ? 0
      : Math.min(Math.max(jobTrackIndex, 0), tabPages.length + 1)

  const activePage =
    tabPages.length <= 1
      ? 0
      : effectiveTrackIndex === 0
        ? tabPages.length - 1
        : effectiveTrackIndex >= tabPages.length + 1
          ? 0
          : effectiveTrackIndex - 1

  const goNextPage = useCallback(() => {
    if (tabPages.length <= 1) return
    closePreviewImmediately()
    setJobTransition(true)
    setJobTrackIndex((idx) => (idx >= tabPages.length + 1 ? tabPages.length + 1 : idx + 1))
  }, [tabPages.length, closePreviewImmediately])

  const goPrevPage = useCallback(() => {
    if (tabPages.length <= 1) return
    closePreviewImmediately()
    setJobTransition(true)
    setJobTrackIndex((idx) => (idx <= 0 ? 0 : idx - 1))
  }, [tabPages.length, closePreviewImmediately])

  const goToPage = useCallback(
    (pageIdx: number) => {
      if (tabPages.length <= 1 || pageIdx === activePage) return
      closePreviewImmediately()
      setJobTransition(true)
      if (pageIdx === 0 && activePage === tabPages.length - 1) {
        setJobTrackIndex(tabPages.length + 1)
      } else {
        setJobTrackIndex(pageIdx + 1)
      }
    },
    [tabPages.length, activePage, closePreviewImmediately],
  )

  useEffect(() => {
    if (jobTransition) return
    let raf2 = 0
    const raf1 = requestAnimationFrame(() => {
      raf2 = requestAnimationFrame(() => setJobTransition(true))
    })
    return () => {
      cancelAnimationFrame(raf1)
      cancelAnimationFrame(raf2)
    }
  }, [jobTransition])

  useEffect(() => {
    if (isTabLoading || isJobsPaused || previewState || tabPages.length <= 1) return
    const timer = setInterval(goNextPage, 6000)
    return () => clearInterval(timer)
  }, [isTabLoading, isJobsPaused, previewState, tabPages.length, goNextPage])

  const stats: Array<{ icon: IconName; value: string; label: string; tint: string }> = [
    { icon: "users", value: MARKETING_STATS.students, label: "Sinh viên tham gia", tint: "bg-[#efe8ff] text-[#7a55e6]" },
    { icon: "building", value: MARKETING_STATS.recruiters, label: "Nhà tuyển dụng uy tín", tint: "bg-[#e6f0ff] text-[#2f6bff]" },
    {
      icon: "briefcase",
      value: totalJobsCount > 0 ? `${totalJobsCount.toLocaleString("vi-VN")}+` : "3.000+",
      label: "Việc làm đang tuyển",
      tint: "bg-[#f3e8ff] text-[#9b4de0]",
    },
    { icon: "star", value: MARKETING_STATS.satisfaction, label: "Sinh viên hài lòng", tint: "bg-[#fff6d6] text-[#e0a800]" },
  ]

  const handleSearchSubmit = (finalKeyword: string) => {
    const p = new URLSearchParams()
    if (finalKeyword) p.set("q", finalKeyword)
    if (provinceCode) p.set("province", provinceCode)
    if (districtCode) p.set("district", districtCode)
    navigate(`/jobs${p.toString() ? `?${p}` : ""}`)
  }

  const scrollToSteps = () => {
    document.getElementById("home-steps")?.scrollIntoView({ behavior: "smooth", block: "start" })
  }

  const t = testimonials[testimonialIndex]

  return (
    <div className="overflow-x-clip bg-white">
      {missingRecruiterFields.length > 0 && (
        <aside aria-label="Hồ sơ nhà tuyển dụng" className="mx-auto max-w-6xl px-5 py-4">
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-brand/20 bg-sky px-4 py-3 sm:px-5">
            <div role="status">
              <h2 className="font-semibold text-navy">Hồ sơ nhà tuyển dụng chưa đầy đủ</h2>
              <p className="mt-0.5 text-sm text-ink-soft">Bổ sung {missingRecruiterFields.join(", ")}.</p>
            </div>
            <a href="/r/company" className={linkBtn("primary")}>Cập nhật hồ sơ</a>
          </div>
        </aside>
      )}
      {/* ================= HERO ================= */}
      <section className="relative">
        <div className="relative overflow-hidden rounded-b-[36px] border-b border-[#dde7fb] bg-gradient-to-br from-[#e7efff] via-[#f2f6ff] to-[#e1ecff] sm:rounded-b-[44px]">
          {/* Soft ambient glows */}
          <div className="pointer-events-none absolute -left-24 -top-24 size-96 rounded-full bg-[#d3e2ff]/65 blur-3xl" />
          <div className="pointer-events-none absolute -bottom-24 left-1/4 size-80 rounded-full bg-white/75 blur-3xl" />
          <div className="pointer-events-none absolute right-0 top-0 h-full w-1/2 bg-gradient-to-l from-[#dce9ff]/50 to-transparent" />

          {/* Desktop/Tablet Banner Artwork (full-bleed edge-to-edge) */}
          <div className="pointer-events-none absolute inset-0 hidden w-full md:block">
            <img
              src="/images/home/hero-students.jpg?v=2"
              alt="Hai sinh viên mỉm cười trong khuôn viên trường đại học"
              className="absolute inset-y-0 right-0 h-full w-[84%] object-cover object-[82%_20%] lg:w-[76%] xl:w-[74%] 2xl:w-[70%]"
              style={{
                maskImage: "linear-gradient(to right, transparent 0%, rgba(0,0,0,0.72) 16%, #000 32%)",
                WebkitMaskImage: "linear-gradient(to right, transparent 0%, rgba(0,0,0,0.72) 16%, #000 32%)",
              }}
              onError={(e) => ((e.currentTarget as HTMLImageElement).style.display = "none")}
            />
            {/* Light readability gradient only under the left text column */}
            <div className="absolute inset-y-0 left-0 w-[44%] bg-gradient-to-r from-[#e7efff] via-[#eef4ff]/65 to-transparent" />
          </div>

          <div className="relative mx-auto max-w-6xl px-5 pb-20 pt-10 sm:pt-12 lg:pb-24 lg:pt-14">
            <div className="max-w-lg xl:max-w-xl">
              <span className="inline-flex items-center gap-2 rounded-full border border-brand/15 bg-white/90 px-3.5 py-1.5 text-xs font-bold text-navy shadow-[0_6px_18px_-8px_rgba(29,78,216,0.3)] backdrop-blur-md">
                <span className="grid size-5 place-items-center rounded-full bg-brand/10 text-brand">
                  <Icon name="cap" className="size-3.5" />
                </span>
                Nền tảng việc làm sinh viên
              </span>

              <h1 className="relative mt-5 font-display text-[2.35rem] font-extrabold leading-[1.12] tracking-tight text-navy sm:text-5xl lg:text-[3.35rem]">
                Tìm việc part-time
                <br />
                phù hợp với{" "}
                <span className="relative inline-block bg-gradient-to-r from-[#1d4ed8] to-[#2563eb] bg-clip-text text-transparent">
                  sinh viên
                  <svg viewBox="0 0 200 14" className="absolute -bottom-2 left-0 h-3 w-full" preserveAspectRatio="none" aria-hidden="true">
                    <path d="M3 10C50 3 140 1 197 7" fill="none" stroke="#ffd426" strokeWidth="5" strokeLinecap="round" />
                  </svg>
                  <svg viewBox="0 0 30 30" className="absolute -right-7 -top-4 size-6" aria-hidden="true">
                    <path d="M6 22 12 12M15 24l3-14M22 26l6-9" stroke="#ffc400" strokeWidth="3" strokeLinecap="round" />
                  </svg>
                </span>
              </h1>

              <p className="mt-6 max-w-md text-[15px] leading-relaxed text-[#3e4d78] sm:text-base">
                Kết nối sinh viên với nhà tuyển dụng uy tín, việc làm linh hoạt, gần trường và phù hợp lịch học.
              </p>

              <div className="mt-7 flex flex-wrap items-center gap-3">
                <a
                  href="/jobs"
                  className="inline-flex items-center gap-2 rounded-full bg-gradient-to-r from-[#1d4ed8] to-[#2563eb] px-6 py-3 text-sm font-semibold text-white shadow-[0_14px_28px_-10px_rgba(29,78,216,0.65)] transition-all hover:-translate-y-0.5 hover:from-[#1741b8] hover:to-[#1d4ed8]"
                >
                  <Icon name="search" className="size-4" /> Tìm việc ngay <Icon name="arrow-right" className="size-4" />
                </a>
                <button
                  type="button"
                  onClick={scrollToSteps}
                  className="inline-flex items-center gap-2 rounded-full border border-[#d9e4f8] bg-white/95 px-5 py-2.5 text-sm font-semibold text-navy shadow-[0_10px_22px_-14px_rgba(15,23,42,0.3)] backdrop-blur-sm transition-all hover:-translate-y-0.5 hover:border-brand/40 hover:text-brand"
                >
                  <span className="grid size-6 place-items-center rounded-full bg-[#eaf1ff] text-brand">
                    <Icon name="play" className="size-3.5" strokeWidth={1.8} />
                  </span>
                  Xem cách hoạt động
                </button>
              </div>
            </div>

            {/* Mobile banner preview */}
            <div className="mt-7 overflow-hidden rounded-2xl border border-white/80 bg-white/50 shadow-sm md:hidden">
              <img
                src="/images/home/hero-students.jpg?v=2"
                alt="Hai sinh viên mỉm cười trong khuôn viên trường đại học"
                className="h-44 w-full object-cover object-[78%_20%]"
                onError={(e) => ((e.currentTarget as HTMLImageElement).parentElement!.style.display = "none")}
              />
            </div>
          </div>
        </div>

        {/* SEARCH BAR (nổi lên trên mép hero) */}
        <div className="relative z-30 mx-auto -mt-9 max-w-4xl px-5">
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
            placeholder="Nhập tên công việc, công ty…"
            submitLabel="Tìm kiếm"
            inputId="home-job-search"
          />
          <div className="mt-3 flex justify-center">
            <button
              type="button"
              aria-haspopup="dialog"
              onClick={() => setShowSearchMap(true)}
              className="inline-flex min-h-10 items-center gap-2 rounded-full border border-[#cbd9f1] bg-white px-4 py-2 text-sm font-semibold text-[#1847c6] shadow-sm transition-colors hover:bg-[#edf3ff] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#1847c6]"
            >
              <span aria-hidden="true"><Icon name="pin" className="size-4" /></span>
              Xem bản đồ
            </button>
          </div>
        </div>
        {showSearchMap && (
          <JobSearchMapDialog
            initialKeyword={q}
            initialProvinceCode={provinceCode}
            initialDistrictCode={districtCode}
            categories={apiCategories}
            onDismiss={() => setShowSearchMap(false)}
          />
        )}
      </section>

      {/* ================= STATS ================= */}
      <section className="mx-auto mt-8 max-w-6xl px-5">
        <ul className="grid grid-cols-2 gap-y-5 rounded-[22px] border border-[#e3e9f6] bg-gradient-to-r from-[#f7f8ff] via-white to-[#f4f8ff] px-4 py-5 shadow-[0_10px_30px_-24px_rgba(29,78,216,0.35)] lg:grid-cols-4 lg:divide-x lg:divide-[#e3e9f6]">
          {stats.map((s) => (
            <li key={s.label} className="flex items-center justify-center gap-3.5 px-3">
              <span className={`grid size-12 shrink-0 place-items-center rounded-full ${s.tint}`}>
                <Icon name={s.icon} className="size-6" />
              </span>
              <div className="min-w-0">
                <p className="font-display text-xl font-extrabold leading-tight text-navy">{s.value}</p>
                <p className="truncate text-[13px] text-ink-soft">{s.label}</p>
              </div>
            </li>
          ))}
        </ul>
      </section>

      {/* ================= FEATURED JOBS ================= */}
      <section className="mx-auto max-w-6xl px-5 pt-14">
        <div className="mb-5 flex flex-wrap items-center justify-between gap-4">
          <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
            <div className="flex items-center gap-3">
              <span className="h-7 w-1.5 shrink-0 rounded-full bg-brand" aria-hidden="true" />
              <h2 className="font-display text-2xl font-extrabold tracking-tight text-navy sm:text-[1.7rem]">Việc làm nổi bật hôm nay</h2>
            </div>
            <div role="tablist" aria-label="Lọc việc làm" className="flex flex-wrap gap-2">
              {tabs.map((tab) => {
                const active = tab.key === activeTab
                return (
                  <button
                    key={tab.key}
                    role="tab"
                    type="button"
                    aria-selected={active}
                    onClick={() => selectTab(tab.key)}
                    className={`inline-flex items-center gap-1.5 rounded-full px-4 py-2 text-[13px] font-semibold transition-colors duration-100 ${
                      active
                        ? "bg-brand text-white shadow-[0_8px_18px_-8px_rgba(29,78,216,0.6)]"
                        : "border border-[#e3e9f6] bg-white text-navy hover:border-brand/40 hover:text-brand"
                    }`}
                  >
                    {tab.icon && active && <Icon name={tab.icon} className="size-3.5" filled={tab.icon === "zap"} strokeWidth={tab.icon === "zap" ? 0 : 2} />}
                    {tab.label}
                  </button>
                )
              })}
            </div>
          </div>
          <a href={activeTabHref} className="inline-flex items-center gap-1.5 text-sm font-bold text-brand hover:underline">
            Xem tất cả việc làm <Icon name="arrow-right" className="size-4" />
          </a>
        </div>

        {activeTab === "matching" &&
          !isTabLoading &&
          (() => {
            const missingLoc = matchingJobs.some((m) => m.explanation?.isSeekerLocationMissing)
            const missingSched = matchingJobs.some((m) => m.explanation?.isSeekerScheduleMissing)
            if (!missingLoc && !missingSched) return null
            const title =
              missingLoc && missingSched
                ? "📍 Bạn chưa thiết lập vị trí nơi ở và lịch mong muốn nhận việc"
                : missingLoc
                  ? "📍 Bạn chưa thiết lập địa chỉ & tọa độ nơi ở"
                  : "⏰ Bạn chưa thiết lập lịch mong muốn nhận việc"
            const desc =
              missingLoc && missingSched
                ? "Hệ thống đang tạm bỏ qua tiêu chí khoảng cách và lịch nhận việc để không chấm lệch điểm. Hoàn thiện cả hai để gợi ý sát nhu cầu hơn."
                : missingLoc
                  ? "Hệ thống đang tạm bỏ qua tiêu chí khoảng cách để không loại nhầm việc làm quanh bạn. Hãy cập nhật vị trí để chấm điểm khoảng cách chính xác hơn."
                  : "Hệ thống đang tạm bỏ qua tiêu chí lịch nhận việc để không bơm điểm ảo. Hãy chọn khung giờ mong muốn nhận việc để gợi ý ca làm khớp nhất."
            return (
              <div
                role="status"
                className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-amber-200 bg-amber-50/90 px-4 py-3 text-sm text-amber-950"
              >
                <div className="min-w-0 flex-1">
                  <p className="font-semibold text-amber-950">{title}</p>
                  <p className="mt-0.5 text-xs leading-relaxed text-amber-900/90">{desc}</p>
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  {missingLoc && (
                    <a
                      href="/account"
                      className="shrink-0 rounded-full bg-amber-600 px-4 py-1.5 text-xs font-bold text-white hover:bg-amber-700 transition"
                    >
                      Cập nhật vị trí ↗
                    </a>
                  )}
                  {missingSched && (
                    <a
                      href="/schedule"
                      className="shrink-0 rounded-full border border-amber-400 bg-white px-4 py-1.5 text-xs font-bold text-amber-900 hover:bg-amber-100 transition"
                    >
                      Cập nhật lịch nhận việc ↗
                    </a>
                  )}
                </div>
              </div>
            )
          })()}

        {isTabLoading ? (
          <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
            {[1, 2, 3].map((i) => (
              <div key={i} className="h-[150px] animate-pulse rounded-[20px] border border-[#e3e9f6] bg-[#f6f8fd]" />
            ))}
          </div>
        ) : activeTab === "matching" && matchingError ? (
          <div className="rounded-[20px] border border-rose-200 bg-rose-50/70 p-8 text-center">
            <p className="font-display text-lg font-bold text-rose-800">{matchingError}</p>
            <p className="mt-1 text-sm text-rose-700/80">Vui lòng kiểm tra kết nối mạng và thử tải lại.</p>
            <button
              type="button"
              onClick={() => setMatchingRetryKey((k) => k + 1)}
              className="mt-4 rounded-full bg-brand px-5 py-2.5 text-xs font-bold text-white hover:bg-[#1741b8] cursor-pointer"
            >
              Thử lại
            </button>
          </div>
        ) : tabJobs.length === 0 ? (
          <div className="rounded-[20px] border border-dashed border-brand/30 bg-[#f8faff] p-8 text-center">
            {activeTab === "matching" ? (
              <>
                <p className="font-display text-lg font-bold text-navy">Chưa có ca làm khớp với tiêu chí của bạn</p>
                <p className="mt-1 text-sm text-ink-soft">Mở thêm khung giờ mong muốn nhận việc hoặc tăng bán kính di chuyển để nhận nhiều gợi ý hơn.</p>
                <div className="mt-4 flex flex-wrap justify-center gap-2">
                  <a href="/schedule" className="rounded-full bg-brand px-5 py-2.5 text-xs font-bold text-white hover:bg-[#1741b8]">Cập nhật lịch nhận việc</a>
                  <a href="/preferences" className="rounded-full border border-brand/40 bg-white px-5 py-2.5 text-xs font-bold text-brand hover:bg-sky">Chỉnh tiêu chí</a>
                </div>
              </>
            ) : (
              <p className="text-ink-soft">Hiện chưa có việc làm trong mục này. Hãy thử mục khác nhé!</p>
            )}
          </div>
        ) : (
          <div
            onMouseEnter={() => setIsJobsPaused(true)}
            onMouseLeave={() => setIsJobsPaused(false)}
          >
            <div className="overflow-hidden py-2 -my-2">
              <div
                onTransitionEnd={(e) => {
                  if (e.target !== e.currentTarget || tabPages.length <= 1) return
                  if (effectiveTrackIndex >= tabPages.length + 1) {
                    setJobTransition(false)
                    setJobTrackIndex(1)
                  } else if (effectiveTrackIndex <= 0) {
                    setJobTransition(false)
                    setJobTrackIndex(tabPages.length)
                  }
                }}
                className={`flex items-start ${jobTransition ? "transition-transform duration-700 ease-out" : ""}`}
                style={{ transform: `translateX(-${effectiveTrackIndex * 100}%)` }}
              >
                {tabSlides.map((pageJobs, slideIdx) => {
                  const isClone = tabPages.length > 1 && (slideIdx === 0 || slideIdx === tabSlides.length - 1)
                  return (
                    <div
                      key={`${activeTab}-slide-${slideIdx}`}
                      aria-hidden={isClone || undefined}
                      {...(isClone ? { inert: true } : {})}
                      className={`w-full shrink-0 px-0.5 ${isClone ? "pointer-events-none select-none" : ""}`}
                    >
                      <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
                        {pageJobs.map((job) => (
                          <HomeStyleJobCard
                            key={`${activeTab}-${slideIdx}-${job.id}`}
                            job={job}
                            onHoverStart={isClone ? undefined : handleCardHoverStart}
                            onHoverEnd={isClone ? undefined : scheduleClosePreview}
                            isPreviewActive={!isClone && previewState?.job.id === job.id}
                          />
                        ))}
                      </div>
                    </div>
                  )
                })}
              </div>
            </div>

            {tabPages.length > 0 && (
              <nav aria-label="Phân trang việc làm" className="mt-6 flex items-center justify-center gap-2">
                <button
                  type="button"
                  aria-label="Trang trước"
                  disabled={tabPages.length <= 1}
                  onClick={goPrevPage}
                  className="grid size-9 place-items-center rounded-full border border-[#e3e9f6] bg-white text-navy transition hover:border-brand/40 hover:text-brand disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <Icon name="chevron-left" className="size-4" />
                </button>

                {tabPages.map((_, pageIdx) => {
                  const isCurrent = pageIdx === activePage
                  return (
                    <button
                      key={`${activeTab}-dot-${pageIdx}`}
                      type="button"
                      aria-label={`Trang ${pageIdx + 1}`}
                      aria-current={isCurrent ? "page" : undefined}
                      onClick={() => goToPage(pageIdx)}
                      className={`grid size-9 place-items-center rounded-full font-display text-sm font-bold transition-all ${
                        isCurrent
                          ? "bg-brand text-white shadow-[0_8px_18px_-8px_rgba(29,78,216,0.6)]"
                          : "border border-[#e3e9f6] bg-white text-navy hover:border-brand/40 hover:text-brand"
                      }`}
                    >
                      {pageIdx + 1}
                    </button>
                  )
                })}

                <button
                  type="button"
                  aria-label="Trang sau"
                  disabled={tabPages.length <= 1}
                  onClick={goNextPage}
                  className="grid size-9 place-items-center rounded-full border border-[#e3e9f6] bg-white text-navy transition hover:border-brand/40 hover:text-brand disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <Icon name="chevron-right" className="size-4" />
                </button>
              </nav>
            )}
          </div>
        )}

        {previewState && (
          <JobQuickPreviewPopover
            job={previewState.job}
            detail={previewDetail}
            loading={previewLoading}
            position={previewState.position}
            onMouseEnter={keepPreviewOpen}
            onMouseLeave={scheduleClosePreview}
          />
        )}

        {isSeekerOrGuest && !user && (
          <div className="mt-4 flex flex-col items-start justify-between gap-3 rounded-2xl border border-brand/15 bg-gradient-to-r from-[#eef4ff] to-[#f6f2ff] px-5 py-4 sm:flex-row sm:items-center">
            <p className="flex items-center gap-2 text-sm font-medium text-navy">
              <Icon name="sparkles" className="size-4 text-brand" filled strokeWidth={0} />
              Đăng nhập để nhận gợi ý việc làm khớp lịch học, khoảng cách và mức lương mong muốn.
            </p>
            <a href="/login" className="shrink-0 rounded-full bg-brand px-5 py-2 text-xs font-bold text-white hover:bg-[#1741b8]">
              Đăng nhập ngay
            </a>
          </div>
        )}
      </section>

      {/* ================= CATEGORIES ================= */}
      <section className="mx-auto max-w-6xl px-5 pt-14">
        <SectionTitle
          subtitle="Chọn loại việc hợp kỹ năng, sở thích và thời khóa biểu của bạn."
          action={
            <a
              href="/jobs"
              className="inline-flex items-center gap-1.5 rounded-full border border-[#dfe5f3] bg-white px-4 py-2 text-xs font-bold text-brand shadow-[0_2px_8px_-4px_rgba(15,23,42,0.12)] transition-colors hover:border-brand/40 hover:bg-[#eef4ff] sm:text-sm"
            >
              Xem tất cả việc làm <Icon name="arrow-right" className="size-4" />
            </a>
          }
        >
          Khám phá theo ngành nghề
        </SectionTitle>

        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {visibleCategories.map((c) => (
            <li key={c.id ?? c.name}>
              <a
                href={`/jobs?cat=${encodeURIComponent(c.queryKey)}`}
                className={`group relative block h-40 overflow-hidden rounded-[20px] ${c.bg} transition-all duration-300 hover:-translate-y-1 hover:shadow-[0_18px_36px_-22px_rgba(15,23,42,0.35)]`}
              >
                <img
                  src={c.photo}
                  alt={c.alt}
                  loading="lazy"
                  decoding="async"
                  className="pointer-events-none absolute bottom-0 right-0 h-[92%] w-[50%] object-contain object-bottom transition-transform duration-500 group-hover:scale-105"
                />
                <div className="relative flex h-full w-[60%] flex-col justify-between p-4">
                  <div>
                    <div className="flex items-start gap-2.5">
                      <span className={`grid size-9 shrink-0 place-items-center rounded-xl bg-white shadow-sm ${c.chip}`}>
                        <Icon name={c.icon} className="size-[18px]" />
                      </span>
                      <h3 className={`line-clamp-2 pt-0.5 font-display text-[14.5px] font-bold leading-snug ${c.fg}`}>{c.name}</h3>
                    </div>
                    <p className="mt-1.5 pl-[46px] text-xs font-medium text-navy/60">
                      {c.count > 0 ? `${c.count} việc làm` : "Đang mở tuyển"}
                    </p>
                  </div>
                  <span className="grid size-8 place-items-center rounded-full bg-white text-navy shadow-sm transition-transform group-hover:translate-x-1">
                    <Icon name="arrow-right" className="size-4" />
                  </span>
                </div>
              </a>
            </li>
          ))}
        </ul>

        {displayCategories.length > 8 && (
          <div className="mt-6 text-center">
            <button
              type="button"
              onClick={() => setShowAllCategories((v) => !v)}
              className="inline-flex items-center gap-2 rounded-full border border-rule bg-white px-6 py-2.5 text-sm font-semibold text-navy transition-all hover:border-brand hover:text-brand"
            >
              {showAllCategories ? "Thu gọn danh mục ↑" : `+ Xem thêm ${displayCategories.length - 8} ngành nghề khác ↓`}
            </button>
          </div>
        )}
      </section>

      {/* ================= 3 STEPS ================= */}
      <section id="home-steps" className="mx-auto max-w-6xl scroll-mt-24 px-5 pt-14">
        <div className="mb-5">
          <div className="flex items-center gap-3">
            <span className="h-7 w-1.5 shrink-0 rounded-full bg-brand" aria-hidden="true" />
            <h2 className="font-display text-2xl font-extrabold tracking-tight text-navy sm:text-[1.7rem]">
              Bắt đầu chỉ với <span className="text-brand">3 bước</span>
            </h2>
          </div>
          <p className="mt-1.5 pl-[18px] text-sm text-ink-soft">Tìm việc và ứng tuyển dễ dàng trên CampusJob</p>
        </div>

        <div className="rounded-[28px] border border-[#e3ebfb] bg-gradient-to-br from-[#eef4ff] via-[#f4f8ff] to-[#ebf2ff] p-6 shadow-[0_18px_45px_-34px_rgba(29,78,216,0.35)] sm:p-8 lg:px-9 lg:py-8">
          <div className="grid items-center gap-7 lg:grid-cols-[235px_1fr]">
            <div>
              <div className="relative inline-block font-display text-[1.65rem] font-extrabold leading-[1.3] tracking-tight text-navy sm:text-[1.8rem]">
                <svg
                  viewBox="0 0 28 28"
                  className="pointer-events-none absolute -right-7 -top-3 size-6 text-[#f59e0b]"
                  aria-hidden="true"
                >
                  <path d="M5 14L12 3M11 18l11-6M14 23l11-1" stroke="currentColor" strokeWidth="3" strokeLinecap="round" />
                </svg>
                Bắt đầu chỉ với
                <br />
                <span className="relative mt-1 inline-block px-3.5 py-0.5 text-white">
                  <span
                    aria-hidden="true"
                    className="absolute inset-0 -rotate-1 rounded-[12px] bg-gradient-to-r from-[#2563eb] via-[#1d4ed8] to-[#3b82f6] shadow-[0_10px_20px_-10px_rgba(29,78,216,0.75)]"
                  />
                  <span className="relative">3 bước</span>
                </span>
              </div>
              <p className="mt-3.5 text-[13.5px] leading-relaxed text-ink-soft">
                Tạo hồ sơ, tìm việc phù hợp và ứng tuyển nhanh chóng.
              </p>
            </div>

            <ol className="grid items-stretch gap-3 md:grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)_auto_minmax(0,1fr)]">
              {([
                {
                  step: 1 as const,
                  title: "Tạo hồ sơ",
                  desc: "Cập nhật thông tin, kỹ năng và lịch rảnh của bạn.",
                },
                {
                  step: 2 as const,
                  title: "Tìm việc phù hợp",
                  desc: "Lọc theo ngành nghề, thời gian và khu vực mong muốn.",
                },
                {
                  step: 3 as const,
                  title: "Ứng tuyển & làm việc",
                  desc: "Gửi hồ sơ, trao đổi nhanh và bắt đầu công việc ngay.",
                },
              ]).flatMap((item, i, arr) => {
                const card = (
                  <li
                    key={item.title}
                    className="relative flex flex-col items-center rounded-[22px] border border-[#e7eefb] bg-white px-4 pb-6 pt-5 text-center shadow-[0_14px_32px_-24px_rgba(29,78,216,0.35)] transition-all duration-200 hover:-translate-y-0.5 hover:shadow-[0_18px_36px_-22px_rgba(29,78,216,0.45)]"
                  >
                    <span className="absolute left-4 top-4 grid size-8 place-items-center rounded-full bg-gradient-to-br from-[#2f6bff] to-brand font-display text-sm font-bold text-white shadow-[0_8px_16px_-6px_rgba(29,78,216,0.65)]">
                      {i + 1}
                    </span>
                    <div className="mb-3 flex h-[92px] items-center justify-center">
                      <StepIllustration step={item.step} />
                    </div>
                    <h3 className="font-display text-[15.5px] font-bold text-navy">{item.title}</h3>
                    <p className="mt-1.5 text-[12.5px] leading-relaxed text-ink-soft">{item.desc}</p>
                  </li>
                )
                if (i === arr.length - 1) return [card]
                return [
                  card,
                  <li key={`arrow-${i}`} aria-hidden="true" className="hidden items-center justify-center text-brand md:flex">
                    <Icon name="arrow-right" className="size-5" strokeWidth={2.2} />
                  </li>,
                ]
              })}
            </ol>
          </div>
        </div>
      </section>

      {/* ================= WHY CAMPUSJOB ================= */}
      <section className="mx-auto max-w-6xl px-5 pt-14">
        <div className="mb-5">
          <div className="flex items-center gap-3">
            <span
              className="h-7 w-1.5 shrink-0 rounded-full bg-gradient-to-b from-[#2f6bff] to-brand"
              aria-hidden="true"
            />
            <h2 className="font-display text-2xl font-extrabold tracking-tight text-navy sm:text-[1.75rem]">
              Vì sao nên chọn{" "}
              <span className="relative inline-block text-[#1a68ff]">
                CampusJob?
                {/* Curved underline */}
                <svg
                  viewBox="0 0 180 14"
                  fill="none"
                  aria-hidden="true"
                  className="pointer-events-none absolute -bottom-2 left-0 h-3 w-full text-[#60a5fa]"
                >
                  <path
                    d="M4 10C55 3 125 2 176 7"
                    stroke="currentColor"
                    strokeWidth="3"
                    strokeLinecap="round"
                  />
                </svg>
                {/* Celebratory top-right rays */}
                <svg
                  viewBox="0 0 28 28"
                  fill="none"
                  aria-hidden="true"
                  className="pointer-events-none absolute -right-6 -top-3.5 size-5 text-[#60a5fa]"
                >
                  <path
                    d="M6 12L10 3M13 15l9-5M15 21l9 1"
                    stroke="currentColor"
                    strokeWidth="2.8"
                    strokeLinecap="round"
                  />
                </svg>
              </span>
            </h2>
          </div>
          <p className="mt-2 pl-[18px] text-sm text-ink-soft">Lý do hàng nghìn sinh viên tin tưởng đồng hành cùng CampusJob</p>
        </div>

        <div className="relative overflow-hidden rounded-[28px] border border-[#e3ebfb] bg-gradient-to-br from-[#f2f7ff] via-[#f7faff] to-[#edf4ff] p-6 shadow-[0_18px_45px_-34px_rgba(29,78,216,0.35)] sm:p-8 lg:px-8 lg:py-7">
          {/* Soft diagonal top-right pastel sweep (matches reference composition behind mascot) */}
          <div
            aria-hidden="true"
            className="pointer-events-none absolute inset-y-0 right-0 hidden w-[44%] bg-gradient-to-bl from-[#dbe9ff]/85 via-[#e7f0ff]/45 to-transparent lg:block"
            style={{ clipPath: "polygon(34% 0, 100% 0, 100% 100%, 0% 100%)" }}
          />
          {/* Subtle smooth bottom-left layered waves */}
          <svg
            viewBox="0 0 640 90"
            preserveAspectRatio="none"
            aria-hidden="true"
            className="pointer-events-none absolute bottom-0 left-0 h-14 w-[58%] text-[#dce9ff]/80"
          >
            <path d="M0 16C110 8 220 56 360 72C470 84 560 88 640 90H0Z" fill="currentColor" />
            <path d="M0 44C95 36 190 70 320 82C410 89 500 90 560 90H0Z" fill="#cfe0ff" opacity="0.55" />
          </svg>
          {/* Dashed paper plane trail */}
          <svg
            viewBox="0 0 130 56"
            fill="none"
            aria-hidden="true"
            className="pointer-events-none absolute right-[236px] top-3 hidden h-9 w-26 text-[#60a5fa] lg:block"
          >
            <path
              d="M6 50C24 22 48 52 72 34C90 20 92 14 104 12"
              stroke="currentColor"
              strokeWidth="1.6"
              strokeDasharray="4 4"
              strokeLinecap="round"
            />
            <path
              d="M98 11L124 4L112 22L107 15L98 11Z"
              fill="#93c5fd"
              stroke="#3b82f6"
              strokeWidth="1.3"
              strokeLinejoin="round"
            />
            <path d="M107 15L124 4L109 18" stroke="#2563eb" strokeWidth="1.2" />
          </svg>
          {/* Bottom-right dot matrix */}
          <div
            aria-hidden="true"
            className="pointer-events-none absolute bottom-2.5 right-5 hidden grid-cols-6 gap-1.5 opacity-45 lg:grid"
          >
            {Array.from({ length: 18 }).map((_, idx) => (
              <span key={idx} className="size-1 rounded-full bg-[#60a5fa]" />
            ))}
          </div>

          <div className="relative grid items-center gap-6 lg:grid-cols-[1fr_232px]">
            <div>
              {/* 4 White Elevated Cards */}
              <ul className="grid items-stretch gap-3.5 sm:grid-cols-2 lg:grid-cols-4">
                {([
                  {
                    icon: "shield",
                    title: "An toàn & Uy tín",
                    desc: "Nhà tuyển dụng được xác thực.",
                    tint: "bg-[#dcf7e3] text-[#17a34a]",
                    wave: "#dcf7e3",
                  },
                  {
                    icon: "calendar",
                    title: "Linh hoạt",
                    desc: "Dễ sắp xếp theo lịch học.",
                    tint: "bg-[#e3eeff] text-[#2563eb]",
                    wave: "#dbeafe",
                  },
                  {
                    icon: "award",
                    title: "Đa dạng cơ hội",
                    desc: "Nhiều ngành nghề, mức lương phù hợp.",
                    tint: "bg-[#fff4cc] text-[#eab308]",
                    wave: "#fef3c7",
                  },
                  {
                    icon: "users",
                    title: "Hỗ trợ nhanh",
                    desc: "Đội ngũ luôn đồng hành cùng sinh viên.",
                    tint: "bg-[#efe6ff] text-[#8b5cf6]",
                    wave: "#ede9fe",
                  },
                ] as Array<{ icon: IconName; title: string; desc: string; tint: string; wave: string }>).map((f) => (
                  <li
                    key={f.title}
                    className="relative flex h-full flex-col overflow-hidden rounded-[20px] border border-white bg-white px-5 pb-6 pt-5 shadow-[0_14px_30px_-22px_rgba(29,78,216,0.3)] transition-all duration-200 hover:-translate-y-0.5 hover:shadow-[0_18px_36px_-22px_rgba(29,78,216,0.42)]"
                  >
                    {/* Bottom-right pastel accent wave */}
                    <svg
                      viewBox="0 0 110 46"
                      fill="none"
                      aria-hidden="true"
                      className="pointer-events-none absolute bottom-0 right-0 h-10 w-24"
                    >
                      <path
                        d="M12 46C34 38 48 16 74 14C90 12 100 18 110 8V46H12Z"
                        fill={f.wave}
                        opacity="0.85"
                      />
                    </svg>

                    <span className={`relative grid size-12 shrink-0 place-items-center rounded-full ${f.tint}`}>
                      <Icon name={f.icon} className="size-6" strokeWidth={1.9} />
                    </span>
                    <h3 className="relative mt-3.5 font-display text-[15px] font-bold text-navy">{f.title}</h3>
                    <p className="relative mt-1.5 text-[13px] leading-relaxed text-ink-soft">{f.desc}</p>
                  </li>
                ))}
              </ul>
            </div>

            {/* Right Student Mascot + Speech Bubble + Books/Leaves */}
            <div className="relative mx-auto hidden h-[222px] w-[232px] items-end justify-center lg:flex">
              {/* Soft blue organic backdrop */}
              <div
                aria-hidden="true"
                className="pointer-events-none absolute bottom-3.5 left-5 size-44 rounded-[46%_54%_42%_58%/55%_44%_56%_45%] bg-[#d9e7ff]/75"
              />
              {/* Soft ground shadow */}
              <div
                aria-hidden="true"
                className="pointer-events-none absolute bottom-1.5 left-8 right-7 h-3.5 rounded-full bg-[#c5dafc]/70 blur-[2px]"
              />

              {/* CampusJob floating badge */}
              <div className="pointer-events-none absolute right-1 top-0 z-20 flex items-start gap-0.5">
                <div className="relative -rotate-6 rounded-full bg-gradient-to-r from-[#1a68ff] to-[#2563eb] px-3.5 py-1 font-display text-[12px] font-bold text-white shadow-[0_8px_18px_-6px_rgba(26,104,255,0.65)]">
                  CampusJob
                  <span
                    aria-hidden="true"
                    className="absolute -bottom-1 left-3.5 size-2.5 rotate-45 bg-[#1d5cf4]"
                  />
                </div>
                <svg viewBox="0 0 18 18" fill="none" aria-hidden="true" className="-mt-1.5 size-4 text-[#2563eb]">
                  <path d="M4 7L6 2M9 10l5-3M10 14l5 1" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
                </svg>
              </div>

              {/* Left green sprout leaf accent */}
              <svg
                viewBox="0 0 36 52"
                fill="none"
                aria-hidden="true"
                className="pointer-events-none absolute bottom-5 left-2.5 z-0 h-11 w-8"
              >
                <path d="M22 48C20 34 15 22 6 12" stroke="#16a34a" strokeWidth="1.8" strokeLinecap="round" />
                <path d="M18 32C10 30 6 24 8 18C14 19 18 25 18 32Z" fill="#86efac" />
                <path d="M13 21C7 17 5 11 9 6C14 9 16 15 13 21Z" fill="#4ade80" />
              </svg>

              {/* Stacked books accent on right */}
              <svg
                viewBox="0 0 56 42"
                fill="none"
                aria-hidden="true"
                className="pointer-events-none absolute bottom-4 right-0 z-20 h-9 w-12"
              >
                <rect x="6" y="24" width="44" height="12" rx="3" fill="#2563eb" />
                <rect x="10" y="27" width="36" height="6" rx="1.5" fill="#e0edff" />
                <rect x="10" y="12" width="38" height="11" rx="3" fill="#3b82f6" />
                <rect x="14" y="15" width="30" height="5" rx="1.5" fill="#f8fafc" />
                <path d="M36 12C38 7 43 4 47 4C46 9 41 12 36 12Z" fill="#4ade80" />
              </svg>

              <img
                src="/images/home/student-mascot.png?v=1"
                alt="Sinh viên vui vẻ vẫy tay bên laptop"
                loading="lazy"
                className="relative z-10 h-[214px] w-auto object-contain select-none"
              />
            </div>
          </div>
        </div>
      </section>

      {/* ================= TESTIMONIALS ================= */}
      <section className="mx-auto max-w-6xl px-5 pt-10">
        <div className="relative overflow-hidden rounded-[24px] bg-gradient-to-r from-[#eef0ff] via-[#f3f1ff] to-[#eaf2ff] px-6 py-8 sm:px-10">
          <Icon name="quote" className="pointer-events-none absolute left-4 top-3 size-24 text-brand/10" filled strokeWidth={0} />
          <div className="relative grid items-center gap-6 md:grid-cols-[260px_1fr]">
            <h2 className="font-display text-2xl font-extrabold leading-tight text-navy sm:text-[1.75rem]">
              Sinh viên nói gì về
              <br />
              <span className="text-brand">CampusJob?</span>
            </h2>

            <div className="flex items-center gap-3 sm:gap-4">
              <button
                type="button"
                aria-label="Nhận xét trước"
                onClick={() => setTestimonialIndex((i) => (i - 1 + testimonials.length) % testimonials.length)}
                className="grid size-10 shrink-0 place-items-center rounded-full bg-white text-navy shadow-md transition hover:text-brand"
              >
                <Icon name="chevron-left" className="size-5" />
              </button>

              <figure key={testimonialIndex} className="flex min-w-0 flex-1 items-center gap-4 rounded-2xl bg-white p-5 shadow-[0_14px_34px_-22px_rgba(29,78,216,0.45)] animate-in fade-in duration-500">
                {t.avatar ? (
                  <img src={t.avatar} alt={t.name} className="size-16 shrink-0 rounded-full object-cover ring-4 ring-[#eef2ff]" />
                ) : (
                  <span className={`grid size-16 shrink-0 place-items-center rounded-full font-display text-lg font-bold ring-4 ring-[#eef2ff] ${logoTints[testimonialIndex % logoTints.length]}`}>
                    {initialsOf(t.name)}
                  </span>
                )}
                <div className="min-w-0">
                  <blockquote className="text-[14px] leading-relaxed text-navy">“{t.quote}”</blockquote>
                  <figcaption className="mt-2 flex flex-wrap items-center justify-between gap-2">
                    <span>
                      <span className="block text-sm font-bold text-navy">{t.name}</span>
                      <span className="block text-xs text-ink-soft">{t.school}</span>
                    </span>
                    <span className="flex gap-0.5 text-[#ffb800]" aria-label="5 sao">
                      {[0, 1, 2, 3, 4].map((s) => (
                        <Icon key={s} name="star" className="size-4" filled strokeWidth={0} />
                      ))}
                    </span>
                  </figcaption>
                </div>
              </figure>

              <button
                type="button"
                aria-label="Nhận xét tiếp theo"
                onClick={() => setTestimonialIndex((i) => (i + 1) % testimonials.length)}
                className="grid size-10 shrink-0 place-items-center rounded-full bg-white text-navy shadow-md transition hover:text-brand"
              >
                <Icon name="chevron-right" className="size-5" />
              </button>
            </div>
          </div>

          <div className="relative mt-5 flex justify-center gap-1.5">
            {testimonials.map((item, i) => (
              <button
                key={item.name}
                type="button"
                aria-label={`Xem nhận xét ${i + 1}`}
                onClick={() => setTestimonialIndex(i)}
                className={`h-2 rounded-full transition-all ${i === testimonialIndex ? "w-6 bg-brand" : "w-2 bg-brand/25 hover:bg-brand/45"}`}
              />
            ))}
          </div>
        </div>
      </section>

      {/* ================= APP DOWNLOAD ================= */}
      <section className="mx-auto max-w-6xl px-5 pb-16 pt-14">
        <div className="relative overflow-hidden rounded-[28px] bg-gradient-to-r from-[#3a5bff] via-[#4a63f5] to-[#6d5cf2] px-6 py-8 text-white sm:px-10 lg:py-6">
          <div className="pointer-events-none absolute -right-16 -top-16 size-64 rounded-full bg-white/10" />
          <div className="pointer-events-none absolute -bottom-20 left-1/3 size-56 rounded-full bg-white/10" />

          <div className="relative grid items-center gap-8 lg:grid-cols-[300px_1fr_auto]">
            {/* Phone mockups */}
            <div className="relative mx-auto hidden h-[230px] w-[300px] lg:block">
              <svg viewBox="0 0 40 40" className="absolute left-0 top-4 size-10" aria-hidden="true">
                <path d="M8 30 14 18M18 32l3-15M27 34l7-10" stroke="#ffd426" strokeWidth="3.5" strokeLinecap="round" />
              </svg>
              <PhoneMockup className="left-6 top-6 -rotate-[10deg]">
                <div className="flex h-full flex-col items-center justify-center bg-gradient-to-b from-white to-[#eef3ff]">
                  <img src="/images/campusjob-logo.png" alt="" aria-hidden="true" className="size-12 object-contain" />
                  <p className="mt-2 font-display text-base font-bold text-navy">
                    Campus<span className="text-brand">Job</span>
                  </p>
                </div>
              </PhoneMockup>
              <PhoneMockup className="left-[130px] top-0 rotate-[6deg]">
                <div className="space-y-2 px-3 pt-8">
                  <p className="text-[9px] font-bold text-navy">Việc làm nổi bật</p>
                  {["#ffe4ec", "#e6f0ff", "#fff3c4", "#e6f8ec"].map((bg, i) => (
                    <div key={bg} className="flex items-center gap-2 rounded-lg border border-[#eef1f8] p-1.5">
                      <span className="size-6 shrink-0 rounded-md" style={{ background: bg }} />
                      <div className="flex-1 space-y-1">
                        <div className="h-1.5 w-4/5 rounded bg-[#d7deec]" />
                        <div className="h-1.5 rounded bg-brand/60" style={{ width: `${40 + i * 10}%` }} />
                      </div>
                    </div>
                  ))}
                </div>
              </PhoneMockup>
            </div>

            <div className="text-center lg:text-left">
              <h2 className="font-display text-2xl font-extrabold sm:text-3xl">Tải ứng dụng CampusJob</h2>
              <p className="mt-2 text-white/85">Tìm việc thuận tiện, nhận thông báo nhanh chóng!</p>
              <div className="mt-5 flex flex-wrap justify-center gap-3 lg:justify-start">
                <StoreBadge store="apple" />
                <StoreBadge store="google" />
              </div>
            </div>

            <div className="mx-auto flex flex-col items-center rounded-2xl bg-white p-3 text-center shadow-xl">
              <div className="size-28">
                <DecorativeQr />
              </div>
              <p className="mt-1.5 text-[11px] font-semibold text-navy">Quét QR để tải app</p>
            </div>
          </div>
        </div>
      </section>
    </div>
  )
}
