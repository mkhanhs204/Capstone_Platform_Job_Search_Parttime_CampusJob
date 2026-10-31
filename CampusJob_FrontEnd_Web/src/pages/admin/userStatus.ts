import type { AccountStatus, AdminUserDetail } from "../../api/admin"

type StatusAccount = Pick<AdminUserDetail, "accountStatus" | "emailVerifiedAtUtc">

export function effectiveUserStatus(user: StatusAccount): AccountStatus {
  return user.accountStatus === "ACTIVE" && !user.emailVerifiedAtUtc
    ? "PENDING_VERIFICATION" : user.accountStatus
}

export function userStatusTransitions(user: StatusAccount): AccountStatus[] {
  const current = effectiveUserStatus(user)
  const candidates: AccountStatus[] = ["ACTIVE", "PENDING_VERIFICATION", "SUSPENDED", "BLOCKED", "DEACTIVATED"]
  return candidates.filter(target => {
    if (target === current) return false
    if (target === "ACTIVE") return !!user.emailVerifiedAtUtc
    if (target === "PENDING_VERIFICATION") return !user.emailVerifiedAtUtc &&
      ["SUSPENDED", "BLOCKED", "DEACTIVATED"].includes(current)
    return true
  })
}
