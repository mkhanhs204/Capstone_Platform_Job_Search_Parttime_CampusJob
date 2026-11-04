import { useCallback, useEffect, useRef, useState } from "react"
import { areaCls, Card, initials, Modal, SeekerShell, Toggle } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { actions, useStore } from "../../store"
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
  IMAGE: "Hình ảnh",
  VIDEO: "Video",
  LINK: "Liên kết",
}

const mediaTypeBadgeStyles: Record<PortfolioMediaType, string> = {
  IMAGE: "bg-sky text-brand",
  VIDEO: "bg-lilac text-[#5b34c9]",
  LINK: "bg-peach text-[#b4531a]",
}

type DeleteTarget =
  | { kind: "exp"; id: number; label: string }
  | { kind: "cv"; id: number; label: string }
  | { kind: "portfolio"; id: number; label: string }

export default function Me() {
  const { user, profile } = useStore()
  const userId = user?.id
  // Invalidate responses when this workspace is unmounted or its session changes.
  const requestScope = useRef(0)
  const workspaceRequest = useRef(0)
  const catalogRequest = useRef(0)
  const [tab, setTab] = useState<(typeof tabs)[number]>("Tổng quan")

  // Workspace loading & global feedback
  const [loadingWorkspace, setLoadingWorkspace] = useState(true)
  const [workspaceOwnerId, setWorkspaceOwnerId] = useState<string | null>(null)
  const [workspaceError, setWorkspaceError] = useState("")
  const [displayName, setDisplayName] = useState<string | null>(null)
  const [avatarUrl, setAvatarUrl] = useState<string | null>(null)
  const [address, setAddress] = useState<string | null>(null)
  const [publishedAtUtc, setPublishedAtUtc] = useState<string | null>(null)
  const [togglingVisibility, setTogglingVisibility] = useState(false)

  // 04.02 — Self-introduction states
  const [intro, setIntro] = useState("")
  const [savingIntro, setSavingIntro] = useState(false)
  const [savedIntro, setSavedIntro] = useState(false)
  const [introError, setIntroError] = useState("")

  // 04.03 — Portfolio media states
  const [portfolioItems, setPortfolioItems] = useState<PortfolioMediaDto[]>([])
  const [portfolioMode, setPortfolioMode] = useState<"file" | "link" | null>(null)
  const [portfolioFile, setPortfolioFile] = useState<File | null>(null)
  const [portfolioMediaType, setPortfolioMediaType] = useState<"IMAGE" | "VIDEO">("IMAGE")
  const [portfolioLinkUrl, setPortfolioLinkUrl] = useState("")
  const [portfolioCaption, setPortfolioCaption] = useState("")
  const [submittingPortfolio, setSubmittingPortfolio] = useState(false)
  const [reorderingPortfolio, setReorderingPortfolio] = useState(false)
  const [portfolioError, setPortfolioError] = useState("")
  const [portfolioSuccess, setPortfolioSuccess] = useState("")
  const portfolioFileInputRef = useRef<HTMLInputElement>(null)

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

  // 04.05 — Work experience local UI states (preserved from existing design)
  const [exp, setExp] = useState({ role: "", org: "", period: "", desc: "" })
  const [expErr, setExpErr] = useState("")

  // 04.08, 04.09, 04.10 — Current CV states
  const [currentCv, setCurrentCv] = useState<CurrentCvDto | null>(null)
  const [cvMutation, setCvMutation] = useState<"upload" | "delete" | null>(null)
  // Block a second mutation immediately, before React renders disabled controls.
  const cvMutationRef = useRef<"upload" | "delete" | null>(null)
  const uploadingCv = cvMutation === "upload"
  const cvBusy = cvMutation !== null
  const [openingCvAccess, setOpeningCvAccess] = useState<"view" | "download" | null>(null)
  const [cvErr, setCvErr] = useState("")
  const [cvSuccess, setCvSuccess] = useState("")
  const file = useRef<HTMLInputElement>(null)

  // 04.06 — Public Profile Preview states
  const [previewData, setPreviewData] = useState<PublicProfilePreviewDto | null>(null)
  const [loadingPreview, setLoadingPreview] = useState(false)
  const [previewError, setPreviewError] = useState("")

  // Delete confirmation modal target
  const [del, setDel] = useState<DeleteTarget | null>(null)
  const [deleting, setDeleting] = useState(false)

  const isCurrentRequest = useCallback(
    (scope: number) => requestScope.current === scope && actions.isCurrentUser(userId),
    [userId],
  )

  const syncStoreWithWorkspace = useCallback(
    (
      nextIntro: string,
      nextPublished: boolean,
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
        published: nextPublished,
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
      const nextPublished = workspace.profileVisibility === "PUBLIC"
      const sortedMedia = [...workspace.portfolioMedia].sort(
        (a, b) => a.displayOrder - b.displayOrder,
      )

      setDisplayName(workspace.displayName)
      setAvatarUrl(workspace.avatarUrl)
      setAddress(workspace.address)
      setPublishedAtUtc(workspace.publishedAtUtc)
      setIntro(nextIntro)
      setSelectedSkills(workspace.skills)
      setPortfolioItems(sortedMedia)
      setCurrentCv(workspace.currentCv)
      syncStoreWithWorkspace(nextIntro, nextPublished, workspace.skills, workspace.currentCv)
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

    setLoadingPreview(true)
    setPreviewError("")
    try {
      const preview = await jobSeekersApi.getMyPublicProfilePreview()
      if (!isCurrentRequest(scope)) return
      setPreviewData({
        ...preview,
        portfolioMedia: [...preview.portfolioMedia].sort(
          (a, b) => a.displayOrder - b.displayOrder,
        ),
      })
    } catch (err) {
      if (isCurrentRequest(scope)) setPreviewError(getErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) setLoadingPreview(false)
    }
  }, [isCurrentRequest])

  useEffect(() => {
    requestScope.current++
    void loadWorkspace()
    void loadSkillOptions()
    return () => { requestScope.current++ }
  }, [loadWorkspace, loadSkillOptions])

  useEffect(() => {
    if (tab === "Xem trước" && workspaceOwnerId === userId) {
      loadPublicPreview()
    }
  }, [tab, workspaceOwnerId, userId, loadPublicPreview])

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
    ["Sản phẩm Portfolio hoặc kinh nghiệm", portfolioItems.length >= 1 || profile.exps.length >= 1],
    ["Tải lên CV PDF", hasCv],
    ["Thông tin liên hệ", Boolean(user.phone) && Boolean(user.school || address)],
  ] as const
  const pct = checks.filter((c) => c[1]).length * 20

  // 04.07 — Publish / Hide Profile
  const handleToggleVisibility = async (nextPublished: boolean) => {
    if (togglingVisibility || !canEditProfile()) return
    const scope = requestScope.current
    const previousPublished = profile.published
    const previousPublishedAt = publishedAtUtc

    setWorkspaceError("")
    actions.profile({ published: nextPublished }, userId)

    setTogglingVisibility(true)
    try {
      const res = await jobSeekersApi.updateMyProfileVisibility({
        profileVisibility: nextPublished ? "PUBLIC" : "HIDDEN",
      })
      if (!isCurrentRequest(scope)) return
      const isPublic = res.profileVisibility === "PUBLIC"
      actions.profile({ published: isPublic }, userId)
      setPublishedAtUtc(res.publishedAtUtc)
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      actions.profile({ published: previousPublished }, userId)
      setPublishedAtUtc(previousPublishedAt)
      setWorkspaceError(getErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) setTogglingVisibility(false)
    }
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
    if (!isImage && !isVideo) {
      setPortfolioError("Chỉ hỗ trợ tệp hình ảnh (image/*) hoặc video (video/*).")
      return
    }

    setPortfolioFile(selected)
    setPortfolioMediaType(isVideo ? "VIDEO" : "IMAGE")
  }

  const handleUploadPortfolioFile = async (e: React.FormEvent) => {
    e.preventDefault()
    if (submittingPortfolio || !canEditProfile()) return
    const scope = requestScope.current
    setPortfolioError("")
    setPortfolioSuccess("")

    if (!portfolioFile) {
      setPortfolioError("Vui lòng chọn tệp hình ảnh hoặc video cần tải lên.")
      return
    }
    if (portfolioCaption.trim().length > MAX_CAPTION_LENGTH) {
      setPortfolioError(`Chú thích không được vượt quá ${MAX_CAPTION_LENGTH} ký tự.`)
      return
    }

    setSubmittingPortfolio(true)
    try {
      const created = await jobSeekersApi.uploadPortfolioMediaFile({
        file: portfolioFile,
        mediaType: portfolioMediaType,
        caption: portfolioCaption.trim() || null,
      })
      if (!isCurrentRequest(scope)) return
      const nextItems = [...portfolioItems, created].sort(
        (a, b) => a.displayOrder - b.displayOrder,
      )
      setPortfolioItems(nextItems)
      setPortfolioFile(null)
      setPortfolioCaption("")
      setPortfolioMode(null)
      setPortfolioSuccess("Đã tải sản phẩm lên Portfolio thành công.")
      setTimeout(() => setPortfolioSuccess(""), 2200)
    } catch (err) {
      if (isCurrentRequest(scope)) setPortfolioError(getErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) setSubmittingPortfolio(false)
    }
  }

  const handleAddPortfolioLink = async (e: React.FormEvent) => {
    e.preventDefault()
    if (submittingPortfolio || !canEditProfile()) return
    const scope = requestScope.current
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
    if (portfolioCaption.trim().length > MAX_CAPTION_LENGTH) {
      setPortfolioError(`Chú thích không được vượt quá ${MAX_CAPTION_LENGTH} ký tự.`)
      return
    }

    setSubmittingPortfolio(true)
    try {
      const created = await jobSeekersApi.addPortfolioLink({
        url: trimmedUrl,
        caption: portfolioCaption.trim() || null,
      })
      if (!isCurrentRequest(scope)) return
      const nextItems = [...portfolioItems, created].sort(
        (a, b) => a.displayOrder - b.displayOrder,
      )
      setPortfolioItems(nextItems)
      setPortfolioLinkUrl("")
      setPortfolioCaption("")
      setPortfolioMode(null)
      setPortfolioSuccess("Đã thêm liên kết vào Portfolio.")
      setTimeout(() => setPortfolioSuccess(""), 2200)
    } catch (err) {
      if (isCurrentRequest(scope)) setPortfolioError(getErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) setSubmittingPortfolio(false)
    }
  }

  const handleMovePortfolioItem = async (index: number, direction: -1 | 1) => {
    if (!canEditProfile()) return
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
    } finally {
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

  // 04.05 — Work Experience local handler
  const addExp = (e: React.FormEvent) => {
    e.preventDefault()
    if (!canEditProfile()) return
    if (!exp.role.trim() || !exp.org.trim()) {
      return setExpErr("Vui lòng nhập vị trí và đơn vị.")
    }
    setExpErr("")
    actions.profile({ exps: [{ id: Date.now(), ...exp }, ...profile.exps] }, userId)
    setExp({ role: "", org: "", period: "", desc: "" })
  }

  // 04.08, 04.09 — Upload / Replace & Access Current CV
  const refreshCurrentCv = async (scope: number) => {
    const workspace = await jobSeekersApi.getMyProfile()
    if (!isCurrentRequest(scope)) return
    if (workspace.jobSeekerId !== userId) throw new Error("Không thể xác nhận CV thuộc tài khoản hiện tại.")
    const cv = workspace.currentCv
    setCurrentCv(cv)
    actions.profile({
      cvs: cv ? [{ id: cv.id, name: cv.originalFileName || "CV_Hien_Tai.pdf", size: "PDF", at: formatUtcDateTimeVi(cv.uploadedAtUtc) }] : [],
      defaultCv: cv?.id ?? null,
    }, userId)
  }

  const uploadCv = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0]
    e.target.value = ""
    if (!f || cvMutationRef.current || !canEditProfile()) return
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

    cvMutationRef.current = "upload"
    setCvMutation("upload")
    try {
      await jobSeekersApi.uploadMyCv(f)
      if (!isCurrentRequest(scope)) return
      await refreshCurrentCv(scope)
      if (!isCurrentRequest(scope)) return
      setCvSuccess("Đã tải lên và cập nhật CV hiện hành thành công.")
      setTimeout(() => setCvSuccess(""), 2500)
    } catch (err) {
      if (isCurrentRequest(scope)) setCvErr(getErrorMessage(err))
    } finally {
      cvMutationRef.current = null
      if (isCurrentRequest(scope)) setCvMutation(null)
    }
  }

  const handleOpenCvAccess = async (download: boolean) => {
    if (cvMutationRef.current || !canEditProfile()) return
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

  // Confirm delete modal handler (04.03 Portfolio, 04.05 Exp, 04.10 Delete CV)
  const confirmDel = async () => {
    if (!del || deleting || !canEditProfile()) return
    const scope = requestScope.current

    if (del.kind === "exp") {
      actions.profile({ exps: profile.exps.filter((x) => x.id !== del.id) }, userId)
      setDel(null)
      return
    }

    if (del.kind === "portfolio") {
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
      } finally {
        if (isCurrentRequest(scope)) setDeleting(false)
      }
      return
    }

    if (del.kind === "cv") {
      if (cvMutationRef.current) return
      cvMutationRef.current = "delete"
      setCvMutation("delete")
      setDeleting(true)
      setCvErr("")
      try {
        await jobSeekersApi.deleteMyCv()
        if (!isCurrentRequest(scope)) return
        await refreshCurrentCv(scope)
        if (!isCurrentRequest(scope)) return
        setCvSuccess("Đã xóa CV hiện hành khỏi hồ sơ.")
        setTimeout(() => setCvSuccess(""), 2200)
        setDel(null)
      } catch (err) {
        if (!isCurrentRequest(scope)) return
        setCvErr(getErrorMessage(err))
        setDel(null)
      } finally {
        cvMutationRef.current = null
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
        <div className="h-20 bg-gradient-to-r from-brand via-[#2a63ff] to-aqua" />
        <div className="flex flex-wrap items-end gap-5 px-6 pb-6">
          {effectiveAvatar ? (
            <img
              src={effectiveAvatar}
              alt={effectiveName}
              className="-mt-9 size-20 rounded-3xl border-4 border-white bg-white object-cover shadow-md"
            />
          ) : (
            <span className="-mt-9 grid size-20 place-items-center rounded-3xl border-4 border-white bg-sun font-display text-2xl font-extrabold text-navy">
              {initials(effectiveName)}
            </span>
          )}
          <div className="min-w-0 flex-1 pt-3">
            <div className="flex flex-wrap items-center gap-2">
              <p className="font-display text-xl font-bold text-navy">{effectiveName}</p>
              {loadingWorkspace && (
                <span className="text-xs font-medium text-ink-soft">Đang đồng bộ...</span>
              )}
            </div>
            <p className="text-sm text-ink-soft">
              {[
                user.major,
                user.year ? `Năm ${user.year}` : "",
                user.school,
                address,
              ]
                .filter(Boolean)
                .join(" · ")}
            </p>
            {publishedAtUtc && profile.published && (
              <p className="mt-0.5 text-xs text-ink-soft">
                Công khai lần cuối: {formatUtcDateTimeVi(publishedAtUtc)}
              </p>
            )}
          </div>
          <div className="flex items-center gap-3 rounded-2xl bg-snow px-4 py-3">
            <Toggle
              on={profile.published}
              onChange={handleToggleVisibility}
              label="Công khai hồ sơ"
            />
            <div>
              <p className="text-sm font-semibold">
                {profile.published ? "Đang công khai" : "Đang ẩn"}
              </p>
              <p className="text-xs text-ink-soft">
                {profile.published
                  ? "Nhà tuyển dụng có thể tìm thấy bạn"
                  : "Chỉ bạn nhìn thấy hồ sơ"}
              </p>
            </div>
          </div>
        </div>
      </Card>

      {/* Navigation Tabs */}
      <div role="tablist" className="mb-6 flex gap-2 overflow-x-auto">
        {tabs.map((t) => (
          <button
            key={t}
            role="tab"
            aria-selected={tab === t}
            onClick={() => setTab(t)}
            className={`shrink-0 whitespace-nowrap rounded-full px-5 py-2 text-sm font-semibold transition-colors ${
              tab === t
                ? "bg-navy text-white"
                : "bg-white text-ink-soft hover:text-brand"
            }`}
          >
            {t}
          </button>
        ))}
      </div>

      {/* TAB 1: TỔNG QUAN (04.01, 04.02, 04.03) */}
      {tab === "Tổng quan" && (
        <div className="grid min-w-0 grid-cols-[minmax(0,1fr)] gap-6 xl:grid-cols-[minmax(0,1fr)_300px]">
          <div className="min-w-0 space-y-6">
            {/* 04.02 — Manage Self-Introduction */}
            <Card title="Giới thiệu bản thân">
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
                rows={6}
                className={areaCls}
                aria-label="Giới thiệu bản thân"
                placeholder="Hãy giới thiệu ngắn gọn về bản thân, thế mạnh, lịch trình phù hợp và mục tiêu công việc của bạn."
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
                <div className="flex items-center gap-3">
                  {savedIntro && (
                    <span role="status" className="font-semibold text-[#12793a]">
                      Đã lưu giới thiệu
                    </span>
                  )}
                  <Button
                    onClick={saveIntro}
                    disabled={intro.length > MAX_INTRO_LENGTH || savingIntro}
                    className="!px-5 !py-2"
                  >
                    {savingIntro ? "Đang lưu..." : "Lưu giới thiệu"}
                  </Button>
                </div>
              </div>
            </Card>

            {/* 04.03 — Manage Portfolio Media */}
            <Card
              title="Sản phẩm & Bằng chứng năng lực (Portfolio)"
              aside={
                <div className="flex flex-wrap items-center gap-2">
                  <span className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">
                    {portfolioItems.length} mục
                  </span>
                  <Button
                    type="button"
                    variant="ghost"
                    className="!px-3.5 !py-1.5 !text-xs"
                    onClick={() => {
                      setPortfolioError("")
                      setPortfolioMode(portfolioMode === "file" ? null : "file")
                    }}
                  >
                    + Tải Ảnh/Video
                  </Button>
                  <Button
                    type="button"
                    variant="ghost"
                    className="!px-3.5 !py-1.5 !text-xs"
                    onClick={() => {
                      setPortfolioError("")
                      setPortfolioMode(portfolioMode === "link" ? null : "link")
                    }}
                  >
                    + Thêm Liên kết
                  </Button>
                </div>
              }
            >
              {portfolioError && (
                <p
                  role="alert"
                  className="mb-4 rounded-xl bg-danger/10 px-3.5 py-2.5 text-xs font-medium text-danger"
                >
                  {portfolioError}
                </p>
              )}
              {portfolioSuccess && (
                <p
                  role="status"
                  className="mb-4 rounded-xl bg-mint px-3.5 py-2.5 text-xs font-semibold text-[#12793a]"
                >
                  {portfolioSuccess}
                </p>
              )}

              {/* Form Upload File (Image / Video) */}
              {portfolioMode === "file" && (
                <form
                  onSubmit={handleUploadPortfolioFile}
                  className="mb-5 space-y-3 rounded-2xl border border-rule bg-snow p-4"
                >
                  <div className="flex items-center justify-between">
                    <p className="text-sm font-bold text-navy">
                      Tải tệp Hình ảnh hoặc Video lên Portfolio
                    </p>
                    <button
                      type="button"
                      onClick={() => setPortfolioMode(null)}
                      className="text-xs font-semibold text-ink-soft hover:text-brand"
                    >
                      Đóng
                    </button>
                  </div>
                  <input
                    ref={portfolioFileInputRef}
                    type="file"
                    accept="image/*,video/*"
                    onChange={onSelectPortfolioFile}
                    className="hidden"
                  />
                  <div className="flex flex-wrap items-center gap-3">
                    <Button
                      type="button"
                      variant="ghost"
                      className="!px-4 !py-2 !text-xs"
                      onClick={() => portfolioFileInputRef.current?.click()}
                    >
                      {portfolioFile ? "Chọn tệp khác" : "Chọn tệp từ thiết bị"}
                    </Button>
                    {portfolioFile ? (
                      <span className="text-xs font-medium text-ink">
                        {portfolioFile.name} ({mediaTypeLabels[portfolioMediaType]})
                      </span>
                    ) : (
                      <span className="text-xs text-ink-soft">
                        Hỗ trợ ảnh (JPG, PNG, WEBP) hoặc video (MP4)
                      </span>
                    )}
                  </div>
                  <Field
                    label="Chú thích / Mô tả ngắn (tối đa 500 ký tự)"
                    placeholder="Ví dụ: Chứng chỉ TOEIC 750+ hoặc ảnh sự kiện CLB"
                    maxLength={MAX_CAPTION_LENGTH}
                    value={portfolioCaption}
                    onChange={(e) => setPortfolioCaption(e.target.value)}
                  />
                  <div className="flex justify-end gap-2">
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
                      disabled={submittingPortfolio || !portfolioFile}
                      className="!px-5 !py-2 !text-xs"
                    >
                      {submittingPortfolio ? "Đang tải lên..." : "Tải lên"}
                    </Button>
                  </div>
                </form>
              )}

              {/* Form Add Portfolio Link */}
              {portfolioMode === "link" && (
                <form
                  onSubmit={handleAddPortfolioLink}
                  className="mb-5 space-y-3 rounded-2xl border border-rule bg-snow p-4"
                >
                  <div className="flex items-center justify-between">
                    <p className="text-sm font-bold text-navy">
                      Thêm liên kết dự án ngoài (GitHub, Behance, Google Drive...)
                    </p>
                    <button
                      type="button"
                      onClick={() => setPortfolioMode(null)}
                      className="text-xs font-semibold text-ink-soft hover:text-brand"
                    >
                      Đóng
                    </button>
                  </div>
                  <Field
                    label="Đường dẫn liên kết (URL) *"
                    placeholder="https://github.com/..."
                    value={portfolioLinkUrl}
                    onChange={(e) => setPortfolioLinkUrl(e.target.value)}
                    required
                  />
                  <Field
                    label="Chú thích / Mô tả ngắn (tối đa 500 ký tự)"
                    placeholder="Ví dụ: Dự án thiết kế poster cho sự kiện trường"
                    maxLength={MAX_CAPTION_LENGTH}
                    value={portfolioCaption}
                    onChange={(e) => setPortfolioCaption(e.target.value)}
                  />
                  <div className="flex justify-end gap-2">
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
                      disabled={submittingPortfolio}
                      className="!px-5 !py-2 !text-xs"
                    >
                      {submittingPortfolio ? "Đang lưu..." : "Lưu liên kết"}
                    </Button>
                  </div>
                </form>
              )}

              {/* Portfolio Items List */}
              {portfolioItems.length > 0 ? (
                <ul className="space-y-3">
                  {portfolioItems.map((item, idx) => (
                    <li
                      key={item.id}
                      className="flex flex-wrap items-center justify-between gap-4 rounded-2xl bg-snow p-4"
                    >
                      <div className="flex min-w-0 flex-1 items-center gap-3.5">
                        {item.mediaType === "IMAGE" ? (
                          <img
                            src={item.mediaUrl}
                            alt={item.caption || "Ảnh Portfolio"}
                            className="size-14 shrink-0 rounded-xl border border-rule bg-white object-cover"
                          />
                        ) : (
                          <span
                            className={`grid size-14 shrink-0 place-items-center rounded-xl text-xs font-bold ${mediaTypeBadgeStyles[item.mediaType]}`}
                          >
                            {item.mediaType}
                          </span>
                        )}
                        <div className="min-w-0 flex-1">
                          <div className="flex flex-wrap items-center gap-2">
                            <span
                              className={`rounded-full px-2.5 py-0.5 text-[11px] font-bold ${mediaTypeBadgeStyles[item.mediaType]}`}
                            >
                              {mediaTypeLabels[item.mediaType]}
                            </span>
                            <span className="text-xs text-ink-soft">
                              Thứ tự #{idx + 1}
                            </span>
                          </div>
                          <p className="mt-1 truncate text-sm font-semibold text-ink">
                            {item.caption || item.mediaUrl}
                          </p>
                          <a
                            href={item.mediaUrl}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="mt-0.5 block truncate text-xs font-medium text-brand hover:underline"
                          >
                            {item.mediaUrl}
                          </a>
                        </div>
                      </div>

                      <div className="flex items-center gap-1.5">
                        <button
                          type="button"
                          disabled={idx === 0 || reorderingPortfolio}
                          onClick={() => handleMovePortfolioItem(idx, -1)}
                          aria-label="Đưa lên trên"
                          title="Đưa lên trên"
                          className="grid size-8 place-items-center rounded-xl border border-rule bg-white text-xs font-bold text-ink-soft hover:border-brand hover:text-brand disabled:opacity-40"
                        >
                          ↑
                        </button>
                        <button
                          type="button"
                          disabled={
                            idx === portfolioItems.length - 1 || reorderingPortfolio
                          }
                          onClick={() => handleMovePortfolioItem(idx, 1)}
                          aria-label="Đưa xuống dưới"
                          title="Đưa xuống dưới"
                          className="grid size-8 place-items-center rounded-xl border border-rule bg-white text-xs font-bold text-ink-soft hover:border-brand hover:text-brand disabled:opacity-40"
                        >
                          ↓
                        </button>
                        <button
                          type="button"
                          onClick={() =>
                            setDel({
                              kind: "portfolio",
                              id: item.id,
                              label: item.caption || item.mediaUrl,
                            })
                          }
                          className="ml-2 text-sm font-semibold text-danger hover:underline"
                        >
                          Xóa
                        </button>
                      </div>
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="text-sm text-ink-soft">
                  Chưa có sản phẩm Portfolio nào. Bạn có thể tải ảnh chứng chỉ, video giới thiệu hoặc gắn liên kết dự án thực tế.
                </p>
              )}
            </Card>
          </div>

          {/* Profile Completeness Card */}
          <Card title="Độ hoàn thiện">
            <p className="font-display text-4xl font-extrabold text-brand">{pct}%</p>
            <div className="mt-3 h-2.5 overflow-hidden rounded-full bg-mist">
              <div
                className="h-full rounded-full bg-gradient-to-r from-brand to-aqua transition-all"
                style={{ width: `${pct}%` }}
              />
            </div>
            <ul className="mt-4 space-y-2 text-sm">
              {checks.map(([l, ok]) => (
                <li
                  key={l}
                  className={`flex items-center gap-2 ${ok ? "text-ink" : "text-ink-soft"}`}
                >
                  <span
                    className={`grid size-5 place-items-center rounded-full text-[11px] font-bold ${
                      ok ? "bg-mint text-[#12793a]" : "border border-rule"
                    }`}
                  >
                    {ok ? "✓" : ""}
                  </span>
                  {l}
                </li>
              ))}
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
                <span role="status" className="text-xs font-semibold text-[#12793a]">
                  Đã lưu kỹ năng
                </span>
              ) : undefined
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
              <ul className="space-y-2.5">
                {selectedSkills.map((s) => (
                  <li
                    key={s.skillId}
                    className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-snow px-4 py-3"
                  >
                    <div className="flex flex-wrap items-center gap-2.5">
                      <span className="font-semibold text-navy">{s.name}</span>
                      {s.proficiencyLevel && (
                        <span
                          className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${proficiencyBadgeStyles[s.proficiencyLevel]}`}
                        >
                          {proficiencyLabels[s.proficiencyLevel]}
                        </span>
                      )}
                    </div>
                    <div className="flex items-center gap-2">
                      <select
                        aria-label={`Mức độ thành thạo của ${s.name}`}
                        value={s.proficiencyLevel ?? ""}
                        disabled={savingSkills}
                        onChange={(e) =>
                          handleUpdateSkillProficiency(
                            s.skillId,
                            e.target.value === ""
                              ? null
                              : (e.target.value as ProficiencyLevel),
                          )
                        }
                        className="rounded-xl border border-rule bg-white px-3 py-1.5 text-xs font-medium text-ink focus:border-brand focus:outline-none"
                      >
                        <option value="">Chưa chọn mức độ</option>
                        <option value="BEGINNER">Cơ bản (Beginner)</option>
                        <option value="INTERMEDIATE">Trung bình (Intermediate)</option>
                        <option value="ADVANCED">Thành thạo (Advanced)</option>
                      </select>
                      <button
                        type="button"
                        disabled={savingSkills}
                        aria-label={`Xóa kỹ năng ${s.name}`}
                        onClick={() => handleRemoveSkill(s.skillId)}
                        className="rounded-xl px-2.5 py-1 text-xs font-semibold text-danger hover:bg-danger/10"
                      >
                        Xóa
                      </button>
                    </div>
                  </li>
                ))}
              </ul>
            ) : (
              <p className="text-sm text-ink-soft">
                Chưa có kỹ năng nào được gắn vào hồ sơ. Hãy chọn kỹ năng và mức độ thành thạo bên dưới.
              </p>
            )}

            <form
              onSubmit={handleAddSkillFromCatalog}
              className="mt-5 grid min-w-0 gap-3 border-t border-rule pt-5 sm:grid-cols-[minmax(0,1fr)_200px_auto]"
            >
              <select
                aria-label="Chọn kỹ năng từ danh mục"
                value={selectedSkillId}
                disabled={loadingSkillOptions || Boolean(skillOptionsError) || savingSkills}
                onChange={(e) => setSelectedSkillId(e.target.value)}
                className={areaCls}
              >
                <option value="">
                  {loadingSkillOptions ? "Đang tải danh mục..." : "-- Chọn kỹ năng từ danh mục hệ thống --"}
                </option>
                {availableSkillChoices.map((opt) => (
                  <option key={opt.skillId} value={opt.skillId}>
                    {opt.name}
                    {opt.description ? ` — ${opt.description}` : ""}
                  </option>
                ))}
              </select>

              <select
                aria-label="Mức độ thành thạo"
                value={selectedProficiency}
                onChange={(e) =>
                  setSelectedProficiency(e.target.value as "" | ProficiencyLevel)
                }
                className={areaCls}
              >
                <option value="BEGINNER">Cơ bản</option>
                <option value="INTERMEDIATE">Trung bình</option>
                <option value="ADVANCED">Thành thạo</option>
                <option value="">Không chỉ định</option>
              </select>

              <Button
                type="submit"
                disabled={savingSkills || loadingSkillOptions || Boolean(skillOptionsError) || !selectedSkillId}
                className="shrink-0"
              >
                {savingSkills ? "Đang lưu..." : "Thêm kỹ năng"}
              </Button>
            </form>
          </Card>

          {/* Work Experience Card */}
          <Card title="Kinh nghiệm làm việc">
            <ul className="space-y-3">
              {profile.exps.map((x) => (
                <li
                  key={x.id}
                  className="flex items-start justify-between gap-4 rounded-2xl bg-snow p-4"
                >
                  <div>
                    <p className="font-semibold">
                      {x.role} <span className="font-normal text-ink-soft">· {x.org}</span>
                    </p>
                    {x.period && <p className="text-xs text-ink-soft">{x.period}</p>}
                    {x.desc && <p className="mt-1.5 text-sm text-ink-soft">{x.desc}</p>}
                  </div>
                  <button
                    onClick={() => setDel({ kind: "exp", id: x.id, label: x.role })}
                    className="shrink-0 text-sm font-semibold text-danger hover:underline"
                  >
                    Xóa
                  </button>
                </li>
              ))}
              {!profile.exps.length && (
                <li className="text-sm text-ink-soft">
                  Chưa có kinh nghiệm. Hoạt động câu lạc bộ, tình nguyện cũng được tính.
                </li>
              )}
            </ul>
            <form
              onSubmit={addExp}
              className="mt-5 grid gap-3 border-t border-rule pt-5 sm:grid-cols-2"
            >
              <Field
                label="Vị trí *"
                value={exp.role}
                onChange={(e) => setExp({ ...exp, role: e.target.value })}
              />
              <Field
                label="Đơn vị *"
                value={exp.org}
                onChange={(e) => setExp({ ...exp, org: e.target.value })}
              />
              <Field
                label="Thời gian"
                placeholder="09/2025 – 12/2025"
                value={exp.period}
                onChange={(e) => setExp({ ...exp, period: e.target.value })}
              />
              <Field
                label="Mô tả ngắn"
                value={exp.desc}
                onChange={(e) => setExp({ ...exp, desc: e.target.value })}
              />
              {expErr && <p className="text-xs text-danger sm:col-span-2">{expErr}</p>}
              <div className="sm:col-span-2">
                <Button type="submit" variant="ghost">
                  Thêm kinh nghiệm
                </Button>
              </div>
            </form>
          </Card>
        </div>
      )}

      {/* TAB 3: QUẢN LÝ CV HIỆN HÀNH (04.08, 04.09, 04.10) */}
      {tab === "CV" && (
        <Card
          title="Quản lý CV hiện hành"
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

          <p className="mb-4 text-xs leading-relaxed text-ink-soft">
            Mỗi hồ sơ lưu <strong>01 bản CV PDF hiện hành</strong> (tối đa 5 MB) được bảo vệ trên đám mây. Khi bạn thay thế hoặc xóa CV tại đây, bản chụp CV (Snapshot) của các đơn ứng tuyển đã nộp trước đó vẫn được giữ nguyên.
          </p>

          {cvErr && (
            <p
              role="alert"
              className="mb-4 rounded-2xl bg-danger/10 px-4 py-2.5 text-sm font-medium text-danger"
            >
              {cvErr}
            </p>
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
            <div className="flex flex-wrap items-center gap-4 rounded-2xl bg-snow p-5">
              <span className="grid size-12 place-items-center rounded-xl bg-peach text-xs font-extrabold text-[#b4531a]">
                PDF
              </span>
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <p className="truncate font-semibold text-navy">
                    {currentCv.originalFileName || "CV_Hien_Hanh.pdf"}
                  </p>
                  <span className="rounded-full bg-mint px-3 py-0.5 text-xs font-semibold text-[#12793a]">
                    CV hiện hành
                  </span>
                </div>
                <p className="mt-1 text-xs text-ink-soft">
                  Cập nhật lúc: {formatUtcDateTimeVi(currentCv.uploadedAtUtc)}
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-3">
                <Button
                  type="button"
                  variant="ghost"
                  disabled={openingCvAccess !== null || cvBusy}
                  onClick={() => handleOpenCvAccess(false)}
                  className="!px-4 !py-2 !text-xs"
                >
                  {openingCvAccess === "view" ? "Đang mở..." : "Xem CV"}
                </Button>
                <Button
                  type="button"
                  variant="ghost"
                  disabled={openingCvAccess !== null || cvBusy}
                  onClick={() => handleOpenCvAccess(true)}
                  className="!px-4 !py-2 !text-xs"
                >
                  {openingCvAccess === "download" ? "Đang tải..." : "Tải xuống"}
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
                  className="text-sm font-semibold text-danger hover:underline"
                >
                  Xóa
                </button>
              </div>
            </div>
          ) : (
            <div className="rounded-2xl border-2 border-dashed border-rule bg-snow/60 p-8 text-center">
              <p className="font-display text-base font-bold text-navy">
                Bạn chưa tải lên CV hiện hành
              </p>
              <p className="mt-1 text-xs text-ink-soft">
                Chỉ chấp nhận định dạng tệp PDF (.pdf), dung lượng tối đa 5 MB.
              </p>
              <Button
                type="button"
                variant="ghost"
                onClick={() => file.current?.click()}
                disabled={cvBusy}
                className="mt-4 !px-5 !py-2 !text-xs"
              >
                Chọn tệp PDF từ máy
              </Button>
            </div>
          )}
        </Card>
      )}

      {/* TAB 4: XEM TRƯỚC HỒ SƠ CÔNG KHAI (04.06 & 04.07) */}
      {tab === "Xem trước" && (
        <div>
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <p className="text-sm text-ink-soft">
              Đây là dữ liệu hồ sơ công khai mà Nhà tuyển dụng nhìn thấy khi bạn ứng tuyển
              {profile.published ? " hoặc khi họ tìm kiếm ứng viên" : ""}.
            </p>
            <Button
              type="button"
              variant="ghost"
              className="!px-4 !py-1.5 !text-xs"
              disabled={loadingPreview}
              onClick={loadPublicPreview}
            >
              {loadingPreview ? "Đang tải..." : "Làm mới bản xem trước"}
            </Button>
          </div>

          {previewError && (
            <p
              role="alert"
              className="mb-4 rounded-2xl bg-danger/10 px-4 py-2.5 text-sm font-medium text-danger"
            >
              {previewError}
            </p>
          )}

          <Card className="mx-auto max-w-2xl">
            <div className="flex flex-wrap items-center gap-4">
              {previewAvatar ? (
                <img
                  src={previewAvatar}
                  alt={previewName}
                  className="size-16 rounded-2xl border border-rule object-cover"
                />
              ) : (
                <span className="grid size-16 place-items-center rounded-2xl bg-sun font-display text-xl font-extrabold text-navy">
                  {initials(previewName)}
                </span>
              )}
              <div>
                <p className="font-display text-xl font-bold text-navy">{previewName}</p>
                <p className="text-sm text-ink-soft">
                  {[user.major, user.year ? `Năm ${user.year}` : "", user.school]
                    .filter(Boolean)
                    .join(" · ")}
                </p>
              </div>
              <span
                className={`ml-auto rounded-full px-3 py-1 text-xs font-semibold ${
                  profile.published ? "bg-mint text-[#12793a]" : "bg-mist text-ink-soft"
                }`}
              >
                {profile.published ? "Công khai" : "Đang ẩn"}
              </span>
            </div>

            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">
              Giới thiệu bản thân
            </h3>
            <p className="mt-2 whitespace-pre-line text-sm leading-relaxed">
              {previewIntro || "Chưa có phần giới thiệu."}
            </p>

            <h3 className="mt-6 text-xs font-bold uppercase tracking-[0.16em] text-ink-soft">
              Kỹ năng
            </h3>
            {previewSkills.length > 0 ? (
              <ul className="mt-2 flex flex-wrap gap-2">
                {previewSkills.map((s) => (
                  <li
                    key={s.skillId}
                    className="inline-flex items-center gap-1.5 rounded-full bg-sky px-3.5 py-1 text-sm font-medium text-brand"
                  >
                    <span>{s.name}</span>
                    {s.proficiencyLevel && (
                      <span className="rounded-full bg-white/80 px-2 py-0.5 text-[11px] font-semibold text-navy">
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
              Sản phẩm Portfolio ({previewPortfolio.length})
            </h3>
            {previewPortfolio.length > 0 ? (
              <ul className="mt-2 grid gap-3 sm:grid-cols-2">
                {previewPortfolio.map((item) => (
                  <li
                    key={item.id}
                    className="flex items-center gap-3 rounded-2xl bg-snow p-3 text-sm"
                  >
                    <span
                      className={`shrink-0 rounded-lg px-2 py-1 text-[10px] font-bold ${mediaTypeBadgeStyles[item.mediaType]}`}
                    >
                      {mediaTypeLabels[item.mediaType]}
                    </span>
                    <a
                      href={item.mediaUrl}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="truncate font-medium text-brand hover:underline"
                    >
                      {item.caption || item.mediaUrl}
                    </a>
                  </li>
                ))}
              </ul>
            ) : (
              <p className="mt-2 text-sm text-ink-soft">Chưa có sản phẩm Portfolio.</p>
            )}

            <div className="mt-6 flex flex-wrap items-center gap-3 border-t border-rule pt-5">
              <Button
                disabled={togglingVisibility}
                onClick={() => handleToggleVisibility(!profile.published)}
                variant={profile.published ? "ghost" : "primary"}
              >
                {togglingVisibility
                  ? "Đang cập nhật..."
                  : profile.published
                  ? "Ẩn hồ sơ"
                  : "Công khai hồ sơ"}
              </Button>
            </div>
          </Card>
        </div>
      )}

      {/* Confirmation Modal */}
      {del && (
        <Modal title="Xác nhận xóa" onClose={() => !deleting && setDel(null)}>
          <p className="text-ink-soft">
            Bạn có chắc muốn xóa <strong className="text-ink">{del.label}</strong>? Thao tác này không thể hoàn tác.
          </p>
          {del.kind === "cv" && (
            <p className="mt-2 text-xs text-ink-soft">
              Lưu ý: Các đơn ứng tuyển đã nộp trước đó vẫn giữ nguyên bản chụp CV (Snapshot) tại thời điểm nộp.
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
              disabled={deleting || (del.kind === "cv" && cvBusy)}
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
