import { useEffect, useId, useRef, useState } from "react"

const options = [
  { value: "newest", label: "Mới nhất", hint: "Bài viết vừa được chia sẻ" },
  { value: "oldest", label: "Cũ nhất", hint: "Bài viết được đăng trước" },
  { value: "popular", label: "Nổi bật", hint: "Nhiều lượt tương tác" },
]

export default function CommunitySortMenu({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)
  const items = useRef<(HTMLButtonElement | null)[]>([])
  const id = useId()
  const selected = Math.max(0, options.findIndex((option) => option.value === value))

  useEffect(() => {
    if (!open) return
    items.current[selected]?.focus()
    const closeOutside = (event: Event) => {
      if (event.target instanceof Node && !root.current?.contains(event.target)) setOpen(false)
    }
    document.addEventListener("pointerdown", closeOutside)
    document.addEventListener("focusin", closeOutside)
    return () => {
      document.removeEventListener("pointerdown", closeOutside)
      document.removeEventListener("focusin", closeOutside)
    }
  }, [open, selected])

  const select = (next: string) => {
    onChange(next)
    setOpen(false)
    trigger.current?.focus()
  }

  return (
    <div ref={root} className="relative shrink-0">
      <button
        ref={trigger}
        type="button"
        aria-label={`Sắp xếp bài viết: ${options[selected].label}`}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? id : undefined}
        onClick={() => setOpen(!open)}
        onKeyDown={(event) => {
          if (event.key === "ArrowDown" || event.key === "ArrowUp") { event.preventDefault(); setOpen(true) }
        }}
        className={`inline-flex h-11 items-center gap-2 rounded-2xl border px-3.5 text-sm font-medium text-navy transition-all focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand/35 focus-visible:ring-offset-2 ${open ? "border-brand/30 bg-sky/60 text-brand shadow-sm" : "border-rule/50 bg-[#f5f6fa] hover:border-brand/25 hover:bg-sky/50"}`}
      >
        <svg viewBox="0 0 24 24" className="size-4 text-brand/75" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true"><path d="M4 6h16M4 12h11M4 18h6" /></svg>
        {options[selected].label}
        <svg viewBox="0 0 20 20" className={`ml-1 size-3.5 text-ink-soft transition-transform ${open ? "rotate-180" : ""}`} fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="m5 7.5 5 5 5-5" /></svg>
      </button>
      {open && (
        <div
          id={id}
          role="menu"
          aria-label="Sắp xếp bài viết"
          className="absolute right-0 top-full z-40 mt-2 w-60 max-w-[calc(100vw-40px)] rounded-[20px] border border-rule/60 bg-white p-1.5 shadow-[0_12px_40px_-8px_rgba(37,54,114,0.22)]"
          onKeyDown={(event) => {
            const index = items.current.findIndex((item) => item === document.activeElement)
            if (event.key === "Escape") { event.preventDefault(); setOpen(false); trigger.current?.focus() }
            else if (event.key === "Tab") setOpen(false)
            else if (["ArrowDown", "ArrowUp", "Home", "End"].includes(event.key)) {
              event.preventDefault()
              const next = event.key === "Home" ? 0 : event.key === "End" ? options.length - 1 : (index + (event.key === "ArrowDown" ? 1 : -1) + options.length) % options.length
              items.current[next]?.focus()
            }
          }}
        >
          <p className="px-3 pb-2 pt-2 text-[10px] font-semibold uppercase tracking-wider text-ink-soft/60">Sắp xếp theo</p>
          {options.map((option, index) => (
            <button
              key={option.value}
              ref={(element) => { items.current[index] = element }}
              type="button"
              role="menuitemradio"
              aria-checked={value === option.value}
              tabIndex={-1}
              onClick={() => select(option.value)}
              className={`flex w-full items-center gap-3 rounded-[14px] px-3 py-2.5 text-left transition-colors outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-brand/35 ${value === option.value ? "bg-[#edf2ff] text-brand" : "text-navy hover:bg-snow focus:bg-snow"}`}
            >
              <span className="min-w-0 flex-1"><span className="block text-sm font-semibold">{option.label}</span><span className={`mt-0.5 block text-[11px] ${value === option.value ? "text-brand/65" : "text-ink-soft/65"}`}>{option.hint}</span></span>
              {value === option.value && <span className="grid size-5 place-items-center rounded-full bg-brand text-white"><svg viewBox="0 0 20 20" className="size-3" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="m5 10 3 3 7-7" /></svg></span>}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
