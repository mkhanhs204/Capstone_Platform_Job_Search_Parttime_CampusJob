import { useEffect, useRef, useState, type FormEvent } from "react"
import { adminApi, type Backup } from "../api/admin"
import { getErrorMessage } from "../api/client"
import { backupDate, backupRequestName } from "../pages/admin/backupPresentation"
import { apiFieldErrors } from "../pages/admin/formValidation"
import { AdminDialog } from "./adminData"
import { Button } from "./ui"

export default function AdminBackupForm({ retry, onClose, onAccepted }: {
  retry?: Backup
  onClose: () => void
  onAccepted: (message: string) => void
}) {
  const [now, setNow] = useState(() => new Date())
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")
  const [nameVersion, setNameVersion] = useState(0)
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
      const result = await adminApi.createBackup(name, retry?.reason?.trim() ?? "")
      onAccepted(`Đã tiếp nhận tác vụ sao lưu #${result.backupId}. Vui lòng theo dõi trạng thái trong danh sách.`)
    } catch (cause) {
      const fields = apiFieldErrors<{ name: string; reason: string }>(cause, ["name", "reason"], { backupname: "name" })
      if (fields.name) setNameVersion(version => version + 1)
      setError(fields.name ? `${fields.name} Tên được cập nhật tự động; vui lòng thử lại.` : fields.reason ?? getErrorMessage(cause))
      setNow(new Date())
    } finally {
      pending.current = false
      setBusy(false)
    }
  }

  return <AdminDialog
    title={retry ? "Thử lại sao lưu" : "Tạo bản sao lưu mới"}
    subtitle="Tạo bản sao lưu dữ liệu hiện tại của hệ thống."
    icon={<BackupFormIcon name="database" />}
    size="compact"
    showCloseLabel={false}
    onClose={onClose}
    busy={busy}
  >
    <form noValidate onSubmit={submit} aria-busy={busy}>
      {retry && <p className="mb-4 rounded-xl bg-butter p-3 text-xs leading-5 text-navy">Tạo yêu cầu mới cho <b className="break-all">{retry.backupName}</b>. Lịch sử lần thất bại vẫn được giữ lại.</p>}
      <dl className="space-y-4">
        <div>
          <dt className="mb-2 flex items-center justify-between gap-3 text-sm font-semibold text-navy">
            Tên bản sao lưu
            <span className="inline-flex items-center gap-1.5 rounded-full bg-mint px-2 py-0.5 text-[10px] font-medium text-[#12793a]"><span className="size-1.5 rounded-full bg-current" />Tự động tạo</span>
          </dt>
          <dd className="flex min-h-11 items-center gap-3 rounded-xl border-2 border-rule bg-snow px-3 py-2.5 text-navy">
            <BackupFormIcon name="folder" />
            <span className="break-all font-mono text-xs font-medium">{name}</span>
          </dd>
          <p className="mt-1.5 text-xs leading-5 text-ink-soft">Hệ thống tự động sinh tên theo thời gian thực hiện.</p>
        </div>
        <div>
          <dt className="mb-2 text-sm font-semibold text-navy">Loại sao lưu</dt>
          <dd className="flex items-start gap-3 rounded-xl border-2 border-rule bg-snow px-3 py-3">
            <span className="mt-0.5 text-brand"><BackupFormIcon name="archive" /></span>
            <div>
              <p className="text-sm font-semibold text-navy">Sao lưu toàn bộ (Full Backup)</p>
              <p className="mt-1 text-xs leading-5 text-ink-soft">Đóng gói toàn bộ cơ sở dữ liệu hiện tại.</p>
            </div>
          </dd>
        </div>
        <div>
          <dt className="mb-2 text-sm font-semibold text-navy">Thời gian tạo</dt>
          <dd className="flex min-h-11 flex-wrap items-center gap-2 rounded-xl border-2 border-rule bg-snow px-3 py-2.5 text-navy">
            <BackupFormIcon name="calendar" />
            <time dateTime={timestamp} className="text-sm">{backupDate(timestamp)} {backupDate(timestamp, "time")}</time>
            <span className="ml-auto text-xs text-ink-soft">{busy ? "Đang gửi…" : "Hiện tại"}</span>
          </dd>
        </div>
      </dl>
      {error && <p role="alert" className="mt-4 rounded-xl bg-pink p-3 text-sm text-danger">{error}</p>}
      <div className="-mx-6 -mb-6 mt-5 flex flex-wrap items-center justify-end gap-3 border-t border-rule bg-snow px-6 py-4">
        <Button type="button" variant="ghost" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button type="submit" disabled={busy}><BackupFormIcon name="archive" />{busy ? "Đang gửi…" : "Tạo bản sao lưu"}</Button>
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
