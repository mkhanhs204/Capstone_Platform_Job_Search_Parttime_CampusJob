import { useState, type ReactNode } from "react"
import { AdminShell } from "../../components/admin"
import { linkBtn } from "../../components/ui"

type Range = "today" | "7d" | "30d"
type IconName = "grid" | "users" | "shield" | "list" | "report" | "database" | "key" | "logout" | "search" | "bell" | "userPlus" | "check" | "cloud" | "arrow" | "trend" | "edit" | "sliders"


const rangeData: Record<Range, { label: string; total: string; active: string; newbies: string; delta: string; trend: number[]; peak: string; average: string }> = {
  today: { label: "Hôm nay", total: "24.862", active: "23.491", newbies: "286", delta: "+5,1%", trend: [16, 18, 17, 21, 19, 23, 24], peak: "lúc 20:00 với 24.112 người dùng", average: "18.240" },
  "7d": { label: "7 ngày qua", total: "24.862", active: "23.491", newbies: "1.984", delta: "+15,2%", trend: [16.8, 17.6, 18.9, 18.2, 20.4, 22.1, 24.8], peak: "vào Chủ nhật với 24.862 người dùng", average: "18.240" },
  "30d": { label: "30 ngày qua", total: "24.862", active: "23.491", newbies: "7.426", delta: "+28,6%", trend: [12, 14, 13, 17, 19, 21, 24.8], peak: "vào ngày 30 với 24.862 người dùng", average: "17.016" },
}

const roles = [
  ["Người tìm việc", "17.420", 70.1, "#1d4ed8"],
  ["Nhà tuyển dụng", "5.806", 23.4, "#19c8e0"],
  ["Quản lý", "1.518", 6.1, "#ffd426"],
  ["Quản trị viên", "118", 0.4, "#0a1a4a"],
] as const

const growth = [
  ["T2", 220, 120], ["T3", 245, 140], ["T4", 265, 125], ["T5", 250, 135], ["T6", 225, 170], ["T7", 285, 180], ["CN", 245, 130],
] as const

const activities = [
  ["Tài khoản người dùng được tạo", "Hồ sơ người tìm việc mới đăng ký thành công", "3 phút trước", "userPlus"],
  ["Tài khoản được cập nhật", "Điều chỉnh thông tin và quyền hạn người dùng", "12 phút trước", "edit"],
  ["Quy tắc kiểm duyệt được cập nhật", "Cập nhật danh mục và từ khóa lọc tự động", "24 phút trước", "sliders"],
  ["Sao lưu dữ liệu thành công", "Sao lưu định kỳ cơ sở dữ liệu hệ thống hoàn tất", "1 giờ trước", "database"],
] as const

function Icon({ name, className = "size-4" }: { name: IconName; className?: string }) {
  const paths: Record<IconName, ReactNode> = {
    grid: <><rect x="4" y="4" width="6" height="6" rx="1" /><rect x="14" y="4" width="6" height="6" rx="1" /><rect x="4" y="14" width="6" height="6" rx="1" /><rect x="14" y="14" width="6" height="6" rx="1" /></>,
    users: <><circle cx="9" cy="8" r="3" /><path d="M3.5 19c.8-3.4 2.7-5 5.5-5s4.7 1.6 5.5 5M16 11a2.5 2.5 0 0 0 0-5M17 14c2 .4 3.2 2.1 3.5 5" /></>,
    shield: <><path d="M12 3 5 6v5c0 4.8 2.9 8.2 7 10 4.1-1.8 7-5.2 7-10V6l-7-3Z" /><path d="m9 12 2 2 4-4" /></>,
    list: <><path d="M9 6h11M9 12h11M9 18h11" /><path d="M4 6h.01M4 12h.01M4 18h.01" /></>,
    report: <><path d="M5 20V10M12 20V4M19 20v-7" /><path d="M3 20h18" /></>,
    database: <><ellipse cx="12" cy="5" rx="7" ry="3" /><path d="M5 5v6c0 1.7 3.1 3 7 3s7-1.3 7-3V5M5 11v6c0 1.7 3.1 3 7 3s7-1.3 7-3v-6" /></>,
    key: <><circle cx="8" cy="15" r="4" /><path d="m11 12 8-8M16 7l2 2M14 9l2 2" /></>,
    logout: <><path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" /></>,
    search: <><circle cx="11" cy="11" r="6" /><path d="m16 16 4 4" /></>,
    bell: <><path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4l2-2ZM10 20h4" /></>,
    userPlus: <><circle cx="9" cy="8" r="3" /><path d="M3.5 19c.8-3.4 2.7-5 5.5-5 1.6 0 2.9.5 3.9 1.6M18 13v6M15 16h6" /></>,
    check: <><circle cx="12" cy="12" r="8" /><path d="m8.5 12 2.3 2.3 4.7-4.8" /></>,
    cloud: <><path d="M7 18h10a4 4 0 0 0 .5-8A6 6 0 0 0 6 8.5 4.8 4.8 0 0 0 7 18Z" /><path d="m9 13 2 2 4-4" /></>,
    arrow: <path d="M5 12h14m-5-5 5 5-5 5" />,
    trend: <><path d="m4 17 6-6 4 4 6-8" /><path d="M15 7h5v5" /></>,
    edit: <><circle cx="9" cy="8" r="3" /><path d="M3.5 19c.8-3.4 2.7-5 5.5-5M14 20l1-4 4-4 3 3-4 4-4 1Z" /></>,
    sliders: <><path d="M4 7h7M15 7h5M4 17h3M11 17h9" /><circle cx="13" cy="7" r="2" /><circle cx="9" cy="17" r="2" /></>,
  }
  return <svg viewBox="0 0 24 24" className={className} fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>
}

function Panel({ children, className = "" }: { children: ReactNode; className?: string }) {
  return <section className={`rounded-[28px] bg-white p-6 shadow-[0_20px_50px_-30px_rgba(29,78,216,.45)] ${className}`}>{children}</section>
}

function PanelHead({ title, intro, aside }: { title: string; intro?: string; aside?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h2 className="font-display text-lg font-bold text-navy">{title}</h2>{intro && <p className="mt-1 text-sm text-ink-soft">{intro}</p>}</div>
      {aside}
    </div>
  )
}

const Badge = ({ children }: { children: ReactNode }) => <span className="inline-flex items-center gap-1 whitespace-nowrap rounded-full bg-mint px-3 py-1 text-xs font-bold text-[#12793a]">{children}</span>
const MoreLink = ({ href, children }: { href: string; children: ReactNode }) => <a href={href} className="inline-flex items-center gap-1 text-sm font-semibold text-brand hover:underline">{children}<Icon name="arrow" className="size-4" /></a>

function Kpi({ title, value, sub, icon, tone, badge, children }: { title: string; value: string; sub: string; icon: IconName; tone: string; badge?: ReactNode; children: ReactNode }) {
  return (
    <div className={`flex min-h-44 flex-col rounded-[28px] p-5 ${tone}`}>
      <div className="flex items-start justify-between gap-3"><p className="text-sm font-semibold text-navy">{title}</p><span className="grid size-9 place-items-center rounded-2xl bg-white/70 text-brand"><Icon name={icon} /></span></div>
      <div className="mt-2 flex flex-wrap items-center gap-2"><p className="font-display text-4xl font-extrabold text-navy">{value}</p>{badge}</div>
      <p className="mt-1 text-xs text-ink-soft">{sub}</p>
      <div className="mt-auto pt-4">{children}</div>
    </div>
  )
}

function LineChart({ values }: { values: number[] }) {
  const min = Math.min(...values) - 2
  const max = Math.max(...values) + 1
  const points = values.map((v, i) => [24 + i * 92, 220 - ((v - min) / (max - min)) * 175])
  const line = points.map(([x, y], i) => `${i ? "L" : "M"}${x},${y}`).join(" ")
  return (
    <svg viewBox="0 0 600 250" className="h-full w-full overflow-visible" role="img" aria-label="Biểu đồ xu hướng người dùng hoạt động">
      <defs><linearGradient id="trendFill" x1="0" x2="0" y1="0" y2="1"><stop offset="0" stopColor="#1d4ed8" stopOpacity=".22" /><stop offset="1" stopColor="#1d4ed8" stopOpacity="0" /></linearGradient></defs>
      {[45, 95, 145, 195].map((y) => <line key={y} x1="20" x2="580" y1={y} y2={y} stroke="#d9e3f7" strokeDasharray="4 6" />)}
      <path d={`${line} L576,230 L24,230 Z`} fill="url(#trendFill)" />
      <path d={line} fill="none" stroke="#1d4ed8" strokeWidth="3.5" strokeLinecap="round" strokeLinejoin="round" />
      {points.map(([x, y], i) => <circle key={i} cx={x} cy={y} r={i === points.length - 1 ? 7 : 4} fill={i === points.length - 1 ? "#ffd426" : "white"} stroke={i === points.length - 1 ? "#0a1a4a" : "#1d4ed8"} strokeWidth="2.5" />)}
      {["T2", "T3", "T4", "T5", "T6", "T7", "CN"].map((d, i) => <text key={d} x={24 + i * 92} y="248" textAnchor="middle" className="fill-[#4b5a85] text-[12px] font-semibold">{d}</text>)}
    </svg>
  )
}

export default function ADashboard() {
  const [range, setRange] = useState<Range>("7d")
  const data = rangeData[range]
  let offset = 0

  const rangeSwitch = (
    <div role="radiogroup" aria-label="Khoảng thời gian" className="flex gap-1 rounded-full bg-white p-1 text-sm font-semibold shadow-[0_10px_30px_-20px_rgba(29,78,216,.6)]">
      {(["today", "7d", "30d"] as Range[]).map((r) => (
        <button key={r} type="button" role="radio" aria-checked={range === r} onClick={() => setRange(r)} className={`whitespace-nowrap rounded-full px-4 py-2 transition-colors ${range === r ? "bg-brand text-white" : "text-ink-soft hover:text-navy"}`}>{rangeData[r].label}</button>
      ))}
    </div>
  )

  return (
    <AdminShell active="dash" title="Tổng quan quản trị" intro="Theo dõi sức khỏe nền tảng, tăng trưởng người dùng và các tác vụ cần xử lý hôm nay." action={rangeSwitch}>
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Kpi title="Tổng người dùng" value={data.total} sub="So với tháng trước" icon="users" tone="bg-sky" badge={<Badge><Icon name="trend" className="size-3" />+8,4%</Badge>}>
          <svg viewBox="0 0 220 34" className="h-9 w-full"><path d="M2 30 C30 27 42 24 62 25 S96 20 118 17 S150 15 172 8 S200 9 218 5" fill="none" stroke="#1d4ed8" strokeWidth="3" strokeLinecap="round" /></svg>
        </Kpi>
        <Kpi title="Tài khoản hoạt động" value={data.active} sub="Chiếm 94,5% tổng tài khoản" icon="check" tone="bg-mint" badge={<Badge>94,5%</Badge>}>
          <div className="flex justify-between text-xs text-ink-soft"><span>Tỷ lệ kích hoạt</span><b className="text-navy">94,5%</b></div>
          <div className="mt-2 h-2 rounded-full bg-white/80"><div className="h-full w-[94.5%] rounded-full bg-[#12793a]" /></div>
        </Kpi>
        <Kpi title="Tài khoản mới" value={data.newbies} sub={`Đăng ký trong ${data.label.toLowerCase()}`} icon="userPlus" tone="bg-lilac" badge={<Badge><Icon name="trend" className="size-3" />{data.delta}</Badge>}>
          <div className="flex h-9 items-end gap-1.5">{[45, 35, 42, 48, 38, 52, 90].map((h, i) => <span key={i} className={`flex-1 rounded-md ${i === 6 ? "bg-[#5b34c9]" : "bg-white/80"}`} style={{ height: `${h}%` }} />)}</div>
        </Kpi>
        <Kpi title="Sao lưu gần nhất" value="21:00" sub="Chế độ: Tự động hằng ngày" icon="cloud" tone="bg-butter" badge={<Badge>Thành công</Badge>}>
          <div className="flex justify-between rounded-2xl bg-white/70 px-3 py-2 text-xs text-ink-soft"><span>Dung lượng</span><b className="text-navy">4,82 GB</b></div>
        </Kpi>
      </div>

      <div className="mt-6 grid gap-6 xl:grid-cols-[1fr_320px]">
        <Panel>
          <PanelHead title="Xu hướng người dùng hoạt động" intro={`Lượng người dùng hoạt động theo ${data.label.toLowerCase()}`} aside={<span className="flex items-center gap-2 text-xs font-semibold text-ink-soft"><i className="h-1 w-4 rounded-full bg-brand" />Người dùng hoạt động</span>} />
          <div className="mt-5 h-64"><LineChart values={data.trend} /></div>
          <div className="mt-4 rounded-2xl bg-snow px-4 py-3 text-sm text-ink-soft">
            <p className="flex items-center gap-2 font-medium text-navy"><Icon name="check" className="size-4 text-brand" />Cao điểm ghi nhận {data.peak}</p>
            <p className="ml-6 mt-1 text-xs">Trung bình: {data.average} tài khoản/ngày</p>
          </div>
        </Panel>
        <Panel>
          <PanelHead title="Phân bổ vai trò" intro="Tỷ lệ tài khoản hệ thống" aside={<MoreLink href="/admin/users">Chi tiết</MoreLink>} />
          <div className="relative mx-auto my-6 size-44">
            <svg viewBox="0 0 120 120" className="-rotate-90">{roles.map(([label, , pct, color]) => { const dash = pct * 2.827; const el = <circle key={label} cx="60" cy="60" r="45" fill="none" stroke={color} strokeWidth="14" strokeDasharray={`${dash} 282.7`} strokeDashoffset={-offset} />; offset += dash; return el })}</svg>
            <div className="absolute inset-0 grid place-content-center text-center"><small className="text-xs font-semibold text-ink-soft">Tổng số</small><b className="font-display text-2xl font-extrabold text-navy">24.862</b><small className="text-xs text-ink-soft">tài khoản</small></div>
          </div>
          <ul className="space-y-3 text-sm">{roles.map(([label, count, pct, color]) => <li key={label} className="flex items-center gap-2"><span className="size-2.5 rounded-full" style={{ background: color }} /><span className="flex-1 text-navy">{label}</span><span className="text-ink-soft">{count}</span><b className="w-14 text-right text-navy">{pct.toLocaleString("vi-VN")}%</b></li>)}</ul>
        </Panel>
      </div>

      <div className="mt-6 grid gap-6 xl:grid-cols-2">
        <Panel>
          <PanelHead title="Tăng trưởng tài khoản mới" intro="So sánh đăng ký mới giữa Người tìm việc và Nhà tuyển dụng" />
          <div className="mt-3 flex gap-4 text-xs font-semibold text-ink-soft"><span className="flex items-center gap-1.5"><i className="size-2.5 rounded-full bg-brand" />Người tìm việc</span><span className="flex items-center gap-1.5"><i className="size-2.5 rounded-full bg-aqua" />Nhà tuyển dụng</span></div>
          <div className="mt-5 grid h-48 grid-cols-[28px_1fr] gap-2">
            <div className="flex flex-col justify-between pb-6 text-right text-[10px] text-ink-soft"><span>300</span><span>200</span><span>100</span><span>0</span></div>
            <div className="flex items-end justify-around border-b border-rule pb-1">{growth.map(([day, seeker, recruiter]) => <div key={day} className="flex h-full flex-col justify-end"><div className="flex items-end gap-1.5"><span className="w-3 rounded-t-md bg-brand sm:w-4" style={{ height: `${seeker / 1.9}px` }} /><span className="w-3 rounded-t-md bg-aqua sm:w-4" style={{ height: `${recruiter / 1.9}px` }} /></div><span className="mt-2 text-center text-xs font-semibold text-ink-soft">{day}</span></div>)}</div>
          </div>
          <div className="mt-4 flex flex-wrap justify-between gap-2 text-sm text-ink-soft"><span>Tổng 7 ngày qua: <b className="text-navy">1.984 tài khoản</b></span><Badge><Icon name="trend" className="size-3" />+15,2% so với tuần trước</Badge></div>
        </Panel>
        <Panel>
          <PanelHead title="Hoạt động gần đây" intro="Các sự kiện hệ thống đáng chú ý" aside={<MoreLink href="/admin/logs">Xem nhật ký</MoreLink>} />
          <ul className="mt-4 divide-y divide-rule">{activities.map(([title, detail, time, icon], i) => <li key={title} className="flex items-center gap-4 py-3.5"><span className={`grid size-10 shrink-0 place-items-center rounded-2xl text-brand ${["bg-sky", "bg-lilac", "bg-butter", "bg-mint"][i]}`}><Icon name={icon} /></span><div className="min-w-0 flex-1"><p className="truncate text-sm font-semibold text-navy">{title}</p><p className="mt-0.5 truncate text-xs text-ink-soft">{detail}</p></div><span className="shrink-0 text-xs text-ink-soft">{time}</span></li>)}</ul>
          <a href="/admin/backups" className={`${linkBtn("ghost")} mt-4 w-full`}>Tạo bản sao lưu</a>
        </Panel>
      </div>
    </AdminShell>
  )
}
