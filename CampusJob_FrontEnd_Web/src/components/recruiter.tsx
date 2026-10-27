import { useState, type ReactNode } from "react"
import { Button } from "./ui"
import { Modal, areaCls, initials } from "./seeker"
import { OFFER_MS, ractions, type CandStatus, type Candidate, type Criterion, type Mod, type PostStatus, type Posting, useStore } from "../store"

export const recruiterNav = [
  { key: "dash", label: "Bảng điều khiển", href: "#/r" },
  { key: "jobs", label: "Tin tuyển dụng", href: "#/r/jobs" },
  { key: "candidates", label: "Ứng viên", href: "#/r/candidates" },
  { key: "packages", label: "Gói đăng tin", href: "#/r/packages" },
  { key: "company", label: "Hồ sơ công ty", href: "#/r/company" },
  { key: "account", label: "Tài khoản", href: "#/r/account" },
]

export const candLabel: Record<CandStatus, [string, string]> = {
  PENDING: ["Chờ xử lý", "bg-sky text-brand"],
  OFFERED: ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"],
  ACCEPTED: ["Đã nhận việc", "bg-mint text-[#12793a]"],
  REJECTED: ["Đã từ chối", "bg-pink text-[#b4235a]"],
  COMPLETED: ["Hoàn thành", "bg-lilac text-[#5b34c9]"],
  NO_SHOW: ["Vắng mặt", "bg-mist text-ink-soft"],
}
export const postLabel: Record<PostStatus, [string, string]> = {
  DRAFT: ["Bản nháp", "bg-mist text-ink-soft"],
  OPEN: ["Đang tuyển", "bg-mint text-[#12793a]"],
  CLOSED: ["Đã đóng", "bg-pink text-[#b4235a]"],
}
export const modLabel: Record<Mod, [string, string]> = {
  PENDING: ["Đang kiểm duyệt", "bg-butter text-[#8a6a00]"],
  APPROVED: ["Đã duyệt", "bg-mint text-[#12793a]"],
  CHANGES_REQUESTED: ["Cần chỉnh sửa", "bg-peach text-[#a24b00]"],
  REJECTED: ["Bị từ chối", "bg-pink text-[#b4235a]"],
}

export const Pill = ({ t }: { t: [string, string] }) => <span className={`whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${t[1]}`}>{t[0]}</span>

export const payOf = (p: Posting) => {
  const f = (n: number) => n.toLocaleString("vi-VN")
  return `${p.min === p.max ? f(p.min) : `${f(p.min)} – ${f(p.max)}`}đ/${p.unit}`
}

export function RecruiterShell({ active, title, intro, children, action }: { active: string; title: string; intro?: string; children: ReactNode; action?: ReactNode }) {
  const { user, recruiter } = useStore()
  if (!user) return null
  return (
    <div className="wash flex-1">
      <div className="mx-auto grid max-w-6xl gap-8 px-5 py-10 lg:grid-cols-[260px_1fr] lg:py-14">
        <aside className="lg:sticky lg:top-24 lg:h-fit">
          <div className="rounded-[28px] bg-white p-5 shadow-[0_20px_50px_-30px_rgba(29,78,216,.45)]">
            <div className="flex items-center gap-3">
              <span className="grid size-12 place-items-center rounded-2xl bg-navy font-display text-lg font-bold text-sun">{initials(recruiter.company.name)}</span>
              <div className="min-w-0">
                <p className="truncate font-display font-semibold">{recruiter.company.name}</p>
                <p className="truncate text-xs text-ink-soft">{recruiter.company.verified ? "Đã xác minh" : "Chưa xác minh"} · {user.name}</p>
              </div>
            </div>
            <nav className="-mx-1 mt-5 flex gap-1 overflow-x-auto pb-1 lg:mx-0 lg:flex-col lg:overflow-visible lg:pb-0" aria-label="Chức năng nhà tuyển dụng">
              {recruiterNav.map((n) => (
                <a key={n.key} href={n.href} aria-current={active === n.key ? "page" : undefined} className={`flex shrink-0 items-center justify-between gap-3 whitespace-nowrap rounded-2xl px-4 py-2.5 text-sm font-medium transition-colors ${active === n.key ? "bg-brand text-white" : "text-ink-soft hover:bg-mist hover:text-navy"}`}>
                  {n.label}
                </a>
              ))}
            </nav>
          </div>
        </aside>
        <main className="min-w-0">
          <div className="mb-7 flex flex-wrap items-end justify-between gap-4">
            <div>
              <h1 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">{title}</h1>
              {intro && <p className="mt-2 max-w-xl text-ink-soft">{intro}</p>}
            </div>
            {action}
          </div>
          {children}
        </main>
      </div>
    </div>
  )
}

export function Stars({ value, onChange }: { value: number; onChange?: (n: number) => void }) {
  return (
    <div className="flex gap-1" role={onChange ? "radiogroup" : "img"} aria-label={`${value} trên 5 sao`}>
      {[1, 2, 3, 4, 5].map((n) => (
        <button key={n} type="button" disabled={!onChange} role={onChange ? "radio" : undefined} aria-checked={value === n} aria-label={`${n} sao`} onClick={() => onChange?.(n)} className={`text-2xl leading-none ${n <= value ? "text-[#f5b400]" : "text-rule"} ${onChange ? "hover:scale-110" : "cursor-default"}`}>★</button>
      ))}
    </div>
  )
}

export function offerLeft(c: Candidate) {
  if (c.status !== "OFFERED" || !c.offerAt) return null
  const ms = c.offerAt + OFFER_MS - Date.now()
  if (ms <= 0) return "Lời mời đã hết hạn"
  return `Còn ${Math.floor(ms / 3600000)} giờ ${Math.floor((ms % 3600000) / 60000)} phút để phản hồi`
}

export function matchAI(c: Candidate, crit: Criterion[]) {
  const hay = `${c.skills.join(" ")} ${c.intro} ${c.major}`.toLowerCase()
  const rows = crit.map((k) => ({ k, ok: hay.includes(k.value.toLowerCase()) }))
  const match = !crit.length || (rows.every((r) => r.ok || !r.k.required) && rows.some((r) => r.ok))
  return { match, rows }
}

export function CandidateModal({ id, onClose }: { id: number; onClose: () => void }) {
  const { recruiter } = useStore()
  const c = recruiter.cands.find((x) => x.id === id)
  const [rating, setRating] = useState(5)
  const [comment, setComment] = useState("")
  const [confirm, setConfirm] = useState<"" | "reject" | "noshow">("")
  if (!c) return null
  const job = recruiter.postings.find((p) => p.id === c.jobId)
  const left = offerLeft(c)
  const set = (status: CandStatus, extra: Partial<Candidate> = {}) => { ractions.cand(c.id, { status, ...extra }); setConfirm("") }

  return (
    <Modal title="Hồ sơ ứng viên" onClose={onClose}>
      <div className="flex items-center gap-4">
        <span className="grid size-14 place-items-center rounded-2xl bg-sun font-display text-xl font-bold text-navy">{initials(c.name)}</span>
        <div className="min-w-0">
          <p className="font-display text-xl font-bold text-navy">{c.name}</p>
          <p className="text-sm text-ink-soft">{c.school} · {c.major} · Năm {c.year}</p>
        </div>
        <span className="ml-auto"><Pill t={candLabel[c.status]} /></span>
      </div>
      <p className="mt-4 text-sm text-ink-soft">Ứng tuyển: <a href={`#/r/job/${c.jobId}`} onClick={onClose} className="font-semibold text-brand hover:underline">{job?.title}</a> · {c.applied}</p>
      <p className="mt-4 rounded-2xl bg-snow p-4 text-sm leading-relaxed">{c.intro}</p>
      <div className="mt-4 flex flex-wrap gap-2">{c.skills.map((s) => <span key={s} className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">{s}</span>)}</div>
      <dl className="mt-4 grid gap-2 text-sm sm:grid-cols-2">
        <div><dt className="text-ink-soft">Email</dt><dd className="font-medium">{c.email}</dd></div>
        <div><dt className="text-ink-soft">Điện thoại</dt><dd className="font-medium">{c.phone}</dd></div>
        <div><dt className="text-ink-soft">CV đính kèm</dt><dd className="font-medium">{c.cv}</dd></div>
      </dl>

      {c.review && (
        <div className="mt-4 rounded-2xl bg-lilac/60 p-4 text-sm">
          <Stars value={c.review.rating} />
          {c.review.comment && <p className="mt-1">{c.review.comment}</p>}
        </div>
      )}

      {left && <p className="mt-4 rounded-2xl bg-butter px-4 py-2.5 text-sm font-semibold text-[#8a6a00]">{left}</p>}

      {c.status === "COMPLETED" && !c.review && (
        <div className="mt-5 border-t border-rule pt-5">
          <p className="mb-2 text-sm font-semibold">Đánh giá ứng viên (chỉ một lần)</p>
          <Stars value={rating} onChange={setRating} />
          <textarea value={comment} onChange={(e) => setComment(e.target.value)} rows={3} placeholder="Nhận xét về thái độ, sự đúng giờ…" className={`${areaCls} mt-3`} />
          <div className="mt-3"><Button onClick={() => ractions.cand(c.id, { review: { rating, comment: comment.trim() } })}>Gửi đánh giá</Button></div>
        </div>
      )}

      {confirm && (
        <p className="mt-5 rounded-2xl bg-pink px-4 py-3 text-sm font-semibold text-[#b4235a]">
          {confirm === "reject" ? "Từ chối hồ sơ này? Ứng viên sẽ được thông báo." : "Báo ứng viên vắng mặt? Thao tác này được ghi nhận vào hồ sơ của họ."}
        </p>
      )}

      <div className="mt-6 flex flex-wrap justify-end gap-3">
        {confirm ? (
          <>
            <Button variant="ghost" onClick={() => setConfirm("")}>Quay lại</Button>
            <Button onClick={() => set(confirm === "reject" ? "REJECTED" : "NO_SHOW")}>Xác nhận</Button>
          </>
        ) : (
          <>
            {(c.status === "PENDING" || c.status === "OFFERED") && <Button variant="ghost" onClick={() => setConfirm("reject")}>Từ chối</Button>}
            {c.status === "PENDING" && <Button onClick={() => set("OFFERED", { offerAt: Date.now() })}>Gửi lời mời làm việc</Button>}
            {c.status === "OFFERED" && <Button variant="ghost" onClick={() => set("ACCEPTED")}>Ứng viên chấp nhận (demo)</Button>}
            {c.status === "ACCEPTED" && (
              <>
                <Button variant="ghost" onClick={() => setConfirm("noshow")}>Báo vắng mặt</Button>
                <Button onClick={() => set("COMPLETED")}>Xác nhận hoàn thành công việc</Button>
              </>
            )}
          </>
        )}
      </div>
    </Modal>
  )
}
