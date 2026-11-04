import type { AdminUserDetail } from "../api/admin"
import { AdminDialog, dateTime, roleNames, statusNames } from "./adminData"
import { Button } from "./ui"

const genderLabels: Record<string, string> = { MALE: "Nam", FEMALE: "Nữ", OTHER: "Khác" }

export default function AdminUserDetails({ detail, onClose, onEdit, onStatus }: {
  detail: AdminUserDetail
  onClose: () => void
  onEdit: () => void
  onStatus: () => void
}) {
  const isSeeker = detail.role === "JOBSEEKER"
  const isRecruiter = detail.role === "RECRUITER"
  const subtitle = isRecruiter ? "Xem thông tin tài khoản và hồ sơ Nhà tuyển dụng"
    : isSeeker ? "Xem thông tin tài khoản và hồ sơ người tìm việc"
    : "Thông tin tài khoản trên CampusJob"
  const birthday = detail.dateOfBirth ? detail.dateOfBirth.split("-").reverse().join("/") : "—"
  const gender = detail.gender ? genderLabels[detail.gender.toUpperCase()] ?? detail.gender : "—"
  const locked = ["BLOCKED", "SUSPENDED", "DEACTIVATED"].includes(detail.accountStatus)
  const statusAction = detail.accountStatus === "ACTIVE" ? "Khóa tài khoản" : locked ? "Mở khóa tài khoản" : "Đổi trạng thái"

  return (
    <AdminDialog
      title={detail.role === "MANAGER" ? "Xem chi tiết tài khoản" : "Chi tiết tài khoản người dùng"}
      subtitle={subtitle}
      onClose={onClose}
      footer={
        <>
          <Button type="button" variant="ghost" onClick={onClose}>Đóng</Button>
          <div className="ml-auto flex flex-wrap justify-end gap-3">
            <Button type="button" variant="ghost" onClick={onStatus}>{statusAction}</Button>
            <Button type="button" onClick={onEdit}>Chỉnh sửa</Button>
          </div>
        </>
      }
    >
      <div className="space-y-4">
        <section aria-label="Thông tin tài khoản">
          <div className="mb-3 flex items-start justify-between gap-3">
            <h3 className="text-xs font-semibold uppercase tracking-wide text-navy">Thông tin tài khoản</h3>
            <span className="max-w-[60%] break-all text-right font-mono text-[10px] text-ink-soft">ID: {detail.id}</span>
          </div>
          <dl className="grid gap-x-4 gap-y-3 sm:grid-cols-2">
            <DetailField label="Tên đăng nhập" value={detail.username} />
            <DetailField label="Họ và tên" value={detail.fullName || "—"} />
            <DetailField label="Email" value={detail.email} />
            <DetailField label="Số điện thoại" value={detail.phoneNumber || "—"} />
            <DetailField label="Vai trò" value={roleNames[detail.role] ?? detail.role} />
            <DetailField label="Trạng thái" value={statusNames[detail.accountStatus] ?? detail.accountStatus} />
            {isSeeker && <><DetailField label="Ngày sinh" value={birthday} /><DetailField label="Giới tính" value={gender} /></>}
          </dl>
        </section>

        {isRecruiter && <section aria-label="Hồ sơ nhà tuyển dụng">
          <h3 className="mb-3 text-xs font-semibold uppercase tracking-wide text-navy">Hồ sơ nhà tuyển dụng</h3>
          <dl className="grid gap-4 rounded-2xl border border-rule bg-snow p-4 text-sm sm:grid-cols-2">
            <div><dt className="text-xs text-ink-soft">Tên doanh nghiệp</dt><dd className="mt-1 break-words font-semibold text-navy">{detail.recruiterProfile?.companyName || "—"}</dd></div>
            <div><dt className="text-xs text-ink-soft">Người đại diện</dt><dd className="mt-1 break-words font-semibold text-navy">{detail.recruiterProfile?.representativeName || "—"}</dd></div>
            <div className="sm:col-span-2"><dt className="text-xs text-ink-soft">Địa chỉ</dt><dd className="mt-1 whitespace-pre-line break-words text-navy">{detail.recruiterProfile?.companyAddress || "—"}</dd></div>
          </dl>
        </section>}

        <section aria-label="Thông tin hệ thống">
          <h3 className="mb-3 text-xs font-semibold uppercase tracking-wide text-navy">Thông tin hệ thống</h3>
          <dl className="space-y-2 rounded-2xl border border-rule bg-snow p-4 text-xs">
            <div className="flex flex-wrap items-center justify-between gap-2"><dt className="text-ink-soft">Ngày tạo</dt><dd className="font-mono text-navy">{dateTime(detail.createdAtUtc)}</dd></div>
            <div className="flex flex-wrap items-center justify-between gap-2"><dt className="text-ink-soft">Cập nhật gần nhất</dt><dd className="font-mono text-navy">{dateTime(detail.updatedAtUtc)}</dd></div>
            <div className="flex flex-wrap items-center justify-between gap-2"><dt className="text-ink-soft">Đăng nhập gần nhất</dt><dd className="font-mono text-navy">{detail.lastLoginAtUtc ? dateTime(detail.lastLoginAtUtc) : "Chưa ghi nhận"}</dd></div>
            <div className="flex flex-wrap items-center justify-between gap-2"><dt className="text-ink-soft">Xác minh email</dt><dd className={detail.emailVerifiedAtUtc ? "font-semibold text-[#12793a]" : "text-ink-soft"} title={detail.emailVerifiedAtUtc ? dateTime(detail.emailVerifiedAtUtc) : undefined}>{detail.emailVerifiedAtUtc ? "✓ Đã xác minh" : "Chưa xác minh"}</dd></div>
          </dl>
        </section>
      </div>
    </AdminDialog>
  )
}

function DetailField({ label, value }: { label: string; value: string }) {
  return (
    <div className="min-w-0">
      <dt className="mb-1 text-xs font-semibold leading-5">{label}</dt>
      <dd className="min-h-10 w-full break-words rounded-xl border-2 border-rule bg-snow px-4 py-2 text-sm text-ink">
        {value}
      </dd>
    </div>
  )
}
