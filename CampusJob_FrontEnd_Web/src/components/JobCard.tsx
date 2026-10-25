import { payText, type Job } from "../data"
import { actions, useStore } from "../store"

const logoTint: Record<string, string> = {
  "Phục vụ": "bg-pink text-[#b4235a]",
  "Bán hàng": "bg-butter text-[#8a6a00]",
  "Gia sư": "bg-lilac text-[#5b34c9]",
  "Giao hàng": "bg-mint text-[#12793a]",
  "Sự kiện": "bg-ice text-brand",
  "Văn phòng": "bg-peach text-[#b4531a]",
}

export function JobCard({ j }: { j: Job }) {
  const { saved, user } = useStore()
  const isSaved = saved.includes(j.id)
  const initials = j.company.split(" ").map((w) => w[0]).join("").slice(0, 2).toUpperCase()

  const handleToggleSave = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      window.location.hash = `#/login?next=job/${j.id}`
      return
    }
    actions.toggleSave(j.id)
  }

  return (
    <a
      href={`#/job/${j.id}`}
      className="group relative block rounded-3xl border border-rule bg-white p-5 transition-all duration-200 hover:-translate-y-1 hover:border-brand/40 hover:shadow-[0_20px_40px_-20px_rgba(29,78,216,.35)]"
    >
      <div className="flex items-start gap-4">
        <span className={`grid size-14 shrink-0 place-items-center rounded-2xl font-display text-lg font-bold ${logoTint[j.cat] ?? "bg-sky text-brand"}`}>{initials}</span>
        <div className="min-w-0 flex-1">
          <h3 className="font-display text-lg font-semibold leading-snug pr-2">{j.title}</h3>
          <p className="mt-0.5 text-sm text-ink-soft">
            <span className="font-medium text-ink">{j.company}</span> · {j.district}, Hà Nội
          </p>
        </div>
        <div className="flex flex-col items-end gap-1.5">
          <button
            type="button"
            onClick={handleToggleSave}
            title={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
            aria-label={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
            className={`grid size-8 place-items-center rounded-full transition-colors ${
              isSaved
                ? "bg-brand/10 text-brand hover:bg-brand/20"
                : "text-ink-soft hover:bg-mist hover:text-ink"
            }`}
          >
            <svg viewBox="0 0 24 24" className="size-4" fill={isSaved ? "currentColor" : "none"} stroke="currentColor" strokeWidth={2}>
              <path strokeLinecap="round" strokeLinejoin="round" d="M5 5a2 2 0 012-2h10a2 2 0 012 2v16l-7-3.5L5 21V5z" />
            </svg>
          </button>
          <span className="rounded-full bg-mint px-2 py-0.5 text-[11px] font-semibold text-[#12793a]">Đang tuyển</span>
        </div>
      </div>
      <div className="mt-4 flex flex-wrap gap-2 text-xs font-semibold">
        <span className="rounded-full bg-lilac/70 px-3 py-1.5 text-[#4c27b8]">{payText(j)}</span>
        <span className="rounded-full bg-sky px-3 py-1.5 text-brand">{j.shiftType}</span>
        <span className="rounded-full bg-mist px-3 py-1.5 text-ink-soft">{j.shift}</span>
      </div>
      <div className="mt-4 flex items-center justify-between text-sm">
        <span className="text-ink-soft">{j.posted}</span>
        <span className="font-semibold text-brand transition-transform group-hover:translate-x-1">Xem chi tiết →</span>
      </div>
    </a>
  )
}
