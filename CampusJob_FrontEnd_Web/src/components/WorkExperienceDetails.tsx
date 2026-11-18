import { useEffect, useRef, useState, type ReactNode } from "react"
import { actions, useStore } from "../store"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"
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
  const [thumbUrls, setThumbUrls] = useState<Record<number, string>>({})
  const [loadingThumbs, setLoadingThumbs] = useState<Record<number, boolean>>({})
  const [lightbox, setLightbox] = useState<{
    url: string
    name: string
    evidenceId: number
  } | null>(null)

  useBodyScrollLock(Boolean(lightbox))

  useEffect(
    () => () => {
      pending.current?.close()
      pending.current = null
    },
    [key],
  )

  // Auto-load signed image URLs for inline thumbnail display in production runtime
  useEffect(() => {
    if (
      !user ||
      !token ||
      !actions.isCurrentUser(user.id) ||
      item.evidence.length === 0 ||
      (typeof window !== "undefined" && "ui" in window)
    ) {
      return
    }
    let cancelled = false
    for (const ev of item.evidence) {
      if (thumbUrls[ev.id]) continue
      setLoadingThumbs((prev) => ({ ...prev, [ev.id]: true }))
      const req =
        context.kind === "owner"
          ? workExperiencesApi.access(item.id, ev.id)
          : workExperiencesApi.candidateAccess(
              context.jobId,
              context.applicationId,
              item.id,
              ev.id,
            )
      req
        .then((res) => {
          if (cancelled || currentKey.current !== key) return
          if (res?.accessUrl && new URL(res.accessUrl).protocol === "https:") {
            setThumbUrls((prev) => ({ ...prev, [ev.id]: res.accessUrl }))
          }
        })
        .catch(() => {
          // Fallback to manual "Xem ..." button if pre-signing fails
        })
        .finally(() => {
          if (!cancelled) {
            setLoadingThumbs((prev) => ({ ...prev, [ev.id]: false }))
          }
        })
    }
    return () => {
      cancelled = true
    }
  }, [key, user, token, item.id, item.evidence, context])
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
        <div className="min-w-0 flex-1">
          <p className="break-words font-display text-base font-bold text-navy">
            {item.role}{" "}
            <span className="font-sans text-sm font-medium text-ink-soft">
              · {item.organization}
            </span>
          </p>
          <div className="mt-1.5 flex flex-wrap items-center gap-2 text-xs">
            <span className="rounded-full bg-sky px-2.5 py-0.5 font-semibold text-brand">
              {employmentLabels[item.employmentType]}
            </span>
            <span className="font-medium text-ink-soft">
              🗓️ {experiencePeriod(item)}
            </span>
            {item.isCurrent && (
              <span className="rounded-full bg-mint px-2.5 py-0.5 font-semibold text-[#12793a]">
                Đang làm việc
              </span>
            )}
          </div>
        </div>
        {buttons}
      </div>
      {item.recurringShift && (
        <p className="mt-2 break-words rounded-xl bg-white/80 px-3 py-1.5 text-xs font-medium text-ink-soft">
          ⏰ Ca làm: <span className="text-ink">{item.recurringShift}</span>
        </p>
      )}
      {item.description && (
        <p className="mt-2 whitespace-pre-wrap break-words text-sm leading-relaxed text-ink-soft">
          {item.description}
        </p>
      )}
      {item.evidence.length > 0 && (
        <ul className="mt-3.5 flex flex-wrap gap-3" aria-label="Ảnh bằng chứng">
          {item.evidence.map((e) => {
            const thumbUrl = thumbUrls[e.id]
            const isLoading = loadingThumbs[e.id]
            return (
              <li
                key={e.id}
                className="group flex min-w-0 max-w-full flex-col overflow-hidden rounded-2xl border border-rule bg-white shadow-2xs transition hover:border-brand/40 hover:shadow-sm"
              >
                {thumbUrl ? (
                  <div
                    role="button"
                    tabIndex={0}
                    onClick={() =>
                      setLightbox({
                        url: thumbUrl,
                        name: e.originalFileName,
                        evidenceId: e.id,
                      })
                    }
                    onKeyDown={(ev) => {
                      if (ev.key === "Enter" || ev.key === " ") {
                        ev.preventDefault()
                        setLightbox({
                          url: thumbUrl,
                          name: e.originalFileName,
                          evidenceId: e.id,
                        })
                      }
                    }}
                    className="relative h-32 w-48 cursor-zoom-in overflow-hidden bg-mist sm:h-36 sm:w-56"
                    title="Nhấn để phóng to ảnh minh chứng"
                  >
                    <img
                      src={thumbUrl}
                      alt={e.originalFileName}
                      loading="lazy"
                      className="size-full object-cover transition duration-300 group-hover:scale-105"
                    />
                    <div className="absolute inset-0 flex items-center justify-center bg-navy/0 transition group-hover:bg-navy/35">
                      <span className="scale-90 rounded-full bg-white/95 px-3 py-1 text-[11px] font-bold text-navy opacity-0 shadow-sm transition group-hover:scale-100 group-hover:opacity-100">
                        🔍 Phóng to ảnh
                      </span>
                    </div>
                  </div>
                ) : isLoading ? (
                  <div className="flex h-28 w-44 animate-pulse items-center justify-center bg-mist/60 text-xs text-ink-muted sm:h-32 sm:w-52">
                    Đang tải ảnh...
                  </div>
                ) : null}

                <div className="flex items-center justify-between gap-2 px-3 py-2">
                  <button
                    type="button"
                    disabled={feedback.key === key && feedback.opening}
                    onClick={() => void open(e.id)}
                    className="inline-flex max-w-full items-center gap-1.5 truncate text-xs font-semibold text-brand transition hover:underline disabled:opacity-50"
                  >
                    <svg
                      viewBox="0 0 20 20"
                      fill="none"
                      stroke="currentColor"
                      strokeWidth="1.8"
                      className="size-3.5 shrink-0"
                      aria-hidden="true"
                    >
                      <rect x="2.5" y="3.5" width="15" height="13" rx="2" />
                      <circle cx="7.5" cy="8.5" r="1.5" />
                      <path
                        d="m17.5 13-3.5-3.5L6.5 16.5"
                        strokeLinecap="round"
                        strokeLinejoin="round"
                      />
                    </svg>
                    <span className="max-w-[160px] truncate sm:max-w-[190px]">
                      Xem {e.originalFileName}
                    </span>
                  </button>
                </div>
              </li>
            )
          })}
        </ul>
      )}
      {feedback.key === key && feedback.error && (
        <p role="alert" className="mt-2 text-xs text-danger">
          {feedback.error}
        </p>
      )}
      {lightbox && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-navy/80 p-4 backdrop-blur-xs"
          onClick={() => setLightbox(null)}
        >
          <div
            className="relative max-h-[90vh] w-full max-w-3xl overflow-hidden rounded-3xl bg-white p-4 shadow-2xl sm:p-6"
            onClick={(ev) => ev.stopPropagation()}
          >
            <div className="mb-3 flex items-center justify-between gap-3">
              <div className="min-w-0">
                <p className="truncate font-display text-base font-bold text-navy">
                  {lightbox.name}
                </p>
                <p className="text-xs text-ink-soft">
                  {item.role} · {item.organization}
                </p>
              </div>
              <div className="flex shrink-0 items-center gap-2">
                <button
                  type="button"
                  onClick={() => void open(lightbox.evidenceId)}
                  className="rounded-full bg-sky px-3.5 py-1.5 text-xs font-semibold text-brand transition hover:bg-brand hover:text-white"
                >
                  Mở tab mới ↗
                </button>
                <button
                  type="button"
                  onClick={() => setLightbox(null)}
                  className="grid size-8 place-items-center rounded-full bg-mist text-sm font-bold text-ink transition hover:bg-rule"
                  aria-label="Đóng xem ảnh"
                >
                  ✕
                </button>
              </div>
            </div>
            <div className="flex max-h-[75vh] items-center justify-center overflow-auto rounded-2xl bg-snow p-2">
              <img
                src={lightbox.url}
                alt={lightbox.name}
                className="max-h-[70vh] w-auto rounded-xl object-contain"
              />
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
