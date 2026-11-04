// API codes remain stable even when the server's English wording changes.
const accountErrors = [
  [6004, "The post was not found.", "Bài viết không còn tồn tại hoặc đã bị xóa."],
  [6012, "Post content must not exceed 1000 characters.", "Bài viết không được vượt quá 1.000 ký tự."],
  [7405, "The content may violate community guidelines. Please review and revise it.", "Nội dung có dấu hiệu vi phạm quy tắc cộng đồng. Vui lòng kiểm tra và chỉnh sửa trước khi đăng."],
  [7406, "Content moderation is currently unavailable. Please try again later.", "Dịch vụ kiểm duyệt nội dung tạm thời không khả dụng. Bài viết chưa được đăng, vui lòng thử lại sau."],
  [1001, "Authentication is required to access this resource.", "Bạn cần đăng nhập để sử dụng chức năng này."],
  [1002, "Incorrect email or password. Please check again.", "Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại."],
  [1003, "The authentication token is invalid.", "Thông tin xác thực không hợp lệ. Vui lòng đăng nhập lại."],
  [1004, "Your session has expired. Please sign in again to continue.", "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại để tiếp tục."],
  [1005, "Your account is not activated. Please check your email to verify your account.", "Tài khoản chưa được xác minh. Vui lòng kiểm tra email để xác minh tài khoản."],
  [1006, "Your account has been blocked or deactivated due to policy violations. Please contact support for assistance.", "Tài khoản đang bị hạn chế hoặc ngừng hoạt động. Vui lòng liên hệ quản trị viên để được hỗ trợ."],
  [1007, "An account with this email address already exists.", "Email này đã được sử dụng cho một tài khoản khác."],
  [1008, "This username is already taken", "Tên đăng nhập này đã được sử dụng."],
  [1009, "The verification code (OTP) is invalid or has expired.", "Mã xác nhận (OTP) không hợp lệ hoặc đã hết hạn."],
  [1010, "Please wait at least 60 seconds before requesting a new OTP or try again later.", "Vui lòng chờ ít nhất 60 giây trước khi yêu cầu mã OTP mới hoặc thử lại sau."],
  [1011, "Public registration only allows JOBSEEKER or RECRUITER roles.", "Chỉ có thể đăng ký tài khoản người tìm việc hoặc nhà tuyển dụng."],
  [1012, "Current password is incorrect.", "Mật khẩu hiện tại không chính xác."],
  [1013, "The new password must be different from your current password.", "Mật khẩu mới phải khác mật khẩu hiện tại."],
  [1014, "Too many failed login attempts. Please try again in 15 minutes.", "Bạn đã đăng nhập sai quá nhiều lần. Vui lòng thử lại sau 15 phút."],
  [1015, "Failed to send verification email. Please try again later.", "Không thể gửi email xác minh. Vui lòng thử lại sau."],
  [1020, "Only active administrators can perform this action.", "Bạn cần tài khoản quản trị viên đang hoạt động để thực hiện thao tác này."],
  [1021, "User account was not found.", "Không tìm thấy tài khoản người dùng."],
  [1022, "Role was not found.", "Không tìm thấy vai trò được chọn."],
  [1023, "Cannot modify an administrator account.", "Không thể chỉnh sửa tài khoản quản trị viên."],
  [1024, "You cannot change the status of your own account.", "Bạn không thể thay đổi trạng thái tài khoản của chính mình."],
  [1025, "The account already has this status.", "Tài khoản đã ở trạng thái này."],
  [1030, "Google authentication is invalid or has expired. Please try again.", "Thông tin xác thực Google không hợp lệ hoặc đã hết hạn. Vui lòng thử lại."],
  [1031, "Google authentication is temporarily unavailable. Please try again later.", "Đăng nhập bằng Google tạm thời không khả dụng. Vui lòng thử lại sau."],
  [1032, "Google sign-in has expired. Please select your Google account again.", "Phiên đăng nhập Google đã hết hạn. Vui lòng chọn lại tài khoản Google."],
  [1033, "This account is already linked to a Google identity. Please sign in again.", "Tài khoản này đã được liên kết với Google. Vui lòng đăng nhập lại."],
  [1034, "Google sign-in has not been configured. Please contact the administrator.", "Đăng nhập bằng Google chưa được cấu hình. Vui lòng liên hệ quản trị viên."],
] as const

const byCode = new Map<number, string>(accountErrors.map(([code, , message]) => [code, message]))
const byText = new Map<string, string>([
  ["you do not have permission to modify this post.", "Bạn chỉ có thể sửa hoặc xóa bài viết do chính mình đăng."],
  ...accountErrors.map(([, english, vietnamese]) => [english.toLowerCase(), vietnamese] as [string, string]),
  ["this field is required.", "Vui lòng nhập đầy đủ thông tin bắt buộc."],
  ["invalid email format. please enter a valid email address.", "Email chưa đúng định dạng. Vui lòng kiểm tra lại."],
  ["invalid phone number format. please enter 9-15 digits.", "Số điện thoại chưa hợp lệ. Vui lòng nhập từ 9 đến 15 chữ số."],
  ["password must be at least 8 characters long and include a number and a special character.", "Mật khẩu phải có ít nhất 8 ký tự, gồm số và ký tự đặc biệt."],
  ["passwords do not match.", "Mật khẩu xác nhận chưa khớp."],
  ["you must agree to the terms and conditions.", "Bạn cần đồng ý với điều khoản để tiếp tục."],
  ["public registration only permits jobseeker or recruiter.", "Chỉ có thể đăng ký tài khoản người tìm việc hoặc nhà tuyển dụng."],
  ["company name is required for recruiter registration.", "Vui lòng nhập tên doanh nghiệp khi đăng ký tài khoản nhà tuyển dụng."],
  ["full name is required and must not exceed 100 characters.", "Vui lòng nhập họ tên, tối đa 100 ký tự."],
  ["validation failed", "Thông tin chưa hợp lệ. Vui lòng kiểm tra lại."],
  ["one or more validation errors occurred.", "Thông tin chưa hợp lệ. Vui lòng kiểm tra lại."],
  ["application error", "Không thể thực hiện yêu cầu. Vui lòng thử lại."],
  ["unauthorized", "Bạn cần đăng nhập lại để tiếp tục."],
  ["forbidden", "Bạn không có quyền thực hiện thao tác này."],
  ["not found", "Không tìm thấy dữ liệu yêu cầu."],
  ["server error", "Máy chủ tạm thời không xử lý được yêu cầu. Vui lòng thử lại."],
  ["an unexpected error occurred.", "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau."],
])

export function localizeErrorCode(value: unknown): string | undefined {
  return typeof value === "number" || typeof value === "string" ? byCode.get(Number(value)) : undefined
}

export function localizeErrorText(value: unknown): string | undefined {
  if (typeof value !== "string" || !value.trim() || value.trim().startsWith("<")) return undefined
  const text = value.trim()
  const known = byText.get(text.toLowerCase())
  if (known) return known
  const lengthError = /^The input exceeds the maximum length of (\d+) characters\.$/i.exec(text)
  return lengthError ? `Thông tin nhập không được vượt quá ${lengthError[1]} ký tự.` : text
}
