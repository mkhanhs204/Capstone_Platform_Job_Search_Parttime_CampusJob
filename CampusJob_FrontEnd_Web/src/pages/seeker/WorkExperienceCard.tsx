import { useState } from "react"
import { Card, Modal } from "../../components/seeker"
import { Button, Field, Select, TextareaField } from "../../components/ui"
import WorkExperienceDetails from "../../components/WorkExperienceDetails"
import {
  employmentLabels,
  employmentTypes,
  workExperiencesApi,
  type WorkExperienceDto,
  type WorkExperienceInput,
} from "../../api"
import type { WorkExperienceModel } from "./useWorkExperiences"

const empty = (): WorkExperienceInput => ({
  role: "",
  organization: "",
  employmentType: "PART_TIME",
  startDate: "",
  endDate: null,
  isCurrent: false,
  recurringShift: null,
  description: null,
})
type Target = { item: WorkExperienceDto; evidenceId?: number; label: string }
export default function WorkExperienceCard({
  model,
}: {
  model: WorkExperienceModel
}) {
  const [draft, setDraft] = useState(empty)
  const [editing, setEditing] = useState<WorkExperienceDto | null>(null)
  const [error, setError] = useState("")
  const [target, setTarget] = useState<Target | null>(null)
  const disabled = model.busy || model.loading || !model.ready
  const reset = () => {
    setDraft(empty())
    setEditing(null)
    setError("")
  }
  const submit = async (event: React.FormEvent) => {
    event.preventDefault()
    if (disabled) return
    if (!draft.role.trim() || !draft.organization.trim()) {
      setError("Vui lòng nhập vị trí và đơn vị.")
      return
    }
    if (
      !draft.startDate ||
      (!draft.isCurrent && (!draft.endDate || draft.endDate < draft.startDate))
    ) {
      setError(
        "Ngày kết thúc phải từ ngày bắt đầu trở đi; công việc hiện tại không có ngày kết thúc.",
      )
      return
    }
    setError("")
    const result = await model.mutate(() =>
      editing
        ? workExperiencesApi.update(editing.id, draft, editing.version)
        : workExperiencesApi.create(draft),
    )
    if (result !== "failed") reset()
  }
  const upload = async (item: WorkExperienceDto, file: File | undefined) => {
    if (!file || disabled) return
    const ext = file.name.split(".").pop()?.toLowerCase()
    if (
      !(
        (ext === "png" && file.type === "image/png") ||
        ((ext === "jpg" || ext === "jpeg") && file.type === "image/jpeg") ||
        (ext === "webp" && file.type === "image/webp")
      )
    ) {
      setError(
        "Bằng chứng phải là ảnh JPEG, PNG hoặc WEBP với đúng phần mở rộng.",
      )
      return
    }
    if (file.size <= 0 || file.size > 10 * 1024 * 1024) {
      setError("Ảnh bằng chứng phải có dung lượng từ 1 byte đến 10 MB.")
      return
    }
    setError("")
    await model.mutate(() =>
      workExperiencesApi.upload(item.id, file, item.version),
    )
  }
  return (
    <Card title="Kinh nghiệm làm việc">
      {model.loading && (
        <p role="status" className="text-sm text-ink-soft">
          Đang tải kinh nghiệm...
        </p>
      )}
      {model.error && (
        <div role="alert" className="mb-3 text-sm text-danger">
          {model.error}{" "}
          <button
            type="button"
            disabled={model.busy}
            className="font-semibold underline"
            onClick={model.retry}
          >
            Tải lại kinh nghiệm
          </button>
        </div>
      )}
      <fieldset
        disabled={disabled}
        aria-busy={model.busy}
        className="m-0 min-w-0 border-0 p-0"
      >
        <ul className="space-y-3">
          {model.items.map((item) => (
            <li key={item.id} className="min-w-0 rounded-2xl bg-snow p-4">
              <WorkExperienceDetails
                item={item}
                context={{ kind: "owner" }}
                actions={
                  <div className="flex shrink-0 gap-3 text-sm font-semibold">
                    <button
                      type="button"
                      className="text-brand hover:underline"
                      onClick={() => {
                        setEditing(item)
                        setDraft({ ...item })
                        setError("")
                      }}
                    >
                      Sửa
                    </button>
                    <button
                      type="button"
                      className="text-danger hover:underline"
                      onClick={() => setTarget({ item, label: item.role })}
                    >
                      Xóa
                    </button>
                  </div>
                }
              />
              <div className="mt-3 flex flex-wrap items-center gap-3 text-xs text-ink-soft">
                <label className="min-w-0">
                  Ảnh bằng chứng ({item.evidence.length}/3)
                  <input
                    aria-label={`Thêm bằng chứng cho ${item.role}`}
                    type="file"
                    accept="image/jpeg,image/png,image/webp"
                    disabled={disabled || item.evidence.length >= 3}
                    className="mt-1 block w-full max-w-xs text-xs"
                    onChange={(event) => {
                      const file = event.target.files?.[0]
                      event.target.value = ""
                      void upload(item, file)
                    }}
                  />
                </label>
                {item.evidence.map((e) => (
                  <button
                    type="button"
                    key={e.id}
                    className="max-w-full truncate text-danger hover:underline"
                    onClick={() =>
                      setTarget({
                        item,
                        evidenceId: e.id,
                        label: e.originalFileName,
                      })
                    }
                  >
                    Xóa {e.originalFileName}
                  </button>
                ))}
              </div>
            </li>
          ))}
        </ul>
        {model.ready && !model.items.length && (
          <p className="text-sm text-ink-soft">
            Chưa có kinh nghiệm. Bạn có thể thêm hoạt động câu lạc bộ hoặc tình
            nguyện.
          </p>
        )}
        <form
          onSubmit={submit}
          className="mt-5 grid gap-3 border-t border-rule pt-5 sm:grid-cols-2"
          aria-label="Thông tin kinh nghiệm"
        >
          <Field
            label="Vị trí *"
            required
            maxLength={150}
            value={draft.role}
            onChange={(e) => setDraft({ ...draft, role: e.target.value })}
          />
          <Field
            label="Đơn vị *"
            required
            maxLength={200}
            value={draft.organization}
            onChange={(e) =>
              setDraft({ ...draft, organization: e.target.value })
            }
          />
          <Select
            label="Loại công việc *"
            value={draft.employmentType}
            onChange={(e) =>
              setDraft({
                ...draft,
                employmentType: e.target
                  .value as WorkExperienceInput["employmentType"],
              })
            }
          >
            {employmentTypes.map((type) => (
              <option key={type} value={type}>
                {employmentLabels[type]}
              </option>
            ))}
          </Select>
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={draft.isCurrent}
              onChange={(e) =>
                setDraft({
                  ...draft,
                  isCurrent: e.target.checked,
                  endDate: null,
                })
              }
            />
            Đang làm công việc này
          </label>
          <Field
            label="Ngày bắt đầu *"
            required
            type="date"
            value={draft.startDate}
            onChange={(e) => setDraft({ ...draft, startDate: e.target.value })}
          />
          <Field
            label={draft.isCurrent ? "Ngày kết thúc" : "Ngày kết thúc *"}
            required={!draft.isCurrent}
            type="date"
            disabled={draft.isCurrent}
            min={draft.startDate || undefined}
            value={draft.endDate ?? ""}
            onChange={(e) =>
              setDraft({ ...draft, endDate: e.target.value || null })
            }
          />
          <div className="sm:col-span-2">
            <Field
              label="Ca làm thường xuyên"
              hint="Thông tin mô tả ca làm."
              maxLength={500}
              value={draft.recurringShift ?? ""}
              onChange={(e) =>
                setDraft({ ...draft, recurringShift: e.target.value })
              }
            />
          </div>
          <div className="sm:col-span-2">
            <TextareaField
              label="Mô tả công việc"
              maxLength={2000}
              value={draft.description ?? ""}
              onChange={(e) =>
                setDraft({ ...draft, description: e.target.value })
              }
            />
          </div>
          {editing && (
            <p className="text-sm text-ink-soft sm:col-span-2">
              Đang sửa: {editing.role}
            </p>
          )}
          {error && (
            <p role="alert" className="text-xs text-danger sm:col-span-2">
              {error}
            </p>
          )}
          <div className="flex flex-wrap gap-3 sm:col-span-2">
            <Button type="submit" variant="ghost">
              {model.busy
                ? "Đang xử lý..."
                : editing
                  ? "Lưu thay đổi"
                  : "Thêm kinh nghiệm"}
            </Button>
            {editing && (
              <Button type="button" variant="ghost" onClick={reset}>
                Hủy sửa
              </Button>
            )}
          </div>
        </form>
      </fieldset>
      {target && (
        <Modal
          title="Xác nhận xóa"
          onClose={() => {
            if (!model.busy) setTarget(null)
          }}
        >
          <p className="text-ink-soft">
            Bạn có chắc muốn xóa <strong>{target.label}</strong>? Thao tác này
            không thể hoàn tác.
          </p>
          {model.error && (
            <p role="alert" className="mt-2 text-xs text-danger">
              {model.error}
            </p>
          )}
          <div className="mt-6 flex justify-end gap-3">
            <Button
              variant="ghost"
              disabled={model.busy}
              onClick={() => setTarget(null)}
            >
              Hủy
            </Button>
            <Button
              variant="danger"
              disabled={disabled}
              onClick={async () => {
                const result = await model.mutate(() =>
                  target.evidenceId === undefined
                    ? workExperiencesApi.remove(
                        target.item.id,
                        target.item.version,
                      )
                    : workExperiencesApi.removeEvidence(
                        target.item.id,
                        target.evidenceId,
                        target.item.version,
                      ),
                )
                if (result !== "failed") {
                  if (editing?.id === target.item.id) reset()
                  setTarget(null)
                }
              }}
            >
              {model.busy ? "Đang xử lý..." : "Xóa"}
            </Button>
          </div>
        </Modal>
      )}
    </Card>
  )
}
