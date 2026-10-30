import { useState, type ReactNode } from "react"
import { AdminShell } from "../../components/admin"
import { Card } from "../../components/seeker"
import { Button } from "../../components/ui"

const Svg = ({ children, c = "size-4" }: { children: ReactNode; c?: string }) => <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
const ranges = { "09": ["01/09 — 30/09", "tháng 9"], "08": ["01/08 — 31/08", "tháng 8"], "07": ["01/07 — 31/07", "tháng 7"] } as const
type Rk = keyof typeof ranges

const growth = {
  month: { labels: ["T4", "T5", "T6", "T7", "T8", "T9"], seeker: [1180, 1340, 1460, 1610, 1720, 1890], recruiter: [690, 760, 820, 910, 1040, 1150] },
  week: { labels: ["Tuần 1", "Tuần 2", "Tuần 3", "Tuần 4"], seeker: [410, 470, 455, 555], recruiter: [240, 270, 300, 340] },
}
const roles = [["Người tìm việc", 68, "16.585", "bg-brand"], ["Nhà tuyển dụng", 24, "5.854", "bg-aqua"], ["Quản lý", 6, "1.463", "bg-sun"], ["Quản trị viên", 2, "960", "bg-navy"]] as const
const statuses = [["Hoạt động", "ACTIVE", "22.840", "91,9%", "bg-mint", "text-[#12793a]"], ["Chờ xác minh", "PENDING", "1.120", "4,5%", "bg-butter", "text-[#8a6a00]"], ["Tạm ngưng", "SUSPENDED", "180", "0,7%", "bg-peach", "text-[#a24b00]"], ["Đã khóa", "BLOCKED", "380", "1,5%", "bg-pink", "text-[#b4235a]"]] as const

export default function Reports() {
  const [rk, setRk] = useState<Rk>("09")
  const [mode, setMode] = useState<"month" | "week">("month")
  const g = growth[mode]
  const max = 2500

  const kpis: [string, string, ReactNode, string, ReactNode][] = [
    ["Người dùng mới", "2.184", <><b className="text-[#12793a]">↑ +14,2%</b> so với kỳ trước</>, "bg-sky", <><circle cx="9" cy="8" r="3" /><path d="M3.5 19c.8-3.4 2.7-5 5.5-5 1.6 0 2.9.5 3.9 1.6M18 13v6M15 16h6" /></>],
    ["Tổng tài khoản", "24.862", "Đếm tổng bản ghi trong bảng users", "bg-lilac", <><circle cx="9" cy="8" r="3" /><path d="M3.5 19c.8-3.4 2.7-5 5.5-5s4.7 1.6 5.5 5M16 11a2.5 2.5 0 0 0 0-5M17 14c2 .4 3.2 2.1 3.5 5" /></>],
    ["Tài khoản hoạt động", "22.840", <><b className="text-navy">91,9%</b> tổng tài khoản (status = ACTIVE)</>, "bg-mint", <><path d="M12 3 5 6v5c0 4.8 2.9 8.2 7 10 4.1-1.8 7-5.2 7-10V6l-7-3Z" /><path d="m9 12 2 2 4-4" /></>],
    ["Tài khoản đã khóa", "380", <><b className="text-navy">1,5%</b> tài khoản (status = BLOCKED)</>, "bg-pink", <><rect x="5" y="11" width="14" height="9" rx="2" /><path d="M8 11V8a4 4 0 0 1 8 0v3" /></>],
  ]

  const exportCsv = () => {
    const rows = [["Chi so", "Gia tri"], ["Ky bao cao", ranges[rk][0]], ["Nguoi dung moi", "2184"], ["Tong tai khoan", "24862"], ["Tai khoan hoat dong", "22840"], ["Tai khoan da khoa", "380"], ...roles.map(([l, p, c]) => [l, `${c} (${p}%)`]), ...statuses.map(([l, k, c, p]) => [`${l} (${k})`, `${c} (${p})`])]
    const url = URL.createObjectURL(new Blob(["\ufeff" + rows.map((r) => r.map((v) => `"${v}"`).join(",")).join("\n")], { type: "text/csv;charset=utf-8" }))
    Object.assign(document.createElement("a"), { href: url, download: `bao-cao-quan-tri-thang-${rk}.csv` }).click()
    URL.revokeObjectURL(url)
  }

  return (
    <AdminShell active="reports" title="Báo cáo quản trị" intro="Phân tích tăng trưởng, hiệu quả tuyển dụng và vận hành hệ thống theo kỳ báo cáo." action={
      <div className="flex flex-wrap gap-2">
        <label className="relative"><span className="pointer-events-none absolute left-4 top-1/2 -translate-y-1/2 text-brand"><Svg><rect x="4" y="5" width="16" height="15" rx="2" /><path d="M8 3v4M16 3v4M4 10h16" /></Svg></span><select aria-label="Kỳ báo cáo" value={rk} onChange={(e) => setRk(e.target.value as Rk)} className="appearance-none rounded-full border-2 border-navy/15 bg-white py-2.5 pl-11 pr-5 text-sm font-semibold text-navy hover:border-brand focus:border-brand focus:outline-none">{(Object.keys(ranges) as Rk[]).map((k) => <option key={k} value={k}>{ranges[k][0]}</option>)}</select></label>
        <Button variant="accent" className="!px-5 !py-2.5" onClick={exportCsv}><Svg><path d="M12 4v11m0 0-4-4m4 4 4-4M5 20h14" /></Svg>Xuất báo cáo</Button>
      </div>
    }>
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {kpis.map(([l, v, s, tone, icon]) => (
          <div key={l} className={`rounded-[28px] p-5 ${tone}`}>
            <div className="flex items-start justify-between"><p className="text-sm font-semibold text-navy">{l}</p><span className="grid size-9 place-items-center rounded-2xl bg-white/70 text-brand"><Svg>{icon}</Svg></span></div>
            <p className="mt-2 font-display text-4xl font-extrabold text-navy">{v}</p>
            <p className="mt-1 text-xs text-ink-soft">{s}</p>
          </div>
        ))}
      </div>

      <div className="mt-6 grid gap-6 xl:grid-cols-[1.4fr_1fr]">
        <Card>
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div><h2 className="font-display text-lg font-bold text-navy">Tăng trưởng người dùng</h2><p className="mt-1 text-sm text-ink-soft">Theo vai trò Người tìm việc & Nhà tuyển dụng ({mode === "month" ? "6 tháng gần nhất" : `các tuần trong ${ranges[rk][1]}`})</p></div>
            <div role="radiogroup" aria-label="Chu kỳ" className="flex gap-1 rounded-full bg-mist p-1 text-sm font-semibold">{(["month", "week"] as const).map((m) => <button key={m} role="radio" aria-checked={mode === m} onClick={() => setMode(m)} className={`rounded-full px-4 py-1.5 ${mode === m ? "bg-white text-brand shadow" : "text-ink-soft"}`}>{m === "month" ? "Tháng" : "Tuần"}</button>)}</div>
          </div>
          <div className="mt-6 grid h-64 grid-cols-[40px_1fr] gap-2">
            <div className="flex flex-col justify-between pb-7 text-right text-[11px] text-ink-soft"><span>2.500</span><span>1.800</span><span>1.000</span><span>0</span></div>
            <div className="relative flex items-end justify-around border-b border-rule pb-1">
              {[0, 1, 2].map((i) => <span key={i} className="absolute inset-x-0 border-t border-dashed border-rule" style={{ top: `${i * 33}%` }} />)}
              {g.labels.map((lb, i) => (
                <div key={lb} className="relative flex h-full flex-col justify-end">
                  <div className="flex h-full items-end gap-1.5">
                    <span title={`${g.seeker[i]} người tìm việc`} className="w-4 rounded-t-lg bg-brand sm:w-6" style={{ height: `${(g.seeker[i] / (mode === "month" ? max : 700)) * 100}%` }} />
                    <span title={`${g.recruiter[i]} nhà tuyển dụng`} className="w-4 rounded-t-lg bg-aqua/70 sm:w-6" style={{ height: `${(g.recruiter[i] / (mode === "month" ? max : 700)) * 100}%` }} />
                  </div>
                  <span className={`mt-2 text-center text-xs ${i === g.labels.length - 1 ? "font-bold text-navy" : "text-ink-soft"}`}>{lb}</span>
                </div>
              ))}
            </div>
          </div>
          <div className="mt-4 flex gap-5 text-xs font-semibold text-ink-soft"><span className="flex items-center gap-1.5"><i className="size-2.5 rounded-full bg-brand" />Người tìm việc</span><span className="flex items-center gap-1.5"><i className="size-2.5 rounded-full bg-aqua/70" />Nhà tuyển dụng</span></div>
        </Card>

        <Card>
          <div className="flex items-start justify-between"><div><h2 className="font-display text-lg font-bold text-navy">Phân bổ vai trò</h2><p className="mt-1 text-sm text-ink-soft">Cơ cấu quyền hạn trong hệ thống hiện hành</p></div><span className="text-xs font-bold uppercase tracking-wide text-ink-soft">Tỉ trọng</span></div>
          <ul className="mt-6 space-y-5">
            {roles.map(([l, p, c, tone]) => (
              <li key={l}>
                <div className="flex justify-between text-sm"><span className="font-medium text-navy">{l}</span><span className="text-ink-soft"><b className="text-navy">{p}%</b> · {c}</span></div>
                <div className="mt-2 h-2.5 rounded-full bg-mist"><div className={`h-full rounded-full ${tone}`} style={{ width: `${Math.max(p, 2)}%` }} /></div>
              </li>
            ))}
          </ul>
          <div className="mt-6 flex items-center justify-between gap-4 rounded-2xl bg-snow p-4 text-sm ring-1 ring-rule">
            <span className="text-ink-soft">Tài khoản vận hành (Quản lý + Admin): <b className="text-navy">2.423</b></span>
            <span className="text-right text-ink-soft">Tỷ lệ user/admin<br /><b className="text-navy">1:10</b></span>
          </div>
        </Card>
      </div>

      <div className="mt-6 grid gap-6 xl:grid-cols-2">
        <Card>
          <h2 className="font-display text-lg font-bold text-navy">Trạng thái tài khoản</h2>
          <p className="mt-1 text-sm text-ink-soft">Phân loại theo trạng thái người dùng trong cơ sở dữ liệu</p>
          <div className="mt-5 grid gap-3 sm:grid-cols-2">
            {statuses.map(([l, k, c, p, bg, fg]) => (
              <div key={k} className={`rounded-2xl p-4 ${bg}`}>
                <div className="flex items-start justify-between gap-2"><p className="text-sm font-semibold text-navy">{l}</p><span className={`rounded-full bg-white/80 px-2 py-0.5 text-[10px] font-bold ${fg}`}>{k}</span></div>
                <p className="mt-2 font-display text-3xl font-extrabold text-navy">{c}</p>
                <p className="text-xs text-ink-soft">Chiếm {p}</p>
              </div>
            ))}
          </div>
          <div className="mt-5 text-right"><a href="#/a/users" className="inline-flex items-center gap-1 text-sm font-semibold text-brand hover:underline">Xem danh sách người dùng <Svg><path d="M5 12h14m-5-5 5 5-5 5" /></Svg></a></div>
        </Card>

        <Card>
          <h2 className="font-display text-lg font-bold text-navy">Tóm tắt hoạt động hệ thống</h2>
          <p className="mt-1 text-sm text-ink-soft">Ghi nhận từ nhật ký hệ thống trong kỳ báo cáo ({ranges[rk][0]})</p>
          <ul className="mt-5 space-y-3">
            {([
              ["Đăng nhập thành công", "142.850", "lượt", "bg-sky text-brand", <path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" />],
              ["Thay đổi trạng thái tài khoản", "347", "lần", "bg-lilac text-[#5b34c9]", <><circle cx="12" cy="12" r="8" /><path d="M12 8v4l3 2" /></>],
              ["Sự cố lỗi hệ thống (SYSTEM_ERROR)", "18", "sự kiện", "bg-pink text-[#b4235a]", <path d="M12 3 2 20h20L12 3ZM12 10v4M12 17h.01" />],
            ] as const).map(([l, v, u, tone, icon]) => (
              <li key={l} className="flex items-center gap-4 rounded-2xl bg-snow p-4 ring-1 ring-rule">
                <span className={`grid size-10 shrink-0 place-items-center rounded-2xl ${tone}`}><Svg>{icon}</Svg></span>
                <span className="flex-1 text-sm font-medium text-navy">{l}</span>
                <span className="text-sm text-ink-soft"><b className="font-display text-lg text-navy">{v}</b> {u}</span>
              </li>
            ))}
          </ul>
          <div className="mt-5 text-right"><a href="#/a/logs" className="inline-flex items-center gap-1 text-sm font-semibold text-brand hover:underline">Xem nhật ký hệ thống <Svg><path d="M5 12h14m-5-5 5 5-5 5" /></Svg></a></div>
        </Card>
      </div>
    </AdminShell>
  )
}
