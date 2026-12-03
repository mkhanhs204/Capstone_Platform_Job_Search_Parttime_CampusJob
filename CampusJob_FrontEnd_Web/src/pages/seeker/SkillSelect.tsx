import { useEffect, useId, useLayoutEffect, useRef, useState, type KeyboardEvent } from "react"
import SearchClearButton from "../../components/SearchClearButton"
import { foldVi } from "../../utils/viText"

interface SkillOption<Value extends string> {
  value: Value
  label: string
  description?: string | null
  dotClassName?: string
}

interface SkillSelectProps<Value extends string> {
  value: Value
  options: readonly SkillOption<Value>[]
  onChange: (value: Value) => void
  ariaLabel: string
  label?: string
  searchLabel: string
  placeholder?: string
  disabled?: boolean
  className: string
  minPopupWidth?: number
}

export default function SkillSelect<Value extends string>({
  value,
  options,
  onChange,
  ariaLabel,
  label,
  searchLabel,
  placeholder,
  disabled = false,
  className,
  minPopupWidth = 200,
}: SkillSelectProps<Value>) {
  const id = useId()
  const popupId = `${id}-popup`
  const listId = `${id}-options`
  const trigger = useRef<HTMLButtonElement>(null)
  const popup = useRef<HTMLDivElement>(null)
  const search = useRef<HTMLInputElement>(null)
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState("")
  const [activeIndex, setActiveIndex] = useState(-1)

  const selected = options.find((option) => option.value === value)
  const searchText = foldVi(query)
  const filteredOptions = searchText
    ? options.filter((option) =>
        foldVi(`${option.label} ${option.description ?? ""}`).includes(searchText),
      )
    : options
  const activeOption = filteredOptions[activeIndex]
  const activeId = activeOption ? `${listId}-${activeIndex}` : undefined

  useLayoutEffect(() => {
    const button = trigger.current
    const panel = popup.current
    if (!open || !button || !panel) return

    const viewport = window.visualViewport
    const positionPopup = () => {
      const anchor = button.getBoundingClientRect()
      const inset = 12
      const gap = 8
      const maxHeight = 336
      const viewportLeft = viewport?.offsetLeft ?? 0
      const viewportTop = viewport?.offsetTop ?? 0
      const rightEdge = viewportLeft + (viewport?.width ?? document.documentElement.clientWidth) - inset
      const bottomEdge = viewportTop + (viewport?.height ?? window.innerHeight) - inset
      const topEdge = viewportTop + inset
      const width = Math.min(Math.max(anchor.width, minPopupWidth), rightEdge - viewportLeft - inset)
      const startBelow = Math.max(topEdge, anchor.bottom + gap)
      const endAbove = Math.min(bottomEdge, anchor.top - gap)
      const spaceBelow = bottomEdge - startBelow
      const spaceAbove = endAbove - topEdge
      const placeAbove = spaceBelow < maxHeight && spaceAbove > spaceBelow

      panel.style.width = `${width}px`
      panel.style.left = `${Math.max(viewportLeft + inset, Math.min(anchor.left, rightEdge - width))}px`
      panel.style.top = placeAbove ? "auto" : `${startBelow}px`
      panel.style.bottom = placeAbove ? `${window.innerHeight - endAbove}px` : "auto"
      panel.style.maxHeight = `${Math.min(maxHeight, placeAbove ? spaceAbove : spaceBelow)}px`
    }

    positionPopup()
    search.current?.focus({ preventScroll: true })
    window.addEventListener("resize", positionPopup)
    window.addEventListener("scroll", positionPopup, true)
    viewport?.addEventListener("resize", positionPopup)
    viewport?.addEventListener("scroll", positionPopup)
    return () => {
      window.removeEventListener("resize", positionPopup)
      window.removeEventListener("scroll", positionPopup, true)
      viewport?.removeEventListener("resize", positionPopup)
      viewport?.removeEventListener("scroll", positionPopup)
    }
  }, [open, minPopupWidth])

  useEffect(() => {
    if (open && activeId) {
      document.getElementById(activeId)?.scrollIntoView({ block: "nearest" })
    }
  }, [open, activeId])

  function updateQuery(nextQuery: string) {
    setQuery(nextQuery)
    setActiveIndex(0)
  }

  function choose(option: SkillOption<Value>) {
    if (trigger.current?.matches(":disabled")) return
    popup.current?.hidePopover()
    trigger.current?.focus({ preventScroll: true })
    if (option.value !== value) onChange(option.value)
  }

  function handleSearchKey(event: KeyboardEvent<HTMLInputElement>) {
    if (event.nativeEvent.isComposing) return
    if (event.key === "Enter") {
      event.preventDefault()
      if (activeOption) choose(activeOption)
    } else if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault()
      if (filteredOptions.length === 0) return
      if (event.key === "ArrowDown") {
        setActiveIndex((activeIndex + 1) % filteredOptions.length)
      } else {
        setActiveIndex(activeIndex > 0 ? activeIndex - 1 : filteredOptions.length - 1)
      }
    }
  }

  return (
    <div className="min-w-0">
      {label && (
        <label htmlFor={id} className="mb-1.5 block text-xs font-semibold text-ink-soft">
          {label}
        </label>
      )}
      <button
        ref={trigger}
        id={id}
        type="button"
        aria-label={ariaLabel}
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-controls={popupId}
        popoverTarget={popupId}
        disabled={disabled}
        onKeyDown={(event) => {
          if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return
          event.preventDefault()
          if (open) search.current?.focus()
          else event.currentTarget.click()
        }}
        className={`group flex max-w-full cursor-pointer items-center justify-between gap-2.5 border text-left transition-colors hover:border-brand/60 aria-expanded:border-brand aria-expanded:ring-2 aria-expanded:ring-brand/15 disabled:cursor-not-allowed disabled:opacity-60 ${className}`}
      >
        <span className="flex min-w-0 items-center gap-2">
          {selected?.dotClassName && (
            <span aria-hidden="true" className={`size-1.5 shrink-0 rounded-full ${selected.dotClassName}`} />
          )}
          <span className={`truncate ${selected ? "" : "text-ink-soft"}`}>
            {selected?.label ?? placeholder}
          </span>
        </span>
        <svg aria-hidden="true" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.8" className="size-4 shrink-0 text-ink-soft transition-transform group-aria-expanded:rotate-180 group-aria-expanded:text-brand">
          <path d="m5 7.5 5 5 5-5" strokeLinecap="round" strokeLinejoin="round" />
        </svg>
      </button>

      <div
        ref={popup}
        id={popupId}
        popover="auto"
        role="dialog"
        aria-label={ariaLabel}
        onToggle={(event) => {
          const nextOpen = event.newState === "open"
          setOpen(nextOpen)
          if (nextOpen) {
            setQuery("")
            setActiveIndex(options.findIndex((option) => option.value === value))
          }
        }}
        onBlur={(event) => {
          const nextFocus = event.relatedTarget
          if (nextFocus && nextFocus !== trigger.current && !event.currentTarget.contains(nextFocus)) {
            event.currentTarget.hidePopover()
          }
        }}
        className={`fixed inset-auto m-0 flex-col overflow-hidden rounded-2xl border border-rule bg-white p-0 shadow-[0_18px_48px_-16px_rgba(10,26,74,.35)] open:flex ${open ? "" : "invisible"}`}
      >
        <div className="shrink-0 border-b border-rule/70 p-2.5">
          <div className="relative">
            <svg aria-hidden="true" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.7" className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-ink-soft">
              <circle cx="8.5" cy="8.5" r="4.75" />
              <path d="m12 12 3.5 3.5" strokeLinecap="round" />
            </svg>
            <input
              ref={search}
              type="text"
              role="combobox"
              aria-label={searchLabel}
              aria-autocomplete="list"
              aria-expanded={open}
              aria-controls={listId}
              aria-activedescendant={activeId}
              placeholder={`${searchLabel}…`}
              value={query}
              onChange={(event) => updateQuery(event.target.value)}
              onKeyDown={handleSearchKey}
              autoComplete="off"
              className="h-10 w-full rounded-xl border border-rule bg-snow py-2 pr-10 pl-9 text-sm text-navy outline-none placeholder:text-ink-soft focus:border-brand focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-brand"
            />
            {query && (
              <SearchClearButton
                label="Xóa từ khóa tìm kiếm"
                onClear={() => {
                  updateQuery("")
                  search.current?.focus()
                }}
              />
            )}
          </div>
        </div>

        <div id={listId} role="listbox" aria-label={ariaLabel} className="min-h-0 overflow-y-auto overscroll-contain p-1.5">
          {filteredOptions.map((option, index) => (
            <button
              key={option.value}
              id={`${listId}-${index}`}
              type="button"
              role="option"
              aria-selected={option.value === value}
              tabIndex={-1}
              onClick={() => choose(option)}
              className={`flex w-full cursor-pointer items-start gap-2.5 rounded-xl px-3 py-2.5 text-left text-sm transition-colors aria-selected:bg-sky/55 ${index === activeIndex ? "bg-snow ring-1 ring-inset ring-brand/35" : "hover:bg-snow"}`}
            >
              {option.dotClassName && (
                <span aria-hidden="true" className={`mt-1.5 size-2 shrink-0 rounded-full ${option.dotClassName}`} />
              )}
              <span className="min-w-0 flex-1">
                <span className="block font-semibold wrap-anywhere text-navy">{option.label}</span>
                {option.description && (
                  <span className="mt-0.5 block text-xs leading-relaxed wrap-anywhere text-ink-soft">{option.description}</span>
                )}
              </span>
              {option.value === value && <span aria-hidden="true" className="shrink-0 font-bold text-brand">✓</span>}
            </button>
          ))}
        </div>
        {filteredOptions.length === 0 && (
          <p role="status" className="px-4 pt-1 pb-4 text-sm text-ink-soft">
            {searchText ? "Không tìm thấy kết quả phù hợp." : "Không có lựa chọn."}
          </p>
        )}
      </div>
    </div>
  )
}
