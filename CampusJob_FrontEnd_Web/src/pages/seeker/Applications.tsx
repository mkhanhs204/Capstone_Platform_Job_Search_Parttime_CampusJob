import { filterSavedJobs, formatSavedSalary, SAVED_SALARY_UNITS, SAVED_SALARY_LABELS, type SavedSalaryUnit, type SavedSortOrder } from "../../utils/savedJobs"
import { formatWorkSummary, formatWithdrawalWarning, type ApplicationWork } from "../../api/applicationWork"
import { useCallback, useEffect, useId, useMemo, useRef, useState } from "react"
import { foldVi } from "../../utils/viText"
import {
  AI_SCREENING_STATUS_META,
  APPLICATION_STATUS_FILTER_OPTIONS,
  APPLICATION_STATUS_META,
  CRITERIA_MATCH_STATUS_META,
  OFFER_STATUS_FILTER_OPTIONS,
  applicationsApi,
  canViewRecruiterContact,
  canWithdrawApplication,
  formatOfferDeadlineVi,
  formatOfferRemainingVi,
  formatShiftSalaryVi,
  formatShiftWindowVi,
  formatStatusReasonVi,
  formatUtcDateTimeVi,
  getApplicationErrorMessage,
  getOfferErrorMessage,
  evaluateLiveOfferWindow,
  isConflictImpactAcknowledged,
  isOfferImpactChangedError,
  normalizeJobType,
  offersApi,
  type ApplicationDetailDto,
  type ApplicationStatus,
  type SeekerApplicationSummaryDto as ApplicationSummaryDto,
  type OfferDetailDto,
  type OfferInboxFilterStatus,
  type OfferInboxItemDto,
} from "../../api"
import { JobCard } from "../../components/JobCard"
import RecruiterContactLinks from "../../components/RecruiterContactLinks"
import SearchClearButton from "../../components/SearchClearButton"
import { Card, Empty, Modal, SeekerShell, areaCls, initials } from "../../components/seeker"
import { Button } from "../../components/ui"
import { actions, useStore } from "../../store"
import { navigate } from "../../routing"
import PairOfferNotice from "../../components/seeker/PairOfferNotice"
import WeeklyOfferCommitment from "../../components/seeker/WeeklyOfferCommitment"
import { usePairContext } from "../../components/seeker/usePairContext"
import { buildJourneyLink, upcomingWorkDate } from "../../utils/journeyLink"

/** Đơn còn hiệu lực của ca sắp tới thì xem được đường và tìm thêm ca 2 cùng ngày. */
function journeyTarget(item: ApplicationWork & {
  jobId: number
  jobTimeSlotId?: number | null
  status: string
  startTime?: string | null
  endTime?: string | null
}) {
  const workType = normalizeJobType(item.jobType)
  if (!["PENDING", "OFFERED", "CONFIRMED"].includes(item.status) || item.isRemote || workType === 3) return null
  const start = (item.startTime ?? "").slice(0, 5)
  const workDate = upcomingWorkDate({
    startTime: start,
    workDate: item.workDate,
    recurring: workType === 2
      ? { startDate: item.recurringStartDate, endDate: item.recurringEndDate, daysOfWeek: item.recurringDaysOfWeek }
      : null,
  })
  if (!workDate) return null
  const shiftRef = workType === 2 ? `recurring:${item.jobRecurringShiftId}` : `slot:${item.jobTimeSlotId}`
  return {
    href: (second: boolean) => buildJourneyLink(item.jobId, shiftRef, {
      date: workDate, start, end: (item.endTime ?? "").slice(0, 5), second,
    }),
  }
}

/** Lời mời mang đủ ca và ngày nên không phụ thuộc danh sách đơn đang tải. */
function openOfferJourney(offer: Parameters<typeof journeyTarget>[0], second: boolean) {
  const link = journeyTarget(offer)?.href(second)
  // Ca đã qua thì không còn ngày để vẽ thẳng, chỉ mở đúng ca đó.
  navigate(link ?? buildJourneyLink(
    offer.jobId,
    offer.jobRecurringShiftId
      ? `recurring:${offer.jobRecurringShiftId}`
      : offer.jobTimeSlotId ? `slot:${offer.jobTimeSlotId}` : null,
  ))
}

const PAGE_SIZE = 10
const SAVED_PAGE_SIZE = 6
type WithdrawTarget = Pick<ApplicationSummaryDto, "id" | "jobTitle" | "companyName"> & ApplicationWork

export default function Applications({
  initialTab,
  notificationApplicationId = 0,
}: {
  notificationApplicationId?: number
  initialTab: "applied" | "offers" | "saved"
}) {
  const { user, saved, savedItems, savedStatus, savedError } = useStore()
  const userId = user?.id
  const [tab, setTab] = useState<"applied" | "offers" | "saved">(initialTab)
  const applicationSearchId = useId()
  const applicationSearchInput = useRef<HTMLInputElement>(null)

  const jobsById = useMemo(() => {
    const map = new Map<number, { companyAvatarUrl?: string | null; address?: string }>()
    for (const j of savedItems || []) {
      map.set(Number(j.jobId), { companyAvatarUrl: j.companyAvatarUrl, address: j.address })
    }
    return map
  }, [savedItems])

  // Request & session guards (prevent cross-account cache bleed — F02 pattern)
  const requestScope = useRef(0)
  const listRequestRef = useRef(0)
  const listAbortRef = useRef<AbortController | null>(null)
  const detailRequestRef = useRef(0)
  const withdrawLockRef = useRef(false)
  const offerListRequestRef = useRef(0)
  const offerDetailRequestRef = useRef(0)
  const offerRespondLockRef = useRef(false)

  // 09.01 — Paginated application history state
  const [items, setItems] = useState<ApplicationSummaryDto[]>([])
  const [pageNumber, setPageNumber] = useState(1)
  const [totalCount, setTotalCount] = useState(0)
  const [applicationTotal, setApplicationTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(0)
  const [hasPreviousPage, setHasPreviousPage] = useState(false)
  const [hasNextPage, setHasNextPage] = useState(false)
  const [statusFilter, setStatusFilter] = useState<"" | ApplicationStatus>("")
  const [applicationQuery, setApplicationQuery] = useState("")
  const [loadingList, setLoadingList] = useState(true)
  const [listError, setListError] = useState("")
  const [bannerSuccess, setBannerSuccess] = useState<{ message: string; confirmedApplicationId?: number } | null>(null)

  const applicationKeyword = foldVi(applicationQuery)
  const isSearchingApplications = applicationKeyword !== ""
  const requestedApplicationPage = isSearchingApplications ? 1 : pageNumber

  // 09.02 — Application detail modal & CV snapshot state
  const [selectedAppId, setSelectedAppId] = useState<number | null>(null)
  const [detail, setDetail] = useState<ApplicationDetailDto | null>(null)
  const [loadingDetail, setLoadingDetail] = useState(false)
  const [detailError, setDetailError] = useState("")
  const [openingCvAction, setOpeningCvAction] = useState<"view" | "download" | null>(null)
  const [cvAccessError, setCvAccessError] = useState("")

  // 09.04 — Withdraw confirmation modal state
  const [withdrawTarget, setWithdrawTarget] = useState<WithdrawTarget | null>(null)
  const [withdrawing, setWithdrawing] = useState(false)
  const [withdrawError, setWithdrawError] = useState("")

  // 11.01 — Paginated job offer inbox state
  const [offerItems, setOfferItems] = useState<OfferInboxItemDto[]>([])
  const [inboxReceivedAt, setInboxReceivedAt] = useState(Date.now)
  const [offerPageNumber, setOfferPageNumber] = useState(1)
  const [offerTotalCount, setOfferTotalCount] = useState(0)
  const [offerTotalPages, setOfferTotalPages] = useState(0)
  const [offerHasPreviousPage, setOfferHasPreviousPage] = useState(false)
  const [offerHasNextPage, setOfferHasNextPage] = useState(false)
  const [offerStatusFilter, setOfferStatusFilter] = useState<OfferInboxFilterStatus>("")
  const [loadingOffers, setLoadingOffers] = useState(true)
  const [offerListError, setOfferListError] = useState("")

  // 11.02 & 11.03 — Job offer detail, conflict impact & confirm/decline modal state
  const [selectedOfferId, setSelectedOfferId] = useState<number | null>(null)
  const [offerDetail, setOfferDetail] = useState<OfferDetailDto | null>(null)
  const [offerLoadedAtClientMs, setOfferLoadedAtClientMs] = useState<number>(() => Date.now())
  const [nowTickMs, setNowTickMs] = useState<number>(() => Date.now())
  const [loadingOfferDetail, setLoadingOfferDetail] = useState(false)
  const [offerDetailError, setOfferDetailError] = useState("")
  const [offerActionType, setOfferActionType] = useState<"confirm" | "decline" | null>(null)
  const [offerActionError, setOfferActionError] = useState("")
  const [offerImpactReloadedNotice, setOfferImpactReloadedNotice] = useState("")
  const [acknowledgedImpactVersion, setAcknowledgedImpactVersion] = useState<string | null>(null)
  const [confirmingDecline, setConfirmingDecline] = useState(false)
  const pairContext = usePairContext(selectedOfferId)
  const offerPromptRef = useRef<HTMLDivElement>(null)

  // Search & Filter state for Saved Jobs (SRS Mục 5.7)
  const [searchQuery, setSearchQuery] = useState("")
  const [selectedCat, setSelectedCat] = useState("all")
  const [minPayFilter, setMinPayFilter] = useState(0)
  const [salaryUnitFilter, setSalaryUnitFilter] = useState<SavedSalaryUnit | "all">("all")
  const [sortOrder, setSortOrder] = useState<SavedSortOrder>("newest")
  const [currentPage, setCurrentPage] = useState(1)

  useEffect(() => {
    setTab(initialTab)
  }, [initialTab])

  const isCurrentRequest = useCallback(
    (scope: number) => requestScope.current === scope && actions.isCurrentUser(userId),
    [userId],
  )

  const loadApplications = useCallback(
    async (targetPage: number = requestedApplicationPage, targetStatus: "" | ApplicationStatus = statusFilter) => {
      if (!userId || !actions.isCurrentUser(userId)) {
        setLoadingList(false)
        return
      }
      const scope = requestScope.current
      const reqId = ++listRequestRef.current
      listAbortRef.current?.abort()
      const controller = new AbortController()
      listAbortRef.current = controller
      const isActiveListRequest = () =>
        isCurrentRequest(scope) && listRequestRef.current === reqId && !controller.signal.aborted
      setLoadingList(true)
      setListError("")

      try {
        if (isSearchingApplications) {
          const history = await applicationsApi.getAllSeekerApplications({ status: targetStatus || null }, controller.signal)
          if (!isActiveListRequest()) return
          setItems(history)
          if (!targetStatus) setApplicationTotal(history.length)
          return
        }

        const page = await applicationsApi.getSeekerApplications({
          pageNumber: targetPage,
          pageSize: PAGE_SIZE,
          status: targetStatus || null,
        }, controller.signal)
        if (!isActiveListRequest()) return

        // If the user withdrew the last item on a later page, step back one page automatically
        if (page.items.length === 0 && targetPage > 1 && page.totalCount > 0) {
          const fallbackPage = Math.min(targetPage - 1, Math.max(1, page.totalPages))
          setPageNumber(fallbackPage)
          return
        }

        setItems(page.items)
        setPageNumber(page.pageNumber)
        setTotalCount(page.totalCount)
        if (!targetStatus) setApplicationTotal(page.totalCount)
        setTotalPages(page.totalPages)
        setHasPreviousPage(page.hasPreviousPage)
        setHasNextPage(page.hasNextPage)
      } catch (err) {
        if (!isActiveListRequest()) return
        setItems([])
        setListError(getApplicationErrorMessage(err))
      } finally {
        if (isActiveListRequest()) {
          listAbortRef.current = null
          setLoadingList(false)
        }
      }
    },
    [isCurrentRequest, isSearchingApplications, requestedApplicationPage, statusFilter, userId],
  )

  const loadOffers = useCallback(
    async (
      targetPage: number = offerPageNumber,
      targetStatus: OfferInboxFilterStatus = offerStatusFilter,
    ) => {
      if (!userId || !actions.isCurrentUser(userId)) {
        setLoadingOffers(false)
        return
      }
      const scope = requestScope.current
      const reqId = ++offerListRequestRef.current
      setLoadingOffers(true)
      setOfferListError("")

      try {
        const page = await offersApi.getMyOffers({
          pageNumber: targetPage,
          pageSize: PAGE_SIZE,
          status: targetStatus || null,
        })
        if (!isCurrentRequest(scope) || offerListRequestRef.current !== reqId) return

        if (page.items.length === 0 && targetPage > 1 && page.totalCount > 0) {
          const fallbackPage = Math.min(targetPage - 1, Math.max(1, page.totalPages))
          setOfferPageNumber(fallbackPage)
          return
        }

        setOfferItems(page.items)
        setInboxReceivedAt(Date.now())
        setOfferPageNumber(page.pageNumber)
        setOfferTotalCount(page.totalCount)
        setOfferTotalPages(page.totalPages)
        setOfferHasPreviousPage(page.hasPreviousPage)
        setOfferHasNextPage(page.hasNextPage)
      } catch (err) {
        if (!isCurrentRequest(scope) || offerListRequestRef.current !== reqId) return
        setOfferItems([])
        setOfferListError(getOfferErrorMessage(err))
      } finally {
        if (isCurrentRequest(scope) && offerListRequestRef.current === reqId) {
          setLoadingOffers(false)
        }
      }
    },
    [isCurrentRequest, offerPageNumber, offerStatusFilter, userId],
  )

  const loadDetail = useCallback(
    async (applicationId: number) => {
      if (!userId || !actions.isCurrentUser(userId)) return
      const scope = requestScope.current
      const reqId = ++detailRequestRef.current
      setLoadingDetail(true)
      setDetailError("")
      setCvAccessError("")

      try {
        const data = await applicationsApi.getApplicationDetail(applicationId)
        if (!isCurrentRequest(scope) || detailRequestRef.current !== reqId) return
        setDetail(data)
      } catch (err) {
        if (!isCurrentRequest(scope) || detailRequestRef.current !== reqId) return
        setDetail(null)
        setDetailError(getApplicationErrorMessage(err))
      } finally {
        if (isCurrentRequest(scope) && detailRequestRef.current === reqId) {
          setLoadingDetail(false)
        }
      }
    },
    [isCurrentRequest, userId],
  )

  const loadOfferDetail = useCallback(
    async (offerId: number, preserveActionError: boolean = false) => {
      if (!userId || !actions.isCurrentUser(userId)) return
      const scope = requestScope.current
      const reqId = ++offerDetailRequestRef.current
      setLoadingOfferDetail(true)
      setOfferDetailError("")
      setAcknowledgedImpactVersion(null)
      if (!preserveActionError) {
        setOfferActionError("")
        setOfferImpactReloadedNotice("")
      }

      try {
        const data = await offersApi.getOfferDetail(offerId)
        if (!isCurrentRequest(scope) || offerDetailRequestRef.current !== reqId) return
        const receivedAtMs = Date.now()
        setOfferLoadedAtClientMs(receivedAtMs)
        setNowTickMs(receivedAtMs)
        setAcknowledgedImpactVersion(null)
        setOfferDetail(data)
      } catch (err) {
        if (!isCurrentRequest(scope) || offerDetailRequestRef.current !== reqId) return
        setOfferDetail(null)
        setAcknowledgedImpactVersion(null)
        setOfferDetailError(getOfferErrorMessage(err))
      } finally {
        if (isCurrentRequest(scope) && offerDetailRequestRef.current === reqId) {
          setLoadingOfferDetail(false)
        }
      }
    },
    [isCurrentRequest, userId],
  )

  // Reset state on account switch / logout and load fresh data
  useEffect(() => {
    requestScope.current += 1
    listRequestRef.current += 1
    listAbortRef.current?.abort()
    listAbortRef.current = null
    detailRequestRef.current += 1
    withdrawLockRef.current = false
    offerListRequestRef.current += 1
    offerDetailRequestRef.current += 1
    offerRespondLockRef.current = false

    setItems([])
    setPageNumber(1)
    setTotalCount(0)
    setApplicationTotal(0)
    setTotalPages(0)
    setHasPreviousPage(false)
    setHasNextPage(false)
    setStatusFilter("")
    setApplicationQuery("")
    setListError("")
    setBannerSuccess(null)
    setSelectedAppId(null)
    setDetail(null)
    setDetailError("")
    setCvAccessError("")
    setOpeningCvAction(null)
    setWithdrawTarget(null)
    setWithdrawing(false)
    setWithdrawError("")

    setOfferItems([])
    setOfferPageNumber(1)
    setOfferTotalCount(0)
    setOfferTotalPages(0)
    setOfferHasPreviousPage(false)
    setOfferHasNextPage(false)
    setOfferStatusFilter("")
    setOfferListError("")
    setSelectedOfferId(null)
    setOfferDetail(null)
    setOfferDetailError("")
    setOfferActionType(null)
    setOfferActionError("")
    setOfferImpactReloadedNotice("")
    setAcknowledgedImpactVersion(null)
    setConfirmingDecline(false)
    setSalaryUnitFilter("all")
    setMinPayFilter(0)

    if (!userId) {
      setLoadingList(false)
      setLoadingOffers(false)
      return
    }

    actions.fetchSavedJobs()
    return () => {
      requestScope.current += 1
      listAbortRef.current?.abort()
    }
  }, [userId])

  useEffect(() => {
    if (!userId) return
    void loadApplications()
  }, [userId, loadApplications])

  useEffect(() => {
    if (!userId) return
    void loadOffers(offerPageNumber, offerStatusFilter)
  }, [userId, offerPageNumber, offerStatusFilter, loadOffers])

  // Real-time countdown ticker (1s) so offer deadlines and action buttons update automatically
  useEffect(() => {
    const hasActiveDeadline =
      selectedOfferId !== null ||
      selectedAppId !== null ||
      items.some((i) => i.status === "OFFERED") ||
      offerItems.some((o) => o.status === "OFFERED")
    if (!hasActiveDeadline) return

    setNowTickMs(Date.now())
    const timer = window.setInterval(() => {
      setNowTickMs(Date.now())
    }, 1000)

    return () => {
      window.clearInterval(timer)
    }
  }, [selectedOfferId, selectedAppId, items, offerItems])

  const updateApplicationFilters = (nextQuery: string, nextStatus: "" | ApplicationStatus) => {
    setBannerSuccess(null)
    if (nextStatus !== statusFilter || Boolean(foldVi(nextQuery)) !== isSearchingApplications) {
      listAbortRef.current?.abort()
      setLoadingList(true)
      setListError("")
    }
    setPageNumber(1)
    setApplicationQuery(nextQuery)
    setStatusFilter(nextStatus)
  }

  const handleOfferFilterChange = (nextStatus: OfferInboxFilterStatus) => {
    setBannerSuccess(null)
    if (nextStatus === offerStatusFilter) {
      void loadOffers(1, nextStatus)
      return
    }
    setOfferPageNumber(1)
    setOfferStatusFilter(nextStatus)
  }

  const openDetailModal = (applicationId: number) => {
    if (selectedOfferId !== null) {
      offerDetailRequestRef.current += 1
      setSelectedOfferId(null)
      setOfferDetail(null)
      setOfferDetailError("")
      setOfferActionError("")
      setOfferImpactReloadedNotice("")
      setAcknowledgedImpactVersion(null)
      setConfirmingDecline(false)
    }
    setSelectedAppId(applicationId)
    setDetail(null)
    setDetailError("")
    setCvAccessError("")
    void loadDetail(applicationId)
  }

  const closeDetailModal = () => {
    detailRequestRef.current += 1
    setSelectedAppId(null)
    setDetail(null)
    setDetailError("")
    setCvAccessError("")
    setOpeningCvAction(null)
  }

  // Nút trong khối cặp ca nằm ở đầu hộp thoại, còn lời hỏi lại và lỗi nằm gần cuối.
  useEffect(() => {
    if (confirmingDecline || offerActionError) offerPromptRef.current?.nextElementSibling?.scrollIntoView({ block: "nearest" })
  }, [confirmingDecline, offerActionError])

  const openOfferModal = (applicationId: number) => {
    if (selectedAppId !== null) {
      closeDetailModal()
    }
    setSelectedOfferId(applicationId)
    setOfferDetail(null)
    setOfferDetailError("")
    setOfferActionError("")
    setOfferImpactReloadedNotice("")
    setAcknowledgedImpactVersion(null)
    setConfirmingDecline(false)
    void loadOfferDetail(applicationId)
  }

  const closeOfferModal = () => {
    if (offerActionType !== null) return
    offerDetailRequestRef.current += 1
    setSelectedOfferId(null)
    setOfferDetail(null)
    setOfferDetailError("")
    setOfferActionError("")
    setOfferImpactReloadedNotice("")
    setAcknowledgedImpactVersion(null)
    setConfirmingDecline(false)
  }

  // Open by ID even when the notified application is not on the first list page.
  useEffect(() => {
    if (!userId || !Number.isSafeInteger(notificationApplicationId) || notificationApplicationId < 1) return
    if (initialTab === "offers") openOfferModal(notificationApplicationId)
    else if (initialTab === "applied") openDetailModal(notificationApplicationId)
    // Consume the link so opening the same notification again is possible after closing.
    navigate("/applications?tab=" + initialTab, true)
  }, [notificationApplicationId, initialTab, userId])

  const handleConfirmOffer = async () => {
    if (!offerDetail || offerRespondLockRef.current || loadingOfferDetail) return
    const liveWindow = evaluateLiveOfferWindow(offerDetail, offerLoadedAtClientMs, Date.now())
    if (liveWindow.isExpired || !liveWindow.canConfirm) {
      setOfferActionError(liveWindow.notice ?? "Lời mời nhận ca đã hết thời hạn phản hồi hoặc không còn khả dụng.")
      return
    }
    const impactVersion = offerDetail.impact.impactVersion
    const affectedCount = offerDetail.impact.affectedApplications.length
    if (
      affectedCount > 0 &&
      !isConflictImpactAcknowledged(acknowledgedImpactVersion, impactVersion)
    ) {
      setOfferActionError(
        `Vui lòng tích chọn đồng ý tự động rút/hủy ${affectedCount} đơn trùng lịch trước khi xác nhận nhận ca.`,
      )
      return
    }

    const scope = requestScope.current
    const targetId = offerDetail.applicationId
    offerRespondLockRef.current = true
    setOfferActionType("confirm")
    setOfferActionError("")
    setOfferImpactReloadedNotice("")
    setBannerSuccess(null)

    try {
      const res = await offersApi.confirmOffer(targetId, impactVersion)
      if (!isCurrentRequest(scope)) return

      const closedCount = res.affectedApplicationIds.length
      setSelectedOfferId(null)
      setOfferDetail(null)
      setAcknowledgedImpactVersion(null)
      setConfirmingDecline(false)
      setBannerSuccess({
        confirmedApplicationId: targetId,
        message: closedCount > 0
          ? `Đã xác nhận nhận ca thành công! Hệ thống đã tự động đóng ${closedCount} đơn/lời mời trùng khung giờ.`
          : "Đã xác nhận nhận ca làm việc thành công!",
      })
      await Promise.all([
        loadOffers(offerPageNumber, offerStatusFilter),
        loadApplications(pageNumber, statusFilter),
      ])
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      const errMsg = getOfferErrorMessage(err)
      setOfferActionError(errMsg)
      setAcknowledgedImpactVersion(null)

      if (isOfferImpactChangedError(err)) {
        setOfferImpactReloadedNotice(
          "Danh sách đơn trùng lịch vừa được cập nhật mới nhất. Vui lòng kiểm tra lại tác động bên dưới và xác nhận lại.",
        )
      }
      await Promise.all([
        loadOfferDetail(targetId, true),
        loadOffers(offerPageNumber, offerStatusFilter),
        loadApplications(pageNumber, statusFilter),
      ])
    } finally {
      if (isCurrentRequest(scope)) {
        offerRespondLockRef.current = false
        setOfferActionType(null)
      }
    }
  }

  const handleDeclineOffer = async () => {
    if (!offerDetail || offerRespondLockRef.current || loadingOfferDetail) return
    const liveWindow = evaluateLiveOfferWindow(offerDetail, offerLoadedAtClientMs, Date.now())
    if (liveWindow.isExpired || !liveWindow.canDecline) {
      setOfferActionError("Lời mời nhận ca đã hết thời hạn phản hồi.")
      setConfirmingDecline(false)
      return
    }
    const scope = requestScope.current
    const targetId = offerDetail.applicationId
    offerRespondLockRef.current = true
    setOfferActionType("decline")
    setOfferActionError("")
    setOfferImpactReloadedNotice("")
    setBannerSuccess(null)

    try {
      await offersApi.declineOffer(targetId)
      if (!isCurrentRequest(scope)) return

      setSelectedOfferId(null)
      setOfferDetail(null)
      setAcknowledgedImpactVersion(null)
      setConfirmingDecline(false)
      setBannerSuccess({ message: "Đã từ chối lời mời nhận ca làm việc." })
      await Promise.all([
        loadOffers(offerPageNumber, offerStatusFilter),
        loadApplications(pageNumber, statusFilter),
      ])
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      setOfferActionError(getOfferErrorMessage(err))
      setConfirmingDecline(false)
      await Promise.all([
        loadOfferDetail(targetId, true),
        loadOffers(offerPageNumber, offerStatusFilter),
        loadApplications(pageNumber, statusFilter),
      ])
    } finally {
      if (isCurrentRequest(scope)) {
        offerRespondLockRef.current = false
        setOfferActionType(null)
      }
    }
  }

  const handleOpenCvSnapshot = async (applicationId: number, download: boolean) => {
    if (openingCvAction) return
    const scope = requestScope.current
    const mode = download ? "download" : "view"
    setOpeningCvAction(mode)
    setCvAccessError("")

    try {
      const res = await applicationsApi.getApplicationCvAccess(applicationId, download)
      if (!isCurrentRequest(scope)) return
      if (res?.accessUrl) {
        window.open(res.accessUrl, "_blank", "noopener,noreferrer")
      } else {
        setCvAccessError("Không nhận được đường dẫn truy cập CV hợp lệ.")
      }
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      setCvAccessError(getApplicationErrorMessage(err))
    } finally {
      if (isCurrentRequest(scope)) {
        setOpeningCvAction(null)
      }
    }
  }

  const promptWithdraw = (target: WithdrawTarget) => {
    setWithdrawError("")
    setWithdrawTarget(target)
  }

  const closeWithdrawModal = () => {
    if (withdrawing) return
    setWithdrawTarget(null)
    setWithdrawError("")
  }

  const confirmWithdraw = async () => {
    if (!withdrawTarget || withdrawLockRef.current) return
    const scope = requestScope.current
    const targetId = withdrawTarget.id
    withdrawLockRef.current = true
    setWithdrawing(true)
    setWithdrawError("")
    setBannerSuccess(null)

    try {
      await applicationsApi.withdrawApplication(targetId)
      if (!isCurrentRequest(scope)) return
      setWithdrawTarget(null)
      setBannerSuccess({ message: "Đã rút đơn ứng tuyển thành công." })
      await Promise.all([
        loadApplications(pageNumber, statusFilter),
        loadOffers(offerPageNumber, offerStatusFilter),
      ])
      if (selectedAppId === targetId) {
        await loadDetail(targetId)
      }
    } catch (err) {
      if (!isCurrentRequest(scope)) return
      setWithdrawError(getApplicationErrorMessage(err))
      // Refresh list and detail so stale UI updates if status changed on server
      void loadApplications(pageNumber, statusFilter)
      if (selectedAppId === targetId) {
        void loadDetail(targetId)
      }
    } finally {
      if (isCurrentRequest(scope)) {
        withdrawLockRef.current = false
        setWithdrawing(false)
      }
    }
  }

  const savedJobs = useMemo(() => {
    const savedIds = new Set(saved)
    return savedItems.filter((item) => savedIds.has(Number(item.jobId)))
  }, [saved, savedItems])

  // Extract distinct categories from saved jobs for filter dropdown
  const availableCategories = useMemo(() => {
    return [...new Set(savedJobs.flatMap((job) => job.categoryName ? [job.categoryName] : []))]
      .sort((a, b) => a.localeCompare(b, "vi"))
  }, [savedJobs])

  // Reset page when filter changes
  useEffect(() => {
    setCurrentPage(1)
  }, [userId, searchQuery, selectedCat, minPayFilter, salaryUnitFilter, sortOrder])

  // Amounts are comparable only within the same declared salary unit.
  const filteredSavedJobs = useMemo(() => filterSavedJobs(savedJobs, {
    query: searchQuery, category: selectedCat, salaryUnit: salaryUnitFilter, minPay: minPayFilter, sort: sortOrder,
  }), [savedJobs, searchQuery, selectedCat, salaryUnitFilter, minPayFilter, sortOrder])

  // Pagination calculation
  const totalItems = filteredSavedJobs.length
  const savedTotalPages = Math.max(1, Math.ceil(totalItems / SAVED_PAGE_SIZE))
  const visibleSavedPage = Math.min(currentPage, savedTotalPages)
  const savedPageOffset = (visibleSavedPage - 1) * SAVED_PAGE_SIZE
  const paginatedJobs = filteredSavedJobs.slice(savedPageOffset, savedPageOffset + SAVED_PAGE_SIZE)

  const hasActiveFilters = searchQuery.trim() !== "" || selectedCat !== "all" || minPayFilter > 0 || salaryUnitFilter !== "all" || sortOrder !== "newest"

  const handleResetFilters = () => {
    setSearchQuery("")
    setSelectedCat("all")
    setMinPayFilter(0)
    setSalaryUnitFilter("all")
    setSortOrder("newest")
    setCurrentPage(1)
  }

  const matchingApplications = useMemo(() => {
    if (!applicationKeyword) return items
    const words = applicationKeyword.split(" ")
    return items.filter((item) => {
      const searchable = foldVi(`${item.jobTitle} ${item.companyName}`)
      return words.every((word) => searchable.includes(word))
    })
  }, [applicationKeyword, items])
  const appliedResultCount = isSearchingApplications ? matchingApplications.length : totalCount
  const appliedPageCount = isSearchingApplications ? Math.ceil(appliedResultCount / PAGE_SIZE) : totalPages
  const appliedPage = isSearchingApplications ? Math.min(pageNumber, Math.max(1, appliedPageCount)) : pageNumber
  const visibleApplications = isSearchingApplications
    ? matchingApplications.slice((appliedPage - 1) * PAGE_SIZE, appliedPage * PAGE_SIZE)
    : items

  const liveOfferWindow = evaluateLiveOfferWindow(
    offerDetail,
    offerLoadedAtClientMs,
    nowTickMs,
  )
  const currentOfferImpactVersion = offerDetail?.impact.impactVersion ?? ""
  // Recheck once at the offer deadline, even if an old response arrives again.
  const refreshedBoundary = useRef("")
  useEffect(() => {
    if (!selectedOfferId || !offerDetail || offerDetail.applicationId !== selectedOfferId ||
        loadingOfferDetail || offerActionType || offerDetail.status !== "OFFERED") return
    const cutoff = liveOfferWindow.isExpired && !offerDetail.isExpired
      ? offerDetail.effectiveDeadlineUtc : null
    const key = `${selectedOfferId}:${cutoff}`
    if (!cutoff || refreshedBoundary.current === key) return
    refreshedBoundary.current = key
    void loadOfferDetail(selectedOfferId)
    void loadOffers(offerPageNumber, offerStatusFilter)
  }, [selectedOfferId, offerDetail, loadingOfferDetail, offerActionType, liveOfferWindow.isExpired,
    loadOfferDetail, loadOffers, offerPageNumber, offerStatusFilter])
  const isOfferImpactAcknowledged = isConflictImpactAcknowledged(
    acknowledgedImpactVersion,
    currentOfferImpactVersion,
  )

  return (
    <SeekerShell
      active="applications"
      title="Việc của tôi"
      intro="Theo dõi trạng thái đơn ứng tuyển, phản hồi lời mời nhận ca và quản lý các tin đã lưu."
    >
      {/* Top-level tab switcher */}
      <div role="tablist" className="mb-6 flex flex-wrap gap-2">
        {(
          [
            ["applied", `Đã ứng tuyển (${applicationTotal})`],
            ["offers", `Lời mời nhận ca (${offerTotalCount})`],
            ["saved", `Đã lưu (${savedJobs.length})`],
          ] as const
        ).map(([k, l]) => (
          <button
            key={k}
            type="button"
            role="tab"
            aria-selected={tab === k}
            onClick={() => setTab(k)}
            className={`rounded-full px-5 py-2.5 text-sm font-semibold transition-colors duration-100 ${
              tab === k
                ? "bg-navy text-white shadow-sm"
                : "border border-rule bg-white text-ink-soft hover:border-brand/40 hover:text-brand"
            }`}
          >
            {l}
          </button>
        ))}
      </div>

      {bannerSuccess && (
        <div
          role="status"
          className="mb-5 flex flex-wrap items-center gap-3 rounded-2xl bg-mint px-4 py-3 text-sm font-semibold text-[#12793a]"
        >
          <span className="mr-auto">{bannerSuccess.message}</span>
          {bannerSuccess.confirmedApplicationId !== undefined && (
            <button
              type="button"
              onClick={() => openDetailModal(bannerSuccess.confirmedApplicationId!)}
              className="shrink-0 font-semibold text-brand underline underline-offset-4"
            >
              Xem liên hệ
            </button>
          )}
          <button
            type="button"
            onClick={() => setBannerSuccess(null)}
            className="text-xs underline"
          >
            Ẩn
          </button>
        </div>
      )}

      {tab === "applied" && (
        <div>
          <section aria-label="Tìm và lọc đơn ứng tuyển" className="mb-5 rounded-2xl border border-rule/80 bg-white p-3.5 shadow-xs sm:p-4">
            <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_minmax(12rem,14rem)]">
              <div className="min-w-0">
                <label htmlFor={applicationSearchId} className="mb-1.5 block text-xs font-semibold text-navy">
                  Tìm đơn ứng tuyển
                </label>
                <div className="relative">
                  <svg
                    aria-hidden="true"
                    viewBox="0 0 20 20"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="1.7"
                    className="pointer-events-none absolute top-1/2 left-3.5 size-4 -translate-y-1/2 text-ink-soft"
                  >
                    <circle cx="8.5" cy="8.5" r="4.75" />
                    <path d="m12 12 3.5 3.5" strokeLinecap="round" />
                  </svg>
                  <input
                    ref={applicationSearchInput}
                    id={applicationSearchId}
                    type="search"
                    autoComplete="off"
                    value={applicationQuery}
                    onChange={(event) => updateApplicationFilters(event.target.value, statusFilter)}
                    placeholder="Tên việc làm hoặc công ty"
                    className="h-11 w-full rounded-xl border border-rule bg-snow pr-10 pl-10 text-sm text-navy placeholder:text-ink-soft focus:border-brand focus:bg-white [&::-webkit-search-cancel-button]:hidden"
                  />
                  {applicationQuery && (
                    <SearchClearButton
                      label="Xóa từ khóa tìm đơn ứng tuyển"
                      onClear={() => {
                        updateApplicationFilters("", statusFilter)
                        applicationSearchInput.current?.focus()
                      }}
                    />
                  )}
                </div>
              </div>
              <label className="min-w-0">
                <span className="mb-1.5 block text-xs font-semibold text-navy">Trạng thái</span>
                <select
                  aria-label="Lọc theo trạng thái đơn"
                  value={statusFilter}
                  onChange={(event) => updateApplicationFilters(applicationQuery, event.target.value as "" | ApplicationStatus)}
                  className={`application-status-select h-11 w-full min-w-0 cursor-pointer rounded-xl border px-3.5 text-sm leading-5 font-medium transition-colors hover:border-brand/40 focus:border-brand focus:bg-white ${
                    statusFilter ? "border-brand/25 bg-sky/50 text-brand-deep" : "border-rule bg-snow text-navy"
                  }`}
                >
                  {APPLICATION_STATUS_FILTER_OPTIONS.map((option) => (
                    <option key={option.value || "ALL"} value={option.value}>{option.label}</option>
                  ))}
                </select>
              </label>
            </div>
            {(statusFilter || isSearchingApplications) && !loadingList && !listError && (
              <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-rule/70 pt-3">
                <p role="status" className="text-xs font-medium text-ink-soft">{appliedResultCount} đơn ứng tuyển phù hợp</p>
                {statusFilter && (
                  <button
                    type="button"
                    onClick={() => updateApplicationFilters("", "")}
                    className="cursor-pointer text-xs font-semibold text-brand hover:underline"
                  >
                    Xóa bộ lọc
                  </button>
                )}
              </div>
            )}
          </section>

          {listError && (
            <div
              role="alert"
              className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-danger/10 px-4 py-3 text-sm font-medium text-danger"
            >
              <span>{listError}</span>
              <button
                type="button"
                onClick={() => void loadApplications(pageNumber, statusFilter)}
                className="font-semibold underline"
              >
                Thử lại
              </button>
            </div>
          )}

          {listError ? null : loadingList ? (
            <Card className="!p-8 text-center">
              <p role="status" className="font-display text-base font-semibold text-navy">
                Đang tải lịch sử ứng tuyển...
              </p>
              <p className="mt-1 text-sm text-ink-soft">
                Vui lòng chờ trong giây lát để đồng bộ dữ liệu ca làm việc.
              </p>
            </Card>
          ) : visibleApplications.length > 0 ? (
            <>
              <ul className="space-y-4">
                {visibleApplications.map((item) => {
                  const meta = APPLICATION_STATUS_META[item.status]
                  const canWithdraw = canWithdrawApplication(item.status)
                  const offerCountdown =
                    item.status === "OFFERED"
                      ? formatOfferRemainingVi(item.offerExpiresAtUtc, nowTickMs)
                      : null
                  const fallbackJob = jobsById.get(item.jobId)
                  const logoUrl = item.companyLogoUrl || fallbackJob?.companyAvatarUrl || null
                  const addressText = item.address || fallbackJob?.address || null
                  const journey = journeyTarget(item)

                  return (
                    <li key={item.id}>
                      <Card
                        className={`!p-5 transition hover:border-brand/35 hover:shadow-md ${
                          item.status === "OFFERED" ? "border-2 border-[#f59e0b]/40" : ""
                        }`}
                      >
                        <div className="flex flex-wrap items-start gap-4">
                          {/* Company Logo / Avatar */}
                          <a
                            href={`/job/${item.jobId}`}
                            className="shrink-0 overflow-hidden rounded-2xl border border-rule bg-snow transition hover:opacity-90"
                          >
                            {logoUrl ? (
                              <img
                                src={logoUrl}
                                alt={item.companyName}
                                className="size-14 object-cover"
                              />
                            ) : (
                              <span className="grid size-14 place-items-center bg-gradient-to-br from-sky to-brand/15 font-display text-base font-extrabold text-brand">
                                {initials(item.companyName || "CJ")}
                              </span>
                            )}
                          </a>

                          {/* Main Job Info */}
                          <div className="min-w-0 flex-1">
                            <div className="flex flex-wrap items-start justify-between gap-2">
                              <div className="min-w-0">
                                <a
                                  href={`/job/${item.jobId}`}
                                  className="block truncate font-display text-lg font-bold text-navy transition hover:text-brand"
                                >
                                  {item.jobTitle || `Tin tuyển dụng #${item.jobId}`}
                                </a>
                                <p className="mt-0.5 text-sm font-semibold text-ink">
                                  {item.companyName}
                                  {addressText && (
                                    <span className="font-normal text-ink-soft">
                                      {" · 📍 "}
                                      {addressText}
                                    </span>
                                  )}
                                </p>
                              </div>
                              <span
                                className={`shrink-0 whitespace-nowrap rounded-full px-3.5 py-1 text-xs font-bold ${meta.badgeClass}`}
                              >
                                {meta.label}
                              </span>
                            </div>

                            {/* Shift & Salary Badges */}
                            <div className="mt-3 flex flex-wrap items-center gap-2 text-xs">
                              <span className="inline-flex items-center gap-1.5 rounded-xl bg-snow px-3 py-1.5 font-semibold text-navy">
                                🗓️ {formatWorkSummary(item)}
                              </span>
                              <span className="inline-flex items-center gap-1.5 rounded-xl bg-mint/70 px-3 py-1.5 font-bold text-[#12793a]">
                                💰 {formatShiftSalaryVi(item.salary, item.salaryType)}
                              </span>
                            </div>
                          </div>
                        </div>

                        <RecruiterContactLinks contact={item.recruiterContact} compact />

                        {offerCountdown && (
                          <div className="mt-3.5 flex flex-wrap items-center justify-between gap-2 rounded-2xl bg-butter px-4 py-2.5 text-xs font-semibold text-[#8a6a00]">
                            <span>
                              ⏳ {offerCountdown} (Hạn phản hồi: {formatOfferDeadlineVi(item.offerExpiresAtUtc)})
                            </span>
                            <button
                              type="button"
                              onClick={() => openOfferModal(item.id)}
                              className="rounded-full bg-navy px-3.5 py-1 font-bold text-white transition hover:bg-brand"
                            >
                              Xem lời mời →
                            </button>
                          </div>
                        )}

                        <div className="mt-4 flex flex-wrap items-center gap-x-5 gap-y-2 border-t border-rule/70 pt-3 text-xs text-ink-soft">
                          <span>Ứng tuyển lúc: {formatUtcDateTimeVi(item.appliedAtUtc)}</span>

                          <div className="ml-auto flex flex-wrap items-center gap-3 text-sm">
                            {item.status === "OFFERED" && !offerCountdown && (
                              <button
                                type="button"
                                onClick={() => openOfferModal(item.id)}
                                className="rounded-full bg-butter px-3.5 py-1 text-xs font-bold text-[#8a6a00] hover:bg-butter/80"
                              >
                                Xem lời mời
                              </button>
                            )}
                            {journey && (
                              <>
                                <a href={journey.href(false)} data-testid={`application-route-${item.id}`} className="text-xs font-semibold text-brand hover:underline">
                                  Xem đường đi
                                </a>
                                <a href={journey.href(true)} data-testid={`application-second-${item.id}`} className="text-xs font-semibold text-brand hover:underline">
                                  Tìm ca 2 cùng ngày
                                </a>
                              </>
                            )}
                            <button
                              type="button"
                              onClick={() => openDetailModal(item.id)}
                              className="text-xs font-semibold text-brand hover:underline"
                            >
                              Xem chi tiết
                            </button>
                            {canWithdraw && (
                              <button
                                type="button"
                                disabled={withdrawing}
                                onClick={() => promptWithdraw(item)}
                                className="text-xs font-semibold text-danger hover:underline disabled:opacity-50"
                              >
                                Rút hồ sơ
                              </button>
                            )}
                          </div>
                        </div>
                      </Card>
                    </li>
                  )
                })}
              </ul>

              {/* Pagination bar */}
              {appliedPageCount > 1 && (
                <div className="mt-6 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-white px-5 py-3.5 text-sm shadow-sm">
                  <span className="text-ink-soft">
                    Trang <strong className="text-navy">{appliedPage}</strong> / {appliedPageCount} · Tổng{" "}
                    <strong className="text-navy">{appliedResultCount}</strong> đơn ứng tuyển
                  </span>
                  <div className="flex items-center gap-2">
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={isSearchingApplications ? appliedPage <= 1 : !hasPreviousPage}
                      onClick={() => setPageNumber(Math.max(1, appliedPage - 1))}
                      className="!px-4 !py-1.5 text-xs"
                    >
                      ← Trang trước
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={isSearchingApplications ? appliedPage >= appliedPageCount : !hasNextPage}
                      onClick={() => setPageNumber(appliedPage + 1)}
                      className="!px-4 !py-1.5 text-xs"
                    >
                      Trang sau →
                    </Button>
                  </div>
                </div>
              )}
            </>
          ) : statusFilter || isSearchingApplications ? (
            <Card className="!p-8 text-center">
              <p className="font-display text-lg font-bold text-navy">
                Không tìm thấy đơn ứng tuyển phù hợp
              </p>
              <p className="mx-auto mt-1 max-w-md text-sm text-ink-soft">
                {isSearchingApplications ? "Thử đổi từ khóa hoặc trạng thái." : "Chọn trạng thái khác để xem thêm đơn ứng tuyển."}
              </p>
              <Button
                type="button"
                variant="ghost"
                onClick={() => updateApplicationFilters("", "")}
                className="mt-4 !px-5 !py-2 text-xs"
              >
                Xem tất cả đơn ứng tuyển
              </Button>
            </Card>
          ) : (
            <Empty
              title="Bạn chưa ứng tuyển vị trí nào"
              text="Tìm một ca làm khớp lịch và gửi hồ sơ chỉ với vài thao tác."
              href="/jobs"
              cta="Khám phá việc làm →"
            />
          )}
        </div>
      )}

      {/* 11.01 — Job Offer Inbox Tab */}
      {tab === "offers" && (
        <div>
          <div className="mb-5 flex flex-wrap items-center gap-2">
            {OFFER_STATUS_FILTER_OPTIONS.map((f) => (
              <button
                key={f.value || "ALL_OFFERS"}
                type="button"
                aria-pressed={offerStatusFilter === f.value}
                onClick={() => handleOfferFilterChange(f.value)}
                className={`rounded-full px-4 py-1.5 text-sm font-semibold transition-colors ${
                  offerStatusFilter === f.value
                    ? "bg-brand text-white"
                    : "bg-white text-ink-soft hover:bg-mist hover:text-navy"
                }`}
              >
                {f.label}
              </button>
            ))}
          </div>

          {offerListError && (
            <div
              role="alert"
              className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-danger/10 px-4 py-3 text-sm font-medium text-danger"
            >
              <span>{offerListError}</span>
              <button
                type="button"
                onClick={() => void loadOffers(offerPageNumber, offerStatusFilter)}
                className="font-semibold underline"
              >
                Thử lại
              </button>
            </div>
          )}

          {loadingOffers ? (
            <Card className="!p-8 text-center">
              <p className="font-display text-base font-semibold text-navy">
                Đang tải hộp thư lời mời nhận ca...
              </p>
              <p className="mt-1 text-sm text-ink-soft">
                Vui lòng chờ trong giây lát để kiểm tra thời hạn và xung đột lịch ca làm việc.
              </p>
            </Card>
          ) : offerItems.length > 0 ? (
            <>
              <ul className="space-y-4">
                {offerItems.map((offer) => {
                  const meta = APPLICATION_STATUS_META[offer.status]
                  const card = evaluateLiveOfferWindow(offer, inboxReceivedAt, nowTickMs)
                  const fallbackJob = jobsById.get(offer.jobId)
                  const logoUrl = offer.companyLogoUrl || fallbackJob?.companyAvatarUrl || null
                  const addressText = offer.address || fallbackJob?.address || null

                  return (
                    <li key={offer.applicationId}>
                      <Card
                        className={`!p-5 transition hover:border-brand/35 hover:shadow-md ${
                          card.canConfirm ? "border-2 border-[#f59e0b]/45" : ""
                        }`}
                      >
                        <div className="flex flex-wrap items-start gap-4">
                          {/* Company Logo / Avatar */}
                          <a
                            href={`/job/${offer.jobId}`}
                            className="shrink-0 overflow-hidden rounded-2xl border border-rule bg-snow transition hover:opacity-90"
                          >
                            {logoUrl ? (
                              <img
                                src={logoUrl}
                                alt={offer.companyName}
                                className="size-14 object-cover"
                              />
                            ) : (
                              <span className="grid size-14 place-items-center bg-gradient-to-br from-sky to-brand/15 font-display text-base font-extrabold text-brand">
                                {initials(offer.companyName || "CJ")}
                              </span>
                            )}
                          </a>

                          {/* Main Offer Info */}
                          <div className="min-w-0 flex-1">
                            <div className="flex flex-wrap items-start justify-between gap-2">
                              <div className="min-w-0">
                                <a
                                  href={`/job/${offer.jobId}`}
                                  className="block truncate font-display text-lg font-bold text-navy transition hover:text-brand"
                                >
                                  {offer.jobTitle || `Tin tuyển dụng #${offer.jobId}`}
                                </a>
                                <p className="mt-0.5 text-sm font-semibold text-ink">
                                  {offer.companyName}
                                  {addressText && (
                                    <span className="font-normal text-ink-soft">
                                      {" · 📍 "}
                                      {addressText}
                                    </span>
                                  )}
                                </p>
                              </div>
                              <span
                                className={`shrink-0 whitespace-nowrap rounded-full px-3.5 py-1 text-xs font-bold ${meta.badgeClass}`}
                              >
                                {meta.label}
                              </span>
                            </div>

                            {/* Shift & Salary Badges */}
                            <div className="mt-3 flex flex-wrap items-center gap-2 text-xs">
                              <span className="inline-flex items-center gap-1.5 rounded-xl bg-snow px-3 py-1.5 font-semibold text-navy">
                                🗓️ {formatWorkSummary(offer)}
                              </span>
                              <span className="inline-flex items-center gap-1.5 rounded-xl bg-mint/70 px-3 py-1.5 font-bold text-[#12793a]">
                                💰 {formatShiftSalaryVi(offer.salary, offer.salaryType)}
                              </span>
                            </div>
                          </div>
                        </div>

                        {/* Offer deadline & conflict banners */}
                        {!offer.hasValidOfferTerms && (
                          <p className="mt-3.5 rounded-2xl bg-peach px-3.5 py-2 text-xs font-semibold text-[#a24b00]">
                            Thông tin thời hạn lời mời chưa hợp lệ. Vui lòng xem chi tiết hoặc tải lại dữ liệu.
                          </p>
                        )}

                        {offer.hasValidOfferTerms &&
                          offer.status === "OFFERED" &&
                          offer.effectiveDeadlineUtc && (
                            <p
                              className={`mt-3.5 rounded-2xl px-4 py-2.5 text-xs font-semibold ${
                                card.isExpired || !card.canConfirm
                                  ? "bg-peach text-[#a24b00]"
                                  : "bg-butter text-[#8a6a00]"
                              }`}
                            >
                              {card.canConfirm && "⏳ "}
                              {card.isExpired
                                ? "Lời mời đã quá thời hạn phản hồi"
                                : card.canConfirm && card.countdownText}{" "}
                              {card.canConfirm && <> (Hạn phản hồi: {formatOfferDeadlineVi(offer.effectiveDeadlineUtc)})</>}
                              {card.notice && <span className="block">{card.notice}</span>}
                            </p>
                          )}


                        <div className="mt-4 flex flex-wrap items-center gap-x-5 gap-y-2 border-t border-rule/70 pt-3 text-xs text-ink-soft">
                          {offer.offeredAtUtc && (
                            <span>Nhận lời mời: {formatUtcDateTimeVi(offer.offeredAtUtc)}</span>
                          )}
                          {offer.respondedAtUtc && (
                            <span>Phản hồi lúc: {formatUtcDateTimeVi(offer.respondedAtUtc)}</span>
                          )}

                          <div className="ml-auto flex flex-wrap items-center gap-3">
                            <button
                              type="button"
                              onClick={() => openDetailModal(offer.applicationId)}
                              className="text-xs font-semibold text-ink-soft hover:text-brand hover:underline"
                            >
                              Hồ sơ đã nộp
                            </button>
                            <Button
                              type="button"
                              variant={card.canConfirm ? "primary" : "ghost"}
                              onClick={() => openOfferModal(offer.applicationId)}
                              className="!px-4 !py-1.5 text-xs"
                            >
                              {card.canConfirm
                                ? "Xem & Phản hồi lời mời"
                                : "Xem lời mời"}
                            </Button>
                          </div>
                        </div>
                      </Card>
                    </li>
                  )
                })}
              </ul>

              {offerTotalPages > 1 && (
                <div className="mt-6 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-white px-5 py-3.5 text-sm shadow-sm">
                  <span className="text-ink-soft">
                    Trang <strong className="text-navy">{offerPageNumber}</strong> /{" "}
                    {offerTotalPages} · Tổng{" "}
                    <strong className="text-navy">{offerTotalCount}</strong> lời mời
                  </span>
                  <div className="flex items-center gap-2">
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={!offerHasPreviousPage || loadingOffers}
                      onClick={() => setOfferPageNumber((p) => Math.max(1, p - 1))}
                      className="!px-4 !py-1.5 text-xs"
                    >
                      ← Trang trước
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={!offerHasNextPage || loadingOffers}
                      onClick={() => setOfferPageNumber((p) => p + 1)}
                      className="!px-4 !py-1.5 text-xs"
                    >
                      Trang sau →
                    </Button>
                  </div>
                </div>
              )}
            </>
          ) : offerStatusFilter ? (
            <Card className="!p-8 text-center">
              <p className="font-display text-lg font-bold text-navy">
                Không có lời mời nhận ca ở trạng thái “{APPLICATION_STATUS_META[offerStatusFilter].label}”
              </p>
              <p className="mx-auto mt-1 max-w-md text-sm text-ink-soft">
                Hãy chuyển về bộ lọc “Tất cả lời mời” để kiểm tra toàn bộ hộp thư lời mời của bạn.
              </p>
              <Button
                type="button"
                variant="ghost"
                onClick={() => handleOfferFilterChange("")}
                className="mt-4 !px-5 !py-2 text-xs"
              >
                Xem tất cả lời mời
              </Button>
            </Card>
          ) : (
            <Empty
              title="Chưa có lời mời nhận ca nào"
              text="Khi nhà tuyển dụng gửi lời mời nhận ca cho đơn ứng tuyển của bạn, lời mời sẽ xuất hiện tại đây."
              href="/jobs"
              cta="Khám phá việc làm →"
            />
          )}
        </div>
      )}

      {/* TAB 2: ĐÃ LƯU (SAVED JOBS WITH SEARCH, FILTERS & PAGINATION - SRS MỤC 5.7) */}
      {tab === "saved" && (
        <div>
          {savedError && (
            <div role="alert" className="mb-4 rounded-2xl border border-danger/25 bg-danger/5 p-4 text-sm text-danger">
              <p>{savedError}</p>
              {savedJobs.length > 0 && <p className="mt-1">Đang hiển thị dữ liệu đã tải trước đó; danh sách mới nhất chưa được xác nhận.</p>}
              <Button type="button" variant="ghost" disabled={savedStatus === "loading"} onClick={() => void actions.fetchSavedJobs()} className="mt-2 !px-3 !py-1.5">Thử lại</Button>
            </div>
          )}
          {savedJobs.length === 0 && (savedStatus === "idle" || savedStatus === "loading") ? (
            <Card><p role="status" className="text-sm text-ink-soft">Đang tải danh sách việc làm đã lưu...</p></Card>
          ) : savedJobs.length === 0 && savedStatus === "error" ? null : savedJobs.length === 0 ? (
            <Empty
              title="Chưa có tin nào được lưu"
              text="Nhấn biểu tượng bookmark “Lưu tin” trên trang việc làm hoặc chi tiết để xem lại sau."
              href="/jobs"
              cta="Khám phá việc làm ngay →"
            />
          ) : (
            <div className="space-y-5">
              {/* Thanh Tìm kiếm & Lọc nhanh */}
              <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
                <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  {/* Ô tìm kiếm text */}
                  <div className="relative sm:col-span-2 lg:col-span-1">
                    <input
                      type="text"
                      placeholder="Tìm theo tên việc, công ty..."
                      value={searchQuery}
                      onChange={(e) => setSearchQuery(e.target.value)}
                      className="w-full rounded-xl border border-rule py-2 pl-9 pr-8 text-sm text-ink placeholder:text-ink-soft focus:border-brand focus:outline-none"
                    />
                    <span className="pointer-events-none absolute left-3 top-2.5 text-ink-soft">🔍</span>
                    {searchQuery && (
                      <button
                        type="button"
                        onClick={() => setSearchQuery("")}
                        className="absolute right-2.5 top-2.5 text-xs text-ink-soft hover:text-ink"
                        title="Xóa tìm kiếm"
                      >
                        ✕
                      </button>
                    )}
                  </div>

                  {/* Lọc ngành nghề */}
                  <div>
                    <select
                      value={selectedCat}
                      onChange={(e) => setSelectedCat(e.target.value)}
                      className="w-full rounded-xl border border-rule bg-white px-3 py-2 text-sm text-ink focus:border-brand focus:outline-none"
                    >
                      <option value="all">Tất cả ngành nghề</option>
                      {availableCategories.map((c) => (
                        <option key={c} value={c}>
                          {c}
                        </option>
                      ))}
                    </select>
                  </div>

                  {/* Chọn cùng đơn vị trước khi so sánh số tiền. */}
                  <div>
                    <select aria-label="Đơn vị lương" value={salaryUnitFilter}
                      onChange={e => { setSalaryUnitFilter(e.target.value as SavedSalaryUnit | "all"); setMinPayFilter(0) }}
                      className="w-full rounded-xl border border-rule bg-white px-3 py-2 text-sm text-ink focus:border-brand focus:outline-none">
                      <option value="all">Tất cả đơn vị lương</option>
                      {SAVED_SALARY_UNITS.map(unit => <option key={unit} value={unit}>Theo {SAVED_SALARY_LABELS[unit]}</option>)}
                    </select>
                  </div>
                  <div>
                    <input aria-label="Mức lương tối thiểu" type="number" min="0" step="any" value={minPayFilter || ""}
                      disabled={salaryUnitFilter === "all"}
                      onChange={e => setMinPayFilter(Math.max(0, Number(e.target.value) || 0))}
                      placeholder={salaryUnitFilter === "all" ? "Chọn đơn vị để lọc lương" : 'Tối thiểu (đ/' + SAVED_SALARY_LABELS[salaryUnitFilter] + ')'}
                      className="w-full rounded-xl border border-rule bg-white px-3 py-2 text-sm text-ink focus:border-brand focus:outline-none disabled:bg-snow disabled:text-ink-soft" />
                  </div>

                  {/* Sắp xếp */}
                  <div>
                    <select
                      value={sortOrder}
                      onChange={(e) => setSortOrder(e.target.value as SavedSortOrder)}
                      className="w-full rounded-xl border border-rule bg-white px-3 py-2 text-sm text-ink focus:border-brand focus:outline-none"
                    >
                      <option value="newest">Mới lưu gần đây</option>
                      <option value="salary-desc">Lương: Cao đến thấp</option>
                      <option value="salary-asc">Lương: Thấp đến cao</option>
                      <option value="title">Tên việc (A – Z)</option>
                    </select>
                  </div>
                </div>

                {salaryUnitFilter === "all" && (sortOrder === "salary-asc" || sortOrder === "salary-desc") && (
                  <p className="mt-2 text-xs text-ink-soft">Nhóm theo đơn vị lương; chỉ so sánh số tiền trong cùng đơn vị.</p>
                )}
                {/* Dòng tóm tắt kết quả lọc */}
                <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-rule/60 pt-3 text-xs text-ink-soft">
                  <div className="flex items-center gap-2">
                    <span>
                      Hiển thị <strong>{paginatedJobs.length}</strong> / <strong>{totalItems}</strong> tin phù hợp
                      {totalItems !== savedJobs.length && ` (trong tổng số ${savedJobs.length} tin đã lưu)`}
                    </span>
                  </div>
                  {hasActiveFilters && (
                    <button
                      type="button"
                      onClick={handleResetFilters}
                      className="font-semibold text-brand hover:underline"
                    >
                      Đặt lại bộ lọc ✕
                    </button>
                  )}
                </div>
              </div>

              {/* Danh sách tin đã lưu */}
              {totalItems === 0 ? (
                <div className="rounded-2xl border-2 border-dashed border-rule bg-white p-8 text-center">
                  <p className="font-semibold text-ink">Không tìm thấy tin đã lưu phù hợp</p>
                  <p className="mt-1 text-sm text-ink-soft">
                    Hãy thử thay đổi từ khóa tìm kiếm hoặc mức lọc lương/ngành nghề.
                  </p>
                  <button
                    type="button"
                    onClick={handleResetFilters}
                    className="mt-3 inline-block rounded-full bg-snow px-4 py-2 text-xs font-semibold text-brand hover:bg-sky"
                  >
                    Xóa bộ lọc
                  </button>
                </div>
              ) : (
                <ul aria-label="Danh sách việc làm đã lưu" className="grid gap-4 md:grid-cols-2">
                  {paginatedJobs.map((j) => {
                    const savedStatus = (j.jobStatus || "").toUpperCase()
                    const isSavedUnavailable =
                      j.isExpired ||
                      savedStatus !== "OPEN" ||
                      Boolean(j.isHidden) ||
                      j.isAvailable === false
                    const unavailableText =
                      j.isExpired || savedStatus === "EXPIRED"
                        ? "Tin đã hết hạn"
                        : savedStatus !== "OPEN"
                          ? "Tin đã đóng tuyển"
                          : "Tin đang tạm ẩn / ngừng hiển thị"
                    return (
                      <li key={j.jobId} className="relative flex flex-col justify-between">
                        <JobCard j={{ ...j, salaryDisplay: formatSavedSalary(j) }} />
                        <div className="mt-2 flex items-center justify-between px-3">
                          <button
                            type="button"
                            onClick={() => actions.toggleSave(Number(j.jobId), true)}
                            className="text-xs font-semibold text-danger hover:underline"
                          >
                            ✕ Bỏ lưu việc này
                          </button>
                          {isSavedUnavailable ? (
                            <span className="text-xs font-medium text-ink-soft">
                              {unavailableText}
                            </span>
                          ) : (
                            <a
                              href={`/job/${j.jobId}`}
                              className="text-xs font-semibold text-brand hover:underline"
                            >
                              Ứng tuyển ngay →
                            </a>
                          )}
                        </div>
                      </li>
                    )
                  })}
                </ul>
              )}

              {/* Phân trang UI (Pagination Controls) */}
              {savedTotalPages > 1 && (
                <nav
                  aria-label="Phân trang tin đã lưu"
                  className="mt-6 flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4 text-sm"
                >
                  <p className="text-xs text-ink-soft">
                    Trang <strong>{visibleSavedPage}</strong> trên <strong>{savedTotalPages}</strong>
                  </p>
                  <div className="flex items-center gap-1.5">
                    <button
                      type="button"
                      disabled={visibleSavedPage <= 1}
                      onClick={() => setCurrentPage(visibleSavedPage - 1)}
                      className="rounded-lg border border-rule px-3 py-1.5 text-xs font-semibold text-ink transition-colors hover:bg-mist disabled:cursor-not-allowed disabled:opacity-40"
                    >
                      ← Trước
                    </button>
                    {Array.from({ length: savedTotalPages }, (_, i) => i + 1).map((p) => {
                      const isCurrent = p === visibleSavedPage
                      return (
                        <button
                          key={p}
                          type="button"
                          aria-current={isCurrent ? "page" : undefined}
                          onClick={() => setCurrentPage(p)}
                          className={`size-8 rounded-lg text-xs font-bold transition-all ${
                            isCurrent
                              ? "bg-brand text-white shadow-sm"
                              : "border border-rule text-ink hover:bg-mist"
                          }`}
                        >
                          {p}
                        </button>
                      )
                    })}
                    <button
                      type="button"
                      disabled={visibleSavedPage >= savedTotalPages}
                      onClick={() => setCurrentPage(visibleSavedPage + 1)}
                      className="rounded-lg border border-rule px-3 py-1.5 text-xs font-semibold text-ink transition-colors hover:bg-mist disabled:cursor-not-allowed disabled:opacity-40"
                    >
                      Sau →
                    </button>
                  </div>
                </nav>
              )}
            </div>
          )}
        </div>
      )}

      {/* 09.02 — Application Detail Modal */}
      {selectedAppId !== null && (
        <Modal title="Chi tiết đơn ứng tuyển" className="max-w-2xl p-4! sm:p-7!" onClose={closeDetailModal}>
          {loadingDetail ? (
            <div className="py-8 text-center">
              <p className="font-display text-base font-semibold text-navy">
                Đang tải chi tiết đơn #{selectedAppId}...
              </p>
              <p className="mt-1 text-sm text-ink-soft">Vui lòng chờ trong giây lát.</p>
            </div>
          ) : detailError ? (
            <div role="alert" className="rounded-2xl bg-danger/10 p-4 text-sm text-danger">
              <p className="font-semibold">{detailError}</p>
              <div className="mt-3 flex justify-end gap-2">
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => void loadDetail(selectedAppId)}
                  className="!px-4 !py-1.5 text-xs"
                >
                  Thử lại
                </Button>
              </div>
            </div>
          ) : detail ? (
            <div className="space-y-4">
              <div className="rounded-2xl border border-rule bg-snow/80 px-4 py-3.5 sm:px-5">
                <div className="grid grid-cols-[auto_minmax(0,1fr)] items-start gap-x-3 gap-y-2 sm:grid-cols-[auto_minmax(0,1fr)_auto]">
                  {detail.companyLogoUrl ? (
                    <img
                      src={detail.companyLogoUrl}
                      alt={detail.companyName}
                      className="size-12 shrink-0 rounded-2xl border border-rule object-cover"
                    />
                  ) : (
                    <span className="grid size-12 shrink-0 place-items-center rounded-2xl bg-sky font-display text-sm font-bold text-brand">
                      {initials(detail.companyName || "CJ")}
                    </span>
                  )}
                  <div className="min-w-0">
                    <a
                      href={`/job/${detail.jobId}`}
                      onClick={closeDetailModal}
                      className="block [overflow-wrap:anywhere] font-display text-lg leading-snug font-bold text-navy hover:text-brand"
                    >
                      {detail.jobTitle}
                    </a>
                    <p className="mt-0.5 [overflow-wrap:anywhere] text-sm text-ink-soft">
                      {detail.companyName}
                      {detail.companyWebsiteUrl && (
                        <>
                          {" · "}
                          <a
                            href={detail.companyWebsiteUrl}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="font-medium text-brand hover:underline"
                          >
                            Website ↗
                          </a>
                        </>
                      )}
                    </p>
                  </div>
                  <span className={`col-start-2 justify-self-start whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold sm:col-start-3 ${APPLICATION_STATUS_META[detail.status].badgeClass}`}>
                    {APPLICATION_STATUS_META[detail.status].label}
                  </span>
                </div>
                <p className="mt-3 border-t border-rule/70 pt-2.5 text-sm leading-relaxed text-ink-soft">
                  {APPLICATION_STATUS_META[detail.status].description}
                </p>
              </div>

              <RecruiterContactLinks contact={detail.recruiterContact} />
              {canViewRecruiterContact(detail.status) && !detail.recruiterContact && (
                <p className="rounded-xl border border-rule px-4 py-3 text-sm text-ink-soft">
                  Nhà tuyển dụng chưa bổ sung thông tin liên lạc.
                </p>
              )}

              {detail.status === "OFFERED" && detail.offerExpiresAtUtc && (
                <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-butter px-4 py-3 text-xs font-semibold text-[#8a6a00]">
                  <div>
                    <p>{formatOfferRemainingVi(detail.offerExpiresAtUtc, nowTickMs)}</p>
                    <p className="mt-0.5 font-normal">
                      Hạn chót phản hồi: {formatOfferDeadlineVi(detail.offerExpiresAtUtc)}
                    </p>
                  </div>
                  <Button
                    type="button"
                    onClick={() => openOfferModal(detail.id)}
                    className="!px-4 !py-1.5 text-xs"
                  >
                    Xem lời mời →
                  </Button>
                </div>
              )}

              <section className="rounded-2xl border border-rule px-4 py-3.5 sm:px-5">
                <h3 className="text-sm font-bold text-navy">Thông tin công việc</h3>
                <dl className="mt-3 grid gap-3 text-sm sm:grid-cols-2">
                  <div className="rounded-xl bg-snow px-3 py-2.5">
                    <dt className="text-xs text-ink-soft">Lịch / hình thức làm việc</dt>
                    <dd className="mt-1 font-semibold text-navy">{formatWorkSummary(detail)}</dd>
                  </div>
                  <div className="rounded-xl bg-snow px-3 py-2.5">
                    <dt className="text-xs text-ink-soft">Mức lương</dt>
                    <dd className="mt-1 font-semibold text-navy">{formatShiftSalaryVi(detail.salary, detail.salaryType)}</dd>
                  </div>
                  <div className="px-3 sm:col-span-2">
                    <dt className="text-xs text-ink-soft">Địa điểm làm việc</dt>
                    <dd className="mt-1 [overflow-wrap:anywhere] font-medium text-ink">{detail.address || "—"}</dd>
                  </div>
                </dl>
              </section>

              <section className="rounded-2xl border border-rule px-4 py-3.5 sm:px-5">
                <h3 className="mb-3 text-sm font-bold text-navy">Mốc ứng tuyển</h3>
                <dl className="grid gap-x-4 gap-y-3 text-sm sm:grid-cols-2">
                  <div>
                    <dt className="text-xs text-ink-soft">Nộp hồ sơ lúc</dt>
                    <dd className="mt-0.5 font-medium">{formatUtcDateTimeVi(detail.appliedAtUtc)}</dd>
                  </div>
                  <div>
                    <dt className="text-xs text-ink-soft">Cập nhật lần cuối</dt>
                    <dd className="mt-0.5 font-medium">{formatUtcDateTimeVi(detail.updatedAtUtc)}</dd>
                  </div>
                  {detail.confirmedAtUtc && (
                    <div>
                      <dt className="text-xs text-ink-soft">Chốt ca lúc</dt>
                      <dd className="mt-0.5 font-medium">
                        {formatUtcDateTimeVi(detail.confirmedAtUtc)}
                      </dd>
                    </div>
                  )}
                  {detail.completedAtUtc && (
                    <div>
                      <dt className="text-xs text-ink-soft">Hoàn thành lúc</dt>
                      <dd className="mt-0.5 font-medium">
                        {formatUtcDateTimeVi(detail.completedAtUtc)}
                      </dd>
                    </div>
                  )}
                </dl>
                {detail.status === "COMPLETED" &&
                  (detail.isRemote || normalizeJobType(detail.jobType) === 3) && (
                    <div className="mt-3 flex flex-wrap items-center justify-between gap-2 rounded-xl border border-amber-200/80 bg-amber-50/70 px-3.5 py-2.5 text-xs">
                      <span className="text-amber-950/90">
                        Công việc Dự án / Freelance / Online áp dụng đánh giá sao từ nhà tuyển dụng.
                      </span>
                      <button
                        type="button"
                        onClick={() => {
                          setSelectedAppId(null)
                          navigate("/me?tab=reviews")
                        }}
                        className="font-semibold text-brand hover:underline cursor-pointer"
                      >
                        Xem đánh giá &amp; Uy tín →
                      </button>
                    </div>
                  )}
              </section>

              {/* Cover Note */}
              <div>
                <h3 className="text-sm font-bold text-navy">
                  Lời nhắn gửi nhà tuyển dụng
                </h3>
                <p className="mt-1.5 rounded-xl bg-snow px-4 py-3 text-sm leading-relaxed whitespace-pre-line text-ink">
                  {detail.coverNote ? detail.coverNote : "Không có lời nhắn đính kèm."}
                </p>
              </div>

              {/* CV Snapshot Section (UC-28, BR-34) */}
              <div className="rounded-2xl border border-rule p-4">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <div>
                    <h3 className="text-sm font-bold text-navy">CV đã nộp cùng đơn</h3>
                    <p className="text-xs text-ink-soft">
                      {detail.hasCvSnapshot
                        ? "Bản chụp CV tại thời điểm ứng tuyển được lưu bất biến cho đơn này."
                        : "Đơn ứng tuyển này được gửi không đính kèm tệp CV."}
                    </p>
                  </div>
                  {detail.hasCvSnapshot && (
                    <div className="flex flex-wrap items-center gap-2">
                      <Button
                        type="button"
                        variant="ghost"
                        disabled={openingCvAction !== null}
                        onClick={() => void handleOpenCvSnapshot(detail.id, false)}
                        className="!px-4 !py-1.5 text-xs"
                      >
                        {openingCvAction === "view" ? "Đang mở..." : "Xem CV"}
                      </Button>
                      <Button
                        type="button"
                        variant="primary"
                        disabled={openingCvAction !== null}
                        onClick={() => void handleOpenCvSnapshot(detail.id, true)}
                        className="!px-4 !py-1.5 text-xs"
                      >
                        {openingCvAction === "download" ? "Đang tải..." : "Tải xuống"}
                      </Button>
                    </div>
                  )}
                </div>
                {cvAccessError && (
                  <p role="alert" className="mt-2 text-xs font-medium text-danger">
                    {cvAccessError}
                  </p>
                )}
              </div>

              {/* AI Screening & Criteria Evaluation */}
              {(detail.aiScreeningStatus || detail.criteriaResults.length > 0) && (
                <div>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <h3 className="text-xs font-semibold uppercase tracking-[0.12em] text-ink-soft">
                      Đối chiếu tiêu chí tuyển dụng
                    </h3>
                    {detail.aiScreeningStatus && (
                      <span
                        className={`rounded-full px-2.5 py-0.5 text-[11px] font-bold ${AI_SCREENING_STATUS_META[detail.aiScreeningStatus].badgeClass}`}
                      >
                        {AI_SCREENING_STATUS_META[detail.aiScreeningStatus].label}
                      </span>
                    )}
                  </div>
                  {detail.criteriaResults.length > 0 ? (
                    <ul className="mt-2 space-y-2">
                      {detail.criteriaResults.map((c) => {
                        const matchMeta = CRITERIA_MATCH_STATUS_META[c.matchStatus]
                        return (
                          <li
                            key={c.criterionId}
                            className="flex flex-wrap items-center justify-between gap-2 rounded-2xl bg-snow px-3.5 py-2.5 text-sm"
                          >
                            <span className="font-medium text-ink">{c.criterionName}</span>
                            <span
                              className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${matchMeta.badgeClass}`}
                            >
                              {matchMeta.label}
                            </span>
                          </li>
                        )
                      })}
                    </ul>
                  ) : (
                    <p className="mt-1.5 text-xs text-ink-soft">
                      Chưa có kết quả đánh giá chi tiết từng tiêu chí.
                    </p>
                  )}
                </div>
              )}

              {/* Status History Timeline */}
              {detail.statusHistory.length > 0 && (
                <div>
                  <h3 className="text-xs font-semibold uppercase tracking-[0.12em] text-ink-soft">
                    Lịch sử cập nhật trạng thái
                  </h3>
                  <ol className="mt-2.5 space-y-2.5 border-l-2 border-rule pl-4">
                    {detail.statusHistory.map((h) => {
                      const newMeta = APPLICATION_STATUS_META[h.newStatus]
                      const reasonText = formatStatusReasonVi(h.reasonCode)
                      return (
                        <li key={h.id} className="text-xs">
                          <div className="flex flex-wrap items-center gap-2">
                            <span
                              className={`rounded-full px-2.5 py-0.5 font-bold ${newMeta.badgeClass}`}
                            >
                              {newMeta.label}
                            </span>
                            <span className="text-ink-soft">
                              {formatUtcDateTimeVi(h.createdAtUtc)}
                            </span>
                          </div>
                          {reasonText && <p className="mt-1 text-ink-soft">{reasonText}</p>}
                        </li>
                      )
                    })}
                  </ol>
                </div>
              )}

              {/* Modal Footer Actions */}
              <div className="flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4">
                <a
                  href={`/job/${detail.jobId}`}
                  onClick={closeDetailModal}
                  className="text-sm font-semibold text-brand hover:underline"
                >
                  Xem tin tuyển dụng →
                </a>
                <div className="flex items-center gap-2">
                  {detail.status === "OFFERED" && (
                    <Button
                      type="button"
                      onClick={() => openOfferModal(detail.id)}
                      className="!px-4 !py-2 text-xs"
                    >
                      Xem lời mời
                    </Button>
                  )}
                  {canWithdrawApplication(detail.status) && (
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={withdrawing}
                      onClick={() => promptWithdraw(detail)}
                      className="!border-danger/30 !px-4 !py-2 text-xs !text-danger hover:!border-danger"
                    >
                      Rút hồ sơ
                    </Button>
                  )}
                  <Button
                    type="button"
                    variant="ghost"
                    onClick={closeDetailModal}
                    className="!px-5 !py-2 text-xs"
                  >
                    Đóng
                  </Button>
                </div>
              </div>
            </div>
          ) : null}
        </Modal>
      )}

      {/* 11.02 & 11.03 — Offer Detail, Conflict Impact & Response Modal */}
      {selectedOfferId !== null && (
        <Modal title="Chi tiết lời mời nhận ca & Kiểm tra trùng lịch" onClose={closeOfferModal}>
          {loadingOfferDetail && !offerDetail ? (
            <div className="py-8 text-center">
              <p className="font-display text-base font-semibold text-navy">
                Đang tải chi tiết lời mời #{selectedOfferId} và kiểm tra xung đột lịch...
              </p>
              <p className="mt-1 text-sm text-ink-soft">Vui lòng chờ trong giây lát.</p>
            </div>
          ) : offerDetailError && !offerDetail ? (
            <div role="alert" className="rounded-2xl bg-danger/10 p-4 text-sm text-danger">
              <p className="font-semibold">{offerDetailError}</p>
              <div className="mt-3 flex justify-end gap-2">
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => void loadOfferDetail(selectedOfferId)}
                  className="!px-4 !py-1.5 text-xs"
                >
                  Thử lại
                </Button>
              </div>
            </div>
          ) : offerDetail ? (
            <div className="space-y-5">
              {/* Header */}
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0">
                  <a
                    href={`/job/${offerDetail.jobId}`}
                    onClick={closeOfferModal}
                    className="block font-display text-lg font-bold text-navy hover:text-brand"
                  >
                    {offerDetail.jobTitle || `Tin tuyển dụng #${offerDetail.jobId}`}
                  </a>
                  <p className="mt-0.5 text-sm font-medium text-ink-soft">
                    {offerDetail.companyName}
                  </p>
                </div>
                <span
                  className={`whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${APPLICATION_STATUS_META[offerDetail.status].badgeClass}`}
                >
                  {APPLICATION_STATUS_META[offerDetail.status].label}
                </span>
              </div>

              {pairContext && pairContext.applicationId === offerDetail.applicationId && (
                <PairOfferNotice
                  context={pairContext}
                  status={offerDetail.status}
                  canConfirm={liveOfferWindow.canConfirm}
                  canDecline={liveOfferWindow.canDecline}
                  busy={offerActionType !== null || loadingOfferDetail}
                  onConfirm={() => void handleConfirmOffer()}
                  onDecline={() => {
                    setOfferActionError("")
                    setConfirmingDecline(true)
                  }}
                  onClose={closeOfferModal}
                  onFindAnotherSecondShift={() => openOfferJourney(offerDetail, true)}
                  onReplan={() => openOfferJourney(offerDetail, false)}
                />
              )}

              {/* Deadline & Terms Banner */}
              {!offerDetail.hasValidOfferTerms ? (
                <div
                  role="alert"
                  className="rounded-2xl bg-peach px-4 py-3 text-xs font-semibold text-[#a24b00]"
                >
                  Điều khoản thời hạn của lời mời này không hợp lệ hoặc cần được đồng bộ lại.
                </div>
              ) : offerDetail.effectiveDeadlineUtc ? (
                <div
                  className={`rounded-2xl px-4 py-3 text-xs font-semibold ${
                    liveOfferWindow.isExpired
                      ? "bg-peach text-[#a24b00]"
                      : offerDetail.status === "OFFERED"
                        ? "bg-butter text-[#8a6a00]"
                        : "bg-sky/70 text-ink-soft"
                  }`}
                >
                  {offerDetail.status === "OFFERED" && (
                    <p>
                      {liveOfferWindow.isExpired
                        ? "Lời mời nhận ca đã hết thời hạn phản hồi"
                        : liveOfferWindow.canConfirm && liveOfferWindow.countdownText}
                    </p>
                  )}
                  {offerDetail.status === "OFFERED" && liveOfferWindow.notice && (
                    <p role="status">{liveOfferWindow.notice}</p>
                  )}
                  {(liveOfferWindow.canConfirm || offerDetail.status !== "OFFERED") && (
                    <p className="mt-0.5 font-normal">
                      Hạn phản hồi: {formatOfferDeadlineVi(offerDetail.effectiveDeadlineUtc)}
                    </p>
                  )}
                </div>
              ) : null}

              {/* Shift Facts */}
              <dl className="grid gap-3 rounded-2xl bg-snow p-4 text-sm sm:grid-cols-2">
                <div>
                  <dt className="text-xs text-ink-soft">Lịch / hình thức làm việc</dt>
                  <dd className="mt-0.5 font-semibold text-navy">
                    {formatWorkSummary(offerDetail)}
                  </dd>
                </div>
                <div>
                  <dt className="text-xs text-ink-soft">Mã đơn ứng tuyển</dt>
                  <dd className="mt-0.5 font-semibold text-navy">#{offerDetail.applicationId}</dd>
                </div>
                <div className="sm:col-span-2">
                  <dt className="text-xs text-ink-soft">Địa điểm làm việc</dt>
                  <dd className="mt-0.5 font-medium text-ink">{offerDetail.address || "—"}</dd>
                </div>
              </dl>

              {/* Blocking Confirmed Applications Alert (11.02) */}
              {liveOfferWindow.canDecline && offerDetail.impact.blockingConfirmedApplications.length > 0 && (
                <div
                  role="alert"
                  className="rounded-2xl border border-danger/30 bg-danger/10 p-4 text-sm text-danger"
                >
                  <h3 className="font-display text-sm font-bold">
                    Không thể xác nhận do trùng ca làm việc đã chốt (
                    {offerDetail.impact.blockingConfirmedApplications.length} ca)
                  </h3>
                  <p className="mt-1 text-xs leading-relaxed">
                    Khung giờ của lời mời này bị chồng lấn với ca làm việc bạn đã xác nhận trước đó.
                    Bạn chỉ có thể từ chối lời mời này:
                  </p>
                  <ul className="mt-2.5 space-y-2">
                    {offerDetail.impact.blockingConfirmedApplications.map((b) => (
                      <li
                        key={b.applicationId}
                        className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-white/90 px-3 py-2 text-xs text-ink"
                      >
                        <div>
                          <span className="font-bold text-navy">
                            #{b.applicationId} · {b.jobTitle}
                          </span>{" "}
                          <span className="text-ink-soft">({b.companyName})</span>
                          <p className="mt-0.5 text-ink-soft">
                            {formatWorkSummary(b)}
                          </p>
                        </div>
                        <span
                          className={`rounded-full px-2.5 py-0.5 font-bold ${APPLICATION_STATUS_META[b.status].badgeClass}`}
                        >
                          {APPLICATION_STATUS_META[b.status].label}
                        </span>
                      </li>
                    ))}
                  </ul>
                </div>
              )}

              {/* Affected Overlapping Applications Preview (11.02 & 11.05) */}
              {liveOfferWindow.canConfirm && <div>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h3 className="text-xs font-semibold uppercase tracking-[0.12em] text-ink-soft">
                    Đánh giá tác động trùng lịch ca làm việc
                  </h3>
                  {loadingOfferDetail && (
                    <span className="text-xs font-medium text-brand">Đang cập nhật...</span>
                  )}
                </div>

                {offerImpactReloadedNotice && (
                  <p
                    role="status"
                    className="mt-2 rounded-2xl bg-sky px-3.5 py-2.5 text-xs font-semibold text-brand"
                  >
                    {offerImpactReloadedNotice}
                  </p>
                )}

                {offerDetail.impact.affectedApplications.length > 0 ? (
                  <div className="mt-2 rounded-2xl border border-[#e0b800] bg-butter/60 p-4">
                    <p className="text-xs font-bold text-[#8a6a00]">
                      Có {offerDetail.impact.affectedApplications.length} đơn ứng tuyển / lời mời
                      khác trùng khung giờ với ca này:
                    </p>
                    <p className="mt-1 text-xs leading-relaxed text-ink-soft">
                      Nếu bạn xác nhận nhận ca này, hệ thống sẽ tự động cập nhật trạng thái các đơn
                      trùng giờ bên dưới trong cùng một giao dịch:
                    </p>
                    <ul className="mt-3 space-y-2">
                      {offerDetail.impact.affectedApplications.map((aff) => {
                        const currentMeta = APPLICATION_STATUS_META[aff.status]
                        const targetStatus =
                          aff.resultingStatus ??
                          (aff.status === "PENDING" ? "WITHDRAWN" : "CANCELLED_CONFLICT")
                        const nextMeta = APPLICATION_STATUS_META[targetStatus]

                        return (
                          <li
                            key={aff.applicationId}
                            className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-white px-3.5 py-2.5 text-xs shadow-sm"
                          >
                            <div className="min-w-0">
                              <p className="font-bold text-navy">
                                #{aff.applicationId} · {aff.jobTitle}
                              </p>
                              <p className="mt-0.5 text-ink-soft">
                                {aff.companyName} ·{" "}
                                {formatWorkSummary(aff)}
                              </p>
                            </div>
                            <div className="flex flex-wrap items-center gap-1.5">
                              <span
                                className={`rounded-full px-2.5 py-0.5 font-bold ${currentMeta.badgeClass}`}
                              >
                                {currentMeta.shortLabel}
                              </span>
                              <span className="font-bold text-ink-soft">→</span>
                              <span
                                className={`rounded-full px-2.5 py-0.5 font-bold ${nextMeta.badgeClass}`}
                              >
                                {nextMeta.label}
                              </span>
                            </div>
                          </li>
                        )
                      })}
                    </ul>

                    {liveOfferWindow.canConfirm && (
                      <label
                        className={`mt-3.5 flex items-start gap-2.5 rounded-xl bg-white/90 p-3 text-xs font-medium text-navy ${
                          loadingOfferDetail || offerActionType !== null
                            ? "cursor-not-allowed opacity-60"
                            : "cursor-pointer"
                        }`}
                      >
                        <input
                          type="checkbox"
                          disabled={loadingOfferDetail || offerActionType !== null}
                          checked={isOfferImpactAcknowledged}
                          onChange={(e) => {
                            if (loadingOfferDetail || offerActionType !== null) return
                            setAcknowledgedImpactVersion(
                              e.target.checked && currentOfferImpactVersion
                                ? currentOfferImpactVersion
                                : null,
                            )
                            if (e.target.checked) setOfferActionError("")
                          }}
                          className="mt-0.5 size-4 shrink-0 accent-brand"
                        />
                        <span>
                          Tôi đã kiểm tra danh sách trên và đồng ý để hệ thống tự động rút/hủy{" "}
                          <strong>{offerDetail.impact.affectedApplications.length}</strong> đơn
                          trùng khung giờ khi xác nhận nhận ca này.
                        </span>
                      </label>
                    )}
                  </div>
                ) : (
                  <div className="mt-2 rounded-2xl bg-mint/60 px-4 py-3 text-xs font-semibold text-[#12793a]">
                    Không có đơn ứng tuyển đang chờ duyệt hay lời mời nhận ca nào khác bị trùng
                    khung giờ với ca làm việc này.
                  </div>
                )}
              </div>}

              {offerDetail.status === "OFFERED" && offerDetail.jobRecurringShiftId && offerDetail.recurringDaysOfWeek &&
                offerDetail.recurringEndDate && (
                <WeeklyOfferCommitment
                  daysOfWeek={offerDetail.recurringDaysOfWeek}
                  endDate={offerDetail.recurringEndDate}
                  startTime={offerDetail.startTime}
                  endTime={offerDetail.endTime}
                  onReplan={() => navigate(buildJourneyLink(offerDetail.jobId, `recurring:${offerDetail.jobRecurringShiftId}`))}
                />
              )}

              <div ref={offerPromptRef} className="!mt-0" />

              {offerActionError && (
                <div
                  role="alert"
                  className="rounded-2xl bg-danger/10 px-4 py-3 text-xs font-semibold text-danger"
                >
                  {offerActionError}
                </div>
              )}

              {/* Decline Inline Confirmation Prompt */}
              {confirmingDecline && liveOfferWindow.canDecline && (
                <div className="rounded-2xl border border-danger/30 bg-danger/5 p-4">
                  <p className="text-xs font-bold text-navy">
                    Bạn có chắc chắn muốn từ chối lời mời nhận ca này?
                  </p>
                  <p className="mt-1 text-xs text-ink-soft">
                    Sau khi từ chối, lời mời sẽ chuyển sang trạng thái{" "}
                    <strong>Đã từ chối lời mời</strong> và suất làm việc sẽ được nhường cho ứng viên
                    khác.
                  </p>
                  {pairContext?.pairs.some((item) => !item.isPrimary) && (
                    <p className="mt-1 text-xs font-semibold text-navy">
                      Bạn sẽ không ứng tuyển lại được đúng ca này. Đơn ca 1 không bị ảnh hưởng.
                    </p>
                  )}
                  <div className="mt-3 flex justify-end gap-2">
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={offerActionType !== null || loadingOfferDetail}
                      onClick={() => setConfirmingDecline(false)}
                      className="!px-4 !py-1.5 text-xs"
                    >
                      Quay lại
                    </Button>
                    <Button
                      type="button"
                      disabled={offerActionType !== null || loadingOfferDetail}
                      onClick={() => void handleDeclineOffer()}
                      className="!bg-danger !px-4 !py-1.5 text-xs !text-white hover:!bg-danger/90"
                    >
                      {offerActionType === "decline" ? "Đang từ chối..." : "Xác nhận từ chối"}
                    </Button>
                  </div>
                </div>
              )}

              {/* Modal Footer Actions (11.03) */}
              <div className="flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4">
                <button
                  type="button"
                  disabled={offerActionType !== null}
                  onClick={() => openDetailModal(offerDetail.applicationId)}
                  className="text-xs font-semibold text-brand hover:underline disabled:opacity-50"
                >
                  Xem hồ sơ ứng tuyển & CV đã nộp →
                </button>
                <div className="flex flex-wrap items-center gap-2">
                  {liveOfferWindow.canDecline && !confirmingDecline && (
                    <Button
                      type="button"
                      variant="ghost"
                      disabled={offerActionType !== null || loadingOfferDetail}
                      onClick={() => {
                        setOfferActionError("")
                        setConfirmingDecline(true)
                      }}
                      className="!border-danger/30 !px-4 !py-2 text-xs !text-danger hover:!border-danger"
                    >
                      Từ chối lời mời
                    </Button>
                  )}
                  {liveOfferWindow.canConfirm && (
                    <Button
                      type="button"
                      disabled={offerActionType !== null || loadingOfferDetail}
                      onClick={() => void handleConfirmOffer()}
                      className="!px-5 !py-2 text-xs"
                    >
                      {offerActionType === "confirm"
                        ? "Đang xác nhận..."
                        : "Xác nhận nhận ca"}
                    </Button>
                  )}
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={offerActionType !== null}
                    onClick={closeOfferModal}
                    className="!px-4 !py-2 text-xs"
                  >
                    Đóng
                  </Button>
                </div>
              </div>
            </div>
          ) : null}
        </Modal>
      )}

      {/* 09.04 — Withdraw Confirmation Modal */}
      {withdrawTarget !== null && (
        <Modal title="Rút hồ sơ ứng tuyển" onClose={closeWithdrawModal}>
          <p className="text-sm leading-relaxed text-ink-soft">
            Bạn có chắc chắn muốn rút đơn ứng tuyển cho vị trí{" "}
            <strong className="text-navy">{withdrawTarget.jobTitle}</strong> tại{" "}
            <strong className="text-navy">{withdrawTarget.companyName}</strong> ({" "}
            <strong className="text-navy">
              {formatWorkSummary(withdrawTarget)}
            </strong>
            )?
          </p>
          <p className="mt-2 text-xs text-ink-soft">
            Sau khi rút, đơn ứng tuyển sẽ chuyển sang trạng thái <strong>Đã rút hồ sơ</strong> và
            nhà tuyển dụng sẽ không còn tiếp tục xét duyệt đơn này.{" "}
            <strong>{formatWithdrawalWarning(withdrawTarget)}</strong>
          </p>
          {withdrawError && (
            <p
              role="alert"
              className="mt-3 rounded-2xl bg-danger/10 px-3.5 py-2.5 text-xs font-medium text-danger"
            >
              {withdrawError}
            </p>
          )}
          <div className="mt-6 flex justify-end gap-3">
            <Button
              type="button"
              variant="ghost"
              disabled={withdrawing}
              onClick={closeWithdrawModal}
            >
              Giữ lại
            </Button>
            <Button type="button" disabled={withdrawing} onClick={() => void confirmWithdraw()}>
              {withdrawing ? "Đang xử lý..." : "Xác nhận rút"}
            </Button>
          </div>
        </Modal>
      )}
    </SeekerShell>
  )
}
