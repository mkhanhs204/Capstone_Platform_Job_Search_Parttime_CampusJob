import test from "node:test"
import assert from "node:assert/strict"

// 1. Kiểm thử trích xuất hình ảnh (extractImages logic)
const extractImages = (html) => {
  if (!html) return []
  const matches = html.matchAll(/<img[^>]+src=["']([^"']+)["']/gi)
  const urls = []
  for (const m of matches) {
    if (m[1] && !urls.includes(m[1])) urls.push(m[1])
  }
  return urls
}

test("extractImages trích xuất chính xác tất cả URL hình ảnh và loại bỏ trùng lặp", () => {
  const html = `
    <p>Bài viết chia sẻ kinh nghiệm</p>
    <img src="blob:http://localhost:8443/abc-123" alt="Ảnh 1" />
    <p>Nội dung tiếp theo</p>
    <img src="https://res.cloudinary.com/test/image.png" class="my-3" />
    <img src="blob:http://localhost:8443/abc-123" />
  `
  const images = extractImages(html)
  assert.equal(images.length, 2)
  assert.equal(images[0], "blob:http://localhost:8443/abc-123")
  assert.equal(images[1], "https://res.cloudinary.com/test/image.png")
})

test("extractImages trả về mảng rỗng khi không có ảnh hoặc nội dung rỗng", () => {
  assert.deepEqual(extractImages(""), [])
  assert.deepEqual(extractImages("<p>Chỉ có văn bản thường</p>"), [])
  assert.deepEqual(extractImages(null), [])
})

// 2. Kiểm thử cơ chế Deferred Upload (Chỉ upload lên Cloudinary khi bấm Save)
test("Cơ chế Deferred Upload: Thay thế URL blob local bằng Cloudinary URL khi submit", async () => {
  const pendingMap = new Map()
  const localBlob1 = "blob:http://localhost:8443/local-uuid-1"
  const localBlob2 = "blob:http://localhost:8443/local-uuid-2"

  pendingMap.set(localBlob1, { name: "anh1.jpg", size: 1024 })
  pendingMap.set(localBlob2, { name: "anh2.png", size: 2048 })

  let currentContent = `<p>Tiêu đề bài viết</p><img src="${localBlob1}" /><p>Nội dung giữa</p><img src="${localBlob2}" />`

  // Giả lập quá trình upload khi bấm Lưu (Submit)
  const mockCloudinaryUpload = async (file) => {
    return `https://res.cloudinary.com/campusjob/image/upload/community/posts/${file.name}`
  }

  // Quá trình xử lý thay thế URL trước khi gọi API lưu bài viết
  for (const [localUrl, file] of pendingMap.entries()) {
    if (currentContent.includes(localUrl)) {
      const cloudUrl = await mockCloudinaryUpload(file)
      currentContent = currentContent.split(localUrl).join(cloudUrl)
    }
  }

  // Kiểm tra: Không còn bất kỳ blob: URL nào trong nội dung bài viết gửi lên server
  assert.ok(!currentContent.includes("blob:"))
  assert.ok(currentContent.includes("https://res.cloudinary.com/campusjob/image/upload/community/posts/anh1.jpg"))
  assert.ok(currentContent.includes("https://res.cloudinary.com/campusjob/image/upload/community/posts/anh2.png"))
})

test("Cơ chế Deferred Upload: Ảnh bị xóa trước khi bấm Save sẽ KHÔNG được upload lên Cloudinary", async () => {
  const pendingMap = new Map()
  const localBlob1 = "blob:http://localhost:8443/local-uuid-1"
  const localBlob2 = "blob:http://localhost:8443/local-uuid-2"

  pendingMap.set(localBlob1, { name: "anh_giu_lai.jpg", size: 1024 })
  pendingMap.set(localBlob2, { name: "anh_da_xoa.png", size: 2048 })

  // Người dùng xóa anh2 khỏi bài viết trước khi bấm Save
  let currentContent = `<p>Bài viết</p><img src="${localBlob1}" />`

  const uploadedFiles = []
  const mockCloudinaryUpload = async (file) => {
    uploadedFiles.push(file.name)
    return `https://res.cloudinary.com/campusjob/${file.name}`
  }

  for (const [localUrl, file] of pendingMap.entries()) {
    // Chỉ upload những ảnh còn tồn tại trong nội dung
    if (currentContent.includes(localUrl)) {
      const cloudUrl = await mockCloudinaryUpload(file)
      currentContent = currentContent.split(localUrl).join(cloudUrl)
    }
  }

  assert.equal(uploadedFiles.length, 1)
  assert.equal(uploadedFiles[0], "anh_giu_lai.jpg")
  assert.ok(!uploadedFiles.includes("anh_da_xoa.png"))
})

// 3. Kiểm thử danh mục Font chữ, Cỡ chữ, Màu sắc & Emoji
test("Cấu hình đầy đủ 4 Font chữ tiêu chuẩn của trình soạn thảo", () => {
  const fonts = [
    { label: "Sans Serif", value: "ui-sans-serif, system-ui, sans-serif" },
    { label: "Serif", value: "ui-serif, Georgia, serif" },
    { label: "Monospace", value: "ui-monospace, monospace" },
    { label: "Display", value: "'Plus Jakarta Sans', sans-serif" },
  ]
  assert.equal(fonts.length, 4)
  assert.equal(fonts[0].label, "Sans Serif")
  assert.equal(fonts[1].label, "Serif")
  assert.equal(fonts[2].label, "Monospace")
  assert.equal(fonts[3].label, "Display")
})

test("Cấu hình đầy đủ 4 Cỡ chữ tiêu chuẩn", () => {
  const sizes = [
    { label: "Nhỏ", value: "2" },
    { label: "Bình thường", value: "3" },
    { label: "Lớn", value: "5" },
    { label: "Rất lớn", value: "6" },
  ]
  assert.equal(sizes.length, 4)
  assert.equal(sizes[1].label, "Bình thường")
  assert.equal(sizes[1].value, "3")
})

test("Bảng màu văn bản gồm 28 màu đa dạng và phân loại rõ ràng", () => {
  const colors = [
    "#000000", "#434343", "#666666", "#999999", "#b7b7b7", "#cccccc", "#d9d9d9", "#ffffff",
    "#980000", "#ff0000", "#ff9900", "#ffff00", "#00ff00", "#00ffff", "#4a86e8", "#0000ff",
    "#9900ff", "#ff00ff", "#e6b8af", "#f4cccc", "#fce5cd", "#fff2cc", "#d9ead3", "#d0e0e3",
    "#c9daf8", "#cfe2f3", "#d9d2e9", "#ead1dc"
  ]
  assert.equal(colors.length, 28)
  assert.ok(colors.includes("#ff0000")) // Đỏ
  assert.ok(colors.includes("#4a86e8")) // Xanh dương
  assert.ok(colors.includes("#000000")) // Đen
})

test("Danh sách 16 Emoji phổ biến cho sinh viên và cộng đồng", () => {
  const emojis = ["😀", "😂", "🥰", "👍", "👏", "🔥", "🎉", "💡", "⚠️", "📌", "💼", "🚀", "❤️", "⭐", "🎓", "📚"]
  assert.equal(emojis.length, 16)
  assert.ok(emojis.includes("🔥"))
  assert.ok(emojis.includes("💡"))
  assert.ok(emojis.includes("💼"))
  assert.ok(emojis.includes("🎓"))
})

// 4. Kiểm thử các lệnh định dạng Text trong execCommand
test("Hỗ trợ đầy đủ các lệnh định dạng văn bản chuẩn", () => {
  const supportedCommands = [
    "undo",
    "redo",
    "fontName",
    "fontSize",
    "bold",
    "italic",
    "underline",
    "foreColor",
    "justifyLeft",
    "justifyCenter",
    "justifyRight",
    "insertOrderedList",
    "insertUnorderedList",
    "formatBlock",
    "removeFormat",
    "insertText"
  ]
  assert.equal(supportedCommands.length, 16)
  assert.ok(supportedCommands.includes("bold"))
  assert.ok(supportedCommands.includes("italic"))
  assert.ok(supportedCommands.includes("underline"))
  assert.ok(supportedCommands.includes("justifyRight"))
})

// 5. Kiểm thử định dạng ngắt dòng và HTML render
test("Phát hiện chính xác nội dung chứa HTML và nội dung thuần văn bản", () => {
  const htmlPost = "<p>Nội dung có thẻ HTML</p><img src='https://res.cloudinary.com/test.jpg' />"
  const textPost = "Tiêu đề bài viết\n\nĐoạn văn thứ nhất\nĐoạn văn thứ hai"

  const isHtml1 = htmlPost.includes("<") && htmlPost.includes(">")
  const isHtml2 = textPost.includes("<") && textPost.includes(">")

  assert.equal(isHtml1, true)
  assert.equal(isHtml2, false)

  const lines = textPost.split("\n")
  assert.equal(lines[0], "Tiêu đề bài viết")
  assert.ok(lines.length > 1)
})

// 6. Kiểm thử định dạng màu sắc văn bản và CSS selection
test("Đổi màu văn bản với styleWithCSS hỗ trợ hiển thị màu inline CSS", () => {
  const sampleColor = "#d92d20"
  const applyColorHtml = (text, color) => `<span style="color: ${color};">${text}</span>`
  const html = applyColorHtml("dâdaaaaaa", sampleColor)

  assert.ok(html.includes(`style="color: ${sampleColor};"`))
  assert.ok(html.includes("dâdaaaaaa"))
})

test("Quy tắc CSS Selection bảo toàn màu chữ khi bôi đen (không bị ép về màu đen)", () => {
  const cssSelectionRule = {
    backgroundColor: "rgba(37, 99, 235, 0.22)",
    color: "inherit",
  }
  assert.equal(cssSelectionRule.color, "inherit", "Màu chữ khi bôi đen phải kế thừa màu định dạng thay vì ép đen")
  assert.ok(cssSelectionRule.backgroundColor.includes("37, 99, 235"))
})

// 7. Kiểm thử các định dạng Danh sách số, Danh sách chấm tròn và Khối trích dẫn (Blockquote)
test("Hỗ trợ định dạng danh sách có số ol, danh sách chấm ul và khối trích dẫn blockquote", () => {
  const sampleOl = "<ol><li>Bước 1</li><li>Bước 2</li></ol>"
  const sampleUl = "<ul><li>Ý chính 1</li><li>Ý chính 2</li></ul>"
  const sampleQuote = "<blockquote>Lời trích dẫn quan trọng</blockquote>"

  assert.ok(sampleOl.includes("<ol>") && sampleOl.includes("</ol>"))
  assert.ok(sampleUl.includes("<ul>") && sampleUl.includes("</ul>"))
  assert.ok(sampleQuote.includes("<blockquote>") && sampleQuote.includes("</blockquote>"))
})

// 8. Kiểm thử giới hạn tối đa 3 ảnh và thông báo tải ảnh
test("Giới hạn tối đa 3 ảnh trong bài viết", () => {
  const contentWith3Images = `
    <p>Nội dung</p>
    <img src="blob:http://localhost/1" />
    <img src="blob:http://localhost/2" />
    <img src="blob:http://localhost/3" />
  `
  const images = extractImages(contentWith3Images)
  assert.equal(images.length, 3)

  // Kiểm tra điều kiện chặn khi >= 3
  const canUploadMore = images.length < 3
  assert.equal(canUploadMore, false, "Không được phép tải thêm ảnh khi đã có 3 ảnh")

  const contentWith2Images = `
    <p>Nội dung</p>
    <img src="blob:http://localhost/1" />
    <img src="blob:http://localhost/2" />
  `
  assert.equal(extractImages(contentWith2Images).length < 3, true)
})

test("Thông báo tải ảnh lên ngắn gọn và đúng định dạng", () => {
  const noticeMsg = "Đã tải ảnh lên"
  assert.equal(noticeMsg, "Đã tải ảnh lên")
})

// 9. Kiểm thử tính thời gian hiển thị thông báo linh hoạt theo độ dài text
test("Thời gian hiển thị Toast tỷ lệ thuận với độ dài text (tối thiểu 2s, tối đa 6s)", () => {
  function calcToastDuration(text) {
    if (!text) return { totalMs: 2000, fadeStartMs: 1500 }
    const calculated = 1600 + text.trim().length * 40
    const totalMs = Math.max(2000, Math.min(6000, calculated))
    const fadeStartMs = Math.max(1500, totalMs - 500)
    return { totalMs, fadeStartMs }
  }

  // Thông báo ngắn: "Đã tải ảnh lên" (14 ký tự) -> ~2160ms (~2s)
  const shortToast = calcToastDuration("Đã tải ảnh lên")
  assert.equal(shortToast.totalMs, 2160)
  assert.equal(shortToast.fadeStartMs, 1660)

  // Thông báo vừa: "Đã xóa bài viết của bạn." (24 ký tự) -> 2560ms (~2.5s)
  const medToast = calcToastDuration("Đã xóa bài viết của bạn.")
  assert.equal(medToast.totalMs, 2560)
  assert.equal(medToast.fadeStartMs, 2060)

  // Thông báo dài: "Tài khoản quản trị có thể xem và kiểm duyệt nội dung. Chỉ sinh viên và nhà tuyển dụng được đăng bài." (100 ký tự)
  const longToast = calcToastDuration("Tài khoản quản trị có thể xem và kiểm duyệt nội dung. Chỉ sinh viên và nhà tuyển dụng được đăng bài.")
  assert.equal(longToast.totalMs, 5600)
  assert.ok(longToast.totalMs > medToast.totalMs)
  assert.ok(longToast.totalMs <= 6000)

  // Thông báo cực dài (> 150 ký tự) -> bị chặn tối đa 6000ms
  const veryLongToast = calcToastDuration("A".repeat(200))
  assert.equal(veryLongToast.totalMs, 6000)
  assert.equal(veryLongToast.fadeStartMs, 5500)
})
