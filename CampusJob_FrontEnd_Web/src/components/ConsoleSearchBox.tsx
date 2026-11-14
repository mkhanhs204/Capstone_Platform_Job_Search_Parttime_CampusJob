import { useEffect, useId, useMemo, useRef, useState, type ReactNode } from "react"
import SearchClearButton from "./SearchClearButton"
import {
  filterConsoleSearchItems,
  type ConsoleSearchBaseItem,
} from "../utils/consoleSearch.ts"
import { navigate } from "../routing"

export interface ConsoleSearchItem extends ConsoleSearchBaseItem {
  icon?: ReactNode
}

export interface ConsoleSearchBoxProps {
  items: ConsoleSearchItem[]
  activeKey?: string
  placeholder?: string
  ariaLabel?: string
  onNavigate?: (href: string) => void
  className?: string
  inputClassName?: string
}

function isMacPlatform(): boolean {
  if (typeof navigator === "undefined") return false
  const ua =
    (navigator as Navigator & { userAgentData?: { platform?: string } }).userAgentData?.platform ||
    navigator.platform ||
    navigator.userAgent ||
    ""
  return /mac|iphone|ipad|ipod/i.test(ua)
}

export function buildConsolePortalItems(
  overrides?: Partial<Record<"home" | "jobs" | "community", string>>,
): ConsoleSearchItem[] {
  const strokeProps = {
    viewBox: "0 0 24 24",
    className: "size-[17px]",
    fill: "none",
    stroke: "currentColor",
    strokeWidth: 1.8,
    strokeLinecap: "round" as const,
    strokeLinejoin: "round" as const,
    "aria-hidden": true as const,
  }

  return [
    {
      key: "portal-home",
      label: "Trang chủ",
      href: overrides?.home ?? "#/home",
      description: "Cổng thông tin chính của CampusJob",
      keywords: ["home", "cong thong tin", "gioi thieu", "landing"],
      group: "portal",
      icon: (
        <svg {...strokeProps}>
          <path d="m3 9 9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z" />
          <polyline points="9 22 9 12 15 12 15 22" />
        </svg>
      ),
    },
    {
      key: "portal-jobs",
      label: "Tìm việc",
      href: overrides?.jobs ?? "#/jobs",
      description: "Danh sách việc làm bán thời gian công khai",
      keywords: ["viec lam", "tuyen dung", "jobs", "tim viec"],
      group: "portal",
      icon: (
        <svg {...strokeProps}>
          <rect x="2" y="7" width="20" height="14" rx="2" />
          <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
        </svg>
      ),
    },
    {
      key: "portal-community",
      label: "Cộng đồng",
      href: overrides?.community ?? "/community",
      description: "Bài viết, chia sẻ & thảo luận sinh viên",
      keywords: ["community", "bai viet", "dien dan", "cong dong"],
      group: "portal",
      icon: (
        <svg {...strokeProps}>
          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
        </svg>
      ),
    },
  ]
}

export default function ConsoleSearchBox({
  items,
  activeKey,
  placeholder = "Tìm chức năng...",
  ariaLabel = "Tìm nhanh chức năng trong console",
  onNavigate,
  className = "",
  inputClassName = "",
}: ConsoleSearchBoxProps) {
  const [query, setQuery] = useState("")
  const [open, setOpen] = useState(false)
  const [highlightedIndex, setHighlightedIndex] = useState(0)

  const rootRef = useRef<HTMLDivElement>(null)
  const inputRef = useRef<HTMLInputElement>(null)
  const optionRefs = useRef<Array<HTMLButtonElement | null>>([])
  const listboxId = useId()
  const isMac = useMemo(() => isMacPlatform(), [])

  const filteredItems = useMemo(
    () => filterConsoleSearchItems(items, query),
    [items, query],
  )

  const consoleItems = useMemo(
    () => filteredItems.filter((item) => item.group !== "portal"),
    [filteredItems],
  )
  const portalItems = useMemo(
    () => filteredItems.filter((item) => item.group === "portal"),
    [filteredItems],
  )
  const orderedItems = useMemo(
    () => [...consoleItems, ...portalItems],
    [consoleItems, portalItems],
  )

  useEffect(() => {
    setHighlightedIndex(0)
  }, [query])

  useEffect(() => {
    if (!open) return
    if (highlightedIndex >= orderedItems.length) {
      setHighlightedIndex(Math.max(0, orderedItems.length - 1))
    }
  }, [open, highlightedIndex, orderedItems.length])

  useEffect(() => {
    if (!open) return
    const target = optionRefs.current[highlightedIndex]
    target?.scrollIntoView({ block: "nearest" })
  }, [open, highlightedIndex])

  useEffect(() => {
    function handleGlobalKeyDown(event: KeyboardEvent) {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k") {
        const input = inputRef.current
        if (!input || input.offsetParent === null) return
        event.preventDefault()
        input.focus()
        input.select()
        setOpen(true)
      }
    }
    window.addEventListener("keydown", handleGlobalKeyDown)
    return () => window.removeEventListener("keydown", handleGlobalKeyDown)
  }, [])

  useEffect(() => {
    if (!open) return
    function handlePointerDown(event: MouseEvent) {
      if (rootRef.current && !rootRef.current.contains(event.target as Node)) {
        setOpen(false)
      }
    }
    function handleFocusIn(event: FocusEvent) {
      if (rootRef.current && !rootRef.current.contains(event.target as Node)) {
        setOpen(false)
      }
    }
    document.addEventListener("mousedown", handlePointerDown)
    document.addEventListener("focusin", handleFocusIn)
    return () => {
      document.removeEventListener("mousedown", handlePointerDown)
      document.removeEventListener("focusin", handleFocusIn)
    }
  }, [open])

  const selectItem = (item: ConsoleSearchItem) => {
    setOpen(false)
    setQuery("")
    inputRef.current?.blur()
    if (onNavigate) {
      onNavigate(item.href)
    } else {
      navigate(item.href)
    }
  }

  const handleSubmit = (event: React.FormEvent) => {
    event.preventDefault()
    const target = orderedItems[highlightedIndex] ?? orderedItems[0]
    if (target) {
      selectItem(target)
    } else {
      setOpen(true)
    }
  }

  const handleInputKeyDown = (event: React.KeyboardEvent<HTMLInputElement>) => {
    if (event.key === "ArrowDown") {
      event.preventDefault()
      if (!open) {
        setOpen(true)
        return
      }
      if (orderedItems.length > 0) {
        setHighlightedIndex((prev) => (prev + 1) % orderedItems.length)
      }
    } else if (event.key === "ArrowUp") {
      event.preventDefault()
      if (!open) {
        setOpen(true)
        return
      }
      if (orderedItems.length > 0) {
        setHighlightedIndex((prev) => (prev - 1 + orderedItems.length) % orderedItems.length)
      }
    } else if (event.key === "Escape") {
      if (open || query) {
        event.preventDefault()
        setOpen(false)
        inputRef.current?.blur()
      }
    }
  }

  const renderGroup = (
    heading: string,
    groupItems: ConsoleSearchItem[],
    startIndex: number,
    showCount = false,
  ) => {
    if (groupItems.length === 0) return null
    return (
      <div className={startIndex > 0 ? "border-t border-slate-100 pt-2" : undefined}>
        <div className="flex items-center justify-between px-2.5 pb-1 pt-0.5 text-[11px] font-bold uppercase tracking-wider text-slate-400">
          <span>{heading}</span>
          {showCount && query.trim() && (
            <span className="font-semibold normal-case tracking-normal text-slate-500">
              {orderedItems.length} kết quả
            </span>
          )}
        </div>
        <div className="space-y-0.5">
          {groupItems.map((item, offset) => {
            const flatIndex = startIndex + offset
            const isHighlighted = flatIndex === highlightedIndex
            const isCurrent = item.key === activeKey

            return (
              <button
                key={item.key}
                ref={(el) => {
                  optionRefs.current[flatIndex] = el
                }}
                id={`${listboxId}-${item.key}`}
                type="button"
                role="option"
                aria-selected={isHighlighted}
                onMouseEnter={() => setHighlightedIndex(flatIndex)}
                onClick={() => selectItem(item)}
                className={`flex w-full cursor-pointer items-center gap-3 rounded-xl px-2.5 py-2 text-left transition-colors ${
                  isHighlighted ? "bg-blue-50/90 text-slate-900" : "text-slate-700 hover:bg-slate-50"
                }`}
              >
                <span
                  className={`grid size-8 shrink-0 place-items-center rounded-lg transition-colors ${
                    isHighlighted
                      ? "bg-brand text-white shadow-xs"
                      : isCurrent
                        ? "bg-blue-50 text-brand ring-1 ring-blue-200/70"
                        : "bg-slate-100 text-slate-500"
                  }`}
                >
                  {item.icon ?? (
                    <svg
                      viewBox="0 0 24 24"
                      className="size-4"
                      fill="none"
                      stroke="currentColor"
                      strokeWidth="1.8"
                      strokeLinecap="round"
                      strokeLinejoin="round"
                      aria-hidden="true"
                    >
                      <circle cx="12" cy="12" r="4" />
                    </svg>
                  )}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-[13px] font-semibold text-slate-900">
                    {item.label}
                  </span>
                  {item.description && (
                    <span className="block truncate text-[11px] text-slate-500">
                      {item.description}
                    </span>
                  )}
                </span>
                {isCurrent ? (
                  <span className="shrink-0 rounded-full bg-emerald-50 px-2 py-0.5 text-[10px] font-semibold text-emerald-700 ring-1 ring-emerald-200/80">
                    Đang mở
                  </span>
                ) : isHighlighted ? (
                  <kbd className="shrink-0 rounded border border-blue-200 bg-white px-1.5 py-0.5 text-[10px] font-semibold text-brand">
                    ↵
                  </kbd>
                ) : null}
              </button>
            )
          })}
        </div>
      </div>
    )
  }

  return (
    <div ref={rootRef} className={`relative hidden sm:block ${className}`}>
      <form onSubmit={handleSubmit} className="relative">
        <span
          className={`pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 transition-colors ${
            open ? "text-brand" : "text-slate-400"
          }`}
        >
          <svg
            viewBox="0 0 24 24"
            className="size-4"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
            aria-hidden="true"
          >
            <circle cx="11" cy="11" r="7" />
            <path d="m20 20-3.5-3.5" />
          </svg>
        </span>

        <input
          ref={inputRef}
          type="text"
          role="combobox"
          autoComplete="off"
          spellCheck={false}
          aria-label={ariaLabel}
          aria-expanded={open}
          aria-autocomplete="list"
          aria-controls={open ? listboxId : undefined}
          aria-activedescendant={
            open && orderedItems[highlightedIndex]
              ? `${listboxId}-${orderedItems[highlightedIndex].key}`
              : undefined
          }
          maxLength={80}
          value={query}
          onChange={(e) => {
            setQuery(e.target.value)
            if (!open) setOpen(true)
          }}
          onFocus={() => setOpen(true)}
          onClick={() => setOpen(true)}
          onKeyDown={handleInputKeyDown}
          placeholder={placeholder}
          className={`h-10 w-52 rounded-full border border-slate-200 bg-slate-50/90 pl-10 text-sm text-slate-900 placeholder:text-slate-400 transition-all focus:border-brand focus:bg-white focus:outline-none focus:ring-3 focus:ring-brand/15 lg:w-60 xl:w-64 ${
            query ? "pr-10" : "pr-16"
          } ${inputClassName}`}
        />

        {query ? (
          <SearchClearButton
            label="Xóa từ khóa tìm kiếm"
            onClear={() => {
              setQuery("")
              setOpen(true)
              inputRef.current?.focus()
            }}
          />
        ) : (
          <button
            type="button"
            tabIndex={-1}
            title={`Mở tìm kiếm nhanh (${isMac ? "⌘K" : "Ctrl+K"})`}
            onClick={() => {
              inputRef.current?.focus()
              setOpen(true)
            }}
            className="absolute right-2.5 top-1/2 -translate-y-1/2 cursor-pointer rounded-md border border-slate-200 bg-white px-1.5 py-0.5 text-[10px] font-semibold text-slate-500 transition-colors hover:border-slate-300 hover:text-slate-700"
          >
            {isMac ? "⌘K" : "Ctrl K"}
          </button>
        )}
      </form>

      {open && (
        <div
          id={listboxId}
          role="listbox"
          aria-label="Danh sách chức năng điều hướng nhanh"
          className="absolute right-0 top-full z-50 mt-2 w-[340px] overflow-hidden rounded-2xl border border-slate-200/90 bg-white shadow-[0_22px_50px_-14px_rgba(15,23,42,0.22)] sm:w-[376px]"
        >
          <div className="max-h-[min(430px,calc(100vh-7.5rem))] space-y-2 overflow-y-auto p-2">
            {orderedItems.length > 0 ? (
              <>
                {renderGroup("Chức năng console", consoleItems, 0, true)}
                {renderGroup("Cổng thông tin", portalItems, consoleItems.length, consoleItems.length === 0)}
              </>
            ) : (
              <div className="px-4 py-7 text-center">
                <div className="mx-auto mb-2.5 grid size-10 place-items-center rounded-full bg-slate-100 text-slate-400">
                  <svg
                    viewBox="0 0 24 24"
                    className="size-5"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="1.8"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    aria-hidden="true"
                  >
                    <circle cx="11" cy="11" r="7" />
                    <path d="m20 20-3.5-3.5" />
                  </svg>
                </div>
                <p className="text-sm font-semibold text-slate-800">
                  Không tìm thấy chức năng phù hợp
                </p>
                <p className="mt-1 text-xs text-slate-500">
                  Thử tìm theo tên trang hoặc từ khóa liên quan (không cần dấu).
                </p>
                <button
                  type="button"
                  onClick={() => {
                    setQuery("")
                    inputRef.current?.focus()
                  }}
                  className="mt-3 inline-flex cursor-pointer items-center rounded-full border border-slate-200 bg-slate-50 px-3 py-1 text-xs font-semibold text-slate-700 transition-colors hover:bg-slate-100"
                >
                  Xóa bộ lọc
                </button>
              </div>
            )}
          </div>

          <div className="flex items-center justify-between border-t border-slate-100 bg-slate-50/80 px-3.5 py-2 text-[11px] text-slate-500">
            <span className="flex items-center gap-2">
              <span className="inline-flex items-center gap-1">
                <kbd className="rounded border border-slate-200 bg-white px-1 py-0.5 text-[10px] font-semibold text-slate-600">
                  ↑↓
                </kbd>
                Chọn
              </span>
              <span className="inline-flex items-center gap-1">
                <kbd className="rounded border border-slate-200 bg-white px-1 py-0.5 text-[10px] font-semibold text-slate-600">
                  ↵
                </kbd>
                Mở trang
              </span>
            </span>
            <span className="inline-flex items-center gap-1">
              <kbd className="rounded border border-slate-200 bg-white px-1 py-0.5 text-[10px] font-semibold text-slate-600">
                Esc
              </kbd>
              Đóng
            </span>
          </div>
        </div>
      )}
    </div>
  )
}
