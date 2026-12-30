// Tạo lại 6 CV giả dùng cho kiểm thử che dữ liệu cá nhân: node make-cvs.mjs
// Mọi người, số điện thoại, địa chỉ trong đây đều bịa. Cần puppeteer-core của web và Chrome.
import fs from "node:fs"
import path from "node:path"
import { createRequire } from "node:module"
import { fileURLToPath } from "node:url"

const here = path.dirname(fileURLToPath(import.meta.url))
const require = createRequire(path.join(here, "../../../../../CampusJob_FrontEnd_Web/package.json"))
const puppeteer = require("puppeteer-core")
const chrome = process.env.CHROME_PATH || "C:/Program Files/Google/Chrome/Application/chrome.exe"

const page = (body, css = "") => `<!doctype html><html lang="vi"><meta charset="utf-8"><style>
body{font-family:Arial,sans-serif;font-size:11pt;line-height:1.5;margin:0;padding:24px;color:#111;background:#fff}
h1{margin:0 0 4px;font-size:20pt}h2{font-size:12pt;margin:14px 0 4px;border-bottom:1px solid #999}
p,ul{margin:2px 0}${css}</style><body>${body}</body></html>`

const cvs = {
  "thuong": page(`
<h1>TRẦN THỊ THU HÀ</h1>
<p>Ngày sinh: 07/03/2005 | Giới tính: Nữ</p>
<p>Địa chỉ: Số 5 ngõ 12 Phố Chùa Láng, Phường Láng Thượng, Đống Đa, Hà Nội</p>
<p>Điện thoại: 0900 000 011 | Email: thuha.tran@example.com</p>
<p>Facebook: facebook.com/thuha0703</p>
<h2>HỌC VẤN</h2><p>Đại học Ngoại thương, sinh viên năm 3, MSSV: DH204567. GPA 3.4/4.0</p>
<h2>KINH NGHIỆM</h2><p>Thu ngân tại Circle K, 8 tháng, ca 18:00 - 22:00. Đối soát tiền cuối ca.</p>
<h2>KỸ NĂNG</h2><ul><li>Excel thành thạo, giao tiếp tốt</li><li>IELTS 6.5</li></ul>
<h2>MỤC TIÊU</h2><p>Em là Hà, mong muốn làm ca tối trong tuần. Hà rất mong được phỏng vấn.</p>`),

  "hai-cot": page(`
<div class="g"><aside>
<h2>LIÊN HỆ</h2><p>0900000022</p><p>nam.lehoang@example.com</p><p>28 Trần Đại Nghĩa, Bách Khoa, Hai Bà Trưng</p><p>linkedin.com/in/lehoangnam</p>
<h2>THÔNG TIN</h2><p>Ngày sinh</p><p>21/11/2004</p><p>Giới tính</p><p>Nam</p>
<h2>NGOẠI NGỮ</h2><p>TOEIC 800</p></aside>
<main><h1>LÊ HOÀNG NAM</h1><p>Nam sinh viên Đại học Bách khoa Hà Nội</p>
<h2>KINH NGHIỆM</h2><p>Pha chế tại Highlands Coffee, 6 tháng. Pha máy Espresso, làm việc nhóm.</p>
<h2>DỰ ÁN</h2><p>Website bán hàng bằng ASP.NET và React.</p></main></div>`,
    ".g{display:grid;grid-template-columns:200px 1fr;gap:20px}aside{background:#f2f2f2;padding:8px}"),

  "tieng-anh": page(`
<h1>PHAM GIA BAO</h1>
<p>Date of birth: March 14, 2003 • Gender: Male</p>
<p>Address: 45 Nguyen Trai, Thanh Xuan, Ha Noi</p>
<p>Phone: +84 900 000 033 • Email: giabao.pham@example.com</p>
<p>github.com/giabao-dev</p>
<h2>SUMMARY</h2><p>My name is Bao, a 22 years old male student looking for part-time work.</p>
<h2>EXPERIENCE</h2><p>Sales assistant at Uniqlo for 12 months, weekend shifts.</p>
<h2>SKILLS</h2><p>English (IELTS 7.5), customer service, Microsoft Excel.</p>`),

  "khong-dau": page(`
<h1>NGUYEN THI KIM ANH</h1>
<p>Ngay sinh: 02-09-2005</p>
<p>Gioi tinh: Nu</p>
<p>Dia chi: so 9 ngo 3 Nguyen Khanh Toan, Cau Giay, Ha Noi</p>
<p>SDT: 0900.000.044</p>
<p>Email: kimanh.nguyen(at)example.com</p>
<h2>KINH NGHIEM</h2><p>Gia su Toan lop 9 trong 1 nam, phu huynh danh gia tot.</p>
<p>Nhan vien phuc vu nha hang 5 thang.</p>
<h2>KY NANG</h2><p>Giao tiep tieng Anh, tin hoc van phong.</p>`),

  "tham-chieu": page(`
<h1>Đỗ Minh Đức</h1>
<p>Sinh ngày 30 tháng 6 năm 2004 tại Hải Dương</p>
<p>CCCD: 030204000555 · Dân tộc Kinh</p>
<p>ĐT: 0900-000-055 · duc.dominh@example.com · Zalo: 0900000055</p>
<p>Họ tên bố: Đỗ Văn Cường</p>
<p>Nơi ở: 17 Lê Thanh Nghị, Bách Khoa, Hai Bà Trưng, Hà Nội</p>
<h2>Kinh nghiệm</h2><p>Phụ kho tại Shopee Express 4 tháng, nâng hàng, kiểm đếm.</p>
<h2>Kỹ năng</h2><p>Chịu khó, đúng giờ, lái xe máy có bằng A1.</p>
<h2>Người tham chiếu</h2>
<p>Chị Mai - Quản lý kho, 0900 000 066, mai.ql@example.com</p>
<p>Anh Tuấn - Tổ trưởng ca, 0900 000 077</p>`),
}

// Bản quét: chụp thành ảnh rồi đặt vào PDF, không còn lớp chữ.
const scanSource = cvs["thuong"]

const browser = await puppeteer.launch({ executablePath: chrome, headless: true })
try {
  const tab = await browser.newPage()
  await tab.setViewport({ width: 794, height: 1123 })
  const write = async (name, html) => {
    await tab.setContent(html, { waitUntil: "load" })
    await tab.pdf({ path: path.join(here, name + ".pdf"), format: "A4", printBackground: true })
    console.log(name, fs.statSync(path.join(here, name + ".pdf")).size)
  }
  for (const [name, html] of Object.entries(cvs)) await write(name, html)
  await tab.setContent(scanSource, { waitUntil: "load" })
  const picture = await tab.screenshot({ type: "jpeg", quality: 70, encoding: "base64" })
  await write("anh-quet", `<body style="margin:0"><img src="data:image/jpeg;base64,${picture}" style="width:100%">`)
} finally {
  await browser.close()
}
