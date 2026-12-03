import type { ReactNode } from "react"
import { Modal } from "./seeker"
import { Button } from "./ui"

export interface ConfirmDialogProps {
  open: boolean
  title: string
  description: ReactNode
  details?: ReactNode
  confirmLabel?: string
  cancelLabel?: string
  tone?: "primary" | "danger" | "warning"
  busy?: boolean
  focusCancel?: boolean
  onConfirm: () => void
  onClose: () => void
}

export function ConfirmDialog({
  open,
  title,
  description,
  details,
  confirmLabel = "Xác nhận",
  cancelLabel = "Hủy",
  tone = "primary",
  busy = false,
  focusCancel = false,
  onConfirm,
  onClose,
}: ConfirmDialogProps) {
  if (!open) return null

  const confirmBtnCls =
    tone === "danger"
      ? "!bg-danger !text-white hover:!opacity-95"
      : tone === "warning"
        ? "!bg-amber-600 !text-white hover:!bg-amber-700"
        : ""

  const calloutCls =
    tone === "danger"
      ? "border-danger/25 bg-danger/5 text-ink"
      : tone === "warning"
        ? "border-amber-300 bg-amber-50/80 text-amber-950"
        : "border-brand/20 bg-sky/40 text-navy"

  return (
    <Modal title={title} onClose={() => { if (!busy) onClose() }} className="max-w-md">
      <div className="space-y-4">
        <div className="text-sm leading-relaxed text-ink-soft">{description}</div>
        {details && (
          <div className={`rounded-2xl border p-3.5 text-xs leading-relaxed ${calloutCls}`}>
            {details}
          </div>
        )}
        <div className="flex flex-wrap justify-end gap-2.5 pt-2">
          <Button
            type="button"
            variant="ghost"
            autoFocus={focusCancel}
            onClick={onClose}
            disabled={busy}
          >
            {cancelLabel}
          </Button>
          <Button
            type="button"
            onClick={onConfirm}
            disabled={busy}
            className={confirmBtnCls}
          >
            {busy ? "Đang xử lý..." : confirmLabel}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
