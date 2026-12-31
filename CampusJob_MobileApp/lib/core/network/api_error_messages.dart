/// Bảng Việt hóa mã lỗi và thông báo lỗi trả về từ Backend (đồng bộ với Web `errorMessages.ts`).
class ApiErrorMessages {
  ApiErrorMessages._();

  static const Map<int, String> _byCode = {
    // CV & Hồ sơ bảo mật
    2032:
        'CV này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật mới nên không thể xem trực tiếp.',
    2056:
        'Ảnh minh chứng này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật nên không thể xem trực tiếp.',

    // Tin tuyển dụng (4001-4023)
    4001: 'Không tìm thấy tin tuyển dụng.',
    4002: 'Bạn không có quyền thao tác trên tin tuyển dụng này.',
    4003: 'Không tìm thấy ca làm việc thuộc tin tuyển dụng này.',
    4004: 'Không tìm thấy ngành nghề đã chọn.',
    4006:
        'Tin tuyển dụng ở trạng thái này không thể chỉnh sửa hoặc thay đổi hiển thị.',
    4007: 'Không thể xóa ca làm việc đã có ứng viên nộp hồ sơ.',
    4008: 'Không thể thay đổi ngày hoặc giờ của ca làm việc đã có ứng viên.',
    4009:
        'Số lượng tuyển của ca không thể nhỏ hơn số vị trí đã xác nhận hoặc đang chờ phản hồi.',
    4010:
        'Không thể sửa tiêu chí sàng lọc AI khi tin đã có ứng viên nộp hồ sơ.',
    4011:
        'Không thể mở hiển thị tin tuyển dụng đã bị AI hoặc Quản lý từ chối.',
    4016: 'Chỉ có thể đóng tin tuyển dụng đang ở trạng thái Đang tuyển.',
    4017: 'Không thể đóng tin đang chờ kiểm duyệt hoặc cần chỉnh sửa.',
    4018:
        'Không thể đóng tin khi vẫn còn lời mời nhận việc đang chờ ứng viên phản hồi.',
    4019:
        'Hạn nhận hồ sơ hoặc hạn dự án không thể sớm hơn hạn phản hồi của lời mời đang chờ.',
    4020:
        'Không thể chỉnh sửa tin vì đã có ứng viên nộp hồ sơ. Bạn có thể đóng tin hoặc đăng tin mới.',
    4021:
        'Hạn bàn giao dự án không thể sớm hơn hạn phản hồi lời mời đang chờ.',
    4022: 'Hạn nhận hồ sơ không thể sớm hơn hạn phản hồi lời mời đang chờ.',
    4023:
        'Tin đã có ứng viên nên không thể sửa điều khoản cốt lõi (lương, địa điểm, hạn nộp, ca làm). Chỉ có thể sửa tiêu đề, mô tả và yêu cầu.',

    // Ứng viên / Lời mời / Hoàn thành / Vắng mặt (3001-3035)
    3001: 'Không tìm thấy hồ sơ ứng tuyển này.',
    3002: 'Không thể thực hiện thao tác ở trạng thái hiện tại của hồ sơ.',
    3003: 'Không thể gửi lời mời vì ca làm việc đã bắt đầu hoặc đã qua.',
    3004:
        'Ca làm việc này đã đủ số lượng tuyển hoặc đang được giữ chỗ bởi các lời mời khác.',
    3005: 'Chỉ có thể báo vắng mặt sau khi ca làm việc đã bắt đầu.',
    3006: 'Chỉ có thể xác nhận hoàn thành sau khi ca làm việc đã kết thúc.',
    3007: 'Vui lòng nhập lý do báo vắng mặt cho ứng viên.',
    3008: 'Lý do báo vắng mặt không được vượt quá 500 ký tự.',
    3009: 'Lý do từ chối ứng viên không được vượt quá 500 ký tự.',
    3014: 'Một số tiêu chí sàng lọc không thuộc tin tuyển dụng này.',
    3016: 'Tên các tiêu chí sàng lọc AI không được trùng nhau.',
    3019: 'Không tìm thấy bản lưu CV của hồ sơ ứng tuyển này.',
    3022: 'Ứng viên đã có lịch làm việc trùng giờ với ca này.',
    3025: 'Hồ sơ ứng tuyển vừa được cập nhật. Vui lòng tải lại và thử lại.',
    3032: 'Không áp dụng báo vắng mặt theo ca cho tin dạng Dự án.',
    3035: 'Không thể xác nhận lời mời vì tin tuyển dụng không còn mở.',
    3036:
        'Đã quá hạn 72 giờ kể từ khi kết thúc ca / hạn bàn giao. Hệ thống đã chuyển sang tự động hoàn thành.',
    3037: 'Lý do báo vắng mặt / không bàn giao phải có ít nhất 5 ký tự.',
    3038: 'Không tìm thấy cặp ca.',
    3039: 'Hai ca này không ghép được với nhau.',
    3040: 'Ca này đã được ghép với một ca khác.',

    // Geocoding & Xác minh NTD
    8002:
        'Không thể xác định tọa độ từ địa chỉ đã nhập. Vui lòng nhập địa chỉ chi tiết hơn.',
    9102: 'Bạn đã có một yêu cầu xác minh đang chờ Quản lý thẩm định.',
    9104: 'Hồ sơ doanh nghiệp đã được xác minh trước đó.',
    4024:
        'Bạn đã đạt giới hạn tối đa 10 bản nháp. Vui lòng xuất bản hoặc xóa bớt bản nháp cũ trước khi tạo thêm.',
    4025: 'Chỉ có thể xóa tin tuyển dụng ở trạng thái Bản nháp.',
    4026: 'Cập nhật số điện thoại hoặc email liên lạc trong hồ sơ nhà tuyển dụng trước khi đăng tin.',
    4027: 'Vui lòng hoàn thiện đầy đủ hồ sơ nhà tuyển dụng (địa chỉ làm việc, phương thức liên lạc và phần giới thiệu & nhu cầu công việc) trước khi đăng tin.',
  };

  static String localize(String raw, {int? appCode}) {
    final trimmed = raw.trim();
    final lower = trimmed.toLowerCase();

    // 1. Auth & tài khoản
    if (appCode == 1005 ||
        lower.contains('not activated') ||
        lower.contains('verify your account')) {
      return 'Tài khoản chưa được kích hoạt. Vui lòng kiểm tra email để xác thực OTP.';
    }
    if (appCode == 1002 ||
        lower.contains('incorrect email or password') ||
        lower.contains('invalid credentials') ||
        lower.contains('invalid username or password') ||
        lower.contains('invalid email or password') ||
        lower.contains('wrong password')) {
      return 'Tài khoản hoặc mật khẩu không chính xác.';
    }
    if (appCode == 1006 ||
        lower.contains('account has been locked') ||
        lower.contains('blocked')) {
      return 'Tài khoản của bạn đã bị khóa. Vui lòng liên hệ quản trị viên để được hỗ trợ.';
    }
    if (appCode == 1009 || lower.contains('invalid or expired otp')) {
      return 'Mã OTP không chính xác hoặc đã hết hạn. Vui lòng kiểm tra lại.';
    }
    if (appCode == 1010 || lower.contains('wait before requesting')) {
      return 'Vui lòng chờ ít phút trước khi yêu cầu gửi lại mã OTP.';
    }
    if (appCode == 1014 || lower.contains('too many failed login')) {
      return 'Bạn đã đăng nhập sai quá nhiều lần. Vui lòng thử lại sau ít phút.';
    }
    if (appCode == 1026 ||
        lower.contains('only supported on the web portal')) {
      return 'Tài khoản này chỉ hỗ trợ đăng nhập trên Cổng Web. Ứng dụng di động chỉ dành cho Sinh viên và Nhà tuyển dụng.';
    }

    // 2. Gói dịch vụ & Hạn mức đăng tin (ưu tiên khớp nội dung vì mã 5001-5003 dùng chung)
    if (lower.contains('insufficient normal') ||
        lower.contains('normal posting quota')) {
      return 'Bạn không còn đủ lượt đăng tin thường. Vui lòng mua thêm gói hoặc lưu bản nháp.';
    }
    if (lower.contains('insufficient urgent') ||
        lower.contains('urgent posting quota')) {
      return 'Bạn không còn đủ lượt đăng tin tuyển gấp. Vui lòng mua thêm gói hoặc bỏ chọn tuyển gấp.';
    }
    if (lower.contains('insufficient posting quota')) {
      return 'Bạn không đủ hạn mức đăng tin. Vui lòng mua thêm gói dịch vụ.';
    }
    if (lower.contains('package') && lower.contains('not found')) {
      return 'Không tìm thấy gói dịch vụ phù hợp.';
    }
    if (lower.contains('package') && lower.contains('inactive')) {
      return 'Gói dịch vụ này hiện đã ngừng cung cấp.';
    }
    if (lower.contains('payment') && lower.contains('not found')) {
      return 'Không tìm thấy đơn thanh toán.';
    }
    if (lower.contains('already completed')) {
      return 'Đơn thanh toán này đã được xử lý trước đó.';
    }

    // 3. Tra cứu theo mã lỗi chuẩn BE
    if (appCode != null && _byCode.containsKey(appCode)) {
      return _byCode[appCode]!;
    }

    // 4. Khớp văn bản tiếng Anh phổ biến từ validator / server
    if (lower.contains('migrated to supported protected storage')) {
      return 'CV này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật mới nên không thể xem trực tiếp.';
    }
    if (lower.contains('evidence storage reference is invalid')) {
      return 'Ảnh minh chứng này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật nên không thể xem trực tiếp.';
    }
    if (lower.contains('closed or expired job postings cannot be edited')) {
      return 'Tin tuyển dụng ở trạng thái này không thể chỉnh sửa hoặc thay đổi hiển thị.';
    }
    if (lower.contains('only open job postings can be closed')) {
      return 'Chỉ có thể đóng tin tuyển dụng đang ở trạng thái Đang tuyển.';
    }
    if (lower.contains('already have a verification request pending')) {
      return 'Bạn đã có một yêu cầu xác minh đang chờ Quản lý thẩm định.';
    }
    if (lower.contains('could not resolve coordinates')) {
      return 'Không thể xác định tọa độ từ địa chỉ đã nhập. Vui lòng nhập địa chỉ chi tiết hơn.';
    }
    if (lower.contains('one or more validation errors occurred')) {
      return 'Dữ liệu nhập chưa hợp lệ. Vui lòng kiểm tra lại các trường thông tin.';
    }
    if (lower.contains('valid categoryid')) {
      return 'Vui lòng chọn ngành nghề hợp lệ.';
    }
    if (lower.contains('unauthorized') ||
        lower.contains('authentication required')) {
      return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    }

    return trimmed;
  }
}
