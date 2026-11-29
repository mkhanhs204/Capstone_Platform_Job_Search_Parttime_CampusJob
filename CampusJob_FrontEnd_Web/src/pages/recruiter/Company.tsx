import { useCallback, useEffect, useState } from "react"
import {
  getErrorMessage,
  getValidationErrors,
  recruitersApi,
  type RecruiterEmployerType,
} from "../../api"
import { RecruiterShell } from "../../components/recruiter"
import LocationPickerModal from "../../components/LocationPickerModal"
import {
  EMPLOYER_TYPE_OPTIONS,
  RecruiterVerificationSection,
  VERIFICATION_STATUS_META,
} from "../../components/RecruiterVerificationSection"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { ractions, useStore } from "../../store"

type ActiveTab = "profile" | "verification"

const TYPE_CONFIG: Record<
  RecruiterEmployerType,
  {
    nameLabel: string
    namePlaceholder: string
    nameError: string
    websiteLabel: string
    websitePlaceholder: string
    addressLabel: string
    addressError: string
    descLabel: string
    descPlaceholder: string
  }
> = {
  INDIVIDUAL: {
    nameLabel: "Tên người đại diện / Hộ gia đình *",
    namePlaceholder: "Ví dụ: Gia đình chị Thanh Mai, Anh Tuấn...",
    nameError: "Vui lòng nhập tên người đại diện hoặc hộ gia đình.",
    websiteLabel: "Trang cá nhân / Mạng xã hội (không bắt buộc)",
    websitePlaceholder: "https://facebook.com/... hoặc link LinkedIn cá nhân",
    addressLabel: "Địa chỉ làm việc / Nơi làm việc *",
    addressError: "Vui lòng nhập địa chỉ nơi làm việc.",
    descLabel: "Giới thiệu gia đình & nhu cầu công việc",
    descPlaceholder: "Mô tả ngắn gọn nhu cầu công việc, khung giờ cần người, chế độ hỗ trợ cho ứng viên...",
  },
  HOUSEHOLD_STORE: {
    nameLabel: "Tên cửa hàng / Biển hiệu *",
    namePlaceholder: "Ví dụ: Tiệm Cà Phê Mộc - Cầu Giấy, Tiệm Bánh Mì Cô Ba...",
    nameError: "Vui lòng nhập tên cửa hàng hoặc thương hiệu.",
    websiteLabel: "Fanpage / Website cửa hàng (không bắt buộc)",
    websitePlaceholder: "https://facebook.com/... hoặc website cửa hàng",
    addressLabel: "Địa chỉ cửa hàng / Cơ sở làm việc *",
    addressError: "Vui lòng nhập địa chỉ cửa hàng.",
    descLabel: "Giới thiệu cửa hàng & môi trường làm việc",
    descPlaceholder: "Mô tả quy mô quán, tính chất ca làm việc, phụ cấp hoặc thưởng chuyên cần cho ứng viên...",
  },
  ENTERPRISE: {
    nameLabel: "Tên công ty / Thương hiệu hiển thị *",
    namePlaceholder: "Ví dụ: Công ty Cổ phần Công nghệ ABC, Trung tâm Anh ngữ Edu...",
    nameError: "Vui lòng nhập tên công ty hoặc doanh nghiệp.",
    websiteLabel: "Website / LinkedIn doanh nghiệp (không bắt buộc)",
    websitePlaceholder: "https://example.vn",
    addressLabel: "Địa chỉ văn phòng / Nơi làm việc *",
    addressError: "Vui lòng nhập địa chỉ làm việc.",
    descLabel: "Giới thiệu doanh nghiệp",
    descPlaceholder: "Mô tả môi trường làm việc, văn hóa công ty và chế độ đãi ngộ dành cho ứng viên...",
  },
}

function normalizeStoredEmployerType(raw?: string | null): RecruiterEmployerType {
  if (raw === "INDIVIDUAL" || raw === "HOUSEHOLD_STORE" || raw === "ENTERPRISE") {
    return raw
  }
  if (raw === "STORE") {
    return "HOUSEHOLD_STORE"
  }
  return "HOUSEHOLD_STORE"
}

function isValidHttpUrl(value: string): boolean {
  try {
    const url = new URL(value)
    return url.protocol === "http:" || url.protocol === "https:"
  } catch {
    return false
  }
}

export default function Company({ focusContact = false }: { focusContact?: boolean } = {}) {
  const { recruiter: r } = useStore()
  const [activeTab, setActiveTab] = useState<ActiveTab>("profile")
  const [loadingProfile, setLoadingProfile] = useState(true)
  const [addressPickerOpen, setAddressPickerOpen] = useState(false)

  const [f, setF] = useState({
    name: "",
    address: "",
    latitude: null as number | null,
    longitude: null as number | null,
    website: "",
    desc: "",
    contactPhone: "",
    contactEmail: "",
  })
  const [employerType, setEmployerType] = useState<RecruiterEmployerType>(() => {
    const saved = localStorage.getItem("cjs_recruiter_type")
    const normalized = normalizeStoredEmployerType(saved)
    localStorage.setItem("cjs_recruiter_type", normalized)
    return normalized
  })
  const [e, setE] = useState<Record<string, string>>({})
  const [ok, setOk] = useState(false)
  const [savingCompany, setSavingCompany] = useState(false)

  useEffect(() => {
    let mounted = true
    ractions.fetchCompanyProfile().finally(() => {
      if (mounted) setLoadingProfile(false)
    })
    return () => {
      mounted = false
    }
  }, [])

  useEffect(() => {
    if (focusContact && !loadingProfile) document.getElementById("recruiter-contact")?.scrollIntoView({ block: "center" })
  }, [focusContact, loadingProfile])

  useEffect(() => {
    setF({
      name: r.company.name || "",
      address: r.company.address || "",
      latitude: r.company.latitude ?? null,
      longitude: r.company.longitude ?? null,
      website: r.company.website || "",
      desc: r.company.desc || "",
      contactPhone: r.company.contactPhone || "",
      contactEmail: r.company.contactEmail || "",
    })
    const backendType = r.company.verifiedEmployerType || r.company.employerType
    if (backendType) {
      const normalized = normalizeStoredEmployerType(backendType)
      setEmployerType(normalized)
      localStorage.setItem("cjs_recruiter_type", normalized)
    }
  }, [
    r.company.name, r.company.address, r.company.latitude, r.company.longitude, r.company.website, r.company.desc,
    r.company.contactPhone, r.company.contactEmail, r.company.verifiedEmployerType, r.company.employerType,
  ])

  const isVerifiedBadge = Boolean(r.company.verified)
  const verificationStatus = r.company.verificationStatus ?? (isVerifiedBadge ? "VERIFIED" : "UNVERIFIED")
  const isPendingReview = verificationStatus === "PENDING_REVIEW"
  const activeCfg = TYPE_CONFIG[employerType]
  const activeTypeOption = EMPLOYER_TYPE_OPTIONS.find((x) => x.type === employerType) ?? EMPLOYER_TYPE_OPTIONS[1]
  const statusMeta = VERIFICATION_STATUS_META[verificationStatus] ?? VERIFICATION_STATUS_META.UNVERIFIED
  const selectedMapPoint = f.latitude !== null && f.longitude !== null
    ? `${f.latitude.toFixed(5)}, ${f.longitude.toFixed(5)}`
    : ""

  const syncTypeFromBackend = useCallback((type: RecruiterEmployerType) => {
    setEmployerType(type)
    localStorage.setItem("cjs_recruiter_type", type)
  }, [])

  const handleTypeChange = useCallback(
    (type: RecruiterEmployerType) => {
      if (isPendingReview) return
      setEmployerType(type)
      localStorage.setItem("cjs_recruiter_type", type)
      setE({})
    },
    [isPendingReview],
  )

  const persistProfile = async (): Promise<boolean> => {
    const n: Record<string, string> = {}
    const trimmedName = f.name.trim()
    const trimmedAddress = f.address.trim()
    const trimmedWebsite = f.website.trim()
    const trimmedDesc = f.desc.trim()
    const contactPhone = f.contactPhone.trim().replace(/[\s.()-]+/g, "")
    const contactEmail = f.contactEmail.trim()

    if (!trimmedName) n.name = activeCfg.nameError
    else if (trimmedName.length > 255) n.name = "Tên đơn vị không được vượt quá 255 ký tự."

    if (!trimmedAddress) n.address = activeCfg.addressError
    else if (trimmedAddress.length > 255) n.address = "Địa chỉ không được vượt quá 255 ký tự."

    if (trimmedWebsite) {
      if (trimmedWebsite.length > 500) n.website = "Liên kết không được vượt quá 500 ký tự."
      else if (!isValidHttpUrl(trimmedWebsite)) {
        n.website = "Liên kết phải bắt đầu bằng http:// hoặc https:// (VD: https://example.vn)."
      }
    }

    if (trimmedDesc.length > 5000) n.desc = "Phần giới thiệu không được vượt quá 5000 ký tự."
    if (f.contactPhone.trim() && !/^(\+84|84|0)\d{8,10}$/.test(contactPhone)) {
      n.contactPhone = "Nhập số điện thoại theo định dạng Việt Nam."
    }
    if (contactEmail && (contactEmail.length > 150 || !/^[^\s@]+@[^\s@.][^\s@]*\.[^\s@.]+$/.test(contactEmail))) {
      n.contactEmail = "Nhập email liên lạc hợp lệ."
    }

    setE(n)
    setOk(false)
    if (Object.keys(n).length) return false

    setSavingCompany(true)
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (token) {
        const updated = await recruitersApi.updateMyProfile({
          companyName: trimmedName,
          companyAddress: trimmedAddress,
          latitude: f.latitude,
          longitude: f.longitude,
          description: trimmedDesc || null,
          websiteUrl: trimmedWebsite || null,
          contactPhone,
          contactEmail,
          employerType,
        })
        ractions.company({
          ...r.company,
          name: updated.companyName,
          address: updated.companyAddress ?? trimmedAddress,
          latitude: updated.latitude ?? null,
          longitude: updated.longitude ?? null,
          desc: updated.description ?? trimmedDesc,
          website: updated.websiteUrl ?? trimmedWebsite,
          contactPhone: updated.contactPhone ?? "",
          contactEmail: updated.contactEmail ?? "",
          hasContactMethod: updated.hasContactMethod ?? Boolean(updated.contactPhone || updated.contactEmail),
          employerType: updated.employerType ?? employerType,
          verified: updated.isVerified,
          verificationStatus: updated.verificationStatus ?? r.company.verificationStatus,
          verifiedEmployerType: updated.verifiedEmployerType ?? r.company.verifiedEmployerType,
          verifiedBadgeLabel: updated.verifiedBadgeLabel ?? r.company.verifiedBadgeLabel,
          verifiedTaxCode: updated.verifiedTaxCode ?? r.company.verifiedTaxCode,
          citizenIdMasked: updated.citizenIdMasked,
          verifiedFullName: updated.verifiedFullName,
          cccdExpiryDate: updated.cccdExpiryDate,
          verifiedAtUtc: updated.verifiedAtUtc,
          privacyConsentAtUtc: updated.privacyConsentAtUtc,
        })
      } else {
        ractions.company({
          ...f,
          hasContactMethod: Boolean(contactPhone || contactEmail),
          employerType,
        })
      }
      setOk(true)
      setTimeout(() => setOk(false), 3500)
      return true
    } catch (err) {
      const fieldErrors = getValidationErrors(err)
      const nextErrs: Record<string, string> = {}
      if (fieldErrors.companyname) nextErrs.name = fieldErrors.companyname
      if (fieldErrors.companyaddress) nextErrs.address = fieldErrors.companyaddress
      if (fieldErrors.websiteurl) nextErrs.website = fieldErrors.websiteurl
      if (fieldErrors.description) nextErrs.desc = fieldErrors.description
      if (fieldErrors.contactphone) nextErrs.contactPhone = fieldErrors.contactphone
      if (fieldErrors.contactemail) nextErrs.contactEmail = fieldErrors.contactemail
      if (!Object.keys(nextErrs).length) nextErrs.server = getErrorMessage(err)
      setE(nextErrs)
      return false
    } finally {
      setSavingCompany(false)
    }
  }

  const ensureProfileSavedIfNeeded = useCallback(async (): Promise<boolean> => {
    const dirty =
      f.name.trim() !== (r.company.name || "").trim() ||
      f.address.trim() !== (r.company.address || "").trim() ||
      f.latitude !== (r.company.latitude ?? null) ||
      f.longitude !== (r.company.longitude ?? null) ||
      f.website.trim() !== (r.company.website || "").trim() ||
      f.desc.trim() !== (r.company.desc || "").trim() ||
      f.contactPhone.trim() !== (r.company.contactPhone || "").trim() ||
      f.contactEmail.trim() !== (r.company.contactEmail || "").trim() ||
      employerType !== r.company.employerType

    if (!dirty && f.name.trim() && f.address.trim()) {
      return true
    }
    return persistProfile()
  }, [employerType, f, r.company])

  const save = async (ev: React.FormEvent) => {
    ev.preventDefault()
    await persistProfile()
  }

  const saveAndGoVerification = async () => {
    const saved = await persistProfile()
    if (saved) {
      setActiveTab("verification")
    }
  }

  return (
    <RecruiterShell
      active="company"
      title="Hồ sơ nhà tuyển dụng"
      intro="Thiết lập thông tin hiển thị công khai và gửi hồ sơ xác minh uy tín để Quản lý thẩm định trên cùng một luồng thống nhất."
    >
      <div className="space-y-6">
        {/* Top Unified Overview + Single Employer Type Selector */}
        <section className="rounded-[28px] border border-rule bg-white p-6 shadow-sm space-y-5">
          <div className="flex flex-wrap items-start justify-between gap-4 border-b border-line pb-4">
            <div className="space-y-1">
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-xl">{activeTypeOption.icon}</span>
                <h2 className="font-display text-lg font-bold text-navy">
                  {f.name.trim() || "Chưa cập nhật tên đơn vị"}
                </h2>
                <span className="rounded-full bg-paper px-2.5 py-0.5 text-xs font-semibold text-ink-soft border border-line">
                  {activeTypeOption.title}
                </span>
              </div>
              <p className="text-xs text-ink-soft">
                {f.address.trim() || "Chưa cập nhật địa chỉ làm việc"}
              </p>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              {r.company.citizenIdMasked && (
                <span className="inline-flex items-center gap-1 rounded-full bg-mint/80 px-3 py-1 text-xs font-semibold text-[#12793a]">
                  🪪 CCCD: {r.company.citizenIdMasked}
                </span>
              )}
              <span className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1 text-xs font-bold ${statusMeta.cls}`}>
                {isVerifiedBadge
                  ? `✓ ${r.company.verifiedBadgeLabel || "Đã xác minh"}`
                  : statusMeta.label}
              </span>
            </div>
          </div>

          {/* Single Employer Type Switcher for the entire page */}
          <div>
            <div className="mb-2.5 flex flex-wrap items-center justify-between gap-2">
              <span className="text-sm font-bold text-navy">
                Loại hình nhà tuyển dụng *
              </span>
              <span className="text-xs text-ink-soft">
                {isPendingReview
                  ? "Đang có hồ sơ chờ Quản lý duyệt — tạm khóa đổi loại hình cho đến khi có kết quả."
                  : "Chọn 1 lần, tự động áp dụng cho cả Hồ sơ công khai và Hồ sơ xác minh."}
              </span>
            </div>

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
              {EMPLOYER_TYPE_OPTIONS.map((item) => {
                const active = employerType === item.type
                return (
                  <button
                    key={item.type}
                    type="button"
                    disabled={isPendingReview && !active}
                    onClick={() => handleTypeChange(item.type)}
                    className={`group relative flex flex-col items-start rounded-2xl border-2 p-3.5 text-left transition-all duration-150 ${
                      active
                        ? "border-brand bg-brand/5 shadow-sm ring-2 ring-brand/15"
                        : isPendingReview
                          ? "border-rule/60 bg-mist/30 opacity-60 cursor-not-allowed"
                          : "border-rule/80 bg-paper/60 hover:border-brand/40 hover:bg-mist/40 cursor-pointer"
                    }`}
                  >
                    <div className="flex w-full items-center justify-between mb-1.5">
                      <span className="text-2xl">{item.icon}</span>
                      <span
                        className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                          active ? "bg-brand text-white" : "bg-ice text-brand"
                        }`}
                      >
                        {active ? "✓ Đang chọn" : item.badgePreview}
                      </span>
                    </div>
                    <span className="text-sm font-bold text-navy">{item.title}</span>
                    <span className="mt-1 text-xs text-ink-soft leading-relaxed line-clamp-2">
                      {item.subtitle}
                    </span>
                  </button>
                )
              })}
            </div>
          </div>

          {/* Clean 2-tab switcher */}
          <div className="flex flex-wrap gap-2 border-t border-line pt-4">
            <button
              type="button"
              onClick={() => setActiveTab("profile")}
              className={`rounded-xl px-4 py-2 text-sm font-bold transition cursor-pointer ${
                activeTab === "profile"
                  ? "bg-brand text-white shadow-sm"
                  : "bg-paper text-ink hover:bg-mist/70 border border-line"
              }`}
            >
              1. Hồ sơ hiển thị công khai
            </button>
            <button
              type="button"
              onClick={() => setActiveTab("verification")}
              className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-sm font-bold transition cursor-pointer ${
                activeTab === "verification"
                  ? "bg-brand text-white shadow-sm"
                  : "bg-paper text-ink hover:bg-mist/70 border border-line"
              }`}
            >
              <span>2. Xác minh uy tín (Quản lý duyệt)</span>
              {verificationStatus === "CHANGES_REQUESTED" && (
                <span className="rounded-full bg-[#fff1e6] px-2 py-0.5 text-[10px] font-extrabold text-[#b4531a]">
                  Cần bổ sung
                </span>
              )}
              {isPendingReview && (
                <span className="rounded-full bg-butter px-2 py-0.5 text-[10px] font-extrabold text-[#8a6a00]">
                  Chờ duyệt
                </span>
              )}
            </button>
          </div>
        </section>

        {/* Tab 1: Public Recruiter Profile */}
        <div className={activeTab === "profile" ? "block" : "hidden"}>
          <Card
            title={`Hồ sơ hiển thị công khai (${activeTypeOption.title})`}
            aside={
              <span className="text-xs text-ink-soft">
                Ứng viên sẽ nhìn thấy thông tin này trên tin tuyển dụng
              </span>
            }
          >
            {loadingProfile ? (
              <div className="space-y-4 py-4 animate-pulse">
                <div className="h-10 bg-mist/60 rounded-xl w-3/4" />
                <div className="h-10 bg-mist/60 rounded-xl w-full" />
                <div className="h-24 bg-mist/60 rounded-xl w-full" />
              </div>
            ) : (
              <form onSubmit={save} noValidate className="grid gap-4 sm:grid-cols-2">
                <Field
                  label={activeCfg.nameLabel}
                  placeholder={activeCfg.namePlaceholder}
                  value={f.name}
                  onChange={(x) => setF({ ...f, name: x.target.value })}
                  error={e.name}
                />

                <Field
                  label={activeCfg.websiteLabel}
                  placeholder={activeCfg.websitePlaceholder}
                  value={f.website}
                  onChange={(x) => setF({ ...f, website: x.target.value })}
                  error={e.website}
                />

                <Field
                  id="recruiter-company-address"
                  label={activeCfg.addressLabel}
                  placeholder="Số nhà, đường, phường/xã, tỉnh/thành phố"
                  value={f.address}
                  disabled={savingCompany}
                  onChange={(event) => setF((current) => ({ ...current, address: event.target.value }))}
                  error={e.address}
                />

                <div className="min-w-0">
                  <label htmlFor="recruiter-map-location" className="mb-1.5 block text-sm font-semibold">
                    Vị trí trên Google Maps (không bắt buộc)
                  </label>
                  <button
                    id="recruiter-map-location"
                    type="button"
                    aria-haspopup="dialog"
                    aria-expanded={addressPickerOpen}
                    disabled={savingCompany}
                    onClick={() => setAddressPickerOpen(true)}
                    className="flex w-full cursor-pointer items-center justify-between gap-3 rounded-xl border-2 border-rule bg-snow px-4 py-3 text-left text-[15px] text-ink transition-colors hover:border-brand hover:bg-white disabled:cursor-not-allowed disabled:opacity-60"
                  >
                    <span className={selectedMapPoint ? "truncate" : "truncate text-ink-soft/70"}>
                      {selectedMapPoint || "Chưa chọn vị trí"}
                    </span>
                    <span className="shrink-0 text-xs font-semibold text-brand">
                      {selectedMapPoint ? "Đổi vị trí" : "Chọn vị trí"}
                    </span>
                  </button>
                </div>

                <fieldset id="recruiter-contact" className="sm:col-span-2 mt-1 min-w-0 rounded-2xl border border-rule bg-snow/70 px-4 pb-4 pt-2">
                  <legend className="px-1 text-sm font-bold text-navy">Phương thức liên lạc</legend>
                  <p className="mb-3 text-sm text-ink-soft">
                    Thêm số điện thoại hoặc email để đăng tin. Ứng viên thấy thông tin này sau khi chốt ca.
                  </p>
                  <div className="grid gap-3 sm:grid-cols-2">
                    <Field
                      label="Số điện thoại liên lạc"
                      name="contactPhone"
                      type="tel"
                      autoComplete="tel"
                      maxLength={30}
                      value={f.contactPhone}
                      onChange={(event) => setF({ ...f, contactPhone: event.target.value })}
                      error={e.contactPhone}
                    />
                    <Field
                      label="Email liên lạc"
                      name="contactEmail"
                      type="email"
                      autoComplete="email"
                      maxLength={150}
                      value={f.contactEmail}
                      onChange={(event) => setF({ ...f, contactEmail: event.target.value })}
                      error={e.contactEmail}
                    />
                  </div>
                </fieldset>

                <label className="block sm:col-span-2">
                  <span className="mb-1.5 block text-sm font-semibold">{activeCfg.descLabel}</span>
                  <textarea
                    rows={4}
                    placeholder={activeCfg.descPlaceholder}
                    value={f.desc}
                    onChange={(x) => setF({ ...f, desc: x.target.value })}
                    className={areaCls}
                  />
                  {e.desc && (
                    <span className="mt-1 block text-xs text-danger">{e.desc}</span>
                  )}
                </label>

                {e.server && (
                  <p role="alert" className="sm:col-span-2 text-sm text-danger font-medium">
                    {e.server}
                  </p>
                )}

                <div className="flex flex-wrap items-center gap-3 sm:col-span-2">
                  <Button type="submit" disabled={savingCompany}>
                    {savingCompany ? "Đang lưu..." : "Lưu hồ sơ công khai"}
                  </Button>
                  {!isVerifiedBadge && !isPendingReview && (
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={savingCompany}
                      onClick={() => void saveAndGoVerification()}
                    >
                      Lưu &amp; Sang bước Xác minh uy tín →
                    </Button>
                  )}
                  {ok && (
                    <span role="status" className="text-sm font-semibold text-[#12793a]">
                      ✓ Đã cập nhật hồ sơ nhà tuyển dụng.
                    </span>
                  )}
                </div>
              </form>
            )}
          </Card>
        </div>

        {/* Tab 2: Verification Section */}
        <div className={activeTab === "verification" ? "block" : "hidden"}>
          <RecruiterVerificationSection
            employerType={employerType}
            companyName={f.name}
            companyAddress={f.address}
            companyWebsite={f.website}
            companyDesc={f.desc}
            onRequestEditProfile={() => setActiveTab("profile")}
            onEnsureProfileSaved={ensureProfileSavedIfNeeded}
            onSyncEmployerType={syncTypeFromBackend}
          />
        </div>
      </div>
      {addressPickerOpen && (
        <LocationPickerModal
          isOpen
          initialAddress={selectedMapPoint ? "" : f.address}
          initialLatitude={f.latitude}
          initialLongitude={f.longitude}
          initialProvider="google"
          title="Chọn vị trí trên Google Maps"
          subtitle="Tìm địa chỉ hoặc đặt ghim, sau đó xác nhận vị trí trên bản đồ."
          onClose={() => setAddressPickerOpen(false)}
          onConfirm={({ latitude, longitude }) => {
            setF((current) => ({ ...current, latitude, longitude }))
            setOk(false)
          }}
        />
      )}
    </RecruiterShell>
  )
}
