import { useEffect, useState } from "react"
import { shiftPairsApi, type OfferPairContextDto } from "../../api/shiftPairs"

/** Cặp ca của lời mời đang mở, tải song song với chi tiết. Lỗi thì coi như không có cặp. */
export function usePairContext(applicationId: number | null): OfferPairContextDto | null {
  const [context, setContext] = useState<OfferPairContextDto | null>(null)

  useEffect(() => {
    setContext(null)
    if (applicationId === null) return
    const controller = new AbortController()
    shiftPairsApi
      .getPairContext(applicationId, controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) setContext(data)
      })
      .catch(() => {})
    return () => controller.abort()
  }, [applicationId])

  return context?.applicationId === applicationId ? context : null
}
