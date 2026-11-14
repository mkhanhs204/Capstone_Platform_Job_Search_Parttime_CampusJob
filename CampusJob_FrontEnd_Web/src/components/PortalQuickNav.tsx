import { Fragment } from "react"

export interface PortalQuickNavProps {
  homeHref?: string
  jobsHref?: string
  communityHref?: string
}

/**
 * Top-bar segmented pill switcher for jumping to the public portal sections.
 */
export default function PortalQuickNav({
  homeHref = "#/home",
  jobsHref = "#/jobs",
  communityHref = "/community",
}: PortalQuickNavProps) {
  const items = [
    {
      href: homeHref,
      label: "Trang chủ",
      title: "Xem Trang chủ",
      badgeCls:
        "bg-blue-50 text-blue-600 ring-blue-200/70 group-hover:bg-blue-600 group-hover:text-white group-hover:ring-blue-600",
      hoverCls: "hover:bg-blue-50/60 hover:text-blue-700",
      icon: (
        <>
          <path d="m3 9 9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z" />
          <polyline points="9 22 9 12 15 12 15 22" />
        </>
      ),
    },
    {
      href: jobsHref,
      label: "Tìm việc",
      title: "Xem danh sách việc làm",
      badgeCls:
        "bg-emerald-50 text-emerald-600 ring-emerald-200/70 group-hover:bg-emerald-600 group-hover:text-white group-hover:ring-emerald-600",
      hoverCls: "hover:bg-emerald-50/60 hover:text-emerald-700",
      icon: (
        <>
          <circle cx="11" cy="11" r="7" />
          <path d="m20 20-3.5-3.5" />
        </>
      ),
    },
    {
      href: communityHref,
      label: "Cộng đồng",
      title: "Truy cập trang Cộng đồng",
      badgeCls:
        "bg-violet-50 text-violet-600 ring-violet-200/70 group-hover:bg-violet-600 group-hover:text-white group-hover:ring-violet-600",
      hoverCls: "hover:bg-violet-50/60 hover:text-violet-700",
      icon: <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />,
    },
  ]

  return (
    <nav
      aria-label="Cổng thông tin chung"
      className="hidden h-10 shrink-0 items-center rounded-full border border-slate-200/90 bg-white p-1 shadow-[0_1px_2px_rgba(15,23,42,0.04)] md:inline-flex"
    >
      {items.map((item, idx) => (
        <Fragment key={item.label}>
          {idx > 0 && (
            <span aria-hidden="true" className="mx-0.5 h-4 w-px bg-slate-200/80" />
          )}
          <a
            href={item.href}
            title={item.title}
            className={`group inline-flex h-8 items-center gap-1.5 whitespace-nowrap rounded-full px-2 pr-3 text-[12.5px] font-semibold text-slate-700 transition-all duration-150 ${item.hoverCls}`}
          >
            <span
              className={`grid size-[22px] shrink-0 place-items-center rounded-full ring-1 transition-colors duration-150 ${item.badgeCls}`}
            >
              <svg
                viewBox="0 0 24 24"
                className="size-3"
                fill="none"
                stroke="currentColor"
                strokeWidth="2.2"
                strokeLinecap="round"
                strokeLinejoin="round"
                aria-hidden="true"
              >
                {item.icon}
              </svg>
            </span>
            <span>{item.label}</span>
          </a>
        </Fragment>
      ))}
    </nav>
  )
}
