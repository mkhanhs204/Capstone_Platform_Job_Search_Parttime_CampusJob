/**
 * Trích xuất 1-2 chữ cái đại diện cho avatar từ tên người dùng hoặc tên công ty.
 * Tự động loại bỏ phần chú thích trong ngoặc đơn/vuông (ví dụ: "Nguyen Minh Anh (Updated)" -> "MA")
 * và bỏ qua ký tự đặc biệt đứng đầu từ.
 */
export function extractNameInitials(
  name?: string | null,
  options: { position?: "last" | "first"; fallback?: string } = {},
): string {
  const { position = "last", fallback = "" } = options
  if (!name) return fallback

  const cleaned = name
    .replace(/\([^)]*\)/g, " ")
    .replace(/\[[^\]]*\]/g, " ")
    .trim()

  const words = cleaned
    .split(/\s+/)
    .map((word) => word.replace(/^[^\p{L}\p{N}]+/u, ""))
    .filter(Boolean)

  if (words.length === 0) return fallback

  const picked = position === "first" ? words.slice(0, 2) : words.slice(-2)
  return picked
    .map((word) => word[0])
    .join("")
    .toUpperCase()
}
