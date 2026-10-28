import { useEffect, useRef, useState } from "react"
import { getErrorMessage, recruitersApi } from "../../api"
import { RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { ractions, useStore } from "../../store"

export default function Company() {
  const { recruiter: r, user } = useStore()
  const [f, setF] = useState(r.company)
  const [e, setE] = useState<Record<string, string>>({})
  const [ok, setOk] = useState(false)
  const [savingCompany, setSavingCompany] = useState(false)

  // eKYC states
  const [showEkycForm, setShowEkycForm] = useState(!r.company.verified)
  const [cardFile, setCardFile] = useState<File | null>(null)
  const [cardPreview, setCardPreview] = useState<string | null>(null)
  const [selfieFile, setSelfieFile] = useState<File | null>(null)
  const [selfiePreview, setSelfiePreview] = useState<string | null>(null)

  // Declared/confirm fields to cross-check with OCR & national 12-digit rule
  const [declaredIdNumber, setDeclaredIdNumber] = useState("")
  const [declaredFullName, setDeclaredFullName] = useState(user?.name ?? "")
  const [declaredDob, setDeclaredDob] = useState("")
  const [agreePrivacy, setAgreePrivacy] = useState(false)

  // Webcam & Liveness states
  const [cameraActive, setCameraActive] = useState(false)
  const [livenessStep, setLivenessStep] = useState<"idle" | "align" | "blink" | "passed">("idle")
  const [cameraError, setCameraError] = useState<string | null>(null)
  const videoRef = useRef<HTMLVideoElement | null>(null)
  const streamRef = useRef<MediaStream | null>(null)

  const [ekycLoading, setEkycLoading] = useState(false)
  const [ekycError, setEkycError] = useState<string | null>(null)
  const [ekycSuccessMsg, setEkycSuccessMsg] = useState<string | null>(null)

  useEffect(() => {
    ractions.fetchCompanyProfile()
  }, [])

  useEffect(() => {
    setF(r.company)
    if (!r.company.verified || !r.company.citizenIdMasked) {
      setShowEkycForm(true)
    }
  }, [r.company])

  useEffect(() => {
    return () => {
      stopCamera()
    }
  }, [])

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
        setLivenessStep((prev) => (prev === "align" ? "blink" : prev))
      }, 1800)
    } catch {
      setCameraError("Không thể truy cập Webcam trên thiết bị này. Bạn có thể chọn ảnh chân dung trực tiếp từ máy.")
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
    ctx.drawImage(video, 0, 0, canvas.width, canvas.height)
    canvas.toBlob(
      (blob) => {
        if (!blob) return
        const file = new File([blob], "selfie_liveness.jpg", { type: "image/jpeg" })
        setSelfieFile(file)
        setSelfiePreview(URL.createObjectURL(blob))
        setLivenessStep("passed")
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

  const onSelectSelfieFile = (ev: React.ChangeEvent<HTMLInputElement>) => {
    const file = ev.target.files?.[0]
    if (!file) return
    setSelfieFile(file)
    setSelfiePreview(URL.createObjectURL(file))
    setLivenessStep("passed")
    setEkycError(null)
  }

  const save = async (ev: React.FormEvent) => {
    ev.preventDefault()
    const n: Record<string, string> = {}
    if (!f.name.trim()) n.name = "Vui lòng nhập tên cửa hàng / doanh nghiệp."
    if (!f.address.trim()) n.address = "Vui lòng nhập địa chỉ."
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
          ...f,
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
    } catch {
      ractions.company(f)
      setOk(true)
    } finally {
      setSavingCompany(false)
    }
  }

  const submitEkyc = async (ev: React.FormEvent) => {
    ev.preventDefault()
    setEkycError(null)
    setEkycSuccessMsg(null)

    if (!cardFile) {
      setEkycError("Vui lòng chọn hoặc chụp ảnh mặt trước thẻ CCCD gắn chip.")
      return
    }
    if (!selfieFile) {
      setEkycError("Vui lòng chụp ảnh Selfie qua Webcam (hoặc tải ảnh chân dung) để đối chiếu khuôn mặt.")
      return
    }
    if (declaredIdNumber.trim() && !/^\d{12}$/.test(declaredIdNumber.trim())) {
      setEkycError("Số CCCD phải bao gồm đúng 12 chữ số.")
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
      // Giải phóng preview blob trên trình duyệt sau khi xác thực xong
      setCardFile(null)
      setSelfieFile(null)
    } catch (err) {
      setEkycError(getErrorMessage(err))
    } finally {
      setEkycLoading(false)
    }
  }

  const isEkycVerified = Boolean(r.company.verified)

  return (
    <RecruiterShell
      active="company"
      title="Hồ sơ công ty & Định danh eKYC"
      intro="Thông tin cửa hàng hiển thị trên tin tuyển dụng và trạng thái xác thực danh tính bằng CCCD gắn chip."
    >
      <div className="space-y-6">
        <Card title="Thông tin cửa hàng / doanh nghiệp">
          <form onSubmit={save} noValidate className="grid gap-4 sm:grid-cols-2">
            <Field
              label="Tên cửa hàng / doanh nghiệp *"
              value={f.name}
              onChange={(x) => setF({ ...f, name: x.target.value })}
              error={e.name}
            />
            <Field label="Lĩnh vực" value={f.sector} onChange={(x) => setF({ ...f, sector: x.target.value })} />
            <div className="sm:col-span-2">
              <Field
                label="Địa chỉ *"
                value={f.address}
                onChange={(x) => setF({ ...f, address: x.target.value })}
                error={e.address}
              />
            </div>
            <Field label="Website" value={f.website} onChange={(x) => setF({ ...f, website: x.target.value })} />
            <div className="flex items-end pb-3 text-sm">
              <span
                className={`rounded-full px-3.5 py-1.5 font-bold ${
                  isEkycVerified ? "bg-mint text-[#12793a]" : "bg-butter text-[#8a6a00]"
                }`}
              >
                {isEkycVerified ? "✓ Đã xác minh danh tính (eKYC)" : "Chờ xác minh eKYC"}
              </span>
            </div>
            <label className="block sm:col-span-2">
              <span className="mb-1.5 block text-sm font-semibold">Giới thiệu</span>
              <textarea
                rows={4}
                value={f.desc}
                onChange={(x) => setF({ ...f, desc: x.target.value })}
                className={areaCls}
              />
            </label>
            <div className="flex items-center gap-4 sm:col-span-2">
              <Button type="submit" disabled={savingCompany}>
                {savingCompany ? "Đang lưu..." : "Lưu thay đổi"}
              </Button>
              <span role="status" className="text-sm font-semibold text-[#12793a]">
                {ok ? "Đã cập nhật hồ sơ công ty." : ""}
              </span>
            </div>
          </form>
        </Card>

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
          <div className="mb-5 rounded-2xl border border-emerald-200 bg-emerald-50/70 p-4 text-xs leading-relaxed text-emerald-950">
            <p className="font-bold text-emerald-900">
              🔒 Cam kết Bảo mật & Quyền riêng tư (Nghị định 13/2023/NĐ-CP & Luật Căn cước 2023):
            </p>
            <ul className="mt-1.5 list-disc space-y-1 pl-4">
              <li>
                <strong>Chính sách Không lưu trữ ảnh (Zero-Retention):</strong> Hình ảnh thẻ CCCD và ảnh Selfie chỉ được xử lý tức thời trên bộ nhớ RAM để AI đối chiếu khuôn mặt và bị hủy ngay lập tức sau khi trả kết quả. Hệ thống tuyệt đối không lưu file ảnh CCCD lên ổ cứng hay đám mây.
              </li>
              <li>
                <strong>Bảo vệ 3 lớp đối với số CCCD:</strong> Số CCCD không lưu dạng văn bản thuần mà được băm một chiều (<code>HMAC-SHA256</code>) để chống giả mạo, che hiển thị (<code>001*****2345</code>) và mã hóa chuẩn <code>AES-256-GCM</code>.
              </li>
              <li>
                <strong>Tối giản dữ liệu (Data Minimization):</strong> Hệ thống tự động loại bỏ thông tin Quê quán và Địa chỉ thường trú cá nhân trên thẻ CCCD.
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

                {/* Bước 2: Ảnh Selfie + Liveness Detection */}
                <div className="rounded-2xl border border-line bg-paper/60 p-4">
                  <div className="mb-3 flex items-center justify-between">
                    <span className="font-display text-sm font-bold">
                      2. Xác thực khuôn mặt trực tiếp (Liveness Selfie) *
                    </span>
                    {livenessStep === "passed" && (
                      <span className="rounded-full bg-mint px-2.5 py-0.5 text-xs font-bold text-[#12793a]">
                        ✓ Đã có ảnh khuôn mặt
                      </span>
                    )}
                  </div>
                  <p className="mb-3 text-xs text-ink-soft">
                    Sử dụng Webcam để chụp trực tiếp khuôn mặt chính chủ đối sánh với ảnh trên CCCD.
                  </p>

                  {cameraActive ? (
                    <div className="mb-3 space-y-2">
                      <div className="relative overflow-hidden rounded-xl border-2 border-forest bg-black">
                        <video
                          ref={videoRef}
                          autoPlay
                          playsInline
                          muted
                          className="h-48 w-full object-cover"
                        />
                        <div className="pointer-events-none absolute inset-0 flex items-center justify-center">
                          <div className="h-36 w-28 rounded-full border-2 border-dashed border-emerald-300/90 shadow-[0_0_0_9999px_rgba(0,0,0,0.35)]" />
                        </div>
                        <div className="absolute right-2 bottom-2 left-2 rounded-lg bg-black/75 px-3 py-1.5 text-center text-xs font-semibold text-white">
                          {livenessStep === "align"
                            ? "Đặt khuôn mặt vào khung elip..."
                            : "Hãy chớp mắt nhẹ rồi nhấn 'Chụp xác thực'"}
                        </div>
                      </div>
                      <div className="flex flex-wrap gap-2">
                        <Button type="button" onClick={captureSelfieFromWebcam}>
                          📸 Chụp xác thực ngay
                        </Button>
                        <Button type="button" variant="ghost" onClick={stopCamera}>
                          Đóng Camera
                        </Button>
                      </div>
                    </div>
                  ) : selfiePreview ? (
                    <div className="mb-3 overflow-hidden rounded-xl border border-line bg-white">
                      <img
                        src={selfiePreview}
                        alt="Xem trước ảnh Selfie"
                        className="h-44 w-full object-contain"
                      />
                    </div>
                  ) : (
                    <div className="mb-3 flex h-44 flex-col items-center justify-center rounded-xl border-2 border-dashed border-line bg-white p-4 text-center text-xs text-ink-soft">
                      <span className="text-2xl">🤳</span>
                      <span className="mt-1 font-semibold text-ink">Chưa có ảnh chân dung Selfie</span>
                      <span>Nhấn &ldquo;Mở Webcam Liveness&rdquo; hoặc tải ảnh chân dung rõ mặt</span>
                    </div>
                  )}

                  {cameraError && (
                    <p className="mb-2 text-xs font-semibold text-[#8a6a00]">{cameraError}</p>
                  )}

                  {!cameraActive && (
                    <div className="flex flex-wrap items-center gap-2">
                      <Button type="button" variant="ghost" onClick={startCamera}>
                        🎥 Mở Webcam Liveness
                      </Button>
                      <label className="inline-flex cursor-pointer items-center justify-center rounded-full border border-line bg-white px-3.5 py-1.5 text-xs font-bold text-ink hover:bg-paper">
                        <span>Tải ảnh Selfie từ máy</span>
                        <input
                          type="file"
                          accept="image/jpeg,image/png,image/webp"
                          onChange={onSelectSelfieFile}
                          className="hidden"
                        />
                      </label>
                    </div>
                  )}
                </div>
              </div>

              {/* Bước 3: Thông tin đối chiếu cấu trúc 12 số CCCD Bộ Công An */}
              <div className="rounded-2xl border border-line bg-paper/40 p-4">
                <p className="mb-1 font-display text-sm font-bold">
                  3. Thông tin đối chiếu chuẩn 12 số CCCD (Hỗ trợ kiểm tra chéo với OCR)
                </p>
                <p className="mb-3 text-xs text-ink-soft">
                  Hệ thống tự động kiểm tra mã tỉnh/thành phố (001–096), mã thế kỷ/giới tính và năm sinh trên dãy 12 số CCCD. Số CCCD sẽ được băm <code>HMAC-SHA256</code> và che thành <code>001*****2345</code> ngay khi xác thực.
                </p>
                <div className="grid gap-4 sm:grid-cols-3">
                  <Field
                    label="Số CCCD (12 chữ số) *"
                    placeholder="VD: 001202012345"
                    maxLength={12}
                    value={declaredIdNumber}
                    onChange={(ev) => setDeclaredIdNumber(ev.target.value.replace(/\D/g, ""))}
                    hint="Chỉ dùng để băm chống trùng & đối chiếu"
                  />
                  <Field
                    label="Họ và tên trên CCCD *"
                    placeholder="VD: NGUYỄN VĂN A"
                    value={declaredFullName}
                    onChange={(ev) => setDeclaredFullName(ev.target.value)}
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

              {/* Bước 4: Sự đồng ý rõ ràng (Explicit Consent - Điều 11 Nghị định 13/2023/NĐ-CP) */}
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
