import { useEffect, useState } from "react"
import { AdminShell } from "../../components/admin"
import { Card } from "../../components/seeker"
import { Button } from "../../components/ui"
import {
  notificationsApi,
  getErrorMessage,
  type BroadcastNotificationItem,
} from "../../api"

const NOTIF_TYPES = [
  { key: "SYSTEM", label: "Hệ thống", badgeClass: "bg-[#EFF6FF] text-[#1D4ED8] border-[#BFDBFE]" },
  { key: "MAINTENANCE", label: "Bảo trì", badgeClass: "bg-[#FEF3C7] text-[#B45309] border-[#FDE68A]" },
  { key: "POLICY", label: "Chính sách", badgeClass: "bg-[#F3E8FF] text-[#7E22CE] border-[#E9D5FF]" },
  { key: "EVENT", label: "Sự kiện", badgeClass: "bg-[#ECFDF5] text-[#047857] border-[#A7F3D0]" },
]

const TARGET_ROLES = [
  { key: "ALL", label: "Tất cả người dùng", desc: "Sinh viên, Nhà tuyển dụng, Quản lý" },
  { key: "JOBSEEKER", label: "Chỉ Sinh viên", desc: "Tài khoản tìm việc làm" },
  { key: "RECRUITER", label: "Chỉ Nhà tuyển dụng", desc: "Doanh nghiệp & nhà tuyển dụng" },
  { key: "MANAGER", label: "Chỉ Quản lý", desc: "Cán bộ quản trị và duyệt tin" },
]

export default function AdminNotifications() {
  const [items, setItems] = useState<BroadcastNotificationItem[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")

  // Modal create states
  const [showModal, setShowModal] = useState(false)
  const [step, setStep] = useState<"compose" | "preview">("compose")
  const [title, setTitle] = useState("")
  const [content, setContent] = useState("")
  const [notifType, setNotifType] = useState("SYSTEM")
  const [targetRole, setTargetRole] = useState("ALL")
  const [recipientCount, setRecipientCount] = useState<number | null>(null)
  const [countLoading, setCountLoading] = useState(false)
  const [sending, setSending] = useState(false)
  const [sendError, setSendError] = useState("")
  const [sendSuccess, setSendSuccess] = useState("")

  const loadData = async () => {
    setLoading(true)
    setError("")
    try {
      const data = await notificationsApi.getBroadcastHistory()
      setItems(data)
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    loadData()
  }, [])

  // Update recipient count when targetRole changes
  useEffect(() => {
    if (!showModal) return
    let cancelled = false
    setCountLoading(true)
    notificationsApi
      .getRecipientCount(targetRole)
      .then((res) => {
        if (!cancelled) setRecipientCount(res.count)
      })
      .catch(() => {
        if (!cancelled) setRecipientCount(null)
      })
      .finally(() => {
        if (!cancelled) setCountLoading(false)
      })
    return () => {
      cancelled = true
    }
  }, [targetRole, showModal])

  const openCreateModal = () => {
    setTitle("")
    setContent("")
    setNotifType("SYSTEM")
    setTargetRole("ALL")
    setStep("compose")
    setSendError("")
    setSendSuccess("")
    setShowModal(true)
  }

  const handleNextToPreview = (e: React.FormEvent) => {
    e.preventDefault()
    if (!title.trim() || title.trim().length < 3) {
      setSendError("Tiêu đề thông báo phải có ít nhất 3 ký tự.")
      return
    }
    if (!content.trim() || content.trim().length < 5) {
      setSendError("Nội dung thông báo phải có ít nhất 5 ký tự.")
      return
    }
    setSendError("")
    setStep("preview")
  }

  const handleConfirmSend = async () => {
    setSending(true)
    setSendError("")
    try {
      const res = await notificationsApi.broadcast({
        title: title.trim(),
        content: content.trim(),
        notificationType: notifType,
        targetRole,
      })
      setShowModal(false)
      setSendSuccess(`Đã gửi thông báo thành công đến ${res.totalSent} người dùng!`)
      setTimeout(() => setSendSuccess(""), 6000)
      await loadData()
    } catch (err) {
      setSendError(getErrorMessage(err))
    } finally {
      setSending(false)
    }
  }

  const activeTypeInfo = NOTIF_TYPES.find((t) => t.key === notifType) || NOTIF_TYPES[0]
  const activeRoleInfo = TARGET_ROLES.find((r) => r.key === targetRole) || TARGET_ROLES[0]

  const totalBroadcasts = items.length
  const totalDeliveries = items.reduce((acc, curr) => acc + curr.recipientCount, 0)
  const totalReadCount = items.reduce((acc, curr) => acc + curr.readCount, 0)

  return (
    <AdminShell
      active="notifications"
      title="Thông báo hệ thống"
      intro="Soạn thảo, xem trước và gửi thông báo trực tiếp đến người dùng toàn hệ thống."
    >
      {/* Top Banner & Action */}
      <div className="mb-6 flex flex-wrap items-center justify-between gap-4">
        <div>
          <h2 className="text-xl font-bold text-navy">Danh sách thông báo đã phát</h2>
          <p className="text-xs text-[#64748B]">
            Người dùng sẽ nhận thông báo trên thanh chuông thông báo và trang thông báo cá nhân.
          </p>
        </div>
        <button
          type="button"
          onClick={openCreateModal}
          className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-4 text-sm font-semibold text-white shadow-sm transition hover:bg-[#1D4ED8] cursor-pointer"
        >
          <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2">
            <path d="M10 4v12M4 10h12" strokeLinecap="round" />
          </svg>
          Tạo thông báo mới
        </button>
      </div>

      {sendSuccess && (
        <div role="status" className="mb-6 flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <div className="flex items-center gap-2.5">
            <svg viewBox="0 0 20 20" className="size-5 shrink-0 text-[#16A34A]" fill="currentColor">
              <path fillRule="evenodd" d="M10 18a8 8 0 1 0 0-16 8 8 0 0 0 0 16Zm3.857-9.809a.75.75 0 0 0-1.214-.882l-3.483 4.79-1.88-1.88a.75.75 0 1 0-1.06 1.061l2.5 2.5a.75.75 0 0 0 1.137-.089l4-5.5Z" clipRule="evenodd" />
            </svg>
            <span className="font-medium">{sendSuccess}</span>
          </div>
          <button type="button" onClick={() => setSendSuccess("")} className="text-[#166534] hover:opacity-80">
            ✕
          </button>
        </div>
      )}

      {/* KPI Stats */}
      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-3">
        <div className="rounded-2xl border border-rule bg-white p-5 shadow-xs">
          <p className="text-xs font-semibold uppercase tracking-wider text-ink-soft">Chiến dịch thông báo</p>
          <p className="mt-2 text-2xl font-bold text-navy">{totalBroadcasts}</p>
          <p className="mt-1 text-xs text-ink-soft">Tổng số đợt thông báo đã gửi</p>
        </div>
        <div className="rounded-2xl border border-rule bg-white p-5 shadow-xs">
          <p className="text-xs font-semibold uppercase tracking-wider text-ink-soft">Tổng lượt người nhận</p>
          <p className="mt-2 text-2xl font-bold text-navy">{totalDeliveries}</p>
          <p className="mt-1 text-xs text-ink-soft">Số tài khoản đã được phát thông báo</p>
        </div>
        <div className="rounded-2xl border border-rule bg-white p-5 shadow-xs">
          <p className="text-xs font-semibold uppercase tracking-wider text-ink-soft">Lượt đọc thông báo</p>
          <p className="mt-2 text-2xl font-bold text-[#16A34A]">{totalReadCount}</p>
          <p className="mt-1 text-xs text-ink-soft">
            {totalDeliveries > 0 ? `Tỷ lệ đọc ~${Math.round((totalReadCount / totalDeliveries) * 100)}%` : "Chưa có lượt đọc"}
          </p>
        </div>
      </div>

      {/* Table of Broadcasts */}
      {error && (
        <div role="alert" className="mb-5 flex items-center justify-between rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-sm text-[#B91C1C]">
          <span>{error}</span>
          <Button variant="ghost" className="!px-3 !py-1" onClick={loadData}>Thử lại</Button>
        </div>
      )}

      {loading ? (
        <Card className="py-12 text-center text-sm text-[#64748B]">Đang tải dữ liệu thông báo…</Card>
      ) : items.length === 0 ? (
        <Card className="py-16 text-center">
          <div className="mx-auto grid size-12 place-items-center rounded-2xl bg-[#EFF6FF] text-[#2563EB]">
            <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4l2-2ZM10 20h4" />
            </svg>
          </div>
          <h3 className="mt-3 text-base font-bold text-navy">Chưa có thông báo nào được gửi</h3>
          <p className="mt-1 text-xs text-ink-soft">Bấm vào nút "Tạo thông báo mới" để gửi thông báo đầu tiên.</p>
          <button
            type="button"
            onClick={openCreateModal}
            className="mt-4 inline-flex items-center gap-2 rounded-lg bg-[#2563EB] px-4 py-2 text-xs font-semibold text-white hover:bg-[#1D4ED8]"
          >
            Tạo thông báo ngay
          </button>
        </Card>
      ) : (
        <Card className="!p-0 overflow-visible">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[700px] text-left text-sm">
              <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-xs font-semibold uppercase tracking-wide text-[#64748B]">
                <tr>
                  <th className="py-3.5 pl-5 pr-4">Tiêu đề & Nội dung</th>
                  <th className="py-3.5 pr-4">Loại thông báo</th>
                  <th className="py-3.5 pr-4">Người nhận</th>
                  <th className="py-3.5 pr-4">Lượt đọc</th>
                  <th className="px-5 py-3.5 text-right">Thời gian gửi</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#E2E8F0]">
                {items.map((item) => {
                  const typeObj = NOTIF_TYPES.find((t) => t.key === item.notificationType) || NOTIF_TYPES[0]
                  const createdDate = new Date(item.createdAtUtc).toLocaleString("vi-VN", {
                    day: "2-digit",
                    month: "2-digit",
                    year: "numeric",
                    hour: "2-digit",
                    minute: "2-digit",
                  })

                  return (
                    <tr key={item.id} className="transition-colors hover:bg-[#F8FAFC]">
                      <td className="py-3.5 pl-5 pr-4 max-w-md">
                        <div className="font-semibold text-[#111827]">{item.title}</div>
                        <div className="mt-0.5 line-clamp-2 text-xs text-[#64748B]">{item.content}</div>
                      </td>
                      <td className="py-3.5 pr-4 whitespace-nowrap">
                        <span className={`inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-semibold ${typeObj.badgeClass}`}>
                          {typeObj.label}
                        </span>
                      </td>
                      <td className="py-3.5 pr-4 whitespace-nowrap text-xs font-medium text-navy">
                        {item.recipientCount} tài khoản
                      </td>
                      <td className="py-3.5 pr-4 whitespace-nowrap text-xs">
                        <span className="font-semibold text-[#16A34A]">{item.readCount}</span>
                        <span className="text-[#64748B]"> / {item.recipientCount}</span>
                      </td>
                      <td className="px-5 py-3.5 whitespace-nowrap text-right font-mono text-xs text-[#64748B]">
                        {createdDate}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </Card>
      )}

      {/* Modal Tạo & Xem lại thông báo */}
      {showModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4 backdrop-blur-xs">
          <div className="w-full max-w-xl rounded-2xl bg-white p-6 shadow-2xl transition-all">
            {/* Modal Header */}
            <div className="flex items-center justify-between border-b border-[#E2E8F0] pb-4">
              <div className="flex items-center gap-2.5">
                <span className="grid size-9 place-items-center rounded-xl bg-[#EFF6FF] text-[#2563EB]">
                  <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
                    <path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4l2-2ZM10 20h4" />
                  </svg>
                </span>
                <div>
                  <h3 className="text-base font-bold text-navy">
                    {step === "compose" ? "Soạn thông báo hệ thống" : "Xem lại trước khi gửi"}
                  </h3>
                  <p className="text-xs text-ink-soft">
                    {step === "compose"
                      ? "Nhập nội dung và chọn đối tượng nhận thông báo"
                      : "Kiểm tra kỹ thông báo trước khi phát chính thức"}
                  </p>
                </div>
              </div>
              <button
                type="button"
                disabled={sending}
                onClick={() => setShowModal(false)}
                className="rounded-lg p-1 text-[#94A3B8] hover:bg-[#F1F5F9] hover:text-[#111827] cursor-pointer"
              >
                ✕
              </button>
            </div>

            {sendError && (
              <div role="alert" className="mt-4 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-3 text-xs text-[#B91C1C]">
                {sendError}
              </div>
            )}

            {step === "compose" ? (
              <form onSubmit={handleNextToPreview} className="mt-5 space-y-4">
                <div>
                  <label htmlFor="notif-title" className="mb-1 block text-xs font-semibold uppercase tracking-wider text-ink-soft">
                    Tiêu đề thông báo <span className="text-danger">*</span>
                  </label>
                  <input
                    id="notif-title"
                    required
                    value={title}
                    onChange={(e) => setTitle(e.target.value)}
                    placeholder="Ví dụ: Lịch bảo trì hệ thống định kỳ ngày 05/11"
                    maxLength={200}
                    className="h-10 w-full rounded-xl border border-rule px-3 text-sm text-navy placeholder:text-ink-soft/40 focus:border-brand focus:outline-none focus:ring-2 focus:ring-brand/15"
                  />
                </div>

                <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                  <div>
                    <label htmlFor="notif-type" className="mb-1 block text-xs font-semibold uppercase tracking-wider text-ink-soft">
                      Phân loại
                    </label>
                    <select
                      id="notif-type"
                      value={notifType}
                      onChange={(e) => setNotifType(e.target.value)}
                      className="h-10 w-full rounded-xl border border-rule bg-white px-3 text-sm text-navy focus:border-brand focus:outline-none focus:ring-2 focus:ring-brand/15"
                    >
                      {NOTIF_TYPES.map((t) => (
                        <option key={t.key} value={t.key}>
                          {t.label}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="notif-target" className="mb-1 block text-xs font-semibold uppercase tracking-wider text-ink-soft">
                      Đối tượng nhận
                    </label>
                    <select
                      id="notif-target"
                      value={targetRole}
                      onChange={(e) => setTargetRole(e.target.value)}
                      className="h-10 w-full rounded-xl border border-rule bg-white px-3 text-sm text-navy focus:border-brand focus:outline-none focus:ring-2 focus:ring-brand/15"
                    >
                      {TARGET_ROLES.map((r) => (
                        <option key={r.key} value={r.key}>
                          {r.label}
                        </option>
                      ))}
                    </select>
                  </div>
                </div>

                {/* Recipient summary indicator */}
                <div className="flex items-center gap-2 rounded-xl bg-snow px-3.5 py-2.5 text-xs text-ink-soft">
                  <span className="font-semibold text-navy">Nhóm nhận:</span>
                  <span>{activeRoleInfo.desc}</span>
                  <span className="ml-auto rounded-full bg-brand/10 px-2.5 py-0.5 font-bold text-brand">
                    {countLoading ? "Đang đếm…" : `${recipientCount ?? 0} tài khoản`}
                  </span>
                </div>

                <div>
                  <label htmlFor="notif-content" className="mb-1 block text-xs font-semibold uppercase tracking-wider text-ink-soft">
                    Nội dung thông báo <span className="text-danger">*</span>
                  </label>
                  <textarea
                    id="notif-content"
                    required
                    rows={4}
                    value={content}
                    onChange={(e) => setContent(e.target.value)}
                    placeholder="Nhập nội dung chi tiết thông báo..."
                    maxLength={3000}
                    className="w-full rounded-xl border border-rule p-3 text-sm text-navy placeholder:text-ink-soft/40 focus:border-brand focus:outline-none focus:ring-2 focus:ring-brand/15"
                  />
                  <div className="mt-1 text-right text-[11px] text-ink-soft">
                    {content.length}/3000 ký tự
                  </div>
                </div>

                {/* Form actions */}
                <div className="mt-6 flex items-center justify-end gap-3 border-t border-[#E2E8F0] pt-4">
                  <Button type="button" variant="ghost" onClick={() => setShowModal(false)}>
                    Hủy
                  </Button>
                  <Button type="submit">
                    Xem lại thông báo →
                  </Button>
                </div>
              </form>
            ) : (
              /* Step 2: Preview Mode */
              <div className="mt-5 space-y-5">
                <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
                  <div className="flex items-center justify-between text-xs text-[#64748B]">
                    <span>Bản xem trước thông báo</span>
                    <span className="rounded bg-white px-2 py-0.5 font-semibold text-brand shadow-xs">
                      Mô phỏng hộp thư người dùng
                    </span>
                  </div>

                  {/* Card mô phỏng thông báo mà người dùng nhận */}
                  <div className="mt-3 rounded-2xl border border-brand/30 bg-white p-4 shadow-sm">
                    <div className="flex items-start gap-3">
                      <span className="mt-1.5 size-2.5 shrink-0 rounded-full bg-brand" />
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <p className="font-semibold text-navy text-sm">{title}</p>
                          <span className={`inline-flex items-center rounded-full border px-2 py-0.2 text-[10px] font-semibold ${activeTypeInfo.badgeClass}`}>
                            {activeTypeInfo.label}
                          </span>
                        </div>
                        <p className="mt-1.5 whitespace-pre-wrap text-xs leading-relaxed text-ink-soft">
                          {content}
                        </p>
                        <div className="mt-3 flex items-center gap-3 text-[11px] text-ink-soft">
                          <span>Vừa xong</span>
                          <span className="font-semibold text-brand">Xem chi tiết</span>
                        </div>
                      </div>
                    </div>
                  </div>
                </div>

                {/* Broadcast info metadata */}
                <div className="rounded-xl bg-[#EFF6FF] p-4 text-xs text-[#1E40AF]">
                  <p className="font-semibold">Chi tiết thông số phát:</p>
                  <ul className="mt-1.5 space-y-1 text-[11px]">
                    <li>• Đối tượng nhận: <b>{activeRoleInfo.label}</b> ({recipientCount ?? 0} tài khoản).</li>
                    <li>• Phân loại: <b>{activeTypeInfo.label}</b>.</li>
                    <li>• Kênh phân phối: Lưu trực tiếp vào Database & Phát tín hiệu Realtime qua Hub thông báo.</li>
                  </ul>
                </div>

                {/* Action buttons */}
                <div className="flex items-center justify-between border-t border-[#E2E8F0] pt-4">
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={sending}
                    onClick={() => setStep("compose")}
                  >
                    ← Chỉnh sửa lại
                  </Button>
                  <Button
                    type="button"
                    disabled={sending}
                    onClick={handleConfirmSend}
                  >
                    {sending ? "Đang gửi thông báo…" : "Xác nhận & Gửi ngay"}
                  </Button>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </AdminShell>
  )
}
