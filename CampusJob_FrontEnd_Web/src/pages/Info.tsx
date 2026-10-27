const docs: Record<string, [string, string[]]> = {
  help: ["Trung tâm trợ giúp", ["Tìm việc: dùng ô tìm kiếm hoặc bộ lọc theo ngành, khu vực, mức lương trên trang Việc làm.", "Ứng tuyển: đăng nhập, chọn CV và gửi hồ sơ. Theo dõi trạng thái tại mục Ứng tuyển & Đã lưu.", "Quên mật khẩu: chọn “Quên mật khẩu” ở trang đăng nhập để nhận liên kết đặt lại qua email.", "Cần hỗ trợ thêm: hotro@campusjob.vn hoặc hotline 1900 6820 (8:00 – 18:00)."]],
  terms: ["Điều khoản sử dụng", ["Người dùng cung cấp thông tin chính xác khi tạo tài khoản và chịu trách nhiệm về nội dung do mình đăng tải.", "Nhà tuyển dụng không được thu phí ứng viên dưới mọi hình thức và không đăng tin sai sự thật.", "Nội dung vi phạm có thể bị ẩn, tài khoản có thể bị tạm khóa hoặc chặn theo quyết định của bộ phận quản lý.", "CampusJob là nền tảng kết nối; hợp đồng lao động được thỏa thuận trực tiếp giữa các bên."]],
  privacy: ["Chính sách bảo mật", ["Chúng tôi chỉ thu thập thông tin cần thiết để kết nối sinh viên và nhà tuyển dụng.", "Hồ sơ chỉ hiển thị với nhà tuyển dụng khi bạn bật chia sẻ hồ sơ hoặc chủ động ứng tuyển.", "Mật khẩu được lưu ở dạng mã hóa; bạn có thể yêu cầu ngừng hoạt động tài khoản bất kỳ lúc nào.", "Thao tác quản trị được ghi nhật ký để bảo đảm an toàn hệ thống."]],
  safety: ["Quy định an toàn lao động", ["Không chuyển tiền đặt cọc hay phí giữ chỗ cho bất kỳ nhà tuyển dụng nào.", "Ưu tiên phỏng vấn ở nơi công cộng hoặc địa điểm làm việc đã được xác minh.", "Trao đổi thông tin công việc qua nền tảng để có bằng chứng khi cần khiếu nại.", "Gặp dấu hiệu lừa đảo, hãy dùng nút Báo cáo trên tin tuyển dụng."]],
  cv: ["Hướng dẫn viết hồ sơ", ["Giới thiệu ngắn gọn 2–3 câu về bản thân và mục tiêu làm thêm.", "Liệt kê kỹ năng liên quan đến công việc: giao tiếp, ngoại ngữ, Excel…", "Ghi rõ lịch rảnh trong tuần để nhà tuyển dụng sắp ca dễ hơn.", "Đặt CV mặc định để ứng tuyển nhanh chỉ với một thao tác."]],
  complaint: ["Khiếu nại & báo cáo", ["Báo cáo tin tuyển dụng: mở chi tiết tin và chọn Báo cáo.", "Báo cáo bài viết hoặc bình luận: dùng nút Báo cáo trong mục Cộng đồng.", "Quản lý sẽ xem xét và thông báo kết quả xử lý.", "Khiếu nại khác: hotro@campusjob.vn."]],
}

export default function Info({ slug }: { slug?: string }) {
  const d = docs[slug ?? ""] ?? docs.help
  return (
    <div className="wash flex-1">
      <div className="mx-auto max-w-2xl px-5 py-14">
        <h1 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">{d[0]}</h1>
        <ul className="mt-8 space-y-4">{d[1].map((t) => <li key={t} className="rounded-[28px] bg-white p-5 text-sm leading-6">{t}</li>)}</ul>
      </div>
    </div>
  )
}
