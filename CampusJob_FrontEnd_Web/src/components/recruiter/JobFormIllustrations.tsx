import React from "react"

/**
 * Minh họa Trợ lý AI sàng lọc hồ sơ (Bước 3 - Tiêu chí AI)
 */
export function AiAssistantIllustration() {
  return (
    <img
      src="/illustrations/ai-assistant.png"
      alt="Trợ lý AI sàng lọc hồ sơ ứng viên"
      className="h-28 w-auto shrink-0 object-contain select-none"
    />
  )
}

function getCategoryTheme(categoryName: string): {
  key: "FNB" | "RETAIL" | "TUTOR" | "EVENT" | "DEFAULT"
  label: string
} {
  const n = categoryName.toLowerCase()
  if (n.includes("f&b") || n.includes("phục vụ") || n.includes("pha chế") || n.includes("nhà hàng") || n.includes("cà phê")) {
    return { key: "FNB", label: "F&B · Dịch vụ" }
  }
  if (n.includes("bán lẻ") || n.includes("cửa hàng") || n.includes("thu ngân") || n.includes("sales")) {
    return { key: "RETAIL", label: "Bán lẻ · Cửa hàng" }
  }
  if (n.includes("gia sư") || n.includes("trợ giảng") || n.includes("giảng dạy") || n.includes("đào tạo")) {
    return { key: "TUTOR", label: "Gia sư · Trợ giảng" }
  }
  if (n.includes("sự kiện") || n.includes("pg") || n.includes("pb") || n.includes("truyền thông") || n.includes("marketing")) {
    return { key: "EVENT", label: "Sự kiện · PG/PB" }
  }
  return { key: "DEFAULT", label: categoryName || "Việc làm sinh viên" }
}

/**
 * Sticker ngành nghề thông minh (Bước 1) - đặt nổi ở góc trên bên phải ô Ngành nghề tuyển dụng
 */
export function CategorySticker({ categoryName }: { categoryName: string }) {
  const theme = getCategoryTheme(categoryName)

  return (
    <div
      className="pointer-events-none hidden sm:flex items-center justify-end select-none transition-all duration-200"
      title={`Ngành nghề đang chọn: ${categoryName || "Chung"}`}
    >
      {theme.key === "FNB" && (
        <img
          src="/illustrations/sticker-fnb.png"
          alt="Minh họa ngành F&B và Phục vụ"
          className="h-14 w-auto object-contain drop-shadow-xs"
        />
      )}

      {theme.key === "RETAIL" && (
        <svg viewBox="0 0 44 36" className="h-12 w-14 shrink-0" fill="none" aria-hidden="true">
          <rect x="6" y="11" width="18" height="20" rx="4" fill="#2563EB" stroke="#1E3A8A" strokeWidth="1.8" />
          <path d="M11 11V8a4 4 0 0 1 8 0v3" stroke="#1E3A8A" strokeWidth="1.8" strokeLinecap="round" />
          <rect x="20" y="16" width="18" height="15" rx="3.5" fill="#F59E0B" stroke="#1E3A8A" strokeWidth="1.8" />
          <rect x="23" y="19" width="12" height="5" rx="1.5" fill="#FFFFFF" />
          <circle cx="29" cy="27.5" r="1.5" fill="#1E3A8A" />
        </svg>
      )}

      {theme.key === "TUTOR" && (
        <svg viewBox="0 0 44 36" className="h-12 w-14 shrink-0" fill="none" aria-hidden="true">
          <path d="M6 12c5-2 11-2 16 1 5-3 11-3 16-1v18c-5-2-11-2-16 1-5-3-11-3-16-1V12z" fill="#DBEAFE" stroke="#1E3A8A" strokeWidth="1.8" strokeLinejoin="round" />
          <line x1="22" y1="13" x2="22" y2="31" stroke="#1E3A8A" strokeWidth="1.8" />
          <circle cx="31" cy="9" r="5" fill="#F59E0B" stroke="#1E3A8A" strokeWidth="1.6" />
          <path d="M31 2v2M38 9h2M23 9h-2" stroke="#F59E0B" strokeWidth="1.8" strokeLinecap="round" />
        </svg>
      )}

      {theme.key === "EVENT" && (
        <svg viewBox="0 0 44 36" className="h-12 w-14 shrink-0" fill="none" aria-hidden="true">
          <path d="M8 15l15-6v16l-15-6v-4z" fill="#2563EB" stroke="#1E3A8A" strokeWidth="1.8" strokeLinejoin="round" />
          <path d="M11 21l2.5 7h4l-2-7" fill="#F59E0B" stroke="#1E3A8A" strokeWidth="1.6" strokeLinejoin="round" />
          <rect x="25" y="13" width="14" height="10" rx="2.5" fill="#FEF3C7" stroke="#1E3A8A" strokeWidth="1.6" />
          <path d="M29 18h6" stroke="#2563EB" strokeWidth="1.8" strokeLinecap="round" />
        </svg>
      )}

      {theme.key === "DEFAULT" && (
        <svg viewBox="0 0 44 36" className="h-12 w-14 shrink-0" fill="none" aria-hidden="true">
          <rect x="7" y="11" width="26" height="19" rx="4" fill="#DBEAFE" stroke="#1E3A8A" strokeWidth="1.8" />
          <path d="M15 11V8a2 2 0 0 1 2-2h6a2 2 0 0 1 2 2v3" stroke="#1E3A8A" strokeWidth="1.8" />
          <path d="M7 18h26" stroke="#2563EB" strokeWidth="1.8" />
          <path d="M35 6l1.5 3 3 .5-2.2 2.1.5 3-2.8-1.5-2.8 1.5.5-3L30.5 9.5l3-.5L35 6z" fill="#F59E0B" />
        </svg>
      )}
    </div>
  )
}

/**
 * Thumbnail avatar 56x56 cho đầu mỗi thẻ tin tuyển dụng ở trang Danh sách tin
 */
export function CategoryAvatar({ categoryName }: { categoryName: string }) {
  const theme = getCategoryTheme(categoryName)
  return (
    <div
      className="grid size-14 shrink-0 place-items-center rounded-2xl border border-sky/50 bg-sky/15 p-1.5 shadow-2xs"
      title={categoryName || "Ngành nghề"}
    >
      {theme.key === "FNB" && (
        <img
          src="/illustrations/sticker-fnb.png"
          alt={categoryName || "F&B"}
          className="h-11 w-11 object-contain select-none"
        />
      )}
      {theme.key === "RETAIL" && (
        <svg viewBox="0 0 44 36" className="h-9 w-10" fill="none" aria-hidden="true">
          <rect x="6" y="11" width="18" height="20" rx="4" fill="#2563EB" stroke="#1E3A8A" strokeWidth="1.8" />
          <path d="M11 11V8a4 4 0 0 1 8 0v3" stroke="#1E3A8A" strokeWidth="1.8" strokeLinecap="round" />
          <rect x="20" y="16" width="18" height="15" rx="3.5" fill="#F59E0B" stroke="#1E3A8A" strokeWidth="1.8" />
          <rect x="23" y="19" width="12" height="5" rx="1.5" fill="#FFFFFF" />
        </svg>
      )}
      {theme.key === "TUTOR" && (
        <svg viewBox="0 0 44 36" className="h-9 w-10" fill="none" aria-hidden="true">
          <path d="M6 12c5-2 11-2 16 1 5-3 11-3 16-1v18c-5-2-11-2-16 1-5-3-11-3-16-1V12z" fill="#DBEAFE" stroke="#1E3A8A" strokeWidth="1.8" strokeLinejoin="round" />
          <line x1="22" y1="13" x2="22" y2="31" stroke="#1E3A8A" strokeWidth="1.8" />
          <circle cx="31" cy="9" r="5" fill="#F59E0B" stroke="#1E3A8A" strokeWidth="1.6" />
        </svg>
      )}
      {theme.key === "EVENT" && (
        <svg viewBox="0 0 44 36" className="h-9 w-10" fill="none" aria-hidden="true">
          <path d="M8 15l15-6v16l-15-6v-4z" fill="#2563EB" stroke="#1E3A8A" strokeWidth="1.8" strokeLinejoin="round" />
          <path d="M11 21l2.5 7h4l-2-7" fill="#F59E0B" stroke="#1E3A8A" strokeWidth="1.6" strokeLinejoin="round" />
          <rect x="25" y="13" width="14" height="10" rx="2.5" fill="#FEF3C7" stroke="#1E3A8A" strokeWidth="1.6" />
        </svg>
      )}
      {theme.key === "DEFAULT" && (
        <svg viewBox="0 0 44 36" className="h-9 w-10" fill="none" aria-hidden="true">
          <rect x="7" y="11" width="26" height="19" rx="4" fill="#DBEAFE" stroke="#1E3A8A" strokeWidth="1.8" />
          <path d="M15 11V8a2 2 0 0 1 2-2h6a2 2 0 0 1 2 2v3" stroke="#1E3A8A" strokeWidth="1.8" />
          <path d="M7 18h26" stroke="#2563EB" strokeWidth="1.8" />
          <path d="M35 6l1.5 3 3 .5-2.2 2.1.5 3-2.8-1.5-2.8 1.5.5-3L30.5 9.5l3-.5L35 6z" fill="#F59E0B" />
        </svg>
      )}
    </div>
  )
}

/**
 * Thanh tiến độ tuyển dụng gamification kèm avatar chibi sinh viên
 */
export function RecruitmentProgress({ confirmed, vacancies }: { confirmed: number; vacancies: number }) {
  const fillPct = vacancies > 0 ? Math.min(100, Math.round((confirmed / vacancies) * 100)) : 0
  const isDone = confirmed >= vacancies && vacancies > 0
  const slots = Math.min(3, Math.max(1, vacancies || 1))
  const filledSlots = vacancies > 0 ? Math.min(slots, Math.round((confirmed / vacancies) * slots)) : 0

  return (
    <div className="inline-flex items-center gap-2 rounded-xl border border-rule/80 bg-snow px-2.5 py-1.5">
      {/* Nhóm avatar chibi sinh viên */}
      <div className="flex -space-x-1.5 shrink-0" aria-hidden="true">
        {Array.from({ length: slots }).map((_, idx) => {
          const active = idx < filledSlots
          const avatarSrc =
            idx % 2 === 0
              ? "/illustrations/avatar-chibi-boy.png"
              : "/illustrations/avatar-chibi-girl.png"
          return (
            <div key={idx} className="relative">
              <img
                src={avatarSrc}
                alt=""
                className={`size-6 rounded-full border border-white bg-white object-cover shadow-2xs transition ${
                  active ? "opacity-100 ring-1 ring-brand/40" : "opacity-40 grayscale"
                }`}
              />
              {active && (
                <span className="absolute -bottom-0.5 -right-0.5 grid size-3 place-items-center rounded-full bg-emerald-500 text-[8px] font-bold text-white ring-1 ring-white">
                  ✓
                </span>
              )}
            </div>
          )
        })}
      </div>

      {/* Thanh progress bar + chỉ số */}
      <div className="flex items-center gap-2">
        <div className="space-y-0.5">
          <div className="flex items-center gap-1.5 text-[11px] leading-none">
            <span className="text-ink-soft">Đã tuyển:</span>
            <b className={isDone ? "text-[#12793a]" : "text-navy"}>
              {confirmed}/{vacancies}
            </b>
          </div>
          <div className="h-1.5 w-20 overflow-hidden rounded-full bg-slate-200">
            <div
              className={`h-full rounded-full transition-all duration-300 ${
                isDone ? "bg-emerald-500" : "bg-amber-400"
              }`}
              style={{ width: `${fillPct}%` }}
            />
          </div>
        </div>
        <span
          className={`rounded-md px-1.5 py-0.5 text-[10px] font-extrabold ${
            isDone ? "bg-mint text-[#12793a]" : "bg-sky text-brand"
          }`}
        >
          {isDone ? "👑 100%" : `${fillPct}%`}
        </span>
      </div>
    </div>
  )
}

/**
 * Icon chibi biểu cảm trạng thái đơn ứng tuyển (Trang Quản lý & Sàng lọc Ứng viên)
 */
export function CandidateStatusChibi({
  status,
  className = "size-8",
}: {
  status: string
  className?: string
}) {
  let src = "/illustrations/status-pending.png"
  if (status === "Offered") {
    src = "/illustrations/status-offered.png"
  } else if (status === "Confirmed" || status === "Completed") {
    src = "/illustrations/status-confirmed.png"
  } else if (status === "Rejected" || status === "Declined" || status === "Withdrawn") {
    src = "/illustrations/status-rejected.png"
  } else if (status === "NoShow" || status === "OfferExpired" || status === "CancelledConflict") {
    src = "/illustrations/status-noshow.png"
  }

  return (
    <img
      src={src}
      alt=""
      aria-hidden="true"
      className={`${className} shrink-0 object-contain select-none`}
    />
  )
}
