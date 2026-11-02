import React, { useRef, useState, useEffect } from "react"
import { apiClient, getErrorMessage } from "../api"

interface RichTextEditorProps {
  value: string
  onChange: (value: string) => void
  placeholder?: string
  disabled?: boolean
  onCancel?: () => void
  onSubmit?: () => void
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
  const [uploading, setUploading] = useState(false)
  const [uploadError, setUploadError] = useState("")
  const [showColorPicker, setShowColorPicker] = useState(false)
  const [showEmojiPicker, setShowEmojiPicker] = useState(false)
  const [showFormatting, setShowFormatting] = useState(true)
  const [fontFamily, setFontFamily] = useState(fonts[0].value)
  const [fontSize, setFontSize] = useState("3")
  const colorPickerRef = useRef<HTMLDivElement>(null)
  const emojiPickerRef = useRef<HTMLDivElement>(null)

  // Initialize content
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

  const exec = (command: string, val: string | undefined = undefined) => {
    document.execCommand(command, false, val)
    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
      contentRef.current.focus()
    }
  }

  const handleInput = () => {
    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
    }
  }

  const handleImageUpload = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]
    if (!file) return
    event.target.value = ""

    setUploading(true)
    setUploadError("")
    try {
      const formData = new FormData()
      formData.append("file", file)
      const res = await apiClient.post<{ imageUrl: string }>("/community/posts/upload-image", formData, {
        headers: { "Content-Type": "multipart/form-data" },
      })
      const imgUrl = res.data.imageUrl
      // Insert image tag at current caret or append to content
      contentRef.current?.focus()
      document.execCommand("insertImage", false, imgUrl)
      if (contentRef.current) {
        onChange(contentRef.current.innerHTML)
      }
    } catch (err: any) {
      setUploadError(getErrorMessage(err) || "Tải ảnh lên thất bại. Vui lòng thử lại.")
    } finally {
      setUploading(false)
    }
  }

  const addEmoji = (emoji: string) => {
    contentRef.current?.focus()
    document.execCommand("insertText", false, emoji)
    if (contentRef.current) {
      onChange(contentRef.current.innerHTML)
    }
    setShowEmojiPicker(false)
  }

  return (
    <div className="relative overflow-hidden rounded-xl border border-rule bg-white transition-all focus-within:border-ink-soft/45">
      {/* Uploading Banner */}
      {uploading && (
        <div className="flex items-center gap-2 bg-sky/80 px-4 py-2 text-xs font-medium text-brand animate-pulse border-b border-sky">
          <svg className="size-4 animate-spin text-brand" viewBox="0 0 24 24" fill="none" stroke="currentColor">
            <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4"></circle>
            <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8z"></path>
          </svg>
          Đang tải ảnh lên Cloudinary và quét vi phạm…
        </div>
      )}

      {/* Upload Error Banner */}
      {uploadError && (
        <div className="flex items-center justify-between bg-pink/40 px-4 py-2 text-xs font-medium text-danger border-b border-danger/20">
          <span>{uploadError}</span>
          <button type="button" onClick={() => setUploadError("")} className="text-danger hover:underline">Đóng</button>
        </div>
      )}

      {/* Editor Content Area */}
      <div
        ref={contentRef}
        contentEditable={!disabled && !uploading && !busy}
        onInput={handleInput}
        data-placeholder={placeholder}
        className="min-h-[160px] max-h-[380px] overflow-y-auto px-5 py-4 text-[15px] leading-relaxed text-[#111827] outline-none empty:before:text-[#6B7280] empty:before:content-[attr(data-placeholder)] [&_img]:my-3 [&_img]:max-h-80 [&_img]:rounded-xl [&_img]:border [&_img]:border-rule/50 [&_img]:shadow-sm [&_ul]:list-disc [&_ul]:pl-5 [&_ol]:list-decimal [&_ol]:pl-5 [&_blockquote]:border-l-4 [&_blockquote]:border-brand/40 [&_blockquote]:pl-3 [&_blockquote]:italic break-words [overflow-wrap:break-word]"
      />

      {/* Formatting Toolbar (Gmail-style Pill) */}
      {showFormatting && (
        <div className="flex flex-wrap items-center gap-1 border-t border-rule bg-snow px-3 py-1.5 text-ink-soft text-xs">
          {/* Undo / Redo */}
          <button type="button" title="Hoàn tác (Ctrl+Z)" onClick={() => exec("undo")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs">
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><path d="M3 7v6h6"/><path d="M21 17a9 9 0 0 0-9-9 9 9 0 0 0-6 2.3L3 13"/></svg>
          </button>
          <button type="button" title="Làm lại (Ctrl+Y)" onClick={() => exec("redo")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs">
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><path d="M21 7v6h-6"/><path d="M3 17a9 9 0 0 1 9-9 9 9 0 0 1 6 2.3l3 2.7"/></svg>
          </button>

          <span className="h-4 w-px bg-rule/70 mx-1" />

          {/* Font Family */}
          <select
            value={fontFamily}
            onChange={(e) => { setFontFamily(e.target.value); exec("fontName", e.target.value) }}
            className="rounded bg-transparent px-1.5 py-1 text-xs outline-none hover:bg-white cursor-pointer"
          >
            {fonts.map(f => <option key={f.label} value={f.value}>{f.label}</option>)}
          </select>

          {/* Font Size */}
          <select
            value={fontSize}
            onChange={(e) => { setFontSize(e.target.value); exec("fontSize", e.target.value) }}
            className="rounded bg-transparent px-1.5 py-1 text-xs outline-none hover:bg-white cursor-pointer"
          >
            {sizes.map(s => <option key={s.label} value={s.value}>{s.label}</option>)}
          </select>

          <span className="h-4 w-px bg-rule/70 mx-1" />

          {/* Bold, Italic, Underline */}
          <button type="button" title="In đậm (Ctrl+B)" onClick={() => exec("bold")} className="rounded px-2 py-1 font-bold hover:bg-white hover:text-navy hover:shadow-xs">B</button>
          <button type="button" title="In nghiêng (Ctrl+I)" onClick={() => exec("italic")} className="rounded px-2 py-1 italic font-serif hover:bg-white hover:text-navy hover:shadow-xs">I</button>
          <button type="button" title="Gạch chân (Ctrl+U)" onClick={() => exec("underline")} className="rounded px-2 py-1 underline hover:bg-white hover:text-navy hover:shadow-xs">U</button>

          {/* Text Color Picker */}
          <div className="relative inline-block" ref={colorPickerRef}>
            <button
              type="button"
              title="Màu chữ"
              onClick={() => setShowColorPicker(!showColorPicker)}
              className="flex items-center gap-0.5 rounded px-1.5 py-1 hover:bg-white hover:text-navy hover:shadow-xs"
            >
              <span className="font-bold underline decoration-brand decoration-2">A</span>
              <svg className="size-2.5 opacity-60" viewBox="0 0 24 24" fill="currentColor"><path d="M7 10l5 5 5-5z"/></svg>
            </button>
            {showColorPicker && (
              <div className="absolute left-0 bottom-full z-50 mb-2 w-52 rounded-xl border border-rule/70 bg-white p-2.5 shadow-xl grid grid-cols-7 gap-1.5">
                {colors.map((c) => (
                  <button
                    key={c}
                    type="button"
                    onClick={() => { exec("foreColor", c); setShowColorPicker(false) }}
                    className="size-5 rounded border border-black/10 transition-transform hover:scale-110 cursor-pointer"
                    style={{ backgroundColor: c }}
                  />
                ))}
              </div>
            )}
          </div>

          <span className="h-4 w-px bg-rule/70 mx-1" />

          {/* Alignment */}
          <button type="button" title="Căn trái" onClick={() => exec("justifyLeft")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs">
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="3" y1="6" x2="21" y2="6"/><line x1="3" y1="12" x2="15" y2="12"/><line x1="3" y1="18" x2="18" y2="18"/></svg>
          </button>
          <button type="button" title="Căn giữa" onClick={() => exec("justifyCenter")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs">
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="3" y1="6" x2="21" y2="6"/><line x1="6" y1="12" x2="18" y2="12"/><line x1="4" y1="18" x2="20" y2="18"/></svg>
          </button>

          {/* Lists */}
          <button type="button" title="Danh sách số" onClick={() => exec("insertOrderedList")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs">
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="10" y1="6" x2="21" y2="6"/><line x1="10" y1="12" x2="21" y2="12"/><line x1="10" y1="18" x2="21" y2="18"/><path d="M4 6h1v4M4 10h2M4 18h2l-2-2.5a1.5 1.5 0 0 1 2.5-1.5"/></svg>
          </button>
          <button type="button" title="Danh sách dấu chấm" onClick={() => exec("insertUnorderedList")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs">
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="9" y1="6" x2="20" y2="6"/><line x1="9" y1="12" x2="20" y2="12"/><line x1="9" y1="18" x2="20" y2="18"/><circle cx="4" cy="6" r="1.5" fill="currentColor"/><circle cx="4" cy="12" r="1.5" fill="currentColor"/><circle cx="4" cy="18" r="1.5" fill="currentColor"/></svg>
          </button>

          {/* Quote & Clear format */}
          <button type="button" title="Trích dẫn" onClick={() => exec("formatBlock", "blockquote")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs font-serif font-bold text-sm">
            “
          </button>
          <button type="button" title="Xóa định dạng" onClick={() => exec("removeFormat")} className="rounded p-1 hover:bg-white hover:text-navy hover:shadow-xs">
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="4" y1="7" x2="16" y2="7"/><line x1="10" y1="7" x2="10" y2="20"/><line x1="17" y1="15" x2="21" y2="19"/><line x1="21" y1="15" x2="17" y2="19"/></svg>
          </button>
        </div>
      )}

      {/* Bottom Action Bar (Gmail Style: Send, Aa, Attach, Emoji, Drive, Image, Trash) */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-rule/55 bg-white px-4 py-2.5">
        <div className="flex items-center gap-1.5">
          {/* Main Submit Button */}
          {onSubmit && (
            <button
              type="button"
              disabled={disabled || uploading || busy || !value.trim()}
              onClick={onSubmit}
              className="inline-flex items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-4 py-2 text-sm font-semibold text-white transition hover:bg-[#1D4ED8] disabled:opacity-50 cursor-pointer"
            >
              {busy ? "Đang đăng…" : submitLabel}
              <svg className="size-3.5" viewBox="0 0 24 24" fill="currentColor"><path d="M2.01 21L23 12 2.01 3 2 10l15 2-15 2z"/></svg>
            </button>
          )}

          {/* Toggle Formatting bar (Aa) */}
          <button
            type="button"
            title="Tùy chọn định dạng"
            onClick={() => setShowFormatting(!showFormatting)}
            className={`rounded-lg p-2 transition hover:bg-mist/70 ${showFormatting ? "bg-mist text-navy" : "text-ink-soft"}`}
          >
            <span className="text-sm font-bold leading-none">Aa</span>
          </button>

          {/* Upload Image Button (Cloudinary) */}
          <button
            type="button"
            title="Chèn ảnh (Tải lên Cloudinary)"
            disabled={uploading || disabled || busy}
            onClick={() => fileInputRef.current?.click()}
            className="rounded-lg p-2 text-ink-soft transition hover:bg-mist/70 hover:text-navy cursor-pointer disabled:opacity-50"
          >
            <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"><rect width="18" height="18" x="3" y="3" rx="2" ry="2"/><circle cx="9" cy="9" r="2"/><path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21"/></svg>
          </button>
          <input
            ref={fileInputRef}
            type="file"
            accept="image/jpeg,image/png,image/webp,image/gif"
            onChange={handleImageUpload}
            className="hidden"
          />

          {/* Emoji Picker */}
          <div className="relative inline-block" ref={emojiPickerRef}>
            <button
              type="button"
              title="Chèn biểu tượng cảm xúc"
              onClick={() => setShowEmojiPicker(!showEmojiPicker)}
              className={`rounded-lg p-2 transition hover:bg-mist/70 ${showEmojiPicker ? "bg-mist text-navy" : "text-ink-soft"}`}
            >
              <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"><circle cx="12" cy="12" r="10"/><path d="M8 14s1.5 2 4 2 4-2 4-2"/><line x1="9" y1="9" x2="9.01" y2="9"/><line x1="15" y1="9" x2="15.01" y2="9"/></svg>
            </button>
            {showEmojiPicker && (
              <div className="absolute left-0 bottom-full z-50 mb-2 w-56 rounded-2xl border border-rule/70 bg-white p-3 shadow-xl grid grid-cols-4 gap-2">
                {emojis.map(e => (
                  <button
                    key={e}
                    type="button"
                    onClick={() => addEmoji(e)}
                    className="flex size-10 items-center justify-center rounded-xl text-xl hover:bg-slate-100 hover:scale-125 transition-all cursor-pointer"
                  >
                    {e}
                  </button>
                ))}
              </div>
            )}
          </div>
        </div>

        {/* Right Action: Cancel / Clear */}
        <div className="flex items-center gap-2">
          {onCancel && (
            <button
              type="button"
              onClick={onCancel}
              className="rounded-lg px-3.5 py-1.5 text-xs font-medium text-ink-soft transition hover:bg-mist/70 hover:text-navy cursor-pointer"
            >
              Hủy
            </button>
          )}
          <button
            type="button"
            title="Xóa nội dung soạn thảo"
            onClick={() => {
              if (contentRef.current) contentRef.current.innerHTML = ""
              onChange("")
            }}
            className="rounded-full p-2 text-ink-soft/70 transition hover:bg-pink/40 hover:text-danger cursor-pointer"
          >
            <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"><path d="M3 6h18"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/></svg>
          </button>
        </div>
      </div>
    </div>
  )
}
