import { useCallback, useEffect, useRef, useState } from "react"
import {
  journeysApi,
  type MidStopPlace,
  type SuggestSecondShiftRequest,
  type SuggestSecondShiftResponse,
  type WeeklyCheckRequest,
  type WeeklyCheckResponse,
} from "../../api/journeys"
import { createSequencedRequestTracker } from "../../api/jobDiscovery"
import { toJourneyErrorMessage } from "./useJourneyRoutePlan"

export type SecondShiftStatus = "idle" | "loading" | "ready" | "error"

export type MidStopAnswers = Record<number, MidStopPlace>

interface State {
  signature: string
  request: SuggestSecondShiftRequest
  status: SecondShiftStatus
  data: SuggestSecondShiftResponse | null
  error?: string
}

interface WeekState {
  key: string
  status: "loading" | "ready" | "error"
  data: WeeklyCheckResponse | null
  error?: string
}

const NO_ANSWERS: MidStopAnswers = {}

/**
 * Giữ danh sách ca làm thêm của ca đang xem. `signature` gồm những gì làm danh sách đổi
 * (ca 1, phương tiện, điểm nhà, giờ về); đổi thì danh sách và câu trả lời cũ bị bỏ.
 */
export function useSecondShift(signature: string) {
  const trackerRef = useRef(createSequencedRequestTracker())
  const weekTrackerRef = useRef(createSequencedRequestTracker())
  const [state, setState] = useState<State | null>(null)
  const [restMinutes, setRestMinutes] = useState(15)
  const [answered, setAnswered] = useState<{ signature: string; values: MidStopAnswers } | null>(null)
  const [week, setWeek] = useState<WeekState | null>(null)
  const current = state && state.signature === signature ? state : null
  const answers = answered && answered.signature === signature ? answered.values : NO_ANSWERS

  useEffect(() => {
    if (state && signature && state.signature !== signature) {
      trackerRef.current.abortAll()
      setState(null)
    }
  }, [state, signature])

  const find = useCallback(
    (request: SuggestSecondShiftRequest) => {
      const { seq, signal } = trackerRef.current.begin()
      const base = { signature, request }
      setState({ ...base, status: "loading", data: null })
      journeysApi
        .suggestSecondShift(request, signal)
        .then((data) => {
          if (trackerRef.current.isCurrent(seq)) setState({ ...base, status: "ready", data })
        })
        .catch((err) => {
          const error = toJourneyErrorMessage(err, "Chưa tìm được ca làm thêm. Vui lòng thử lại.")
          if (trackerRef.current.isCurrent(seq)) setState({ ...base, status: "error", data: null, error })
        })
    },
    [signature],
  )

  const setAnswers = useCallback((values: MidStopAnswers) => setAnswered({ signature, values }), [signature])

  /** `key` là cặp ca cùng các lựa chọn; đổi bất cứ thứ gì thì kết quả cả tuần cũ không còn hiện. */
  const checkWeek = useCallback((key: string, request: WeeklyCheckRequest) => {
    const { seq, signal } = weekTrackerRef.current.begin()
    setWeek({ key, status: "loading", data: null })
    journeysApi
      .checkWeeklyPair(request, signal)
      .then((data) => {
        if (weekTrackerRef.current.isCurrent(seq)) setWeek({ key, status: "ready", data })
      })
      .catch((err) => {
        const error = toJourneyErrorMessage(err, "Chưa kiểm tra được cả tuần. Vui lòng thử lại.")
        if (weekTrackerRef.current.isCurrent(seq)) setWeek({ key, status: "error", data: null, error })
      })
  }, [])

  return {
    status: current?.status ?? ("idle" as SecondShiftStatus),
    data: current?.data ?? null,
    error: current?.error ?? null,
    restMinutes,
    setRestMinutes,
    answers,
    setAnswers,
    week,
    find,
    checkWeek,
  }
}
