/** Thẻ 3 bước cho lần đầu mở bản đồ. Chỉ nhớ một cờ "đã đóng", không lưu gì khác. */
export const JOURNEY_GUIDE_KEY = "cjs_journey_guide_closed"

export function isJourneyGuideClosed(): boolean {
  try {
    return window.localStorage.getItem(JOURNEY_GUIDE_KEY) === "1"
  } catch {
    return false
  }
}

export function rememberJourneyGuideClosed() {
  try {
    window.localStorage.setItem(JOURNEY_GUIDE_KEY, "1")
  } catch {
    // Trình duyệt chặn bộ nhớ thì lần sau thẻ hiện lại, không ảnh hưởng gì khác.
  }
}

const STEPS = [
  ["Bạn đi từ đâu, lúc mấy giờ", "Chọn trường hoặc chấm trên bản đồ, rồi chọn giờ rời đi"],
  ["Bản đồ tô những ca bạn tới kịp", "Bấm một ca để xem đường đi"],
  ["Muốn làm thêm thì tìm ca 2", "Chỉ gợi ý ca vừa giờ với ca 1"],
]

export function JourneyGuideCard({
  className,
  onStart,
  onClose,
}: {
  className: string
  onStart: () => void
  onClose: () => void
}) {
  return (
    <section
      data-testid="journey-guide-card"
      aria-label="Giới thiệu Đi có kịp không?"
      className={`absolute left-3 z-40 flex max-h-[calc(100%-24px)] w-[360px] max-w-[calc(100%-24px)] flex-col gap-2 overflow-y-auto rounded-2xl bg-white p-3 shadow-2xl sm:gap-3 sm:p-4 ${className}`}
    >
      <h2 className="font-display text-lg font-extrabold text-[#0b1a4a]">Đi có kịp không?</h2>
      <p className="hidden text-[13px] leading-relaxed text-[#4b5a85] sm:block">
        Bản đồ có thể chỉ cho bạn những ca tới kịp sau giờ học, và ca thứ hai làm được trong cùng ngày.
      </p>
      <ol className="flex flex-col gap-1.5 sm:gap-2.5">
        {STEPS.map(([title, desc], index) => (
          <li key={title} className="flex gap-2.5">
            <span className="grid size-6 shrink-0 place-items-center rounded-full bg-[#eef4ff] text-xs font-extrabold text-[#1847c6]">
              {index + 1}
            </span>
            <span className="min-w-0 text-[13px] leading-snug text-[#0b1a4a]">
              <b className="block">{title}</b>
              <span className="hidden text-xs text-[#4b5a85] sm:inline">{desc}</span>
            </span>
          </li>
        ))}
      </ol>
      <button
        type="button"
        data-testid="journey-guide-start"
        onClick={onStart}
        className="min-h-11 cursor-pointer rounded-xl bg-[#1847c6] px-4 text-sm font-bold text-white hover:opacity-90"
      >
        Tính thử cho tôi
      </button>
      <button
        type="button"
        data-testid="journey-guide-close"
        onClick={onClose}
        className="min-h-10 cursor-pointer text-[13px] font-semibold text-[#1847c6] hover:underline"
      >
        Để sau, tôi xem bản đồ đã
      </button>
    </section>
  )
}
