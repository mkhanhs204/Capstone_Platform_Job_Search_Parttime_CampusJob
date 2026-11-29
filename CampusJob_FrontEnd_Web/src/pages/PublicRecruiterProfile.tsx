import { isAxiosError } from "axios"
import { useEffect, useRef, useState } from "react"
import { formatShiftSalaryVi, formatShiftWindowVi } from "../api/applications"
import {
  getJobStatusBadge, getJobTypeBadge, JobType, normalizeJobStatus, normalizeJobType, recruitersApi,
  type PublicRecruiterJobDto, type PublicRecruiterProfileDto,
} from "../api/recruiters"
import { formatUtcDateTimeVi } from "../api/users"
import { initialsOf, VerifiedCompanyBadge } from "../components/HomeStyleJobCard"
import { EMPLOYER_TYPE_OPTIONS } from "../components/RecruiterVerificationSection"
import { SafeAvatar } from "../components/seeker"
import { Button, linkBtn } from "../components/ui"

function readRecruiterId(segment?: string) {
  if (!segment) return null
  try {
    const id = decodeURIComponent(segment)
    return id === "." || id === ".." || /[/\\]/.test(id) ? null : id
  } catch {
    return null
  }
}

function RecruiterJobCard({ job }: { job: PublicRecruiterJobDto }) {
  const [typeLabel, typeClass] = getJobTypeBadge(job.jobType)
  const [, statusClass] = getJobStatusBadge("Open")
  const isProject = normalizeJobType(job.jobType) === JobType.ProjectDeadline
  const schedule = isProject
    ? job.deadline && formatUtcDateTimeVi(job.deadline)
    : job.nextWorkDate && formatShiftWindowVi(job.nextWorkDate, job.nextStartTime, job.nextEndTime)
  const location = job.isRemote ? "Làm việc trực tuyến" : job.address?.trim() || "Chưa cập nhật địa điểm"
  const href = `#/job/${job.id}`

  return (
    <li className="rounded-2xl border border-rule bg-white p-4 transition-colors hover:border-brand/35 sm:p-5">
      <div className="flex flex-wrap items-start justify-between gap-x-5 gap-y-3">
        <div className="min-w-0 flex-1 basis-48">
          <h3 className="font-display text-base font-semibold text-navy [overflow-wrap:anywhere] sm:text-[1.1rem]">
            <a href={href} className="underline-offset-4 hover:text-brand hover:underline">{job.title}</a>
          </h3>
          <div className="mt-2.5 flex flex-wrap gap-2">
            <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${statusClass}`}>Đang hoạt động</span>
            <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${typeClass}`}>{typeLabel}</span>
            {job.urgent && <span className="rounded-full bg-rose-50 px-2.5 py-1 text-xs font-semibold text-rose-700">Tuyển gấp</span>}
          </div>
        </div>
        <p className="max-w-full rounded-xl bg-emerald-50 px-3 py-1.5 text-sm font-semibold text-emerald-800">
          {formatShiftSalaryVi(job.salaryPerHour, job.salaryType, job.title)}
        </p>
      </div>
      <div className="mt-4 flex flex-wrap items-end justify-between gap-x-5 gap-y-3 border-t border-rule/75 pt-3.5">
        <dl className="grid min-w-0 flex-1 basis-64 gap-x-5 gap-y-2.5 sm:grid-cols-2">
          <div className="min-w-0">
            <dt className="text-xs text-ink-soft">Địa điểm</dt>
            <dd className="mt-0.5 text-sm text-navy [overflow-wrap:anywhere]">{location}</dd>
          </div>
          {schedule && (
            <div className="min-w-0">
              <dt className="text-xs text-ink-soft">{isProject ? "Hạn bàn giao" : "Ca gần nhất"}</dt>
              <dd className="mt-0.5 text-sm text-navy">{schedule}</dd>
            </div>
          )}
        </dl>
        <a href={href} aria-label={`Xem chi tiết ${job.title}`} className="inline-flex items-center gap-2 rounded-lg py-1 text-sm font-semibold text-brand underline-offset-4 hover:underline">
          Xem chi tiết <span aria-hidden="true">→</span>
        </a>
      </div>
    </li>
  )
}

export default function PublicRecruiterProfile({ idSegment }: { idSegment?: string }) {
  const recruiterId = readRecruiterId(idSegment)
  const [request, setRequest] = useState({ page: 1 })
  const [profile, setProfile] = useState<PublicRecruiterProfileDto | null>(null)
  const [status, setStatus] = useState<"loading" | "ready" | "missing" | "error">("loading")
  const jobsHeading = useRef<HTMLHeadingElement>(null)

  useEffect(() => {
    if (!recruiterId) return
    const controller = new AbortController()
    recruitersApi.getPublicProfile(recruiterId, request.page, controller.signal).then(
      (data) => {
        if (controller.signal.aborted) return
        setProfile(data)
        setStatus("ready")
      },
      (error: unknown) => {
        if (controller.signal.aborted) return
        setStatus(isAxiosError(error) && error.response?.status === 404 ? "missing" : "error")
      },
    )
    return () => controller.abort()
  }, [recruiterId, request])

  const loadPage = (page: number) => {
    setStatus("loading")
    setRequest({ page })
  }

  const focusJobs = () => {
    jobsHeading.current?.scrollIntoView({ block: "start" })
    jobsHeading.current?.focus({ preventScroll: true })
  }

  const changePage = (page: number) => {
    loadPage(page)
    focusJobs()
  }

  const missing = !recruiterId || status === "missing"
  const companyName = profile?.companyName.trim() || "Nhà tuyển dụng CampusJob"
  const employerType = EMPLOYER_TYPE_OPTIONS.find(({ type }) => type === profile?.employerType)?.title
  const description = profile?.description?.trim()
  const address = profile?.companyAddress?.trim()
  const mapsQuery = profile?.latitude != null && profile.longitude != null
    ? `${profile.latitude},${profile.longitude}`
    : address ?? ""
  const website = profile?.websiteUrl
  const jobs = profile?.jobs
  const activeJobCount = profile?.activeJobCount ?? jobs?.totalCount ?? 0
  const activeJobs = jobs?.items.filter((job) => normalizeJobStatus(job.status ?? "Open") === "Open") ?? []
  const activePageCount = jobs ? Math.ceil(activeJobCount / jobs.pageSize) : 0
  const loading = status === "loading"

  return (
    <main className="flex-1 bg-linear-to-b from-snow via-white to-snow text-ink">
      <div className="mx-auto w-full max-w-7xl px-4 pb-14 pt-5 sm:px-6 sm:pt-7 lg:px-8">
        <nav aria-label="Đường dẫn" className="mb-5 flex flex-wrap items-center gap-2 text-xs font-medium text-ink-soft sm:text-sm">
          <a href="#/home" className="hover:text-brand">Trang chủ</a>
          <span aria-hidden="true">›</span>
          <a href="#/jobs" className="hover:text-brand">Tìm việc</a>
          <span aria-hidden="true">›</span>
          <span aria-current="page" className="font-semibold text-navy">Hồ sơ nhà tuyển dụng</span>
        </nav>

        {missing || !profile || !jobs ? (
          <section className="rounded-3xl border border-rule bg-white px-5 py-12 text-center shadow-sm sm:py-16">
            {missing ? (
              <>
                <h1 className="font-display text-xl font-semibold text-navy sm:text-2xl">Hồ sơ nhà tuyển dụng không khả dụng</h1>
                <a href="#/jobs" className={`${linkBtn("ghost")} mt-5`}>Quay lại tìm việc</a>
              </>
            ) : loading ? (
              <p role="status" className="text-sm text-ink-soft">Đang tải hồ sơ nhà tuyển dụng…</p>
            ) : (
              <>
                <h1 role="alert" className="font-display text-xl font-semibold text-navy sm:text-2xl">Chưa tải được hồ sơ nhà tuyển dụng</h1>
                <Button type="button" variant="ghost" className="mt-5" onClick={() => loadPage(request.page)}>Thử lại</Button>
              </>
            )}
          </section>
        ) : (
          <>
            <section aria-labelledby="recruiter-profile-title" className="overflow-hidden rounded-3xl border border-rule bg-linear-to-br from-white via-white to-sky shadow-sm">
              <div className="h-1.5 bg-linear-to-r from-brand via-blue-400 to-ice" aria-hidden="true" />
              <div className="flex flex-col gap-6 p-5 sm:gap-8 sm:p-8 lg:flex-row lg:items-center lg:justify-between">
                <div className="flex min-w-0 items-center gap-4 sm:gap-6">
                  <div className="grid size-16 shrink-0 place-items-center overflow-hidden rounded-2xl border border-rule bg-white p-1 shadow-sm sm:size-24 sm:rounded-3xl sm:p-1.5">
                    <SafeAvatar
                      src={profile.logoUrl}
                      alt=""
                      className="size-full rounded-xl object-contain sm:rounded-2xl"
                      fallback={<span aria-hidden="true" className="grid size-full place-items-center rounded-xl bg-sky font-display text-xl font-semibold text-brand sm:rounded-2xl sm:text-3xl">{initialsOf(companyName)}</span>}
                    />
                  </div>
                  <div className="min-w-0">
                    <h1 id="recruiter-profile-title" className="font-display text-[1.55rem] font-bold leading-tight tracking-tight text-navy [overflow-wrap:anywhere] sm:text-4xl">
                      {companyName}
                    </h1>
                    {(employerType || profile.isVerified) && (
                      <div className="mt-2.5 flex flex-wrap items-center gap-x-3 gap-y-2">
                        {employerType && <span className="text-sm font-medium text-ink-soft">{employerType}</span>}
                        {profile.isVerified && (
                          <span className="inline-flex items-center gap-1.5 rounded-full border border-blue-200 bg-white px-2.5 py-1 text-xs font-semibold text-brand-deep">
                            <VerifiedCompanyBadge label={profile.verificationBadgeLabel} />
                            Đã xác minh
                          </span>
                        )}
                      </div>
                    )}
                  </div>
                </div>
                <div className="flex shrink-0 flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-white/75 px-4 py-3.5 sm:gap-5 sm:px-5">
                  <p className="text-sm font-medium text-ink-soft"><strong className="mr-1 font-display text-xl font-semibold text-brand">{activeJobCount}</strong> tin đang hoạt động</p>
                  {activeJobCount > 0 && (
                    <Button type="button" onClick={focusJobs}>
                      Xem tin tuyển dụng <span aria-hidden="true">↓</span>
                    </Button>
                  )}
                </div>
              </div>
            </section>

            <div className="mt-6 grid items-start gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(18rem,0.48fr)] lg:gap-6">
              <section aria-labelledby="recruiter-jobs" className="min-w-0 rounded-3xl border border-rule bg-snow p-4 sm:p-6">
                <h2 id="recruiter-jobs" ref={jobsHeading} tabIndex={-1} className="mb-4 scroll-mt-24 font-display text-xl font-semibold text-navy sm:mb-5 sm:text-2xl">
                  Tin tuyển dụng
                </h2>
                {loading && <p role="status" className="mb-3 text-sm text-ink-soft">Đang tải tin tuyển dụng…</p>}
                {status === "error" && (
                  <div role="alert" className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-xl bg-danger/10 px-4 py-2.5 text-sm text-danger">
                    Chưa tải được tin tuyển dụng.
                    <button type="button" className="cursor-pointer rounded font-semibold underline underline-offset-4" onClick={() => loadPage(request.page)}>Thử lại</button>
                  </div>
                )}
                <div aria-busy={loading}>
                  {activeJobs.length > 0 ? (
                    <ul className="space-y-3.5">
                      {activeJobs.map((job) => <RecruiterJobCard key={job.id} job={job} />)}
                    </ul>
                  ) : (
                    <p className="rounded-2xl border border-dashed border-rule bg-white px-4 py-7 text-center text-sm text-ink-soft">Nhà tuyển dụng hiện chưa có tin đang hoạt động.</p>
                  )}
                  {activePageCount > 1 && (
                    <nav aria-label="Phân trang tin tuyển dụng" className="mt-5 flex flex-wrap items-center justify-center gap-3">
                      <Button type="button" variant="ghost" className="!px-3 !py-2" disabled={loading || !jobs.hasPreviousPage} onClick={() => changePage(jobs.pageNumber - 1)}>Trang trước</Button>
                      <span className="text-sm font-medium text-ink-soft" aria-live="polite">Trang {jobs.pageNumber}/{activePageCount}</span>
                      <Button type="button" variant="ghost" className="!px-3 !py-2" disabled={loading || jobs.pageNumber >= activePageCount} onClick={() => changePage(jobs.pageNumber + 1)}>Trang sau</Button>
                    </nav>
                  )}
                </div>
              </section>

              <aside aria-labelledby="recruiter-about" className="min-w-0 rounded-3xl border border-rule bg-white p-5 shadow-sm sm:p-6">
                <h2 id="recruiter-about" className="font-display text-lg font-semibold text-navy">Về nhà tuyển dụng</h2>
                <div className="mt-4 divide-y divide-rule [&>*]:py-4 [&>*:first-child]:pt-0 [&>*:last-child]:pb-0">
                  {(description || (!address && !website)) && (
                    <p className="whitespace-pre-wrap text-sm leading-relaxed text-ink-soft [overflow-wrap:anywhere]">
                      {description || "Nhà tuyển dụng chưa cập nhật thông tin giới thiệu."}
                    </p>
                  )}
                  {address && (
                    <div>
                      <h3 className="text-sm font-semibold text-navy">Địa chỉ</h3>
                      <p className="mt-1.5 whitespace-pre-line text-sm leading-relaxed text-ink-soft [overflow-wrap:anywhere]">{address}</p>
                      <a href={`https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(mapsQuery)}`} target="_blank" rel="noopener noreferrer" className="mt-2 inline-flex items-center gap-1.5 text-sm font-semibold text-brand underline-offset-4 hover:underline">
                        Mở trên Google Maps <span aria-hidden="true">↗</span>
                      </a>
                    </div>
                  )}
                  {website && (
                    <div>
                      <a href={website} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1.5 text-sm font-semibold text-brand underline-offset-4 hover:underline">
                        Website / Fanpage <span aria-hidden="true">↗</span>
                      </a>
                    </div>
                  )}
                </div>
              </aside>
            </div>
          </>
        )}
      </div>
    </main>
  )
}
