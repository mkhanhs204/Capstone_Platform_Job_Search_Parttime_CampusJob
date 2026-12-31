import { useCallback, useEffect, useRef, useState } from "react"
import { journeysApi, type PlanJourneyRouteRequest, type PlanJourneyRouteResponse } from "../../api/journeys"
import { createSequencedRequestTracker } from "../../api/jobDiscovery"

export type JourneyRouteStatus = "idle" | "loading" | "ready" | "error"

interface RouteState {
  signature: string
  request: PlanJourneyRouteRequest
  status: JourneyRouteStatus
  plan: PlanJourneyRouteResponse | null
  error: string | null
  selected: Record<string, string>
}

const NO_SELECTION: Record<string, string> = {}

export function toJourneyErrorMessage(err: unknown, fallback = "Chưa tính được đường đi. Vui lòng thử lại."): string {
  type ErrorBody = {
    message?: string
    Message?: string
    errors?: Record<string, string[]>
    Errors?: Record<string, string[]>
  }
  const response = (err as { response?: { status?: number; data?: ErrorBody } })?.response
  if (response?.status === 429) return "Bạn xem quá nhanh. Vui lòng đợi một phút rồi thử lại."
  // API trả lỗi với tên trường viết hoa (Errors, Message); nhận cả hai cách viết.
  const data = response?.data
  return (
    Object.values(data?.errors ?? data?.Errors ?? {}).flat()[0] ||
    data?.message ||
    data?.Message ||
    fallback
  )
}

/**
 * Giữ đường đi đang xem. `signature` gồm những gì làm đường đi đổi (điểm đi, giờ, ngày, phương tiện, đến sớm);
 * đổi thì kết quả cũ bị bỏ ngay.
 */
export function useJourneyRoutePlan(signature: string) {
  const trackerRef = useRef(createSequencedRequestTracker())
  const [state, setState] = useState<RouteState | null>(null)
  const current = state && state.signature === signature ? state : null

  const close = useCallback(() => {
    trackerRef.current.abortAll()
    setState(null)
  }, [])

  useEffect(() => {
    if (state && state.signature !== signature) close()
  }, [state, signature, close])

  const open = useCallback(
    (request: PlanJourneyRouteRequest) => {
      const { seq, signal } = trackerRef.current.begin()
      const base = { signature, request, selected: NO_SELECTION }
      setState({ ...base, status: "loading", plan: null, error: null })

      journeysApi
        .planRoute(request, signal)
        .then((plan) => {
          if (trackerRef.current.isCurrent(seq)) setState({ ...base, status: "ready", plan, error: null })
        })
        .catch((err: unknown) => {
          if (trackerRef.current.isCurrent(seq)) {
            setState({ ...base, status: "error", plan: null, error: toJourneyErrorMessage(err) })
          }
        })
    },
    [signature],
  )

  const selectRoute = useCallback((kind: string, routeId: string) => {
    setState((value) => value && { ...value, selected: { ...value.selected, [kind]: routeId } })
  }, [])

  return {
    status: current?.status ?? ("idle" as JourneyRouteStatus),
    plan: current?.plan ?? null,
    error: current?.error ?? null,
    request: current?.request ?? null,
    activeKey: current
      ? `${current.request.jobId}:${current.request.shiftRef}:${current.request.workDate}`
      : null,
    selected: current?.selected ?? NO_SELECTION,
    open,
    selectRoute,
    close,
  }
}
