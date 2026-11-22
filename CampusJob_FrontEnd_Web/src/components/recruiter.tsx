import { useEffect, useState, type ReactNode } from "react"
import { Button } from "./ui"
import ConsoleSearchBox, {
  buildConsolePortalItems,
  type ConsoleSearchItem,
} from "./ConsoleSearchBox"
import { initials } from "./seeker"
import { NotificationDropdown } from "./NotificationDropdown"
import {
  ractions,
  actions,
  type CandStatus,
  type Mod,
  useStore,
} from "../store"

export const recruiterNav = [
  { key: "dash", label: "Tổng quan", href: "#/r" },
  { key: "jobs", label: "Tin tuyển dụng", href: "#/r/jobs" },
  { key: "candidates", label: "Ứng viên", href: "#/r/candidates" },
  { key: "packages", label: "Gói đăng tin", href: "#/r/packages" },
  { key: "company", label: "Hồ sơ nhà tuyển dụng", href: "#/r/company" },
  { key: "notifications", label: "Thông báo", href: "#/notifications" },
  { key: "account", label: "Tài khoản", href: "#/r/account" },
]

export const candLabel: Record<CandStatus, [string, string]> = {
  PENDING: ["Chờ duyệt", "bg-sky text-brand"],
  OFFERED: ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"],
  ACCEPTED: ["Đã nhận việc", "bg-mint text-[#12793a]"],
  REJECTED: ["Đã từ chối", "bg-pink text-[#b4235a]"],
  COMPLETED: ["Hoàn thành", "bg-lilac text-[#5b34c9]"],
  NO_SHOW: ["Vắng mặt", "bg-mist text-ink-soft"],
}

export const modLabel: Record<Mod, [string, string]> = {
  PENDING: ["Đang kiểm duyệt", "bg-butter text-[#8a6a00]"],
  APPROVED: ["Đã duyệt", "bg-mint text-[#12793a]"],
  CHANGES_REQUESTED: ["Cần chỉnh sửa", "bg-peach text-[#a24b00]"],
  REJECTED: ["Bị từ chối", "bg-pink text-[#b4235a]"],
}

export const Pill = ({ t }: { t?: [string, string] | string | null }) => {
  if (!t) return null
  if (typeof t === "string") {
    const lower = t.toLowerCase()
    const color =
      lower.includes("chờ") || lower.includes("đang xử lý")
        ? "bg-sky text-brand"
        : lower.includes("từ chối") || lower.includes("hết hạn") || lower.includes("đóng")
        ? "bg-pink text-[#b4235a]"
        : lower.includes("duyệt") || lower.includes("hoàn thành")
        ? "bg-mint text-[#12793a]"
        : "bg-butter text-[#8a6a00]"
    return (
      <span className={`whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${color}`}>
        {t}
      </span>
    )
  }
  return (
    <span className={`whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${t[1] || "bg-sky text-brand"}`}>
      {t[0] || ""}
    </span>
  )
}

const navIcons: Record<string, ReactNode> = {
  dash: <><rect x="4" y="4" width="6" height="6" rx="1" /><rect x="14" y="4" width="6" height="6" rx="1" /><rect x="4" y="14" width="6" height="6" rx="1" /><rect x="14" y="14" width="6" height="6" rx="1" /></>,
  jobs: <><rect x="2" y="7" width="20" height="14" rx="2" /><path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" /></>,
  candidates: <><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M22 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" /></>,
  packages: <><path d="m16.5 9.4-9-5.19M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z" /><polyline points="3.27 6.96 12 12.01 20.73 6.96" /><line x1="12" y1="22.08" x2="12" y2="12" /></>,
  company: <><path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2" /><circle cx="12" cy="7" r="4" /></>,
  notifications: <><path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" /><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" /></>,
  account: <><circle cx="8" cy="15" r="4" /><path d="m11 12 8-8M16 7l2 2M14 9l2 2" /></>,
}

const eyebrow: Record<string, string> = {
  dash: "Không gian tuyển dụng",
  jobs: "Quản lý tuyển dụng",
  new: "Đăng tin tuyển dụng",
  candidates: "Hồ sơ ứng viên",
  packages: "Dịch vụ đăng tin",
  company: "Thông tin nhà tuyển dụng",
  notifications: "Cập nhật mới",
  account: "Tài khoản cá nhân",
}

const recruiterSearchMeta: Record<string, { description: string; keywords: string[] }> = {
  dash: {
    description: "Không gian tuyển dụng & hạn mức gói tin",
    keywords: ["dashboard", "tong quan", "so du"],
  },
  jobs: {
    description: "Quản lý, chỉnh sửa & đăng tin tuyển dụng",
    keywords: ["dang tin", "viec lam", "jobs", "tin tuyen dung"],
  },
  candidates: {
    description: "Xem hồ sơ ứng viên & gửi lời mời",
    keywords: ["ho so", "ung tuyen", "cv", "ung vien", "candidate"],
  },
  packages: {
    description: "Mua gói đăng tin & theo dõi số lượt",
    keywords: ["mua goi", "han muc", "thanh toan", "package"],
  },
  company: {
    description: "Thông tin doanh nghiệp & xác minh tài khoản",
    keywords: ["cong ty", "doanh nghiep", "xac minh", "company"],
  },
  notifications: {
    description: "Cập nhật ứng tuyển & trạng thái duyệt tin",
    keywords: ["notification", "chuong", "thong bao"],
  },
  account: {
    description: "Cài đặt cá nhân & mật khẩu",
    keywords: ["mat khau", "ho so", "account", "tai khoan"],
  },
}

const NavSvg = ({ k, c = "size-[18px]" }: { k: string; c?: string }) => (
  <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {navIcons[k] ?? <circle cx="12" cy="12" r="8" />}
  </svg>
)

const recruiterSearchItems: ConsoleSearchItem[] = [
  ...recruiterNav.map((n) => ({
    key: n.key,
    label: n.label,
    href: n.href,
    description: recruiterSearchMeta[n.key]?.description ?? eyebrow[n.key],
    keywords: recruiterSearchMeta[n.key]?.keywords,
    group: "console" as const,
    icon: <NavSvg k={n.key} c="size-[17px]" />,
  })),
  ...buildConsolePortalItems({ community: "#/community" }),
]

export function RecruiterShell({
  active,
  title,
  titleClassName,
  intro,
  breadcrumbs,
  children,
  action,
  compact = false,
}: {
  active: string
  title: string
  titleClassName?: string
  intro?: string
  breadcrumbs?: { label: string; href?: string }[]
  children: ReactNode
  action?: ReactNode
  compact?: boolean
}) {
  const { user, recruiter, unreadNotificationCount } = useStore()
  const unread = unreadNotificationCount

  useEffect(() => {
    if (user) {
      ractions.fetchQuota().catch(() => {})
    }
  }, [user?.id])

  if (!user) return null

  const current = recruiterNav.find((n) => n.key === active)
  const fallbackLabel =
    current?.key === "account"
      ? "Tài khoản"
      : active === "new"
      ? title.startsWith("Chỉnh sửa")
        ? title
        : "Đăng tin tuyển dụng"
      : current?.label ?? title

  const resolvedBreadcrumbs: { label: string; href?: string }[] =
    breadcrumbs && breadcrumbs.length > 0
      ? breadcrumbs
      : active === "new" && title.startsWith("Chỉnh sửa")
      ? [{ label: "Tin tuyển dụng", href: "#/r/jobs" }, { label: title }]
      : current && title && title !== current.label && active !== "dash"
      ? [{ label: current.label, href: current.href }, { label: title }]
      : [{ label: fallbackLabel }]

  const logout = () => {
    void actions.logout("/#/home")
  }

  const companyName = recruiter.company.name || user.name

  return (
    <div className="flex min-h-screen bg-snow">
      {/* Sidebar */}
      <aside className="sticky top-0 hidden h-screen w-64 shrink-0 flex-col border-r border-rule bg-white lg:flex">
        <a href="/#/home" className="flex items-center gap-3 px-6 py-5">
          <img
            src="/images/campusjob-logo.png"
            alt=""
            aria-hidden="true"
            className="size-10 shrink-0 object-contain"
          />
          <span>
            <b className="block font-display text-lg leading-tight text-navy">
              Campus<span className="text-brand">Job</span>
            </b>
            <small className="text-[10px] font-semibold uppercase tracking-wider text-ink-soft">
              Không gian NTD
            </small>
          </span>
        </a>

        <p className="px-6 pb-2 pt-3 text-[11px] font-bold uppercase tracking-wider text-ink-soft">
          Nhà tuyển dụng
        </p>

        <nav className="flex-1 space-y-1 overflow-y-auto px-3" aria-label="Chức năng nhà tuyển dụng">
          {recruiterNav
            .filter((n) => n.key !== "account")
            .map((n) => {
              const on = active === n.key || (active === "new" && n.key === "jobs")
              return (
                <a
                  key={n.key}
                  href={n.href}
                  aria-current={on ? "page" : undefined}
                  className={`relative flex items-center gap-3 rounded-2xl px-4 py-2.5 text-sm font-medium transition-colors ${
                    on
                      ? "bg-brand text-white shadow-[0_8px_20px_-10px_rgba(29,78,216,.8)]"
                      : "text-ink-soft hover:bg-mist hover:text-navy"
                  }`}
                >
                  <NavSvg k={n.key} />
                  <span>{n.label}</span>
                  {n.key === "notifications" && unread > 0 && (
                    <span className={`ml-auto rounded-full px-2 py-0.5 text-[11px] font-bold ${on ? "bg-sun text-navy" : "bg-brand text-white"}`}>
                      {unread}
                    </span>
                  )}
                  {on && n.key !== "notifications" && <span className="absolute right-3 h-4 w-1 rounded-full bg-sun" />}
                </a>
              )
            })}
        </nav>

        {/* Quota Mini Widget in Sidebar */}
        <div className="mx-3 mb-2 rounded-[20px] bg-sky/40 p-3.5 text-xs text-navy">
          <div className="flex items-center justify-between font-semibold">
            <span>Số dư tin đăng</span>
            <a href="#/r/packages" className="font-bold text-brand hover:underline">
              + Mua thêm
            </a>
          </div>
          <div className="mt-2 flex items-center justify-between text-ink-soft">
            <span>Tin thường:</span>
            <b className="text-navy">{recruiter.quota.normal} lượt</b>
          </div>
          <div className="mt-1 flex items-center justify-between text-ink-soft">
            <span>Tin gấp:</span>
            <b className="text-[#a24b00]">{recruiter.quota.urgent} lượt</b>
          </div>
        </div>

        {/* User Card */}
        <div className="relative overflow-hidden m-3 rounded-[22px] bg-snow p-4 ring-1 ring-rule">
          <svg
            viewBox="0 0 180 90"
            className="pointer-events-none absolute -right-4 -top-2 h-24 w-40 opacity-[0.09] text-brand"
            fill="none"
            aria-hidden="true"
          >
            <path d="M10 70c30-28 65-28 95 0s60 28 85 0" stroke="currentColor" strokeWidth="6" strokeLinecap="round" />
            <path d="M25 46c28-24 58-24 85 0s52 24 75 0" stroke="currentColor" strokeWidth="4" strokeLinecap="round" />
            <circle cx="148" cy="22" r="8" fill="#F59E0B" />
            <circle cx="122" cy="18" r="4" fill="currentColor" />
          </svg>
          <div className="relative flex items-center gap-3">
            {user?.avatarUrl ? (
              <img src={user.avatarUrl} alt={companyName} className="size-10 shrink-0 rounded-full object-cover shadow-xs" />
            ) : (
              <span className="grid size-10 shrink-0 place-items-center rounded-full bg-navy font-display text-sm font-bold text-sun">
                {initials(companyName)}
              </span>
            )}
            <div className="min-w-0">
              <b className="block truncate text-sm text-navy">{companyName}</b>
              <small className="flex items-center gap-1 text-xs text-ink-soft">
                {recruiter.company.verified ? (
                  <span className="font-medium text-[#12793a]">
                    ✓ {recruiter.company.verifiedBadgeLabel || "Đã xác minh"}
                  </span>
                ) : recruiter.company.verificationStatus === "PENDING_REVIEW" ? (
                  <span className="font-medium text-[#8a6a00]">Đang chờ duyệt xác minh</span>
                ) : (
                  <span>Chưa xác minh</span>
                )}
              </small>
            </div>
          </div>
          <div className="mt-3 space-y-0.5 border-t border-rule pt-3 text-sm">
            <a
              href="#/r/account"
              aria-current={active === "account" ? "page" : undefined}
              className={`flex items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium hover:bg-white ${
                active === "account" ? "text-brand" : "text-ink-soft hover:text-navy"
              }`}
            >
              <NavSvg k="account" c="size-4" />
              Tài khoản
            </a>
            <button
              onClick={logout}
              className="flex w-full items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium text-ink-soft hover:bg-white hover:text-danger"
            >
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" />
              </svg>
              Đăng xuất
            </button>
          </div>
        </div>
      </aside>

      {/* Main Content Area */}
      <div className="flex min-w-0 flex-1 flex-col overflow-x-clip">
        {/* Top Navbar */}
        <header className="sticky top-0 z-30 border-b border-rule bg-white/90 backdrop-blur">
          <div className="flex h-16 items-center justify-between gap-2 sm:gap-4 px-4 sm:px-5 lg:px-8">
            <nav aria-label="Breadcrumb" className="flex min-w-0 flex-1 items-center truncate text-sm text-ink-soft">
              <a
                href="#/r"
                className={`shrink-0 hover:text-brand ${resolvedBreadcrumbs.length > 0 ? "hidden sm:inline" : ""}`}
              >
                Tổng quan
              </a>
              {resolvedBreadcrumbs.map((crumb, idx) => {
                const isLast = idx === resolvedBreadcrumbs.length - 1
                return (
                  <span
                    key={`${crumb.label}-${idx}`}
                    className={`min-w-0 items-center ${isLast ? "flex" : "hidden sm:flex"}`}
                  >
                    <span className={`mx-2 shrink-0 ${idx === 0 ? "hidden sm:inline" : ""}`}>/</span>
                    {crumb.href && !isLast ? (
                      <a href={crumb.href} className="truncate hover:text-brand">
                        {crumb.label}
                      </a>
                    ) : (
                      <b className="truncate font-semibold text-navy">{crumb.label}</b>
                    )}
                  </span>
                )
              })}
            </nav>

            <div className="flex shrink-0 items-center gap-2 sm:gap-2.5">
              {/* Cụm chuyển nhanh sang Cổng thông tin chung của dự án */}
              <div className="hidden shrink-0 items-center gap-1 rounded-full border border-rule bg-snow p-1 text-xs font-semibold text-ink-soft xl:flex">
                <a
                  href="#/home"
                  className="shrink-0 whitespace-nowrap rounded-full px-3 py-1.5 transition-colors hover:bg-white hover:text-brand"
                  title="Xem Trang chủ giới thiệu dự án"
                >
                  🌐 Trang chủ
                </a>
                <a
                  href="#/jobs"
                  className="shrink-0 whitespace-nowrap rounded-full px-3 py-1.5 transition-colors hover:bg-white hover:text-brand"
                  title="Xem danh sách việc làm công khai"
                >
                  🔍 Tìm việc
                </a>
                <a
                  href="#/community"
                  className="shrink-0 whitespace-nowrap rounded-full px-3 py-1.5 transition-colors hover:bg-white hover:text-brand"
                  title="Truy cập trang Cộng đồng"
                >
                  💬 Cộng đồng
                </a>
              </div>

              <ConsoleSearchBox
                items={recruiterSearchItems}
                activeKey={active}
                ariaLabel="Tìm kiếm nhanh"
                placeholder="Tìm chức năng..."
              />

              {/* Chỉ hiện Số dư trên màn hình nhỏ (< lg) khi Sidebar trái đang ẩn */}
              <NotificationDropdown notificationsUrl="#/notifications" />

              <a
                href="#/r/packages"
                className="flex shrink-0 items-center gap-1 sm:gap-1.5 whitespace-nowrap rounded-full bg-snow px-2.5 sm:px-3.5 py-1.5 text-xs font-semibold text-navy hover:bg-mist lg:hidden"
                title={`Số dư tin đăng: ${recruiter.quota.normal} tin thường, ${recruiter.quota.urgent} tin gấp`}
              >
                <span className="hidden sm:inline">Số dư:</span>
                <b className="text-brand">{recruiter.quota.normal} thường</b>
                <span>·</span>
                <b className="text-[#a24b00]">
                  {recruiter.quota.urgent} <span className="hidden sm:inline">tin </span>gấp
                </b>
              </a>

              <button
                onClick={logout}
                aria-label="Đăng xuất"
                className="grid size-9 sm:size-10 place-items-center rounded-full border-2 border-rule text-ink-soft hover:border-danger hover:text-danger lg:hidden"
              >
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" />
                </svg>
              </button>
            </div>
          </div>

          {/* Mobile / Tablet Navigation with right-edge scroll hint */}
          <div className="relative lg:hidden">
            <nav className="flex gap-1.5 overflow-x-auto px-4 pr-10 pb-3 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden" aria-label="Chức năng nhà tuyển dụng">
              {recruiterNav.map((n) => (
                <a
                  key={n.key}
                  href={n.href}
                  aria-current={active === n.key ? "page" : undefined}
                  className={`flex shrink-0 items-center gap-2 whitespace-nowrap rounded-full px-4 py-2 text-sm font-medium ${
                    active === n.key ? "bg-brand text-white" : "bg-snow text-ink-soft"
                  }`}
                >
                  <NavSvg k={n.key} c="size-4" />
                  {n.label}
                </a>
              ))}
            </nav>
            <div
              aria-hidden="true"
              className="pointer-events-none absolute inset-y-0 right-0 bottom-3 w-12 bg-gradient-to-l from-white via-white/85 to-transparent"
            />
          </div>
        </header>

        {/* Content Canvas */}
        <main className={`min-w-0 flex-1 px-5 lg:px-8 ${compact ? "py-4" : "py-7"}`}>
          <div className="mx-auto max-w-[1280px]">
            <div className={`${compact ? "mb-3.5" : "mb-7"} flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between`}>
              <div className="min-w-0 flex-1">
                <p className="text-[11px] font-bold uppercase tracking-[0.14em] text-brand">
                  {eyebrow[active] ?? "Nhà tuyển dụng"}
                </p>
                <h1
                  className={`mt-1 font-display font-extrabold tracking-tight ${
                    titleClassName || "text-navy"
                  } ${compact ? "text-2xl sm:text-3xl" : "text-3xl sm:text-4xl"}`}
                >
                  {title}
                </h1>
                {intro && (
                  <p className={`text-ink-soft ${compact ? "mt-1 text-xs" : "mt-2 max-w-2xl"}`}>
                    {intro}
                  </p>
                )}
              </div>
              {action && <div className="shrink-0">{action}</div>}
            </div>
            {children}
          </div>
        </main>
      </div>
    </div>
  )
}

export function Stars({
  value,
  onChange,
  size = "md",
}: {
  value: number
  onChange?: (n: number) => void
  size?: "sm" | "md" | "lg" | "xl"
}) {
  const sizeCls =
    size === "sm"
      ? "text-base leading-none"
      : size === "lg"
      ? "text-3xl leading-none"
      : size === "xl"
      ? "text-4xl leading-none"
      : "text-2xl leading-none"

  const gapCls =
    size === "sm" ? "gap-0.5" : size === "lg" ? "gap-1.5" : size === "xl" ? "gap-2" : "gap-1"

  return (
    <div
      className={`flex items-center ${gapCls}`}
      role={onChange ? "radiogroup" : "img"}
      aria-label={`${value} trên 5 sao`}
    >
      {[1, 2, 3, 4, 5].map((n) => (
        <button
          key={n}
          type="button"
          disabled={!onChange}
          role={onChange ? "radio" : undefined}
          aria-checked={value === n}
          aria-label={`${n} sao`}
          onClick={() => onChange?.(n)}
          className={`${sizeCls} ${n <= value ? "text-[#f5b400]" : "text-rule"} ${
            onChange ? "hover:scale-115 cursor-pointer transition-transform" : "cursor-default"
          }`}
        >
          ★
        </button>
      ))}
    </div>
  )
}
