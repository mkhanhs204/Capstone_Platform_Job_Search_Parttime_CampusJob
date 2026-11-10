import { useCallback, useEffect, useRef, useState } from "react"
import { actions } from "../../store"
import {
  getErrorMessage,
  workExperiencesApi,
  type WorkExperienceDto,
} from "../../api"

export default function useWorkExperiences(
  ownerId: string | undefined,
  enabled: boolean,
) {
  const token = localStorage.getItem("cjs_access_token")
  const key = `${ownerId ?? ""}:${token ?? ""}:${enabled}`
  const generation = useRef(0)
  const busyRef = useRef<symbol | null>(null)
  const loadRequest = useRef(0)
  const [state, setState] = useState<{
    key: string
    items: WorkExperienceDto[]
    loading: boolean
    busy: boolean
    ready: boolean
    error: string
  }>({
    key: "",
    items: [],
    loading: true,
    busy: false,
    ready: false,
    error: "",
  })
  const latestKey = useRef(key)
  latestKey.current = key
  const current = useCallback(
    (stamp: number) =>
      generation.current === stamp &&
      latestKey.current === key &&
      !!ownerId &&
      actions.isCurrentUser(ownerId) &&
      !!localStorage.getItem("cjs_access_token"),
    [key, ownerId],
  )
  const reload = useCallback(
    async (stamp: number) => {
      if (!current(stamp)) return false
      const request = ++loadRequest.current
      const latest = () => current(stamp) && request === loadRequest.current
      setState((s) => ({ ...s, key, loading: true, ready: false }))
      try {
        const items = await workExperiencesApi.list()
        if (!latest()) return false
        setState((s) => ({ ...s, key, items, loading: false, ready: true }))
        return true
      } catch (error) {
        if (latest())
          setState((s) => ({
            ...s,
            key,
            items: [],
            loading: false,
            ready: false,
            error: getErrorMessage(error),
          }))
        return false
      }
    },
    [current, key],
  )
  useEffect(() => {
    const stamp = ++generation.current
    busyRef.current = null
    setState({
      key,
      items: [],
      loading: enabled,
      busy: false,
      ready: false,
      error: "",
    })
    if (enabled && ownerId && token) void reload(stamp)
    return () => {
      generation.current++
    }
  }, [key, enabled, ownerId, token, reload])

  const mutate = async (
    operation: () => Promise<unknown>,
  ): Promise<"saved" | "conflict" | "failed"> => {
    const stamp = generation.current
    if (
      busyRef.current ||
      !enabled ||
      !state.ready ||
      state.key !== key ||
      !current(stamp)
    )
      return "failed"
    const mutation = Symbol()
    busyRef.current = mutation
    setState((s) => ({ ...s, busy: true, error: "" }))
    try {
      await operation()
      if (!current(stamp)) return "failed"
      await reload(stamp)
      return "saved"
    } catch (error: any) {
      if (!current(stamp)) return "failed"
      const conflict =
        error?.response?.status === 409 || error?.response?.status === 404
      // Reconcile timeouts and competing tabs before enabling another write.
      const refreshed = await reload(stamp)
      if (current(stamp) && refreshed)
        setState((s) => ({
          ...s,
          error: conflict
            ? "Dữ liệu đã thay đổi. Danh sách đã được tải lại; hãy mở lại kinh nghiệm để thực hiện tiếp."
            : getErrorMessage(error),
        }))
      return conflict ? "conflict" : "failed"
    } finally {
      if (busyRef.current === mutation) busyRef.current = null
      if (current(stamp)) setState((s) => ({ ...s, busy: false }))
    }
  }
  const visible = state.key === key && enabled
  return {
    items: visible ? state.items : [],
    loading: !visible || state.loading,
    busy: visible && state.busy,
    ready: visible && state.ready,
    error: visible ? state.error : "",
    mutate,
    retry: () => {
      if (!busyRef.current) {
        setState((s) => ({ ...s, error: "" }))
        void reload(generation.current)
      }
    },
  }
}
export type WorkExperienceModel = ReturnType<typeof useWorkExperiences>
