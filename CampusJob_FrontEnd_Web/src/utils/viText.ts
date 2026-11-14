/**
 * Chuẩn hóa chuỗi tiếng Việt: bỏ dấu, chuyển đ -> d, viết thường, gọn khoảng trắng
 */
export function foldVi(input: string): string {
  return (input || "")
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .replace(/[đĐ]/g, "d")
    .toLowerCase()
    .replace(/\s+/g, " ")
    .trim()
}
