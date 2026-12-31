export interface CameraPreset {
  center: [number, number] // [lng, lat] theo chuẩn MapLibre
  zoom: number
}

const DEFAULT_DEV_TRACKASIA_KEY = "your-trackasia-api-key"

export function getTrackAsiaApiKey(): string {
  // Phải viết đúng "import.meta.env" thì Vite mới đưa biến môi trường vào khi chạy dev; "?." cho kiểm thử chạy bằng Node.
  const envKey = import.meta.env?.VITE_TRACKASIA_API_KEY as string | undefined
  const trimmed = envKey?.trim()
  return trimmed ? trimmed : DEFAULT_DEV_TRACKASIA_KEY
}

export function getTrackAsiaVectorStyleUrl(): string {
  return `https://maps.track-asia.com/styles/v1/streets.json?key=${encodeURIComponent(getTrackAsiaApiKey())}`
}

export function getTrackAsiaRasterTileUrl(): string {
  return `https://tiles.track-asia.com/raster-tiles/v2/{z}/{x}/{y}.png?key=${encodeURIComponent(getTrackAsiaApiKey())}`
}

const PROVINCE_CAMERAS: Record<string, CameraPreset> = {
  "01": { center: [105.8048, 21.0285], zoom: 12.0 }, // Hà Nội
  "79": { center: [106.6881, 10.7769], zoom: 12.0 }, // TP. Hồ Chí Minh
  "48": { center: [108.2022, 16.0544], zoom: 12.2 }, // Đà Nẵng
  "31": { center: [106.6881, 20.8449], zoom: 12.0 }, // Hải Phòng
  "92": { center: [105.7851, 10.0452], zoom: 12.2 }, // Cần Thơ
}

// Mở mặc định tại khu vực trung tâm Hà Nội thay vì toàn Đông Nam Á [106, 16] zoom 5
export const DEFAULT_DISCOVERY_CAMERA: CameraPreset = {
  center: [105.8048, 21.0285],
  zoom: 11.8,
}

export function resolveInitialDiscoveryCamera(provinceCode?: string | null): CameraPreset {
  if (!provinceCode || provinceCode === "all") return { center: [106, 16], zoom: 4.5 }
  if (PROVINCE_CAMERAS[provinceCode]) {
    return PROVINCE_CAMERAS[provinceCode]
  }
  return DEFAULT_DISCOVERY_CAMERA
}
