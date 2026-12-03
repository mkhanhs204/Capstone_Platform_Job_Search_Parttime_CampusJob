type BrowserLocation = Pick<Location, "pathname" | "search" | "hash">

const dirtyForms = new Set<symbol>()
let showLeaveConfirmation: ((proceed: () => void) => void) | null = null

export function registerUnsavedChanges() {
  const form = Symbol()
  dirtyForms.add(form)
  return () => {
    dirtyForms.delete(form)
  }
}

export function listenForUnsavedNavigation(listener: (proceed: () => void) => void) {
  showLeaveConfirmation = listener
  return () => {
    if (showLeaveConfirmation === listener) showLeaveConfirmation = null
  }
}

export function confirmUnsavedNavigation(target: string, proceed: () => void): boolean {
  if (!showLeaveConfirmation || dirtyForms.size === 0) return false
  const destination = new URL(target, window.location.origin)
  if (destination.origin !== window.location.origin ||
      parseAppLocation(destination).path === parseAppLocation(window.location).path) return false
  showLeaveConfirmation(proceed)
  return true
}

function rewriteHashPrefix(hashPath: string, pattern: RegExp, replacement: string): string | null {
  if (!pattern.test(hashPath)) return null
  const question = hashPath.indexOf("?")
  const path = question < 0 ? hashPath : hashPath.slice(0, question)
  const query = question < 0 ? "" : hashPath.slice(question)
  return replacement + path.replace(pattern, "").replace(/\/$/, "") + query
}

export function canonicalAppUrl(location: BrowserLocation): string {
  const hashPath = location.hash.replace(/^#\/?/, "")
  const adminUrl = rewriteHashPrefix(hashPath, /^(a|admin)(?=\/|\?|$)/, "/admin")
  if (adminUrl) return adminUrl
  const managerUrl = rewriteHashPrefix(hashPath, /^(m|manager)(?=\/|\?|$)/, "/manager")
  if (managerUrl) return managerUrl
  const communityUrl = rewriteHashPrefix(hashPath, /^community(?=\/|\?|$)/, "/community")
  if (communityUrl) return communityUrl
  if (location.hash && location.pathname !== "/") return "/" + location.hash
  if (/^\/community(?:\/|\?|$)/.test(location.pathname))
    return location.pathname.replace(/\/$/, "") || "/community"
  if (/^\/admin(?:\/|$)/.test(location.pathname))
    return location.pathname.replace(/\/$/, "") + location.search
  if (/^\/manager(?:\/|$)/.test(location.pathname))
    return location.pathname.replace(/\/$/, "") + location.search
  return location.pathname + location.search + location.hash
}

export function parseAppLocation(location: BrowserLocation) {
  const url = canonicalAppUrl(location)
  const raw =
    /^\/admin(?:\/|\?|$)/.test(url) ||
    /^\/manager(?:\/|\?|$)/.test(url) ||
    /^\/community(?:\/|\?|$)/.test(url)
      ? url.slice(1)
      : url.split("#")[1]?.replace(/^\//, "") || "home"
  const queryStart = raw.indexOf("?")
  const path = queryStart < 0 ? raw : raw.slice(0, queryStart)
  const query = queryStart < 0 ? "" : raw.slice(queryStart + 1)
  const [route = "home", arg] = path.split("/")
  return { route, arg, rest: path.split("/").slice(2), query, params: new URLSearchParams(query), path }
}

export function normalizeAppLocation() {
  const url = canonicalAppUrl(window.location)
  if (url !== window.location.pathname + window.location.search + window.location.hash)
    window.history.replaceState(null, "", url)
}

export function navigate(target: string, replace = false, { skipUnsavedConfirmation = false } = {}) {
  const url = new URL(target.startsWith("#") ? "/" + target : target, window.location.origin)
  if (url.origin !== window.location.origin) return
  const next = canonicalAppUrl(url)
  if (next === window.location.pathname + window.location.search + window.location.hash) return
  const proceed = () => {
    window.history[replace ? "replaceState" : "pushState"](null, "", next)
    window.dispatchEvent(new PopStateEvent("popstate"))
  }
  if (skipUnsavedConfirmation || !confirmUnsavedNavigation(next, proceed)) proceed()
}

function roleLoginDestination(
  next: string | null,
  aliasPrefix: RegExp,
  canonicalRoot: string,
  allowedPath: RegExp,
  fallback: string,
): string {
  if (!next || /[#\\]/.test(next)) return fallback
  const candidate = next.replace(/^\//, "").replace(aliasPrefix, canonicalRoot)
  const path = candidate.split("?")[0]
  return allowedPath.test(path) ? "/" + candidate : fallback
}

export function adminLoginDestination(next: string | null): string {
  return roleLoginDestination(
    next,
    /^a(?=\/|\?|$)/,
    "admin",
    /^admin(?:\/(?:users|moderation|logs|reports|backups|notifications|account))?$/,
    "/",
  )
}

export function managerLoginDestination(next: string | null): string {
  return roleLoginDestination(
    next,
    /^m(?=\/|\?|$)/,
    "manager",
    /^manager(?:\/(?:jobs|verifications|analytics|reports|packages|tx|reviews|users|community|history|notifications|account))?$/,
    "/#/home",
  )
}
