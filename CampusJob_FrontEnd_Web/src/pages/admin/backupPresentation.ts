import type { Backup } from "../../api/admin"

export const operationPending = (status: string) => ["QUEUED", "CREATING", "RUNNING"].includes(status.toUpperCase())
export const canRestoreBackup = (backup: Backup) => backup.status.toUpperCase() === "COMPLETED" &&
  backup.sizeBytes != null && backup.sizeBytes > 0 && !!backup.sha256?.trim()

export function backupDate(value: string | null | undefined, kind: "date" | "time" = "date") {
  if (!value) return "—"
  const date = new Date(/(?:Z|[+-][0-9]{2}:[0-9]{2})$/i.test(value) ? value : value + "Z")
  if (Number.isNaN(date.getTime())) return "—"
  const options: Intl.DateTimeFormatOptions = { timeZone: "Asia/Ho_Chi_Minh" }
  return kind === "date" ? date.toLocaleDateString("vi-VN", { ...options, day: "2-digit", month: "2-digit", year: "numeric" })
    : date.toLocaleTimeString("vi-VN", { ...options, hour: "2-digit", minute: "2-digit", hourCycle: "h23" })
}

export function backupRequestName(retry?: Backup, date = new Date()) {
  if (retry) return `${retry.backupName.slice(0, 210)}-retry-${date.getTime()}`
  const time = date.toLocaleTimeString("en-GB", { timeZone: "Asia/Ho_Chi_Minh", hourCycle: "h23" }).replace(/:/g, "")
  const day = date.toLocaleDateString("sv-SE", { timeZone: "Asia/Ho_Chi_Minh", year: "numeric", month: "2-digit", day: "2-digit" })
  return `backup-manual-${day}-${time}`
}
