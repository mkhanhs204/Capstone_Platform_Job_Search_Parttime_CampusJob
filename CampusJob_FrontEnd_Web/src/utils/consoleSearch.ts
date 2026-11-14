import { foldVi } from "./viText.ts"

export interface ConsoleSearchBaseItem {
  key: string
  label: string
  href: string
  description?: string
  keywords?: string[]
  group?: "console" | "portal"
}

export function matchConsoleSearchRank(
  item: ConsoleSearchBaseItem,
  foldedQuery: string,
): number {
  if (!foldedQuery) return 0
  const label = foldVi(item.label)
  if (label.startsWith(foldedQuery)) return 0
  if (label.includes(foldedQuery)) return 1

  const desc = foldVi(item.description || "")
  const keys = (item.keywords || []).map(foldVi)
  if (desc.includes(foldedQuery) || keys.some((k) => k.includes(foldedQuery))) {
    return 2
  }
  return -1
}

/**
 * Filter and rank console quick-navigation items by Vietnamese-folded query.
 */
export function filterConsoleSearchItems<T extends ConsoleSearchBaseItem>(
  items: T[],
  query: string,
): T[] {
  const folded = foldVi(query)
  if (!folded) return items
  return items
    .map((item, idx) => ({ item, idx, rank: matchConsoleSearchRank(item, folded) }))
    .filter((entry) => entry.rank >= 0)
    .sort((a, b) => a.rank - b.rank || a.idx - b.idx)
    .map((entry) => entry.item)
}
