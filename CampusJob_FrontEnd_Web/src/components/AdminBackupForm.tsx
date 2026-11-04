import { useEffect, useRef, useState, type FormEvent } from "react"
import { adminApi, type Backup } from "../api/admin"
import { getErrorMessage } from "../api/client"
import { backupDate, backupRequestName } from "../pages/admin/backupPresentation"
import { apiFieldErrors } from "../pages/admin/formValidation"
import { AdminDialog } from "./adminData"
import { Button } from "./ui"

const QUICK_NOTES = [
  "Sao lưu định kỳ",
  "Trước khi bảo trì hệ thống",
  "Trước khi cập nhật dữ liệu",
]

export default function AdminBackupForm({ retry, onClose, onAccepted }: {
  retry?: Backup
  onClose: () => void
  onAccepted: (message: string) => void
}) {
  const [now, setNow] = useState(() => new Date())
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")
  const [nameVersion, setNameVersion] = useState(0)
  const [note, setNote] = useState(() => retry?.reason?.trim() || "Sao lưu định kỳ")
  const pending = useRef(false)
  const name = backupRequestName(retry, now) + (nameVersion ? `-${nameVersion}` : "")
  const timestamp = now.toISOString()

  useEffect(() => {
    if (busy) return
    const timer = setInterval(() => setNow(new Date()), 1000)
    return () => clearInterval(timer)
  }, [busy])

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (pending.current) return
    pending.current = true
    setBusy(true)
    setError("")
    try {
      const result = await adminApi.createBackup(name, note.trim() || "Sao lưu định kỳ")
      onAccepted(`Đã tạo yêu cầu sao lưu #${result.backupId}.`)
    } catch (cause) {
      const fields = apiFieldErrors<{ name: string; reason: string }>(cause, ["name", "reason"], { backupname: "name" })
      if (fields.name) setNameVersion(version => version + 1)
      setError(fields.name ? `${fields.name} Tên đã được cập nhật tự động, vui lòng thử lại.` : fields.reason ?? getErrorMessage(cause))
      setNow(new Date())
    } finally {
      pending.current = false
      setBusy(false)
    }
  }

  return <AdminDialog
    title={retry ? "Thử lại sao lưu" : "Tạo bản sao lưu mới"}
    subtitle="Lưu trữ toàn bộ dữ liệu hiện tại của hệ thống."
    icon={<BackupFormIcon name="database" />}
    size="compact"
    showCloseLabel={false}
    onClose={onClose}
    busy={busy}
  >
    <form noValidate onSubmit={submit} aria-busy={busy}>
      {retry && (
        <p className="mb-4 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] p-3 text-xs leading-5 text-[#92400E]">
          Tạo lại bản sao lưu cho <b className="break-all font-mono">{retry.backupName}</b>.
        </p>
      )}
      <dl className="space-y-4">
        <div>
          <dt className="mb-1.5 flex items-center justify-between gap-3 text-xs font-semibold text-[#111827]">
            <label htmlFor="backup-note-input">Ghi chú bản sao lưu</label>
            <span className="text-[11px] font-normal text-[#64748B]">Tùy chọn</span>
          </dt>
          <dd>
            <input
              id="backup-note-input"
              type="text"
              maxLength={160}
              value={note}
              disabled={busy}
              onChange={(e) => setNote(e.target.value)}
              placeholder="Ví dụ: Trước khi bảo trì hệ thống..."
              className="h-10 w-full rounded-xl border border-[#E2E8F0] bg-white px-3.5 text-sm text-[#111827] placeholder:text-[#94A3B8] focus:border-[#2563EB] focus:outline-none focus:ring-2 focus:ring-[#2563EB]/15"
            />
            <div className="mt-2 flex flex-wrap gap-1.5">
              {QUICK_NOTES.map((preset) => (
                <button
                  key={preset}
                  type="button"
                  disabled={busy}
                  onClick={() => setNote(preset)}
                  className={`rounded-lg border px-2.5 py-1 text-[11px] font-medium transition-colors ${
                    note === preset
                      ? "border-[#BFDBFE] bg-[#EFF6FF] text-[#1D4ED8]"
                      : "border-[#E2E8F0] bg-[#F8FAFC] text-[#475569] hover:border-[#CBD5E1] hover:text-[#111827]"
                  }`}
                >
                  {preset}
                </button>
              ))}
            </div>
          </dd>
        </div>

        <div>
          <dt className="mb-1.5 flex items-center justify-between gap-3 text-xs font-semibold text-[#111827]">
            Tên tệp sao lưu
            <span className="inline-flex items-center gap-1.5 rounded-full bg-[#DCFCE7] px-2.5 py-0.5 text-[11px] font-semibold text-[#166534]">
              <span className="size-1.5 rounded-full bg-[#16A34A]" />
              Tự động tạo
            </span>
          </dt>
          <dd className="flex min-h-10 items-center gap-2.5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-[#334155]">
            <BackupFormIcon name="folder" />
            <span className="break-all font-mono text-xs font-medium">{name}</span>
          </dd>
        </div>

        <div className="grid gap-3 sm:grid-cols-2">
          <div>
            <dt className="mb-1.5 text-xs font-semibold text-[#111827]">Phạm vi sao lưu</dt>
            <dd className="flex min-h-10 items-center gap-2.5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2">
              <span className="text-[#2563EB]"><BackupFormIcon name="archive" /></span>
              <span className="truncate text-xs font-semibold text-[#111827]">Toàn bộ cơ sở dữ liệu</span>
            </dd>
          </div>
          <div>
            <dt className="mb-1.5 text-xs font-semibold text-[#111827]">Thời gian tạo</dt>
            <dd className="flex min-h-10 items-center gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-[#111827]">
              <span className="text-[#64748B]"><BackupFormIcon name="calendar" /></span>
              <time dateTime={timestamp} className="text-xs font-semibold tabular-nums">
                {backupDate(timestamp, "time")} · {backupDate(timestamp)}
              </time>
            </dd>
          </div>
        </div>
      </dl>

      {error && (
        <p role="alert" className="mt-4 rounded-xl border border-[#FECACA] bg-[#FEE2E2] p-3 text-xs font-medium text-[#B91C1C]">
          {error}
        </p>
      )}

      <div className="mt-5 flex flex-wrap items-center justify-end gap-2.5 border-t border-[#E2E8F0] pt-4">
        <Button type="button" variant="ghost" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button type="submit" variant="primary" disabled={busy}>
          <BackupFormIcon name="archive" />
          {busy ? "Đang tạo…" : "Tạo bản sao lưu"}
        </Button>
      </div>
    </form>
  </AdminDialog>
}

function BackupFormIcon({ name }: { name: "database" | "folder" | "archive" | "calendar" }) {
  return <svg className="size-4 shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {name === "database" ? <><ellipse cx="12" cy="5" rx="8" ry="3" /><path d="M4 5v14c0 4 16 4 16 0V5M4 12c0 4 16 4 16 0" /></>
      : name === "folder" ? <path d="M3 7V4h7l2 3h9v13H3z" />
      : name === "archive" ? <><path d="M3 4h18v5H3zM5 9v11h14V9M10 13h4" /></>
      : <><rect x="3" y="5" width="18" height="16" rx="2" /><path d="M16 3v4M8 3v4M3 11h18" /></>}
  </svg>
}
