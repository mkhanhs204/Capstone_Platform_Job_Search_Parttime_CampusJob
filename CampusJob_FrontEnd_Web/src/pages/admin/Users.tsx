import { useId, useRef, useState, type FormEvent } from "react"
import { getUserFieldErrors, userFieldNames, validateUserForm, type UserField, type UserFieldErrors } from "./userValidation"

import { AdminShell } from "../../components/admin"
import SearchClearButton from "../../components/SearchClearButton"
import AdminUsersSummary from "../../components/AdminUsersSummary"
import UsersPagination from "../../components/UsersPagination"
import AdminUserDetails from "../../components/AdminUserDetails"

import { Card } from "../../components/seeker"

import { Button, Field, PasswordField, Select, TextareaField } from "../../components/ui"
import useAdminForm from "../../components/useAdminForm"
import { validateStatus } from "./formValidation"
import { effectiveUserStatus, userStatusTransitions } from "./userStatus"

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
  StatusBadge,
  adminCell,
  adminInput,
  dateTime,
  roleNames,
  statusNames,
  useAdminQuery,
} from "../../components/adminData"

type Dialog = { kind: "detail" | "edit" | "status" ; user: AdminUser } | {
  kind: "create"
} | null

export default function Users() {
  const searchInputRef = useRef<HTMLInputElement>(null)

  const [draft, setDraft] = useState("")

  const [search, setSearch] = useState("")

  const [role, setRole] = useState("")

  const [status, setStatus] = useState("")

  const [page, setPage] = useState(1)

  const [dialog, setDialog] = useState<Dialog>(null)

  const [notice, setNotice] = useState("")
  const [summaryRevision, setSummaryRevision] = useState(0)

  const query = useAdminQuery(
    (signal) =>
      adminApi.users(
        { search, role, status, pageNumber: page, pageSize: 20 },
        signal,
      ),
    [search, role, status, page],
  )

  const refresh = () => {
    query.reload()
    setSummaryRevision(value => value + 1)
  }

  const saved = () => {
    setDialog(null)
    setNotice("Đã lưu thay đổi.")
    refresh()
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
      <AdminUsersSummary revision={summaryRevision} />
      <Card>
        <form
          onSubmit={(event) => {
            event.preventDefault()
            setSearch(draft.trim())
            setPage(1)
          }}
          className="mb-5 flex flex-wrap items-center justify-between gap-3"
        >
          <div className="relative w-full min-w-52 sm:w-72">
            <input
              ref={searchInputRef}
              aria-label="Tìm người dùng"
              maxLength={255}
              placeholder="Tên, email, tên đăng nhập…"
              value={draft}
              onChange={(e) => setDraft(e.target.value)}
              className={adminInput + " w-full pr-10"}
            />
            {(draft || search) && (
              <SearchClearButton
                label="Xóa tìm kiếm người dùng"
                onClear={() => {
                  setDraft("")
                  setSearch("")
                  setPage(1)
                  searchInputRef.current?.focus()
                }}
              />
            )}
          </div>
          <div className="ml-auto flex flex-wrap items-center gap-3">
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
            <Button type="submit">Bộ lọc</Button>
          </div>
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
                      "Username",
                      "Vai trò",
                      "Trạng thái",
                      "Thời gian tạo",
                      "Thao tác",
                    ].map((label) => (
                      <th key={label} className={adminCell + " last:text-right"}>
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
                        <p className="mt-1 text-xs text-ink-soft">{user.email}</p>
                      </td>
                      <td className={adminCell}>
                        <span title={user.username} className="whitespace-nowrap">
                          {user.username.length > 10 ? user.username.slice(0, 10) + "..." : user.username}
                        </span>
                      </td>
                      <td className={adminCell}>
                        <span
                          title={roleNames[user.role] ?? user.role}
                          className={`inline-flex whitespace-nowrap rounded-full px-3 py-1 text-xs font-semibold ${user.role === "ADMIN" ? "bg-navy text-white" : "bg-sky text-brand"}`}
                        >
                          {roleNames[user.role] ?? user.role}
                        </span>
                      </td>
                      <td className={adminCell}><StatusBadge value={user.accountStatus} /></td>
                      <td className={adminCell}>{dateTime(user.createdAtUtc)}</td>
                      <td className={adminCell}>
                        <div className="flex justify-end gap-1 whitespace-nowrap">
                          <button
                            type="button"
                            title="Xem chi tiết"
                            aria-label={`Xem chi tiết ${user.fullName || user.username}`}
                            className="grid size-8 shrink-0 cursor-pointer place-items-center rounded-full text-brand transition-colors hover:bg-mist hover:text-navy"
                            onClick={() => setDialog({ kind: "detail", user })}
                          >
                            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12Z" />
                              <circle cx="12" cy="12" r="3" />
                            </svg>
                          </button>
                          <button
                            type="button"
                            title="Chỉnh sửa"
                            aria-label={`Chỉnh sửa ${user.fullName || user.username}`}
                            className="grid size-8 shrink-0 cursor-pointer place-items-center rounded-full text-brand transition-colors hover:bg-mist hover:text-navy"
                            onClick={() => setDialog({ kind: "edit", user })}
                          >
                            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <path d="m4 16-1 5 5-1L20 8l-4-4L4 16ZM14 6l4 4" />
                            </svg>
                          </button>
                          <button
                            type="button"
                            title="Thay đổi trạng thái tài khoản"
                            aria-label={`Thay đổi trạng thái ${user.fullName || user.username}`}
                            className="grid size-8 shrink-0 cursor-pointer place-items-center rounded-full text-brand transition-colors hover:bg-mist hover:text-navy"
                            onClick={() => setDialog({ kind: "status", user })}
                          >
                            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <rect x="5" y="10" width="14" height="11" rx="2" />
                              <path d={user.accountStatus === "ACTIVE" ? "M8 10V7a4 4 0 0 1 8 0v3M12 15v2" : "M8 10V7a4 4 0 0 1 7-2M12 15v2"} />
                            </svg>
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!query.data.items.length && <EmptyData>Không tìm thấy người dùng phù hợp.</EmptyData>}
            </div>
            <UsersPagination page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} visibleCount={query.data.items.length} pageSize={query.data.pageSize} loading={query.loading} onChange={setPage} />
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
          onEdit={user => setDialog({ kind: "edit", user })}
          onStatus={user => setDialog({ kind: "status", user })}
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
  onEdit,
  onStatus,
}: {
  kind: "detail" | "edit" | "status"
  user: AdminUser
  onClose: () => void
  onSaved: () => void
  onEdit: (user: AdminUser) => void
  onStatus: (user: AdminUser) => void
}) {
  const query = useAdminQuery(
    (signal) => adminApi.user(user.id, signal),
    [user.id],
  )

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

  if (kind === "status")
    return <UserStatus user={query.data} onClose={onClose} onSaved={onSaved} />

  if (kind === "edit")
    return (
      <UserForm existing={query.data} onClose={onClose} onSaved={onSaved} />
    )

  const detail = query.data
  return (
    <AdminUserDetails
      detail={detail}
      onClose={onClose}
      onEdit={() => onEdit(detail)}
      onStatus={() => onStatus(detail)}
    />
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
    role: (existing?.role ?? "MANAGER") as CreateUser["role"],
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
          role: form.role,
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
            <p id={roleId + "-description"} className={"mt-1 text-xs font-normal " + (fieldErrors.role ? "text-danger" : "text-ink-soft")}>{fieldErrors.role || (existing ? "Sau khi đổi vai trò, tài khoản cần đăng nhập lại." : "Chọn quyền truy cập cho tài khoản mới.")}</p>
          </div>
          {!existing && (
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
  user: AdminUserDetail
  onClose: () => void
  onSaved: () => void
}) {
  const currentStatus = effectiveUserStatus(user)
  const options = userStatusTransitions(user)
  const editor = useAdminForm<{ status: string; reason: string }>({ status: "", reason: "" }, values => {
    const errors = validateStatus(values)
    if (values.status && !options.includes(values.status as AccountStatus))
      errors.status = "Trạng thái này không phù hợp với tài khoản hiện tại."
    return errors
  })
  const { values: { status, reason }, errors, error, busy } = editor
  const submit = (event: FormEvent) => editor.submit(event, async values => {
      await adminApi.setUserStatus(user.id, values.status as AccountStatus, values.reason.trim())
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
          <div className="flex flex-wrap items-center gap-2 text-sm text-ink-soft">
            <span>Trạng thái hiện tại:</span>
            <StatusBadge value={currentStatus} />
            <span>· {user.emailVerifiedAtUtc ? "Email đã xác minh" : "Email chưa xác minh"}</span>
          </div>
          <Select label="Trạng thái mới" name="status" required error={errors.status}
            value={status}
            onChange={(e) => editor.change("status", e.target.value)}
            onBlur={() => editor.blur("status")}
          >
            <option value="" disabled>Chọn trạng thái mới</option>
            {options.map((key) => (
              <option key={key} value={key}>
                {key === "PENDING_VERIFICATION" ? "Chờ xác minh (mở khóa)" : statusNames[key]}
              </option>
            ))}
          </Select>
          {!user.emailVerifiedAtUtc && <p className="text-xs text-ink-soft">
            {currentStatus === "PENDING_VERIFICATION"
              ? "Tài khoản đang chờ người dùng xác minh email. Xác minh thành công sẽ tự chuyển sang Hoạt động."
              : "Để mở khóa, chọn Chờ xác minh. Người dùng cần xác minh email trước khi tài khoản Hoạt động."}
          </p>}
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
            <Button type="submit" disabled={busy || !status}>
              {busy ? "Đang lưu…" : "Xác nhận thay đổi"}
            </Button>
          </div>
        </fieldset>
      </form>
    </AdminDialog>
  )
}
