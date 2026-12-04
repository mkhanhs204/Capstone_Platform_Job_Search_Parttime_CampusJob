import { useEffect, useRef, useState } from "react"
import { extractNameInitials } from "../../utils/nameInitials"
import { useUnsavedChangesGuard } from "../../utils/useUnsavedChangesGuard"
import { RecruiterShell } from "../../components/recruiter"
import { Card, SafeAvatar } from "../../components/seeker"
import { ConfirmDialog } from "../../components/ConfirmDialog"
import { Button, Field, PasswordField } from "../../components/ui"
import { actions, useStore } from "../../store"
import { authApi, getErrorMessage, getValidationErrors } from "../../api"

export default function RAccount() {
  const { user } = useStore()
  const fileInputRef = useRef<HTMLInputElement>(null)

  const [f, setF] = useState({
    name: user?.name ?? "",
    phone: user?.phone ?? "",
    dateOfBirth: (user?.dateOfBirth ?? "").slice(0, 10),
    gender: user?.gender ?? "Male",
  })
  const [avatarUrl, setAvatarUrl] = useState(user?.avatarUrl ?? "")
  const [uploadingAvatar, setUploadingAvatar] = useState(false)
  const [avatarMsg, setAvatarMsg] = useState<{ type: "success" | "error"; text: string } | null>(null)

  const [pe, setPe] = useState<Record<string, string>>({})
  const [ok, setOk] = useState(false)
  const [pw, setPw] = useState({ cur: "", next: "", again: "" })
  const [we, setWe] = useState<Record<string, string>>({})
  const [wok, setWok] = useState(false)
  const [staySignedIn, setStaySignedIn] = useState(true)
  const [pwSuccessMessage, setPwSuccessMessage] = useState("")
  const [savingProfile, setSavingProfile] = useState(false)
  const [savingPw, setSavingPw] = useState(false)
  const [confirmPwLogoutOpen, setConfirmPwLogoutOpen] = useState(false)

  // Fetch full user profile on mount (UC-10)
  useEffect(() => {
    actions.fetchUserProfile().then((p) => {
      if (p) {
        setF((prev) => ({
          ...prev,
          name: p.fullName || prev.name,
          phone: p.phoneNumber || prev.phone,
          dateOfBirth: p.dateOfBirth ? p.dateOfBirth.slice(0, 10) : prev.dateOfBirth,
          gender: p.gender || prev.gender,
        }))
        if (p.avatarUrl) setAvatarUrl(p.avatarUrl)
      }
    })
  }, [])

  useUnsavedChangesGuard(Boolean(user && (
    f.name.trim() !== user.name.trim() ||
    f.phone.trim() !== (user.phone ?? "").trim() ||
    f.dateOfBirth !== (user.dateOfBirth ?? "").slice(0, 10) ||
    f.gender !== (user.gender ?? "Male") ||
    pw.cur || pw.next || pw.again
  )))

  if (!user) return null

  const isStrongPassword = (p: string) => p.length >= 8 && /\d/.test(p) && /[^a-zA-Z0-9]/.test(p)

  // Avatar Upload Handler (UC-11)
  const handleAvatarChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    if (!file) return

    if (!["image/jpeg", "image/png", "image/webp"].includes(file.type)) {
      setAvatarMsg({ type: "error", text: "Vui lòng chọn file hình ảnh hợp lệ (JPG, PNG, WebP)." })
      return
    }
    if (file.size > 2 * 1024 * 1024) {
      setAvatarMsg({ type: "error", text: "Kích thước ảnh không được vượt quá 2MB." })
      return
    }

    setUploadingAvatar(true)
    setAvatarMsg(null)
    try {
      const res = await authApi.uploadAvatar(file)
      setAvatarUrl(res.avatarUrl)
      actions.account({ avatarUrl: res.avatarUrl })
      setAvatarMsg({ type: "success", text: "Đã cập nhật ảnh đại diện thành công!" })
      setTimeout(() => setAvatarMsg(null), 3500)
    } catch (err) {
      setAvatarMsg({ type: "error", text: getErrorMessage(err) })
    } finally {
      setUploadingAvatar(false)
      if (fileInputRef.current) fileInputRef.current.value = ""
    }
  }

  // Save Profile Handler (UC-11)
  const saveProfile = async (e: React.FormEvent) => {
    e.preventDefault()
    const n: Record<string, string> = {}
    if (!f.name.trim()) n.name = "Vui lòng nhập họ và tên người phụ trách."
    else if (f.name.trim().length > 100) n.name = "Họ và tên không được vượt quá 100 ký tự."
    const cleanedPhone = f.phone.trim().replace(/[\s-]/g, "")
    if (cleanedPhone && !/^(0|\+84)(3|5|7|8|9)\d{8}$/.test(cleanedPhone)) {
      n.phone = "Số điện thoại di động chưa hợp lệ (10 chữ số, VD: 0912345678 hoặc +84912345678)."
    }
    if (f.dateOfBirth) {
      const birth = new Date(f.dateOfBirth)
      const now = new Date()
      if (birth > now) {
        n.dateOfBirth = "Ngày sinh không được ở tương lai."
      } else {
        let age = now.getFullYear() - birth.getFullYear()
        const m = now.getMonth() - birth.getMonth()
        if (m < 0 || (m === 0 && now.getDate() < birth.getDate())) age--
        if (age < 18 || age > 100) n.dateOfBirth = "Người đại diện tuyển dụng cần đủ 18 tuổi trở lên."
      }
    }

    setPe(n)
    setOk(false)
    if (Object.keys(n).length || savingProfile) return

    setSavingProfile(true)
    try {
      await authApi.updateProfile({
        fullName: f.name.trim(),
        phoneNumber: f.phone.trim() || undefined,
        dateOfBirth: f.dateOfBirth || undefined,
        gender: f.gender,
      })
      actions.account({
        name: f.name.trim(),
        phone: f.phone.trim(),
        dateOfBirth: f.dateOfBirth,
        gender: f.gender,
      })
      setOk(true)
      setTimeout(() => setOk(false), 3500)
    } catch (err) {
      const fieldErrors = getValidationErrors(err)
      if (fieldErrors.fullname) n.name = fieldErrors.fullname
      if (fieldErrors.phonenumber) n.phone = fieldErrors.phonenumber
      if (fieldErrors.dateofbirth) n.dateOfBirth = fieldErrors.dateofbirth
      if (fieldErrors.gender) n.gender = fieldErrors.gender
      if (!Object.keys(n).length) n.name = getErrorMessage(err)
      setPe(n)
    } finally {
      setSavingProfile(false)
    }
  }

  const savePw = async (e?: React.FormEvent, skipConfirm = false) => {
    if (e) e.preventDefault()
    setWok(false)
    const n: Record<string, string> = {}
    if (!pw.cur) n.cur = "Vui lòng nhập mật khẩu hiện tại."
    if (!pw.next) n.next = "Vui lòng nhập mật khẩu mới."
    else if (!isStrongPassword(pw.next)) {
      n.next = "Mật khẩu mới cần ít nhất 8 ký tự, bao gồm ít nhất 1 chữ số và 1 ký tự đặc biệt (VD: @, #, $, !)."
    } else if (pw.next === pw.cur) {
      n.next = "Mật khẩu mới phải khác mật khẩu hiện tại."
    }
    if (pw.again !== pw.next) n.again = "Mật khẩu xác nhận chưa khớp."
    setWe(n)
    if (Object.keys(n).length || savingPw) return

    if (!staySignedIn && !skipConfirm) {
      setConfirmPwLogoutOpen(true)
      return
    }
    setConfirmPwLogoutOpen(false)
    setSavingPw(true)
    try {
      const res = await authApi.changePassword({
        currentPassword: pw.cur,
        newPassword: pw.next,
        confirmNewPassword: pw.again,
        staySignedIn,
      })
      if (res.accessToken && res.stayedSignedIn) {
        localStorage.setItem("cjs_access_token", res.accessToken)
        setPwSuccessMessage(res.message || "Đổi mật khẩu thành công. Các phiên đăng nhập trên thiết bị khác đã được đăng xuất.")
      } else {
        const notice = res.message || "Đổi mật khẩu thành công. Vui lòng đăng nhập lại."
        setPwSuccessMessage(notice)
        sessionStorage.setItem("cjs_auth_notice", notice)
        setTimeout(() => {
          localStorage.removeItem("cjs_access_token")
          localStorage.removeItem("cjs_user")
          window.dispatchEvent(new Event("cjs-session-expired"))
        }, 1200)
      }
      setWok(true)
      setPw({ cur: "", next: "", again: "" })
      setTimeout(() => setWok(false), 5000)
    } catch (err) {
      const fieldErrors = getValidationErrors(err)
      if (fieldErrors.currentpassword) {
        setWe((prev) => ({ ...prev, cur: fieldErrors.currentpassword }))
      } else if (fieldErrors.newpassword) {
        setWe((prev) => ({
          ...prev,
          next:
            fieldErrors.newpassword.includes("special character") ||
            fieldErrors.newpassword.includes("at least 8")
              ? "Mật khẩu mới cần ít nhất 8 ký tự, bao gồm số và ký tự đặc biệt."
              : fieldErrors.newpassword,
        }))
      } else {
        setWe({ cur: getErrorMessage(err) })
      }
    } finally {
      setSavingPw(false)
    }
  }

  const initials = extractNameInitials(f.name, { position: "last", fallback: "NTD" })

  return (
    <RecruiterShell
      active="account"
      title="Tài khoản cá nhân"
      intro="Quản lý thông tin cá nhân của người phụ trách tuyển dụng, ảnh đại diện và bảo mật tài khoản."
    >
      <div className="space-y-6">
        {/* Card Ảnh đại diện người phụ trách */}
        <Card title="Ảnh đại diện người phụ trách">
          <div className="flex flex-wrap items-center gap-6">
            <div className="relative group size-20 shrink-0">
              <SafeAvatar
                src={avatarUrl}
                alt={f.name || "Ảnh đại diện"}
                className="size-20 rounded-full object-cover border-2 border-brand/30 shadow-sm"
                fallback={
                  <div className="grid size-20 place-items-center rounded-full bg-brand/10 font-display text-xl font-bold text-brand border border-brand/20">
                    {initials}
                  </div>
                }
              />
              {uploadingAvatar && (
                <div className="absolute inset-0 grid place-items-center rounded-full bg-black/40 text-white text-xs font-semibold">
                  Đang tải...
                </div>
              )}
            </div>

            <div className="space-y-2">
              <input
                ref={fileInputRef}
                type="file"
                accept="image/png,image/jpeg,image/jpg,image/webp"
                className="hidden"
                onChange={handleAvatarChange}
                disabled={uploadingAvatar}
              />
              <Button
                type="button"
                variant="outline"
                className="!text-xs !py-2 !px-4 font-semibold"
                onClick={() => fileInputRef.current?.click()}
                disabled={uploadingAvatar}
              >
                {uploadingAvatar ? "Đang xử lý ảnh..." : "📷 Thay đổi ảnh đại diện"}
              </Button>
              <p className="text-xs text-ink-soft">
                Ảnh đại diện cá nhân người quản lý tài khoản tuyển dụng (khác với Logo thương hiệu gian hàng trong mục Hồ sơ doanh nghiệp).
              </p>
              {avatarMsg && (
                <p
                  className={`text-xs font-semibold ${
                    avatarMsg.type === "success" ? "text-[#12793a]" : "text-danger"
                  }`}
                >
                  {avatarMsg.text}
                </p>
              )}
            </div>
          </div>
        </Card>

        {/* Card Thông tin người phụ trách */}
        <Card title="Thông tin người phụ trách tuyển dụng">
          <form onSubmit={saveProfile} noValidate className="grid gap-4 sm:grid-cols-2">
            <Field
              label="Họ và tên người phụ trách *"
              value={f.name}
              onChange={(e) => setF({ ...f, name: e.target.value })}
              error={pe.name}
              placeholder="VD: Trần Thu Hà"
            />
            <Field
              label="Email đăng nhập"
              value={user.email}
              disabled
              hint="Email dùng để đăng nhập, không thể thay đổi."
            />
            <Field
              label="Số điện thoại liên hệ"
              value={f.phone}
              onChange={(e) => setF({ ...f, phone: e.target.value })}
              error={pe.phone}
              placeholder="VD: 0988000111"
            />

            {/* Ngày sinh người đại diện */}
            <Field
              label="Ngày sinh"
              type="date"
              value={f.dateOfBirth}
              onChange={(e) => setF({ ...f, dateOfBirth: e.target.value })}
              error={pe.dateOfBirth}
              hint="Người đại diện tuyển dụng cần đủ 18 tuổi trở lên."
            />

            {/* Giới tính */}
            <div>
              <label className="mb-1.5 block text-sm font-semibold text-navy">
                Giới tính
              </label>
              <select
                value={f.gender}
                onChange={(e) => setF({ ...f, gender: e.target.value })}
                className="w-full rounded-xl border border-rule bg-white px-4 py-2.5 text-sm text-ink focus:border-brand focus:outline-none"
              >
                <option value="Male">Nam</option>
                <option value="Female">Nữ</option>
                <option value="Other">Khác</option>
              </select>
              {pe.gender && <p className="mt-1 text-xs text-danger">{pe.gender}</p>}
            </div>

            <div className="flex items-center gap-4 sm:col-span-2 pt-2">
              <Button type="submit" disabled={savingProfile}>
                {savingProfile ? "Đang lưu..." : "Lưu thay đổi thông tin"}
              </Button>
              {ok && (
                <span role="status" className="text-sm font-semibold text-[#12793a]">
                  ✓ Đã cập nhật thông tin thành công.
                </span>
              )}
            </div>
          </form>
        </Card>

        {/* Card Đổi mật khẩu */}
        <Card title="Đổi mật khẩu">
          <form onSubmit={savePw} noValidate className="grid max-w-md gap-4">
            <PasswordField
              label="Mật khẩu hiện tại *"
              autoComplete="current-password"
              value={pw.cur}
              onChange={(e) => setPw({ ...pw, cur: e.target.value })}
              error={we.cur}
            />
            <PasswordField
              label="Mật khẩu mới *"
              autoComplete="new-password"
              value={pw.next}
              onChange={(e) => setPw({ ...pw, next: e.target.value })}
              error={we.next}
            />
            <PasswordField
              label="Nhập lại mật khẩu mới *"
              autoComplete="new-password"
              value={pw.again}
              onChange={(e) => setPw({ ...pw, again: e.target.value })}
              error={we.again}
            />
            <div className="pt-0.5">
              <label className="flex cursor-pointer items-start gap-2.5 text-sm text-ink-soft hover:text-ink">
                <input
                  type="checkbox"
                  checked={staySignedIn}
                  onChange={(e) => setStaySignedIn(e.target.checked)}
                  className="mt-0.5 size-4 accent-[var(--color-brand)]"
                />
                <span>Duy trì đăng nhập trên thiết bị này (tự động đăng xuất khỏi các thiết bị khác)</span>
              </label>
            </div>
            {wok && (
              <p role="status" className="rounded-2xl bg-mint px-4 py-2.5 text-sm font-semibold text-[#12793a]">
                ✓ {pwSuccessMessage}
              </p>
            )}
            <div>
              <Button type="submit" disabled={savingPw}>
                {savingPw ? "Đang cập nhật..." : "Cập nhật mật khẩu"}
              </Button>
            </div>
          </form>
        </Card>

        {/* Card Đăng xuất */}
        <Card>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <p className="font-semibold text-navy">Đăng xuất</p>
              <p className="text-sm text-ink-soft">Kết thúc phiên làm việc trên thiết bị này.</p>
            </div>
            <Button
              variant="ghost"
              onClick={() => {
                actions.requestLogout("/#/home")
              }}
            >
              Đăng xuất
            </Button>
          </div>
        </Card>
      </div>

      <ConfirmDialog
        open={confirmPwLogoutOpen}
        title="Đổi mật khẩu & đăng xuất toàn bộ thiết bị?"
        description="Bạn đang tắt tùy chọn 'Duy trì đăng nhập trên thiết bị này'. Sau khi đổi mật khẩu, tất cả phiên đăng nhập (bao gồm thiết bị hiện tại) sẽ bị đăng xuất ngay lập tức."
        confirmLabel="Xác nhận đổi mật khẩu"
        cancelLabel="Hủy"
        tone="warning"
        busy={savingPw}
        onClose={() => setConfirmPwLogoutOpen(false)}
        onConfirm={() => void savePw(undefined, true)}
      />
    </RecruiterShell>
  )
}
