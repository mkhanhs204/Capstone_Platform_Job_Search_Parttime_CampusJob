import { useEffect, useRef, useState } from "react"
import { recruitersApi } from "../../api/recruiters"
import { getErrorMessage } from "../../api/client"
import { actions, useStore } from "../../store"

// Signed URLs belong to one candidate and one authenticated UI session; never cache them in localStorage.
export function useCandidateCvAccess(jobId: number, applicationId: number) {
  const userId = useStore().user?.id
  const key = `${userId ?? ""}:${jobId}:${applicationId}`
  const currentKey = useRef(key)
  currentKey.current = key
  const pending = useRef<{ controller: AbortController; tab?: Window } | null>(null)
  const [preview, setPreview] = useState<{ key: string; url: string } | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState("")
  const isOpen = preview?.key === key

  useEffect(() => {
    setPreview(null); setError(""); setLoading(false)
    return () => {
      pending.current?.controller.abort()
      pending.current?.tab?.close()
      pending.current = null
    }
  }, [key])

  const load = async (tab?: Window) => {
    const controller = new AbortController()
    pending.current?.controller.abort()
    pending.current?.tab?.close()
    const request = { controller, tab }
    pending.current = request
    const token = localStorage.getItem("cjs_access_token")
    const isCurrent = () => pending.current === request && currentKey.current === key && actions.isCurrentUser(userId)
      && localStorage.getItem("cjs_access_token") === token && !controller.signal.aborted
    setLoading(true); setError("")
    try {
      const access = await recruitersApi.getCandidateCvAccess(jobId, applicationId, false, controller.signal)
      if (!isCurrent()) { tab?.close(); return }
      if (new URL(access.accessUrl).protocol !== "https:") throw new Error("Liên kết CV bảo mật không hợp lệ.")
      if (tab) tab.location.replace(access.accessUrl)
      else setPreview({ key, url: access.accessUrl })
    } catch (error) {
      tab?.close()
      if (isCurrent()) {
        const rawMsg = getErrorMessage(error)
        const friendlyMsg =
          /protected storage|migrated|2032/i.test(rawMsg)
            ? "CV này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật mới nên không thể xem trực tiếp."
            : rawMsg
        setError(friendlyMsg)
      }
    } finally {
      if (pending.current === request) { pending.current = null; setLoading(false) }
    }
  }

  return {
    isOpen, src: isOpen ? preview.url : undefined, loading, error,
    toggle: () => {
      if (isOpen) setPreview(null)
      else if (!loading) void load()
    },
    openInNewTab: () => {
      if (loading) return
      // Open synchronously while the click still grants browser popup permission.
      const tab = window.open("about:blank", "_blank")
      if (!tab) { setError("Trình duyệt đang chặn cửa sổ mới. Vui lòng cho phép để mở CV."); return }
      tab.opener = null
      void load(tab)
    },
  }
}
