import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react"
import {
  normalizeJobType,
  getJobTypeBadge,
  formatDaysOfWeekVi,
} from "../../api/recruiters"
import { ConfirmModal, ManagerShell, ReasonModal } from "../../components/manager"
import AdminDropdown, {
  type DropdownOption,
} from "../../components/AdminDropdown"
import { Button } from "../../components/ui"
import { apiClient, getErrorMessage } from "../../api"
import { avatarTone, initials } from "../../components/seeker"
import { actions } from "../../store"
import { navigate } from "../../routing"
import { onRealtimeNotification } from "../../services/realtimeNotifications"
import { useBodyScrollLock } from "../../utils/useBodyScrollLock"

// Kiểu dữ liệu tin tuyển dụng lấy trực tiếp từ database backend qua API /api/moderation/jobs
export interface ModerationJobDto {
  jobType?: number | string
  isRemote?: boolean
  deadline?: string | null
  vacancies?: number
  coverImageUrl?: string | null
  recurringShifts?: Array<{
    id: number
    shiftName: string
    daysOfWeek: string
    startDate: string
    endDate: string
    startTime: string
    endTime: string
    vacancies: number
  }>
  timeSlots?: Array<{
    id: number
    workDate: string
    startTime: string
    endTime: string
    vacancies: number
  }>
  id: number
  key: string
  title: string
  recruiterId: string
  companyName: string
  categoryId: number
  categoryName: string
  address: string
  salary?: number | null
  salaryType: string
  salaryDisplay?: string | null
  description: string
  requirements?: string | null
  status: string
  isHidden: boolean
  managerModerationStatus: "PENDING" | "APPROVED" | "CHANGES_REQUESTED" | "REJECTED" | string
  aiModerationStatus: string
  aiConfidenceScore?: number | null
  aiModerationResultJson?: string | null
  moderationReason?: string | null
  violationEvidence?: string | null
  version: string
  createdAtUtc: string
  expiredAtUtc?: string | null
  modNote?: string | null
  recruiterWarningCount?: number
  maxJobRejectionWarnings?: number
  quotaRefunded?: boolean
  recruiterAccountStatus?: string
}

// Kiểu dữ liệu bài viết cộng đồng từ database backend qua API /api/community/posts
interface PostItemDto {
  id: number
  content: string
  type: number | string
  isHidden: boolean
  moderationStatus?: string
  aiConfidenceScore?: number
  aiModerationResultJson?: string
  moderationReason?: string
  violationEvidence?: string
  createdAtUtc: string
  authorId: string
  authorName: string
  authorAvatarUrl?: string
  authorRole?: string
  imageUrl?: string
  imageUrls?: string[]
  likesCount?: number
  commentsCount?: number
}

interface CommentDto {
  id: number
  content: string
  authorId: string
  authorName: string
  authorRole?: string
  createdAtUtc: string
}

type JobStatusFilter = "PENDING" | "CHANGES_REQUESTED" | "APPROVED" | "AUTO" | "REJECTED" | ""
type JobTypeFilter = "" | "1" | "2" | "3"
type PostStatusFilter = "PENDING" | "APPROVED" | "HIDDEN" | ""

function compareByCreatedAsc(
  a: { id: number; createdAtUtc?: string | null },
  b: { id: number; createdAtUtc?: string | null },
): number {
  const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
  const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0
  if (timeA !== timeB && !isNaN(timeA) && !isNaN(timeB)) return timeA - timeB
  return a.id - b.id
}

function compareByCreatedDesc(
  a: { id: number; createdAtUtc?: string | null },
  b: { id: number; createdAtUtc?: string | null },
): number {
  return compareByCreatedAsc(b, a)
}

// Định dạng ngày giờ Việt Nam chuẩn xác
function formatDateTime(iso?: string | null): string {
  if (!iso) return "—"
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return iso
  const hours = String(d.getHours()).padStart(2, "0")
  const minutes = String(d.getMinutes()).padStart(2, "0")
  const day = String(d.getDate()).padStart(2, "0")
  const month = String(d.getMonth() + 1).padStart(2, "0")
  const year = d.getFullYear()
  return `${hours}:${minutes}, ${day}/${month}/${year}`
}

function formatShortDate(iso?: string | null): string {
  if (!iso) return "—"
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return iso
  const day = String(d.getDate()).padStart(2, "0")
  const month = String(d.getMonth() + 1).padStart(2, "0")
  const year = d.getFullYear()
  return `${day}/${month}/${year}`
}

function normalizeConfidence(score?: number | null): number | null {
  if (score === undefined || score === null || Number.isNaN(Number(score)))
    return null
  const num = Number(score)
  const pct = num > 0 && num <= 1 ? num * 100 : num
  return Math.max(0, Math.min(100, Math.round(pct)))
}

const AI_CATEGORY_VI: Record<string, string> = {
  SPAM: "spam",
  SCAM: "lừa đảo hoặc thu phí",
  FRAUD: "gian lận hoặc thu phí",
  DEPOSIT: "yêu cầu đặt cọc / thu phí",
  DANGEROUS: "nội dung không an toàn",
  HARASSMENT: "quấy rối hoặc ngôn từ xúc phạm",
  HATE: "ngôn từ thù ghét",
  ADULT: "nội dung nhạy cảm",
  NSFW: "nội dung nhạy cảm",
  ILLEGAL: "nội dung vi phạm pháp luật",
  MISLEADING: "thông tin sai lệch",
  OFF_TOPIC: "nội dung không liên quan",
  INAPPROPRIATE: "nội dung chưa phù hợp",
  CONTACT_LEAK: "thông tin liên hệ ngoài hệ thống",
  LOW_QUALITY: "nội dung thiếu rõ ràng",
}

function getJobAiPanelHeading(
  statusKey: "PENDING" | "APPROVED" | "AUTO_APPROVED" | "CHANGES_REQUESTED" | "REJECTED" | "DRAFT",
): string {
  switch (statusKey) {
    case "PENDING":
      return "Tin tuyển dụng đang chờ duyệt"
    case "CHANGES_REQUESTED":
      return "Tin tuyển dụng đang yêu cầu chỉnh sửa"
    case "APPROVED":
      return "Tin tuyển dụng đã được duyệt"
    case "AUTO_APPROVED":
      return "Tin đã được AI tự duyệt"
    case "REJECTED":
      return "Tin tuyển dụng đã bị từ chối"
    case "DRAFT":
      return "Tin tuyển dụng đang là bản nháp"
    default:
      return "Tin tuyển dụng đang chờ duyệt"
  }
}

function getPostAiPanelHeading(statusKey: "PENDING" | "APPROVED" | "HIDDEN"): string {
  switch (statusKey) {
    case "PENDING":
      return "Bài viết đang chờ duyệt"
    case "APPROVED":
      return "Bài viết đã được duyệt"
    case "HIDDEN":
      return "Bài viết đã bị ẩn"
    default:
      return "Bài viết đang chờ duyệt"
  }
}

interface ParsedAiFinding {
  category: string
  confidence: number | null
  evidence: string
}

interface AiSourceField {
  label: string
  text?: string | null
  fieldKey?: "title" | "address" | "description" | "content"
}

function splitCleanSentences(raw: string): string[] {
  return raw
    .split(/(?<=[.!?])\s+|\n+|;\s+/)
    .map((s) => s.trim())
    .filter((s) => s.length > 0)
}

function isBoilerplateStatusSentence(sentence: string): boolean {
  const lower = sentence.toLowerCase()
  return (
    (lower.includes("nội dung bị gắn cờ") || lower.includes("tin bị gắn cờ")) &&
    (lower.includes("chờ quản lý") || lower.includes("chờ kiểm duyệt") || lower.includes("xem xét"))
  )
}

function cleanBulletSentence(sentence: string): string {
  // Bỏ các cụm chuỗi ký tự lặp quá dài trong ngoặc đơn (sẽ được tô vàng trong phần trích xuất chi tiết)
  let cleaned = sentence
    .replace(/\s*\(([^()]*?([^\s])\2{4,}[^()]*?)\)/gu, "")
    .replace(/\s+/g, " ")
    .replace(/\s+([.,!?])/g, "$1")
    .trim()
  if (!cleaned) return ""
  cleaned = cleaned.charAt(0).toUpperCase() + cleaned.slice(1)
  if (!/[.!?]$/.test(cleaned)) {
    cleaned += "."
  }
  return cleaned
}

function escapeRegExp(str: string): string {
  return str.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")
}

function extractHighlightCandidates(
  evidenceStrings: string[],
  flaggedKeywords: string[],
): string[] {
  const terms = new Set<string>()

  for (const kw of flaggedKeywords) {
    const trimmed = kw.trim()
    if (trimmed.length >= 2 && trimmed.length <= 60) {
      terms.add(trimmed)
    }
  }

  for (const ev of evidenceStrings) {
    // Trích các cụm nằm trong ngoặc kép hoặc ngoặc đơn (ví dụ: (aaaaaaaaaaaaaaaaaaaaaa) hoặc "đặt cọc")
    const quoted = ev.matchAll(/[("“‘']([^)"”’']{3,60})[)"”’']/g)
    for (const match of quoted) {
      const candidate = match[1].trim()
      if (candidate) terms.add(candidate)
    }
    // Nếu cả chuỗi evidence là một từ khóa ngắn gọn (không phải cả đoạn văn)
    const trimmed = ev.trim()
    if (trimmed.length >= 3 && trimmed.length <= 45 && !trimmed.includes(". ")) {
      terms.add(trimmed)
    }
  }

  return Array.from(terms)
}

function renderHighlightedExcerpt(text: string, terms: string[]): ReactNode {
  const normalized = text.trim()
  if (!normalized) return null

  const regexParts: string[] = ["([^\\s])\\1{4,}"]
  for (const t of terms) {
    if (normalized.toLowerCase().includes(t.toLowerCase())) {
      regexParts.push(escapeRegExp(t))
    }
  }

  let pattern: RegExp
  try {
    pattern = new RegExp(`(?:${regexParts.join("|")})`, "giu")
  } catch {
    return normalized
  }

  const nodes: ReactNode[] = []
  let lastIndex = 0
  let match: RegExpExecArray | null
  let keyIdx = 0

  while ((match = pattern.exec(normalized)) !== null) {
    if (match[0].length === 0) {
      pattern.lastIndex += 1
      continue
    }
    if (match.index > lastIndex) {
      nodes.push(normalized.slice(lastIndex, match.index))
    }
    nodes.push(
      <mark
        key={`hl-${keyIdx++}`}
        className="rounded bg-amber-200/85 px-1 py-0.5 font-medium text-slate-900"
      >
        {match[0]}
      </mark>,
    )
    lastIndex = match.index + match[0].length
  }

  if (lastIndex < normalized.length) {
    nodes.push(normalized.slice(lastIndex))
  }

  return nodes.length > 0 ? nodes : normalized
}

function truncateAroundMatch(text: string, terms: string[], maxLen = 170): string {
  const clean = text.replace(/\s+/g, " ").trim()
  if (clean.length <= maxLen) return clean

  let matchIdx = -1
  const repeatedMatch = clean.match(/([^\s])\1{4,}/u)
  if (repeatedMatch?.index !== undefined) {
    matchIdx = repeatedMatch.index
  } else {
    const lower = clean.toLowerCase()
    for (const term of terms) {
      const idx = lower.indexOf(term.toLowerCase())
      if (idx !== -1 && (matchIdx === -1 || idx < matchIdx)) {
        matchIdx = idx
      }
    }
  }

  if (matchIdx <= 30) {
    return `${clean.slice(0, maxLen).trimEnd()}…`
  }

  const start = Math.max(0, matchIdx - 40)
  const end = Math.min(clean.length, start + maxLen)
  const prefix = start > 0 ? "…" : ""
  const suffix = end < clean.length ? "…" : ""
  return `${prefix}${clean.slice(start, end).trim()}${suffix}`
}

function parseAiModerationInsight({
  aiResultJson,
  reason,
  evidence,
  confidence,
  isFlagged,
  sourceFields,
}: {
  aiResultJson?: string | null
  reason?: string | null
  evidence?: string | null
  confidence?: number | null
  isFlagged: boolean
  sourceFields?: AiSourceField[]
}) {
  let summary = reason?.trim() || ""
  const findings: ParsedAiFinding[] = []
  const flaggedKeywords: string[] = []

  if (aiResultJson) {
    try {
      const parsed = JSON.parse(aiResultJson)
      const jsonSummary = parsed.Summary || parsed.summary || parsed.Reason || parsed.reason
      if (typeof jsonSummary === "string" && jsonSummary.trim() && !summary) {
        summary = jsonSummary.trim()
      }
      const rawFindings = parsed.Findings || parsed.findings
      if (Array.isArray(rawFindings)) {
        for (const f of rawFindings) {
          if (!f || typeof f !== "object") continue
          const cat = String(f.Category || f.category || "").trim().toUpperCase()
          const conf = normalizeConfidence(f.Confidence ?? f.confidence)
          const ev = String(f.Evidence || f.evidence || "").trim()
          if (cat || ev) {
            findings.push({ category: cat, confidence: conf, evidence: ev })
          }
        }
      }
      const rawKw = parsed.flaggedKeywords || parsed.FlaggedKeywords
      if (Array.isArray(rawKw)) {
        for (const k of rawKw) {
          if (typeof k === "string" && k.trim()) flaggedKeywords.push(k.trim())
        }
      }
    } catch {
      // ignore invalid JSON
    }
  }

  const findingConfidences = findings
    .map((f) => f.confidence)
    .filter((v): v is number => v !== null)
  const confidencePct =
    normalizeConfidence(confidence) ??
    (findingConfidences.length > 0 ? Math.max(...findingConfidences) : null)

  // Xác định danh mục chính bằng tiếng Việt
  const rawCategories = Array.from(
    new Set(findings.map((f) => f.category).filter(Boolean)),
  )
  const combinedHaystack = `${summary} ${evidence || ""} ${findings.map((f) => f.evidence).join(" ")}`.toLowerCase()
  if (rawCategories.length === 0 && isFlagged) {
    if (combinedHaystack.includes("spam") || combinedHaystack.includes("ký tự vô nghĩa") || combinedHaystack.includes("ký tự lặp")) {
      rawCategories.push("SPAM")
    } else if (combinedHaystack.includes("đặt cọc") || combinedHaystack.includes("thu phí") || combinedHaystack.includes("giữ chỗ")) {
      rawCategories.push("DEPOSIT")
    } else if (combinedHaystack.includes("lừa đảo")) {
      rawCategories.push("SCAM")
    }
  }

  const categoryViLabels = rawCategories.map(
    (c) => AI_CATEGORY_VI[c] || c.toLowerCase(),
  )

  // Trích xuất các dấu hiệu (bullets) ngắn gọn, không trùng lặp
  const bullets: string[] = []
  const seenBullets = new Set<string>()
  const pushBullet = (rawSentence: string) => {
    if (isBoilerplateStatusSentence(rawSentence)) return
    const cleaned = cleanBulletSentence(rawSentence)
    if (!cleaned || cleaned.length < 6) return
    const normKey = cleaned.toLowerCase().replace(/[^a-z0-9\u00c0-\u1ef9]+/g, "")
    if (!normKey || seenBullets.has(normKey)) return
    seenBullets.add(normKey)
    bullets.push(cleaned)
  }

  if (isFlagged) {
    if (findings.length > 0) {
      for (const f of findings) {
        if (f.evidence) {
          for (const sentence of splitCleanSentences(f.evidence)) {
            pushBullet(sentence)
          }
        }
      }
    } else if (evidence?.trim()) {
      for (const sentence of splitCleanSentences(evidence)) {
        pushBullet(sentence)
      }
    }

    // Nếu không có bullet từ findings/evidence thì tách câu từ summary
    if (bullets.length === 0 && summary) {
      for (const sentence of splitCleanSentences(summary)) {
        pushBullet(sentence)
      }
    }
  }

  // Câu dẫn nhập ngắn ở đầu mục AI
  let introLine: string | null = null
  if (isFlagged && bullets.length > 0) {
    if (categoryViLabels.length === 1) {
      introLine = `AI phát hiện ${bullets.length} dấu hiệu có thể liên quan đến ${categoryViLabels[0]}.`
    } else if (categoryViLabels.length > 1) {
      introLine = `AI phát hiện ${bullets.length} dấu hiệu cần lưu ý (${categoryViLabels.join(", ")}).`
    } else {
      introLine = `AI phát hiện ${bullets.length} dấu hiệu cần kiểm tra thêm.`
    }
  }

  // Trích đoạn dữ liệu gốc có vấn đề để hiển thị trong mục mở rộng kèm tô nền vàng nhạt
  const evidencePool = [
    ...findings.map((f) => f.evidence).filter(Boolean),
    ...(evidence?.trim() ? [evidence.trim()] : []),
  ]
  const highlightTerms = extractHighlightCandidates(evidencePool, flaggedKeywords)
  const excerpts: Array<{ label: string; text: string }> = []

  if (isFlagged && sourceFields && sourceFields.length > 0) {
    for (const field of sourceFields) {
      const rawText = field.text?.trim()
      if (!rawText) continue
      const hasRepeatedChars = /([^\s])\1{4,}/u.test(rawText)
      const hasMatchedTerm = highlightTerms.some((term) =>
        rawText.toLowerCase().includes(term.toLowerCase()),
      )
      const mentionedExplicitly =
        (field.fieldKey === "title" && combinedHaystack.includes("tiêu đề")) ||
        (field.fieldKey === "address" &&
          (combinedHaystack.includes("địa chỉ") || combinedHaystack.includes("địa điểm"))) ||
        (field.fieldKey === "content" && combinedHaystack.includes("nội dung"))

      if (hasRepeatedChars || hasMatchedTerm || mentionedExplicitly) {
        excerpts.push({
          label: field.label,
          text: truncateAroundMatch(rawText, highlightTerms),
        })
      }
    }
  }

  // Kiểm tra summary có mang thêm thông tin khác với bullets hay không (hiển thị trong phần chi tiết)
  const bulletsJoinedNorm = bullets
    .join(" ")
    .toLowerCase()
    .replace(/[^a-z0-9\u00c0-\u1ef9]+/g, "")
  const summaryNorm = summary.toLowerCase().replace(/[^a-z0-9\u00c0-\u1ef9]+/g, "")
  const showFullSummaryInDetail = Boolean(
    isFlagged && summary && summaryNorm && summaryNorm !== bulletsJoinedNorm,
  )

  return {
    summary,
    findings,
    confidencePct,
    categoryViLabels,
    bullets,
    introLine,
    highlightTerms,
    excerpts,
    showFullSummaryInDetail,
  }
}

// Nhãn và màu sắc loại bài viết cộng đồng
function getPostTypeLabel(
  type: number | string,
): { label: string; badgeCls: string; dotCls: string } {
  const norm = Number(type)
  if (norm === 0 || type === "EXPERIENCE") {
    return {
      label: "Kinh nghiệm",
      badgeCls: "bg-blue-50 text-blue-700 border-blue-200/80",
      dotCls: "bg-blue-500",
    }
  }
  if (norm === 1 || type === "TIP") {
    return {
      label: "Mẹo hữu ích",
      badgeCls: "bg-emerald-50 text-emerald-700 border-emerald-200/80",
      dotCls: "bg-emerald-500",
    }
  }
  if (norm === 2 || type === "WARNING") {
    return {
      label: "Cảnh báo",
      badgeCls: "bg-rose-50 text-rose-700 border-rose-200/80",
      dotCls: "bg-rose-500",
    }
  }
  return {
    label: "Bài viết",
    badgeCls: "bg-indigo-50 text-indigo-700 border-indigo-200/80",
    dotCls: "bg-indigo-500",
  }
}

// Nhãn vai trò người dùng chuẩn tiếng Việt
function formatRoleBadge(role?: string | null, userId?: string | null) {
  const r = (role || "").toUpperCase()
  if (
    r === "RECRUITER" ||
    userId?.startsWith("usr-rec") ||
    userId?.startsWith("user-rec")
  ) {
    return {
      label: "Nhà tuyển dụng",
      badgeClass: "bg-blue-50 text-blue-700 border-blue-200/80",
    }
  }
  if (r === "JOBSEEKER" || r === "SEEKER" || userId?.startsWith("usr-sv")) {
    return {
      label: "Người tìm việc",
      badgeClass: "bg-slate-100 text-slate-700 border-slate-200",
    }
  }
  if (r === "MANAGER" || userId?.startsWith("usr-mgr")) {
    return {
      label: "Quản lý",
      badgeClass: "bg-amber-50 text-amber-800 border-amber-200",
    }
  }
  if (r === "ADMIN" || userId?.startsWith("usr-admin")) {
    return {
      label: "Quản trị viên",
      badgeClass: "bg-rose-50 text-rose-700 border-rose-200",
    }
  }
  return {
    label: "Người tìm việc",
    badgeClass: "bg-slate-100 text-slate-700 border-slate-200",
  }
}

// Phân loại trạng thái tin tuyển dụng theo dữ liệu backend
function getJobStatusInfo(
  job: ModerationJobDto,
): {
  key: "PENDING" | "APPROVED" | "AUTO_APPROVED" | "CHANGES_REQUESTED" | "REJECTED" | "DRAFT"
  label: string
  badgeCls: string
  dotCls: string
  stripeCls: string
} {
  const norm = (job.managerModerationStatus || "").toUpperCase().replace(/[^A-Z]/g, "")
  if (norm === "APPROVED") {
    return {
      key: "APPROVED",
      label: "Đã duyệt",
      badgeCls:
        "bg-emerald-50 text-emerald-700 border-emerald-200/90 font-semibold",
      dotCls: "bg-emerald-500",
      stripeCls: "bg-emerald-500",
    }
  }
  if (norm === "NOTREQUIRED") {
    if ((job.status || "").toUpperCase() === "DRAFT") {
      return {
        key: "DRAFT",
        label: "Bản nháp",
        badgeCls: "bg-slate-100 text-slate-600 border-slate-200/90 font-semibold",
        dotCls: "bg-slate-400",
        stripeCls: "bg-slate-400",
      }
    }
    if ((job.aiModerationStatus || "").toUpperCase() === "REJECTED") {
      return {
        key: "REJECTED",
        label: "AI đã chặn",
        badgeCls: "bg-rose-50 text-rose-700 border-rose-200/90 font-semibold",
        dotCls: "bg-rose-500",
        stripeCls: "bg-rose-500",
      }
    }
    return {
      key: "AUTO_APPROVED",
      label: "AI tự duyệt",
      badgeCls: "bg-teal-50 text-teal-700 border-teal-200/90 font-semibold",
      dotCls: "bg-teal-500",
      stripeCls: "bg-teal-500",
    }
  }
  if (norm === "CHANGESREQUESTED" || norm === "CHANGES") {
    return {
      key: "CHANGES_REQUESTED",
      label: "Yêu cầu chỉnh sửa",
      badgeCls: "bg-sky-50 text-sky-700 border-sky-200/90 font-semibold",
      dotCls: "bg-sky-500",
      stripeCls: "bg-sky-500",
    }
  }
  if (norm === "REJECTED") {
    return {
      key: "REJECTED",
      label: "Từ chối",
      badgeCls: "bg-rose-50 text-rose-700 border-rose-200/90 font-semibold",
      dotCls: "bg-rose-500",
      stripeCls: "bg-rose-500",
    }
  }
  return {
    key: "PENDING",
    label: "Chờ duyệt",
    badgeCls: "bg-amber-50 text-amber-800 border-amber-200/90 font-bold",
    dotCls: "bg-amber-500 animate-pulse",
    stripeCls: "bg-amber-500",
  }
}

// Tách riêng trạng thái vòng đời tin (Đã đóng / Hết hạn) và trạng thái NTD chủ động tạm ẩn
function getJobLifecycleState(job: ModerationJobDto): {
  isDraft: boolean
  isClosed: boolean
  isExpired: boolean
  isInactive: boolean
  isRecruiterHidden: boolean
  lifecycleBadge: { label: string; badgeCls: string; dotCls: string } | null
  hiddenBadge: { label: string; badgeCls: string; dotCls: string } | null
} {
  const rawStatus = (job.status || "").toUpperCase()
  const isDraft = rawStatus === "DRAFT"
  const isClosed = rawStatus === "CLOSED"
  const expiredAtMs = job.expiredAtUtc ? new Date(job.expiredAtUtc).getTime() : NaN
  const isExpired =
    rawStatus === "EXPIRED" ||
    (!Number.isNaN(expiredAtMs) && expiredAtMs <= Date.now())
  const isInactive = isDraft || isClosed || isExpired

  const normMod = (job.managerModerationStatus || "")
    .toUpperCase()
    .replace(/[^A-Z]/g, "")
  const isRejected =
    normMod === "REJECTED" ||
    (job.aiModerationStatus || "").toUpperCase() === "REJECTED"

  const isRecruiterHidden = Boolean(job.isHidden) && !isRejected && !isInactive

  const lifecycleBadge = isClosed
    ? {
        label: "Đã đóng",
        badgeCls:
          "bg-slate-100 text-slate-700 border-slate-300 font-semibold",
        dotCls: "bg-slate-500",
      }
    : isExpired
      ? {
          label: "Hết hạn",
          badgeCls:
            "bg-orange-50 text-orange-700 border-orange-200/90 font-semibold",
          dotCls: "bg-orange-500",
        }
      : null

  const hiddenBadge = isRecruiterHidden
    ? {
        label: "NTD tạm ẩn",
        badgeCls:
          "bg-amber-50 text-amber-800 border-amber-200/90 font-semibold",
        dotCls: "bg-amber-500",
      }
    : null

  return {
    isDraft,
    isClosed,
    isExpired,
    isInactive,
    isRecruiterHidden,
    lifecycleBadge,
    hiddenBadge,
  }
}

// Phân loại trạng thái chuẩn của bài viết cộng đồng
function getPostStatusInfo(
  p: PostItemDto,
): {
  key: "PENDING" | "APPROVED" | "HIDDEN"
  label: string
  badgeCls: string
  dotCls: string
  stripeCls: string
} {
  // Kiểm tra trạng thái Chờ duyệt trước vì bài viết chờ duyệt luôn có isHidden = true
  if (
    p.moderationStatus === "PENDING_REVIEW" ||
    p.moderationStatus === "FLAGGED" ||
    p.moderationStatus === "NOT_ANALYZED"
  ) {
    return {
      key: "PENDING",
      label: "Chờ duyệt",
      badgeCls: "bg-amber-50 text-amber-800 border-amber-200/90 font-bold",
      dotCls: "bg-amber-500 animate-pulse",
      stripeCls: "bg-amber-500",
    }
  }

  if (
    p.moderationStatus === "HIDDEN" ||
    p.moderationStatus === "REJECTED" ||
    (p.isHidden && p.moderationStatus === "PASSED")
  ) {
    return {
      key: "HIDDEN",
      label: "Đã ẩn",
      badgeCls: "bg-rose-50 text-rose-700 border-rose-200/90 font-semibold",
      dotCls: "bg-rose-500",
      stripeCls: "bg-rose-500",
    }
  }

  return {
    key: "APPROVED",
    label: "Đã duyệt",
    badgeCls:
      "bg-emerald-50 text-emerald-700 border-emerald-200/90 font-semibold",
    dotCls: "bg-emerald-500",
    stripeCls: "bg-emerald-500",
  }
}

// Trích xuất chi tiết phân tích AI cho bài viết cộng đồng
function getPostModerationDetails(
  p: PostItemDto,
): {
  reason?: string
  evidence?: string
  confidence?: number
} {
  let reason = p.moderationReason
  let evidence = p.violationEvidence
  let confidence = p.aiConfidenceScore

  if (p.aiModerationResultJson) {
    try {
      const parsed = JSON.parse(p.aiModerationResultJson)
      const summary = parsed.Summary || parsed.summary
      if (summary) {
        reason = summary
      }
      if (
        !evidence &&
        Array.isArray(parsed.Findings) &&
        parsed.Findings.length > 0
      ) {
        evidence = parsed.Findings.map((f: any) => f.Evidence || f.evidence)
          .filter(Boolean)
          .join("; ")
      }
      if (
        (confidence === undefined || confidence === null) &&
        Array.isArray(parsed.Findings) &&
        parsed.Findings.length > 0
      ) {
        confidence =
          parsed.Findings[0]?.Confidence || parsed.Findings[0]?.confidence
      }
    } catch {
      // ignore invalid JSON
    }
  }

  return { reason, evidence, confidence }
}

// Trích xuất danh sách ảnh đính kèm trong bài viết cộng đồng (từ API imageUrls/imageUrl và thẻ <img> trong HTML)
function getPostImageUrls(post: PostItemDto): string[] {
  const urls: string[] = []
  const seen = new Set<string>()
  const push = (raw?: string | null) => {
    const trimmed = raw?.trim()
    if (!trimmed || seen.has(trimmed)) return
    seen.add(trimmed)
    urls.push(trimmed)
  }

  if (Array.isArray(post.imageUrls)) {
    for (const u of post.imageUrls) push(u)
  }
  if (post.imageUrl) push(post.imageUrl)

  if (post.content) {
    const imgMatches = post.content.matchAll(/<img\b[^>]*?\bsrc\s*=\s*(?:"([^"]+)"|'([^']+)'|([^\s>]+))/gi)
    for (const match of imgMatches) {
      push(match[1] || match[2] || match[3])
    }
  }
  return urls
}

// Trích xuất nội dung bài viết thuần, loại bỏ các thẻ HTML rác/UI bị dán vào
function getCleanPostText(raw?: string | null): string {
  if (!raw) return ""
  if (
    typeof document !== "undefined" &&
    (raw.includes("<") || raw.includes("&"))
  ) {
    try {
      const parser = new DOMParser()
      const doc = parser.parseFromString(raw, "text/html")
      doc
        .querySelectorAll(
          "svg, button, form, nav, script, style, [class*='border-t']",
        )
        .forEach((el) => el.remove())
      const text = doc.body.textContent?.trim()
      if (text) return text
    } catch {
      // fallback to regex stripping
    }
  }
  return raw
    .replace(/<[^>]+>/g, " ")
    .replace(/\s+/g, " ")
    .trim()
}

function getScheduleSummary(job: ModerationJobDto): string | null {
  const normType = normalizeJobType(job.jobType)
  if (normType === 1 && job.timeSlots?.length) {
    return `${job.timeSlots.length} ca làm việc`
  }
  if (normType === 2 && job.recurringShifts?.length) {
    return `${job.recurringShifts.length} lịch cố định`
  }
  if (normType === 3 && job.deadline) {
    return `Hạn: ${formatShortDate(job.deadline)}`
  }
  return null
}

function splitJobTitleTag(rawTitle: string): {
  title: string
  tag: string | null
} {
  const clean = (rawTitle || "").trim()
  const match = clean.match(/^\[([^\]]+)\]\s*(.+)$/)
  if (!match) return { title: clean, tag: null }

  const rawTag = match[1].trim()
  const restTitle = match[2].trim()
  const upper = rawTag.toUpperCase()
  let formattedTag = rawTag
  if (upper === "GẤP" || upper === "TUYỂN GẤP") {
    formattedTag = "Tuyển gấp"
  } else if (upper === "HOT") {
    formattedTag = "Nổi bật"
  } else if (rawTag === upper && rawTag.length > 1) {
    formattedTag = rawTag.charAt(0).toUpperCase() + rawTag.slice(1).toLowerCase()
  }

  return { title: restTitle || clean, tag: formattedTag }
}

function getSalaryCardInfo(job: ModerationJobDto): {
  label: string
  value: string
} {
  const value = job.salaryDisplay?.trim() || "Thỏa thuận"
  const check = `${job.salaryDisplay || ""} ${job.salaryType || ""}`.toLowerCase()
  if (check.includes("/ca") || check.includes("shift")) {
    return { label: "Lương theo ca", value }
  }
  if (check.includes("/giờ") || check.includes("hour")) {
    return { label: "Lương theo giờ", value }
  }
  if (check.includes("/ngày") || check.includes("day")) {
    return { label: "Lương theo ngày", value }
  }
  if (check.includes("/tháng") || check.includes("month")) {
    return { label: "Lương theo tháng", value }
  }
  if (check.includes("dự án") || check.includes("project")) {
    return { label: "Ngân sách dự án", value }
  }
  return { label: "Mức lương", value }
}

function getPrimaryScheduleMetric(
  job: ModerationJobDto,
  jobTypeLabel: string,
): {
  label: string
  value: string
} {
  const normType = normalizeJobType(job.jobType)
  if (normType === 1 && job.timeSlots?.length) {
    const first = job.timeSlots[0]
    if (first.startTime && first.endTime) {
      const start = first.startTime.slice(0, 5)
      const end = first.endTime.slice(0, 5)
      const isOvernight = end <= start
      const range = isOvernight ? `${start}–${end} (qua ngày)` : `${start}–${end}`
      return {
        label: job.timeSlots.length > 1 ? "Khung giờ ca 1" : "Giờ làm",
        value: range,
      }
    }
    return { label: "Số ca", value: `${job.timeSlots.length} ca làm việc` }
  }
  if (normType === 2 && job.recurringShifts?.length) {
    const first = job.recurringShifts[0]
    if (first.startTime && first.endTime) {
      const start = first.startTime.slice(0, 5)
      const end = first.endTime.slice(0, 5)
      const isOvernight = end <= start
      return {
        label: job.recurringShifts.length > 1 ? "Giờ ca chính" : "Giờ làm",
        value: isOvernight ? `${start}–${end} (qua ngày)` : `${start}–${end}`,
      }
    }
    return {
      label: "Lịch cố định",
      value: `${job.recurringShifts.length} lịch/tuần`,
    }
  }
  if (normType === 3 && job.deadline) {
    return { label: "Hạn hoàn thành", value: formatShortDate(job.deadline) }
  }
  return { label: "Hình thức", value: jobTypeLabel }
}

/* ==================== SUB-COMPONENTS ==================== */

function QueueSkeleton() {
  return (
    <div className="grid gap-4">
      {[0, 1, 2].map((idx) => (
        <div
          key={idx}
          className="animate-pulse rounded-2xl border border-slate-200/80 bg-white p-5 shadow-xs"
        >
          <div className="flex items-start justify-between gap-4">
            <div className="flex items-center gap-3.5">
              <div className="size-11 rounded-xl bg-slate-200/80" />
              <div className="space-y-2">
                <div className="h-4 w-56 rounded-md bg-slate-200/80" />
                <div className="h-3 w-40 rounded-md bg-slate-100" />
              </div>
            </div>
            <div className="flex gap-2">
              <div className="h-7 w-24 rounded-full bg-slate-100" />
              <div className="h-7 w-20 rounded-full bg-slate-200/80" />
            </div>
          </div>
          <div className="mt-4 space-y-2">
            <div className="h-3.5 w-full rounded bg-slate-100" />
            <div className="h-3.5 w-4/5 rounded bg-slate-100" />
          </div>
          <div className="mt-4 h-16 rounded-xl bg-amber-50/60" />
          <div className="mt-4 flex justify-end gap-2 border-t border-slate-100 pt-3">
            <div className="h-8 w-24 rounded-xl bg-slate-100" />
            <div className="h-8 w-24 rounded-xl bg-slate-100" />
            <div className="h-8 w-28 rounded-xl bg-slate-200/80" />
          </div>
        </div>
      ))}
    </div>
  )
}

function SvgIcon({
  className = "size-4",
  strokeWidth = 1.85,
  children,
}: {
  className?: string
  strokeWidth?: number
  children: ReactNode
}) {
  return (
    <svg
      viewBox="0 0 24 24"
      className={className}
      fill="none"
      stroke="currentColor"
      strokeWidth={strokeWidth}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {children}
    </svg>
  )
}

function EmptyQueueState({
  title,
  description,
  actionLabel,
  onAction,
}: {
  title: string
  description: string
  actionLabel?: string
  onAction?: () => void
}) {
  return (
    <div className="rounded-3xl border border-dashed border-slate-300/90 bg-white/80 px-6 py-14 text-center shadow-2xs">
      <div className="mx-auto grid size-14 place-items-center rounded-2xl bg-blue-50 text-brand ring-1 ring-blue-100">
        <SvgIcon className="size-7" strokeWidth={1.8}>
          <path d="M9 12l2 2 4-4" />
          <path d="M12 22c5.523 0 10-4.477 10-10S17.523 2 12 2 2 6.477 2 12s4.477 10 10 10z" />
        </SvgIcon>
      </div>
      <p className="mt-4 font-display text-lg font-bold text-slate-900">
        {title}
      </p>
      <p className="mx-auto mt-1.5 max-w-md text-sm text-slate-500">
        {description}
      </p>
      {actionLabel && onAction && (
        <div className="mt-5">
          <button
            type="button"
            onClick={onAction}
            className="inline-flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-semibold text-slate-700 shadow-2xs transition hover:border-brand/40 hover:bg-blue-50/40 hover:text-brand cursor-pointer"
          >
            {actionLabel}
          </button>
        </div>
      )}
    </div>
  )
}

const VIBRANT_AVATARS = [
  "bg-blue-600 text-white shadow-xs",
  "bg-violet-600 text-white shadow-xs",
  "bg-teal-600 text-white shadow-xs",
  "bg-sky-600 text-white shadow-xs",
  "bg-rose-600 text-white shadow-xs",
]

function vibrantAvatarTone(name?: string | null): string {
  const normalized = (name || "").trim().toLowerCase()
  if (!normalized) return VIBRANT_AVATARS[0]
  let hash = 0
  for (let i = 0; i < normalized.length; i++) {
    hash = (hash * 31 + normalized.charCodeAt(i)) >>> 0
  }
  return VIBRANT_AVATARS[hash % VIBRANT_AVATARS.length]
}

const STATUS_TOP_ACCENT: Record<string, string> = {
  PENDING: "from-amber-400 via-orange-400 to-amber-300",
  APPROVED: "from-emerald-400 via-teal-400 to-emerald-300",
  AUTO_APPROVED: "from-teal-400 via-emerald-400 to-cyan-300",
  CHANGES_REQUESTED: "from-sky-400 via-blue-500 to-indigo-400",
  REJECTED: "from-rose-400 via-pink-500 to-rose-300",
  DRAFT: "from-slate-300 via-slate-400 to-slate-300",
  HIDDEN: "from-rose-400 via-pink-500 to-rose-300",
}

function isPolicyRiskAlert(
  status?: string | null,
  reason?: string | null,
  evidence?: string | null,
): boolean {
  const s = (status || "").toUpperCase()
  if (s === "FLAGGED" || s === "REJECTED") return true
  if (s === "APPROVED" && !evidence?.trim()) return false
  const hay = `${reason || ""} ${evidence || ""}`.toLowerCase()
  if (hay.includes("không phát hiện") || hay.includes("hoàn toàn hợp lệ")) {
    return false
  }
  return (
    hay.includes("vi phạm") ||
    hay.includes("giữ chỗ") ||
    hay.includes("cọc") ||
    hay.includes("thu phí") ||
    hay.includes("cảnh báo") ||
    hay.includes("lừa đảo") ||
    hay.includes("tạm thời gặp sự cố") ||
    hay.includes("tạm thời gián đoạn") ||
    hay.includes("kiểm duyệt thủ công") ||
    hay.includes("không thể tải")
  )
}

function AiInsightBox({
  title,
  reason,
  evidence,
  aiResultJson,
  confidence,
  isFlagged,
  emptyFallback,
  sourceFields,
  embedded = false,
  defaultExpanded = false,
}: {
  title: string
  reason?: string | null
  evidence?: string | null
  aiResultJson?: string | null
  confidence?: number | null
  isFlagged: boolean
  emptyFallback?: string
  sourceFields?: AiSourceField[]
  embedded?: boolean
  defaultExpanded?: boolean
}) {
  const [expanded, setExpanded] = useState(defaultExpanded)

  const insight = useMemo(
    () =>
      parseAiModerationInsight({
        aiResultJson,
        reason,
        evidence,
        confidence,
        isFlagged,
        sourceFields,
      }),
    [aiResultJson, reason, evidence, confidence, isFlagged, sourceFields],
  )

  const hasExpandableDetails = Boolean(
    insight.confidencePct !== null ||
      insight.excerpts.length > 0 ||
      insight.showFullSummaryInDetail ||
      insight.categoryViLabels.length > 0,
  )

  const tone = isFlagged
    ? {
        box: "border-amber-300/90 bg-amber-50/45",
        icon: "bg-amber-100 text-amber-600 ring-1 ring-amber-300/80",
        toggle: "text-amber-800 hover:text-amber-950",
        detailBox: "border-amber-200/80 bg-white/90",
        bulletDot: "bg-amber-500",
        categoryPill: "border-amber-200/90 bg-amber-50 text-amber-800",
      }
    : {
        box: "border-sky-200/85 bg-[#F5F9FF]",
        icon: "bg-sky-100 text-blue-600 ring-1 ring-sky-200/90",
        toggle: "text-blue-700 hover:text-blue-900",
        detailBox: "border-sky-200/75 bg-white/90",
        bulletDot: "bg-sky-500",
        categoryPill: "border-sky-200/90 bg-sky-50 text-sky-800",
      }

  const inner = (
    <div className="space-y-2.5 text-xs">
      {/* Đầu thẻ: Biểu tượng khiên vàng cam / xanh + Trạng thái của tin */}
      <div className="flex items-center gap-2.5">
        <span
          className={`grid size-8 shrink-0 place-items-center rounded-lg ${tone.icon}`}
        >
          <SvgIcon className="size-4" strokeWidth={1.95}>
            <path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" />
            {isFlagged ? (
              <>
                <path d="M12 8v4" />
                <path d="M12 16h.01" />
              </>
            ) : (
              <path d="m9 12 2 2 4-4" />
            )}
          </SvgIcon>
        </span>

        <p className="font-display text-sm font-bold leading-snug text-slate-900">
          {title}
        </p>
      </div>

      {/* Nội dung chính màu chữ thông thường, tách ý ngắn gọn, không lặp & không dùng nhãn đỏ */}
      {isFlagged && insight.bullets.length > 0 ? (
        <div className="space-y-1.5 text-[13px] leading-relaxed text-slate-700">
          {insight.introLine && (
            <p className="font-medium text-slate-800">{insight.introLine}</p>
          )}
          <ul className="space-y-1 pl-0.5">
            {insight.bullets.map((item, idx) => (
              <li key={idx} className="flex items-start gap-2">
                <span
                  aria-hidden="true"
                  className={`mt-[7px] size-1.5 shrink-0 rounded-full ${tone.bulletDot}`}
                />
                <span>{item}</span>
              </li>
            ))}
          </ul>
        </div>
      ) : insight.summary ? (
        <p className="text-[13px] leading-relaxed text-slate-700">
          {insight.summary}
        </p>
      ) : emptyFallback ? (
        <p className="text-[13px] italic leading-relaxed text-slate-500">
          {emptyFallback}
        </p>
      ) : null}

      {/* Mục mở rộng: Độ tin cậy của AI + trích đoạn nội dung bị gắn cờ tô vàng nhạt */}
      {hasExpandableDetails && (
        <div className="pt-0.5">
          <button
            type="button"
            onClick={() => setExpanded((prev) => !prev)}
            aria-expanded={expanded}
            className={`inline-flex select-none items-center gap-1.5 text-xs font-semibold transition-colors cursor-pointer ${tone.toggle}`}
          >
            <svg
              viewBox="0 0 16 16"
              className={`size-3.5 shrink-0 transition-transform duration-200 ${
                expanded ? "rotate-90" : ""
              }`}
              fill="currentColor"
              aria-hidden="true"
            >
              <path d="M6 3.5 11.5 8 6 12.5V3.5Z" />
            </svg>
            <span>
              {expanded
                ? "Ẩn chi tiết phân tích của AI"
                : "Xem chi tiết phân tích của AI"}
            </span>
          </button>

          {expanded && (
            <div
              className={`mt-2 space-y-2.5 rounded-xl border p-3 text-xs text-slate-700 ${tone.detailBox}`}
            >
              {(insight.confidencePct !== null ||
                insight.categoryViLabels.length > 0) && (
                <div className="flex flex-wrap items-center justify-between gap-2">
                  {insight.confidencePct !== null && (
                    <span className="font-semibold text-slate-800 tabular-nums">
                      Độ tin cậy của AI · {insight.confidencePct}%
                    </span>
                  )}
                  {insight.categoryViLabels.length > 0 && (
                    <div className="flex flex-wrap items-center gap-1.5">
                      {insight.categoryViLabels.map((cat) => (
                        <span
                          key={cat}
                          className={`inline-flex items-center rounded-md border px-2 py-0.5 text-[11px] font-medium capitalize ${tone.categoryPill}`}
                        >
                          {cat}
                        </span>
                      ))}
                    </div>
                  )}
                </div>
              )}

              {insight.excerpts.length > 0 && (
                <div className="space-y-1.5 border-t border-slate-100 pt-2">
                  <p className="text-[11px] font-semibold text-slate-500">
                    Trích đoạn nội dung được AI lưu ý
                  </p>
                  <div className="space-y-1.5">
                    {insight.excerpts.map((ex) => (
                      <div
                        key={ex.label}
                        className="rounded-lg bg-slate-50/90 px-2.5 py-1.5 leading-relaxed text-slate-700"
                      >
                        <span className="font-semibold text-slate-800">
                          {ex.label}:{" "}
                        </span>
                        <span className="break-words">
                          {renderHighlightedExcerpt(
                            ex.text,
                            insight.highlightTerms,
                          )}
                        </span>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {insight.showFullSummaryInDetail && (
                <div className="space-y-1 border-t border-slate-100 pt-2">
                  <p className="text-[11px] font-semibold text-slate-500">
                    Nhận xét tổng hợp của AI
                  </p>
                  <p className="leading-relaxed text-slate-600">
                    {insight.summary}
                  </p>
                </div>
              )}
            </div>
          )}
        </div>
      )}
    </div>
  )

  if (embedded) return inner

  return (
    <div className={`rounded-2xl border p-3.5 ${tone.box}`}>
      {inner}
    </div>
  )
}

function ModerationFeedbackBlock({
  note,
  source = "admin",
  withTopDivider = false,
  dividerTone = "default",
}: {
  note: string
  source?: "admin" | "ai"
  withTopDivider?: boolean
  dividerTone?: "amber" | "default"
}) {
  const isAdmin = source === "admin"
  return (
    <div
      className={
        withTopDivider
          ? `border-t pt-2.5 ${
              dividerTone === "amber"
                ? "border-amber-200/80"
                : "border-slate-200/75"
            }`
          : undefined
      }
    >
      <div className="flex items-center gap-2 text-slate-900">
        <SvgIcon
          className={`size-4 shrink-0 ${
            isAdmin ? "text-sky-600" : "text-amber-600"
          }`}
        >
          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
          <path d="M13 8H7M17 12H7" />
        </SvgIcon>
        <span className="font-display text-[13px] font-bold">
          {isAdmin ? "Phản hồi từ nhà quản lý" : "Gợi ý chỉnh sửa của AI"}
        </span>
      </div>
      <p className="mt-1 text-[13px] leading-relaxed text-slate-700">{note}</p>
    </div>
  )
}

function JobModerationCard({
  job,
  processing,
  onView,
  onApprove,
  onAskDecision,
}: {
  job: ModerationJobDto
  processing: boolean
  onView: (job: ModerationJobDto) => void
  onApprove: (jobId: number) => void
  onAskDecision: (
    job: ModerationJobDto,
    type: "REJECTED" | "CHANGES_REQUESTED",
  ) => void
}) {
  const [imgFailed, setImgFailed] = useState(false)
  const statusInfo = getJobStatusInfo(job)
  const lifecycle = getJobLifecycleState(job)
  const isPending = statusInfo.key === "PENDING"
  const warningCount = job.recruiterWarningCount ?? 0
  const maxWarnings = job.maxJobRejectionWarnings ?? 5
  const isRecruiterBlocked = (job.recruiterAccountStatus || "").toUpperCase() === "BLOCKED"
  const [jobTypeLabel, jobTypeBadgeCls] = getJobTypeBadge(job.jobType)
  const scheduleSummary = getScheduleSummary(job)
  const parsedTitle = splitJobTitleTag(job.title)
  const salaryInfo = getSalaryCardInfo(job)
  const scheduleMetric = getPrimaryScheduleMetric(job, jobTypeLabel)
  const isSeriousFlag = isPolicyRiskAlert(
    job.aiModerationStatus,
    job.moderationReason,
    job.violationEvidence,
  )
  const showAiBox = Boolean(
    job.moderationReason || job.violationEvidence || isSeriousFlag || isPending,
  )
  const showRightPanel = showAiBox || Boolean(job.modNote)
  const rightPanelTone = isSeriousFlag
    ? "border-amber-300/90 bg-amber-50/45"
    : "border-sky-200/85 bg-[#F5F9FF]"

  return (
    <article className="group relative overflow-hidden rounded-2xl border border-slate-200/85 bg-white shadow-[0_6px_24px_-12px_rgba(15,23,42,0.08)] transition-all duration-200 hover:border-blue-300/80 hover:shadow-[0_18px_40px_-16px_rgba(37,99,235,0.16)]">
      {/* Thin Gradient Status Accent Top Bar */}
      <span
        aria-hidden="true"
        className={`block h-[3px] w-full bg-gradient-to-r ${
          STATUS_TOP_ACCENT[statusInfo.key] || "from-blue-400 to-indigo-400"
        }`}
      />

      <div className="p-4 sm:px-5 sm:py-4">
        {/* Header */}
        <div className="flex flex-col gap-2.5 border-b border-slate-100 pb-3 sm:flex-row sm:items-start sm:justify-between">
          <div className="flex min-w-0 items-start gap-3">
            <span
              className={`grid size-10 shrink-0 place-items-center rounded-xl text-sm font-bold ${vibrantAvatarTone(
                job.companyName,
              )}`}
            >
              {initials(job.companyName || "DN")}
            </span>

            <div className="min-w-0 flex-1">
              <div className="flex flex-wrap items-center gap-2">
                <h3 className="min-w-0">
                  <button
                    type="button"
                    onClick={() => onView(job)}
                    className="text-left font-display text-[17px] font-bold leading-snug text-slate-900 transition-colors hover:text-brand cursor-pointer"
                  >
                    {parsedTitle.title}
                  </button>
                </h3>
                {parsedTitle.tag && (
                  <span className="inline-flex items-center gap-1.5 rounded-lg border border-rose-200 bg-rose-50 px-2 py-0.5 text-xs font-semibold text-rose-700">
                    <span className="size-1.5 rounded-full bg-rose-500" />
                    {parsedTitle.tag}
                  </span>
                )}
              </div>

              <div className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs text-slate-500">
                <span className="font-semibold text-slate-800">
                  {job.companyName}
                </span>
                <span aria-hidden="true" className="text-slate-300">
                  •
                </span>
                <span>{formatDateTime(job.createdAtUtc)}</span>
                <span aria-hidden="true" className="text-slate-300">
                  •
                </span>
                <span className="rounded bg-slate-100 px-1.5 py-0.5 font-mono text-[11px] font-semibold text-slate-600">
                  #{job.id}
                </span>
              </div>
            </div>
          </div>

          <div className="flex shrink-0 flex-wrap items-center gap-1.5 self-start sm:justify-end">
            {lifecycle.lifecycleBadge && (
              <span
                className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs ${lifecycle.lifecycleBadge.badgeCls}`}
              >
                <span
                  className={`size-1.5 rounded-full ${lifecycle.lifecycleBadge.dotCls}`}
                />
                {lifecycle.lifecycleBadge.label}
              </span>
            )}
            {lifecycle.hiddenBadge && (
              <span
                className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs ${lifecycle.hiddenBadge.badgeCls}`}
              >
                <span
                  className={`size-1.5 rounded-full ${lifecycle.hiddenBadge.dotCls}`}
                />
                {lifecycle.hiddenBadge.label}
              </span>
            )}
            <span
              className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs ${statusInfo.badgeCls}`}
            >
              <span className={`size-1.5 rounded-full ${statusInfo.dotCls}`} />
              {statusInfo.label}
            </span>
          </div>
        </div>

        {/* Main 2-Column Content */}
        <div
          className={`mt-3 grid grid-cols-1 gap-3.5 ${
            showRightPanel ? "lg:grid-cols-[1.22fr_1fr]" : ""
          }`}
        >
          {/* Left Column: Highlight Bento Box + Clean Metadata Icons + Address + Description */}
          <div className="min-w-0 space-y-2.5">
            <div className="grid grid-cols-1 divide-y divide-blue-200/60 rounded-xl border border-blue-200/70 bg-gradient-to-r from-[#ECFDF5]/65 via-[#EFF6FF]/90 to-[#F4F7FF] px-3.5 py-2.5 sm:grid-cols-2 sm:divide-x sm:divide-y-0">
              <div className="flex items-center gap-2.5 pb-2 sm:pb-0 sm:pr-3.5">
                <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-white text-emerald-600 shadow-2xs ring-1 ring-emerald-200/80">
                  <SvgIcon className="size-[18px]" strokeWidth={1.8}>
                    <rect width="20" height="12" x="2" y="6" rx="2" />
                    <circle cx="12" cy="12" r="2.25" />
                    <path d="M6 12h.01M18 12h.01" />
                  </SvgIcon>
                </span>
                <div className="min-w-0">
                  <p className="text-[11px] font-medium text-slate-500">
                    {salaryInfo.label}
                  </p>
                  <p className="truncate font-display text-[15px] font-bold text-emerald-700 sm:text-base">
                    {salaryInfo.value}
                  </p>
                </div>
              </div>

              <div className="flex items-center gap-2.5 pt-2 sm:pt-0 sm:pl-3.5">
                <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-white text-brand shadow-2xs ring-1 ring-blue-200/80">
                  <SvgIcon className="size-[18px]" strokeWidth={1.8}>
                    <circle cx="12" cy="12" r="9" />
                    <path d="M12 7v5l3 2" />
                  </SvgIcon>
                </span>
                <div className="min-w-0">
                  <p className="text-[11px] font-medium text-slate-500">
                    {scheduleMetric.label}
                  </p>
                  <p className="truncate font-display text-[15px] font-bold text-[#0F1E54] sm:text-base">
                    {scheduleMetric.value}
                  </p>
                </div>
              </div>
            </div>

            {/* Metadata + Category & Job Type Pills */}
            <div className="space-y-1.5 px-0.5">
              <div className="flex flex-wrap items-center gap-x-3.5 gap-y-1 text-xs font-medium text-slate-700">
                {typeof job.vacancies === "number" && job.vacancies > 0 && (
                  <span className="inline-flex items-center gap-1.5">
                    <SvgIcon className="size-3.5 text-slate-400">
                      <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
                      <circle cx="9" cy="7" r="4" />
                      <path d="M22 21v-2a4 4 0 0 0-3-3.87" />
                      <path d="M16 3.13a4 4 0 0 1 0 7.75" />
                    </SvgIcon>
                    {job.vacancies} vị trí
                  </span>
                )}

                {scheduleSummary && (
                  <span className="inline-flex items-center gap-1.5">
                    <SvgIcon className="size-3.5 text-slate-400">
                      <path d="M8 2v4M16 2v4" />
                      <rect width="18" height="18" x="3" y="4" rx="2" />
                      <path d="M3 10h18" />
                    </SvgIcon>
                    {scheduleSummary}
                  </span>
                )}

                <span
                  className={`inline-flex items-center gap-1.5 ${
                    job.isRemote ? "font-semibold text-teal-700" : ""
                  }`}
                >
                  {job.isRemote ? (
                    <SvgIcon className="size-3.5 text-teal-600">
                      <circle cx="12" cy="12" r="9" />
                      <path d="M3.6 9h16.8M3.6 15h16.8" />
                      <path d="M11.5 3a17 17 0 0 0 0 18M12.5 3a17 17 0 0 1 0 18" />
                    </SvgIcon>
                  ) : (
                    <SvgIcon className="size-3.5 text-slate-400">
                      <path d="M4 21h16" />
                      <path d="M6 21V5a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v16" />
                      <path d="M9 21v-4h6v4" />
                      <path d="M10 8h.01M14 8h.01M10 12h.01M14 12h.01" />
                    </SvgIcon>
                  )}
                  {job.isRemote ? "Làm từ xa" : "Tại chỗ"}
                </span>
              </div>

              <div className="flex flex-wrap items-center gap-1.5">
                <span className="inline-flex items-center rounded-md bg-blue-50/90 px-2 py-0.5 text-[11px] font-semibold text-blue-700 ring-1 ring-blue-200/70">
                  {job.categoryName}
                </span>
                <span
                  className={`inline-flex items-center rounded-md px-2 py-0.5 text-[11px] font-semibold ${jobTypeBadgeCls}`}
                >
                  {jobTypeLabel}
                </span>
              </div>
            </div>

            <div className="space-y-1.5 border-t border-slate-100 px-0.5 pt-2">
              <p className="flex items-start gap-1.5 text-xs font-medium text-slate-700">
                <SvgIcon className="mt-0.5 size-3.5 shrink-0 text-slate-400">
                  <path d="M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0" />
                  <circle cx="12" cy="10" r="3" />
                </SvgIcon>
                <span>{job.address || "Chưa cập nhật địa chỉ"}</span>
              </p>

              <div className="flex items-start gap-3">
                <p className="line-clamp-2 flex-1 text-sm leading-relaxed text-slate-600">
                  {job.description || "Chưa có mô tả chi tiết."}
                </p>

                {job.coverImageUrl && !imgFailed && (
                  <button
                    type="button"
                    onClick={() => onView(job)}
                    className="group/img relative h-16 w-22 shrink-0 overflow-hidden rounded-xl border border-slate-200/80 bg-slate-100 cursor-pointer"
                    title="Nhấp để xem chi tiết tin"
                  >
                    <img
                      src={job.coverImageUrl}
                      alt={job.title}
                      onError={() => setImgFailed(true)}
                      className="size-full object-cover transition-transform duration-300 group-hover/img:scale-105"
                    />
                  </button>
                )}
              </div>
            </div>
          </div>

          {/* Right Column: Tinted Moderation + Manager Feedback Panel */}
          {showRightPanel && (
            <div
              className={`flex flex-col justify-between gap-2.5 rounded-xl border p-3.5 ${rightPanelTone}`}
            >
              {showAiBox && (
                <AiInsightBox
                  embedded
                  title={getJobAiPanelHeading(statusInfo.key)}
                  reason={job.moderationReason}
                  evidence={job.violationEvidence}
                  aiResultJson={job.aiModerationResultJson}
                  confidence={job.aiConfidenceScore}
                  isFlagged={isSeriousFlag}
                  sourceFields={[
                    { label: "Tiêu đề", text: job.title, fieldKey: "title" },
                    { label: "Địa chỉ", text: job.address, fieldKey: "address" },
                    { label: "Mô tả", text: job.description, fieldKey: "description" },
                  ]}
                  emptyFallback="Tin mới đăng đang chờ kiểm duyệt nội dung trước khi hiển thị công khai."
                />
              )}

              {job.modNote && (
                <ModerationFeedbackBlock
                  note={job.modNote}
                  source="admin"
                  withTopDivider={showAiBox}
                  dividerTone={isSeriousFlag ? "amber" : "default"}
                />
              )}
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="mt-3 flex flex-wrap items-center justify-between gap-2.5 border-t border-slate-100 pt-2.5">
          <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs font-medium text-slate-500">
            <span>NTD {job.recruiterId}</span>
            {warningCount > 0 && (
              <span
                className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-[11px] font-bold ${
                  warningCount >= maxWarnings - 1
                    ? "border-rose-200 bg-rose-50 text-rose-700"
                    : "border-amber-200 bg-amber-50 text-amber-800"
                }`}
                title="Số lần tin tuyển dụng của nhà tuyển dụng này bị từ chối thẳng (đủ 5 lần hệ thống tự động khóa tài khoản)"
              >
                <span>⚠️</span>
                <span>Cảnh cáo: {warningCount}/{maxWarnings}</span>
              </span>
            )}
            {isRecruiterBlocked && (
              <span className="inline-flex items-center gap-1 rounded-full border border-rose-300 bg-rose-100 px-2 py-0.5 text-[11px] font-bold text-rose-800">
                🔒 Tài khoản NTD đã khóa
              </span>
            )}
            {statusInfo.key === "REJECTED" && job.quotaRefunded && (
              <span className="inline-flex items-center gap-1 rounded-full border border-emerald-200 bg-emerald-50 px-2 py-0.5 text-[11px] font-semibold text-emerald-700">
                ✓ Đã hoàn quota
              </span>
            )}
            {job.expiredAtUtc && (
              <>
                <span aria-hidden="true" className="text-slate-300">
                  •
                </span>
                <span>Hết hạn {formatShortDate(job.expiredAtUtc)}</span>
              </>
            )}
          </div>

          <div className="ml-auto flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => onView(job)}
              className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200/90 bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 shadow-2xs transition hover:border-blue-200 hover:bg-blue-50/40 hover:text-brand cursor-pointer"
            >
              <SvgIcon className="size-3.5 text-slate-500">
                <path d="M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0" />
                <circle cx="12" cy="12" r="3" />
              </SvgIcon>
              <span>Chi tiết</span>
            </button>

            {!lifecycle.isInactive &&
              (isPending || statusInfo.key === "CHANGES_REQUESTED") && (
                <>
                  <button
                    type="button"
                    disabled={processing}
                    onClick={() => onAskDecision(job, "CHANGES_REQUESTED")}
                    className="inline-flex items-center gap-1 rounded-xl border border-sky-200/90 bg-sky-50/80 px-3 py-1.5 text-xs font-semibold text-sky-700 transition hover:bg-sky-100/80 cursor-pointer disabled:opacity-50"
                    title="Yêu cầu NTD chỉnh sửa lại tin (không hoàn quota, không ghi cảnh cáo)"
                  >
                    <SvgIcon className="size-3.5" strokeWidth={2}>
                      <path d="M12 20h9" />
                      <path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z" />
                    </SvgIcon>
                    <span>Yêu cầu chỉnh sửa</span>
                  </button>
                  <button
                    type="button"
                    disabled={processing}
                    onClick={() => onAskDecision(job, "REJECTED")}
                    className="inline-flex items-center rounded-xl border border-rose-200/80 bg-rose-50/70 px-3.5 py-1.5 text-xs font-semibold text-rose-600 transition hover:bg-rose-100/80 cursor-pointer disabled:opacity-50"
                  >
                    Từ chối
                  </button>
                  <button
                    type="button"
                    disabled={processing}
                    onClick={() => onApprove(job.id)}
                    className="inline-flex items-center gap-1.5 rounded-xl bg-brand px-4 py-1.5 text-xs font-semibold text-white shadow-xs transition hover:bg-[#1741b8] active:scale-[0.98] cursor-pointer disabled:opacity-50"
                  >
                    <SvgIcon className="size-3.5" strokeWidth={2.25}>
                      <path d="M20 6 9 17l-5-5" />
                    </SvgIcon>
                    <span>{processing ? "Đang duyệt..." : "Phê duyệt"}</span>
                  </button>
                </>
              )}

            {!lifecycle.isInactive &&
              (statusInfo.key === "APPROVED" ||
                statusInfo.key === "AUTO_APPROVED") && (
                <>
                  {statusInfo.key === "AUTO_APPROVED" && (
                    <button
                      type="button"
                      disabled={processing}
                      onClick={() => onAskDecision(job, "CHANGES_REQUESTED")}
                      className="inline-flex items-center gap-1 rounded-xl border border-sky-200/90 bg-sky-50/80 px-3 py-1.5 text-xs font-semibold text-sky-700 transition hover:bg-sky-100/80 cursor-pointer disabled:opacity-50"
                      title="Yêu cầu NTD chỉnh sửa lại tin (sau khi sửa sẽ chuyển thẳng cho Manager duyệt)"
                    >
                      <SvgIcon className="size-3.5" strokeWidth={2}>
                        <path d="M12 20h9" />
                        <path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z" />
                      </SvgIcon>
                      <span>Yêu cầu chỉnh sửa</span>
                    </button>
                  )}
                  <button
                    type="button"
                    disabled={processing}
                    onClick={() => onAskDecision(job, "REJECTED")}
                    className="inline-flex items-center rounded-xl px-3 py-1.5 text-xs font-semibold text-rose-600 transition hover:bg-rose-50 cursor-pointer disabled:opacity-50"
                  >
                    Gỡ tin
                  </button>
                </>
              )}

            {!lifecycle.isInactive && statusInfo.key === "REJECTED" && !job.quotaRefunded && (
              <button
                type="button"
                disabled={processing}
                onClick={() => onApprove(job.id)}
                className="inline-flex items-center gap-1.5 rounded-xl border border-emerald-200 bg-emerald-50/90 px-3.5 py-1.5 text-xs font-semibold text-emerald-700 shadow-2xs transition hover:bg-emerald-100 cursor-pointer disabled:opacity-50"
              >
                <SvgIcon className="size-3.5" strokeWidth={2.25}>
                  <path d="M20 6 9 17l-5-5" />
                </SvgIcon>
                <span>{processing ? "Đang xử lý..." : "Duyệt lại tin"}</span>
              </button>
            )}
          </div>
        </div>
      </div>
    </article>
  )
}

function PostModerationCard({
  post,
  toggling,
  onViewDetail,
  onApprove,
  onAskHide,
  onRestore,
}: {
  post: PostItemDto
  toggling: boolean
  onViewDetail: (post: PostItemDto) => void
  onApprove: (post: PostItemDto) => void
  onAskHide: (post: PostItemDto) => void
  onRestore: (post: PostItemDto) => void
}) {
  const [avatarFailed, setAvatarFailed] = useState(false)
  const role = formatRoleBadge(post.authorRole, post.authorId)
  const typeLabel = getPostTypeLabel(post.type)
  const statusInfo = getPostStatusInfo(post)
  const isPending = statusInfo.key === "PENDING"
  const modDetails = getPostModerationDetails(post)
  const isSeriousFlag = isPolicyRiskAlert(
    post.moderationStatus,
    modDetails.reason,
    modDetails.evidence,
  )
  const showAiBox = Boolean(
    modDetails.reason || modDetails.evidence || isPending,
  )

  return (
    <article className="group relative overflow-hidden rounded-2xl border border-slate-200/85 bg-white shadow-[0_6px_24px_-12px_rgba(15,23,42,0.08)] transition-all duration-200 hover:border-blue-300/80 hover:shadow-[0_18px_40px_-16px_rgba(37,99,235,0.16)]">
      <span
        aria-hidden="true"
        className={`block h-[3px] w-full bg-gradient-to-r ${
          STATUS_TOP_ACCENT[statusInfo.key] || "from-blue-400 to-indigo-400"
        }`}
      />

      <div className="p-4 sm:px-5 sm:py-4">
        {/* Header */}
        <div className="flex flex-col gap-2.5 border-b border-slate-100 pb-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex min-w-0 items-center gap-3">
            {post.authorAvatarUrl && !avatarFailed ? (
              <img
                src={post.authorAvatarUrl}
                alt={post.authorName}
                onError={() => setAvatarFailed(true)}
                className="size-10 shrink-0 rounded-xl border border-slate-200 object-cover"
              />
            ) : (
              <span
                className={`grid size-10 shrink-0 place-items-center rounded-xl text-xs font-bold text-white ${vibrantAvatarTone(
                  post.authorName,
                )}`}
              >
                {initials(post.authorName || "C")}
              </span>
            )}

            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <span className="truncate font-display text-sm font-bold text-slate-900">
                  {post.authorName}
                </span>
                <span
                  className={`inline-flex items-center rounded-lg border px-2 py-0.5 text-[11px] font-medium ${role.badgeClass}`}
                >
                  {role.label}
                </span>
              </div>
              <div className="mt-0.5 flex flex-wrap items-center gap-1.5 text-xs text-slate-500">
                <span>{formatDateTime(post.createdAtUtc)}</span>
                <span aria-hidden="true" className="text-slate-300">
                  •
                </span>
                <span className="rounded bg-slate-100 px-1.5 py-0.5 font-mono text-[11px] font-semibold text-slate-600">
                  #{post.id}
                </span>
              </div>
            </div>
          </div>

          <div className="flex shrink-0 flex-wrap items-center gap-2">
            <span
              className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-xs font-semibold ${typeLabel.badgeCls}`}
            >
              <span className={`size-1.5 rounded-full ${typeLabel.dotCls}`} />
              {typeLabel.label}
            </span>
            <span
              className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs ${statusInfo.badgeCls}`}
            >
              <span className={`size-1.5 rounded-full ${statusInfo.dotCls}`} />
              {statusInfo.label}
            </span>
          </div>
        </div>

        {/* Main Content */}
        <div
          className={`mt-3 grid grid-cols-1 gap-3.5 ${
            showAiBox ? "lg:grid-cols-[1.22fr_1fr]" : ""
          }`}
        >
          <div className="min-w-0 space-y-2.5">
            <p
              onClick={() => onViewDetail(post)}
              className="cursor-pointer whitespace-pre-line text-sm leading-relaxed text-slate-800 transition-colors hover:text-slate-950 sm:text-[15px]"
            >
              {getCleanPostText(post.content)}
            </p>

            {(() => {
              const postImages = getPostImageUrls(post)
              if (postImages.length === 0) return null
              return (
                <div className="flex flex-wrap gap-2">
                  {postImages.slice(0, 4).map((url, idx) => (
                    <button
                      key={`${url}-${idx}`}
                      type="button"
                      onClick={() => onViewDetail(post)}
                      className="group/img relative overflow-hidden rounded-xl border border-slate-200/80 bg-slate-50 cursor-pointer"
                      title="Nhấp để xem ảnh chi tiết"
                    >
                      <img
                        src={url}
                        alt={`Ảnh đính kèm bài viết ${idx + 1}`}
                        className="max-h-44 max-w-[220px] object-cover transition-transform duration-200 group-hover/img:scale-[1.03]"
                      />
                      {idx === 3 && postImages.length > 4 && (
                        <span className="absolute inset-0 grid place-items-center bg-slate-900/55 text-sm font-bold text-white">
                          +{postImages.length - 4}
                        </span>
                      )}
                    </button>
                  ))}
                </div>
              )
            })()}
          </div>

          {showAiBox && (
            <AiInsightBox
              title={getPostAiPanelHeading(statusInfo.key)}
              reason={modDetails.reason}
              evidence={modDetails.evidence}
              aiResultJson={post.aiModerationResultJson}
              confidence={modDetails.confidence}
              isFlagged={isSeriousFlag}
              sourceFields={[
                {
                  label: "Nội dung bài viết",
                  text: getCleanPostText(post.content),
                  fieldKey: "content",
                },
              ]}
              emptyFallback="Bài viết đang chờ ban quản lý kiểm duyệt theo quy chuẩn cộng đồng."
            />
          )}
        </div>

        {/* Footer */}
        <div className="mt-3 flex flex-wrap items-center justify-between gap-2.5 border-t border-slate-100 pt-2.5">
          <div className="flex items-center gap-3 text-xs font-medium text-slate-500">
            <span className="inline-flex items-center gap-1.5">
              <SvgIcon className="size-3.5 text-rose-500">
                <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
              </SvgIcon>
              <span>{post.likesCount ?? 0} thích</span>
            </span>
            <span aria-hidden="true" className="text-slate-300">
              •
            </span>
            <span className="inline-flex items-center gap-1.5">
              <SvgIcon className="size-3.5 text-slate-400">
                <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
              </SvgIcon>
              <span>{post.commentsCount ?? 0} bình luận</span>
            </span>
          </div>

          <div className="ml-auto flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => onViewDetail(post)}
              className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200/90 bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 shadow-2xs transition hover:border-blue-200 hover:bg-blue-50/40 hover:text-brand cursor-pointer"
            >
              <SvgIcon className="size-3.5 text-slate-500">
                <path d="M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0" />
                <circle cx="12" cy="12" r="3" />
              </SvgIcon>
              <span>Chi tiết bài viết</span>
            </button>

            {isPending && (
              <>
                <button
                  type="button"
                  disabled={toggling}
                  onClick={() => onAskHide(post)}
                  className="inline-flex items-center rounded-xl px-3 py-1.5 text-xs font-semibold text-rose-600 transition hover:bg-rose-50 cursor-pointer disabled:opacity-50"
                >
                  Từ chối / Ẩn
                </button>
                <button
                  type="button"
                  disabled={toggling}
                  onClick={() => onApprove(post)}
                  className="inline-flex items-center gap-1.5 rounded-xl bg-brand px-4 py-1.5 text-xs font-semibold text-white shadow-xs transition hover:bg-[#1741b8] active:scale-[0.98] cursor-pointer disabled:opacity-50"
                >
                  <SvgIcon className="size-3.5" strokeWidth={2.25}>
                    <path d="M20 6 9 17l-5-5" />
                  </SvgIcon>
                  <span>{toggling ? "Đang xử lý..." : "Phê duyệt"}</span>
                </button>
              </>
            )}

            {statusInfo.key === "HIDDEN" && (
              <button
                type="button"
                disabled={toggling}
                onClick={() => onRestore(post)}
                className="inline-flex items-center gap-1.5 rounded-xl border border-emerald-200 bg-emerald-50/90 px-3.5 py-1.5 text-xs font-semibold text-emerald-700 shadow-2xs transition hover:bg-emerald-100 cursor-pointer disabled:opacity-50"
              >
                <SvgIcon className="size-3.5" strokeWidth={2.25}>
                  <path d="M20 6 9 17l-5-5" />
                </SvgIcon>
                <span>{toggling ? "Đang xử lý..." : "Hiện lại bài"}</span>
              </button>
            )}

            {statusInfo.key === "APPROVED" && (
              <button
                type="button"
                disabled={toggling}
                onClick={() => onAskHide(post)}
                className="inline-flex items-center rounded-xl px-3 py-1.5 text-xs font-semibold text-rose-600 transition hover:bg-rose-50 cursor-pointer disabled:opacity-50"
              >
                Ẩn bài viết
              </button>
            )}
          </div>
        </div>
      </div>
    </article>
  )
}

function JobDetailModal({
  job,
  processing,
  onClose,
  onApprove,
  onAskDecision,
}: {
  job: ModerationJobDto
  processing: boolean
  onClose: () => void
  onApprove: (jobId: number) => void
  onAskDecision: (
    job: ModerationJobDto,
    type: "REJECTED" | "CHANGES_REQUESTED",
  ) => void
}) {
  const [imgFailed, setImgFailed] = useState(false)
  const statusInfo = getJobStatusInfo(job)
  const lifecycle = getJobLifecycleState(job)
  const warningCount = job.recruiterWarningCount ?? 0
  const maxWarnings = job.maxJobRejectionWarnings ?? 5
  const isRecruiterBlocked = (job.recruiterAccountStatus || "").toUpperCase() === "BLOCKED"
  const [jobTypeLabel, jobTypeBadgeCls] = getJobTypeBadge(job.jobType)
  const normType = normalizeJobType(job.jobType)
  const isFlagged = Boolean(
    job.violationEvidence || job.aiModerationStatus === "FLAGGED",
  )

  useBodyScrollLock(true)

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", onKey)
    return () => window.removeEventListener("keydown", onKey)
  }, [onClose])

  return (
    <div
      className="fixed inset-0 z-50 grid place-items-center overscroll-contain bg-slate-900/50 p-4 backdrop-blur-xs"
      role="dialog"
      aria-modal="true"
      aria-label="Chi tiết tin tuyển dụng"
      onMouseDown={(e) => e.target === e.currentTarget && onClose()}
    >
      <div className="flex max-h-[90vh] w-full max-w-2xl flex-col overflow-hidden rounded-[28px] bg-white shadow-2xl ring-1 ring-black/5">
        {/* Sticky Modal Header */}
        <div className="flex items-start justify-between gap-4 border-b border-slate-100 px-6 py-5">
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <span className="rounded-lg bg-slate-100 px-2 py-0.5 font-mono text-xs font-bold text-slate-700">
                #{job.id}
              </span>
              <span
                className={`inline-flex items-center rounded-lg px-2 py-0.5 text-xs font-semibold ${jobTypeBadgeCls}`}
              >
                {jobTypeLabel}
              </span>
              <span
                className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs ${statusInfo.badgeCls}`}
              >
                <span
                  className={`size-1.5 rounded-full ${statusInfo.dotCls}`}
                />
                {statusInfo.label}
              </span>
              {lifecycle.lifecycleBadge && (
                <span
                  className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs ${lifecycle.lifecycleBadge.badgeCls}`}
                >
                  <span
                    className={`size-1.5 rounded-full ${lifecycle.lifecycleBadge.dotCls}`}
                  />
                  {lifecycle.lifecycleBadge.label}
                </span>
              )}
              {lifecycle.hiddenBadge && (
                <span
                  className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs ${lifecycle.hiddenBadge.badgeCls}`}
                >
                  <span
                    className={`size-1.5 rounded-full ${lifecycle.hiddenBadge.dotCls}`}
                  />
                  {lifecycle.hiddenBadge.label}
                </span>
              )}
              {warningCount > 0 && (
                <span
                  className={`inline-flex items-center gap-1 rounded-full border px-2.5 py-0.5 text-xs font-bold ${
                    warningCount >= maxWarnings - 1
                      ? "border-rose-200 bg-rose-50 text-rose-700"
                      : "border-amber-200 bg-amber-50 text-amber-800"
                  }`}
                >
                  ⚠️ Cảnh cáo NTD: {warningCount}/{maxWarnings}
                </span>
              )}
              {isRecruiterBlocked && (
                <span className="inline-flex items-center gap-1 rounded-full border border-rose-300 bg-rose-100 px-2.5 py-0.5 text-xs font-bold text-rose-800">
                  🔒 Tài khoản NTD đã khóa
                </span>
              )}
            </div>
            <h2 className="mt-2 font-display text-xl font-bold leading-snug text-slate-900">
              {job.title}
            </h2>
            <p className="mt-1 text-xs font-medium text-slate-500">
              {job.companyName} · {job.categoryName} · Đăng lúc{" "}
              {formatDateTime(job.createdAtUtc)}
            </p>
          </div>

          <button
            type="button"
            onClick={onClose}
            className="grid size-8 shrink-0 place-items-center rounded-full text-slate-400 transition hover:bg-slate-100 hover:text-slate-800 cursor-pointer"
            aria-label="Đóng"
          >
            <svg
              viewBox="0 0 20 20"
              className="size-5"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
            >
              <path d="M5 5l10 10M15 5L5 15" />
            </svg>
          </button>
        </div>

        {/* Scrollable Body */}
        <div className="custom-scrollbar flex-1 space-y-5 overflow-y-auto px-6 py-5">
          {job.coverImageUrl && !imgFailed && (
            <div className="overflow-hidden rounded-2xl border border-slate-200/80 bg-slate-100">
              <img
                src={job.coverImageUrl}
                alt="Ảnh bìa tin cần kiểm duyệt"
                onError={() => setImgFailed(true)}
                className="max-h-60 w-full object-cover"
              />
            </div>
          )}

          {/* Quick Fact Grid */}
          <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
            <div className="rounded-xl border border-slate-200/70 bg-slate-50/70 p-3">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                Mức lương
              </p>
              <p className="mt-1 text-sm font-bold text-emerald-700">
                {job.salaryDisplay || "Thỏa thuận"}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200/70 bg-slate-50/70 p-3">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                Hình thức
              </p>
              <p className="mt-1 text-sm font-bold text-slate-800">
                {job.isRemote ? "Làm từ xa" : "Tại chỗ"}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200/70 bg-slate-50/70 p-3">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                Chỉ tiêu
              </p>
              <p className="mt-1 text-sm font-bold text-slate-800">
                {typeof job.vacancies === "number" && job.vacancies > 0
                  ? `${job.vacancies} người`
                  : "—"}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200/70 bg-slate-50/70 p-3">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                Mã NTD
              </p>
              <p className="mt-1 truncate font-mono text-xs font-bold text-slate-800">
                {job.recruiterId}
              </p>
            </div>
          </div>

          {/* Schedule Details by Job Type */}
          {normType === 3 && (
            <div className="rounded-xl border border-indigo-200/70 bg-indigo-50/50 p-3.5 text-sm">
              <p className="text-xs font-bold uppercase tracking-wider text-indigo-800">
                Thông tin dự án
              </p>
              <p className="mt-1 font-medium text-slate-800">
                Hạn bàn giao:{" "}
                {job.deadline
                  ? new Date(job.deadline).toLocaleString("vi-VN")
                  : "—"}{" "}
                · Chỉ tiêu: {job.vacancies ?? "—"}
              </p>
            </div>
          )}

          {normType === 2 &&
            job.recurringShifts &&
            job.recurringShifts.length > 0 && (
              <div>
                <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">
                  Lịch làm việc định kỳ
                </h3>
                <div className="mt-2 grid gap-2">
                  {job.recurringShifts.map((r) => (
                    <div
                      key={r.id}
                      className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-200/80 bg-slate-50/70 px-3.5 py-2.5 text-xs"
                    >
                      <span className="font-bold text-slate-900">
                        {r.shiftName}
                      </span>
                      <span className="font-medium text-slate-700">
                        {formatDaysOfWeekVi(r.daysOfWeek)} ·{" "}
                        {r.startTime.slice(0, 5)}–{r.endTime.slice(0, 5)}
                      </span>
                      <span className="text-slate-500">
                        {r.startDate} → {r.endDate} ·{" "}
                        <strong className="text-slate-800">
                          {r.vacancies} người
                        </strong>
                      </span>
                    </div>
                  ))}
                </div>
              </div>
            )}

          {normType === 1 && job.timeSlots && job.timeSlots.length > 0 && (
            <div>
              <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">
                Danh sách ca làm việc
              </h3>
              <div className="mt-2 grid gap-2 sm:grid-cols-2">
                {job.timeSlots.map((s) => (
                  <div
                    key={s.id}
                    className="flex items-center justify-between gap-2 rounded-xl border border-slate-200/80 bg-slate-50/70 px-3.5 py-2 text-xs"
                  >
                    <span className="font-semibold text-slate-800">
                      {s.workDate} · {s.startTime.slice(0, 5)}–
                      {s.endTime.slice(0, 5)}
                    </span>
                    <span className="rounded-md bg-white px-2 py-0.5 font-bold text-slate-700 ring-1 ring-slate-200">
                      {s.vacancies} người
                    </span>
                  </div>
                ))}
              </div>
            </div>
          )}

          <div>
            <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">
              Địa chỉ làm việc
            </h3>
            <p className="mt-1 text-sm font-medium text-slate-800">
              {job.address}
            </p>
          </div>

          <div>
            <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">
              Mô tả công việc
            </h3>
            <p className="mt-1.5 whitespace-pre-line text-sm leading-relaxed text-slate-700">
              {job.description || "Chưa có mô tả."}
            </p>
          </div>

          <div>
            <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">
              Yêu cầu ứng viên
            </h3>
            <p className="mt-1.5 whitespace-pre-line text-sm leading-relaxed text-slate-700">
              {job.requirements || "Không có yêu cầu đặc biệt."}
            </p>
          </div>

          <AiInsightBox
            title={getJobAiPanelHeading(statusInfo.key)}
            reason={
              job.moderationReason ||
              "Không phát hiện vi phạm theo các quy tắc kiểm duyệt đang bật."
            }
            evidence={job.violationEvidence}
            aiResultJson={job.aiModerationResultJson}
            confidence={job.aiConfidenceScore}
            isFlagged={isFlagged}
            sourceFields={[
              { label: "Tiêu đề", text: job.title, fieldKey: "title" },
              { label: "Địa chỉ", text: job.address, fieldKey: "address" },
              { label: "Mô tả", text: job.description, fieldKey: "description" },
            ]}
          />

          {job.modNote && (
            <div className="rounded-2xl border border-slate-200/85 bg-slate-50/80 p-3.5">
              <ModerationFeedbackBlock note={job.modNote} source="admin" />
            </div>
          )}
        </div>

        {/* Sticky Modal Footer */}
        <div className="flex flex-wrap items-center justify-end gap-2.5 border-t border-slate-100 bg-slate-50/70 px-6 py-4">
          {lifecycle.isInactive ? (
            <span className="mr-auto text-xs font-medium text-slate-500">
              {lifecycle.isClosed
                ? "Tin tuyển dụng đã đóng — không thể duyệt lại hoặc gỡ tin."
                : lifecycle.isExpired
                  ? "Tin tuyển dụng đã hết hạn — không thể duyệt lại hoặc gỡ tin."
                  : "Tin đang ở trạng thái Bản nháp — chưa gửi kiểm duyệt."}
            </span>
          ) : (
            <>
              {(statusInfo.key === "PENDING" ||
                statusInfo.key === "CHANGES_REQUESTED" ||
                statusInfo.key === "AUTO_APPROVED") && (
                <Button
                  variant="ghost"
                  disabled={processing}
                  className="!border !border-sky-200 !bg-sky-50/80 !text-sky-700 hover:!bg-sky-100"
                  onClick={() => onAskDecision(job, "CHANGES_REQUESTED")}
                >
                  Yêu cầu chỉnh sửa
                </Button>
              )}
              {(statusInfo.key === "PENDING" ||
                statusInfo.key === "CHANGES_REQUESTED" ||
                statusInfo.key === "APPROVED" ||
                statusInfo.key === "AUTO_APPROVED") && (
                <Button
                  variant="ghost"
                  disabled={processing}
                  className="!text-rose-600 hover:!bg-rose-50"
                  onClick={() => onAskDecision(job, "REJECTED")}
                >
                  {statusInfo.key === "APPROVED" ||
                  statusInfo.key === "AUTO_APPROVED"
                    ? "Gỡ tin"
                    : "Từ chối"}
                </Button>
              )}
              {(statusInfo.key === "PENDING" ||
                statusInfo.key === "CHANGES_REQUESTED" ||
                (statusInfo.key === "REJECTED" && !job.quotaRefunded)) && (
                <Button disabled={processing} onClick={() => onApprove(job.id)}>
                  {processing
                    ? "Đang xử lý..."
                    : statusInfo.key === "REJECTED"
                      ? "Duyệt lại tin"
                      : "Phê duyệt tin"}
                </Button>
              )}
              {statusInfo.key === "REJECTED" && job.quotaRefunded && (
                <span className="mr-auto text-xs font-medium text-slate-500">
                  Tin đã bị từ chối thẳng và đã hoàn quota cho NTD — không thể duyệt lại.
                </span>
              )}
            </>
          )}
        </div>
      </div>
    </div>
  )
}

function PostDetailModal({
  post,
  comments,
  loadingComments,
  toggling,
  onClose,
  onApprove,
  onAskHide,
  onRestore,
}: {
  post: PostItemDto
  comments: CommentDto[]
  loadingComments: boolean
  toggling: boolean
  onClose: () => void
  onApprove: (post: PostItemDto) => void
  onAskHide: (post: PostItemDto) => void
  onRestore: (post: PostItemDto) => void
}) {
  const mod = getPostModerationDetails(post)
  const statusInfo = getPostStatusInfo(post)
  const role = formatRoleBadge(post.authorRole, post.authorId)
  const typeLabel = getPostTypeLabel(post.type)
  const isFlagged = Boolean(
    mod.evidence ||
      post.moderationStatus === "FLAGGED" ||
      statusInfo.key === "PENDING",
  )

  useBodyScrollLock(true)

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", onKey)
    return () => window.removeEventListener("keydown", onKey)
  }, [onClose])

  return (
    <div
      className="fixed inset-0 z-50 grid place-items-center overscroll-contain bg-slate-900/50 p-4 backdrop-blur-xs"
      role="dialog"
      aria-modal="true"
      aria-label="Chi tiết bài viết"
      onMouseDown={(e) => e.target === e.currentTarget && onClose()}
    >
      <div className="flex max-h-[90vh] w-full max-w-2xl flex-col overflow-hidden rounded-[28px] bg-white shadow-2xl ring-1 ring-black/5">
        <div className="flex items-start justify-between gap-4 border-b border-slate-100 px-6 py-5">
          <div className="flex min-w-0 items-center gap-3">
            <span
              className={`grid size-10 shrink-0 place-items-center rounded-xl text-sm font-bold ${avatarTone(post.authorName)}`}
            >
              {initials(post.authorName || "C")}
            </span>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="truncate font-display text-base font-bold text-slate-900">
                  {post.authorName}
                </h2>
                <span
                  className={`rounded-md border px-2 py-0.5 text-[11px] font-semibold ${role.badgeClass}`}
                >
                  {role.label}
                </span>
                <span
                  className={`rounded-md border px-2 py-0.5 text-[11px] font-semibold ${typeLabel.badgeCls}`}
                >
                  {typeLabel.label}
                </span>
              </div>
              <p className="mt-0.5 text-xs font-medium text-slate-500">
                #{post.id} · {formatDateTime(post.createdAtUtc)}
              </p>
            </div>
          </div>

          <button
            type="button"
            onClick={onClose}
            className="grid size-8 shrink-0 place-items-center rounded-full text-slate-400 transition hover:bg-slate-100 hover:text-slate-800 cursor-pointer"
            aria-label="Đóng"
          >
            <svg
              viewBox="0 0 20 20"
              className="size-5"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
            >
              <path d="M5 5l10 10M15 5L5 15" />
            </svg>
          </button>
        </div>

        <div className="custom-scrollbar flex-1 space-y-4 overflow-y-auto px-6 py-5">
          <div className="whitespace-pre-line text-sm leading-relaxed text-slate-900">
            {getCleanPostText(post.content)}
          </div>

          {(() => {
            const postImages = getPostImageUrls(post)
            if (postImages.length === 0) return null
            return (
              <div
                className={`grid gap-2.5 ${
                  postImages.length > 1 ? "sm:grid-cols-2" : "grid-cols-1"
                }`}
              >
                {postImages.map((url, idx) => (
                  <a
                    key={`${url}-${idx}`}
                    href={url}
                    target="_blank"
                    rel="noreferrer"
                    className="block overflow-hidden rounded-2xl border border-slate-200 bg-slate-50"
                    title="Mở ảnh kích thước gốc"
                  >
                    <img
                      src={url}
                      alt={`Ảnh đính kèm ${idx + 1}`}
                      className="max-h-80 w-full object-contain bg-slate-50"
                    />
                  </a>
                ))}
              </div>
            )
          })()}

          {(mod.reason || mod.evidence || statusInfo.key === "PENDING") && (
            <AiInsightBox
              title={getPostAiPanelHeading(statusInfo.key)}
              reason={mod.reason}
              evidence={mod.evidence}
              aiResultJson={post.aiModerationResultJson}
              confidence={mod.confidence}
              isFlagged={isFlagged}
              sourceFields={[
                {
                  label: "Nội dung bài viết",
                  text: getCleanPostText(post.content),
                  fieldKey: "content",
                },
              ]}
              emptyFallback="Bài viết đang chờ ban quản lý kiểm duyệt theo quy chuẩn cộng đồng."
            />
          )}

          <div className="border-t border-slate-100 pt-4">
            <h3 className="mb-3 text-xs font-bold uppercase tracking-wider text-slate-400">
              Bình luận ({comments.length})
            </h3>
            {loadingComments ? (
              <p className="py-2 text-xs italic text-slate-500">
                Đang tải bình luận...
              </p>
            ) : comments.length === 0 ? (
              <p className="py-2 text-xs italic text-slate-400">
                Chưa có bình luận nào cho bài viết này.
              </p>
            ) : (
              <div className="max-h-60 space-y-2.5 overflow-y-auto pr-1 custom-scrollbar">
                {comments.map((c) => (
                  <div
                    key={c.id}
                    className="rounded-xl border border-slate-200/70 bg-slate-50/80 p-3 text-xs"
                  >
                    <div className="mb-1 flex items-center justify-between gap-2">
                      <span className="font-bold text-slate-900">
                        {c.authorName}
                      </span>
                      <span className="text-[11px] text-slate-400">
                        {formatDateTime(c.createdAtUtc)}
                      </span>
                    </div>
                    <p className="text-slate-700 leading-relaxed">
                      {c.content}
                    </p>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-end gap-2.5 border-t border-slate-100 bg-slate-50/70 px-6 py-4">
          {statusInfo.key === "PENDING" && (
            <>
              <Button
                variant="ghost"
                disabled={toggling}
                className="!text-rose-600 hover:!bg-rose-50"
                onClick={() => onAskHide(post)}
              >
                Từ chối / Ẩn bài
              </Button>
              <Button disabled={toggling} onClick={() => onApprove(post)}>
                {toggling ? "Đang xử lý..." : "Phê duyệt bài"}
              </Button>
            </>
          )}
          {statusInfo.key === "HIDDEN" && (
            <Button disabled={toggling} onClick={() => onRestore(post)}>
              {toggling ? "Đang xử lý..." : "Hiện lại bài"}
            </Button>
          )}
          {statusInfo.key === "APPROVED" && (
            <Button
              variant="ghost"
              disabled={toggling}
              className="!text-rose-600 hover:!bg-rose-50"
              onClick={() => onAskHide(post)}
            >
              Ẩn bài viết
            </Button>
          )}
        </div>
      </div>
    </div>
  )
}

function StatusFilterStrip<T extends string>({
  items,
  activeValue,
  onSelect,
}: {
  items: Array<{
    key: T
    label: string
    count: number
    dotCls?: string
    pulseDot?: boolean
    activeBorderCls: string
    activeGradCls: string
    activeShadowCls: string
    activeBadgeCls: string
    idleCls: string
    idleBadgeCls: string
  }>
  activeValue: T
  onSelect: (val: T) => void
}) {
  return (
    <div className="flex min-w-0 flex-1 flex-wrap items-center gap-2">
      {items.map((item) => {
        const active = activeValue === item.key
        return (
          <button
            key={item.key}
            type="button"
            onClick={() => onSelect(item.key)}
            aria-pressed={active}
            className={`relative inline-flex shrink-0 select-none items-center overflow-hidden whitespace-nowrap rounded-xl border px-3 py-1.5 text-[13px] font-semibold transition-[border-color,color,box-shadow,transform,background-color] duration-200 ease-out active:scale-[0.98] cursor-pointer ${
              active
                ? `${item.activeBorderCls} text-white ${item.activeShadowCls}`
                : `border-slate-200/80 bg-white/95 text-slate-700 shadow-[0_1px_2px_rgba(15,23,42,0.03)] ${item.idleCls}`
            }`}
          >
            <span
              aria-hidden="true"
              className={`pointer-events-none absolute inset-0 bg-gradient-to-r transition-opacity duration-200 ease-out ${item.activeGradCls} ${
                active ? "opacity-100" : "opacity-0"
              }`}
            />
            <span className="relative z-10 inline-flex items-center gap-1.5">
              {item.dotCls && (
                <span
                  className={`size-2 shrink-0 rounded-full transition-colors duration-200 ${
                    active ? "bg-white" : item.dotCls
                  } ${item.pulseDot && item.count > 0 && !active ? "animate-pulse" : ""}`}
                />
              )}
              <span>{item.label}</span>
              <span
                className={`min-w-[24px] rounded-full px-1.5 py-0.5 text-center text-[11px] font-bold leading-tight tabular-nums ring-1 ring-inset transition-colors duration-200 ${
                  active ? `${item.activeBadgeCls} ring-white/40` : item.idleBadgeCls
                }`}
              >
                {item.count}
              </span>
            </span>
          </button>
        )
      })}
    </div>
  )
}

function FilterToolbarHeader<T extends string>({
  items,
  activeValue,
  onSelect,
  refreshing = false,
}: {
  items: Array<{
    key: T
    label: string
    count: number
    dotCls?: string
    pulseDot?: boolean
    activeBorderCls: string
    activeGradCls: string
    activeShadowCls: string
    activeBadgeCls: string
    idleCls: string
    idleBadgeCls: string
  }>
  activeValue: T
  onSelect: (val: T) => void
  refreshing?: boolean
}) {
  return (
    <div className="relative rounded-t-2xl border-b border-sky-100/90 bg-gradient-to-r from-[#EFF6FF] via-[#F7FBFF] to-[#EEF5FF] px-3.5 py-2.5 sm:px-4">
      <StatusFilterStrip
        items={items}
        activeValue={activeValue}
        onSelect={onSelect}
      />
      <span
        aria-hidden="true"
        className={`pointer-events-none absolute inset-x-0 bottom-0 h-[2px] bg-gradient-to-r from-sky-400 via-blue-500 to-indigo-400 transition-opacity duration-200 ${
          refreshing ? "opacity-80 animate-pulse" : "opacity-0"
        }`}
      />
    </div>
  )
}

function FilterSearchInput({
  value,
  onChange,
  placeholder,
}: {
  value: string
  onChange: (val: string) => void
  placeholder: string
}) {
  return (
    <div className="group relative flex-1">
      <div className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-3.5 text-blue-400 transition-colors group-hover:text-blue-500 group-focus-within:text-blue-600">
        <SvgIcon className="size-4" strokeWidth={2}>
          <circle cx="11" cy="11" r="8" />
          <path d="m21 21-4.3-4.3" />
        </SvgIcon>
      </div>
      <input
        type="text"
        placeholder={placeholder}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        className="h-11 w-full rounded-xl border border-blue-100/95 bg-[#F8FBFF] pl-10 pr-9 text-sm text-slate-900 placeholder:text-slate-400 transition-all hover:border-blue-200 hover:bg-white focus:border-blue-400 focus:bg-white focus:outline-none focus:ring-4 focus:ring-blue-500/12"
      />
      {value && (
        <button
          type="button"
          onClick={() => onChange("")}
          className="absolute inset-y-0 right-0 flex items-center pr-2.5 cursor-pointer"
          title="Xóa tìm kiếm"
        >
          <span className="grid size-5 place-items-center rounded-full bg-blue-100/90 text-blue-600 transition hover:bg-blue-200 hover:text-blue-800">
            <SvgIcon className="size-3" strokeWidth={2.4}>
              <path d="M18 6 6 18" />
              <path d="m6 6 12 12" />
            </SvgIcon>
          </span>
        </button>
      )}
    </div>
  )
}

/* ==================== MAIN COMPONENT ==================== */

export default function Jobs({ notificationJobId = 0 }: { notificationJobId?: number }) {
  const [mainTab, setMainTab] = useState<"jobs" | "posts">("jobs")

  // Phần 1: Tin tuyển dụng
  const [jobs, setJobs] = useState<ModerationJobDto[]>([])
  const [loadingJobs, setLoadingJobs] = useState(true)
  const [refreshingJobs, setRefreshingJobs] = useState(false)
  const [jobsError, setJobsError] = useState<string | null>(null)
  const jobsCacheRef = useRef<Record<string, ModerationJobDto[]>>({})
  const hasLoadedJobsOnceRef = useRef(false)
  const jobsRequestSeqRef = useRef(0)
  const jobsAbortRef = useRef<AbortController | null>(null)
  const [dbJobCounts, setDbJobCounts] = useState({
    all: 0,
    pending: 0,
    approved: 0,
    changes: 0,
    rejected: 0,
  })

  const [jobFilter, setJobFilter] = useState<JobStatusFilter>("PENDING")
  const [jobTypeFilter, setJobTypeFilter] = useState<JobTypeFilter>("")
  const [jobSearch, setJobSearch] = useState("")
  const [debouncedJobSearch, setDebouncedJobSearch] = useState("")
  const [viewingJob, setViewingJob] = useState<ModerationJobDto | null>(null)
  const [askJob, setAskJob] = useState<null | {
    job: ModerationJobDto
    type: "REJECTED" | "CHANGES_REQUESTED"
  }>(null)
  const [confirmApproveJob, setConfirmApproveJob] = useState<ModerationJobDto | null>(null)
  const [processingJobId, setProcessingJobId] = useState<number | null>(null)

  // Phần 2: Bài viết cộng đồng
  const [posts, setPosts] = useState<PostItemDto[]>([])
  const [loadingPosts, setLoadingPosts] = useState(false)
  const [postsError, setPostsError] = useState<string | null>(null)
  const [postStatusFilter, setPostStatusFilter] =
    useState<PostStatusFilter>("PENDING")
  const [postTypeFilter, setPostTypeFilter] = useState<string>("")
  const [postSearch, setPostSearch] = useState("")
  const [viewingPost, setViewingPost] = useState<PostItemDto | null>(null)
  const [postComments, setPostComments] = useState<CommentDto[]>([])
  const [loadingComments, setLoadingComments] = useState(false)
  const [hidingPost, setHidingPost] = useState<PostItemDto | null>(null)
  const [confirmPostAction, setConfirmPostAction] = useState<null | {
    post: PostItemDto
    mode: "approve" | "restore"
  }>(null)
  const [togglingPostId, setTogglingPostId] = useState<number | null>(null)

  // Toast thông báo nổi
  const [toast, setToast] = useState<{
    type: "success" | "reject"
    title: string
    detail?: string
  } | null>(null)

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedJobSearch(jobSearch.trim()), 280)
    return () => clearTimeout(timer)
  }, [jobSearch])

  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), 5000)
    return () => clearTimeout(timer)
  }, [toast])

  const jobTypeOptions: DropdownOption<JobTypeFilter>[] = useMemo(
    () => [
      { value: "", label: "Mọi loại hình" },
      { value: "1", label: "Theo ca cụ thể", dotColor: "bg-amber-500" },
      { value: "2", label: "Part-time định kỳ", dotColor: "bg-emerald-500" },
      { value: "3", label: "Dự án / Freelance", dotColor: "bg-violet-500" },
    ],
    [],
  )

  // ==================== API PHẦN 1: TIN TUYỂN DỤNG ====================
  const jobsApiStatus = jobFilter && jobFilter !== "AUTO" ? jobFilter : ""

  // A notification can point outside the current filter or the first 50 results.
  useEffect(() => {
    if (!Number.isSafeInteger(notificationJobId) || notificationJobId < 1) return
    const controller = new AbortController()
    setMainTab("jobs")
    setViewingJob(null)
    setAskJob(null)
    setConfirmApproveJob(null)
    setViewingPost(null)
    const openNotificationJob = async () => {
      try {
        const { data } = await apiClient.get<{ items: ModerationJobDto[] }>("/moderation/jobs", {
          signal: controller.signal,
          params: { jobId: notificationJobId, limit: 1 },
        })
        if (controller.signal.aborted) return
        const job = data.items.find(item => item.id === notificationJobId)
        if (job) setViewingJob(job)
        else setToast({ type: "reject", title: "Tin không còn trong danh sách kiểm duyệt." })
      } catch (error) {
        if (!controller.signal.aborted) {
          setToast({ type: "reject", title: getErrorMessage(error) || "Không thể mở tin kiểm duyệt. Vui lòng thử lại." })
        }
      } finally {
        if (!controller.signal.aborted && new URLSearchParams(window.location.search).get("jobId") === String(notificationJobId)) {
          navigate("/manager/jobs", true)
        }
      }
    }
    void openNotificationJob()
    return () => controller.abort()
  }, [notificationJobId])

  const loadJobs = useCallback(async (opts?: { forceSilent?: boolean }) => {
    const cacheKey = `${jobsApiStatus || "ALL"}|${debouncedJobSearch}`
    const cached = jobsCacheRef.current[cacheKey]
    const reqSeq = ++jobsRequestSeqRef.current

    jobsAbortRef.current?.abort()
    const controller = new AbortController()
    jobsAbortRef.current = controller

    if (cached) {
      setJobs(cached)
      setLoadingJobs(false)
      setRefreshingJobs(true)
    } else if (!hasLoadedJobsOnceRef.current && !opts?.forceSilent) {
      setLoadingJobs(true)
    } else {
      setRefreshingJobs(true)
    }
    setJobsError(null)

    try {
      const { data } = await apiClient.get<{
        items: ModerationJobDto[]
        counts: {
          all: number
          pending: number
          approved: number
          changes: number
          rejected: number
        }
      }>("/moderation/jobs", {
        signal: controller.signal,
        params: {
          status: jobsApiStatus || undefined,
          search: debouncedJobSearch || undefined,
          limit: !jobsApiStatus ? 100 : 50,
        },
      })
      if (reqSeq !== jobsRequestSeqRef.current) return

      const freshItems = data.items || []
      jobsCacheRef.current[cacheKey] = freshItems

      // Nếu vừa tải toàn bộ (<= 100 tin), làm ấm luôn cache cho từng tab trạng thái để chuyển tab tức thì
      if (!jobsApiStatus && data.counts && freshItems.length >= data.counts.all) {
        const searchSuffix = `|${debouncedJobSearch}`
        jobsCacheRef.current[`PENDING${searchSuffix}`] = freshItems.filter(
          (j) => getJobStatusInfo(j).key === "PENDING",
        )
        jobsCacheRef.current[`CHANGES_REQUESTED${searchSuffix}`] = freshItems.filter(
          (j) => getJobStatusInfo(j).key === "CHANGES_REQUESTED",
        )
        jobsCacheRef.current[`APPROVED${searchSuffix}`] = freshItems.filter(
          (j) => getJobStatusInfo(j).key === "APPROVED",
        )
        jobsCacheRef.current[`REJECTED${searchSuffix}`] = freshItems.filter(
          (j) => getJobStatusInfo(j).key === "REJECTED",
        )
      }

      hasLoadedJobsOnceRef.current = true
      setJobs(freshItems)
      setViewingJob((prev) =>
        prev ? freshItems.find((item) => item.id === prev.id) ?? prev : null,
      )
      if (data.counts) {
        setDbJobCounts(data.counts)
      }
    } catch (err: unknown) {
      if (
        controller.signal.aborted ||
        reqSeq !== jobsRequestSeqRef.current
      ) {
        return
      }
      setJobsError(
        getErrorMessage(err) || "Không thể tải danh sách tin tuyển dụng.",
      )
    } finally {
      if (reqSeq === jobsRequestSeqRef.current) {
        setLoadingJobs(false)
        setRefreshingJobs(false)
      }
    }
  }, [jobsApiStatus, debouncedJobSearch])

  useEffect(() => {
    loadJobs()
    return () => {
      jobsAbortRef.current?.abort()
    }
  }, [loadJobs])

  const handleDecideJob = async (
    jobId: number,
    decision: "APPROVED" | "REJECTED" | "CHANGES_REQUESTED",
    note = "",
  ) => {
    setProcessingJobId(jobId)
    try {
      const { data } = await apiClient.patch<{
        message?: string
        quotaRefunded?: boolean
        refundedQuotaType?: string | null
        warningIssued?: boolean
        warningCount?: number
        maxWarnings?: number
        accountLocked?: boolean
      }>(`/moderation/jobs/${jobId}/decision`, {
        decision,
        note: note.trim() || undefined,
      })

      if (decision === "APPROVED") {
        setToast({
          type: "success",
          title: "Đã phê duyệt tin tuyển dụng",
          detail:
            data?.message ||
            "Trạng thái tin đã được cập nhật và gửi thông báo tới nhà tuyển dụng.",
        })
      } else if (decision === "CHANGES_REQUESTED") {
        setToast({
          type: "success",
          title: "Đã gửi yêu cầu chỉnh sửa tin tuyển dụng",
          detail:
            data?.message ||
            "Không hoàn quota — nhà tuyển dụng đã nhận thông báo để chỉnh sửa và gửi duyệt lại.",
        })
      } else {
        const w = data?.warningCount
        const maxW = data?.maxWarnings ?? 5
        setToast({
          type: "reject",
          title: data?.accountLocked
            ? `Đã từ chối thẳng & KHÓA tài khoản NTD (${w ?? maxW}/${maxW})`
            : data?.warningIssued
              ? `Đã từ chối thẳng & Cảnh cáo lần ${w}/${maxW}`
              : "Đã gỡ / từ chối tin tuyển dụng",
          detail:
            data?.message ||
            (note
              ? `Lý do: ${note}`
              : "Trạng thái tin đã được cập nhật và gửi thông báo tới nhà tuyển dụng."),
        })
      }
      void actions.fetchNotifications()

      setViewingJob(null)
      setAskJob(null)
      jobsCacheRef.current = {}
      await loadJobs({ forceSilent: true })
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi xử lý tin tuyển dụng",
        detail:
          getErrorMessage(err) || "Không thể cập nhật quyết định kiểm duyệt.",
      })
    } finally {
      setProcessingJobId(null)
    }
  }

  // ==================== API PHẦN 2: BÀI VIẾT CỘNG ĐỒNG ====================
  const loadPosts = useCallback(async () => {
    setLoadingPosts(true)
    setPostsError(null)
    try {
      const { data } = await apiClient.get<{ items: PostItemDto[] }>(
        "/community/posts",
        {
          params: { limit: 50 },
        },
      )
      const freshPosts = data.items || []
      setPosts(freshPosts)
      setViewingPost((prev) =>
        prev ? freshPosts.find((item) => item.id === prev.id) ?? prev : null,
      )
    } catch (err: unknown) {
      setPostsError(
        getErrorMessage(err) || "Không thể tải danh sách bài viết cộng đồng.",
      )
    } finally {
      setLoadingPosts(false)
    }
  }, [])

  useEffect(() => {
    loadPosts()
  }, [loadPosts])

  useEffect(() => {
    const unsub = onRealtimeNotification((evt) => {
      const payload = (evt.payload ?? {}) as Record<string, unknown>
      const target = String(payload.target ?? "").toLowerCase()
      const notifType = String(evt.notificationType ?? "").toUpperCase()
      if (target === "job" || notifType === "JOB_MODERATION") {
        jobsCacheRef.current = {}
        void loadJobs({ forceSilent: true })
        const updatedJobId = Number(payload.jobId)
        if (updatedJobId) {
          const statusCode = String(payload.status ?? "").toUpperCase()
          const isOpenJob =
            (viewingJob && viewingJob.id === updatedJobId) ||
            (askJob && askJob.job.id === updatedJobId)
          if (isOpenJob) {
            if (statusCode === "AUTO_APPROVED" || statusCode === "REJECTED") {
              setAskJob(null)
              setViewingJob(null)
            }
            setToast({
              type: statusCode === "AUTO_APPROVED" ? "success" : "reject",
              title: evt.title || `Tin #${updatedJobId} vừa được cập nhật`,
              detail:
                evt.message ||
                "Trạng thái kiểm duyệt của tin vừa thay đổi theo kết quả AI.",
            })
          }
        }
      } else if (
        target === "post" ||
        notifType === "COMMUNITY_POST_MODERATION" ||
        notifType === "POST_MODERATION"
      ) {
        void loadPosts()
        const updatedPostId = Number(payload.postId)
        if (updatedPostId) {
          const statusCode = String(payload.status ?? "").toUpperCase()
          const isOpenPost =
            (viewingPost && viewingPost.id === updatedPostId) ||
            (hidingPost && hidingPost.id === updatedPostId)
          if (isOpenPost) {
            if (statusCode === "AUTO_APPROVED" || statusCode === "HIDDEN") {
              setHidingPost(null)
              setViewingPost(null)
            }
            setToast({
              type:
                statusCode === "AUTO_APPROVED" || statusCode === "AI_PASSED"
                  ? "success"
                  : "reject",
              title:
                evt.title || `Bài viết #${updatedPostId} vừa được cập nhật`,
              detail:
                evt.message ||
                "Trạng thái kiểm duyệt của bài viết vừa thay đổi theo kết quả AI.",
            })
          }
        }
      }
    })
    return () => unsub()
  }, [loadJobs, loadPosts, viewingJob, askJob, viewingPost, hidingPost])

  const handleApprovePost = async (post: PostItemDto) => {
    setTogglingPostId(post.id)
    try {
      await apiClient.patch(`/community/posts/${post.id}/visibility`, {
        isHidden: false,
        moderationStatus: "PASSED",
      })

      setPosts((prev) =>
        prev.map((p) =>
          p.id === post.id
            ? { ...p, isHidden: false, moderationStatus: "PASSED" }
            : p,
        ),
      )

      setToast({
        type: "success",
        title: "Đã phê duyệt bài viết",
        detail: `Bài viết của "${post.authorName}" đã được duyệt công khai và hiển thị trên cộng đồng.`,
      })
      void actions.fetchNotifications()

      if (viewingPost && viewingPost.id === post.id) {
        setViewingPost((prev) =>
          prev
            ? { ...prev, isHidden: false, moderationStatus: "PASSED" }
            : null,
        )
      }
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi phê duyệt bài viết",
        detail: getErrorMessage(err) || "Không thể phê duyệt bài viết.",
      })
    } finally {
      setTogglingPostId(null)
    }
  }

  const handleConfirmHidePost = async (reason: string) => {
    if (!hidingPost) return
    const post = hidingPost
    setTogglingPostId(post.id)
    try {
      await apiClient.patch(`/community/posts/${post.id}/visibility`, {
        isHidden: true,
        reason: reason.trim() || "Vi phạm tiêu chuẩn cộng đồng",
        moderationStatus: "HIDDEN",
      })

      setPosts((prev) =>
        prev.map((p) =>
          p.id === post.id
            ? {
                ...p,
                isHidden: true,
                moderationStatus: "HIDDEN",
                moderationReason: reason || p.moderationReason,
              }
            : p,
        ),
      )

      setToast({
        type: "reject",
        title: "Đã ẩn bài viết vi phạm",
        detail: `Bài viết của "${post.authorName}" đã bị ẩn. Đã gửi thông báo lý do đến tác giả.`,
      })
      void actions.fetchNotifications()

      if (viewingPost && viewingPost.id === post.id) {
        setViewingPost((prev) =>
          prev ? { ...prev, isHidden: true, moderationStatus: "HIDDEN" } : null,
        )
      }
      setHidingPost(null)
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi ẩn bài viết",
        detail: getErrorMessage(err) || "Không thể ẩn bài viết.",
      })
    } finally {
      setTogglingPostId(null)
    }
  }

  const handleRestorePost = async (post: PostItemDto) => {
    setTogglingPostId(post.id)
    try {
      await apiClient.patch(`/community/posts/${post.id}/visibility`, {
        isHidden: false,
        moderationStatus: "PASSED",
      })

      setPosts((prev) =>
        prev.map((p) =>
          p.id === post.id
            ? { ...p, isHidden: false, moderationStatus: "PASSED" }
            : p,
        ),
      )

      setToast({
        type: "success",
        title: "Đã hiện lại bài viết",
        detail: `Bài viết của "${post.authorName}" đã được hiển thị công khai bình thường.`,
      })
      void actions.fetchNotifications()
      if (viewingPost && viewingPost.id === post.id) {
        setViewingPost((prev) =>
          prev
            ? { ...prev, isHidden: false, moderationStatus: "PASSED" }
            : null,
        )
      }
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi khôi phục",
        detail: getErrorMessage(err) || "Không thể khôi phục bài viết.",
      })
    } finally {
      setTogglingPostId(null)
    }
  }

  const handleOpenPostDetail = async (p: PostItemDto) => {
    setViewingPost(p)
    setLoadingComments(true)
    try {
      const { data } = await apiClient.get(
        `/community/posts/${p.id}/comments`,
        {
          params: { limit: 50 },
        },
      )
      const items = data?.value?.items ?? data?.items ?? []
      setPostComments(items)
    } catch {
      setPostComments([])
    } finally {
      setLoadingComments(false)
    }
  }

  // Lọc & sắp xếp tin tuyển dụng (loại bỏ bản nháp DRAFT; chỉ tab Chờ duyệt sort FIFO cũ nhất lên trước)
  const filteredJobs = useMemo(() => {
    let list = jobs.filter((j) => (j.status || "").toUpperCase() !== "DRAFT")
    if (jobFilter === "AUTO") {
      list = list.filter(
        (j) =>
          (j.managerModerationStatus || "").toUpperCase().replace(/[^A-Z]/g, "") ===
            "NOTREQUIRED" &&
          (j.aiModerationStatus || "").toUpperCase() !== "REJECTED",
      )
    }
    if (jobTypeFilter) {
      list = list.filter(
        (j) => String(normalizeJobType(j.jobType)) === jobTypeFilter,
      )
    }

    const comparator =
      jobFilter === "PENDING" ? compareByCreatedAsc : compareByCreatedDesc
    return [...list].sort(comparator)
  }, [jobs, jobFilter, jobTypeFilter])

  // Lọc & sắp xếp bài viết cộng đồng
  const filteredPosts = useMemo(() => {
    const list = posts.filter((p) => {
      const status = getPostStatusInfo(p).key
      if (postStatusFilter !== "" && status !== postStatusFilter) return false

      if (postTypeFilter !== "") {
        const typeNorm = String(p.type)
        if (
          postTypeFilter === "0" &&
          typeNorm !== "0" &&
          p.type !== "EXPERIENCE"
        )
          return false
        if (postTypeFilter === "1" && typeNorm !== "1" && p.type !== "TIP")
          return false
        if (postTypeFilter === "2" && typeNorm !== "2" && p.type !== "WARNING")
          return false
      }

      if (postSearch.trim()) {
        const needle = postSearch.trim().toLowerCase()
        const hit =
          p.content.toLowerCase().includes(needle) ||
          p.authorName?.toLowerCase().includes(needle) ||
          String(p.id).includes(needle)
        if (!hit) return false
      }
      return true
    })

    const comparator =
      postStatusFilter === "PENDING"
        ? compareByCreatedAsc
        : compareByCreatedDesc
    return [...list].sort(comparator)
  }, [posts, postStatusFilter, postTypeFilter, postSearch])

  const postStats = useMemo(() => {
    const pending = posts.filter(
      (p) => getPostStatusInfo(p).key === "PENDING",
    ).length
    const approved = posts.filter(
      (p) => getPostStatusInfo(p).key === "APPROVED",
    ).length
    const hidden = posts.filter(
      (p) => getPostStatusInfo(p).key === "HIDDEN",
    ).length
    return {
      all: posts.length,
      pending,
      approved,
      hidden,
    }
  }, [posts])

  const autoApprovedCount = Math.max(
    0,
    dbJobCounts.all -
      dbJobCounts.pending -
      dbJobCounts.approved -
      dbJobCounts.changes -
      dbJobCounts.rejected,
  )
  const totalPending = dbJobCounts.pending + postStats.pending

  const headerAction: ReactNode = (
    <div className="flex flex-wrap items-center gap-2.5">
      <div
        className={`inline-flex items-center gap-2 rounded-full border px-3.5 py-2 text-xs font-semibold shadow-2xs ${
          totalPending > 0
            ? "border-amber-200/90 bg-gradient-to-r from-amber-50 to-orange-50/80 text-amber-900"
            : "border-emerald-200/90 bg-gradient-to-r from-emerald-50 to-teal-50/80 text-emerald-800"
        }`}
      >
        <span
          className={`size-2 rounded-full ${
            totalPending > 0 ? "bg-amber-500 animate-pulse" : "bg-emerald-500"
          }`}
        />
        <span>
          {totalPending > 0 ? (
            <>
              <strong className="font-bold text-amber-700">
                {totalPending}
              </strong>{" "}
              nội dung chờ duyệt
            </>
          ) : (
            "Hàng đợi đã sạch"
          )}
        </span>
      </div>
    </div>
  )

  return (
    <ManagerShell
      active="jobs"
      compactHeader
      title="Kiểm duyệt nội dung"
      intro="Kiểm duyệt nhanh tin tuyển dụng và bài viết cộng đồng trong hệ thống."
      action={headerAction}
    >
      {/* Toast thông báo nổi */}
      {toast && (
        <div className="fixed top-20 left-1/2 z-[10000] w-full max-w-md -translate-x-1/2 px-4 pointer-events-auto transition-all duration-300">
          <div
            className={`flex items-start justify-between gap-3 rounded-2xl border p-4 shadow-2xl backdrop-blur-md transition-all ${
              toast.type === "reject"
                ? "border-rose-300 bg-white/95 text-rose-950 ring-4 ring-rose-500/10 shadow-rose-500/10"
                : "border-emerald-300 bg-white/95 text-emerald-950 ring-4 ring-emerald-500/10 shadow-emerald-500/10"
            }`}
          >
            <div className="flex min-w-0 items-start gap-3">
              <span
                className={`mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full text-white shadow-xs ${
                  toast.type === "reject" ? "bg-rose-500" : "bg-emerald-600"
                }`}
              >
                {toast.type === "reject" ? (
                  <svg
                    className="size-4"
                    viewBox="0 0 24 24"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="2.5"
                  >
                    <line x1="18" y1="6" x2="6" y2="18" />
                    <line x1="6" y1="6" x2="18" y2="18" />
                  </svg>
                ) : (
                  <svg
                    className="size-4"
                    viewBox="0 0 24 24"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="2.5"
                  >
                    <polyline points="20 6 9 17 4 12" />
                  </svg>
                )}
              </span>
              <div className="min-w-0 flex-1">
                <p className="text-sm font-bold leading-snug">{toast.title}</p>
                {toast.detail && (
                  <p className="mt-1 line-clamp-3 text-xs font-medium leading-relaxed text-slate-600">
                    {toast.detail}
                  </p>
                )}
              </div>
            </div>
            <button
              type="button"
              onClick={() => setToast(null)}
              className="shrink-0 rounded-lg p-1 text-slate-400 transition hover:bg-slate-100 hover:text-slate-700 cursor-pointer"
              title="Đóng thông báo"
            >
              <svg
                className="size-4"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
              >
                <line x1="18" y1="6" x2="6" y2="18" />
                <line x1="6" y1="6" x2="18" y2="18" />
              </svg>
            </button>
          </div>
        </div>
      )}

      {/* Workspace Switcher: 2 Thẻ chọn không gian kiểm duyệt tươi sáng, hiện đại */}
      <div className="mb-3.5 grid grid-cols-1 gap-3 sm:grid-cols-2">
        <button
          type="button"
          onClick={() => setMainTab("jobs")}
          className={`group flex select-none items-center justify-between gap-3 rounded-2xl border px-4 py-3 text-left transition-[border-color,background-color,box-shadow,transform] duration-200 ease-out active:scale-[0.99] cursor-pointer ${
            mainTab === "jobs"
              ? "border-blue-300/90 bg-gradient-to-r from-[#EFF6FF] via-[#F7FBFF] to-white ring-2 ring-blue-500/12 shadow-[0_10px_26px_-14px_rgba(37,99,235,0.38)]"
              : "border-slate-200/85 bg-white hover:border-blue-200 hover:bg-sky-50/40 hover:shadow-xs"
          }`}
        >
          <div className="flex min-w-0 items-center gap-3">
            <span
              className={`grid size-10 shrink-0 place-items-center rounded-xl transition-colors duration-200 ${
                mainTab === "jobs"
                  ? "bg-gradient-to-br from-blue-500 to-indigo-600 text-white shadow-[0_6px_14px_-4px_rgba(37,99,235,0.6)]"
                  : "bg-blue-50 text-blue-600 group-hover:bg-blue-100"
              }`}
            >
              <SvgIcon className="size-[18px]" strokeWidth={1.9}>
                <path d="M16 20V4a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                <rect width="20" height="14" x="2" y="6" rx="2" />
              </SvgIcon>
            </span>
            <div className="min-w-0">
              <p
                className={`font-display text-[15px] font-bold transition-colors duration-200 ${
                  mainTab === "jobs" ? "text-slate-900" : "text-slate-700"
                }`}
              >
                Tin tuyển dụng
              </p>
              <p className="truncate text-xs text-slate-500 tabular-nums">
                {dbJobCounts.all} tin · {dbJobCounts.approved + autoApprovedCount} hiển thị
              </p>
            </div>
          </div>

          <span
            className={`inline-flex shrink-0 items-center gap-1.5 rounded-full px-3 py-1 text-xs font-bold tabular-nums ${
              dbJobCounts.pending > 0
                ? "bg-gradient-to-r from-amber-50 to-orange-50 text-amber-800 ring-1 ring-amber-200/90"
                : "bg-gradient-to-r from-emerald-50 to-teal-50 text-emerald-700 ring-1 ring-emerald-200/90"
            }`}
          >
            {dbJobCounts.pending > 0 && (
              <span className="size-1.5 rounded-full bg-amber-500 animate-pulse" />
            )}
            {dbJobCounts.pending} chờ duyệt
          </span>
        </button>

        <button
          type="button"
          onClick={() => setMainTab("posts")}
          className={`group flex select-none items-center justify-between gap-3 rounded-2xl border px-4 py-3 text-left transition-[border-color,background-color,box-shadow,transform] duration-200 ease-out active:scale-[0.99] cursor-pointer ${
            mainTab === "posts"
              ? "border-sky-300/90 bg-gradient-to-r from-[#ECFEFF] via-[#F5FBFF] to-white ring-2 ring-sky-500/12 shadow-[0_10px_26px_-14px_rgba(14,165,233,0.35)]"
              : "border-slate-200/85 bg-white hover:border-sky-200 hover:bg-sky-50/40 hover:shadow-xs"
          }`}
        >
          <div className="flex min-w-0 items-center gap-3">
            <span
              className={`grid size-10 shrink-0 place-items-center rounded-xl transition-colors duration-200 ${
                mainTab === "posts"
                  ? "bg-gradient-to-br from-sky-500 to-cyan-500 text-white shadow-[0_6px_14px_-4px_rgba(14,165,233,0.6)]"
                  : "bg-sky-50 text-sky-600 group-hover:bg-sky-100"
              }`}
            >
              <SvgIcon className="size-[18px]" strokeWidth={1.9}>
                <path d="M14 9a2 2 0 0 1-2 2H6l-4 4V4a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2z" />
                <path d="M18 9h2a2 2 0 0 1 2 2v11l-4-4h-6a2 2 0 0 1-2-2v-1" />
              </SvgIcon>
            </span>
            <div className="min-w-0">
              <p
                className={`font-display text-[15px] font-bold transition-colors duration-200 ${
                  mainTab === "posts" ? "text-slate-900" : "text-slate-700"
                }`}
              >
                Bài viết cộng đồng
              </p>
              <p className="truncate text-xs text-slate-500 tabular-nums">
                {postStats.all} bài · {postStats.approved} hiển thị
              </p>
            </div>
          </div>

          <span
            className={`inline-flex shrink-0 items-center gap-1.5 rounded-full px-3 py-1 text-xs font-bold tabular-nums ${
              postStats.pending > 0
                ? "bg-gradient-to-r from-amber-50 to-orange-50 text-amber-800 ring-1 ring-amber-200/90"
                : "bg-gradient-to-r from-emerald-50 to-teal-50 text-emerald-700 ring-1 ring-emerald-200/90"
            }`}
          >
            {postStats.pending > 0 && (
              <span className="size-1.5 rounded-full bg-amber-500 animate-pulse" />
            )}
            {postStats.pending} chờ duyệt
          </span>
        </button>
      </div>

      {/* ==================== PHẦN 1: KIỂM DUYỆT TIN TUYỂN DỤNG ==================== */}
      {mainTab === "jobs" && (
        <div className="space-y-3">
          {/* Thanh lọc & tìm kiếm hiện đại, tươi sáng, không nhảy layout khi chuyển tab */}
          <div className="rounded-2xl border border-blue-100/90 bg-white shadow-[0_12px_32px_-16px_rgba(37,99,235,0.16)]">
            <FilterToolbarHeader
              activeValue={jobFilter}
              onSelect={setJobFilter}
              refreshing={refreshingJobs}
              items={[
                {
                  key: "PENDING",
                  label: "Chờ duyệt",
                  count: dbJobCounts.pending,
                  dotCls: "bg-amber-500",
                  pulseDot: true,
                  activeBorderCls: "border-amber-400/60",
                  activeGradCls: "from-amber-500 to-orange-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(245,158,11,0.75)]",
                  activeBadgeCls: "bg-white/95 text-amber-700",
                  idleCls:
                    "hover:border-amber-300/90 hover:bg-amber-50/70 hover:text-amber-900",
                  idleBadgeCls:
                    "bg-amber-50 text-amber-700 ring-amber-200/80",
                },
                {
                  key: "CHANGES_REQUESTED",
                  label: "Yêu cầu sửa",
                  count: dbJobCounts.changes,
                  dotCls: "bg-sky-500",
                  activeBorderCls: "border-sky-400/60",
                  activeGradCls: "from-sky-500 to-blue-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(14,165,233,0.7)]",
                  activeBadgeCls: "bg-white/95 text-sky-700",
                  idleCls:
                    "hover:border-sky-300/90 hover:bg-sky-50/70 hover:text-sky-900",
                  idleBadgeCls:
                    "bg-sky-50 text-sky-700 ring-sky-200/80",
                },
                {
                  key: "APPROVED",
                  label: "Đã duyệt",
                  count: dbJobCounts.approved,
                  dotCls: "bg-emerald-500",
                  activeBorderCls: "border-emerald-400/60",
                  activeGradCls: "from-emerald-500 to-green-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(16,185,129,0.7)]",
                  activeBadgeCls: "bg-white/95 text-emerald-700",
                  idleCls:
                    "hover:border-emerald-300/90 hover:bg-emerald-50/70 hover:text-emerald-900",
                  idleBadgeCls:
                    "bg-emerald-50 text-emerald-700 ring-emerald-200/80",
                },
                ...(autoApprovedCount > 0
                  ? [
                      {
                        key: "AUTO" as const,
                        label: "AI tự duyệt",
                        count: autoApprovedCount,
                        dotCls: "bg-teal-500",
                        activeBorderCls: "border-teal-400/60",
                        activeGradCls: "from-teal-500 to-cyan-500",
                        activeShadowCls:
                          "shadow-[0_6px_16px_-6px_rgba(20,184,166,0.7)]",
                        activeBadgeCls: "bg-white/95 text-teal-700",
                        idleCls:
                          "hover:border-teal-300/90 hover:bg-teal-50/70 hover:text-teal-900",
                        idleBadgeCls:
                          "bg-teal-50 text-teal-700 ring-teal-200/80",
                      },
                    ]
                  : []),
                {
                  key: "REJECTED",
                  label: "Từ chối",
                  count: dbJobCounts.rejected,
                  dotCls: "bg-rose-500",
                  activeBorderCls: "border-rose-400/60",
                  activeGradCls: "from-rose-500 to-pink-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(244,63,94,0.7)]",
                  activeBadgeCls: "bg-white/95 text-rose-700",
                  idleCls:
                    "hover:border-rose-300/90 hover:bg-rose-50/70 hover:text-rose-900",
                  idleBadgeCls:
                    "bg-rose-50 text-rose-700 ring-rose-200/80",
                },
                {
                  key: "",
                  label: "Tất cả",
                  count: dbJobCounts.all,
                  dotCls: "bg-indigo-500",
                  activeBorderCls: "border-blue-500/60",
                  activeGradCls: "from-blue-600 to-indigo-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(37,99,235,0.65)]",
                  activeBadgeCls: "bg-white/95 text-blue-700",
                  idleCls:
                    "hover:border-indigo-300/90 hover:bg-indigo-50/70 hover:text-indigo-900",
                  idleBadgeCls:
                    "bg-indigo-50 text-indigo-700 ring-indigo-200/80",
                },
              ]}
            />

            {/* Hàng 2: Tìm kiếm + Loại hình */}
            <div className="flex flex-col gap-2.5 rounded-b-2xl bg-white px-3.5 py-3 sm:flex-row sm:items-center sm:px-4">
              <FilterSearchInput
                value={jobSearch}
                onChange={setJobSearch}
                placeholder="Tìm tiêu đề, công ty, địa điểm…"
              />

              <AdminDropdown
                ariaLabel="Lọc theo loại hình công việc"
                value={jobTypeFilter}
                onChange={setJobTypeFilter}
                options={jobTypeOptions}
                align="right"
                menuWidth="w-56"
                className="[&>button]:!h-11 [&>button]:!rounded-xl [&>button]:!border-blue-100/95 [&>button]:!bg-[#F8FBFF] hover:[&>button]:!border-blue-300 hover:[&>button]:!bg-white"
                icon={
                  <SvgIcon className="size-4 text-blue-500">
                    <line x1="21" x2="14" y1="4" y2="4" />
                    <line x1="10" x2="3" y1="4" y2="4" />
                    <line x1="21" x2="12" y1="12" y2="12" />
                    <line x1="8" x2="3" y1="12" y2="12" />
                    <line x1="21" x2="16" y1="20" y2="20" />
                    <line x1="12" x2="3" y1="20" y2="20" />
                    <line x1="14" x2="14" y1="2" y2="6" />
                    <line x1="8" x2="8" y1="10" y2="14" />
                    <line x1="16" x2="16" y1="18" y2="22" />
                  </SvgIcon>
                }
              />
            </div>
          </div>

          {jobsError && (
            <div className="flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/80 p-4 text-xs font-semibold text-rose-800">
              <span>{jobsError}</span>
              <Button
                variant="ghost"
                className="!px-3 !py-1.5 text-xs"
                onClick={() => void loadJobs()}
              >
                Thử lại
              </Button>
            </div>
          )}

          {loadingJobs || (refreshingJobs && filteredJobs.length === 0) ? (
            <QueueSkeleton />
          ) : filteredJobs.length === 0 ? (
            <EmptyQueueState
              title={
                jobFilter === "PENDING" && !jobTypeFilter && !debouncedJobSearch
                  ? "Không có tin tuyển dụng nào đang chờ duyệt"
                  : "Không có tin tuyển dụng nào phù hợp"
              }
              description={
                jobFilter === "PENDING" && !jobTypeFilter && !debouncedJobSearch
                  ? "Tất cả tin tuyển dụng từ các doanh nghiệp đã được kiểm duyệt xong."
                  : "Thử thay đổi bộ lọc trạng thái, loại hình hoặc từ khóa tìm kiếm."
              }
              actionLabel={
                jobFilter !== "PENDING" ||
                jobTypeFilter !== "" ||
                jobSearch !== ""
                  ? "Về hàng chờ duyệt"
                  : undefined
              }
              onAction={() => {
                setJobFilter("PENDING")
                setJobTypeFilter("")
                setJobSearch("")
              }}
            />
          ) : (
            <div
              className={`grid gap-3 transition-opacity duration-200 ${
                refreshingJobs ? "opacity-75" : "opacity-100"
              }`}
            >
              {filteredJobs.map((j) => (
                <JobModerationCard
                  key={j.id}
                  job={j}
                  processing={processingJobId === j.id}
                  onView={setViewingJob}
                  onApprove={() => setConfirmApproveJob(j)}
                  onAskDecision={(job, type) => setAskJob({ job, type })}
                />
              ))}
            </div>
          )}

          {viewingJob && !askJob && (
            <JobDetailModal
              job={viewingJob}
              processing={processingJobId === viewingJob.id}
              onClose={() => setViewingJob(null)}
              onApprove={() => setConfirmApproveJob(viewingJob)}
              onAskDecision={(job, type) => setAskJob({ job, type })}
            />
          )}

          {confirmApproveJob && (() => {
            const isReapprove = getJobStatusInfo(confirmApproveJob).key === "REJECTED"
            return (
              <ConfirmModal
                title={
                  isReapprove
                    ? `Xác nhận duyệt lại tin #${confirmApproveJob.id}`
                    : `Xác nhận phê duyệt tin #${confirmApproveJob.id}`
                }
                subtitle={`${confirmApproveJob.title} · ${confirmApproveJob.companyName}`}
                description={
                  isReapprove
                    ? "Tin tuyển dụng sẽ được khôi phục trạng thái đã duyệt và hiển thị công khai trở lại cho ứng viên."
                    : "Tin tuyển dụng sẽ được phê duyệt và hiển thị công khai trên hệ thống. Bạn chắc chắn muốn tiếp tục?"
                }
                confirm={isReapprove ? "Duyệt lại tin" : "Phê duyệt tin"}
                tone="success"
                loading={processingJobId === confirmApproveJob.id}
                onClose={() => setConfirmApproveJob(null)}
                onConfirm={async () => {
                  await handleDecideJob(confirmApproveJob.id, "APPROVED")
                  setConfirmApproveJob(null)
                }}
              />
            )
          })()}

          {askJob && (() => {
            const askStatus = getJobStatusInfo(askJob.job).key
            const isChangeRequest = askJob.type === "CHANGES_REQUESTED"
            const isDirectRejectFromReview =
              askJob.type === "REJECTED" &&
              (askStatus === "PENDING" || askStatus === "CHANGES_REQUESTED")

            return (
              <ReasonModal
                title={
                  isChangeRequest
                    ? `Yêu cầu chỉnh sửa tin #${askJob.job.id}`
                    : isDirectRejectFromReview
                      ? `Từ chối tin #${askJob.job.id}`
                      : `Gỡ tin #${askJob.job.id}`
                }
                subtitle={`${askJob.job.title} · ${askJob.job.companyName}`}
                label={
                  isChangeRequest
                    ? "Nội dung cần chỉnh sửa"
                    : isDirectRejectFromReview
                      ? "Lý do từ chối"
                      : "Lý do gỡ tin"
                }
                placeholder={
                  isChangeRequest
                    ? "Ví dụ: Vui lòng bổ sung mô tả công việc cụ thể, yêu cầu ứng viên và mức lương rõ ràng..."
                    : isDirectRejectFromReview
                      ? "Ví dụ: Nội dung spam ký tự vô nghĩa / có dấu hiệu thu phí đặt cọc..."
                      : "Nhập lý do gỡ tin tuyển dụng khỏi hệ thống..."
                }
                quickReasons={
                  isChangeRequest
                    ? [
                        "Mô tả công việc chưa rõ ràng",
                        "Cần bổ sung yêu cầu ứng viên",
                        "Thông tin ca làm / địa điểm chưa cụ thể",
                      ]
                    : isDirectRejectFromReview
                      ? [
                          "Nội dung spam / ký tự vô nghĩa",
                          "Có dấu hiệu thu phí / đặt cọc",
                          "Vi phạm quy chuẩn tuyển dụng",
                        ]
                      : [
                          "Vi phạm chính sách hệ thống",
                          "Thông tin tuyển dụng sai sự thật",
                        ]
                }
                confirm={
                  isChangeRequest
                    ? "Gửi yêu cầu"
                    : isDirectRejectFromReview
                      ? "Từ chối tin"
                      : "Xác nhận gỡ tin"
                }
                danger={!isChangeRequest}
                onClose={() => setAskJob(null)}
                onSubmit={(note) =>
                  handleDecideJob(askJob.job.id, askJob.type, note)
                }
              />
            )
          })()}
        </div>
      )}

      {/* ==================== PHẦN 2: KIỂM DUYỆT BÀI VIẾT CỘNG ĐỒNG ==================== */}
      {mainTab === "posts" && (
        <div className="space-y-3">
          <div className="rounded-2xl border border-blue-100/90 bg-white shadow-[0_12px_32px_-16px_rgba(37,99,235,0.16)]">
            <FilterToolbarHeader
              activeValue={postStatusFilter}
              onSelect={setPostStatusFilter}
              items={[
                {
                  key: "PENDING",
                  label: "Chờ duyệt",
                  count: postStats.pending,
                  dotCls: "bg-amber-500",
                  pulseDot: true,
                  activeBorderCls: "border-amber-400/60",
                  activeGradCls: "from-amber-500 to-orange-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(245,158,11,0.75)]",
                  activeBadgeCls: "bg-white/95 text-amber-700",
                  idleCls:
                    "hover:border-amber-300/90 hover:bg-amber-50/70 hover:text-amber-900",
                  idleBadgeCls:
                    "bg-amber-50 text-amber-700 ring-amber-200/80",
                },
                {
                  key: "APPROVED",
                  label: "Đã duyệt",
                  count: postStats.approved,
                  dotCls: "bg-emerald-500",
                  activeBorderCls: "border-emerald-400/60",
                  activeGradCls: "from-emerald-500 to-green-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(16,185,129,0.7)]",
                  activeBadgeCls: "bg-white/95 text-emerald-700",
                  idleCls:
                    "hover:border-emerald-300/90 hover:bg-emerald-50/70 hover:text-emerald-900",
                  idleBadgeCls:
                    "bg-emerald-50 text-emerald-700 ring-emerald-200/80",
                },
                {
                  key: "HIDDEN",
                  label: "Đã ẩn",
                  count: postStats.hidden,
                  dotCls: "bg-rose-500",
                  activeBorderCls: "border-rose-400/60",
                  activeGradCls: "from-rose-500 to-pink-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(244,63,94,0.7)]",
                  activeBadgeCls: "bg-white/95 text-rose-700",
                  idleCls:
                    "hover:border-rose-300/90 hover:bg-rose-50/70 hover:text-rose-900",
                  idleBadgeCls:
                    "bg-rose-50 text-rose-700 ring-rose-200/80",
                },
                {
                  key: "",
                  label: "Tất cả",
                  count: postStats.all,
                  dotCls: "bg-indigo-500",
                  activeBorderCls: "border-blue-500/60",
                  activeGradCls: "from-blue-600 to-indigo-500",
                  activeShadowCls: "shadow-[0_6px_16px_-6px_rgba(37,99,235,0.65)]",
                  activeBadgeCls: "bg-white/95 text-blue-700",
                  idleCls:
                    "hover:border-indigo-300/90 hover:bg-indigo-50/70 hover:text-indigo-900",
                  idleBadgeCls:
                    "bg-indigo-50 text-indigo-700 ring-indigo-200/80",
                },
              ]}
            />

            {/* Hàng 2: Tìm kiếm */}
            <div className="bg-white px-3.5 py-3 sm:px-4">
              <FilterSearchInput
                value={postSearch}
                onChange={setPostSearch}
                placeholder="Tìm kiếm theo nội dung bài viết, tên tác giả hoặc #ID…"
              />
            </div>

            {/* Hàng 3: Bộ lọc chủ đề */}
            <div className="flex flex-wrap items-center gap-2 rounded-b-2xl border-t border-sky-100/80 bg-[#F8FBFF]/75 px-3.5 py-2.5 sm:px-4">
              <span className="flex items-center gap-1.5 pr-1 text-[13px] font-semibold text-slate-600">
                <SvgIcon className="size-4 text-blue-500">
                  <path d="M12.586 2.586A2 2 0 0 0 11.172 2H4a2 2 0 0 0-2 2v7.172a2 2 0 0 0 .586 1.414l8.704 8.704a2.426 2.426 0 0 0 3.42 0l6.58-6.58a2.426 2.426 0 0 0 0-3.42z" />
                  <circle cx="7.5" cy="7.5" r=".5" fill="currentColor" />
                </SvgIcon>
                <span>Chủ đề:</span>
              </span>
              {[
                {
                  k: "",
                  l: "Tất cả",
                  dot: "",
                  activeBorder: "border-blue-500/60 shadow-[0_4px_12px_-4px_rgba(37,99,235,0.65)]",
                  activeGrad: "from-blue-600 to-indigo-500",
                  idleClass:
                    "border-slate-200/85 bg-white text-slate-600 hover:border-blue-200 hover:bg-blue-50/50 hover:text-blue-700",
                },
                {
                  k: "0",
                  l: "Kinh nghiệm",
                  dot: "bg-sky-500",
                  activeBorder: "border-sky-400/60 shadow-[0_4px_12px_-4px_rgba(14,165,233,0.65)]",
                  activeGrad: "from-sky-500 to-blue-500",
                  idleClass:
                    "border-sky-200/80 bg-white text-sky-700 hover:border-sky-300 hover:bg-sky-50",
                },
                {
                  k: "1",
                  l: "Mẹo hữu ích",
                  dot: "bg-emerald-500",
                  activeBorder: "border-emerald-400/60 shadow-[0_4px_12px_-4px_rgba(16,185,129,0.65)]",
                  activeGrad: "from-emerald-500 to-teal-500",
                  idleClass:
                    "border-emerald-200/80 bg-white text-emerald-700 hover:border-emerald-300 hover:bg-emerald-50",
                },
                {
                  k: "2",
                  l: "Cảnh báo",
                  dot: "bg-rose-500",
                  activeBorder: "border-rose-400/60 shadow-[0_4px_12px_-4px_rgba(244,63,94,0.65)]",
                  activeGrad: "from-rose-500 to-pink-500",
                  idleClass:
                    "border-rose-200/80 bg-white text-rose-700 hover:border-rose-300 hover:bg-rose-50",
                },
              ].map(({ k, l, dot, activeBorder, activeGrad, idleClass }) => {
                const active = postTypeFilter === k
                return (
                  <button
                    key={k}
                    type="button"
                    onClick={() => setPostTypeFilter(k)}
                    className={`relative inline-flex select-none items-center overflow-hidden rounded-full border px-3.5 py-1 text-[13px] font-semibold transition-[border-color,color,box-shadow,transform,background-color] duration-200 ease-out active:scale-[0.98] cursor-pointer ${
                      active ? `${activeBorder} text-white` : idleClass
                    }`}
                  >
                    <span
                      aria-hidden="true"
                      className={`pointer-events-none absolute inset-0 bg-gradient-to-r transition-opacity duration-200 ease-out ${activeGrad} ${
                        active ? "opacity-100" : "opacity-0"
                      }`}
                    />
                    <span className="relative z-10 inline-flex items-center gap-1.5">
                      {dot && (
                        <span
                          className={`size-1.5 rounded-full transition-colors duration-200 ${
                            active ? "bg-white" : dot
                          }`}
                        />
                      )}
                      <span>{l}</span>
                    </span>
                  </button>
                )
              })}
            </div>
          </div>

          {postsError && (
            <div className="flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/80 p-4 text-xs font-semibold text-rose-800">
              <span>{postsError}</span>
              <Button
                variant="ghost"
                className="!px-3 !py-1.5 text-xs"
                onClick={loadPosts}
              >
                Thử lại
              </Button>
            </div>
          )}

          {loadingPosts ? (
            <QueueSkeleton />
          ) : filteredPosts.length === 0 ? (
            <EmptyQueueState
              title={
                postStatusFilter === "PENDING" && !postTypeFilter && !postSearch
                  ? "Không có bài viết nào đang chờ duyệt"
                  : "Không có bài viết nào phù hợp"
              }
              description={
                postStatusFilter === "PENDING" && !postTypeFilter && !postSearch
                  ? "Tất cả bài viết cộng đồng đã được xử lý xong hoặc không có vi phạm mới."
                  : "Thử thay đổi điều kiện lọc trạng thái, chủ đề hoặc từ khóa tìm kiếm."
              }
              actionLabel={
                postStatusFilter !== "PENDING" ||
                postTypeFilter !== "" ||
                postSearch !== ""
                  ? "Về hàng chờ duyệt"
                  : undefined
              }
              onAction={() => {
                setPostStatusFilter("PENDING")
                setPostTypeFilter("")
                setPostSearch("")
              }}
            />
          ) : (
            <div className="grid gap-3">
              {filteredPosts.map((p) => (
                <PostModerationCard
                  key={p.id}
                  post={p}
                  toggling={togglingPostId === p.id}
                  onViewDetail={handleOpenPostDetail}
                  onApprove={(post) => setConfirmPostAction({ post, mode: "approve" })}
                  onAskHide={setHidingPost}
                  onRestore={(post) => setConfirmPostAction({ post, mode: "restore" })}
                />
              ))}
            </div>
          )}

          {viewingPost && (
            <PostDetailModal
              post={viewingPost}
              comments={postComments}
              loadingComments={loadingComments}
              toggling={togglingPostId === viewingPost.id}
              onClose={() => setViewingPost(null)}
              onApprove={(post) => setConfirmPostAction({ post, mode: "approve" })}
              onAskHide={setHidingPost}
              onRestore={(post) => setConfirmPostAction({ post, mode: "restore" })}
            />
          )}

          {confirmPostAction && (
            <ConfirmModal
              title={
                confirmPostAction.mode === "approve"
                  ? `Xác nhận phê duyệt bài viết #${confirmPostAction.post.id}`
                  : `Xác nhận hiện lại bài viết #${confirmPostAction.post.id}`
              }
              subtitle={`Tác giả: ${confirmPostAction.post.authorName}`}
              description={
                confirmPostAction.mode === "approve"
                  ? "Bài viết sẽ được phê duyệt và hiển thị công khai trên bảng tin cộng đồng. Bạn chắc chắn muốn tiếp tục?"
                  : "Bài viết sẽ được bỏ ẩn và hiển thị công khai trở lại trên cộng đồng."
              }
              confirm={confirmPostAction.mode === "approve" ? "Phê duyệt bài" : "Hiện lại bài"}
              tone="success"
              loading={togglingPostId === confirmPostAction.post.id}
              onClose={() => setConfirmPostAction(null)}
              onConfirm={async () => {
                if (confirmPostAction.mode === "approve") {
                  await handleApprovePost(confirmPostAction.post)
                } else {
                  await handleRestorePost(confirmPostAction.post)
                }
                setConfirmPostAction(null)
              }}
            />
          )}

          {hidingPost && (
            <ReasonModal
              title={`Ẩn bài viết của ${hidingPost.authorName}`}
              danger
              onClose={() => setHidingPost(null)}
              onSubmit={handleConfirmHidePost}
            />
          )}
        </div>
      )}
    </ManagerShell>
  )
}
