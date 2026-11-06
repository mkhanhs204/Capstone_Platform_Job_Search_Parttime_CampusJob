import { useEffect, useState } from "react"
import { JobCard } from "../components/JobCard"
import { Modal, areaCls } from "../components/seeker"
import { Button, linkBtn } from "../components/ui"
import { jobs as mockJobs, payText } from "../data"
import { actions, useStore } from "../store"
import { jobsApi, applicationsApi, getErrorMessage, type JobDetailDto } from "../api"

function Block({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="border-t border-rule py-8">
      <h2 className="mb-4 font-display text-2xl font-bold text-navy">{title}</h2>
      {children}
    </section>
  )
}

function Bullets({ items }: { items: string[] }) {
  return (
    <ul className="space-y-3">
      {items.map((t, idx) => (
        <li key={idx} className="flex gap-3 leading-relaxed">
          <span className="mt-2.5 h-px w-4 shrink-0 bg-brand" />
          <span className="text-ink">{t}</span>
        </li>
      ))}
    </ul>
  )
}

export default function JobDetail({ id }: { id: number }) {
  const [jobDetail, setJobDetail] = useState<JobDetailDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [copied, setCopied] = useState(false)
  const { user, saved, apps, profile } = useStore()
  const [modal, setModal] = useState<null | "apply" | "report">(null)
  const [selectedShiftId, setSelectedShiftId] = useState<number>(0)
  const [cv, setCv] = useState("")
  const [note, setNote] = useState("")
  const [reason, setReason] = useState("")
  const [detail, setDetail] = useState("")
  const [err, setErr] = useState("")
  const [done, setDone] = useState("")
  const [submitting, setSubmitting] = useState(false)

  // Fetch real job detail from API
  useEffect(() => {
    let isMounted = true
    setLoading(true)

    jobsApi.getJobDetail(id)
      .then((data) => {
        if (isMounted) {
          setJobDetail(data)
          if (data.shifts && data.shifts.length > 0) {
            const avail = data.shifts.find((s) => s.remainingVacancies > 0) || data.shifts[0]
            setSelectedShiftId(avail.id)
          }
        }
      })
      .catch((error) => {
        console.warn(`Job ${id} not found in backend or API error, checking local mock:`, error)
      })
      .finally(() => {
        if (isMounted) setLoading(false)
      })

    return () => { isMounted = false }
  }, [id])

  // Fallback to local mock data if backend doesn't have it
  const mockJ = mockJobs.find((x) => x.id === id)

  if (loading) {
    return (
      <div className="mx-auto max-w-6xl px-5 py-16">
        <div className="h-6 w-48 animate-pulse rounded bg-mist" />
        <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
          <div className="h-96 animate-pulse rounded-3xl border border-rule bg-white p-7" />
          <div className="h-80 animate-pulse rounded-[28px] bg-mist/60 p-6" />
        </div>
      </div>
    )
  }

  if (!jobDetail && !mockJ) {
    return (
      <div className="mx-auto max-w-xl px-5 py-24 text-center">
        <h1 className="font-display text-3xl font-bold">Không tìm thấy tin tuyển dụng</h1>
        <p className="mt-3 text-ink-soft">Tin này có thể đã hết hạn hoặc bị tạm gỡ bởi nhà tuyển dụng.</p>
        <a href="#/jobs" className={`${linkBtn()} mt-6 inline-block`}>Quay lại danh sách việc làm</a>
      </div>
    )
  }

  // Unified properties
  const title = jobDetail?.title ?? mockJ!.title
  const company = jobDetail?.recruiter.companyName ?? mockJ!.company
  const category = jobDetail?.categoryName ?? mockJ!.cat
  const address = jobDetail?.address ?? `${mockJ!.district}, Hà Nội`
  const isUrgent = jobDetail ? jobDetail.urgent : mockJ!.urgent
  const salaryText = jobDetail?.salaryPerHour
    ? `${Number(jobDetail.salaryPerHour).toLocaleString("vi-VN")}đ/giờ`
    : mockJ ? payText(mockJ) : "Lương thỏa thuận"
  const deadline = jobDetail?.expiredAtUtc
    ? `${new Date(jobDetail.expiredAtUtc).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })} · ${new Date(jobDetail.expiredAtUtc).toLocaleDateString("vi-VN")}`
    : mockJ ? mockJ.deadline : "Đang tuyển dụng"
  const descItems = jobDetail
    ? jobDetail.description.split("\n").map(s => s.trim()).filter(Boolean)
    : mockJ!.desc
  const reqItems = jobDetail?.requirements
    ? jobDetail.requirements.split("\n").map(s => s.trim()).filter(Boolean)
    : mockJ ? mockJ.req : ["Có tinh thần trách nhiệm", "Đúng giờ, trung thực", "Chủ động trong công việc"]

  const isSaved = saved.includes(id) || (jobDetail?.isSaved ?? false)
  const applied = apps.find((a) => a.jobId === id && a.status !== "Đã rút") || (jobDetail?.hasApplied ? { status: "Đã nộp hồ sơ" } : null)
  const gate = `#/login?next=job/${id}`

  const share = () => {
    navigator.clipboard?.writeText(window.location.href).catch(() => {})
    setCopied(true)
    setTimeout(() => setCopied(false), 1800)
  }

  const cvName = cv || profile.cvs.find((c) => c.id === profile.defaultCv)?.name || ""
  const close = () => {
    setModal(null)
    setErr("")
  }

  const submitApply = async () => {
    if (!cvName) return setErr("Vui lòng tải CV trong hồ sơ trước khi ứng tuyển.")
    if (jobDetail?.shifts && jobDetail.shifts.length > 0 && !selectedShiftId) {
      return setErr("Vui lòng chọn một ca làm việc bạn muốn ứng tuyển.")
    }

    setSubmitting(true)
    setErr("")

    try {
      if (user?.id && selectedShiftId) {
        await applicationsApi.apply({
          jobSeekerId: user.id,
          jobTimeSlotId: selectedShiftId,
          coverNote: note.trim() || undefined,
        })
      }
      actions.apply(id, cvName, note, title)
      close()
      setDone("Đã gửi hồ sơ ứng tuyển ca làm thành công.")
    } catch (error) {
      setErr(getErrorMessage(error))
    } finally {
      setSubmitting(false)
    }
  }

  const submitReport = () => {
    if (!reason) return setErr("Vui lòng chọn lý do báo cáo.")
    actions.report(id, reason)
    close()
    setDone("Cảm ơn bạn, báo cáo đã được gửi tới quản trị viên.")
  }

  const facts = [
    ["Địa điểm làm việc", address, "Thuận tiện di chuyển cho sinh viên"],
    ["Mức lương", salaryText, "Thanh toán theo tuần / linh hoạt"],
    ["Ca làm việc", jobDetail?.shifts.length ? `${jobDetail.shifts.length} ca có sẵn` : (mockJ?.shift ?? "Linh hoạt"), "Được đổi ca khi trùng lịch thi"],
    ["Hạn nộp hồ sơ", deadline, "Ưu tiên ứng viên nộp sớm"],
  ]

  const similar = mockJobs.filter((x) => x.id !== id).slice(0, 3)

  return (
    <div className="mx-auto max-w-6xl px-5 py-10">
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-ink-soft">
        <nav>
          <a href="#/home" className="hover:text-ink">Trang chủ</a> / <a href="#/jobs" className="hover:text-ink">Việc làm</a> / <span className="text-ink">{category}</span> / <span className="text-ink">{title}</span>
        </nav>
        <a href="#/jobs" className="font-semibold text-brand hover:underline">← Quay lại danh sách việc làm</a>
      </div>

      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white p-7">
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
            <div className="flex items-center gap-2">
              <span className="rounded-full bg-sky px-3 py-1 font-semibold text-brand">Part-time sinh viên</span>
              {isUrgent ? (
                <span className="rounded-full bg-red-100 px-3 py-1 font-semibold text-red-600">Tuyển gấp</span>
              ) : (
                <span className="rounded-full bg-mint px-3 py-1 font-semibold text-[#12793a]">Đang tiếp nhận</span>
              )}
              <span className="font-mono text-ink-soft">Mã tin: CJS-JOB-{id}</span>
            </div>
            <span className="text-xs font-medium text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
              ✓ Đã xác thực nhà tuyển dụng
            </span>
          </div>

          <h1 className="mt-5 font-display text-3xl font-bold leading-tight tracking-tight sm:text-4xl text-navy">{title}</h1>
          <p className="mt-2 text-ink-soft">
            <span className="font-semibold text-ink">{company}</span> · {address}
          </p>

          <dl className="mt-6 grid gap-px overflow-hidden rounded-2xl bg-rule sm:grid-cols-2">
            {facts.map(([k, v, s]) => (
              <div key={k} className="bg-snow p-4">
                <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">{k}</dt>
                <dd className="mt-1 font-bold text-navy">{v}</dd>
                <dd className="text-xs text-ink-soft">{s}</dd>
              </div>
            ))}
          </dl>
        </div>

        {/* Sidebar Hành động */}
        <aside className="h-fit rounded-[28px] bg-gradient-to-br from-brand to-[#2a63ff] p-6 text-white shadow-lg">
          {applied ? (
            <a href="#/applications" className={`${linkBtn("accent")} w-full text-center block`}>
              Đã ứng tuyển · {applied.status}
            </a>
          ) : user ? (
            <button onClick={() => setModal("apply")} className={`${linkBtn("accent")} w-full`}>
              Ứng tuyển ca làm ngay →
            </button>
          ) : (
            <a href={gate} className={`${linkBtn("accent")} w-full text-center block`}>
              Đăng nhập để ứng tuyển →
            </a>
          )}
          <p className="mt-3 text-center text-xs text-snow/80">
            {user ? "Hồ sơ và CV mặc định của bạn sẽ được gửi tới nhà tuyển dụng" : "Đăng nhập để nộp hồ sơ và khớp lịch làm tự động"}
          </p>

          <div className="mt-5 grid grid-cols-2 gap-2">
            {user ? (
              <button
                onClick={() => actions.toggleSave(id)}
                aria-pressed={isSaved}
                className={`rounded-full px-3 py-2.5 text-sm font-medium transition-all ${
                  isSaved
                    ? "bg-white text-navy font-bold shadow-sm"
                    : "border border-white/40 text-white hover:bg-white/15"
                }`}
              >
                {isSaved ? "✓ Đã lưu" : "Lưu tin"}
              </button>
            ) : (
              <a href={gate} className="rounded-full border border-white/40 px-3 py-2.5 text-center text-sm font-medium hover:bg-white/15">
                Lưu tin
              </a>
            )}
            <button
              onClick={share}
              className="rounded-full border border-white/40 px-3 py-2.5 text-sm font-medium hover:bg-white/15 transition-colors"
            >
              {copied ? "Đã sao chép" : "Chia sẻ"}
            </button>
          </div>

          {user ? (
            <button
              onClick={() => setModal("report")}
              className="mt-4 block w-full text-center text-xs text-snow/70 underline underline-offset-4 hover:text-snow"
            >
              Báo cáo tin tuyển dụng này
            </button>
          ) : (
            <a
              href={gate}
              className="mt-4 block text-center text-xs text-snow/70 underline underline-offset-4 hover:text-snow"
            >
              Báo cáo tin tuyển dụng này
            </a>
          )}
          {done && (
            <p role="status" className="mt-4 rounded-2xl bg-white/20 px-3 py-2 text-center text-xs font-semibold">
              {done}
            </p>
          )}
        </aside>
      </div>

      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white px-7">
          {/* Danh sách ca làm việc chi tiết từ backend */}
          {jobDetail?.shifts && jobDetail.shifts.length > 0 && (
            <Block title="Các ca làm việc đang mở">
              <div className="grid gap-3 sm:grid-cols-2">
                {jobDetail.shifts.map((s) => (
                  <div key={s.id} className="rounded-2xl border border-rule bg-snow p-4">
                    <div className="flex items-center justify-between">
                      <span className="font-semibold text-ink">
                        {new Date(s.workDate).toLocaleDateString("vi-VN", { weekday: "short", day: "2-digit", month: "2-digit", year: "numeric" })}
                      </span>
                      <span className="rounded-full bg-mint px-2 py-0.5 text-xs font-bold text-[#12793a]">
                        Còn {s.remainingVacancies}/{s.vacancies} chỗ
                      </span>
                    </div>
                    <p className="mt-2 text-sm font-mono text-ink-soft">
                      ⏰ {s.startTime.slice(0, 5)} - {s.endTime.slice(0, 5)}
                    </p>
                  </div>
                ))}
              </div>
            </Block>
          )}

          <Block title="Mô tả công việc">
            <Bullets items={descItems} />
          </Block>

          <Block title="Yêu cầu công việc">
            <Bullets items={reqItems} />
          </Block>

          {/* Kỹ năng yêu cầu */}
          {jobDetail?.requiredSkills && jobDetail.requiredSkills.length > 0 && (
            <Block title="Kỹ năng ưu tiên">
              <div className="flex flex-wrap gap-2">
                {jobDetail.requiredSkills.map((sk) => (
                  <span key={sk.skillId} className="rounded-full bg-sky px-3 py-1.5 text-xs font-semibold text-brand">
                    {sk.skillName} {sk.minimumLevel ? `(${sk.minimumLevel})` : ""}
                  </span>
                ))}
              </div>
            </Block>
          )}

          <Block title="Quyền lợi & Đãi ngộ">
            <div className="grid gap-px overflow-hidden rounded-2xl bg-rule sm:grid-cols-2">
              {[
                ["Lương thưởng minh bạch", `${salaryText} căn cứ năng lực và hiệu suất làm việc; thanh toán rõ ràng, đúng hạn.`],
                ["Xoay ca linh hoạt", "Được đăng ký và đổi ca làm việc linh hoạt giữa các bạn sinh viên khi trùng lịch thi cử, thực tập."],
                ["Đào tạo & chứng nhận", "Được hướng dẫn nghiệp vụ bài bản từ ngày đầu; cấp chứng nhận kinh nghiệm làm việc."],
                ["Ưu đãi nội bộ", "Hỗ trợ ăn ca, đồng phục và các chính sách ưu đãi thành viên hàng tháng."],
              ].map(([t, d]) => (
                <div key={t} className="bg-snow p-4">
                  <h3 className="font-semibold text-navy">{t}</h3>
                  <p className="mt-1 text-sm leading-relaxed text-ink-soft">{d}</p>
                </div>
              ))}
            </div>
          </Block>

          <Block title="Địa điểm làm việc">
            <p className="font-semibold text-navy">{company}</p>
            <p className="mt-0.5 text-sm text-ink-soft">{address}</p>
            <div className="mt-4 rounded-2xl border border-rule bg-sky/50 p-4 text-sm text-brand">
              📍 Vị trí địa lý đã được chuẩn hóa qua TrackAsia Geocoding v2.
            </div>
          </Block>
        </div>

        <aside className="space-y-6">
          <div className="rounded-3xl border border-rule bg-white p-6">
            <h2 className="font-display text-lg font-bold text-navy">Tóm tắt công việc</h2>
            <dl className="mt-4 divide-y divide-rule text-sm">
              {[
                ["Mức lương", salaryText],
                ["Hình thức làm việc", "Part-time sinh viên"],
                ["Địa điểm", address],
                ["Hạn nộp hồ sơ", deadline],
                ["Tình trạng tuyển", "Đang mở tiếp nhận"],
              ].map(([k, v]) => (
                <div key={k} className="flex justify-between gap-4 py-2.5">
                  <dt className="text-ink-soft">{k}</dt>
                  <dd className="text-right font-medium text-ink">{v}</dd>
                </div>
              ))}
            </dl>
          </div>

          <div className="rounded-3xl border border-rule bg-white p-6">
            <div className="flex items-center gap-3">
              {jobDetail?.recruiter.avatarUrl ? (
                <img src={jobDetail.recruiter.avatarUrl} alt={company} className="size-12 rounded-2xl object-cover border border-rule" />
              ) : (
                <span className="grid size-12 place-items-center rounded-2xl bg-sky font-display text-base font-bold text-brand">
                  {company.split(" ").map((w) => w[0]).join("").slice(0, 2).toUpperCase()}
                </span>
              )}
              <div className="min-w-0 flex-1">
                <p className="font-semibold text-navy truncate">{company}</p>
                <p className="text-xs text-ink-soft truncate">{jobDetail?.recruiter.companyAddress ?? "Hà Nội"}</p>
              </div>
            </div>
          </div>

          <p className="rounded-2xl border-l-2 border-sun bg-mist/70 p-4 text-xs leading-relaxed text-ink-soft">
            <strong className="text-ink">Lưu ý an toàn lao động CJS:</strong> Tuyệt đối KHÔNG nộp bất kỳ khoản phí đặt cọc, giữ chân hoặc tiền đồng phục nào trước khi nhận việc. Nếu phát hiện vi phạm, vui lòng báo cáo ngay cho ban quản trị.
          </p>
        </aside>
      </div>

      {similar.length > 0 && (
        <section className="mt-14">
          <div className="mb-5 flex items-end justify-between">
            <div>
              <h2 className="font-display text-2xl font-bold text-navy">Việc làm tương tự</h2>
              <p className="text-sm text-ink-soft">Các cơ hội việc làm thêm part-time phù hợp cho sinh viên.</p>
            </div>
            <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">
              Xem thêm việc làm khác →
            </a>
          </div>
          <div className="grid gap-4 md:grid-cols-3">
            {similar.map((s) => (
              <JobCard key={s.id} j={s} />
            ))}
          </div>
        </section>
      )}

      {/* Modal Ứng tuyển */}
      {modal === "apply" && (
        <Modal title="Ứng tuyển công việc này" onClose={close}>
          <p className="text-sm font-semibold text-navy">{title}</p>
          <p className="text-xs text-ink-soft">{company}</p>

          {/* Chọn ca làm việc */}
          {jobDetail?.shifts && jobDetail.shifts.length > 0 && (
            <fieldset className="mt-4">
              <legend className="text-sm font-semibold text-navy">Chọn ca làm việc ứng tuyển *</legend>
              <div className="mt-2 space-y-2 max-h-44 overflow-y-auto pr-1">
                {jobDetail.shifts.map((s) => {
                  const isFull = s.remainingVacancies <= 0
                  return (
                    <label
                      key={s.id}
                      className={`flex cursor-pointer items-center justify-between rounded-xl border p-2.5 text-sm transition-all ${
                        selectedShiftId === s.id
                          ? "border-brand bg-sky/60 shadow-xs"
                          : isFull
                          ? "border-rule/50 bg-mist/40 opacity-60 cursor-not-allowed"
                          : "border-rule bg-white hover:border-brand/40"
                      }`}
                    >
                      <div className="flex items-center gap-2.5">
                        <input
                          type="radio"
                          name="shiftSelect"
                          disabled={isFull}
                          checked={selectedShiftId === s.id}
                          onChange={() => setSelectedShiftId(s.id)}
                          className="accent-[var(--color-brand)]"
                        />
                        <div>
                          <p className="font-semibold text-navy">
                            {new Date(s.workDate).toLocaleDateString("vi-VN", { weekday: "short", day: "2-digit", month: "2-digit", year: "numeric" })}
                          </p>
                          <p className="text-xs font-mono text-ink-soft">
                            ⏰ {s.startTime.slice(0, 5)} – {s.endTime.slice(0, 5)}
                          </p>
                        </div>
                      </div>
                      <div>
                        {isFull ? (
                          <span className="rounded-full bg-red-100 px-2 py-0.5 text-[11px] font-bold text-red-600">Hết chỗ</span>
                        ) : (
                          <span className="rounded-full bg-mint px-2 py-0.5 text-[11px] font-bold text-[#12793a]">
                            Còn {s.remainingVacancies}/{s.vacancies} chỗ
                          </span>
                        )}
                      </div>
                    </label>
                  )
                })}
              </div>
            </fieldset>
          )}

          <label className="mt-4 block text-sm font-semibold text-navy">
            CV gửi kèm
            <select
              value={cvName}
              onChange={(e) => setCv(e.target.value)}
              className={`${areaCls} mt-1.5`}
            >
              {profile.cvs.map((c) => (
                <option key={c.id} value={c.name}>{c.name}</option>
              ))}
              {!profile.cvs.length && <option value="">Chưa có CV trong hồ sơ</option>}
            </select>
          </label>

          <label className="mt-4 block text-sm font-semibold text-navy">
            Lời nhắn cho nhà tuyển dụng (không bắt buộc)
            <textarea
              value={note}
              onChange={(e) => setNote(e.target.value)}
              rows={3}
              maxLength={300}
              className={`${areaCls} mt-1.5`}
              placeholder="Giới thiệu ngắn gọn kinh nghiệm và các khung giờ bạn có thể nhận ca."
            />
          </label>

          {err && (
            <p role="alert" className="mt-3 text-sm text-danger">
              {err} <a href="#/me" className="font-semibold underline">Mở trang hồ sơ để tải CV</a>
            </p>
          )}

          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={close} disabled={submitting}>Hủy</Button>
            <Button onClick={submitApply} disabled={submitting}>
              {submitting ? "Đang gửi hồ sơ..." : "Gửi hồ sơ ứng tuyển"}
            </Button>
          </div>
        </Modal>
      )}

      {/* Modal Báo cáo */}
      {modal === "report" && (
        <Modal title="Báo cáo tin tuyển dụng" onClose={close}>
          <fieldset>
            <legend className="text-sm font-semibold">Lý do báo cáo</legend>
            <div className="mt-2 space-y-2">
              {["Yêu cầu đặt cọc hoặc thu phí", "Thông tin sai lệch hoặc lừa đảo", "Nội dung không phù hợp", "Khác"].map((r) => (
                <label key={r} className="flex cursor-pointer items-center gap-3 rounded-2xl border-2 border-rule px-4 py-2.5 text-sm has-[:checked]:border-brand has-[:checked]:bg-sky">
                  <input
                    type="radio"
                    name="reason"
                    checked={reason === r}
                    onChange={() => setReason(r)}
                    className="accent-[var(--color-brand)]"
                  />
                  {r}
                </label>
              ))}
            </div>
          </fieldset>
          <textarea
            value={detail}
            onChange={(e) => setDetail(e.target.value)}
            rows={3}
            className={`${areaCls} mt-4`}
            placeholder="Mô tả thêm chi tiết sai phạm (không bắt buộc)"
            aria-label="Mô tả thêm"
          />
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
