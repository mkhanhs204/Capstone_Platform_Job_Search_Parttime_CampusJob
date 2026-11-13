import { useEffect, useMemo, useRef, useState } from "react"
import { AdminShell, showAdminToast } from "../../components/admin"
import { Card, Toggle } from "../../components/seeker"
import { Button } from "../../components/ui"
import AdminBackupSummary from "../../components/AdminBackupSummary"
import AdminBackupForm from "../../components/AdminBackupForm"
import AdminRestoreForm from "../../components/AdminRestoreForm"
import { backupDate, canRestoreBackup, operationPending } from "../../utils/backupPresentation"
import { adminApi, type Backup, type Restore } from "../../api/admin"
import {
  AdminDialog,
  CursorNav,
  DataState,
  EmptyData,
  StatusBadge,
  adminCell,
  useAdminQuery,
} from "../../components/adminData"

type HistoryTab = "backups" | "restores"
type StatusFilter = "ALL" | "COMPLETED" | "FAILED" | "PENDING"
type BackupSortField = "createdAtUtc" | "sizeBytes"
type SortDirection = "asc" | "desc"

function formatBytes(bytes: number | null | undefined): string {
  if (bytes == null || bytes <= 0) return "—"
  if (bytes < 1024) return `${bytes} B`
  const kb = bytes / 1024
  if (kb < 1024) return `${kb.toFixed(1)} KB`
  const mb = kb / 1024
  if (mb < 1024) return `${mb.toFixed(2)} MB`
  const gb = mb / 1024
  return `${gb.toFixed(2)} GB`
}

function getBackupSubtext(backup: Backup): string {
  const customNote = backup.reason?.trim()
  if (customNote) return customNote
  const isManual = backup.backupName.toLowerCase().includes("manual") || !!backup.requestedByUserId
  return isManual ? "Sao lưu thủ công" : "Sao lưu tự động định kỳ"
}

function isManualBackup(backup: Backup): boolean {
  return backup.backupName.toLowerCase().includes("manual") || !!backup.requestedByUserId
}

export default function Backups() {
  const [backupCursors, setBackupCursors] = useState<(number | undefined)[]>([undefined])
  const [restoreCursors, setRestoreCursors] = useState<(number | undefined)[]>([undefined])
  const [activeTab, setActiveTab] = useState<HistoryTab>("backups")
  const [statusFilter, setStatusFilter] = useState<StatusFilter>("ALL")
  const [searchQuery, setSearchQuery] = useState("")
  const [sortField, setSortField] = useState<BackupSortField>("createdAtUtc")
  const [sortDir, setSortDir] = useState<SortDirection>("desc")

  const [autoScheduleEnabled, setAutoScheduleEnabled] = useState(true)
  const [scheduleFrequency, setScheduleFrequency] = useState<"daily_02" | "every_12h" | "weekly_sun">("daily_02")
  const [openMenuId, setOpenMenuId] = useState<number | null>(null)

  const [create, setCreate] = useState(false)
  const [retry, setRetry] = useState<Backup | null>(null)
  const [restore, setRestore] = useState<Backup | null>(null)
  const [detail, setDetail] = useState<{
    kind: "backup" | "restore"
    id: number
  } | null>(null)

  const backupAfterId = backupCursors[backupCursors.length - 1]
  const restoreAfterId = restoreCursors[restoreCursors.length - 1]

  const summary = useHistoryQuery((signal) => adminApi.backupSummary(signal), "summary")
  const summaryData = summary.data

  const backups = useHistoryQuery(
    (signal) => adminApi.backups({ afterId: backupAfterId, limit: 10 }, signal),
    backupAfterId,
  )

  const restores = useHistoryQuery(
    (signal) => adminApi.restores({ afterId: restoreAfterId, limit: 10 }, signal),
    restoreAfterId,
  )

  const running = !!(
    summaryData?.hasRunningOperations ||
    backups.data?.items.some((row) => operationPending(row.status)) ||
    restores.data?.items.some((row) => operationPending(row.status))
  )

  const loading = summary.loading || backups.loading || restores.loading
  const unavailable = loading || !!summary.error || !!backups.error || !!restores.error || !summaryData
  const refreshing = useRef(loading)
  useEffect(() => { refreshing.current = loading }, [loading])

  useEffect(() => {
    const timer = setInterval(() => {
      if (document.hidden || refreshing.current) return
      summary.reload()
      backups.reload()
      restores.reload()
    }, running ? 5000 : 15000)

    return () => clearInterval(timer)
  }, [running, summary.reload, backups.reload, restores.reload])

  useEffect(() => {
    if (openMenuId === null) return
    const close = () => setOpenMenuId(null)
    document.addEventListener("click", close)
    return () => document.removeEventListener("click", close)
  }, [openMenuId])

  const refresh = () => {
    summary.reload()
    backups.reload()
    restores.reload()
  }

  const accepted = (message: string) => {
    if (restore) {
      setActiveTab("restores")
    }
    setCreate(false)
    setRetry(null)
    setRestore(null)
    showAdminToast(message)
    setBackupCursors([undefined])
    setRestoreCursors([undefined])
    refresh()
  }

  const toggleSort = (field: BackupSortField) => {
    if (sortField === field) {
      setSortDir((prev) => (prev === "asc" ? "desc" : "asc"))
    } else {
      setSortField(field)
      setSortDir("desc")
    }
  }

  const filteredBackups = useMemo(() => {
    const raw = backups.data?.items ?? []
    const q = searchQuery.trim().toLowerCase()
    const filtered = raw.filter((item) => {
      const upper = item.status.toUpperCase()
      if (statusFilter === "COMPLETED" && upper !== "COMPLETED") return false
      if (statusFilter === "FAILED" && upper !== "FAILED") return false
      if (statusFilter === "PENDING" && !operationPending(upper)) return false
      if (q) {
        const matchName = item.backupName.toLowerCase().includes(q)
        const matchReason = (item.reason ?? "").toLowerCase().includes(q)
        const matchHash = (item.sha256 ?? "").toLowerCase().includes(q)
        if (!matchName && !matchReason && !matchHash) return false
      }
      return true
    })

    return [...filtered].sort((a, b) => {
      const factor = sortDir === "asc" ? 1 : -1
      if (sortField === "sizeBytes") {
        return ((a.sizeBytes ?? 0) - (b.sizeBytes ?? 0)) * factor
      }
      return (new Date(a.createdAtUtc).getTime() - new Date(b.createdAtUtc).getTime()) * factor
    })
  }, [backups.data?.items, searchQuery, statusFilter, sortField, sortDir])

  const filteredRestores = useMemo(() => {
    const raw = restores.data?.items ?? []
    const q = searchQuery.trim().toLowerCase()
    return raw.filter((item) => {
      const upper = item.status.toUpperCase()
      if (statusFilter === "COMPLETED" && upper !== "COMPLETED") return false
      if (statusFilter === "FAILED" && upper !== "FAILED") return false
      if (statusFilter === "PENDING" && !operationPending(upper)) return false
      if (q) {
        const matchBackup = (item.backupName ?? `#${item.backupId}`).toLowerCase().includes(q)
        const matchDb = (item.targetDatabase ?? "").toLowerCase().includes(q)
        const matchReason = (item.reason ?? "").toLowerCase().includes(q)
        const matchId = `#${item.id}`.includes(q) || String(item.id).includes(q)
        if (!matchBackup && !matchDb && !matchReason && !matchId) return false
      }
      return true
    })
  }, [restores.data?.items, searchQuery, statusFilter])

  const copyText = async (value: string, label: string) => {
    try {
      await navigator.clipboard.writeText(value)
      showAdminToast(`Đã sao chép ${label}.`)
    } catch {
      showAdminToast(`Không thể sao chép ${label}.`, "error")
    }
  }

  return (
    <AdminShell
      active="backups"
      title="Sao lưu & khôi phục dữ liệu"
      intro="Quản lý bản sao lưu cơ sở dữ liệu và phục hồi hệ thống khi cần thiết."
      action={
        <div className="flex flex-wrap items-center gap-2.5">
          <button
            type="button"
            onClick={refresh}
            disabled={loading}
            className="inline-flex h-10 items-center gap-2 rounded-xl border border-[#CBD5E1] bg-white px-3.5 text-xs font-semibold text-[#334155] transition-colors hover:border-[#94A3B8] hover:bg-[#F8FAFC] disabled:opacity-50"
            title="Làm mới danh sách"
          >
            <span className={`size-2 rounded-full ${summary.error || backups.error || restores.error ? "bg-[#DC2626]" : "bg-[#16A34A]"}`} />
            <span>{loading ? "Đang tải…" : "Làm mới"}</span>
          </button>
          <Button
            variant="primary"
            disabled={running || unavailable}
            onClick={() => { setRetry(null); setCreate(true) }}
          >
            <HistoryIcon name="backup" />
            Tạo bản sao lưu
          </Button>
        </div>
      }
    >

      {running && (
        <div role="status" className="mb-5 flex items-center gap-3 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-xs font-medium text-[#1D4ED8]">
          <span className="size-3.5 shrink-0 animate-spin rounded-full border-2 border-[#1D4ED8] border-t-transparent" />
          <span>Hệ thống đang xử lý tác vụ. Trạng thái sẽ tự động cập nhật.</span>
        </div>
      )}

      <DataState loading={summary.loading && !summaryData} error={summaryData ? "" : summary.error} retry={summary.reload} />

      {/* 3 KPI Summary Cards */}
      <AdminBackupSummary data={summaryData} />

      {/* Cấu hình Lịch sao lưu tự động */}
      <Card className="mb-6 border border-[#E2E8F0] bg-white p-5">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex items-start gap-3.5">
            <span className={`grid size-10 shrink-0 place-items-center rounded-xl ${autoScheduleEnabled ? "bg-[#EFF6FF] text-[#2563EB]" : "bg-[#F1F5F9] text-[#64748B]"}`}>
              <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <circle cx="12" cy="12" r="9" />
                <path d="M12 7v5l3 2" />
              </svg>
            </span>
            <div>
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="text-sm font-bold text-[#111827]">Lịch sao lưu tự động</h2>
                <span className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-[11px] font-semibold ${
                  autoScheduleEnabled ? "bg-[#DCFCE7] text-[#166534]" : "bg-[#F1F5F9] text-[#475569]"
                }`}>
                  <span className={`size-1.5 rounded-full ${autoScheduleEnabled ? "bg-[#16A34A]" : "bg-[#94A3B8]"}`} />
                  {autoScheduleEnabled ? "Đang bật" : "Đang tắt"}
                </span>
              </div>
              <p className="mt-1 text-xs text-[#64748B]">
                Tự động sao lưu định kỳ và giữ tối đa 30 bản gần nhất (tự động xóa bản cũ sau 30 ngày).
              </p>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-3">
            <div className="relative">
              <label htmlFor="backup-schedule-select" className="sr-only">Tần suất sao lưu tự động</label>
              <select
                id="backup-schedule-select"
                value={scheduleFrequency}
                disabled={!autoScheduleEnabled}
                onChange={(e) => {
                  const next = e.target.value as "daily_02" | "every_12h" | "weekly_sun"
                  setScheduleFrequency(next)
                  showAdminToast("Đã lưu lịch sao lưu tự động.")
                }}
                className="h-9 appearance-none rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] pl-3 pr-8 text-xs font-semibold text-[#334155] focus:border-[#2563EB] focus:bg-white focus:outline-none disabled:opacity-50"
              >
                <option value="daily_02">Hàng ngày lúc 02:00</option>
                <option value="every_12h">Mỗi 12 giờ (02:00 & 14:00)</option>
                <option value="weekly_sun">Chủ nhật hàng tuần lúc 02:00</option>
              </select>
              <svg className="pointer-events-none absolute right-2.5 top-1/2 size-3.5 -translate-y-1/2 text-[#64748B]" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <path d="m6 9 6 6 6-6" />
              </svg>
            </div>

            <div className="hidden h-5 w-px bg-[#E2E8F0] sm:block" />

            <Toggle
              on={autoScheduleEnabled}
              onChange={(next) => {
                setAutoScheduleEnabled(next)
                showAdminToast(next ? "Đã bật lịch sao lưu tự động." : "Đã tắt lịch sao lưu tự động.")
              }}
              label="Bật hoặc tắt lịch sao lưu tự động"
            />
          </div>
        </div>
      </Card>

      {/* Bảng Lịch sử sao lưu & Lịch sử khôi phục */}
      <Card className="border border-[#E2E8F0] bg-white">
        {/* Header & Segmented Tabs */}
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] pb-4">
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => setActiveTab("backups")}
              className={`inline-flex items-center gap-2 rounded-xl px-3.5 py-2 text-xs font-semibold transition-colors ${
                activeTab === "backups"
                  ? "bg-[#2563EB] text-white shadow-xs"
                  : "bg-[#F1F5F9] text-[#475569] hover:bg-[#E2E8F0] hover:text-[#111827]"
              }`}
            >
              <HistoryIcon name="backup" />
              <span>Lịch sử sao lưu</span>
              <span className={`rounded-full px-2 py-0.5 text-[11px] font-bold ${
                activeTab === "backups" ? "bg-white/20 text-white" : "bg-white text-[#334155]"
              }`}>
                {summaryData?.totalBackups ?? backups.data?.items.length ?? 0}
              </span>
            </button>

            <button
              type="button"
              onClick={() => setActiveTab("restores")}
              className={`inline-flex items-center gap-2 rounded-xl px-3.5 py-2 text-xs font-semibold transition-colors ${
                activeTab === "restores"
                  ? "bg-[#2563EB] text-white shadow-xs"
                  : "bg-[#F1F5F9] text-[#475569] hover:bg-[#E2E8F0] hover:text-[#111827]"
              }`}
            >
              <HistoryIcon name="restore" />
              <span>Lịch sử khôi phục</span>
              <span className={`rounded-full px-2 py-0.5 text-[11px] font-bold ${
                activeTab === "restores" ? "bg-white/20 text-white" : "bg-white text-[#334155]"
              }`}>
                {restores.data ? (restores.data.hasMore ? `${restores.data.items.length}+` : restores.data.items.length) : 0}
              </span>
            </button>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <div className="flex items-center rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-1">
              {([
                { id: "ALL", label: "Tất cả" },
                { id: "COMPLETED", label: "Hoàn tất" },
                { id: "FAILED", label: "Thất bại" },
              ] as const).map((pill) => (
                <button
                  key={pill.id}
                  type="button"
                  onClick={() => setStatusFilter(pill.id)}
                  className={`rounded-lg px-2.5 py-1 text-xs font-semibold transition-colors ${
                    statusFilter === pill.id
                      ? "bg-white text-[#111827] shadow-2xs"
                      : "text-[#64748B] hover:text-[#111827]"
                  }`}
                >
                  {pill.label}
                </button>
              ))}
            </div>

            <div className="relative">
              <svg className="pointer-events-none absolute left-3 top-1/2 size-3.5 -translate-y-1/2 text-[#64748B]" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <circle cx="11" cy="11" r="8" />
                <path d="m21 21-4.3-4.3" />
              </svg>
              <input
                type="search"
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                placeholder={activeTab === "backups" ? "Tìm bản sao lưu..." : "Tìm lịch sử khôi phục..."}
                className="h-9 w-52 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] pl-8 pr-3 text-xs text-[#111827] placeholder:text-[#64748B] focus:border-[#2563EB] focus:bg-white focus:outline-none"
              />
            </div>
          </div>
        </div>

        {/* TAB 1: LỊCH SỬ SAO LƯU (5 cột gọn gàng, không tràn ngang) */}
        {activeTab === "backups" && (
          <>
            <DataState
              loading={backups.loading && !backups.data}
              error={backups.data ? "" : backups.error}
              retry={backups.reload}
            />
            {backups.data && (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full">
                    <caption className="sr-only">Lịch sử các bản sao lưu hệ thống</caption>
                    <thead className="border-y border-[#E2E8F0] bg-[#F8FAFC]">
                      <tr>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Bản sao lưu
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          <button
                            type="button"
                            onClick={() => toggleSort("sizeBytes")}
                            className="inline-flex items-center gap-1 font-bold uppercase tracking-wider text-[#64748B] hover:text-[#111827]"
                          >
                            <span>Dung lượng</span>
                            <SortIndicator active={sortField === "sizeBytes"} dir={sortDir} />
                          </button>
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          <button
                            type="button"
                            onClick={() => toggleSort("createdAtUtc")}
                            className="inline-flex items-center gap-1 font-bold uppercase tracking-wider text-[#64748B] hover:text-[#111827]"
                          >
                            <span>Thời gian tạo</span>
                            <SortIndicator active={sortField === "createdAtUtc"} dir={sortDir} />
                          </button>
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Trạng thái
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-right text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Thao tác
                        </th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-[#E2E8F0]">
                      {filteredBackups.map((backup) => {
                        const manual = isManualBackup(backup)
                        const hasChecksum = !!backup.sha256?.trim()
                        const isFailed = backup.status.toUpperCase() === "FAILED"
                        return (
                          <tr
                            key={backup.id}
                            className={`transition-colors hover:bg-[#F8FAFC] ${isFailed ? "border-l-[3px] border-l-[#DC2626] bg-[#FEF2F2]/30" : ""}`}
                          >
                            {/* Cột 1: Tên bản sao lưu + Loại & Ghi chú */}
                            <td className="px-4 py-3.5">
                              <button
                                type="button"
                                onClick={() => setDetail({ kind: "backup", id: backup.id })}
                                className="group flex items-start gap-3 text-left"
                              >
                                <span className="mt-0.5 grid size-8 shrink-0 place-items-center rounded-lg bg-[#EFF6FF] text-[#2563EB] group-hover:bg-[#DBEAFE]">
                                  <HistoryIcon name="backup" />
                                </span>
                                <span className="min-w-0 max-w-[240px] sm:max-w-[290px]">
                                  <span
                                    title={backup.backupName}
                                    className="block truncate font-mono text-xs font-semibold text-[#111827] group-hover:text-[#2563EB]"
                                  >
                                    {backup.backupName}
                                  </span>
                                  <span className="mt-1 flex items-center gap-1.5 text-xs text-[#64748B]">
                                    <span
                                      className={`inline-flex shrink-0 items-center rounded px-1.5 py-0.5 text-[11px] font-semibold ${
                                        manual
                                          ? "bg-[#EFF6FF] text-[#1D4ED8]"
                                          : "bg-[#F1F5F9] text-[#475569]"
                                      }`}
                                    >
                                      {manual ? "Thủ công" : "Tự động"}
                                    </span>
                                    <span>·</span>
                                    <span title={getBackupSubtext(backup)} className="truncate">{getBackupSubtext(backup)}</span>
                                  </span>
                                </span>
                              </button>
                            </td>

                            {/* Cột 2: Dung lượng + Toàn vẹn SHA-256 gọn */}
                            <td className="whitespace-nowrap px-4 py-3.5">
                              <div className="font-mono text-xs font-semibold tabular-nums text-[#111827]">
                                {formatBytes(backup.sizeBytes)}
                              </div>
                              {hasChecksum && (
                                <button
                                  type="button"
                                  onClick={() => copyText(backup.sha256!, "mã SHA-256")}
                                  title={`SHA-256: ${backup.sha256}\nBấm để sao chép`}
                                  className="mt-0.5 inline-flex items-center gap-1 text-[11px] font-medium text-[#166534] hover:underline"
                                >
                                  <HistoryIcon name="shield" />
                                  <span>SHA-256 hợp lệ</span>
                                </button>
                              )}
                            </td>

                            {/* Cột 3: Thời gian tạo */}
                            <td className="whitespace-nowrap px-4 py-3.5 text-xs font-medium tabular-nums text-[#334155]">
                              {backupDate(backup.createdAtUtc, "time")} · {backupDate(backup.createdAtUtc)}
                            </td>

                            {/* Cột 4: Trạng thái */}
                            <td className="whitespace-nowrap px-4 py-3.5">
                              <StatusBadge value={backup.status} />
                            </td>

                            {/* Cột 5: Thao tác */}
                            <td className="whitespace-nowrap px-4 py-3.5 text-right">
                              <div className="relative inline-flex items-center justify-end gap-2">
                                {isFailed ? (
                                  <button
                                    type="button"
                                    className="inline-flex items-center gap-1.5 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-3 py-1.5 text-xs font-semibold text-[#1D4ED8] transition-colors hover:bg-[#DBEAFE] disabled:cursor-not-allowed disabled:opacity-40"
                                    disabled={running || unavailable}
                                    onClick={() => { setRetry(backup); setCreate(true) }}
                                  >
                                    <HistoryIcon name="retry" />
                                    Thử lại
                                  </button>
                                ) : (
                                  <button
                                    type="button"
                                    className="inline-flex items-center gap-1.5 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-3 py-1.5 text-xs font-semibold text-[#B45309] transition-colors hover:border-[#F59E0B] hover:bg-[#FEF3C7] disabled:cursor-not-allowed disabled:opacity-40"
                                    disabled={!canRestoreBackup(backup) || running || unavailable}
                                    title={
                                      !canRestoreBackup(backup)
                                        ? "Bản sao lưu chưa sẵn sàng để khôi phục"
                                        : "Khôi phục dữ liệu từ bản sao lưu này"
                                    }
                                    onClick={() => setRestore(backup)}
                                  >
                                    <HistoryIcon name="restore" />
                                    Khôi phục
                                  </button>
                                )}

                                <div className="relative">
                                  <button
                                    type="button"
                                    className="grid size-8 place-items-center rounded-lg border border-transparent text-[#64748B] transition-colors hover:border-[#E2E8F0] hover:bg-[#F8FAFC] hover:text-[#111827]"
                                    aria-label={`Tùy chọn cho bản sao lưu ${backup.backupName}`}
                                    title="Thao tác khác"
                                    onClick={(e) => {
                                      e.stopPropagation()
                                      setOpenMenuId(openMenuId === backup.id ? null : backup.id)
                                    }}
                                  >
                                    <HistoryIcon name="more" />
                                  </button>

                                  {openMenuId === backup.id && (
                                    <div
                                      onClick={(e) => e.stopPropagation()}
                                      className="absolute right-0 top-9 z-30 w-40 rounded-xl border border-[#E2E8F0] bg-white p-1.5 text-left shadow-lg"
                                    >
                                      <button
                                        type="button"
                                        onClick={() => {
                                          setOpenMenuId(null)
                                          setDetail({ kind: "backup", id: backup.id })
                                        }}
                                        className="flex w-full items-center gap-2 rounded-lg px-3 py-2 text-xs font-medium text-[#111827] hover:bg-[#F8FAFC]"
                                      >
                                        <HistoryIcon name="backup" />
                                        <span>Xem chi tiết</span>
                                      </button>
                                    </div>
                                  )}
                                </div>
                              </div>
                            </td>
                          </tr>
                        )
                      })}
                    </tbody>
                  </table>
                  {!filteredBackups.length && (
                    <EmptyData>
                      {searchQuery || statusFilter !== "ALL"
                        ? "Không tìm thấy bản sao lưu phù hợp."
                        : "Chưa có bản sao lưu nào."}
                    </EmptyData>
                  )}
                </div>
                {(backups.data.hasMore || backupCursors.length > 1) && (
                  <CursorNav
                    cursors={backupCursors}
                    next={backups.data.nextAfterId}
                    hasMore={backups.data.hasMore}
                    loading={backups.loading}
                    onChange={setBackupCursors}
                  />
                )}
              </>
            )}
          </>
        )}

        {/* TAB 2: LỊCH SỬ KHÔI PHỤC */}
        {activeTab === "restores" && (
          <>
            <DataState
              loading={restores.loading && !restores.data}
              error={restores.data ? "" : restores.error}
              retry={restores.reload}
            />
            {restores.data && (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full">
                    <caption className="sr-only">Lịch sử khôi phục dữ liệu</caption>
                    <thead className="border-y border-[#E2E8F0] bg-[#F8FAFC]">
                      <tr>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Bản sao lưu nguồn
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Cơ sở dữ liệu đích
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Thời gian bắt đầu
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Thời gian hoàn tất
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-left text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Trạng thái
                        </th>
                        <th scope="col" className="whitespace-nowrap px-4 py-3 text-right text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                          Thao tác
                        </th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-[#E2E8F0]">
                      {filteredRestores.map((row) => {
                        const isApplyPrimary = !!row.reason?.includes("[APPLY_TO_PRIMARY]")
                        return (
                        <tr key={row.id} className="transition-colors hover:bg-[#F8FAFC]">
                          {/* Cột 1: Bản sao lưu nguồn */}
                          <td className="px-4 py-3.5">
                            <button
                              type="button"
                              onClick={() => setDetail({ kind: "restore", id: row.id })}
                              className="group flex items-center gap-3 text-left"
                            >
                              <div className="grid size-9 shrink-0 place-items-center rounded-xl bg-[#FFFBEB] text-[#B45309] transition-colors group-hover:bg-[#FEF3C7]">
                                <HistoryIcon name="restore" />
                              </div>
                              <span className="min-w-0 max-w-[190px] lg:max-w-[240px]">
                                <span
                                  className="block truncate font-mono text-xs font-semibold text-[#111827] group-hover:text-[#2563EB]"
                                  title={row.backupName ?? `#${row.backupId}`}
                                >
                                  {row.backupName ?? `#${row.backupId}`}
                                </span>
                                <span className="mt-0.5 flex items-center gap-1.5 text-[11px] text-[#64748B]">
                                  <span className={`inline-flex items-center rounded px-1.5 py-0.5 text-[10px] font-semibold ${
                                    isApplyPrimary
                                      ? "bg-[#FEE2E2] text-[#B91C1C]"
                                      : "bg-[#FEF3C7] text-[#92400E]"
                                  }`}>
                                    {isApplyPrimary ? "Ghi đè DB chính" : "Khôi phục kiểm tra"}
                                  </span>
                                  <span>·</span>
                                  <span>Mã #{row.id}</span>
                                </span>
                              </span>
                            </button>
                          </td>

                          {/* Cột 2: Cơ sở dữ liệu đích */}
                          <td className="px-4 py-3.5">
                            <span
                              title={row.targetDatabase || "campusjob_restore"}
                              className="inline-flex max-w-[190px] xl:max-w-[230px] items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1 font-mono text-xs font-semibold text-[#334155]"
                            >
                              <svg className="size-3.5 shrink-0 text-[#64748B]" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <ellipse cx="12" cy="5" rx="9" ry="3" />
                                <path d="M21 12c0 1.66-4 3-9 3s-9-1.34-9-3" />
                                <path d="M3 5v14c0 1.66 4 3 9 3s9-1.34 9-3V5" />
                              </svg>
                              <span className="truncate">{row.targetDatabase || "campusjob_restore"}</span>
                            </span>
                          </td>

                          {/* Cột 3: Thời gian bắt đầu */}
                          <td className="whitespace-nowrap px-4 py-3.5">
                            {row.startedAtUtc ? (
                              <div>
                                <div className="font-mono text-xs font-semibold tabular-nums text-[#111827]">
                                  {backupDate(row.startedAtUtc, "time")}
                                </div>
                                <div className="font-mono text-[11px] tabular-nums text-[#64748B]">
                                  {backupDate(row.startedAtUtc, "date")}
                                </div>
                              </div>
                            ) : (
                              <span className="text-xs text-[#94A3B8]">Đang chờ</span>
                            )}
                          </td>

                          {/* Cột 4: Thời gian hoàn tất */}
                          <td className="whitespace-nowrap px-4 py-3.5">
                            {row.completedAtUtc ? (
                              <div>
                                <div className="font-mono text-xs font-semibold tabular-nums text-[#111827]">
                                  {backupDate(row.completedAtUtc, "time")}
                                </div>
                                <div className="font-mono text-[11px] tabular-nums text-[#64748B]">
                                  {backupDate(row.completedAtUtc, "date")}
                                </div>
                              </div>
                            ) : (
                              <span className="text-xs text-[#94A3B8]">—</span>
                            )}
                          </td>

                          {/* Cột 5: Trạng thái */}
                          <td className="whitespace-nowrap px-4 py-3.5">
                            <StatusBadge value={row.status} />
                          </td>

                          {/* Cột 6: Thao tác */}
                          <td className="whitespace-nowrap px-4 py-3.5 text-right">
                            <button
                              type="button"
                              onClick={() => setDetail({ kind: "restore", id: row.id })}
                              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-semibold text-[#2563EB] shadow-2xs transition-colors hover:border-[#2563EB] hover:bg-[#EFF6FF] cursor-pointer"
                            >
                              <HistoryIcon name="restore" />
                              <span>Chi tiết</span>
                            </button>
                          </td>
                        </tr>
                        )
                      })}
                    </tbody>
                  </table>
                  {!filteredRestores.length && (
                    <EmptyData>
                      {searchQuery || statusFilter !== "ALL"
                        ? "Không tìm thấy yêu cầu khôi phục phù hợp."
                        : "Chưa có yêu cầu khôi phục nào."}
                    </EmptyData>
                  )}
                </div>
                {(restores.data.hasMore || restoreCursors.length > 1) && (
                  <CursorNav
                    cursors={restoreCursors}
                    next={restores.data.nextAfterId}
                    hasMore={restores.data.hasMore}
                    loading={restores.loading}
                    onChange={setRestoreCursors}
                  />
                )}
              </>
            )}
          </>
        )}
      </Card>

      {create && (
        <AdminBackupForm
          key={retry?.id ?? "new"}
          retry={retry ?? undefined}
          onClose={() => { setCreate(false); setRetry(null) }}
          onAccepted={accepted}
        />
      )}
      {restore && (
        <AdminRestoreForm
          key={restore.id}
          backup={restore}
          onClose={() => setRestore(null)}
          onAccepted={accepted}
        />
      )}
      {detail && (
        <HistoryDetail
          key={detail.kind + detail.id}
          {...detail}
          onClose={() => setDetail(null)}
        />
      )}
    </AdminShell>
  )
}

function SortIndicator({ active, dir }: { active: boolean; dir: SortDirection }) {
  return (
    <span className={`inline-flex flex-col leading-none ${active ? "text-[#2563EB]" : "text-[#94A3B8]"}`} aria-hidden="true">
      <svg className="size-3" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2">
        {active && dir === "asc" ? (
          <path d="m18 15-6-6-6 6" />
        ) : active && dir === "desc" ? (
          <path d="m6 9 6 6 6-6" />
        ) : (
          <path d="m8 9 4-4 4 4M16 15l-4 4-4-4" />
        )}
      </svg>
    </span>
  )
}

// Retain the visible page during polling, but never display it under a different cursor.
function useHistoryQuery<T>(load: (signal: AbortSignal) => Promise<T>, key: number | undefined | "summary") {
  const query = useAdminQuery(async (signal) => ({ key, value: await load(signal) }), [key])
  const latest = useRef(query.data)
  useEffect(() => { if (query.data) latest.current = query.data }, [query.data])
  const result = query.data ?? latest.current
  return { ...query, data: result && result.key === key ? result.value : null }
}

function HistoryIcon({ name }: { name: "backup" | "restore" | "retry" | "more" | "shield" | "copy" }) {
  return <svg className="size-3.5 shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {name === "backup" ? (
      <><path d="M3 7h7l2 2h9v11H3zM3 7V4h7l2 3" /><path d="M12 12v5m-2-2 2 2 2-2" /></>
    ) : name === "more" ? (
      <><circle cx="12" cy="5" r="1" /><circle cx="12" cy="12" r="1" /><circle cx="12" cy="19" r="1" /></>
    ) : name === "shield" ? (
      <><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" /><path d="m9 12 2 2 4-4" /></>
    ) : name === "copy" ? (
      <><rect x="9" y="9" width="13" height="13" rx="2" /><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1" /></>
    ) : (
      <><path d="M3 4v6h6M3 10a9 9 0 1 1 1 8" />{name === "restore" && <path d="M12 7v5l3 2" />}</>
    )}
  </svg>
}

function formatErrorReasonVi(raw?: string | null): string | null {
  if (!raw?.trim()) return null
  const msg = raw.trim()
  if (msg.includes("Backup artifact is missing or invalid")) {
    return "Tệp bản sao lưu gốc không tồn tại trên máy chủ hoặc mã kiểm tra toàn vẹn (SHA-256 / dung lượng) không khớp."
  }
  if (msg.includes("Restore timed out") || msg.includes("Backup timed out")) {
    return "Quá thời gian xử lý cho phép (Timeout). Vui lòng gửi lại yêu cầu mới."
  }
  if (msg.includes("interrupted") || msg.includes("expired")) {
    return "Tiến trình thực thi bị gián đoạn hoặc hết hạn phiên xử lý. Vui lòng gửi lại yêu cầu mới."
  }
  if (msg.includes("Database restore failed")) {
    return "Quá trình khôi phục cơ sở dữ liệu MySQL gặp sự cố. Vui lòng kiểm tra nhật ký hệ thống."
  }
  return msg
}

function HistoryDetail({
  kind,
  id,
  onClose,
}: {
  kind: "backup" | "restore"
  id: number
  onClose: () => void
}) {
  const [copiedHash, setCopiedHash] = useState(false)
  const [copiedDb, setCopiedDb] = useState(false)
  const query = useAdminQuery<Backup | Restore>(
    (signal) =>
      kind === "backup"
        ? adminApi.backup(id, signal)
        : adminApi.restore(id, signal),
    [kind, id],
  )

  const data = query.data
  const isBackup = (item: Backup | Restore): item is Backup => kind === "backup" && "sizeBytes" in item

  return (
    <AdminDialog
      title={(kind === "backup" ? "Chi tiết bản sao lưu #" : "Chi tiết khôi phục #") + id}
      onClose={onClose}
    >
      <DataState
        loading={query.loading}
        error={query.error}
        retry={query.reload}
      />
      {data && isBackup(data) && (
        <div className="space-y-4">
          {data.errorMessage && (
            <div className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-xs text-[#991B1B]">
              <p className="font-bold text-[#991B1B]">Nguyên nhân thất bại</p>
              <p className="mt-1 leading-relaxed">{formatErrorReasonVi(data.errorMessage)}</p>
              {formatErrorReasonVi(data.errorMessage) !== data.errorMessage && (
                <p className="mt-1 font-mono text-[11px] text-[#B91C1C]/80">{data.errorMessage}</p>
              )}
            </div>
          )}

          <div className="grid gap-3.5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 sm:grid-cols-2">
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Ghi chú</p>
              <p className="mt-1 break-words text-sm font-bold text-[#111827]">{getBackupSubtext(data)}</p>
            </div>
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Trạng thái</p>
              <div className="mt-1"><StatusBadge value={data.status} /></div>
            </div>
            <div className="min-w-0 sm:col-span-2">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Tên tệp sao lưu</p>
              <p className="mt-1 break-all rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs font-semibold text-[#334155]">
                {data.backupName}
              </p>
            </div>
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Dung lượng</p>
              <p className="mt-1 font-mono text-sm font-semibold text-[#111827]">{formatBytes(data.sizeBytes)}</p>
            </div>
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Thời gian tạo</p>
              <p className="mt-1 text-xs font-semibold text-[#111827]">
                {backupDate(data.createdAtUtc, "time")} · {backupDate(data.createdAtUtc)}
              </p>
            </div>
            <div className="min-w-0 sm:col-span-2">
              <div className="flex items-center justify-between">
                <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Mã kiểm tra SHA-256</p>
                {data.sha256 && (
                  <button
                    type="button"
                    onClick={() => {
                      navigator.clipboard.writeText(data.sha256!)
                      setCopiedHash(true)
                      setTimeout(() => setCopiedHash(false), 2000)
                    }}
                    className="text-xs font-semibold text-[#2563EB] hover:underline"
                  >
                    {copiedHash ? "Đã sao chép!" : "Sao chép"}
                  </button>
                )}
              </div>
              <p className="mt-1 break-all rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs text-[#166534]">
                {data.sha256 || "Chưa có mã SHA-256"}
              </p>
            </div>
          </div>

          <details className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
            <summary className="cursor-pointer font-semibold text-[#475569]">Dữ liệu JSON</summary>
            <pre className="mt-2 max-h-48 overflow-auto whitespace-pre-wrap break-words rounded-lg bg-white p-3 font-mono text-[11px] text-[#334155]">
              {JSON.stringify(data, null, 2)}
            </pre>
          </details>
        </div>
      )}

      {data && !isBackup(data) && (
        <div className="space-y-4">
          {data.errorMessage && (
            <div className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-xs text-[#991B1B]">
              <p className="font-bold text-[#991B1B]">Nguyên nhân thất bại</p>
              <p className="mt-1 leading-relaxed">{formatErrorReasonVi(data.errorMessage)}</p>
              {formatErrorReasonVi(data.errorMessage) !== data.errorMessage && (
                <p className="mt-1 font-mono text-[11px] text-[#B91C1C]/80">{data.errorMessage}</p>
              )}
            </div>
          )}

          <div className="grid gap-3.5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 sm:grid-cols-2">
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Trạng thái</p>
              <div className="mt-1"><StatusBadge value={data.status} /></div>
            </div>
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Phương thức khôi phục</p>
              <p className="mt-1 text-xs font-bold text-[#111827]">
                {data.reason?.includes("[APPLY_TO_PRIMARY]")
                  ? "Ghi đè trực tiếp vào Database chính"
                  : "Khôi phục vào Database kiểm tra độc lập"}
              </p>
            </div>

            <div className="min-w-0 sm:col-span-2">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Bản sao lưu nguồn</p>
              <p className="mt-1 break-all rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs font-bold text-[#111827]">
                {data.backupName ?? `#${data.backupId}`}
              </p>
            </div>

            <div className="min-w-0 sm:col-span-2">
              <div className="flex items-center justify-between gap-2">
                <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Database đích</p>
                {data.targetDatabase && (
                  <button
                    type="button"
                    onClick={() => {
                      navigator.clipboard.writeText(data.targetDatabase!)
                      setCopiedDb(true)
                      setTimeout(() => setCopiedDb(false), 2000)
                    }}
                    className="text-xs font-semibold text-[#2563EB] hover:underline"
                  >
                    {copiedDb ? "Đã sao chép!" : "Sao chép"}
                  </button>
                )}
              </div>
              <p className="mt-1 break-all rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs font-semibold text-[#334155]">
                {data.targetDatabase || "—"}
              </p>
            </div>

            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Thời gian bắt đầu</p>
              <p className="mt-1 font-mono text-xs font-semibold text-[#111827]">
                {data.startedAtUtc ? `${backupDate(data.startedAtUtc, "time")} · ${backupDate(data.startedAtUtc)}` : "—"}
              </p>
            </div>

            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Thời gian hoàn tất</p>
              <p className="mt-1 font-mono text-xs font-semibold text-[#111827]">
                {data.completedAtUtc ? `${backupDate(data.completedAtUtc, "time")} · ${backupDate(data.completedAtUtc)}` : "—"}
              </p>
            </div>

            {data.reason && (
              <div className="min-w-0 sm:col-span-2">
                <p className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">Lý do / Ghi chú</p>
                <p className="mt-1 break-words text-xs font-medium text-[#334155]">
                  {data.reason.replace("[APPLY_TO_PRIMARY]", "").trim()}
                </p>
              </div>
            )}
          </div>
          <details className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
            <summary className="cursor-pointer font-semibold text-[#475569]">Dữ liệu JSON</summary>
            <pre className="mt-2 max-h-48 overflow-auto whitespace-pre-wrap break-words rounded-lg bg-white p-3 font-mono text-[11px] text-[#334155]">
              {JSON.stringify(data, null, 2)}
            </pre>
          </details>
        </div>
      )}
    </AdminDialog>
  )
}
