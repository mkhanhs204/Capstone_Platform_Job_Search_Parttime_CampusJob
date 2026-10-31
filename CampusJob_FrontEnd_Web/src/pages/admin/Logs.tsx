import { useEffect, useRef, useState } from "react"

import { AdminShell } from "../../components/admin"
import SearchClearButton from "../../components/SearchClearButton"
import AdminLogDetailsDrawer from "../../components/AdminLogDetailsDrawer"

import { Card } from "../../components/seeker"

import { Button, Field } from "../../components/ui"
import { validateDateRange } from "./formValidation"

import { adminApi, type Params } from "../../api/admin"

import {
  CursorNav,
  DataState,
  EmptyData,
  adminCell,
  adminInput,
  dateTime,
  downloadCsv,
  useAdminQuery,
} from "../../components/adminData"

const categories = ["Hệ thống", "Xác thực", "Thay đổi dữ liệu", "Bảo mật"]

const levels = ["Thông tin", "Cảnh báo", "Lỗi", "Nghiêm trọng"]

const enumLabel = (value: number | string, labels: string[]) =>
  typeof value === "number" ? (labels[value] ?? String(value)) : value

export default function Logs() {
  const searchInputRef = useRef<HTMLInputElement>(null)
  const eventInputRef = useRef<HTMLInputElement>(null)

  const [draft, setDraft] = useState("")

  const [search, setSearch] = useState("")

  const [category, setCategory] = useState("")

  const [level, setLevel] = useState("")

  const [eventType, setEventType] = useState("")

  const [eventDraft, setEventDraft] = useState("")

  const [fromDate, setFromDate] = useState("")

  const [toDate, setToDate] = useState("")

  const [cursors, setCursors] = useState<(number | undefined)[]>([undefined])

  const [open, setOpen] = useState<number | null>(null)

  const [live, setLive] = useState(false)

  const afterId = cursors[cursors.length - 1]
  const dateErrors = validateDateRange({ fromDate, toDate }, "", false)
  const datesValid = Object.keys(dateErrors).length === 0

  const params: Params = {
    search,
    category: category || undefined,
    level: level || undefined,
    eventType,
    afterId,
    limit: 20,
  }

  if (fromDate && datesValid)
    params.fromUtc = new Date(fromDate + "T00:00:00+07:00").toISOString()

  if (toDate && datesValid) {
    const end = new Date(toDate + "T00:00:00+07:00")
    end.setUTCDate(end.getUTCDate() + 1)
    params.toUtc = end.toISOString()
  }

  const query = useAdminQuery(
    (signal) => datesValid ? adminApi.logs(params, signal) : Promise.reject(new Error("Vui lòng chọn khoảng ngày hợp lệ.")),
    [search, category, level, eventType, fromDate, toDate, afterId],
  )

  useEffect(() => {
    if (!live || cursors.length !== 1) return

    const timer = setInterval(query.reload, 30000)

    return () => clearInterval(timer)
  }, [live, cursors.length, query.reload])

  return (
    <AdminShell
      active="logs"
      title="Nhật ký hệ thống"
      intro="Tra cứu các sự kiện được hệ thống ghi nhận."
      action={
        <div className="flex gap-3">
          <Button
            variant="ghost"
            disabled={query.loading}
            onClick={() => {
              setCursors([undefined])
              query.reload()
            }}
          >
            Làm mới
          </Button>
          <Button
            disabled={!query.data?.items.length}
            onClick={() =>
              downloadCsv("nhat-ky-trang-" + cursors.length + ".csv", [
                [
                  "ID",
                  "Thời gian UTC",
                  "Sự kiện",
                  "Danh mục",
                  "Mức độ",
                  "Người thực hiện",
                  "Nội dung",
                ],
                ...(query.data?.items ?? []).map((log) => [
                  log.id,
                  log.createdAtUtc,
                  log.eventType,
                  enumLabel(log.category, categories),
                  enumLabel(log.level, levels),
                  log.actorDisplayName || log.actorUserId,
                  log.message,
                ]),
              ])
            }
          >
            Xuất trang
          </Button>
        </div>
      }
    >
      <Card>
        <form
          className="mb-4 flex flex-wrap gap-3"
          onSubmit={(event) => {
            event.preventDefault()
            setSearch(draft.trim())
            setEventType(eventDraft.trim())
            setCursors([undefined])
          }}
        >
          <div className="relative min-w-52 flex-1">
            <input
              ref={searchInputRef}
              aria-label="Tìm nhật ký"
              maxLength={255}
              placeholder="Tìm nội dung nhật ký…"
              className={adminInput + " w-full pr-10"}
              value={draft}
              onChange={(e) => setDraft(e.target.value)}
            />
            {(draft || search) && (
              <SearchClearButton
                label="Xóa tìm kiếm nhật ký"
                onClear={() => {
                  setDraft("")
                  setSearch("")
                  setCursors([undefined])
                  searchInputRef.current?.focus()
                }}
              />
            )}
          </div>
          <div className="relative">
            <input
              ref={eventInputRef}
              aria-label="Mã sự kiện"
              maxLength={100}
              placeholder="Mã sự kiện"
              className={adminInput + " pr-10"}
              value={eventDraft}
              onChange={(e) => setEventDraft(e.target.value)}
            />
            {(eventDraft || eventType) && (
              <SearchClearButton
                label="Xóa mã sự kiện"
                onClear={() => {
                  setEventDraft("")
                  setEventType("")
                  setCursors([undefined])
                  eventInputRef.current?.focus()
                }}
              />
            )}
          </div>
          <select
            aria-label="Danh mục"
            className={adminInput}
            value={category}
            onChange={(e) => {
              setCategory(e.target.value)
              setCursors([undefined])
            }}
          >
            <option value="">Tất cả danh mục</option>
            {categories.map((label, index) => (
              <option key={label} value={index}>
                {label}
              </option>
            ))}
          </select>
          <select
            aria-label="Mức độ"
            className={adminInput}
            value={level}
            onChange={(e) => {
              setLevel(e.target.value)
              setCursors([undefined])
            }}
          >
            <option value="">Tất cả mức độ</option>
            {levels.map((label, index) => (
              <option key={label} value={index}>
                {label}
              </option>
            ))}
          </select>
          <Button type="submit">Tìm kiếm</Button>
        </form>
        <div className="mb-5 flex flex-wrap items-center gap-4 text-sm">
            <Field label="Từ ngày"
              type="date"
              value={fromDate}
              error={dateErrors.fromDate}
              min="0001-01-02"
              max={toDate || undefined}
              onChange={(e) => {
                setFromDate(e.target.value)
                setCursors([undefined])
              }}
            />
            <Field label="Đến ngày"
              type="date"
              value={toDate}
              error={dateErrors.toDate}
              min={fromDate || undefined}
              onChange={(e) => {
                setToDate(e.target.value)
                setCursors([undefined])
              }}
            />
          <label className="flex items-center gap-2">
            <input
              type="checkbox"
              checked={live}
              onChange={(e) => setLive(e.target.checked)}
            />
            Tự làm mới trang đầu mỗi 30 giây
          </label>
        </div>
        <DataState
          loading={query.loading}
          error={query.error}
          retry={query.reload}
        />
        {query.data && (
          <>
            <div className="overflow-x-auto">
              <table className="w-full">
                <thead className="bg-snow">
                  <tr>
                    {[
                      "Thời gian",
                      "Sự kiện",
                      "Danh mục",
                      "Mức độ",
                      "Người thực hiện",
                      "Nội dung",
                    ].map((label) => (
                      <th key={label} className={adminCell}>
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule">
                  {query.data.items.map((log) => (
                    <tr key={log.id}>
                      <td className={adminCell}>
                        {dateTime(log.createdAtUtc)}
                      </td>
                      <td className={adminCell}>
                        <button
                          type="button"
                          aria-haspopup="dialog"
                          aria-expanded={open === log.id}
                          data-log-detail-id={log.id}
                          className="font-semibold text-brand"
                          onClick={() => setOpen(log.id)}
                        >
                          {log.eventType}
                        </button>
                      </td>
                      <td className={adminCell}>
                        {enumLabel(log.category, categories)}
                      </td>
                      <td className={adminCell}>
                        {enumLabel(log.level, levels)}
                      </td>
                      <td className={adminCell}>
                        {log.actorDisplayName || log.actorUserId || "Hệ thống"}
                      </td>
                      <td className={adminCell + " max-w-sm break-words"}>
                        {log.message}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!query.data.items.length && (
                <EmptyData>Không có sự kiện phù hợp.</EmptyData>
              )}
            </div>
            <CursorNav
              cursors={cursors}
              next={query.data.nextAfterId}
              hasMore={query.data.hasMore}
              loading={query.loading}
              onChange={setCursors}
            />
          </>
        )}
      </Card>
      {open != null && (
        <AdminLogDetailsDrawer key={open} id={open} onClose={() => setOpen(null)} />
      )}
    </AdminShell>
  )
}
