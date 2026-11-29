interface GoogleCredentialResponse { credential: string }

interface GoogleIdentityClient {
  initialize(options: {
    client_id: string
    nonce: string
    callback: (response: GoogleCredentialResponse) => void
    auto_select?: boolean
    ux_mode?: "popup" | "redirect"
    context?: "signin" | "signup" | "use"
  }): void
  renderButton(element: HTMLElement, options: {
    theme?: "outline" | "filled_blue" | "filled_black"
    size?: "large" | "medium" | "small"
    text?: "signin_with" | "signup_with" | "continue_with" | "signin"
    shape?: "rectangular" | "pill" | "circle" | "square"
    logo_alignment?: "left" | "center"
    width?: number
    locale?: string
  }): void
  prompt(notification?: (notification: any) => void): void
  cancel?(): void
}

declare global {
  interface Window { google?: { accounts: { id: GoogleIdentityClient } } }
}

let loading: Promise<GoogleIdentityClient> | undefined

export function loadGoogleIdentity(): Promise<GoogleIdentityClient> {
  if (window.google?.accounts.id) return Promise.resolve(window.google.accounts.id)
  if (loading) return loading
  loading = new Promise<GoogleIdentityClient>((resolve, reject) => {
    const script = document.createElement("script")
    script.src = "https://accounts.google.com/gsi/client"
    script.async = true
    const timer = window.setTimeout(() => fail(), 15000)
    function fail() {
      window.clearTimeout(timer)
      script.remove()
      reject(new Error("Không tải được đăng nhập Google. Vui lòng thử lại."))
    }
    script.onerror = fail
    script.onload = () => {
      window.clearTimeout(timer)
      if (window.google?.accounts.id) resolve(window.google.accounts.id)
      else fail()
    }
    document.head.appendChild(script)
  }).catch((error) => { loading = undefined; throw error })
  return loading
}
