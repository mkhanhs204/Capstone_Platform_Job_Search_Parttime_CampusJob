import { useState } from "react"
import { JobCard } from "../components/JobCard"
import { Modal, areaCls } from "../components/seeker"
import { Button, linkBtn } from "../components/ui"
import { jobs, payText } from "../data"
import { actions, useStore } from "../store"

function Block({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="border-t border-rule py-8">
      <h2 className="mb-4 font-display text-2xl font-bold">{title}</h2>
      {children}
    </section>
  )
}

function Bullets({ items }: { items: string[] }) {
  return (
    <ul className="space-y-3">
      {items.map((t) => (
        <li key={t} className="flex gap-3 leading-relaxed">
          <span className="mt-2.5 h-px w-4 shrink-0 bg-brand" />
          <span>{t}</span>
        </li>
      ))}
    </ul>
  )
}

export default function JobDetail({ id }: { id: number }) {
  const j = jobs.find((x) => x.id === id)
  const [copied, setCopied] = useState(false)
  const { user, saved, apps, profile } = useStore()
  const [modal, setModal] = useState<null | "apply" | "report">(null)
  const [cv, setCv] = useState("")
  const [note, setNote] = useState("")
  const [reason, setReason] = useState("")
  const [detail, setDetail] = useState("")
  const [err, setErr] = useState("")
  const [done, setDone] = useState("")

  if (!j)
    return (
      <div className="mx-auto max-w-xl px-5 py-24 text-center">
        <h1 className="font-display text-3xl">Không tìm thấy tin tuyển dụng</h1>
        <p className="mt-3 text-ink-soft">Tin này có thể đã hết hạn hoặc bị gỡ.</p>
        <a href="#/jobs" className={`${linkBtn()} mt-6`}>Quay lại danh sách</a>
      </div>
    )

  const similar = jobs.filter((x) => x.id !== j.id && (x.district === j.district || x.cat === j.cat)).slice(0, 3)
  const share = () => {
    navigator.clipboard?.writeText(window.location.href).catch(() => {})
    setCopied(true)
    setTimeout(() => setCopied(false), 1800)
  }
  const gate = `#/login?next=job/${j.id}`
  const isSaved = saved.includes(j.id)
  const applied = apps.find((a) => a.jobId === j.id && a.status !== "Đã rút")
  const cvName = cv || profile.cvs.find((c) => c.id === profile.defaultCv)?.name || ""
  const close = () => {
    setModal(null)
    setErr("")
  }
  const submitApply = () => {
    if (!cvName) return setErr("Vui lòng tải CV trong hồ sơ trước khi ứng tuyển.")
    actions.apply(j.id, cvName, note, j.title)
    close()
    setDone("Đã gửi hồ sơ ứng tuyển.")
  }
  const submitReport = () => {
    if (!reason) return setErr("Vui lòng chọn lý do báo cáo.")
    actions.report(j.id, reason)
    close()
    setDone("Cảm ơn bạn, báo cáo đã được gửi tới quản trị viên.")
  }

  const facts = [
    ["Địa điểm", `${j.district}, Hà Nội`, "Gần các trường đại học trong khu vực"],
    ["Mức lương", payText(j), "Lương tuần · Hỗ trợ ứng trước"],
    ["Thời gian làm việc", j.shift, j.days],
    ["Hạn nộp hồ sơ", j.deadline, "Cập nhật nhanh nhất 2 giờ trước"],
  ]

  return (
    <div className="mx-auto max-w-6xl px-5 py-10">
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-ink-soft">
        <nav>
          <a href="#/home" className="hover:text-ink">Trang chủ</a> / <a href="#/jobs" className="hover:text-ink">Việc làm</a> / {j.district} / <span className="text-ink">{j.title}</span>
        </nav>
        <a href="#/jobs" className="font-medium text-ink hover:text-brand">← Quay lại danh sách việc làm</a>
      </div>

      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white p-7">
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
            <div className="flex items-center gap-2">
              <span className="rounded-full bg-sky px-3 py-1 font-semibold text-brand">Part-time</span>
              <span className="rounded-full bg-mint px-3 py-1 font-semibold text-[#12793a]">Đang tuyển</span>
              <span className="font-mono text-ink-soft">Mã tin: CJS-JOB-{j.id}</span>
            </div>
            <span className="text-brand">Đã xác thực pháp lý & minh bạch bảng lương</span>
          </div>
          <h1 className="mt-5 font-display text-3xl font-bold leading-tight tracking-tight sm:text-4xl">{j.title}</h1>
          <p className="mt-2 text-ink-soft">
            <span className="font-semibold text-ink">{j.company}</span> · {j.tagline}
          </p>
          <dl className="mt-6 grid gap-px overflow-hidden rounded-2xl bg-rule sm:grid-cols-2">
            {facts.map(([k, v, s]) => (
              <div key={k} className="bg-snow p-4">
                <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">{k}</dt>
                <dd className="mt-1 font-semibold">{v}</dd>
                <dd className="text-xs text-ink-soft">{s}</dd>
              </div>
            ))}
          </dl>
        </div>

        <aside className="h-fit rounded-[28px] bg-gradient-to-br from-brand to-[#2a63ff] p-6 text-white">
          {applied ? (
            <a href="#/applications" className={`${linkBtn("accent")} w-full`}>Đã ứng tuyển · {applied.status}</a>
          ) : user ? (
            <button onClick={() => setModal("apply")} className={`${linkBtn("accent")} w-full`}>Ứng tuyển ngay →</button>
          ) : (
            <a href={gate} className={`${linkBtn("accent")} w-full`}>Ứng tuyển ngay →</a>
          )}
          <p className="mt-3 text-center text-xs text-snow/70">{user ? "Hồ sơ và CV mặc định của bạn sẽ được gửi kèm" : "Đăng nhập để ứng tuyển và theo dõi trạng thái"}</p>
          <div className="mt-5 grid grid-cols-2 gap-2">
            {user ? (
              <button
                onClick={() => actions.toggleSave(j.id)}
                aria-pressed={isSaved}
                className={`rounded-full px-3 py-2.5 text-sm font-medium transition-all ${
                  isSaved
                    ? "bg-white text-navy font-semibold shadow-sm"
                    : "border border-white/40 text-white hover:bg-white/15"
                }`}
              >
                {isSaved ? "✓ Đã lưu" : "Lưu tin"}
              </button>
            ) : (
              <a href={gate} className="rounded-full border border-white/40 px-3 py-2.5 text-center text-sm font-medium hover:bg-white/15">Lưu tin</a>
            )}
            <button onClick={share} className="rounded-full border border-white/40 px-3 py-2.5 text-sm font-medium hover:bg-white/15">{copied ? "Đã sao chép" : "Chia sẻ"}</button>
          </div>
          {user ? (
            <button onClick={() => setModal("report")} className="mt-4 block w-full text-center text-xs text-snow/70 underline underline-offset-4 hover:text-snow">Báo cáo tin tuyển dụng này</button>
          ) : (
            <a href={gate} className="mt-4 block text-center text-xs text-snow/70 underline underline-offset-4 hover:text-snow">Báo cáo tin tuyển dụng này</a>
          )}
          {done && <p role="status" className="mt-4 rounded-2xl bg-white/15 px-3 py-2 text-center text-xs font-semibold">{done}</p>}
        </aside>
      </div>

      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white px-7">
          <Block title="Mô tả công việc"><Bullets items={j.desc} /></Block>
          <Block title="Yêu cầu công việc"><Bullets items={j.req} /></Block>
          <Block title="Quyền lợi & Đãi ngộ">
            <div className="grid gap-px overflow-hidden rounded-2xl bg-rule sm:grid-cols-2">
              {[
                ["Lương thưởng minh bạch", `${payText(j)} căn cứ năng lực và kỹ năng; thưởng theo hiệu suất được phân chia minh bạch.`],
                ["Xoay ca linh hoạt", "Được ưu tiên đổi ca, hoán đổi ca giữa sinh viên khi trùng lịch thi cử, thực tập hoặc đồ án."],
                ["Đào tạo & chứng nhận", "Cấp chứng nhận kinh nghiệm làm việc sau 6 tháng, tạo lợi thế lớn cho CV sinh viên."],
                ["Chính sách nội bộ", "Hỗ trợ ăn ca, đồng phục và ưu đãi nội bộ hằng tháng."],
              ].map(([t, d]) => (
                <div key={t} className="bg-snow p-4">
                  <h3 className="font-semibold">{t}</h3>
                  <p className="mt-1 text-sm leading-relaxed text-ink-soft">{d}</p>
                </div>
              ))}
            </div>
          </Block>
          <Block title="Thời gian & Lịch làm việc chi tiết">
            <dl className="grid gap-4 sm:grid-cols-3">
              {[["Khung giờ", j.shift], ["Tần suất làm việc", j.days], ["Hình thức thanh toán", "Theo tuần / Tháng"]].map(([k, v]) => (
                <div key={k} className="border-l-2 border-sun pl-3">
                  <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">{k}</dt>
                  <dd className="mt-1 font-semibold">{v}</dd>
                </div>
              ))}
            </dl>
            <p className="mt-5 rounded-2xl bg-sky px-4 py-3 text-sm text-ink-soft">Sinh viên cập nhật lịch rảnh hằng tuần trên giao diện CJS trước 20:00 thứ Sáu. Quản lý cửa hàng sẽ đối soát và gửi bảng phân ca hoàn chỉnh vào 12:00 Chủ nhật.</p>
          </Block>
          <Block title="Địa điểm làm việc & Bản đồ">
            <p className="font-medium">{j.company} · {j.district}, Hà Nội</p>
            <p className="mt-1 text-sm text-ink-soft">Khoảng cách đi bộ: ĐH Quốc gia HN (5 phút), ĐH Sư phạm Hà Nội (7 phút).</p>
            <svg viewBox="0 0 600 220" className="mt-4 w-full rounded-2xl border border-rule bg-sky" role="img" aria-label="Sơ đồ khu vực làm việc">
              <g fill="none" stroke="#fff" strokeWidth="10"><path d="M0 150 C150 120 250 190 600 90" /><path d="M120 0 L200 220" /><path d="M380 0 C400 80 360 140 420 220" /></g>
              <g fill="none" stroke="#c6d5ca" strokeWidth="3"><path d="M0 60 L600 40" /><path d="M0 200 L600 170" /><path d="M290 0 L270 220" /></g>
              <path d="M470 220 C500 170 560 160 600 120 L600 220Z" fill="#b9d0d8" />
              <circle cx="300" cy="105" r="22" fill="#e9a620" fillOpacity=".3" />
              <circle cx="300" cy="105" r="9" fill="#174c3c" stroke="#fff" strokeWidth="3" />
            </svg>
            <p className="mt-2 text-xs text-ink-soft">Sơ đồ minh họa; vị trí chính xác hiển thị sau khi hồ sơ được chấp nhận.</p>
          </Block>
        </div>

        <aside className="space-y-6">
          <div className="rounded-3xl border border-rule bg-white p-6">
            <h2 className="font-display text-lg">Tóm tắt công việc</h2>
            <dl className="mt-4 divide-y divide-rule text-sm">
              {[["Mức lương", payText(j)], ["Hình thức làm việc", "Part-time sinh viên"], ["Khung giờ ca", j.shift], ["Số lượng tuyển", `${String(j.slots).padStart(2, "0")} nhân sự`], ["Yêu cầu giới tính", "Không yêu cầu"], ["Hạn nộp hồ sơ", j.deadline], ["Tình trạng nhận", "Đang tiếp nhận CV"]].map(([k, v]) => (
                <div key={k} className="flex justify-between gap-4 py-2.5"><dt className="text-ink-soft">{k}</dt><dd className="text-right font-medium">{v}</dd></div>
              ))}
            </dl>
          </div>
          <div className="rounded-3xl border border-rule bg-white p-6">
            <div className="flex items-center gap-3">
              <span className="grid size-11 place-items-center rounded-2xl bg-sky font-display text-sm font-bold text-brand">{j.company.split(" ").map((w) => w[0]).join("").slice(0, 3).toUpperCase()}</span>
              <div><p className="font-semibold">{j.company}</p><p className="text-xs text-ink-soft">{j.tagline}</p></div>
            </div>
            <ul className="mt-4 space-y-1.5 text-sm text-ink-soft">
              <li>Quy mô: 50 – 100 nhân viên (5 cơ sở)</li>
              <li>Đang mở trên CJS: 04 vị trí part-time</li>
            </ul>
          </div>
          <p className="rounded-2xl border-l-2 border-sun bg-mist/70 p-4 text-sm leading-relaxed text-ink-soft">
            <strong className="text-ink">Lưu ý an toàn lao động CJS.</strong> Tuyệt đối KHÔNG nộp bất kỳ khoản phí đặt cọc, giữ chỗ hoặc phí đào tạo nào. Nếu phát hiện vi phạm, vui lòng nhấn Báo cáo tin ngay lập tức.
          </p>
        </aside>
      </div>

      {similar.length > 0 && (
        <section className="mt-14">
          <div className="mb-5 flex items-end justify-between">
            <div>
              <h2 className="font-display text-2xl font-bold">Việc làm tương tự tại {j.district}</h2>
              <p className="text-sm text-ink-soft">Các cơ hội part-time phù hợp với lịch học đại học.</p>
            </div>
            <a href="#/jobs" className="text-sm font-semibold text-brand underline-offset-4 hover:underline">Xem thêm việc làm khác →</a>
          </div>
          <div className="grid gap-4 md:grid-cols-3">{similar.map((s) => <JobCard key={s.id} j={s} />)}</div>
        </section>
      )}

      {modal === "apply" && (
        <Modal title="Ứng tuyển vị trí này" onClose={close}>
          <p className="text-sm text-ink-soft">{j.title} · {j.company}</p>
          <label className="mt-5 block text-sm font-semibold">
            CV gửi kèm
            <select value={cvName} onChange={(e) => setCv(e.target.value)} className={`${areaCls} mt-1.5`}>
              {profile.cvs.map((c) => <option key={c.id}>{c.name}</option>)}
              {!profile.cvs.length && <option value="">Chưa có CV</option>}
            </select>
          </label>
          <label className="mt-4 block text-sm font-semibold">
            Lời nhắn cho nhà tuyển dụng (không bắt buộc)
            <textarea value={note} onChange={(e) => setNote(e.target.value)} rows={4} maxLength={300} className={`${areaCls} mt-1.5`} placeholder="Giới thiệu ngắn và khung giờ bạn có thể làm." />
          </label>
          {err && <p role="alert" className="mt-3 text-sm text-danger">{err} <a href="#/me" className="font-semibold underline">Mở hồ sơ</a></p>}
          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={close}>Hủy</Button>
            <Button onClick={submitApply}>Gửi hồ sơ</Button>
          </div>
        </Modal>
      )}

      {modal === "report" && (
        <Modal title="Báo cáo tin tuyển dụng" onClose={close}>
          <fieldset>
            <legend className="text-sm font-semibold">Lý do</legend>
            <div className="mt-2 space-y-2">
              {["Yêu cầu đặt cọc hoặc thu phí", "Thông tin sai lệch hoặc lừa đảo", "Nội dung không phù hợp", "Khác"].map((r) => (
                <label key={r} className="flex cursor-pointer items-center gap-3 rounded-2xl border-2 border-rule px-4 py-2.5 text-sm has-[:checked]:border-brand has-[:checked]:bg-sky">
                  <input type="radio" name="reason" checked={reason === r} onChange={() => setReason(r)} className="accent-[var(--color-brand)]" />
                  {r}
                </label>
              ))}
            </div>
          </fieldset>
          <textarea value={detail} onChange={(e) => setDetail(e.target.value)} rows={3} className={`${areaCls} mt-4`} placeholder="Mô tả thêm (không bắt buộc)" aria-label="Mô tả thêm" />
          {err && <p role="alert" className="mt-3 text-sm text-danger">{err}</p>}
          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={close}>Hủy</Button>
            <Button onClick={submitReport}>Gửi báo cáo</Button>
          </div>
        </Modal>
      )}
    </div>
  )
}
