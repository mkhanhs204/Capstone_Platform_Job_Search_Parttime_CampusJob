# CampusJob Backend (.NET 8 Clean Architecture)

Hệ thống Backend cho nền tảng tuyển dụng sinh viên theo ca làm việc **CampusJob**, phát triển bằng **ASP.NET Core 8** tuân thủ nguyên tắc **Clean Architecture** kết hợp mô hình **Modular Monolith** và tổ chức theo **Feature (Vertical Slice)**.

## Cấu trúc thư mục

- `src/`
  - `CampusJob.Domain/`: Core domain entities, enums, value objects, domain services, events.
  - `CampusJob.Application/`: Features, Commands & Queries, DTOs, Validators, Abstractions (Interfaces).
  - `CampusJob.Infrastructure/`: EF Core DbContext, Repositories, Caching, Third-party integrations (PayOS, Gemini AI, Resend, Firebase, Cloudinary, Google Maps), Background Workers.
  - `CampusJob.API/`: Presentation layer, REST controllers, SignalR Hub, Middlewares, Auth.
- `tests/`
  - `CampusJob.Domain.Tests/`
  - `CampusJob.Application.Tests/`
  - `CampusJob.Integration.Tests/`
  - `CampusJob.Architecture.Tests/`
- `docs/`
  - `architecture/`
  - `database/`
  - `api/`

## Bắt đầu nhanh

### Yêu cầu
- .NET 8 SDK
- MySQL Server (hoặc Docker)
- Redis Server (tùy chọn)

### Khởi chạy
```bash
# Khôi phục dependencies
dotnet restore CampusJob.sln

# Build dự án
dotnet build CampusJob.sln

# Chạy kiểm thử
dotnet test CampusJob.sln

# Cập nhật database trước khi chạy API (cần dotnet-ef 8.x)
dotnet ef database update --project src/CampusJob.Infrastructure --startup-project src/CampusJob.API

# Chạy server API
dotnet run --project src/CampusJob.API/CampusJob.API.csproj
```

Database phải được cập nhật migration trước khi các background worker khởi chạy. Nếu thiếu bảng `daily_analytics_snapshots`, xem [hướng dẫn cập nhật analytics](docs/api/Hybrid_Analytics_Guide.md#migration-và-triển-khai), bao gồm script SQL cho MySQL Workbench/client.

Backup database thủ công qua trang quản trị: xem [cấu hình MySQL backup và luồng thực thi](docs/api/Manual_Backup_Guide.md). Trên Windows local, chạy `scripts/Configure-LocalBackup.ps1` sau khi build API để cấu hình backup trong môi trường Development.

Xem chi tiết kiến trúc tại [CleanArchitecture.md](CleanArchitecture.md).
