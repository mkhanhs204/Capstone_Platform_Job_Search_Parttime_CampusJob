import { useCallback, useEffect, useRef, useState } from "react"
import { areaCls, Card, initials, Modal, SeekerShell } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { actions, useStore } from "../../store"
import useWorkExperiences from "./useWorkExperiences"
import WorkExperienceCard from "./WorkExperienceCard"
import WorkExperienceDetails from "../../components/WorkExperienceDetails"
import {
  formatUtcDateTimeVi,
  getErrorMessage,
  jobSeekersApi,
  type CurrentCvDto,
  type PortfolioMediaDto,
  type PortfolioMediaType,
  type ProficiencyLevel,
  type ProfileSkillDto,
  type PublicProfilePreviewDto,
  type SkillOptionDto,
} from "../../api"

const tabs = ["Tổng quan", "Kỹ năng & kinh nghiệm", "CV", "Xem trước"] as const

const MAX_INTRO_LENGTH = 1000
const MAX_CAPTION_LENGTH = 500
const MAX_CV_BYTES = 5 * 1024 * 1024

const proficiencyLabels: Record<ProficiencyLevel, string> = {
  BEGINNER: "Cơ bản",
  INTERMEDIATE: "Trung bình",
  ADVANCED: "Thành thạo",
}

const proficiencyBadgeStyles: Record<ProficiencyLevel, string> = {
  BEGINNER: "bg-mist text-ink-soft",
  INTERMEDIATE: "bg-butter text-[#8a6a00]",
  ADVANCED: "bg-mint text-[#12793a]",
}

const mediaTypeLabels: Record<PortfolioMediaType, string> = {
  IMAGE: "Ảnh / Bằng cấp",
  VIDEO: "Video giới thiệu",
  LINK: "Liên kết ngoài",
}

const mediaTypeBadgeStyles: Record<PortfolioMediaType, string> = {
  IMAGE: "bg-sky text-brand",
  VIDEO: "bg-lilac text-[#5b34c9]",
  LINK: "bg-peach text-[#b4531a]",
}

type DeleteTarget =
  | { kind: "cv"; id: number; label: string }
  | { kind: "portfolio"; id: number; label: string }

type PendingPortfolioCreation =
  | {
      kind: "file"
      key: string
      ownerUserId?: string
      authSessionVersion: number
      signature: string
      uncertain: boolean
      file: File
      mediaType: "IMAGE" | "VIDEO"
      caption: string | null
    }
  | {
      kind: "link"
      key: string
      ownerUserId?: string
      authSessionVersion: number
      signature: string
      uncertain: boolean
      url: string
      caption: string | null
    }

function createPortfolioIdempotencyKey(): string {
  if (typeof globalThis !== "undefined" && typeof globalThis.crypto?.randomUUID === "function") {
    return globalThis.crypto.randomUUID()
  }
  return `pf-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`
}

function buildPortfolioFileSignature(file: File, mediaType: "IMAGE" | "VIDEO", caption: string | null): string {
  return `file:${mediaType}:${file.name}:${file.size}:${file.lastModified}:${caption ?? ""}`
}

function buildPortfolioLinkSignature(url: string, caption: string | null): string {
  return `link:${url}:${caption ?? ""}`
}

function upsertPortfolioMediaById(items: PortfolioMediaDto[], created: PortfolioMediaDto): PortfolioMediaDto[] {
  const filtered = items.filter((item) => item.id !== created.id)
  return [...filtered, created].sort((a, b) => a.displayOrder - b.displayOrder || a.id - b.id)
}

function getPortfolioErrorMeta(err: unknown): { uncertain: boolean; errorCode?: number } {
  if (!err || typeof err !== "object") return { uncertain: false }
  const candidate = err as {
    name?: string
    code?: string
    __CANCEL__?: boolean
    response?: { status?: number; data?: { code?: number; Code?: number } }
  }
  if (candidate.__CANCEL__ || candidate.name === "CanceledError" || candidate.code === "ERR_CANCELED") {
    return { uncertain: false }
  }
  if (!candidate.response) {
    return { uncertain: true }
  }
  const status = Number(candidate.response.status)
  const rawCode = candidate.response.data?.code ?? candidate.response.data?.Code
  const errorCode = rawCode !== undefined && rawCode !== null ? Number(rawCode) : NaN
  const uncertain = Number.isFinite(status) ? status === 408 || status >= 500 : true
  return {
    uncertain,
    errorCode: Number.isFinite(errorCode) ? errorCode : undefined,
  }
}

export default function Me() {
  const { user } = useStore()
  const userId = user?.id
  const authSessionVersion = actions.getAuthSessionVersion()
  // Invalidate responses when this workspace is unmounted or its session changes.
  const requestScope = useRef(0)
  const workspaceRequest = useRef(0)
  const catalogRequest = useRef(0)
  const cvReadRequest = useRef(0)
  const portfolioReadRequest = useRef(0)
  const previewRequest = useRef(0)
  const [tab, setTab] = useState<(typeof tabs)[number]>("Tổng quan")

  // Workspace loading & global feedback
  const [loadingWorkspace, setLoadingWorkspace] = useState(true)
  const [workspaceOwnerId, setWorkspaceOwnerId] = useState<string | null>(null)
  const [workspaceError, setWorkspaceError] = useState("")
  const [displayName, setDisplayName] = useState<string | null>(null)
  const [avatarUrl, setAvatarUrl] = useState<string | null>(null)
  const [address, setAddress] = useState<string | null>(null)

  // 04.02 — Self-introduction states
  const [intro, setIntro] = useState("")
  const [savingIntro, setSavingIntro] = useState(false)
  const [savedIntro, setSavedIntro] = useState(false)
  const [introError, setIntroError] = useState("")

  // 04.03 — Portfolio media states
  const [portfolioItems, setPortfolioItems] = useState<PortfolioMediaDto[]>([])
  const [portfolioMode, setPortfolioMode] = useState<"video" | "image" | "link" | null>(null)
  const [portfolioFile, setPortfolioFile] = useState<File | null>(null)
  const [portfolioMediaType, setPortfolioMediaType] = useState<"IMAGE" | "VIDEO">("IMAGE")
  const [portfolioLinkUrl, setPortfolioLinkUrl] = useState("")
  const [portfolioCaption, setPortfolioCaption] = useState("")
  const [submittingPortfolio, setSubmittingPortfolio] = useState(false)
  const [reorderingPortfolio, setReorderingPortfolio] = useState(false)
  const portfolioMutationScope = useRef<number | null>(null)
  const portfolioSyncRequiredRef = useRef(false)
  const [portfolioSyncRequired, setPortfolioSyncRequired] = useState(false)
  const [syncingPortfolio, setSyncingPortfolio] = useState(false)
  const [portfolioError, setPortfolioError] = useState("")
  const [portfolioSuccess, setPortfolioSuccess] = useState("")
  const portfolioFileInputRef = useRef<HTMLInputElement>(null)
  const pendingPortfolioOpRef = useRef<PendingPortfolioCreation | null>(null)
  const [pendingPortfolioOp, setPendingPortfolioOp] = useState<PendingPortfolioCreation | null>(null)

  const updatePendingPortfolioOp = useCallback((next: PendingPortfolioCreation | null) => {
    pendingPortfolioOpRef.current = next
    setPendingPortfolioOp(next)
  }, [])

  // 04.04 — Skills states
  const [skillOptions, setSkillOptions] = useState<SkillOptionDto[]>([])
  const [loadingSkillOptions, setLoadingSkillOptions] = useState(false)
  const [skillOptionsError, setSkillOptionsError] = useState("")
  const [selectedSkills, setSelectedSkills] = useState<ProfileSkillDto[]>([])
  const [selectedSkillId, setSelectedSkillId] = useState<string>("")
  const [selectedProficiency, setSelectedProficiency] = useState<"" | ProficiencyLevel>("INTERMEDIATE")
  const [savingSkills, setSavingSkills] = useState(false)
  const [skillsError, setSkillsError] = useState("")
  const [skillsSaved, setSkillsSaved] = useState(false)

  // 04.08, 04.09, 04.10 — Current CV states
  const [currentCv, setCurrentCv] = useState<CurrentCvDto | null>(null)
  const [cvPreviewUrl, setCvPreviewUrl] = useState<string | null>(null)
  const [loadingCvPreview, setLoadingCvPreview] = useState(false)
  const [cvMutation, setCvMutation] = useState<"upload" | "delete" | null>(null)
  // Block a second mutation immediately, before React renders disabled controls.
  const cvMutationRef = useRef<symbol | null>(null)
  const cvSyncRequiredRef = useRef(false)
  const [cvSyncRequired, setCvSyncRequired] = useState(false)
  const [syncingCv, setSyncingCv] = useState(false)
  const uploadingCv = cvMutation === "upload"
  const cvBusy = cvMutation !== null || syncingCv || cvSyncRequired
  const [openingCvAccess, setOpeningCvAccess] = useState<"view" | "download" | null>(null)
  const [cvErr, setCvErr] = useState("")
  const [cvSuccess, setCvSuccess] = useState("")
  const file = useRef<HTMLInputElement>(null)

  // Lightbox state for Portfolio image/video preview
  const [lightboxItem, setLightboxItem] = useState<PortfolioMediaDto | null>(null)

  // 04.06 — Profile Preview states
  const [previewData, setPreviewData] = useState<PublicProfilePreviewDto | null>(null)
  const [loadingPreview, setLoadingPreview] = useState(false)
  const [previewError, setPreviewError] = useState("")

  // Delete confirmation modal target
  const [del, setDel] = useState<DeleteTarget | null>(null)
  const [deleting, setDeleting] = useState(false)
  const portfolioRetryBusy = submittingPortfolio || reorderingPortfolio || syncingPortfolio || (deleting && del?.kind === "portfolio")
  const portfolioBusy = portfolioRetryBusy || portfolioSyncRequired

  const isCurrentRequest = useCallback(
    (scope: number) => requestScope.current === scope && actions.isCurrentUser(userId)
      && actions.getAuthSessionVersion() === authSessionVersion,
    [userId, authSessionVersion],
  )

  const syncStoreWithWorkspace = useCallback(
    (
      nextIntro: string,
      nextSkills: ProfileSkillDto[],
      nextCv: CurrentCvDto | null,
    ) => {
      const mappedCvs = nextCv
        ? [
            {
              id: nextCv.id,
              name: nextCv.originalFileName || "CV_Hien_Tai.pdf",
              size: "PDF",
              at: formatUtcDateTimeVi(nextCv.uploadedAtUtc),
            },
          ]
        : []

      actions.profile({
        intro: nextIntro,
        skills: nextSkills.map((s) => s.name),
        cvs: mappedCvs,
        defaultCv: nextCv ? nextCv.id : null,
      }, userId)
    },
    [userId],
  )

  const loadWorkspace = useCallback(async () => {
    const token = localStorage.getItem("cjs_access_token")
    if (!token || !userId) return
    const scope = requestScope.current
    const request = ++workspaceRequest.current
    const isLatest = () => isCurrentRequest(scope) && request === workspaceRequest.current

    setLoadingWorkspace(true)
    setWorkspaceOwnerId(null)
    setWorkspaceError("")
    try {
      const workspace = await jobSeekersApi.getMyProfile()
      if (!isLatest()) return
      if (workspace.jobSeekerId !== userId) {
        throw new Error("Không thể xác nhận hồ sơ thuộc tài khoản hiện tại. Vui lòng tải lại.")
      }

      const nextIntro = workspace.selfIntroduction ?? ""
      const sortedMedia = [...workspace.portfolioMedia].sort(
        (a, b) => a.displayOrder - b.displayOrder,
      )

      setDisplayName(workspace.displayName)
      setAvatarUrl(workspace.avatarUrl)
      setAddress(workspace.address)
      setIntro(nextIntro)
      setSelectedSkills(workspace.skills)
      setPortfolioItems(sortedMedia)
      setCurrentCv(workspace.currentCv)
      cvSyncRequiredRef.current = false
      portfolioSyncRequiredRef.current = false
      setCvSyncRequired(false)
      setPortfolioSyncRequired(false)
      syncStoreWithWorkspace(nextIntro, workspace.skills, workspace.currentCv)
      setWorkspaceOwnerId(userId)
    } catch (err) {
      if (isLatest()) setWorkspaceError(getErrorMessage(err))
    } finally {
      if (isLatest()) setLoadingWorkspace(false)
    }
  }, [userId, isCurrentRequest, syncStoreWithWorkspace])

  const loadSkillOptions = useCallback(async () => {
    if (!userId || !localStorage.getItem("cjs_access_token")) return
    const scope = requestScope.current
    const request = ++catalogRequest.current
    const isLatest = () => isCurrentRequest(scope) && request === catalogRequest.current
    setLoadingSkillOptions(true)
    setSkillOptionsError("")
    try {
      const options = await jobSeekersApi.getSkillOptions()
      if (isLatest()) setSkillOptions(options)
    } catch (err) {
      if (isLatest()) {
        setSkillOptions([])
        setSkillOptionsError(getErrorMessage(err))
      }
    } finally {
      if (isLatest()) setLoadingSkillOptions(false)
    }
  }, [userId, isCurrentRequest])

  const loadPublicPreview = useCallback(async () => {
    const token = localStorage.getItem("cjs_access_token")
    if (!token) return
    const scope = requestScope.current
    const request = ++previewRequest.current
    const isLatest = () => isCurrentRequest(scope) && request === previewRequest.current

    setLoadingPreview(true)
    setPreviewError("")
    try {
      const preview = await jobSeekersApi.getMyPublicProfilePreview()
      if (!isLatest()) return
      setPreviewData({
        ...preview,
        portfolioMedia: [...preview.portfolioMedia].sort(
          (a, b) => a.displayOrder - b.displayOrder,
        ),
      })
    } catch (err) {
      if (isLatest()) setPreviewError(getErrorMessage(err))
    } finally {
      if (isLatest()) setLoadingPreview(false)
    }
  }, [isCurrentRequest])

  useEffect(() => {
    requestScope.current++
    cvReadRequest.current++
    portfolioReadRequest.current++
    previewRequest.current++
    cvMutationRef.current = null
    portfolioMutationScope.current = null
    cvSyncRequiredRef.current = false
    portfolioSyncRequiredRef.current = false
    setCvSyncRequired(false)
    setPortfolioSyncRequired(false)
    setSyncingCv(false)
    setSyncingPortfolio(false)
    setCvMutation(null)
    setLoadingPreview(false)
    setCvErr("")
    setCvSuccess("")
    setPortfolioError("")
    setPortfolioSuccess("")
    updatePendingPortfolioOp(null)
    setSubmittingPortfolio(false)
    setReorderingPortfolio(false)
    setDeleting(false)
    setDel(null)
    setPreviewData(null)
    void loadWorkspace()
    void loadSkillOptions()
    return () => { requestScope.current++ }
  }, [loadWorkspace, loadSkillOptions, updatePendingPortfolioOp])

  useEffect(() => {
    if (tab === "Xem trước" && workspaceOwnerId === userId) {
      loadPublicPreview()
    }
  }, [tab, workspaceOwnerId, userId, loadPublicPreview])

  useEffect(() => {
    if (!currentCv || cvSyncRequired) {
      setCvPreviewUrl(null)
      return
    }
    if ((tab === "CV" || tab === "Xem trước") && workspaceOwnerId === userId) {
      let cancelled = false
      const scope = requestScope.current
      setLoadingCvPreview(true)
      jobSeekersApi
        .getCurrentCvAccess(false)
        .then((res) => {
          if (!cancelled && isCurrentRequest(scope) && res.accessUrl) {
            setCvPreviewUrl(res.accessUrl)
          }
        })
        .catch(() => {
          // Silent fallback to stylized A4 card if preview URL cannot be prefetched
        })
        .finally(() => {
          if (!cancelled && isCurrentRequest(scope)) {
            setLoadingCvPreview(false)
          }
        })
      return () => {
        cancelled = true
      }
    }
  }, [tab, currentCv, cvSyncRequired, workspaceOwnerId, userId, isCurrentRequest])

  const experience = useWorkExperiences(userId, Boolean(userId && workspaceOwnerId === userId && !loadingWorkspace))

  if (!user) return null

  const workspaceReady = Boolean(userId && workspaceOwnerId === userId && !loadingWorkspace)
  const canEditProfile = () => {
    if (!workspaceReady || !actions.isCurrentUser(userId)) return false
    if (!localStorage.getItem("cjs_access_token")) {
      window.dispatchEvent(new Event("cjs-session-expired"))
      return false
    }
    return true
  }

  const effectiveName = displayName || user.name
  const effectiveAvatar = avatarUrl || user.avatarUrl || null
  const hasCv = Boolean(currentCv)
  const effectiveSkillsCount = selectedSkills.length

  const checks = [
    ["Giới thiệu bản thân", intro.trim().length >= 40],
    ["Ít nhất 3 kỹ năng", effectiveSkillsCount >= 3],
    ["Hình ảnh, Video hoặc kinh nghiệm", portfolioItems.length >= 1 || experience.items.length >= 1],
    ["Tải lên CV PDF", hasCv],
    ["Thông tin liên hệ", Boolean(user.phone) && Boolean(user.school || address)],
  ] as const
  const pct = checks.filter((c) => c[1]).length * 20

  const applyCurrentCv = (cv: CurrentCvDto | null) => {
    setCurrentCv(cv)
    actions.profile({
      cvs: cv ? [{ id: cv.id, name: cv.originalFileName || "CV_Hien_Tai.pdf", size: "PDF", at: formatUtcDateTimeVi(cv.uploadedAtUtc) }] : [],
      defaultCv: cv?.id ?? null,
    }, userId)
  }

  // These reads only reconcile their own resource, preserving unsaved introduction/skill drafts.
  const reconcileCurrentCv = async (scope: number, confirmedMutation = false) => {
    const request = ++cvReadRequest.current
    const isLatest = () => isCurrentRequest(scope) && request === cvReadRequest.current
    if (!isLatest()) return false
    setSyncingCv(true)
    try {
      const workspace = await jobSeekersApi.getMyProfile()
      if (!isLatest()) return false
      if (workspace.jobSeekerId !== userId) throw new Error("Không thể xác nhận CV thuộc tài khoản hiện tại.")
      applyCurrentCv(workspace.currentCv)
      cvSyncRequiredRef.current = false
      setCvSyncRequired(false)
      return true
    } catch (err) {
      if (isLatest()) {
        if (confirmedMutation) {
          // A failed optional read cannot undo an acknowledged PUT/DELETE result.
          setCvErr("Thao tác CV đã thành công, nhưng chưa thể làm mới trạng thái từ máy chủ.")
        } else {
          cvSyncRequiredRef.current = true
          setCvSyncRequired(true)
          setCvErr(getErrorMessage(err))
        }
      }
      return false
    } finally {
      if (isLatest()) setSyncingCv(false)
    }
  }

  const reconcilePortfolio = async (scope: number): Promise<PortfolioMediaDto[] | null> => {
    const request = ++portfolioReadRequest.current
    const isLatest = () => isCurrentRequest(scope) && request === portfolioReadRequest.current
    if (!isLatest()) return null
    setSyncingPortfolio(true)
    try {
      const workspace = await jobSeekersApi.getMyProfile()
      if (!isLatest()) return null
      if (workspace.jobSeekerId !== userId) throw new Error("Không thể xác nhận danh sách hồ sơ thuộc tài khoản hiện tại.")
      const sorted = [...workspace.portfolioMedia].sort((a, b) => a.displayOrder - b.displayOrder || a.id - b.id)
      setPortfolioItems(sorted)
      portfolioSyncRequiredRef.current = false
      setPortfolioSyncRequired(false)
      return sorted
    } catch (err) {
      if (isLatest()) {
        portfolioSyncRequiredRef.current = true
        setPortfolioSyncRequired(true)
        setPortfolioError(getErrorMessage(err))
      }
      return null
    } finally {
      if (isLatest()) setSyncingPortfolio(false)
    }
  }

  const retryCurrentCv = async () => {
    if (cvMutationRef.current || !canEditProfile()) return
    const scope = requestScope.current
    const operation = Symbol("cv-reconcile")
    cvMutationRef.current = operation
    setCvErr("")
    try { await reconcileCurrentCv(scope) }
    finally { if (cvMutationRef.current === operation) cvMutationRef.current = null }
  }

  const retryPortfolio = async () => {
    const scope = requestScope.current
    if (portfolioMutationScope.current === scope || !canEditProfile()) return
    portfolioMutationScope.current = scope
    setPortfolioError("")
    try { await reconcilePortfolio(scope) }
    finally { if (portfolioMutationScope.current === scope) portfolioMutationScope.current = null }
  }

  // 04.02 — Save Self-Introduction
  const saveIntro = async () => {
    setIntroError("")
    if (intro.length > MAX_INTRO_LENGTH || savingIntro || !canEditProfile()) return
    const scope = requestScope.current

    setSavingIntro(true)
    try {
      const res = await jobSeekersApi.updateSelfIntroduction({
        selfIntroduction: intro.trim() ? intro.trim() : null,
      })
      if (!isCurrentRequest(scope)) return
      const updatedIntro = res.selfIntroduction ?? ""
      setIntro(updatedIntro)
      actions.profile({ intro: updatedIntro }, userId)
      setSavedIntro(true)
      setTimeout(() => setSavedIntro(false), 2000)
    } catch (err) {
      if (isCurrentRequest(scope)) setIntroError(getErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) setSavingIntro(false)
    }
  }

  // 04.03 — Portfolio Media handlers
  const onSelectPortfolioFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const selected = e.target.files?.[0]
    e.target.value = ""
    if (!selected) return

    setPortfolioError("")
    const isVideo = selected.type.toLowerCase().startsWith("video/")
    const isImage = selected.type.toLowerCase().startsWith("image/")

    if (portfolioMode === "video" && !isVideo) {
      setPortfolioError("Vui lòng chọn tệp định dạng video (MP4, WebM, MOV...).")
      return
    }
    if (portfolioMode === "image" && !isImage) {
      setPortfolioError("Vui lòng chọn tệp định dạng hình ảnh (JPG, PNG, WEBP...).")
      return
    }
    if (!isImage && !isVideo) {
      setPortfolioError("Chỉ hỗ trợ tệp hình ảnh hoặc video.")
      return
    }

    if (isVideo && selected.size > 50 * 1024 * 1024) {
      setPortfolioError("Dung lượng video không được vượt quá 50MB (chuẩn SRS UC-32).")
      return
    }
    if (isImage && selected.size > 10 * 1024 * 1024) {
      setPortfolioError("Dung lượng hình ảnh không được vượt quá 10MB.")
      return
    }

    setPortfolioFile(selected)
    setPortfolioMediaType(isVideo ? "VIDEO" : "IMAGE")
    updatePendingPortfolioOp(null)
  }

  const findMatchingPendingPortfolioOp = (kind: PendingPortfolioCreation["kind"], signature: string) => {
    const existing = pendingPortfolioOpRef.current
    if (
      existing &&
      existing.kind === kind &&
      existing.signature === signature &&
      existing.ownerUserId === userId &&
      existing.authSessionVersion === authSessionVersion
    ) {
      return existing
    }
    return null
  }

  const executePortfolioCreation = async (op: PendingPortfolioCreation) => {
    const isRetry = op.uncertain
    if (portfolioMutationScope.current === requestScope.current || (!isRetry && portfolioSyncRequiredRef.current) || !canEditProfile()) return
    const scope = requestScope.current
    const mustVerifyServerList = isRetry || portfolioSyncRequiredRef.current
    setPortfolioError("")
    setPortfolioSuccess("")

    portfolioMutationScope.current = scope
    portfolioReadRequest.current++
    previewRequest.current++
    setSubmittingPortfolio(true)
    try {
      const created =
        op.kind === "file"
          ? await jobSeekersApi.uploadPortfolioMediaFile({
              file: op.file,
              mediaType: op.mediaType,
              caption: op.caption,
              idempotencyKey: op.key,
            })
          : await jobSeekersApi.addPortfolioLink({
              url: op.url,
              caption: op.caption,
              idempotencyKey: op.key,
            })
      if (!isCurrentRequest(scope)) return
      updatePendingPortfolioOp(null)
      setPortfolioFile(null)
      setPortfolioLinkUrl("")
      setPortfolioCaption("")
      setPortfolioMode(null)

      const successLabel =
        op.kind === "link"
          ? "Đã thêm liên kết vào hồ sơ thành công."
          : op.mediaType === "VIDEO"
            ? "Đã tải video giới thiệu bản thân thành công."
            : "Đã tải hình ảnh / bằng cấp thành công."

      if (mustVerifyServerList) {
        // Retry replays an older operation result; fetch server state so items deleted elsewhere never reappear.
        const serverItems = await reconcilePortfolio(scope)
        if (!isCurrentRequest(scope)) return
        if (serverItems !== null) {
          setPortfolioSuccess(
            serverItems.some((item) => item.id === created.id)
              ? successLabel
              : "Thao tác trước đó đã hoàn tất, nhưng mục này đã bị xóa khỏi hồ sơ.",
          )
          setTimeout(() => { if (isCurrentRequest(scope)) setPortfolioSuccess("") }, 2200)
        }
        return
      }

      setPortfolioItems((prev) => upsertPortfolioMediaById(prev, created))
      setPortfolioSuccess(successLabel)
      setTimeout(() => { if (isCurrentRequest(scope)) setPortfolioSuccess("") }, 2200)
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      const meta = getPortfolioErrorMeta(err)
      if (meta.uncertain) {
        updatePendingPortfolioOp({ ...op, uncertain: true })
      } else if (pendingPortfolioOpRef.current?.key === op.key) {
        updatePendingPortfolioOp(null)
      }
      setPortfolioError(getErrorMessage(err))
      await reconcilePortfolio(scope)
    } finally {
      if (portfolioMutationScope.current === scope) portfolioMutationScope.current = null
      if (isCurrentRequest(scope)) setSubmittingPortfolio(false)
    }
  }

  const handleRetryPendingPortfolio = async () => {
    const pending = pendingPortfolioOpRef.current
    if (!pending) return
    if (pending.ownerUserId !== userId || pending.authSessionVersion !== authSessionVersion) {
      updatePendingPortfolioOp(null)
      return
    }
    await executePortfolioCreation(pending)
  }

  const handleUploadPortfolioFile = async (e: React.FormEvent) => {
    e.preventDefault()
    if (portfolioMutationScope.current === requestScope.current || !canEditProfile()) return
    setPortfolioError("")
    setPortfolioSuccess("")

    if (!portfolioFile) {
      setPortfolioError(
        portfolioMediaType === "VIDEO"
          ? "Vui lòng chọn tệp video giới thiệu cần tải lên."
          : "Vui lòng chọn tệp hình ảnh hoặc bằng cấp cần tải lên.",
      )
      return
    }
    const trimmedCaption = portfolioCaption.trim()
    if (trimmedCaption.length > MAX_CAPTION_LENGTH) {
      setPortfolioError(`Chú thích không được vượt quá ${MAX_CAPTION_LENGTH} ký tự.`)
      return
    }

    const caption = trimmedCaption || null
    const signature = buildPortfolioFileSignature(portfolioFile, portfolioMediaType, caption)
    const existing = findMatchingPendingPortfolioOp("file", signature)
    if (!existing?.uncertain && portfolioSyncRequiredRef.current) return
    const op: PendingPortfolioCreation = existing ?? {
      kind: "file",
      key: createPortfolioIdempotencyKey(),
      ownerUserId: userId,
      authSessionVersion,
      signature,
      uncertain: false,
      file: portfolioFile,
      mediaType: portfolioMediaType,
      caption,
    }
    updatePendingPortfolioOp(op)
    await executePortfolioCreation(op)
  }

  const handleAddPortfolioLink = async (e: React.FormEvent) => {
    e.preventDefault()
    if (portfolioMutationScope.current === requestScope.current || !canEditProfile()) return
    setPortfolioError("")
    setPortfolioSuccess("")

    const trimmedUrl = portfolioLinkUrl.trim()
    if (!trimmedUrl) {
      setPortfolioError("Vui lòng nhập đường dẫn liên kết (URL).")
      return
    }
    if (!/^https?:\/\//i.test(trimmedUrl)) {
      setPortfolioError("Liên kết phải bắt đầu bằng http:// hoặc https://.")
      return
    }
    const trimmedCaption = portfolioCaption.trim()
    if (trimmedCaption.length > MAX_CAPTION_LENGTH) {
      setPortfolioError(`Chú thích không được vượt quá ${MAX_CAPTION_LENGTH} ký tự.`)
      return
    }

    const caption = trimmedCaption || null
    const signature = buildPortfolioLinkSignature(trimmedUrl, caption)
    const existing = findMatchingPendingPortfolioOp("link", signature)
    if (!existing?.uncertain && portfolioSyncRequiredRef.current) return
    const op: PendingPortfolioCreation = existing ?? {
      kind: "link",
      key: createPortfolioIdempotencyKey(),
      ownerUserId: userId,
      authSessionVersion,
      signature,
      uncertain: false,
      url: trimmedUrl,
      caption,
    }
    updatePendingPortfolioOp(op)
    await executePortfolioCreation(op)
  }

  const handleMovePortfolioItem = async (index: number, direction: -1 | 1) => {
    if (portfolioMutationScope.current === requestScope.current || portfolioSyncRequiredRef.current || !canEditProfile()) return
    const scope = requestScope.current
    const targetIndex = index + direction
    if (
      reorderingPortfolio ||
      targetIndex < 0 ||
      targetIndex >= portfolioItems.length
    ) {
      return
    }

    setPortfolioError("")
    const previous = portfolioItems
    const swapped = [...portfolioItems]
    const [moved] = swapped.splice(index, 1)
    swapped.splice(targetIndex, 0, moved)
    const optimistic = swapped.map((item, idx) => ({ ...item, displayOrder: idx }))
    setPortfolioItems(optimistic)

    portfolioMutationScope.current = scope
    portfolioReadRequest.current++
    previewRequest.current++
    setReorderingPortfolio(true)
    try {
      const updated = await jobSeekersApi.reorderPortfolioMedia({
        orderedMediaIds: optimistic.map((item) => item.id),
      })
      if (!isCurrentRequest(scope)) return
      setPortfolioItems([...updated].sort((a, b) => a.displayOrder - b.displayOrder))
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      setPortfolioItems(previous)
      setPortfolioError(getErrorMessage(err))
      await reconcilePortfolio(scope)
    } finally {
      if (portfolioMutationScope.current === scope) portfolioMutationScope.current = null
      if (isCurrentRequest(scope)) setReorderingPortfolio(false)
    }
  }

  // 04.04 — Manage Job Seeker Skills
  const persistSkills = async (nextList: ProfileSkillDto[]) => {
    if (savingSkills || !canEditProfile()) return
    const scope = requestScope.current
    const previous = selectedSkills
    setSkillsError("")
    setSelectedSkills(nextList)
    actions.profile({ skills: nextList.map((s) => s.name) }, userId)

    setSavingSkills(true)
    try {
      const savedList = await jobSeekersApi.updateMySkills({
        skills: nextList.map((item) => ({
          skillId: item.skillId,
          proficiencyLevel: item.proficiencyLevel,
        })),
      })
      if (!isCurrentRequest(scope)) return
      setSelectedSkills(savedList)
      actions.profile({ skills: savedList.map((s) => s.name) }, userId)
      setSkillsSaved(true)
      setTimeout(() => setSkillsSaved(false), 1800)
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      setSelectedSkills(previous)
      actions.profile({ skills: previous.map((s) => s.name) }, userId)
      setSkillsError(getErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) setSavingSkills(false)
    }
  }

  const handleAddSkillFromCatalog = async (e: React.FormEvent) => {
    e.preventDefault()
    setSkillsError("")

    const skillIdNum = Number(selectedSkillId)
    if (!skillIdNum) {
      setSkillsError("Vui lòng chọn một kỹ năng từ danh mục.")
      return
    }
    if (selectedSkills.some((s) => s.skillId === skillIdNum)) {
      setSkillsError("Kỹ năng này đã có trong hồ sơ của bạn.")
      return
    }

    const option = skillOptions.find((o) => o.skillId === skillIdNum)
    if (!option) return

    const nextSkill: ProfileSkillDto = {
      skillId: option.skillId,
      name: option.name,
      proficiencyLevel: selectedProficiency === "" ? null : selectedProficiency,
    }

    setSelectedSkillId("")
    await persistSkills([...selectedSkills, nextSkill])
  }

  const handleUpdateSkillProficiency = async (
    skillId: number,
    proficiencyLevel: ProficiencyLevel | null,
  ) => {
    const nextList = selectedSkills.map((item) =>
      item.skillId === skillId ? { ...item, proficiencyLevel } : item,
    )
    await persistSkills(nextList)
  }

  const handleRemoveSkill = async (skillId: number) => {
    const nextList = selectedSkills.filter((item) => item.skillId !== skillId)
    await persistSkills(nextList)
  }

  // 04.08, 04.09 — Upload / Replace & Access Current CV
  const uploadCv = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0]
    e.target.value = ""
    if (!f || cvMutationRef.current || cvSyncRequiredRef.current || !canEditProfile()) return
    const scope = requestScope.current

    setCvErr("")
    setCvSuccess("")

    const isPdfMime = f.type.toLowerCase() === "application/pdf"
    const isPdfExt = /\.pdf$/i.test(f.name)
    if (!isPdfMime && !isPdfExt) {
      setCvErr("Hệ thống chỉ chấp nhận tệp CV định dạng PDF (.pdf).")
      return
    }
    if (f.size <= 0 || f.size > MAX_CV_BYTES) {
      setCvErr("Dung lượng tệp CV không được vượt quá 5 MB.")
      return
    }

    const operation = Symbol("cv-upload")
    cvMutationRef.current = operation
    cvReadRequest.current++
    setCvMutation("upload")
    try {
      const uploaded = await jobSeekersApi.uploadMyCv(f)
      if (!isCurrentRequest(scope)) return
      applyCurrentCv(uploaded)
      cvSyncRequiredRef.current = false
      setCvSyncRequired(false)
      setCvSuccess("Đã tải lên và cập nhật CV hiện hành thành công.")
      setTimeout(() => { if (isCurrentRequest(scope)) setCvSuccess("") }, 2500)
      await reconcileCurrentCv(scope, true)
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      setCvErr(getErrorMessage(err))
      // A lost response is not permission to replay the upload. Read current state instead.
      await reconcileCurrentCv(scope)
    } finally {
      if (cvMutationRef.current === operation) cvMutationRef.current = null
      if (isCurrentRequest(scope)) setCvMutation(null)
    }
  }

  const handleOpenCvAccess = async (download: boolean) => {
    if (cvMutationRef.current || cvSyncRequiredRef.current || !canEditProfile()) return
    const scope = requestScope.current
    setCvErr("")
    setOpeningCvAccess(download ? "download" : "view")
    try {
      const res = await jobSeekersApi.getCurrentCvAccess(download)
      if (!isCurrentRequest(scope)) return
      if (res.accessUrl) {
        window.open(res.accessUrl, "_blank", "noopener,noreferrer")
      }
    } catch (err) {
      if (isCurrentRequest(scope)) setCvErr(getErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) setOpeningCvAccess(null)
    }
  }

  // Confirm delete modal handler (04.03 Portfolio, 04.10 Delete CV)
  const confirmDel = async () => {
    if (!del || deleting || !canEditProfile()) return
    const scope = requestScope.current

    if (del.kind === "portfolio") {
      if (portfolioMutationScope.current === scope || portfolioSyncRequiredRef.current) return
      portfolioMutationScope.current = scope
      portfolioReadRequest.current++
      previewRequest.current++
      setDeleting(true)
      setPortfolioError("")
      try {
        await jobSeekersApi.deletePortfolioMedia(del.id)
        if (!isCurrentRequest(scope)) return
        const nextItems = portfolioItems
          .filter((item) => item.id !== del.id)
          .map((item, idx) => ({ ...item, displayOrder: idx }))
        setPortfolioItems(nextItems)
        setDel(null)
      } catch (err) {
        if (!isCurrentRequest(scope)) return
        setPortfolioError(getErrorMessage(err))
        setDel(null)
        await reconcilePortfolio(scope)
      } finally {
        if (portfolioMutationScope.current === scope) portfolioMutationScope.current = null
        if (isCurrentRequest(scope)) setDeleting(false)
      }
      return
    }

    if (del.kind === "cv") {
      if (cvMutationRef.current || cvSyncRequiredRef.current) return
      const operation = Symbol("cv-delete")
      cvMutationRef.current = operation
      cvReadRequest.current++
      setCvMutation("delete")
      setDeleting(true)
      setCvErr("")
      try {
        await jobSeekersApi.deleteMyCv()
        if (!isCurrentRequest(scope)) return
        applyCurrentCv(null)
        cvSyncRequiredRef.current = false
        setCvSyncRequired(false)
        setCvSuccess("Đã xóa CV hiện hành khỏi hồ sơ.")
        setTimeout(() => { if (isCurrentRequest(scope)) setCvSuccess("") }, 2200)
        setDel(null)
        await reconcileCurrentCv(scope, true)
      } catch (err) {
        if (!isCurrentRequest(scope)) return
        setCvErr(getErrorMessage(err))
        setDel(null)
        await reconcileCurrentCv(scope)
      } finally {
        if (cvMutationRef.current === operation) cvMutationRef.current = null
        if (isCurrentRequest(scope)) {
          setDeleting(false)
          setCvMutation(null)
        }
      }
    }
  }

  const availableSkillChoices = skillOptions.filter(
    (opt) => !selectedSkills.some((s) => s.skillId === opt.skillId),
  )

  const previewName = previewData?.displayName || effectiveName
  const previewAvatar = previewData?.avatarUrl ?? effectiveAvatar
  const previewIntro = previewData ? previewData.selfIntroduction : intro
  const previewSkills = previewData ? previewData.skills : selectedSkills
  const previewPortfolio = previewData ? previewData.portfolioMedia : portfolioItems

  const handlePortfolioCaptionChange = (value: string) => {
    setPortfolioCaption(value)
    if (pendingPortfolioOpRef.current) updatePendingPortfolioOp(null)
  }

  const handlePortfolioLinkUrlChange = (value: string) => {
    setPortfolioLinkUrl(value)
    if (pendingPortfolioOpRef.current) updatePendingPortfolioOp(null)
  }

  const renderPortfolioModalFeedback = (target: "VIDEO" | "IMAGE" | "link") => {
    const matchesPending =
      pendingPortfolioOp?.uncertain &&
      (pendingPortfolioOp.kind === "link"
        ? target === "link"
        : target !== "link" && pendingPortfolioOp.mediaType === target)
    const showUncertainRetry = Boolean(matchesPending)
    if (!portfolioError && !showUncertainRetry) return null
    return (
      <div className="space-y-2">
        {portfolioError && (
          <p
            role="alert"
            className="rounded-xl bg-danger/10 px-3 py-2 text-xs font-medium text-danger"
          >
            {portfolioError}
          </p>
        )}
        {showUncertainRetry && (
          <div
            role="alert"
            className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-butter px-3 py-2 text-xs text-navy"
          >
            <span>Chưa xác nhận được kết quả từ máy chủ. Bấm Thử lại để hoàn tất mà không tạo trùng.</span>
            <Button
              type="button"
              variant="ghost"
              className="!px-3 !py-1 !text-xs"
              disabled={portfolioRetryBusy}
              onClick={() => void handleRetryPendingPortfolio()}
            >
              {submittingPortfolio ? "Đang thử lại..." : "Thử lại"}
            </Button>
          </div>
        )}
      </div>
    )
  }

  return (
    <SeekerShell
      active="me"
      title="Hồ sơ của tôi"
      intro="Hồ sơ càng đầy đủ, nhà tuyển dụng càng dễ tìm thấy và tin tưởng bạn."
    >
      {workspaceError && (
        <div
          role="alert"
          className="mb-5 rounded-2xl bg-danger/10 px-4 py-3 text-sm font-medium text-danger"
        >
          {workspaceError}
          {!loadingWorkspace && (
            <button type="button" onClick={loadWorkspace} className="ml-3 font-semibold underline">
              Thử lại
            </button>
          )}
        </div>
      )}

      <fieldset disabled={!workspaceReady} aria-busy={loadingWorkspace} className="m-0 min-w-0 border-0 p-0">
      {/* Header Profile Card (04.01 & 04.07) */}
      <Card className="mb-6 overflow-hidden !p-0">
        <div className="relative h-24 bg-gradient-to-r from-brand via-[#2a63ff] to-aqua px-6 pt-3">
          <div className="pointer-events-none absolute inset-0 bg-[radial-gradient(circle_at_85%_20%,rgba(255,255,255,0.28),transparent_50%)]" />
          <div className="relative flex justify-end">
            <a
              href="#/account"
              className="inline-flex items-center gap-1.5 rounded-full bg-white/20 px-3.5 py-1.5 text-xs font-semibold text-white backdrop-blur-sm transition hover:bg-white/30"
            >
              <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.8" className="size-3.5">
                <path d="M13.5 3.5a2.12 2.12 0 0 1 3 3L7 16l-4 1 1-4 9.5-9.5Z" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
              Cập nhật thông tin & ảnh đại diện
            </a>
          </div>
        </div>
        <div className="flex flex-wrap items-end gap-5 px-6 pb-6">
          <a
            href="#/account"
            title="Nhấn để đổi ảnh đại diện"
            className="group relative -mt-11 shrink-0 rounded-3xl"
          >
            {effectiveAvatar ? (
              <img
                src={effectiveAvatar}
                alt={effectiveName}
                className="size-24 rounded-3xl border-4 border-white bg-white object-cover shadow-md transition group-hover:brightness-95"
              />
            ) : (
              <span className="grid size-24 place-items-center rounded-3xl border-4 border-white bg-sun font-display text-2xl font-extrabold text-navy shadow-md">
                {initials(effectiveName)}
              </span>
            )}
            <span className="absolute -bottom-1 -right-1 grid size-7 place-items-center rounded-full border-2 border-white bg-navy text-white shadow-sm transition group-hover:bg-brand">
              <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.8" className="size-3.5">
                <path d="M3 7a2 2 0 0 1 2-2h1.5L8 3h4l1.5 2H15a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7Z" />
                <circle cx="10" cy="11" r="2.5" />
              </svg>
            </span>
          </a>

          <div className="min-w-0 flex-1 pt-2">
            <div className="flex flex-wrap items-center gap-2.5">
              <p className="font-display text-2xl font-extrabold text-navy">{effectiveName}</p>
              {loadingWorkspace && (
                <span className="text-xs font-medium text-ink-soft">Đang đồng bộ...</span>
              )}
            </div>

            <p className="mt-1 text-sm text-ink-soft">
              {[
                user.major,
                user.year ? `Năm ${user.year}` : "",
                user.school,
                address,
              ]
                .filter(Boolean)
                .join(" · ") || "Chưa cập nhật trường học & địa chỉ"}
            </p>

            {/* Quick Summary Stat Pills */}
            <div className="mt-3 flex flex-wrap items-center gap-2 text-xs">
              <button
                type="button"
                onClick={() => setTab("Kỹ năng & kinh nghiệm")}
                className="inline-flex items-center gap-1.5 rounded-xl bg-snow px-3 py-1.5 font-semibold text-ink transition hover:bg-sky hover:text-brand"
              >
                <span className="text-brand">⚡</span>
                {effectiveSkillsCount} kỹ năng
              </button>
              <button
                type="button"
                onClick={() => setTab("Kỹ năng & kinh nghiệm")}
                className="inline-flex items-center gap-1.5 rounded-xl bg-snow px-3 py-1.5 font-semibold text-ink transition hover:bg-sky hover:text-brand"
              >
                <span className="text-brand">💼</span>
                {experience.items.length} kinh nghiệm
              </button>
              <button
                type="button"
                onClick={() => setTab("Tổng quan")}
                className="inline-flex items-center gap-1.5 rounded-xl bg-snow px-3 py-1.5 font-semibold text-ink transition hover:bg-sky hover:text-brand"
              >
                <span className="text-brand">🎬</span>
                {portfolioItems.length} ảnh / video
              </button>
              <button
                type="button"
                onClick={() => setTab("CV")}
                className={`inline-flex items-center gap-1.5 rounded-xl px-3 py-1.5 font-semibold transition ${
                  hasCv
                    ? "bg-mint/70 text-[#12793a] hover:bg-mint"
                    : "bg-peach text-[#b4531a] hover:brightness-95"
                }`}
              >
                <span>📄</span>
                {hasCv ? "Đã tải CV PDF" : "Chưa có CV"}
              </button>
            </div>
          </div>
        </div>
      </Card>

      {/* Navigation Tabs */}
      <div role="tablist" className="mb-6 flex gap-2 overflow-x-auto pb-1">
        {tabs.map((t) => (
          <button
            key={t}
            role="tab"
            aria-selected={tab === t}
            onClick={() => setTab(t)}
            className={`shrink-0 whitespace-nowrap rounded-full px-5 py-2.5 text-sm font-semibold transition-all ${
              tab === t
                ? "bg-navy text-white shadow-sm"
                : "border border-rule bg-white text-ink-soft hover:border-brand/40 hover:text-brand"
            }`}
          >
            {t}
          </button>
        ))}
      </div>

      {/* TAB 1: TỔNG QUAN (04.01, 04.02, 04.03) */}
      {tab === "Tổng quan" && (
        <div className="grid min-w-0 grid-cols-[minmax(0,1fr)] gap-6 xl:grid-cols-[minmax(0,1fr)_290px]">
          <div className="min-w-0 space-y-6">
            {/* 04.02 — Manage Self-Introduction */}
            <Card
              title="Giới thiệu bản thân"
              aside={
                savedIntro ? (
                  <span role="status" className="rounded-full bg-mint px-3 py-1 text-xs font-semibold text-[#12793a]">
                    ✓ Đã lưu
                  </span>
                ) : (
                  <span className="text-xs text-ink-soft">Tối thiểu 40 ký tự</span>
                )
              }
            >
              {introError && (
                <p
                  role="alert"
                  className="mb-3 rounded-xl bg-danger/10 px-3.5 py-2 text-xs font-medium text-danger"
                >
                  {introError}
                </p>
              )}
              <textarea
                value={intro}
                onChange={(e) => setIntro(e.target.value)}
                rows={5}
                className={areaCls}
                aria-label="Giới thiệu bản thân"
                placeholder="Hãy giới thiệu ngắn gọn về bản thân, thế mạnh, ca làm phù hợp và mục tiêu công việc của bạn..."
              />
              <div className="mt-3 flex flex-wrap items-center justify-between gap-2 text-xs">
                <span
                  className={
                    intro.length > MAX_INTRO_LENGTH
                      ? "font-semibold text-danger"
                      : "text-ink-soft"
                  }
                >
                  {intro.length}/{MAX_INTRO_LENGTH} ký tự
                </span>
                <Button
                  onClick={saveIntro}
                  disabled={intro.length > MAX_INTRO_LENGTH || savingIntro}
                  className="!px-5 !py-2"
                >
                  {savingIntro ? "Đang lưu..." : "Lưu giới thiệu"}
                </Button>
              </div>
            </Card>

            {/* 04.03 — Manage Portfolio Media (Visual Gallery Grid) */}
            <Card>
              <div className="mb-5 space-y-2.5">
                <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
                  <div className="flex items-center gap-2.5">
                    <h2 className="font-display text-lg font-bold text-navy">
                      Hình ảnh, Video giới thiệu & Bằng cấp
                    </h2>
                    <span className="rounded-full bg-brand/10 px-2.5 py-0.5 text-xs font-bold text-brand">
                      {portfolioItems.length} mục
                    </span>
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    <button
                      type="button"
                      disabled={portfolioBusy}
                      onClick={() => {
                        setPortfolioError("")
                        setPortfolioFile(null)
                        setPortfolioMediaType("VIDEO")
                        setPortfolioMode(portfolioMode === "video" ? null : "video")
                      }}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-lilac/40 bg-lilac/15 px-3.5 py-1.5 text-xs font-bold text-[#5b34c9] transition hover:bg-lilac/30"
                    >
                      <span>🎬</span>
                      <span>Video giới thiệu</span>
                    </button>
                    <button
                      type="button"
                      disabled={portfolioBusy}
                      onClick={() => {
                        setPortfolioError("")
                        setPortfolioFile(null)
                        setPortfolioMediaType("IMAGE")
                        setPortfolioMode(portfolioMode === "image" ? null : "image")
                      }}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-brand/25 bg-sky/60 px-3.5 py-1.5 text-xs font-bold text-brand transition hover:border-brand hover:bg-sky"
                    >
                      <span>🖼️</span>
                      <span>Ảnh / Bằng cấp</span>
                    </button>
                    <button
                      type="button"
                      disabled={portfolioBusy}
                      onClick={() => {
                        setPortfolioError("")
                        setPortfolioMode(portfolioMode === "link" ? null : "link")
                      }}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-ink-soft transition hover:border-brand hover:text-brand"
                    >
                      <span>🔗</span>
                      <span>Thêm Liên kết</span>
                    </button>
                  </div>
                </div>
                <p className="text-xs text-ink-soft leading-relaxed">
                  Tạo điểm nhấn với nhà tuyển dụng bằng video ngắn 30–60s tự giới thiệu, hình ảnh làm việc thực tế hoặc bằng cấp, chứng chỉ.
                </p>
              </div>
              {portfolioError && (
                <p
                  role="alert"
                  className="mb-4 rounded-xl bg-danger/10 px-3.5 py-2.5 text-xs font-medium text-danger"
                >
                  {portfolioError}
                </p>
              )}
              {portfolioSyncRequired && (
                <div role="alert" className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-xl bg-butter px-3.5 py-2.5 text-xs text-navy">
                  <span>Chưa xác nhận được danh sách mới nhất từ máy chủ. Vui lòng tải lại trước khi thao tác tiếp.</span>
                  <Button type="button" variant="ghost" className="!px-3 !py-1.5 !text-xs" onClick={() => void retryPortfolio()} disabled={syncingPortfolio || submittingPortfolio || reorderingPortfolio || deleting}>
                    {syncingPortfolio ? "Đang tải lại..." : "Tải lại danh sách"}
                  </Button>
                </div>
              )}
              {pendingPortfolioOp?.uncertain && portfolioMode === null && (
                <div role="alert" className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-xl bg-butter px-3.5 py-2.5 text-xs text-navy">
                  <span>Chưa xác nhận được kết quả thêm mục Portfolio từ máy chủ. Bấm Thử lại để hoàn tất mà không tạo trùng.</span>
                  <div className="flex items-center gap-2">
                    <Button type="button" variant="ghost" className="!px-3 !py-1.5 !text-xs" onClick={() => void handleRetryPendingPortfolio()} disabled={portfolioRetryBusy}>
                      {submittingPortfolio ? "Đang thử lại..." : "Thử lại"}
                    </Button>
                    <Button type="button" variant="ghost" className="!px-2.5 !py-1.5 !text-xs" onClick={() => updatePendingPortfolioOp(null)} disabled={submittingPortfolio}>
                      Bỏ qua
                    </Button>
                  </div>
                </div>
              )}
              {portfolioSuccess && (
                <p
                  role="status"
                  className="mb-4 rounded-xl bg-mint px-3.5 py-2.5 text-xs font-semibold text-[#12793a]"
                >
                  {portfolioSuccess}
                </p>
              )}

              {/* Modal Upload Video */}
              {portfolioMode === "video" && (
                <Modal
                  title="Tải Video ngắn giới thiệu bản thân"
                  onClose={() => {
                    setPortfolioMode(null)
                    setPortfolioFile(null)
                  }}
                >
                  <form
                    onSubmit={handleUploadPortfolioFile}
                    className="space-y-4"
                  >
                    <div className="rounded-xl border border-lilac/30 bg-lilac/10 p-3.5 text-xs text-[#4b28a8]">
                      <div className="mb-1 flex items-center gap-1.5 font-bold">
                        <span>🎬</span>
                        <span>Bí quyết tạo điểm nhấn:</span>
                      </div>
                      <p className="leading-relaxed">
                        Quay clip <strong>30–60 giây</strong> tự giới thiệu: Họ tên, trường/ngành học, sự nhanh nhẹn, kinh nghiệm làm ca hoặc mong muốn nhận việc. Nhà tuyển dụng rất ấn tượng với ứng viên tự tin trước ống kính!
                      </p>
                    </div>

                    <input
                      ref={portfolioFileInputRef}
                      type="file"
                      accept="video/*"
                      onChange={onSelectPortfolioFile}
                      className="hidden"
                    />

                    <div className="rounded-xl border-2 border-dashed border-lilac/40 bg-lilac/5 p-5 text-center">
                      {portfolioFile ? (
                        <div className="space-y-2">
                          <div className="inline-flex items-center gap-2 rounded-xl bg-lilac/25 px-3 py-1.5 text-xs font-bold text-[#4b28a8]">
                            <span>🎥</span>
                            <span className="max-w-xs truncate">{portfolioFile.name}</span>
                            <span className="font-normal text-ink-soft">
                              ({(portfolioFile.size / (1024 * 1024)).toFixed(1)} MB)
                            </span>
                          </div>
                          <div>
                            <Button
                              type="button"
                              variant="ghost"
                              className="!px-3 !py-1 !text-xs !text-[#4b28a8]"
                              onClick={() => portfolioFileInputRef.current?.click()}
                            >
                              Chọn video khác
                            </Button>
                          </div>
                        </div>
                      ) : (
                        <div className="space-y-2">
                          <div className="text-3xl">📹</div>
                          <p className="text-xs font-bold text-navy">Chọn video giới thiệu từ thiết bị</p>
                          <p className="text-[11px] text-ink-soft">Hỗ trợ MP4, WebM (tối đa 50MB theo chuẩn SRS UC-32)</p>
                          <Button
                            type="button"
                            variant="ghost"
                            className="!mt-2 !border-lilac/40 !bg-white !px-4 !py-1.5 !text-xs !text-[#4b28a8] hover:!bg-lilac/20"
                            onClick={() => portfolioFileInputRef.current?.click()}
                          >
                            Chọn tệp video
                          </Button>
                        </div>
                      )}
                    </div>

                    <Field
                      label="Tiêu đề / Lời dẫn video (tối đa 500 ký tự)"
                      placeholder="Ví dụ: Clip 30s tự giới thiệu bản thân - Khánh Barista"
                      maxLength={MAX_CAPTION_LENGTH}
                      value={portfolioCaption}
                      onChange={(e) => handlePortfolioCaptionChange(e.target.value)}
                    />
                    {renderPortfolioModalFeedback("VIDEO")}

                    <div className="flex justify-end gap-2 border-t border-rule/60 pt-3">
                      <Button
                        type="button"
                        variant="ghost"
                        className="!px-4 !py-2 !text-xs"
                        onClick={() => {
                          setPortfolioMode(null)
                          setPortfolioFile(null)
                        }}
                      >
                        Hủy
                      </Button>
                      <Button
                        type="submit"
                        disabled={portfolioBusy || !portfolioFile}
                        className="!bg-brand !px-5 !py-2 !text-xs text-white shadow-xs"
                      >
                        {submittingPortfolio ? "Đang tải video..." : "Tải lên ngay"}
                      </Button>
                    </div>
                  </form>
                </Modal>
              )}

              {/* Modal Upload Image / Certificate */}
              {portfolioMode === "image" && (
                <Modal
                  title="Tải Hình ảnh / Bằng cấp & Chứng chỉ"
                  onClose={() => {
                    setPortfolioMode(null)
                    setPortfolioFile(null)
                  }}
                >
                  <form
                    onSubmit={handleUploadPortfolioFile}
                    className="space-y-4"
                  >
                    <div className="rounded-xl border border-sky/40 bg-sky/20 p-3.5 text-xs text-brand">
                      <div className="mb-1 flex items-center gap-1.5 font-bold">
                        <span>🖼️</span>
                        <span>Gợi ý hình ảnh uy tín:</span>
                      </div>
                      <p className="leading-relaxed text-ink">
                        Ảnh bạn đang làm ca thực tế (pha chế quầy bar, phục vụ bàn, bán hàng...), ảnh đồng phục/quán cũ, hoặc ảnh bằng cấp, chứng chỉ kỹ năng (Pha chế, MOS Tin học, IELTS, Sơ cứu...).
                      </p>
                    </div>

                    <input
                      ref={portfolioFileInputRef}
                      type="file"
                      accept="image/*"
                      onChange={onSelectPortfolioFile}
                      className="hidden"
                    />

                    <div className="rounded-xl border-2 border-dashed border-brand/30 bg-sky/10 p-5 text-center">
                      {portfolioFile ? (
                        <div className="space-y-2">
                          <div className="inline-flex items-center gap-2 rounded-xl bg-sky px-3 py-1.5 text-xs font-bold text-brand">
                            <span>🖼️</span>
                            <span className="max-w-xs truncate">{portfolioFile.name}</span>
                            <span className="font-normal text-ink-soft">
                              ({(portfolioFile.size / (1024 * 1024)).toFixed(1)} MB)
                            </span>
                          </div>
                          <div>
                            <Button
                              type="button"
                              variant="ghost"
                              className="!px-3 !py-1 !text-xs !text-brand"
                              onClick={() => portfolioFileInputRef.current?.click()}
                            >
                              Chọn ảnh khác
                            </Button>
                          </div>
                        </div>
                      ) : (
                        <div className="space-y-2">
                          <div className="text-3xl">📷</div>
                          <p className="text-xs font-bold text-navy">Chọn hình ảnh từ thiết bị</p>
                          <p className="text-[11px] text-ink-soft">Hỗ trợ JPG, PNG, WEBP (tối đa 10MB)</p>
                          <Button
                            type="button"
                            variant="ghost"
                            className="!mt-2 !border-brand/30 !bg-white !px-4 !py-1.5 !text-xs !text-brand hover:!bg-sky"
                            onClick={() => portfolioFileInputRef.current?.click()}
                          >
                            Chọn tệp ảnh
                          </Button>
                        </div>
                      )}
                    </div>

                    <Field
                      label="Tên / Chú thích hình ảnh (tối đa 500 ký tự)"
                      placeholder="Ví dụ: Chứng chỉ pha chế Cà phê Espresso cơ bản"
                      maxLength={MAX_CAPTION_LENGTH}
                      value={portfolioCaption}
                      onChange={(e) => handlePortfolioCaptionChange(e.target.value)}
                    />
                    {renderPortfolioModalFeedback("IMAGE")}

                    <div className="flex justify-end gap-2 border-t border-rule/60 pt-3">
                      <Button
                        type="button"
                        variant="ghost"
                        className="!px-4 !py-2 !text-xs"
                        onClick={() => {
                          setPortfolioMode(null)
                          setPortfolioFile(null)
                        }}
                      >
                        Hủy
                      </Button>
                      <Button
                        type="submit"
                        disabled={portfolioBusy || !portfolioFile}
                        className="!bg-brand !px-5 !py-2 !text-xs text-white shadow-xs"
                      >
                        {submittingPortfolio ? "Đang tải ảnh..." : "Tải lên ngay"}
                      </Button>
                    </div>
                  </form>
                </Modal>
              )}

              {/* Modal Add Portfolio Link */}
              {portfolioMode === "link" && (
                <Modal
                  title="Thêm liên kết ngoài / Mạng xã hội"
                  onClose={() => setPortfolioMode(null)}
                >
                  <form
                    onSubmit={handleAddPortfolioLink}
                    className="space-y-4"
                  >
                    <div className="rounded-xl border border-peach/40 bg-peach/15 p-3.5 text-xs text-[#b4531a]">
                      <div className="mb-1 flex items-center gap-1.5 font-bold">
                        <span>🔗</span>
                        <span>Gợi ý liên kết:</span>
                      </div>
                      <p className="leading-relaxed text-ink">
                        Đường dẫn video TikTok/YouTube của bạn, bài viết chuyên môn, tài liệu chứng nhận lưu trên Google Drive hoặc portfolio cá nhân.
                      </p>
                    </div>

                    <Field
                      label="Đường dẫn liên kết (URL) *"
                      placeholder="https://youtube.com/... hoặc https://drive.google.com/..."
                      value={portfolioLinkUrl}
                      onChange={(e) => handlePortfolioLinkUrlChange(e.target.value)}
                      required
                    />
                    <Field
                      label="Tiêu đề / Tên liên kết (tối đa 500 ký tự)"
                      placeholder="Ví dụ: Video TikTok biểu diễn kỹ thuật Latte Art"
                      maxLength={MAX_CAPTION_LENGTH}
                      value={portfolioCaption}
                      onChange={(e) => handlePortfolioCaptionChange(e.target.value)}
                    />
                    {renderPortfolioModalFeedback("link")}
                    <div className="flex justify-end gap-2 border-t border-rule/60 pt-3">
                      <Button
                        type="button"
                        variant="ghost"
                        className="!px-4 !py-2 !text-xs"
                        onClick={() => setPortfolioMode(null)}
                      >
                        Hủy
                      </Button>
                      <Button
                        type="submit"
                        disabled={portfolioBusy}
                        className="!bg-brand !px-5 !py-2 !text-xs text-white shadow-xs"
                      >
                        {submittingPortfolio ? "Đang lưu..." : "Lưu liên kết"}
                      </Button>
                    </div>
                  </form>
                </Modal>
              )}

              {/* Portfolio Visual Gallery Grid */}
              {portfolioItems.length > 0 ? (
                <ul className="grid gap-4 sm:grid-cols-2">
                  {portfolioItems.map((item, idx) => {
                    let linkHost = "Liên kết ngoài"
                    if (item.mediaType === "LINK") {
                      try {
                        linkHost = new URL(item.mediaUrl).hostname.replace(/^www\./, "")
                      } catch {
                        linkHost = "Liên kết dự án"
                      }
                    }

                    return (
                      <li
                        key={item.id}
                        className="group flex flex-col overflow-hidden rounded-2xl border border-rule bg-white shadow-xs transition hover:border-brand/40 hover:shadow-md"
                      >
                        {/* Media Preview Area */}
                        <div className="relative h-44 w-full overflow-hidden bg-navy/5">
                          {item.mediaType === "IMAGE" ? (
                            <button
                              type="button"
                              onClick={() => setLightboxItem(item)}
                              className="relative block h-full w-full cursor-pointer text-left focus:outline-none"
                            >
                              <img
                                src={item.mediaUrl}
                                alt={item.caption || "Ảnh minh chứng"}
                                className="h-full w-full object-cover transition duration-300 group-hover:scale-105"
                              />
                              <div className="absolute inset-0 flex items-center justify-center bg-navy/0 opacity-0 transition group-hover:bg-navy/35 group-hover:opacity-100">
                                <span className="rounded-full bg-white/95 px-3.5 py-1.5 text-xs font-bold text-navy shadow-sm">
                                  🔍 Xem ảnh lớn
                                </span>
                              </div>
                            </button>
                          ) : item.mediaType === "VIDEO" ? (
                            <video
                              src={item.mediaUrl}
                              controls
                              preload="metadata"
                              className="h-full w-full bg-black object-cover"
                            />
                          ) : (
                            <a
                              href={item.mediaUrl}
                              target="_blank"
                              rel="noopener noreferrer"
                              className="flex h-full w-full flex-col justify-between bg-gradient-to-br from-sky via-white to-peach/50 p-5 transition group-hover:from-sky/80"
                            >
                              <span className="inline-flex w-fit items-center gap-1.5 rounded-full bg-white/90 px-3 py-1 text-xs font-bold text-brand shadow-2xs">
                                🌐 {linkHost}
                              </span>
                              <div>
                                <p className="line-clamp-2 font-display text-base font-bold text-navy group-hover:text-brand">
                                  {item.caption || linkHost}
                                </p>
                                <p className="mt-1 truncate text-xs font-medium text-brand">
                                  Nhấn để mở liên kết ↗
                                </p>
                              </div>
                            </a>
                          )}

                          {/* Top-left Media Badge */}
                          <span className="pointer-events-none absolute left-3 top-3 inline-flex items-center gap-1 rounded-full bg-navy/80 px-2.5 py-1 text-[11px] font-bold text-white shadow-xs backdrop-blur-md">
                            {item.mediaType === "IMAGE"
                              ? "🖼️ Ảnh"
                              : item.mediaType === "VIDEO"
                              ? "🎬 Video"
                              : "🔗 Link"}
                          </span>

                          {/* Top-right Floating Action Bar */}
                          <div className="absolute right-3 top-3 flex items-center gap-0.5 rounded-xl border border-white/80 bg-white/95 p-1 shadow-md backdrop-blur-md transition">
                            <button
                              type="button"
                              disabled={idx === 0 || portfolioBusy}
                              onClick={(e) => {
                                e.stopPropagation()
                                handleMovePortfolioItem(idx, -1)
                              }}
                              aria-label="Đưa lên trước"
                              title="Đưa lên trước"
                              className="grid size-6 place-items-center rounded-lg text-ink-soft transition hover:bg-sky hover:text-brand disabled:cursor-not-allowed disabled:opacity-25 disabled:hover:bg-transparent disabled:hover:text-ink-soft"
                            >
                              <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="2.2" className="size-3.5">
                                <path d="m15 12.5-5-5-5 5" strokeLinecap="round" strokeLinejoin="round" />
                              </svg>
                            </button>
                            <button
                              type="button"
                              disabled={idx === portfolioItems.length - 1 || portfolioBusy}
                              onClick={(e) => {
                                e.stopPropagation()
                                handleMovePortfolioItem(idx, 1)
                              }}
                              aria-label="Đưa ra sau"
                              title="Đưa ra sau"
                              className="grid size-6 place-items-center rounded-lg text-ink-soft transition hover:bg-sky hover:text-brand disabled:cursor-not-allowed disabled:opacity-25 disabled:hover:bg-transparent disabled:hover:text-ink-soft"
                            >
                              <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="2.2" className="size-3.5">
                                <path d="m5 7.5 5 5 5-5" strokeLinecap="round" strokeLinejoin="round" />
                              </svg>
                            </button>
                            <div className="mx-0.5 h-3.5 w-px bg-rule/80" />
                            <button
                              type="button"
                              onClick={(e) => {
                                e.stopPropagation()
                                setDel({
                                  kind: "portfolio",
                                  id: item.id,
                                  label: item.caption || item.mediaUrl,
                                })
                              }}
                              disabled={portfolioBusy}
                              aria-label="Xóa mục này"
                              title="Xóa mục này"
                              className="grid size-6 place-items-center rounded-lg text-ink-muted transition hover:bg-danger/10 hover:text-danger"
                            >
                              <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.8" className="size-3.5">
                                <path d="M4 6h12M8.5 3h3a1 1 0 0 1 1 1v2H7.5V4a1 1 0 0 1 1-1ZM5.5 6l.8 10a1.5 1.5 0 0 0 1.5 1.4h4.4a1.5 1.5 0 0 0 1.5-1.4l.8-10M8 9.5v5M12 9.5v5" strokeLinecap="round" strokeLinejoin="round"/>
                              </svg>
                            </button>
                          </div>
                        </div>

                        {/* Card Body Info & Clean Link */}
                        <div className="flex flex-1 flex-col justify-between p-4">
                          <p
                            className="line-clamp-2 text-sm font-bold leading-snug text-navy"
                            title={item.caption || item.mediaUrl}
                          >
                            {item.caption ||
                              (item.mediaType === "VIDEO"
                                ? "Video giới thiệu bản thân"
                                : item.mediaType === "IMAGE"
                                ? "Hình ảnh minh chứng / Bằng cấp"
                                : linkHost)}
                          </p>

                          <div className="mt-3 flex items-center justify-between border-t border-rule/70 pt-2.5 text-xs">
                            <span className="truncate text-ink-soft">
                              {item.mediaType === "IMAGE"
                                ? "Ảnh đính kèm"
                                : item.mediaType === "VIDEO"
                                ? "Clip tự giới thiệu"
                                : linkHost}
                            </span>
                            {item.mediaType === "IMAGE" ? (
                              <button
                                type="button"
                                onClick={() => setLightboxItem(item)}
                                className="inline-flex shrink-0 items-center gap-1 font-semibold text-brand hover:underline"
                              >
                                🔍 Xem ảnh lớn
                              </button>
                            ) : (
                              <a
                                href={item.mediaUrl}
                                target="_blank"
                                rel="noopener noreferrer"
                                className="inline-flex shrink-0 items-center gap-1 font-semibold text-brand hover:underline"
                              >
                                Mở tab mới ↗
                              </a>
                            )}
                          </div>
                        </div>
                      </li>
                    )
                  })}
                </ul>
              ) : (
                <div className="rounded-2xl border-2 border-dashed border-rule bg-snow/60 p-8 text-center">
                  <div className="mx-auto grid size-12 place-items-center rounded-2xl bg-sky font-display text-xl text-brand">
                    🎬
                  </div>
                  <p className="mt-3 font-display text-base font-bold text-navy">
                    Tạo điểm nhấn hồ sơ bằng Video, Hình ảnh & Bằng cấp
                  </p>
                  <p className="mx-auto mt-1 max-w-md text-xs text-ink-soft">
                    Đăng tải video ngắn 30–60s tự giới thiệu bản thân, ảnh chụp khi làm việc thực tế, hoặc các chứng chỉ/bằng cấp để nhà tuyển dụng tin tưởng và ưu tiên liên hệ bạn trước.
                  </p>
                  <div className="mt-4 flex flex-wrap justify-center gap-2">
                    <button
                      type="button"
                      disabled={portfolioBusy}
                      onClick={() => {
                        setPortfolioError("")
                        setPortfolioFile(null)
                        setPortfolioMediaType("VIDEO")
                        setPortfolioMode("video")
                      }}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-lilac/40 bg-lilac/20 px-4 py-2 text-xs font-bold text-[#5b34c9] transition hover:bg-lilac/30"
                    >
                      <span>🎬</span>
                      <span>Tải Video giới thiệu (30-60s)</span>
                    </button>
                    <button
                      type="button"
                      disabled={portfolioBusy}
                      onClick={() => {
                        setPortfolioError("")
                        setPortfolioFile(null)
                        setPortfolioMediaType("IMAGE")
                        setPortfolioMode("image")
                      }}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-brand/25 bg-sky px-4 py-2 text-xs font-bold text-brand transition hover:bg-sky/80"
                    >
                      <span>🖼️</span>
                      <span>Tải Ảnh / Bằng cấp</span>
                    </button>
                    <button
                      type="button"
                      disabled={portfolioBusy}
                      onClick={() => {
                        setPortfolioError("")
                        setPortfolioMode("link")
                      }}
                      className="inline-flex items-center gap-1.5 rounded-xl border border-rule bg-white px-4 py-2 text-xs font-semibold text-ink-soft transition hover:border-brand hover:text-brand"
                    >
                      <span>🔗</span>
                      <span>Thêm Liên kết</span>
                    </button>
                  </div>
                </div>
              )}
            </Card>
          </div>

          {/* Profile Completeness Card */}
          <Card title="Độ hoàn thiện hồ sơ" className="h-fit">
            <div className="flex items-baseline justify-between">
              <p className="font-display text-4xl font-extrabold text-brand">{pct}%</p>
              <span className="text-xs font-semibold text-ink-soft">
                {checks.filter((c) => c[1]).length}/{checks.length} hạng mục
              </span>
            </div>
            <div className="mt-3 h-2.5 overflow-hidden rounded-full bg-mist">
              <div
                className="h-full rounded-full bg-gradient-to-r from-brand to-aqua transition-all duration-500"
                style={{ width: `${pct}%` }}
              />
            </div>
            <ul className="mt-5 space-y-2.5 text-sm">
              {checks.map(([l, ok]) => {
                const handleJump = () => {
                  if (l === "Ít nhất 3 kỹ năng" || (l as string) === "Hình ảnh, Video hoặc kinh nghiệm") {
                    setTab(l === "Ít nhất 3 kỹ năng" ? "Kỹ năng & kinh nghiệm" : "Tổng quan")
                  } else if (l === "Tải lên CV PDF") {
                    setTab("CV")
                  } else if (l === "Thông tin liên hệ") {
                    window.location.hash = "#/account"
                  }
                }
                return (
                  <li
                    key={l}
                    className={`flex items-center justify-between gap-2 rounded-xl px-3 py-2 transition ${
                      ok ? "bg-snow/70 text-ink" : "bg-peach/35 text-navy"
                    }`}
                  >
                    <div className="flex items-center gap-2.5">
                      <span
                        className={`grid size-5 shrink-0 place-items-center rounded-full text-[11px] font-bold ${
                          ok ? "bg-mint text-[#12793a]" : "bg-white text-[#b4531a] shadow-2xs"
                        }`}
                      >
                        {ok ? "✓" : "!"}
                      </span>
                      <span className={ok ? "font-medium" : "font-semibold"}>{l}</span>
                    </div>
                    {!ok && (
                      <button
                        type="button"
                        onClick={handleJump}
                        className="shrink-0 text-xs font-bold text-brand hover:underline"
                      >
                        Bổ sung →
                      </button>
                    )}
                  </li>
                )
              })}
            </ul>
          </Card>
        </div>
      )}

      {/* TAB 2: KỸ NĂNG & KINH NGHIỆM (04.04 & 04.05 UI) */}
      {tab === "Kỹ năng & kinh nghiệm" && (
        <div className="space-y-6">
          {/* 04.04 — Manage Job Seeker Skills */}
          <Card
            title="Kỹ năng & Mức độ thành thạo"
            aside={
              skillsSaved ? (
                <span role="status" className="rounded-full bg-mint px-3 py-1 text-xs font-semibold text-[#12793a]">
                  ✓ Đã lưu kỹ năng
                </span>
              ) : (
                <span className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">
                  {selectedSkills.length} kỹ năng
                </span>
              )
            }
          >
            {(skillsError || skillOptionsError) && (
              <p
                role="alert"
                className="mb-4 rounded-xl bg-danger/10 px-3.5 py-2.5 text-xs font-medium text-danger"
              >
                {skillsError || skillOptionsError}
                {skillOptionsError && (
                  <button
                    type="button"
                    onClick={loadSkillOptions}
                    disabled={loadingSkillOptions}
                    className="ml-3 font-semibold underline"
                  >
                    Thử tải lại danh mục
                  </button>
                )}
              </p>
            )}

            {selectedSkills.length > 0 ? (
              <ul className="grid gap-3.5 sm:grid-cols-2">
                {selectedSkills.map((s) => {
                  return (
                    <li
                      key={s.skillId}
                      className="group flex flex-col justify-between gap-3 rounded-2xl border border-rule/90 bg-white p-4 shadow-2xs transition hover:border-brand/40 hover:shadow-xs"
                    >
                      {/* Top Row: Skill Name & Delete Button */}
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0 flex-1">
                          <p className="font-display text-sm font-bold text-navy sm:text-base">
                            {s.name}
                          </p>
                        </div>
                        <button
                          type="button"
                          disabled={savingSkills}
                          aria-label={`Xóa kỹ năng ${s.name}`}
                          title={`Xóa kỹ năng ${s.name}`}
                          onClick={() => handleRemoveSkill(s.skillId)}
                          className="grid size-7 shrink-0 place-items-center rounded-lg text-ink-muted transition hover:bg-danger/10 hover:text-danger"
                        >
                          <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.8" className="size-4">
                            <path d="M4 6h12M8.5 3h3a1 1 0 0 1 1 1v2H7.5V4a1 1 0 0 1 1-1ZM5.5 6l.8 10a1.5 1.5 0 0 0 1.5 1.4h4.4a1.5 1.5 0 0 0 1.5-1.4l.8-10M8 9.5v5M12 9.5v5" strokeLinecap="round" strokeLinejoin="round"/>
                          </svg>
                        </button>
                      </div>

                      {/* Bottom Row: 3-segment Interactive Level Selector */}
                      <div className="space-y-1.5 pt-1">
                        <div className="flex items-center justify-between text-[11px] font-semibold text-ink-soft">
                          <span>Mức độ thành thạo:</span>
                          <span
                            className={
                              s.proficiencyLevel === "ADVANCED"
                                ? "font-bold text-[#12793a]"
                                : s.proficiencyLevel === "INTERMEDIATE"
                                ? "font-bold text-[#8a6a00]"
                                : "font-bold text-brand"
                            }
                          >
                            {s.proficiencyLevel ? proficiencyLabels[s.proficiencyLevel] : "Chưa chọn"}
                          </span>
                        </div>

                        <div className="grid grid-cols-3 gap-1 rounded-xl bg-mist/60 p-1">
                          {(["BEGINNER", "INTERMEDIATE", "ADVANCED"] as const).map((lvl) => {
                            const isSelected = s.proficiencyLevel === lvl
                            return (
                              <button
                                key={lvl}
                                type="button"
                                disabled={savingSkills}
                                onClick={() => handleUpdateSkillProficiency(s.skillId, lvl)}
                                className={`rounded-lg py-1 text-center text-xs font-semibold transition-all ${
                                  isSelected
                                    ? lvl === "ADVANCED"
                                      ? "bg-mint text-[#12793a] shadow-xs"
                                      : lvl === "INTERMEDIATE"
                                      ? "bg-butter text-[#8a6a00] shadow-xs"
                                      : "bg-sky text-brand shadow-xs"
                                    : "text-ink-soft hover:bg-white/80 hover:text-navy"
                                }`}
                              >
                                {proficiencyLabels[lvl]}
                              </button>
                            )
                          })}
                        </div>
                      </div>
                    </li>
                  )
                })}
              </ul>
            ) : (
              <p className="text-sm text-ink-soft">
                Chưa có kỹ năng nào được gắn vào hồ sơ. Hãy chọn kỹ năng và mức độ thành thạo bên dưới.
              </p>
            )}

            {/* Form Thêm Kỹ Năng */}
            <div className="mt-6 rounded-2xl border border-rule/80 bg-snow/60 p-4">
              <div className="mb-3 flex items-center gap-2">
                <span className="grid size-6 place-items-center rounded-lg bg-sky text-xs text-brand font-bold">⚡</span>
                <p className="text-xs font-bold uppercase tracking-wider text-navy">
                  Thêm kỹ năng mới vào hồ sơ
                </p>
              </div>

              <form
                onSubmit={handleAddSkillFromCatalog}
                className="grid min-w-0 gap-3 sm:grid-cols-[minmax(0,1fr)_160px_auto]"
              >
                <div className="relative">
                  <select
                    aria-label="Chọn kỹ năng từ danh mục"
                    value={selectedSkillId}
                    disabled={loadingSkillOptions || Boolean(skillOptionsError) || savingSkills}
                    onChange={(e) => setSelectedSkillId(e.target.value)}
                    className="w-full rounded-xl border border-rule bg-white px-3.5 py-2.5 text-sm font-medium text-navy focus:border-brand focus:outline-none"
                  >
                    <option value="">
                      {loadingSkillOptions ? "Đang tải danh mục..." : "-- Chọn kỹ năng từ danh mục --"}
                    </option>
                    {availableSkillChoices.map((opt) => (
                      <option key={opt.skillId} value={opt.skillId}>
                        {opt.name}
                        {opt.description ? ` — ${opt.description}` : ""}
                      </option>
                    ))}
                  </select>
                </div>

                <select
                  aria-label="Mức độ thành thạo"
                  value={selectedProficiency}
                  onChange={(e) =>
                    setSelectedProficiency(e.target.value as "" | ProficiencyLevel)
                  }
                  className="rounded-xl border border-rule bg-white px-3.5 py-2.5 text-sm font-medium text-navy focus:border-brand focus:outline-none"
                >
                  <option value="BEGINNER">Cơ bản</option>
                  <option value="INTERMEDIATE">Trung bình</option>
                  <option value="ADVANCED">Thành thạo</option>
                  <option value="">Không chỉ định</option>
                </select>

                <Button
                  type="submit"
                  disabled={savingSkills || loadingSkillOptions || Boolean(skillOptionsError) || !selectedSkillId}
                  className="!px-5 !py-2.5 whitespace-nowrap"
                >
                  {savingSkills ? "Đang lưu..." : "+ Thêm kỹ năng"}
                </Button>
              </form>
            </div>
          </Card>

          <WorkExperienceCard key={userId} model={experience} />
        </div>
      )}

      {/* TAB 3: QUẢN LÝ CV HIỆN HÀNH (04.08, 04.09, 04.10) */}
      {tab === "CV" && (
        <Card
          title="CV ứng tuyển của bạn"
          aside={
            <Button
              onClick={() => file.current?.click()}
              disabled={cvBusy}
              className="!px-5 !py-2"
            >
              {uploadingCv
                ? "Đang tải lên..."
                : currentCv
                ? "Thay thế CV (PDF)"
                : "Tải CV lên (PDF)"}
            </Button>
          }
        >
          <input
            ref={file}
            type="file"
            accept=".pdf,application/pdf"
            onChange={uploadCv}
            disabled={cvBusy}
            className="hidden"
          />

          {cvErr && (
            <p
              role="alert"
              className="mb-4 rounded-2xl bg-danger/10 px-4 py-2.5 text-sm font-medium text-danger"
            >
              {cvErr}
            </p>
          )}
          {cvSyncRequired && (
            <div role="alert" className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-2xl bg-butter px-4 py-2.5 text-sm text-navy">
              <span>Chưa xác nhận được trạng thái CV mới nhất từ máy chủ. Vui lòng tải lại trước khi thao tác tiếp.</span>
              <Button type="button" variant="ghost" className="!px-3 !py-1.5 !text-xs" onClick={() => void retryCurrentCv()} disabled={syncingCv || cvMutation !== null}>
                {syncingCv ? "Đang tải lại..." : "Tải lại trạng thái"}
              </Button>
            </div>
          )}
          {cvSuccess && (
            <p
              role="status"
              className="mb-4 rounded-2xl bg-mint px-4 py-2.5 text-sm font-semibold text-[#12793a]"
            >
              {cvSuccess}
            </p>
          )}

          {currentCv ? (
            <div className="grid gap-6 rounded-3xl border border-rule bg-snow/70 p-6 md:grid-cols-[240px_minmax(0,1fr)]">
              {/* Interactive CV Thumbnail Preview Card */}
              <div className="flex flex-col items-center">
                <button
                  type="button"
                  disabled={openingCvAccess !== null || cvBusy}
                  onClick={() => handleOpenCvAccess(false)}
                  title="Nhấn để mở CV hoàn chỉnh ở tab mới"
                  className="group relative aspect-[210/297] w-full max-w-[240px] cursor-pointer overflow-hidden rounded-2xl border-2 border-rule bg-white text-left shadow-md transition hover:-translate-y-0.5 hover:border-brand hover:shadow-lg focus:outline-none"
                >
                  {cvPreviewUrl ? (
                    <iframe
                      src={`${cvPreviewUrl}#toolbar=0&navpanes=0&scrollbar=0&view=FitH`}
                      title={currentCv.originalFileName || "Xem trước CV PDF"}
                      className="pointer-events-none h-full w-full border-0 bg-white"
                    />
                  ) : (
                    <div className="flex h-full w-full flex-col justify-between bg-gradient-to-b from-white to-snow p-5">
                      <div className="space-y-2.5">
                        <div className="flex items-center gap-2.5">
                          <span className="grid size-9 place-items-center rounded-xl bg-brand/10 font-display text-xs font-extrabold text-brand">
                            CV
                          </span>
                          <div className="min-w-0 flex-1 space-y-1.5">
                            <div className="h-2.5 w-3/4 rounded-full bg-navy/20" />
                            <div className="h-2 w-1/2 rounded-full bg-navy/10" />
                          </div>
                        </div>
                        <div className="h-px w-full bg-rule" />
                        <div className="space-y-1.5 pt-1">
                          <div className="h-2 w-1/3 rounded-full bg-brand/30" />
                          <div className="h-1.5 w-full rounded-full bg-navy/10" />
                          <div className="h-1.5 w-5/6 rounded-full bg-navy/10" />
                          <div className="h-1.5 w-4/6 rounded-full bg-navy/10" />
                        </div>
                        <div className="space-y-1.5 pt-2">
                          <div className="h-2 w-2/5 rounded-full bg-brand/30" />
                          <div className="h-1.5 w-full rounded-full bg-navy/10" />
                          <div className="h-1.5 w-11/12 rounded-full bg-navy/10" />
                          <div className="h-1.5 w-3/4 rounded-full bg-navy/10" />
                        </div>
                      </div>
                      <div className="rounded-xl bg-peach/60 px-3 py-2 text-center">
                        <p className="truncate text-[11px] font-bold text-[#b4531a]">
                          {loadingCvPreview ? "Đang tạo ảnh thu nhỏ..." : currentCv.originalFileName || "CV.pdf"}
                        </p>
                      </div>
                    </div>
                  )}

                  {/* Hover Action Overlay */}
                  <div className="absolute inset-0 flex flex-col items-center justify-center bg-navy/0 p-4 text-center opacity-0 transition duration-200 group-hover:bg-navy/55 group-hover:opacity-100">
                    <span className="rounded-full bg-white px-4 py-2 text-xs font-bold text-navy shadow-md">
                      🔍 Mở CV ở tab mới ↗
                    </span>
                  </div>

                  {/* Bottom Hint Strip */}
                  <div className="absolute inset-x-0 bottom-0 bg-gradient-to-t from-navy/85 via-navy/55 to-transparent px-3 pb-2.5 pt-6 text-center">
                    <span className="text-[11px] font-semibold text-white">
                      Nhấn vào ảnh để mở bản đầy đủ ↗
                    </span>
                  </div>
                </button>
              </div>

              {/* Right Column — CV Details & Actions */}
              <div className="flex flex-col justify-between">
                <div>
                  <div className="flex flex-wrap items-center gap-2.5">
                    <span className="rounded-xl bg-peach px-2.5 py-1 text-xs font-extrabold text-[#b4531a]">
                      PDF
                    </span>
                    <span className="rounded-full bg-mint px-3 py-1 text-xs font-semibold text-[#12793a]">
                      ✓ Đang sử dụng để ứng tuyển
                    </span>
                  </div>

                  <h3 className="mt-3 break-all font-display text-xl font-bold text-navy">
                    {currentCv.originalFileName || "CV_Hien_Hanh.pdf"}
                  </h3>
                  <p className="mt-1 text-xs text-ink-soft">
                    Tải lên lúc: {formatUtcDateTimeVi(currentCv.uploadedAtUtc)}
                  </p>

                  <div className="mt-4 rounded-2xl border border-rule bg-white p-4 text-xs leading-relaxed text-ink-soft">
                    <p className="font-semibold text-navy">💡 Mẹo hiển thị tốt nhất</p>
                    <p className="mt-1">
                      Nhấn trực tiếp vào ảnh thu nhỏ bên trái hoặc nút <strong>Xem CV</strong> để kiểm tra bố cục toàn trang trên tab mới. Khi bạn thay CV mới, các đơn ứng tuyển đã gửi trước đó vẫn giữ nguyên bản CV tại thời điểm nộp.
                    </p>
                  </div>
                </div>

                <div className="mt-6 flex flex-wrap items-center gap-3 border-t border-rule pt-4">
                  <Button
                    type="button"
                    disabled={openingCvAccess !== null || cvBusy}
                    onClick={() => handleOpenCvAccess(false)}
                    className="!px-5 !py-2.5 !text-xs"
                  >
                    {openingCvAccess === "view" ? "Đang mở..." : "Xem CV"}
                  </Button>
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={openingCvAccess !== null || cvBusy}
                    onClick={() => handleOpenCvAccess(true)}
                    className="!px-4 !py-2.5 !text-xs"
                  >
                    {openingCvAccess === "download" ? "Đang tải..." : "Tải xuống"}
                  </Button>
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={cvBusy}
                    onClick={() => file.current?.click()}
                    className="!px-4 !py-2.5 !text-xs"
                  >
                    Đổi tệp khác
                  </Button>
                  <button
                    type="button"
                    disabled={cvBusy}
                    onClick={() =>
                      setDel({
                        kind: "cv",
                        id: currentCv.id,
                        label: currentCv.originalFileName || "CV hiện hành",
                      })
                    }
                    className="ml-auto text-sm font-semibold text-danger hover:underline"
                  >
                    Xóa
                  </button>
                </div>
              </div>
            </div>
          ) : (
            <div className="rounded-3xl border-2 border-dashed border-rule bg-snow/60 p-10 text-center">
              <div className="mx-auto grid size-14 place-items-center rounded-2xl bg-peach font-display text-xl font-extrabold text-[#b4531a]">
                PDF
              </div>
              <p className="mt-4 font-display text-lg font-bold text-navy">
                Bạn chưa tải lên CV ứng tuyển
              </p>
              <p className="mx-auto mt-1 max-w-md text-xs text-ink-soft">
                Tải lên 01 bản CV định dạng PDF (tối đa 5 MB) để ứng tuyển nhanh vào các ca làm chỉ với 1 chạm.
              </p>
              <Button
                type="button"
                onClick={() => file.current?.click()}
                disabled={cvBusy}
                className="mt-5 !px-6 !py-2.5 !text-xs"
              >
                Chọn tệp PDF từ máy
              </Button>
            </div>
          )}
        </Card>
      )}

      {/* TAB 4: XEM TRƯỚC HỒ SƠ NGHỀ NGHIỆP (04.06) */}
      {tab === "Xem trước" && (
        <div>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-rule bg-white px-4 py-3" aria-busy={loadingPreview}>
            <p className="text-sm text-ink-soft">
              Xem trước nội dung hồ sơ nghề nghiệp của bạn.
            </p>
            <Button type="button" variant="ghost" className="!px-3 !py-1.5 !text-xs" aria-label="Làm mới bản xem trước" onClick={() => void loadPublicPreview()} disabled={loadingPreview}>
              {loadingPreview ? "Đang tải..." : "Làm mới"}
            </Button>
          </div>

          {previewError && (
            <div
              role="alert"
              className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-2xl bg-danger/10 px-4 py-2.5 text-sm font-medium text-danger"
            >
              <span>{previewError}</span>
              <Button type="button" variant="ghost" className="!px-3 !py-1.5 !text-xs" onClick={() => void loadPublicPreview()} disabled={loadingPreview}>
                Thử lại
              </Button>
            </div>
          )}

          <Card className="mx-auto max-w-3xl">
            <div className="flex flex-wrap items-center gap-4 border-b border-rule pb-5">
              {previewAvatar ? (
                <img
                  src={previewAvatar}
                  alt={previewName}
                  className="size-20 rounded-3xl border border-rule object-cover shadow-xs"
                />
              ) : (
                <span className="grid size-20 place-items-center rounded-3xl bg-sun font-display text-2xl font-extrabold text-navy">
                  {initials(previewName)}
                </span>
              )}
              <div className="min-w-0 flex-1">
                <p className="font-display text-2xl font-bold text-navy">{previewName}</p>
                <p className="mt-0.5 text-sm text-ink-soft">
                  {[user.major, user.year ? `Năm ${user.year}` : "", user.school, address]
                    .filter(Boolean)
                    .join(" · ")}
                </p>
              </div>
            </div>

            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">
              Giới thiệu bản thân
            </h3>
            <p className="mt-2 whitespace-pre-line text-sm leading-relaxed text-ink">
              {previewIntro || "Chưa có phần giới thiệu."}
            </p>

            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">
              Kỹ năng ({previewSkills.length})
            </h3>
            {previewSkills.length > 0 ? (
              <ul className="mt-2.5 flex flex-wrap gap-2">
                {previewSkills.map((s) => (
                  <li
                    key={s.skillId}
                    className="inline-flex items-center gap-1.5 rounded-full bg-sky px-3.5 py-1.5 text-sm font-semibold text-brand"
                  >
                    <span>{s.name}</span>
                    {s.proficiencyLevel && (
                      <span className="rounded-full bg-white/90 px-2 py-0.5 text-[11px] font-bold text-navy">
                        {proficiencyLabels[s.proficiencyLevel]}
                      </span>
                    )}
                  </li>
                ))}
              </ul>
            ) : (
              <p className="mt-2 text-sm text-ink-soft">Chưa cập nhật kỹ năng.</p>
            )}

            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">
              Kinh nghiệm làm việc
            </h3>
            {!loadingPreview &&
              !previewError &&
              previewData &&
              (previewData.workExperiences.length ? (
                <ul className="mt-2.5 space-y-3">
                  {previewData.workExperiences.map((item) => (
                    <li key={item.id} className="min-w-0 rounded-2xl border border-rule bg-snow/70 p-4">
                      <WorkExperienceDetails item={item} context={{ kind: "owner" }} />
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="mt-2 text-sm text-ink-soft">Chưa cập nhật kinh nghiệm.</p>
              ))}

            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">
              Hình ảnh & Video giới thiệu ({previewPortfolio.length})
            </h3>
            {previewPortfolio.length > 0 ? (
              <ul className="mt-2.5 grid gap-3.5 sm:grid-cols-2">
                {previewPortfolio.map((item) => (
                  <li
                    key={item.id}
                    className="group overflow-hidden rounded-2xl border border-rule bg-snow/60"
                  >
                    {item.mediaType === "IMAGE" ? (
                      <button
                        type="button"
                        onClick={() => setLightboxItem(item)}
                        className="block h-36 w-full overflow-hidden bg-navy/5 text-left"
                      >
                        <img
                          src={item.mediaUrl}
                          alt={item.caption || "Ảnh minh chứng"}
                          className="h-full w-full object-cover transition duration-300 group-hover:scale-105"
                        />
                      </button>
                    ) : item.mediaType === "VIDEO" ? (
                      <video
                        src={item.mediaUrl}
                        controls
                        preload="metadata"
                        className="h-36 w-full bg-navy object-cover"
                      />
                    ) : null}
                    <div className="flex items-center gap-2.5 p-3 text-sm">
                      <span
                        className={`shrink-0 rounded-lg px-2 py-0.5 text-[10px] font-bold ${mediaTypeBadgeStyles[item.mediaType]}`}
                      >
                        {mediaTypeLabels[item.mediaType]}
                      </span>
                      <a
                        href={item.mediaUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="truncate font-semibold text-navy hover:text-brand hover:underline"
                      >
                        {item.caption || item.mediaUrl} ↗
                      </a>
                    </div>
                  </li>
                ))}
              </ul>
            ) : (
              <p className="mt-2 text-sm text-ink-soft">Chưa có hình ảnh hoặc video giới thiệu.</p>
            )}

            {/* CV Preview Strip inside Profile Preview */}
            {currentCv && (
              <>
                <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">
                  Hồ sơ CV đính kèm
                </h3>
                <div className="mt-2.5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-snow/80 p-4">
                  <div className="flex min-w-0 items-center gap-3">
                    <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-peach text-xs font-extrabold text-[#b4531a]">
                      PDF
                    </span>
                    <div className="min-w-0">
                      <p className="truncate text-sm font-bold text-navy">
                        {currentCv.originalFileName || "CV_Ung_Tuyen.pdf"}
                      </p>
                      <p className="text-xs text-ink-soft">
                        Cập nhật: {formatUtcDateTimeVi(currentCv.uploadedAtUtc)}
                      </p>
                    </div>
                  </div>
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={openingCvAccess !== null}
                    onClick={() => handleOpenCvAccess(false)}
                    className="!px-4 !py-2 !text-xs"
                  >
                    Mở CV ở tab mới ↗
                  </Button>
                </div>
              </>
            )}

          </Card>
        </div>
      )}

      {/* Portfolio Media Lightbox Modal */}
      {lightboxItem && (
        <Modal
          title={
            lightboxItem.caption ||
            (lightboxItem.mediaType === "VIDEO"
              ? "Video giới thiệu"
              : "Hình ảnh / Bằng cấp")
          }
          onClose={() => setLightboxItem(null)}
        >
          <div className="overflow-hidden rounded-2xl bg-black">
            {lightboxItem.mediaType === "VIDEO" ? (
              <video
                src={lightboxItem.mediaUrl}
                controls
                autoPlay
                className="max-h-[65vh] w-full object-contain"
              />
            ) : (
              <img
                src={lightboxItem.mediaUrl}
                alt={lightboxItem.caption || "Hình ảnh"}
                className="max-h-[65vh] w-full object-contain"
              />
            )}
          </div>
          <div className="mt-4 flex flex-wrap items-center justify-between gap-3">
            <span className="text-xs font-semibold text-ink-soft">
              {mediaTypeLabels[lightboxItem.mediaType]}
            </span>
            <div className="flex items-center gap-2">
              <a
                href={lightboxItem.mediaUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex items-center gap-1 rounded-full bg-brand px-4 py-2 text-xs font-semibold text-white hover:bg-brand-deep"
              >
                {lightboxItem.mediaType === "VIDEO" ? "Mở video ở tab mới ↗" : "Mở ảnh gốc ở tab mới ↗"}
              </a>
              <Button variant="ghost" onClick={() => setLightboxItem(null)} className="!px-4 !py-2 !text-xs">
                Đóng
              </Button>
            </div>
          </div>
        </Modal>
      )}

      {/* Confirmation Modal */}
      {del && (
        <Modal title="Xác nhận xóa" onClose={() => !deleting && setDel(null)}>
          <p className="text-ink-soft">
            Bạn có chắc muốn xóa <strong className="text-ink">{del.label}</strong>? Thao tác này không thể hoàn tác.
          </p>
          {del.kind === "cv" && (
            <p className="mt-2 text-xs text-ink-soft">
              Lưu ý: Các đơn ứng tuyển đã nộp trước đó vẫn giữ nguyên bản CV tại thời điểm nộp.
            </p>
          )}
          <div className="mt-6 flex justify-end gap-3">
            <Button
              variant="ghost"
              disabled={deleting}
              onClick={() => setDel(null)}
            >
              Hủy
            </Button>
            <Button
              disabled={deleting || (del.kind === "cv" && cvBusy) || (del.kind === "portfolio" && portfolioBusy)}
              onClick={confirmDel}
              className="!bg-danger !shadow-none hover:!bg-[#b42318]"
            >
              {deleting ? "Đang xóa..." : "Xóa"}
            </Button>
          </div>
        </Modal>
      )}
      </fieldset>
    </SeekerShell>
  )
}
