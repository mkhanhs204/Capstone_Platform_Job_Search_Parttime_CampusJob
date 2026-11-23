import { foldVi } from "./viText.ts"
import type { CategoryDto } from "../api/categories"
import type { JobSummaryDto, MatchingJobDto } from "../api/jobs"
import { districts, money } from "../data"

export { foldVi }

export interface SearchHistoryItem {
  keyword: string
  timestamp: number
}

export type SuggestionBadgeType = "hot" | "urgent" | "match" | "popular"

export interface DiscoverySuggestionItem {
  id: string
  keyword: string
  subtitle?: string
  badge?: SuggestionBadgeType
  rank?: number
}

export interface AutocompleteKeywordItem {
  keyword: string
  source: "history" | "job" | "category" | "company" | "district"
  hint?: string
}

export interface QuickJobPreviewItem {
  id: number
  title: string
  companyName: string
  address: string
  salaryText: string
  urgent: boolean
  categoryName?: string
}

const STORAGE_PREFIX = "campusjob_search_history_"
const MAX_HISTORY_ITEMS = 12
export const SEARCH_HISTORY_EVENT = "cjs-search-history-change"

function getStorageKey(userKey?: string | null): string {
  const safeKey = userKey?.trim() ? userKey.trim().toLowerCase() : "guest"
  return `${STORAGE_PREFIX}${safeKey}`
}

/**
 * Lấy danh sách lịch sử tìm kiếm từ localStorage theo từng user
 */
export function getSearchHistory(userKey?: string | null): SearchHistoryItem[] {
  try {
    const raw = localStorage.getItem(getStorageKey(userKey))
    if (!raw) return []
    const parsed = JSON.parse(raw)
    if (!Array.isArray(parsed)) return []
    return parsed
      .filter((item): item is SearchHistoryItem => Boolean(item && typeof item.keyword === "string" && item.keyword.trim()))
      .slice(0, MAX_HISTORY_ITEMS)
  } catch {
    return []
  }
}

/**
 * Lưu một từ khóa tìm kiếm mới (chuẩn hóa, chống trùng lặp, đẩy lên đầu)
 */
export function saveSearchKeyword(keyword: string, userKey?: string | null): SearchHistoryItem[] {
  const normalized = keyword.replace(/\s+/g, " ").trim()
  if (!normalized) return getSearchHistory(userKey)

  const current = getSearchHistory(userKey)
  const foldedTarget = foldVi(normalized)

  // Loại bỏ bản ghi cũ nếu trùng từ khóa
  const filtered = current.filter((item) => foldVi(item.keyword) !== foldedTarget)
  const next: SearchHistoryItem[] = [
    { keyword: normalized, timestamp: Date.now() },
    ...filtered,
  ].slice(0, MAX_HISTORY_ITEMS)

  try {
    localStorage.setItem(getStorageKey(userKey), JSON.stringify(next))
    window.dispatchEvent(new CustomEvent(SEARCH_HISTORY_EVENT))
  } catch {
    // ignore storage quota errors
  }

  return next
}

/**
 * Xóa 1 từ khóa khỏi lịch sử tìm kiếm
 */
export function removeSearchKeyword(keyword: string, userKey?: string | null): SearchHistoryItem[] {
  const foldedTarget = foldVi(keyword)
  const current = getSearchHistory(userKey)
  const next = current.filter((item) => foldVi(item.keyword) !== foldedTarget)

  try {
    localStorage.setItem(getStorageKey(userKey), JSON.stringify(next))
    window.dispatchEvent(new CustomEvent(SEARCH_HISTORY_EVENT))
  } catch {
    // ignore
  }

  return next
}

/**
 * Xóa toàn bộ lịch sử tìm kiếm của người dùng hiện tại
 */
export function clearAllSearchHistory(userKey?: string | null): void {
  try {
    localStorage.removeItem(getStorageKey(userKey))
    window.dispatchEvent(new CustomEvent(SEARCH_HISTORY_EVENT))
  } catch {
    // ignore
  }
}

/**
 * Tạo danh sách gợi ý "Bạn có thể thích / Tìm kiếm thịnh hành" từ 100% DỮ LIỆU THẬT của Backend:
 * - "Hợp bạn": Từ API `/api/job-seekers/me/matching-jobs` (MatchingScoreCalculator.cs tính từ Khoảng cách, Lương, Ngành nghề, Lịch rảnh)
 * - "Tuyển gấp": Từ cột `urgent === true` thật của công việc trong Database
 * - "Hot": Từ API `/api/jobs/featured` (FeaturedJobScoring.cs tính từ lượt ứng tuyển, lượt lưu, lượt xem) và Ngành có nhiều việc nhất
 */
export function buildDiscoverySuggestions(params: {
  featuredJobs?: JobSummaryDto[]
  activeJobs?: JobSummaryDto[]
  matchingJobs?: MatchingJobDto[]
  categories?: CategoryDto[]
  refreshSeed?: number
  limit?: number
}): DiscoverySuggestionItem[] {
  const {
    featuredJobs = [],
    activeJobs = [],
    matchingJobs = [],
    categories = [],
    refreshSeed = 0,
    limit = 8,
  } = params

  const pool: DiscoverySuggestionItem[] = []
  const seen = new Set<string>()
  const featuredIds = new Set(featuredJobs.map((j) => j.id))

  const addUnique = (item: DiscoverySuggestionItem) => {
    const key = foldVi(item.keyword)
    if (!key || seen.has(key)) return
    seen.add(key)
    pool.push(item)
  }

  // 1. Công việc phù hợp cá nhân hóa từ API Matching Jobs thật (Feature 07)
  // Chỉ gắn nhãn "Hợp bạn" cho các việc có điểm matchScore thực tế từ Backend
  const sortedMatching = [...matchingJobs].sort((a, b) => b.matchScore - a.matchScore)
  for (const mj of sortedMatching) {
    const roundedScore = Math.round(mj.matchScore)
    const highlightText = mj.explanation?.highlights?.[0]
    addUnique({
      id: `match-${mj.jobId}`,
      keyword: mj.title,
      subtitle: highlightText
        ? `${mj.companyName} • Hợp ${roundedScore}% (${highlightText})`
        : `${mj.companyName} • Hợp ${roundedScore}%`,
      badge: roundedScore >= 50 ? "match" : undefined,
    })
  }

  // 2. Công việc Nổi bật từ API `/api/jobs/featured` (được chấm điểm FeaturedScore dưới Backend)
  for (const fj of featuredJobs) {
    const fjDisplay = (fj as { salaryDisplay?: string | null }).salaryDisplay
    const salaryText = fjDisplay || (fj.salaryPerHour && fj.salaryPerHour > 0 ? `${money(fj.salaryPerHour)}/h` : "")
    const salaryPart = salaryText ? ` • ${salaryText}` : ""
    addUnique({
      id: `feat-${fj.id}`,
      keyword: fj.title,
      subtitle: `${fj.companyName || fj.categoryName}${salaryPart}`,
      // Nếu job có cờ urgent = true trong DB thì hiện "Tuyển gấp", ngược lại nằm trong Featured thì hiện "Hot"
      badge: fj.urgent ? "urgent" : "hot",
    })
  }

  // 3. Các công việc đang mở thực tế khác trong DB (`/api/jobs`)
  for (const aj of activeJobs) {
    const ajDisplay = (aj as { salaryDisplay?: string | null }).salaryDisplay
    const salaryText = ajDisplay || (aj.salaryPerHour && aj.salaryPerHour > 0 ? `${money(aj.salaryPerHour)}/h` : "")
    const salaryPart = salaryText ? ` • ${salaryText}` : ""
    const isFeatured = featuredIds.has(aj.id)
    addUnique({
      id: `active-${aj.id}`,
      keyword: aj.title,
      subtitle: `${aj.companyName || aj.categoryName}${salaryPart}`,
      badge: aj.urgent ? "urgent" : isFeatured ? "hot" : undefined,
    })
  }

  // 4. Các ngành nghề thực tế trong DB có tin đang mở tuyển (`totalActiveJobs > 0`)
  const sortedCats = [...categories]
    .filter((c) => (c.totalActiveJobs ?? 0) > 0)
    .sort((a, b) => (b.totalActiveJobs ?? 0) - (a.totalActiveJobs ?? 0))

  const maxCatJobs = sortedCats[0]?.totalActiveJobs ?? 0
  for (const cat of sortedCats) {
    addUnique({
      id: `cat-${cat.id}`,
      keyword: cat.name,
      subtitle: `Ngành nghề • ${cat.totalActiveJobs} việc đang mở`,
      // Chỉ gắn "Hot" cho ngành có số lượng việc làm đứng đầu hệ thống
      badge: cat.totalActiveJobs >= maxCatJobs && maxCatJobs >= 3 ? "hot" : undefined,
    })
  }

  if (pool.length <= limit) {
    return pool.map((item, idx) => ({ ...item, rank: idx + 1 }))
  }

  // Hỗ trợ nút "Làm mới" xoay vòng trong tập dữ liệu thật từ Database
  const step = Math.max(2, Math.min(4, Math.floor(pool.length / 2)))
  const offset = (refreshSeed * step) % pool.length
  const rotated = [...pool.slice(offset), ...pool.slice(0, offset)]

  return rotated.slice(0, limit).map((item, idx) => ({
    ...item,
    rank: idx + 1,
  }))
}

/**
 * Xây dựng danh sách từ khóa Autocomplete + Xem nhanh việc làm từ dữ liệu thật khi đang gõ chữ
 */
export function buildAutocompleteSuggestions(params: {
  query: string
  history: SearchHistoryItem[]
  apiJobs?: JobSummaryDto[]
  featuredJobs?: JobSummaryDto[]
  activeJobs?: JobSummaryDto[]
  categories?: CategoryDto[]
  maxKeywords?: number
  maxQuickJobs?: number
}): {
  keywords: AutocompleteKeywordItem[]
  quickJobs: QuickJobPreviewItem[]
} {
  const {
    query,
    history,
    apiJobs = [],
    featuredJobs = [],
    activeJobs = [],
    categories = [],
    maxKeywords = 6,
    maxQuickJobs = 4,
  } = params

  const cleanQuery = query.replace(/\s+/g, " ").trim()
  const foldedQuery = foldVi(cleanQuery)
  if (!foldedQuery) {
    return { keywords: [], quickJobs: [] }
  }

  const queryWords = foldedQuery.split(" ").filter(Boolean)
  const matchesQuery = (target: string) => {
    const foldedTarget = foldVi(target)
    return foldedTarget.includes(foldedQuery) || queryWords.every((w) => foldedTarget.includes(w))
  }

  const keywords: AutocompleteKeywordItem[] = []
  const seenKeywords = new Set<string>()

  const pushKeyword = (item: AutocompleteKeywordItem) => {
    const k = foldVi(item.keyword)
    if (!k || seenKeywords.has(k) || keywords.length >= maxKeywords) return
    seenKeywords.add(k)
    keywords.push(item)
  }

  // 1. Ưu tiên các từ khóa trong Lịch sử tìm kiếm khớp với chữ đang gõ
  for (const h of history) {
    if (matchesQuery(h.keyword)) {
      pushKeyword({
        keyword: h.keyword,
        source: "history",
        hint: "Đã tìm gần đây",
      })
    }
  }

  // 2. Khớp với Ngành nghề thật từ Backend (Categories)
  for (const cat of categories) {
    if (matchesQuery(cat.name)) {
      pushKeyword({
        keyword: cat.name,
        source: "category",
        hint: cat.totalActiveJobs > 0 ? `Ngành nghề • ${cat.totalActiveJobs} việc` : "Ngành nghề",
      })
    }
  }

  // 3. Kết hợp dữ liệu việc làm thật từ API (/jobs, /jobs/featured)
  const combinedJobs: QuickJobPreviewItem[] = []
  const seenJobIds = new Set<number>()

  const formatApiJobSalary = (j: JobSummaryDto) => {
    const display = (j as { salaryDisplay?: string | null }).salaryDisplay
    if (display) return display
    return j.salaryPerHour && j.salaryPerHour > 0 ? `${money(j.salaryPerHour)}/giờ` : "Thỏa thuận"
  }

  for (const j of [...apiJobs, ...featuredJobs, ...activeJobs]) {
    if (!seenJobIds.has(j.id)) {
      seenJobIds.add(j.id)
      combinedJobs.push({
        id: j.id,
        title: j.title,
        companyName: j.companyName,
        address: j.address,
        salaryText: formatApiJobSalary(j),
        urgent: j.urgent,
        categoryName: j.categoryName,
      })
    }
  }

  const matchingQuickJobs: QuickJobPreviewItem[] = []

  for (const job of combinedJobs) {
    const titleMatched = matchesQuery(job.title)
    const companyMatched = matchesQuery(job.companyName)
    const catMatched = job.categoryName ? matchesQuery(job.categoryName) : false
    const addrMatched = matchesQuery(job.address)

    if (titleMatched) {
      pushKeyword({
        keyword: job.title,
        source: "job",
        hint: job.companyName,
      })
    }

    if (companyMatched) {
      pushKeyword({
        keyword: job.companyName,
        source: "company",
        hint: "Nhà tuyển dụng",
      })
    }

    if (titleMatched || companyMatched || catMatched || addrMatched) {
      if (matchingQuickJobs.length < maxQuickJobs) {
        matchingQuickJobs.push(job)
      }
    }
  }

  // 4. Khớp với Khu vực quận/huyện Hà Nội
  for (const d of districts) {
    if (matchesQuery(d) || matchesQuery(`Việc làm ${d}`)) {
      pushKeyword({
        keyword: d,
        source: "district",
        hint: "Khu vực Hà Nội",
      })
    }
  }

  return {
    keywords,
    quickJobs: matchingQuickJobs,
  }
}

/**
 * Tách chuỗi thành các phần thường và phần khớp từ khóa (hỗ trợ cả khi gõ tiếng Việt không dấu)
 * để hiển thị in đậm (highlight) giống TikTok
 */
export function splitHighlightParts(
  text: string,
  query: string
): Array<{ text: string; highlight: boolean }> {
  const cleanQuery = foldVi(query)
  if (!cleanQuery || !text) {
    return [{ text, highlight: false }]
  }

  // Ánh xạ từng vị trí ký tự trong chuỗi đã bỏ dấu về vị trí gốc trong `text`
  const foldedChars: string[] = []
  const origIndices: number[] = []

  for (let i = 0; i < text.length; i++) {
    const chFolded = text[i]
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "")
      .replace(/[đĐ]/g, "d")
      .toLowerCase()

    for (let j = 0; j < chFolded.length; j++) {
      foldedChars.push(chFolded[j])
      origIndices.push(i)
    }
  }

  const foldedFull = foldedChars.join("")
  const matchIdx = foldedFull.indexOf(cleanQuery)

  if (matchIdx === -1) {
    return [{ text, highlight: false }]
  }

  const startOrig = origIndices[matchIdx]
  const endFoldedIdx = Math.min(foldedChars.length - 1, matchIdx + cleanQuery.length - 1)
  const endOrig = origIndices[endFoldedIdx] + 1

  const parts: Array<{ text: string; highlight: boolean }> = []
  if (startOrig > 0) {
    parts.push({ text: text.slice(0, startOrig), highlight: false })
  }
  parts.push({ text: text.slice(startOrig, endOrig), highlight: true })
  if (endOrig < text.length) {
    parts.push({ text: text.slice(endOrig), highlight: false })
  }

  return parts
}
