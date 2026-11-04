type BrowserLocation = Pick<Location, "pathname" | "search" | "hash">

export function canonicalAppUrl(location: BrowserLocation): string {
  const hashPath = location.hash.replace(/^#\/?/, "")
  if (/^(a|admin)(?:\/|\?|$)/.test(hashPath)) {
    const question = hashPath.indexOf("?")
    const path = question < 0 ? hashPath : hashPath.slice(0, question)
    const query = question < 0 ? "" : hashPath.slice(question)
    return "/admin" + path.replace(/^(a|admin)(?=\/|$)/, "").replace(/\/$/, "") + query
  }
  if (/^community(?:\/|\?|$)/.test(hashPath)) {
    const question = hashPath.indexOf("?")
    const path = question < 0 ? hashPath : hashPath.slice(0, question)
    const query = question < 0 ? "" : hashPath.slice(question)
    return "/community" + path.replace(/^community(?=\/|$)/, "").replace(/\/$/, "") + query
  }
  if (/^\/community(?:\/|\?|$)/.test(location.pathname))
    return location.pathname.replace(/\/$/, "") || "/community"
  if (location.hash && location.pathname !== "/") return "/" + location.hash
  if (/^\/admin(?:\/|$)/.test(location.pathname))
    return location.pathname.replace(/\/$/, "") + location.search
  return location.pathname + location.search + location.hash
}

export function parseAppLocation(location: BrowserLocation) {
  const url = canonicalAppUrl(location)
  const raw = (url.startsWith("/admin") && /^\/admin(?:\/|\?|$)/.test(url)) || (url.startsWith("/community") && /^\/community(?:\/|\?|$)/.test(url))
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

export function navigate(target: string, replace = false) {
  const url = new URL(target.startsWith("#") ? "/" + target : target, window.location.origin)
  if (url.origin !== window.location.origin) return
  const next = canonicalAppUrl(url)
  if (next === window.location.pathname + window.location.search + window.location.hash) return
  window.history[replace ? "replaceState" : "pushState"](null, "", next)
  window.dispatchEvent(new PopStateEvent("popstate"))
}

export function adminLoginDestination(next: string | null): string {
  if (!next || /[#\\]/.test(next)) return "/admin"
  const candidate = next.replace(/^\//, "").replace(/^a(?=\/|\?|$)/, "admin")
  const path = candidate.split("?")[0]
  return /^admin(?:\/(?:users|moderation|logs|reports|backups|notifications|account))?$/.test(path)
    ? "/" + candidate
    : "/admin"
}
