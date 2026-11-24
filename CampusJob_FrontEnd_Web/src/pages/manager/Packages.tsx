import { useEffect, useMemo, useState } from "react"
import { ConfirmModal, ManagerShell } from "../../components/manager"
import { Pill } from "../../components/recruiter"
import { Card, Modal } from "../../components/seeker"
import { Button, Field, TextareaField } from "../../components/ui"
import {
  managerPackagesApi,
  type ManagerPackageDto,
  type SaveManagerPackagePayload,
} from "../../api/managerPackages"
import { getErrorMessage } from "../../api/client"
import { mactions } from "../../store"

interface PackageFormState {
  id?: number
  name: string
  price: number
  normalPostLimit: number
  urgentPostLimit: number
  isActive: boolean
  description: string
}

const emptyForm: PackageFormState = {
  name: "",
  price: 0,
  normalPostLimit: 5,
  urgentPostLimit: 1,
  isActive: true,
  description: "",
}

type FilterTab = "ALL" | "ACTIVE" | "INACTIVE"

export default function MPackages() {
  const [packages, setPackages] = useState<ManagerPackageDto[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  // Filters
  const [search, setSearch] = useState("")
  const [tab, setTab] = useState<FilterTab>("ALL")

  // Modals state
  const [formState, setFormState] = useState<PackageFormState | null>(null)
  const [formErrors, setFormErrors] = useState<Record<string, string>>({})
  const [submitting, setSubmitting] = useState(false)
  const [actionError, setActionError] = useState<string | null>(null)

  // Delete modal state
  const [deletingPkg, setDeletingPkg] = useState<ManagerPackageDto | null>(null)
  const [deleteError, setDeleteError] = useState<string | null>(null)
  const [isDeleting, setIsDeleting] = useState(false)

  // Visibility toggling loading set (for individual buttons)
  const [togglingIds, setTogglingIds] = useState<Set<number>>(new Set())
  const [confirmTogglePkg, setConfirmTogglePkg] = useState<ManagerPackageDto | null>(null)

  const loadPackages = async () => {
    try {
      setLoading(true)
      setError(null)
      const list = await managerPackagesApi.getPackages()
      setPackages(list)
      // Đồng bộ vào global store để các view khác (nếu có) cũng cập nhật
      mactions.fetchPackages?.()
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    loadPackages()
  }, [])

  const filteredPackages = useMemo(() => {
    const q = search.trim().toLowerCase()
    return packages.filter((p) => {
      const matchSearch =
        !q ||
        p.name.toLowerCase().includes(q) ||
        (p.description ?? "").toLowerCase().includes(q)
      const matchTab =
        tab === "ALL"
          ? true
          : tab === "ACTIVE"
          ? p.isActive
          : !p.isActive
      return matchSearch && matchTab
    })
  }, [packages, search, tab])

  // Toggle Visibility
  const handleToggleVisibility = async (pkg: ManagerPackageDto) => {
    const nextState = !pkg.isActive
    setTogglingIds((prev) => new Set(prev).add(pkg.id))
    try {
      const updated = await managerPackagesApi.setPackageVisibility(pkg.id, nextState)
      setPackages((prev) => prev.map((item) => (item.id === pkg.id ? updated : item)))
      mactions.fetchPackages?.()
    } catch (err) {
      alert(`Không thể thay đổi trạng thái: ${getErrorMessage(err)}`)
    } finally {
      setTogglingIds((prev) => {
        const next = new Set(prev)
        next.delete(pkg.id)
        return next
      })
    }
  }

  // Open Form
  const openCreateModal = () => {
    setFormErrors({})
    setActionError(null)
    setFormState({ ...emptyForm })
  }

  const openEditModal = (p: ManagerPackageDto) => {
    setFormErrors({})
    setActionError(null)
    setFormState({
      id: p.id,
      name: p.name,
      price: p.price,
      normalPostLimit: p.normalPostLimit ?? 0,
      urgentPostLimit: p.urgentPostLimit ?? 0,
      isActive: p.isActive,
      description: p.description ?? "",
    })
  }

  // Save Form (Create or Update)
  const handleSavePackage = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!formState) return

    const errors: Record<string, string> = {}
    const trimmedName = formState.name.trim()
    const trimmedDesc = formState.description.trim()

    if (!trimmedName) {
      errors.name = "Vui lòng nhập tên gói."
    } else if (trimmedName.length > 255) {
      errors.name = "Tên gói không được vượt quá 255 ký tự."
    } else if (
      packages.some(
        (p) =>
          p.id !== formState.id &&
          p.name.trim().toLowerCase() === trimmedName.toLowerCase()
      )
    ) {
      errors.name = "Tên gói này đã tồn tại trong hệ thống."
    }

    if (formState.price < 0) {
      errors.price = "Giá gói phải lớn hơn hoặc bằng 0."
    }

    if (formState.normalPostLimit < 0) {
      errors.normalPostLimit = "Số tin thường không được âm."
    }

    if (formState.urgentPostLimit < 0) {
      errors.urgentPostLimit = "Số tin khẩn không được âm."
    }

    if (formState.normalPostLimit + formState.urgentPostLimit <= 0) {
      errors.normalPostLimit = "Gói phải có ít nhất 1 lượt đăng (tin thường hoặc khẩn)."
    }

    if (trimmedDesc.length > 500) {
      errors.description = "Mô tả gói không được vượt quá 500 ký tự."
    }

    setFormErrors(errors)
    if (Object.keys(errors).length > 0) return

    try {
      setSubmitting(true)
      setActionError(null)

      const payload: SaveManagerPackagePayload = {
        name: trimmedName,
        price: formState.price,
        normalPostLimit: formState.normalPostLimit,
        urgentPostLimit: formState.urgentPostLimit,
        isActive: formState.isActive,
        description: trimmedDesc || null,
      }

      if (formState.id) {
        const updated = await managerPackagesApi.updatePackage(formState.id, payload)
        setPackages((prev) =>
          prev.map((item) => (item.id === formState.id ? updated : item))
        )
      } else {
        const created = await managerPackagesApi.createPackage(payload)
        setPackages((prev) => [created, ...prev])
      }

      mactions.fetchPackages?.()
      setFormState(null)
    } catch (err) {
      setActionError(getErrorMessage(err))
    } finally {
      setSubmitting(false)
    }
  }

  // Delete Package
  const handleDeletePackage = async () => {
    if (!deletingPkg) return
    try {
      setIsDeleting(true)
      setDeleteError(null)
      await managerPackagesApi.deletePackage(deletingPkg.id)
      setPackages((prev) => prev.filter((p) => p.id !== deletingPkg.id))
      mactions.fetchPackages?.()
      setDeletingPkg(null)
    } catch (err) {
      setDeleteError(getErrorMessage(err))
    } finally {
      setIsDeleting(false)
    }
  }

  const handleHideInsteadOfDelete = async () => {
    if (!deletingPkg) return
    try {
      setIsDeleting(true)
      const updated = await managerPackagesApi.setPackageVisibility(deletingPkg.id, false)
      setPackages((prev) => prev.map((p) => (p.id === deletingPkg.id ? updated : p)))
      mactions.fetchPackages?.()
      setDeletingPkg(null)
    } catch (err) {
      setDeleteError(getErrorMessage(err))
    } finally {
      setIsDeleting(false)
    }
  }

  return (
    <ManagerShell
      active="packages"
      title="Quản lý gói đăng tin"
      intro="Quản lý các gói dịch vụ đăng tuyển dành cho Nhà tuyển dụng trên hệ thống."
      action={
        <Button variant="accent" onClick={openCreateModal}>
          + Tạo gói mới
        </Button>
      }
    >
      {/* Search & Filter Bar */}
      <div className="mb-6 flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex flex-wrap gap-2">
          {(
            [
              { key: "ALL", label: "Tất cả" },
              { key: "ACTIVE", label: "Đang mở bán" },
              { key: "INACTIVE", label: "Đang ẩn" },
            ] as const
          ).map((t) => (
            <button
              key={t.key}
              type="button"
              onClick={() => setTab(t.key)}
              className={`rounded-2xl px-4 py-2 text-sm font-semibold transition-colors ${
                tab === t.key
                  ? "bg-navy text-white shadow-sm"
                  : "border border-slate-200/90 bg-white text-ink-soft hover:bg-mist hover:text-navy"
              }`}
            >
              {t.label}
              <span className="ml-1.5 text-xs opacity-70">
                (
                {t.key === "ALL"
                  ? packages.length
                  : t.key === "ACTIVE"
                  ? packages.filter((p) => p.isActive).length
                  : packages.filter((p) => !p.isActive).length}
                )
              </span>
            </button>
          ))}
        </div>

        <div className="w-full sm:w-72">
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Tìm theo tên hoặc mô tả gói..."
            className="w-full rounded-2xl border border-rule bg-white px-4 py-2.5 text-sm text-navy placeholder:text-ink-soft focus:border-brand focus:outline-none focus:ring-2 focus:ring-brand/20"
          />
        </div>
      </div>

      {/* Global Error Banner */}
      {error && (
        <div className="mb-6 rounded-2xl border border-pink/30 bg-pink/10 p-4 text-sm text-[#b4235a]">
          <p className="font-semibold">Đã xảy ra lỗi khi tải danh sách gói:</p>
          <p>{error}</p>
          <button
            onClick={loadPackages}
            className="mt-2 text-xs font-bold underline hover:no-underline"
          >
            Thử lại
          </button>
        </div>
      )}

      {/* Loading Skeleton */}
      {loading ? (
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
          {[1, 2, 3].map((i) => (
            <div
              key={i}
              className="h-56 animate-pulse rounded-[28px] border-2 border-slate-300 bg-slate-50 p-6 shadow-2xs"
            />
          ))}
        </div>
      ) : filteredPackages.length === 0 ? (
        <div className="rounded-[28px] border-2 border-slate-400/80 bg-white p-12 text-center shadow-2xs">
          <p className="text-base font-semibold text-navy">
            Không tìm thấy gói đăng tin nào
          </p>
          <p className="mt-1 text-sm text-ink-soft">
            {search
              ? "Hãy thử tìm kiếm với từ khóa khác."
              : "Hệ thống hiện chưa có gói đăng tin nào trong mục này."}
          </p>
          {!search && (
            <Button variant="accent" className="mt-4" onClick={openCreateModal}>
              Tạo gói đầu tiên
            </Button>
          )}
        </div>
      ) : (
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
          {filteredPackages.map((p) => {
            const isToggling = togglingIds.has(p.id)
            return (
              <Card key={p.id}>
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0">
                    <p className="truncate font-display text-lg font-bold text-navy" title={p.name}>
                      {p.name}
                    </p>
                    <span className="font-mono text-xs text-ink-soft">Mã #{p.id}</span>
                  </div>
                  {p.isActive ? (
                    <Pill t={["Đang mở bán", "bg-mint text-[#12793a]"]} />
                  ) : (
                    <Pill t={["Đang ẩn", "bg-mist text-ink-soft"]} />
                  )}
                </div>

                <p className="mt-3 font-display text-2xl font-extrabold text-brand">
                  {p.price > 0 ? `${p.price.toLocaleString("vi-VN")}đ` : "Miễn phí (0đ)"}
                </p>

                {p.description && (
                  <p className="mt-2 line-clamp-2 text-xs leading-relaxed text-ink-soft" title={p.description}>
                    {p.description}
                  </p>
                )}

                <div className="mt-3 rounded-2xl bg-snow p-3 text-xs text-ink-soft">
                  <div className="flex items-center justify-between py-1">
                    <span>Lượt tin thường:</span>
                    <span className="font-semibold text-navy">
                      {p.normalPostLimit ?? 0} tin
                    </span>
                  </div>
                  <div className="flex items-center justify-between border-t border-rule/50 py-1">
                    <span>Lượt tin khẩn:</span>
                    <span className="font-semibold text-navy">
                      {p.urgentPostLimit ?? 0} tin
                    </span>
                  </div>
                  {p.totalPurchases > 0 && (
                    <div className="flex items-center justify-between border-t border-rule/50 py-1 text-brand">
                      <span>Lượt mua thành công:</span>
                      <span className="font-bold">{p.totalPurchases} lượt</span>
                    </div>
                  )}
                </div>

                <div className="mt-5 flex flex-wrap items-center gap-2 border-t border-rule/60 pt-4">
                  <Button
                    variant="ghost"
                    className="!px-3.5 !py-1.5 text-xs font-semibold"
                    onClick={() => openEditModal(p)}
                  >
                    Sửa
                  </Button>
                  <Button
                    variant="ghost"
                    disabled={isToggling}
                    className="!px-3.5 !py-1.5 text-xs font-semibold"
                    onClick={() => setConfirmTogglePkg(p)}
                  >
                    {isToggling ? "Đang lưu..." : p.isActive ? "Ẩn gói" : "Mở bán"}
                  </Button>
                  <Button
                    variant="ghost"
                    className="!px-3.5 !py-1.5 text-xs font-semibold text-pink hover:bg-pink/10"
                    onClick={() => {
                      setDeleteError(null)
                      setDeletingPkg(p)
                    }}
                  >
                    Xóa
                  </Button>
                </div>
              </Card>
            )
          })}
        </div>
      )}

      {/* Create / Edit Modal */}
      {formState && (
        <Modal
          title={formState.id ? `Chỉnh sửa gói #${formState.id}` : "Tạo gói đăng tin mới"}
          onClose={() => !submitting && setFormState(null)}
        >
          {actionError && (
            <div className="mb-4 rounded-xl border border-pink/30 bg-pink/10 p-3 text-xs text-[#b4235a]">
              {actionError}
            </div>
          )}

          <form onSubmit={handleSavePackage} noValidate className="grid gap-4 sm:grid-cols-2">
            <div className="sm:col-span-2">
              <Field
                label="Tên gói *"
                placeholder="VD: Gói Tăng tốc, Gói Chuỗi cửa hàng..."
                value={formState.name}
                onChange={(e) =>
                  setFormState({ ...formState, name: e.target.value })
                }
                error={formErrors.name}
              />
            </div>

            <div className="sm:col-span-2">
              <Field
                label="Giá gói (VNĐ) *"
                type="number"
                min="0"
                step="1000"
                value={String(formState.price)}
                onChange={(e) =>
                  setFormState({
                    ...formState,
                    price: Math.max(0, Number(e.target.value) || 0),
                  })
                }
                error={formErrors.price}
              />
            </div>

            <div>
              <Field
                label="Số tin thường"
                type="number"
                min="0"
                value={String(formState.normalPostLimit)}
                onChange={(e) =>
                  setFormState({
                    ...formState,
                    normalPostLimit: Math.max(0, parseInt(e.target.value, 10) || 0),
                  })
                }
                error={formErrors.normalPostLimit}
              />
            </div>

            <div>
              <Field
                label="Số tin khẩn"
                type="number"
                min="0"
                value={String(formState.urgentPostLimit)}
                onChange={(e) =>
                  setFormState({
                    ...formState,
                    urgentPostLimit: Math.max(0, parseInt(e.target.value, 10) || 0),
                  })
                }
                error={formErrors.urgentPostLimit}
              />
            </div>

            <div className="sm:col-span-2">
              <TextareaField
                label="Mô tả gói (Description)"
                rows={3}
                placeholder="Mô tả ngắn gọn quyền lợi hoặc đối tượng phù hợp của gói đăng tin..."
                value={formState.description}
                onChange={(e) =>
                  setFormState({ ...formState, description: e.target.value })
                }
                error={formErrors.description}
              />
            </div>

            <div className="sm:col-span-2">
              <label className="flex cursor-pointer items-center gap-2.5 text-sm font-medium text-navy">
                <input
                  type="checkbox"
                  checked={formState.isActive}
                  onChange={(e) =>
                    setFormState({ ...formState, isActive: e.target.checked })
                  }
                  className="size-4 rounded border-rule text-brand accent-brand focus:ring-brand"
                />
                <span>Mở bán ngay (cho phép Nhà tuyển dụng nhìn thấy và mua)</span>
              </label>
            </div>

            <div className="mt-4 flex justify-end gap-3 sm:col-span-2">
              <Button
                type="button"
                variant="ghost"
                disabled={submitting}
                onClick={() => setFormState(null)}
              >
                Hủy
              </Button>
              <Button type="submit" disabled={submitting}>
                {submitting ? "Đang lưu..." : formState.id ? "Cập nhật" : "Tạo gói"}
              </Button>
            </div>
          </form>
        </Modal>
      )}

      {/* Delete Confirmation Modal */}
      {deletingPkg && (
        <Modal
          title={`Xác nhận xóa gói "${deletingPkg.name}"`}
          onClose={() => !isDeleting && setDeletingPkg(null)}
        >
          {deleteError ? (
            <div className="space-y-3">
              <div className="rounded-xl border border-pink/30 bg-pink/10 p-3 text-sm text-[#b4235a]">
                <p className="font-semibold">Không thể xóa gói:</p>
                <p className="mt-1">{deleteError}</p>
              </div>
              <p className="text-xs text-ink-soft">
                Nếu gói đã có nhà tuyển dụng từng giao dịch hoặc đặt mua, chính sách bảo đảm tính toàn vẹn dữ liệu kế toán không cho phép xóa vĩnh viễn. Bạn có thể chọn <b>Ẩn gói</b> để ngừng bán gói này mà không làm ảnh hưởng tới lịch sử giao dịch.
              </p>
              <div className="mt-5 flex justify-end gap-3">
                <Button
                  variant="ghost"
                  disabled={isDeleting}
                  onClick={() => setDeletingPkg(null)}
                >
                  Đóng
                </Button>
                <Button
                  disabled={isDeleting}
                  onClick={handleHideInsteadOfDelete}
                >
                  {isDeleting ? "Đang xử lý..." : "Ẩn gói này thay vì xóa"}
                </Button>
              </div>
            </div>
          ) : (
            <div>
              <p className="text-sm text-ink-soft">
                Bạn có chắc chắn muốn xóa vĩnh viễn gói{" "}
                <b className="text-navy">{deletingPkg.name}</b>?
              </p>
              <p className="mt-2 text-xs text-ink-soft">
                Lưu ý: Chỉ những gói chưa phát sinh bất kỳ lượt mua nào mới có thể xóa vĩnh viễn. Thao tác này không thể hoàn tác.
              </p>
              <div className="mt-6 flex justify-end gap-3">
                <Button
                  variant="ghost"
                  disabled={isDeleting}
                  onClick={() => setDeletingPkg(null)}
                >
                  Hủy
                </Button>
                <Button
                  className="!bg-pink hover:!bg-pink/90"
                  disabled={isDeleting}
                  onClick={handleDeletePackage}
                >
                  {isDeleting ? "Đang xóa..." : "Xóa vĩnh viễn"}
                </Button>
              </div>
            </div>
          )}
        </Modal>
      )}

      {/* Confirm Toggle Visibility Modal */}
      {confirmTogglePkg && (
        <ConfirmModal
          title={
            confirmTogglePkg.isActive
              ? `Xác nhận ẩn gói "${confirmTogglePkg.name}"`
              : `Xác nhận mở bán gói "${confirmTogglePkg.name}"`
          }
          subtitle={`Mã gói #${confirmTogglePkg.id}`}
          description={
            confirmTogglePkg.isActive
              ? "Gói đăng tin sẽ tạm ngừng hiển thị trên trang mua gói của Nhà tuyển dụng (không ảnh hưởng lịch sử giao dịch cũ)."
              : "Gói đăng tin sẽ được mở bán và hiển thị cho Nhà tuyển dụng lựa chọn mua ngay."
          }
          confirm={confirmTogglePkg.isActive ? "Ẩn gói" : "Mở bán gói"}
          tone={confirmTogglePkg.isActive ? "warning" : "success"}
          loading={togglingIds.has(confirmTogglePkg.id)}
          onClose={() => setConfirmTogglePkg(null)}
          onConfirm={async () => {
            await handleToggleVisibility(confirmTogglePkg)
            setConfirmTogglePkg(null)
          }}
        />
      )}
    </ManagerShell>
  )
}
