import { useEffect, useRef, useState } from "react"
import { getErrorMessage, recruitersApi } from "../../api"
import { RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { ractions, useStore } from "../../store"


export type EmployerType = "INDIVIDUAL" | "STORE" | "ENTERPRISE"

interface EmployerTypeOption {
  type: EmployerType
  title: string
  icon: string
  subtitle: string
  badge: string
}

const EMPLOYER_TYPES: EmployerTypeOption[] = [
  {
    type: "INDIVIDUAL",
    title: "Cá nhân / Hộ gia đình",
    icon: "🏠",
    subtitle: "Gia sư, người trông trẻ, phụ việc gia đình, chăm sóc thú cưng...",
    badge: "Phổ biến",
  },
  {
    type: "STORE",
    title: "Cửa hàng / Hộ quán",
    icon: "☕",
    subtitle: "Quán cà phê, trà sữa, quán ăn, shop thời trang mini...",
    badge: "Phổ biến",
  },
  {
    type: "ENTERPRISE",
    title: "Doanh nghiệp / Tổ chức",
    icon: "🏢",
    subtitle: "Công ty, văn phòng, agency, trung tâm đào tạo...",
    badge: "Chính quy",
  },
]

const TYPE_CONFIG: Record<
  EmployerType,
  {
    nameLabel: string
    namePlaceholder: string
    nameError: string
    websiteLabel: string
    websitePlaceholder: string
    addressLabel: string
    addressPlaceholder: string
    addressError: string
    descLabel: string
    descPlaceholder: string
    trustTip: string
  }
> = {
  INDIVIDUAL: {
    nameLabel: "Tên người đại diện / Hộ gia đình *",
    namePlaceholder: "Ví dụ: Gia đình chị Thanh Mai, Bác Hoàng Long, Anh Tuấn...",
    nameError: "Vui lòng nhập tên người đại diện hoặc hộ gia đình.",
    websiteLabel: "Trang cá nhân / Mạng xã hội (không bắt buộc)",
    websitePlaceholder: "Link Facebook, Zalo hoặc LinkedIn cá nhân...",
    addressLabel: "Địa chỉ làm việc / Nơi làm việc *",
    addressPlaceholder: "Số nhà, ngõ/đường, phường/xã, quận/huyện (nơi sinh viên đến làm)",
    addressError: "Vui lòng nhập địa chỉ nơi làm việc.",
    descLabel: "Giới thiệu gia đình & nhu cầu công việc",
    descPlaceholder: "Mô tả ngắn gọn về nhu cầu công việc, thời gian cần người, sự hỗ trợ ăn uống/đi lại dành cho sinh viên...",
    trustTip: "Với cá nhân / hộ gia đình, việc xác thực CCCD chính chủ là yếu tố then chốt giúp sinh viên hoàn toàn yên tâm đến làm việc. Tin đăng của bạn sẽ nhận huy hiệu ✓ Đã xác minh (Verified) uy tín.",
  },
  STORE: {
    nameLabel: "Tên cửa hàng / Thương hiệu *",
    namePlaceholder: "Ví dụ: Highlands Coffee - Cầu Giấy, Tiệm Bánh Mì Cô Ba, Shop 20...",
    nameError: "Vui lòng nhập tên cửa hàng hoặc thương hiệu.",
    websiteLabel: "Fanpage / Website cửa hàng (không bắt buộc)",
    websitePlaceholder: "Link Fanpage Facebook, Instagram, ShopeeFood hoặc Website...",
    addressLabel: "Địa chỉ cửa hàng / Cơ sở làm việc *",
    addressPlaceholder: "Số nhà, đường, phường/xã, quận/huyện, tỉnh/thành phố",
    addressError: "Vui lòng nhập địa chỉ cửa hàng.",
    descLabel: "Giới thiệu cửa hàng & môi trường làm việc",
    descPlaceholder: "Mô tả về quy mô quán, tính chất ca làm việc, hỗ trợ ăn uống hoặc thưởng chuyên cần cho sinh viên...",
    trustTip: "Chủ quán / quản lý cửa hàng định danh CCCD chính chủ sẽ được cấp huy hiệu ✓ Đã xác minh (Verified), tăng 80% lượt sinh viên ứng tuyển ca làm.",
  },
  ENTERPRISE: {
    nameLabel: "Tên công ty / Doanh nghiệp *",
    namePlaceholder: "Ví dụ: Công ty Cổ phần Công nghệ ABC, Trung tâm Anh ngữ Edu...",
    nameError: "Vui lòng nhập tên công ty hoặc doanh nghiệp.",
    websiteLabel: "Website doanh nghiệp",
    websitePlaceholder: "https://example.vn",
    addressLabel: "Địa chỉ làm việc / Trụ sở văn phòng *",
    addressPlaceholder: "Số nhà, tòa nhà, đường, phường/xã, quận/huyện, tỉnh/thành phố",
    addressError: "Vui lòng nhập địa chỉ trụ sở/văn phòng.",
    descLabel: "Giới thiệu doanh nghiệp",
    descPlaceholder: "Mô tả ngắn gọn về môi trường làm việc, văn hóa công ty và chế độ hỗ trợ dành cho sinh viên...",
    trustTip: "Đại diện doanh nghiệp xác thực CCCD gắn chip hợp pháp sẽ giúp tin tuyển dụng được kiểm duyệt nhanh và hiển thị ưu tiên trên CampusJob.",
  },
}

export default function Company() {
  const { recruiter: r, user } = useStore()
  const [loadingProfile, setLoadingProfile] = useState(true)
  const [f, setF] = useState({
    name: "",
    address: "",
    website: "",
    desc: "",
  })
  const [e, setE] = useState<Record<string, string>>({})
  const [ok, setOk] = useState(false)
  const [savingCompany, setSavingCompany] = useState(false)
  const [employerType, setEmployerType] = useState<EmployerType>(() => {
    const saved = localStorage.getItem("cjs_recruiter_type") as EmployerType
    if (saved && (saved === "INDIVIDUAL" || saved === "STORE" || saved === "ENTERPRISE")) {
      return saved
    }
    return "STORE"
  })

  const handleTypeChange = (type: EmployerType) => {
    setEmployerType(type)
    localStorage.setItem("cjs_recruiter_type", type)
    setE({})
  }

  const activeCfg = TYPE_CONFIG[employerType]

  // eKYC states
  const [showEkycForm, setShowEkycForm] = useState(false)
  const [cardFile, setCardFile] = useState<File | null>(null)
  const [cardPreview, setCardPreview] = useState<string | null>(null)
  const [selfieFile, setSelfieFile] = useState<File | null>(null)
  const [selfiePreview, setSelfiePreview] = useState<string | null>(null)

  // Declared/confirm fields (optional cross-check with OCR)
  const [declaredIdNumber, setDeclaredIdNumber] = useState("")
  const [declaredFullName, setDeclaredFullName] = useState(user?.name ?? "")
  const [declaredDob, setDeclaredDob] = useState("")
  const [agreePrivacy, setAgreePrivacy] = useState(false)

  // Webcam & Liveness states (Live stream only - no file upload)
  const [cameraActive, setCameraActive] = useState(false)
  const [livenessStep, setLivenessStep] = useState<"idle" | "align" | "ready" | "passed">("idle")
  const [cameraError, setCameraError] = useState<string | null>(null)
  const videoRef = useRef<HTMLVideoElement | null>(null)
  const streamRef = useRef<MediaStream | null>(null)

  const [ekycLoading, setEkycLoading] = useState(false)
  const [ekycError, setEkycError] = useState<string | null>(null)
  const [ekycSuccessMsg, setEkycSuccessMsg] = useState<string | null>(null)

  useEffect(() => {
    let mounted = true
    ractions.fetchCompanyProfile().finally(() => {
      if (mounted) setLoadingProfile(false)
    })
    return () => {
      mounted = false
      stopCamera()
    }
  }, [])

  useEffect(() => {
    setF({
      name: r.company.name || "",
      address: r.company.address || "",
      website: r.company.website || "",
      desc: r.company.desc || "",
    })
    if (!r.company.verified || !r.company.citizenIdMasked) {
      setShowEkycForm(true)
    } else {
      setShowEkycForm(false)
    }
  }, [r.company])

  useEffect(() => {
    if (user?.name && !declaredFullName) {
      setDeclaredFullName(user.name)
    }
  }, [user?.name])

  const stopCamera = () => {
    if (streamRef.current) {
      streamRef.current.getTracks().forEach((t) => t.stop())
      streamRef.current = null
    }
    setCameraActive(false)
  }

  const startCamera = async () => {
    setCameraError(null)
    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: "user", width: { ideal: 640 }, height: { ideal: 480 } },
        audio: false,
      })
      streamRef.current = stream
      setCameraActive(true)
      setLivenessStep("align")
      setTimeout(() => {
        if (videoRef.current) {
          videoRef.current.srcObject = stream
          videoRef.current.play().catch(() => {})
        }
      }, 100)
      setTimeout(() => {
        setLivenessStep((prev) => (prev === "align" ? "ready" : prev))
      }, 1500)
    } catch {
      setCameraError(
        "Không thể mở máy ảnh. Vui lòng cấp quyền Camera cho trang web trong cài đặt trình duyệt (nhấp biểu tượng 🔒 trên thanh địa chỉ) hoặc dùng thiết bị có webcam."
      )
    }
  }

  const captureSelfieFromWebcam = () => {
    const video = videoRef.current
    if (!video) return
    const canvas = document.createElement("canvas")
    canvas.width = video.videoWidth || 640
    canvas.height = video.videoHeight || 480
    const ctx = canvas.getContext("2d")
    if (!ctx) return
    // Lật ngang canvas để ảnh trùng khớp với hình hiển thị gương trên webcam
    ctx.translate(canvas.width, 0)
    ctx.scale(-1, 1)
    ctx.drawImage(video, 0, 0, canvas.width, canvas.height)
    canvas.toBlob(
      (blob) => {
        if (!blob) return
        const file = new File([blob], `selfie_live_${Date.now()}.jpg`, { type: "image/jpeg" })
        setSelfieFile(file)
        setSelfiePreview(URL.createObjectURL(blob))
        setLivenessStep("passed")
        setEkycError(null)
        stopCamera()
      },
      "image/jpeg",
      0.92,
    )
  }

  const onSelectCardFile = (ev: React.ChangeEvent<HTMLInputElement>) => {
    const file = ev.target.files?.[0]
    if (!file) return
    setCardFile(file)
    setCardPreview(URL.createObjectURL(file))
    setEkycError(null)
  }

  const save = async (ev: React.FormEvent) => {
    ev.preventDefault()
    const n: Record<string, string> = {}
    if (!f.name.trim()) n.name = activeCfg.nameError
    if (!f.address.trim()) n.address = activeCfg.addressError
    setE(n)
    setOk(false)
    if (Object.keys(n).length) return

    setSavingCompany(true)
    try {
      const token = localStorage.getItem("cjs_access_token")
      if (token) {
        const updated = await recruitersApi.updateMyProfile({
          companyName: f.name.trim(),
          companyAddress: f.address.trim(),
          description: f.desc?.trim() || null,
          websiteUrl: f.website?.trim() || null,
        })
        ractions.company({
          ...r.company,
          name: updated.companyName,
          address: updated.companyAddress ?? f.address,
          desc: updated.description ?? f.desc,
          website: updated.websiteUrl ?? f.website,
          verified: updated.isVerified,
          citizenIdMasked: updated.citizenIdMasked,
          verifiedFullName: updated.verifiedFullName,
          cccdExpiryDate: updated.cccdExpiryDate,
          faceMatchScore: updated.faceMatchScore,
          verifiedAtUtc: updated.verifiedAtUtc,
          privacyConsentAtUtc: updated.privacyConsentAtUtc,
        })
      } else {
        ractions.company(f)
      }
      setOk(true)
      setTimeout(() => setOk(false), 3500)
    } catch (err) {
      setE({ server: getErrorMessage(err) })
    } finally {
      setSavingCompany(false)
    }
  }

  const submitEkyc = async (ev: React.FormEvent) => {
    ev.preventDefault()
    setEkycError(null)
    setEkycSuccessMsg(null)

    if (!cardFile) {
      setEkycError("Vui lòng tải lên ảnh mặt trước thẻ CCCD gắn chip.")
      return
    }
    if (!selfieFile) {
      setEkycError("Vui lòng chụp ảnh khuôn mặt trực tiếp qua Webcam để đối chiếu sinh trắc học.")
      return
    }
    if (declaredIdNumber.trim() && !/^\d{12}$/.test(declaredIdNumber.trim())) {
      setEkycError("Số CCCD nếu nhập phải bao gồm đúng 12 chữ số.")
      return
    }
    if (!agreePrivacy) {
      setEkycError("Bạn cần đánh dấu đồng ý điều khoản xử lý dữ liệu cá nhân theo Nghị định 13/2023/NĐ-CP.")
      return
    }

    setEkycLoading(true)
    try {
      const res = await recruitersApi.verifyEkyc({
        cardImage: cardFile,
        selfieImage: selfieFile,
        agreePrivacyPolicy: agreePrivacy,
        declaredIdNumber: declaredIdNumber.trim() || undefined,
        declaredFullName: declaredFullName.trim() || undefined,
        declaredDateOfBirth: declaredDob.trim() || undefined,
      })

      ractions.company({
        verified: res.isVerified,
        citizenIdMasked: res.citizenIdMasked,
        verifiedFullName: res.verifiedFullName,
        cccdExpiryDate: res.cccdExpiryDate,
        faceMatchScore: res.faceMatchScore,
        verifiedAtUtc: res.verifiedAtUtc,
        privacyConsentAtUtc: res.privacyConsentAtUtc,
      })

      setEkycSuccessMsg(res.message || "Xác minh danh tính Nhà tuyển dụng (eKYC) thành công!")
      setShowEkycForm(false)
      setCardFile(null)
      setSelfieFile(null)
    } catch (err) {
      setEkycError(getErrorMessage(err))
    } finally {
      setEkycLoading(false)
    }
  }

  const isEkycVerified = Boolean(r.company.verified && r.company.citizenIdMasked)

  return (
    <RecruiterShell
      active="company"
      title="Hồ sơ nhà tuyển dụng & Định danh eKYC"
      intro="Thông tin nhà tuyển dụng (cá nhân, hộ gia đình, cửa hàng hoặc doanh nghiệp) hiển thị trên tin tuyển dụng và trạng thái xác thực bằng CCCD gắn chip."
    >
      <div className="space-y-6">
        {/* Card 1: Thông tin cửa hàng / doanh nghiệp */}
        <Card
          title="Thông tin cửa hàng / doanh nghiệp"
          aside={
            <span
              className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1 text-xs font-bold ${
                isEkycVerified ? "bg-mint text-[#12793a]" : "bg-butter text-[#8a6a00]"
              }`}
            >
              {isEkycVerified ? "✓ Đã xác minh eKYC" : "Chờ xác minh eKYC"}
            </span>
          }
        >
          {loadingProfile ? (
            <div className="space-y-4 py-4 animate-pulse">
              <div className="h-10 bg-mist/60 rounded-xl w-3/4"></div>
              <div className="h-10 bg-mist/60 rounded-xl w-full"></div>
              <div className="h-24 bg-mist/60 rounded-xl w-full"></div>
            </div>
          ) : (
            <form onSubmit={save} noValidate className="grid gap-4 sm:grid-cols-2">
              {/* Bộ chọn loại hình nhà tuyển dụng */}
              <div className="sm:col-span-2 mb-2">
                <div className="mb-2.5 flex items-center justify-between">
                  <span className="text-sm font-semibold text-navy">
                    Loại hình nhà tuyển dụng:
                  </span>
                  <span className="text-xs text-ink-soft">
                    Chọn nhóm phù hợp để tự động hiển thị mẫu thông tin tương ứng
                  </span>
                </div>
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                  {EMPLOYER_TYPES.map((item) => {
                    const active = employerType === item.type
                    return (
                      <button
                        key={item.type}
                        type="button"
                        onClick={() => handleTypeChange(item.type)}
                        className={`group relative flex flex-col items-start rounded-2xl border-2 p-3.5 text-left transition-all duration-200 cursor-pointer ${
                          active
                            ? "border-brand bg-brand/5 shadow-sm ring-2 ring-brand/15"
                            : "border-rule/80 bg-paper/60 hover:border-brand/40 hover:bg-mist/40"
                        }`}
                      >
                        <div className="flex w-full items-center justify-between mb-1.5">
                          <span className="text-2xl transition-transform group-hover:scale-110">
                            {item.icon}
                          </span>
                          <span
                            className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                              active
                                ? "bg-brand text-white"
                                : "bg-mist text-ink-soft"
                            }`}
                          >
                            {active ? "✓ Đang chọn" : item.badge}
                          </span>
                        </div>
                        <span className="text-sm font-bold text-navy">
                          {item.title}
                        </span>
                        <span className="mt-1 text-xs text-ink-soft leading-relaxed line-clamp-2">
                          {item.subtitle}
                        </span>
                      </button>
                    )
                  })}
                </div>
              </div>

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
              />

              <div className="sm:col-span-2">
                <Field
                  label={activeCfg.addressLabel}
                  placeholder={activeCfg.addressPlaceholder}
                  value={f.address}
                  onChange={(x) => setF({ ...f, address: x.target.value })}
                  error={e.address}
                />
              </div>

              <label className="block sm:col-span-2">
                <span className="mb-1.5 block text-sm font-semibold">{activeCfg.descLabel}</span>
                <textarea
                  rows={4}
                  placeholder={activeCfg.descPlaceholder}
                  value={f.desc}
                  onChange={(x) => setF({ ...f, desc: x.target.value })}
                  className={areaCls}
                />
              </label>

              {e.server && (
                <p role="alert" className="sm:col-span-2 text-sm text-danger font-medium">
                  {e.server}
                </p>
              )}

              <div className="flex items-center gap-4 sm:col-span-2">
                <Button type="submit" disabled={savingCompany}>
                  {savingCompany ? "Đang lưu..." : "Lưu thay đổi"}
                </Button>
                {ok && (
                  <span role="status" className="text-sm font-semibold text-[#12793a]">
                    ✓ Đã cập nhật hồ sơ nhà tuyển dụng thành công.
                  </span>
                )}
              </div>
            </form>
          )}
        </Card>

        {/* Card 2: Xác minh danh tính eKYC */}
        <Card
          title="Xác minh danh tính Nhà tuyển dụng (eKYC CCCD)"
          aside={
            isEkycVerified && !showEkycForm ? (
              <Button variant="ghost" onClick={() => setShowEkycForm(true)}>
                Xác minh lại CCCD
              </Button>
            ) : undefined
          }
        >
          {/* Thông điệp cam kết bảo mật tinh gọn theo Nghị định 13 */}
          <div className="mb-5 rounded-2xl border border-emerald-200 bg-emerald-50/70 p-4 text-xs leading-relaxed text-emerald-950">
            <div className="flex items-center gap-2 font-bold text-emerald-900">
              <span className="text-base">🛡️</span>
              <span>Bảo vệ Dữ liệu Cá nhân theo Nghị định 13/2023/NĐ-CP & Luật Căn cước 2023</span>
            </div>
            <p className="mt-2 text-emerald-900 font-medium">
              💡 {activeCfg.trustTip}
            </p>
            <ul className="mt-2 list-disc space-y-1 pl-4 text-emerald-900/90">
              <li>
                <strong>Zero-Retention (Không lưu file ảnh):</strong> Ảnh CCCD và ảnh Selfie chỉ được đọc tức thời trên RAM để AI đối chiếu và lập tức hủy vĩnh viễn sau khi có kết quả.
              </li>
              <li>
                <strong>Bảo vệ 3 lớp số CCCD:</strong> Băm một chiều HMAC-SHA256, che bảo mật (001*****2345) và mã hóa AES-256-GCM.
              </li>
              <li>
                <strong>Chỉ chấp nhận Live Webcam:</strong> Bắt buộc chụp trực tiếp từ Camera để đảm bảo chính chủ, không chấp nhận ảnh tải từ máy tính.
              </li>
            </ul>
          </div>

          {ekycSuccessMsg && (
            <div
              role="status"
              className="mb-5 rounded-2xl bg-mint px-4 py-3 text-sm font-semibold text-[#12793a]"
            >
              {ekycSuccessMsg}
            </div>
          )}

          {isEkycVerified && !showEkycForm ? (
            <div className="rounded-2xl border border-line bg-paper p-5">
              <div className="flex flex-wrap items-center justify-between gap-4 border-b border-line pb-4">
                <div>
                  <span className="inline-flex items-center gap-1.5 rounded-full bg-mint px-3 py-1 text-xs font-bold text-[#12793a]">
                    ✓ ĐÃ XÁC THỰC SINH TRẮC HỌC & CCCD
                  </span>
                  <h4 className="mt-2 font-display text-lg font-bold">
                    {r.company.verifiedFullName || user?.name || "Nhà tuyển dụng đã xác minh"}
                  </h4>
                </div>
                {r.company.faceMatchScore != null && (
                  <div className="rounded-xl bg-white px-4 py-2 text-right shadow-2xs">
                    <span className="block text-xs text-ink-soft">Độ khớp sinh trắc học</span>
                    <span className="font-display text-lg font-extrabold text-[#12793a]">
                      {r.company.faceMatchScore}%
                    </span>
                  </div>
                )}
              </div>

              <div className="mt-4 grid gap-4 text-sm sm:grid-cols-3">
                <div>
                  <span className="block text-xs text-ink-soft">Số CCCD (Đã che bảo mật)</span>
                  <span className="mt-0.5 block font-mono text-base font-bold tracking-wider">
                    {r.company.citizenIdMasked || "001*****8899"}
                  </span>
                </div>
                <div>
                  <span className="block text-xs text-ink-soft">Thời điểm xác thực eKYC</span>
                  <span className="mt-0.5 block font-semibold">
                    {r.company.verifiedAtUtc
                      ? new Date(r.company.verifiedAtUtc).toLocaleString("vi-VN")
                      : "Đã xác thực trên hệ thống"}
                  </span>
                </div>
                <div>
                  <span className="block text-xs text-ink-soft">Đồng ý bảo vệ DLCN (NĐ 13/2023)</span>
                  <span className="mt-0.5 block font-semibold text-[#12793a]">
                    Đã ghi nhận lưu vết pháp lý
                  </span>
                </div>
              </div>
            </div>
          ) : (
            <form onSubmit={submitEkyc} noValidate className="space-y-6">
              {ekycError && (
                <div
                  role="alert"
                  className="rounded-2xl bg-[#fde7e3] px-4 py-3 text-sm font-semibold text-[#b02a17]"
                >
                  {ekycError}
                </div>
              )}

              <div className="grid gap-6 lg:grid-cols-2">
                {/* Bước 1: Ảnh mặt trước CCCD */}
                <div className="rounded-2xl border border-line bg-paper/60 p-4">
                  <div className="mb-3 flex items-center justify-between">
                    <span className="font-display text-sm font-bold">
                      1. Ảnh mặt trước thẻ CCCD gắn chip *
                    </span>
                    <span className="rounded-full bg-white px-2.5 py-0.5 text-xs font-semibold text-ink-soft">
                      JPG / PNG &le; 10MB
                    </span>
                  </div>
                  <p className="mb-3 text-xs text-ink-soft">
                    Đặt thẻ CCCD trên mặt phẳng đủ sáng, không bị lóa đèn hoặc mất góc.
                  </p>

                  {cardPreview ? (
                    <div className="mb-3 overflow-hidden rounded-xl border border-line bg-white">
                      <img
                        src={cardPreview}
                        alt="Xem trước mặt trước CCCD"
                        className="h-44 w-full object-contain"
                      />
                    </div>
                  ) : (
                    <div className="mb-3 flex h-44 flex-col items-center justify-center rounded-xl border-2 border-dashed border-line bg-white p-4 text-center text-xs text-ink-soft">
                      <span className="text-2xl">🪪</span>
                      <span className="mt-1 font-semibold text-ink">Chưa chọn ảnh mặt trước CCCD</span>
                      <span>Hình ảnh chỉ được đọc trên RAM, không lưu trữ lâu dài</span>
                    </div>
                  )}

                  <label className="inline-flex cursor-pointer items-center justify-center rounded-full border border-line bg-white px-4 py-2 text-xs font-bold text-ink hover:bg-paper">
                    <span>{cardFile ? "Đổi ảnh CCCD khác" : "Chọn ảnh mặt trước CCCD"}</span>
                    <input
                      type="file"
                      accept="image/jpeg,image/png,image/webp"
                      onChange={onSelectCardFile}
                      className="hidden"
                    />
                  </label>
                </div>

                {/* Bước 2: Chụp Live Selfie qua Webcam (Loại bỏ upload ảnh có sẵn) */}
                <div className="rounded-2xl border border-line bg-paper/60 p-4">
                  <div className="mb-3 flex items-center justify-between">
                    <span className="font-display text-sm font-bold">
                      2. Xác thực khuôn mặt trực tiếp (Live Webcam Selfie) *
                    </span>
                    {livenessStep === "passed" && (
                      <span className="rounded-full bg-mint px-2.5 py-0.5 text-xs font-bold text-[#12793a]">
                        ✓ Đã chụp từ Webcam
                      </span>
                    )}
                  </div>
                  <p className="mb-3 text-xs text-ink-soft">
                    Bắt buộc chụp khuôn mặt trực tiếp qua Webcam để chống giả mạo danh tính (không dùng ảnh tải từ máy).
                  </p>

                  {cameraActive ? (
                    <div className="mb-3 space-y-2">
                      <div className="relative mx-auto aspect-[4/3] max-w-sm overflow-hidden rounded-2xl border-2 border-forest bg-black">
                        <video
                          ref={videoRef}
                          autoPlay
                          playsInline
                          muted
                          className="h-full w-full -scale-x-100 object-cover"
                        />
                        <div className="pointer-events-none absolute inset-0 flex items-center justify-center">
                          <div className="h-44 w-32 rounded-full border-2 border-dashed border-emerald-400 shadow-[0_0_0_9999px_rgba(0,0,0,0.45)]" />
                        </div>
                        <div className="absolute right-2 bottom-2 left-2 rounded-lg bg-black/80 px-3 py-1.5 text-center text-xs font-semibold text-white">
                          {livenessStep === "align"
                            ? "1. Đưa khuôn mặt vào giữa khung oval..."
                            : "2. Nhìn thẳng vào camera, giữ yên và bấm Chụp"}
                        </div>
                      </div>
                      <div className="flex flex-wrap items-center justify-center gap-2">
                        <Button type="button" onClick={captureSelfieFromWebcam} className="!px-5 !py-2.5">
                          📸 Chụp xác thực ngay
                        </Button>
                        <Button type="button" variant="ghost" onClick={stopCamera}>
                          Đóng Camera
                        </Button>
                      </div>
                    </div>
                  ) : selfiePreview ? (
                    <div className="space-y-3">
                      <div className="overflow-hidden rounded-xl border border-line bg-white">
                        <img
                          src={selfiePreview}
                          alt="Xem trước ảnh Selfie"
                          className="h-44 w-full object-contain"
                        />
                      </div>
                      <div className="flex items-center justify-between">
                        <span className="text-xs font-semibold text-[#12793a]">
                          ✓ Đã ghi nhận ảnh chân dung từ Webcam
                        </span>
                        <Button type="button" variant="ghost" onClick={startCamera} className="!text-xs">
                          📸 Chụp lại qua Webcam
                        </Button>
                      </div>
                    </div>
                  ) : (
                    <div className="space-y-3">
                      <div className="flex h-44 flex-col items-center justify-center rounded-xl border-2 border-dashed border-line bg-white p-4 text-center text-xs text-ink-soft">
                        <span className="text-3xl">🤳</span>
                        <span className="mt-1 font-semibold text-ink">Chưa có ảnh khuôn mặt Live Selfie</span>
                        <span className="mt-1 text-ink-soft">
                          Nhấn nút bên dưới để bật Webcam và chụp trực tiếp
                        </span>
                      </div>
                      <div className="flex flex-col gap-2">
                        <Button type="button" onClick={startCamera} className="w-full !py-2.5">
                          🎥 Mở Webcam Chụp Khuôn Mặt
                        </Button>
                        <p className="text-center text-[11px] text-ink-soft">
                          🔒 Hệ thống chỉ chấp nhận ảnh chụp thời gian thực để ngăn chặn mạo danh.
                        </p>
                      </div>
                    </div>
                  )}

                  {cameraError && (
                    <div className="mt-3 rounded-xl bg-amber-50 border border-amber-200 p-3 text-xs text-amber-900 leading-relaxed">
                      {cameraError}
                    </div>
                  )}
                </div>
              </div>

              {/* Bước 3: Thông tin đối chiếu chuẩn 12 số CCCD (Hỗ trợ kiểm tra chéo) */}
              <div className="rounded-2xl border border-line bg-paper/40 p-4">
                <p className="mb-1 font-display text-sm font-bold">
                  3. Thông tin đối chiếu (Tùy chọn - Hỗ trợ kiểm tra chéo với AI OCR)
                </p>
                <p className="mb-3 text-xs text-ink-soft">
                  Hệ thống tự động trích xuất thông tin trên thẻ CCCD bằng AI OCR. Bạn có thể nhập thêm các thông tin dưới đây để kiểm tra chéo độ chính xác trong trường hợp ảnh chụp bị mờ.
                </p>
                <div className="grid gap-4 sm:grid-cols-3">
                  <Field
                    label="Số CCCD (12 chữ số)"
                    placeholder="VD: 001202012345"
                    maxLength={12}
                    value={declaredIdNumber}
                    onChange={(ev) => setDeclaredIdNumber(ev.target.value.replace(/\D/g, ""))}
                    hint="Chỉ dùng để băm chống trùng & đối chiếu"
                  />
                  <Field
                    label="Họ và tên trên CCCD"
                    placeholder="VD: NGUYỄN VĂN A"
                    value={declaredFullName}
                    onChange={(ev) => setDeclaredFullName(ev.target.value)}
                    hint="Gợi ý từ tên tài khoản. Bạn có thể sửa lại nếu tên trên CCCD khác biệt."
                  />
                  <Field
                    label="Ngày sinh (dd/mm/yyyy)"
                    placeholder="VD: 15/08/2000"
                    value={declaredDob}
                    onChange={(ev) => setDeclaredDob(ev.target.value)}
                    hint="Người đại diện cần đủ 18 tuổi trở lên"
                  />
                </div>
              </div>

              {/* Bước 4: Sự đồng ý rõ ràng (Điều 11 Nghị định 13/2023/NĐ-CP) */}
              <label className="flex cursor-pointer items-start gap-3 rounded-2xl border border-line bg-white p-4 text-xs leading-relaxed">
                <input
                  type="checkbox"
                  checked={agreePrivacy}
                  onChange={(ev) => setAgreePrivacy(ev.target.checked)}
                  className="mt-0.5 h-4 w-4 rounded border-line accent-forest"
                />
                <span>
                  <strong>Tôi đồng ý cho phép CampusJob xử lý dữ liệu CCCD và sinh trắc học khuôn mặt</strong> để xác thực danh tính Nhà tuyển dụng theo quy định tại{" "}
                  <strong>Nghị định 13/2023/NĐ-CP</strong> và <strong>Luật Căn cước 2023</strong>. Tôi hiểu rằng ảnh gốc chỉ được xử lý tức thời trong bộ nhớ RAM (Zero-Retention) và số CCCD được bảo vệ bằng mã băm một chiều.
                </span>
              </label>

              <div className="flex flex-wrap items-center gap-3">
                <Button type="submit" disabled={ekycLoading}>
                  {ekycLoading ? "Đang xác thực AI eKYC..." : "Xác minh danh tính ngay"}
                </Button>
                {isEkycVerified && (
                  <Button type="button" variant="ghost" onClick={() => setShowEkycForm(false)}>
                    Hủy
                  </Button>
                )}
              </div>
            </form>
          )}
        </Card>
      </div>
    </RecruiterShell>
  )
}
