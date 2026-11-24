import { Button } from "./ui"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"

export function JobVisibilityConfirmModal({
  open,
  jobTitle,
  nextHidden,
  loading,
  onClose,
  onConfirm,
}: {
  open: boolean
  jobTitle: string
  nextHidden: boolean
  loading: boolean
  onClose: () => void
  onConfirm: () => void
}) {
  useBodyScrollLock(open)
  if (!open) return null

  return (
    <div
      role="dialog"
      aria-modal="true"
      className="fixed inset-0 z-50 flex items-center justify-center overscroll-contain bg-navy/40 p-4 backdrop-blur-sm"
    >
      <div className="w-full max-w-md rounded-3xl bg-white p-6 shadow-2xl">
        <div className="flex items-center gap-3">
          <span className="flex size-10 items-center justify-center rounded-2xl bg-amber-100 text-xl text-amber-800">
            {nextHidden ? "👁️‍🗨️" : "✨"}
          </span>
          <div>
            <h3 className="font-display text-base font-bold text-navy">
              {nextHidden ? "Xác nhận tạm ẩn tin" : "Xác nhận mở hiển thị tin"}
            </h3>
            <p className="text-xs text-ink-soft">{jobTitle}</p>
          </div>
        </div>

        <p className="mt-4 text-xs leading-relaxed text-ink">
          {nextHidden
            ? "Tin tuyển dụng sẽ tạm thời không xuất hiện trên bảng tin tìm việc và ngừng tiếp nhận thêm hồ sơ ứng tuyển mới. Bạn có thể mở lại hiển thị bất cứ lúc nào."
            : "Tin tuyển dụng sẽ được hiển thị công khai trở lại trên bảng tin để các ứng viên tiếp tục nộp hồ sơ."}
        </p>

        <div className="mt-6 flex justify-end gap-3">
          <Button
            variant="ghost"
            disabled={loading}
            onClick={onClose}
            className="!text-xs"
          >
            Hủy bỏ
          </Button>
          <Button
            variant={nextHidden ? "primary" : "accent"}
            disabled={loading}
            onClick={onConfirm}
            className="!text-xs font-bold"
          >
            {loading ? "Đang xử lý..." : nextHidden ? "Tạm ẩn tin" : "Mở hiển thị"}
          </Button>
        </div>
      </div>
    </div>
  )
}

export function JobCloseConfirmModal({
  open,
  jobTitle,
  loading,
  onClose,
  onConfirm,
}: {
  open: boolean
  jobTitle: string
  loading: boolean
  onClose: () => void
  onConfirm: () => void
}) {
  useBodyScrollLock(open)
  if (!open) return null

  return (
    <div
      role="dialog"
      aria-modal="true"
      className="fixed inset-0 z-50 flex items-center justify-center overscroll-contain bg-navy/40 p-4 backdrop-blur-sm"
    >
      <div className="w-full max-w-md rounded-3xl bg-white p-6 shadow-2xl">
        <div className="flex items-center gap-3">
          <span className="flex size-10 items-center justify-center rounded-2xl bg-danger/10 text-xl text-danger">
            🛑
          </span>
          <div>
            <h3 className="font-display text-base font-bold text-navy">
              Xác nhận đóng tin tuyển dụng
            </h3>
            <p className="text-xs text-ink-soft">{jobTitle}</p>
          </div>
        </div>

        <p className="mt-4 text-xs leading-relaxed text-ink">
          Khi đóng tin, tin tuyển dụng sẽ ngừng nhận hồ sơ mới và không thể gửi thêm lời mời nhận việc mới. Toàn bộ danh sách ứng viên và ca làm việc đã có vẫn được lưu giữ để bạn theo dõi và đánh giá. Thao tác này không thể hoàn tác.
        </p>

        <div className="mt-6 flex justify-end gap-3">
          <Button
            variant="ghost"
            disabled={loading}
            onClick={onClose}
            className="!text-xs"
          >
            Hủy bỏ
          </Button>
          <Button
            variant="primary"
            disabled={loading}
            onClick={onConfirm}
            className="!bg-danger !text-white hover:!bg-danger/90 !text-xs font-bold"
          >
            {loading ? "Đang xử lý..." : "Đóng tin tuyển dụng"}
          </Button>
        </div>
      </div>
    </div>
  )
}

export function JobDeleteDraftConfirmModal({
  open,
  jobTitle,
  loading,
  onClose,
  onConfirm,
}: {
  open: boolean
  jobTitle: string
  loading: boolean
  onClose: () => void
  onConfirm: () => void
}) {
  useBodyScrollLock(open)
  if (!open) return null

  return (
    <div
      role="dialog"
      aria-modal="true"
      className="fixed inset-0 z-50 flex items-center justify-center overscroll-contain bg-navy/40 p-4 backdrop-blur-sm"
    >
      <div className="w-full max-w-md rounded-3xl bg-white p-6 shadow-2xl">
        <div className="flex items-center gap-3">
          <span className="flex size-10 items-center justify-center rounded-2xl bg-danger/10 text-xl text-danger">
            🗑️
          </span>
          <div>
            <h3 className="font-display text-base font-bold text-navy">
              Xác nhận xóa bản nháp
            </h3>
            <p className="text-xs text-ink-soft">{jobTitle}</p>
          </div>
        </div>

        <p className="mt-4 text-xs leading-relaxed text-ink">
          Bản nháp này cùng toàn bộ lịch ca và tiêu chí sàng lọc đi kèm sẽ bị xóa vĩnh viễn và không thể khôi phục.
        </p>

        <div className="mt-6 flex justify-end gap-3">
          <Button
            variant="ghost"
            disabled={loading}
            onClick={onClose}
            className="!text-xs"
          >
            Hủy bỏ
          </Button>
          <Button
            variant="primary"
            disabled={loading}
            onClick={onConfirm}
            className="!bg-danger !text-white hover:!bg-danger/90 !text-xs font-bold"
          >
            {loading ? "Đang xóa..." : "Xóa bản nháp"}
          </Button>
        </div>
      </div>
    </div>
  )
}
