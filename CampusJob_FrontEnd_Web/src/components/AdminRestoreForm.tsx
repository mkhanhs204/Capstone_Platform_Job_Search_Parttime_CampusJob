import { useId, useState, type FormEvent } from "react"
import { adminApi, type Backup } from "../api/admin"
import { backupDate, canRestoreBackup } from "../utils/backupPresentation"
import { validateRestore } from "../utils/formValidation"
import { AdminDialog } from "./adminData"
import { Button } from "./ui"
import useAdminForm from "../utils/useAdminForm"

export default function AdminRestoreForm({ backup, onClose, onAccepted }: {
  backup: Backup
  onClose: () => void
  onAccepted: (message: string) => void
}) {
  const id = useId()
  const [applyToPrimary, setApplyToPrimary] = useState(false)
  const editor = useAdminForm({
    reason: `Khôi phục dữ liệu từ bản sao lưu ${backup.backupName}.`,
    confirm: "",
  }, validateRestore)
  const { values: { confirm }, errors, error, busy } = editor
  const confirmed = confirm.trim() === "KHOI PHUC"
  const restorable = canRestoreBackup(backup)

  const submit = (event: FormEvent<HTMLFormElement>) => {
    if (!restorable) { event.preventDefault(); return }
    return editor.submit(event, async values => {
      const result = await adminApi.createRestore(backup.id, values.reason, applyToPrimary)
      onAccepted(applyToPrimary
        ? `Đã gửi yêu cầu khôi phục #${result.restoreId} vào cơ sở dữ liệu chính.`
        : `Đã gửi yêu cầu khôi phục #${result.restoreId} vào cơ sở dữ liệu kiểm tra (${result.targetDatabase}).`)
    })
  }

  return <AdminDialog
    title="Xác nhận khôi phục dữ liệu"
    subtitle="Khôi phục dữ liệu hệ thống từ bản sao lưu đã chọn."
    icon={<RestoreIcon name="restore" />}
    size="compact"
    showCloseLabel={false}
    busy={busy}
    onClose={onClose}
  >
    <form noValidate onSubmit={submit} aria-busy={busy}>
      {/* Thông tin bản sao lưu được chọn */}
      <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5">
        <div className="flex items-center justify-between gap-2">
          <span className="text-[11px] font-medium text-[#64748B]">Bản sao lưu được chọn</span>
          <span className="text-[11px] font-medium tabular-nums text-[#64748B]">
            {backupDate(backup.createdAtUtc, "time")} · {backupDate(backup.createdAtUtc)}
          </span>
        </div>
        <p className="mt-0.5 break-all font-mono text-xs font-semibold text-[#111827]">
          {backup.backupName}
        </p>
      </div>

      {/* Hộp lưu ý */}
      <div className="mt-2.5 flex items-start gap-2.5 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-3.5 py-2.5 text-[#92400E]">
        <span className="mt-0.5 shrink-0 text-[#D97706]"><RestoreIcon name="warning" /></span>
        <div className="text-xs leading-[18px]">
          <p className="font-semibold text-[#92400E]">Lưu ý trước khi thực hiện</p>
          <p className="mt-0.5 text-[#92400E]/90">
            Bản sao lưu này chứa dữ liệu đến <b>{backupDate(backup.createdAtUtc, "time")} ngày {backupDate(backup.createdAtUtc)}</b>. Các thay đổi sau thời điểm này sẽ không có trong bản phục hồi.
          </p>
        </div>
      </div>

      {/* Chế độ khôi phục đặt song song 2 cột cho gọn không cần cuộn */}
      <fieldset className="mt-3" disabled={busy}>
        <legend className="mb-1.5 text-xs font-semibold text-[#111827]">Phương thức khôi phục</legend>
        <div className="grid gap-2.5 sm:grid-cols-2">
          <label className={`flex cursor-pointer items-start gap-2.5 rounded-xl border p-2.5 transition-colors ${!applyToPrimary ? "border-[#2563EB] bg-[#EFF6FF]/60 ring-1 ring-[#2563EB]/20" : "border-[#E2E8F0] bg-white hover:bg-[#F8FAFC]"}`}>
            <input
              type="radio"
              name="restore-mode"
              checked={!applyToPrimary}
              onChange={() => setApplyToPrimary(false)}
              className="mt-0.5 size-4 shrink-0 text-[#2563EB] focus:ring-[#2563EB]"
            />
            <div className="min-w-0 text-xs">
              <span className="block font-semibold leading-snug text-[#111827]">
                Bản kiểm tra <span className="text-[#1D4ED8]">(Khuyến nghị)</span>
              </span>
              <p className="mt-1 leading-[17px] text-[#64748B]">
                Tạo CSDL độc lập để kiểm tra trước, không ảnh hưởng hệ thống đang chạy.
              </p>
            </div>
          </label>

          <label className={`flex cursor-pointer items-start gap-2.5 rounded-xl border p-2.5 transition-colors ${applyToPrimary ? "border-[#DC2626] bg-[#FEF2F2] ring-1 ring-[#DC2626]/20" : "border-[#E2E8F0] bg-white hover:bg-[#F8FAFC]"}`}>
            <input
              type="radio"
              name="restore-mode"
              checked={applyToPrimary}
              onChange={() => setApplyToPrimary(true)}
              className="mt-0.5 size-4 shrink-0 text-[#DC2626] focus:ring-[#DC2626]"
            />
            <div className="min-w-0 text-xs">
              <span className={`block font-semibold leading-snug ${applyToPrimary ? "text-[#B91C1C]" : "text-[#111827]"}`}>
                Ghi đè Database chính
              </span>
              <p className={`mt-1 leading-[17px] ${applyToPrimary ? "text-[#B91C1C]" : "text-[#64748B]"}`}>
                Thay thế toàn bộ dữ liệu hiện tại bằng bản sao lưu này. Chỉ dùng khi bảo trì.
              </p>
            </div>
          </label>
        </div>
      </fieldset>

      {/* Ô nhập mã xác nhận */}
      <div className="mt-3">
        <label htmlFor={id + "-confirm"} className="mb-1 block text-xs font-semibold text-[#111827]">
          Nhập <code className="rounded bg-[#F1F5F9] px-1.5 py-0.5 font-mono font-bold text-[#111827]">KHOI PHUC</code> để xác nhận
        </label>
        <div className="relative">
          <input
            id={id + "-confirm"}
            name="confirm"
            required
            autoComplete="off"
            spellCheck={false}
            maxLength={9}
            value={confirm}
            disabled={busy}
            placeholder="KHOI PHUC"
            aria-invalid={!!errors.confirm}
            aria-describedby={[errors.confirm && id + "-error", confirmed && id + "-valid"].filter(Boolean).join(" ")}
            onChange={event => editor.change("confirm", event.target.value)}
            onBlur={() => editor.blur("confirm")}
            className={"h-9 w-full rounded-xl border bg-white px-3.5 pr-10 font-mono text-xs font-semibold tracking-wide text-[#111827] placeholder:font-normal placeholder:text-[#94A3B8] focus:border-[#2563EB] focus:outline-none focus:ring-2 focus:ring-[#2563EB]/15 disabled:opacity-60 " + (errors.confirm ? "border-[#DC2626]" : confirmed ? "border-[#16A34A]" : "border-[#E2E8F0]")}
          />
          {confirmed && (
            <span id={id + "-valid"} className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-[#16A34A]">
              <RestoreIcon name="check" />
              <span className="sr-only">Đã nhập đúng mã xác nhận</span>
            </span>
          )}
        </div>
        {errors.confirm && <p id={id + "-error"} className="mt-1 text-xs text-[#B91C1C]">{errors.confirm}</p>}
      </div>

      {!restorable && (
        <p role="alert" className="mt-3 rounded-xl border border-[#FECACA] bg-[#FEE2E2] px-3 py-2 text-xs font-medium text-[#B91C1C]">
          Bản sao lưu này chưa đủ điều kiện để khôi phục.
        </p>
      )}
      {(errors.reason || error) && (
        <p role="alert" className="mt-3 rounded-xl border border-[#FECACA] bg-[#FEE2E2] px-3 py-2 text-xs font-medium text-[#B91C1C]">
          {errors.reason || error}
        </p>
      )}

      {/* Footer đồng bộ kích thước & bo góc nút */}
      <div className="mt-3.5 flex flex-wrap items-center justify-end gap-2.5 border-t border-[#E2E8F0] pt-3">
        <Button type="button" variant="ghost" className="!px-5 !py-2" disabled={busy} onClick={onClose}>Hủy</Button>
        <button
          type="submit"
          disabled={busy || !confirmed || !restorable}
          className={`inline-flex items-center justify-center gap-2 rounded-full px-5 py-2 text-sm font-semibold text-white transition-colors cursor-pointer disabled:cursor-not-allowed disabled:opacity-45 ${
            applyToPrimary
              ? "bg-[#DC2626] hover:bg-[#B91C1C]"
              : "bg-[#D97706] hover:bg-[#B45309]"
          }`}
        >
          <RestoreIcon name="restore" />
          {busy ? "Đang xử lý…" : applyToPrimary ? "Khôi phục & Ghi đè" : "Xác nhận khôi phục"}
        </button>
      </div>
    </form>
  </AdminDialog>
}

function RestoreIcon({ name }: { name: "restore" | "warning" | "info" | "check" }) {
  return <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {name === "restore" ? <><path d="M3 4v6h6M3 10a9 9 0 1 1 1 8" /><path d="M12 7v5l3 2" /></>
      : name === "warning" ? <><path d="m12 3 10 18H2zM12 9v5M12 17h.01" /></>
      : name === "check" ? <><circle cx="12" cy="12" r="9" /><path d="m8 12 3 3 5-6" /></>
      : <><circle cx="12" cy="12" r="9" /><path d="M12 11v6M12 7h.01" /></>}
  </svg>
}
