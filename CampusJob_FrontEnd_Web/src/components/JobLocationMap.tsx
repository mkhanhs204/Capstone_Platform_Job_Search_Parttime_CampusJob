import { useEffect, useRef, useState } from "react"
import * as maplibregl from "maplibre-gl"
import maplibreglWorker from "maplibre-gl/dist/maplibre-gl-worker.mjs?url"
import "maplibre-gl/dist/maplibre-gl.css"

// Cấu hình URL Web Worker cho MapLibre tương thích hoàn toàn với Vite
maplibregl.setWorkerUrl(maplibreglWorker)

// API Key TrackAsia Maps chính thức của dự án CampusJob (đồng bộ với LocationPickerModal)
const TRACKASIA_KEY = "your-trackasia-api-key"
const TRACKASIA_VECTOR_STYLE = `https://maps.track-asia.com/styles/v1/streets.json?key=${TRACKASIA_KEY}`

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

// Tạo phần tử ghim đỏ 📍 SVG tương tác kèm nhãn tooltip và sóng radar (chuẩn từ LocationPickerModal)
const createMarkerElement = (label: string): HTMLElement => {
  const container = document.createElement("div")
  container.className = "trackasia-custom-marker"
  container.style.cssText =
    "position: relative; display: flex; flex-direction: column; align-items: center; pointer-events: auto; user-select: none;"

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
      <span class="marker-tooltip-text">${label || "Vị trí làm việc"}</span>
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
  return container
}

export interface JobLocationMapProps {
  latitude: number
  longitude: number
  address: string
  companyName?: string
  className?: string
  heightClass?: string
  hideTopBar?: boolean
}

export function JobLocationMap({
  latitude,
  longitude,
  address,
  companyName,
  className = "",
  heightClass = "h-52 sm:h-56",
  hideTopBar = false,
}: JobLocationMapProps) {
  const mapContainerRef = useRef<HTMLDivElement>(null)
  const mapInstanceRef = useRef<maplibregl.Map | null>(null)
  const markerRef = useRef<maplibregl.Marker | null>(null)
  const [mapProvider, setMapProvider] = useState<"trackasia" | "google">("trackasia")

  useEffect(() => {
    if (!mapContainerRef.current) return

    // Hủy map cũ nếu có
    if (mapInstanceRef.current) {
      mapInstanceRef.current.remove()
      mapInstanceRef.current = null
      markerRef.current = null
    }

    const initialCenter: [number, number] = [longitude, latitude]
    const initialStyle =
      mapProvider === "trackasia" ? TRACKASIA_VECTOR_STYLE : GOOGLE_MAPS_STYLE

    const map = new maplibregl.Map({
      container: mapContainerRef.current,
      style: initialStyle,
      center: initialCenter,
      zoom: 15.5,
      attributionControl: false,
    })

    // Thêm điều khiển góc nhìn & Zoom
    map.addControl(
      new maplibregl.NavigationControl({
        showCompass: true,
        showZoom: true,
        visualizePitch: true,
      }),
      "top-left",
    )

    // Tạo ghim 📍
    const pinEl = createMarkerElement(address || companyName || "Vị trí làm việc")
    const marker = new maplibregl.Marker({
      element: pinEl,
      draggable: false,
      anchor: "bottom",
    })
      .setLngLat(initialCenter)
      .addTo(map)

    map.on("load", () => {
      map.resize()
    })

    mapInstanceRef.current = map
    markerRef.current = marker

    const timer = setTimeout(() => {
      map.resize()
    }, 200)

    return () => {
      clearTimeout(timer)
      if (mapInstanceRef.current) {
        mapInstanceRef.current.remove()
        mapInstanceRef.current = null
        markerRef.current = null
      }
    }
  }, [latitude, longitude, address, companyName])

  // Chuyển đổi nguồn bản đồ: TrackAsia Vector <-> Google Maps
  const handleToggleProvider = () => {
    const next = mapProvider === "trackasia" ? "google" : "trackasia"
    setMapProvider(next)
    if (mapInstanceRef.current) {
      mapInstanceRef.current.setStyle(
        next === "trackasia" ? TRACKASIA_VECTOR_STYLE : GOOGLE_MAPS_STYLE,
      )
    }
  }

  // Quay lại tâm ghim vị trí công việc
  const handleRecenter = () => {
    if (mapInstanceRef.current) {
      mapInstanceRef.current.flyTo({
        center: [longitude, latitude],
        zoom: 16,
        essential: true,
        duration: 800,
      })
    }
  }

  const googleMapsUrl = `https://www.google.com/maps/search/?api=1&query=${latitude},${longitude}`

  return (
    <div
      className={`overflow-hidden rounded-2xl border border-rule bg-snow shadow-xs ${className}`}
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

      {/* Map toolbar */}
      {!hideTopBar && (
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-rule bg-white px-3.5 py-2 text-xs">
          <div className="flex items-center gap-2">
            <span className="font-semibold text-navy">
              Bản đồ vị trí
            </span>
            <span className="rounded-full bg-brand/10 text-brand px-2 py-0.5 text-[10px] font-bold">
              {mapProvider === "trackasia" ? "TrackAsia" : "Google"}
            </span>
          </div>
          <div className="flex items-center gap-1.5">
            <button
              type="button"
              onClick={handleToggleProvider}
              className="rounded-full border border-rule bg-snow px-2.5 py-1 text-[11px] font-semibold text-ink hover:border-brand hover:bg-sky/50 transition cursor-pointer"
            >
              {mapProvider === "trackasia" ? "Google Maps" : "TrackAsia"}
            </button>
            <button
              type="button"
              onClick={handleRecenter}
              className="rounded-full border border-rule bg-snow px-2.5 py-1 text-[11px] font-semibold text-ink hover:border-brand hover:bg-sky/50 transition cursor-pointer inline-flex items-center gap-1"
              title="Về vị trí ghim"
            >
              <svg className="size-3 text-ink-soft" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <circle cx="12" cy="12" r="7" strokeWidth="2" />
                <path strokeWidth="2" d="M12 2v3m0 14v3M2 12h3m14 0h3" />
              </svg>
              <span>Về ghim</span>
            </button>
          </div>
        </div>
      )}

      {/* Map container */}
      <div className={`relative ${heightClass} w-full bg-slate-100`}>
        <div ref={mapContainerRef} className="size-full" />
      </div>

      {/* Map footer info */}
      <div className="flex flex-wrap items-center justify-between gap-3 bg-white px-4 py-2.5 text-xs text-ink-soft border-t border-rule">
        <span className="font-medium text-navy flex items-center gap-1.5">
          <span>{address}</span>
          <span className="text-gray-400">({latitude.toFixed(5)}, {longitude.toFixed(5)})</span>
        </span>
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={handleRecenter}
            className="font-medium text-brand hover:underline cursor-pointer"
          >
            Xem lại vị trí trên bản đồ
          </button>
          <span>•</span>
          <a
            href={googleMapsUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="font-semibold text-brand hover:underline"
          >
            Mở trên Google Maps ↗
          </a>
        </div>
      </div>
    </div>
  )
}
