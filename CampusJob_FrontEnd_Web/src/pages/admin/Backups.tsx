import { useEffect, useRef, useState } from "react"

import { AdminShell } from "../../components/admin"

import { Card } from "../../components/seeker"

import { Button } from "../../components/ui"
import AdminBackupSummary from "../../components/AdminBackupSummary"
import AdminBackupForm from "../../components/AdminBackupForm"
import AdminRestoreForm from "../../components/AdminRestoreForm"
import { canRestoreBackup, operationPending } from "./backupPresentation"

import { adminApi, type Backup, type Restore } from "../../api/admin"

import {
  AdminDialog,
  CursorNav,
  DataState,
  EmptyData,
  StatusBadge,
  adminCell,
  dateTime,
  useAdminQuery,
} from "../../components/adminData"

export default function Backups() {
  const [backupCursors, setBackupCursors] = useState<(number | undefined)[]>([
    undefined,
  ])

  const [restoreCursors, setRestoreCursors] = useState<(number | undefined)[]>([
    undefined,
  ])

  const [create, setCreate] = useState(false)
  const [retry, setRetry] = useState<Backup | null>(null)

  const [restore, setRestore] = useState<Backup | null>(null)

  const [detail, setDetail] = useState<{
    kind: "backup" | "restore"
    id: number
  } | null>(null)

  const [notice, setNotice] = useState("")

  const backupAfterId = backupCursors[backupCursors.length - 1]

  const restoreAfterId = restoreCursors[restoreCursors.length - 1]

  const summary = useHistoryQuery((signal) => adminApi.backupSummary(signal), "summary")
  const summaryData = summary.data

  const backups = useHistoryQuery(
    (signal) => adminApi.backups({ afterId: backupAfterId, limit: 4 }, signal),
    backupAfterId,
  )

  const restores = useHistoryQuery(
    (signal) =>
      adminApi.restores({ afterId: restoreAfterId, limit: 4 }, signal),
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

  const refresh = () => {
    summary.reload()
    backups.reload()
    restores.reload()
  }

  const accepted = (message: string) => {
    setCreate(false)
    setRetry(null)
    setRestore(null)
    setNotice(message)
    setBackupCursors([undefined])
    setRestoreCursors([undefined])
    refresh()
  }

  return (
    <AdminShell
      active="backups"
      title="Sao lưu & khôi phục dữ liệu"
      intro="Quản lý lịch sao lưu, kiểm tra tính toàn vẹn và khôi phục an toàn khi có sự cố."
      action={
        <div className="flex gap-3">
          <Button
            variant="accent"
            disabled={running || unavailable}
            onClick={() => { setRetry(null); setCreate(true) }}
          >
            <HistoryIcon name="backup" />
            Tạo bản sao lưu
          </Button>
        </div>
      }
    >
      {notice && (
        <p role="status" className="mb-5 rounded-2xl bg-mint p-4 text-sm">
          {notice}
        </p>
      )}
      {running && (
        <p role="status" className="mb-5 rounded-2xl bg-butter p-4 text-sm">
          Có tác vụ đang chờ hoặc đang xử lý. Trạng thái sẽ được cập nhật tự
          động.
        </p>
      )}
      <DataState loading={summary.loading && !summaryData} error={summary.error} retry={summary.reload} />
      <AdminBackupSummary data={summaryData} />
      <Card>
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="font-display text-lg font-bold text-navy">Lịch sử sao lưu</h2>
            <p className="mt-1 text-xs text-ink-soft">Danh sách tất cả bản sao lưu hệ thống.</p>
          </div>
          <span className="flex items-center gap-2 text-xs text-ink-soft"><span className="size-1.5 rounded-full bg-brand" />{backups.data ? `${backups.data.items.length} bản ghi hiển thị` : "Đang tải…"}</span>
        </div>
        <DataState
          loading={backups.loading && !backups.data}
          error={backups.error}
          retry={backups.reload}
        />
        {backups.data && (
          <>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[660px]">
                <caption className="sr-only">Lịch sử các bản sao lưu hệ thống</caption>
                <thead className="bg-snow">
                  <tr>
                    {[
                      "Tên bản sao lưu",
                      "Thời gian tạo",
                      "Trạng thái",
                      "Thao tác",
                    ].map((label) => (
                      <th key={label} scope="col" className={adminCell + " text-xs font-semibold " + (label === "Thao tác" ? "!text-right" : "")}>
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {backups.data.items.map((backup) => (
                    <tr key={backup.id}>
                      <td className={adminCell + " max-w-sm"}>
                        <button className="flex items-center gap-2 text-left font-semibold text-navy hover:text-brand" onClick={() => setDetail({ kind: "backup", id: backup.id })}>
                          <HistoryIcon name="backup" />
                          <span className="break-all">{backup.backupName}</span>
                        </button>
                      </td>
                      <td className={adminCell}>
                        {dateTime(backup.createdAtUtc)}
                      </td>
                      <td className={adminCell}><StatusBadge value={backup.status} /></td>
                      <td className={adminCell}>
                        <div className="flex items-center justify-end gap-2 whitespace-nowrap">
                          {backup.status.toUpperCase() === "FAILED" ? <button
                            className="inline-flex items-center gap-2 rounded-full bg-sky px-3 py-2 text-xs font-semibold text-brand hover:bg-rule disabled:cursor-not-allowed disabled:opacity-40"
                            disabled={running || unavailable}
                            onClick={() => { setRetry(backup); setCreate(true) }}
                            title="Tạo yêu cầu sao lưu mới từ bản thất bại"
                          ><HistoryIcon name="retry" />Thử lại</button> : <button
                            className="inline-flex items-center gap-2 rounded-full bg-sky px-3 py-2 text-xs font-semibold text-brand hover:bg-rule disabled:cursor-not-allowed disabled:opacity-40"
                            disabled={!canRestoreBackup(backup) || running || unavailable}
                            title={!canRestoreBackup(backup) ? "Chỉ khôi phục bản đã hoàn tất và có thông tin tệp hợp lệ" : "Khôi phục bản sao lưu"}
                            onClick={() => setRestore(backup)}
                          ><HistoryIcon name="restore" />Khôi phục</button>}
                          <button
                            className="grid size-8 place-items-center rounded-full text-ink-soft hover:bg-sky hover:text-brand"
                            aria-label={`Chi tiết bản sao lưu ${backup.backupName}`}
                            title="Chi tiết bản sao lưu"
                            onClick={() =>
                              setDetail({ kind: "backup", id: backup.id })
                            }
                          >
                            <HistoryIcon name="more" />
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!backups.data.items.length && (
                <EmptyData>Chưa có bản sao lưu.</EmptyData>
              )}
            </div>
            {(backups.data.hasMore || backupCursors.length > 1) && <CursorNav
              cursors={backupCursors}
              next={backups.data.nextAfterId}
              hasMore={backups.data.hasMore}
              loading={backups.loading}
              onChange={setBackupCursors}
            />}
          </>
        )}
      </Card>
      <Card className="mt-6">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="font-display text-lg font-bold text-navy">Lịch sử khôi phục</h2>
            <p className="mt-1 text-xs text-ink-soft">Lịch sử thao tác phục hồi dữ liệu từ bản sao lưu.</p>
          </div>
          <button type="button" onClick={refresh} disabled={loading} className="inline-flex items-center gap-2 text-xs text-ink-soft hover:text-brand disabled:opacity-50" title="Làm mới lịch sử">
            <span className={`size-1.5 rounded-full ${summary.error || backups.error || restores.error ? "bg-danger" : "bg-[#009c66]"}`} />
            {loading ? "Đang cập nhật…" : "Tự động cập nhật"}
            <HistoryIcon name="retry" />
          </button>
        </div>
        <DataState
          loading={restores.loading && !restores.data}
          error={restores.error}
          retry={restores.reload}
        />
        {restores.data && (
          <>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[600px]">
                <caption className="sr-only">Lịch sử khôi phục dữ liệu</caption>
                <thead className="bg-snow">
                  <tr>
                    {[
                      "Bản sao lưu gốc",
                      "Thời điểm bắt đầu",
                      "Trạng thái khôi phục",
                    ].map((label) => (
                      <th key={label} scope="col" className={adminCell + " text-xs font-semibold"}>
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {restores.data.items.map((row) => (
                    <tr key={row.id}>
                      <td className={adminCell}>
                        <button className="flex items-center gap-2 text-left font-semibold text-navy hover:text-brand" onClick={() => setDetail({ kind: "restore", id: row.id })} aria-label={`Chi tiết khôi phục từ ${row.backupName ?? "#" + row.backupId}`}>
                          <HistoryIcon name="restore" /><span className="break-all">{row.backupName ?? "#" + row.backupId}</span>
                        </button>
                      </td>
                      <td className={adminCell}>
                        {row.startedAtUtc ? dateTime(row.startedAtUtc) : "Chưa bắt đầu"}
                      </td>
                      <td className={adminCell}>
                        <StatusBadge value={row.status} />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!restores.data.items.length && (
                <EmptyData>Chưa có yêu cầu khôi phục.</EmptyData>
              )}
            </div>
            {(restores.data.hasMore || restoreCursors.length > 1) && <CursorNav
              cursors={restoreCursors}
              next={restores.data.nextAfterId}
              hasMore={restores.data.hasMore}
              loading={restores.loading}
              onChange={setRestoreCursors}
            />}
          </>
        )}
      </Card>
      {create && (
        <AdminBackupForm key={retry?.id ?? "new"} retry={retry ?? undefined} onClose={() => { setCreate(false); setRetry(null) }} onAccepted={accepted} />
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

// Retain the visible page during polling, but never display it under a different cursor.
function useHistoryQuery<T>(load: (signal: AbortSignal) => Promise<T>, key: number | undefined | "summary") {
  const query = useAdminQuery(async (signal) => ({ key, value: await load(signal) }), [key])
  const latest = useRef(query.data)
  useEffect(() => { if (query.data) latest.current = query.data }, [query.data])
  const result = query.data ?? latest.current
  return { ...query, data: result && result.key === key ? result.value : null }
}

function HistoryIcon({ name }: { name: "backup" | "restore" | "retry" | "more" }) {
  return <svg className="size-4 shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {name === "backup" ? <><path d="M3 7h7l2 2h9v11H3zM3 7V4h7l2 3" /><path d="M12 12v5m-2-2 2 2 2-2" /></> : name === "more" ? <><circle cx="12" cy="5" r="1" /><circle cx="12" cy="12" r="1" /><circle cx="12" cy="19" r="1" /></> : <><path d="M3 4v6h6M3 10a9 9 0 1 1 1 8" />{name === "restore" && <path d="M12 7v5l3 2" />}</>}
  </svg>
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
  const query = useAdminQuery<Backup | Restore>(
    (signal) =>
      kind === "backup"
        ? adminApi.backup(id, signal)
        : adminApi.restore(id, signal),
    [kind, id],
  )

  return (
    <AdminDialog
      title={(kind === "backup" ? "Bản sao lưu #" : "Lần khôi phục #") + id}
      onClose={onClose}
    >
      <DataState
        loading={query.loading}
        error={query.error}
        retry={query.reload}
      />
      {query.data && (
        <pre className="max-h-[60vh] overflow-auto whitespace-pre-wrap break-words rounded-2xl bg-snow p-4 text-xs">
          {JSON.stringify(query.data, null, 2)}
        </pre>
      )}
    </AdminDialog>
  )
}
