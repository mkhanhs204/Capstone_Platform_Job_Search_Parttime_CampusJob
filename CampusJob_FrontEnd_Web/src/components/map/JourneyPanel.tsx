import type { ReactNode } from "react"

export type JourneyStep = "form" | "results" | "route" | "second"

const TITLES: Record<JourneyStep, string> = {
  form: "Đi có kịp không?",
  results: "Ca bạn tới kịp",
  route: "Đường đi",
  second: "Tìm ca 2 cùng ngày",
}

export interface JourneyPanelProps {
  step: JourneyStep
  topInsetClassName: string
  bottomInsetClassName: string
  onBack?: () => void
  onClose: () => void
  onReset?: () => void
  children: ReactNode
}

/** Một bảng duy nhất cho cả hành trình: bên trái trên màn rộng, ngăn dưới trên điện thoại. */
export function JourneyPanel({
  step,
  topInsetClassName,
  bottomInsetClassName,
  onBack,
  onClose,
  onReset,
  children,
}: JourneyPanelProps) {
  const onRoute = step === "route" || step === "second"
  const button = "grid size-8 shrink-0 cursor-pointer place-items-center rounded-full border border-slate-200 bg-white text-sm font-bold text-slate-600 hover:bg-slate-100"

  return (
    <div
      className={`pointer-events-none fixed inset-x-2 z-39 flex items-end md:absolute md:right-auto md:left-3.5 md:items-start ${topInsetClassName} ${bottomInsetClassName}`}
    >
      <aside
        data-testid="journey-panel"
        data-step={step}
        aria-label="Đi có kịp không?"
        className="pointer-events-auto flex max-h-[62%] w-full flex-col overflow-hidden rounded-2xl border border-slate-200/90 bg-white/98 text-xs text-slate-700 shadow-2xl backdrop-blur-md md:max-h-full md:w-96"
      >
        <div className="flex shrink-0 items-center gap-2 border-b border-slate-100 bg-gradient-to-r from-[#f4f8ff] to-white px-3 py-2">
          {onBack && (
            <button type="button" data-testid="journey-panel-back" aria-label="Quay lại bước trước" onClick={onBack} className={button}>
              ‹
            </button>
          )}
          <div className="min-w-0 flex-1">
            <h3 className="truncate text-[13px] font-extrabold text-slate-900">{TITLES[step]}</h3>
            <p className="truncate text-[10.5px] font-medium text-slate-500">🛵 Tính cho xe máy · Không lưu vị trí</p>
          </div>
          {onReset && (
            <button
              type="button"
              data-testid="journey-panel-reset"
              onClick={onReset}
              className="cursor-pointer rounded-lg border border-slate-200 bg-white px-2 py-1 text-[10.5px] font-bold text-slate-600 hover:bg-slate-100"
            >
              Đặt lại
            </button>
          )}
          <button
            type="button"
            data-testid={onRoute ? "journey-route-close" : "journey-planner-close"}
            aria-label="Đóng bảng Đi có kịp không?"
            onClick={onClose}
            className={button}
          >
            ✕
          </button>
        </div>
        {children}
      </aside>
    </div>
  )
}
