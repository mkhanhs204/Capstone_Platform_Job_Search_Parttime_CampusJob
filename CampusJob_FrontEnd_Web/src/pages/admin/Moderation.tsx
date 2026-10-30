import { useCallback, useEffect, useState } from "react"
import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Modal, Toggle, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import {
  aiModerationPoliciesApi,
  getErrorMessage,
  normalizePolicyScope,
  normalizePolicyAction,
  formatUtcDateVi,
  type AIModerationPolicyDto,
  type PolicyScope,
  type PolicyModerationAction,
} from "../../api"
import { aactions } from "../../store"

const PER_PAGE = 8

const scopes: [PolicyScope, string][] = [
  ["ALL", "Tất cả nội dung"],
  ["JOB", "Tin tuyển dụng"],
  ["POST", "Bài viết"],
  ["COMMENT", "Bình luận"],
  ["REVIEW", "Đánh giá"],
]

const scopeLabel: Record<PolicyScope, string> = {
  ALL: "Tất cả nội dung",
  JOB: "Tin tuyển dụng",
  POST: "Bài viết",
  COMMENT: "Bình luận",
  REVIEW: "Đánh giá",
}

const actionOptions: [PolicyModerationAction, string][] = [
  ["PENDING_REVIEW", "Chờ Quản lý duyệt thủ công"],
  ["FLAG", "Gắn cờ cảnh báo vi phạm"],
  ["HIDE", "Tự động ẩn nội dung"],
]

const actionPill: Record<PolicyModerationAction, [string, string]> = {
  PENDING_REVIEW: ["Chờ duyệt thủ công", "bg-butter text-[#8a6a00]"],
  FLAG: ["Gắn cờ cảnh báo", "bg-peach text-[#a24b00]"],
  HIDE: ["Tự động ẩn", "bg-pink text-[#b4235a]"],
}

export default function Moderation() {
  const [q, setQ] = useState("")
  const [debouncedQ, setDebouncedQ] = useState("")
  const [scope, setScope] = useState<"" | PolicyScope>("")
  const [activeFilter, setActiveFilter] = useState<"" | "true" | "false">("")
  const [page, setPage] = useState(1)

  const [rows, setRows] = useState<AIModerationPolicyDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [togglingId, setTogglingId] = useState<number | null>(null)

  const [edit, setEdit] = useState<AIModerationPolicyDto | "new" | null>(null)

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQ(q.trim())
    }, 300)
    return () => clearTimeout(timer)
  }, [q])

  const loadPolicies = useCallback(
    async (targetPage = page) => {
      setLoading(true)
      setErrorMsg("")
      try {
        const res = await aiModerationPoliciesApi.getPolicies({
          search: debouncedQ || undefined,
          scope: scope || undefined,
          isActive: activeFilter === "" ? undefined : activeFilter === "true",
          pageNumber: targetPage,
          pageSize: PER_PAGE,
        })
        const computedPages = Math.max(1, res.totalPages || Math.ceil(res.totalCount / PER_PAGE))
        if (targetPage > computedPages && res.totalCount > 0) {
          setPage(computedPages)
          return
        }
        setRows(res.items)
        setTotalCount(res.totalCount)
        setTotalPages(computedPages)
      } catch (err) {
        setErrorMsg(getErrorMessage(err))
      } finally {
        setLoading(false)
      }
    },
    [debouncedQ, scope, activeFilter, page],
  )

  useEffect(() => {
    loadPolicies(page)
  }, [loadPolicies, page])

  const handleToggle = async (policy: AIModerationPolicyDto) => {
    if (togglingId === policy.id) return
    const nextActive = !policy.isActive
    setErrorMsg("")
    setTogglingId(policy.id)

    // Optimistic UI update
    setRows((prev) => prev.map((x) => (x.id === policy.id ? { ...x, isActive: nextActive } : x)))

    try {
      await aiModerationPoliciesApi.updatePolicyStatus(policy.id, nextActive)
      if (activeFilter !== "") {
        await loadPolicies(page)
      }
      aactions.fetchModerationPolicies()
    } catch (err) {
      // Rollback on error
      setRows((prev) => prev.map((x) => (x.id === policy.id ? { ...x, isActive: policy.isActive } : x)))
      setErrorMsg(getErrorMessage(err))
    } finally {
      setTogglingId(null)
    }
  }

  const clearFilters = () => {
    setQ("")
    setDebouncedQ("")
    setScope("")
    setActiveFilter("")
    setPage(1)
  }

  return (
    <AdminShell
      active="moderation"
      title="Quy tắc kiểm duyệt AI"
      intro="Chính sách ngưỡng độ tin cậy và hành động tự động cho hệ thống AI sàng lọc nội dung."
      action={
        <Button variant="accent" onClick={() => setEdit("new")}>
          Thêm quy tắc
        </Button>
      }
    >
      <div className="mb-5 flex flex-wrap items-center gap-3">
        <input
          aria-label="Tìm quy tắc"
          placeholder="Tìm theo tên quy tắc…"
          maxLength={100}
          value={q}
          onChange={(e) => {
            setQ(e.target.value)
            setPage(1)
          }}
          className={`${areaCls} !w-full sm:!w-72`}
        />
        <select
          aria-label="Lọc phạm vi"
          value={scope}
          onChange={(e) => {
            setScope(e.target.value as typeof scope)
            setPage(1)
          }}
          className={`${areaCls} !w-auto`}
        >
          <option value="">Mọi phạm vi</option>
          {scopes.map(([k, l]) => (
            <option key={k} value={k}>
              {l}
            </option>
          ))}
        </select>
        <select
          aria-label="Lọc trạng thái"
          value={activeFilter}
          onChange={(e) => {
            setActiveFilter(e.target.value as typeof activeFilter)
            setPage(1)
          }}
          className={`${areaCls} !w-auto`}
        >
          <option value="">Mọi trạng thái</option>
          <option value="true">Đang bật</option>
          <option value="false">Đang tắt</option>
        </select>
      </div>

      {errorMsg && (
        <div role="alert" className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger">
          <span>{errorMsg}</span>
          <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => loadPolicies(page)}>
            Thử lại
          </Button>
        </div>
      )}

      {loading && rows.length === 0 ? (
        <Card className="py-12 text-center text-sm text-ink-soft">Đang tải danh sách quy tắc kiểm duyệt từ máy chủ…</Card>
      ) : rows.length > 0 ? (
        <ul className={`space-y-3 transition-opacity ${loading ? "opacity-60" : ""}`}>
          {rows.map((r) => {
            const sc = normalizePolicyScope(r.ruleScope)
            const act = normalizePolicyAction(r.moderationAction)
            return (
              <li key={r.id}>
                <Card className="!p-5">
                  <div className="flex flex-wrap items-center gap-4">
                    <div className="min-w-0 flex-1">
                      <p className="font-display text-base font-bold text-navy">{r.ruleName}</p>
                      <div className="mt-2 flex flex-wrap items-center gap-2 text-xs text-ink-soft">
                        <span className="rounded-full bg-sky px-2.5 py-0.5 font-bold text-brand">{scopeLabel[sc]}</span>
                        <span className="rounded-full bg-lilac px-2.5 py-0.5 font-bold text-[#5b34c9]">Ngưỡng AI ≥ {r.confidenceThreshold}%</span>
                        <Pill t={actionPill[act]} />
                        <span>· tạo {formatUtcDateVi(r.createdAtUtc)}</span>
                      </div>
                    </div>
                    <button onClick={() => setEdit(r)} className="text-sm font-semibold text-brand hover:underline">
                      Sửa
                    </button>
                    <Toggle on={r.isActive} onChange={() => handleToggle(r)} label={`Bật quy tắc ${r.ruleName}`} />
                  </div>
                </Card>
              </li>
            )
          })}
        </ul>
      ) : (
        <div className="rounded-[28px] border-2 border-dashed border-rule bg-white/70 p-10 text-center">
          <p className="font-display text-xl font-bold text-navy">Không tìm thấy quy tắc kiểm duyệt</p>
          <p className="mx-auto mt-2 max-w-sm text-sm text-ink-soft">
            {q || scope || activeFilter
              ? "Thử bỏ bớt bộ lọc hoặc đổi từ khóa tìm kiếm."
              : "Chưa có quy tắc kiểm duyệt AI nào trong hệ thống. Nhấn “Thêm quy tắc” để khởi tạo."}
          </p>
          {(q || scope || activeFilter) && (
            <button type="button" onClick={clearFilters} className="mt-5 inline-block text-sm font-semibold text-brand underline underline-offset-4">
              Xóa bộ lọc
            </button>
          )}
        </div>
      )}

      {totalCount > 0 && (
        <div className="mt-5 flex flex-wrap items-center justify-center gap-3 text-sm">
          {totalPages > 1 && (
            <Button variant="ghost" className="!px-4 !py-1.5" disabled={page <= 1 || loading} onClick={() => setPage((p) => Math.max(1, p - 1))}>
              Trước
            </Button>
          )}
          <span className="text-ink-soft">
            Trang <b className="text-ink">{page}</b>/{totalPages} · Tổng <b className="text-ink">{totalCount}</b> quy tắc
          </span>
          {totalPages > 1 && (
            <Button variant="ghost" className="!px-4 !py-1.5" disabled={page >= totalPages || loading} onClick={() => setPage((p) => Math.min(totalPages, p + 1))}>
              Sau
            </Button>
          )}
        </div>
      )}

      <p className="mt-4 text-xs text-ink-soft">Tắt một quy tắc không hoàn tác các kết quả kiểm duyệt trước đó.</p>

      {edit && (
        <PolicyForm
          policy={edit === "new" ? null : edit}
          onClose={() => setEdit(null)}
          onSaved={async (isNew) => {
            setEdit(null)
            const nextPage = isNew ? 1 : page
            if (isNew) setPage(1)
            await Promise.all([loadPolicies(nextPage), aactions.fetchModerationPolicies()])
          }}
        />
      )}
    </AdminShell>
  )
}

function PolicyForm({
  policy,
  onClose,
  onSaved,
}: {
  policy: AIModerationPolicyDto | null
  onClose: () => void
  onSaved: (isNew: boolean) => Promise<void>
}) {
  const [ruleName, setRuleName] = useState(policy?.ruleName ?? "")
  const [scope, setScope] = useState<PolicyScope>(policy ? normalizePolicyScope(policy.ruleScope) : "ALL")
  const [threshold, setThreshold] = useState(String(policy?.confidenceThreshold ?? 80))
  const [action, setAction] = useState<PolicyModerationAction>(policy ? normalizePolicyAction(policy.moderationAction) : "PENDING_REVIEW")
  const [active, setActive] = useState(policy?.isActive ?? true)

  const [errors, setErrors] = useState<{ ruleName?: string; threshold?: string }>({})
  const [serverError, setServerError] = useState("")
  const [submitting, setSubmitting] = useState(false)

  const save = async (e: React.FormEvent) => {
    e.preventDefault()
    if (submitting) return

    const n: typeof errors = {}
    const trimmedName = ruleName.trim()
    if (!trimmedName) n.ruleName = "Vui lòng nhập tên quy tắc kiểm duyệt."
    else if (trimmedName.length > 150) n.ruleName = "Tên quy tắc không vượt quá 150 ký tự."

    const numThreshold = Number(threshold)
    if (threshold.trim() === "" || Number.isNaN(numThreshold) || numThreshold < 0 || numThreshold > 100) {
      n.threshold = "Ngưỡng độ tin cậy phải nằm trong khoảng từ 0 đến 100."
    } else if (Math.round(numThreshold * 100) !== numThreshold * 100) {
      n.threshold = "Ngưỡng độ tin cậy chỉ hỗ trợ tối đa 2 chữ số thập phân."
    }

    setErrors(n)
    setServerError("")
    if (Object.keys(n).length) return

    setSubmitting(true)
    try {
      const payload = {
        ruleName: trimmedName,
        ruleScope: scope,
        confidenceThreshold: numThreshold,
        moderationAction: action,
        isActive: active,
      }
      if (policy) {
        await aiModerationPoliciesApi.updatePolicy(policy.id, payload)
        await onSaved(false)
      } else {
        await aiModerationPoliciesApi.createPolicy(payload)
        await onSaved(true)
      }
    } catch (err) {
      setServerError(getErrorMessage(err))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal title={policy ? "Sửa quy tắc kiểm duyệt" : "Thêm quy tắc kiểm duyệt"} onClose={onClose}>
      <form onSubmit={save} noValidate className="space-y-4">
        {serverError && (
          <p role="alert" className="rounded-2xl border border-danger/40 bg-danger/5 px-4 py-3 text-sm text-danger">
            {serverError}
          </p>
        )}

        <Field
          label="Tên quy tắc / Chính sách *"
          placeholder="Ví dụ: Phát hiện lừa đảo & thu phí đặt cọc"
          maxLength={150}
          value={ruleName}
          onChange={(e) => setRuleName(e.target.value)}
          error={errors.ruleName}
        />

        <div className="grid gap-4 sm:grid-cols-2">
          <label className="block">
            <span className="mb-1.5 block text-sm font-semibold">Phạm vi áp dụng</span>
            <select value={scope} onChange={(e) => setScope(e.target.value as PolicyScope)} className={areaCls}>
              {scopes.map(([k, l]) => (
                <option key={k} value={k}>
                  {l}
                </option>
              ))}
            </select>
          </label>

          <Field
            label="Ngưỡng độ tin cậy AI (%) *"
            type="number"
            min={0}
            max={100}
            step="0.01"
            placeholder="80"
            value={threshold}
            onChange={(e) => setThreshold(e.target.value)}
            error={errors.threshold}
          />
        </div>

        <label className="block">
          <span className="mb-1.5 block text-sm font-semibold">Hành động khi AI phát hiện</span>
          <select value={action} onChange={(e) => setAction(e.target.value as PolicyModerationAction)} className={areaCls}>
            {actionOptions.map(([k, l]) => (
              <option key={k} value={k}>
                {l}
              </option>
            ))}
          </select>
        </label>

        <label className="flex items-center justify-between pt-1 text-sm font-semibold">
          Kích hoạt ngay
          <Toggle on={active} onChange={setActive} label="Kích hoạt" />
        </label>

        <div className="flex justify-end gap-3 pt-2">
          <Button type="button" variant="ghost" disabled={submitting} onClick={onClose}>
            Hủy
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? "Đang lưu…" : "Lưu quy tắc"}
          </Button>
        </div>
      </form>
    </Modal>
  )
}
