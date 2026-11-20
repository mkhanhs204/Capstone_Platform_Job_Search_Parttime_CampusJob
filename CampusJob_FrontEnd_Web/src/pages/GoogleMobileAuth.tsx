import { useEffect, useRef, useState } from "react"
import type { AuthTokensResultDto } from "../api"
import GoogleSignIn from "../components/GoogleSignIn"
import { Logo } from "../components/ui"
import { mapBackendRoleToFrontend } from "../api"

function isSafeLoopbackCallback(raw: string | null): raw is string {
  if (!raw) return false
  try {
    const parsed = new URL(raw)
    return (
      parsed.protocol === "http:" &&
      (parsed.hostname === "127.0.0.1" || parsed.hostname === "localhost") &&
      Number(parsed.port) > 0
    )
  } catch {
    return false
  }
}

export default function GoogleMobileAuth({
  callback,
}: {
  callback: string | null
}) {
  const formRef = useRef<HTMLFormElement>(null)
  const inputRef = useRef<HTMLInputElement>(null)
  const [submittedPayload, setSubmittedPayload] = useState<string | null>(null)
  const [roleError, setRoleError] = useState("")

  const validCallback = isSafeLoopbackCallback(callback)

  useEffect(() => {
    if (submittedPayload && formRef.current && inputRef.current) {
      inputRef.current.value = submittedPayload
      formRef.current.submit()
    }
  }, [submittedPayload])

  function handleSuccess(session: AuthTokensResultDto) {
    const role = mapBackendRoleToFrontend(session.user.role)
    if (role !== "seeker" && role !== "recruiter") {
      setRoleError(
        "Ứng dụng chỉ hỗ trợ đăng nhập tài khoản Người tìm kiếm việc làm và Nhà tuyển dụng.",
      )
      return
    }
    setRoleError("")
    setSubmittedPayload(JSON.stringify(session))
  }

  return (
    <div className="min-h-screen bg-snow flex items-center justify-center p-6">
      <div className="w-full max-w-md rounded-3xl border border-rule bg-white p-8 shadow-sm">
        <div className="flex flex-col items-center text-center">
          <Logo />
          <h1 className="mt-5 font-display text-xl font-bold text-ink">
            Đăng nhập bằng Google
          </h1>
          <p className="mt-2 text-sm text-ink-soft">
            Xác thực tài khoản Google để kết nối vào ứng dụng CampusJob trên thiết bị của bạn.
          </p>
        </div>

        {!validCallback ? (
          <div
            role="alert"
            className="mt-6 rounded-2xl border border-danger/40 bg-danger/5 p-4 text-sm text-danger"
          >
            Thiếu địa chỉ phản hồi ứng dụng hợp lệ (`callback`). Vui lòng mở lại từ nút Đăng nhập Google trong ứng dụng CampusJob.
          </div>
        ) : (
          <div className="mt-4">
            {roleError && (
              <div
                role="alert"
                className="mb-4 rounded-2xl border border-danger/40 bg-danger/5 p-4 text-sm text-danger"
              >
                {roleError}
              </div>
            )}

            {submittedPayload ? (
              <div
                role="status"
                className="mt-4 rounded-2xl bg-sky px-4 py-4 text-center text-sm font-medium text-ink"
              >
                Xác thực Google thành công! Đang chuyển phiên đăng nhập về ứng dụng CampusJob…
              </div>
            ) : (
              <GoogleSignIn onSuccess={handleSuccess} clientType="MOBILE" />
            )}

            <form
              ref={formRef}
              method="POST"
              action={callback}
              className="hidden"
            >
              <input ref={inputRef} type="hidden" name="payload" value="" />
            </form>
          </div>
        )}
      </div>
    </div>
  )
}
