import { useId, type FormEvent } from "react"
import { adminApi, type Backup } from "../api/admin"
import { canRestoreBackup } from "../pages/admin/backupPresentation"
import { validateRestore } from "../pages/admin/formValidation"
import { AdminDialog } from "./adminData"
import { Button } from "./ui"
import useAdminForm from "./useAdminForm"

export default function AdminRestoreForm({ backup, onClose, onAccepted }: {
  backup: Backup
  onClose: () => void
  onAccepted: (message: string) => void
}) {
  const id = useId()
  const editor = useAdminForm({
    reason: `Quản trị viên xác nhận khôi phục dữ liệu từ bản sao lưu ${backup.backupName}.`,
    confirm: "",
  }, validateRestore)
  const { values: { confirm }, errors, error, busy } = editor
  const confirmed = confirm === "KHOI PHUC"
  const restorable = canRestoreBackup(backup)
  const submit = (event: FormEvent<HTMLFormElement>) => {
    if (!restorable) { event.preventDefault(); return }
    return editor.submit(event, async values => {
      const result = await adminApi.createRestore(backup.id, values.reason)
      onAccepted(`Đã tiếp nhận khôi phục #${result.restoreId} vào ${result.targetDatabase}. Vui lòng theo dõi trạng thái trong lịch sử khôi phục.`)
    })
  }

  return <AdminDialog
    title="Xác nhận khôi phục dữ liệu"
    titleContent={<span className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm font-normal">
      <span>Khôi phục từ bản sao lưu:</span>
      <code className="max-w-full break-all rounded-lg bg-sky px-2 py-1 font-mono text-[11px] font-semibold text-navy">{backup.backupName}</code>
    </span>}
    icon={<RestoreIcon name="restore" />}
    size="compact"
    showCloseLabel={false}
    busy={busy}
    onClose={onClose}
  >
    <form noValidate onSubmit={submit} aria-busy={busy}>
      <p className="text-sm leading-6 text-ink-soft">
        Bản phục hồi chứa dữ liệu tại thời điểm bản sao lưu được tạo. Các thay đổi phát sinh sau thời điểm đó sẽ không nằm trong bản phục hồi.
      </p>

      <div className="mt-4 flex items-start gap-3 rounded-xl bg-butter p-4 text-navy">
        <span className="mt-0.5 shrink-0"><RestoreIcon name="warning" /></span>
        <div>
          <p className="text-sm font-semibold">Lưu ý quan trọng</p>
          <p className="mt-1 text-xs leading-5 text-ink-soft">Yêu cầu được xử lý dưới nền. Sau khi xác nhận, theo dõi tiến trình tại mục Lịch sử khôi phục.</p>
        </div>
      </div>

      <div className="mt-5">
        <label htmlFor={id + "-confirm"} className="mb-2 block text-sm font-medium text-navy">Nhập <strong className="font-mono font-semibold">KHOI PHUC</strong> để xác nhận</label>
        <div className="relative">
          <input id={id + "-confirm"} name="confirm" required autoComplete="off" spellCheck={false}
            maxLength={9} value={confirm} disabled={busy} placeholder="KHOI PHUC"
            aria-invalid={!!errors.confirm}
            aria-describedby={[id + "-hint", errors.confirm && id + "-error", confirmed && id + "-valid"].filter(Boolean).join(" ")}
            onChange={event => editor.change("confirm", event.target.value)} onBlur={() => editor.blur("confirm")}
            className={"w-full rounded-xl border-2 bg-snow px-3 py-3 pr-11 font-mono text-sm tracking-wide text-navy placeholder:text-ink-soft/45 focus:border-brand focus:bg-white focus:outline-none disabled:opacity-60 " + (errors.confirm ? "border-danger" : "border-rule")} />
          {confirmed && <span id={id + "-valid"} className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-[#12793a]"><RestoreIcon name="check" /><span className="sr-only">Đã nhập đúng nội dung xác nhận</span></span>}
        </div>
        {errors.confirm && <p id={id + "-error"} className="mt-1 text-xs text-danger">{errors.confirm}</p>}
        <p id={id + "-hint"} className="mt-2 flex items-start gap-1.5 text-xs leading-5 text-ink-soft"><span className="mt-0.5 shrink-0"><RestoreIcon name="info" /></span>Hệ thống tạo cơ sở dữ liệu khôi phục riêng để kiểm tra dữ liệu.</p>
      </div>

      {!restorable && <p role="alert" className="mt-4 rounded-xl bg-pink p-3 text-sm text-danger">Bản sao lưu này chưa đủ điều kiện khôi phục.</p>}
      {(errors.reason || error) && <p role="alert" className="mt-4 rounded-xl bg-pink p-3 text-sm text-danger">{errors.reason || error}</p>}

      <div className="mt-6 flex flex-wrap justify-end gap-3">
        <Button type="button" variant="ghost" disabled={busy} onClick={onClose}>Hủy</Button>
        <Button type="submit" disabled={busy || !confirmed || !restorable}><RestoreIcon name="restore" />{busy ? "Đang gửi…" : "Khôi phục dữ liệu"}</Button>
      </div>
    </form>
  </AdminDialog>
}

function RestoreIcon({ name }: { name: "restore" | "warning" | "info" | "check" }) {
  return <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {name === "restore" ? <><path d="M3 4v6h6M3 10a9 9 0 1 1 1 8" /><path d="M12 7v5l3 2" /></>
      : name === "warning" ? <><path d="m12 3 10 18H2zM12 9v5M12 17h.01" /></>
      : name === "check" ? <><circle cx="12" cy="12" r="9" /><path d="m8 12 3 3 5-6" /></>
      : <><circle cx="12" cy="12" r="9" /><path d="M12 11v6M12 7h.01" /></>}
  </svg>
}
