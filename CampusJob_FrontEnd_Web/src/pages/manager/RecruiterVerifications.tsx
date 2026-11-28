import { useCallback, useEffect, useMemo, useState } from "react"
import { getErrorMessage } from "../../api"
import {
  recruiterVerificationModerationApi,
  type RecruiterEmployerType,
  type RecruiterVerificationDocumentDto,
  type RecruiterVerificationQueueResponseDto,
  type RecruiterVerificationRequestDto,
  type RecruiterVerificationStatus,
} from "../../api/recruiters"
import { ConfirmModal, ManagerShell, ReasonModal } from "../../components/manager"
import { avatarTone, initials } from "../../components/seeker"
import { Button } from "../../components/ui"
import { useBodyScrollLock } from "../../utils/useBodyScrollLock"

const EMPLOYER_TYPE_META: Record<
  RecruiterEmployerType,
  { label: string; shortLabel: string; badgeCls: string }
> = {
  INDIVIDUAL: {
    label: "Cá nhân / Hộ gia đình",
    shortLabel: "Cá nhân",
    badgeCls: "bg-[#e7f6f2] text-[#0f6b58] border-[#bde4da]",
  },
  HOUSEHOLD_STORE: {
    label: "Cửa hàng / Hộ kinh doanh",
    shortLabel: "Cửa hàng / HKD",
    badgeCls: "bg-[#e8f1ff] text-[#175cd3] border-[#c4d8ff]",
  },
  ENTERPRISE: {
    label: "Doanh nghiệp / Công ty",
    shortLabel: "Doanh nghiệp",
    badgeCls: "bg-[#f2ecff] text-[#5925dc] border-[#d9ccff]",
  },
}

const STATUS_META: Record<
  RecruiterVerificationStatus,
  { label: string; cls: string }
> = {
  UNVERIFIED: { label: "Chưa xác minh", cls: "bg-[#f2f4f7] text-[#475467]" },
  PENDING_REVIEW: { label: "Chờ duyệt", cls: "bg-butter text-[#8a6a00]" },
  VERIFIED: { label: "Đã xác minh", cls: "bg-mint text-[#12793a]" },
  CHANGES_REQUESTED: { label: "Cần bổ sung", cls: "bg-[#fff1e6] text-[#b4531a]" },
  REJECTED: { label: "Từ chối", cls: "bg-[#fde7e3] text-[#b02a17]" },
  REVOKED: { label: "Đã thu hồi", cls: "bg-[#fde7e3] text-[#8f1f10]" },
}

const DOC_TYPE_LABELS: Record<string, string> = {
  BUSINESS_LICENSE: "Giấy ĐKDN / ĐKHKD",
  STOREFRONT_PHOTO: "Ảnh biển hiệu / Cơ sở",
  AUTHORIZATION_LETTER: "Giấy ủy quyền / Xác nhận",
  REPRESENTATIVE_ID_CARD: "Giấy tờ định danh / CCCD",
  OTHER_PROOF: "Tài liệu minh chứng khác",
}

function formatDateTimeVi(iso?: string | null): string {
  if (!iso) return "—"
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return "—"
  return d.toLocaleString("vi-VN")
}

function formatBytes(bytes: number): string {
  if (!bytes || bytes <= 0) return "—"
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`
}

export default function RecruiterVerifications() {
  const [statusFilter, setStatusFilter] = useState<string>("PENDING_REVIEW")
  const [typeFilter, setTypeFilter] = useState<string>("ALL")
  const [search, setSearch] = useState("")
  const [debouncedSearch, setDebouncedSearch] = useState("")
  const [page, setPage] = useState(1)
  const [queue, setQueue] = useState<RecruiterVerificationQueueResponseDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [reviewNotes, setReviewNotes] = useState("")
  const [submittingDecision, setSubmittingDecision] = useState(false)
  const [feedbackMsg, setFeedbackMsg] = useState<{ kind: "ok" | "err"; text: string } | null>(null)
  const [copiedText, setCopiedText] = useState<string | null>(null)
  const [checklist, setChecklist] = useState<Record<string, boolean>>({})
  const [previewDoc, setPreviewDoc] = useState<{
    doc: RecruiterVerificationDocumentDto
    url: string
  } | null>(null)
  useBodyScrollLock(Boolean(previewDoc))
  const [loadingDocId, setLoadingDocId] = useState<number | null>(null)

  const [confirmApproveOpen, setConfirmApproveOpen] = useState(false)
  const [reasonModal, setReasonModal] = useState<{
    open: boolean
    decision: "CHANGES_REQUESTED" | "REJECTED" | "REVOKED"
    title: string
    hint: string
    confirmText: string
  } | null>(null)

  useEffect(() => {
    const t = setTimeout(() => {
      setDebouncedSearch(search.trim())
      setPage(1)
    }, 300)
    return () => clearTimeout(t)
  }, [search])

  const loadQueue = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const data = await recruiterVerificationModerationApi.listRequests({
        status: statusFilter,
        employerType: typeFilter,
        search: debouncedSearch || undefined,
        page,
        pageSize: 20,
      })
      setQueue(data)
      if (data.items.length > 0) {
        setSelectedId((prev) =>
          prev && data.items.some((x) => x.id === prev) ? prev : data.items[0].id,
        )
      } else {
        setSelectedId(null)
      }
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setLoading(false)
    }
  }, [statusFilter, typeFilter, debouncedSearch, page])

  useEffect(() => {
    void loadQueue()
  }, [loadQueue])

  const selected = useMemo<RecruiterVerificationRequestDto | null>(
    () => queue?.items.find((x) => x.id === selectedId) ?? null,
    [queue, selectedId],
  )

  useEffect(() => {
    setReviewNotes(selected?.reviewNotes ?? "")
    setChecklist({})
  }, [selected?.id])

  const copyValue = async (val?: string | null) => {
    if (!val) return
    try {
      await navigator.clipboard.writeText(val)
      setCopiedText(val)
      setTimeout(() => setCopiedText(null), 2000)
    } catch {
      // ignore clipboard errors
    }
  }

  const openDocument = async (doc: RecruiterVerificationDocumentDto) => {
    setLoadingDocId(doc.id)
    setFeedbackMsg(null)
    try {
      const access = await recruiterVerificationModerationApi.getDocumentAccess(doc.id, false)
      if (doc.contentType.startsWith("image/")) {
        setPreviewDoc({ doc, url: access.url })
      } else {
        window.open(access.url, "_blank", "noopener,noreferrer")
      }
    } catch (err) {
      setFeedbackMsg({ kind: "err", text: getErrorMessage(err) })
    } finally {
      setLoadingDocId(null)
    }
  }

  const handleApprove = async () => {
    if (!selected) return
    setSubmittingDecision(true)
    setFeedbackMsg(null)
    try {
      await recruiterVerificationModerationApi.reviewRequest(selected.id, {
        decision: "APPROVED",
        reviewNotes: reviewNotes.trim() || null,
        expectedVersion: selected.version,
      })
      setFeedbackMsg({
        kind: "ok",
        text: `Đã phê duyệt hồ sơ #${selected.id} và cấp dấu "${EMPLOYER_TYPE_META[selected.employerType].shortLabel} đã xác minh".`,
      })
      await loadQueue()
    } catch (err) {
      setFeedbackMsg({ kind: "err", text: getErrorMessage(err) })
    } finally {
      setSubmittingDecision(false)
    }
  }

  const handleDecisionWithReason = async (reason: string) => {
    if (!selected || !reasonModal) return
    setSubmittingDecision(true)
    setFeedbackMsg(null)
    try {
      await recruiterVerificationModerationApi.reviewRequest(selected.id, {
        decision: reasonModal.decision,
        reviewNotes: reviewNotes.trim() || null,
        rejectionReason: reason,
        expectedVersion: selected.version,
      })
      setFeedbackMsg({
        kind: "ok",
        text: `Đã cập nhật trạng thái hồ sơ #${selected.id} (${STATUS_META[reasonModal.decision].label}).`,
      })
      setReasonModal(null)
      await loadQueue()
    } catch (err) {
      setFeedbackMsg({ kind: "err", text: getErrorMessage(err) })
    } finally {
      setSubmittingDecision(false)
    }
  }

  const statusTabs = [
    { key: "PENDING_REVIEW", label: "Chờ duyệt", count: queue?.pendingCount ?? 0 },
    { key: "VERIFIED", label: "Đã xác minh", count: queue?.verifiedCount ?? 0 },
    { key: "CHANGES_REQUESTED", label: "Cần bổ sung", count: queue?.changesRequestedCount ?? 0 },
    { key: "REJECTED", label: "Từ chối", count: queue?.rejectedCount ?? 0 },
    { key: "REVOKED", label: "Đã thu hồi", count: queue?.revokedCount ?? 0 },
    { key: "ALL", label: "Tất cả", count: undefined },
  ]

  const checklistItems = useMemo(() => {
    if (!selected) return []
    if (selected.employerType === "INDIVIDUAL") {
      return [
        { key: "identity", label: "Đối chiếu họ tên người tuyển khớp CCCD / tài liệu định danh" },
        { key: "contact", label: "Đã liên hệ qua SĐT/Zalo hoặc kiểm tra tài khoản mạng xã hội thật" },
        { key: "purpose", label: "Nhu cầu công việc rõ ràng, địa điểm làm việc hợp lý cho sinh viên" },
      ]
    }
    if (selected.employerType === "HOUSEHOLD_STORE") {
      return [
        { key: "tax_or_map", label: "Đã tra cứu MST HKD (nếu có) hoặc kiểm tra Google Maps/Fanpage đúng địa chỉ" },
        { key: "storefront", label: "Ảnh biển hiệu / ĐKHKD khớp tên quán và địa chỉ nơi làm việc" },
        { key: "phone", label: "Đã liên hệ hotline/SĐT chủ quán xác nhận đang tuyển dụng" },
      ]
    }
    return [
      { key: "gov_portal", label: "Đã tra cứu MST trên dangkykinhdoanh.gov.vn / tracuunnt.gdt.gov.vn: Đang hoạt động" },
      { key: "legal_match", label: "Tên pháp lý, Địa chỉ trụ sở & Người đại diện pháp luật khớp kết quả tra cứu" },
      { key: "authority", label: "Xác nhận người nộp thuộc doanh nghiệp (email domain / CCCD / giấy ủy quyền / gọi hotline)" },
    ]
  }, [selected])

  const taxCode =
    selected?.employerType === "ENTERPRISE"
      ? selected.enterpriseTaxCode
      : selected?.employerType === "HOUSEHOLD_STORE"
        ? selected.householdTaxCode
        : null

  return (
    <ManagerShell
      active="verifications"
      title="Xác minh Nhà tuyển dụng"
      intro="Thẩm định thủ công hồ sơ Cá nhân / Hộ gia đình, Cửa hàng / Hộ kinh doanh và Doanh nghiệp qua thông tin liên hệ và cổng tra cứu nhà nước trước khi cấp dấu xác minh."
      bgClass="bg-[#f8f9fb]"
    >
      <div className="space-y-5">
        {/* Filter bar */}
        <div className="rounded-[20px] border border-line bg-white p-4 shadow-xs">
          <div className="flex flex-wrap items-center gap-2">
            {statusTabs.map((t) => {
              const active = statusFilter === t.key
              return (
                <button
                  key={t.key}
                  type="button"
                  onClick={() => {
                    setStatusFilter(t.key)
                    setPage(1)
                  }}
                  className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1.5 text-xs font-bold transition ${
                    active
                      ? "bg-navy text-white shadow-xs"
                      : "bg-[#f3f5f8] text-ink-soft hover:bg-[#e8ecf3] hover:text-navy"
                  }`}
                >
                  <span>{t.label}</span>
                  {t.count !== undefined && (
                    <span
                      className={`rounded-full px-1.5 py-0.5 text-[11px] ${
                        active ? "bg-white/20 text-white" : "bg-white text-navy"
                      }`}
                    >
                      {t.count}
                    </span>
                  )}
                </button>
              )
            })}
          </div>

          <div className="mt-3 flex flex-wrap items-center gap-3">
            <select
              value={typeFilter}
              onChange={(e) => {
                setTypeFilter(e.target.value)
                setPage(1)
              }}
              aria-label="Lọc theo loại hình nhà tuyển dụng"
              className="h-10 rounded-xl border border-line bg-paper px-3 text-sm font-medium text-navy outline-none focus:border-brand"
            >
              <option value="ALL">Tất cả loại hình</option>
              <option value="INDIVIDUAL">Cá nhân / Hộ gia đình</option>
              <option value="HOUSEHOLD_STORE">Cửa hàng / Hộ kinh doanh</option>
              <option value="ENTERPRISE">Doanh nghiệp / Công ty</option>
            </select>

            <div className="relative min-w-[240px] flex-1">
              <input
                type="search"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Tìm theo tên NTD, tên công ty/quán, MST, SĐT hoặc email..."
                className="h-10 w-full rounded-xl border border-line bg-paper px-3.5 text-sm outline-none focus:border-brand"
              />
            </div>

            <Button variant="ghost" onClick={() => void loadQueue()}>
              Làm mới
            </Button>
          </div>
        </div>

        {feedbackMsg && (
          <div
            role="status"
            className={`rounded-2xl px-4 py-3 text-sm font-semibold ${
              feedbackMsg.kind === "ok"
                ? "bg-mint text-[#12793a]"
                : "bg-[#fde7e3] text-[#b02a17]"
            }`}
          >
            {feedbackMsg.text}
          </div>
        )}

        {error && (
          <div role="alert" className="rounded-2xl bg-[#fde7e3] px-4 py-3 text-sm font-semibold text-[#b02a17]">
            {error}
          </div>
        )}

        {/* Split Queue + Detail */}
        <div className="grid gap-5 lg:grid-cols-[360px_1fr]">
          {/* Left queue list */}
          <div className="rounded-[20px] border border-line bg-white p-3 shadow-xs">
            <div className="mb-2 flex items-center justify-between px-2 pt-1 text-xs font-semibold text-ink-soft">
              <span>Danh sách hồ sơ ({queue?.totalCount ?? 0})</span>
              {loading && <span>Đang tải...</span>}
            </div>

            {!loading && (!queue || queue.items.length === 0) ? (
              <div className="rounded-2xl bg-paper px-4 py-10 text-center text-sm text-ink-soft">
                Không có hồ sơ nào phù hợp với bộ lọc hiện tại.
              </div>
            ) : (
              <div className="max-h-[72vh] space-y-2 overflow-y-auto pr-1">
                {queue?.items.map((item) => {
                  const isSel = item.id === selected?.id
                  const typeMeta = EMPLOYER_TYPE_META[item.employerType]
                  const stMeta = STATUS_META[item.status]
                  const headline =
                    item.legalCompanyName ||
                    item.storeName ||
                    item.companyName ||
                    item.contactPersonName

                  return (
                    <button
                      key={item.id}
                      type="button"
                      onClick={() => setSelectedId(item.id)}
                      className={`w-full rounded-2xl border p-3.5 text-left transition ${
                        isSel
                          ? "border-brand bg-[#f2f6ff] shadow-xs"
                          : "border-line bg-white hover:border-brand/40 hover:bg-paper"
                      }`}
                    >
                      <div className="flex items-start justify-between gap-2">
                        <div className="flex min-w-0 items-center gap-2.5">
                          <span
                            className={`grid size-9 shrink-0 place-items-center rounded-xl text-xs font-bold ${avatarTone(
                              item.recruiterId,
                            )}`}
                          >
                            {initials(headline)}
                          </span>
                          <div className="min-w-0">
                            <p className="truncate font-display text-sm font-bold text-navy">
                              {headline}
                            </p>
                            <p className="truncate text-xs text-ink-soft">
                              #{item.id} · {item.contactPersonName}
                            </p>
                          </div>
                        </div>
                        <span className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] font-bold ${stMeta.cls}`}>
                          {stMeta.label}
                        </span>
                      </div>

                      <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2 text-[11px]">
                        <span className={`rounded-md border px-2 py-0.5 font-semibold ${typeMeta.badgeCls}`}>
                          {typeMeta.shortLabel}
                        </span>
                        <span className="text-ink-soft">{formatDateTimeVi(item.submittedAtUtc)}</span>
                      </div>
                    </button>
                  )
                })}
              </div>
            )}
          </div>

          {/* Right detail panel */}
          <div className="rounded-[20px] border border-line bg-white p-6 shadow-xs">
            {!selected ? (
              <div className="py-16 text-center text-sm text-ink-soft">
                Chọn một hồ sơ ở danh sách bên trái để kiểm tra thông tin và phê duyệt.
              </div>
            ) : (
              <div className="space-y-6">
                {/* Header */}
                <div className="flex flex-wrap items-start justify-between gap-4 border-b border-line pb-4">
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <span
                        className={`rounded-full border px-3 py-0.5 text-xs font-bold ${
                          EMPLOYER_TYPE_META[selected.employerType].badgeCls
                        }`}
                      >
                        {EMPLOYER_TYPE_META[selected.employerType].label}
                      </span>
                      <span
                        className={`rounded-full px-3 py-0.5 text-xs font-bold ${
                          STATUS_META[selected.status].cls
                        }`}
                      >
                        {STATUS_META[selected.status].label}
                      </span>
                      {selected.hasEkycVerified && (
                        <span className="rounded-full bg-mint px-2.5 py-0.5 text-xs font-semibold text-[#12793a]">
                          CCCD đã định danh: {selected.citizenIdMaskedSnapshot || "Đã lưu"}
                        </span>
                      )}
                    </div>
                    <h3 className="mt-2 font-display text-xl font-bold text-navy">
                      {selected.legalCompanyName ||
                        selected.storeName ||
                        selected.companyName ||
                        selected.contactPersonName}
                    </h3>
                    <p className="mt-0.5 text-xs text-ink-soft">
                      Mã hồ sơ #{selected.id} · Nộp lúc {formatDateTimeVi(selected.submittedAtUtc)} · Tài khoản:{" "}
                      {selected.recruiterEmail || selected.recruiterId}
                    </p>
                  </div>
                </div>

                {/* Quick external verification tools */}
                <div className="rounded-2xl border border-[#d6e4ff] bg-[#f4f8ff] p-4">
                  <p className="text-xs font-bold uppercase tracking-wide text-brand">
                    Công cụ tra cứu & đối soát nhanh cho Manager
                  </p>
                  <div className="mt-2.5 flex flex-wrap items-center gap-2">
                    {taxCode && (
                      <>
                        <button
                          type="button"
                          onClick={() => void copyValue(taxCode)}
                          className="rounded-xl border border-brand/30 bg-white px-3 py-1.5 text-xs font-bold text-navy hover:bg-ice"
                        >
                          {copiedText === taxCode ? "✓ Đã sao chép MST" : `Sao chép MST: ${taxCode}`}
                        </button>
                        <a
                          href="https://dangkykinhdoanh.gov.vn/vn/Pages/Trangchu.aspx"
                          target="_blank"
                          rel="noopener noreferrer"
                          className="rounded-xl bg-brand px-3 py-1.5 text-xs font-bold text-white hover:bg-brand-dark"
                        >
                          Tra Cổng ĐKDN quốc gia ↗
                        </a>
                        <a
                          href="https://tracuunnt.gdt.gov.vn/tcnnt/mstdn.jsp"
                          target="_blank"
                          rel="noopener noreferrer"
                          className="rounded-xl border border-line bg-white px-3 py-1.5 text-xs font-bold text-navy hover:bg-paper"
                        >
                          Tra Tổng cục Thuế ↗
                        </a>
                      </>
                    )}
                    <a
                      href={`https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(
                        selected.workplaceAddress,
                      )}`}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="rounded-xl border border-line bg-white px-3 py-1.5 text-xs font-bold text-navy hover:bg-paper"
                    >
                      Kiểm tra địa chỉ trên Google Maps ↗
                    </a>
                    <a
                      href={`tel:${selected.contactPhone}`}
                      className="rounded-xl border border-line bg-white px-3 py-1.5 text-xs font-bold text-navy hover:bg-paper"
                    >
                      Gọi {selected.contactPhone}
                    </a>
                    {(selected.storefrontPublicUrl || selected.companyWebsiteUrl || selected.socialProfileUrl) && (
                      <a
                        href={
                          selected.storefrontPublicUrl ||
                          selected.companyWebsiteUrl ||
                          selected.socialProfileUrl ||
                          "#"
                        }
                        target="_blank"
                        rel="noopener noreferrer"
                        className="rounded-xl border border-line bg-white px-3 py-1.5 text-xs font-bold text-navy hover:bg-paper"
                      >
                        Mở kênh công khai ↗
                      </a>
                    )}
                  </div>
                </div>

                {/* Common contact section */}
                <div className="grid gap-4 sm:grid-cols-2">
                  <InfoBox label="Người phụ trách tuyển dụng" value={`${selected.contactPersonName} (${selected.contactPersonRole})`} />
                  <InfoBox label="Số điện thoại liên hệ" value={selected.contactPhone} />
                  <InfoBox label="Email liên hệ" value={selected.contactEmail} />
                  <InfoBox label="Địa chỉ làm việc thực tế" value={selected.workplaceAddress} />
                </div>

                {/* Group-specific details */}
                {selected.employerType === "INDIVIDUAL" && (
                  <div className="rounded-2xl border border-line bg-paper p-4">
                    <h4 className="font-display text-sm font-bold text-navy">
                      Thông tin Nhóm Cá nhân / Hộ gia đình
                    </h4>
                    <div className="mt-3 grid gap-3 sm:grid-cols-2">
                      <InfoBox label="Quan hệ với công việc" value={selected.relationToJob} />
                      <InfoBox label="CCCD (đã che)" value={selected.citizenIdMaskedSnapshot || "Chưa cung cấp số"} />
                      <InfoBox label="SĐT dự phòng" value={selected.backupContactPhone} />
                      <InfoBox label="Mạng xã hội" value={selected.socialProfileUrl} isLink />
                      <div className="sm:col-span-2">
                        <InfoBox label="Mô tả nhu cầu tuyển dụng" value={selected.recruitmentPurpose} />
                      </div>
                    </div>
                  </div>
                )}

                {selected.employerType === "HOUSEHOLD_STORE" && (
                  <div className="rounded-2xl border border-line bg-paper p-4">
                    <h4 className="font-display text-sm font-bold text-navy">
                      Thông tin Cửa hàng / Hộ kinh doanh cá thể
                    </h4>
                    <div className="mt-3 grid gap-3 sm:grid-cols-2">
                      <InfoBox label="Tên cửa hàng / biển hiệu" value={selected.storeName} />
                      <InfoBox label="Chủ quán / Quản lý" value={selected.ownerOrManagerName} />
                      <InfoBox label="Mã số thuế HKD / ĐKHKD" value={selected.householdTaxCode} />
                      <InfoBox label="Link Maps / Fanpage / Website" value={selected.storefrontPublicUrl} isLink />
                    </div>
                  </div>
                )}

                {selected.employerType === "ENTERPRISE" && (
                  <div className="rounded-2xl border border-line bg-paper p-4">
                    <h4 className="font-display text-sm font-bold text-navy">
                      Thông tin Pháp nhân Doanh nghiệp / Công ty
                    </h4>
                    <div className="mt-3 grid gap-3 sm:grid-cols-2">
                      <InfoBox label="Tên pháp lý theo ĐKDN" value={selected.legalCompanyName} />
                      <InfoBox label="Tên thương hiệu / viết tắt" value={selected.brandName} />
                      <InfoBox label="Mã số thuế / Mã số DN" value={selected.enterpriseTaxCode} />
                      <InfoBox label="Người đại diện pháp luật" value={selected.legalRepresentativeName} />
                      <InfoBox label="Địa chỉ trụ sở chính (ĐKDN)" value={selected.registeredHeadquartersAddress} />
                      <InfoBox label="Địa chỉ chi nhánh (nếu có)" value={selected.branchAddress} />
                      <InfoBox label="Website doanh nghiệp" value={selected.companyWebsiteUrl} isLink />
                    </div>
                  </div>
                )}

                {/* Uploaded Documents */}
                <div>
                  <h4 className="font-display text-sm font-bold text-navy">
                    Tài liệu minh chứng đính kèm ({selected.documents.length})
                  </h4>
                  {selected.documents.length === 0 ? (
                    <p className="mt-1.5 text-xs text-ink-soft">Không có tệp minh chứng đính kèm.</p>
                  ) : (
                    <div className="mt-2.5 grid gap-2.5 sm:grid-cols-2">
                      {selected.documents.map((doc) => (
                        <button
                          key={doc.id}
                          type="button"
                          onClick={() => void openDocument(doc)}
                          disabled={loadingDocId === doc.id}
                          className="flex items-center justify-between gap-3 rounded-xl border border-line bg-paper px-3.5 py-2.5 text-left hover:border-brand"
                        >
                          <div className="min-w-0">
                            <p className="truncate text-xs font-bold text-navy">
                              {DOC_TYPE_LABELS[doc.documentType] ?? doc.documentType}
                            </p>
                            <p className="truncate text-[11px] text-ink-soft">
                              {doc.originalFileName} · {formatBytes(doc.fileSizeBytes)}
                            </p>
                          </div>
                          <span className="shrink-0 text-xs font-bold text-brand">
                            {loadingDocId === doc.id ? "Đang mở..." : "Xem tệp ↗"}
                          </span>
                        </button>
                      ))}
                    </div>
                  )}
                </div>

                {/* Previous decision if reviewed */}
                {selected.reviewedAtUtc && (
                  <div className="rounded-2xl border border-line bg-paper p-4 text-xs">
                    <p className="font-bold text-navy">
                      Kết quả thẩm định ({formatDateTimeVi(selected.reviewedAtUtc)})
                    </p>
                    {selected.rejectionReason && (
                      <p className="mt-1 font-semibold text-[#b02a17]">
                        Lý do gửi NTD: {selected.rejectionReason}
                      </p>
                    )}
                    {selected.reviewNotes && (
                      <p className="mt-1 text-ink-soft">Ghi chú Manager: {selected.reviewNotes}</p>
                    )}
                  </div>
                )}

                {/* Manager verification checklist & actions */}
                {(selected.status === "PENDING_REVIEW" || selected.status === "VERIFIED") && (
                  <div className="space-y-4 border-t border-line pt-4">
                    {selected.status === "PENDING_REVIEW" && (
                      <div className="rounded-2xl border border-line bg-[#fafbfc] p-4">
                        <p className="text-xs font-bold text-navy">Checklist kiểm tra thủ công</p>
                        <div className="mt-2 space-y-2">
                          {checklistItems.map((item) => (
                            <label key={item.key} className="flex cursor-pointer items-start gap-2.5 text-xs text-ink">
                              <input
                                type="checkbox"
                                checked={Boolean(checklist[item.key])}
                                onChange={(e) =>
                                  setChecklist((prev) => ({ ...prev, [item.key]: e.target.checked }))
                                }
                                className="mt-0.5 size-4 rounded border-line accent-brand"
                              />
                              <span>{item.label}</span>
                            </label>
                          ))}
                        </div>
                      </div>
                    )}

                    <div>
                      <label className="mb-1.5 block text-xs font-bold text-navy">
                        Ghi chú thẩm định của Manager (lưu vết kiểm tra)
                      </label>
                      <textarea
                        rows={2}
                        value={reviewNotes}
                        onChange={(e) => setReviewNotes(e.target.value)}
                        placeholder="Ví dụ: Đã tra cứu dangkykinhdoanh.gov.vn thấy Đang hoạt động, đã gọi SĐT xác nhận..."
                        className="w-full rounded-xl border border-line bg-paper px-3.5 py-2.5 text-sm outline-none focus:border-brand"
                      />
                    </div>

                    <div className="flex flex-wrap items-center gap-2.5">
                      {selected.status === "PENDING_REVIEW" && (
                        <>
                          <Button
                            variant="primary"
                            disabled={submittingDecision}
                            onClick={() => setConfirmApproveOpen(true)}
                          >
                            {submittingDecision ? "Đang xử lý..." : "✓ Phê duyệt & Cấp dấu xác minh"}
                          </Button>
                          <Button
                            variant="ghost"
                            disabled={submittingDecision}
                            onClick={() =>
                              setReasonModal({
                                open: true,
                                decision: "CHANGES_REQUESTED",
                                title: "Yêu cầu Nhà tuyển dụng bổ sung thông tin",
                                hint: "Nêu rõ thông tin hoặc tài liệu cần bổ sung để NTD chỉnh sửa và gửi lại.",
                                confirmText: "Gửi yêu cầu bổ sung",
                              })
                            }
                          >
                            Yêu cầu bổ sung
                          </Button>
                          <Button
                            variant="ghost"
                            disabled={submittingDecision}
                            onClick={() =>
                              setReasonModal({
                                open: true,
                                decision: "REJECTED",
                                title: "Từ chối hồ sơ xác minh",
                                hint: "Nhập lý do từ chối cụ thể (VD: MST ngừng hoạt động, thông tin không khớp thực tế).",
                                confirmText: "Xác nhận từ chối",
                              })
                            }
                          >
                            Từ chối hồ sơ
                          </Button>
                        </>
                      )}

                      {selected.status === "VERIFIED" && (
                        <Button
                          variant="ghost"
                          disabled={submittingDecision}
                          onClick={() =>
                            setReasonModal({
                              open: true,
                              decision: "REVOKED",
                              title: "Thu hồi dấu xác minh Nhà tuyển dụng",
                              hint: "Nhập lý do thu hồi dấu xác minh (VD: DN ngừng hoạt động, có dấu hiệu giả mạo hoặc vi phạm chính sách).",
                              confirmText: "Thu hồi dấu xác minh",
                            })
                          }
                        >
                          Thu hồi dấu xác minh
                        </Button>
                      )}
                    </div>
                  </div>
                )}
              </div>
            )}
          </div>
        </div>
      </div>

      {/* Confirm approve modal */}
      {confirmApproveOpen && selected && (
        <ConfirmModal
          title={`Xác nhận phê duyệt hồ sơ #${selected.id}`}
          subtitle={`${selected.companyName} · ${EMPLOYER_TYPE_META[selected.employerType].label}`}
          description={`Hệ thống sẽ phê duyệt hồ sơ và cấp huy hiệu "${EMPLOYER_TYPE_META[selected.employerType].shortLabel} đã xác minh" cho nhà tuyển dụng này. Bạn chắc chắn muốn tiếp tục?`}
          confirm="Phê duyệt & Cấp dấu"
          tone="success"
          loading={submittingDecision}
          onClose={() => setConfirmApproveOpen(false)}
          onConfirm={async () => {
            await handleApprove()
            setConfirmApproveOpen(false)
          }}
        />
      )}

      {/* Reason modal */}
      {reasonModal && reasonModal.open && (
        <ReasonModal
          title={reasonModal.title}
          label={reasonModal.hint}
          confirm={reasonModal.confirmText}
          danger={reasonModal.decision === "REJECTED" || reasonModal.decision === "REVOKED"}
          onClose={() => setReasonModal(null)}
          onSubmit={(reason: string) => void handleDecisionWithReason(reason)}
        />
      )}

      {/* Image preview modal */}
      {previewDoc && (
        <div
          className="fixed inset-0 z-50 grid place-items-center bg-black/70 p-4"
          onClick={() => setPreviewDoc(null)}
        >
          <div
            className="max-h-[90vh] max-w-3xl overflow-hidden rounded-2xl bg-white p-4 shadow-xl"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="mb-3 flex items-center justify-between gap-4">
              <div>
                <p className="text-sm font-bold text-navy">
                  {DOC_TYPE_LABELS[previewDoc.doc.documentType] ?? previewDoc.doc.documentType}
                </p>
                <p className="text-xs text-ink-soft">{previewDoc.doc.originalFileName}</p>
              </div>
              <div className="flex items-center gap-2">
                <a
                  href={previewDoc.url}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="rounded-lg border border-line px-3 py-1.5 text-xs font-bold text-navy hover:bg-paper"
                >
                  Mở tab mới ↗
                </a>
                <button
                  type="button"
                  onClick={() => setPreviewDoc(null)}
                  className="rounded-lg bg-navy px-3 py-1.5 text-xs font-bold text-white"
                >
                  Đóng
                </button>
              </div>
            </div>
            <img
              src={previewDoc.url}
              alt={previewDoc.doc.originalFileName}
              className="max-h-[75vh] w-full rounded-xl object-contain bg-paper"
            />
          </div>
        </div>
      )}
    </ManagerShell>
  )
}

function InfoBox({
  label,
  value,
  isLink = false,
}: {
  label: string
  value?: string | null
  isLink?: boolean
}) {
  const display = value?.trim()
  return (
    <div>
      <span className="block text-[11px] font-semibold text-ink-soft">{label}</span>
      {!display ? (
        <span className="mt-0.5 block text-sm text-ink-soft">—</span>
      ) : isLink ? (
        <a
          href={display}
          target="_blank"
          rel="noopener noreferrer"
          className="mt-0.5 block break-all text-sm font-semibold text-brand hover:underline"
        >
          {display} ↗
        </a>
      ) : (
        <span className="mt-0.5 block break-words text-sm font-semibold text-navy">{display}</span>
      )}
    </div>
  )
}
