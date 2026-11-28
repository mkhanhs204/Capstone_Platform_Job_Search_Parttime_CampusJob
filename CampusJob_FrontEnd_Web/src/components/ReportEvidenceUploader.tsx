import { useRef, useState } from "react"
import { getErrorMessage, reportsApi } from "../api"

const ALLOWED_TYPES = new Set(["image/jpeg", "image/jpg", "image/png", "image/webp"])
const MAX_FILE_SIZE = 5 * 1024 * 1024

interface ReportEvidenceUploaderProps {
  urls: string[]
  onChange: (urls: string[]) => void
  onUploadingChange?: (uploading: boolean) => void
  disabled?: boolean
  maxImages?: number
}

export default function ReportEvidenceUploader({
  urls,
  onChange,
  onUploadingChange,
  disabled = false,
  maxImages = 1,
}: ReportEvidenceUploaderProps) {
  const inputRef = useRef<HTMLInputElement>(null)
  const [uploadingCount, setUploadingCount] = useState(0)
  const [uploadError, setUploadError] = useState("")
  const [dragOver, setDragOver] = useState(false)

  const handleFiles = async (fileList: FileList | null) => {
    if (!fileList || fileList.length === 0 || disabled) return
    setUploadError("")

    const remaining = maxImages - urls.length
    if (remaining <= 0) {
      setUploadError(`Chỉ có thể đính kèm tối đa ${maxImages} ảnh bằng chứng.`)
      return
    }

    const candidates = Array.from(fileList).slice(0, remaining)
    const validFiles: File[] = []
    for (const file of candidates) {
      if (!ALLOWED_TYPES.has(file.type.toLowerCase())) {
        setUploadError("Chỉ hỗ trợ định dạng ảnh JPEG, PNG hoặc WebP.")
        continue
      }
      if (file.size <= 0 || file.size > MAX_FILE_SIZE) {
        setUploadError("Mỗi ảnh bằng chứng không được vượt quá 5 MB.")
        continue
      }
      validFiles.push(file)
    }

    if (validFiles.length === 0) return

    setUploadingCount(validFiles.length)
    onUploadingChange?.(true)

    const uploaded: string[] = []
    let firstError = ""
    for (const file of validFiles) {
      try {
        const res = await reportsApi.uploadEvidenceImage(file)
        if (res.imageUrl) {
          uploaded.push(res.imageUrl)
        }
      } catch (err) {
        if (!firstError) {
          firstError = getErrorMessage(err) || "Không thể tải ảnh bằng chứng lên máy chủ."
        }
      } finally {
        setUploadingCount((c) => Math.max(0, c - 1))
      }
    }

    onUploadingChange?.(false)
    if (uploaded.length > 0) {
      const merged = [...urls, ...uploaded].slice(0, maxImages)
      onChange(merged)
    }
    if (firstError) {
      setUploadError(firstError)
    }
    if (inputRef.current) {
      inputRef.current.value = ""
    }
  }

  const removeImage = (index: number) => {
    if (disabled || uploadingCount > 0) return
    setUploadError("")
    onChange(urls.filter((_, idx) => idx !== index))
  }

  const canAddMore = urls.length < maxImages && !disabled

  return (
    <div className="space-y-2">
      <label className="block text-xs font-bold text-slate-800">
        Ảnh làm bằng chứng{" "}
        <span className="font-normal text-slate-400">(không bắt buộc)</span>
      </label>

      {/* Vùng chọn / kéo thả ảnh */}
      {canAddMore && (
        <div
          onDragOver={(e) => {
            e.preventDefault()
            if (!disabled) setDragOver(true)
          }}
          onDragLeave={() => setDragOver(false)}
          onDrop={(e) => {
            e.preventDefault()
            setDragOver(false)
            void handleFiles(e.dataTransfer.files)
          }}
          onClick={() => !disabled && uploadingCount === 0 && inputRef.current?.click()}
          className={`flex flex-col items-center justify-center rounded-xl border-2 border-dashed px-4 py-4 text-center transition cursor-pointer ${
            dragOver
              ? "border-blue-500 bg-blue-50/70"
              : urls.length === 0
                ? "border-slate-300 bg-slate-50/70 hover:border-blue-400 hover:bg-blue-50/30"
                : "border-slate-200 bg-slate-50/50 hover:border-blue-400 hover:bg-white"
          } ${disabled ? "opacity-60 cursor-not-allowed" : ""}`}
        >
          <input
            ref={inputRef}
            type="file"
            accept="image/jpeg,image/png,image/webp"
            multiple={maxImages > 1}
            disabled={disabled || uploadingCount > 0}
            onChange={(e) => void handleFiles(e.target.files)}
            className="hidden"
          />

          {uploadingCount > 0 ? (
            <div className="flex items-center gap-2 text-xs font-semibold text-blue-600">
              <span className="size-4 animate-spin rounded-full border-2 border-blue-600 border-t-transparent" />
              <span>{maxImages === 1 ? "Đang tải ảnh lên..." : `Đang tải ${uploadingCount} ảnh lên...`}</span>
            </div>
          ) : (
            <>
              <div className="flex size-8 items-center justify-center rounded-lg bg-white border border-slate-200 text-slate-500 shadow-2xs">
                <svg
                  className="size-4"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="1.8"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                >
                  <rect width="18" height="18" x="3" y="3" rx="2" ry="2" />
                  <circle cx="9" cy="9" r="2" />
                  <path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21" />
                </svg>
              </div>
              <p className="mt-1.5 text-xs font-semibold text-slate-700">
                Bấm để chọn ảnh hoặc kéo thả vào đây
              </p>
              <p className="mt-0.5 text-[11px] text-slate-400">
                {maxImages === 1
                  ? "Ảnh chụp màn hình tin nhắn, bài đăng hoặc bằng chứng liên quan (không bắt buộc, tối đa 1 ảnh)"
                  : `Ảnh chụp màn hình tin nhắn, bài đăng hoặc bằng chứng liên quan (không bắt buộc, tối đa ${maxImages} ảnh)`}
              </p>
            </>
          )}
        </div>
      )}

      {/* Ảnh đã tải lên */}
      {urls.length > 0 &&
        (maxImages === 1 ? (
          <div className="flex items-center gap-3 rounded-xl border border-slate-200 bg-slate-50/70 p-2.5">
            <a
              href={urls[0]}
              target="_blank"
              rel="noreferrer"
              className="relative size-16 shrink-0 overflow-hidden rounded-lg border border-slate-200 bg-white"
              title="Xem ảnh bằng chứng"
            >
              <img
                src={urls[0]}
                alt="Ảnh bằng chứng"
                className="size-full object-cover"
              />
            </a>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-800">
                Đã đính kèm ảnh bằng chứng
              </p>
              <p className="mt-0.5 text-[11px] text-slate-500">
                Bấm vào ảnh để xem rõ hơn hoặc xóa để chọn ảnh khác.
              </p>
            </div>
            {!disabled && (
              <button
                type="button"
                onClick={() => removeImage(0)}
                title="Xóa ảnh này"
                aria-label="Xóa ảnh bằng chứng"
                className="inline-flex shrink-0 items-center gap-1 rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 text-xs font-semibold text-rose-600 transition hover:border-rose-200 hover:bg-rose-50 cursor-pointer"
              >
                <svg
                  className="size-3.5"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                >
                  <path d="M18 6 6 18M6 6l12 12" />
                </svg>
                <span>Xóa</span>
              </button>
            )}
          </div>
        ) : (
          <div className="grid grid-cols-3 sm:grid-cols-5 gap-2">
            {urls.map((url, idx) => (
              <div
                key={`${url}-${idx}`}
                className="group relative aspect-square overflow-hidden rounded-xl border border-slate-200 bg-slate-100"
              >
                <img
                  src={url}
                  alt={`Ảnh bằng chứng ${idx + 1}`}
                  className="size-full object-cover"
                />
                {!disabled && (
                  <button
                    type="button"
                    onClick={() => removeImage(idx)}
                    title="Xóa ảnh này"
                    aria-label={`Xóa ảnh bằng chứng ${idx + 1}`}
                    className="absolute top-1 right-1 flex size-5 items-center justify-center rounded-full bg-slate-900/75 text-white hover:bg-rose-600 transition cursor-pointer"
                  >
                    <svg
                      className="size-3"
                      viewBox="0 0 24 24"
                      fill="none"
                      stroke="currentColor"
                      strokeWidth="2.5"
                      strokeLinecap="round"
                    >
                      <path d="M18 6 6 18M6 6l12 12" />
                    </svg>
                  </button>
                )}
              </div>
            ))}
          </div>
        ))}

      {uploadError && (
        <p role="alert" className="text-[11.5px] font-medium text-rose-600">
          {uploadError}
        </p>
      )}
    </div>
  )
}
