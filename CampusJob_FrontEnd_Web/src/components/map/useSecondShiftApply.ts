import { useRef, useState } from "react"
import { applicationsApi } from "../../api/applications"
import { navigate } from "../../routing"
import { clearPendingShiftPair, matchesShiftRef, savePendingShiftPair } from "../../utils/pendingShiftPair"

export interface SecondShiftApplyInput {
  userId: string
  first: { jobId: number; shiftRef: string; title: string; start?: string | null; end?: string | null }
  second: { jobId: number; shiftRef: string }
  restMinutes: number
  primaryLeaveAtLocal: string | null
  secondaryLeaveAtLocal: string | null
}

export interface SecondShiftApplyState {
  key: string
  status: "checking" | "needFirst" | "error"
}

const OPEN_STATUSES = ["PENDING", "OFFERED", "CONFIRMED"]

export const secondShiftApplyKey = (input: Pick<SecondShiftApplyInput, "first" | "second">) =>
  `${input.first.jobId}:${input.first.shiftRef}>${input.second.jobId}:${input.second.shiftRef}`

/**
 * "Ứng tuyển ca 2": có đơn ca 1 còn mở thì nhớ cặp rồi sang trang việc ca 2;
 * chưa có thì hỏi ứng viên muốn ứng tuyển ca nào trước.
 */
export function useSecondShiftApply() {
  const [state, setState] = useState<SecondShiftApplyState | null>(null)
  const sequenceRef = useRef(0)

  const apply = async (input: SecondShiftApplyInput) => {
    const key = secondShiftApplyKey(input)
    const sequence = ++sequenceRef.current
    setState({ key, status: "checking" })
    try {
      const own = await applicationsApi.getApplicationsForJob(input.first.jobId)
      if (sequence !== sequenceRef.current) return
      const first = own.find((item) => OPEN_STATUSES.includes(item.status) && matchesShiftRef(item, input.first.shiftRef))
      if (!first) {
        setState({ key, status: "needFirst" })
        return
      }
      savePendingShiftPair({
        userId: input.userId,
        primaryApplicationId: first.id,
        primaryTitle: input.first.title,
        primaryStart: input.first.start,
        primaryEnd: input.first.end,
        secondJobId: input.second.jobId,
        secondShiftRef: input.second.shiftRef,
        restMinutes: input.restMinutes,
        primaryLeaveAtLocal: input.primaryLeaveAtLocal,
        secondaryLeaveAtLocal: input.secondaryLeaveAtLocal,
        savedAt: Date.now(),
      })
      navigate(`/job/${input.second.jobId}`)
    } catch {
      if (sequence === sequenceRef.current) setState({ key, status: "error" })
    }
  }

  /** Ứng tuyển một ca mà không ghép. */
  const applyWithoutPair = (jobId: number) => {
    clearPendingShiftPair()
    navigate(`/job/${jobId}`)
  }

  return { state, apply, applyWithoutPair }
}
