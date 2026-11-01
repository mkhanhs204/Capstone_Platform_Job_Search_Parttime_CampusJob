import { adminApi } from "../../api/admin"

export async function loadUserSummary(signal?: AbortSignal) {
  const [dashboard, blocked, suspended, pending] = await Promise.all([
    adminApi.dashboard({}, signal),
    adminApi.users({ status: "BLOCKED", pageNumber: 1, pageSize: 1 }, signal),
    adminApi.users({ status: "SUSPENDED", pageNumber: 1, pageSize: 1 }, signal),
    adminApi.users({ status: "PENDING_VERIFICATION", pageNumber: 1, pageSize: 1 }, signal),
  ])
  const managed = dashboard.roleDistribution.filter(row =>
    ["JOBSEEKER", "RECRUITER", "MANAGER"].includes(row.role),
  )
  return {
    active: managed.reduce((sum, row) => sum + row.activeUsers, 0),
    managedTotal: managed.reduce((sum, row) => sum + row.totalUsers, 0),
    locked: blocked.totalCount + suspended.totalCount,
    pending: pending.totalCount,
    privileged: dashboard.roleDistribution
      .filter(row => row.role === "ADMIN" || row.role === "MANAGER")
      .reduce((sum, row) => sum + row.totalUsers, 0),
    systemTotal: dashboard.totalUsers,
  }
}
