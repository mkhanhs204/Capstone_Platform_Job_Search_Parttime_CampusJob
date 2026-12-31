import { useEffect, useState, type ReactNode } from "react"
import {
  formatDistanceMetersVi,
  formatLocalTimeHHmm,
  formatShiftSpanHHmm,
  formatShortDateDdMm,
  getJourneyVerdictMeta,
  type JourneyRouteLegDto,
  type JourneyRouteOptionDto,
  type PlanJourneyRouteRequest,
  type PlanJourneyRouteResponse,
} from "../../api/journeys"
import type { JourneyRouteStatus } from "./useJourneyRoutePlan"

export interface JourneyRoutePanelProps {
  status: JourneyRouteStatus
  plan: PlanJourneyRouteResponse | null
  error: string | null
  request: PlanJourneyRouteRequest | null
  selected: Record<string, string>
  /** "chain": chỉ phần nối sang ca 2, dùng dưới danh sách ca 2. */
  view?: "all" | "chain"
  /** Tên điểm xuất phát đang dùng, để ứng viên nhận ra khi điểm mặc định không đúng ý. */
  originLabel?: string | null
  /** Điều thời khóa biểu cho biết về ca đang xem. */
  scheduleNote?: string | null
  scheduleConflict?: boolean
  departTime: string
  onChangeDepartTime: (time: string) => void
  /** Chưa biết giờ rảnh cho ca này nên phải hỏi trước khi tính. */
  askDepart?: { title: string; shiftText: string } | null
  /** Nội dung chọn ca, hiện khi một việc có nhiều ca và chưa chọn ca nào. */
  chooser?: { title: string; content: ReactNode } | null
  /** Phần "làm thêm một ca", nằm cuối panel. */
  secondShiftSlot?: ReactNode
  onChangeOrigin?: () => void
  onSelectRoute: (kind: string, routeId: string) => void
  onRetry: () => void
}

const FALLBACK_TEXT: Record<string, string> = {
  NOT_CONFIGURED: "Hệ thống chưa bật dự báo giao thông.",
  DAILY_LIMIT: "Hôm nay đã hết lượt dự báo giao thông.",
  PROVIDER_ERROR: "Chưa lấy được dự báo giao thông.",
}

const distanceText = (meters: number) => formatDistanceMetersVi(meters).replace(".", ",")

/** Chặng nối hai điểm cùng một chỗ: không có gì để đi, cũng không cần dự báo. */
const isSamePlace = (route: JourneyRouteOptionDto) => route.durationMin === 0 && route.distanceMeters === 0

const pickRoute = (leg: JourneyRouteLegDto | undefined, selected: Record<string, string>) =>
  leg?.routes.find((item) => item.routeId === selected[leg.kind]) ?? leg?.routes[0]

export default function JourneyRoutePanel({
  status,
  plan,
  error,
  request,
  selected,
  view = "all",
  originLabel,
  scheduleNote,
  scheduleConflict = false,
  departTime,
  onChangeDepartTime,
  askDepart,
  chooser,
  secondShiftSlot,
  onChangeOrigin,
  onSelectRoute,
  onRetry,
}: JourneyRoutePanelProps) {
  const asking = status === "idle" && Boolean(askDepart)
  const choosing = status === "idle" && !asking && Boolean(chooser)
  if (!asking && !choosing && (status === "idle" || !request)) return null

  const shift = plan?.shift
  const toShift = plan?.legs.find((leg) => leg.kind === "TO_SHIFT")
  const afterShift = plan?.legs.find((leg) => leg.kind === "AFTER_SHIFT")
  const toMidStop = plan?.legs.find((leg) => leg.kind === "TO_MID_STOP")
  const between = plan?.legs.find((leg) => leg.kind === "BETWEEN_SHIFTS" || leg.kind === "FROM_MID_STOP")
  const stopName = request?.secondShift?.midStop?.place === "HOME" ? "nhà" : "trường"
  const toSchool = plan?.afterShift?.direction === "home-to-school"
  const chain = view === "chain"

  return (
    <section
      data-testid="journey-route-panel"
      aria-label="Đường đi đến nơi làm"
      aria-busy={status === "loading"}
      className={chain ? "pt-1" : "min-h-0 flex-1 overflow-y-auto p-3 text-xs text-slate-700"}
    >
      {!chain && (<>
        <div className="flex items-start justify-between gap-2">
          <div className="min-w-0">
            <h3 className="text-sm font-extrabold text-slate-900">{plan?.title || askDepart?.title || chooser?.title || "Đường đi"}</h3>
            {plan?.companyName && <p className="truncate font-medium text-slate-500">{plan.companyName}</p>}
            {shift && (
              <p className="mt-0.5 font-semibold">
                Ca {formatShiftSpanHHmm(formatLocalTimeHHmm(shift.startLocal), formatLocalTimeHHmm(shift.endLocal))} ·{" "}
                {formatShortDateDdMm(shift.workDate)}
                {shift.isOvernight && " · qua đêm"}
              </p>
            )}
          </div>
        </div>

        {originLabel && (
          <p className="mt-1 flex items-center justify-between gap-2">
            <span className="min-w-0 truncate">
              Đi từ: <strong className="text-slate-900">{originLabel}</strong>
            </span>
            {onChangeOrigin && (
              <button
                type="button"
                data-testid="journey-route-change-origin"
                onClick={onChangeOrigin}
                className="shrink-0 cursor-pointer font-bold text-[#1847c6]"
              >
                Đổi
              </button>
            )}
          </p>
        )}

        {asking && (
          <div data-testid="journey-ask-depart" className="mt-2 space-y-1.5">
            <p className="font-semibold">{askDepart!.shiftText}</p>
            <p className="font-bold text-slate-900">Bạn rảnh và đi được từ mấy giờ?</p>
          </div>
        )}
        {!choosing && <DepartTimeForm value={asking ? "" : departTime} onSubmit={onChangeDepartTime} />}

        {scheduleNote && (
          <p
            data-testid="journey-schedule-note"
            className={`mt-1 font-semibold ${scheduleConflict ? "text-amber-700" : "text-slate-500"}`}
          >
            {scheduleNote}
          </p>
        )}

      </>)}

        {choosing && <div className="mt-2">{chooser!.content}</div>}
        {status === "loading" && <p className="mt-2 font-semibold">Đang tìm đường…</p>}
        {status === "error" && <Retry message={error ?? "Chưa tính được đường đi."} onRetry={onRetry} />}

        {status === "ready" && plan && plan.status !== "OK" && (
          <p className="mt-2 font-semibold">{plan.statusText}</p>
        )}

        {status === "ready" && plan && request && toShift && (
          <>
            {(afterShift || between) && <Timeline plan={plan} selected={selected} stopName={stopName} busyUntil={request.secondShift?.midStop?.busyTo} />}
            {!chain && (<>
            {(afterShift || between) && <h4 className="mt-2 font-extrabold text-slate-900">Đến chỗ làm</h4>}
            <LegProblem leg={toShift} onRetry={onRetry} />
            {toShift.status === "OK" && (
              <ToShiftLeg plan={plan} leg={toShift} request={request} selected={selected} onSelectRoute={onSelectRoute} />
            )}
            </>)}
          </>
        )}

        {status === "ready" && plan?.secondShiftStatusText && (
          <p data-testid="journey-second-shift-problem" className="mt-2 font-semibold text-amber-700">
            {plan.secondShiftStatusText}
          </p>
        )}

        {status === "ready" && plan?.secondShift && between && (
          <div className="mt-3 border-t border-slate-200 pt-2">
            <h4 className="font-extrabold text-slate-900">Sang ca 2: {plan.secondShift.title}</h4>
            <p className="font-semibold">
              Ca{" "}
              {formatShiftSpanHHmm(
                formatLocalTimeHHmm(plan.secondShift.startLocal),
                formatLocalTimeHHmm(plan.secondShift.endLocal),
              )}
            </p>
            {toMidStop && (
              <>
                <LegProblem leg={toMidStop} onRetry={onRetry} />
                {toMidStop.status === "OK" && (
                  <ToMidStopLeg plan={plan} leg={toMidStop} selected={selected} onSelectRoute={onSelectRoute} stopName={stopName} />
                )}
                <h5 className="mt-2 font-extrabold text-slate-900">Từ {stopName} đến ca 2</h5>
              </>
            )}
            <LegProblem leg={between} onRetry={onRetry} />
            {between.status === "OK" && (
              <BetweenLeg plan={plan} leg={between} selected={selected} onSelectRoute={onSelectRoute} />
            )}
          </div>
        )}

        {status === "ready" && plan && afterShift && (
          <div className="mt-3 border-t border-slate-200 pt-2">
            <h4 className="font-extrabold text-slate-900">{toSchool ? "Đến trường" : "Về nhà"}</h4>
            <LegProblem leg={afterShift} onRetry={onRetry} />
            {afterShift.status === "OK" && (
              <AfterShiftLeg plan={plan} leg={afterShift} selected={selected} onSelectRoute={onSelectRoute} />
            )}
          </div>
        )}

        {!asking && !choosing && secondShiftSlot}
    </section>
  )
}

/** Chỉ gửi khi bấm nút, để không gọi dịch vụ bản đồ theo từng phím gõ. */
function DepartTimeForm({ value, onSubmit }: { value: string; onSubmit: (time: string) => void }) {
  const [draft, setDraft] = useState(value)
  useEffect(() => setDraft(value), [value])

  return (
    <form
      className="mt-1 flex items-center gap-2"
      onSubmit={(event) => {
        event.preventDefault()
        if (draft && draft !== value) onSubmit(draft)
      }}
    >
      <label className="flex items-center gap-1.5">
        Đi lúc
        <input
          type="time"
          required
          data-testid="journey-route-depart-time"
          value={draft}
          onChange={(event) => setDraft(event.target.value)}
          className="h-8 rounded-lg border border-slate-200 bg-white px-2 font-bold text-slate-900 outline-none focus:border-[#1847c6]"
        />
      </label>
      {draft && draft !== value && (
        <button
          type="submit"
          data-testid="journey-route-depart-apply"
          className="cursor-pointer rounded-lg bg-[#1847c6] px-2.5 py-1.5 font-bold text-white"
        >
          Xem đường đi
        </button>
      )}
    </form>
  )
}

function Retry({ message, onRetry }: { message: string; onRetry: () => void }) {
  return (
    <div role="alert" className="mt-2 flex items-center justify-between gap-2">
      <p className="font-semibold text-red-700">{message}</p>
      <button
        type="button"
        onClick={onRetry}
        className="shrink-0 cursor-pointer rounded-lg border border-[#1847c6]/30 bg-[#eef4ff] px-2.5 py-1 font-bold text-[#1847c6]"
      >
        Thử lại
      </button>
    </div>
  )
}

function LegProblem({ leg, onRetry }: { leg: JourneyRouteLegDto; onRetry: () => void }) {
  if (leg.status === "NO_ROUTE") return <p className="mt-2 font-semibold">Không tìm được đường phù hợp.</p>
  if (leg.status === "ROUTE_UNAVAILABLE") return <Retry message="Chưa tính được đường đi." onRetry={onRetry} />
  return null
}

/** Cả hành trình trong một dòng chữ, theo tuyến đang chọn của từng chặng. */
function Timeline({
  plan,
  selected,
  stopName,
  busyUntil,
}: {
  plan: PlanJourneyRouteResponse
  selected: Record<string, string>
  stopName: string
  busyUntil?: string
}) {
  const toShift = plan.legs.find((leg) => leg.kind === "TO_SHIFT")
  const afterShift = plan.legs.find((leg) => leg.kind === "AFTER_SHIFT")
  const between = plan.legs.find((leg) => leg.kind === "BETWEEN_SHIFTS" || leg.kind === "FROM_MID_STOP")
  const toStop = pickRoute(plan.legs.find((leg) => leg.kind === "TO_MID_STOP"), selected)
  const second = between ? plan.secondShift : null
  const toSecond = pickRoute(between, selected)
  const arrive = pickRoute(toShift, selected)
  const home = pickRoute(afterShift, selected)
  if (!toShift || !plan.shift) return null

  const end = plan.afterShift?.direction === "home-to-school" ? "tới trường" : "về tới nhà"
  const steps = [
    `${formatLocalTimeHHmm(toShift.departLocal)} đi`,
    arrive ? `${formatLocalTimeHHmm(arrive.arriveLocal)} đến` : null,
    `${formatShiftSpanHHmm(formatLocalTimeHHmm(plan.shift.startLocal), formatLocalTimeHHmm(plan.shift.endLocal))} làm${second ? " ca 1" : ""}`,
    second && toStop ? `${formatLocalTimeHHmm(toStop.arriveLocal)} đến ${stopName}` : null,
    second && toStop && busyUntil ? `bận đến ${busyUntil.slice(0, 5)}` : null,
    second && toSecond ? `${formatLocalTimeHHmm(toSecond.arriveLocal)} đến ca 2` : null,
    second && second.restMinutes > 0 ? "nghỉ" : null,
    second
      ? `${formatShiftSpanHHmm(formatLocalTimeHHmm(second.startLocal), formatLocalTimeHHmm(second.endLocal))} làm ca 2`
      : null,
    home ? `${formatLocalTimeHHmm(home.arriveLocal)} ${end}` : null,
  ]

  return (
    <p data-testid="journey-timeline" className="mt-2 rounded-xl bg-[#eef4ff] px-2.5 py-2 font-bold text-slate-900">
      {steps.filter(Boolean).join(" → ")}
    </p>
  )
}

interface LegProps {
  plan: PlanJourneyRouteResponse
  leg: JourneyRouteLegDto
  selected: Record<string, string>
  onSelectRoute: (kind: string, routeId: string) => void
}

function ToShiftLeg({ plan, leg, request, selected, onSelectRoute }: LegProps & { request: PlanJourneyRouteRequest }) {
  const route = pickRoute(leg, selected)
  if (!route) return null

  const meta = getJourneyVerdictMeta(route.verdict, false, leg.basis, route.lateMinutes)
  const latest = plan.latestDepartLocal
  const latestDate = latest?.split("T")[0]

  return (
    <>
      <div className="mt-2">
        <span
          data-testid="journey-route-verdict"
          className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-[11px] font-extrabold ${meta.badgeClass}`}
        >
          <span>{meta.icon}</span>
          <span>{meta.label}</span>
        </span>
        <p className="mt-1 font-medium">{route.reasonText}</p>
      </div>

      {(latest || plan.latestDepartPassed) && (
        <p data-testid="journey-latest-depart" className="mt-2 rounded-xl bg-slate-100 px-2.5 py-2 font-semibold">
          {plan.latestDepartPassed ? (
            "Đã quá giờ nên đi"
          ) : (
            <>
              Rời muộn nhất <strong className="text-sm text-slate-900">{formatLocalTimeHHmm(latest)}</strong>
              {latestDate !== plan.shift?.workDate && ` ngày ${formatShortDateDdMm(latestDate)}`}
              {request.bufferMinutes > 0 ? ` để đến sớm ${request.bufferMinutes} phút` : " để đến đúng giờ"}
              {route.routeId !== leg.routes[0].routeId && " (tính theo tuyến đề xuất)"}
            </>
          )}
        </p>
      )}

      <RouteList plan={plan} leg={leg} current={route} testIdPrefix="journey-route-option-" onSelectRoute={onSelectRoute} />
    </>
  )
}

function ToMidStopLeg({ plan, leg, selected, onSelectRoute, stopName }: LegProps & { stopName: string }) {
  const route = pickRoute(leg, selected)
  if (!route) return null

  const late = route.verdict !== "ON_TIME_WITH_BUFFER"
  const text = late ? `Đến ${stopName} trễ ${route.lateMinutes ?? ""} phút` : `Kịp đến ${stopName} trước giờ bận`

  return (
    <>
      <p
        data-testid="journey-mid-stop-result"
        className={`mt-2 rounded-xl border px-2.5 py-2 font-bold ${
          late ? "border-red-200 bg-red-50 text-red-700" : "border-emerald-200 bg-emerald-50 text-emerald-800"
        }`}
      >
        {leg.basis === "Forecast" || isSamePlace(route) ? text : `Có thể ${text[0].toLowerCase()}${text.slice(1)}`}
      </p>
      {!isSamePlace(route) && leg.latestDepartLocal && (
        <p className="mt-1.5 rounded-xl bg-slate-100 px-2.5 py-2 font-semibold">
          Rời ca 1 muộn nhất{" "}
          <strong className="text-sm text-slate-900">{formatLocalTimeHHmm(leg.latestDepartLocal)}</strong>
        </p>
      )}
      {!isSamePlace(route) && (
        <RouteList plan={plan} leg={leg} current={route} testIdPrefix="journey-route-option-midstop-" onSelectRoute={onSelectRoute} />
      )}
    </>
  )
}

function BetweenLeg({ plan, leg, selected, onSelectRoute }: LegProps) {
  const route = pickRoute(leg, selected)
  if (!route) return null

  const samePlace = isSamePlace(route)
  const forecast = leg.basis === "Forecast" || samePlace
  const rest = plan.secondShift?.restMinutes ?? 0
  const maybe = (text: string) => (forecast ? text : `Có thể ${text[0].toLowerCase()}${text.slice(1)}`)
  const [text, tone] =
    route.verdict === "ON_TIME_WITH_BUFFER"
      ? [maybe(rest > 0 ? `Kịp ca 2, đủ ${rest} phút nghỉ` : "Kịp ca 2"), "border-emerald-200 bg-emerald-50 text-emerald-800"]
      : route.verdict === "SHORT_BUFFER"
        ? [maybe(`Kịp ca 2 nhưng không đủ ${rest} phút nghỉ`), "border-amber-300 bg-amber-50 text-amber-900"]
        : [maybe(`Trễ ca 2 ${route.lateMinutes ?? ""} phút`), "border-red-200 bg-red-50 text-red-700"]

  return (
    <>
      <p data-testid="journey-between-result" className={`mt-2 rounded-xl border px-2.5 py-2 font-bold ${tone}`}>
        {text}
      </p>
      {samePlace && <p className="mt-1.5 font-semibold">Cùng chỗ, không cần di chuyển.</p>}
      {!samePlace && leg.latestDepartLocal && (
        <p className="mt-1.5 rounded-xl bg-slate-100 px-2.5 py-2 font-semibold">
          {leg.kind === "FROM_MID_STOP" ? "Rời đó muộn nhất" : "Rời ca 1 muộn nhất"}{" "}
          <strong className="text-sm text-slate-900">{formatLocalTimeHHmm(leg.latestDepartLocal)}</strong>
        </p>
      )}
      {!samePlace && (
        <RouteList plan={plan} leg={leg} current={route} testIdPrefix="journey-route-option-between-" onSelectRoute={onSelectRoute} />
      )}
    </>
  )
}

function AfterShiftLeg({ plan, leg, selected, onSelectRoute }: LegProps) {
  const route = pickRoute(leg, selected)
  if (!route) return null

  return (
    <>
      <DeadlineResult plan={plan} leg={leg} route={route} />
      <RouteList plan={plan} leg={leg} current={route} testIdPrefix="journey-route-option-after-" onSelectRoute={onSelectRoute} />
    </>
  )
}

function DeadlineResult({ plan, leg, route }: { plan: PlanJourneyRouteResponse; leg: JourneyRouteLegDto; route: JourneyRouteOptionDto }) {
  const slack = route.deadlineSlackMinutes
  if (slack == null || (route.deadlineStatus !== "MET" && route.deadlineStatus !== "LATE")) return null

  const toSchool = plan.afterShift?.direction === "home-to-school"
  const met = route.deadlineStatus === "MET"
  const action = toSchool ? "Đến trường" : "Về"
  const buffer = plan.afterShift?.bufferMinutes ?? 0
  const deadline = formatLocalTimeHHmm(plan.afterShift?.mustArriveByAt)
  // `slack` đã trừ dự phòng, nên phần muộn so với chính hạn phải cộng dự phòng lại.
  const lateBy = -slack - buffer
  let text = met
    ? `${action} trước ${deadline}: đạt, dư ${slack} phút${buffer > 0 ? ` sau khi trừ ${buffer} phút dự phòng` : ""}`
    : lateBy > 0
      ? `${action} muộn ${lateBy} phút so với ${deadline}`
      : `${action} trước ${deadline} nhưng không đủ ${buffer} phút dự phòng`
  if (leg.basis !== "Forecast") text = `Có thể ${text[0].toLowerCase()}${text.slice(1)}`

  const tone = met
    ? "border-emerald-200 bg-emerald-50 text-emerald-800"
    : plan.afterShift?.deadlineMode === "preferred"
      ? "border-amber-300 bg-amber-50 text-amber-900"
      : "border-red-200 bg-red-50 text-red-700"

  return (
    <p data-testid="journey-deadline-result" className={`mt-2 rounded-xl border px-2.5 py-2 font-bold ${tone}`}>
      {text}
    </p>
  )
}

function RouteList({
  plan,
  leg,
  current,
  testIdPrefix,
  onSelectRoute,
}: {
  plan: PlanJourneyRouteResponse
  leg: JourneyRouteLegDto
  current: JourneyRouteOptionDto
  testIdPrefix: string
  onSelectRoute: (kind: string, routeId: string) => void
}) {
  return (
    <>
      <div className="mt-2 space-y-1.5">
        {leg.routes.map((item, index) => (
          <button
            key={item.routeId}
            type="button"
            data-testid={`${testIdPrefix}${item.routeId}`}
            aria-pressed={item.routeId === current.routeId}
            onClick={() => onSelectRoute(leg.kind, item.routeId)}
            className={`block w-full cursor-pointer rounded-xl border px-2.5 py-1.5 text-left ${
              item.routeId === current.routeId ? "border-[#1847c6] bg-[#eef4ff]" : "border-slate-200 bg-white"
            }`}
          >
            <span className="flex items-center justify-between gap-2">
              <span className="font-bold text-slate-900">
                {item.durationMin} phút · {distanceText(item.distanceMeters)} · đến {formatLocalTimeHHmm(item.arriveLocal)}
              </span>
              {index === 0 && leg.routes.length > 1 && (
                <span className="shrink-0 text-[10px] font-bold text-[#1847c6]">Đề xuất</span>
              )}
            </span>
            {item.freeFlowMin != null && plan.travelMode !== "walk" && (
              <span className="block text-[11px] text-slate-500">Đường thoáng: {item.freeFlowMin} phút</span>
            )}
          </button>
        ))}
      </div>

      {current.steps.length > 0 && (
        <details className="mt-2">
          <summary className="cursor-pointer font-bold text-[#1847c6]">Chỉ dẫn từng bước ({current.steps.length})</summary>
          <ol className="mt-1 list-decimal space-y-1 pl-5">
            {current.steps.map((step, index) => (
              <li key={index}>
                {step.text}
                {step.distanceMeters > 0 && <span className="text-slate-500"> · {distanceText(step.distanceMeters)}</span>}
              </li>
            ))}
          </ol>
        </details>
      )}

      {leg.basis === "Baseline" && (
        <p data-testid="journey-route-fallback" className="mt-2 text-[11px] font-semibold text-amber-700">
          Chưa tính kẹt xe. {FALLBACK_TEXT[leg.fallbackReason ?? ""] ?? ""}
        </p>
      )}
    </>
  )
}
