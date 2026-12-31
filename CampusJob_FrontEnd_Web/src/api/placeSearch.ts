import { getTrackAsiaApiKey } from "../config/mapConfig"

export interface PlaceSuggestion {
  name: string
  label: string
  lat: number
  lng: number
}

/** Gợi ý địa điểm của TrackAsia. Trả null khi dịch vụ từ chối, để nơi gọi giữ nguyên danh sách đang có. */
export async function searchTrackAsiaPlaces(
  query: string,
  focus?: { latitude: number; longitude: number } | null,
  signal?: AbortSignal,
): Promise<PlaceSuggestion[] | null> {
  const apiKey = encodeURIComponent(getTrackAsiaApiKey())
  const near = focus ? `&focus.point.lat=${focus.latitude}&focus.point.lon=${focus.longitude}` : ""
  const url = `https://maps.track-asia.com/api/v1/autocomplete?text=${encodeURIComponent(query)}&size=6&key=${apiKey}${near}`
  const res = await fetch(url, { signal })
  if (!res.ok) return null
  const data = await res.json()
  return (Array.isArray(data.features) ? data.features : [])
    .filter((f: any) => f?.geometry?.coordinates?.length >= 2)
    .map((f: any) => ({
      name: f.properties?.name || f.properties?.label || query,
      label: f.properties?.label || f.properties?.name || query,
      lat: Number(f.geometry.coordinates[1].toFixed(6)),
      lng: Number(f.geometry.coordinates[0].toFixed(6)),
    }))
}
