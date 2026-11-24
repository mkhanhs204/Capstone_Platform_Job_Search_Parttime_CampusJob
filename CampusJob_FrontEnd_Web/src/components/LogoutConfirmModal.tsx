import { useEffect, useState } from "react"
import { ConfirmDialog } from "./ConfirmDialog"
import { actions } from "../store"

export function LogoutConfirmModal() {
  const [pendingRedirect, setPendingRedirect] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    const handler = (event: Event) => {
      const detail = (event as CustomEvent<{ redirectTo?: string }>).detail
      setPendingRedirect(detail?.redirectTo || "/#/home")
    }
    window.addEventListener("cjs-request-logout", handler)
    return () => window.removeEventListener("cjs-request-logout", handler)
  }, [])

  const confirmLogout = async () => {
    if (!pendingRedirect || busy) return
    const target = pendingRedirect
    setBusy(true)
    try {
      await actions.logout(target)
    } finally {
      setBusy(false)
      setPendingRedirect(null)
    }
  }

  return (
    <ConfirmDialog
      open={pendingRedirect !== null}
      title="Xác nhận đăng xuất?"
      description="Bạn có chắc chắn muốn kết thúc phiên đăng nhập trên thiết bị này? Bạn sẽ cần đăng nhập lại để tiếp tục sử dụng các tính năng cá nhân."
      confirmLabel="Đăng xuất"
      cancelLabel="Ở lại"
      tone="danger"
      busy={busy}
      onClose={() => setPendingRedirect(null)}
      onConfirm={() => void confirmLogout()}
    />
  )
}
