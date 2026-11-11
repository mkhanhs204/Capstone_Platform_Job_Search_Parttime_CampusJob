import { useCallback, useEffect, useState } from "react"
import { AdminShell, roleLabel, showAdminToast, statusLabel } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Modal, areaCls } from "../../components/seeker"
import { Button, Field, PasswordField } from "../../components/ui"
import {
  usersApi,
  getErrorMessage,
  normalizeUserRole,
  normalizeUserStatus,
  formatUtcDateVi,
  formatUtcDateTimeVi,
  type UserAccountDto,
  type UserAccountDetailDto,
  type UserAccountRole,
  type UserAccountStatus,
  type UserGender,
} from "../../api"
import { aactions, type AcctStatus, type SysUser } from "../../store"

const PER_PAGE = 6
const settable: Exclude<AcctStatus, "PENDING_VERIFICATION">[] = ["ACTIVE", "SUSPENDED", "BLOCKED", "DEACTIVATED"]
const roles: SysUser["role"][] = ["JOBSEEKER", "RECRUITER", "MANAGER"]
const mail = /^\S+@\S+\.\S+$/

const genderLabel: Record<string, string> = {
  MALE: "Nam",
  FEMALE: "Nữ",
  OTHER: "Khác",
}

export default function Users() {
  const [q, setQ] = useState("")
  const [debouncedQ, setDebouncedQ] = useState("")
  const [role, setRole] = useState<"" | UserAccountRole>("")
  const [st, setSt] = useState<"" | UserAccountStatus>("")
  const [page, setPage] = useState(1)

  const [rows, setRows] = useState<UserAccountDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState("")

  const [viewId, setViewId] = useState<string | null>(null)
  const [detail, setDetail] = useState<UserAccountDetailDto | null>(null)
  const [detailLoading, setDetailLoading] = useState(false)
  const [detailError, setDetailError] = useState("")

  const [mode, setMode] = useState<null | "create" | "edit" | "status">(null)

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQ(q.trim())
    }, 300)
    return () => clearTimeout(timer)
  }, [q])

  const loadUsers = useCallback(
    async (targetPage = page) => {
      setLoading(true)
      setLoadError("")
      try {
        const res = await usersApi.getUsers({
          search: debouncedQ || undefined,
          role: role || undefined,
          status: st || undefined,
          pageNumber: targetPage,
          pageSize: PER_PAGE,
        })
        const computedPages = Math.max(1, res.totalPages || Math.ceil(res.totalCount / PER_PAGE))
        if (targetPage > computedPages && res.totalCount > 0) {
          setPage(computedPages)
          return
        }
        setRows(res.items)
        setTotalCount(res.totalCount)
        setTotalPages(computedPages)
      } catch (err) {
        setLoadError(getErrorMessage(err))
      } finally {
        setLoading(false)
      }
    },
    [debouncedQ, role, st, page],
  )

  useEffect(() => {
    loadUsers(page)
  }, [loadUsers, page])

  const openDetail = useCallback(async (id: string) => {
    setViewId(id)
    setMode(null)
    setDetail(null)
    setDetailError("")
    setDetailLoading(true)
    try {
      const dto = await usersApi.getUserDetail(id)
      setDetail(dto)
    } catch (err) {
      setDetailError(getErrorMessage(err))
    } finally {
      setDetailLoading(false)
    }
  }, [])

  const refreshAfterMutation = useCallback(
    async (reloadDetailId?: string) => {
      await Promise.all([
        loadUsers(page),
        aactions.fetchUsers(),
        reloadDetailId ? usersApi.getUserDetail(reloadDetailId).then(setDetail).catch(() => {}) : Promise.resolve(),
      ])
    },
    [loadUsers, page],
  )

  const clearFilters = () => {
    setQ("")
    setDebouncedQ("")
    setRole("")
    setSt("")
    setPage(1)
  }

  const selectedSummary = rows.find((u) => u.id === viewId)
  const activeRole = normalizeUserRole(detail?.role ?? selectedSummary?.role)
  const activeStatus = normalizeUserStatus(detail?.accountStatus ?? selectedSummary?.accountStatus)
  const activeName = (detail?.fullName ?? selectedSummary?.fullName) || (detail?.username ?? selectedSummary?.username) || ""
  const activeUsername = detail?.username ?? selectedSummary?.username ?? ""
  const activeEmail = detail?.email ?? selectedSummary?.email ?? ""

  return (
    <AdminShell
      active="users"
      title="Quản lý người dùng"
      intro="Quản trị tài khoản Sinh viên, Nhà tuyển dụng và Quản lý. Tài khoản System Admin không hiển thị và không thể chỉnh sửa."
      action={
        <Button
          variant="accent"
          onClick={() => {
            setViewId(null)
            setDetail(null)
            setMode("create")
          }}
        >
          Tạo tài khoản
        </Button>
      }
    >
      <div className="mb-5 flex flex-wrap items-center gap-3">
        <input
          aria-label="Tìm tài khoản"
          placeholder="Tìm theo tên, tên đăng nhập, email…"
          value={q}
          onChange={(e) => {
            setQ(e.target.value)
            setPage(1)
          }}
          className={`${areaCls} !w-full sm:!w-72`}
        />
        <select
          aria-label="Lọc vai trò"
          value={role}
          onChange={(e) => {
            setRole(e.target.value as typeof role)
            setPage(1)
          }}
          className={`${areaCls} !w-auto`}
        >
          <option value="">Mọi vai trò</option>
          {roles.map((r) => (
            <option key={r} value={r}>
              {roleLabel[r]}
            </option>
          ))}
        </select>
        <select
          aria-label="Lọc trạng thái"
          value={st}
          onChange={(e) => {
            setSt(e.target.value as typeof st)
            setPage(1)
          }}
          className={`${areaCls} !w-auto`}
        >
          <option value="">Mọi trạng thái</option>
          {(Object.keys(statusLabel) as AcctStatus[]).map((s) => (
            <option key={s} value={s}>
              {statusLabel[s][0]}
            </option>
          ))}
        </select>
      </div>

      {loadError && (
        <div role="alert" className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger">
          <span>{loadError}</span>
          <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => loadUsers(page)}>
            Thử lại
          </Button>
        </div>
      )}

      {loading && rows.length === 0 ? (
        <Card className="py-12 text-center text-sm text-ink-soft">Đang tải danh sách người dùng từ máy chủ…</Card>
      ) : rows.length > 0 ? (
        <Card className="!p-0 overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[640px] text-left text-sm">
              <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft">
                <tr>
                  <th className="px-5 py-3">Tài khoản</th>
                  <th>Vai trò</th>
                  <th>Ngày tạo</th>
                  <th>Trạng thái</th>
                  <th className="px-5 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className={`divide-y divide-rule transition-opacity ${loading ? "opacity-60" : ""}`}>
                {rows.map((u) => {
                  const r = normalizeUserRole(u.role)
                  const s = normalizeUserStatus(u.accountStatus)
                  return (
                    <tr key={u.id}>
                      <td className="px-5 py-3">
                        <span className="block font-semibold">{u.fullName || u.username}</span>
                        <span className="text-xs text-ink-soft">
                          {u.username} · {u.email}
                        </span>
                      </td>
                      <td>{roleLabel[r]}</td>
                      <td>{formatUtcDateVi(u.createdAtUtc)}</td>
                      <td>
                        <Pill t={statusLabel[s]} />
                      </td>
                      <td className="px-5 text-right">
                        <button onClick={() => openDetail(u.id)} className="font-semibold text-brand hover:underline">
                          Chi tiết
                        </button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </Card>
      ) : (
        <div className="rounded-[28px] border-2 border-dashed border-rule bg-white/70 p-10 text-center">
          <p className="font-display text-xl font-bold text-navy">Không tìm thấy tài khoản</p>
          <p className="mx-auto mt-2 max-w-sm text-sm text-ink-soft">
            {q || role || st ? "Thử bỏ bớt bộ lọc hoặc đổi từ khóa tìm kiếm." : "Hiện chưa có tài khoản nào trong hệ thống."}
          </p>
          {(q || role || st) && (
            <button type="button" onClick={clearFilters} className="mt-5 inline-block text-sm font-semibold text-brand underline underline-offset-4">
              Xóa bộ lọc
            </button>
          )}
        </div>
      )}

      {totalCount > 0 && (
        <div className="mt-5 flex flex-wrap items-center justify-center gap-3 text-sm">
          {totalPages > 1 && (
            <Button variant="ghost" className="!px-4 !py-1.5" disabled={page <= 1 || loading} onClick={() => setPage((p) => Math.max(1, p - 1))}>
              Trước
            </Button>
          )}
          <span className="text-ink-soft">
            Trang <b className="text-ink">{page}</b>/{totalPages} · Tổng <b className="text-ink">{totalCount}</b> tài khoản
          </span>
          {totalPages > 1 && (
            <Button variant="ghost" className="!px-4 !py-1.5" disabled={page >= totalPages || loading} onClick={() => setPage((p) => Math.min(totalPages, p + 1))}>
              Sau
            </Button>
          )}
        </div>
      )}

      {viewId && !mode && (
        <Modal
          title="Chi tiết tài khoản"
          onClose={() => {
            setViewId(null)
            setDetail(null)
          }}
        >
          <div className="flex items-center justify-between gap-3">
            <p className="font-display text-xl font-bold text-navy">{activeName}</p>
            <Pill t={statusLabel[activeStatus]} />
          </div>

          {detailError && (
            <p role="alert" className="mt-4 rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger">
              {detailError}
            </p>
          )}

          {detailLoading && !detail ? (
            <p className="mt-5 text-sm text-ink-soft">Đang tải thông tin chi tiết…</p>
          ) : (
            <dl className="mt-4 grid gap-3 text-sm sm:grid-cols-2">
              {[
                ["Tên đăng nhập", activeUsername],
                ["Vai trò", roleLabel[activeRole]],
                ["Email", activeEmail],
                ["Xác thực email", detail?.emailVerifiedAtUtc ? `Đã xác thực (${formatUtcDateVi(detail.emailVerifiedAtUtc)})` : "Chưa xác thực"],
                ["Điện thoại", detail?.phoneNumber || "—"],
                ["Giới tính", (detail?.gender && genderLabel[detail.gender.toUpperCase()]) || "—"],
                ["Ngày sinh", detail?.dateOfBirth ? formatUtcDateVi(detail.dateOfBirth) : "—"],
                ["Ngày tạo", formatUtcDateTimeVi(detail?.createdAtUtc ?? selectedSummary?.createdAtUtc)],
                ["Cập nhật gần nhất", formatUtcDateTimeVi(detail?.updatedAtUtc)],
              ].map(([k, v]) => (
                <div key={k}>
                  <dt className="text-ink-soft">{k}</dt>
                  <dd className="font-medium break-words">{v}</dd>
                </div>
              ))}
            </dl>
          )}

          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" disabled={detailLoading || !detail} onClick={() => setMode("edit")}>
              Chỉnh sửa
            </Button>
            <Button disabled={detailLoading} onClick={() => setMode("status")}>
              Đổi trạng thái
            </Button>
          </div>
        </Modal>
      )}

      {mode === "create" && (
        <CreateForm
          onClose={() => setMode(null)}
          onCreated={async () => {
            setMode(null)
            setPage(1)
            await Promise.all([loadUsers(1), aactions.fetchUsers()])
            showAdminToast("Đã tạo tài khoản thành công.")
          }}
        />
      )}

      {mode === "edit" && detail && (
        <EditForm
          u={detail}
          onClose={() => setMode(null)}
          onSaved={async () => {
            setMode(null)
            await refreshAfterMutation(detail.id)
            showAdminToast("Đã cập nhật thông tin tài khoản thành công.")
          }}
        />
      )}

      {mode === "status" && viewId && (
        <StatusForm
          id={viewId}
          name={activeName}
          role={activeRole}
          currentStatus={activeStatus}
          onClose={() => setMode(null)}
          onSaved={async () => {
            setMode(null)
            await refreshAfterMutation(viewId)
            showAdminToast("Đã cập nhật trạng thái tài khoản thành công.")
          }}
        />
      )}
    </AdminShell>
  )
}

function CreateForm({ onClose, onCreated }: { onClose: () => void; onCreated: () => Promise<void> }) {
  const [f, setF] = useState({
    username: "",
    name: "",
    email: "",
    phone: "",
    role: "JOBSEEKER" as UserAccountRole,
    pw: "",
  })
  const [e, setE] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const submit = async (ev: React.FormEvent) => {
    ev.preventDefault()
    if (submitting) return
    const n: Record<string, string> = {}
    if (!/^[a-z0-9._]{4,30}$/i.test(f.username.trim())) n.username = "Từ 4–30 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới."
    if (!f.name.trim()) n.name = "Vui lòng nhập họ tên."
    if (!mail.test(f.email.trim())) n.email = "Email chưa đúng định dạng."
    if (f.phone.trim() && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    if (f.pw.length < 6) n.pw = "Mật khẩu ban đầu cần ít nhất 6 ký tự."
    setE(n)
    setServerError("")
    if (Object.keys(n).length) return

    setSubmitting(true)
    try {
      await usersApi.createUser({
        username: f.username.trim(),
        email: f.email.trim(),
        fullName: f.name.trim(),
        password: f.pw,
        role: f.role,
        phoneNumber: f.phone.trim() || null,
      })
      await onCreated()
    } catch (err) {
      const msg = getErrorMessage(err)
      if (/username/i.test(msg)) setE((prev) => ({ ...prev, username: msg }))
      else if (/email/i.test(msg)) setE((prev) => ({ ...prev, email: msg }))
      else setServerError(msg)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal title="Tạo tài khoản" onClose={onClose}>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        {serverError && (
          <p role="alert" className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger sm:col-span-2">
            {serverError}
          </p>
        )}
        <Field label="Tên đăng nhập *" value={f.username} onChange={(x) => setF({ ...f, username: x.target.value })} error={e.username} />
        <Field label="Họ và tên *" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email *" type="email" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <label className="block">
          <span className="mb-1.5 block text-sm font-semibold">Vai trò</span>
          <select value={f.role} onChange={(x) => setF({ ...f, role: x.target.value as UserAccountRole })} className={areaCls}>
            {roles.map((r) => (
              <option key={r} value={r}>
                {roleLabel[r]}
              </option>
            ))}
          </select>
        </label>
        <Field label="Trạng thái ban đầu" value="Hoạt động" disabled hint="Tài khoản do Admin tạo được kích hoạt ngay." />
        <div className="sm:col-span-2">
          <PasswordField label="Mật khẩu ban đầu *" autoComplete="new-password" value={f.pw} onChange={(x) => setF({ ...f, pw: x.target.value })} error={e.pw} />
        </div>
        <div className="flex justify-end gap-3 sm:col-span-2">
          <Button type="button" variant="ghost" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? "Đang tạo…" : "Tạo tài khoản"}
          </Button>
        </div>
      </form>
    </Modal>
  )
}

function EditForm({ u, onClose, onSaved }: { u: UserAccountDetailDto; onClose: () => void; onSaved: () => Promise<void> }) {
  const initialGender = (u.gender?.toUpperCase() || "") as "" | UserGender
  const [f, setF] = useState({
    username: u.username,
    name: u.fullName || "",
    phone: u.phoneNumber || "",
    email: u.email,
    dateOfBirth: u.dateOfBirth || "",
    gender: initialGender,
  })
  const [e, setE] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const submit = async (ev: React.FormEvent) => {
    ev.preventDefault()
    if (submitting) return
    const n: Record<string, string> = {}
    if (!/^[a-z0-9._]{4,30}$/i.test(f.username.trim())) n.username = "Từ 4–30 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới."
    if (!f.name.trim()) n.name = "Vui lòng nhập họ tên."
    if (!mail.test(f.email.trim())) n.email = "Email chưa đúng định dạng."
    if (f.phone.trim() && !/^(0|\+84)\d{9,10}$/.test(f.phone.replace(/\s/g, ""))) n.phone = "Số điện thoại chưa hợp lệ."
    setE(n)
    setServerError("")
    if (Object.keys(n).length) return

    setSubmitting(true)
    try {
      await usersApi.updateUser(u.id, {
        username: f.username.trim(),
        fullName: f.name.trim(),
        email: f.email.trim(),
        phoneNumber: f.phone.trim() || null,
        dateOfBirth: f.dateOfBirth || null,
        gender: f.gender || null,
      })
      await onSaved()
    } catch (err) {
      const msg = getErrorMessage(err)
      if (/username/i.test(msg)) setE((prev) => ({ ...prev, username: msg }))
      else if (/email/i.test(msg)) setE((prev) => ({ ...prev, email: msg }))
      else setServerError(msg)
    } finally {
      setSubmitting(false)
    }
  }

  const r = normalizeUserRole(u.role)

  return (
    <Modal title="Chỉnh sửa tài khoản" onClose={onClose}>
      <form onSubmit={submit} noValidate className="grid gap-4 sm:grid-cols-2">
        {serverError && (
          <p role="alert" className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger sm:col-span-2">
            {serverError}
          </p>
        )}
        <Field label="Tên đăng nhập *" value={f.username} onChange={(x) => setF({ ...f, username: x.target.value })} error={e.username} />
        <Field label="Họ và tên *" value={f.name} onChange={(x) => setF({ ...f, name: x.target.value })} error={e.name} />
        <Field label="Email *" type="email" value={f.email} onChange={(x) => setF({ ...f, email: x.target.value })} error={e.email} />
        <Field label="Số điện thoại" value={f.phone} onChange={(x) => setF({ ...f, phone: x.target.value })} error={e.phone} />
        <Field label="Ngày sinh" type="date" value={f.dateOfBirth} onChange={(x) => setF({ ...f, dateOfBirth: x.target.value })} />
        <label className="block">
          <span className="mb-1.5 block text-sm font-semibold">Giới tính</span>
          <select value={f.gender} onChange={(x) => setF({ ...f, gender: x.target.value as "" | UserGender })} className={areaCls}>
            <option value="">Chưa cập nhật</option>
            <option value="MALE">Nam</option>
            <option value="FEMALE">Nữ</option>
            <option value="OTHER">Khác</option>
          </select>
        </label>
        <div className="sm:col-span-2">
          <Field label="Vai trò" value={roleLabel[r]} disabled hint="Vai trò tài khoản không thể thay đổi sau khi tạo." />
        </div>
        <div className="flex justify-end gap-3 sm:col-span-2">
          <Button type="button" variant="ghost" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? "Đang lưu…" : "Lưu thay đổi"}
          </Button>
        </div>
      </form>
    </Modal>
  )
}

function StatusForm({
  id,
  name,
  role,
  currentStatus,
  onClose,
  onSaved,
}: {
  id: string
  name: string
  role: UserAccountRole
  currentStatus: UserAccountStatus
  onClose: () => void
  onSaved: () => Promise<void>
}) {
  const options = settable.filter((s) => s !== currentStatus)
  const [s, setS] = useState<Exclude<AcctStatus, "PENDING_VERIFICATION">>(options[0] ?? "ACTIVE")
  const [reason, setReason] = useState("")
  const [err, setErr] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const go = async () => {
    if (submitting) return
    if (!reason.trim()) return setErr("Vui lòng nhập lý do thay đổi trạng thái.")
    setErr("")
    setSubmitting(true)
    try {
      await usersApi.updateUserStatus(id, {
        status: s,
        reason: reason.trim(),
      })
      await onSaved()
    } catch (error) {
      setErr(getErrorMessage(error))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal title="Đổi trạng thái tài khoản" onClose={onClose}>
      <p className="text-sm text-ink-soft">
        <b className="text-ink">{name}</b> · {roleLabel[role]} · hiện {statusLabel[currentStatus][0].toLowerCase()}
      </p>
      <div role="radiogroup" className="mt-4 grid gap-2">
        {options.map((o) => (
          <label
            key={o}
            className={`flex cursor-pointer items-center gap-3 rounded-2xl border-2 px-4 py-2.5 text-sm font-medium ${
              s === o ? "border-brand bg-sky" : "border-rule"
            }`}
          >
            <input type="radio" name="st" checked={s === o} onChange={() => setS(o)} className="accent-[var(--color-brand)]" />
            {statusLabel[o][0]}
          </label>
        ))}
      </div>
      <label className="mt-4 block">
        <span className="mb-1.5 block text-sm font-semibold">Lý do *</span>
        <textarea
          rows={3}
          placeholder="Nhập lý do thay đổi trạng thái để ghi vào lịch sử kiểm duyệt…"
          value={reason}
          onChange={(x) => setReason(x.target.value)}
          className={areaCls}
        />
      </label>
      {err && (
        <p role="alert" className="mt-2 text-xs text-danger">
          {err}
        </p>
      )}
      {(s === "BLOCKED" || s === "SUSPENDED" || s === "DEACTIVATED") && (
        <p className="mt-3 rounded-2xl bg-pink px-4 py-2.5 text-sm font-semibold text-[#b4235a]">
          Người dùng sẽ không thể đăng nhập sau khi bạn xác nhận.
        </p>
      )}
      <div className="mt-6 flex justify-end gap-3">
        <Button variant="ghost" disabled={submitting} onClick={onClose}>
          Hủy
        </Button>
        <Button disabled={submitting} onClick={go}>
          {submitting ? "Đang cập nhật…" : "Xác nhận"}
        </Button>
      </div>
    </Modal>
  )
}
