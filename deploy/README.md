# Deploy CampusJob lên AWS

Một máy EC2 chạy Docker Compose. Chỉ Caddy mở cổng ra Internet:

```
Người dùng → https://DOMAIN → Caddy ─┬─ web (file tĩnh)
                                     └─ /api, /hubs → API → MySQL, Redis
```

| File | Dùng để |
|---|---|
| `docker-compose.prod.yml` | Khai báo toàn bộ stack |
| `.env.example` | Mẫu cấu hình, copy thành `.env` trên server |
| `setup-server.sh` | Cài Docker và swap, chạy một lần |
| `deploy.sh` | Kéo image, sao lưu database, cập nhật. GitHub Actions gọi script này |
| `push-env.ps1` | Chép key dịch vụ từ `.env` local lên server, không in giá trị |
| `create-admin.sh` | Tạo tài khoản admin đầu tiên |

## 1. Tài khoản AWS

1. Bật xác thực 2 lớp cho tài khoản dùng để đăng nhập AWS.
2. Vào **settings.aws.com → Billing**, kiểm tra gói đang là **Free**, xem credit còn lại và ngày hết hạn.
3. Vào **Projects → tên project → Additional info** để xem Region. Tài khoản đăng ký kiểu mới từ Việt Nam
   được gán **Mumbai (ap-south-1)** và không đổi được nếu còn ở gói Free.

Hết credit hoặc hết 6 tháng, AWS tạm ngưng tài khoản và giữ dữ liệu 90 ngày. Sao lưu ra ngoài trước ngày đó.

## 2. Tạo máy chủ (EC2 → Launch instance)

| Mục | Chọn |
|---|---|
| AMI | Ubuntu Server 24.04 LTS, **64-bit (x86)** |
| Instance type | `t3.small` (2 GB) để bắt đầu; `t3.medium` (4 GB) nếu nhiều người dùng |
| Key pair | Tạo mới, loại ED25519, tải file `.pem` về và giữ kín |
| Storage | 30 GB gp3, bật mã hóa |
| Security group | Mở 22/TCP, 80/TCP, 443/TCP, 443/UDP |

Không mở 3306, 6379 hay 8080. Cổng 22 phải mở cho mọi IP vì địa chỉ của GitHub Actions
thay đổi liên tục; Ubuntu trên EC2 chỉ cho đăng nhập bằng key.

Tiếp theo vào **Elastic IPs**, cấp một địa chỉ và gắn vào máy để IP không đổi khi khởi động lại.

## 3. Domain

Tạo bản ghi `A` cho domain trỏ về Elastic IP. Phải trỏ xong **trước** lần deploy đầu thì Caddy
mới xin được chứng chỉ HTTPS. Kiểm tra: `nslookup DOMAIN`.

## 4. Chuẩn bị máy chủ

Chạy trên máy của bạn:

```powershell
scp -i campusjob.pem deploy/setup-server.sh deploy/.env.example ubuntu@IP:~
ssh -i campusjob.pem ubuntu@IP
```

Chạy trên server:

```bash
sudo bash setup-server.sh
exit          # đăng nhập lại để nhận quyền dùng docker
```

```bash
cp ~/.env.example /opt/campusjob/.env
chmod 600 /opt/campusjob/.env
nano /opt/campusjob/.env
```

Điền ít nhất `DOMAIN`, `IMAGE_PREFIX` và các mật khẩu. Key dịch vụ có thể chép từ `.env` local bằng lệnh chạy trên
máy của bạn: `powershell -ExecutionPolicy Bypass -File .\deploy\push-env.ps1 -Server IP`.

Tạo từng mật khẩu bằng `openssl rand -hex 32`. Lưu hai key `EKYC_*` ở nơi an toàn ngoài server.
Không đổi `DB_PASSWORD` sau lần chạy đầu: MySQL chỉ đọc giá trị này khi khởi tạo.

## 5. GitHub

Tạo key riêng cho GitHub Actions, chạy trên server:

```bash
ssh-keygen -t ed25519 -N "" -f ~/github-deploy
cat ~/github-deploy.pub >> ~/.ssh/authorized_keys
cat ~/github-deploy      # dán vào secret SERVER_SSH_KEY
rm ~/github-deploy ~/github-deploy.pub
```

Vào **Settings → Secrets and variables → Actions** của repo:

| Loại | Tên | Giá trị |
|---|---|---|
| Secret | `SERVER_SSH_KEY` | Private key vừa tạo |
| Secret | `SERVER_KNOWN_HOSTS` | Kết quả lệnh `ssh-keyscan -t ed25519 IP` |
| Secret | `VITE_TRACKASIA_API_KEY` | Key bản đồ cho web |
| Variable | `SERVER_HOST` | Elastic IP, giống IP đã dùng ở `ssh-keyscan` |
| Variable | `SERVER_USER` | `ubuntu` |
| Variable | `DEPLOY_ENABLED` | `true`, đặt sau cùng |

## 6. Deploy

Merge vào `main`, hoặc bấm **Actions → Deploy → Run workflow**. Sau lần đầu, tạo admin trên server:

```bash
cd /opt/campusjob && ./create-admin.sh
```

Gói dịch vụ chưa có sẵn: đăng nhập bằng tài khoản quản lý để tạo.

## 7. Dịch vụ ngoài

- **Google:** thêm `https://DOMAIN` vào *Authorized JavaScript origins* của OAuth Client ID.
- **PayOS:** đặt webhook `https://DOMAIN/api/webhooks/payos`.
- **Resend:** xác minh domain dùng trong `EMAIL_FROM`.

## 8. App mobile

Bản release bắt buộc truyền địa chỉ, nếu thiếu app sẽ báo lỗi ngay khi mở:

```powershell
flutter build apk --release --dart-define=API_BASE_URL=https://DOMAIN/api --dart-define=WEB_BASE_URL=https://DOMAIN --dart-define=TRACKASIA_API_KEY=KEY
```

## Vận hành

```bash
cd /opt/campusjob
docker compose -f docker-compose.prod.yml ps
docker compose -f docker-compose.prod.yml logs -f --tail 100 campusjob-api
cat .deployed-tag          # bản đang chạy
docker login ghcr.io       # cần token có quyền read:packages nếu tự chạy deploy.sh
./deploy.sh <tag-cũ>       # quay lại bản cũ; database không tự lùi
```

- **Backup trong máy:** API tự sao lưu lúc 2 giờ sáng, `deploy.sh` sao lưu trước mỗi lần deploy.
- **Backup ngoài máy:** hai bản trên nằm cùng ổ đĩa với database. Tạo lịch snapshot hằng ngày ở
  **EC2 → Lifecycle Manager** để không mất dữ liệu khi hỏng ổ.
