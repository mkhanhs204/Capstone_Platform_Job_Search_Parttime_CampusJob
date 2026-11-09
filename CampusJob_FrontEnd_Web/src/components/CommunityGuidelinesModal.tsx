import { useEffect, useRef } from "react"

interface CommunityGuidelinesModalProps {
  onClose: () => void
}

export default function CommunityGuidelinesModal({ onClose }: CommunityGuidelinesModalProps) {
  const root = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const overflow = document.body.style.overflow
    document.body.style.overflow = "hidden"
    return () => {
      document.body.style.overflow = overflow
    }
  }, [])

  const rules = [
    {
      num: "01",
      title: "Chia sẻ từ trải nghiệm thật",
      desc: "Khi kể về ca làm, mức lương hay nơi làm việc, hãy dựa vào những gì bạn đã trải qua.",
    },
    {
      num: "02",
      title: "Không yêu cầu đặt cọc hoặc nạp tiền",
      desc: "Không đăng tin yêu cầu đóng tiền giữ chỗ, nạp tiền làm nhiệm vụ hoặc lôi kéo vào cờ bạc, tiền ảo hay đa cấp trá hình.",
    },
    {
      num: "03",
      title: "Tôn trọng người khác",
      desc: "Góp ý vào nội dung. Tránh công kích, xúc phạm hoặc dùng lời lẽ thô tục.",
    },
    {
      num: "04",
      title: "Giữ kín thông tin cá nhân",
      desc: "Chỉ chia sẻ CCCD, số điện thoại hoặc thông tin ngân hàng của người khác khi họ đồng ý.",
    },
  ]

  return (
    <div
      ref={root}
      className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-slate-900/50 p-4 backdrop-blur-[2px]"
      onClick={(e) => {
        if (e.target === e.currentTarget) onClose()
      }}
      onKeyDown={(e) => {
        if (e.key === "Escape") onClose()
      }}
    >
      <section
        role="dialog"
        aria-modal="true"
        aria-labelledby="guidelines-title"
        className="relative my-auto w-full max-w-[490px] rounded-2xl bg-white shadow-xl overflow-hidden animate-in fade-in zoom-in-95 duration-150"
      >
        {/* Header */}
        <div className="flex items-start justify-between border-b border-[#E2E8F0] px-6 pt-5 pb-4">
          <div>
            <h2 id="guidelines-title" className="font-display text-lg sm:text-xl font-bold text-[#111827] tracking-tight">
              Quy chuẩn cộng đồng
            </h2>
            <p className="mt-1 text-xs sm:text-sm text-[#64748B]">
              Vài điều cần lưu ý khi đăng bài trên CampusJob.
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1 text-[#64748B] hover:bg-slate-100 hover:text-[#111827] transition cursor-pointer"
            aria-label="Đóng"
          >
            <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
              <path d="M18 6 6 18M6 6l12 12" />
            </svg>
          </button>
        </div>

        {/* Rules list */}
        <div className="px-6 divide-y divide-[#E2E8F0]">
          {rules.map((rule) => (
            <div key={rule.num} className="flex items-start gap-4 py-4">
              <span className="text-sm font-bold text-[#2563EB] shrink-0 w-6 pt-0.5 tracking-tight">
                {rule.num}
              </span>
              <div>
                <h3 className="text-sm font-bold text-[#111827]">
                  {rule.title}
                </h3>
                <p className="mt-1 text-xs sm:text-sm text-[#475569] leading-relaxed">
                  {rule.desc}
                </p>
              </div>
            </div>
          ))}
        </div>

        {/* Footer */}
        <div className="flex items-center justify-between border-t border-[#E2E8F0] px-6 py-4 bg-white">
          <span className="text-xs sm:text-sm text-[#64748B]">
            Bài vi phạm có thể bị ẩn.
          </span>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg bg-[#2563EB] px-6 py-2 text-sm font-semibold text-white shadow-xs transition hover:bg-[#1D4ED8] cursor-pointer active:scale-[0.98]"
          >
            Đóng
          </button>
        </div>
      </section>
    </div>
  )
}
