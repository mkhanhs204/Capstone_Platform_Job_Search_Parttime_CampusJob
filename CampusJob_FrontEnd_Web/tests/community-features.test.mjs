import test from 'node:test'
import assert from 'node:assert/strict'
import { formatRelativeTime } from '../src/utils/communityPresentation.ts'

test('formatRelativeTime hiển thị thời gian tương đối thân thiện tiếng Việt', () => {
  const now = new Date()
  
  // Vừa xong (< 1 phút)
  const justNow = new Date(now.getTime() - 30 * 1000).toISOString()
  assert.equal(formatRelativeTime(justNow), 'Vừa xong')

  // Phút trước
  const tenMinsAgo = new Date(now.getTime() - 10 * 60 * 1000).toISOString()
  assert.equal(formatRelativeTime(tenMinsAgo), '10 phút trước')

  // Giờ trước
  const twoHoursAgo = new Date(now.getTime() - 2 * 60 * 60 * 1000).toISOString()
  assert.equal(formatRelativeTime(twoHoursAgo), '2 giờ trước')

  // Hôm qua
  const yesterday = new Date(now.getTime() - 26 * 60 * 60 * 1000).toISOString()
  assert.equal(formatRelativeTime(yesterday), 'Hôm qua')

  // Ngày trước
  const threeDaysAgo = new Date(now.getTime() - 3 * 24 * 60 * 60 * 1000).toISOString()
  assert.equal(formatRelativeTime(threeDaysAgo), '3 ngày trước')
})

test('calcToastDuration tính toán thời lượng hiển thị chính xác theo độ dài ký tự', () => {
  function calcToastDuration(text) {
    if (!text) return { totalMs: 2000, fadeStartMs: 1500 }
    const calculated = 1600 + text.trim().length * 40
    const totalMs = Math.max(2000, Math.min(6000, calculated))
    const fadeStartMs = Math.max(1500, totalMs - 500)
    return { totalMs, fadeStartMs }
  }

  // Text ngắn dưới 10 ký tự => chạm min 2000ms
  assert.deepEqual(calcToastDuration('OK'), { totalMs: 2000, fadeStartMs: 1500 })

  // Text 30 ký tự => 1600 + 30 * 40 = 2800ms
  assert.deepEqual(calcToastDuration('Đã lưu bài viết vào mục đã lưu'), { totalMs: 2800, fadeStartMs: 2300 })

  // Text rất dài vượt 150 ký tự => chạm max 6000ms
  const longText = 'A'.repeat(200)
  assert.deepEqual(calcToastDuration(longText), { totalMs: 6000, fadeStartMs: 5500 })
})

test('Điều hướng từ trang cộng đồng /community sang các trang khác thông qua canonicalAppUrl và parseAppLocation', async () => {
  const { canonicalAppUrl, parseAppLocation } = await import('../src/routing.ts')

  // Khi ở trang /community không có hash: giữ nguyên /community
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/community')), '/community')
  assert.equal(parseAppLocation(new URL('http://localhost:8443/community')).route, 'community')

  // Khi click link Khám phá (#/home) từ /community: chuyển sang /#/home
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/community#/home')), '/#/home')
  assert.equal(parseAppLocation(new URL('http://localhost:8443/community#/home')).route, 'home')

  // Khi click link Lịch rảnh/bận (#/schedule) từ /community: chuyển sang /#/schedule
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/community#/schedule')), '/#/schedule')
  assert.equal(parseAppLocation(new URL('http://localhost:8443/community#/schedule')).route, 'schedule')

  // Khi click link Ứng tuyển & Đã lưu (#/applications) từ /community: chuyển sang /#/applications
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/community#/applications')), '/#/applications')
  assert.equal(parseAppLocation(new URL('http://localhost:8443/community#/applications')).route, 'applications')

  // Khi click Đăng nhập (#/login) hoặc Đăng ký (#/register) từ /community
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/community#/login')), '/#/login')
  assert.equal(parseAppLocation(new URL('http://localhost:8443/community#/login')).route, 'login')
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/community#/register')), '/#/register')
  assert.equal(parseAppLocation(new URL('http://localhost:8443/community#/register')).route, 'register')

  // Khi click lại vào Cộng đồng (#/community) từ bất kỳ đâu: chuẩn hóa về /community
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/#/community')), '/community')
  assert.equal(canonicalAppUrl(new URL('http://localhost:8443/community#/community')), '/community')
})
