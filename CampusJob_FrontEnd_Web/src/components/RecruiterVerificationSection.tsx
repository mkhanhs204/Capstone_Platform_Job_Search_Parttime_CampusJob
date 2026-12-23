import { useCallback, useEffect, useRef, useState } from "react"
import { getErrorMessage, getValidationErrors } from "../api"
import {
  recruitersApi,
  type RecruiterEmployerType,
  type RecruiterVerificationDocumentType,
  type RecruiterVerificationRequestDto,
  type RecruiterVerificationSummaryDto,
} from "../api/recruiters"
import { Card, areaCls } from "./seeker"
import { ConfirmDialog } from "./ConfirmDialog"
import { useUnsavedChangesGuard } from "../utils/useUnsavedChangesGuard"
import { Button, Field } from "./ui"
import { ractions, useStore } from "../store"

export const EMPLOYER_TYPE_OPTIONS: Array<{
  type: RecruiterEmployerType
  title: string
  icon: string
  subtitle: string
  badgePreview: string
}> = [
  {
    type: "INDIVIDUAL",
    title: "Cá nhân / Hộ gia đình",
    icon: "🏠",
    subtitle: "Gia sư, trông trẻ, phụ việc gia đình, chăm sóc thú cưng...",
    badgePreview: "✓ Cá nhân đã xác minh",
  },
  {
    type: "HOUSEHOLD_STORE",
    title: "Cửa hàng / Hộ kinh doanh",
    icon: "☕",
    subtitle: "Quán cà phê, trà sữa, quán ăn, shop bán lẻ...",
    badgePreview: "✓ Cửa hàng / Hộ kinh doanh đã xác minh",
  },
  {
    type: "ENTERPRISE",
    title: "Doanh nghiệp / Công ty",
    icon: "🏢",
    subtitle: "Công ty TNHH, Cổ phần, văn phòng, agency, trung tâm...",
    badgePreview: "✓ Doanh nghiệp đã xác minh",
  },
]

const DOC_TYPE_OPTIONS: Array<{ value: RecruiterVerificationDocumentType; label: string }> = [
  { value: "BUSINESS_LICENSE", label: "Giấy ĐKDN / ĐKHKD" },
  { value: "STOREFRONT_PHOTO", label: "Ảnh biển hiệu / Cơ sở làm việc" },
  { value: "AUTHORIZATION_LETTER", label: "Giấy ủy quyền / Thẻ nhân viên HR" },
  { value: "REPRESENTATIVE_ID_CARD", label: "Giấy tờ định danh / CCCD" },
  { value: "OTHER_PROOF", label: "Tài liệu minh chứng khác" },
]

export const VERIFICATION_STATUS_META: Record<string, { label: string; cls: string }> = {
  UNVERIFIED: { label: "Chưa nộp hồ sơ", cls: "bg-[#f2f4f7] text-[#475467]" },
  PENDING_REVIEW: { label: "Đang chờ Quản lý thẩm định", cls: "bg-butter text-[#8a6a00]" },
  VERIFIED: { label: "Đã xác minh", cls: "bg-mint text-[#12793a]" },
  CHANGES_REQUESTED: { label: "Cần bổ sung thông tin", cls: "bg-[#fff1e6] text-[#b4531a]" },
  REJECTED: { label: "Bị từ chối", cls: "bg-[#fde7e3] text-[#b02a17]" },
  REVOKED: { label: "Đã thu hồi dấu", cls: "bg-[#fde7e3] text-[#8f1f10]" },
}

function defaultDocTypeFor(type: RecruiterEmployerType): RecruiterVerificationDocumentType {
  if (type === "INDIVIDUAL") return "REPRESENTATIVE_ID_CARD"
  if (type === "HOUSEHOLD_STORE") return "STOREFRONT_PHOTO"
  return "BUSINESS_LICENSE"
}

function isSameText(a?: string | null, b?: string | null): boolean {
  return (a ?? "").trim().toLowerCase() === (b ?? "").trim().toLowerCase()
}

export function RecruiterVerificationSection({
  employerType,
  companyName,
  companyAddress,
  companyWebsite,
  companyDesc,
  onRequestEditProfile,
  onEnsureProfileSaved,
  onSyncEmployerType,
}: {
  employerType: RecruiterEmployerType
  companyName: string
  companyAddress: string
  companyWebsite: string
  companyDesc: string
  onRequestEditProfile: () => void
  onEnsureProfileSaved?: () => Promise<boolean>
  onSyncEmployerType?: (t: RecruiterEmployerType) => void
}) {
  const { user, recruiter: r } = useStore()
  const [summary, setSummary] = useState<RecruiterVerificationSummaryDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [showForm, setShowForm] = useState(false)

  // Contact info for Manager cross-check
  const [contactPersonName, setContactPersonName] = useState(user?.name ?? "")
  const [contactPersonRole, setContactPersonRole] = useState("")
  const [contactPhone, setContactPhone] = useState(user?.phone ?? "")
  const [contactEmail, setContactEmail] = useState(user?.email ?? "")

  // Group 1: INDIVIDUAL
  const [relationToJob, setRelationToJob] = useState("")
  const [recruitmentPurpose, setRecruitmentPurpose] = useState(companyDesc)
  const [socialProfileUrl, setSocialProfileUrl] = useState(companyWebsite)
  const [backupContactPhone, setBackupContactPhone] = useState("")
  const [declaredCitizenId, setDeclaredCitizenId] = useState("")

  // Group 2: HOUSEHOLD_STORE
  const [contactIsOwner, setContactIsOwner] = useState(true)
  const [ownerOrManagerName, setOwnerOrManagerName] = useState("")
  const [householdTaxCode, setHouseholdTaxCode] = useState("")
  const [storefrontPublicUrl, setStorefrontPublicUrl] = useState(companyWebsite)

  // Group 3: ENTERPRISE
  const [sameLegalAsProfile, setSameLegalAsProfile] = useState(true)
  const [legalCompanyName, setLegalCompanyName] = useState(companyName)
  const [brandName, setBrandName] = useState("")
  const [enterpriseTaxCode, setEnterpriseTaxCode] = useState("")
  const [registeredHeadquartersAddress, setRegisteredHeadquartersAddress] = useState(companyAddress)
  const [contactIsLegalRep, setContactIsLegalRep] = useState(false)
  const [legalRepresentativeName, setLegalRepresentativeName] = useState("")

  const [files, setFiles] = useState<Array<{ file: File; documentType: RecruiterVerificationDocumentType }>>([])
  const [agreePrivacy, setAgreePrivacy] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const [confirmSubmitOpen, setConfirmSubmitOpen] = useState(false)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitSuccess, setSubmitSuccess] = useState<string | null>(null)

  const activeTypeMeta =
    EMPLOYER_TYPE_OPTIONS.find((x) => x.type === employerType) ?? EMPLOYER_TYPE_OPTIONS[1]

  const prefillFromRequest = useCallback(
    (req?: RecruiterVerificationRequestDto | null) => {
      if (!req) return
      const reqContactName = req.contactPersonName || user?.name || ""
      setContactPersonName(reqContactName)
      setContactPersonRole(req.contactPersonRole || "")
      setContactPhone(req.contactPhone || user?.phone || "")
      setContactEmail(req.contactEmail || user?.email || "")

      // Group 1
      setRelationToJob(req.relationToJob || "")
      setRecruitmentPurpose(req.recruitmentPurpose || companyDesc || "")
      setSocialProfileUrl(req.socialProfileUrl || companyWebsite || "")
      setBackupContactPhone(req.backupContactPhone || "")

      // Group 2
      const reqOwner = req.ownerOrManagerName || ""
      setOwnerOrManagerName(reqOwner)
      setContactIsOwner(!reqOwner || isSameText(reqOwner, reqContactName))
      setHouseholdTaxCode(req.householdTaxCode || "")
      setStorefrontPublicUrl(req.storefrontPublicUrl || companyWebsite || "")

      // Group 3
      const reqLegalName = req.legalCompanyName || companyName || ""
      const reqHqAddr = req.registeredHeadquartersAddress || companyAddress || ""
      setLegalCompanyName(reqLegalName)
      setBrandName(req.brandName || "")
      setEnterpriseTaxCode(req.enterpriseTaxCode || "")
      setRegisteredHeadquartersAddress(reqHqAddr)
      setSameLegalAsProfile(
        (!reqLegalName || isSameText(reqLegalName, companyName)) &&
          (!reqHqAddr || isSameText(reqHqAddr, companyAddress)) &&
          !req.brandName,
      )
      const reqRep = req.legalRepresentativeName || ""
      setLegalRepresentativeName(reqRep)
      setContactIsLegalRep(Boolean(reqRep) && isSameText(reqRep, reqContactName))
    },
    [companyAddress, companyDesc, companyName, companyWebsite, user?.email, user?.name, user?.phone],
  )

  const prefillRef = useRef(prefillFromRequest)
  prefillRef.current = prefillFromRequest
  const syncTypeRef = useRef(onSyncEmployerType)
  syncTypeRef.current = onSyncEmployerType
  const maskedRef = useRef(r.company.citizenIdMasked)
  maskedRef.current = r.company.citizenIdMasked

  const loadVerification = useCallback(async () => {
    const token = localStorage.getItem("cjs_access_token")
    if (!token) {
      setLoading(false)
      return
    }
    setLoading(true)
    try {
      const data = await recruitersApi.getMyVerification()
      setSummary(data)
      ractions.company({
        verified: data.isVerified,
        employerType: data.employerType ?? null,
        verificationStatus: data.verificationStatus,
        verifiedEmployerType: data.verifiedEmployerType ?? null,
        verifiedBadgeLabel: data.verifiedBadgeLabel ?? null,
        verifiedTaxCode: data.verifiedTaxCode ?? null,
        verifiedAtUtc: data.verifiedAtUtc ?? null,
        citizenIdMasked: data.citizenIdMasked ?? maskedRef.current ?? null,
      })

      if (data.latestRequest) {
        prefillRef.current(data.latestRequest)
        syncTypeRef.current?.(data.latestRequest.employerType)
      }

      const st = data.latestRequest?.status ?? data.verificationStatus
      setShowForm(st === "UNVERIFIED" || st === "CHANGES_REQUESTED" || st === "REJECTED" || st === "REVOKED")
    } catch {
      // Keep UI usable if API temporarily unavailable
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    void loadVerification()
  }, [loadVerification])

  useEffect(() => {
    setFieldErrors({})
    setSubmitError(null)
  }, [employerType])

  // Keep user contact defaults hydrated if store loads slightly after mount
  useEffect(() => {
    if (!contactPersonName && user?.name) setContactPersonName(user.name)
    if (!contactPhone && user?.phone) setContactPhone(user.phone)
    if (!contactEmail && user?.email) setContactEmail(user.email)
  }, [contactEmail, contactPersonName, contactPhone, user?.email, user?.name, user?.phone])

  // Inherit non-empty profile fields when verification fields haven't been customized yet
  useEffect(() => {
    if (companyWebsite && !socialProfileUrl) setSocialProfileUrl(companyWebsite)
    if (companyWebsite && !storefrontPublicUrl) setStorefrontPublicUrl(companyWebsite)
    if (companyDesc && !recruitmentPurpose) setRecruitmentPurpose(companyDesc)
    if (sameLegalAsProfile) {
      setLegalCompanyName(companyName)
      setRegisteredHeadquartersAddress(companyAddress)
    }
  }, [companyAddress, companyDesc, companyName, companyWebsite, recruitmentPurpose, sameLegalAsProfile, socialProfileUrl, storefrontPublicUrl])

  const onAddFiles = (ev: React.ChangeEvent<HTMLInputElement>) => {
    const selected = Array.from(ev.target.files ?? [])
    if (selected.length === 0) return
    const next = [...files]
    for (const file of selected) {
      if (next.length >= 5) break
      next.push({ file, documentType: defaultDocTypeFor(employerType) })
    }
    setFiles(next)
    ev.target.value = ""
  }

  const openDocument = async (documentId: number) => {
    try {
      const access = await recruitersApi.getMyVerificationDocumentAccess(documentId, false)
      window.open(access.url, "_blank", "noopener,noreferrer")
    } catch (err) {
      setSubmitError(getErrorMessage(err))
    }
  }

  const hasBasicProfile = Boolean(companyName.trim() && companyAddress.trim())
  const existingCitizenIdMasked = summary?.citizenIdMasked || r.company.citizenIdMasked || null

  const [hasUserEdited, setHasUserEdited] = useState(false)
  const originalDraft = useRef<string | null>(null)
  const draftSnapshot = JSON.stringify([
    contactPersonName, contactPersonRole, contactPhone, contactEmail, relationToJob,
    recruitmentPurpose, socialProfileUrl, backupContactPhone, declaredCitizenId,
    contactIsOwner, ownerOrManagerName, householdTaxCode, storefrontPublicUrl,
    sameLegalAsProfile, legalCompanyName, brandName, enterpriseTaxCode,
    registeredHeadquartersAddress, contactIsLegalRep, legalRepresentativeName, agreePrivacy,
  ])

  useEffect(() => {
    if (loading || !showForm) {
      originalDraft.current = null
      setHasUserEdited(false)
    } else if (!hasUserEdited) {
      // Keep baseline synced with auto-inherited profile fields until the user actually edits the verification form
      originalDraft.current = draftSnapshot
    }
  }, [draftSnapshot, hasUserEdited, loading, showForm])

  useUnsavedChangesGuard(
    showForm && !loading && !submitting &&
    (files.length > 0 || (hasUserEdited && originalDraft.current !== null && originalDraft.current !== draftSnapshot)),
  )

  const submitForm = async (ev: React.FormEvent) => {
    ev.preventDefault()
    setFieldErrors({})
    setSubmitError(null)
    setSubmitSuccess(null)

    if (!hasBasicProfile) {
      setSubmitError("Vui lòng điền Tên đơn vị và Địa chỉ làm việc ở tab Hồ sơ hiển thị trước khi gửi xác minh.")
      return
    }

    if (!agreePrivacy) {
      setFieldErrors({ agreeprivacypolicy: "Bạn cần đồng ý điều khoản xử lý dữ liệu để gửi hồ sơ." })
      return
    }

    setConfirmSubmitOpen(true)
  }

  const executeSubmitVerification = async () => {
    setConfirmSubmitOpen(false)
    setSubmitting(true)
    try {
      // Ensure any unsaved edits in Tab 1 (name, address, website, employerType) are saved cleanly to DB first
      if (onEnsureProfileSaved) {
        const profileOk = await onEnsureProfileSaved()
        if (!profileOk) {
          setSubmitting(false)
          setSubmitError("Không thể đồng bộ Hồ sơ công khai. Vui lòng kiểm tra lại thông tin ở tab Hồ sơ hiển thị.")
          return
        }
      }

      const trimmedName = companyName.trim()
      const trimmedAddress = companyAddress.trim()
      const trimmedWebsite = companyWebsite.trim()

      const effectiveLegalName = sameLegalAsProfile ? trimmedName : legalCompanyName.trim()
      const effectiveHqAddress = sameLegalAsProfile ? trimmedAddress : registeredHeadquartersAddress.trim()
      const effectiveBrandName = sameLegalAsProfile
        ? undefined
        : brandName.trim() || (isSameText(trimmedName, effectiveLegalName) ? undefined : trimmedName)
      const effectiveOwnerName = contactIsOwner ? contactPersonName.trim() : ownerOrManagerName.trim()
      const effectiveLegalRep = contactIsLegalRep ? contactPersonName.trim() : legalRepresentativeName.trim()

      const created = await recruitersApi.submitVerification({
        employerType,
        agreePrivacyPolicy: agreePrivacy,
        contactPersonName: contactPersonName.trim(),
        contactPersonRole: contactPersonRole.trim(),
        contactPhone: contactPhone.trim(),
        contactEmail: contactEmail.trim(),
        workplaceAddress: trimmedAddress,
        relationToJob: employerType === "INDIVIDUAL" ? relationToJob.trim() : undefined,
        recruitmentPurpose: employerType === "INDIVIDUAL" ? recruitmentPurpose.trim() : undefined,
        socialProfileUrl:
          employerType === "INDIVIDUAL"
            ? (socialProfileUrl.trim() || trimmedWebsite || undefined)
            : undefined,
        backupContactPhone:
          employerType === "INDIVIDUAL" ? (backupContactPhone.trim() || undefined) : undefined,
        declaredCitizenId:
          employerType === "INDIVIDUAL" && !existingCitizenIdMasked
            ? (declaredCitizenId.trim() || undefined)
            : undefined,
        storeName: employerType === "HOUSEHOLD_STORE" ? trimmedName : undefined,
        ownerOrManagerName: employerType === "HOUSEHOLD_STORE" ? effectiveOwnerName : undefined,
        householdTaxCode:
          employerType === "HOUSEHOLD_STORE" ? (householdTaxCode.trim() || undefined) : undefined,
        storefrontPublicUrl:
          employerType === "HOUSEHOLD_STORE"
            ? (storefrontPublicUrl.trim() || trimmedWebsite || undefined)
            : undefined,
        legalCompanyName: employerType === "ENTERPRISE" ? effectiveLegalName : undefined,
        brandName: employerType === "ENTERPRISE" ? effectiveBrandName : undefined,
        enterpriseTaxCode: employerType === "ENTERPRISE" ? enterpriseTaxCode.trim() : undefined,
        registeredHeadquartersAddress:
          employerType === "ENTERPRISE" ? effectiveHqAddress : undefined,
        branchAddress:
          employerType === "ENTERPRISE" && effectiveHqAddress && !isSameText(trimmedAddress, effectiveHqAddress)
            ? trimmedAddress
            : undefined,
        legalRepresentativeName: employerType === "ENTERPRISE" ? effectiveLegalRep : undefined,
        companyWebsiteUrl:
          employerType === "ENTERPRISE" ? (trimmedWebsite || undefined) : undefined,
        documents: files,
      })
      setFiles([])
      setHasUserEdited(false)
      setSubmitSuccess(
        `Đã gửi hồ sơ xác minh #${created.id}. Quản lý sẽ đối soát thông tin và thông báo ngay khi duyệt.`,
      )
      setShowForm(false)
      await loadVerification()
    } catch (err) {
      const valErrs = getValidationErrors(err)
      if (Object.keys(valErrs).length > 0) {
        setFieldErrors(valErrs)
      } else {
        setSubmitError(getErrorMessage(err))
      }
    } finally {
      setSubmitting(false)
    }
  }

  const latest = summary?.latestRequest
  const activeStatus = latest?.status ?? summary?.verificationStatus ?? "UNVERIFIED"
  const badgeMeta = VERIFICATION_STATUS_META[activeStatus] ?? VERIFICATION_STATUS_META.UNVERIFIED

  return (
    <Card
      title="Đăng ký Xác minh Nhà tuyển dụng (Duyệt thủ công bởi Quản lý)"
      aside={
        <span className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1 text-xs font-bold ${badgeMeta.cls}`}>
          {summary?.isVerified
            ? `✓ ${summary.verifiedBadgeLabel || "Đã xác minh"}`
            : badgeMeta.label}
        </span>
      }
    >
      {loading ? (
        <div className="space-y-3 py-4 animate-pulse">
          <div className="h-12 rounded-xl bg-mist/70" />
          <div className="h-24 rounded-xl bg-mist/50" />
        </div>
      ) : (
        <div className="space-y-5">
          {/* Explainer */}
          <div className="rounded-2xl border border-[#d6e4ff] bg-[#f4f8ff] p-4 text-xs leading-relaxed text-navy">
            <p className="font-bold text-brand">Quy trình thẩm định thủ công bởi Quản lý</p>
            <p className="mt-1 text-ink">
              Sau khi Quản lý đối soát thông tin liên hệ hoặc tra cứu trên cổng thông tin nhà nước (
              <strong>dangkykinhdoanh.gov.vn</strong> / <strong>tracuunnt.gdt.gov.vn</strong>), tài khoản của bạn sẽ được gắn{" "}
              <strong>{activeTypeMeta.badgePreview}</strong> trên mọi tin tuyển dụng.
            </p>
          </div>

          {submitSuccess && (
            <div role="status" className="rounded-2xl bg-mint px-4 py-3 text-sm font-semibold text-[#12793a]">
              {submitSuccess}
            </div>
          )}

          {/* Status banners */}
          {summary?.isVerified && (
            <div className="rounded-2xl border border-emerald-200 bg-emerald-50/70 p-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div>
                  <span className="inline-flex items-center gap-1.5 rounded-full bg-mint px-3 py-1 text-xs font-bold text-[#12793a]">
                    ✓ {summary.verifiedBadgeLabel || "Đã xác minh"}
                  </span>
                  <p className="mt-2 text-sm font-bold text-navy">
                    Tài khoản của bạn đang hiển thị dấu xác minh uy tín công khai cho ứng viên.
                  </p>
                  <p className="mt-0.5 text-xs text-ink-soft">
                    {summary.verifiedTaxCode ? `MST đã xác thực: ${summary.verifiedTaxCode} · ` : ""}
                    {summary.verifiedAtUtc
                      ? `Duyệt lúc ${new Date(summary.verifiedAtUtc).toLocaleString("vi-VN")}`
                      : ""}
                  </p>
                </div>
                {activeStatus !== "PENDING_REVIEW" && !showForm && (
                  <Button variant="ghost" onClick={() => setShowForm(true)}>
                    Cập nhật hồ sơ xác minh
                  </Button>
                )}
              </div>
            </div>
          )}

          {latest?.status === "PENDING_REVIEW" && (
            <div className="rounded-2xl border border-amber-200 bg-amber-50/70 p-4 text-sm">
              <p className="font-bold text-[#8a6a00]">
                ⏳ Hồ sơ #{latest.id} đang chờ Quản lý kiểm tra & phê duyệt
              </p>
              <p className="mt-1 text-xs text-ink">
                Loại hình: <strong>{EMPLOYER_TYPE_OPTIONS.find((x) => x.type === latest.employerType)?.title}</strong> · Gửi lúc{" "}
                {new Date(latest.submittedAtUtc).toLocaleString("vi-VN")} · Người liên hệ: {latest.contactPersonName} (
                {latest.contactPhone}).
              </p>
            </div>
          )}

          {latest &&
            (latest.status === "CHANGES_REQUESTED" ||
              latest.status === "REJECTED" ||
              latest.status === "REVOKED") && (
              <div className="rounded-2xl border border-rose-200 bg-[#fde7e3]/70 p-4 text-sm">
                <p className="font-bold text-[#b02a17]">
                  {latest.status === "CHANGES_REQUESTED"
                    ? `⚠ Hồ sơ #${latest.id} cần bổ sung thông tin`
                    : latest.status === "REVOKED"
                      ? `⚠ Dấu xác minh từ hồ sơ #${latest.id} đã bị thu hồi`
                      : `✕ Hồ sơ #${latest.id} chưa được duyệt`}
                </p>
                {latest.rejectionReason && (
                  <p className="mt-1 text-xs font-semibold text-[#8f1f10]">
                    Phản hồi từ Quản lý: {latest.rejectionReason}
                  </p>
                )}
              </div>
            )}

          {/* Unified Form (inherits basic info from Profile tab — no duplicate inputs!) */}
          {showForm && activeStatus !== "PENDING_REVIEW" && (
            <form
              onSubmit={submitForm}
              onInput={() => setHasUserEdited(true)}
              onChange={() => setHasUserEdited(true)}
              noValidate
              className="space-y-5 rounded-2xl border border-line bg-paper/50 p-5"
            >
              {submitError && (
                <div role="alert" className="rounded-2xl bg-[#fde7e3] px-4 py-3 text-sm font-semibold text-[#b02a17]">
                  {submitError}
                </div>
              )}

              {/* Inherited summary strip from Profile tab */}
              <div
                className={`rounded-2xl border p-4 text-xs ${
                  hasBasicProfile
                    ? "border-line bg-white"
                    : "border-amber-300 bg-amber-50/70"
                }`}
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="font-bold text-navy">
                    Thông tin công khai đang áp dụng ({activeTypeMeta.icon} {activeTypeMeta.title})
                  </span>
                  <button
                    type="button"
                    onClick={onRequestEditProfile}
                    className="font-bold text-brand hover:underline cursor-pointer"
                  >
                    ✎ Sửa ở tab Hồ sơ hiển thị
                  </button>
                </div>

                {hasBasicProfile ? (
                  <dl className="mt-2.5 grid gap-2 sm:grid-cols-3 text-xs">
                    <div>
                      <dt className="text-ink-soft">Tên đơn vị / hiển thị</dt>
                      <dd className="font-semibold text-navy">{companyName.trim()}</dd>
                    </div>
                    <div>
                      <dt className="text-ink-soft">Địa chỉ làm việc thực tế</dt>
                      <dd className="font-semibold text-navy">{companyAddress.trim()}</dd>
                    </div>
                    <div>
                      <dt className="text-ink-soft">Website / Link công khai</dt>
                      <dd className="font-semibold text-navy truncate">
                        {companyWebsite.trim() || "Chưa khai báo"}
                      </dd>
                    </div>
                  </dl>
                ) : (
                  <div className="mt-2 flex flex-wrap items-center justify-between gap-3">
                    <p className="text-amber-900 font-medium">
                      Bạn chưa nhập Tên đơn vị hoặc Địa chỉ làm việc ở tab Hồ sơ hiển thị.
                    </p>
                    <Button type="button" variant="ghost" onClick={onRequestEditProfile}>
                      ← Điền Hồ sơ công khai ngay
                    </Button>
                  </div>
                )}
              </div>

              {/* Step 1: Contact Person Info */}
              <div className="space-y-4 rounded-2xl border border-line bg-white p-4">
                <p className="text-sm font-bold text-navy">
                  1. Thông tin người phụ trách đối soát (Quản lý liên hệ xác minh)
                </p>
                <div className="grid gap-4 sm:grid-cols-2">
                  <Field
                    label="Họ và tên người phụ trách tuyển dụng *"
                    placeholder="VD: Nguyễn Văn An"
                    value={contactPersonName}
                    onChange={(ev) => setContactPersonName(ev.target.value)}
                    error={fieldErrors.contactpersonname}
                  />
                  <Field
                    label="Vai trò / Chức vụ *"
                    placeholder={
                      employerType === "INDIVIDUAL"
                        ? "VD: Phụ huynh / Chủ nhà"
                        : employerType === "HOUSEHOLD_STORE"
                          ? "VD: Chủ quán / Quản lý cửa hàng"
                          : "VD: Giám đốc / Chuyên viên HR"
                    }
                    value={contactPersonRole}
                    onChange={(ev) => setContactPersonRole(ev.target.value)}
                    error={fieldErrors.contactpersonrole}
                  />
                  <Field
                    label="Số điện thoại xác minh (ưu tiên có Zalo) *"
                    placeholder="VD: 0912345678"
                    value={contactPhone}
                    onChange={(ev) => setContactPhone(ev.target.value)}
                    error={fieldErrors.contactphone}
                  />
                  <Field
                    label="Email liên hệ *"
                    placeholder={
                      employerType === "ENTERPRISE"
                        ? "Ưu tiên email tên miền công ty (vd: hr@congty.vn)"
                        : "VD: example@gmail.com"
                    }
                    value={contactEmail}
                    onChange={(ev) => setContactEmail(ev.target.value)}
                    error={fieldErrors.contactemail}
                  />
                </div>
              </div>

              {/* Step 2: Type-specific additional verification fields (no duplicate name/address/website) */}
              {employerType === "INDIVIDUAL" && (
                <div className="space-y-4 rounded-2xl border border-line bg-white p-4">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <p className="text-sm font-bold text-navy">
                      2. Thông tin xác minh Cá nhân / Hộ gia đình
                    </p>
                    {existingCitizenIdMasked && (
                      <span className="rounded-full bg-mint px-2.5 py-0.5 text-[11px] font-bold text-[#12793a]">
                        ✓ Đã lưu CCCD: {existingCitizenIdMasked}
                      </span>
                    )}
                  </div>
                  <div className="grid gap-4 sm:grid-cols-2">
                    <Field
                      label="Mối quan hệ với công việc tuyển dụng *"
                      placeholder="VD: Phụ huynh tìm gia sư cho con lớp 8"
                      value={relationToJob}
                      onChange={(ev) => setRelationToJob(ev.target.value)}
                      error={fieldErrors.relationtojob}
                    />
                    {!existingCitizenIdMasked && (
                      <Field
                        label="Số CCCD 12 số (hoặc đính kèm ảnh giấy tờ bên dưới)"
                        placeholder="Nhập 12 chữ số CCCD"
                        maxLength={12}
                        value={declaredCitizenId}
                        onChange={(ev) => setDeclaredCitizenId(ev.target.value.replace(/\D/g, ""))}
                        error={fieldErrors.declaredcitizenid}
                        hint="Mã hóa HMAC/AES, chỉ phục vụ chống mạo danh"
                      />
                    )}
                    <Field
                      label="Số điện thoại dự phòng (không bắt buộc)"
                      placeholder="VD: 0987654321"
                      value={backupContactPhone}
                      onChange={(ev) => setBackupContactPhone(ev.target.value)}
                      error={fieldErrors.backupcontactphone}
                    />
                    {!companyWebsite.trim() && (
                      <Field
                        label="Link Facebook / Zalo / LinkedIn (không bắt buộc)"
                        placeholder="https://facebook.com/..."
                        value={socialProfileUrl}
                        onChange={(ev) => setSocialProfileUrl(ev.target.value)}
                        error={fieldErrors.socialprofileurl}
                      />
                    )}
                    <label className="block sm:col-span-2">
                      <span className="mb-1.5 block text-sm font-semibold">
                        Nhu cầu & tính chất công việc cần tuyển *
                      </span>
                      <textarea
                        rows={3}
                        placeholder="Mô tả ngắn gọn công việc tại hộ gia đình (10–1000 ký tự) để Quản lý đối soát..."
                        value={recruitmentPurpose}
                        onChange={(ev) => setRecruitmentPurpose(ev.target.value)}
                        className={areaCls}
                      />
                      {fieldErrors.recruitmentpurpose && (
                        <span className="mt-1 block text-xs text-danger">{fieldErrors.recruitmentpurpose}</span>
                      )}
                    </label>
                  </div>
                </div>
              )}

              {employerType === "HOUSEHOLD_STORE" && (
                <div className="space-y-4 rounded-2xl border border-line bg-white p-4">
                  <p className="text-sm font-bold text-navy">
                    2. Thông tin kiểm chứng Cửa hàng / Hộ kinh doanh
                  </p>
                  <p className="text-xs text-ink-soft">
                    Tên cửa hàng (<strong>{companyName.trim() || "—"}</strong>) và địa chỉ được lấy trực tiếp từ Hồ sơ công khai. Vui lòng cung cấp thêm ít nhất 1 kênh kiểm chứng (MST HKD, link Google Maps/Fanpage hoặc ảnh biển hiệu/ĐKHKD).
                  </p>

                  <label className="flex cursor-pointer items-center gap-2.5 text-xs font-semibold text-navy">
                    <input
                      type="checkbox"
                      checked={contactIsOwner}
                      onChange={(ev) => setContactIsOwner(ev.target.checked)}
                      className="size-4 rounded border-line accent-brand"
                    />
                    <span>Người phụ trách ở Mục 1 chính là Chủ cửa hàng / Quản lý trực tiếp</span>
                  </label>

                  <div className="grid gap-4 sm:grid-cols-2">
                    {!contactIsOwner && (
                      <Field
                        label="Họ tên Chủ cửa hàng / Quản lý trực tiếp *"
                        placeholder="VD: Trần Văn Bình"
                        value={ownerOrManagerName}
                        onChange={(ev) => setOwnerOrManagerName(ev.target.value)}
                        error={fieldErrors.ownerormanagername}
                      />
                    )}
                    <Field
                      label="Mã số thuế HKD / Số GCN ĐKHKD (nếu có)"
                      placeholder="10 chữ số (tra tracuunnt.gdt.gov.vn)"
                      value={householdTaxCode}
                      onChange={(ev) => setHouseholdTaxCode(ev.target.value)}
                      error={fieldErrors.householdtaxcode}
                    />
                    <Field
                      label="Link Google Maps / Fanpage / ShopeeFood (nếu khác Website)"
                      placeholder="https://maps.google.com/... hoặc https://facebook.com/..."
                      value={storefrontPublicUrl}
                      onChange={(ev) => setStorefrontPublicUrl(ev.target.value)}
                      error={fieldErrors.storefrontpublicurl}
                    />
                  </div>
                </div>
              )}

              {employerType === "ENTERPRISE" && (
                <div className="space-y-4 rounded-2xl border border-line bg-white p-4">
                  <p className="text-sm font-bold text-navy">
                    2. Thông tin Pháp nhân Doanh nghiệp / Công ty
                  </p>
                  <p className="text-xs text-ink-soft">
                    Quản lý sẽ tra cứu Mã số thuế trên Cổng ĐKDN quốc gia (<strong>dangkykinhdoanh.gov.vn</strong>) để xác thực trạng thái hoạt động.
                  </p>

                  <div className="grid gap-4 sm:grid-cols-2">
                    <Field
                      label="Mã số thuế / Mã số doanh nghiệp *"
                      placeholder="10 hoặc 13 chữ số (VD: 0109998888)"
                      value={enterpriseTaxCode}
                      onChange={(ev) => setEnterpriseTaxCode(ev.target.value)}
                      error={fieldErrors.enterprisetaxcode}
                    />
                    <div>
                      {!contactIsLegalRep && (
                        <Field
                          label="Người đại diện pháp luật (theo ĐKDN) *"
                          placeholder="VD: Nguyễn Minh Anh"
                          value={legalRepresentativeName}
                          onChange={(ev) => setLegalRepresentativeName(ev.target.value)}
                          error={fieldErrors.legalrepresentativename}
                        />
                      )}
                      {contactIsLegalRep && (
                        <div className="rounded-xl border border-line bg-paper px-3.5 py-2.5 text-xs">
                          <span className="block text-ink-soft">Người đại diện pháp luật (theo ĐKDN)</span>
                          <span className="font-bold text-navy">{contactPersonName || "Theo Mục 1"}</span>
                        </div>
                      )}
                      <label className="mt-2 flex cursor-pointer items-center gap-2 text-xs text-ink-soft">
                        <input
                          type="checkbox"
                          checked={contactIsLegalRep}
                          onChange={(ev) => setContactIsLegalRep(ev.target.checked)}
                          className="size-3.5 rounded border-line accent-brand"
                        />
                        <span>Tôi chính là Người đại diện pháp luật</span>
                      </label>
                    </div>
                  </div>

                  <label className="flex cursor-pointer items-center gap-2.5 text-xs font-semibold text-navy">
                    <input
                      type="checkbox"
                      checked={sameLegalAsProfile}
                      onChange={(ev) => setSameLegalAsProfile(ev.target.checked)}
                      className="size-4 rounded border-line accent-brand"
                    />
                    <span>Tên pháp lý đầy đủ và Trụ sở chính trên ĐKDN giống thông tin ở Hồ sơ công khai</span>
                  </label>

                  {!sameLegalAsProfile && (
                    <div className="grid gap-4 sm:grid-cols-2 rounded-xl border border-dashed border-line bg-paper/60 p-3.5">
                      <Field
                        label="Tên pháp lý đầy đủ (theo ĐKDN) *"
                        placeholder="VD: Công ty TNHH Giải pháp Công nghệ ABC"
                        value={legalCompanyName}
                        onChange={(ev) => setLegalCompanyName(ev.target.value)}
                        error={fieldErrors.legalcompanyname}
                      />
                      <Field
                        label="Tên thương hiệu / Viết tắt (nếu khác)"
                        placeholder="VD: ABC Tech"
                        value={brandName}
                        onChange={(ev) => setBrandName(ev.target.value)}
                      />
                      <div className="sm:col-span-2">
                        <Field
                          label="Địa chỉ trụ sở chính (theo ĐKDN) *"
                          placeholder="Địa chỉ ghi trên Giấy chứng nhận đăng ký doanh nghiệp"
                          value={registeredHeadquartersAddress}
                          onChange={(ev) => setRegisteredHeadquartersAddress(ev.target.value)}
                          error={fieldErrors.registeredheadquartersaddress}
                        />
                      </div>
                    </div>
                  )}
                </div>
              )}

              {/* Step 3: Upload Proofs */}
              <div className="space-y-3 rounded-2xl border border-line bg-white p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <p className="text-sm font-bold text-navy">
                      3. Tài liệu minh chứng đính kèm (JPG, PNG, WEBP, PDF — tối đa 5 tệp, 5MB/tệp)
                    </p>
                    <p className="text-xs text-ink-soft">
                      {employerType === "INDIVIDUAL"
                        ? "Ảnh giấy tờ định danh / CCCD (nếu không nhập số CCCD ở trên)."
                        : employerType === "HOUSEHOLD_STORE"
                          ? "Ảnh mặt tiền/biển hiệu cửa hàng rõ địa chỉ hoặc Giấy ĐKHKD."
                          : "Tải Giấy ĐKDN hoặc Giấy xác nhận nhân sự/Ủy quyền (bắt buộc nếu dùng Gmail/email cá nhân và không phải người đại diện pháp luật)."}
                    </p>
                  </div>
                  <label className="cursor-pointer rounded-xl bg-ice px-3.5 py-2 text-xs font-bold text-brand hover:bg-brand hover:text-white">
                    + Chọn tệp minh chứng
                    <input
                      type="file"
                      multiple
                      accept="image/jpeg,image/png,image/webp,application/pdf"
                      onChange={onAddFiles}
                      className="hidden"
                    />
                  </label>
                </div>

                {fieldErrors.documents && (
                  <p className="text-xs font-semibold text-danger">{fieldErrors.documents}</p>
                )}

                {files.length > 0 && (
                  <div className="space-y-2">
                    {files.map((item, idx) => (
                      <div
                        key={`${item.file.name}-${idx}`}
                        className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-line bg-paper px-3 py-2 text-xs"
                      >
                        <span className="truncate font-semibold text-navy">{item.file.name}</span>
                        <div className="flex items-center gap-2">
                          <select
                            value={item.documentType}
                            onChange={(ev) => {
                              const val = ev.target.value as RecruiterVerificationDocumentType
                              setFiles((prev) =>
                                prev.map((x, i) => (i === idx ? { ...x, documentType: val } : x)),
                              )
                            }}
                            className="rounded-lg border border-line bg-white px-2 py-1 text-xs"
                          >
                            {DOC_TYPE_OPTIONS.map((opt) => (
                              <option key={opt.value} value={opt.value}>
                                {opt.label}
                              </option>
                            ))}
                          </select>
                          <button
                            type="button"
                            onClick={() => setFiles((prev) => prev.filter((_, i) => i !== idx))}
                            className="font-bold text-danger hover:underline"
                          >
                            Xóa
                          </button>
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              {/* Consent */}
              <label className="flex cursor-pointer items-start gap-3 rounded-2xl border border-line bg-white p-4 text-xs leading-relaxed">
                <input
                  type="checkbox"
                  checked={agreePrivacy}
                  onChange={(ev) => setAgreePrivacy(ev.target.checked)}
                  className="mt-0.5 size-4 rounded border-line accent-brand"
                />
                <span>
                  Tôi cam kết mọi thông tin và tài liệu khai báo là chính xác, hợp pháp và đồng ý cho{" "}
                  <strong>CampusJob</strong> kiểm tra, xác minh thủ công theo quy định bảo vệ dữ liệu (NĐ 13/2023/NĐ-CP).
                </span>
              </label>
              {fieldErrors.agreeprivacypolicy && (
                <p className="text-xs font-semibold text-danger">{fieldErrors.agreeprivacypolicy}</p>
              )}

              <div className="flex flex-wrap items-center gap-3">
                <Button type="submit" disabled={submitting}>
                  {submitting ? "Đang gửi hồ sơ..." : "Gửi hồ sơ để Quản lý xác minh"}
                </Button>
                {summary?.isVerified && (
                  <Button type="button" variant="ghost" onClick={() => setShowForm(false)}>
                    Hủy cập nhật
                  </Button>
                )}
              </div>
            </form>
          )}

          {/* Submission history */}
          {summary && summary.history.length > 0 && (
            <div className="space-y-2.5 pt-2">
              <p className="font-display text-sm font-bold text-navy">
                Lịch sử hồ sơ đã gửi ({summary.history.length})
              </p>
              {summary.history.map((item) => {
                const meta = VERIFICATION_STATUS_META[item.status] ?? VERIFICATION_STATUS_META.UNVERIFIED
                return (
                  <div
                    key={item.id}
                    className="rounded-2xl border border-line bg-white p-3.5 text-xs"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="font-bold text-navy">
                        Hồ sơ #{item.id} · {EMPLOYER_TYPE_OPTIONS.find((t) => t.type === item.employerType)?.title}
                      </span>
                      <span className={`rounded-full px-2.5 py-0.5 text-[11px] font-bold ${meta.cls}`}>
                        {meta.label}
                      </span>
                    </div>
                    <p className="mt-1 text-ink-soft">
                      Gửi lúc {new Date(item.submittedAtUtc).toLocaleString("vi-VN")}
                      {item.reviewedAtUtc
                        ? ` · Duyệt lúc ${new Date(item.reviewedAtUtc).toLocaleString("vi-VN")}`
                        : ""}
                    </p>
                    {item.rejectionReason && (
                      <p className="mt-1 font-semibold text-[#b02a17]">
                        Lý do: {item.rejectionReason}
                      </p>
                    )}
                    {item.documents.length > 0 && (
                      <div className="mt-2 flex flex-wrap gap-2">
                        {item.documents.map((doc) => (
                          <button
                            key={doc.id}
                            type="button"
                            onClick={() => void openDocument(doc.id)}
                            className="rounded-lg border border-line bg-paper px-2.5 py-1 text-[11px] font-semibold text-brand hover:border-brand cursor-pointer"
                          >
                            📎 {doc.originalFileName} ↗
                          </button>
                        ))}
                      </div>
                    )}
                  </div>
                )
              })}
            </div>
          )}
        </div>
      )}

      <ConfirmDialog
        open={confirmSubmitOpen}
        title="Xác nhận gửi hồ sơ xác minh?"
        description={
          <>
            Bạn sắp gửi hồ sơ xác minh theo mô hình <strong>{activeTypeMeta.title}</strong> lên Quản lý thẩm định.
          </>
        }
        details={
          <ul className="list-disc pl-4 space-y-1">
            <li>Số tệp minh chứng đính kèm mới: <strong>{files.length} tệp</strong>.</li>
            <li>Người liên hệ: <strong>{contactPersonName.trim() || "Chưa điền"}</strong> ({contactPhone.trim() || "—"}).</li>
            <li>Sau khi gửi, hồ sơ chuyển sang trạng thái <strong>Chờ duyệt (PENDING_REVIEW)</strong> và tạm khóa chỉnh sửa cho tới khi có kết quả thẩm định.</li>
          </ul>
        }
        confirmLabel="Xác nhận gửi hồ sơ"
        cancelLabel="Kiểm tra lại"
        tone="primary"
        busy={submitting}
        onClose={() => setConfirmSubmitOpen(false)}
        onConfirm={() => void executeSubmitVerification()}
      />
    </Card>
  )
}
