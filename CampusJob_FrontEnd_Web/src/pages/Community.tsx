import { useState } from "react"
import { cactions, useStore } from "../store"
import { Button } from "../components/ui"
import { areaCls, initials } from "../components/seeker"

const reasons = ["Spam / quảng cáo", "Lừa đảo", "Ngôn ngữ xúc phạm", "Nội dung không phù hợp"]

export default function Community() {
  const { manager: m, user } = useStore()
  const [text, setText] = useState("")
  const [msg, setMsg] = useState("")
  const [open, setOpen] = useState<number | null>(null)
  const [reply, setReply] = useState("")
  const [rep, setRep] = useState<number | null>(null)
  const posts = m.community.filter((c) => !c.parent && c.vis !== "HIDDEN")
  const kids = (id: number) => m.community.filter((c) => c.parent === id && c.vis !== "HIDDEN")
  const canPost = !!user && user.role !== "admin" && user.role !== "manager"

  const send = (e: React.FormEvent, parent?: number) => {
    e.preventDefault()
    const t = (parent ? reply : text).trim()
    if (!t) return
    const hit = cactions.add(t, parent)
    setMsg(hit ? "Nội dung của bạn đang chờ quản lý kiểm duyệt trước khi hiển thị." : "")
    parent ? setReply("") : setText("")
  }

  return (
    <div className="wash flex-1">
      <div className="mx-auto max-w-3xl px-5 py-10 lg:py-14">
        <h1 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">Cộng đồng</h1>
        <p className="mt-2 text-ink-soft">Chia sẻ kinh nghiệm đi làm thêm. Nội dung vi phạm có thể bị báo cáo và ẩn bởi quản lý.</p>

        <div className="mt-6 rounded-[28px] bg-white p-5">
          {canPost ? (
            <form onSubmit={(e) => send(e)}>
              <label className="sr-only" htmlFor="post">Nội dung bài viết</label>
              <textarea id="post" rows={3} value={text} onChange={(e) => setText(e.target.value)} placeholder="Bạn muốn chia sẻ điều gì?" className={areaCls} />
              <div className="mt-3 flex justify-end"><Button type="submit" disabled={!text.trim()}>Đăng bài</Button></div>
            </form>
          ) : <p className="text-sm text-ink-soft">{user ? "Chỉ tài khoản Sinh viên và Nhà tuyển dụng mới đăng bài được." : <>Hãy <a href="#/login?next=community" className="font-semibold text-brand underline">đăng nhập</a> để đăng bài và bình luận.</>}</p>}
          {msg && <p role="status" className="mt-3 rounded-2xl bg-butter px-4 py-2.5 text-sm font-semibold text-[#8a6a00]">{msg}</p>}
        </div>

        <div className="mt-6 grid gap-4">
          {posts.map((p) => (
            <article key={p.id} className="rounded-[28px] bg-white p-5">
              <div className="flex items-center gap-3">
                <span className="grid size-10 place-items-center rounded-full bg-sky font-display text-sm font-bold text-brand">{initials(p.author)}</span>
                <div><p className="font-semibold">{p.author}</p><p className="text-xs text-ink-soft">{p.at}{p.vis === "PENDING_REVIEW" ? " · đang chờ kiểm duyệt" : ""}</p></div>
              </div>
              <p className="mt-3 text-sm leading-6">{p.text}</p>
              <div className="mt-3 flex gap-4 text-sm font-semibold">
                <button className="text-brand hover:underline" onClick={() => setOpen(open === p.id ? null : p.id)}>Bình luận ({kids(p.id).length})</button>
                {user && <button className="text-ink-soft hover:text-danger" onClick={() => setRep(p.id)}>Báo cáo</button>}
              </div>
              {open === p.id && (
                <div className="mt-4 space-y-3 border-t border-rule pt-4">
                  {kids(p.id).map((c) => <p key={c.id} className="rounded-2xl bg-snow px-4 py-2.5 text-sm"><b>{c.author}</b> · {c.text}{user && <button className="ml-2 text-xs text-ink-soft hover:text-danger" onClick={() => setRep(c.id)}>Báo cáo</button>}</p>)}
                  {canPost && <form onSubmit={(e) => send(e, p.id)} className="flex gap-2"><input aria-label="Bình luận" value={reply} onChange={(e) => setReply(e.target.value)} placeholder="Viết bình luận…" className={areaCls} /><Button type="submit" disabled={!reply.trim()}>Gửi</Button></form>}
                </div>
              )}
            </article>
          ))}
          {!posts.length && <p className="rounded-[28px] bg-white p-8 text-center text-ink-soft">Chưa có bài viết nào.</p>}
        </div>
      </div>
      {rep !== null && (
        <div className="fixed inset-0 z-50 grid place-items-center bg-navy/40 p-4" role="dialog" aria-modal="true" aria-label="Báo cáo nội dung">
          <div className="w-full max-w-sm rounded-[28px] bg-white p-6">
            <h2 className="font-display text-xl font-bold text-navy">Báo cáo nội dung</h2>
            <div className="mt-4 grid gap-2">{reasons.map((r) => <button key={r} className="rounded-2xl border-2 border-rule px-4 py-2.5 text-left text-sm font-medium hover:border-brand" onClick={() => { cactions.report(rep, r); setRep(null); setMsg("Cảm ơn bạn, báo cáo đã được gửi tới quản lý.") }}>{r}</button>)}</div>
            <div className="mt-4 text-right"><Button variant="ghost" onClick={() => setRep(null)}>Hủy</Button></div>
          </div>
        </div>
      )}
    </div>
  )
}
