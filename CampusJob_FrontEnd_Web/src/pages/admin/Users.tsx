import { useId, useRef, useState, type FormEvent } from "react"
import { getUserFieldErrors, userFieldNames, validateUserForm, type UserField, type UserFieldErrors } from "./userValidation"

import { AdminShell } from "../../components/admin"

import { Card } from "../../components/seeker"

import { Button, Field, PasswordField, Select, TextareaField } from "../../components/ui"
import useAdminForm from "../../components/useAdminForm"
import { validateStatus } from "./formValidation"

import {
  adminApi,
  type AccountStatus,
  type AdminUser,
  type AdminUserDetail,
  type CreateUser,
} from "../../api/admin"

import { getErrorMessage } from "../../api/client"

import {
  AdminDialog,
  DataState,
  EmptyData,
  PageNav,
  StatusBadge,
  adminCell,
  adminInput,
  dateTime,
  downloadCsv,
  roleNames,
  statusNames,
  useAdminQuery,
} from "../../components/adminData"

type Dialog = { kind: "detail" | "edit" | "status" ; user: AdminUser } | {
  kind: "create"
} | null

export default function Users() {
  const [draft, setDraft] = useState("")

  const [search, setSearch] = useState("")

  const [role, setRole] = useState("")

  const [status, setStatus] = useState("")

  const [page, setPage] = useState(1)

  const [dialog, setDialog] = useState<Dialog>(null)

  const [notice, setNotice] = useState("")

  const query = useAdminQuery(
    (signal) =>
      adminApi.users(
        { search, role, status, pageNumber: page, pageSize: 20 },
        signal,
      ),
    [search, role, status, page],
  )

  const saved = () => {
    setDialog(null)
    setNotice("Đã lưu thay đổi.")
    query.reload()
  }

  return (
    <AdminShell
      active="users"
      title="Quản lý người dùng"
      intro="Tra cứu và quản lý tài khoản trong hệ thống."
      action={
        <Button
          variant="accent"
          onClick={() => {
            setNotice("")
            setDialog({ kind: "create" })
          }}
        >
          Tạo tài khoản
        </Button>
      }
    >
      {notice && (
        <p role="status" className="mb-4 rounded-2xl bg-mint p-4 text-sm">
          {notice}
        </p>
      )}
      <Card>
        <form
          onSubmit={(event) => {
            event.preventDefault()
            setSearch(draft.trim())
            setPage(1)
          }}
          className="mb-5 flex flex-wrap items-center gap-3"
        >
          <input
            aria-label="Tìm người dùng"
            maxLength={255}
            placeholder="Tên, email, tên đăng nhập…"
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            className={adminInput + " min-w-52 flex-1"}
          />
          <select
            aria-label="Vai trò"
            value={role}
            onChange={(e) => {
              setRole(e.target.value)
              setPage(1)
            }}
            className={adminInput}
          >
            <option value="">Tất cả vai trò</option>
            {Object.entries(roleNames)
              .filter(([key]) => key !== "ADMIN")
              .map(([key, label]) => (
                <option key={key} value={key}>
                  {label}
                </option>
              ))}
          </select>
          <select
            aria-label="Trạng thái"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value)
              setPage(1)
            }}
            className={adminInput}
          >
            <option value="">Tất cả trạng thái</option>
            {[
              "ACTIVE",
              "PENDING_VERIFICATION",
              "SUSPENDED",
              "BLOCKED",
              "DEACTIVATED",
            ].map((key) => (
              <option key={key} value={key}>
                {statusNames[key]}
              </option>
            ))}
          </select>
          <Button type="submit">Tìm kiếm</Button>
          <Button
            type="button"
            variant="ghost"
            onClick={query.reload}
            disabled={query.loading}
          >
            Làm mới
          </Button>
          <Button
            type="button"
            variant="ghost"
            disabled={!query.data?.items.length}
            onClick={() =>
              downloadCsv("nguoi-dung-trang-" + page + ".csv", [
                [
                  "ID",
                  "Tên đăng nhập",
                  "Họ tên",
                  "Email",
                  "Vai trò",
                  "Trạng thái",
                  "Ngày tạo",
                ],
                ...(query.data?.items ?? []).map((user) => [
                  user.id,
                  user.username,
                  user.fullName,
                  user.email,
                  user.role,
                  user.accountStatus,
                  user.createdAtUtc,
                ]),
              ])
            }
          >
            Xuất trang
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
                      "Người dùng",
                      "Email",
                      "Vai trò",
                      "Trạng thái",
                      "Ngày tạo",
                      "Thao tác",
                    ].map((label) => (
                      <th key={label} className={adminCell}>
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {query.data.items.map((user) => (
                    <tr key={user.id}>
                      <td className={adminCell}>
                        <b>{user.fullName || user.username}</b>
                        <p className="mt-1 text-xs text-ink-soft">
                          {user.username}
                        </p>
                      </td>
                      <td className={adminCell}>{user.email}</td>
                      <td className={adminCell}>
                        {roleNames[user.role] ?? user.role}
                      </td>
                      <td className={adminCell}>
                        <StatusBadge value={user.accountStatus} />
                      </td>
                      <td className={adminCell}>
                        {dateTime(user.createdAtUtc)}
                      </td>
                      <td className={adminCell}>
                        <div className="flex gap-3 whitespace-nowrap">
                          <button
                            className="font-semibold text-brand"
                            onClick={() => setDialog({ kind: "detail", user })}
                          >
                            Chi tiết
                          </button>
                          <button
                            className="font-semibold text-brand"
                            onClick={() => setDialog({ kind: "edit", user })}
                          >
                            Sửa
                          </button>
                          <button
                            className="font-semibold text-brand"
                            onClick={() => setDialog({ kind: "status", user })}
                          >
                            Trạng thái
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!query.data.items.length && (
                <EmptyData>Không tìm thấy người dùng phù hợp.</EmptyData>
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
      {dialog?.kind === "create" && (
        <UserForm onClose={() => setDialog(null)} onSaved={saved} />
      )}
      {dialog && dialog.kind !== "create" && (
        <UserDialog
          key={dialog.kind + dialog.user.id}
          kind={dialog.kind}
          user={dialog.user}
          onClose={() => setDialog(null)}
          onSaved={saved}
        />
      )}
    </AdminShell>
  )
}

function UserDialog({
  kind,
  user,
  onClose,
  onSaved,
}: {
  kind: "detail" | "edit" | "status"
  user: AdminUser
  onClose: () => void
  onSaved: () => void
}) {
  const query = useAdminQuery(
    (signal) => adminApi.user(user.id, signal),
    [user.id],
  )

  if (kind === "status")
    return <UserStatus user={user} onClose={onClose} onSaved={onSaved} />

  if (!query.data)
    return (
      <AdminDialog title="Thông tin người dùng" onClose={onClose}>
        <DataState
          loading={query.loading}
          error={query.error}
          retry={query.reload}
        />
      </AdminDialog>
    )

  if (kind === "edit")
    return (
      <UserForm existing={query.data} onClose={onClose} onSaved={onSaved} />
    )

  const detail = query.data

  return (
    <AdminDialog title="Chi tiết người dùng" onClose={onClose}>
      <dl className="space-y-3">
        {[
          ["ID", detail.id],
          ["Tên đăng nhập", detail.username],
          ["Họ tên", detail.fullName],
          ["Email", detail.email],

          ["Số điện thoại", detail.phoneNumber],
          ["Ngày sinh", detail.dateOfBirth],
          ["Giới tính", detail.gender],

          ["Vai trò", roleNames[detail.role]],
          ["Trạng thái", statusNames[detail.accountStatus]],

          ["Xác minh email", dateTime(detail.emailVerifiedAtUtc)],
          ["Ngày tạo", dateTime(detail.createdAtUtc)],
          ["Cập nhật", dateTime(detail.updatedAtUtc)],
        ].map(([label, value]) => (
          <div
            key={label}
            className="grid grid-cols-[150px_1fr] gap-4 border-b border-rule pb-2 text-sm"
          >
            <dt className="text-ink-soft">{label}</dt>
            <dd className="break-words font-semibold">{value || "—"}</dd>
          </div>
        ))}
      </dl>
    </AdminDialog>
  )
}

function UserForm({
  existing,
  onClose,
  onSaved,
}: {
  existing?: AdminUserDetail
  onClose: () => void
  onSaved: () => void
}) {
  const [form, setForm] = useState({
    username: existing?.username ?? "",
    fullName: existing?.fullName ?? "",
    email: existing?.email ?? "",
    phoneNumber: existing?.phoneNumber ?? "",
    password: "",
    role: "MANAGER" as CreateUser["role"],
  })

  const [busy, setBusy] = useState(false)

  const [error, setError] = useState("")

  const [fieldErrors, setFieldErrors] = useState<UserFieldErrors>({})
  const touched = useRef(new Set<UserField>())
  const saving = useRef(false)
  const roleId = useId()

  const change = (field: UserField, value: string) => {
    const next = { ...form, [field]: value }
    setForm(next)
    setError("")
    if (touched.current.has(field))
      setFieldErrors(previous => ({ ...previous, [field]: validateUserForm(next, !existing)[field] }))
  }

  const blur = (field: UserField) => {
    touched.current.add(field)
    setFieldErrors(previous => ({ ...previous, [field]: validateUserForm(form, !existing)[field] ?? previous[field] }))
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()

    if (saving.current) return

    const errors = validateUserForm(form, !existing)
    touched.current = new Set(userFieldNames)
    setFieldErrors(errors)
    setError("")
    if (Object.keys(errors).length) {
      const formElement = event.currentTarget as HTMLFormElement
      const field = userFieldNames.find(name => errors[name])!
      const input = formElement.elements.namedItem(field) as HTMLElement | null
      input?.focus()
      return
    }

    saving.current = true
    setBusy(true)
    setError("")

    try {
      if (existing) {
        const gender = existing.gender
          ? (({ MALE: 0, FEMALE: 1, OTHER: 2 } as Record<string, number>)[
              existing.gender.toUpperCase()
            ] ?? null)
          : null

        await adminApi.updateUser({
          userId: existing.id,
          username: form.username.trim(),
          fullName: form.fullName.trim(),
          email: form.email.trim(),
          phoneNumber: form.phoneNumber.trim() || null,
          dateOfBirth: existing.dateOfBirth,
          gender,
        })
      } else {
        await adminApi.createUser({
          username: form.username.trim(),
          fullName: form.fullName.trim(),
          email: form.email.trim(),
          phoneNumber: form.phoneNumber.trim() || undefined,
          password: form.password,
          role: form.role,
        })
      }

      onSaved()
    } catch (error) {
      const errors = getUserFieldErrors(error)
      setFieldErrors(errors)
      setError(Object.keys(errors).length ? "Vui lòng kiểm tra các trường được đánh dấu." : getErrorMessage(error))
    } finally {
      saving.current = false
      setBusy(false)
    }
  }

  return (
    <AdminDialog
      title={existing ? "Chỉnh sửa tài khoản" : "Tạo tài khoản"}
      onClose={onClose}
      busy={busy}
    >
      <form noValidate onSubmit={submit}>
        <fieldset disabled={busy} className="grid min-w-0 gap-4 sm:grid-cols-2">
          <Field
            name="username"
            label="Tên đăng nhập *"
            required
            minLength={3}
            maxLength={50}
            autoComplete="off"
            error={fieldErrors.username}
            hint="3–50 ký tự: chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang."
            value={form.username}
            onChange={(e) => change("username", e.target.value)}
            onBlur={() => blur("username")}
          />
          <Field
            name="fullName"
            label="Họ và tên *"
            required
            maxLength={100}
            error={fieldErrors.fullName}
            hint="Ít nhất 2 chữ cái, tối đa 100 ký tự; hỗ trợ tiếng Việt."
            value={form.fullName}
            onChange={(e) => change("fullName", e.target.value)}
            onBlur={() => blur("fullName")}
          />
          <Field
            name="email"
            label="Email *"
            type="email"
            required
            maxLength={100}
            error={fieldErrors.email}
            hint="Ví dụ: ten@example.com."
            value={form.email}
            onChange={(e) => change("email", e.target.value)}
            onBlur={() => blur("email")}
          />
          <Field
            name="phoneNumber"
            label="Số điện thoại"
            type="tel"
            maxLength={16}
            error={fieldErrors.phoneNumber}
            hint="Không bắt buộc. Nhập 9–15 chữ số, có thể bắt đầu bằng +."
            value={form.phoneNumber}
            onChange={(e) => change("phoneNumber", e.target.value)}
            onBlur={() => blur("phoneNumber")}
          />
          {existing ? (
            <p className="text-sm text-ink-soft sm:col-span-2">
              Vai trò: {roleNames[existing.role]}
            </p>
          ) : (
            <>
              <div className="text-sm font-semibold">
                <label htmlFor={roleId}>Vai trò *</label>
                <select
                  id={roleId}
                  name="role"
                  required
                  aria-invalid={!!fieldErrors.role}
                  aria-describedby={roleId + "-description"}
                  className={adminInput + " mt-2 w-full" + (fieldErrors.role ? " !border-danger" : "")}
                  value={form.role}
                  onChange={(e) => change("role", e.target.value)}
                  onBlur={() => blur("role")}
                >
                  {["MANAGER", "JOBSEEKER", "RECRUITER"].map((role) => (
                    <option key={role} value={role}>
                      {roleNames[role]}
                    </option>
                  ))}
                </select>
                <p id={roleId + "-description"} className={"mt-1 text-xs font-normal " + (fieldErrors.role ? "text-danger" : "text-ink-soft")}>{fieldErrors.role || "Chọn quyền truy cập cho tài khoản mới."}</p>
              </div>
              <PasswordField
                name="password"
                label="Mật khẩu *"
                autoComplete="new-password"
                required
                minLength={8}
                error={fieldErrors.password}
                hint="Ít nhất 8 ký tự, bao gồm số và ký tự đặc biệt."
                value={form.password}
                onChange={(e) => change("password", e.target.value)}
                onBlur={() => blur("password")}
              />
            </>
          )}
          {error && (
            <p role="alert" className="text-sm text-danger sm:col-span-2">
              {error}
            </p>
          )}
          <div className="flex justify-end gap-3 sm:col-span-2">
            <Button
              type="button"
              variant="ghost"
              disabled={busy}
              onClick={onClose}
            >
              Hủy
            </Button>
            <Button type="submit" disabled={busy}>
              {busy ? "Đang lưu…" : "Lưu"}
            </Button>
          </div>
        </fieldset>
      </form>
    </AdminDialog>
  )
}

function UserStatus({
  user,
  onClose,
  onSaved,
}: {
  user: AdminUser
  onClose: () => void
  onSaved: () => void
}) {
  const editor = useAdminForm<{ status: AccountStatus; reason: string }>({
    status: user.accountStatus === "ACTIVE" ? "BLOCKED" : "ACTIVE", reason: "",
  }, validateStatus)
  const { values: { status, reason }, errors, error, busy } = editor
  const submit = (event: FormEvent) => editor.submit(event, async values => {
      await adminApi.setUserStatus(user.id, values.status, values.reason.trim())
      onSaved()
  })

  return (
    <AdminDialog
      title="Thay đổi trạng thái tài khoản"
      onClose={onClose}
      busy={busy}
    >
      <form noValidate onSubmit={submit}>
        <fieldset disabled={busy} className="space-y-4">
          <p className="font-semibold">
            {user.fullName || user.username} · {user.email}
          </p>
          <Select label="Trạng thái mới" name="status" required error={errors.status}
            value={status}
            onChange={(e) => editor.change("status", e.target.value as AccountStatus)}
            onBlur={() => editor.blur("status")}
          >
            {["ACTIVE", "SUSPENDED", "BLOCKED", "DEACTIVATED"].map((key) => (
              <option key={key} value={key}>
                {statusNames[key]}
              </option>
            ))}
          </Select>
          <TextareaField label="Lý do" name="reason" error={errors.reason} hint="Bắt buộc, tối đa 1000 ký tự."
            required
            maxLength={1000}
            rows={3}
            value={reason}
            onChange={(e) => editor.change("reason", e.target.value)}
            onBlur={() => editor.blur("reason")}
          />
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
              {busy ? "Đang lưu…" : "Xác nhận thay đổi"}
            </Button>
          </div>
        </fieldset>
      </form>
    </AdminDialog>
  )
}
