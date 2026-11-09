import React, { useRef, useState, useEffect, useMemo } from "react"
import { apiClient, getErrorMessage } from "../api"

interface RichTextEditorProps {
  value: string
  onChange: (value: string) => void
  placeholder?: string
  disabled?: boolean
  onCancel?: () => void
  onSubmit?: (content?: string) => void | Promise<void>
  submitLabel?: string
  busy?: boolean
}

const fonts = [
  { label: "Sans Serif", value: "ui-sans-serif, system-ui, sans-serif" },
  { label: "Serif", value: "ui-serif, Georgia, serif" },
  { label: "Monospace", value: "ui-monospace, monospace" },
  { label: "Display", value: "'Plus Jakarta Sans', sans-serif" },
]

const sizes = [
  { label: "Nhỏ", value: "2" },
  { label: "Bình thường", value: "3" },
  { label: "Lớn", value: "5" },
  { label: "Rất lớn", value: "6" },
]

const colors = [
  "#000000", "#434343", "#666666", "#999999", "#b7b7b7", "#cccccc", "#d9d9d9", "#ffffff",
  "#980000", "#ff0000", "#ff9900", "#ffff00", "#00ff00", "#00ffff", "#4a86e8", "#0000ff",
  "#9900ff", "#ff00ff", "#e6b8af", "#f4cccc", "#fce5cd", "#fff2cc", "#d9ead3", "#d0e0e3",
  "#c9daf8", "#cfe2f3", "#d9d2e9", "#ead1dc"
]

const emojis = ["😀", "😂", "🥰", "👍", "👏", "🔥", "🎉", "💡", "⚠️", "📌", "💼", "🚀", "❤️", "⭐", "🎓", "📚"]

const extractImages = (html: string): string[] => {
  if (!html) return []
  const matches = html.matchAll(/<img[^>]+src=["']([^"']+)["']/gi)
  const urls: string[] = []
  for (const m of matches) {
    if (m[1] && !urls.includes(m[1])) urls.push(m[1])
  }
  return urls
}

export default function RichTextEditor({
  value,
  onChange,
  placeholder = "Hãy nhập suy nghĩ của bạn…",
  disabled = false,
  onCancel,
  onSubmit,
  submitLabel = "Đăng bài",
  busy = false,
}: RichTextEditorProps) {
  const contentRef = useRef<HTMLDivElement>(null)
  const fileInputRef = useRef<HTMLInputElement>(null)

  // Map of local pending object URL -> File object
  const pendingImagesRef = useRef<Map<string, File>>(new Map())

  const savedRangeRef = useRef<Range | null>(null)

  const [uploading, setUploading] = useState(false)
  const [uploadError, setUploadError] = useState("")
  const [notice, setNotice] = useState("")
  const [noticeFading, setNoticeFading] = useState(false)
  const noticeTimerRef = useRef<any>(null)
  const [showColorPicker, setShowColorPicker] = useState(false)
  const [showEmojiPicker, setShowEmojiPicker] = useState(false)
  const [showFormatting, setShowFormatting] = useState(true)
  const [fontFamily, setFontFamily] = useState(fonts[0].value)
  const [fontSize, setFontSize] = useState("3")
  const [textColor, setTextColor] = useState("#d92d20") // Default vivid red accent
  const colorPickerRef = useRef<HTMLDivElement>(null)
  const emojiPickerRef = useRef<HTMLDivElement>(null)

  // Auto-fading notice helper (scales with text length: min 2s up to 6s)
  const showTempNotice = (msg: string) => {
    if (noticeTimerRef.current) clearTimeout(noticeTimerRef.current)
    setNotice(msg)
    setNoticeFading(false)
    const calculated = 1600 + (msg || "").trim().length * 40
    const totalMs = Math.max(2000, Math.min(6000, calculated))
    const fadeStartMs = Math.max(1500, totalMs - 500)

    noticeTimerRef.current = setTimeout(() => {
      setNoticeFading(true)
      noticeTimerRef.current = setTimeout(() => {
        setNotice("")
        setNoticeFading(false)
      }, 500)
    }, fadeStartMs)
  }

  // Auto-dismiss uploadError based on text length
  useEffect(() => {
    if (!uploadError) return
    const calculated = 1800 + uploadError.trim().length * 40
    const totalMs = Math.max(2500, Math.min(6000, calculated))
    const timer = setTimeout(() => {
      setUploadError("")
    }, totalMs)
    return () => clearTimeout(timer)
  }, [uploadError])

  // Track all images currently inside the editor
  const attachedImages = useMemo(() => extractImages(value), [value])

  // Clean up object URLs and timer on unmount
  useEffect(() => {
    return () => {
      if (noticeTimerRef.current) clearTimeout(noticeTimerRef.current)
      pendingImagesRef.current.forEach((_, url) => {
        if (url.startsWith("blob:")) {
          URL.revokeObjectURL(url)
        }
      })
      pendingImagesRef.current.clear()
    }
  }, [])

  // Initialize/synchronize content
  useEffect(() => {
    if (contentRef.current && contentRef.current.innerHTML !== value) {
      if (!contentRef.current.contains(document.activeElement)) {
        contentRef.current.innerHTML = value || ""
      }
    }
  }, [value])

  // Click outside to close popovers
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (colorPickerRef.current && !colorPickerRef.current.contains(event.target as Node)) {
        setShowColorPicker(false)
      }
      if (emojiPickerRef.current && !emojiPickerRef.current.contains(event.target as Node)) {
        setShowEmojiPicker(false)
      }
    }
    document.addEventListener("mousedown", handleClickOutside)
    return () => document.removeEventListener("mousedown", handleClickOutside)
  }, [])

  // Save selection range inside the editor
  const saveSelection = () => {
    const sel = window.getSelection()
    if (sel && sel.rangeCount > 0 && contentRef.current) {
      const range = sel.getRangeAt(0)
      if (contentRef.current.contains(range.commonAncestorContainer)) {
        savedRangeRef.current = range.cloneRange()
      }
    }
  }

  // Restore previously saved selection range
  const restoreSelection = () => {
    const sel = window.getSelection()
    if (sel && savedRangeRef.current && contentRef.current) {
      try {
        sel.removeAllRanges()
        sel.addRange(savedRangeRef.current)
      } catch {
        /* ignore invalid range */
      }
    }
  }

  // Execute formatting command while preserving selection
  const exec = (command: string, val: string | undefined = undefined) => {
    restoreSelection()
    try {
      document.execCommand("styleWithCSS", false, "true")
    } catch {
      /* ignore */
    }
    document.execCommand(command, false, val)
    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
      saveSelection()
    }
  }

  // Apply text color and update active color indicator
  const applyColor = (color: string) => {
    setTextColor(color)
    setShowColorPicker(false)
    restoreSelection()
    try {
      document.execCommand("styleWithCSS", false, "true")
    } catch {
      /* ignore */
    }
    document.execCommand("foreColor", false, color)
    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
      saveSelection()
    }
  }

  // Toggle ordered / unordered list
  const toggleList = (command: "insertOrderedList" | "insertUnorderedList") => {
    restoreSelection()
    try {
      document.execCommand("styleWithCSS", false, "false")
    } catch {
      /* ignore */
    }
    document.execCommand(command, false)
    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
      saveSelection()
    }
  }

  // Toggle blockquote
  const toggleQuote = () => {
    restoreSelection()
    const sel = window.getSelection()
    let isQuote = false
    if (sel && sel.rangeCount > 0 && contentRef.current) {
      let node: Node | null = sel.anchorNode
      while (node && node !== contentRef.current) {
        if (node.nodeName === "BLOCKQUOTE") {
          isQuote = true
          break
        }
        node = node.parentNode
      }
    }

    try {
      if (isQuote) {
        document.execCommand("formatBlock", false, "p")
      } else {
        document.execCommand("formatBlock", false, "blockquote")
      }
    } catch {
      /* fallback */
    }

    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
      saveSelection()
    }
  }

  const handleInput = () => {
    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
    }
  }

  // Handle local image attachment (deferred upload, max 3 images)
  const handleImageSelect = (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]
    if (!file) return
    event.target.value = ""

    // 0. Enforce max 3 images limit
    const currentImages = extractImages(contentRef.current?.innerHTML || value)
    if (currentImages.length >= 3) {
      setUploadError("Bạn chỉ có thể tải lên tối đa 3 ảnh cho mỗi bài viết.")
      return
    }

    // 1. Client-side validation
    if (!file.type.startsWith("image/")) {
      setUploadError("Vui lòng chọn file hình ảnh hợp lệ (JPEG, PNG, WEBP, GIF).")
      return
    }
    if (file.size > 5 * 1024 * 1024) {
      setUploadError("Dung lượng ảnh vượt quá 5 MB. Vui lòng chọn ảnh nhỏ hơn.")
      return
    }

    setUploadError("")

    // 2. Create local object URL for instant preview (NO Cloudinary upload yet!)
    const localUrl = URL.createObjectURL(file)
    pendingImagesRef.current.set(localUrl, file)

    // 3. Insert local image into editor
    const container = contentRef.current
    if (container) {
      const img = document.createElement("img")
      img.src = localUrl
      img.alt = file.name || "Ảnh bài viết"
      img.className = "my-3 max-h-80 w-auto rounded-xl border border-rule/50 shadow-sm object-contain"
      img.loading = "lazy"

      let inserted = false
      const sel = window.getSelection()
      if (sel && sel.rangeCount > 0 && container.contains(sel.anchorNode)) {
        const range = sel.getRangeAt(0)
        range.deleteContents()
        range.insertNode(img)
        range.setStartAfter(img)
        range.setEndAfter(img)
        sel.removeAllRanges()
        sel.addRange(range)
        inserted = true
      }

      if (!inserted) {
        container.appendChild(img)
        const p = document.createElement("p")
        p.innerHTML = "<br>"
        container.appendChild(p)

        container.focus()
        const range = document.createRange()
        range.setStart(p, 0)
        range.collapse(true)
        const newSel = window.getSelection()
        newSel?.removeAllRanges()
        newSel?.addRange(range)
      }

      onChange(container.innerHTML)
      showTempNotice("Đã tải ảnh lên")
    }
  }

  // Remove an image from editor and free local object URL if pending
  const removeImage = (urlToRemove: string) => {
    if (contentRef.current) {
      const imgs = contentRef.current.querySelectorAll("img")
      imgs.forEach((img) => {
        if (img.src === urlToRemove || img.getAttribute("src") === urlToRemove) {
          img.remove()
        }
      })
      onChange(contentRef.current.innerHTML)
    }

    if (pendingImagesRef.current.has(urlToRemove)) {
      if (urlToRemove.startsWith("blob:")) {
        URL.revokeObjectURL(urlToRemove)
      }
      pendingImagesRef.current.delete(urlToRemove)
    }
  }

  const addEmoji = (emoji: string) => {
    const container = contentRef.current
    if (container) {
      container.focus()
      const sel = window.getSelection()
      if (sel && sel.rangeCount > 0 && container.contains(sel.anchorNode)) {
        document.execCommand("insertText", false, emoji)
      } else {
        container.innerHTML += emoji
      }
      onChange(container.innerHTML)
    }
    setShowEmojiPicker(false)
  }

  // Submit Handler: Upload pending images to Cloudinary THEN submit
  const handleSubmit = async () => {
    if (!onSubmit) return
    const container = contentRef.current
    let html = container ? container.innerHTML : value

    const pendingMap = pendingImagesRef.current
    if (pendingMap.size > 0) {
      setUploading(true)
      setUploadError("")
      try {
        // Upload each pending image to Cloudinary and replace local blob URL with Cloudinary URL
        for (const [localUrl, file] of pendingMap.entries()) {
          // Check if this image is still present in the HTML
          if (!html.includes(localUrl)) {
            if (localUrl.startsWith("blob:")) URL.revokeObjectURL(localUrl)
            continue
          }

          const formData = new FormData()
          formData.append("file", file)
          const res = await apiClient.post<any>("/community/posts/upload-image", formData, {
            headers: { "Content-Type": "multipart/form-data" },
          })
          const data = res.data
          const cloudUrl = data?.imageUrl || data?.ImageUrl || data?.url || data?.secure_url

          if (!cloudUrl) {
            throw new Error(`Tải ảnh “${file.name}” lên Cloudinary thất bại.`)
          }

          // Replace localUrl with cloudUrl in content and DOM
          html = html.split(localUrl).join(cloudUrl)
          if (localUrl.startsWith("blob:")) {
            URL.revokeObjectURL(localUrl)
          }
        }

        pendingMap.clear()

        // Update container DOM with final Cloudinary URLs
        if (container) {
          container.innerHTML = html
        }
        onChange(html)
      } catch (err: any) {
        const serverMsg =
          err?.response?.data?.message ||
          err?.response?.data?.Message ||
          err?.response?.data?.error?.message
        setUploadError(serverMsg || getErrorMessage(err) || "Không thể tải ảnh lên Cloudinary khi lưu bài.")
        setUploading(false)
        return // Abort save on image upload failure
      } finally {
        setUploading(false)
      }
    }

    // Call parent submit with final HTML
    await onSubmit(html)
  }

  return (
    <div className="relative overflow-visible rounded-2xl border border-rule/80 bg-white shadow-2xs transition-all focus-within:border-brand/60 focus-within:ring-2 focus-within:ring-brand/10">
      {/* Uploading Banner (During Save) */}
      {uploading && (
        <div className="flex items-center gap-2 rounded-t-2xl bg-sky/90 px-4 py-2.5 text-xs font-semibold text-brand animate-pulse border-b border-sky">
          <svg className="size-4 animate-spin text-brand shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor">
            <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4"></circle>
            <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8z"></path>
          </svg>
          <span>Đang tải ảnh lên Cloudinary và quét vi phạm…</span>
        </div>
      )}

      {/* Auto-fading Notice Banner (e.g. "Đã tải ảnh lên", fades out after 2s) */}
      {notice && !uploading && (
        <div
          className={`flex items-center justify-between rounded-t-2xl bg-emerald-50 px-4 py-2 text-xs font-semibold text-emerald-800 border-b border-emerald-200 transition-opacity duration-500 ${
            noticeFading ? "opacity-0" : "opacity-100"
          }`}
        >
          <div className="flex items-center gap-2">
            <svg viewBox="0 0 20 20" className="size-4 text-emerald-600 shrink-0" fill="currentColor">
              <path fillRule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zm3.707-9.293a1 1 0 00-1.414-1.414L9 10.586 7.707 9.293a1 1 0 00-1.414 1.414l2 2a1 1 0 001.414 0l4-4z" clipRule="evenodd" />
            </svg>
            <span>{notice}</span>
          </div>
          <button
            type="button"
            onClick={() => setNotice("")}
            className="text-emerald-700/60 hover:text-emerald-900 font-bold ml-2 cursor-pointer"
          >
            ✕
          </button>
        </div>
      )}

      {/* Upload Error Banner */}
      {uploadError && (
        <div className="flex items-center justify-between rounded-t-2xl bg-pink/40 px-4 py-2.5 text-xs font-medium text-danger border-b border-danger/20">
          <div className="flex items-center gap-2">
            <svg viewBox="0 0 20 20" className="size-4 text-danger shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
              <circle cx="10" cy="10" r="8" />
              <line x1="10" y1="6" x2="10" y2="10" />
              <line x1="10" y1="14" x2="10.01" y2="14" />
            </svg>
            <span>{uploadError}</span>
          </div>
          <button
            type="button"
            onClick={() => setUploadError("")}
            className="text-danger hover:underline cursor-pointer font-bold ml-2"
          >
            ✕
          </button>
        </div>
      )}

      {/* Top Formatting Toolbar */}
      {showFormatting && (
        <div className={`flex flex-wrap items-center gap-1.5 border-b border-rule/70 bg-slate-50/90 px-3.5 py-2 text-ink-soft text-xs ${
          !uploading && !notice && !uploadError ? "rounded-t-2xl" : ""
        }`}>
          {/* Undo / Redo */}
          <button
            type="button"
            title="Hoàn tác (Ctrl+Z)"
            onMouseDown={(e) => { e.preventDefault(); exec("undo") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><path d="M3 7v6h6"/><path d="M21 17a9 9 0 0 0-9-9 9 9 0 0 0-6 2.3L3 13"/></svg>
          </button>
          <button
            type="button"
            title="Làm lại (Ctrl+Y)"
            onMouseDown={(e) => { e.preventDefault(); exec("redo") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><path d="M21 7v6h-6"/><path d="M3 17a9 9 0 0 1 9-9 9 9 0 0 1 6 2.3l3 2.7"/></svg>
          </button>

          <span className="h-4 w-px bg-rule/70 mx-1" />

          {/* Font Family */}
          <select
            value={fontFamily}
            onFocus={saveSelection}
            onMouseDown={saveSelection}
            onChange={(e) => { setFontFamily(e.target.value); exec("fontName", e.target.value) }}
            className="rounded-lg border border-rule/80 bg-white px-2.5 py-1 text-xs font-medium text-navy outline-none hover:border-brand/50 focus:border-brand cursor-pointer shadow-2xs"
          >
            {fonts.map(f => <option key={f.label} value={f.value}>{f.label}</option>)}
          </select>

          {/* Font Size */}
          <select
            value={fontSize}
            onFocus={saveSelection}
            onMouseDown={saveSelection}
            onChange={(e) => { setFontSize(e.target.value); exec("fontSize", e.target.value) }}
            className="rounded-lg border border-rule/80 bg-white px-2.5 py-1 text-xs font-medium text-navy outline-none hover:border-brand/50 focus:border-brand cursor-pointer shadow-2xs"
          >
            {sizes.map(s => <option key={s.label} value={s.value}>{s.label}</option>)}
          </select>

          <span className="h-4 w-px bg-rule/70 mx-1" />

          {/* Bold, Italic, Underline */}
          <button
            type="button"
            title="In đậm (Ctrl+B)"
            onMouseDown={(e) => { e.preventDefault(); exec("bold") }}
            className="rounded-lg px-2.5 py-1 font-bold text-navy transition hover:bg-white hover:shadow-2xs cursor-pointer"
          >
            B
          </button>
          <button
            type="button"
            title="In nghiêng (Ctrl+I)"
            onMouseDown={(e) => { e.preventDefault(); exec("italic") }}
            className="rounded-lg px-2.5 py-1 italic font-serif text-navy transition hover:bg-white hover:shadow-2xs cursor-pointer"
          >
            I
          </button>
          <button
            type="button"
            title="Gạch chân (Ctrl+U)"
            onMouseDown={(e) => { e.preventDefault(); exec("underline") }}
            className="rounded-lg px-2.5 py-1 underline text-navy transition hover:bg-white hover:shadow-2xs cursor-pointer"
          >
            U
          </button>

          {/* Text Color Picker (Split Button: Direct Apply + Palette) */}
          <div className="relative inline-flex items-center rounded-lg border border-transparent transition hover:border-rule/80 hover:bg-white hover:shadow-2xs" ref={colorPickerRef}>
            <button
              type="button"
              title={`Áp dụng màu chữ (${textColor})`}
              onMouseDown={(e) => {
                e.preventDefault()
                applyColor(textColor)
              }}
              className="flex flex-col items-center justify-center px-2 py-1 cursor-pointer"
            >
              <span className="font-bold text-xs text-navy leading-none">A</span>
              <span
                className="mt-0.5 h-1 w-3.5 rounded-full shadow-2xs transition-colors"
                style={{ backgroundColor: textColor }}
              />
            </button>
            <button
              type="button"
              title="Mở bảng chọn màu chữ"
              onMouseDown={(e) => {
                e.preventDefault()
                saveSelection()
                setShowColorPicker(!showColorPicker)
              }}
              className="px-1 py-2 text-ink-soft hover:text-navy cursor-pointer"
            >
              <svg className="size-2.5 opacity-70" viewBox="0 0 24 24" fill="currentColor"><path d="M7 10l5 5 5-5z"/></svg>
            </button>

            {showColorPicker && (
              <div className="absolute left-0 top-full z-50 mt-1.5 w-60 rounded-2xl border border-rule/80 bg-white p-3 shadow-xl animate-in fade-in slide-in-from-top-1">
                <div className="flex items-center justify-between mb-2 pb-1.5 border-b border-rule/60">
                  <span className="text-[11px] font-bold text-navy">Chọn màu chữ</span>
                  <button
                    type="button"
                    onMouseDown={(e) => {
                      e.preventDefault()
                      applyColor("#111827")
                    }}
                    className="text-[11px] font-semibold text-ink-soft hover:text-brand hover:underline cursor-pointer"
                  >
                    Mặc định (đen)
                  </button>
                </div>

                <div className="grid grid-cols-7 gap-1.5">
                  {colors.map((c) => {
                    const isSelected = textColor.toLowerCase() === c.toLowerCase()
                    const isLight = c === "#ffffff" || c.startsWith("#fff") || c === "#ffff00" || c === "#d9d9d9" || c === "#cccccc"
                    return (
                      <button
                        key={c}
                        type="button"
                        title={c}
                        onMouseDown={(e) => {
                          e.preventDefault()
                          applyColor(c)
                        }}
                        className={`size-6 rounded-md border transition-transform hover:scale-115 cursor-pointer shadow-2xs relative flex items-center justify-center ${
                          isSelected ? "ring-2 ring-brand ring-offset-1 border-white" : "border-black/10"
                        }`}
                        style={{ backgroundColor: c }}
                      >
                        {isSelected && (
                          <svg className={`size-3 ${isLight ? "text-black" : "text-white"}`} viewBox="0 0 20 20" fill="currentColor">
                            <path fillRule="evenodd" d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z" clipRule="evenodd" />
                          </svg>
                        )}
                      </button>
                    )
                  })}
                </div>

                <div className="mt-2.5 pt-2 border-t border-rule/60 flex items-center justify-between gap-2">
                  <label className="text-[11px] font-medium text-ink-soft flex items-center gap-1.5 cursor-pointer hover:text-navy">
                    <input
                      type="color"
                      value={textColor}
                      onChange={(e) => applyColor(e.target.value)}
                      className="size-5 rounded border-0 p-0 cursor-pointer"
                    />
                    <span>Màu tùy chỉnh khác</span>
                  </label>
                  <span className="font-mono text-[10px] text-ink-soft/80">{textColor.toUpperCase()}</span>
                </div>
              </div>
            )}
          </div>

          <span className="h-4 w-px bg-rule/70 mx-1" />

          {/* Alignment */}
          <button
            type="button"
            title="Căn trái"
            onMouseDown={(e) => { e.preventDefault(); exec("justifyLeft") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="3" y1="6" x2="21" y2="6"/><line x1="3" y1="12" x2="15" y2="12"/><line x1="3" y1="18" x2="18" y2="18"/></svg>
          </button>
          <button
            type="button"
            title="Căn giữa"
            onMouseDown={(e) => { e.preventDefault(); exec("justifyCenter") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="3" y1="6" x2="21" y2="6"/><line x1="6" y1="12" x2="18" y2="12"/><line x1="4" y1="18" x2="20" y2="18"/></svg>
          </button>
          <button
            type="button"
            title="Căn phải"
            onMouseDown={(e) => { e.preventDefault(); exec("justifyRight") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="3" y1="6" x2="21" y2="6"/><line x1="9" y1="12" x2="21" y2="12"/><line x1="6" y1="18" x2="21" y2="18"/></svg>
          </button>

          {/* Lists */}
          <button
            type="button"
            title="Danh sách số"
            onMouseDown={(e) => { e.preventDefault(); toggleList("insertOrderedList") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="10" y1="6" x2="21" y2="6"/><line x1="10" y1="12" x2="21" y2="12"/><line x1="10" y1="18" x2="21" y2="18"/><path d="M4 6h1v4M4 10h2M4 18h2l-2-2.5a1.5 1.5 0 0 1 2.5-1.5"/></svg>
          </button>
          <button
            type="button"
            title="Danh sách dấu chấm"
            onMouseDown={(e) => { e.preventDefault(); toggleList("insertUnorderedList") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="9" y1="6" x2="20" y2="6"/><line x1="9" y1="12" x2="20" y2="12"/><line x1="9" y1="18" x2="20" y2="18"/><circle cx="4" cy="6" r="1.5" fill="currentColor"/><circle cx="4" cy="12" r="1.5" fill="currentColor"/><circle cx="4" cy="18" r="1.5" fill="currentColor"/></svg>
          </button>

          {/* Quote */}
          <button
            type="button"
            title="Trích dẫn"
            onMouseDown={(e) => { e.preventDefault(); toggleQuote() }}
            className="rounded-lg px-2.5 py-1 font-serif font-bold text-sm text-navy transition hover:bg-white hover:shadow-2xs cursor-pointer"
          >
            “
          </button>

          <span className="h-4 w-px bg-rule/70 mx-1" />

          {/* Insert Image Button (Max 3 images) */}
          <button
            type="button"
            title={attachedImages.length >= 3 ? "Đã đạt tối đa 3 ảnh trong bài" : "Chọn ảnh đính kèm (tối đa 3 ảnh)"}
            disabled={uploading || disabled || busy}
            onClick={() => {
              if (attachedImages.length >= 3) {
                setUploadError("Bạn chỉ có thể tải lên tối đa 3 ảnh cho mỗi bài viết.")
                return
              }
              fileInputRef.current?.click()
            }}
            className={`flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-xs font-medium transition cursor-pointer disabled:opacity-50 ${
              attachedImages.length >= 3
                ? "border-rule/60 bg-slate-100 text-ink-soft/70 cursor-not-allowed"
                : "border-brand/20 bg-brand/5 text-brand hover:bg-brand/10 hover:border-brand/40 hover:shadow-2xs"
            }`}
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"><rect width="18" height="18" x="3" y="3" rx="2" ry="2"/><circle cx="9" cy="9" r="2"/><path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21"/></svg>
            <span>Ảnh{attachedImages.length > 0 ? ` (${attachedImages.length}/3)` : ""}</span>
          </button>
          <input
            ref={fileInputRef}
            type="file"
            accept="image/jpeg,image/png,image/webp,image/gif"
            onChange={handleImageSelect}
            className="hidden"
          />

          {/* Emoji Picker */}
          <div className="relative inline-block" ref={emojiPickerRef}>
            <button
              type="button"
              title="Chèn biểu tượng cảm xúc"
              onMouseDown={(e) => { e.preventDefault(); setShowEmojiPicker(!showEmojiPicker) }}
              className={`rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer ${showEmojiPicker ? "bg-white text-navy shadow-2xs" : ""}`}
            >
              <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"><circle cx="12" cy="12" r="10"/><path d="M8 14s1.5 2 4 2 4-2 4-2"/><line x1="9" y1="9" x2="9.01" y2="9"/><line x1="15" y1="9" x2="15.01" y2="9"/></svg>
            </button>
            {showEmojiPicker && (
              <div className="absolute left-0 top-full z-50 mt-1.5 w-60 rounded-2xl border border-rule/80 bg-white p-3 shadow-xl grid grid-cols-4 gap-2 animate-in fade-in slide-in-from-top-1">
                {emojis.map(e => (
                  <button
                    key={e}
                    type="button"
                    onMouseDown={(event) => { event.preventDefault(); addEmoji(e) }}
                    className="flex size-10 items-center justify-center rounded-xl text-xl hover:bg-slate-100 hover:scale-125 transition-all cursor-pointer"
                  >
                    {e}
                  </button>
                ))}
              </div>
            )}
          </div>

          {/* Clear formatting */}
          <button
            type="button"
            title="Xóa định dạng"
            onMouseDown={(e) => { e.preventDefault(); exec("removeFormat") }}
            className="rounded-lg p-1.5 transition hover:bg-white hover:text-navy hover:shadow-2xs cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="4" y1="7" x2="16" y2="7"/><line x1="10" y1="7" x2="10" y2="20"/><line x1="17" y1="15" x2="21" y2="19"/><line x1="21" y1="15" x2="17" y2="19"/></svg>
          </button>
        </div>
      )}

      {/* Editor Content Area */}
      <div
        ref={contentRef}
        contentEditable={!disabled && !uploading && !busy}
        onInput={handleInput}
        onMouseUp={saveSelection}
        onKeyUp={saveSelection}
        onSelect={saveSelection}
        data-placeholder={placeholder}
        className={`rich-text-content min-h-[170px] max-h-[380px] overflow-y-auto px-5 py-4 text-[15px] leading-relaxed text-[#111827] outline-none empty:before:text-[#94A3B8] empty:before:content-[attr(data-placeholder)] [&_img]:my-3 [&_img]:max-h-80 [&_img]:rounded-xl [&_img]:border [&_img]:border-rule/50 [&_img]:shadow-sm whitespace-pre-wrap break-words [overflow-wrap:break-word] selection:bg-brand/20 selection:text-inherit [&_*::selection]:bg-brand/20 [&_*::selection]:text-inherit [&_ol]:list-decimal [&_ol]:pl-6 [&_ol]:my-2 [&_ul]:list-disc [&_ul]:pl-6 [&_ul]:my-2 [&_li]:my-0.5 [&_blockquote]:border-l-4 [&_blockquote]:border-brand/70 [&_blockquote]:bg-slate-50/80 [&_blockquote]:py-1.5 [&_blockquote]:px-3.5 [&_blockquote]:my-3 [&_blockquote]:italic [&_blockquote]:text-ink-soft [&_blockquote]:rounded-r-lg ${
          !showFormatting && !uploading && !notice && !uploadError ? "rounded-t-2xl" : ""
        }`}
      />

      {/* Bottom Action Bar */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-rule/60 bg-white px-4 py-3 rounded-b-2xl">
        <div className="flex items-center gap-1.5">
          {/* Toggle Formatting bar (Aa) */}
          <button
            type="button"
            title={showFormatting ? "Ẩn thanh định dạng" : "Hiện thanh định dạng"}
            onClick={() => setShowFormatting(!showFormatting)}
            className={`rounded-lg px-2.5 py-1.5 text-xs font-bold transition hover:bg-slate-100 cursor-pointer ${
              showFormatting ? "bg-slate-100 text-brand" : "text-ink-soft hover:text-navy"
            }`}
          >
            Aa
          </button>

          {/* Quick attach image button (Max 3 images) */}
          <button
            type="button"
            title={attachedImages.length >= 3 ? "Đã đạt tối đa 3 ảnh trong bài" : "Chọn ảnh đính kèm (tối đa 3 ảnh)"}
            disabled={uploading || disabled || busy}
            onClick={() => {
              if (attachedImages.length >= 3) {
                setUploadError("Bạn chỉ có thể tải lên tối đa 3 ảnh cho mỗi bài viết.")
                return
              }
              fileInputRef.current?.click()
            }}
            className="rounded-lg p-2 text-ink-soft transition hover:bg-slate-100 hover:text-navy cursor-pointer disabled:opacity-50"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"><rect width="18" height="18" x="3" y="3" rx="2" ry="2"/><circle cx="9" cy="9" r="2"/><path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21"/></svg>
          </button>

          {/* Clear content (trash) */}
          <button
            type="button"
            title="Xóa toàn bộ nội dung"
            onClick={() => {
              if (contentRef.current) contentRef.current.innerHTML = ""
              onChange("")
            }}
            className="rounded-lg p-2 text-ink-soft/70 transition hover:bg-pink/40 hover:text-danger cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"><path d="M3 6h18"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
          </button>
        </div>

        {/* Right Action: Cancel & Primary Submit Button */}
        <div className="flex items-center gap-2.5">
          {onCancel && (
            <button
              type="button"
              disabled={busy || uploading}
              onClick={onCancel}
              className="rounded-xl px-4 py-2 text-sm font-semibold text-ink-soft transition hover:bg-slate-100 hover:text-navy cursor-pointer disabled:opacity-50"
            >
              Hủy
            </button>
          )}

          {onSubmit && (
            <button
              type="button"
              disabled={disabled || uploading || busy || !value.trim()}
              onClick={handleSubmit}
              className="inline-flex items-center justify-center gap-2 rounded-xl bg-brand px-5 py-2 text-sm font-semibold text-white shadow-xs transition hover:bg-brand-dark hover:shadow-sm disabled:opacity-50 cursor-pointer"
            >
              {busy || uploading ? (
                <>
                  <svg className="size-4 animate-spin text-white" viewBox="0 0 24 24" fill="none" stroke="currentColor">
                    <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4"></circle>
                    <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8z"></path>
                  </svg>
                  {uploading ? "Đang tải ảnh lên Cloudinary…" : "Đang lưu bài…"}
                </>
              ) : (
                <>
                  {submitLabel}
                  <svg className="size-3.5" viewBox="0 0 24 24" fill="currentColor"><path d="M2.01 21L23 12 2.01 3 2 10l15 2-15 2z"/></svg>
                </>
              )}
            </button>
          )}
        </div>
      </div>
    </div>
  )
}
