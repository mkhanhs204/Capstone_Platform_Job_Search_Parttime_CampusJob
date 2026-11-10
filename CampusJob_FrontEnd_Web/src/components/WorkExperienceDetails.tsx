import { useEffect, useRef, useState, type ReactNode } from "react"
import { actions, useStore } from "../store"
import {
  employmentLabels,
  getErrorMessage,
  workExperiencesApi,
  type ProfileWorkExperienceDto,
} from "../api"

export type EvidenceContext = { kind: "owner" } | {
  kind: "candidate"
  jobId: number
  applicationId: number
}
export function experiencePeriod(item: ProfileWorkExperienceDto) {
  const date = (value: string) =>
    value ? value.split("-").reverse().join("/") : ""
  return `${date(item.startDate)} – ${
    item.isCurrent ? "Hiện tại" : date(item.endDate ?? "")
  }`
}
export default function WorkExperienceDetails({
  item,
  context,
  actions: buttons,
}: {
  item: ProfileWorkExperienceDto
  context: EvidenceContext
  actions?: ReactNode
}) {
  const { user } = useStore()
  const token = localStorage.getItem("cjs_access_token")
  const key = `${user?.id}:${token}:${context.kind}:${
    context.kind === "candidate"
      ? `${context.jobId}:${context.applicationId}`
      : ""
  }:${item.id}:${item.evidence.map((e) => e.id).join(",")}`
  const currentKey = useRef(key)
  currentKey.current = key
  const pending = useRef<Window | null>(null)
  const [feedback, setFeedback] = useState({
    key: "",
    error: "",
    opening: false,
  })
  useEffect(
    () => () => {
      pending.current?.close()
      pending.current = null
    },
    [key],
  )
  const open = async (evidenceId: number) => {
    if (pending.current || !user || !token || !actions.isCurrentUser(user.id))
      return
    const popup = window.open("", "_blank")
    if (!popup) {
      setFeedback({
        key,
        error: "Vui lòng cho phép mở cửa sổ mới để xem ảnh bằng chứng.",
        opening: false,
      })
      return
    }
    popup.opener = null
    pending.current = popup
    setFeedback({ key, error: "", opening: true })
    const isCurrent = () =>
      currentKey.current === key &&
      actions.isCurrentUser(user.id) &&
      localStorage.getItem("cjs_access_token") === token &&
      pending.current === popup
    try {
      const access =
        context.kind === "owner"
          ? await workExperiencesApi.access(item.id, evidenceId)
          : await workExperiencesApi.candidateAccess(
              context.jobId,
              context.applicationId,
              item.id,
              evidenceId,
            )
      if (!isCurrent()) {
        popup.close()
        return
      }
      if (
        new URL(access.accessUrl).protocol !== "https:" ||
        Date.parse(access.expiresAtUtc) <= Date.now() ||
        !Number.isFinite(Date.parse(access.expiresAtUtc))
      )
        throw new Error(
          "Link ảnh không hợp lệ hoặc đã hết hạn. Vui lòng mở lại.",
        )
      popup.location.replace(access.accessUrl)
    } catch (error) {
      popup.close()
      if (isCurrent())
        setFeedback({ key, error: getErrorMessage(error), opening: false })
    } finally {
      if (pending.current === popup) pending.current = null
      if (currentKey.current === key)
        setFeedback((s) => ({ ...s, opening: false }))
    }
  }
  return (
    <div className="min-w-0 flex-1">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <p className="break-words font-semibold">
          {item.role}{" "}
          <span className="font-normal text-ink-soft">
            · {item.organization}
          </span>
        </p>
        {buttons}
      </div>
      <p className="text-xs text-ink-soft">
        {employmentLabels[item.employmentType]} · {experiencePeriod(item)}
      </p>
      {item.recurringShift && (
        <p className="mt-1 break-words text-xs text-ink-soft">
          Ca làm: {item.recurringShift}
        </p>
      )}
      {item.description && (
        <p className="mt-1.5 whitespace-pre-wrap break-words text-sm text-ink-soft">
          {item.description}
        </p>
      )}
      {item.evidence.length > 0 && (
        <ul className="mt-3 flex flex-wrap gap-2" aria-label="Ảnh bằng chứng">
          {item.evidence.map((e) => (
            <li key={e.id} className="min-w-0 max-w-full">
              <button
                type="button"
                disabled={feedback.key === key && feedback.opening}
                onClick={() => void open(e.id)}
                className="max-w-full truncate text-sm font-semibold text-brand hover:underline disabled:opacity-50"
              >
                Xem {e.originalFileName}
              </button>
            </li>
          ))}
        </ul>
      )}
      {feedback.key === key && feedback.error && (
        <p role="alert" className="mt-2 text-xs text-danger">
          {feedback.error}
        </p>
      )}
    </div>
  )
}
