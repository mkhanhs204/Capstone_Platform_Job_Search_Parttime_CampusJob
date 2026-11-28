import React, { useEffect, useRef, useState } from "react"

export interface TimeInput24hProps {
  value: string
  onChange: (nextValue: string) => void
  onBlur?: () => void
  disabled?: boolean
  className?: string
  ariaLabel?: string
  ariaInvalid?: boolean
  ariaDescribedBy?: string
  title?: string
  placeholder?: string
  includeMinute59?: boolean
}

const HOURS_24 = Array.from({ length: 24 }, (_, h) => {
  const hh = String(h).padStart(2, "0")
  let hint = ""
  if (h === 0) hint = "0h đêm"
  else if (h < 12) hint = `${h}h sáng`
  else if (h === 12) hint = "12h trưa"
  else if (h < 18) hint = `${h - 12}h chiều`
  else if (h < 22) hint = `${h - 12}h tối`
  else hint = `${h - 12}h đêm`
  return { hh, hint }
})

const MINUTES_60 = Array.from({ length: 60 }, (_, m) => String(m).padStart(2, "0"))
const QUICK_MINUTES = ["00", "15", "30", "45"]

function normalizeHHmm(raw: string): string {
  const trimmed = (raw || "").trim()
  if (!trimmed) return ""
  const match = trimmed.match(/^(\d{1,2}):(\d{1,2})/)
  if (!match) return ""
  const h = Math.min(23, Math.max(0, Number(match[1])))
  const m = Math.min(59, Math.max(0, Number(match[2])))
  return `${String(h).padStart(2, "0")}:${String(m).padStart(2, "0")}`
}

export function TimeInput24h({
  value,
  onChange,
  onBlur,
  disabled = false,
  className = "",
  ariaLabel,
  ariaInvalid,
  ariaDescribedBy,
  title,
  placeholder = "HH:mm",
}: TimeInput24hProps) {
  const normalizedValue = normalizeHHmm(value)
  const [draft, setDraft] = useState(normalizedValue)
  const [open, setOpen] = useState(false)
  const [alignRight, setAlignRight] = useState(false)
  const containerRef = useRef<HTMLDivElement>(null)
  const hourListRef = useRef<HTMLDivElement>(null)
  const minuteListRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!open || !containerRef.current) return
    const rect = containerRef.current.getBoundingClientRect()
    const popoverWidth = 232
    setAlignRight(rect.left + popoverWidth > window.innerWidth - 12)
  }, [open])

  useEffect(() => {
    setDraft(normalizeHHmm(value))
  }, [value])

  useEffect(() => {
    if (!open) return
    const handleOutside = (e: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(e.target as Node)) {
        setOpen(false)
      }
    }
    document.addEventListener("mousedown", handleOutside)
    return () => document.removeEventListener("mousedown", handleOutside)
  }, [open])

  const currentParts = (normalizedValue || "08:00").split(":")
  const selectedHour = currentParts[0] || "08"
  const selectedMinute = currentParts[1] || "00"

  useEffect(() => {
    if (!open) return
    if (hourListRef.current) {
      const activeHourEl = hourListRef.current.querySelector<HTMLElement>(`[data-hour="${selectedHour}"]`)
      activeHourEl?.scrollIntoView({ block: "center" })
    }
    if (minuteListRef.current) {
      const activeMinEl = minuteListRef.current.querySelector<HTMLElement>(`[data-minute="${selectedMinute}"]`)
      activeMinEl?.scrollIntoView({ block: "center" })
    }
  }, [open])

  const commitDraft = (rawText: string) => {
    const digitsOnly = rawText.replace(/\D/g, "")
    if (!digitsOnly) {
      setDraft("")
      onChange("")
      return
    }
    let h = 0
    let m = 0
    if (rawText.includes(":")) {
      const [hPart, mPart] = rawText.split(":")
      h = Math.min(23, Math.max(0, Number(hPart || 0)))
      m = Math.min(59, Math.max(0, Number(mPart || 0)))
    } else if (digitsOnly.length <= 2) {
      h = Math.min(23, Math.max(0, Number(digitsOnly)))
      m = 0
    } else if (digitsOnly.length === 3) {
      h = Math.min(23, Math.max(0, Number(digitsOnly.slice(0, 1))))
      m = Math.min(59, Math.max(0, Number(digitsOnly.slice(1, 3))))
    } else {
      h = Math.min(23, Math.max(0, Number(digitsOnly.slice(0, 2))))
      m = Math.min(59, Math.max(0, Number(digitsOnly.slice(2, 4))))
    }
    const formatted = `${String(h).padStart(2, "0")}:${String(m).padStart(2, "0")}`
    setDraft(formatted)
    if (formatted !== normalizedValue) {
      onChange(formatted)
    }
  }

  const handleInputChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const raw = e.target.value
    const cleaned = raw.replace(/[^\d:]/g, "").slice(0, 5)
    if (!cleaned.includes(":") && cleaned.length >= 3) {
      const autoColon = `${cleaned.slice(0, 2)}:${cleaned.slice(2, 4)}`
      setDraft(autoColon)
      if (autoColon.length === 5) {
        const h = Math.min(23, Math.max(0, Number(autoColon.slice(0, 2))))
        const m = Math.min(59, Math.max(0, Number(autoColon.slice(3, 5))))
        const valid = `${String(h).padStart(2, "0")}:${String(m).padStart(2, "0")}`
        setDraft(valid)
        onChange(valid)
      }
      return
    }
    setDraft(cleaned)
    if (/^\d{2}:\d{2}$/.test(cleaned)) {
      const h = Math.min(23, Math.max(0, Number(cleaned.slice(0, 2))))
      const m = Math.min(59, Math.max(0, Number(cleaned.slice(3, 5))))
      const valid = `${String(h).padStart(2, "0")}:${String(m).padStart(2, "0")}`
      setDraft(valid)
      onChange(valid)
    }
  }

  const pickHour = (hh: string) => {
    const mm = normalizedValue ? selectedMinute : "00"
    const next = `${hh}:${mm}`
    setDraft(next)
    onChange(next)
  }

  const pickMinute = (mm: string, closeAfter = false) => {
    const hh = normalizedValue ? selectedHour : "08"
    const next = `${hh}:${mm}`
    setDraft(next)
    onChange(next)
    if (closeAfter) setOpen(false)
  }

  return (
    <div ref={containerRef} className="relative w-full">
      <div className="relative flex items-center">
        <input
          type="text"
          inputMode="numeric"
          maxLength={5}
          value={draft}
          disabled={disabled}
          placeholder={placeholder}
          aria-label={ariaLabel}
          aria-invalid={ariaInvalid}
          aria-describedby={ariaDescribedBy}
          title={title}
          onFocus={() => {
            if (!disabled) setOpen(true)
          }}
          onChange={handleInputChange}
          onBlur={() => {
            commitDraft(draft)
            onBlur?.()
          }}
          onKeyDown={(e) => {
            if (e.key === "Escape") {
              setOpen(false)
            } else if (e.key === "Enter") {
              commitDraft(draft)
              setOpen(false)
            }
          }}
          className={`${className} !pr-8 tabular-nums font-medium`}
        />
        <button
          type="button"
          tabIndex={-1}
          disabled={disabled}
          onClick={() => {
            if (!disabled) setOpen((v) => !v)
          }}
          aria-label="Mở bảng chọn giờ 24h"
          className="absolute right-2 grid size-6 place-items-center rounded-md text-ink-soft hover:bg-mist hover:text-brand disabled:pointer-events-none disabled:opacity-40 cursor-pointer transition-colors"
        >
          <svg className="size-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
            <circle cx="12" cy="12" r="9" strokeWidth={1.75} />
            <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.75} d="M12 7v5l3 2" />
          </svg>
        </button>
      </div>

      {open && !disabled && (
        <div
          role="dialog"
          aria-label="Bảng chọn giờ 24 tiếng"
          className={`absolute ${alignRight ? "right-0" : "left-0"} top-full z-50 mt-1.5 w-56 rounded-2xl border border-rule/80 bg-white p-2 shadow-[0_12px_32px_-8px_rgba(15,23,42,0.18)] ring-1 ring-black/5`}
        >
          {/* Header gọn + nút chọn nhanh mốc phút chẵn */}
          <div className="mb-1.5 flex items-center justify-between border-b border-rule/60 pb-1.5 px-1">
            <span className="font-display text-xs font-extrabold text-brand tabular-nums">
              {normalizedValue || `${selectedHour}:${selectedMinute}`}
            </span>
            <div className="flex items-center gap-0.5">
              {QUICK_MINUTES.map((qm) => (
                <button
                  key={qm}
                  type="button"
                  onMouseDown={(e) => e.preventDefault()}
                  onClick={() => pickMinute(qm, true)}
                  className={`rounded px-1.5 py-0.5 text-[10px] font-bold tabular-nums transition cursor-pointer ${
                    selectedMinute === qm
                      ? "bg-brand/15 text-brand"
                      : "text-ink-soft hover:bg-snow hover:text-navy"
                  }`}
                  title={`Chọn nhanh phút :${qm}`}
                >
                  :{qm}
                </button>
              ))}
            </div>
          </div>

          {/* 2 cột cuộn mượt (ẩn thanh scrollbar thô) */}
          <div className="grid grid-cols-[1.25fr_0.9fr] divide-x divide-rule/50">
            {/* Cột Giờ 00..23 */}
            <div className="pr-1.5">
              <div className="mb-1 px-1.5 text-[10px] font-bold uppercase tracking-wider text-ink-soft">
                Giờ
              </div>
              <div
                ref={hourListRef}
                className="max-h-44 overflow-y-auto space-y-0.5 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
              >
                {HOURS_24.map((h) => {
                  const active = h.hh === selectedHour
                  return (
                    <button
                      key={h.hh}
                      type="button"
                      data-hour={h.hh}
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={() => pickHour(h.hh)}
                      className={`flex w-full items-center justify-between rounded-lg px-2 py-1 text-xs transition cursor-pointer ${
                        active
                          ? "bg-brand font-bold text-white"
                          : "text-navy hover:bg-sky/50"
                      }`}
                    >
                      <span className="tabular-nums font-bold">{h.hh}</span>
                      <span className={`text-[10px] ${active ? "text-white/85" : "text-ink-soft"}`}>
                        {h.hint}
                      </span>
                    </button>
                  )
                })}
              </div>
            </div>

            {/* Cột Phút 00..59 (đầy đủ từng phút) */}
            <div className="pl-1.5">
              <div className="mb-1 px-1.5 text-[10px] font-bold uppercase tracking-wider text-ink-soft">
                Phút
              </div>
              <div
                ref={minuteListRef}
                className="max-h-44 overflow-y-auto space-y-0.5 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
              >
                {MINUTES_60.map((mm) => {
                  const active = mm === selectedMinute
                  return (
                    <button
                      key={mm}
                      type="button"
                      data-minute={mm}
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={() => pickMinute(mm, true)}
                      className={`flex w-full items-center justify-center rounded-lg py-1 text-xs tabular-nums transition cursor-pointer ${
                        active
                          ? "bg-brand font-bold text-white"
                          : "text-navy hover:bg-sky/50 font-medium"
                      }`}
                    >
                      {mm}
                    </button>
                  )
                })}
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
