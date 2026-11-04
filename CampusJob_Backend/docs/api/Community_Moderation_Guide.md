# Kiểm duyệt bài viết cộng đồng

`POST /api/community/posts` và `PUT /api/community/posts/{id}` đọc trực tiếp các quy tắc đang bật có phạm vi `POST` hoặc `ALL` từ `moderation_rules`. Không dùng tên quy tắc để suy đoán loại vi phạm. Chủ đề bài viết vẫn do người đăng chọn.

AI trả các phát hiện và độ tin cậy (0–100). Một quy tắc khớp khi có phát hiện đạt hoặc vượt ngưỡng của quy tắc. Khi nhiều quy tắc khớp, ưu tiên `HIDE` > `PENDING_REVIEW` > `FLAG`:

| Kết quả | Trạng thái lưu | Công khai |
| --- | --- | --- |
| Không có quy tắc đang bật phù hợp | NOT_ANALYZED | Có |
| Không phát hiện hoặc chưa đạt ngưỡng | PASSED | Có |
| Gắn cờ | FLAGGED | Có, kèm cảnh báo |
| Chờ duyệt | PENDING_REVIEW | Không |
| Ẩn | HIDDEN | Không |

Lỗi AI hoặc phản hồi không hợp lệ trả 503/7406, không lưu bài. Không tự biến lỗi AI thành kết quả an toàn. Bài đã bị ẩn không được tự công khai lại bằng cách chỉnh sửa.

API tạo bài trả HTTP 201 với `{ id, moderationStatus, message }`. Giao diện dùng thông báo thực từ API. `GET /api/community/posts/mine` yêu cầu đăng nhập và cố định tác giả theo token, cho phép tác giả xem/xóa bài của mình đang chờ duyệt hoặc bị ẩn. Các API công khai không trả bài bị ẩn. Quản lý/Admin giữ quyền xem nội dung để kiểm duyệt theo quyền hiện có.

Migration `20261031122615_AddCommunityPostModeration` thêm ba cột vào `posts`: `moderation_status`, `ai_confidence_score`, `ai_moderation_result_json`. Bài cũ mặc định NOT_ANALYZED; migration không tự sửa hay xóa nội dung cũ. JSON lưu kết quả AI và các quy tắc khớp tại thời điểm phân tích. Nhật ký `COMMUNITY_POST_FLAGGED` lưu mã bài, trạng thái, độ tin cậy và mã quy tắc, không chép nội dung bài vào system log.

Gemini có nhóm `MISLEADING_RECRUITMENT` cho dấu hiệu hứa thu nhập phi thực tế, đồng thời phân biệt bài cảnh báo, câu phủ định và trích dẫn phản bác. Đây là phát hiện rủi ro để kiểm duyệt, không phải kết luận pháp lý về lừa đảo.

Thay đổi quy tắc có hiệu lực ở lần đăng/chỉnh sửa tiếp theo. Không tự chạy lại toàn bộ bài cũ. Luồng này áp dụng cho bài cộng đồng; không suy ra rằng các luồng JOB/COMMENT/REVIEW đã dùng cùng cơ chế.
