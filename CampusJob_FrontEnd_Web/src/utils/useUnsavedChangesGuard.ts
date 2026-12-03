import { useEffect } from "react"
import { registerUnsavedChanges } from "../routing"

/**
 * Cảnh báo người dùng khi rời/tải lại trang trong khi form còn thay đổi chưa lưu.
 */
export function useUnsavedChangesGuard(isDirty: boolean) {
  useEffect(() => {
    if (!isDirty) return
    const unregister = registerUnsavedChanges()
    const handleBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault()
      event.returnValue = ""
    }
    window.addEventListener("beforeunload", handleBeforeUnload)
    return () => {
      unregister()
      window.removeEventListener("beforeunload", handleBeforeUnload)
    }
  }, [isDirty])
}
