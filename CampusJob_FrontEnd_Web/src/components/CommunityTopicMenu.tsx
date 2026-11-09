import { useEffect, useId, useRef, useState } from "react"

const topics = [
  { value: 0, label: "Kinh nghiệm", hint: "Chia sẻ trải nghiệm đi làm", color: "bg-[#EFF6FF] text-[#1D4ED8] border border-[#BFDBFE]" },
  { value: 1, label: "Mẹo hữu ích", hint: "Gợi ý, mẹo và hướng dẫn", color: "bg-[#ECFDF5] text-[#047857] border border-[#A7F3D0]" },
  { value: 2, label: "Cảnh báo", hint: "Những rủi ro cần tránh", color: "bg-[#FEF2F2] text-[#B91C1C] border border-[#FECACA]" },
]

function TopicIcon({ value }: { value: number }) {
  return (
    <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      {value === 0 ? (
        <path d="M12 6C9 3 5 3 3 4v15c3-1 6-1 9 2 3-3 6-3 9-2V4c-2-1-6-1-9 2ZM12 6v15" />
      ) : value === 1 ? (
        <>
          <path d="M9 18h6M10 21h4M8 13a6 6 0 1 1 8 0c-1 1-1 2-1 3H9c0-1 0-2-1-3Z" />
        </>
      ) : (
        <>
          <path d="m12 3-8 3v6c0 4 3 7 8 9 5-2 8-5 8-9V6l-8-3ZM12 8v5M12 16h.01" />
        </>
      )}
    </svg>
  )
}

export default function CommunityTopicMenu({
  value,
  onChange,
  disabled = false,
}: {
  value: number
  onChange: (value: number) => void
  disabled?: boolean
}) {
  const [open, setOpen] = useState(false)
  const [above, setAbove] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)
  const items = useRef<(HTMLButtonElement | null)[]>([])
  const id = useId()
  const selected = topics.find((topic) => topic.value === value) ?? topics[1]

  useEffect(() => {
    if (!open) return
    if (disabled) {
      setOpen(false)
      return
    }
    items.current[selected.value]?.focus({ preventScroll: true })
    const closeOutside = (event: Event) => {
      if (event.target instanceof Node && !root.current?.contains(event.target)) setOpen(false)
    }
    document.addEventListener("pointerdown", closeOutside)
    document.addEventListener("focusin", closeOutside)
    return () => {
      document.removeEventListener("pointerdown", closeOutside)
      document.removeEventListener("focusin", closeOutside)
    }
  }, [open, selected.value, disabled])

  const show = () => {
    const bounds = root.current?.getBoundingClientRect()
    setAbove(!!bounds && window.innerHeight - bounds.bottom < 260 && bounds.top > 260)
    setOpen(true)
  }
  const choose = (next: number) => {
    onChange(next)
    setOpen(false)
    trigger.current?.focus({ preventScroll: true })
  }

  return (
    <div ref={root} className="relative shrink-0">
      <button
        ref={trigger}
        type="button"
        disabled={disabled}
        aria-label={`Chủ đề bài viết: ${selected.label}`}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? id : undefined}
        onClick={() => (open ? setOpen(false) : show())}
        onKeyDown={(event) => {
          if (event.key === "ArrowDown" || event.key === "ArrowUp") {
            event.preventDefault()
            show()
          }
        }}
        className={`inline-flex h-10 items-center gap-2 rounded-xl border px-3.5 text-[13px] font-semibold transition-all focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand/30 disabled:cursor-wait disabled:opacity-50 cursor-pointer ${
          open
            ? "border-brand bg-brand/5 text-brand shadow-xs"
            : "border-rule/80 bg-white text-navy hover:border-brand/40 hover:bg-slate-50"
        }`}
      >
        <span className="text-brand">
          <TopicIcon value={selected.value} />
        </span>
        <span>{selected.label}</span>
        <svg
          viewBox="0 0 20 20"
          className={`ml-1 size-3.5 text-ink-soft/70 transition-transform ${open ? "rotate-180" : ""}`}
          fill="none"
          stroke="currentColor"
          strokeWidth="1.8"
          strokeLinecap="round"
          strokeLinejoin="round"
          aria-hidden="true"
        >
          <path d="m5 7.5 5 5 5-5" />
        </svg>
      </button>

      {open && !disabled && (
        <div
          id={id}
          role="menu"
          aria-label="Chủ đề bài viết"
          className={`absolute right-0 z-40 w-72 max-w-[calc(100vw-48px)] rounded-2xl border border-rule/80 bg-white p-2 shadow-xl animate-in fade-in slide-in-from-top-1 ${
            above ? "bottom-full mb-1.5" : "top-full mt-1.5"
          }`}
          onKeyDown={(event) => {
            const index = items.current.findIndex((item) => item === document.activeElement)
            if (event.key === "Escape") {
              event.preventDefault()
              setOpen(false)
              trigger.current?.focus({ preventScroll: true })
            } else if (event.key === "Tab") {
              setOpen(false)
            } else if (["ArrowDown", "ArrowUp", "Home", "End"].includes(event.key)) {
              event.preventDefault()
              const next =
                event.key === "Home"
                  ? 0
                  : event.key === "End"
                    ? topics.length - 1
                    : (index + (event.key === "ArrowDown" ? 1 : -1) + topics.length) % topics.length
              items.current[next]?.focus({ preventScroll: true })
            }
          }}
        >
          <p className="px-3 pb-1.5 pt-2 text-[10px] font-bold uppercase tracking-wider text-ink-soft/60">
            Chọn chủ đề bài viết
          </p>
          <div className="space-y-1">
            {topics.map((topic) => (
              <button
                key={topic.value}
                ref={(element) => {
                  items.current[topic.value] = element
                }}
                type="button"
                role="menuitemradio"
                aria-checked={topic.value === value}
                tabIndex={-1}
                onClick={() => choose(topic.value)}
                className={`flex w-full items-center gap-3 rounded-xl px-3 py-2.5 text-left outline-none transition-colors cursor-pointer focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-brand/30 ${
                  topic.value === value ? "bg-sky/70 text-navy font-medium" : "text-navy hover:bg-slate-50 focus:bg-slate-50"
                }`}
              >
                <span className={`grid size-8 shrink-0 place-items-center rounded-lg ${topic.color}`}>
                  <TopicIcon value={topic.value} />
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block text-sm font-semibold text-navy">{topic.label}</span>
                  <span className="mt-0.5 block text-xs text-ink-soft/75">{topic.hint}</span>
                </span>
                {topic.value === value && (
                  <span className="grid size-5 shrink-0 place-items-center rounded-full bg-brand text-white">
                    <svg viewBox="0 0 20 20" className="size-3" fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <path d="m5 10 3 3 7-7" />
                    </svg>
                  </span>
                )}
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
