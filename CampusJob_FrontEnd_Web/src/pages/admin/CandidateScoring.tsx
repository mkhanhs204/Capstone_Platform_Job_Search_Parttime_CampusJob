import { useState } from "react"
import { adminApi, type CandidateScoringSettings } from "../../api/admin"
import { AdminShell, showAdminToast } from "../../components/admin"
import { DataState, useAdminQuery } from "../../components/adminData"
import { Card } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import type { FieldErrors } from "../../utils/formValidation"
import useAdminForm from "../../utils/useAdminForm"

const defaultGeneralCriterionPassThreshold = 60

const scoringFields = [
  { key: "requiredWeight", label: "Trọng số bắt buộc", min: 1 },
  { key: "preferredWeight", label: "Trọng số ưu tiên", min: 1 },
  { key: "generalCriterionPassThreshold", label: "Ngưỡng đạt tiêu chí (%)", min: 1 },
] as const

type ScoringFormValues = Required<Pick<CandidateScoringSettings, (typeof scoringFields)[number]["key"]>>

function getFormValues(settings: CandidateScoringSettings): ScoringFormValues {
  return {
    requiredWeight: settings.requiredWeight,
    preferredWeight: settings.preferredWeight,
    generalCriterionPassThreshold: settings.generalCriterionPassThreshold ?? defaultGeneralCriterionPassThreshold,
  }
}

function validateSettings(values: ScoringFormValues): FieldErrors<ScoringFormValues> {
  const errors: FieldErrors<ScoringFormValues> = {}
  for (const { key, min } of scoringFields) {
    const value = values[key]
    if (!Number.isInteger(value) || value < min || value > 100) {
      errors[key] = `Nhập số nguyên từ ${min} đến 100.`
    }
  }
  return errors
}

function SettingsForm({ initial }: { initial: CandidateScoringSettings }) {
  const [saved, setSaved] = useState(initial)
  const savedValues = getFormValues(saved)
  const form = useAdminForm(getFormValues(initial), validateSettings)
  const changed = scoringFields.some(({ key }) => form.values[key] !== savedValues[key])

  return (
    <Card className="!p-5 sm:!p-6">
      <form noValidate onSubmit={(event) => void form.submit(event, async (settings) => {
        if (saved.generalCriterionPassThreshold === undefined &&
          settings.generalCriterionPassThreshold !== defaultGeneralCriterionPassThreshold) {
          throw new Error("Máy chủ chưa hỗ trợ lưu ngưỡng đạt tiêu chí.")
        }
        setSaved(await adminApi.updateCandidateScoringSettings({
          ...settings,
          priorityReviewThreshold: saved.priorityReviewThreshold,
          enforceRequiredCriteria: saved.enforceRequiredCriteria,
        }))
        showAdminToast("Đã lưu cấu hình chấm ứng viên.")
      })}>
        <fieldset disabled={form.busy}>
          <div>
            <h2 className="font-display text-lg font-bold text-navy">Điểm phù hợp</h2>
            <p className="mt-1 text-sm text-ink-soft">
              Trọng số dùng để tính điểm tổng. Với tiêu chí General, AI đưa điểm và hệ thống đánh dấu Đạt khi điểm bằng hoặc cao hơn ngưỡng.
              Các quy tắc chuyên biệt áp dụng điều kiện riêng.
            </p>
            <div className="mt-4 grid gap-4 sm:grid-cols-3">
              {scoringFields.map(({ key, label, min }) => (
                <Field
                  key={key}
                  label={label}
                  name={key}
                  type="number"
                  min={min}
                  max={100}
                  step={1}
                  required
                  value={Number.isNaN(form.values[key]) ? "" : form.values[key]}
                  onChange={(event) => form.change(key, event.currentTarget.valueAsNumber)}
                  onBlur={() => form.blur(key)}
                  error={form.errors[key]}
                />
              ))}
            </div>
          </div>
        </fieldset>

        {form.error && <p role="alert" className="mt-4 text-sm text-danger">{form.error}</p>}
        <div className="mt-6 flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4">
          <p className="max-w-xl text-xs text-ink-soft">
            Trọng số và ngưỡng mới áp dụng cho cả kết quả đã lưu khi mở hoặc tải lại trang đánh giá.
          </p>
          <Button type="submit" disabled={!changed || form.busy}>
            {form.busy ? "Đang lưu…" : "Lưu cấu hình"}
          </Button>
        </div>
      </form>
    </Card>
  )
}

export default function CandidateScoring() {
  const query = useAdminQuery(adminApi.candidateScoringSettings, [])

  return (
    <AdminShell active="candidate-scoring" title="Cấu hình chấm ứng viên" intro="Thiết lập cách tính điểm và đề xuất hồ sơ trên toàn hệ thống.">
      <div className="max-w-4xl">
        <DataState loading={query.loading} error={query.error} retry={query.reload} />
        {query.data && <SettingsForm initial={query.data} />}
      </div>
    </AdminShell>
  )
}
