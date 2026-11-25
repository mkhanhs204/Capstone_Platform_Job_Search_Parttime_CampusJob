import { Component, useEffect, useRef, useState, type ErrorInfo, type ReactNode } from "react"
import * as maplibregl from "maplibre-gl"
import maplibreglWorker from "maplibre-gl/dist/maplibre-gl-worker.mjs?url"
import "maplibre-gl/dist/maplibre-gl.css"

// Cấu hình URL Web Worker cho MapLibre tương thích hoàn toàn với Vite
try {
  maplibregl.setWorkerUrl(maplibreglWorker)
} catch {
  // Bỏ qua nếu môi trường không hỗ trợ web worker
}

// Kiểm tra trình duyệt có hỗ trợ WebGL2 hay không để tránh lỗi GPUInitializationError làm crash trang
export function isWebGL2Supported(): boolean {
  if (typeof window === "undefined") return false
  try {
    const canvas = document.createElement("canvas")
    return Boolean(
      window.WebGL2RenderingContext &&
        canvas.getContext("webgl2", { failIfMajorPerformanceCaveat: false })
    )
  } catch {
    return false
  }
}

// Error Boundary bảo vệ riêng cho khu vực bản đồ
export class MapErrorBoundary extends Component<
  { children: ReactNode; fallback?: ReactNode },
  { hasError: boolean }
> {
  state = { hasError: false }

  static getDerivedStateFromError() {
    return { hasError: true }
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.warn("MapErrorBoundary bắt được lỗi khởi tạo bản đồ:", error, info)
  }

  render() {
    if (this.state.hasError) {
      return this.props.fallback ?? null
    }
    return this.props.children
  }
}

import { getTrackAsiaRasterTileUrl, getTrackAsiaVectorStyleUrl } from "../config/mapConfig"

// Cấu hình URL Style & Raster TrackAsia thông qua biến môi trường VITE_TRACKASIA_API_KEY
const TRACKASIA_VECTOR_STYLE = getTrackAsiaVectorStyleUrl()
export const TRACKASIA_RASTER_TILE_URL = getTrackAsiaRasterTileUrl()
export const GOOGLE_MAPS_TILE_URL = "https://mt{s}.google.com/vt/lyrs=m&x={x}&y={y}&z={z}"
export const GOOGLE_MAPS_TILE_SUBDOMAINS = "0123"

// Cấu hình Google Maps Raster Tiles cho MapLibre
const GOOGLE_MAPS_STYLE: maplibregl.StyleSpecification = {
  version: 8,
  sources: {
    "google-tiles": {
      type: "raster",
      tiles: [...GOOGLE_MAPS_TILE_SUBDOMAINS].map((subdomain) => GOOGLE_MAPS_TILE_URL.replace("{s}", subdomain)),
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

export type MapProvider = "trackasia" | "google"

function getMapStyle(provider: MapProvider) {
  return provider === "trackasia" ? TRACKASIA_VECTOR_STYLE : GOOGLE_MAPS_STYLE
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
  hideFooterActions?: boolean
  compact?: boolean
}

export function JobLocationMap(props: JobLocationMapProps) {
  const {
    latitude,
    longitude,
    address,
    companyName,
    className = "",
    heightClass = "h-52 sm:h-56",
    hideTopBar = false,
    hideFooterActions = false,
    compact = false,
  } = props

  const mapContainerRef = useRef<HTMLDivElement>(null)
  const mapInstanceRef = useRef<maplibregl.Map | null>(null)
  const markerRef = useRef<maplibregl.Marker | null>(null)
  const [mapProvider, setMapProvider] = useState<MapProvider>("trackasia")
  const [webGlSupported, setWebGlSupported] = useState<boolean>(() => isWebGL2Supported())

  useEffect(() => {
    if (!mapContainerRef.current) return

    // Hủy map cũ nếu có
    if (mapInstanceRef.current) {
      try {
        mapInstanceRef.current.remove()
      } catch {}
      mapInstanceRef.current = null
      markerRef.current = null
    }

    if (!isWebGL2Supported()) {
      setWebGlSupported(false)
      return
    }

    let map: maplibregl.Map | null = null
    try {
      const initialCenter: [number, number] = [longitude, latitude]
      map = new maplibregl.Map({
        container: mapContainerRef.current,
        style: getMapStyle(mapProvider),
        center: initialCenter,
        zoom: 15.5,
        attributionControl: false,
      })

      // Thêm điều khiển góc nhìn & Zoom
      map.addControl(
        new maplibregl.NavigationControl({
          showCompass: !compact,
          showZoom: true,
          visualizePitch: !compact,
        }),
        "top-left",
      )

      // Tạo ghim 📍 (ưu tiên tên địa điểm/công ty thay vì chuỗi tọa độ thô)
      const isRawCoordAddress = /^\s*Vị trí\s*\(/i.test(address || "")
      const markerLabel = (!isRawCoordAddress && address) || companyName || "Vị trí làm việc"
      const pinEl = createMarkerElement(markerLabel)
      const marker = new maplibregl.Marker({
        element: pinEl,
        draggable: false,
        anchor: "bottom",
      })
        .setLngLat(initialCenter)
        .addTo(map)

      map.on("load", () => {
        try {
          map?.resize()
        } catch {}
      })

      map.on("error", (e) => {
        console.warn("MapLibre runtime error:", e)
      })

      mapInstanceRef.current = map
      markerRef.current = marker
      setWebGlSupported(true)

      const timer = setTimeout(() => {
        try {
          map?.resize()
        } catch {}
      }, 200)

      return () => {
        clearTimeout(timer)
        if (mapInstanceRef.current) {
          try {
            mapInstanceRef.current.remove()
          } catch {}
          mapInstanceRef.current = null
          markerRef.current = null
        }
      }
    } catch (err) {
      console.warn("Không thể khởi tạo bản đồ MapLibre (WebGL2):", err)
      if (map) {
        try {
          map.remove()
        } catch {}
      }
      mapInstanceRef.current = null
      markerRef.current = null
      setWebGlSupported(false)
    }
  }, [latitude, longitude, address, companyName, mapProvider])

  // Chuyển đổi nguồn bản đồ: TrackAsia Vector <-> Google Maps
  const handleToggleProvider = () => {
    if (!webGlSupported) return
    const next = mapProvider === "trackasia" ? "google" : "trackasia"
    setMapProvider(next)
    if (mapInstanceRef.current) {
      try {
        mapInstanceRef.current.setStyle(getMapStyle(next))
      } catch (err) {
        console.warn("Lỗi khi chuyển đổi style bản đồ:", err)
      }
    }
  }

  // Quay lại tâm ghim vị trí công việc
  const handleRecenter = () => {
    if (mapInstanceRef.current) {
      try {
        mapInstanceRef.current.flyTo({
          center: [longitude, latitude],
          zoom: 16,
          essential: true,
          duration: 800,
        })
      } catch {}
    }
  }

  const googleMapsUrl = `https://www.google.com/maps/search/?api=1&query=${latitude},${longitude}`

  return (
    <MapErrorBoundary
      fallback={
        <div className={`overflow-hidden rounded-2xl border border-rule bg-snow p-4 text-center ${className}`}>
          <p className="text-xs font-semibold text-navy">📍 {address || companyName || "Vị trí làm việc"}</p>
          <p className="text-[11px] text-gray-500 mt-1">({latitude.toFixed(5)}, {longitude.toFixed(5)})</p>
          <a
            href={googleMapsUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="mt-2.5 inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-brand text-white text-xs font-semibold hover:bg-brand/90 transition shadow-xs"
          >
            <span>Mở trên Google Maps</span>
            <span>↗</span>
          </a>
        </div>
      }
    >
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
        {!hideTopBar && !compact && (
          <div className="flex flex-wrap items-center justify-between gap-2 border-b border-rule bg-white px-3.5 py-2 text-xs">
            <div className="flex items-center gap-2">
              <span className="font-semibold text-navy">
                Bản đồ vị trí
              </span>
              {webGlSupported && (
                <span className="rounded-full bg-brand/10 text-brand px-2 py-0.5 text-[10px] font-bold">
                  {mapProvider === "trackasia" ? "TrackAsia" : "Google"}
                </span>
              )}
            </div>
            {webGlSupported ? (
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
            ) : (
              <a
                href={googleMapsUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="font-medium text-brand hover:underline text-xs"
              >
                Xem trên Google Maps ↗
              </a>
            )}
          </div>
        )}

        {/* Map container */}
        <div className={`relative ${heightClass} w-full bg-slate-100 flex items-center justify-center overflow-hidden`}>
          {webGlSupported ? (
            <>
              <div ref={mapContainerRef} className="size-full" />
              {compact && (
                <div className="absolute bottom-2.5 right-2.5 z-10 flex items-center gap-1.5">
                  <button
                    type="button"
                    onClick={handleToggleProvider}
                    className="rounded-lg border border-rule/90 bg-white/95 px-2.5 py-1 text-[11px] font-semibold text-navy shadow-sm backdrop-blur-xs transition hover:border-brand hover:text-brand cursor-pointer"
                    title="Chuyển nền bản đồ"
                  >
                    {mapProvider === "trackasia" ? "Google" : "TrackAsia"}
                  </button>
                  <button
                    type="button"
                    onClick={handleRecenter}
                    className="inline-flex items-center gap-1 rounded-lg border border-rule/90 bg-white/95 px-2.5 py-1 text-[11px] font-semibold text-navy shadow-sm backdrop-blur-xs transition hover:border-brand hover:text-brand cursor-pointer"
                    title="Về vị trí ghim"
                  >
                    <svg className="size-3 text-brand" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                      <circle cx="12" cy="12" r="7" strokeWidth="2" />
                      <path strokeWidth="2" d="M12 2v3m0 14v3M2 12h3m14 0h3" />
                    </svg>
                    <span>Về ghim</span>
                  </button>
                </div>
              )}
            </>
          ) : (
            <div className="size-full flex flex-col items-center justify-center p-4 text-center bg-gradient-to-b from-slate-50 to-blue-50/40">
              <div className="size-10 rounded-full bg-brand/10 text-brand grid place-items-center mb-2 shadow-xs">
                <svg className="size-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M17.657 16.657L13.414 20.9a1.998 1.998 0 01-2.827 0l-4.244-4.243a8 8 0 1111.314 0z" />
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M15 11a3 3 0 11-6 0 3 3 0 016 0z" />
                </svg>
              </div>
              <p className="font-bold text-xs sm:text-sm text-navy max-w-md truncate px-3">
                📍 {address || companyName || "Vị trí làm việc"}
              </p>
              <p className="text-[11px] text-gray-500 mt-0.5">
                Tọa độ: {latitude.toFixed(5)}, {longitude.toFixed(5)}
              </p>
              <a
                href={googleMapsUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="mt-2.5 inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-xl bg-brand text-white text-xs font-semibold hover:bg-brand/90 transition shadow-xs"
              >
                <span>Xem vị trí trên Google Maps</span>
                <span>↗</span>
              </a>
            </div>
          )}
        </div>

        {/* Map footer info */}
        {compact ? null : hideFooterActions ? (
          <div className="flex flex-wrap items-center justify-between gap-2 bg-white px-4 py-2.5 text-xs text-ink-soft border-t border-rule">
            <span className="font-medium text-navy">{address}</span>
            <span className="font-mono text-[11px] text-ink-soft">
              {latitude.toFixed(5)}, {longitude.toFixed(5)}
            </span>
          </div>
        ) : (
          <div className="flex flex-wrap items-center justify-between gap-3 bg-white px-4 py-2.5 text-xs text-ink-soft border-t border-rule">
            <span className="font-medium text-navy flex items-center gap-1.5">
              <span>{address}</span>
              <span className="text-gray-400">({latitude.toFixed(5)}, {longitude.toFixed(5)})</span>
            </span>
            <div className="flex items-center gap-3">
              {webGlSupported && (
                <>
                  <button
                    type="button"
                    onClick={handleRecenter}
                    className="font-medium text-brand hover:underline cursor-pointer"
                  >
                    Xem lại vị trí trên bản đồ
                  </button>
                  <span>•</span>
                </>
              )}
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
        )}
      </div>
    </MapErrorBoundary>
  )
}
