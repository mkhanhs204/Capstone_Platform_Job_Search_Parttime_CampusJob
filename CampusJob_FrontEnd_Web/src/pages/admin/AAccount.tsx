import { useState, type FormEvent } from "react"

import { AdminShell } from "../../components/admin"

import { Card } from "../../components/seeker"
import { ConfirmDialog } from "../../components/ConfirmDialog"

import { Button, PasswordField } from "../../components/ui"

import { authApi } from "../../api/auth"

import { actions } from "../../store"
import useAdminForm from "../../utils/useAdminForm"
import { validatePasswordChange } from "../../utils/formValidation"

export default function AAccount() {
  const editor = useAdminForm({ cur: "", next: "", again: "" }, validatePasswordChange)
  const { values: pw, errors, error, busy } = editor
  const [confirmPwOpen, setConfirmPwOpen] = useState(false)

  const executeChangePassword = async () => {
    setConfirmPwOpen(false)
    await editor.submit(
      { preventDefault() {} } as FormEvent,
      async values => {
        await authApi.changePassword({
          currentPassword: values.cur,
          newPassword: values.next,
          confirmNewPassword: values.again,
          staySignedIn: false,
        })

        sessionStorage.setItem(
          "cjs_auth_notice",
          "Đổi mật khẩu thành công. Vui lòng đăng nhập lại.",
        )

        window.dispatchEvent(new Event("cjs-session-expired"))
      },
      { currentpassword: "cur", newpassword: "next", confirmnewpassword: "again" },
    )
  }

  const save = (event: FormEvent) => {
    event.preventDefault()
    const validation = validatePasswordChange(pw)
    if (Object.values(validation).some(Boolean)) {
      void editor.submit(event, async () => {})
      return
    }
    setConfirmPwOpen(true)
  }

  return (
    <AdminShell
      active="account"
      title="Tài khoản"
      intro="Bảo mật tài khoản quản trị viên."
    >
      <Card title="Đổi mật khẩu">
        <form onSubmit={save} noValidate className="max-w-md">
          <fieldset disabled={busy} className="grid gap-4">
            <PasswordField
              name="cur"
              required
              label="Mật khẩu hiện tại"
              autoComplete="current-password"
              value={pw.cur}
              onChange={(e) => editor.change("cur", e.target.value)}
              onBlur={() => editor.blur("cur")}
              error={errors.cur}
            />
            <PasswordField
              name="next"
              required
              minLength={8}
              hint="Ít nhất 8 ký tự, có số và ký tự đặc biệt; khác mật khẩu hiện tại."
              label="Mật khẩu mới"
              autoComplete="new-password"
              value={pw.next}
              onChange={(e) => editor.change("next", e.target.value)}
              onBlur={() => editor.blur("next")}
              error={errors.next}
            />
            <PasswordField
              name="again"
              required
              label="Nhập lại mật khẩu mới"
              autoComplete="new-password"
              value={pw.again}
              onChange={(e) => editor.change("again", e.target.value)}
              onBlur={() => editor.blur("again")}
              error={errors.again}
            />
            {error && (
              <p role="alert" className="text-sm text-danger">
                {error}
              </p>
            )}
            <p className="text-xs text-ink-soft">
              Sau khi đổi mật khẩu, bạn cần đăng nhập lại trên các thiết bị.
            </p>
            <div>
              <Button type="submit" disabled={busy}>
                {busy ? "Đang cập nhật…" : "Cập nhật mật khẩu"}
              </Button>
            </div>
          </fieldset>
        </form>
      </Card>
      <Card className="mt-6">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <p className="font-semibold">Đăng xuất</p>
            <p className="text-sm text-ink-soft">
              Kết thúc phiên làm việc trên thiết bị này.
            </p>
          </div>
          <Button variant="ghost" onClick={() => actions.requestLogout("/#/login")}>
            Đăng xuất
          </Button>
        </div>
      </Card>
      <ConfirmDialog
        open={confirmPwOpen}
        title="Đổi mật khẩu quản trị & đăng xuất?"
        description="Sau khi đổi mật khẩu, tất cả phiên đăng nhập quản trị trên mọi thiết bị (bao gồm phiên hiện tại) sẽ bị thu hồi và yêu cầu đăng nhập lại."
        confirmLabel="Xác nhận đổi mật khẩu"
        cancelLabel="Hủy"
        tone="warning"
        busy={busy}
        onClose={() => setConfirmPwOpen(false)}
        onConfirm={() => void executeChangePassword()}
      />
    </AdminShell>
  )
}
