# CampusJob eKYC AI Microservice

Dịch vụ định danh điện tử (eKYC) chuyên biệt cho nền tảng tìm việc làm sinh viên **CampusJob**.

## 1. Công nghệ chính
* **Framework:** FastAPI (Python 3.11, Asynchronous, Uvicorn)
* **Text Detection:** PaddleOCR (PP-OCRv4)
* **Text Recognition:** VietOCR (VGG-Transformer)
* **Face Matching:** DeepFace (ArcFace / Facenet512)
* **Liveness Detection:** MediaPipe Face Mesh (Client-side)
* **Validation:** Bộ quy tắc kiểm tra số định danh cá nhân 12 số theo quy chuẩn Bộ Công An

## 2. Cấu trúc thư mục
```text
CampusJob_eKYC/
├── .venv/                      # Môi trường ảo Python 3.11
├── app/
│   ├── main.py                 # Điểm khởi chạy FastAPI
│   ├── core/
│   │   ├── config.py           # Thiết lập cấu hình hệ thống & threshold
│   │   └── security.py         # Middleware kiểm tra X-Internal-Secret
│   │── models/
│   │   └── schemas.py          # Pydantic schemas (Request / Response)
│   ├── services/
│   │   ├── ocr_service.py      # Pipeline PaddleOCR + VietOCR
│   │   └── face_service.py     # DeepFace ArcFace matching
│   ├── utils/
│   │   ├── cccd_validator.py   # Kiểm tra 12 số CCCD, mã tỉnh, năm sinh
│   │   └── image_utils.py      # Xoay và tiền xử lý ảnh thẻ CCCD
│   └── api/
│       └── v1/
│           └── ekyc_router.py  # Endpoints /ocr, /face-match, /verify-full
├── .dockerignore               # Bỏ qua venv và cache khi build image
├── .env                        # File biến môi trường
├── Dockerfile                  # Docker container image build
├── requirements.txt            # Thư viện Python cần thiết
└── README.md
```

## 3. Cách khởi chạy Service

### Cách 1: Khởi chạy cùng Docker Compose (Khuyên dùng)
Từ thư mục gốc dự án hoặc thư mục `CampusJob_Backend`:
```powershell
# Chạy riêng eKYC service:
docker compose up -d campusjob-ekyc

# Hoặc khởi chạy toàn bộ hệ thống (API .NET + Redis + eKYC):
docker compose up -d
```

### Cách 2: Khởi chạy bằng Virtual Environment trực tiếp
```powershell
# Trên Windows PowerShell:
cd F:\ProjectCampusJob\CampusJob_eKYC
.\.venv\Scripts\Activate.ps1

# Chạy server:
python -m uvicorn app.main:app --host 0.0.0.0 --port 8001 --reload
```

* API Docs (Swagger UI): `http://127.0.0.1:8001/docs`
* Health Check: `http://127.0.0.1:8001/api/v1/ekyc/health`

## 4. Bảo mật giao tiếp giữa C# Backend và FastAPI
Mọi request gọi tới các endpoint xử lý eKYC yêu cầu phải có Header:
```http
X-Internal-Secret: your-ekyc-internal-secret-key
```
Nếu thiếu hoặc sai secret key, API sẽ trả về lỗi `401 Unauthorized`.
