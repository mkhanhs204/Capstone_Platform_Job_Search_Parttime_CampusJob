import { useEffect, useMemo, useRef, useState } from "react"

export interface SelectOption {
  value: string
  label: string
}

interface CustomSelectDropdownProps {
  value: string
  options: SelectOption[]
  onChange: (value: string) => void
  ariaLabel?: string
  placeholder?: string
  disabled?: boolean
  searchable?: boolean
  searchPlaceholder?: string
  buttonClassName?: string
  menuWidthClassName?: string
  align?: "left" | "right"
  dataTestId?: string
  onBeforeOpen?: () => void
}

interface MenuCoords {
  top?: number
  bottom?: number
  left: number
  minWidth: number
}

/**
 * Custom rounded select dropdown styled for map search & filter controls.
 * Uses fixed viewport coordinates so menus are never clipped by overflow-x/y containers inside <dialog>.
 */
export function CustomSelectDropdown({
  value,
  options,
  onChange,
  ariaLabel,
  placeholder = "Chọn…",
  disabled = false,
  searchable = false,
  searchPlaceholder = "Tìm nhanh…",
  buttonClassName = "",
  menuWidthClassName = "w-56",
  align = "left",
  dataTestId,
  onBeforeOpen,
}: CustomSelectDropdownProps) {
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState("")
  const [coords, setCoords] = useState<MenuCoords | null>(null)
  const triggerRef = useRef<HTMLButtonElement | null>(null)
  const menuRef = useRef<HTMLDivElement | null>(null)
  const searchInputRef = useRef<HTMLInputElement | null>(null)
  const activeOptionRef = useRef<HTMLButtonElement | null>(null)

  const selectedOption = useMemo(
    () => options.find((opt) => opt.value === value) ?? null,
    [options, value],
  )

  const filteredOptions = useMemo(() => {
    const q = query.trim().toLowerCase()
    if (!q) return options
    return options.filter((opt) => opt.label.toLowerCase().includes(q))
  }, [options, query])

  const updatePosition = () => {
    const btn = triggerRef.current
    if (!btn) return
    const rect = btn.getBoundingClientRect()
    const spaceBelow = window.innerHeight - rect.bottom
    const openUpward = spaceBelow < 240 && rect.top > 240
    const estimatedWidth = Math.max(rect.width, 210)
    let left = align === "right" ? rect.right - estimatedWidth : rect.left
    left = Math.max(12, Math.min(left, window.innerWidth - estimatedWidth - 12))

    if (openUpward) {
      setCoords({
        bottom: window.innerHeight - rect.top + 6,
        left,
        minWidth: rect.width,
      })
    } else {
      setCoords({
        top: rect.bottom + 6,
        left,
        minWidth: rect.width,
      })
    }
  }

  useEffect(() => {
    if (!open) return

    updatePosition()

    const onPointerDown = (e: PointerEvent) => {
      const target = e.target as Node | null
      if (
        target &&
        !triggerRef.current?.contains(target) &&
        !menuRef.current?.contains(target)
      ) {
        setOpen(false)
      }
    }

    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.preventDefault()
        e.stopPropagation()
        setOpen(false)
        triggerRef.current?.focus()
      }
    }

    const onScrollOrResize = () => updatePosition()

    document.addEventListener("pointerdown", onPointerDown)
    window.addEventListener("keydown", onKeyDown, true)
    window.addEventListener("resize", onScrollOrResize)
    window.addEventListener("scroll", onScrollOrResize, true)

    const rafId = window.requestAnimationFrame(() => {
      if (searchable) {
        searchInputRef.current?.focus()
      } else {
        activeOptionRef.current?.scrollIntoView({ block: "nearest" })
      }
    })

    return () => {
      window.cancelAnimationFrame(rafId)
      document.removeEventListener("pointerdown", onPointerDown)
      window.removeEventListener("keydown", onKeyDown, true)
      window.removeEventListener("resize", onScrollOrResize)
      window.removeEventListener("scroll", onScrollOrResize, true)
    }
  }, [open, searchable])

  const handleToggle = () => {
    if (disabled) return
    if (!open) {
      onBeforeOpen?.()
      setQuery("")
      updatePosition()
      setOpen(true)
    } else {
      setOpen(false)
    }
  }

  return (
    <>
      <button
        ref={triggerRef}
        type="button"
        data-testid={dataTestId}
        aria-label={ariaLabel}
        aria-haspopup="listbox"
        aria-expanded={open}
        disabled={disabled}
        onClick={handleToggle}
        className={`inline-flex items-center justify-between gap-1.5 transition cursor-pointer disabled:cursor-not-allowed disabled:opacity-50 ${buttonClassName}`}
      >
        <span className="truncate">{selectedOption ? selectedOption.label : placeholder}</span>
        <svg
          viewBox="0 0 20 20"
          aria-hidden="true"
          className={`size-4 shrink-0 text-slate-500 transition-transform duration-150 ${
            open ? "rotate-180 text-[#1847c6]" : ""
          }`}
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
        >
          <path d="m6 8 4 4 4-4" />
        </svg>
      </button>

      {open && coords && (
        <div
          ref={menuRef}
          role="listbox"
          aria-label={ariaLabel}
          style={{
            position: "fixed",
            top: coords.top,
            bottom: coords.bottom,
            left: coords.left,
            minWidth: coords.minWidth,
          }}
          className={`z-[90] overflow-hidden rounded-2xl border border-slate-200/90 bg-white shadow-[0_18px_42px_-12px_rgba(15,23,42,0.24)] ring-1 ring-slate-900/5 ${menuWidthClassName}`}
        >
          {searchable && (
            <div className="border-b border-slate-100 p-2">
              <div className="flex h-8.5 items-center gap-1.5 rounded-xl border border-slate-200 bg-slate-50 px-2.5 focus-within:border-[#1847c6] focus-within:bg-white">
                <svg
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                  className="size-3.5 shrink-0 text-slate-400"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                >
                  <circle cx="11" cy="11" r="7.5" />
                  <path d="m20 20-3.8-3.8" />
                </svg>
                <input
                  ref={searchInputRef}
                  type="text"
                  value={query}
                  onChange={(e) => setQuery(e.target.value)}
                  placeholder={searchPlaceholder}
                  className="h-full w-full min-w-0 bg-transparent text-xs font-medium text-slate-800 outline-none placeholder:text-slate-400"
                />
                {query && (
                  <button
                    type="button"
                    onClick={() => setQuery("")}
                    aria-label="Xóa tìm kiếm"
                    className="grid size-4.5 shrink-0 place-items-center rounded-full bg-slate-200 text-[10px] font-bold text-slate-600 hover:bg-slate-300 cursor-pointer"
                  >
                    ×
                  </button>
                )}
              </div>
            </div>
          )}

          <div className="max-h-68 overflow-y-auto p-1.5 [scrollbar-width:thin] [scrollbar-color:#cbd5e1_transparent]">
            {filteredOptions.length === 0 ? (
              <p className="px-3 py-4 text-center text-xs text-slate-400">
                Không tìm thấy lựa chọn phù hợp
              </p>
            ) : (
              filteredOptions.map((opt) => {
                const isSelected = opt.value === value
                return (
                  <button
                    key={opt.value}
                    ref={isSelected ? activeOptionRef : undefined}
                    type="button"
                    role="option"
                    aria-selected={isSelected}
                    onClick={() => {
                      onChange(opt.value)
                      setOpen(false)
                    }}
                    className={`flex w-full items-center justify-between gap-2 rounded-xl px-3 py-2 text-left text-xs transition cursor-pointer ${
                      isSelected
                        ? "bg-[#eef4ff] font-bold text-[#1847c6]"
                        : "font-medium text-slate-700 hover:bg-slate-100 hover:text-slate-900"
                    }`}
                  >
                    <span className="truncate">{opt.label}</span>
                    {isSelected && (
                      <svg
                        viewBox="0 0 20 20"
                        aria-hidden="true"
                        className="size-4 shrink-0 text-[#1847c6]"
                        fill="none"
                        stroke="currentColor"
                        strokeWidth="2.4"
                        strokeLinecap="round"
                        strokeLinejoin="round"
                      >
                        <path d="m5 10.5 3.2 3.2L15 7" />
                      </svg>
                    )}
                  </button>
                )
              })
            )}
          </div>
        </div>
      )}
    </>
  )
}
