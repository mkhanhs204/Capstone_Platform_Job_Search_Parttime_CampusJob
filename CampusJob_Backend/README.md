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

# Chạy server API
dotnet run --project src/CampusJob.API/CampusJob.API.csproj
```

Xem chi tiết kiến trúc tại [CleanArchitecture.md](CleanArchitecture.md).
