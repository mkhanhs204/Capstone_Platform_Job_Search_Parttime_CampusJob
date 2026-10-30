import { useEffect, useState } from "react"
import { Footer, Header } from "./components/ui"
import Forgot from "./pages/Forgot"
import Home from "./pages/Home"
import JobDetail from "./pages/JobDetail"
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
import Logs from "./pages/admin/Logs"
import Moderation from "./pages/admin/Moderation"
import Reports from "./pages/admin/Reports"
import Users from "./pages/admin/Users"
import MDash from "./pages/manager/Dashboard"
import MJobs from "./pages/manager/Jobs"
import MReports from "./pages/manager/Reports"
import MCommunity from "./pages/manager/Community"
import MUsers from "./pages/manager/Users"
import MPackages from "./pages/manager/Packages"
import MTx from "./pages/manager/Transactions"
import MReviews from "./pages/manager/Reviews"
import MAnalytics from "./pages/manager/Analytics"
import MHistory from "./pages/manager/History"
import Community from "./pages/Community"
import Info from "./pages/Info"
import MAccount from "./pages/manager/Account"
import { useStore, update, actions, ractions, aactions, mactions } from "./store"
import { authApi, mapBackendRoleToFrontend } from "./api"

const seekerOnly = ["me", "schedule", "applications", "preferences", "account"]
const guarded = [...seekerOnly, "notifications"]

function parse() {
  const raw = window.location.hash.replace(/^#\/?/, "")
  const [path, query = ""] = raw.split("?")
  const [route = "home", arg] = path.split("/")
  return { route, arg, rest: path.split("/").slice(2), query, params: new URLSearchParams(query) }
}

export default function App() {
  const [s, setS] = useState(parse)
  const { user } = useStore()
  const isR = s.route === "r"
  const isA = s.route === "a"
  const isM = s.route === "m"
  const blocked = (guarded.includes(s.route) || isR || isA || isM) && !user
  const home = user?.role === "admin" ? "#/a" : user?.role === "manager" ? "#/m" : user?.role === "recruiter" ? "#/r" : "#/me"
  const wrongRole = !!user && ((isR && user.role !== "recruiter") || (isA && user.role !== "admin") || (isM && user.role !== "manager") || (seekerOnly.includes(s.route) && user.role !== undefined && user.role !== "seeker"))

  useEffect(() => {
    const token = localStorage.getItem("cjs_access_token")
    if (token) {
      authApi
        .getMyProfile()
        .then((profile) => {
          const userRole = mapBackendRoleToFrontend(profile.role)
          update((st) => ({
            ...st,
            user: {
              ...(st.user ?? {
                phone: profile.phoneNumber || "",
                school: "",
                major: "",
                year: "",
              }),
              id: profile.id,
              role: userRole,
              name: profile.fullName || profile.username,
              email: profile.email,
              phone: profile.phoneNumber || st.user?.phone || "",
              avatarUrl: profile.avatarUrl,
              accountStatus: profile.accountStatus,
            },
          }))

          actions.fetchNotifications()

          if (userRole === "seeker") {
            actions.fetchSavedJobs()
            actions.fetchSchedule()
          } else if (userRole === "recruiter") {
            ractions.fetchCompanyProfile()
            ractions.fetchQuota()
          } else if (userRole === "manager") {
            mactions.fetchPackages()
            mactions.fetchTransactions()
          } else if (userRole === "admin") {
            aactions.fetchUsers()
            aactions.fetchModerationPolicies()
          }
        })
        .catch(() => {
          // Token expired or invalid
        })
    }
  }, [])

  useEffect(() => {
    if (blocked) window.location.hash = `#/login?next=${s.route}`
    else if (wrongRole) window.location.hash = home
  }, [blocked, wrongRole, s.route, home])

  useEffect(() => {
    const onChange = () => {
      setS(parse())
      window.scrollTo(0, 0)
    }
    window.addEventListener("hashchange", onChange)
    return () => window.removeEventListener("hashchange", onChange)
  }, [])

  const t = s.params.get("type")
  const kind = t === "seeker" || t === "recruiter" ? t : null

  let page
  switch (s.route) {
    case "jobs":
      page = <Jobs key={s.query} params={s.params} />
      break
    case "job":
      page = <JobDetail id={Number(s.arg)} />
      break
    case "login":
      page = <Login next={s.params.get("next")} />
      break
    case "forgot":
      page = <Forgot />
      break
    case "me":
      page = <Me />
      break
    case "schedule":
      page = <Schedule />
      break
    case "applications":
      page = <Applications key={s.params.get("tab")} initialTab={s.params.get("tab") === "saved" ? "saved" : "applied"} />
      break
    case "preferences":
      page = <Preferences />
      break
    case "notifications":
      page = <Notifications />
      break
    case "account":
      page = <Account />
      break
    case "r": {
      const num = Number(s.rest[0])
      switch (s.arg) {
        case "jobs": page = <RJobs />; break
        case "new": page = <JobForm key="new" />; break
        case "edit": page = <JobForm key={`e${num}`} id={num} />; break
        case "job": page = <RJobDetail key={num} id={num} />; break
        case "candidates": page = <Candidates />; break
        case "packages": page = <Packages />; break
        case "company": page = <Company />; break
        case "account": page = <RAccount />; break
        default: page = <Dashboard />
      }
      break
    }
    case "a":
      switch (s.arg) {
        case "users": page = <Users />; break
        case "moderation": page = <Moderation />; break
        case "reports": page = <Reports />; break
        case "logs": page = <Logs />; break
        case "backups": page = <Backups />; break
        case "account": page = <AAccount />; break
        default: page = <ADashboard />
      }
      break
    case "community":
      page = <Community />
      break
    case "info":
      page = <Info slug={s.arg} />
      break
    case "m":
      switch (s.arg) {
        case "jobs": page = <MJobs />; break
        case "reports": page = <MReports />; break
        case "community": page = <MCommunity />; break
        case "users": page = <MUsers />; break
        case "packages": page = <MPackages />; break
        case "tx": page = <MTx />; break
        case "reviews": page = <MReviews />; break
        case "analytics": page = <MAnalytics />; break
        case "history": page = <MHistory />; break
        case "account": page = <MAccount />; break
        default: page = <MDash />
      }
      break
    case "register":
      page = <Register key={kind ?? "none"} initial={kind} />
      break
    default:
      page = <Home />
  }

  const dashboardConsole = (isA || isM || isR) && !!user

  return (
    <div className="flex min-h-screen flex-col">
      {!dashboardConsole && <Header route={s.route} />}
      <div className="flex flex-1 flex-col">{blocked || wrongRole ? null : page}</div>
      {!dashboardConsole && <Footer />}
    </div>
  )
}
