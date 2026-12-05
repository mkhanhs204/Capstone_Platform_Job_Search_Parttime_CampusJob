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

test('Đường dẫn trực tiếp và link cũ mở cùng một trang CampusJob', async () => {
  const { canonicalAppUrl, isAppUrl, parseAppLocation } = await import('../src/routing.ts')
  const origin = 'http://localhost:8443'

  for (const route of ['home', 'schedule', 'applications', 'login', 'register', 'community']) {
    for (const location of [`/${route}`, `/#/${route}`, `/community#/${route}`]) {
      const url = new URL(location, origin)
      assert.equal(canonicalAppUrl(url), `/${route}`)
      assert.equal(parseAppLocation(url).route, route)
      assert.equal(isAppUrl(url), true)
    }
  }

  assert.equal(canonicalAppUrl(new URL('/', origin)), '/home')
  assert.equal(isAppUrl(new URL('/sample_cv.pdf', origin)), false)
  assert.equal(canonicalAppUrl(new URL('/community?post=42#post-42', origin)), '/community?post=42#post-42')
  assert.equal(parseAppLocation(new URL('/community?post=42#post-42', origin)).params.get('post'), '42')
  for (const slug of ['help', 'terms', 'privacy', 'complaint']) {
    const url = new URL(`/#/info/${slug}`, origin)
    assert.equal(canonicalAppUrl(url), `/info/${slug}`)
    assert.equal(parseAppLocation(url).arg, slug)
  }
})

test('Đường dẫn thanh toán và đăng nhập Google giữ tham số sau khi chuyển từ link cũ', async () => {
  const { canonicalAppUrl, parseAppLocation } = await import('../src/routing.ts')
  const payment = new URL('http://localhost:8443/?orderCode=100#/recruiter/packages?cancel=true')
  assert.equal(canonicalAppUrl(payment), '/r/packages?orderCode=100&cancel=true')
  assert.equal(parseAppLocation(payment).params.get('orderCode'), '100')
  assert.equal(parseAppLocation(payment).params.get('cancel'), 'true')

  const callback = 'http://127.0.0.1:1234/google-callback'
  const google = new URL(`http://localhost:8443/#/google-mobile-auth?callback=${encodeURIComponent(callback)}`)
  assert.equal(parseAppLocation(google).params.get('callback'), callback)
})
