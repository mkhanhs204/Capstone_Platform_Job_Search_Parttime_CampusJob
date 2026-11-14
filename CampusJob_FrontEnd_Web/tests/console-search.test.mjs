import test from "node:test"
import assert from "node:assert/strict"
import { filterConsoleSearchItems } from "../src/utils/consoleSearch.ts"

const sampleItems = [
  {
    key: "dash",
    label: "Tổng quan",
    href: "/manager",
    description: "Bảng điều khiển & chỉ số vận hành",
    keywords: ["dashboard", "trang chinh"],
    group: "console",
  },
  {
    key: "jobs",
    label: "Kiểm duyệt nội dung",
    href: "/manager/jobs",
    description: "Duyệt tin tuyển dụng, yêu cầu chỉnh sửa",
    keywords: ["duyet tin", "viec lam", "jobs"],
    group: "console",
  },
  {
    key: "reports",
    label: "Báo cáo vi phạm",
    href: "/manager/reports",
    description: "Xử lý khiếu nại tin, bài viết & bình luận",
    keywords: ["khieu nai", "vi pham", "report"],
    group: "console",
  },
  {
    key: "tx",
    label: "Giao dịch",
    href: "/manager/tx",
    description: "Lịch sử thanh toán, nạp & mua gói",
    keywords: ["thanh toan", "tien", "tx"],
    group: "console",
  },
  {
    key: "reviews",
    label: "Đánh giá",
    href: "/manager/reviews",
    description: "Kiểm duyệt nhận xét & xếp hạng ứng viên",
    keywords: ["nhan xet", "review", "sao"],
    group: "console",
  },
  {
    key: "portal-jobs",
    label: "Tìm việc",
    href: "#/jobs",
    description: "Danh sách việc làm bán thời gian công khai",
    keywords: ["viec lam", "tuyen dung"],
    group: "portal",
  },
]

test("filterConsoleSearchItems trả về toàn bộ danh sách khi query rỗng", () => {
  const result = filterConsoleSearchItems(sampleItems, "   ")
  assert.equal(result.length, sampleItems.length)
})

test("filterConsoleSearchItems hỗ trợ gõ tiếng Việt không dấu (đ -> d)", () => {
  const reviews = filterConsoleSearchItems(sampleItems, "danh gia")
  assert.deepEqual(
    reviews.map((i) => i.key),
    ["reviews"],
  )

  const reports = filterConsoleSearchItems(sampleItems, "bao cao")
  assert.deepEqual(
    reports.map((i) => i.key),
    ["reports"],
  )
})

test("filterConsoleSearchItems tìm theo từ khóa & mô tả, ưu tiên label khớp trước", () => {
  const payHits = filterConsoleSearchItems(sampleItems, "thanh toan")
  assert.equal(payHits[0]?.key, "tx")

  const reviewByAlias = filterConsoleSearchItems(sampleItems, "review")
  assert.equal(reviewByAlias[0]?.key, "reviews")
})

test("filterConsoleSearchItems trả về mảng rỗng khi không có mục phù hợp", () => {
  const empty = filterConsoleSearchItems(sampleItems, "khongtontai123")
  assert.equal(empty.length, 0)
})
