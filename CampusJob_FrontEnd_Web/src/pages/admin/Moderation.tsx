import { useState } from "react"
import { AdminShell } from "../../components/admin"
import { Card, Modal, Toggle, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { aactions, useStore, type Rule, type Scope } from "../../store"

const scopes: [Scope, string][] = [["ALL", "Tất cả nội dung"], ["JOB", "Tin tuyển dụng"], ["POST", "Bài viết"], ["COMMENT", "Bình luận"], ["REVIEW", "Đánh giá"]]

export default function Moderation() {
  const { admin: a } = useStore()
  const [edit, setEdit] = useState<Rule | "new" | null>(null)
  return (
    <AdminShell active="moderation" title="Quy tắc kiểm duyệt AI" intro="Mẫu từ khóa để hệ thống tự sàng lọc nội dung. Nội dung bị đánh dấu sẽ chuyển cho Quản lý duyệt thủ công." action={<Button variant="accent" onClick={() => setEdit("new")}>Thêm quy tắc</Button>}>
      <ul className="space-y-3">
        {a.rules.map((r) => (
          <li key={r.id}>
            <Card className="!p-5">
              <div className="flex flex-wrap items-center gap-4">
                <div className="min-w-0 flex-1">
                  <p className="font-mono text-sm font-semibold">{r.pattern}</p>
                  <p className="mt-1 text-xs text-ink-soft"><span className="rounded-full bg-sky px-2.5 py-0.5 font-bold text-brand">{scopes.find((s) => s[0] === r.scope)![1]}</span> · tạo {r.created}</p>
                </div>
                <button onClick={() => setEdit(r)} className="text-sm font-semibold text-brand hover:underline">Sửa</button>
                <Toggle on={r.active} onChange={() => aactions.toggleRule(r.id)} label={`Bật quy tắc ${r.pattern}`} />
              </div>
            </Card>
          </li>
        ))}
      </ul>
      <p className="mt-4 text-xs text-ink-soft">Tắt một quy tắc không hoàn tác các kết quả kiểm duyệt trước đó.</p>
      {edit && <RuleForm rule={edit === "new" ? null : edit} onClose={() => setEdit(null)} />}
    </AdminShell>
  )
}

function RuleForm({ rule, onClose }: { rule: Rule | null; onClose: () => void }) {
  const [scope, setScope] = useState<Scope>(rule?.scope ?? "ALL")
  const [pattern, setPattern] = useState(rule?.pattern ?? "")
  const [active, setActive] = useState(rule?.active ?? true)
  const [err, setErr] = useState("")
  const save = (e: React.FormEvent) => {
    e.preventDefault()
    if (!pattern.trim()) return setErr("Vui lòng nhập mẫu từ khóa.")
    aactions.saveRule({ id: rule?.id, scope, pattern: pattern.trim(), active })
    onClose()
  }
  return (
    <Modal title={rule ? "Sửa quy tắc" : "Thêm quy tắc"} onClose={onClose}>
      <form onSubmit={save} noValidate className="space-y-4">
        <Field label="Mẫu từ khóa *" placeholder="từ 1|từ 2|cụm từ 3" value={pattern} onChange={(e) => setPattern(e.target.value)} error={err} hint="Dùng dấu | để ngăn cách nhiều từ." />
        <label className="block"><span className="mb-1.5 block text-sm font-semibold">Phạm vi áp dụng</span><select value={scope} onChange={(e) => setScope(e.target.value as Scope)} className={areaCls}>{scopes.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select></label>
        <label className="flex items-center justify-between text-sm font-semibold">Kích hoạt ngay<Toggle on={active} onChange={setActive} label="Kích hoạt" /></label>
        <div className="flex justify-end gap-3"><Button type="button" variant="ghost" onClick={onClose}>Hủy</Button><Button type="submit">Lưu quy tắc</Button></div>
      </form>
    </Modal>
  )
}
