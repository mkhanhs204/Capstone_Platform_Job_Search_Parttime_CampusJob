import { useEffect, useState } from "react"
import { packagesApi, type PublicPackageDto } from "../api/packages"
import { getErrorMessage } from "../api/client"
import { useStore } from "../store"
import { linkBtn } from "../components/ui"

const vnd = (n: number) => `${n.toLocaleString("vi-VN")}đ`

const FEATURES = [
  {
    badge: "Đúng người, đúng giờ",
    title: "Khớp lịch rảnh & khoảng cách",
    desc: "Hệ thống ưu tiên gợi ý sinh viên có lịch rảnh trùng ca làm việc và ở gần địa điểm tuyển dụng qua bản đồ TrackAsia.",
    tone: "bg-sky text-brand",
    icon: (
      <>
        <circle cx="12" cy="12" r="9" />
        <path d="M12 7v5l3 2" />
      </>
    ),
  },
  {
    badge: "Tiếp cận nhanh",
    title: "Tin Tuyển gấp & Đẩy nổi bật",
    desc: "Sử dụng lượt Tuyển gấp (URGENT) để tin đăng được gắn nhãn ưu tiên và xuất hiện ở vị trí nổi bật khi cần nhân sự ngay.",
    tone: "bg-butter text-[#8a6a00]",
    icon: (
      <path d="M13 2 3 14h9l-1 8 10-12h-9l1-8z" />
    ),
  },
  {
    badge: "Quản lý tập trung",
    title: "Duyệt hồ sơ ứng viên dễ dàng",
    desc: "Theo dõi toàn bộ ứng viên theo từng tin đăng, xem hồ sơ kinh nghiệm, lịch rảnh và cập nhật trạng thái ứng tuyển trên một màn hình.",
    tone: "bg-mint text-[#12793a]",
    icon: (
      <>
        <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
        <circle cx="9" cy="7" r="4" />
        <path d="m16 11 2 2 4-4" />
      </>
    ),
  },
  {
    badge: "Kích hoạt tức thì",
    title: "Thanh toán VietQR qua PayOS",
    desc: "Quét mã QR thanh toán trực tuyến 24/7, hệ thống tự động cộng lượt đăng tin Thường và Tuyển gấp vào tài khoản ngay khi giao dịch hoàn tất.",
    tone: "bg-pink text-[#b4235a]",
    icon: (
      <>
        <rect x="3" y="5" width="18" height="14" rx="2" />
        <path d="M3 10h18" />
        <path d="M7 15h4" />
      </>
    ),
  },
]

const STEPS = [
  {
    step: "01",
    title: "Tạo tài khoản Nhà tuyển dụng",
    desc: "Đăng ký tài khoản trong 1 phút, cập nhật tên đơn vị, địa chỉ làm việc và thông tin liên hệ.",
  },
  {
    step: "02",
    title: "Chọn gói & thanh toán PayOS",
    desc: "Chọn gói lượt đăng tin phù hợp với nhu cầu tuyển dụng và thanh toán nhanh qua mã QR.",
  },
  {
    step: "03",
    title: "Đăng tin & đón hồ sơ sinh viên",
    desc: "Thiết lập ca làm việc, mức lương theo giờ/tháng và quản lý ứng viên ứng tuyển trực tiếp.",
  },
]

const FAQS = [
  {
    q: "Lượt đăng Thường và lượt Tuyển gấp khác nhau như thế nào?",
    a: "Lượt đăng Thường dùng cho các tin tuyển dụng tiêu chuẩn. Lượt Tuyển gấp (URGENT) giúp tin của bạn được gắn nhãn nổi bật và tăng điểm ưu tiên hiển thị để thu hút sinh viên ứng tuyển nhanh hơn.",
  },
  {
    q: "Sau khi thanh toán qua PayOS bao lâu thì nhận được lượt đăng tin?",
    a: "Ngay sau khi bạn hoàn tất chuyển khoản VietQR trên cổng PayOS, hệ thống sẽ đối soát tự động và cộng số lượt đăng tin tương ứng vào tài khoản Nhà tuyển dụng của bạn.",
  },
  {
    q: "Làm sao tin tuyển dụng tiếp cận đúng sinh viên ở gần?",
    a: "Khi tạo tin, bạn chỉ cần chọn địa chỉ làm việc (tích hợp TrackAsia) và khung giờ các ca làm việc. CampusJob sẽ tự động tính mức độ phù hợp theo khoảng cách và lịch rảnh của sinh viên.",
  },
  {
    q: "Tôi có thể quản lý nhiều tin tuyển dụng cùng lúc không?",
    a: "Có. Trang Quản lý tuyển dụng cho phép bạn tạo mới, chỉnh sửa, đóng/mở tin và theo dõi danh sách ứng viên theo từng công việc.",
  },
]

export default function ForRecruiters() {
  const { user } = useStore()
  const [packages, setPackages] = useState<PublicPackageDto[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")
  const [openFaq, setOpenFaq] = useState<number | null>(0)

  const loadPackages = async () => {
    setLoading(true)
    setError("")
    try {
      const data = await packagesApi.getActivePackages()
      setPackages(data)
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void loadPackages()
  }, [])

  const isRecruiter = user?.role === "recruiter"

  const scrollToService = () => {
    const el = document.getElementById("service")
    if (!el) return
    const top = el.getBoundingClientRect().top + window.scrollY - 76
    window.scrollTo({ top: Math.max(0, top), behavior: "smooth" })
  }

  const getPackageHref = () => {
    if (isRecruiter) return "#/r/packages"
    if (!user) return "#/register?as=recruiter"
    return "#/register?as=recruiter"
  }

  const getPackageCtaLabel = () => {
    if (isRecruiter) return "Mua gói trong quản lý"
    if (!user) return "Đăng ký để mua gói"
    return "Đăng ký tài khoản NTD"
  }

  const featuredIndex = (() => {
    if (packages.length === 0) return -1
    const urgentIdx = packages.findIndex((p) => (p.urgentPostLimit ?? 0) > 0)
    if (urgentIdx >= 0) return urgentIdx
    return packages.length >= 3 ? 1 : 0
  })()

  return (
    <main className="bg-snow">
      {/* 1. HERO SECTION */}
      <section className="relative overflow-hidden border-b border-rule/70 bg-gradient-to-br from-[#091a42] via-[#133170] to-[#1e4bb8] text-white">
        <div
          aria-hidden="true"
          className="pointer-events-none absolute -right-12 top-1/2 size-[520px] -translate-y-1/2 rounded-full bg-[#3b82f6]/30 blur-3xl"
        />
        <div
          aria-hidden="true"
          className="pointer-events-none absolute -bottom-24 left-1/4 size-80 rounded-full bg-sun/15 blur-3xl"
        />

        <div className="relative mx-auto grid max-w-6xl items-end gap-6 px-5 pt-10 pb-10 lg:grid-cols-[0.96fr_1.04fr] lg:pt-10 lg:pb-0">
          <div className="lg:pb-10">
            <span className="inline-flex items-center gap-2 rounded-full border border-white/20 bg-white/10 px-3.5 py-1 text-xs font-semibold tracking-wide text-sun backdrop-blur-sm">
              <span className="size-2 rounded-full bg-sun" />
              Dành cho Nhà tuyển dụng CampusJob
            </span>

            <h1 className="mt-4 font-display text-3xl font-bold leading-tight tracking-tight sm:text-4xl lg:text-[40px]">
              Tuyển sinh viên{" "}
              <span className="text-sun">part-time &amp; thực tập</span> nhanh chóng, đúng lịch rảnh
            </h1>

            <p className="mt-3.5 max-w-xl text-base leading-relaxed text-white/80 sm:text-[16px]">
              Kết nối trực tiếp với hàng nghìn sinh viên đang tìm việc làm thêm theo ca, gia sư,
              F&amp;B, bán lẻ và thực tập quanh khu vực trường đại học. Đăng tin dễ dàng, quản lý
              ứng viên tập trung và thanh toán PayOS tự động.
            </p>

            <div className="mt-6 flex flex-wrap items-center gap-3">
              {isRecruiter ? (
                <>
                  <a href="#/r" className={linkBtn("accent")}>
                    Vào Quản lý tuyển dụng
                  </a>
                  <a
                    href="#/r/new"
                    className="inline-flex items-center justify-center gap-2 rounded-full border-2 border-white/30 bg-white/10 px-6 py-3 text-sm font-semibold text-white transition-all hover:bg-white/20"
                  >
                    Đăng tin ngay
                  </a>
                </>
              ) : (
                <>
                  <a href="#/register?as=recruiter" className={linkBtn("accent")}>
                    Đăng ký Nhà tuyển dụng
                  </a>
                  <button
                    type="button"
                    onClick={scrollToService}
                    className="inline-flex cursor-pointer items-center justify-center gap-2 rounded-full border-2 border-white/30 bg-white/10 px-6 py-3 text-sm font-semibold text-white transition-all hover:bg-white/20"
                  >
                    Xem bảng giá dịch vụ
                  </button>
                </>
              )}
            </div>

            <div className="mt-6 flex flex-wrap gap-x-5 gap-y-2 text-xs font-medium text-white/75 sm:text-sm">
              <span className="inline-flex items-center gap-1.5">
                <span className="text-sun">✓</span> Khớp ca làm &amp; khoảng cách TrackAsia
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span className="text-sun">✓</span> Hỗ trợ tin Tuyển gấp (URGENT)
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span className="text-sun">✓</span> Kích hoạt gói tự động qua VietQR
              </span>
            </div>
          </div>

          {/* Hero Illustration + Floating Workspace Preview Card */}
          <div className="relative mx-auto w-full max-w-[680px] self-end">
            <img
              src="/images/recruiters/hero-recruiter.png"
              alt="Nhà tuyển dụng kết nối sinh viên trên CampusJob"
              className="pointer-events-none mx-auto w-full select-none object-contain drop-shadow-[0_18px_35px_rgba(6,18,48,0.45)] lg:w-[112%] lg:max-w-none lg:-translate-x-4"
            />

            <div className="relative z-10 mt-4 rounded-2xl border border-white/30 bg-white/15 p-1.5 shadow-2xl backdrop-blur-md lg:absolute lg:left-[42%] lg:top-[22%] lg:mt-0 lg:w-[285px]">
              <div className="rounded-xl bg-white/85 p-2.5 text-ink shadow-sm backdrop-blur-sm">
                <div className="flex items-center justify-between gap-2 border-b border-rule/80 pb-1.5">
                  <div>
                    <p className="text-[8.5px] font-semibold uppercase tracking-wide text-ink-soft">
                      Không gian Nhà tuyển dụng
                    </p>
                    <p className="mt-0.5 font-display text-xs font-bold text-navy">
                      Quản lý tin &amp; Lượt đăng
                    </p>
                  </div>
                  <span className="shrink-0 rounded-full bg-mint px-2 py-0.5 text-[9.5px] font-bold text-[#12793a]">
                    Hoạt động 24/7
                  </span>
                </div>

                <div className="mt-2 grid grid-cols-2 gap-1.5">
                  <div className="rounded-lg border border-rule bg-snow/90 p-2">
                    <p className="text-[9.5px] font-medium text-ink-soft">Lượt đăng Thường</p>
                    <p className="mt-0.5 font-display text-[13px] font-bold leading-tight text-navy">
                      Linh hoạt
                    </p>
                    <p className="mt-0.5 text-[8.5px] text-ink-soft">Theo từng gói dịch vụ</p>
                  </div>
                  <div className="rounded-lg border border-sun/60 bg-butter/45 p-2">
                    <p className="text-[9.5px] font-medium text-[#8a6a00]">Lượt Tuyển gấp</p>
                    <p className="mt-0.5 font-display text-[13px] font-bold leading-tight text-[#8a6a00]">
                      Ưu tiên
                    </p>
                    <p className="mt-0.5 text-[8.5px] text-[#8a6a00]/80">Gắn nhãn URGENT nổi bật</p>
                  </div>
                </div>

                <div className="mt-2 space-y-1 rounded-lg border border-rule bg-snow/90 px-2.5 py-1.5 text-[9.5px]">
                  <div className="flex items-center justify-between gap-2">
                    <span className="font-semibold text-navy">Gợi ý ứng viên theo ca</span>
                    <span className="shrink-0 rounded-full bg-sky px-2 py-0.5 text-[8.5px] font-semibold text-brand">
                      Tự động
                    </span>
                  </div>
                  <div className="flex items-center justify-between gap-2 text-ink-soft">
                    <span>Thanh toán VietQR (PayOS)</span>
                    <span className="shrink-0 font-semibold text-[#12793a]">Cộng lượt tức thì</span>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* 2. KEY FEATURES */}
      <section className="mx-auto max-w-6xl px-5 py-16">
        <div className="mx-auto max-w-2xl text-center">
          <p className="text-xs font-bold uppercase tracking-widest text-brand">
            Tại sao chọn CampusJob?
          </p>
          <h2 className="mt-2 font-display text-2xl font-bold text-navy sm:text-3xl">
            Công cụ tuyển dụng thiết kế riêng cho mô hình việc làm sinh viên
          </h2>
          <p className="mt-3 text-sm leading-relaxed text-ink-soft sm:text-base">
            Không rườm rà, tập trung vào tốc độ tìm đúng ứng viên rảnh ca và ở gần địa điểm của bạn.
          </p>
        </div>

        <div className="mx-auto mt-5 max-w-2xl">
          <img
            src="/images/recruiters/why-campusjob.png"
            alt="Sinh viên và nhà tuyển dụng kết nối trên CampusJob"
            className="mx-auto w-full object-contain"
          />
        </div>

        <div className="relative z-10 -mt-2 grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
          {FEATURES.map((f) => (
            <div
              key={f.title}
              className="flex flex-col rounded-2xl border border-rule bg-white p-6 shadow-xs transition-all hover:-translate-y-0.5 hover:border-brand/40 hover:shadow-md"
            >
              <div className="flex items-center justify-between gap-2">
                <span className={`grid size-11 place-items-center rounded-xl ${f.tone}`}>
                  <svg
                    viewBox="0 0 24 24"
                    className="size-5"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="2"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    aria-hidden="true"
                  >
                    {f.icon}
                  </svg>
                </span>
                <span className="rounded-full bg-snow px-2.5 py-1 text-[11px] font-semibold text-ink-soft">
                  {f.badge}
                </span>
              </div>
              <h3 className="mt-4 font-display text-lg font-bold text-navy">{f.title}</h3>
              <p className="mt-2 text-sm leading-relaxed text-ink-soft">{f.desc}</p>
            </div>
          ))}
        </div>
      </section>

      {/* 3. SERVICE PACKAGES (#service) */}
      <section id="service" className="scroll-mt-20 border-y border-rule/70 bg-white py-16">
        <div className="mx-auto max-w-6xl px-5">
          <div className="grid items-center gap-8 lg:grid-cols-[1.05fr_0.95fr]">
            <div>
              <p className="text-xs font-bold uppercase tracking-widest text-brand">
                Dịch vụ đăng tin (#service)
              </p>
              <h2 className="mt-2 font-display text-2xl font-bold text-navy sm:text-3xl">
                Bảng giá gói đăng tin tuyển dụng
              </h2>
              <p className="mt-3 max-w-xl text-sm leading-relaxed text-ink-soft sm:text-base">
                Minh bạch, không chi phí ẩn. Thanh toán qua mã VietQR PayOS và nhận lượt đăng tin
                ngay lập tức.
              </p>

              {!loading && error && (
                <div className="mt-7 max-w-lg rounded-2xl border border-danger/30 bg-pink/30 p-6 text-center">
                  <p className="text-sm font-medium text-danger">{error}</p>
                  <button
                    type="button"
                    onClick={() => void loadPackages()}
                    className="mt-4 inline-flex cursor-pointer items-center justify-center rounded-full bg-navy px-5 py-2 text-xs font-semibold text-white hover:bg-brand"
                  >
                    Tải lại bảng giá
                  </button>
                </div>
              )}

              {!loading && !error && packages.length === 0 && (
                <div className="mt-7 max-w-lg rounded-2xl border border-rule bg-snow p-7 text-center">
                  <p className="font-display text-lg font-bold text-navy">
                    Hiện chưa có gói dịch vụ nào đang mở bán
                  </p>
                  <p className="mt-2 text-sm text-ink-soft">
                    Bạn vẫn có thể đăng ký tài khoản Nhà tuyển dụng trước để sẵn sàng đăng tin khi
                    các gói được cập nhật.
                  </p>
                  <a href="#/register?as=recruiter" className={`${linkBtn("primary")} mt-5`}>
                    Đăng ký Nhà tuyển dụng
                  </a>
                </div>
              )}
            </div>

            <div className="mx-auto w-full max-w-lg lg:max-w-xl">
              <img
                src="/images/recruiters/service-pricing.png"
                alt="Các gói đăng tin và thanh toán VietQR PayOS"
                className="mx-auto w-full object-contain"
              />
            </div>
          </div>

          {loading ? (
            <div className="mt-10 grid gap-6 md:grid-cols-3">
              {[0, 1, 2].map((i) => (
                <div
                  key={i}
                  className="h-72 animate-pulse rounded-3xl border border-rule bg-snow p-6"
                />
              ))}
            </div>
          ) : !error && packages.length > 0 ? (
            <div className="mt-10 grid gap-6 md:grid-cols-2 lg:grid-cols-3">
              {packages.map((pkg, idx) => {
                const isFeatured = idx === featuredIndex
                const normalCount = pkg.normalPostLimit ?? 0
                const urgentCount = pkg.urgentPostLimit ?? 0
                return (
                  <div
                    key={pkg.id}
                    className={`relative flex flex-col rounded-3xl border p-7 transition-all ${
                      isFeatured
                        ? "border-brand bg-gradient-to-b from-sky/50 to-white shadow-lg ring-2 ring-brand/15"
                        : "border-rule bg-snow/60 hover:border-brand/40 hover:bg-white hover:shadow-md"
                    }`}
                  >
                    {isFeatured && (
                      <span className="absolute -top-3 right-6 rounded-full bg-sun px-3.5 py-1 text-xs font-bold text-navy shadow-xs">
                        Được chọn nhiều
                      </span>
                    )}

                    <h3 className="font-display text-xl font-bold text-navy">{pkg.name}</h3>
                    <p className="mt-2 min-h-[40px] text-sm leading-relaxed text-ink-soft">
                      {pkg.description?.trim() ||
                        "Gói lượt đăng tin tuyển dụng dành cho Nhà tuyển dụng trên CampusJob."}
                    </p>

                    <div className="mt-5 border-y border-rule/80 py-4">
                      <span className="font-display text-3xl font-bold text-brand">
                        {vnd(pkg.price)}
                      </span>
                      <span className="ml-1.5 text-xs font-medium text-ink-soft">/ gói</span>
                    </div>

                    <ul className="mt-5 flex-1 space-y-3 text-sm text-ink">
                      <li className="flex items-center gap-2.5">
                        <span className="grid size-5 shrink-0 place-items-center rounded-full bg-mint text-xs font-bold text-[#12793a]">
                          ✓
                        </span>
                        <span>
                          <strong className="text-navy">{normalCount}</strong> lượt đăng tin Thường
                        </span>
                      </li>
                      <li className="flex items-center gap-2.5">
                        <span
                          className={`grid size-5 shrink-0 place-items-center rounded-full text-xs font-bold ${
                            urgentCount > 0
                              ? "bg-butter text-[#8a6a00]"
                              : "bg-mist text-ink-soft"
                          }`}
                        >
                          {urgentCount > 0 ? "★" : "–"}
                        </span>
                        <span className={urgentCount > 0 ? "" : "text-ink-soft"}>
                          <strong className={urgentCount > 0 ? "text-navy" : ""}>
                            {urgentCount}
                          </strong>{" "}
                          lượt đăng tin Tuyển gấp (URGENT)
                        </span>
                      </li>
                      <li className="flex items-center gap-2.5">
                        <span className="grid size-5 shrink-0 place-items-center rounded-full bg-sky text-xs font-bold text-brand">
                          ✓
                        </span>
                        <span>Thanh toán PayOS VietQR, cộng lượt tự động</span>
                      </li>
                    </ul>

                    <a
                      href={getPackageHref()}
                      className={`${linkBtn(isFeatured ? "primary" : "ghost")} mt-7 w-full`}
                    >
                      {getPackageCtaLabel()}
                    </a>
                  </div>
                )
              })}
            </div>
          ) : null}
        </div>
      </section>

      {/* 4. 3-STEP FLOW & FAQ */}
      <section className="mx-auto max-w-6xl px-5 py-16">
        <div className="grid gap-12 lg:grid-cols-[0.95fr_1.05fr] lg:gap-0">
          {/* 3 steps */}
          <div className="lg:border-r lg:border-rule/80 lg:pr-10">
            <div className="flex items-center justify-between gap-3 lg:min-h-[116px]">
              <div>
                <p className="text-xs font-bold uppercase tracking-widest text-brand">
                  Bắt đầu nhanh chóng
                </p>
                <h2 className="mt-2 font-display text-2xl font-bold text-navy sm:text-3xl">
                  3 bước tuyển dụng trên CampusJob
                </h2>
              </div>
              <img
                src="/images/recruiters/steps-flow.png"
                alt="3 bước tuyển dụng trên CampusJob"
                className="hidden w-52 shrink-0 object-contain sm:block"
              />
            </div>
            <div className="mt-6 space-y-4">
              {STEPS.map((item) => (
                <div
                  key={item.step}
                  className="flex gap-4 rounded-2xl border border-rule bg-white p-5 shadow-xs"
                >
                  <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-navy font-display text-sm font-bold text-sun">
                    {item.step}
                  </span>
                  <div>
                    <h3 className="font-display text-base font-bold text-navy">{item.title}</h3>
                    <p className="mt-1 text-sm leading-relaxed text-ink-soft">{item.desc}</p>
                  </div>
                </div>
              ))}
            </div>
          </div>

          {/* FAQ */}
          <div className="lg:pl-10">
            <div className="flex items-center justify-between gap-3 lg:min-h-[116px]">
              <div>
                <p className="text-xs font-bold uppercase tracking-widest text-brand">
                  Giải đáp thắc mắc
                </p>
                <h2 className="mt-2 font-display text-2xl font-bold text-navy sm:text-3xl">
                  Câu hỏi thường gặp
                </h2>
              </div>
              <img
                src="/images/recruiters/faq-support.png"
                alt="Hỗ trợ và giải đáp thắc mắc Nhà tuyển dụng"
                className="hidden w-44 shrink-0 object-contain sm:block"
              />
            </div>
            <div className="mt-6 space-y-3">
              {FAQS.map((item, idx) => {
                const isOpen = openFaq === idx
                return (
                  <div
                    key={item.q}
                    className="overflow-hidden rounded-2xl border border-rule bg-white"
                  >
                    <button
                      type="button"
                      onClick={() => setOpenFaq(isOpen ? null : idx)}
                      aria-expanded={isOpen}
                      className="flex w-full cursor-pointer items-center justify-between gap-4 px-5 py-4 text-left font-display text-sm font-bold text-navy hover:bg-snow/70 sm:text-base"
                    >
                      <span>{item.q}</span>
                      <span className="shrink-0 text-lg font-bold text-brand">
                        {isOpen ? "−" : "+"}
                      </span>
                    </button>
                    {isOpen && (
                      <div className="border-t border-rule/70 px-5 py-3.5 text-sm leading-relaxed text-ink-soft">
                        {item.a}
                      </div>
                    )}
                  </div>
                )
              })}
            </div>
          </div>
        </div>
      </section>

      {/* 5. BOTTOM CTA */}
      <section className="mx-auto max-w-6xl px-5 pb-16">
        <div className="flex flex-col items-start justify-between gap-6 rounded-3xl bg-navy px-7 py-10 text-white sm:flex-row sm:items-center sm:px-10">
          <div>
            <h2 className="font-display text-2xl font-bold sm:text-3xl">
              Sẵn sàng tìm ứng viên sinh viên phù hợp?
            </h2>
            <p className="mt-2 max-w-xl text-sm text-white/80 sm:text-base">
              Tạo tài khoản Nhà tuyển dụng miễn phí ngay hôm nay để đăng tin và quản lý hồ sơ ứng
              viên hiệu quả.
            </p>
          </div>
          <div className="flex flex-wrap gap-3">
            {isRecruiter ? (
              <a href="#/r/packages" className={linkBtn("accent")}>
                Xem gói &amp; Mua lượt
              </a>
            ) : (
              <>
                <a href="#/register?as=recruiter" className={linkBtn("accent")}>
                  Đăng ký ngay
                </a>
                <a
                  href="#/login"
                  className="inline-flex items-center justify-center rounded-full border-2 border-white/25 px-6 py-3 text-sm font-semibold text-white transition-colors hover:bg-white/10"
                >
                  Đăng nhập
                </a>
              </>
            )}
          </div>
        </div>
      </section>
    </main>
  )
}
