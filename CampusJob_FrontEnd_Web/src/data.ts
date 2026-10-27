export type Job = {
  id: number
  title: string
  company: string
  tagline: string
  district: string
  min: number
  max: number
  unit: "giờ" | "ngày" | "buổi"
  shift: string
  time: "Buổi sáng" | "Buổi chiều" | "Buổi tối"
  shiftType: "Ca cố định" | "Ca linh hoạt"
  cat: string
  posted: string
  slots: number
  deadline: string
  days: string
  desc: string[]
  req: string[]
}

export const categories = ["Phục vụ", "Bán hàng", "Gia sư", "Giao hàng", "Sự kiện", "Văn phòng"] as const

export const districts = ["Cầu Giấy", "Nam Từ Liêm", "Thanh Xuân", "Ba Đình", "Hà Đông", "Đống Đa"]

export const jobs: Job[] = [
  {
    id: 9021, title: "Nhân viên phục vụ Part-time", company: "ABC Coffee", tagline: "Chuỗi cà phê học thuật sinh viên", district: "Cầu Giấy",
    min: 25000, max: 30000, unit: "giờ", shift: "Ca tối · 18:00 – 22:00", time: "Buổi tối", shiftType: "Ca cố định", cat: "Phục vụ",
    posted: "Đăng 2 giờ trước", slots: 3, deadline: "28/02/2026", days: "Thứ 2 – Chủ nhật (chọn 4–6 ca)",
    desc: [
      "Tiếp đón khách hàng, giới thiệu chỗ ngồi phù hợp cho việc học nhóm hoặc cá nhân; hỗ trợ ghi order đồ uống thông qua máy POS cầm tay.",
      "Hỗ trợ pha chế ra đồ theo công thức định lượng tiêu chuẩn (được đào tạo trực tiếp trong 3 ngày thử việc đầu tiên).",
      "Dọn dẹp bàn học nhanh chóng sau khi khách rời đi, luôn đảm bảo không gian yên tĩnh và ánh sáng tiêu chuẩn.",
      "Kiểm kê nguyên phụ liệu tồn cuối ca, vệ sinh máy móc thiết bị và bàn giao sổ nhật ký vận hành cho ca sáng hôm sau.",
    ],
    req: [
      "Sinh viên đang theo học tại các trường Đại học, Cao đẳng trên địa bàn Hà Nội (ưu tiên khu vực Cầu Giấy, Nam Từ Liêm, Thanh Xuân).",
      "Trung thực, tính kỷ luật cao, cam kết đi làm đúng giờ; giữ thái độ lịch sự, văn minh và tôn trọng khách hàng.",
      "Đăng ký tối thiểu 04 ca/tuần và cam kết đồng hành tối thiểu trong thời gian 03 tháng.",
      "Không yêu cầu kinh nghiệm phục vụ trước đó; cửa hàng sẽ trực tiếp cầm tay chỉ việc.",
    ],
  },
  {
    id: 9018, title: "Nhân viên bán hàng", company: "XYZ Store", tagline: "Cửa hàng tiện lợi và văn phòng phẩm", district: "Nam Từ Liêm",
    min: 30000, max: 30000, unit: "giờ", shift: "Ca linh hoạt", time: "Buổi chiều", shiftType: "Ca linh hoạt", cat: "Bán hàng",
    posted: "Đăng 4 giờ trước", slots: 2, deadline: "05/03/2026", days: "Thứ 2 – Thứ 6",
    desc: ["Tư vấn và bán hàng tại quầy, thu ngân và xuất hóa đơn cho khách.", "Sắp xếp hàng hóa lên kệ, kiểm tra hạn sử dụng và báo cáo hàng tồn cuối ca.", "Giữ gìn khu vực bán hàng sạch sẽ, gọn gàng."],
    req: ["Sinh viên năm 1 đến năm 4, sẵn sàng làm 3 buổi/tuần trở lên.", "Giao tiếp tốt, cẩn thận với tiền và hàng hóa.", "Không yêu cầu kinh nghiệm, được đào tạo sử dụng phần mềm bán hàng."],
  },
  {
    id: 9005, title: "Gia sư Tiếng Anh", company: "Education Center", tagline: "Trung tâm phát triển kỹ năng ngoại ngữ", district: "Thanh Xuân",
    min: 80000, max: 120000, unit: "giờ", shift: "Buổi tối · 19:00 – 21:00", time: "Buổi tối", shiftType: "Ca cố định", cat: "Gia sư",
    posted: "Đăng hôm nay", slots: 4, deadline: "10/03/2026", days: "Thứ 3, Thứ 5, Thứ 7",
    desc: ["Dạy kèm tiếng Anh giao tiếp cho học sinh THCS theo giáo trình có sẵn của trung tâm.", "Nhận xét và gửi báo cáo tiến độ học tập hằng tuần cho phụ huynh.", "Phối hợp với giáo viên chủ nhiệm lớp để điều chỉnh lộ trình."],
    req: ["Sinh viên ngành Ngôn ngữ Anh hoặc có chứng chỉ IELTS 6.5 trở lên.", "Kiên nhẫn, có khả năng truyền đạt rõ ràng.", "Ưu tiên ứng viên đã từng dạy kèm hoặc làm trợ giảng."],
  },
  {
    id: 8992, title: "Nhân viên hỗ trợ sự kiện", company: "Event Agency", tagline: "Đơn vị tổ chức hội nghị và sự kiện", district: "Ba Đình",
    min: 350000, max: 350000, unit: "ngày", shift: "Theo ca sự kiện", time: "Buổi sáng", shiftType: "Ca cố định", cat: "Sự kiện",
    posted: "Đăng hôm nay", slots: 12, deadline: "01/03/2026", days: "Cuối tuần",
    desc: ["Đón tiếp khách mời, phát tài liệu và hướng dẫn khách vào khu vực hội nghị.", "Hỗ trợ ban tổ chức setup sân khấu, bàn ghế trước giờ khai mạc.", "Thu dọn và kiểm kê vật dụng sau sự kiện."],
    req: ["Ngoại hình gọn gàng, giao tiếp tự tin.", "Có thể làm việc cả ngày vào cuối tuần.", "Chấp nhận trang phục đồng phục do đơn vị cung cấp."],
  },
  {
    id: 8974, title: "Nhân viên đóng gói Part-time", company: "Online Store", tagline: "Kho vận và vận hành thương mại điện tử", district: "Hà Đông",
    min: 28000, max: 28000, unit: "giờ", shift: "Ca chiều · 13:00 – 17:00", time: "Buổi chiều", shiftType: "Ca cố định", cat: "Giao hàng",
    posted: "Đăng 1 ngày trước", slots: 6, deadline: "12/03/2026", days: "Thứ 2 – Thứ 7",
    desc: ["Kiểm tra, đóng gói đơn hàng theo danh sách xuất kho.", "Dán nhãn vận chuyển và phân loại đơn theo đơn vị giao hàng.", "Giữ khu vực làm việc ngăn nắp, báo cáo hàng lỗi."],
    req: ["Sức khỏe tốt, cẩn thận, nhanh nhẹn.", "Làm tối thiểu 3 ca/tuần.", "Không cần kinh nghiệm."],
  },
  {
    id: 9014, title: "Nhân viên phục vụ ca tối", company: "Moon Cafe", tagline: "Không gian làm việc sinh viên", district: "Cầu Giấy",
    min: 30000, max: 30000, unit: "giờ", shift: "Ca linh hoạt · Buổi tối", time: "Buổi tối", shiftType: "Ca linh hoạt", cat: "Phục vụ",
    posted: "Đăng 4 giờ trước", slots: 2, deadline: "06/03/2026", days: "Linh hoạt theo lịch học",
    desc: ["Phục vụ đồ uống và đồ ăn nhẹ cho khách tại quán.", "Hỗ trợ thu ngân và dọn bàn trong ca.", "Giữ gìn không gian yên tĩnh cho khách học bài."],
    req: ["Sinh viên có thể làm ít nhất 3 tối/tuần.", "Thái độ niềm nở, trung thực.", "Có thể đứng liên tục trong ca 4 giờ."],
  },
  {
    id: 9008, title: "Nhân viên phục vụ trà và đồ uống", company: "Tea House Cầu Giấy", tagline: "Quán trà sữa và ăn vặt", district: "Cầu Giấy",
    min: 27000, max: 32000, unit: "giờ", shift: "17:30 – 22:00", time: "Buổi tối", shiftType: "Ca linh hoạt", cat: "Phục vụ",
    posted: "Đăng hôm nay", slots: 3, deadline: "08/03/2026", days: "Thứ 2 – Chủ nhật",
    desc: ["Pha chế trà sữa, topping theo công thức tiêu chuẩn.", "Nhận order, thanh toán và đóng gói đồ mang đi.", "Vệ sinh dụng cụ và quầy bar cuối ca."],
    req: ["Sinh viên chăm chỉ, nhanh nhẹn.", "Ưu tiên ứng viên từng làm F&B.", "Có thể làm cuối tuần."],
  },
  {
    id: 8995, title: "Nhân viên phục vụ nhà hàng Part-time", company: "Restaurant Bistro XYZ", tagline: "Ẩm thực hiện đại", district: "Cầu Giấy",
    min: 30000, max: 35000, unit: "giờ", shift: "Ca tối cố định", time: "Buổi tối", shiftType: "Ca cố định", cat: "Phục vụ",
    posted: "Đăng hôm nay", slots: 4, deadline: "15/03/2026", days: "Thứ 4 – Chủ nhật",
    desc: ["Đón khách, giới thiệu thực đơn và ghi order.", "Bưng bê, hỗ trợ nhà bếp ra món đúng thời gian.", "Dọn bàn và chuẩn bị bàn cho lượt khách tiếp theo."],
    req: ["Ngoại hình sáng, giao tiếp lịch sự.", "Làm ca tối cố định 4 ngày/tuần.", "Được đào tạo quy trình phục vụ."],
  },
  {
    id: 8960, title: "Trợ giảng tiếng Anh thiếu nhi", company: "Apollo Junior Hub", tagline: "Trung tâm tiếng Anh thiếu nhi", district: "Ba Đình",
    min: 60000, max: 60000, unit: "giờ", shift: "Chiều T7, CN", time: "Buổi chiều", shiftType: "Ca cố định", cat: "Gia sư",
    posted: "Đăng 3 ngày trước", slots: 2, deadline: "20/03/2026", days: "Thứ 7, Chủ nhật",
    desc: ["Hỗ trợ giáo viên chính điều hành lớp học và các trò chơi ngôn ngữ.", "Chấm bài tập nhỏ và ghi nhận sự tiến bộ của học sinh.", "Chuẩn bị học liệu trước giờ học."],
    req: ["Phát âm tiếng Anh rõ ràng.", "Yêu trẻ, kiên nhẫn.", "Ưu tiên sinh viên sư phạm."],
  },
  {
    id: 8950, title: "Hỗ trợ kỹ thuật / trực phòng Lab máy tính", company: "Phòng CNTT Trường ĐHQG", tagline: "Đơn vị đào tạo công nghệ thông tin", district: "Cầu Giấy",
    min: 35000, max: 35000, unit: "giờ", shift: "Ca sáng · 08:00 – 12:00", time: "Buổi sáng", shiftType: "Ca cố định", cat: "Văn phòng",
    posted: "Đăng 3 giờ trước", slots: 2, deadline: "09/03/2026", days: "Thứ 2 – Thứ 6",
    desc: ["Kiểm tra tình trạng máy tính và thiết bị trước giờ thực hành.", "Hỗ trợ sinh viên khác xử lý sự cố phần mềm cơ bản.", "Ghi nhật ký sử dụng phòng máy."],
    req: ["Sinh viên ngành CNTT hoặc tương đương.", "Biết cài đặt hệ điều hành và phần mềm cơ bản.", "Cẩn thận, có trách nhiệm."],
  },
  {
    id: 8941, title: "Nhân viên trực tổng đài part-time (CSKH)", company: "Logistics Express VN", tagline: "Công ty vận chuyển và giao nhận", district: "Đống Đa",
    min: 27000, max: 32000, unit: "giờ", shift: "Ca chiều · 14:00 – 18:00", time: "Buổi chiều", shiftType: "Ca linh hoạt", cat: "Văn phòng",
    posted: "Đăng 4 giờ trước", slots: 5, deadline: "14/03/2026", days: "Thứ 2 – Thứ 6",
    desc: ["Tiếp nhận cuộc gọi và tin nhắn từ khách hàng về tình trạng đơn hàng.", "Ghi nhận khiếu nại và chuyển bộ phận xử lý.", "Cập nhật thông tin vào hệ thống chăm sóc khách hàng."],
    req: ["Giọng nói rõ ràng, giao tiếp tốt.", "Sử dụng thành thạo máy tính văn phòng.", "Làm tối thiểu 4 buổi/tuần."],
  },
  {
    id: 8930, title: "Gia sư Toán THCS buổi tối", company: "Trung tâm Gia sư Khang", tagline: "Trung tâm gia sư học thuật", district: "Đống Đa",
    min: 120000, max: 150000, unit: "buổi", shift: "Tối T3, T5, T7 · 19:30 – 21:00", time: "Buổi tối", shiftType: "Ca cố định", cat: "Gia sư",
    posted: "Đăng 5 giờ trước", slots: 3, deadline: "18/03/2026", days: "Thứ 3, Thứ 5, Thứ 7",
    desc: ["Dạy Toán lớp 7 – lớp 9 theo chương trình hiện hành.", "Soạn bài tập củng cố và chữa đề.", "Báo cáo kết quả học tập cho phụ huynh theo tuần."],
    req: ["Sinh viên các trường kỹ thuật, sư phạm Toán.", "Nắm chắc kiến thức Toán THCS.", "Ưu tiên sinh viên ĐH Bách khoa, ĐH Sư phạm."],
  },
  {
    id: 8920, title: "Nhân viên sắp xếp và bán sách", company: "Fahasa Bookstore", tagline: "Nhà sách và văn hóa phẩm", district: "Thanh Xuân",
    min: 26000, max: 29000, unit: "giờ", shift: "Cuối tuần · 08:00 – 17:00", time: "Buổi sáng", shiftType: "Ca cố định", cat: "Bán hàng",
    posted: "Đăng hôm qua", slots: 4, deadline: "16/03/2026", days: "Thứ 7, Chủ nhật",
    desc: ["Sắp xếp sách lên kệ theo danh mục.", "Tư vấn sách và thanh toán cho khách.", "Kiểm kê hàng hóa cuối ngày."],
    req: ["Yêu thích sách, môi trường nhà sách.", "Có thể làm trọn ngày cuối tuần.", "Cẩn thận, ngăn nắp."],
  },
]

export const money = (n: number) => n.toLocaleString("vi-VN") + "đ"

export const payText = (j: Job) =>
  j.min === j.max ? `${money(j.min)}/${j.unit}` : `${j.min.toLocaleString("vi-VN")} – ${money(j.max)}/${j.unit}`

export const hourly = (j: Job) => (j.unit === "giờ" ? j.max : j.unit === "ngày" ? j.max / 8 : j.max / 1.5)
