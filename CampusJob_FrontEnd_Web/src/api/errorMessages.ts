// API codes remain stable even when the server's English wording changes.
/** Field keys used by the recruiter posting form for active-offer deadline conflicts. */
export function getProjectDeadlineEditErrorField(code: unknown): "deadline" | "projectDeadline" | null {
  const value = Number(code)
  return value === 4022 ? "deadline" : value === 4021 ? "projectDeadline" : null
}

export function getProjectDeadlineValidationErrors(errors: Record<string, string>): Record<string, string> {
  const fields: Record<string, string> = {}
  if (errors.expiredatutc === "Job expiration time must be in the future.") {
    fields.deadline = "Hạn đóng nhận hồ sơ đã qua trong lúc lưu. Vui lòng chọn thời điểm mới."
  }
  if (errors.deadline === "Project deadline must be in the future.") {
    fields.projectDeadline = "Hạn bàn giao đã qua trong lúc lưu. Vui lòng chọn thời điểm mới."
  }
  return fields
}

const accountErrors = [
  [6004, "The post was not found.", "Bài viết không còn tồn tại hoặc đã bị xóa."],
  [6012, "Post content must not exceed 1000 characters.", "Bài viết không được vượt quá 1.000 ký tự."],
  [6015, "Post is hidden.", "Bài viết hiện đang bị ẩn, không thể thao tác."],
  [6020, "Comment content is required and must not be blank.", "Vui lòng nhập nội dung bình luận."],
  [6021, "Comment content must not exceed 200 characters.", "Nội dung bình luận không được vượt quá 200 ký tự."],
  [6022, "The comment was not found.", "Bình luận không còn tồn tại hoặc đã bị xóa."],
  [6023, "You do not have permission to modify this comment.", "Bạn chỉ có thể chỉnh sửa hoặc xóa bình luận của chính mình."],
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
  [1016, "Failed to send verification SMS. Please try again later.", "Không thể gửi tin nhắn SMS xác minh. Vui lòng thử lại sau."],
  [1017, "An account with this phone number already exists.", "Số điện thoại này đã được sử dụng cho một tài khoản khác."],
  [1018, "A valid phone number is required to send SMS verification code.", "Cần số điện thoại hợp lệ để gửi mã xác minh SMS."],
  [1019, "This phone number has already been verified.", "Số điện thoại này đã được xác minh trước đó."],
  [1020, "Only active administrators can perform this action.", "Bạn cần tài khoản quản trị viên đang hoạt động để thực hiện thao tác này."],
  [1021, "User account was not found.", "Không tìm thấy tài khoản người dùng."],
  [1022, "Role was not found.", "Không tìm thấy vai trò được chọn."],
  [1023, "Cannot modify an administrator account.", "Không thể chỉnh sửa tài khoản quản trị viên."],
  [1024, "You cannot change the status of your own account.", "Bạn không thể thay đổi trạng thái tài khoản của chính mình."],
  [1025, "The account already has this status.", "Tài khoản đã ở trạng thái này."],
  [1026, "This account role is only supported on the Web Portal. Please sign in on the Web Portal.", "Vai trò tài khoản này chỉ hỗ trợ đăng nhập trên Cổng Web."],
  [1030, "Google authentication is invalid or has expired. Please try again.", "Thông tin xác thực Google không hợp lệ hoặc đã hết hạn. Vui lòng thử lại."],
  [1031, "Google authentication is temporarily unavailable. Please try again later.", "Đăng nhập bằng Google tạm thời không khả dụng. Vui lòng thử lại sau."],
  [1032, "Google sign-in has expired. Please select your Google account again.", "Phiên đăng nhập Google đã hết hạn. Vui lòng chọn lại tài khoản Google."],
  [1033, "This account is already linked to a Google identity. Please sign in again.", "Tài khoản này đã được liên kết với Google. Vui lòng đăng nhập lại."],
  [1034, "Google sign-in has not been configured. Please contact the administrator.", "Đăng nhập bằng Google chưa được cấu hình. Vui lòng liên hệ quản trị viên."],
] as const

const recruiterErrors = [
  // --- 03: Candidate Recruitment, Offers, Shifts, Completion, No-Show & Reviews (3001 - 3012) ---
  [3001, "The application was not found for this job posting.", "Không tìm thấy hồ sơ ứng tuyển này cho tin tuyển dụng."],
  [3002, "The application cannot be transitioned from its current status.", "Không thể chuyển đổi trạng thái cho hồ sơ ở thời điểm hiện tại."],
  [3003, "Cannot send a job offer because the work shift has already started or passed.", "Không thể gửi lời mời nhận việc vì ca làm việc đã bắt đầu hoặc đã qua."],
  [3004, "Cannot send a job offer because all vacancies for this shift are currently confirmed or reserved by active offers.", "Không thể gửi lời mời nhận việc vì ca làm này đã đủ người hoặc các chỉ tiêu đang được giữ chỗ."],
  [3005, "Cannot confirm completion or report no-show before the scheduled work shift has started.", "Không thể xác nhận hoàn thành hoặc báo vắng mặt / không bàn giao trước khi ca bắt đầu hoặc trước hạn chót dự án."],
  [3006, "Cannot confirm job completion before the scheduled work shift has ended.", "Không thể xác nhận hoàn thành ca trước khi thời gian ca làm việc kết thúc."],
  [3007, "A reason or explanation is required when reporting a candidate no-show.", "Vui lòng nhập lý do khi báo ứng viên vắng mặt / không bàn giao."],
  [3008, "The no-show reason cannot exceed 500 characters.", "Lý do báo vắng mặt / không bàn giao không được vượt quá 500 ký tự."],
  [3009, "The rejection reason cannot exceed 500 characters.", "Lý do từ chối không được vượt quá 500 ký tự."],
  [3010, "A rating and review can only be submitted after the application reaches COMPLETED status.", "Chỉ có thể gửi đánh giá và nhận xét sau khi công việc đã hoàn thành."],
  [3011, "A review has already been submitted for this application.", "Hồ sơ ứng tuyển này đã được đánh giá rồi."],
  [3012, "The review comment cannot exceed 1000 characters.", "Nội dung nhận xét đánh giá không được vượt quá 1000 ký tự."],
  [3035, "Cannot confirm this offer because the job posting is no longer open.", "Không thể xác nhận lời mời vì tin tuyển dụng đã đóng hoặc hết hạn."],
  [3036, "The 72-hour window after shift completion has expired. You can no longer manually confirm completion or report no-show.", "Đã quá thời hạn 72 giờ sau khi kết thúc ca / hạn dự án, không thể xác nhận hoàn thành hoặc báo vắng mặt / không bàn giao thủ công."],
  [3037, "The no-show reason must be at least 5 characters long.", "Lý do báo vắng mặt / không bàn giao cần tối thiểu 5 ký tự."],
  [3038, "The shift pair was not found.", "Không tìm thấy cặp ca."],
  [3039, "These two shifts cannot be paired.", "Hai ca này không ghép được với nhau."],
  [3040, "This shift is already paired with another shift.", "Ca này đã được ghép với một ca khác."],

  // --- 04: Job Postings, Shifts & Screening Criteria Management (4001 - 4015) ---
  [4001, "The job posting was not found.", "Không tìm thấy tin tuyển dụng yêu cầu."],
  [4002, "You do not have permission to modify this job posting.", "Bạn không có quyền chỉnh sửa tin tuyển dụng này."],
  [4003, "The specified work shift does not belong to this job posting.", "Ca làm việc không thuộc tin tuyển dụng này."],
  [4004, "The selected category does not exist.", "Ngành nghề đã chọn không tồn tại."],
  [4005, "One or more selected skills do not exist.", "Một hoặc nhiều kỹ năng đã chọn không tồn tại."],
  [4006, "Closed or expired job postings cannot be edited.", "Không thể chỉnh sửa tin tuyển dụng đã đóng hoặc hết hạn."],
  [4007, "Cannot delete a work shift that already has candidate applications.", "Không thể xóa ca làm việc đã có ứng viên nộp hồ sơ."],
  [4008, "Cannot change the work date, start time, or end time of a shift that already has candidate applications.", "Không thể thay đổi ngày làm hoặc khung giờ của ca đã có ứng viên nộp hồ sơ."],
  [4009, "Shift vacancies cannot be reduced below the number of confirmed or active offered candidates.", "Không thể giảm chỉ tiêu tuyển dụng xuống dưới số lượng ứng viên đã chốt hoặc đang giữ chỗ."],
  [4010, "Custom AI screening criteria cannot be altered or removed once applications have been submitted.", "Không thể chỉnh sửa hoặc xóa tiêu chí sàng lọc AI khi tin đã có ứng viên nộp hồ sơ."],
  [4024, "You have reached the maximum limit of 10 draft job postings. Please publish or delete existing drafts before creating a new one.", "Bạn đã đạt giới hạn tối đa 10 bản nháp. Vui lòng xuất bản hoặc xóa bớt bản nháp cũ trước khi tạo thêm."],
  [4025, "Only draft job postings can be deleted.", "Chỉ có thể xóa tin tuyển dụng ở trạng thái Bản nháp."],
  [4026, "Vui lòng cập nhật số điện thoại hoặc email liên lạc trong hồ sơ nhà tuyển dụng trước khi đăng tin.", "Vui lòng cập nhật số điện thoại hoặc email liên lạc trong hồ sơ nhà tuyển dụng trước khi đăng tin."],
  [4027, "Vui lòng hoàn thiện đầy đủ hồ sơ nhà tuyển dụng (địa chỉ làm việc, phương thức liên lạc và phần giới thiệu & nhu cầu công việc) trước khi đăng tin.", "Vui lòng hoàn thiện đầy đủ hồ sơ nhà tuyển dụng (địa chỉ làm việc, phương thức liên lạc và phần giới thiệu & nhu cầu công việc) trước khi đăng tin."],
  [4011, "Cannot unhide a job posting that was rejected by AI or Manager moderation.", "Không thể mở hiển thị tin tuyển dụng đã bị Quản trị viên hoặc AI từ chối phê duyệt."],
  [4012, "Work shift start time must be before end time, with minimum duration of 1 hour.", "Giờ bắt đầu ca làm phải trước giờ kết thúc và kéo dài ít nhất 1 giờ."],
  [4013, "Work shift date must be in the future.", "Ngày làm việc của ca phải ở trong tương lai."],
  [4014, "At least one valid work shift is required to publish a job posting.", "Cần có ít nhất một ca làm việc hợp lệ để xuất bản tin tuyển dụng."],
  [4015, "An active or draft job posting with this title already exists in your account.", "Tiêu đề tin tuyển dụng này đã tồn tại trong tài khoản của bạn."],
  [4016, "Only open job postings can be closed.", "Chỉ tin tuyển dụng đang ở trạng thái 'Đang tuyển' mới có thể đóng."],
  [4017, "Cannot close a job posting that is currently under moderation review or requires changes.", "Không thể đóng tin tuyển dụng đang trong quá trình kiểm duyệt hoặc đang yêu cầu chỉnh sửa."],
  [4018, "Cannot close this job posting while there are active offers awaiting candidate response.", "Không thể đóng tin tuyển dụng khi vẫn còn lời mời nhận việc đang chờ ứng viên phản hồi."],
  [4019, "Cannot shorten the job expiration or project deadline earlier than an active offer's response deadline.", "Không thể rút ngắn hạn tin tuyển dụng hoặc hạn nộp dự án sớm hơn thời hạn phản hồi của lời mời đang chờ."],
  [4020, "Cannot edit this job posting because candidates have already applied. You can close the job or create a new posting instead.", "Không thể chỉnh sửa tin tuyển dụng vì đã có ứng viên nộp hồ sơ. Bạn có thể đóng tin hoặc tạo tin mới."],
  [4021, "The delivery deadline cannot be earlier than an active offer response deadline.", "Không thể rút ngắn hạn bàn giao vì có lời mời nhận việc đang chờ phản hồi đến sau thời điểm này."],
  [4022, "The recruitment deadline cannot be earlier than an active offer response deadline.", "Không thể rút ngắn hạn nhận hồ sơ vì có lời mời nhận việc đang chờ phản hồi đến sau thời điểm này."],
  [4023, "Cannot modify core job terms (category, salary, location, deadlines, vacancies, or shifts) after candidates have applied. Only title, description, and requirements can be updated.", "Tin tuyển dụng đã có ứng viên nộp hồ sơ, bạn chỉ có thể chỉnh sửa Tiêu đề, Mô tả và Yêu cầu công việc."],

  // --- 07: AI Moderation & Reviews (7001 - 7203) ---
  [7001, "The content was flagged by automated moderation for policy review.", "Nội dung tin tuyển dụng có dấu hiệu vi phạm chính sách cộng đồng, vui lòng kiểm tra lại."],
  [7002, "The content violates community guidelines and cannot be published.", "Nội dung vi phạm quy chuẩn cộng đồng và không thể xuất bản."],
  [7003, "A report reason is required and must not be blank.", "Vui lòng nhập lý do báo cáo vi phạm."],
  [7004, "The report reason must not exceed 1000 characters.", "Lý do báo cáo không được vượt quá 1000 ký tự."],
  [7005, "The reported target was not found.", "Không tìm thấy đối tượng cần báo cáo."],
  [7013, "Bạn không thể báo cáo nội dung hoặc tài khoản của chính mình.", "Bạn không thể báo cáo nội dung hoặc tài khoản của chính mình."],
  [7201, "Only managers can view all ratings and reviews.", "Bạn không có quyền xem tất cả đánh giá."],
  [7203, "Rating must be between 1 and 5.", "Điểm đánh giá phải từ 1 đến 5 sao."],
  [3014, "One or more specified screening criteria do not belong to this job posting.", "Một số tiêu chí sàng lọc không thuộc tin tuyển dụng này."],
  [3016, "Duplicate criterion names are not allowed within the same job posting.", "Tên các tiêu chí sàng lọc AI không được trùng nhau."],
  [3019, "The CV snapshot for this application was not found.", "Không tìm thấy bản lưu CV của hồ sơ ứng tuyển này."],
  [3025, "The application was modified concurrently. Please reload and try again.", "Hồ sơ ứng tuyển vừa được cập nhật. Vui lòng tải lại và thử lại."],
  [3032, "No-show reporting is not supported for project jobs.", "Không áp dụng báo vắng mặt theo ca cho tin dạng Dự án."],
  [5010, "Payment order was not found.", "Không tìm thấy đơn thanh toán."],
  [5011, "Payment order has already been completed.", "Đơn thanh toán này đã được xử lý trước đó."],
  [5013, "Insufficient posting quota.", "Bạn không đủ hạn mức đăng tin. Vui lòng mua thêm gói dịch vụ."],
  [5014, "Recruiter account was not found.", "Không tìm thấy hồ sơ nhà tuyển dụng."],
  [5015, "You do not have permission to access this payment order.", "Bạn không có quyền truy cập đơn thanh toán này."],
  [8002, "Could not resolve coordinates for the provided address.", "Không thể xác định tọa độ từ địa chỉ đã nhập. Vui lòng nhập địa chỉ chi tiết hơn."],
  [9102, "You already have a verification request pending manager review.", "Bạn đã có một yêu cầu xác minh đang chờ Quản lý thẩm định."],
  [9104, "Your recruiter profile is already verified.", "Hồ sơ doanh nghiệp của bạn đã được xác minh trước đó."],
] as const

const mediaErrors = [
  [2032, "The current CV must be migrated to supported protected storage before it can be accessed.", "CV này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật mới nên không thể xem trực tiếp."],
  [2038, "Idempotency-Key must contain 1 to 128 printable characters without control characters.", "Mã định danh thao tác Portfolio không hợp lệ. Vui lòng thử lại."],
  [2039, "Idempotency-Key was already used with a different portfolio payload.", "Thao tác này đã dùng mã cho một nội dung khác. Hệ thống đã tạo thao tác mới, vui lòng gửi lại."],
  [8201, "Media storage is not configured.", "Dịch vụ lưu trữ chưa được cấu hình. Vui lòng liên hệ quản trị viên."],
  [8202, "The media file could not be uploaded. Please try again later.", "Không thể tải tệp lên lúc này. Vui lòng thử lại sau."],
  [8203, "The media file could not be removed from storage.", "Chưa thể xóa tệp khỏi dịch vụ lưu trữ. Vui lòng thử lại sau."],
] as const
const experienceErrors = [
  [2040, "Work experience was not found.", "Kinh nghiệm không còn tồn tại hoặc đã bị xóa."],
  [2041, "Work experience ID must be greater than zero.", "Mã kinh nghiệm không hợp lệ."],
  [2042, "Role must contain between 1 and 150 characters.", "Vị trí phải có từ 1 đến 150 ký tự."],
  [2043, "Organization must contain between 1 and 200 characters.", "Đơn vị phải có từ 1 đến 200 ký tự."],
  [2044, "Employment type must be FullTime, PartTime, Internship, Volunteer, or Other.", "Vui lòng chọn loại công việc hợp lệ."],
  [2045, "Start date is required. Current work must have no end date; other work requires an end date on or after its start date.", "Vui lòng kiểm tra ngày bắt đầu, ngày kết thúc và trạng thái đang làm việc."],
  [2046, "Recurring shift cannot exceed 500 characters and description cannot exceed 2000 characters.", "Ca làm tối đa 500 ký tự; mô tả tối đa 2.000 ký tự."],
  [2047, "The current work experience version is required. Reload the record and try again.", "Vui lòng tải lại kinh nghiệm để lấy phiên bản mới nhất."],
  [2048, "PageNumber must be positive, PageSize must be between 1 and 100, and the page offset must not exceed Int32.MaxValue.", "Tham số phân trang kinh nghiệm không hợp lệ."],
  [2050, "Work experience evidence was not found.", "Ảnh bằng chứng không còn tồn tại hoặc đã bị xóa."],
  [2051, "A work experience can have at most three evidence images.", "Mỗi kinh nghiệm có tối đa 3 ảnh bằng chứng."],
  [2052, "A non-empty readable evidence image is required.", "Vui lòng chọn một ảnh bằng chứng có nội dung."],
  [2053, "An evidence image must not exceed 10 MB.", "Ảnh bằng chứng không được vượt quá 10 MB."],
  [2054, "Evidence must be JPEG, PNG, or WEBP with matching extension, content type, and file content.", "Bằng chứng phải là ảnh JPEG, PNG hoặc WEBP đúng định dạng."],
  [2055, "Evidence file name must contain 1 to 255 characters without control characters.", "Tên ảnh phải từ 1 đến 255 ký tự và không chứa ký tự điều khiển."],
  [2056, "The evidence storage reference is invalid.", "Ảnh minh chứng này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật nên không thể xem trực tiếp."],
] as const
const allErrors = [...accountErrors, ...recruiterErrors, ...mediaErrors, ...experienceErrors]

const byCode = new Map<number, string>(allErrors.map(([code, , message]) => [code, message]))
const byText = new Map<string, string>([
  ["you do not have permission to modify this post.", "Bạn chỉ có thể sửa hoặc xóa bài viết do chính mình đăng."],
  ...allErrors.map(([, english, vietnamese]) => [english.toLowerCase(), vietnamese] as [string, string]),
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
  ["cannot unhide a job posting that was rejected by ai or manager moderation.", "Không thể mở hiển thị tin tuyển dụng đã bị Quản trị viên hoặc AI từ chối phê duyệt."],
  ["closed or expired job postings cannot edit custom screening criteria.", "Tin tuyển dụng đã đóng hoặc đã hết hạn nên không thể chỉnh sửa tiêu chí sàng lọc AI."],
  ["custom ai screening criteria are locked because candidate applications have already been submitted.", "Bộ tiêu chí AI đã được khóa cố định vì tin tuyển dụng đã có ứng viên nộp hồ sơ."],
  ["closed or expired job postings cannot be edited.", "Tin tuyển dụng đã đóng hoặc đã hết hạn nên không thể chỉnh sửa."],
  ["a valid categoryid greater than 0 is required.", "Vui lòng chọn ngành nghề hợp lệ."],
  ["job title is required.", "Vui lòng nhập tiêu đề công việc."],
  ["job title cannot exceed 150 characters.", "Tiêu đề công việc không được vượt quá 150 ký tự."],
  ["job description is required.", "Vui lòng nhập mô tả công việc."],
  ["workplace address is required.", "Vui lòng nhập địa điểm làm việc."],
  ["workplace address cannot exceed 255 characters.", "Địa điểm làm việc không được vượt quá 255 ký tự."],
  ["both latitude and longitude must be provided together, or both omitted.", "Vui lòng nhập đủ cả Vĩ độ và Kinh độ, hoặc để trống cả hai."],
  ["latitude must be between -90 and 90.", "Vĩ độ phải nằm trong khoảng từ -90 đến 90."],
  ["longitude must be between -180 and 180.", "Kinh độ phải nằm trong khoảng từ -180 đến 180."],
  ["salary must be greater than or equal to 0.", "Mức lương phải lớn hơn hoặc bằng 0."],
  ["expired date must be in the future.", "Hạn nhận hồ sơ phải ở trong tương lai."],
  ["at least one shift is required.", "Tin tuyển dụng phải có ít nhất một ca làm việc."],
  ["shift vacancies must be greater than 0.", "Số lượng tuyển mỗi ca phải lớn hơn 0."],
  ["shift start time must be before end time.", "Giờ bắt đầu ca phải trước giờ kết thúc."],
  ["shift work date must be in the future.", "Ngày làm việc của ca phải ở trong tương lai."],
  ["you do not have enough normal posting quota. please purchase a posting package or save as draft.", "Bạn không còn đủ lượt đăng tin thường. Vui lòng mua thêm gói hoặc lưu bản nháp."],
  ["you do not have enough urgent posting quota. please purchase a posting package or save as draft.", "Bạn không còn đủ lượt đăng tin tuyển gấp. Vui lòng mua thêm gói hoặc lưu bản nháp."],
  ["the requested package was not found.", "Không tìm thấy gói dịch vụ yêu cầu."],
  ["the selected package is currently inactive.", "Gói dịch vụ này hiện đã ngừng cung cấp."],
  ["recruiter profile not found.", "Không tìm thấy hồ sơ nhà tuyển dụng."],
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
  if (lengthError) return `Thông tin nhập không được vượt quá ${lengthError[1]} ký tự.`

  const invalidValueForField = /^The value '.*?' is not valid for (?:field )?(\w+)\.?$/i.exec(text)
  if (invalidValueForField) {
    return `Giá trị lọc hoặc dữ liệu cho trường '${invalidValueForField[1]}' không hợp lệ.`
  }

  const invalidGeneralValue = /^The value '.*?' is not valid\.?$/i.exec(text)
  if (invalidGeneralValue) {
    return "Giá trị lọc hoặc dữ liệu nhập không hợp lệ. Vui lòng kiểm tra lại."
  }

  const fieldRequired = /^The (?:field )?(\w+) (?:field )?is required\.?$/i.exec(text)
  if (fieldRequired) {
    return `Vui lòng nhập đầy đủ trường ${fieldRequired[1]}.`
  }

  return text
}
