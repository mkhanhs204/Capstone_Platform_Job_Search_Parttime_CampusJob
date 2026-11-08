# Bài viết cộng đồng

## Người đăng chọn chủ đề

Frontend gửi `POST /api/community/posts` với `content` và `type` do người đăng chọn: `EXPERIENCE`, `TIP` hoặc `WARNING`. Backend kiểm tra chủ đề hợp lệ, kiểm duyệt nội dung bằng Gemini rồi lưu loại chủ đề đã chọn vào bảng `posts`.

AI chỉ kiểm tra vi phạm, không tự phân loại hay thay đổi chủ đề. Không tạo bài khi thiếu chủ đề, chủ đề không hợp lệ, dịch vụ kiểm duyệt không khả dụng hoặc nội dung vi phạm. Luồng sửa bài cũng giữ chủ đề do người đăng lựa chọn.

## Giờ hiển thị

Các cột `posts.created_at` và `post_comments.created_at` là MySQL TIMESTAMP. `PostRepository` mở và giữ kết nối theo scope với `time_zone = '+00:00'` trước khi đọc/lưu bài; không đổi múi giờ global của MySQL hoặc các repository khác. DTO trả thời gian UTC có hậu tố `Z`.

Frontend định dạng rõ `Asia/Ho_Chi_Minh`, ví dụ `08:09Z` hiển thị `15:09` ở Việt Nam. Các bài được ghi trước bản sửa có thể đã lệch ngay trong database, nên phải xác minh riêng từng bản ghi trước khi sửa dữ liệu lịch sử; không cộng 7 giờ hàng loạt cho toàn bộ bài viết.

## Xóa bài của chính mình

Frontend chỉ hiện nút xóa khi `authorId` trùng với ID người đang đăng nhập. Dialog xác nhận nêu rõ bài, bình luận và lượt thích sẽ bị xóa. Chỉ cập nhật danh sách sau khi API xóa thành công.

`DELETE /api/community/posts/{id}` luôn kiểm tra người dùng từ token và tác giả từ database. Kể cả tài khoản ADMIN cũng không được dùng API này để xóa bài của người khác. Không đăng nhập trả 401, khác tác giả trả 403, bài không còn tồn tại trả 404. Quyền kiểm duyệt/ẩn nội dung của quản lý là luồng riêng.
