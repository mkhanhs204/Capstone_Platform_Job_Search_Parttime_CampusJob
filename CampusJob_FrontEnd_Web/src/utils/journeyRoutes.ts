import type { FeatureCollection } from "geojson"
import type { JourneyRouteLegDto } from "../api/journeys"

/** Giải mã Google polyline (độ chính xác 5) thành [kinh độ, vĩ độ] theo đúng thứ tự MapLibre cần. */
export function decodePolyline(encoded: string): [lng: number, lat: number][] {
  const points: [number, number][] = []
  let index = 0
  let lat = 0
  let lng = 0

  const readDelta = (): number | null => {
    let result = 0
    let multiplier = 1
    while (index < encoded.length) {
      const chunk = encoded.charCodeAt(index++) - 63
      if (chunk < 0) return null
      result += (chunk % 32) * multiplier
      if (chunk < 32) return result % 2 ? -(result + 1) / 2 : result / 2
      multiplier *= 32
    }
    return null
  }

  while (index < encoded.length) {
    const deltaLat = readDelta()
    const deltaLng = readDelta()
    if (deltaLat === null || deltaLng === null) break
    lat += deltaLat
    lng += deltaLng
    points.push([lng / 1e5, lat / 1e5])
  }

  return points
}

/** Mỗi tuyến là một đường; tuyến đang chọn nằm cuối mảng để được vẽ trên cùng. */
export function buildRouteFeatures(
  legs: JourneyRouteLegDto[],
  selected: Record<string, string>,
): FeatureCollection {
  const features = legs.flatMap((leg) =>
    leg.routes.map((route) => ({
      type: "Feature" as const,
      geometry: { type: "LineString" as const, coordinates: decodePolyline(route.polyline) },
      properties: {
        kind: leg.kind,
        routeId: route.routeId,
        selected: (selected[leg.kind] ?? leg.routes[0]?.routeId) === route.routeId,
      },
    })),
  )
  features.sort((a, b) => Number(a.properties.selected) - Number(b.properties.selected))
  return { type: "FeatureCollection", features }
}

export function getRoutesBounds(
  legs: JourneyRouteLegDto[],
): [[west: number, south: number], [east: number, north: number]] | null {
  const points = legs.flatMap((leg) => leg.routes.flatMap((route) => decodePolyline(route.polyline)))
  if (points.length === 0) return null

  let [west, south] = points[0]
  let [east, north] = points[0]
  for (const [lng, lat] of points) {
    west = Math.min(west, lng)
    east = Math.max(east, lng)
    south = Math.min(south, lat)
    north = Math.max(north, lat)
  }
  return [
    [west, south],
    [east, north],
  ]
}
