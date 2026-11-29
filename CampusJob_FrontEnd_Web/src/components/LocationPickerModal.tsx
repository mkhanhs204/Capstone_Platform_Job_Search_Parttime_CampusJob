import { useEffect, useState, useRef } from "react"
import * as maplibregl from "maplibre-gl"
import maplibreglWorker from "maplibre-gl/dist/maplibre-gl-worker.mjs?url"
import "maplibre-gl/dist/maplibre-gl.css"
import { isWebGL2Supported } from "./JobLocationMap"

// Cấu hình URL Web Worker cho MapLibre tương thích hoàn toàn với Vite
try {
  maplibregl.setWorkerUrl(maplibreglWorker)
} catch {}
import { recruitersApi, type GeocodeResultDto } from "../api"
import { getTrackAsiaApiKey, getTrackAsiaVectorStyleUrl } from "../config/mapConfig"
import { Button } from "./ui"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"

export interface LocationPickerModalProps {
  isOpen: boolean
  onClose: () => void
  onConfirm: (location: {
    address: string
    latitude: number
    longitude: number
    formattedAddress?: string
    isFallback?: boolean
    locationOrigin?: "RecruiterConfirmedPin"
  }) => void
  initialAddress?: string
  initialLatitude?: number | null
  initialLongitude?: number | null
  initialProvider?: "trackasia" | "google"
  title?: string
  subtitle?: string
}

export interface PlaceSuggestion {
  name: string
  label: string
  lat: number
  lng: number
}

declare global {
  interface Window {
    __CJS_LOCATION_PICKER_TEST_API?: {
      pickRealPin: (lat: number, lng: number, label?: string) => void
    }
  }
}

const DEFAULT_VIEW_LAT = 21.0285
const DEFAULT_VIEW_LNG = 105.8048

function isUsableCoordinate(lat?: number | null, lng?: number | null): boolean {
  return (
    typeof lat === "number" &&
    typeof lng === "number" &&
    Number.isFinite(lat) &&
    Number.isFinite(lng) &&
    lat >= -90 &&
    lat <= 90 &&
    lng >= -180 &&
    lng <= 180 &&
    (Math.abs(lat) > 1e-6 || Math.abs(lng) > 1e-6)
  )
}

function canUseWebGlInModal(): boolean {
  if (typeof window === "undefined") return false
  if ((window as unknown as { __CJS_FORCE_DISABLE_WEBGL?: boolean }).__CJS_FORCE_DISABLE_WEBGL === true) {
    return false
  }
  return isWebGL2Supported()
}

// Cấu hình Google Maps Raster Tiles cho MapLibre
const GOOGLE_MAPS_STYLE: maplibregl.StyleSpecification = {
  version: 8,
  sources: {
    "google-tiles": {
      type: "raster",
      tiles: [
        "https://mt0.google.com/vt/lyrs=m&x={x}&y={y}&z={z}",
        "https://mt1.google.com/vt/lyrs=m&x={x}&y={y}&z={z}",
        "https://mt2.google.com/vt/lyrs=m&x={x}&y={y}&z={z}",
        "https://mt3.google.com/vt/lyrs=m&x={x}&y={y}&z={z}",
      ],
      tileSize: 256,
      attribution: "&copy; Google Maps",
    },
  },
  layers: [
    {
      id: "google-tiles-layer",
      type: "raster",
      source: "google-tiles",
      minzoom: 0,
      maxzoom: 22,
    },
  ],
}

// Danh sách các địa điểm mẫu phổ biến (Campus/Đại học lớn) để chọn nhanh
const QUICK_CAMPUS_PRESETS = [
  { name: "ĐH FPT Hà Nội", query: "Trường Đại học FPT Hà Nội, Khu CNC Hòa Lạc, Thạch Thất, Hà Nội", lat: 21.0134, lng: 105.5253 },
  { name: "ĐH Bách Khoa Hà Nội", query: "Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội", lat: 21.0056, lng: 105.8433 },
  { name: "ĐH Quốc Gia Hà Nội", query: "144 Xuân Thủy, Cầu Giấy, Hà Nội", lat: 21.0378, lng: 105.7828 },
  { name: "KTX Khu B, ĐHQG TP.HCM", query: "Ký túc xá Khu B, ĐHQG TP.HCM, Dĩ An, Bình Dương", lat: 10.8798, lng: 106.8045 },
  { name: "ĐH Bách Khoa TP.HCM", query: "268 Lý Thường Kiệt, Quận 10, TP.HCM", lat: 10.7726, lng: 106.6578 },
]

// Hàm tạo phần tử ghim đỏ 📍 SVG tương tác kèm nhãn tooltip và sóng radar
const createMarkerElement = (label: string): HTMLElement => {
  const container = document.createElement("div")
  container.className = "trackasia-custom-marker"
  container.style.cssText =
    "position: relative; display: flex; flex-direction: column; align-items: center; cursor: grab; pointer-events: auto; user-select: none;"

  container.innerHTML = `
    <!-- Nhãn Tooltip tên vị trí -->
    <div class="marker-tooltip-badge" style="
      background-color: #ffffff;
      color: #0b1a4a;
      border: 1.5px solid #d9e3f7;
      border-radius: 9999px;
      padding: 4px 12px;
      font-weight: 700;
      font-size: 12px;
      box-shadow: 0 4px 14px rgba(0, 0, 0, 0.18);
      white-space: nowrap;
      margin-bottom: 6px;
      max-width: 260px;
      overflow: hidden;
      text-overflow: ellipsis;
      transition: all 0.2s ease;
    ">
      📍 <span class="marker-tooltip-text"></span>
    </div>

    <!-- Sóng radar tỏa tròn phát sáng tại tâm cắm ghim -->
    <div style="
      position: absolute;
      bottom: 0;
      left: 50%;
      transform: translate(-50%, 50%);
      width: 32px;
      height: 32px;
      border-radius: 50%;
      background-color: rgba(239, 68, 68, 0.45);
      animation: ping 1.8s cubic-bezier(0, 0, 0.2, 1) infinite;
      pointer-events: none;
    "></div>

    <!-- Thân ghim màu đỏ bóng đổ sắc nét -->
    <div style="
      position: relative;
      background: linear-gradient(135deg, #ef4444 0%, #b91c1c 100%);
      color: white;
      width: 40px;
      height: 40px;
      border-radius: 50% 50% 50% 0;
      transform: rotate(-45deg);
      display: flex;
      align-items: center;
      justify-content: center;
      box-shadow: 0 6px 18px rgba(0,0,0,0.38);
      border: 3px solid #ffffff;
    ">
      <!-- Tâm ghim tròn trắng -->
      <div style="width: 14px; height: 14px; background: white; border-radius: 50%; transform: rotate(45deg); box-shadow: inset 0 1px 3px rgba(0,0,0,0.25);"></div>
    </div>

    <!-- Bóng đổ chân cắm ghim -->
    <div style="
      width: 16px;
      height: 6px;
      background: rgba(0,0,0,0.35);
      border-radius: 50%;
      filter: blur(1.5px);
      margin-top: 2px;
    "></div>
  `
  const tooltip = container.querySelector(".marker-tooltip-text")
  if (tooltip) tooltip.textContent = label || "Vị trí làm việc đã chọn"
  return container
}

export default function LocationPickerModal({
  isOpen,
  onClose,
  onConfirm,
  initialAddress = "",
  initialLatitude = null,
  initialLongitude = null,
  initialProvider = "trackasia",
  title = "Chọn vị trí làm việc trên bản đồ",
  subtitle = "Đặt vị trí làm việc và kiểm tra bản đồ để hệ thống gợi ý việc làm gần sinh viên hơn.",
}: LocationPickerModalProps) {
  const [searchQuery, setSearchQuery] = useState(initialAddress)
  const [lat, setLat] = useState<number>(isUsableCoordinate(initialLatitude, initialLongitude) ? initialLatitude! : DEFAULT_VIEW_LAT)
  const [lng, setLng] = useState<number>(isUsableCoordinate(initialLatitude, initialLongitude) ? initialLongitude! : DEFAULT_VIEW_LNG)
  const [hasValidPin, setHasValidPin] = useState<boolean>(() => isUsableCoordinate(initialLatitude, initialLongitude))
  const [displayAddress, setDisplayAddress] = useState(initialAddress)
  const [loading, setLoading] = useState(false)
  useBodyScrollLock(isOpen)
  const [errorMsg, setErrorMsg] = useState("")
  const [successMsg, setSuccessMsg] = useState("")
  const [mapProvider, setMapProvider] = useState<"trackasia" | "google">(initialProvider)

  // Trạng thái cho Dropdown gợi ý địa điểm (Autocomplete)
  const [suggestions, setSuggestions] = useState<PlaceSuggestion[]>([])
  const [showSuggestions, setShowSuggestions] = useState(false)
  const [isSearchingSuggestions, setIsSearchingSuggestions] = useState(false)

  const mapContainerRef = useRef<HTMLDivElement>(null)
  const mapInstanceRef = useRef<maplibregl.Map | null>(null)
  const markerRef = useRef<maplibregl.Marker | null>(null)
  const markerElementRef = useRef<HTMLElement | null>(null)
  const latRef = useRef(lat)
  const lngRef = useRef(lng)
  const hasValidPinRef = useRef(hasValidPin)
  const displayAddressRef = useRef(displayAddress)
  const searchContainerRef = useRef<HTMLDivElement>(null)
  const searchDebounceRef = useRef<ReturnType<typeof setTimeout> | null>(null)
  const autocompleteAbortRef = useRef<AbortController | null>(null)
  const reverseAbortRef = useRef<AbortController | null>(null)
  const lastReverseGeocodedAddressRef = useRef<string | null>(null)
  const searchSeqRef = useRef(0)

  // Khóa thứ tự thống nhất cho MỌI thao tác vị trí (tìm địa chỉ, bấm bản đồ, kéo ghim, gợi ý, preset, GPS):
  // hủy ngay request cũ đang treo và giải phóng trạng thái loading nếu thao tác mới không cần chờ tải.
  const beginLocationAction = (startLoading = false): number => {
    searchSeqRef.current += 1
    if (reverseAbortRef.current) {
      reverseAbortRef.current.abort()
      reverseAbortRef.current = null
    }
    setLoading(startLoading)
    return searchSeqRef.current
  }

  // Đồng bộ ref
  useEffect(() => {
    latRef.current = lat
    lngRef.current = lng
    hasValidPinRef.current = hasValidPin
    displayAddressRef.current = displayAddress
  }, [lat, lng, hasValidPin, displayAddress])

  const syncMarkerPinVisual = (valid: boolean, labelText?: string) => {
    if (markerElementRef.current) {
      markerElementRef.current.style.opacity = valid ? "1" : "0.38"
    }
    if (labelText !== undefined) {
      updateTooltipLabel(labelText)
    }
  }

  // Cập nhật text nhãn tooltip của ghim
  const updateTooltipLabel = (text: string) => {
    if (markerElementRef.current) {
      const textSpan = markerElementRef.current.querySelector(".marker-tooltip-text")
      if (textSpan) {
        textSpan.textContent = text || "Vị trí làm việc đã chọn"
      }
    }
  }

  // Tra cứu tên địa danh/địa chỉ ngược từ tọa độ qua TrackAsia (Reverse Geocoding)
  // Có gắn khóa phiên bản (expectedSeq) + AbortController để phản hồi chậm của ghim A không bao giờ ghi đè lên ghim B.
  const reverseGeocode = async (latitude: number, longitude: number, expectedSeq: number) => {
    if (reverseAbortRef.current) {
      reverseAbortRef.current.abort()
    }
    const controller = new AbortController()
    reverseAbortRef.current = controller

    try {
      const apiKey = encodeURIComponent(getTrackAsiaApiKey())
      const url = `https://maps.track-asia.com/api/v2/geocode/json?latlng=${latitude},${longitude}&new_admin=true&key=${apiKey}`
      const res = await fetch(url, { signal: controller.signal })
      if (controller.signal.aborted || expectedSeq !== searchSeqRef.current) return
      if (res.ok) {
        const data = await res.json()
        if (controller.signal.aborted || expectedSeq !== searchSeqRef.current) return
        if (data.status === "OK" && Array.isArray(data.results) && data.results.length > 0) {
          const addr = data.results[0].formatted_address
          if (addr) {
            lastReverseGeocodedAddressRef.current = addr
            setDisplayAddress(addr)
            displayAddressRef.current = addr
            setSearchQuery(addr)
            updateTooltipLabel(addr)
          }
        }
      }
    } catch (e: any) {
      if (e?.name !== "AbortError") {
        console.warn("TrackAsia Reverse Geocoding failed:", e)
      }
    }
  }

  // Đặt ghim thật từ thao tác trực tiếp trên bản đồ (click / dragend / tinh chỉnh)
  const applyInteractiveMapPin = (newLat: number, newLng: number, moveCameraZoom?: number) => {
    const wasHavingValidPin = hasValidPinRef.current
    const seq = beginLocationAction(false)
    setLat(newLat)
    setLng(newLng)
    latRef.current = newLat
    lngRef.current = newLng
    setHasValidPin(true)
    hasValidPinRef.current = true

    // Nếu trước đó đã có một ghim A (hoặc địa chỉ reverse-geocode của ghim cũ),
    // khi dời sang ghim B phải xóa ngay địa chỉ của ghim A để không bao giờ xác nhận nhầm địa chỉ A với tọa độ B.
    if (
      wasHavingValidPin ||
      (lastReverseGeocodedAddressRef.current &&
        displayAddressRef.current === lastReverseGeocodedAddressRef.current)
    ) {
      const fallbackCoordLabel = `Vị trí (${newLat.toFixed(5)}, ${newLng.toFixed(5)})`
      lastReverseGeocodedAddressRef.current = fallbackCoordLabel
      setDisplayAddress(fallbackCoordLabel)
      displayAddressRef.current = fallbackCoordLabel
      setSearchQuery(fallbackCoordLabel)
    }

    if (moveCameraZoom !== undefined) {
      moveToLocation(newLat, newLng, moveCameraZoom)
    } else if (markerRef.current) {
      markerRef.current.setLngLat([newLng, newLat])
    }

    syncMarkerPinVisual(true, displayAddressRef.current || "Vị trí làm việc đã chọn")
    setSuccessMsg("Đã cập nhật vị trí ghim")
    setErrorMsg("")
    void reverseGeocode(newLat, newLng, seq)
  }

  // Xử lý khi người dùng gõ vào ô tìm kiếm: Debounce 250ms & gọi TrackAsia Autocomplete
  const handleInputChange = (val: string) => {
    const inputSeq = beginLocationAction(false)
    lastReverseGeocodedAddressRef.current = null
    setSearchQuery(val)
    setDisplayAddress(val)
    displayAddressRef.current = val
    setHasValidPin(false)
    hasValidPinRef.current = false
    syncMarkerPinVisual(false, "Bấm 'Tìm vị trí' hoặc nhấp bản đồ để đặt ghim thật")
    if (errorMsg) setErrorMsg("")
    if (successMsg) setSuccessMsg("")

    if (searchDebounceRef.current) {
      clearTimeout(searchDebounceRef.current)
    }

    const query = val.trim()
    if (query.length < 2) {
      setSuggestions([])
      setShowSuggestions(false)
      setIsSearchingSuggestions(false)
      return
    }

    setIsSearchingSuggestions(true)
    searchDebounceRef.current = setTimeout(async () => {
      if (inputSeq !== searchSeqRef.current) {
        setIsSearchingSuggestions(false)
        return
      }
      if (autocompleteAbortRef.current) {
        autocompleteAbortRef.current.abort()
      }
      const controller = new AbortController()
      autocompleteAbortRef.current = controller

      try {
        const apiKey = encodeURIComponent(getTrackAsiaApiKey())
        const url = `https://maps.track-asia.com/api/v1/autocomplete?text=${encodeURIComponent(query)}&size=6&key=${apiKey}&focus.point.lat=${latRef.current}&focus.point.lon=${lngRef.current}`
        const res = await fetch(url, { signal: controller.signal })
        if (!res.ok) {
          setIsSearchingSuggestions(false)
          return
        }
        const data = await res.json()
        if (controller.signal.aborted || inputSeq !== searchSeqRef.current) return

        if (Array.isArray(data.features) && data.features.length > 0) {
          const items: PlaceSuggestion[] = data.features
            .filter((f: any) => f?.geometry?.coordinates?.length >= 2)
            .map((f: any) => ({
              name: f.properties?.name || f.properties?.label || query,
              label: f.properties?.label || f.properties?.name || query,
              lat: Number(f.geometry.coordinates[1].toFixed(6)),
              lng: Number(f.geometry.coordinates[0].toFixed(6)),
            }))
          setSuggestions(items)
          setShowSuggestions(items.length > 0)
        } else {
          setSuggestions([])
          setShowSuggestions(false)
        }
      } catch (e: any) {
        if (e?.name !== "AbortError") {
          console.warn("TrackAsia Autocomplete error:", e)
          setSuggestions([])
          setShowSuggestions(false)
        }
      } finally {
        if (!controller.signal.aborted) {
          setIsSearchingSuggestions(false)
        }
      }
    }, 250)
  }

  // Khi người dùng nhấp chọn 1 gợi ý từ Dropdown
  const handleSelectSuggestion = (item: PlaceSuggestion) => {
    beginLocationAction(false)
    lastReverseGeocodedAddressRef.current = null
    setShowSuggestions(false)
    setSuggestions([])
    setSearchQuery(item.label)
    setDisplayAddress(item.name || item.label)
    displayAddressRef.current = item.name || item.label
    setLat(item.lat)
    setLng(item.lng)
    latRef.current = item.lat
    lngRef.current = item.lng
    setHasValidPin(true)
    hasValidPinRef.current = true
    syncMarkerPinVisual(true, item.name || item.label)
    moveToLocation(item.lat, item.lng, 16.5)
    setSuccessMsg(`Đã chọn: ${item.name || item.label}`)
    setErrorMsg("")
  }

  // Đồng bộ props khi mở modal
  useEffect(() => {
    if (isOpen) {
      beginLocationAction(false)
      lastReverseGeocodedAddressRef.current = null
      setSearchQuery(initialAddress)
      setDisplayAddress(initialAddress)
      displayAddressRef.current = initialAddress
      setSuggestions([])
      setShowSuggestions(false)
      const hasInitialCoords = isUsableCoordinate(initialLatitude, initialLongitude)
      const targetLat = hasInitialCoords ? initialLatitude! : DEFAULT_VIEW_LAT
      const targetLng = hasInitialCoords ? initialLongitude! : DEFAULT_VIEW_LNG
      setLat(targetLat)
      setLng(targetLng)
      latRef.current = targetLat
      lngRef.current = targetLng
      setHasValidPin(hasInitialCoords)
      hasValidPinRef.current = hasInitialCoords
      setErrorMsg("")
      setSuccessMsg("")

      if (!hasInitialCoords && initialAddress.trim()) {
        void handleSearch(initialAddress)
      }
    }
  }, [isOpen, initialAddress, initialLatitude, initialLongitude])

  // Hook kiểm thử tự động để mô phỏng đặt ghim thật khi không có WebGL
  useEffect(() => {
    if (!isOpen || typeof window === "undefined") return
    window.__CJS_LOCATION_PICKER_TEST_API = {
      pickRealPin: (pickedLat: number, pickedLng: number, label?: string) => {
        if (label) {
          beginLocationAction(false)
          lastReverseGeocodedAddressRef.current = null
          setHasValidPin(true)
          hasValidPinRef.current = true
          setDisplayAddress(label)
          displayAddressRef.current = label
          setSearchQuery(label)
          syncMarkerPinVisual(true, label)
          moveToLocation(pickedLat, pickedLng, 16.5)
          setSuccessMsg("Đã cập nhật vị trí ghim")
          setErrorMsg("")
        } else {
          applyInteractiveMapPin(pickedLat, pickedLng, 16.5)
        }
      },
    }
    return () => {
      delete window.__CJS_LOCATION_PICKER_TEST_API
    }
  }, [isOpen, searchQuery])

  // Lắng nghe phím ESC để đóng gợi ý trước hoặc đóng modal
  useEffect(() => {
    if (!isOpen) return
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        if (showSuggestions) {
          setShowSuggestions(false)
        } else {
          onClose()
        }
      }
    }
    window.addEventListener("keydown", handleKeyDown)
    return () => window.removeEventListener("keydown", handleKeyDown)
  }, [isOpen, showSuggestions, onClose])

  // Tự động đóng dropdown khi nhấp ra ngoài ô tìm kiếm
  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (searchContainerRef.current && !searchContainerRef.current.contains(e.target as Node)) {
        setShowSuggestions(false)
      }
    }
    document.addEventListener("mousedown", handleClickOutside)
    return () => {
      document.removeEventListener("mousedown", handleClickOutside)
      if (searchDebounceRef.current) clearTimeout(searchDebounceRef.current)
      if (autocompleteAbortRef.current) autocompleteAbortRef.current.abort()
    }
  }, [])

  // Khởi tạo và quản lý vòng đời TrackAsia / Google Maps qua MapLibre
  useEffect(() => {
    if (!isOpen) {
      if (mapInstanceRef.current) {
        mapInstanceRef.current.remove()
        mapInstanceRef.current = null
        markerRef.current = null
        markerElementRef.current = null
      }
      return
    }

    const timer = setTimeout(() => {
      if (!mapContainerRef.current) return

      if (mapInstanceRef.current) {
        try {
          mapInstanceRef.current.remove()
        } catch {}
        mapInstanceRef.current = null
      }

      if (!canUseWebGlInModal()) {
        return
      }

      try {
        // MapLibre dùng định dạng [Longitude, Latitude]
        const initialCenter: [number, number] = [lngRef.current, latRef.current]
        const initialStyle = mapProvider === "trackasia" ? getTrackAsiaVectorStyleUrl() : GOOGLE_MAPS_STYLE

        const map = new maplibregl.Map({
          container: mapContainerRef.current,
          style: initialStyle,
          center: initialCenter,
          zoom: hasValidPinRef.current ? 15.5 : 12.2,
          attributionControl: false,
        })

        // Điều khiển góc nhìn & Zoom MapLibre
        map.addControl(
          new maplibregl.NavigationControl({
            showCompass: true,
            showZoom: true,
            visualizePitch: true,
          }),
          "top-left"
        )

        // Tạo phần tử ghim đỏ tương tác
        const pinEl = createMarkerElement(
          hasValidPinRef.current
            ? displayAddressRef.current || "Vị trí làm việc đã chọn"
            : "Nhấp bản đồ để đặt ghim thật"
        )
        pinEl.style.opacity = hasValidPinRef.current ? "1" : "0.38"
        markerElementRef.current = pinEl

        const marker = new maplibregl.Marker({
          element: pinEl,
          draggable: true,
          anchor: "bottom",
        })
          .setLngLat(initialCenter)
          .addTo(map)

        // Sự kiện kéo thả ghim hoàn tất
        marker.on("dragend", () => {
          const lngLat = marker.getLngLat()
          const newLat = Number(lngLat.lat.toFixed(6))
          const newLng = Number(lngLat.lng.toFixed(6))
          applyInteractiveMapPin(newLat, newLng)
        })

        // Sự kiện click trực tiếp lên bất kỳ điểm nào trên bản đồ để dời ghim
        map.on("click", (e) => {
          const newLat = Number(e.lngLat.lat.toFixed(6))
          const newLng = Number(e.lngLat.lng.toFixed(6))
          applyInteractiveMapPin(newLat, newLng)
        })

        map.on("load", () => {
          try {
            map.resize()
          } catch {}
        })

        mapInstanceRef.current = map
        markerRef.current = marker

        try {
          map.resize()
        } catch {}
      } catch (err) {
        console.warn("Không thể khởi tạo bản đồ MapLibre (WebGL2):", err)
        setErrorMsg(
          "Trình duyệt không hỗ trợ WebGL2 để hiển thị bản đồ tương tác. Bạn có thể tìm kiếm và chọn địa điểm bằng thanh tìm kiếm ở trên."
        )
      }
    }, 100)

    const resizeTimer = setTimeout(() => {
      if (mapInstanceRef.current) {
        try {
          mapInstanceRef.current.resize()
        } catch {}
      }
    }, 350)

    return () => {
      clearTimeout(timer)
      clearTimeout(resizeTimer)
      if (mapInstanceRef.current) {
        try {
          mapInstanceRef.current.remove()
        } catch {}
        mapInstanceRef.current = null
        markerRef.current = null
        markerElementRef.current = null
      }
    }
  }, [isOpen])

  // Bay bản đồ và ghim tới tọa độ mục tiêu
  const moveToLocation = (targetLat: number, targetLng: number, zoom = 16) => {
    setLat(targetLat)
    setLng(targetLng)
    latRef.current = targetLat
    lngRef.current = targetLng

    if (markerRef.current) {
      markerRef.current.setLngLat([targetLng, targetLat])
    }
    if (mapInstanceRef.current) {
      mapInstanceRef.current.flyTo({
        center: [targetLng, targetLat],
        zoom,
        essential: true,
        duration: 1000,
      })
    }
  }

  // Chuyển đổi nguồn bản đồ: TrackAsia Vector <-> Google Maps
  const handleToggleProvider = () => {
    const next = mapProvider === "trackasia" ? "google" : "trackasia"
    setMapProvider(next)
    if (mapInstanceRef.current) {
      mapInstanceRef.current.setStyle(next === "trackasia" ? getTrackAsiaVectorStyleUrl() : GOOGLE_MAPS_STYLE)
      setSuccessMsg(
        next === "trackasia"
          ? "Đã chuyển sang Bản đồ TrackAsia Vector (chuẩn địa giới hành chính Việt Nam)"
          : "Đã chuyển sang Bản đồ Google Maps (chi tiết số nhà, ngõ ngách & quán xá)"
      )
      setErrorMsg("")
    }
  }

  // Quay lại tâm ghim hiện tại
  const handleRecenter = () => {
    if (mapInstanceRef.current) {
      const currentZoom = mapInstanceRef.current.getZoom() ?? 16
      mapInstanceRef.current.flyTo({
        center: [lngRef.current, latRef.current],
        zoom: currentZoom,
        essential: true,
        duration: 700,
      })
    }
  }

  // Tìm kiếm tọa độ qua TrackAsia Geocoding API ở Backend
  const handleSearch = async (overrideText?: string) => {
    const text = (overrideText !== undefined ? overrideText : searchQuery).trim()
    if (!text) {
      setErrorMsg("Vui lòng nhập tên địa chỉ hoặc vị trí cần tìm.")
      return
    }

    const reqSeq = beginLocationAction(true)
    lastReverseGeocodedAddressRef.current = null
    setErrorMsg("")
    setSuccessMsg("")
    // Vô hiệu hóa ghim cũ trong khi đang tra cứu địa chỉ mới; giữ nguyên địa chỉ người dùng nhập
    setHasValidPin(false)
    hasValidPinRef.current = false
    setDisplayAddress(text)
    displayAddressRef.current = text
    setSearchQuery(text)

    try {
      const res: GeocodeResultDto = await recruitersApi.geocodeAddress(text)
      if (reqSeq !== searchSeqRef.current) return

      // P1: Khi backend trả isFallback=true (vd: thiếu khóa TrackAsia, trả tọa độ mẫu TP.HCM),
      // TUYỆT ĐỐI giữ nguyên địa chỉ người dùng nhập, KHÔNG dời ghim sang tọa độ dự phòng và KHÔNG cho bấm "Xác nhận vị trí"!
      if (res?.isFallback) {
        setHasValidPin(false)
        hasValidPinRef.current = false
        setDisplayAddress(text)
        displayAddressRef.current = text
        setSearchQuery(text)
        syncMarkerPinVisual(false, "Chưa định vị được — nhấp bản đồ để đặt ghim thật")
        setSuccessMsg("")
        setErrorMsg(
          "Chưa định vị được địa chỉ này tự động (máy chủ trả tọa độ dự phòng). Địa chỉ bạn nhập được giữ nguyên — vui lòng nhấp trực tiếp lên bản đồ, kéo ghim, chọn gợi ý hoặc dùng GPS để đặt ghim thật."
        )
        return
      }

      if (res && isUsableCoordinate(res.latitude, res.longitude)) {
        setHasValidPin(true)
        hasValidPinRef.current = true
        moveToLocation(res.latitude, res.longitude, 16.5)
        const matchedAddr = res.formattedAddress || text
        setDisplayAddress(matchedAddr)
        displayAddressRef.current = matchedAddr
        setSearchQuery(matchedAddr)
        syncMarkerPinVisual(true, matchedAddr)
        setSuccessMsg("Đã tìm thấy vị trí")
      } else {
        setHasValidPin(false)
        hasValidPinRef.current = false
        syncMarkerPinVisual(false, "Chưa định vị được — nhấp bản đồ để đặt ghim thật")
        setErrorMsg("Chưa định vị được tọa độ cho địa chỉ này. Vui lòng chọn ghim thật trực tiếp trên bản đồ hoặc chọn gợi ý.")
      }
    } catch (e: any) {
      if (reqSeq !== searchSeqRef.current) return
      console.warn("TrackAsia Geocoding lookup error:", e)
      setHasValidPin(false)
      hasValidPinRef.current = false
      syncMarkerPinVisual(false, "Chưa định vị được — nhấp bản đồ để đặt ghim thật")
      setErrorMsg(e?.response?.data?.message || "Lỗi khi tra cứu địa chỉ. Vui lòng chọn ghim thật trực tiếp trên bản đồ.")
    } finally {
      if (reqSeq === searchSeqRef.current) {
        setLoading(false)
      }
    }
  }

  // Lấy vị trí GPS thiết bị người dùng (Opt-in)
  const handleCurrentLocation = () => {
    if (!navigator.geolocation) {
      setErrorMsg("Trình duyệt không hỗ trợ định vị GPS thiết bị.")
      return
    }
    const reqSeq = beginLocationAction(true)
    setErrorMsg("")
    setSuccessMsg("")

    navigator.geolocation.getCurrentPosition(
      (pos) => {
        if (reqSeq !== searchSeqRef.current) return
        const curLat = Number(pos.coords.latitude.toFixed(6))
        const curLng = Number(pos.coords.longitude.toFixed(6))
        setHasValidPin(true)
        hasValidPinRef.current = true
        moveToLocation(curLat, curLng, 16.5)
        const text = `Vị trí GPS (${curLat.toFixed(5)}, ${curLng.toFixed(5)})`
        lastReverseGeocodedAddressRef.current = text
        setDisplayAddress(text)
        displayAddressRef.current = text
        setSearchQuery(text)
        syncMarkerPinVisual(true, "Vị trí GPS hiện tại")
        setSuccessMsg("Đã lấy vị trí GPS hiện tại")
        setLoading(false)
        void reverseGeocode(curLat, curLng, reqSeq)
      },
      (err) => {
        if (reqSeq !== searchSeqRef.current) return
        console.warn("Device geolocation error:", err)
        setErrorMsg("Không thể lấy vị trí hiện tại. Vui lòng kiểm tra quyền truy cập vị trí trình duyệt.")
        setLoading(false)
      },
      { timeout: 10000, enableHighAccuracy: true }
    )
  }

  // Điều chỉnh vi sai tọa độ bằng cụm nút điều hướng (chỉ kích hoạt khi đã có ghim thật)
  const adjustCoords = (dLat: number, dLng: number) => {
    if (!hasValidPin) return
    const newLat = Number((lat + dLat).toFixed(6))
    const newLng = Number((lng + dLng).toFixed(6))
    const currentZoom = mapInstanceRef.current?.getZoom() ?? 16
    applyInteractiveMapPin(newLat, newLng, currentZoom)
  }

  // Xác nhận vị trí (BẮT BUỘC phải có ghim thật đã chọn — không bao giờ xác nhận tọa độ mặc định/dự phòng)
  const handleConfirm = () => {
    if (!hasValidPin || !isUsableCoordinate(lat, lng)) {
      setErrorMsg("Chưa có ghim vị trí thật. Vui lòng nhấp lên bản đồ, kéo ghim, chọn gợi ý hoặc dùng GPS trước khi xác nhận.")
      return
    }
    onConfirm({
      address: displayAddress || searchQuery || `Vị trí (${lat.toFixed(5)}, ${lng.toFixed(5)})`,
      latitude: lat,
      longitude: lng,
      formattedAddress: searchQuery || displayAddress,
      isFallback: false,
      locationOrigin: "RecruiterConfirmedPin",
    })
    onClose()
  }

  if (!isOpen) return null

  return (
    <div
      className="fixed inset-0 z-50 grid place-items-center bg-navy/65 p-2 sm:p-4 backdrop-blur-sm transition-opacity"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !loading) onClose()
      }}
    >
      <style>{`
        .maplibregl-ctrl-group {
          border: none !important;
          box-shadow: 0 4px 12px rgba(0, 0, 0, 0.15) !important;
          border-radius: 12px !important;
          overflow: hidden !important;
        }
        .maplibregl-ctrl-group button {
          width: 32px !important;
          height: 32px !important;
        }
        .maplibregl-canvas {
          outline: none !important;
        }
      `}</style>

      {/* Modal Card với cấu trúc flex-col hoàn chỉnh: Header cố định, Bản đồ tự co dãn, Footer cố định */}
      <div
        role="dialog"
        aria-modal="true"
        aria-label={title}
        data-testid="location-picker-modal"
        className="relative h-[88vh] max-h-[780px] w-[95vw] max-w-5xl rounded-3xl bg-white shadow-2xl border border-rule flex flex-col overflow-hidden animate-in fade-in zoom-in-95 duration-200"
      >
        {/* Header Modal - Cố định */}
        <div className="flex items-center justify-between gap-4 border-b border-rule px-5 py-2.5 shrink-0">
          <h2 className="font-display text-lg sm:text-xl font-bold text-navy flex items-center gap-2">
            <span>{mapProvider === "trackasia" ? "🌏" : "🌐"}</span>
            <span>{title}</span>
            <span className="rounded-lg bg-brand/10 text-brand px-2 py-0.5 text-[11px] font-bold">
              {mapProvider === "trackasia" ? "TrackAsia Vector" : "Google Maps"}
            </span>
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Đóng"
            disabled={loading}
            className="grid size-8 shrink-0 place-items-center rounded-full text-ink-soft hover:bg-mist hover:text-navy cursor-pointer transition"
          >
            <svg viewBox="0 0 20 20" className="size-5" fill="none" stroke="currentColor" strokeWidth="2">
              <path d="M5 5l10 10M15 5L5 15" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </button>
        </div>

        {/* Thanh tìm kiếm & Gợi ý trường học nhanh - Cố định */}
        <div className="px-5 pt-2.5 pb-1 space-y-1.5 shrink-0">
          <form
            onSubmit={(e) => {
              e.preventDefault()
              setShowSuggestions(false)
              void handleSearch()
            }}
            className="relative flex items-center gap-2"
          >
            <div ref={searchContainerRef} className="relative flex-1">
              <span className="absolute left-3.5 top-1/2 -translate-y-1/2 text-ink-soft z-10 pointer-events-none">
                {isSearchingSuggestions ? (
                  <svg className="size-4 animate-spin text-brand" viewBox="0 0 24 24" fill="none">
                    <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" />
                    <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8H4z" />
                  </svg>
                ) : (
                  <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2">
                    <circle cx="9" cy="9" r="6" />
                    <path d="M13.5 13.5L17 17" strokeLinecap="round" />
                  </svg>
                )}
              </span>
              <input
                type="text"
                data-testid="location-picker-search-input"
                value={searchQuery}
                onChange={(e) => handleInputChange(e.target.value)}
                onFocus={() => {
                  if (suggestions.length > 0) setShowSuggestions(true)
                }}
                placeholder="Nhập tên trường, địa điểm, toà nhà hoặc số nhà/tên đường..."
                className="w-full rounded-xl border border-rule bg-snow pl-10 pr-9 py-2 text-sm text-navy placeholder:text-ink-soft/60 focus:border-brand focus:bg-white focus:outline-none transition shadow-inner"
              />

              {/* Nút xóa nhanh nội dung tìm kiếm */}
              {searchQuery && (
                <button
                  type="button"
                  onClick={() => {
                    beginLocationAction(false)
                    lastReverseGeocodedAddressRef.current = null
                    setSearchQuery("")
                    setDisplayAddress("")
                    displayAddressRef.current = ""
                    setHasValidPin(false)
                    hasValidPinRef.current = false
                    syncMarkerPinVisual(false, "Chưa chọn ghim thật")
                    setSuggestions([])
                    setShowSuggestions(false)
                    if (errorMsg) setErrorMsg("")
                    if (successMsg) setSuccessMsg("")
                  }}
                  className="absolute right-3 top-1/2 -translate-y-1/2 grid size-5 place-items-center rounded-full text-ink-soft hover:bg-mist hover:text-navy cursor-pointer text-xs transition"
                  title="Xóa ô tìm kiếm"
                >
                  ✕
                </button>
              )}

              {/* DROPDOWN GỢI Ý ĐỊA ĐIỂM (AUTOCOMPLETE) */}
              {showSuggestions && suggestions.length > 0 && (
                <div className="absolute top-full left-0 right-0 mt-1.5 z-40 max-h-64 overflow-y-auto rounded-2xl border border-rule bg-white shadow-2xl divide-y divide-rule/60 animate-in fade-in slide-in-from-top-1 duration-150">
                  <div className="px-3.5 py-1.5 bg-mist/50 text-[11px] font-semibold text-ink-soft flex items-center justify-between">
                    <span className="flex items-center gap-1.5">
                      <span>✨ Gợi ý địa điểm</span>
                      <span className="rounded-full bg-brand/10 text-brand px-1.5 py-0.2 text-[10px] font-bold">
                        {suggestions.length}
                      </span>
                    </span>
                    <span className="text-[10px] text-ink-soft/70">Nhấp để chọn vị trí</span>
                  </div>
                  {suggestions.map((item, idx) => (
                    <button
                      key={`${item.name}-${item.lat}-${item.lng}-${idx}`}
                      type="button"
                      onClick={() => handleSelectSuggestion(item)}
                      className="w-full text-left px-3.5 py-2.5 hover:bg-brand/5 transition flex items-start gap-2.5 cursor-pointer group"
                    >
                      <span className="text-base text-brand mt-0.5 shrink-0 group-hover:scale-110 transition-transform">
                        📍
                      </span>
                      <div className="min-w-0 flex-1">
                        <p className="text-xs sm:text-sm font-semibold text-navy group-hover:text-brand truncate transition-colors">
                          {item.name}
                        </p>
                        {item.label !== item.name && (
                          <p className="text-[11px] text-ink-soft truncate mt-0.5">
                            {item.label}
                          </p>
                        )}
                      </div>
                      <span className="text-[10px] font-mono text-ink-soft/60 shrink-0 self-center hidden sm:inline-block">
                        {item.lat.toFixed(4)}, {item.lng.toFixed(4)}
                      </span>
                    </button>
                  ))}
                </div>
              )}
            </div>
            <Button
              type="submit"
              data-testid="location-picker-search-submit"
              disabled={loading}
              className="!py-2 !px-5 text-xs font-bold shrink-0 cursor-pointer shadow-sm hover:shadow"
            >
              {loading ? "Đang tìm..." : "Tìm vị trí"}
            </Button>
          </form>

          {/* Quick Campus Chips */}
          <div className="flex flex-wrap items-center gap-1.5 pb-0.5 text-xs">
            <span className="shrink-0 font-semibold text-ink-soft text-[11px]">Gợi ý nhanh:</span>
            {QUICK_CAMPUS_PRESETS.map((preset, idx) => (
              <button
                key={preset.name}
                type="button"
                data-testid={`location-picker-preset-${idx}`}
                onClick={() => {
                  beginLocationAction(false)
                  lastReverseGeocodedAddressRef.current = null
                  setHasValidPin(true)
                  hasValidPinRef.current = true
                  setSearchQuery(preset.query)
                  setDisplayAddress(preset.name)
                  displayAddressRef.current = preset.name
                  syncMarkerPinVisual(true, preset.name)
                  moveToLocation(preset.lat, preset.lng, 16.5)
                  setSuccessMsg(`Đã chọn: ${preset.name}`)
                  setErrorMsg("")
                }}
                className="shrink-0 rounded-lg border border-rule bg-mist/60 px-2.5 py-1 text-[11px] font-medium text-navy hover:bg-brand/10 hover:border-brand hover:text-brand transition cursor-pointer active:scale-95"
              >
                📍 {preset.name}
              </button>
            ))}
          </div>

          {/* Thông báo lỗi / thành công (duy nhất 1 icon) */}
          {(errorMsg || successMsg) && (
            <div className="pt-0.5">
              {errorMsg && (
                <div
                  data-testid="location-picker-error"
                  className="rounded-xl border border-red-200 bg-red-50 px-3 py-1.5 text-xs font-medium text-danger flex items-center gap-2 animate-in fade-in duration-150"
                >
                  <span>⚠️</span> {errorMsg}
                </div>
              )}
              {successMsg && (
                <div
                  data-testid="location-picker-success"
                  className="rounded-xl border border-mint/70 bg-mint/30 px-3 py-1.5 text-xs font-medium text-[#12793a] flex items-center gap-2 animate-in fade-in duration-150"
                >
                  <span className="font-bold">✓</span> {successMsg}
                </div>
              )}
            </div>
          )}
        </div>

        {/* KHUNG BẢN ĐỒ CO DÃN TỰ ĐỘNG (FLEX-1 MIN-H-0) KHÔNG BAO GIỜ LÀM KHUẤT FOOTER */}
        <div className="px-5 py-1.5 flex-1 min-h-0 w-full flex flex-col">
          <div className="relative flex-1 min-h-0 w-full rounded-2xl border-2 border-rule overflow-hidden shadow-inner isolate bg-[#edf2f7]">
            {/* MapLibre GL Canvas container tuyệt đối phủ kín khung */}
            <div ref={mapContainerRef} className="absolute inset-0 w-full h-full" />

            {/* Top-Right Control Bar: Layer Switcher & Recenter */}
            <div className="absolute top-3 right-3 z-[10] flex items-center gap-2">
              {/* Nút chuyển đổi nguồn bản đồ: TrackAsia Vector <-> Google Maps */}
              <button
                type="button"
                onClick={handleToggleProvider}
                title="Chuyển đổi qua lại giữa Bản đồ TrackAsia Vector và Google Maps"
                className="rounded-xl bg-white/95 px-3 py-1.5 text-navy shadow-md border border-rule hover:bg-mist transition cursor-pointer active:scale-95 flex items-center gap-1.5 text-xs font-bold"
              >
                <span>{mapProvider === "trackasia" ? "🌏 TrackAsia" : "🌐 Google Maps"}</span>
                <span className="text-[10px] text-brand font-semibold">⇄ Đổi nguồn</span>
              </button>

              {/* Nút quay về ghim */}
              <button
                type="button"
                onClick={handleRecenter}
                title="Quay lại tâm vị trí đã ghim"
                className="rounded-xl bg-white/95 p-2 text-navy shadow-md border border-rule hover:bg-mist transition cursor-pointer active:scale-95 flex items-center gap-1.5 text-xs font-bold"
              >
                <span>🎯</span>
                <span className="hidden sm:inline">Về ghim</span>
              </button>

              {/* Hướng dẫn thao tác nhanh */}
              <div className="hidden md:flex rounded-xl bg-navy/85 px-3 py-1.5 text-xs font-medium text-white shadow-md backdrop-blur-xs pointer-events-none items-center gap-1.5 border border-white/20">
                <span>💡</span>
                <span>Nhấp bản đồ hoặc kéo ghim để dời vị trí</span>
              </div>
            </div>

            {/* Watermark TrackAsia Maps / Google Maps */}
            <div className="absolute bottom-3 right-3 z-[10] rounded-lg bg-white/90 px-2.5 py-1 text-[11px] font-semibold text-ink-soft shadow border border-rule pointer-events-none flex items-center gap-1.5">
              <span>{mapProvider === "trackasia" ? "🗺️ TrackAsia Maps" : "🌐 Google Maps"}</span>
            </div>

            {/* Cụm điều chỉnh vi sai tọa độ (Micro-adjust buttons ▲ ▼ ◄ ►) */}
            <div
              onClick={(e) => e.stopPropagation()}
              className="absolute bottom-3 left-3 z-[10] flex items-center gap-1 rounded-xl bg-white/95 p-1.5 shadow-md border border-rule backdrop-blur-xs"
            >
              <span className="text-[10px] font-bold text-ink-soft px-1 hidden sm:inline">Tinh chỉnh:</span>
              <button
                type="button"
                disabled={!hasValidPin}
                onClick={() => adjustCoords(0.0003, 0)}
                title="Dịch ghim lên phía Bắc"
                className="grid size-7 place-items-center rounded-lg hover:bg-mist text-xs font-bold text-navy cursor-pointer transition active:scale-95 disabled:opacity-40 disabled:cursor-not-allowed"
              >
                ▲
              </button>
              <button
                type="button"
                disabled={!hasValidPin}
                onClick={() => adjustCoords(-0.0003, 0)}
                title="Dịch ghim xuống phía Nam"
                className="grid size-7 place-items-center rounded-lg hover:bg-mist text-xs font-bold text-navy cursor-pointer transition active:scale-95 disabled:opacity-40 disabled:cursor-not-allowed"
              >
                ▼
              </button>
              <button
                type="button"
                disabled={!hasValidPin}
                onClick={() => adjustCoords(0, -0.0003)}
                title="Dịch ghim sang phía Tây"
                className="grid size-7 place-items-center rounded-lg hover:bg-mist text-xs font-bold text-navy cursor-pointer transition active:scale-95 disabled:opacity-40 disabled:cursor-not-allowed"
              >
                ◄
              </button>
              <button
                type="button"
                disabled={!hasValidPin}
                onClick={() => adjustCoords(0, 0.0003)}
                title="Dịch ghim sang phía Đông"
                className="grid size-7 place-items-center rounded-lg hover:bg-mist text-xs font-bold text-navy cursor-pointer transition active:scale-95 disabled:opacity-40 disabled:cursor-not-allowed"
              >
                ►
              </button>
            </div>
          </div>
        </div>

        {/* Footer: Thông tin tọa độ & Hành động xác nhận - LUÔN CỐ ĐỊNH Ở ĐÁY, 100% KHÔNG BỊ KHUẤT */}
        <div className="flex flex-wrap items-center justify-between gap-3 px-5 py-3 border-t border-rule bg-white shrink-0">
          {/* Thông tin tên địa điểm & tọa độ chi tiết */}
          <div className="flex items-center gap-2.5 min-w-0 max-w-full sm:max-w-[65%]">
            <div
              data-testid="location-picker-coords"
              className="rounded-xl border border-rule bg-snow px-3 py-1.5 text-xs flex items-center gap-2 min-w-0 shadow-2xs"
              title={
                hasValidPin
                  ? displayAddress || searchQuery || `${lat.toFixed(5)}, ${lng.toFixed(5)}`
                  : "Chưa chọn ghim thật trên bản đồ"
              }
            >
              <span className="text-brand shrink-0">📍</span>
              <span className="font-semibold text-navy truncate max-w-[200px] sm:max-w-[280px]">
                {displayAddress || searchQuery || "Chưa có địa chỉ"}
              </span>
              <span className="text-ink-soft/40 shrink-0">•</span>
              {hasValidPin ? (
                <span className="font-mono font-bold text-ink shrink-0">
                  {lat.toFixed(5)}, {lng.toFixed(5)}
                </span>
              ) : (
                <span className="font-semibold text-amber-700 shrink-0">
                  Chưa chọn ghim thật
                </span>
              )}
            </div>

            <Button
              type="button"
              variant="ghost"
              onClick={handleCurrentLocation}
              disabled={loading}
              className="!py-1.5 !px-3 text-xs font-semibold border border-rule bg-white hover:bg-mist shadow-xs cursor-pointer active:scale-95 transition shrink-0"
              title="Lấy vị trí GPS từ thiết bị hiện tại"
            >
              🎯 GPS hiện tại
            </Button>
          </div>

          {/* Nút hủy & Xác nhận */}
          <div className="flex items-center gap-2.5 ml-auto">
            <Button
              type="button"
              variant="ghost"
              onClick={onClose}
              disabled={loading}
              className="!py-2 !px-4 text-xs font-semibold cursor-pointer"
            >
              Hủy
            </Button>

            <Button
              type="button"
              data-testid="location-picker-confirm"
              onClick={handleConfirm}
              disabled={loading || !hasValidPin}
              className="!py-2 !px-6 text-xs font-bold shadow-md hover:shadow-lg transition cursor-pointer active:scale-95 disabled:opacity-45 disabled:cursor-not-allowed"
            >
              Xác nhận vị trí
            </Button>
          </div>
        </div>
      </div>
    </div>
  )
}
