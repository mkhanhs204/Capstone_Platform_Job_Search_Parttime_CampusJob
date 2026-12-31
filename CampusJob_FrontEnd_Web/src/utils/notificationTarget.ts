import type { Role } from "../store"

const applicationResults = new Set([
  "APPLICATION_REJECTED", "APPLICATION_NO_SHOW", "SHIFT_COMPLETED", "APPLICATION_COMPLETED",
])

const recruiterEvents = new Set([
  "APPLICATION_WITHDRAWN", "OFFER_CONFIRMED", "OFFER_DECLINED",
  "AUTO_CANCELLED_CONFLICT", "AUTO_WITHDRAWN_CONFLICT",
])

const positiveId = (value: unknown) => {
  if (typeof value !== "string" && typeof value !== "number") return undefined
  return /^[1-9]\d*$/.test(String(value)) && Number.isSafeInteger(Number(value)) ? Number(value) : undefined
}

function readPayload(raw: unknown): Record<string, unknown> {
  try {
    const data = typeof raw === "string" ? JSON.parse(raw) : raw
    return data && typeof data === "object" && !Array.isArray(data) ? data : {}
  } catch {
    return {}
  }
}

// The inbox, SignalR and toast must resolve the same destination, including older rows without targetUrl.
export function notificationTarget(role: Role | undefined, kind: string | undefined, raw: unknown): string | undefined {
  const p = readPayload(raw)
  const type = kind?.trim().toUpperCase()
  const job = positiveId(p.jobId)
  const id = positiveId(p.applicationId)
  const expired = type === "JOB_OFFER_EXPIRED" || type === "APPLICATION_OFFER_EXPIRED"
  if (role === "manager" && type === "JOB_MODERATION") {
    return job ? `/manager/jobs?jobId=${job}` : "/manager/jobs"
  }
  if (role === "recruiter") {
    if (type === "NEW_APPLICATION") return job ? `/r/job/${job}` : "/r/candidates"
    if (expired || recruiterEvents.has(type ?? "")) {
      return job && id ? `/r/candidate/${job}/${id}` : job ? `/r/job/${job}` : "/r/candidates"
    }
    if (type === "JOB_MODERATION" && job) {
      return String(p.decision ?? p.status).toUpperCase() === "CHANGES_REQUESTED"
        ? `/r/edit/${job}` : `/r/job/${job}`
    }
  }
  // Lời mời mới và lời nhắc trước hạn đều mở thẳng lời mời.
  const received = type === "JOB_OFFER_RECEIVED" || type === "APPLICATION_OFFERED" ||
    type === "JOB_OFFER_REMINDER" || type === "OFFER_REMINDER"
  if (role === "seeker" && (expired || received || applicationResults.has(type ?? ""))) {
    return `/applications?tab=${received ? "offers" : "applied"}` + (id ? `&applicationId=${id}` : "")
  }
  const rawUrl = p.targetUrl || p.url
  if (typeof rawUrl === "string") {
    const target = rawUrl.trim().replace(/^#\/jobs\/(\d+)$/, "/job/$1")
    // Allow only internal destinations for the current portal. Reject ambiguous paths before navigation.
    const path = target.split(/[?#]/)[0]
    if (/^\/[a-zA-Z0-9_-]+(?:\/[a-zA-Z0-9_-]+)*$/.test(path) && !/[\\\x00-\x1f]/.test(target)) {
      const root = path.split("/")[1]
      if ((role === "admin" && root === "admin") || (role === "manager" && root === "manager")
          || (role === "recruiter" && root === "r")
          || (role === "seeker" && ["applications", "jobs", "job", "me", "preferences"].includes(root))
          || root === "notifications") return target
    }
  }
  if (role === "seeker" && p.alertMode === "digest" && p.minScore != null) {
    const ids = Array.isArray(p.jobIds) ? p.jobIds.map(positiveId).filter(Boolean).join(",") : ""
    return `/jobs?tab=matching&minScore=${encodeURIComponent(String(p.minScore))}` +
      (ids ? `&alertJobs=${encodeURIComponent(ids)}` : "")
  }
  if (job && role === "seeker") return `/job/${job}`
  if (job && role === "recruiter") return `/r/job/${job}`
  return undefined
}
