import { useEffect, useId, useRef, useState, type ReactNode } from "react"

export interface DropdownOption<T extends string = string> {
  value: T
  label: string
  subLabel?: string
  badge?: ReactNode
  icon?: ReactNode
  dotColor?: string
}

export interface AdminDropdownProps<T extends string = string> {
  value: T
  onChange: (value: T) => void
  options: DropdownOption<T>[]
  ariaLabel: string
  placeholder?: string
  icon?: ReactNode
  className?: string
  menuWidth?: string
  align?: "left" | "right"
  disabled?: boolean
}

export default function AdminDropdown<T extends string = string>({
  value,
  onChange,
  options,
  ariaLabel,
  placeholder,
  icon,
  className = "",
  menuWidth,
  align = "left",
  disabled = false,
}: AdminDropdownProps<T>) {
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)
  const items = useRef<(HTMLButtonElement | null)[]>([])
  const id = useId()

  const selectedOption = options.find((opt) => opt.value === value) || options[0]
  const isDefaultOrEmpty = value === "" || value === options[0]?.value
  const isFullWidth = className.includes("w-full")

  useEffect(() => {
    if (!open) return
    const closeOutside = (event: Event) => {
      if (event.target instanceof Node && !root.current?.contains(event.target)) {
        setOpen(false)
      }
    }
    document.addEventListener("pointerdown", closeOutside)
    document.addEventListener("focusin", closeOutside)
    return () => {
      document.removeEventListener("pointerdown", closeOutside)
      document.removeEventListener("focusin", closeOutside)
    }
  }, [open])

  const handleSelect = (val: T) => {
    onChange(val)
    setOpen(false)
    trigger.current?.focus()
  }

  return (
    <div ref={root} className={`relative ${isFullWidth ? "block w-full" : "inline-block shrink-0"} ${className}`}>
      <button
        ref={trigger}
        type="button"
        disabled={disabled}
        aria-label={ariaLabel}
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? id : undefined}
        onClick={() => setOpen(!open)}
        onKeyDown={(e) => {
          if (e.key === "ArrowDown" || e.key === "ArrowUp") {
            e.preventDefault()
            setOpen(true)
          }
        }}
        className={`inline-flex h-10 ${
          isFullWidth ? "w-full" : ""
        } items-center justify-between gap-2.5 rounded-lg border px-3.5 text-sm font-medium transition-all duration-150 cursor-pointer select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#2563EB]/25 ${
          open
            ? "border-[#2563EB] bg-white text-[#0F172A] ring-2 ring-[#2563EB]/15 shadow-xs"
            : !isDefaultOrEmpty
              ? "border-[#93C5FD] bg-[#EFF6FF] text-[#1D4ED8] font-semibold hover:bg-[#DBEAFE]/80 shadow-2xs"
              : "border-[#E2E8F0] bg-white text-[#1E293B] hover:border-[#CBD5E1] hover:bg-[#F8FAFC]"
        }`}
      >
        <span className="flex min-w-0 items-center gap-2">
          {icon && <span className="shrink-0 text-[#64748B]">{icon}</span>}
          {selectedOption?.dotColor && (
            <span className={`size-2 shrink-0 rounded-full ${selectedOption.dotColor}`} />
          )}
          <span className="truncate">
            {selectedOption?.label || placeholder || "Chọn…"}
          </span>
        </span>
        <svg
          viewBox="0 0 20 20"
          className={`size-4 shrink-0 transition-transform duration-200 ${
            open ? "rotate-180 text-[#2563EB]" : "text-[#64748B]"
          }`}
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

      {open && (
        <div
          id={id}
          role="listbox"
          aria-label={ariaLabel}
          className={`absolute ${
            align === "right" ? "right-0" : "left-0"
          } top-full mt-1.5 z-50 ${
            menuWidth || (isFullWidth ? "w-full" : "min-w-[210px]")
          } rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xl shadow-slate-900/10 ring-1 ring-black/5 animate-in fade-in zoom-in-95 duration-100`}
          onKeyDown={(e) => {
            if (e.key === "Escape") {
              e.preventDefault()
              setOpen(false)
              trigger.current?.focus()
            }
          }}
        >
          {options.map((option, idx) => {
            const isSelected = value === option.value
            return (
              <button
                key={option.value}
                ref={(el) => {
                  items.current[idx] = el
                }}
                type="button"
                role="option"
                aria-selected={isSelected}
                onClick={() => handleSelect(option.value)}
                className={`flex w-full items-center justify-between gap-3 rounded-lg px-3 py-2 text-left text-sm transition-colors cursor-pointer outline-none ${
                  isSelected
                    ? "bg-[#EFF6FF] text-[#1D4ED8] font-semibold"
                    : "text-[#334155] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                }`}
              >
                <div className="flex min-w-0 flex-1 items-center gap-2.5">
                  {option.dotColor && (
                    <span className={`size-2 shrink-0 rounded-full ${option.dotColor}`} />
                  )}
                  {option.icon && (
                    <span className="shrink-0 text-[#64748B]">{option.icon}</span>
                  )}
                  <span className="truncate">{option.label}</span>
                  {option.badge && <span className="shrink-0">{option.badge}</span>}
                </div>
                {isSelected && (
                  <svg
                    viewBox="0 0 20 20"
                    className="size-4 shrink-0 text-[#2563EB]"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="2.2"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    aria-hidden="true"
                  >
                    <path d="m5 10 3.5 3.5 6.5-7" />
                  </svg>
                )}
              </button>
            )
          })}
        </div>
      )}
    </div>
  )
}
