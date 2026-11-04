import { useEffect, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card } from "../../components/seeker"
import { linkBtn } from "../../components/ui"
import {
  getErrorMessage,
  recruitersApi,
  type RecruiterJobDetailDto,
} from "../../api"

const statusLabels: Record<string, [string, string]> = {
  Draft: ["Bản nháp", "bg-mist text-ink-soft"],
  Open: ["Đang tuyển", "bg-mint text-[#12793a]"],
  Closed: ["Đã đóng", "bg-pink text-[#b4235a]"],
  Expired: ["Hết hạn", "bg-mist text-ink-soft"],
  DRAFT: ["Bản nháp", "bg-mist text-ink-soft"],
  OPEN: ["Đang tuyển", "bg-mint text-[#12793a]"],
  CLOSED: ["Đã đóng", "bg-pink text-[#b4235a]"],
  EXPIRED: ["Hết hạn", "bg-mist text-ink-soft"],
}

export default function RJobDetail({ id }: { id: number }) {
  const [job, setJob] = useState<RecruiterJobDetailDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")

  useEffect(() => {
    let active = true
    setLoading(true)
    setErrorMsg("")

    void recruitersApi
      .getJobManageDetail(id)
      .then((data) => {
        if (!active) return
        setJob(data)
      })
      .catch((e) => {
        if (!active) return
        setErrorMsg(getErrorMessage(e))
      })
      .finally(() => {
        if (active) setLoading(false)
      })

    return () => {
      active = false
    }
  }, [id])

  if (loading) {
    return (
      <RecruiterShell active="jobs" title="Đang tải dữ liệu...">
        <div className="py-20 text-center text-ink-soft">Đang nạp thông tin chi tiết tin tuyển dụng...</div>
      </RecruiterShell>
    )
  }

  if (errorMsg || !job) {
    return (
      <RecruiterShell active="jobs" title="Không tìm thấy tin">
        <div className="py-10 text-center">
          <p className="text-danger mb-4 font-semibold">{errorMsg || "Tin tuyển dụng không tồn tại hoặc đã bị xóa."}</p>
          <a href="#/r/jobs" className="font-semibold text-brand hover:underline">
            ← Quay lại danh sách tin
          </a>
        </div>
      </RecruiterShell>
    )
  }

  const badge = statusLabels[job.status] || ["Đang xử lý", "bg-mist text-ink-soft"]
  const totalVacancies = job.shifts.reduce((acc, s) => acc + s.vacancies, 0)
  const totalConfirmed = job.shifts.reduce((acc, s) => acc + s.confirmedCount, 0)
  const totalApplications = job.shifts.reduce((acc, s) => acc + s.totalApplications, 0)

  return (
    <RecruiterShell
      active="jobs"
      title={job.title}
      intro={`📂 ${job.categoryName} • 📍 ${job.address} • 💵 ${
        job.salary ? `${job.salary.toLocaleString("vi-VN")} đ/giờ` : "Thỏa thuận"
      }`}
      action={
        <div className="flex gap-2">
          <a href={`#/r/candidates?jobId=${job.id}`} className={linkBtn("accent")}>
            Duyệt ứng viên ({totalApplications})
          </a>
          <a
            href={`#/r/edit/${job.id}`}
            className="rounded-full border-2 border-navy/15 bg-white px-5 py-2 text-sm font-semibold hover:border-brand hover:text-brand"
          >
            Chỉnh sửa tin
          </a>
        </div>
      }
    >
      <div className="mb-6 flex flex-wrap items-center gap-2">
        <Pill t={badge} />
        {job.urgent && (
          <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">
            Tuyển gấp
          </span>
        )}
        {job.isHidden && (
          <span className="rounded-full bg-mist px-3 py-1 text-xs font-bold text-ink-soft">
            Đang ẩn
          </span>
        )}
        <a href="#/r/jobs" className="ml-auto text-sm font-semibold text-brand hover:underline">
          ← Danh sách tin
        </a>
      </div>

      <div className="space-y-6">
        {/* Bảng tiến độ ca làm việc */}
        <Card
          title={`Tiến độ & Sĩ số Ca làm việc (${job.shifts.length} ca)`}
          aside={
            <span className="text-xs font-semibold text-ink-soft">
              Đã chốt: <b className="text-navy">{totalConfirmed}</b> / <b>{totalVacancies}</b> chỉ tiêu
            </span>
          }
        >
          {job.shifts.length > 0 ? (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead>
                  <tr className="border-b border-rule text-xs font-bold uppercase text-ink-soft">
                    <th className="py-3 px-2">#</th>
                    <th className="py-3 px-3">Ngày làm việc</th>
                    <th className="py-3 px-3">Khung giờ</th>
                    <th className="py-3 px-3 text-center">Chỉ tiêu</th>
                    <th className="py-3 px-3 text-center">Đã chốt</th>
                    <th className="py-3 px-3 text-center">Đang giữ chỗ</th>
                    <th className="py-3 px-3 text-center">Còn trống</th>
                    <th className="py-3 px-3 text-center">Đơn nộp</th>
                    <th className="py-3 px-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-rule font-medium">
                  {job.shifts.map((s, idx) => {
                    const available = Math.max(0, s.vacancies - s.confirmedCount - s.activeOfferedCount)
                    return (
                      <tr key={s.id} className="hover:bg-snow/60">
                        <td className="py-3 px-2 font-mono text-xs text-ink-soft">#{idx + 1}</td>
                        <td className="py-3 px-3 font-semibold text-navy">
                          {new Date(s.workDate).toLocaleDateString("vi-VN", {
                            weekday: "short",
                            day: "2-digit",
                            month: "2-digit",
                            year: "numeric",
                          })}
                        </td>
                        <td className="py-3 px-3 font-mono text-xs text-ink-soft">
                          ⏰ {s.startTime.slice(0, 5)} - {s.endTime.slice(0, 5)}
                        </td>
                        <td className="py-3 px-3 text-center font-bold text-navy">{s.vacancies}</td>
                        <td className="py-3 px-3 text-center font-bold text-[#12793a]">{s.confirmedCount}</td>
                        <td className="py-3 px-3 text-center font-bold text-[#8a6a00]">{s.activeOfferedCount}</td>
                        <td className="py-3 px-3 text-center">
                          <span
                            className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                              available > 0 ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"
                            }`}
                          >
                            {available > 0 ? `Còn ${available}` : "Đã hết"}
                          </span>
                        </td>
                        <td className="py-3 px-3 text-center font-bold text-brand">{s.totalApplications}</td>
                        <td className="py-3 px-3 text-right">
                          <a
                            href={`#/r/candidates?jobId=${job.id}&shiftId=${s.id}`}
                            className="rounded-lg bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                          >
                            Xem ({s.totalApplications})
                          </a>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          ) : (
            <p className="text-sm text-ink-soft">Chưa có ca làm việc nào.</p>
          )}
        </Card>

        {/* Tiêu chí sàng lọc AI */}
        <Card
          title={`Tiêu chí Sàng lọc Tự động AI (${job.candidateCriteria.length} tiêu chí)`}
          aside={
            <span className="rounded-full bg-lilac/70 px-3 py-1 text-xs font-bold text-[#5b34c9]">
              ✨ Gemini AI Match
            </span>
          }
        >
          {job.candidateCriteria.length > 0 ? (
            <div className="space-y-2.5">
              {job.candidateCriteria.map((c) => (
                <div
                  key={c.id}
                  className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-snow p-3.5"
                >
                  <div className="min-w-0 flex-1">
                    <div className="flex items-center gap-2">
                      <span className="font-bold text-navy text-sm">{c.criterionName}</span>
                      <span
                        className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                          c.isRequired ? "bg-pink text-[#b4235a]" : "bg-sky text-brand"
                        }`}
                      >
                        {c.isRequired ? "Bắt buộc" : "Ưu tiên"}
                      </span>
                    </div>
                    <p className="mt-1 text-xs text-ink-soft leading-relaxed">🎯 {c.criterionValue}</p>
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <p className="text-sm text-ink-soft">Tin tuyển dụng này chưa thiết lập tiêu chí sàng lọc tự động AI.</p>
          )}
        </Card>

        {/* Nội dung chi tiết */}
        <Card title="Nội dung công việc">
          <p className="whitespace-pre-line text-sm leading-relaxed text-ink">{job.description || "Chưa có mô tả."}</p>
          {job.requirements && (
            <>
              <p className="mt-5 text-sm font-bold text-navy">Yêu cầu ứng viên</p>
              <p className="mt-1 whitespace-pre-line text-sm text-ink-soft">{job.requirements}</p>
            </>
          )}
          <div className="mt-5 flex flex-wrap gap-4 border-t border-rule pt-4 text-xs text-ink-soft">
            <span>
              📍 <b>Địa chỉ:</b> {job.address}
            </span>
            <span>
              📅 <b>Ngày tạo:</b> {new Date(job.createdAtUtc).toLocaleDateString("vi-VN")}
            </span>
            {job.expiredAtUtc && (
              <span>
                ⏳ <b>Hạn chót:</b> {new Date(job.expiredAtUtc).toLocaleDateString("vi-VN")}
              </span>
            )}
          </div>
        </Card>
      </div>
    </RecruiterShell>
  )
}
