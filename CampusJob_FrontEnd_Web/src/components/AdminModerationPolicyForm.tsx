import { useId, type FormEvent } from "react"
import { adminApi, type Policy, type PolicyAction, type PolicyInput, type PolicyScope } from "../api/admin"
import { validatePolicy } from "../pages/admin/formValidation"
import { AdminDialog } from "./adminData"
import { Button, Field } from "./ui"
import useAdminForm from "./useAdminForm"

const scopes: { value: PolicyScope; label: string }[] = [
  { value: "JOB", label: "Tin tuyển dụng" },
  { value: "POST", label: "Bài cộng đồng" },
  { value: "COMMENT", label: "Bình luận" },
  { value: "REVIEW", label: "Đánh giá" },
  { value: "ALL", label: "Tất cả" },
]
const actions: { value: PolicyAction; label: string; description: string }[] = [
  { value: "FLAG", label: "Cảnh báo tài khoản", description: "Cảnh báo vi phạm vào tài khoản người đăng (quá 5 lần khóa vĩnh viễn)." },
  { value: "HIDE", label: "Ẩn nội dung", description: "Tạm ẩn, không hiển thị công khai." },
  { value: "PENDING_REVIEW", label: "Chờ duyệt", description: "Chuyển vào hàng đợi kiểm duyệt viên." },
]

export default function AdminModerationPolicyForm({ policy, onClose, onSaved }: {
  policy?: Policy
  onClose: () => void
  onSaved: () => void
}) {
  const id = useId()
  const editor = useAdminForm<Omit<PolicyInput, "confidenceThreshold"> & { confidenceThreshold: string }>({
    ruleName: policy?.ruleName ?? "",
    ruleScope: policy?.ruleScope ?? "ALL",
    confidenceThreshold: String(policy?.confidenceThreshold ?? 80),
    moderationAction: policy?.moderationAction ?? "PENDING_REVIEW",
    isActive: policy?.isActive ?? true,
  }, validatePolicy)
  const { values: form, busy, error, errors } = editor
  const threshold = Number(form.confidenceThreshold)
  const sliderValue = Number.isFinite(threshold) ? Math.min(100, Math.max(0, threshold)) : 0
  const validThreshold = form.confidenceThreshold.trim() !== "" && Number.isFinite(threshold) && threshold >= 0 && threshold <= 100
  const submit = (event: FormEvent) => editor.submit(event, async values => {
    const input = { ...values, ruleName: values.ruleName.trim(), confidenceThreshold: Number(values.confidenceThreshold) }
    if (policy) await adminApi.updatePolicy(policy.id, input)
    else await adminApi.createPolicy(input)
    onSaved()
  })

  return <AdminDialog
    title={policy ? "Chỉnh sửa quy tắc kiểm duyệt AI" : "Tạo quy tắc kiểm duyệt AI"}
    subtitle={policy
      ? "Cập nhật điều kiện phát hiện và hành động xử lý của quy tắc."
      : "Thiết lập điều kiện để phát hiện và xử lý nội dung có dấu hiệu vi phạm."}
    showCloseLabel={false}
    onClose={onClose}
    busy={busy}
  >
    <form noValidate onSubmit={submit}>
      <fieldset disabled={busy} className="space-y-4">
        <div className="[&_input]:py-2 [&_input]:text-sm">
          <Field name="ruleName" label="Tên quy tắc *" required maxLength={150}
            placeholder="Ví dụ: Phát hiện tin tuyển dụng nghi vấn"
            value={form.ruleName} error={errors.ruleName}
            onChange={event => editor.change("ruleName", event.target.value)} onBlur={() => editor.blur("ruleName")} />
        </div>

        <fieldset aria-describedby={errors.ruleScope ? id + "-scope-error" : undefined} aria-invalid={!!errors.ruleScope}>
          <legend className="mb-2 text-sm font-semibold text-navy">Loại nội dung <span className="text-danger">*</span></legend>
          <div className="grid grid-cols-2 gap-1 rounded-xl border-2 border-rule bg-snow p-1 sm:grid-cols-5">
            {scopes.map(scope => <label key={scope.value} className="relative min-w-0 cursor-pointer">
              <input type="radio" name="ruleScope" value={scope.value} checked={form.ruleScope === scope.value} required
                className="peer sr-only" onChange={() => editor.change("ruleScope", scope.value)} onBlur={() => editor.blur("ruleScope")} />
              <span className="flex min-h-10 items-center justify-center rounded-lg px-2 py-2 text-center text-xs font-medium text-ink-soft transition-colors peer-checked:bg-white peer-checked:text-brand peer-checked:shadow-sm peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-focus-visible:outline-brand peer-disabled:cursor-not-allowed peer-disabled:opacity-60">{scope.label}</span>
            </label>)}
          </div>
          {errors.ruleScope && <p id={id + "-scope-error"} className="mt-1 text-xs text-danger">{errors.ruleScope}</p>}
        </fieldset>

        <div>
          <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
            <label htmlFor={id + "-threshold"} className="text-sm font-semibold text-navy">Ngưỡng phát hiện <span className="text-danger">*</span></label>
            <span className="text-xs text-ink-soft">Độ tin cậy của mô hình AI</span>
          </div>
          <div className="flex items-center gap-4">
            <input type="range" aria-label="Kéo ngưỡng phát hiện (%)" min={0} max={100} step={0.01} value={sliderValue}
              aria-describedby={id + "-threshold-hint"}
              onChange={event => editor.change("confidenceThreshold", event.target.value)} onBlur={() => editor.blur("confidenceThreshold")}
              style={{ background: `linear-gradient(to right, var(--color-brand) ${sliderValue}%, var(--color-mist) ${sliderValue}%)` }}
              className="h-2 min-w-0 flex-1 cursor-pointer appearance-none rounded-full accent-brand [&::-webkit-slider-thumb]:size-4 [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:border-2 [&::-webkit-slider-thumb]:border-brand [&::-webkit-slider-thumb]:bg-white [&::-moz-range-thumb]:size-3 [&::-moz-range-thumb]:rounded-full [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-brand [&::-moz-range-thumb]:bg-white" />
            <div className="relative w-24 shrink-0">
              <input id={id + "-threshold"} type="number" name="confidenceThreshold" required min={0} max={100} step={0.01}
                aria-label="Ngưỡng phát hiện (%)" aria-invalid={!!errors.confidenceThreshold}
                aria-describedby={id + (errors.confidenceThreshold ? "-threshold-error" : "-threshold-hint")}
                value={form.confidenceThreshold} onChange={event => editor.change("confidenceThreshold", event.target.value)} onBlur={() => editor.blur("confidenceThreshold")}
                className={"w-full rounded-xl border-2 bg-snow px-3 py-2 pr-7 text-sm text-navy [appearance:textfield] focus:border-brand focus:outline-none [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none " + (errors.confidenceThreshold ? "border-danger" : "border-rule")} />
              <span aria-hidden="true" className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-sm text-ink-soft">%</span>
            </div>
          </div>
          <p id={id + "-threshold-hint"} className="mt-2 text-xs leading-5 text-ink-soft">
            {validThreshold ? `Nội dung có điểm vi phạm từ ${threshold.toLocaleString("vi-VN", { maximumFractionDigits: 2 })}% trở lên sẽ kích hoạt hành động đã chọn.` : "Nhập ngưỡng từ 0 đến 100%, tối đa 2 chữ số thập phân."}
          </p>
          {errors.confidenceThreshold && <p id={id + "-threshold-error"} className="mt-1 text-xs text-danger">{errors.confidenceThreshold}</p>}
        </div>

        <fieldset aria-describedby={errors.moderationAction ? id + "-action-error" : undefined} aria-invalid={!!errors.moderationAction}>
          <legend className="mb-2 text-sm font-semibold text-navy">Hành động khi phát hiện <span className="text-danger">*</span></legend>
          <div className="grid gap-3 sm:grid-cols-3">
            {actions.map(action => <label key={action.value} className="relative cursor-pointer">
              <input type="radio" name="moderationAction" value={action.value} checked={form.moderationAction === action.value} required
                className="peer sr-only" onChange={() => editor.change("moderationAction", action.value)} onBlur={() => editor.blur("moderationAction")} />
              <span className="flex h-full min-h-28 flex-col rounded-xl border-2 border-rule bg-white p-3 transition-colors peer-checked:border-brand peer-checked:bg-sky peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-focus-visible:outline-brand peer-disabled:cursor-not-allowed peer-disabled:opacity-60">
                <span className="mb-2 flex items-center justify-between text-brand">
                  <PolicyActionIcon action={action.value} />
                  <span aria-hidden="true" className={"grid size-4 place-items-center rounded-full border " + (form.moderationAction === action.value ? "border-brand bg-brand" : "border-rule bg-white")}>
                    {form.moderationAction === action.value && <span className="size-1.5 rounded-full bg-white" />}
                  </span>
                </span>
                <span className="text-sm font-semibold text-navy">{action.label}</span>
                <span className="mt-1 text-xs leading-5 text-ink-soft">{action.description}</span>
              </span>
            </label>)}
          </div>
          {errors.moderationAction && <p id={id + "-action-error"} className="mt-1 text-xs text-danger">{errors.moderationAction}</p>}
        </fieldset>

        <div className="flex items-center justify-between gap-4 rounded-xl border-2 border-rule bg-snow p-3">
          <div>
            <p id={id + "-active-label"} className="text-sm font-semibold text-navy">{policy ? "Kích hoạt quy tắc sau khi lưu" : "Kích hoạt quy tắc sau khi tạo"}</p>
            <p className="mt-1 text-xs text-ink-soft">{policy ? "Trạng thái mới được áp dụng khi bạn lưu thay đổi." : "Bạn có thể thay đổi trạng thái này bất cứ lúc nào."}</p>
          </div>
          <button type="button" role="switch" name="isActive" aria-labelledby={id + "-active-label"} aria-checked={form.isActive}
            onClick={() => editor.change("isActive", !form.isActive)}
            className={"relative h-6 w-10 shrink-0 rounded-full transition-colors disabled:opacity-60 " + (form.isActive ? "bg-brand" : "bg-ink-soft/30")}>
            <span className={"absolute left-1 top-1 size-4 rounded-full bg-white transition-transform " + (form.isActive ? "translate-x-4" : "translate-x-0")} />
          </button>
        </div>
        {errors.isActive && <p className="text-xs text-danger">{errors.isActive}</p>}
        {error && <p role="alert" className="rounded-xl bg-pink p-3 text-sm text-danger">{error}</p>}
        <div className="flex justify-end gap-3 border-t border-rule pt-4">
          <Button type="button" variant="ghost" disabled={busy} onClick={onClose}>Hủy</Button>
          <Button type="submit" disabled={busy}>{busy ? (policy ? "Đang cập nhật…" : "Đang tạo…") : policy ? "Chỉnh sửa quy tắc" : "Tạo quy tắc"}</Button>
        </div>
      </fieldset>
    </form>
  </AdminDialog>
}

function PolicyActionIcon({ action }: { action: PolicyAction }) {
  return <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {action === "FLAG" ? <path d="M5 21V3h13l-3 4 3 4H5" /> : action === "HIDE" ? <><path d="m3 3 18 18M3 12s3-7 9-7c2 0 4 1 5.5 2.5M21 12s-3 7-9 7c-2 0-4-1-5.5-2.5" /><path d="m10 10 4 4" /></> : <><path d="M6 3h12M6 21h12M7 3v4l10 10v4M17 3v4L7 17v4" /></>}
  </svg>
}
