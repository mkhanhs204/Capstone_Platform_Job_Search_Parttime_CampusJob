/// Bộ dịch toàn bộ mã lỗi & thông báo lỗi tiếng Anh từ Backend sang tiếng Việt
/// thân thiện với người dùng trên ứng dụng Flutter.
class ErrorLocalizer {
  ErrorLocalizer._();

  /// Tra cứu chính xác theo thông báo tiếng Anh (chữ thường) ưu tiên trước
  /// để xử lý chính xác cả những mã số bị dùng chung ở Backend (vd: 5001-5003, 6015, 7001-7002).
  static const Map<String, String> _byText = {
    // --- 1000: Authentication & Account ---
    'authentication is required to access this resource.':
        'Bạn cần đăng nhập để sử dụng chức năng này.',
    'incorrect email or password. please check again.':
        'Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại.',
    'the authentication token is invalid.':
        'Thông tin xác thực không hợp lệ. Vui lòng đăng nhập lại.',
    'your session has expired. please sign in again to continue.':
        'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại để tiếp tục.',
    'your account is not activated. please check your email to verify your account.':
        'Tài khoản chưa được kích hoạt. Vui lòng kiểm tra email để xác thực OTP.',
    'your account has been blocked or deactivated due to policy violations. please contact support for assistance.':
        'Tài khoản đang bị khóa hoặc ngừng hoạt động. Vui lòng liên hệ hỗ trợ.',
    'an account with this email address already exists.':
        'Email này đã được sử dụng cho một tài khoản khác.',
    'this username is already taken':
        'Tên đăng nhập này đã được sử dụng.',
    'this username is already taken.':
        'Tên đăng nhập này đã được sử dụng.',
    'the verification code (otp) is invalid or has expired.':
        'Mã xác thực (OTP) không hợp lệ hoặc đã hết hạn.',
    'please wait at least 60 seconds before requesting a new otp or try again later.':
        'Vui lòng chờ ít nhất 60 giây trước khi yêu cầu mã OTP mới.',
    'public registration only allows jobseeker or recruiter roles.':
        'Chỉ cho phép đăng ký tài khoản Sinh viên tìm việc hoặc Nhà tuyển dụng.',
    'public registration only permits jobseeker or recruiter.':
        'Chỉ cho phép đăng ký tài khoản Sinh viên tìm việc hoặc Nhà tuyển dụng.',
    'current password is incorrect.':
        'Mật khẩu hiện tại không chính xác.',
    'the new password must be different from your current password.':
        'Mật khẩu mới phải khác mật khẩu hiện tại.',
    'too many failed login attempts. please try again in 15 minutes.':
        'Bạn đã đăng nhập sai quá nhiều lần. Vui lòng thử lại sau 15 phút.',
    'failed to send verification email. please try again later.':
        'Không thể gửi email xác thực lúc này. Vui lòng thử lại sau.',
    'failed to send verification sms. please try again later.':
        'Không thể gửi tin nhắn SMS xác thực lúc này. Vui lòng thử lại sau.',
    'an account with this phone number already exists.':
        'Số điện thoại này đã được sử dụng cho một tài khoản khác.',
    'a valid phone number is required to send sms verification code.':
        'Vui lòng cung cấp số điện thoại hợp lệ để nhận mã xác thực SMS.',
    'this phone number has already been verified.':
        'Số điện thoại này đã được xác thực trước đó.',
    'only active administrators can perform this action.':
        'Chỉ quản trị viên đang hoạt động mới có quyền thực hiện thao tác này.',
    'user account was not found.':
        'Không tìm thấy tài khoản người dùng.',
    'role was not found.':
        'Không tìm thấy vai trò được chọn.',
    'cannot modify an administrator account.':
        'Không thể chỉnh sửa tài khoản quản trị viên.',
    'you cannot change the status of your own account.':
        'Bạn không thể thay đổi trạng thái tài khoản của chính mình.',
    'the account already has this status.':
        'Tài khoản đã ở trạng thái này.',
    'google authentication is invalid or has expired. please try again.':
        'Xác thực Google không hợp lệ hoặc đã hết hạn. Vui lòng thử lại.',
    'google authentication is temporarily unavailable. please try again later.':
        'Đăng nhập bằng Google tạm thời không khả dụng. Vui lòng thử lại sau.',
    'google sign-in has expired. please select your google account again.':
        'Phiên đăng nhập Google đã hết hạn. Vui lòng chọn lại tài khoản Google.',
    'this account is already linked to a google identity. please sign in again.':
        'Tài khoản này đã được liên kết với Google. Vui lòng đăng nhập lại.',
    'google sign-in has not been configured. please contact the administrator.':
        'Đăng nhập bằng Google chưa được cấu hình. Vui lòng liên hệ quản trị viên.',

    // --- 2000: JobSeeker Profile, Schedule, CV, Portfolio & Experience ---
    'job seeker profile was not found.':
        'Không tìm thấy hồ sơ ứng viên.',
    'one or more selected categories do not exist.':
        'Một hoặc nhiều ngành nghề đã chọn không tồn tại.',
    'one or more selected time slots do not exist or do not follow the 60-minute weekly grid.':
        'Khung giờ rảnh đã chọn không hợp lệ.',
    'an identical busy time interval already exists on this date.':
        'Khung giờ bận này đã tồn tại trong ngày đã chọn.',
    'the specified busy date entry was not found.':
        'Không tìm thấy lịch bận yêu cầu.',
    'self-introduction cannot exceed 1000 characters.':
        'Giới thiệu bản thân không được vượt quá 1.000 ký tự.',
    'portfolio media item was not found.':
        'Không tìm thấy mục portfolio yêu cầu.',
    'media id must be greater than zero.':
        'Mã tệp không hợp lệ.',
    'caption cannot exceed 500 characters.':
        'Chú thích không được vượt quá 500 ký tự.',
    'url is required.':
        'Vui lòng nhập đường dẫn URL.',
    'url cannot exceed 500 characters.':
        'Đường dẫn URL không được vượt quá 500 ký tự.',
    'url must be an absolute http or https url.':
        'Đường dẫn phải bắt đầu bằng http:// hoặc https://.',
    'a non-empty readable file is required.':
        'Vui lòng chọn tệp hợp lệ.',
    'file name is required.':
        'Thiếu tên tệp tải lên.',
    'uploaded media must be an image or video.':
        'Tệp tải lên phải là hình ảnh hoặc video.',
    'content type must match the selected image or video media type.':
        'Định dạng tệp không khớp với loại hình ảnh/video đã chọn.',
    'current cv was not found.':
        'Chưa có tệp CV hiện tại.',
    'a non-empty readable cv file is required.':
        'Vui lòng chọn tệp CV hợp lệ.',
    'the cv file must not exceed 5 mb (5242880 bytes).':
        'Tệp CV không được vượt quá 5 MB.',
    'the cv file name must contain 1 to 255 characters without control characters.':
        'Tên tệp CV không hợp lệ (tối đa 255 ký tự).',
    'the cv must be a pdf with matching file extension, content type, and file content.':
        'CV phải là tệp định dạng PDF hợp lệ.',
    'the current cv must be migrated to supported protected storage before it can be accessed.':
        'CV này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật mới nên không thể xem trực tiếp.',
    'uploaded portfolio file exceeds the maximum allowed size (10 mb for images, 50 mb for videos).':
        'Tệp vượt quá dung lượng cho phép (tối đa 10 MB với ảnh, 50 MB với video).',
    'work experience was not found.':
        'Kinh nghiệm làm việc không còn tồn tại hoặc đã bị xóa.',
    'work experience id must be greater than zero.':
        'Mã kinh nghiệm làm việc không hợp lệ.',
    'role must contain between 1 and 150 characters.':
        'Vị trí công việc phải từ 1 đến 150 ký tự.',
    'organization must contain between 1 and 200 characters.':
        'Tên đơn vị/công ty phải từ 1 đến 200 ký tự.',
    'employment type must be fulltime, parttime, internship, volunteer, or other.':
        'Vui lòng chọn loại hình công việc hợp lệ.',
    'start date is required. current work must have no end date; other work requires an end date on or after its start date.':
        'Vui lòng kiểm tra lại ngày bắt đầu, ngày kết thúc và trạng thái đang làm việc.',
    'recurring shift cannot exceed 500 characters and description cannot exceed 2000 characters.':
        'Ca làm tối đa 500 ký tự; mô tả tối đa 2.000 ký tự.',
    'the current work experience version is required. reload the record and try again.':
        'Dữ liệu kinh nghiệm đã thay đổi. Vui lòng tải lại và thử lại.',
    'work experience evidence was not found.':
        'Ảnh minh chứng không còn tồn tại hoặc đã bị xóa.',
    'a work experience can have at most three evidence images.':
        'Mỗi kinh nghiệm chỉ được tải tối đa 3 ảnh minh chứng.',
    'a non-empty readable evidence image is required.':
        'Vui lòng chọn ảnh minh chứng hợp lệ.',
    'an evidence image must not exceed 10 mb.':
        'Ảnh minh chứng không được vượt quá 10 MB.',
    'evidence must be jpeg, png, or webp with matching extension, content type, and file content.':
        'Ảnh minh chứng phải là định dạng JPEG, PNG hoặc WebP hợp lệ.',
    'evidence file name must contain 1 to 255 characters without control characters.':
        'Tên ảnh minh chứng không hợp lệ.',
    'the evidence storage reference is invalid.':
        'Ảnh minh chứng này thuộc dữ liệu cũ chưa được chuyển sang kho lưu trữ bảo mật nên không thể xem trực tiếp.',

    // --- 3000: Applications, Offers, Shifts & Reviews ---
    'the application was not found for this job posting.':
        'Không tìm thấy đơn ứng tuyển này cho tin tuyển dụng.',
    'the application cannot be transitioned from its current status.':
        'Không thể chuyển đổi trạng thái cho đơn ứng tuyển ở thời điểm hiện tại.',
    'cannot send a job offer because the work shift has already started or passed.':
        'Không thể gửi lời mời nhận việc vì ca làm đã bắt đầu hoặc đã qua.',
    'cannot send a job offer because all vacancies for this shift are currently confirmed or reserved by active offers.':
        'Không thể gửi lời mời vì ca làm này đã đủ người hoặc đã có lời mời đang giữ chỗ.',
    'cannot confirm completion or report no-show before the scheduled work shift has started.':
        'Không thể xác nhận hoàn thành hoặc báo vắng mặt trước khi ca làm bắt đầu.',
    'cannot confirm job completion before the scheduled work shift has ended.':
        'Không thể xác nhận hoàn thành trước khi ca làm việc kết thúc.',
    'a reason or explanation is required when reporting a candidate no-show.':
        'Vui lòng nhập lý do khi báo ứng viên vắng mặt (No-Show).',
    'rejection reason cannot exceed 500 characters.':
        'Lý do từ chối không được vượt quá 500 ký tự.',
    'the rejection reason cannot exceed 500 characters.':
        'Lý do từ chối không được vượt quá 500 ký tự.',
    'no-show reason cannot exceed 500 characters.':
        'Lý do vắng mặt không được vượt quá 500 ký tự.',
    'the no-show reason cannot exceed 500 characters.':
        'Lý do vắng mặt không được vượt quá 500 ký tự.',
    'a rating and review can only be submitted after the application reaches completed status.':
        'Chỉ có thể gửi đánh giá sau khi công việc đã hoàn thành.',
    'a review has already been submitted for this application.':
        'Bạn đã gửi đánh giá cho đơn ứng tuyển này rồi.',
    'the review comment cannot exceed 1000 characters.':
        'Nội dung nhận xét không được vượt quá 1.000 ký tự.',
    'duplicate criterion names are not allowed within the same job posting.':
        'Tên các tiêu chí sàng lọc không được trùng lặp.',
    'no cv snapshot was submitted with this application.':
        'Đơn ứng tuyển này không có tệp CV đính kèm.',
    'you have already applied to this shift.':
        'Bạn đã ứng tuyển vào ca làm việc này rồi.',
    'the application target identifiers are invalid or do not belong to the selected job.':
        'Thông tin ca làm việc hoặc tin tuyển dụng không khớp.',
    'application submission for this job type is not enabled yet.':
        'Loại hình công việc này hiện chưa hỗ trợ ứng tuyển.',
    'the selected shift has already started or has an invalid time range.':
        'Ca làm đã chọn đã bắt đầu hoặc có khung giờ không hợp lệ.',
    'the selected shift overlaps another confirmed shift.':
        'Ca làm này bị trùng lịch với một ca làm khác bạn đã xác nhận.',
    'cover note cannot exceed 1000 characters.':
        'Lời nhắn ứng tuyển không được vượt quá 1.000 ký tự.',
    'the application has changed. reload it before trying again.':
        'Trạng thái đơn ứng tuyển vừa thay đổi. Vui lòng tải lại rồi thử lại.',
    'the offer response deadline has been reached.':
        'Lời mời nhận việc đã hết hạn phản hồi.',
    'the confirmation impact has changed. review the latest impact before confirming.':
        'Ảnh hưởng lịch làm việc vừa thay đổi. Vui lòng kiểm tra lại trước khi xác nhận.',
    'no-show reporting is not supported for deadline-based projects.':
        'Công việc theo dự án/deadline không hỗ trợ báo vắng mặt theo ca.',
    'cannot confirm this offer because the job posting is no longer open.':
        'Không thể xác nhận lời mời vì tin tuyển dụng đã đóng hoặc hết hạn.',

    // --- 4000: Job Postings & Shifts ---
    'the job posting was not found.':
        'Không tìm thấy tin tuyển dụng yêu cầu.',
    'you do not have permission to modify this job posting.':
        'Bạn không có quyền chỉnh sửa tin tuyển dụng này.',
    'you do not have permission to modify this job.':
        'Bạn không có quyền chỉnh sửa tin tuyển dụng này.',
    'the specified work shift does not belong to this job posting.':
        'Ca làm việc không thuộc tin tuyển dụng này.',
    'the selected category does not exist.':
        'Ngành nghề đã chọn không tồn tại.',
    'one or more selected skills do not exist.':
        'Một hoặc nhiều kỹ năng đã chọn không tồn tại.',
    'closed or expired job postings cannot be edited.':
        'Không thể chỉnh sửa tin tuyển dụng đã đóng hoặc đã hết hạn.',
    'cannot delete a work shift that already has candidate applications.':
        'Không thể xóa ca làm việc đã có ứng viên nộp hồ sơ.',
    'cannot change the work date, start time, or end time of a shift that already has candidate applications.':
        'Không thể thay đổi ngày/giờ của ca làm việc đã có ứng viên nộp hồ sơ.',
    'shift vacancies cannot be reduced below the number of confirmed or active offered candidates.':
        'Không thể giảm số lượng tuyển xuống thấp hơn số ứng viên đã chốt hoặc đang nhận lời mời.',
    'custom ai screening criteria cannot be altered or removed once applications have been submitted.':
        'Không thể sửa hoặc xóa tiêu chí sàng lọc AI sau khi đã có ứng viên ứng tuyển.',
    'custom ai screening criteria are locked because candidate applications have already been submitted.':
        'Bộ tiêu chí AI đã khóa vì tin tuyển dụng đã có ứng viên nộp hồ sơ.',
    'closed or expired job postings cannot edit custom screening criteria.':
        'Tin đã đóng hoặc hết hạn nên không thể sửa tiêu chí sàng lọc AI.',
    'cannot unhide a job posting that was rejected by ai or manager moderation.':
        'Không thể hiện lại tin tuyển dụng đã bị AI hoặc Quản lý từ chối.',
    'work shift start time must be before end time, with minimum duration of 1 hour.':
        'Giờ bắt đầu ca phải trước giờ kết thúc và kéo dài ít nhất 1 giờ.',
    'work shift date must be in the future.':
        'Ngày làm việc của ca phải ở trong tương lai.',
    'at least one valid work shift is required to publish a job posting.':
        'Cần ít nhất một ca làm việc hợp lệ để đăng tin tuyển dụng.',
    'an active or draft job posting with this title already exists in your account.':
        'Bạn đã có tin tuyển dụng trùng tiêu đề này đang mở hoặc ở bản nháp.',
    'the specified saved job was not found in your saved list.':
        'Tin tuyển dụng này không có trong danh sách đã lưu.',
    'only open job postings can be closed.':
        'Chỉ tin tuyển dụng đang mở mới có thể đóng.',
    'cannot close a job posting that is currently under moderation review or requires changes.':
        'Không thể đóng tin đang chờ kiểm duyệt hoặc đang yêu cầu chỉnh sửa.',
    'cannot close this job posting while there are active offers awaiting candidate response.':
        'Không thể đóng tin khi vẫn còn lời mời nhận việc đang chờ ứng viên phản hồi.',
    'cannot shorten the job expiration or project deadline earlier than an active offer\'s response deadline.':
        'Không thể rút ngắn hạn nhận hồ sơ hoặc hạn dự án sớm hơn hạn phản hồi lời mời đang chờ.',
    'cannot edit this job posting because candidates have already applied. you can close the job or create a new posting instead.':
        'Không thể chỉnh sửa tin vì đã có ứng viên ứng tuyển. Bạn có thể đóng tin hoặc tạo tin mới.',
    'the delivery deadline cannot be earlier than an active offer response deadline.':
        'Hạn bàn giao dự án không thể sớm hơn hạn phản hồi lời mời đang chờ.',
    'the recruitment deadline cannot be earlier than an active offer response deadline.':
        'Hạn nhận hồ sơ không thể sớm hơn hạn phản hồi lời mời đang chờ.',
    'the job type cannot be changed when editing a job posting.':
        'Không thể thay đổi hình thức công việc khi chỉnh sửa tin đã đăng.',

    // --- 5000: Packages, Quota & Payments ---
    'only active managers or administrators can perform this action.':
        'Chỉ Quản lý hoặc Quản trị viên mới có quyền thực hiện thao tác này.',
    'recruiter profile not found.':
        'Không tìm thấy hồ sơ nhà tuyển dụng.',
    'recruiter profile was not found.':
        'Không tìm thấy hồ sơ nhà tuyển dụng.',
    'service package was not found.':
        'Không tìm thấy gói dịch vụ yêu cầu.',
    'service package is inactive and cannot be purchased.':
        'Gói dịch vụ này hiện đã ngừng bán.',
    'a service package with this name already exists.':
        'Tên gói dịch vụ này đã tồn tại.',
    'package purchase transaction was not found.':
        'Không tìm thấy giao dịch mua gói.',
    'payment order was not found.':
        'Không tìm thấy đơn thanh toán.',
    'payment order is already completed.':
        'Đơn thanh toán này đã được hoàn tất trước đó.',
    'invalid payment webhook signature.':
        'Chữ ký xác thực thanh toán không hợp lệ.',
    'insufficient posting quota. please purchase a posting package.':
        'Hạn mức đăng tin không đủ. Vui lòng mua thêm gói đăng tin.',
    'you do not have enough normal posting quota. please purchase a posting package or save as draft.':
        'Bạn đã hết hạn mức đăng tin thường. Vui lòng mua thêm gói tin hoặc lưu bản nháp.',
    'you do not have enough urgent posting quota. please purchase a posting package or save as draft.':
        'Bạn đã hết hạn mức đăng tin tuyển gấp. Vui lòng mua thêm gói tin hoặc lưu bản nháp.',
    'you do not have permission to access or modify this payment transaction.':
        'Bạn không có quyền xem hoặc thao tác trên giao dịch thanh toán này.',
    'fromdate must be less than or equal to todate.':
        'Ngày bắt đầu phải nhỏ hơn hoặc bằng ngày kết thúc.',

    // --- 6000: Community ---
    'the post was not found.':
        'Bài viết không còn tồn tại hoặc đã bị xóa.',
    'you do not have permission to modify this post.':
        'Bạn chỉ có thể sửa hoặc xóa bài viết do chính mình đăng.',
    'post is hidden.':
        'Bài viết hiện đang bị ẩn, không thể thao tác.',
    'the title must not exceed 50 characters.':
        'Tiêu đề bài viết không được vượt quá 50 ký tự.',
    'post content is required and must not be blank.':
        'Vui lòng nhập nội dung bài viết.',
    'post content must not exceed 1000 characters.':
        'Nội dung bài viết không được vượt quá 1.000 ký tự.',
    'post type is required.':
        'Vui lòng chọn loại bài viết.',
    'post type must be experience, tip, or warning.':
        'Loại bài viết không hợp lệ.',
    'comment content is required and must not be blank.':
        'Vui lòng nhập nội dung bình luận.',
    'comment content must not exceed 200 characters.':
        'Nội dung bình luận không được vượt quá 200 ký tự.',
    'the comment was not found.':
        'Bình luận không còn tồn tại hoặc đã bị xóa.',
    'you do not have permission to modify this comment.':
        'Bạn chỉ có thể chỉnh sửa hoặc xóa bình luận của chính mình.',

    // --- 7000 & 8000: Moderation, Reports, Location & Storage ---
    'the content was flagged by automated moderation for policy review.':
        'Nội dung có dấu hiệu vi phạm chính sách và đã được chuyển Quản lý xét duyệt.',
    'the content violates community guidelines and cannot be published.':
        'Nội dung vi phạm quy định cộng đồng và không thể xuất bản.',
    'the content may violate community guidelines. please review and revise it.':
        'Nội dung có dấu hiệu vi phạm quy tắc cộng đồng. Vui lòng kiểm tra và chỉnh sửa lại.',
    'content moderation is currently unavailable. please try again later.':
        'Hệ thống kiểm duyệt tự động tạm thời bận. Vui lòng thử lại sau ít phút.',
    'a report reason is required and must not be blank.':
        'Vui lòng nhập lý do báo cáo.',
    'the report reason must not exceed 1000 characters.':
        'Lý do báo cáo không được vượt quá 1.000 ký tự.',
    'the reported target was not found.':
        'Không tìm thấy nội dung cần báo cáo.',
    'the report was not found.':
        'Không tìm thấy báo cáo yêu cầu.',
    'you do not have permission to access or manage this report.':
        'Bạn không có quyền xem hoặc xử lý báo cáo này.',
    'rating must be between 1 and 5.':
        'Số sao đánh giá phải từ 1 đến 5 sao.',
    'address is required and cannot be blank.':
        'Vui lòng nhập địa chỉ làm việc.',
    'could not resolve coordinates for the provided address.':
        'Không xác định được tọa độ từ địa chỉ này. Vui lòng nhập địa chỉ rõ hơn (có tên đường, quận/huyện, thành phố).',
    'media storage is not configured.':
        'Dịch vụ lưu trữ ảnh/tệp chưa được cấu hình. Vui lòng liên hệ quản trị viên.',
    'the media file could not be uploaded. please try again later.':
        'Không thể tải tệp lên lúc này. Vui lòng thử lại sau.',
    'the media file could not be removed from storage.':
        'Chưa thể xóa tệp khỏi hệ thống lưu trữ. Vui lòng thử lại sau.',

    // --- Common Validation Messages ---
    'this field is required.':
        'Vui lòng nhập đầy đủ thông tin bắt buộc.',
    'invalid email format. please enter a valid email address.':
        'Email chưa đúng định dạng. Vui lòng kiểm tra lại.',
    'invalid phone number format. please enter 9-15 digits.':
        'Số điện thoại chưa hợp lệ. Vui lòng nhập từ 9 đến 15 chữ số.',
    'password must be at least 8 characters long and include a number and a special character.':
        'Mật khẩu phải có ít nhất 8 ký tự, bao gồm chữ số và ký tự đặc biệt.',
    'passwords do not match.':
        'Mật khẩu xác nhận không khớp.',
    'you must agree to the terms and conditions.':
        'Bạn cần đồng ý với điều khoản sử dụng để tiếp tục.',
    'company name is required for recruiter registration.':
        'Vui lòng nhập tên doanh nghiệp/cửa hàng khi đăng ký Nhà tuyển dụng.',
    'full name is required and must not exceed 100 characters.':
        'Vui lòng nhập họ tên (tối đa 100 ký tự).',
    'validation failed':
        'Thông tin nhập chưa hợp lệ. Vui lòng kiểm tra lại.',
    'one or more validation errors occurred.':
        'Thông tin nhập chưa hợp lệ. Vui lòng kiểm tra lại.',
    'application error':
        'Không thể thực hiện yêu cầu. Vui lòng thử lại.',
    'unauthorized':
        'Bạn cần đăng nhập lại để tiếp tục.',
    'forbidden':
        'Bạn không có quyền thực hiện thao tác này.',
    'not found':
        'Không tìm thấy dữ liệu yêu cầu.',
    'server error':
        'Máy chủ gặp sự cố tạm thời. Vui lòng thử lại sau.',
    'an unexpected error occurred.':
        'Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.',
    'a valid categoryid greater than 0 is required.':
        'Vui lòng chọn ngành nghề hợp lệ.',
    'a valid jobid greater than 0 is required.':
        'Mã tin tuyển dụng không hợp lệ.',
    'a valid jobid is required.':
        'Mã tin tuyển dụng không hợp lệ.',
    'job title is required.':
        'Vui lòng nhập tiêu đề công việc.',
    'job title cannot exceed 150 characters.':
        'Tiêu đề công việc không được vượt quá 150 ký tự.',
    'job description is required.':
        'Vui lòng nhập mô tả công việc.',
    'workplace address is required.':
        'Vui lòng nhập địa điểm làm việc.',
    'workplace address cannot exceed 255 characters.':
        'Địa điểm làm việc không được vượt quá 255 ký tự.',
    'salary is required.':
        'Vui lòng nhập mức lương.',
    'salary must be a whole integer amount without decimals.':
        'Mức lương phải là số nguyên (VNĐ), không có phần thập phân.',
    'salary must be greater than or equal to 0.':
        'Mức lương phải lớn hơn hoặc bằng 0.',
    'both latitude and longitude must be provided together, or both omitted.':
        'Vui lòng cung cấp đủ cả Vĩ độ và Kinh độ, hoặc để trống cả hai.',
    'latitude must be between -90 and 90.':
        'Vĩ độ không hợp lệ (phải từ -90 đến 90).',
    'longitude must be between -180 and 180.':
        'Kinh độ không hợp lệ (phải từ -180 đến 180).',
    'specific shift jobs do not support monthly salary.':
        'Công việc theo ca cụ thể không hỗ trợ hình thức lương theo tháng.',
    'specific shift jobs do not support project salary.':
        'Công việc theo ca cụ thể không hỗ trợ hình thức lương theo dự án.',
    'recurring part-time jobs do not support project salary.':
        'Công việc part-time định kỳ không hỗ trợ hình thức lương theo dự án.',
    'project deadline jobs only support project salary (vnđ/project).':
        'Công việc theo dự án/deadline chỉ hỗ trợ mức lương theo dự án.',
    'at least one shift is required.':
        'Tin tuyển dụng phải có ít nhất một ca làm việc.',
    'at least one work shift (job_time_slot) is required.':
        'Tin tuyển dụng phải có ít nhất một ca làm việc.',
    'at least one recurring shift group is required for recurring part-time jobs.':
        'Công việc lặp hàng tuần cần có ít nhất một lịch ca làm việc.',
    'application deadline (expiredatutc) is required.':
        'Vui lòng chọn hạn nhận hồ sơ.',
    'job expiration time must be in the future.':
        'Hạn nhận hồ sơ phải ở thời điểm trong tương lai.',
    'expired date must be in the future.':
        'Hạn nhận hồ sơ phải ở thời điểm trong tương lai.',
    'project deadline must be in the future.':
        'Hạn bàn giao dự án phải ở trong tương lai.',
    'shift vacancies must be greater than 0.':
        'Số lượng tuyển mỗi ca phải lớn hơn 0.',
    'shift start time must be before end time.':
        'Giờ bắt đầu ca phải trước giờ kết thúc.',
    'shift work date must be in the future.':
        'Ngày làm việc của ca phải ở trong tương lai.',
  };

  /// Tra cứu dự phòng theo mã lỗi Backend không bị trùng nghĩa.
  static const Map<int, String> _byUniqueCode = {
    1001: 'Bạn cần đăng nhập để sử dụng chức năng này.',
    1002: 'Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại.',
    1003: 'Thông tin xác thực không hợp lệ. Vui lòng đăng nhập lại.',
    1004: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại để tiếp tục.',
    1005: 'Tài khoản chưa được kích hoạt. Vui lòng kiểm tra email để xác thực OTP.',
    1006: 'Tài khoản đang bị khóa hoặc ngừng hoạt động. Vui lòng liên hệ hỗ trợ.',
    1007: 'Email này đã được sử dụng cho một tài khoản khác.',
    1008: 'Tên đăng nhập này đã được sử dụng.',
    1009: 'Mã xác thực (OTP) không hợp lệ hoặc đã hết hạn.',
    1010: 'Vui lòng chờ ít nhất 60 giây trước khi yêu cầu mã OTP mới.',
    1011: 'Chỉ cho phép đăng ký tài khoản Sinh viên tìm việc hoặc Nhà tuyển dụng.',
    1012: 'Mật khẩu hiện tại không chính xác.',
    1013: 'Mật khẩu mới phải khác mật khẩu hiện tại.',
    1014: 'Bạn đã đăng nhập sai quá nhiều lần. Vui lòng thử lại sau 15 phút.',
    1015: 'Không thể gửi email xác thực lúc này. Vui lòng thử lại sau.',
    1016: 'Không thể gửi tin nhắn SMS xác thực lúc này. Vui lòng thử lại sau.',
    1017: 'Số điện thoại này đã được sử dụng cho một tài khoản khác.',
    1018: 'Vui lòng cung cấp số điện thoại hợp lệ để nhận mã xác thực SMS.',
    1019: 'Số điện thoại này đã được xác thực trước đó.',
    1021: 'Không tìm thấy tài khoản người dùng.',
    1030: 'Xác thực Google không hợp lệ hoặc đã hết hạn. Vui lòng thử lại.',
    1031: 'Đăng nhập bằng Google tạm thời không khả dụng. Vui lòng thử lại sau.',
    1032: 'Phiên đăng nhập Google đã hết hạn. Vui lòng chọn lại tài khoản Google.',
    1033: 'Tài khoản này đã được liên kết với Google. Vui lòng đăng nhập lại.',
    1034: 'Đăng nhập bằng Google chưa được cấu hình. Vui lòng liên hệ quản trị viên.',
    2001: 'Không tìm thấy hồ sơ ứng viên.',
    2002: 'Một hoặc nhiều ngành nghề đã chọn không tồn tại.',
    2003: 'Khung giờ rảnh đã chọn không hợp lệ.',
    2004: 'Khung giờ bận này đã tồn tại trong ngày đã chọn.',
    2005: 'Không tìm thấy lịch bận yêu cầu.',
    2010: 'Giới thiệu bản thân không được vượt quá 1.000 ký tự.',
    2031: 'Chưa có tệp CV hiện tại.',
    2034: 'Tệp CV không được vượt quá 5 MB.',
    2036: 'CV phải là tệp định dạng PDF hợp lệ.',
    2037: 'Tệp vượt quá dung lượng cho phép (10 MB ảnh / 50 MB video).',
    2040: 'Kinh nghiệm làm việc không còn tồn tại hoặc đã bị xóa.',
    2051: 'Mỗi kinh nghiệm chỉ được tải tối đa 3 ảnh minh chứng.',
    2053: 'Ảnh minh chứng không được vượt quá 10 MB.',
    2054: 'Ảnh minh chứng phải là định dạng JPEG, PNG hoặc WebP hợp lệ.',
    3001: 'Không tìm thấy đơn ứng tuyển này cho tin tuyển dụng.',
    3002: 'Không thể chuyển đổi trạng thái cho đơn ứng tuyển ở thời điểm hiện tại.',
    3003: 'Không thể gửi lời mời nhận việc vì ca làm đã bắt đầu hoặc đã qua.',
    3004: 'Không thể gửi lời mời vì ca làm này đã đủ người hoặc đã có lời mời đang giữ chỗ.',
    3005: 'Không thể xác nhận hoàn thành hoặc báo vắng mặt / không bàn giao trước khi ca làm bắt đầu hoặc trước hạn dự án.',
    3006: 'Không thể xác nhận hoàn thành trước khi ca làm việc kết thúc.',
    3007: 'Vui lòng nhập lý do khi báo ứng viên vắng mặt / không bàn giao.',
    3008: 'Lý do báo vắng mặt / không bàn giao không được vượt quá 500 ký tự.',
    3009: 'Lý do từ chối không được vượt quá 500 ký tự.',
    3010: 'Chỉ có thể gửi đánh giá sau khi công việc đã hoàn thành.',
    3011: 'Bạn đã gửi đánh giá cho đơn ứng tuyển này rồi.',
    3020: 'Bạn đã ứng tuyển vào ca làm việc này rồi.',
    3021: 'Ca làm đã chọn đã bắt đầu hoặc có khung giờ không hợp lệ.',
    3022: 'Ca làm này bị trùng lịch với một ca làm khác bạn đã xác nhận.',
    3025: 'Trạng thái đơn ứng tuyển vừa thay đổi. Vui lòng tải lại rồi thử lại.',
    3029: 'Lời mời nhận việc đã hết hạn phản hồi.',
    3035: 'Không thể xác nhận lời mời vì tin tuyển dụng đã đóng hoặc hết hạn.',
    3036: 'Đã quá thời hạn 72 giờ sau khi kết thúc ca/dự án, không thể xác nhận hoàn thành hoặc báo vắng mặt thủ công.',
    3037: 'Lý do báo vắng mặt cần tối thiểu 5 ký tự.',
    7013: 'Bạn không thể báo cáo nội dung hoặc tài khoản của chính mình.',
    4001: 'Không tìm thấy tin tuyển dụng yêu cầu.',
    4002: 'Bạn không có quyền chỉnh sửa tin tuyển dụng này.',
    4003: 'Ca làm việc không thuộc tin tuyển dụng này.',
    4004: 'Ngành nghề đã chọn không tồn tại.',
    4005: 'Một hoặc nhiều kỹ năng đã chọn không tồn tại.',
    4006: 'Không thể chỉnh sửa tin tuyển dụng đã đóng hoặc đã hết hạn.',
    4007: 'Không thể xóa ca làm việc đã có ứng viên nộp hồ sơ.',
    4008: 'Không thể thay đổi ngày/giờ của ca làm việc đã có ứng viên nộp hồ sơ.',
    4009: 'Không thể giảm chỉ tiêu xuống dưới số ứng viên đã chốt hoặc đang giữ chỗ.',
    4010: 'Không thể sửa hoặc xóa tiêu chí AI sau khi đã có ứng viên ứng tuyển.',
    4011: 'Không thể hiện lại tin tuyển dụng đã bị AI hoặc Quản lý từ chối.',
    4016: 'Chỉ tin tuyển dụng đang mở mới có thể đóng.',
    4017: 'Không thể đóng tin đang chờ kiểm duyệt hoặc đang yêu cầu chỉnh sửa.',
    4018: 'Không thể đóng tin khi vẫn còn lời mời nhận việc đang chờ ứng viên phản hồi.',
    4019: 'Không thể rút ngắn hạn tin tuyển dụng sớm hơn hạn phản hồi lời mời đang chờ.',
    4020: 'Không thể chỉnh sửa tin vì đã có ứng viên ứng tuyển.',
    4021: 'Hạn bàn giao dự án không thể sớm hơn hạn phản hồi lời mời đang chờ.',
    4022: 'Hạn nhận hồ sơ không thể sớm hơn hạn phản hồi lời mời đang chờ.',
    4024:
        'Bạn đã đạt giới hạn tối đa 10 bản nháp. Vui lòng xuất bản hoặc xóa bớt bản nháp cũ trước khi tạo thêm.',
    4025: 'Chỉ có thể xóa tin tuyển dụng ở trạng thái Bản nháp.',
    4026: 'Cập nhật số điện thoại hoặc email liên lạc trong hồ sơ nhà tuyển dụng trước khi đăng tin.',
    4027: 'Vui lòng hoàn thiện đầy đủ hồ sơ nhà tuyển dụng (địa chỉ làm việc, phương thức liên lạc và phần giới thiệu & nhu cầu công việc) trước khi đăng tin.',
    5010: 'Không tìm thấy đơn thanh toán.',
    5011: 'Đơn thanh toán này đã hoàn tất trước đó.',
    5013: 'Hạn mức đăng tin không đủ. Vui lòng mua thêm gói đăng tin.',
    5014: 'Không tìm thấy hồ sơ nhà tuyển dụng.',
    5015: 'Bạn không có quyền truy cập giao dịch thanh toán này.',
    6004: 'Bài viết không còn tồn tại hoặc đã bị xóa.',
    6012: 'Nội dung bài viết không được vượt quá 1.000 ký tự.',
    6020: 'Vui lòng nhập nội dung bình luận.',
    6021: 'Nội dung bình luận không được vượt quá 200 ký tự.',
    6022: 'Bình luận không còn tồn tại hoặc đã bị xóa.',
    6023: 'Bạn chỉ có thể sửa hoặc xóa bình luận của chính mình.',
    7005: 'Không tìm thấy nội dung cần báo cáo.',
    7006: 'Không tìm thấy báo cáo yêu cầu.',
    7007: 'Bạn không có quyền truy cập báo cáo này.',
    7103: 'Tin tuyển dụng vừa được cập nhật. Vui lòng tải lại trước khi thao tác.',
    7405: 'Nội dung có dấu hiệu vi phạm quy tắc cộng đồng. Vui lòng kiểm tra và chỉnh sửa lại.',
    7406: 'Hệ thống kiểm duyệt tự động tạm thời bận. Vui lòng thử lại sau ít phút.',
    8001: 'Vui lòng nhập địa chỉ làm việc.',
    8002: 'Không xác định được tọa độ từ địa chỉ này. Vui lòng nhập địa chỉ chi tiết hơn.',
    8201: 'Dịch vụ lưu trữ tệp chưa được cấu hình. Vui lòng liên hệ quản trị viên.',
    8202: 'Không thể tải tệp lên lúc này. Vui lòng thử lại sau.',
    8203: 'Chưa thể xóa tệp khỏi hệ thống lưu trữ. Vui lòng thử lại sau.',
  };

  /// Kiểm tra nhanh xem chuỗi đã là tiếng Việt có dấu chưa.
  static final RegExp _vietnameseDiacritics = RegExp(
    r'[àáảãạăằắẳẵặâầấẩẫậđèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵ]',
    caseSensitive: false,
  );

  static String localize(String raw, {int? appCode}) {
    final trimmed = raw.trim();
    if (trimmed.isEmpty) {
      if (appCode != null && _byUniqueCode.containsKey(appCode)) {
        return _byUniqueCode[appCode]!;
      }
      return 'Đã xảy ra lỗi. Vui lòng thử lại.';
    }

    // Nếu Backend trả về sẵn thông báo tiếng Việt có dấu thì giữ nguyên.
    if (_vietnameseDiacritics.hasMatch(trimmed)) {
      return trimmed;
    }

    final lower = trimmed.toLowerCase();

    // 1. Tra cứu khớp chính xác theo chuỗi tiếng Anh (ưu tiên trước để tránh trùng mã code)
    final exactMatch = _byText[lower];
    if (exactMatch != null) return exactMatch;

    // 2. Tra cứu theo mã lỗi appCode
    if (appCode != null && _byUniqueCode.containsKey(appCode)) {
      return _byUniqueCode[appCode]!;
    }

    // 3. Khớp theo các mẫu câu động từ Validator / Backend
    final salaryRange = RegExp(
      r'^Salary for (\w+) must be between ([\d,\.]+) and ([\d,\.]+) (.+)\.$',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (salaryRange != null) {
      return 'Mức lương phải nằm trong khoảng từ ${salaryRange.group(2)} đến ${salaryRange.group(3)} VNĐ.';
    }

    final shiftPast = RegExp(
      r'^Shift #(\d+): WorkDate \(([^)]+)\) cannot be in the past\.$',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (shiftPast != null) {
      return 'Ca #${shiftPast.group(1)}: Ngày làm việc (${shiftPast.group(2)}) không được nằm trong quá khứ.';
    }

    final shiftDurationMin = RegExp(
      r'^Shift #(\d+): Shift duration must be at least 1 hour',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (shiftDurationMin != null) {
      return 'Ca #${shiftDurationMin.group(1)}: Thời lượng ca làm việc phải ít nhất 1 giờ.';
    }

    final shiftDurationMax = RegExp(
      r'^Shift #(\d+): Shift duration cannot exceed (\d+) hours',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (shiftDurationMax != null) {
      return 'Ca #${shiftDurationMax.group(1)}: Thời lượng ca làm việc không được vượt quá ${shiftDurationMax.group(2)} giờ.';
    }

    final shiftOverlap = RegExp(
      r'^Shift #(\d+) and Shift #(\d+) on ([^\s]+) overlap',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (shiftOverlap != null) {
      return 'Ca #${shiftOverlap.group(1)} và Ca #${shiftOverlap.group(2)} ngày ${shiftOverlap.group(3)} bị trùng khung giờ.';
    }

    final deadlineAfterShift = RegExp(
      r'^Application deadline cannot be after the earliest (?:recurring )?shift (?:start )?date \(([^)]+)\)\.$',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (deadlineAfterShift != null) {
      return 'Hạn nhận hồ sơ không được sau ngày bắt đầu ca làm sớm nhất (${deadlineAfterShift.group(1)}).';
    }

    final deadlineMaxDays = RegExp(
      r'^Application deadline cannot exceed (\d+) days',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (deadlineMaxDays != null) {
      return 'Hạn nhận hồ sơ không được vượt quá ${deadlineMaxDays.group(1)} ngày kể từ khi đăng tin.';
    }

    final maxLenInput = RegExp(
      r'^The input exceeds the maximum length of (\d+) characters\.?$',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (maxLenInput != null) {
      return 'Thông tin nhập không được vượt quá ${maxLenInput.group(1)} ký tự.';
    }

    final minLen = RegExp(
      r'must be at least (\d+) characters',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (minLen != null) {
      return 'Nội dung phải có ít nhất ${minLen.group(1)} ký tự.';
    }

    final maxLen = RegExp(
      r'(?:cannot|must not) exceed (\d+) characters',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (maxLen != null) {
      return 'Nội dung không được vượt quá ${maxLen.group(1)} ký tự.';
    }

    final invalidField = RegExp(
      r"^The value '.*?' is not valid for (?:field )?(\w+)\.?$",
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (invalidField != null) {
      return 'Giá trị nhập cho trường "${invalidField.group(1)}" không hợp lệ.';
    }

    final requiredField = RegExp(
      r'^The (?:field )?(\w+) (?:field )?is required\.?$',
      caseSensitive: false,
    ).firstMatch(trimmed);
    if (requiredField != null) {
      return 'Vui lòng nhập đầy đủ trường "${requiredField.group(1)}".';
    }

    // 4. Khớp ngữ nghĩa phổ biến phòng trường hợp thông điệp tiếng Anh mới phát sinh
    if (lower.contains('incorrect email or password') ||
        lower.contains('invalid credentials') ||
        lower.contains('invalid username or password') ||
        lower.contains('invalid email or password') ||
        lower.contains('wrong password')) {
      return 'Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại.';
    }
    if (lower.contains('not activated') || lower.contains('verify your account')) {
      return 'Tài khoản chưa được kích hoạt. Vui lòng kiểm tra email để xác thực OTP.';
    }
    if (lower.contains('session has expired') || lower.contains('token is invalid')) {
      return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    }
    if (lower.contains('blocked') || lower.contains('deactivated')) {
      return 'Tài khoản đang bị khóa hoặc ngừng hoạt động. Vui lòng liên hệ hỗ trợ.';
    }
    if (lower.contains('too many') && lower.contains('attempt')) {
      return 'Bạn đã thử quá nhiều lần. Vui lòng chờ một lúc rồi thử lại.';
    }
    if (lower.contains('already exists') || lower.contains('already taken')) {
      return 'Thông tin này đã tồn tại trên hệ thống.';
    }
    if (lower.contains('quota')) {
      return 'Hạn mức đăng tin không đủ. Vui lòng mua thêm gói dịch vụ.';
    }
    if (lower.contains('permission') || lower.contains('forbidden')) {
      return 'Bạn không có quyền thực hiện thao tác này.';
    }
    if (lower.contains('not found')) {
      return 'Không tìm thấy dữ liệu yêu cầu.';
    }
    if (lower.contains('must be in the future') || lower.contains('cannot be in the past')) {
      return 'Thời gian đã chọn phải ở trong tương lai.';
    }
    if (lower.contains('socketexception') ||
        lower.contains('connection refused') ||
        lower.contains('failed host lookup')) {
      return 'Không thể kết nối tới máy chủ. Vui lòng kiểm tra mạng và thử lại.';
    }
    if (lower.contains('timeoutexception') || lower.contains('timed out')) {
      return 'Kết nối quá thời hạn. Vui lòng thử lại sau.';
    }
    if (lower.contains('formatexception')) {
      return 'Dữ liệu phản hồi không đúng định dạng. Vui lòng thử lại.';
    }

    // Fallback an toàn cho mọi ngoại lệ kỹ thuật tiếng Anh khác
    if (trimmed.startsWith('Exception:') ||
        trimmed.startsWith('StateError') ||
        trimmed.startsWith('TypeError') ||
        trimmed.startsWith('RangeError') ||
        trimmed.startsWith('DioException')) {
      return 'Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.';
    }

    return trimmed;
  }
}
