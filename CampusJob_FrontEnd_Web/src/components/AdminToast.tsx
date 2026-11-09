import { useEffect, useState } from "react"

export interface AdminToastDetail {
  message: string
  type?: "success" | "error" | "info"
  action?: {
    label: string
    onAction: () => void
  }
}

export function showAdminToast(
  message: string,
  type: "success" | "error" | "info" = "success",
  action?: { label: string; onAction: () => void }
) {
  if (!message) return
  window.dispatchEvent(
    new CustomEvent<AdminToastDetail>("cjs-admin-toast", {
      detail: { message, type, action },
    })
  )
}

function calcToastDuration(text: string) {
  if (!text) return { totalMs: 2500, fadeStartMs: 2000 }
  const calculated = 1800 + text.trim().length * 40
  const totalMs = Math.max(2500, Math.min(6500, calculated))
  const fadeStartMs = Math.max(2000, totalMs - 500)
  return { totalMs, fadeStartMs }
}

export function AdminToast() {
  const [current, setCurrent] = useState<AdminToastDetail | null>(null)
  const [fading, setFading] = useState(false)

  useEffect(() => {
    const handler = (e: Event) => {
      const customEvent = e as CustomEvent<AdminToastDetail>
      if (customEvent.detail && customEvent.detail.message) {
        setCurrent(customEvent.detail)
        setFading(false)
      }
    }

    window.addEventListener("cjs-admin-toast", handler)
    return () => {
      window.removeEventListener("cjs-admin-toast", handler)
    }
  }, [])

  useEffect(() => {
    if (!current) {
      setFading(false)
      return
    }

    setFading(false)
    const { totalMs, fadeStartMs } = calcToastDuration(current.message)

    const fadeTimer = setTimeout(() => {
      setFading(true)
    }, fadeStartMs)

    const clearTimer = setTimeout(() => {
      setCurrent(null)
      setFading(false)
    }, totalMs)

    return () => {
      clearTimeout(fadeTimer)
      clearTimeout(clearTimer)
    }
  }, [current])

  if (!current) return null

  const isError = current.type === "error"

  return (
    <div className="fixed top-6 left-1/2 -translate-x-1/2 z-[9999] flex flex-col items-center gap-2 pointer-events-none px-4 max-w-md w-full">
      <div
        role={isError ? "alert" : "status"}
        className={`pointer-events-auto flex w-auto max-w-full items-center gap-3 rounded-2xl border bg-white/95 px-5 py-3 text-sm font-semibold shadow-2xl backdrop-blur-md transition-all duration-500 ${
          isError
            ? "border-rose-200/90 text-rose-900"
            : "border-emerald-200/90 text-emerald-900"
        } ${
          fading
            ? "opacity-0 -translate-y-3 scale-95"
            : "opacity-100 translate-y-0 scale-100 animate-in fade-in slide-in-from-top-4"
        }`}
      >
        <span
          className={`grid size-6 place-items-center rounded-full shrink-0 ${
            isError
              ? "bg-rose-100 text-rose-600"
              : "bg-emerald-100 text-emerald-600"
          }`}
        >
          {isError ? (
            <svg viewBox="0 0 20 20" className="size-4" fill="currentColor">
              <path
                fillRule="evenodd"
                d="M10 18a8 8 0 100-16 8 8 0 000 16zM8.707 7.293a1 1 0 00-1.414 1.414L8.586 10l-1.293 1.293a1 1 0 101.414 1.414L10 11.414l1.293 1.293a1 1 0 001.414-1.414L11.414 10l1.293-1.293a1 1 0 00-1.414-1.414L10 8.586 8.707 7.293z"
                clipRule="evenodd"
              />
            </svg>
          ) : (
            <svg viewBox="0 0 20 20" className="size-4" fill="currentColor">
              <path
                fillRule="evenodd"
                d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z"
                clipRule="evenodd"
              />
            </svg>
          )}
        </span>

        <span className="leading-snug">{current.message}</span>

        {current.action && (
          <button
            type="button"
            onClick={() => {
              current.action?.onAction()
              setCurrent(null)
            }}
            className="ml-1 text-xs font-bold underline underline-offset-2 hover:opacity-80 cursor-pointer"
          >
            {current.action.label}
          </button>
        )}

        <button
          type="button"
          aria-label="Đóng thông báo"
          onClick={() => {
            setFading(true)
            setTimeout(() => setCurrent(null), 300)
          }}
          className="ml-1 text-xs text-ink-soft hover:text-ink cursor-pointer"
        >
          ✕
        </button>
      </div>
    </div>
  )
}
