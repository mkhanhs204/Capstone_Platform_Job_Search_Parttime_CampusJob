import jsQR from "jsqr"

export interface ParsedCccdQr {
  rawPayload: string
  idNumber: string
  fullName: string
  dateOfBirth: string
  gender: string
}

/**
 * Giải mã chuỗi QR từ thẻ CCCD gắn chip Việt Nam:
 * Định dạng chuẩn Bộ Công An: SốCCCD|SốCMND|HọTên|ddMMyyyy|GiớiTính|NơiThườngTrú|NgàyCấp
 * (Chỉ giữ lại các trường cần thiết, loại bỏ địa chỉ thường trú chi tiết theo NĐ 13/2023/NĐ-CP)
 */
export function parseCccdQrPayload(raw: string): ParsedCccdQr | null {
  const trimmed = raw.trim()
  if (!trimmed) return null

  const parts = trimmed.split("|")
  if (parts.length < 5) return null

  const idNumber = parts[0].trim()
  if (!/^\d{12}$/.test(idNumber)) return null

  const fullName = parts[2].trim()
  const rawDob = parts[3].trim()
  let dateOfBirth = rawDob
  if (/^\d{8}$/.test(rawDob)) {
    dateOfBirth = `${rawDob.slice(0, 2)}/${rawDob.slice(2, 4)}/${rawDob.slice(4, 8)}`
  }

  const gender = parts[4].trim()

  return {
    rawPayload: trimmed,
    idNumber,
    fullName,
    dateOfBirth,
    gender,
  }
}

/**
 * Quét mã QR trực tiếp từ file ảnh mặt trước CCCD trên trình duyệt (Client-side).
 */
export async function scanCccdQrFromFile(file: File): Promise<ParsedCccdQr | null> {
  const imageUrl = URL.createObjectURL(file)
  try {
    const img = await new Promise<HTMLImageElement>((resolve, reject) => {
      const el = new Image()
      el.onload = () => resolve(el)
      el.onerror = () => reject(new Error("Không thể đọc dữ liệu ảnh"))
      el.src = imageUrl
    })

    const maxDim = 1600
    const scale = Math.min(1, maxDim / Math.max(img.width, img.height))
    const w = Math.max(1, Math.round(img.width * scale))
    const h = Math.max(1, Math.round(img.height * scale))

    const canvas = document.createElement("canvas")
    canvas.width = w
    canvas.height = h
    const ctx = canvas.getContext("2d")
    if (!ctx) return null

    ctx.drawImage(img, 0, 0, w, h)
    const imageData = ctx.getImageData(0, 0, w, h)
    const code = jsQR(imageData.data, imageData.width, imageData.height, {
      inversionAttempts: "attemptBoth",
    })
    if (code?.data) {
      return parseCccdQrPayload(code.data)
    }

    // Thử crop góc trên bên phải thẻ CCCD (nơi đặt mã QR) để tăng tỷ lệ đọc khi ảnh chụp cả thẻ lớn
    const qrCropX = Math.floor(w * 0.55)
    const qrCropW = w - qrCropX
    const qrCropH = Math.floor(h * 0.55)
    if (qrCropW > 60 && qrCropH > 60) {
      const cropData = ctx.getImageData(qrCropX, 0, qrCropW, qrCropH)
      const cropCode = jsQR(cropData.data, cropData.width, cropData.height, {
        inversionAttempts: "attemptBoth",
      })
      if (cropCode?.data) {
        return parseCccdQrPayload(cropCode.data)
      }
    }

    return null
  } finally {
    URL.revokeObjectURL(imageUrl)
  }
}

/**
 * Quét mã QR từ một frame video Webcam đang chạy.
 */
export function scanCccdQrFromVideo(video: HTMLVideoElement): ParsedCccdQr | null {
  if (video.readyState < 2 || video.videoWidth === 0 || video.videoHeight === 0) {
    return null
  }

  const canvas = document.createElement("canvas")
  canvas.width = video.videoWidth
  canvas.height = video.videoHeight
  const ctx = canvas.getContext("2d")
  if (!ctx) return null

  ctx.drawImage(video, 0, 0, canvas.width, canvas.height)
  const imageData = ctx.getImageData(0, 0, canvas.width, canvas.height)
  const code = jsQR(imageData.data, imageData.width, imageData.height, {
    inversionAttempts: "dontInvert",
  })

  if (!code?.data) return null
  return parseCccdQrPayload(code.data)
}
