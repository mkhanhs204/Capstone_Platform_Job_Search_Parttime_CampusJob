/** Trường ứng viên đã chọn. Chỉ giữ trong bộ nhớ của trang: chuyển trang còn, tải lại thì mất. */
export interface SchoolChoice {
  latitude: number
  longitude: number
  label: string
}

let chosen: SchoolChoice | null = null

export const getChosenSchool = () => chosen

export function setChosenSchool(school: SchoolChoice) {
  chosen = { latitude: school.latitude, longitude: school.longitude, label: school.label }
}
