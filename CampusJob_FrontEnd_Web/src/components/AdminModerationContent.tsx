import { useEffect, useRef, useState } from "react"
import { adminApi, type Policy, type PolicyAction, type PolicyScope } from "../api/admin"
import { getErrorMessage } from "../api/client"
import { Card } from "./seeker"
import { DataState, EmptyData, adminCell, adminInput, dateTime, number, useAdminQuery } from "./adminData"
import AdminModerationSummary from "./AdminModerationSummary"
import SearchClearButton from "./SearchClearButton"
import UsersPagination from "./UsersPagination"

const scopes: Record<PolicyScope, string> = { JOB: "Tin tuyển dụng", POST: "Bài cộng đồng", COMMENT: "Bình luận", REVIEW: "Đánh giá", ALL: "Tất cả" }
const actions: Record<PolicyAction, string> = { FLAG: "Cảnh báo tài khoản", HIDE: "Ẩn nội dung", PENDING_REVIEW: "Chờ duyệt" }
const descriptions: Record<PolicyAction, string> = { FLAG: "Cảnh báo tài khoản người vi phạm (quá 5 lần khóa vĩnh viễn)", HIDE: "Ẩn nội dung có dấu hiệu vi phạm", PENDING_REVIEW: "Chuyển nội dung vào hàng đợi kiểm duyệt" }
const pageSize = 4

export default function AdminModerationContent({ revision, onEdit }: { revision: number; onEdit: (policy: Policy) => void }) {
  const [draft, setDraft] = useState("")
  const [search, setSearch] = useState("")
  const [scope, setScope] = useState("")
  const [active, setActive] = useState("")
  const [page, setPage] = useState(1)
  const [localRevision, setLocalRevision] = useState(0)
  const [pending, setPending] = useState<number | null>(null)
  const [mutationError, setMutationError] = useState("")
  const searchRef = useRef<HTMLInputElement>(null)
  const saving = useRef(false)
  useEffect(() => {
    if (draft.trim() === search) return
    const timer = setTimeout(() => { setSearch(draft.trim()); setPage(1) }, 300)
    return () => clearTimeout(timer)
  }, [draft, search])
  useEffect(() => { setPage(1) }, [revision])
  const query = useAdminQuery(signal => adminApi.policies({ search, scope,
    isActive: active === "" ? undefined : active === "true", pageNumber: page, pageSize }, signal),
    [search, scope, active, page, revision, localRevision])
  const toggle = async (policy: Policy) => {
    if (saving.current) return
    saving.current = true
    setPending(policy.id)
    setMutationError("")
    try {
      await adminApi.setPolicyStatus(policy.id, !policy.isActive)
      setPage(1)
      setLocalRevision(value => value + 1)
    } catch (error) { setMutationError(getErrorMessage(error)) }
    finally { saving.current = false; setPending(null) }
  }
  return <>
    <AdminModerationSummary revision={`${revision}:${localRevision}`} />
    <Card>
      <form className="mb-5 flex flex-wrap items-center gap-3" onSubmit={event => { event.preventDefault(); setSearch(draft.trim()); setPage(1) }}>
        <div className="relative min-w-56 flex-1 lg:max-w-sm">
          <svg viewBox="0 0 24 24" className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-ink-soft" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5" /><path d="m16 16 4 4" /></svg>
          <input ref={searchRef} aria-label="Tìm kiếm quy tắc" placeholder="Tìm kiếm quy tắc…" maxLength={100}
            className={adminInput + " w-full pl-10 pr-10"} value={draft} onChange={event => setDraft(event.target.value)} />
          {(draft || search) && <SearchClearButton label="Xóa tìm kiếm quy tắc" onClear={() => { setDraft(""); setSearch(""); setPage(1); searchRef.current?.focus() }} />}
        </div>
        <select aria-label="Loại nội dung" className={adminInput} value={scope} onChange={event => { setScope(event.target.value); setPage(1) }}>
          <option value="">Loại nội dung: Tất cả</option>
          {Object.entries(scopes).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
        </select>
        <select aria-label="Trạng thái quy tắc" className={adminInput} value={active} onChange={event => { setActive(event.target.value); setPage(1) }}>
          <option value="">Trạng thái: Tất cả</option><option value="true">Đang bật</option><option value="false">Đã tắt</option>
        </select>
        <p className="ml-auto text-xs text-ink-soft">Tổng cộng: <b className="text-navy">{query.data ? `${number(query.data.totalCount)} quy tắc` : "—"}</b></p>
      </form>
      <DataState loading={query.loading} error={query.error} retry={query.reload} />
      {mutationError && <p role="alert" className="mb-4 rounded-2xl bg-pink p-4 text-sm text-danger">{mutationError}</p>}
      {query.data && <>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[950px] table-fixed">
            <colgroup><col className="w-[32%]" /><col className="w-[16%]" /><col className="w-[10%]" /><col className="w-[18%]" /><col className="w-[12%]" /><col className="w-[12%]" /></colgroup>
            <thead className="bg-snow"><tr>
              {["Quy tắc", "Loại nội dung", "Ngưỡng", "Hành động", "Trạng thái", "Thao tác"].map(label => <th key={label} className={adminCell + " whitespace-nowrap text-xs font-semibold uppercase tracking-wide last:text-right"}>{label}</th>)}
            </tr></thead>
            <tbody className="divide-y divide-rule">
              {query.data.items.map(policy => <tr key={policy.id}>
                <td className={adminCell + " min-w-64"}>
                  <p className="max-w-sm truncate font-semibold text-navy" title={policy.ruleName}>{policy.ruleName}</p>
                  <p className="mt-1 max-w-sm truncate text-xs text-ink-soft" title={`Cập nhật: ${dateTime(policy.updatedAtUtc)}`}>{descriptions[policy.moderationAction]} khi độ tin cậy ≥ {number(policy.confidenceThreshold)}%.</p>
                </td>
                <td className={adminCell}><span className="inline-flex whitespace-nowrap rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">{scopes[policy.ruleScope]}</span></td>
                <td className={adminCell}><span className="inline-flex whitespace-nowrap rounded-full bg-mist px-3 py-1 text-xs font-semibold text-navy">≥ {number(policy.confidenceThreshold)}%</span></td>
                <td className={adminCell}><span className="inline-flex items-center gap-1.5 whitespace-nowrap rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand"><ActionIcon action={policy.moderationAction} />{actions[policy.moderationAction]}</span></td>
                <td className={adminCell}><span className={"inline-flex whitespace-nowrap rounded-full px-3 py-1 text-xs font-semibold " + (policy.isActive ? "bg-mint text-[#12793a]" : "bg-mist text-ink-soft")}>{policy.isActive ? "Đang bật" : "Đã tắt"}</span></td>
                <td className={adminCell}>
                  <div className="flex items-center justify-end gap-2">
                    <button type="button" title="Chỉnh sửa quy tắc" aria-label={`Chỉnh sửa ${policy.ruleName}`} disabled={pending !== null}
                      className="grid size-8 place-items-center rounded-full text-brand hover:bg-mist disabled:opacity-50" onClick={() => onEdit(policy)}>
                      <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="m4 16-1 5 5-1L20 8l-4-4L4 16ZM14 6l4 4" /></svg>
                    </button>
                    <button type="button" role="switch" aria-checked={policy.isActive} aria-label={`${policy.isActive ? "Tắt" : "Bật"} ${policy.ruleName}`}
                      title={policy.isActive ? "Tắt quy tắc" : "Bật quy tắc"} disabled={pending !== null || query.loading} onClick={() => void toggle(policy)}
                      className={"relative h-6 w-10 shrink-0 rounded-full transition-colors disabled:opacity-50 " + (policy.isActive ? "bg-brand" : "bg-ink-soft/30")}>
                      <span className={"absolute left-1 top-1 size-4 rounded-full bg-white transition-transform " + (policy.isActive ? "translate-x-4" : "translate-x-0")} />
                    </button>
                  </div>
                </td>
              </tr>)}
            </tbody>
          </table>
          {!query.data.items.length && <EmptyData>Không có quy tắc phù hợp.</EmptyData>}
        </div>
        <UsersPagination page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} visibleCount={query.data.items.length}
          pageSize={query.data.pageSize} loading={query.loading} onChange={setPage} itemLabel="quy tắc kiểm duyệt" />
      </>}
    </Card>
  </>
}

function ActionIcon({ action }: { action: PolicyAction }) {
  return <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {action === "FLAG" ? <path d="M5 21V3h13l-3 4 3 4H5" /> : action === "HIDE" ? <><path d="m3 3 18 18M3 12s3-7 9-7c2 0 4 1 5.5 2.5M21 12s-3 7-9 7c-2 0-4-1-5.5-2.5" /><path d="m10 10 4 4" /></> : <><circle cx="12" cy="12" r="9" /><path d="M12 7v5l3 2" /></>}
  </svg>
}
