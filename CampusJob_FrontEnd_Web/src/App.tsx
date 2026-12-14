import { useEffect, useState } from "react"

import { Button, Footer, Header } from "./components/ui"

import Forgot from "./pages/Forgot"

import Home from "./pages/Home"

import JobDetail from "./pages/JobDetail"
import PublicRecruiterProfile from "./pages/PublicRecruiterProfile"

import Jobs from "./pages/Jobs"

import Login from "./pages/Login"

import Register from "./pages/Register"

import Account from "./pages/seeker/Account"

import Applications from "./pages/seeker/Applications"

import Me from "./pages/seeker/Me"

import Notifications from "./pages/seeker/Notifications"

import Preferences from "./pages/seeker/Preferences"

import Schedule from "./pages/seeker/Schedule"

import Candidates from "./pages/recruiter/Candidates"
import RCandidateDetail from "./pages/recruiter/CandidateDetail"

import Company from "./pages/recruiter/Company"

import Dashboard from "./pages/recruiter/Dashboard"

import JobForm from "./pages/recruiter/JobForm"

import RJobDetail from "./pages/recruiter/JobDetail"

import RJobs from "./pages/recruiter/Jobs"

import Packages from "./pages/recruiter/Packages"

import RAccount from "./pages/recruiter/RAccount"

import ADashboard from "./pages/admin/Dashboard"

import AAccount from "./pages/admin/AAccount"

import Backups from "./pages/admin/Backups"
import CandidateScoring from "./pages/admin/CandidateScoring"

import Logs from "./pages/admin/Logs"

import Moderation from "./pages/admin/Moderation"

import Reports from "./pages/admin/Reports"

import Users from "./pages/admin/Users"
import AdminNotifications from "./pages/admin/Notifications"

import MDash from "./pages/manager/Dashboard"

import MJobs from "./pages/manager/Jobs"

import MVerifications from "./pages/manager/RecruiterVerifications"

import MReports from "./pages/manager/Reports"

import MCommunity from "./pages/manager/Community"

import MUsers from "./pages/manager/Users"

import MPackages from "./pages/manager/Packages"

import MTx from "./pages/manager/Transactions"

import MReviews from "./pages/manager/Reviews"

import MAnalytics from "./pages/manager/Analytics"

import MHistory from "./pages/manager/History"

import Community from "./pages/Community"

import GoogleMobileAuth from "./pages/GoogleMobileAuth"

import Info from "./pages/Info"
import ForRecruiters from "./pages/ForRecruiters"

import MAccount from "./pages/manager/Account"

import { useStore, update, actions, ractions, mactions, aactions } from "./store"

import { authApi, getErrorMessage, mapBackendRoleToFrontend } from "./api"
import { confirmUnsavedNavigation, isAppUrl, listenForUnsavedNavigation, navigate, normalizeAppLocation, parseAppLocation } from "./routing"
import { ConfirmDialog } from "./components/ConfirmDialog"
import { RealtimeNotificationToast } from "./components/RealtimeNotificationToast"
import { LogoutConfirmModal } from "./components/LogoutConfirmModal"
import { initRealtimeNotifications, stopRealtimeNotifications } from "./services/realtimeNotifications"

const seekerOnly = ["me", "schedule", "applications", "preferences", "account"]
const guarded = [...seekerOnly, "notifications"]

type BrowserNavigation = EventTarget & {
  traverseTo(key: string): { finished: Promise<unknown> }
}

type BrowserNavigateEvent = Event & {
  navigationType: string
  destination: { url: string; key: string; sameDocument: boolean }
}

function parse() {
  return parseAppLocation(window.location)
}

export default function App() {
  const [s, setS] = useState(parse)
  const [pendingNavigation, setPendingNavigation] = useState<(() => void) | null>(null)

  const { user } = useStore()

  const [authReady, setAuthReady] = useState(false)

  const [authError, setAuthError] = useState("")

  const [authRevision, setAuthRevision] = useState(0)

  const isR = s.route === "r"

  const isA = s.route === "admin"

  const isM = s.route === "manager"

  const blocked = (guarded.includes(s.route) || isR || isA || isM) && !user
  const home =
    user?.role === "admin"
      ? "/admin"
      : user?.role === "manager"
        ? "/manager"
        : user?.role === "recruiter"
          ? "/r"
          : "/home"

  const wrongRole =
    !!user &&
    ((isR && user.role !== "recruiter") ||
      (isA && user.role !== "admin") ||
      (isM && user.role !== "manager") ||
      (seekerOnly.includes(s.route) &&
        user.role !== undefined &&
        user.role !== "seeker"))

  useEffect(() => {
    const controller = new AbortController()

    const expireSession = () => {
      controller.abort()

      localStorage.removeItem("cjs_access_token")

      localStorage.removeItem("cjs_user")

      update((state) => ({
        ...state,
        user: null,
        saved: [],
        savedItems: [],
        removedSavedIds: [],
      }))

      setAuthError("")

      setAuthReady(true)

      const current = parseAppLocation(window.location)
      const next =
        current.route === "admin" || current.route === "manager"
          ? `?next=${encodeURIComponent(current.path + (current.query ? "?" + current.query : ""))}`
          : ""
      navigate("/login" + next, true, { skipUnsavedConfirmation: true })
    }

    window.addEventListener("cjs-session-expired", expireSession)

    const token = localStorage.getItem("cjs_access_token")

    setAuthReady(false)

    setAuthError("")

    if (!token) {
      update((state) => ({ ...state, user: null }))

      setAuthReady(true)
    } else {
      void authApi
        .getMyProfile(controller.signal)
        .then((profile) => {
          if (controller.signal.aborted || !localStorage.getItem("cjs_access_token")) return

          const role = mapBackendRoleToFrontend(profile.role)

          update((state) => ({
            ...state,

            user: {
              id: profile.id,
              role,
              name: profile.fullName || profile.username,

              email: profile.email,
              phone: profile.phoneNumber || "",

              school: "",
              major: "",
              year: "",

              avatarUrl: profile.avatarUrl,
              accountStatus: profile.accountStatus,
              loginMethod: state.user?.id === profile.id && state.user.role === role ? state.user.loginMethod : undefined,
            },
          }))

          actions.fetchNotifications()

          if (role === "seeker") {
            actions.fetchNotifications(profile.id)
            actions.fetchSavedJobs()
            actions.fetchSchedule()
          } else if (role === "recruiter") {
            actions.fetchNotifications(profile.id)
            ractions.fetchCompanyProfile()
            ractions.fetchQuota()
          } else if (role === "manager") {
            actions.fetchNotifications(profile.id)
            mactions.fetchPackages()
            mactions.fetchTransactions()
          } else if (role === "admin") {
            actions.fetchNotifications(profile.id)
            aactions.fetchUsers()
            aactions.fetchModerationPolicies()
          }
        })
        .catch((error) => {
          if (!controller.signal.aborted) setAuthError(getErrorMessage(error))
        })
        .finally(() => {
          if (!controller.signal.aborted) setAuthReady(true)
        })
    }

    return () => {
      controller.abort()

      window.removeEventListener("cjs-session-expired", expireSession)
    }
  }, [authRevision])

  useEffect(() => {
    if (user?.id) {
      initRealtimeNotifications(user.id)
    } else {
      stopRealtimeNotifications()
    }
    return () => {
      stopRealtimeNotifications()
    }
  }, [user?.id])

  useEffect(() => {
    if (!authReady || authError) return

    if (blocked) navigate(`/login?next=${encodeURIComponent(s.path + (s.query ? "?" + s.query : ""))}`, true, { skipUnsavedConfirmation: true })
    else if (wrongRole) navigate(home, true, { skipUnsavedConfirmation: true })
  }, [authReady, authError, blocked, wrongRole, s.path, s.query, home])

  useEffect(() => {
    const unsubscribe = listenForUnsavedNavigation((proceed) => setPendingNavigation(() => proceed))
    const browserNavigation = (window as Window & { navigation?: BrowserNavigation }).navigation
    let confirmedTraversal: string | null = null

    const onChange = () => {
      normalizeAppLocation()
      setS(parse())
      setPendingNavigation(null)

      if (!window.location.hash) window.scrollTo(0, 0)
    }

    const onBrowserNavigate = (event: Event) => {
      const { navigationType, destination } = event as BrowserNavigateEvent
      if (!browserNavigation || navigationType !== "traverse" || !destination.sameDocument || !event.cancelable) return
      if (confirmedTraversal === destination.key) {
        confirmedTraversal = null
        return
      }
      if (confirmUnsavedNavigation(destination.url, () => {
        confirmedTraversal = destination.key
        void browserNavigation.traverseTo(destination.key).finished.catch(() => {
          if (confirmedTraversal === destination.key) confirmedTraversal = null
        })
      })) event.preventDefault()
    }

    const onClick = (event: MouseEvent) => {
      if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return
      const link = event.target instanceof Element ? event.target.closest("a") : null
      if (!link || link.hasAttribute("download") || (link.target && link.target !== "_self")) return
      const url = new URL(link.href)
      if (url.origin !== window.location.origin || !isAppUrl(url) || (url.hash && !url.hash.startsWith("#/"))) return
      event.preventDefault()
      navigate(url.pathname + url.search + url.hash)
    }
    onChange()
    window.addEventListener("hashchange", onChange)
    window.addEventListener("popstate", onChange)
    document.addEventListener("click", onClick)
    browserNavigation?.addEventListener("navigate", onBrowserNavigate)

    return () => {
      unsubscribe()
      window.removeEventListener("hashchange", onChange)
      window.removeEventListener("popstate", onChange)
      document.removeEventListener("click", onClick)
      browserNavigation?.removeEventListener("navigate", onBrowserNavigate)
    }
  }, [])

  const t = s.params.get("type") || s.params.get("as") || s.params.get("role")
  const kind = t === "seeker" || t === "recruiter" ? t : null

  let page

  switch (s.route) {
    case "jobs":
      page = s.arg && /^\d+$/.test(s.arg)
        ? <JobDetail id={Number(s.arg)} />
        : <Jobs key={s.query} params={s.params} />

      break

    case "job":
      page = <JobDetail id={Number(s.arg)} />

      break

    case "recruiters":
      page = <PublicRecruiterProfile key={s.path} idSegment={s.rest.length === 0 ? s.arg : undefined} />

      break

    case "login":
      page = <Login next={s.params.get("next")} initialKind={kind} />

      break

    case "google-mobile-auth":
      page = <GoogleMobileAuth callback={s.params.get("callback")} />

      break

    case "forgot":
      page = <Forgot />

      break

    case "me":
      page = <Me key={user?.id ?? "anonymous"} />

      break

    case "schedule":
      page = <Schedule />

      break

    case "applications":
      page = (
        <Applications
          key={s.params.get("tab")}
          notificationApplicationId={Number(s.params.get("applicationId"))}
          initialTab={
            s.params.get("tab") === "saved"
              ? "saved"
              : s.params.get("tab") === "offers"
                ? "offers"
                : "applied"
          }
        />
      )

      break

    case "preferences":
      page = <Preferences />

      break

    case "notifications":
      page = user?.role === "admin" ? <AdminNotifications /> : <Notifications />

      break

    case "account":
      page = <Account />

      break

    case "r": {
      const num = Number(s.rest[0])

      switch (s.arg) {
        case "jobs":
          page = s.rest[0] === "new" ? <JobForm key="new" /> : <RJobs key={s.query} />
          break

        case "new":
          page = <JobForm key="new" />
          break

        case "edit":
          page = <JobForm key={`e${num}`} id={num} />
          break

        case "job":
          page = <RJobDetail key={num} id={num} />
          break

        case "candidates":
          page = <Candidates key={s.query} />
          break

        case "candidate":
          page = (
            <RCandidateDetail
              key={`${s.rest[0]}-${s.rest[1]}`}
              jobId={Number(s.rest[0])}
              applicationId={Number(s.rest[1])}
            />
          )
          break

        case "packages":
          page = <Packages />
          break

        case "company":
          page = <Company focusContact={s.params.get("section") === "contact"} />
          break

        case "account":
          page = <RAccount />
          break

        default:
          page = <Dashboard />
      }

      break
    }

    case "admin":
      switch (s.arg) {
        case "users":
          page = <Users />
          break

        case "moderation":
          page = <Moderation />
          break

        case "candidate-scoring":
          page = <CandidateScoring />
          break

        case "reports":
          page = <Reports />
          break

        case "logs":
          page = <Logs />
          break

        case "backups":
          page = <Backups />
          break

        case "notifications":
          page = <AdminNotifications />
          break

        case "account":
          page = <AAccount />
          break

        default:
          page = <ADashboard />
      }

      break

    case "community":
      page = <Community />

      break

    case "info":
      page = <Info slug={s.arg} />

      break

    case "for-recruiters":
      page = <ForRecruiters />

      break

    case "manager":
      switch (s.arg) {
        case "jobs":
          page = <MJobs notificationJobId={Number(s.params.get("jobId"))} />
          break

        case "reports":
          page = <MReports />
          break

        case "community":
          page = <Community />
          break

        case "users":
          page = <MUsers />
          break

        case "packages":
          page = <MPackages />
          break

        case "verifications":
          page = <MVerifications />
          break

        case "tx":
          page = <MTx />
          break

        case "reviews":
          page = <MReviews />
          break

        case "analytics":
          page = <MAnalytics />
          break

        case "history":
          page = <MHistory />
          break

        case "notifications":
          page = <Notifications />
          break

        case "account":
          page = <MAccount />
          break

        default:
          page = <MDash />
      }

      break

    case "register":
      page = <Register key={kind ?? "none"} initial={kind} />

      break

    default:
      page = <Home />
  }

  if (!authReady)
    return (
      <div
        role="status"
        className="grid min-h-screen place-items-center text-brand"
      >
        Đang xác thực phiên đăng nhập…
      </div>
    )

  if (authError)
    return (
      <div className="grid min-h-screen place-content-center gap-4 p-6 text-center">
        <p role="alert" className="text-danger">
          {authError}
        </p>
        <div className="flex justify-center gap-3">
          <Button onClick={() => setAuthRevision((value) => value + 1)}>
            Thử lại
          </Button>
          <Button
            variant="ghost"
            onClick={() =>
              window.dispatchEvent(new Event("cjs-session-expired"))
            }
          >
            Đăng nhập lại
          </Button>
        </div>
      </div>
    )

  const isDashboard =
    isA ||
    isR ||
    isM ||
    s.route === "google-mobile-auth" ||
    (s.route === "notifications" && !!user && user.role !== "seeker")

  return (
    <>
      <div className="flex min-h-screen flex-col" inert={pendingNavigation !== null}>
        <RealtimeNotificationToast />
        <LogoutConfirmModal />
        {!isDashboard && <Header route={s.route} />}
        <div className="flex flex-1 flex-col">
          {blocked || wrongRole ? null : page}
        </div>
        {!isDashboard && <Footer />}
      </div>
      {pendingNavigation && (
        <div onKeyDown={(event) => {
          if (event.key !== "Escape") return
          event.stopPropagation()
          setPendingNavigation(null)
        }}>
          <ConfirmDialog
            open
            title="Rời khỏi trang?"
            description="Các thay đổi bạn đã thực hiện có thể không được lưu."
            cancelLabel="Ở lại"
            confirmLabel="Rời khỏi"
            focusCancel
            onClose={() => setPendingNavigation(null)}
            onConfirm={() => {
              setPendingNavigation(null)
              pendingNavigation()
            }}
          />
        </div>
      )}
    </>
  )
}

