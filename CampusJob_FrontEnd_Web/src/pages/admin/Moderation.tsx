import { useState, type FormEvent } from "react"

import { AdminShell } from "../../components/admin"

import { Card } from "../../components/seeker"

import { Button, Field, Select } from "../../components/ui"
import useAdminForm from "../../components/useAdminForm"
import { validatePolicy } from "./formValidation"

import {
  adminApi,
  type Policy,
  type PolicyAction,
  type PolicyInput,
  type PolicyScope,
} from "../../api/admin"

import {
  AdminDialog,
  DataState,
  EmptyData,
  PageNav,
  adminCell,
  adminInput,
  dateTime,
  useAdminQuery,
} from "../../components/adminData"

const scopes: Record<PolicyScope, string> = {
  JOB: "Tin tuyển dụng",
  POST: "Bài cộng đồng",
  COMMENT: "Bình luận",
  REVIEW: "Đánh giá",
  ALL: "Tất cả",
}

const actions: Record<PolicyAction, string> = {
  FLAG: "Gắn cờ",
  HIDE: "Ẩn nội dung",
  PENDING_REVIEW: "Chờ duyệt",
}

export default function Moderation() {
  const [draft, setDraft] = useState("")

  const [search, setSearch] = useState("")

  const [scope, setScope] = useState("")

  const [active, setActive] = useState("")

  const [page, setPage] = useState(1)

  const [edit, setEdit] = useState<Policy | "new" | null>(null)

  const query = useAdminQuery(
    (signal) =>
      adminApi.policies(
        {
          search,
          scope,
          isActive: active === "" ? undefined : active === "true",
          pageNumber: page,
          pageSize: 20,
        },
        signal,
      ),
    [search, scope, active, page],
  )

  return (
    <AdminShell
      active="moderation"
      title="Quy tắc kiểm duyệt AI"
      intro="Cấu hình phạm vi, ngưỡng tin cậy và hành động kiểm duyệt."
      action={
        <Button variant="accent" onClick={() => setEdit("new")}>
          Tạo quy tắc
        </Button>
      }
    >
      <Card>
        <form
          className="mb-5 flex flex-wrap gap-3"
          onSubmit={(e) => {
            e.preventDefault()
            setSearch(draft.trim())
            setPage(1)
          }}
        >
          <input
            aria-label="Tìm quy tắc"
            maxLength={100}
            placeholder="Tên quy tắc…"
            className={adminInput + " flex-1"}
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
          />
          <select
            aria-label="Phạm vi"
            className={adminInput}
            value={scope}
            onChange={(e) => {
              setScope(e.target.value)
              setPage(1)
            }}
          >
            <option value="">Tất cả phạm vi</option>
            {Object.entries(scopes).map(([key, label]) => (
              <option key={key} value={key}>
                {label}
              </option>
            ))}
          </select>
          <select
            aria-label="Trạng thái quy tắc"
            className={adminInput}
            value={active}
            onChange={(e) => {
              setActive(e.target.value)
              setPage(1)
            }}
          >
            <option value="">Tất cả trạng thái</option>
            <option value="true">Đang bật</option>
            <option value="false">Đang tắt</option>
          </select>
          <Button type="submit">Tìm kiếm</Button>
          <Button
            type="button"
            variant="ghost"
            disabled={query.loading}
            onClick={query.reload}
          >
            Làm mới
          </Button>
        </form>
        <DataState
          loading={query.loading}
          error={query.error}
          retry={query.reload}
        />
        {query.data && (
          <>
            <div className="overflow-x-auto">
              <table className="w-full">
                <thead className="bg-snow">
                  <tr>
                    {[
                      "Quy tắc",
                      "Phạm vi",
                      "Ngưỡng tin cậy",
                      "Hành động",
                      "Trạng thái",
                      "Cập nhật",
                      "",
                    ].map((label, index) => (
                      <th key={index} className={adminCell}>
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {query.data.items.map((policy) => (
                    <tr key={policy.id}>
                      <td className={adminCell}>{policy.ruleName}</td>
                      <td className={adminCell}>
                        {scopes[policy.ruleScope] ?? policy.ruleScope}
                      </td>
                      <td className={adminCell}>
                        {policy.confidenceThreshold}%
                      </td>
                      <td className={adminCell}>
                        {actions[policy.moderationAction] ??
                          policy.moderationAction}
                      </td>
                      <td className={adminCell}>
                        {policy.isActive ? "Đang bật" : "Đang tắt"}
                      </td>
                      <td className={adminCell}>
                        {dateTime(policy.updatedAtUtc)}
                      </td>
                      <td className={adminCell}>
                        <button
                          className="font-semibold text-brand"
                          onClick={() => setEdit(policy)}
                        >
                          Chỉnh sửa
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!query.data.items.length && (
                <EmptyData>Không có quy tắc phù hợp.</EmptyData>
              )}
            </div>
            <PageNav
              page={page}
              totalPages={query.data.totalPages}
              totalCount={query.data.totalCount}
              loading={query.loading}
              onChange={setPage}
            />
          </>
        )}
      </Card>
      {edit && (
        <PolicyForm
          key={edit === "new" ? "new" : edit.id}
          policy={edit === "new" ? undefined : edit}
          onClose={() => setEdit(null)}
          onSaved={() => {
            setEdit(null)
            query.reload()
          }}
        />
      )}
    </AdminShell>
  )
}

function PolicyForm({
  policy,
  onClose,
  onSaved,
}: {
  policy?: Policy
  onClose: () => void
  onSaved: () => void
}) {
  const editor = useAdminForm<Omit<PolicyInput, "confidenceThreshold"> & { confidenceThreshold: string }>({
    ruleName: policy?.ruleName ?? "",
    ruleScope: policy?.ruleScope ?? "ALL",
    confidenceThreshold: String(policy?.confidenceThreshold ?? 80),
    moderationAction: policy?.moderationAction ?? "PENDING_REVIEW",
    isActive: policy?.isActive ?? true,
  }, validatePolicy)
  const { values: form, busy, error, errors } = editor

  const submit = (event: FormEvent) => editor.submit(event, async values => {
      const input = { ...values, ruleName: values.ruleName.trim(), confidenceThreshold: Number(values.confidenceThreshold) }
      if (policy) await adminApi.updatePolicy(policy.id, input)
      else await adminApi.createPolicy(input)
      onSaved()
  })

  return (
    <AdminDialog
      title={policy ? "Chỉnh sửa quy tắc AI" : "Tạo quy tắc AI"}
      onClose={onClose}
      busy={busy}
    >
      <form noValidate onSubmit={submit}>
        <fieldset disabled={busy} className="space-y-4">
          <Field
            name="ruleName"
            label="Tên quy tắc"
            required
            maxLength={150}
            value={form.ruleName}
            error={errors.ruleName}
            hint="Tối đa 150 ký tự."
            onChange={(e) => editor.change("ruleName", e.target.value)}
            onBlur={() => editor.blur("ruleName")}
          />
          <Select label="Phạm vi" name="ruleScope" required error={errors.ruleScope}
            value={form.ruleScope}
            onChange={(e) => editor.change("ruleScope", e.target.value as PolicyScope)}
            onBlur={() => editor.blur("ruleScope")}
          >
            {Object.entries(scopes).map(([key, label]) => (
              <option key={key} value={key}>
                {label}
              </option>
            ))}
          </Select>
          <Field
            name="confidenceThreshold"
            label="Ngưỡng tin cậy (%)"
            type="number"
            required
            min={0}
            max={100}
            step={0.01}
            value={form.confidenceThreshold}
            error={errors.confidenceThreshold}
            hint="Từ 0 đến 100, tối đa 2 chữ số thập phân."
            onChange={(e) => editor.change("confidenceThreshold", e.target.value)}
            onBlur={() => editor.blur("confidenceThreshold")}
          />
          <Select label="Hành động" name="moderationAction" required error={errors.moderationAction}
            value={form.moderationAction}
            onChange={(e) => editor.change("moderationAction", e.target.value as PolicyAction)}
            onBlur={() => editor.blur("moderationAction")}
          >
            {Object.entries(actions).map(([key, label]) => (
              <option key={key} value={key}>
                {label}
              </option>
            ))}
          </Select>
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              name="isActive"
              checked={form.isActive}
              onChange={(e) => editor.change("isActive", e.target.checked)}
            />
            Bật quy tắc
          </label>
          {error && (
            <p role="alert" className="text-sm text-danger">
              {error}
            </p>
          )}
          <div className="flex justify-end gap-3">
            <Button
              type="button"
              variant="ghost"
              disabled={busy}
              onClick={onClose}
            >
              Hủy
            </Button>
            <Button type="submit" disabled={busy}>
              {busy ? "Đang lưu…" : "Lưu quy tắc"}
            </Button>
          </div>
        </fieldset>
      </form>
    </AdminDialog>
  )
}
