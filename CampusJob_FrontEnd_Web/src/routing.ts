type BrowserLocation = Pick<Location, "pathname" | "search" | "hash">

const appRoutes = new Set([
  "home", "jobs", "job", "recruiters", "login", "register", "forgot", "google-mobile-auth",
  "me", "schedule", "applications", "preferences", "notifications", "account", "r",
  "admin", "manager", "community", "info", "for-recruiters",
])
const routeAliases = new Map([["a", "admin"], ["m", "manager"], ["recruiter", "r"]])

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

function resolveAppLocation({ pathname, search, hash }: BrowserLocation) {
  if (hash.startsWith("#/")) {
    const legacyUrl = new URL(`./${hash.slice(2)}`, "https://campusjob.invalid")
    pathname = legacyUrl.pathname
    const query = [search.slice(1), legacyUrl.search.slice(1)].filter(Boolean).join("&")
    search = query ? `?${query}` : ""
    hash = legacyUrl.hash
  }

  const [first, ...rest] = pathname.replace(/^\/+|\/+$/g, "").split("/")
  const route = routeAliases.get(first) ?? (first || "home")
  return { route, rest, path: [route, ...rest].join("/"), search, hash }
}

export function canonicalAppUrl(location: BrowserLocation): string {
  const { path, search, hash } = resolveAppLocation(location)
  return `/${path}${search}${hash}`
}

export function isAppUrl(location: BrowserLocation): boolean {
  return appRoutes.has(resolveAppLocation(location).route)
}

export function parseAppLocation(location: BrowserLocation) {
  const { route, rest: [arg, ...rest], path, search } = resolveAppLocation(location)
  return { route, arg, rest, query: search.slice(1), params: new URLSearchParams(search), path }
}

export function normalizeAppLocation() {
  const url = canonicalAppUrl(window.location)
  if (url !== window.location.pathname + window.location.search + window.location.hash)
    window.history.replaceState(window.history.state, "", url)
}

export function navigate(target: string, replace = false, { skipUnsavedConfirmation = false } = {}) {
  const url = new URL(target, window.location.origin)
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
    /^admin(?:\/(?:users|moderation|candidate-scoring|logs|reports|backups|notifications|account))?$/,
    "/",
  )
}

export function managerLoginDestination(next: string | null): string {
  return roleLoginDestination(
    next,
    /^m(?=\/|\?|$)/,
    "manager",
    /^manager(?:\/(?:jobs|verifications|analytics|reports|packages|tx|reviews|users|community|history|notifications|account))?$/,
    "/home",
  )
}
