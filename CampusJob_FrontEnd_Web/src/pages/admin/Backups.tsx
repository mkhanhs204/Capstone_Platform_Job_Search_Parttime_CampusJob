import { useEffect, useState, type FormEvent } from "react"

import { AdminShell } from "../../components/admin"

import { Card } from "../../components/seeker"

import { Button, Field, TextareaField } from "../../components/ui"
import useAdminForm from "../../components/useAdminForm"
import { validateBackup, validateRestore } from "./formValidation"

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
  vietnamDate,
} from "../../components/adminData"

const pending = (status: string) =>
  ["QUEUED", "CREATING", "RUNNING"].includes(status.toUpperCase())

const size = (bytes: number | null) =>
  bytes == null
    ? "—"
    : (bytes / 1024 / 1024).toLocaleString("vi-VN", {
        maximumFractionDigits: 2,
      }) + " MB"

export default function Backups() {
  const [backupCursors, setBackupCursors] = useState<(number | undefined)[]>([
    undefined,
  ])

  const [restoreCursors, setRestoreCursors] = useState<(number | undefined)[]>([
    undefined,
  ])

  const [create, setCreate] = useState(false)

  const [restore, setRestore] = useState<Backup | null>(null)

  const [detail, setDetail] = useState<{
    kind: "backup" | "restore"
    id: number
  } | null>(null)

  const [notice, setNotice] = useState("")

  const backupAfterId = backupCursors[backupCursors.length - 1]

  const restoreAfterId = restoreCursors[restoreCursors.length - 1]

  const backups = useAdminQuery(
    (signal) => adminApi.backups({ afterId: backupAfterId, limit: 20 }, signal),
    [backupAfterId],
  )

  const restores = useAdminQuery(
    (signal) =>
      adminApi.restores({ afterId: restoreAfterId, limit: 20 }, signal),
    [restoreAfterId],
  )

  const running = !!(
    backups.data?.items.some((row) => pending(row.status)) ||
    restores.data?.items.some((row) => pending(row.status))
  )

  useEffect(() => {
    if (!running) return

    const timer = setInterval(() => {
      backups.reload()
      restores.reload()
    }, 5000)

    return () => clearInterval(timer)
  }, [running, backups.reload, restores.reload])

  const refresh = () => {
    backups.reload()
    restores.reload()
  }

  const accepted = (message: string) => {
    setCreate(false)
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
      intro="Theo dõi tác vụ sao lưu và lịch sử khôi phục."
      action={
        <div className="flex gap-3">
          <Button
            variant="ghost"
            disabled={backups.loading || restores.loading}
            onClick={refresh}
          >
            Làm mới
          </Button>
          <Button
            variant="accent"
            disabled={
              running ||
              backups.loading ||
              restores.loading ||
              !!backups.error ||
              !!restores.error
            }
            onClick={() => setCreate(true)}
          >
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
      <Card title="Lịch sử sao lưu">
        <DataState
          loading={backups.loading}
          error={backups.error}
          retry={backups.reload}
        />
        {backups.data && (
          <>
            <div className="overflow-x-auto">
              <table className="w-full">
                <thead className="bg-snow">
                  <tr>
                    {[
                      "Tên bản sao lưu",
                      "Trạng thái",
                      "Ngày tạo",
                      "Dung lượng",
                      "Thao tác",
                    ].map((label) => (
                      <th key={label} className={adminCell}>
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {backups.data.items.map((backup) => (
                    <tr key={backup.id}>
                      <td className={adminCell + " max-w-sm break-words"}>
                        {backup.backupName}
                      </td>
                      <td className={adminCell}>
                        <StatusBadge value={backup.status} />
                      </td>
                      <td className={adminCell}>
                        {dateTime(backup.createdAtUtc)}
                      </td>
                      <td className={adminCell}>{size(backup.sizeBytes)}</td>
                      <td className={adminCell}>
                        <div className="flex gap-3 whitespace-nowrap">
                          <button
                            className="font-semibold text-brand"
                            onClick={() =>
                              setDetail({ kind: "backup", id: backup.id })
                            }
                          >
                            Chi tiết
                          </button>
                          <button
                            className="font-semibold text-brand disabled:cursor-not-allowed disabled:opacity-40"
                            disabled={
                              backup.status !== "COMPLETED" ||
                              !backup.sizeBytes ||
                              !backup.sha256 ||
                              running ||
                              backups.loading ||
                              restores.loading ||
                              !!restores.error
                            }
                            onClick={() => setRestore(backup)}
                          >
                            Khôi phục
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
            <CursorNav
              cursors={backupCursors}
              next={backups.data.nextAfterId}
              hasMore={backups.data.hasMore}
              loading={backups.loading}
              onChange={setBackupCursors}
            />
          </>
        )}
      </Card>
      <Card title="Lịch sử khôi phục" className="mt-6">
        <DataState
          loading={restores.loading}
          error={restores.error}
          retry={restores.reload}
        />
        {restores.data && (
          <>
            <div className="overflow-x-auto">
              <table className="w-full">
                <thead className="bg-snow">
                  <tr>
                    {[
                      "Bản sao lưu",
                      "Trạng thái",
                      "Thời gian yêu cầu",
                      "Cơ sở dữ liệu đích",
                      "Thao tác",
                    ].map((label) => (
                      <th key={label} className={adminCell}>
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {restores.data.items.map((row) => (
                    <tr key={row.id}>
                      <td className={adminCell}>
                        {row.backupName ?? "#" + row.backupId}
                      </td>
                      <td className={adminCell}>
                        <StatusBadge value={row.status} />
                      </td>
                      <td className={adminCell}>
                        {dateTime(row.requestedAtUtc)}
                      </td>
                      <td className={adminCell + " break-all"}>
                        {row.targetDatabase ?? "—"}
                      </td>
                      <td className={adminCell}>
                        <button
                          className="font-semibold text-brand"
                          onClick={() =>
                            setDetail({ kind: "restore", id: row.id })
                          }
                        >
                          Chi tiết
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!restores.data.items.length && (
                <EmptyData>Chưa có yêu cầu khôi phục.</EmptyData>
              )}
            </div>
            <CursorNav
              cursors={restoreCursors}
              next={restores.data.nextAfterId}
              hasMore={restores.data.hasMore}
              loading={restores.loading}
              onChange={setRestoreCursors}
            />
          </>
        )}
      </Card>
      {create && (
        <BackupForm onClose={() => setCreate(false)} onAccepted={accepted} />
      )}
      {restore && (
        <RestoreForm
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

function BackupForm({
  onClose,
  onAccepted,
}: {
  onClose: () => void
  onAccepted: (message: string) => void
}) {
  const editor = useAdminForm({ name: "Sao lưu " + vietnamDate(), reason: "" }, validateBackup)
  const { values: { name, reason }, errors, error, busy } = editor
  const submit = (event: FormEvent) => editor.submit(event, async values => {
      const result = await adminApi.createBackup(values.name.trim(), values.reason.trim())
      onAccepted(
        "Đã tiếp nhận tác vụ sao lưu #" +
          result.backupId +
          ". Vui lòng theo dõi trạng thái trong danh sách.",
      )
  }, { backupname: "name" })

  return (
    <AdminDialog title="Tạo bản sao lưu" onClose={onClose} busy={busy}>
      <form noValidate onSubmit={submit}>
        <fieldset disabled={busy} className="space-y-4">
          <Field
            name="name"
            label="Tên bản sao lưu"
            required
            maxLength={255}
            value={name}
            error={errors.name}
            onChange={(e) => editor.change("name", e.target.value)}
            onBlur={() => editor.blur("name")}
          />
          <TextareaField label="Lý do" name="reason" error={errors.reason} hint="Không bắt buộc, tối đa 500 ký tự."
            maxLength={500}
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
            <Button type="submit" disabled={busy}>
              {busy ? "Đang gửi…" : "Tạo sao lưu"}
            </Button>
          </div>
        </fieldset>
      </form>
    </AdminDialog>
  )
}

function RestoreForm({
  backup,
  onClose,
  onAccepted,
}: {
  backup: Backup
  onClose: () => void
  onAccepted: (message: string) => void
}) {
  const editor = useAdminForm({ reason: "", confirm: "" }, validateRestore)
  const { values: { reason, confirm }, errors, error, busy } = editor
  const submit = (event: FormEvent) => editor.submit(event, async values => {
      const result = await adminApi.createRestore(backup.id, values.reason.trim())
      onAccepted(
        "Đã tiếp nhận khôi phục #" +
          result.restoreId +
          " vào " +
          result.targetDatabase +
          ". Vui lòng theo dõi trạng thái.",
      )
  })

  return (
    <AdminDialog title="Xác nhận khôi phục" onClose={onClose} busy={busy}>
      <form noValidate onSubmit={submit}>
        <fieldset disabled={busy} className="space-y-4">
          <p className="rounded-2xl bg-butter p-4 text-sm">
            Khôi phục từ <b>{backup.backupName}</b> vào cơ sở dữ liệu riêng do hệ
            thống tạo.
          </p>
          <TextareaField label="Lý do khôi phục" name="reason" error={errors.reason} hint="Bắt buộc, tối đa 500 ký tự."
            required
            maxLength={500}
            rows={3}
            value={reason}
            onChange={(e) => editor.change("reason", e.target.value)}
            onBlur={() => editor.blur("reason")}
          />
          <Field
            name="confirm"
            label="Nhập KHOI PHUC để xác nhận"
            required
            value={confirm}
            maxLength={9}
            error={errors.confirm}
            onChange={(e) => editor.change("confirm", e.target.value)}
            onBlur={() => editor.blur("confirm")}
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
            <Button
              type="submit"
              disabled={busy}
            >
              {busy ? "Đang gửi…" : "Gửi yêu cầu khôi phục"}
            </Button>
          </div>
        </fieldset>
      </form>
    </AdminDialog>
  )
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
