import { Button } from "./ui"
import { number } from "./adminData"

export default function UsersPagination({ page, totalPages, totalCount, visibleCount, pageSize, loading, onChange, itemLabel = "người dùng" }: {
  page: number
  totalPages: number
  totalCount: number
  visibleCount: number
  pageSize: number
  loading: boolean
  onChange: (page: number) => void
  itemLabel?: string
}) {
  const last = Math.max(1, totalPages)
  const pages = [...new Set([1, last, page - 1, page, page + 1])]
    .filter(value => value >= 1 && value <= last)
    .sort((a, b) => a - b)
  const buttons: (number | string)[] = []
  pages.forEach((value, index) => {
    if (index > 0 && value - pages[index - 1] > 1) buttons.push("gap-" + value)
    buttons.push(value)
  })
  const firstVisible = visibleCount ? (page - 1) * pageSize + 1 : 0
  const lastVisible = visibleCount ? Math.min(totalCount, firstVisible + visibleCount - 1) : 0
  return (
    <div className="mt-4 flex flex-wrap items-center justify-between gap-3 text-sm text-ink-soft">
      <span>Hiển thị {number(firstVisible)}–{number(lastVisible)} / {number(totalCount)} {itemLabel}</span>
      <nav className="flex flex-wrap items-center gap-2" aria-label={`Phân trang ${itemLabel}`}>
        <Button type="button" variant="ghost" disabled={loading || page <= 1} onClick={() => onChange(page - 1)}>Trước</Button>
        {buttons.map(value => typeof value === "number" ? (
          <Button key={value} type="button" variant={value === page ? "primary" : "ghost"} aria-label={`Trang ${value}`} aria-current={value === page ? "page" : undefined} disabled={loading} onClick={() => onChange(value)}>{value}</Button>
        ) : <span key={value} aria-hidden="true">…</span>)}
        <Button type="button" variant="ghost" disabled={loading || page >= last} onClick={() => onChange(page + 1)}>Sau</Button>
      </nav>
    </div>
  )
}
