import { useState } from "react"
import { AdminShell } from "../../components/admin"
import AdminModerationContent from "../../components/AdminModerationContent"
import { Button } from "../../components/ui"
import AdminModerationPolicyForm from "../../components/AdminModerationPolicyForm"
import type { Policy } from "../../api/admin"


export default function Moderation() {
  const [edit, setEdit] = useState<Policy | "new" | null>(null)
  const [revision, setRevision] = useState(0)
  return <AdminShell active="moderation" title="Quy tắc kiểm duyệt AI"
    intro="Cấu hình các quy tắc phát hiện và xử lý nội dung có dấu hiệu vi phạm."
    action={<Button variant="accent" onClick={() => setEdit("new")}><span aria-hidden="true">＋</span> Tạo quy tắc</Button>}>
    <AdminModerationContent revision={revision} onEdit={setEdit} />
    {edit && <AdminModerationPolicyForm key={edit === "new" ? "new" : edit.id} policy={edit === "new" ? undefined : edit}
      onClose={() => setEdit(null)} onSaved={() => { setEdit(null); setRevision(value => value + 1) }} />}
  </AdminShell>
}
