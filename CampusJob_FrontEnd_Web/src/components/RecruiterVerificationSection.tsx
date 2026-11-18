import { useCallback, useEffect, useState } from "react"
import { getErrorMessage, getValidationErrors } from "../api"
import {
  recruitersApi,
  type RecruiterEmployerType,
  type RecruiterVerificationDocumentType,
  type RecruiterVerificationRequestDto,
  type RecruiterVerificationSummaryDto,
} from "../api/recruiters"
import { Card, areaCls } from "./seeker"
import { Button, Field } from "./ui"
import { ractions, useStore } from "../store"

const TYPE_OPTIONS: Array<{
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
    subtitle: "Gia sư, trông trẻ, phụ việc gia đình... Manager đối soát nhân thân & SĐT liên hệ.",
    badgePreview: "✓ Cá nhân đã xác minh",
  },
  {
    type: "HOUSEHOLD_STORE",
    title: "Cửa hàng / Hộ kinh doanh",
    icon: "☕",
    subtitle: "Quán cafe, quán ăn, shop nhỏ... Manager kiểm tra MST HKD hoặc Google Maps / ảnh biển hiệu.",
    badgePreview: "✓ Cửa hàng / Hộ kinh doanh đã xác minh",
  },
  {
    type: "ENTERPRISE",
    title: "Doanh nghiệp / Công ty",
    icon: "🏢",
    subtitle: "Công ty TNHH, Cổ phần, Agency... Manager tra cứu MST trên Cổng ĐKDN quốc gia.",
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

const STATUS_BADGE: Record<string, { label: string; cls: string }> = {
  UNVERIFIED: { label: "Chưa nộp hồ sơ", cls: "bg-[#f2f4f7] text-[#475467]" },
  PENDING_REVIEW: { label: "Đang chờ Manager thẩm định", cls: "bg-butter text-[#8a6a00]" },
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

export function RecruiterVerificationSection({
  syncedEmployerType,
  companyName,
  companyAddress,
  companyWebsite,
  onSyncEmployerType,
}: {
  syncedEmployerType: RecruiterEmployerType
  companyName: string
  companyAddress: string
  companyWebsite: string
  onSyncEmployerType?: (t: RecruiterEmployerType) => void
}) {
  const { user } = useStore()
  const [summary, setSummary] = useState<RecruiterVerificationSummaryDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [showForm, setShowForm] = useState(false)

  const [employerType, setEmployerType] = useState<RecruiterEmployerType>(syncedEmployerType)
  const [contactPersonName, setContactPersonName] = useState(user?.name ?? "")
  const [contactPersonRole, setContactPersonRole] = useState("")
  const [contactPhone, setContactPhone] = useState(user?.phone ?? "")
  const [contactEmail, setContactEmail] = useState(user?.email ?? "")
  const [workplaceAddress, setWorkplaceAddress] = useState(companyAddress)

  // Group 1: INDIVIDUAL
  const [relationToJob, setRelationToJob] = useState("")
  const [recruitmentPurpose, setRecruitmentPurpose] = useState("")
  const [socialProfileUrl, setSocialProfileUrl] = useState("")
  const [backupContactPhone, setBackupContactPhone] = useState("")
  const [declaredCitizenId, setDeclaredCitizenId] = useState("")

  // Group 2: HOUSEHOLD_STORE
  const [storeName, setStoreName] = useState(companyName)
  const [ownerOrManagerName, setOwnerOrManagerName] = useState("")
  const [householdTaxCode, setHouseholdTaxCode] = useState("")
  const [storefrontPublicUrl, setStorefrontPublicUrl] = useState(companyWebsite)

  // Group 3: ENTERPRISE
  const [legalCompanyName, setLegalCompanyName] = useState(companyName)
  const [brandName, setBrandName] = useState("")
  const [enterpriseTaxCode, setEnterpriseTaxCode] = useState("")
  const [registeredHeadquartersAddress, setRegisteredHeadquartersAddress] = useState(companyAddress)
  const [branchAddress, setBranchAddress] = useState("")
  const [legalRepresentativeName, setLegalRepresentativeName] = useState("")
  const [companyWebsiteUrl, setCompanyWebsiteUrl] = useState(companyWebsite)

  const [files, setFiles] = useState<Array<{ file: File; documentType: RecruiterVerificationDocumentType }>>([])
  const [agreePrivacy, setAgreePrivacy] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitSuccess, setSubmitSuccess] = useState<string | null>(null)

  const prefillFromRequest = useCallback(
    (req?: RecruiterVerificationRequestDto | null) => {
      if (!req) return
      setEmployerType(req.employerType)
      setContactPersonName(req.contactPersonName || user?.name || "")
      setContactPersonRole(req.contactPersonRole || "")
      setContactPhone(req.contactPhone || user?.phone || "")
      setContactEmail(req.contactEmail || user?.email || "")
      setWorkplaceAddress(req.workplaceAddress || companyAddress || "")
      setRelationToJob(req.relationToJob || "")
      setRecruitmentPurpose(req.recruitmentPurpose || "")
      setSocialProfileUrl(req.socialProfileUrl || "")
      setBackupContactPhone(req.backupContactPhone || "")
      setStoreName(req.storeName || companyName || "")
      setOwnerOrManagerName(req.ownerOrManagerName || "")
      setHouseholdTaxCode(req.householdTaxCode || "")
      setStorefrontPublicUrl(req.storefrontPublicUrl || companyWebsite || "")
      setLegalCompanyName(req.legalCompanyName || companyName || "")
      setBrandName(req.brandName || "")
      setEnterpriseTaxCode(req.enterpriseTaxCode || "")
      setRegisteredHeadquartersAddress(req.registeredHeadquartersAddress || companyAddress || "")
      setBranchAddress(req.branchAddress || "")
      setLegalRepresentativeName(req.legalRepresentativeName || "")
      setCompanyWebsiteUrl(req.companyWebsiteUrl || companyWebsite || "")
    },
    [companyAddress, companyName, companyWebsite, user?.email, user?.name, user?.phone],
  )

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
      })

      if (data.latestRequest) {
        prefillFromRequest(data.latestRequest)
      }

      const st = data.latestRequest?.status ?? data.verificationStatus
      setShowForm(st === "UNVERIFIED" || st === "CHANGES_REQUESTED" || st === "REJECTED" || st === "REVOKED")
    } catch {
      // Keep UI usable even if initial verification load fails
    } finally {
      setLoading(false)
    }
  }, [prefillFromRequest])

  useEffect(() => {
    void loadVerification()
  }, [loadVerification])

  useEffect(() => {
    if (!summary?.latestRequest) {
      setEmployerType(syncedEmployerType)
    }
  }, [syncedEmployerType, summary?.latestRequest])

  useEffect(() => {
    if (companyAddress && !workplaceAddress) setWorkplaceAddress(companyAddress)
    if (companyAddress && !registeredHeadquartersAddress) setRegisteredHeadquartersAddress(companyAddress)
    if (companyName && !storeName) setStoreName(companyName)
    if (companyName && !legalCompanyName) setLegalCompanyName(companyName)
    if (companyWebsite && !storefrontPublicUrl) setStorefrontPublicUrl(companyWebsite)
    if (companyWebsite && !companyWebsiteUrl) setCompanyWebsiteUrl(companyWebsite)
  }, [companyAddress, companyName, companyWebsite])

  const onTypeSelect = (t: RecruiterEmployerType) => {
    setEmployerType(t)
    setFieldErrors({})
    setSubmitError(null)
    onSyncEmployerType?.(t)
  }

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

  const submitForm = async (ev: React.FormEvent) => {
    ev.preventDefault()
    setFieldErrors({})
    setSubmitError(null)
    setSubmitSuccess(null)

    if (!agreePrivacy) {
      setFieldErrors({ agreeprivacypolicy: "Bạn cần đồng ý điều khoản xử lý dữ liệu để gửi hồ sơ." })
      return
    }

    setSubmitting(true)
    try {
      const created = await recruitersApi.submitVerification({
        employerType,
        agreePrivacyPolicy: agreePrivacy,
        contactPersonName,
        contactPersonRole,
        contactPhone,
        contactEmail,
        workplaceAddress,
        relationToJob: employerType === "INDIVIDUAL" ? relationToJob : undefined,
        recruitmentPurpose: employerType === "INDIVIDUAL" ? recruitmentPurpose : undefined,
        socialProfileUrl: employerType === "INDIVIDUAL" ? socialProfileUrl : undefined,
        backupContactPhone: employerType === "INDIVIDUAL" ? backupContactPhone : undefined,
        declaredCitizenId: employerType === "INDIVIDUAL" ? declaredCitizenId : undefined,
        storeName: employerType === "HOUSEHOLD_STORE" ? storeName : undefined,
        ownerOrManagerName: employerType === "HOUSEHOLD_STORE" ? ownerOrManagerName : undefined,
        householdTaxCode: employerType === "HOUSEHOLD_STORE" ? householdTaxCode : undefined,
        storefrontPublicUrl: employerType === "HOUSEHOLD_STORE" ? storefrontPublicUrl : undefined,
        legalCompanyName: employerType === "ENTERPRISE" ? legalCompanyName : undefined,
        brandName: employerType === "ENTERPRISE" ? brandName : undefined,
        enterpriseTaxCode: employerType === "ENTERPRISE" ? enterpriseTaxCode : undefined,
        registeredHeadquartersAddress: employerType === "ENTERPRISE" ? registeredHeadquartersAddress : undefined,
        branchAddress: employerType === "ENTERPRISE" ? branchAddress : undefined,
        legalRepresentativeName: employerType === "ENTERPRISE" ? legalRepresentativeName : undefined,
        companyWebsiteUrl: employerType === "ENTERPRISE" ? companyWebsiteUrl : undefined,
        documents: files,
      })
      setFiles([])
      setSubmitSuccess(
        `Đã gửi hồ sơ xác minh #${created.id}. Manager sẽ đối soát thông tin và thông báo ngay khi duyệt.`,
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
  const badgeMeta = STATUS_BADGE[activeStatus] ?? STATUS_BADGE.UNVERIFIED

  return (
    <Card
      title="Đăng ký Xác minh Nhà tuyển dụng (Duyệt thủ công bởi Manager)"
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
            <p className="font-bold text-brand">
              Tại sao nên xác minh Nhà tuyển dụng?
            </p>
            <p className="mt-1 text-ink">
              Sau khi Manager kiểm tra thủ công thông tin liên hệ hoặc tra cứu trên cổng thông tin nhà nước (
              <strong>dangkykinhdoanh.gov.vn</strong> / <strong>tracuunnt.gdt.gov.vn</strong>), tài khoản của bạn sẽ nhận
              huy hiệu uy tín tương ứng trên mọi tin tuyển dụng và tăng thứ hạng hiển thị.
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
                ⏳ Hồ sơ #{latest.id} đang chờ Manager kiểm tra & phê duyệt
              </p>
              <p className="mt-1 text-xs text-ink">
                Loại hình: <strong>{TYPE_OPTIONS.find((x) => x.type === latest.employerType)?.title}</strong> · Gửi lúc{" "}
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
                    Phản hồi từ Manager: {latest.rejectionReason}
                  </p>
                )}
              </div>
            )}

          {/* Dynamic form */}
          {showForm && activeStatus !== "PENDING_REVIEW" && (
            <form onSubmit={submitForm} noValidate className="space-y-6 rounded-2xl border border-line bg-paper/50 p-5">
              {submitError && (
                <div role="alert" className="rounded-2xl bg-[#fde7e3] px-4 py-3 text-sm font-semibold text-[#b02a17]">
                  {submitError}
                </div>
              )}

              {/* Step 1: Select Employer Type */}
              <div>
                <p className="mb-2.5 text-sm font-bold text-navy">
                  1. Chọn loại hình Nhà tuyển dụng của bạn *
                </p>
                <div className="grid gap-3 sm:grid-cols-3">
                  {TYPE_OPTIONS.map((opt) => {
                    const active = employerType === opt.type
                    return (
                      <button
                        key={opt.type}
                        type="button"
                        onClick={() => onTypeSelect(opt.type)}
                        className={`rounded-2xl border-2 p-3.5 text-left transition ${
                          active
                            ? "border-brand bg-brand/5 ring-2 ring-brand/15"
                            : "border-line bg-white hover:border-brand/40"
                        }`}
                      >
                        <div className="flex items-center justify-between">
                          <span className="text-2xl">{opt.icon}</span>
                          <span className="rounded-full bg-ice px-2 py-0.5 text-[10px] font-bold text-brand">
                            {opt.badgePreview}
                          </span>
                        </div>
                        <p className="mt-2 text-sm font-bold text-navy">{opt.title}</p>
                        <p className="mt-1 text-xs leading-relaxed text-ink-soft">{opt.subtitle}</p>
                      </button>
                    )
                  })}
                </div>
              </div>

              {/* Step 2: Common Contact Information */}
              <div className="space-y-4 rounded-2xl border border-line bg-white p-4">
                <p className="text-sm font-bold text-navy">
                  2. Thông tin liên hệ trực tiếp (Manager dùng để đối soát)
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
                  <div className="sm:col-span-2">
                    <Field
                      label="Địa chỉ nơi làm việc thực tế *"
                      placeholder="Số nhà, đường, phường/xã, quận/huyện, tỉnh/thành phố"
                      value={workplaceAddress}
                      onChange={(ev) => setWorkplaceAddress(ev.target.value)}
                      error={fieldErrors.workplaceaddress}
                    />
                  </div>
                </div>
              </div>

              {/* Step 3: Dynamic fields per EmployerType */}
              {employerType === "INDIVIDUAL" && (
                <div className="space-y-4 rounded-2xl border border-line bg-white p-4">
                  <p className="text-sm font-bold text-navy">
                    3. Thông tin Cá nhân / Hộ gia đình
                  </p>
                  <div className="grid gap-4 sm:grid-cols-2">
                    <Field
                      label="Mối quan hệ với công việc tuyển dụng *"
                      placeholder="VD: Phụ huynh tìm gia sư cho con lớp 8"
                      value={relationToJob}
                      onChange={(ev) => setRelationToJob(ev.target.value)}
                      error={fieldErrors.relationtojob}
                    />
                    <Field
                      label="Số CCCD 12 số (nếu chưa eKYC)"
                      placeholder={
                        summary?.citizenIdMasked
                          ? `Đã có eKYC: ${summary.citizenIdMasked}`
                          : "Nhập 12 chữ số CCCD hoặc tải ảnh bên dưới"
                      }
                      maxLength={12}
                      value={declaredCitizenId}
                      onChange={(ev) => setDeclaredCitizenId(ev.target.value.replace(/\D/g, ""))}
                      error={fieldErrors.declaredcitizenid}
                      hint="Được mã hóa và chỉ Manager kiểm tra chống mạo danh"
                    />
                    <Field
                      label="Link Facebook / Zalo / LinkedIn (không bắt buộc)"
                      placeholder="https://facebook.com/..."
                      value={socialProfileUrl}
                      onChange={(ev) => setSocialProfileUrl(ev.target.value)}
                      error={fieldErrors.socialprofileurl}
                    />
                    <Field
                      label="Số điện thoại dự phòng (không bắt buộc)"
                      placeholder="VD: 0987654321"
                      value={backupContactPhone}
                      onChange={(ev) => setBackupContactPhone(ev.target.value)}
                      error={fieldErrors.backupcontactphone}
                    />
                    <label className="block sm:col-span-2">
                      <span className="mb-1.5 block text-sm font-semibold">
                        Mô tả công việc & nhu cầu tuyển dụng *
                      </span>
                      <textarea
                        rows={3}
                        placeholder="Mô tả rõ vị trí cần tuyển, thời gian và tính chất công việc tại hộ gia đình..."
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
                    3. Thông tin Cửa hàng / Hộ kinh doanh cá thể
                  </p>
                  <p className="text-xs text-ink-soft">
                    Vui lòng cung cấp ít nhất 1 kênh để Manager kiểm chứng: Mã số thuế HKD, Link Google Maps / Fanpage hoặc ảnh biển hiệu cửa hàng.
                  </p>
                  <div className="grid gap-4 sm:grid-cols-2">
                    <Field
                      label="Tên cửa hàng / Biển hiệu *"
                      placeholder="VD: Tiệm Cà Phê Mộc - Cầu Giấy"
                      value={storeName}
                      onChange={(ev) => setStoreName(ev.target.value)}
                      error={fieldErrors.storename}
                    />
                    <Field
                      label="Họ tên Chủ cửa hàng / Quản lý trực tiếp *"
                      placeholder="VD: Trần Văn Bình"
                      value={ownerOrManagerName}
                      onChange={(ev) => setOwnerOrManagerName(ev.target.value)}
                      error={fieldErrors.ownerormanagername}
                    />
                    <Field
                      label="Mã số thuế HKD / Số GCN ĐKHKD (nếu có)"
                      placeholder="10 chữ số (tra tracuunnt.gdt.gov.vn)"
                      value={householdTaxCode}
                      onChange={(ev) => setHouseholdTaxCode(ev.target.value)}
                      error={fieldErrors.householdtaxcode}
                    />
                    <Field
                      label="Link Google Maps / Fanpage / ShopeeFood / Website"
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
                    3. Thông tin Pháp nhân Doanh nghiệp / Công ty
                  </p>
                  <p className="text-xs text-ink-soft">
                    Manager sẽ tra cứu Mã số thuế trên Cổng thông tin quốc gia về ĐKDN (dangkykinhdoanh.gov.vn) và Tổng cục Thuế để xác thực trạng thái hoạt động.
                  </p>
                  <div className="grid gap-4 sm:grid-cols-2">
                    <Field
                      label="Tên pháp lý đầy đủ (theo ĐKDN) *"
                      placeholder="VD: Công ty TNHH Giải pháp Công nghệ ABC"
                      value={legalCompanyName}
                      onChange={(ev) => setLegalCompanyName(ev.target.value)}
                      error={fieldErrors.legalcompanyname}
                    />
                    <Field
                      label="Mã số thuế / Mã số doanh nghiệp *"
                      placeholder="10 hoặc 13 chữ số (VD: 0109998888)"
                      value={enterpriseTaxCode}
                      onChange={(ev) => setEnterpriseTaxCode(ev.target.value)}
                      error={fieldErrors.enterprisetaxcode}
                    />
                    <Field
                      label="Người đại diện pháp luật (theo ĐKDN) *"
                      placeholder="VD: Nguyễn Minh Anh"
                      value={legalRepresentativeName}
                      onChange={(ev) => setLegalRepresentativeName(ev.target.value)}
                      error={fieldErrors.legalrepresentativename}
                    />
                    <Field
                      label="Tên thương hiệu / Viết tắt (nếu có)"
                      placeholder="VD: ABC Tech"
                      value={brandName}
                      onChange={(ev) => setBrandName(ev.target.value)}
                    />
                    <Field
                      label="Địa chỉ trụ sở chính (theo ĐKDN) *"
                      placeholder="Địa chỉ ghi trên Giấy chứng nhận đăng ký doanh nghiệp"
                      value={registeredHeadquartersAddress}
                      onChange={(ev) => setRegisteredHeadquartersAddress(ev.target.value)}
                      error={fieldErrors.registeredheadquartersaddress}
                    />
                    <Field
                      label="Địa chỉ chi nhánh tuyển dụng (nếu khác trụ sở)"
                      placeholder="Bỏ trống nếu tuyển tại trụ sở chính"
                      value={branchAddress}
                      onChange={(ev) => setBranchAddress(ev.target.value)}
                    />
                    <div className="sm:col-span-2">
                      <Field
                        label="Website / LinkedIn chính thức của công ty"
                        placeholder="https://example.vn"
                        value={companyWebsiteUrl}
                        onChange={(ev) => setCompanyWebsiteUrl(ev.target.value)}
                        error={fieldErrors.companywebsiteurl}
                      />
                    </div>
                  </div>
                </div>
              )}

              {/* Step 4: Upload Proofs */}
              <div className="space-y-3 rounded-2xl border border-line bg-white p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <p className="text-sm font-bold text-navy">
                      4. Tài liệu minh chứng đính kèm (JPG, PNG, WEBP, PDF — tối đa 5 tệp, 5MB/tệp)
                    </p>
                    <p className="text-xs text-ink-soft">
                      {employerType === "INDIVIDUAL"
                        ? "Ảnh giấy tờ định danh nếu bạn chưa quét eKYC CCCD."
                        : employerType === "HOUSEHOLD_STORE"
                          ? "Ảnh mặt tiền/biển hiệu cửa hàng rõ địa chỉ hoặc Giấy ĐKHKD."
                          : "Bắt buộc tải Giấy ĐKDN hoặc Giấy xác nhận nhân sự/Ủy quyền nếu dùng email cá nhân (Gmail/Yahoo) và không phải người đại diện pháp luật."}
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
                  {submitting ? "Đang gửi hồ sơ..." : "Gửi hồ sơ để Manager xác minh"}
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
                const meta = STATUS_BADGE[item.status] ?? STATUS_BADGE.UNVERIFIED
                return (
                  <div
                    key={item.id}
                    className="rounded-2xl border border-line bg-white p-3.5 text-xs"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="font-bold text-navy">
                        Hồ sơ #{item.id} · {TYPE_OPTIONS.find((t) => t.type === item.employerType)?.title}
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
                            className="rounded-lg border border-line bg-paper px-2.5 py-1 text-[11px] font-semibold text-brand hover:border-brand"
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
    </Card>
  )
}
