import { useEffect, useLayoutEffect } from "react"

const useIsomorphicLayoutEffect = typeof window !== "undefined" ? useLayoutEffect : useEffect

let lockCount = 0
let savedOverflow = ""
let savedPaddingRight = ""

/**
 * Locks viewport scrolling while a modal or drawer is open without causing
 * horizontal scrollbar-disappearance shift or breaking `position: sticky`
 * ancestors (such as Admin/Manager sidebars and sticky headers).
 *
 * Reference-counted so nested overlays can mount and unmount safely.
 */
export function lockBodyScroll(): () => void {
  if (typeof document === "undefined" || typeof window === "undefined") {
    return () => {}
  }

  if (lockCount === 0) {
    const body = document.body
    const docEl = document.documentElement
    const widthBefore = docEl.clientWidth

    savedOverflow = body.style.overflow
    savedPaddingRight = body.style.paddingRight

    const computedPaddingRight = Number.parseFloat(window.getComputedStyle(body).paddingRight) || 0
    body.style.overflow = "hidden"

    // Compensate for the exact viewport width delta after hiding the scrollbar
    // (works consistently across classic scrollbars, overlay scrollbars, and scrollbar-gutter).
    const widthDelta = docEl.clientWidth - widthBefore
    if (widthDelta > 0) {
      body.style.paddingRight = `${computedPaddingRight + widthDelta}px`
    }
  }

  lockCount += 1
  let released = false

  return () => {
    if (released) return
    released = true
    lockCount = Math.max(0, lockCount - 1)
    if (lockCount === 0) {
      document.body.style.overflow = savedOverflow
      document.body.style.paddingRight = savedPaddingRight
    }
  }
}

export function useBodyScrollLock(locked = true): void {
  useIsomorphicLayoutEffect(() => {
    if (!locked) return
    return lockBodyScroll()
  }, [locked])
}
