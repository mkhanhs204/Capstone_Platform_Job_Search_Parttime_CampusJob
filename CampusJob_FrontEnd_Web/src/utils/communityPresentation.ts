export function formatCommunityTime(value: string): string {
  const utc = /[zZ]$|[+-]\d{2}:?\d{2}$/.test(value) ? value : `${value}Z`
  const date = new Date(utc)
  if (Number.isNaN(date.getTime())) return "—"
  return date.toLocaleString("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit",
  })
}

export function formatRelativeTime(value?: string): string {
  if (!value) return "Vừa xong"
  const utc = /[zZ]$|[+-]\d{2}:?\d{2}$/.test(value) ? value : `${value}Z`
  const date = new Date(utc)
  if (Number.isNaN(date.getTime())) return "—"
  const diffSec = Math.floor((Date.now() - date.getTime()) / 1000)
  if (diffSec < 60) return "Vừa xong"
  const diffMin = Math.floor(diffSec / 60)
  if (diffMin < 60) return `${diffMin} phút trước`
  const diffHours = Math.floor(diffMin / 60)
  if (diffHours < 24) return `${diffHours} giờ trước`
  const diffDays = Math.floor(diffHours / 24)
  if (diffDays === 1) return "Hôm qua"
  if (diffDays < 7) return `${diffDays} ngày trước`
  return date.toLocaleDateString("vi-VN", { day: "2-digit", month: "2-digit" })
}

export function mergeCommunityPosts<T extends { id: number; isHidden: boolean; authorId: string }>(publicPosts: T[], ownPosts: T[], userId?: string): T[] {
  const combined = new Map(publicPosts.filter((post) => !post.isHidden).map((post) => [post.id, post]))
  for (const post of ownPosts) if (userId && post.authorId === userId) combined.set(post.id, post)
  return [...combined.values()]
}
