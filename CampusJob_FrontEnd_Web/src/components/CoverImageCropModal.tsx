import { useCallback, useEffect, useRef, useState } from "react"

export interface CoverImageCropModalProps {
  open: boolean
  imageSrc: string | null
  fileName?: string
  aspectRatio?: number
  onCancel: () => void
  onApply: (croppedFile: File) => void
}

const MIN_ZOOM = 1
const MAX_ZOOM = 3
const ZOOM_STEP = 0.01

function clamp(value: number, min: number, max: number): number {
  return Math.min(max, Math.max(min, value))
}

export default function CoverImageCropModal({
  open,
  imageSrc,
  fileName = "cover-image.jpg",
  aspectRatio = 16 / 9,
  onCancel,
  onApply,
}: CoverImageCropModalProps) {
  const stageRef = useRef<HTMLDivElement>(null)
  const imgRef = useRef<HTMLImageElement>(null)

  const [stageSize, setStageSize] = useState({ width: 560, height: 360 })
  const [naturalSize, setNaturalSize] = useState<{ width: number; height: number } | null>(null)
  const [zoom, setZoom] = useState(1)
  const [offset, setOffset] = useState({ x: 0, y: 0 })
  const [isDragging, setIsDragging] = useState(false)
  const [hasInteracted, setHasInteracted] = useState(false)
  const [saving, setSaving] = useState(false)
  const [exportError, setExportError] = useState("")

  const dragStartRef = useRef<{
    pointerId: number
    startX: number
    startY: number
    originX: number
    originY: number
  } | null>(null)

  // Reset state whenever a new image opens
  useEffect(() => {
    if (!open) return
    setZoom(1)
    setOffset({ x: 0, y: 0 })
    setNaturalSize(null)
    setHasInteracted(false)
    setExportError("")
    setSaving(false)
  }, [open, imageSrc])

  // Track stage container size for responsive exact 16:9 crop viewport
  useEffect(() => {
    if (!open || !stageRef.current) return
    const el = stageRef.current
    const updateSize = () => {
      const rect = el.getBoundingClientRect()
      if (rect.width > 0 && rect.height > 0) {
        setStageSize({ width: rect.width, height: rect.height })
      }
    }
    updateSize()
    const observer = new ResizeObserver(updateSize)
    observer.observe(el)
    return () => observer.disconnect()
  }, [open])

  // Compute crop box dimensions inside the stage with comfortable margin so overflowing image stays visible
  const paddingX = stageSize.width < 440 ? 24 : 48
  const paddingY = stageSize.height < 320 ? 24 : 44
  const availW = Math.max(180, stageSize.width - paddingX * 2)
  const availH = Math.max(120, stageSize.height - paddingY * 2)
  const cropWidth = Math.min(availW, availH * aspectRatio)
  const cropHeight = cropWidth / aspectRatio

  const baseScale = naturalSize
    ? Math.max(cropWidth / naturalSize.width, cropHeight / naturalSize.height)
    : 1
  const currentScale = baseScale * zoom
  const dispWidth = naturalSize ? naturalSize.width * currentScale : 0
  const dispHeight = naturalSize ? naturalSize.height * currentScale : 0

  const getBounds = useCallback(
    (z: number) => {
      if (!naturalSize) return { maxX: 0, maxY: 0 }
      const s = baseScale * z
      return {
        maxX: Math.max(0, (naturalSize.width * s - cropWidth) / 2),
        maxY: Math.max(0, (naturalSize.height * s - cropHeight) / 2),
      }
    },
    [naturalSize, baseScale, cropWidth, cropHeight]
  )

  const applyZoom = useCallback(
    (nextZoomRaw: number) => {
      const nextZoom = clamp(Number(nextZoomRaw.toFixed(3)), MIN_ZOOM, MAX_ZOOM)
      setZoom((prevZoom) => {
        const ratio = prevZoom > 0 ? nextZoom / prevZoom : 1
        const { maxX, maxY } = getBounds(nextZoom)
        setOffset((prev) => ({
          x: clamp(prev.x * ratio, -maxX, maxX),
          y: clamp(prev.y * ratio, -maxY, maxY),
        }))
        return nextZoom
      })
    },
    [getBounds]
  )

  // Keep offset clamped if stage resizes
  useEffect(() => {
    const { maxX, maxY } = getBounds(zoom)
    setOffset((prev) => ({
      x: clamp(prev.x, -maxX, maxX),
      y: clamp(prev.y, -maxY, maxY),
    }))
  }, [getBounds, zoom])

  // Keyboard support: Escape to cancel, Arrow keys to reposition image
  useEffect(() => {
    if (!open) return
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.preventDefault()
        onCancel()
        return
      }
      if (!naturalSize) return
      const step = e.shiftKey ? 20 : 8
      const { maxX, maxY } = getBounds(zoom)
      if (e.key === "ArrowLeft") {
        e.preventDefault()
        setHasInteracted(true)
        setOffset((prev) => ({ ...prev, x: clamp(prev.x - step, -maxX, maxX) }))
      } else if (e.key === "ArrowRight") {
        e.preventDefault()
        setHasInteracted(true)
        setOffset((prev) => ({ ...prev, x: clamp(prev.x + step, -maxX, maxX) }))
      } else if (e.key === "ArrowUp") {
        e.preventDefault()
        setHasInteracted(true)
        setOffset((prev) => ({ ...prev, y: clamp(prev.y - step, -maxY, maxY) }))
      } else if (e.key === "ArrowDown") {
        e.preventDefault()
        setHasInteracted(true)
        setOffset((prev) => ({ ...prev, y: clamp(prev.y + step, -maxY, maxY) }))
      }
    }
    window.addEventListener("keydown", handleKeyDown)
    return () => window.removeEventListener("keydown", handleKeyDown)
  }, [open, naturalSize, zoom, getBounds, onCancel])

  // Lock body scroll while modal is open
  useEffect(() => {
    if (!open) return
    const prevOverflow = document.body.style.overflow
    document.body.style.overflow = "hidden"
    return () => {
      document.body.style.overflow = prevOverflow
    }
  }, [open])

  if (!open || !imageSrc) return null

  const handlePointerDown = (e: React.PointerEvent<HTMLDivElement>) => {
    if (!naturalSize) return
    e.preventDefault()
    e.currentTarget.setPointerCapture(e.pointerId)
    dragStartRef.current = {
      pointerId: e.pointerId,
      startX: e.clientX,
      startY: e.clientY,
      originX: offset.x,
      originY: offset.y,
    }
    setIsDragging(true)
    setHasInteracted(true)
  }

  const handlePointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    const drag = dragStartRef.current
    if (!drag || drag.pointerId !== e.pointerId) return
    const { maxX, maxY } = getBounds(zoom)
    const dx = e.clientX - drag.startX
    const dy = e.clientY - drag.startY
    setOffset({
      x: clamp(drag.originX + dx, -maxX, maxX),
      y: clamp(drag.originY + dy, -maxY, maxY),
    })
  }

  const handlePointerUp = (e: React.PointerEvent<HTMLDivElement>) => {
    if (dragStartRef.current?.pointerId === e.pointerId) {
      dragStartRef.current = null
      setIsDragging(false)
    }
  }

  const handleWheel = (e: React.WheelEvent<HTMLDivElement>) => {
    if (!naturalSize) return
    e.preventDefault()
    setHasInteracted(true)
    const delta = e.deltaY < 0 ? 0.12 : -0.12
    applyZoom(zoom + delta)
  }

  const handleReset = () => {
    setZoom(1)
    setOffset({ x: 0, y: 0 })
  }

  const handleSave = async () => {
    const img = imgRef.current
    if (!img || !naturalSize) return
    setSaving(true)
    setExportError("")
    try {
      const cropLeftInDisp = (dispWidth - cropWidth) / 2 - offset.x
      const cropTopInDisp = (dispHeight - cropHeight) / 2 - offset.y

      const sx = clamp(cropLeftInDisp / currentScale, 0, naturalSize.width)
      const sy = clamp(cropTopInDisp / currentScale, 0, naturalSize.height)
      const sw = clamp(cropWidth / currentScale, 1, naturalSize.width - sx)
      const sh = clamp(cropHeight / currentScale, 1, naturalSize.height - sy)

      const targetWidth = Math.min(1600, Math.max(960, Math.round(sw)))
      const targetHeight = Math.round(targetWidth / aspectRatio)

      const canvas = document.createElement("canvas")
      canvas.width = targetWidth
      canvas.height = targetHeight
      const ctx = canvas.getContext("2d")
      if (!ctx) {
        throw new Error("Trình duyệt không hỗ trợ xử lý ảnh.")
      }
      ctx.fillStyle = "#ffffff"
      ctx.fillRect(0, 0, targetWidth, targetHeight)
      ctx.imageSmoothingEnabled = true
      ctx.imageSmoothingQuality = "high"
      ctx.drawImage(img, sx, sy, sw, sh, 0, 0, targetWidth, targetHeight)

      const blob = await new Promise<Blob | null>((resolve) =>
        canvas.toBlob(resolve, "image/jpeg", 0.92)
      )
      if (!blob) {
        throw new Error("Không thể xuất ảnh đã cắt. Vui lòng thử ảnh khác.")
      }

      const baseName = fileName.replace(/\.[^/.]+$/, "") || "cover-image"
      const croppedFile = new File([blob], `${baseName}.jpg`, {
        type: "image/jpeg",
        lastModified: Date.now(),
      })
      onApply(croppedFile)
    } catch (err) {
      setExportError(
        err instanceof Error ? err.message : "Không thể xử lý ảnh. Vui lòng thử lại."
      )
    } finally {
      setSaving(false)
    }
  }

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="cover-crop-modal-title"
      className="fixed inset-0 z-50 flex items-center justify-center bg-navy/55 p-4 backdrop-blur-[2px]"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !saving) onCancel()
      }}
    >
      <div className="flex w-full max-w-[640px] flex-col overflow-hidden rounded-3xl border border-rule bg-white shadow-[0_28px_70px_-18px_rgba(11,26,74,0.4)]">
        {/* Header */}
        <div className="flex items-center justify-between border-b border-rule/80 px-5 py-4">
          <div>
            <h3
              id="cover-crop-modal-title"
              className="font-display text-base font-bold text-navy sm:text-lg"
            >
              Chỉnh sửa ảnh bìa tin tuyển dụng
            </h3>
            <p className="mt-0.5 text-xs text-ink-soft">
              Kéo thả hoặc thu phóng để chọn khung hình đẹp nhất (tỷ lệ 16:9)
            </p>
          </div>
          <button
            type="button"
            disabled={saving}
            onClick={onCancel}
            aria-label="Đóng hộp thoại chỉnh sửa ảnh"
            className="grid size-9 shrink-0 place-items-center rounded-full bg-snow text-ink-soft transition hover:bg-mist hover:text-navy cursor-pointer disabled:opacity-50"
          >
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M18 6 6 18M6 6l12 12" />
            </svg>
          </button>
        </div>

        {/* Interactive Crop Stage */}
        <div className="px-5 pt-5">
          <div
            ref={stageRef}
            onPointerDown={handlePointerDown}
            onPointerMove={handlePointerMove}
            onPointerUp={handlePointerUp}
            onPointerCancel={handlePointerUp}
            onWheel={handleWheel}
            className={`relative h-[320px] sm:h-[360px] w-full overflow-hidden rounded-2xl bg-slate-100 select-none touch-none ${
              isDragging ? "cursor-grabbing" : "cursor-grab"
            }`}
          >
            {/* Full draggable & zoomable image */}
            <img
              ref={imgRef}
              src={imageSrc}
              alt="Ảnh bìa đang căn chỉnh"
              draggable={false}
              crossOrigin="anonymous"
              onLoad={(e) => {
                const target = e.currentTarget
                if (target.naturalWidth > 0 && target.naturalHeight > 0) {
                  setNaturalSize({
                    width: target.naturalWidth,
                    height: target.naturalHeight,
                  })
                }
              }}
              onError={() => {
                setExportError("Không thể tải ảnh để chỉnh sửa. Vui lòng chọn lại ảnh từ máy.")
              }}
              style={
                naturalSize
                  ? {
                      width: `${dispWidth}px`,
                      height: `${dispHeight}px`,
                      transform: `translate(-50%, -50%) translate3d(${offset.x}px, ${offset.y}px, 0)`,
                    }
                  : { opacity: 0 }
              }
              className="pointer-events-none absolute left-1/2 top-1/2 max-w-none select-none will-change-transform"
            />

            {/* Frosted mask outside 16:9 crop frame (Facebook-style) */}
            <div
              style={{
                width: `${cropWidth}px`,
                height: `${cropHeight}px`,
                boxShadow: "0 0 0 9999px rgba(255, 255, 255, 0.72)",
              }}
              className="pointer-events-none absolute left-1/2 top-1/2 -translate-x-1/2 -translate-y-1/2 rounded-xl ring-2 ring-brand/85"
            >
              {/* Rule-of-thirds guides while dragging */}
              <div
                className={`absolute inset-0 transition-opacity duration-150 ${
                  isDragging ? "opacity-100" : "opacity-0"
                }`}
              >
                <div className="absolute left-1/3 top-0 h-full w-px bg-white/60 shadow-2xs" />
                <div className="absolute left-2/3 top-0 h-full w-px bg-white/60 shadow-2xs" />
                <div className="absolute left-0 top-1/3 h-px w-full bg-white/60 shadow-2xs" />
                <div className="absolute left-0 top-2/3 h-px w-full bg-white/60 shadow-2xs" />
              </div>

              {/* Corner accents */}
              <span className="absolute -left-0.5 -top-0.5 h-4 w-4 rounded-tl-xl border-l-[3px] border-t-[3px] border-brand" />
              <span className="absolute -right-0.5 -top-0.5 h-4 w-4 rounded-tr-xl border-r-[3px] border-t-[3px] border-brand" />
              <span className="absolute -bottom-0.5 -left-0.5 h-4 w-4 rounded-bl-xl border-b-[3px] border-l-[3px] border-brand" />
              <span className="absolute -bottom-0.5 -right-0.5 h-4 w-4 rounded-br-xl border-b-[3px] border-r-[3px] border-brand" />
            </div>

            {/* Floating Facebook-style hint pill */}
            {!hasInteracted && naturalSize && (
              <div className="pointer-events-none absolute left-1/2 top-1/2 z-10 -translate-x-1/2 -translate-y-1/2">
                <span className="inline-flex items-center gap-2 whitespace-nowrap rounded-xl bg-navy/75 px-3.5 py-2 text-xs font-semibold text-white shadow-md backdrop-blur-xs">
                  <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M5 9l-3 3 3 3M9 5l3-3 3 3M15 19l-3 3-3-3M19 9l3 3-3 3M2 12h20M12 2v20" />
                  </svg>
                  Kéo hoặc dùng phím mũi tên để căn vị trí ảnh
                </span>
              </div>
            )}

            {!naturalSize && !exportError && (
              <div className="absolute inset-0 grid place-items-center text-xs font-medium text-ink-soft">
                Đang tải ảnh...
              </div>
            )}
          </div>

          {/* Zoom Slider Controls (Facebook-style - [slider] +) */}
          <div className="mt-4 flex items-center gap-3 px-1">
            <button
              type="button"
              onClick={() => {
                setHasInteracted(true)
                applyZoom(zoom - 0.15)
              }}
              disabled={zoom <= MIN_ZOOM || !naturalSize}
              aria-label="Thu nhỏ ảnh"
              className="grid size-8 shrink-0 place-items-center rounded-full text-ink-soft transition hover:bg-snow hover:text-navy disabled:opacity-35 cursor-pointer disabled:cursor-not-allowed"
            >
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" aria-hidden="true">
                <path d="M5 12h14" />
              </svg>
            </button>

            <input
              type="range"
              min={MIN_ZOOM}
              max={MAX_ZOOM}
              step={ZOOM_STEP}
              value={zoom}
              disabled={!naturalSize}
              aria-label="Thu phóng ảnh bìa"
              onChange={(e) => {
                setHasInteracted(true)
                applyZoom(Number(e.target.value))
              }}
              className="h-1.5 w-full flex-1 cursor-pointer appearance-none rounded-full bg-slate-200 accent-brand"
            />

            <button
              type="button"
              onClick={() => {
                setHasInteracted(true)
                applyZoom(zoom + 0.15)
              }}
              disabled={zoom >= MAX_ZOOM || !naturalSize}
              aria-label="Phóng to ảnh"
              className="grid size-8 shrink-0 place-items-center rounded-full text-ink-soft transition hover:bg-snow hover:text-navy disabled:opacity-35 cursor-pointer disabled:cursor-not-allowed"
            >
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" aria-hidden="true">
                <path d="M12 5v14M5 12h14" />
              </svg>
            </button>

            <span className="w-11 text-right text-xs font-bold tabular-nums text-ink-soft">
              {Math.round(zoom * 100)}%
            </span>
          </div>

          {exportError && (
            <p className="mt-2.5 rounded-xl border border-danger/30 bg-danger/10 px-3 py-2 text-xs font-semibold text-danger">
              {exportError}
            </p>
          )}
        </div>

        {/* Footer Actions */}
        <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-rule/80 bg-snow/60 px-5 py-3.5">
          <button
            type="button"
            disabled={saving || (zoom === 1 && offset.x === 0 && offset.y === 0)}
            onClick={handleReset}
            className="inline-flex items-center gap-1.5 rounded-xl border border-rule bg-white px-3.5 py-2 text-xs font-bold text-ink-soft transition hover:border-brand/40 hover:text-navy disabled:opacity-45 cursor-pointer disabled:cursor-not-allowed"
          >
            <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M3 12a9 9 0 1 0 3-6.7L3 8" />
              <path d="M3 3v5h5" />
            </svg>
            Đặt lại vị trí
          </button>

          <div className="flex items-center gap-2">
            <button
              type="button"
              disabled={saving}
              onClick={onCancel}
              className="rounded-xl border border-rule bg-white px-4 py-2 text-xs font-bold text-navy transition hover:bg-mist cursor-pointer disabled:opacity-50"
            >
              Hủy
            </button>
            <button
              type="button"
              disabled={saving || !naturalSize}
              onClick={() => void handleSave()}
              className="inline-flex items-center gap-1.5 rounded-xl bg-brand px-5 py-2 text-xs font-bold text-white shadow-xs transition hover:bg-brand/90 cursor-pointer disabled:opacity-50"
            >
              {saving ? "Đang xử lý..." : "Lưu ảnh bìa"}
            </button>
          </div>
        </div>
      </div>
    </div>
  )
}
