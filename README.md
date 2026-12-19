# CareConnect - hỗ trợ trực tuyến

Ứng dụng mẫu chat hỗ trợ trực tuyến xây dựng theo yêu cầu bài tập lớn: .NET 10, ASP.NET Core Minimal API, PostgreSQL, SignalR, RabbitMQ và Docker Compose.

## Kiến trúc

```text
Trình duyệt
  ├── REST /api/* ──> Nginx ──> Chat API ──> PostgreSQL
  └── SignalR /hubs/chat ──> Nginx ──> Realtime API
                                      ▲
Chat API ──> PostgreSQL outbox ──> RabbitMQ ──┘
```

- **Chat API** lưu phiên và tin nhắn trong PostgreSQL; REST dùng để đọc dữ liệu, gửi tin nhắn và đổi trạng thái.
- Khi khách gửi câu hỏi, Chat API trả lời ngay theo các chủ đề thường gặp như đơn hàng, giao hàng, đổi địa chỉ và lỗi kỹ thuật; câu hỏi và câu trả lời đều được lưu trong lịch sử hội thoại.
- **Outbox** được ghi cùng transaction với tin nhắn. Background service gửi các sự kiện chưa phát lên RabbitMQ và thử lại khi broker tạm thời không khả dụng.
- **Realtime API** nhận sự kiện từ hàng đợi bền vững rồi gửi tới nhóm SignalR theo mã phiên. Khi service khởi động lại, sự kiện chưa xác nhận vẫn nằm trong hàng đợi.
- **Web** phục vụ giao diện hiện có và proxy REST/WebSocket qua Docker network bằng service name.
- PostgreSQL có volume lưu dữ liệu; các thành phần có log cho các bước xử lý chính.

Các endpoint chính:

| Method | Đường dẫn | Mục đích |
|---|---|---|
| GET | `/api/conversations` | Danh sách phiên |
| POST | `/api/conversations` | Tạo phiên hỗ trợ |
| GET | `/api/conversations/{id}/messages` | Lịch sử tin nhắn |
| POST | `/api/conversations/{id}/messages` | Gửi tin nhắn |
| PATCH | `/api/conversations/{id}/status` | Đổi trạng thái |
| GET | `/hubs/chat` | SignalR hub; gọi `JoinConversation(id)` để nhận cập nhật phiên |
| GET | `/health/chat`, `/health/realtime` | Health endpoint được Nginx proxy tới từng service .NET |

## Chạy bằng Docker Compose

Cần Docker Desktop có hỗ trợ Compose.

```powershell
Copy-Item .env.example .env
docker compose up --build
```

Mở [http://localhost:8090](http://localhost:8090). RabbitMQ Management UI khả dụng tại [http://localhost:15672](http://localhost:15672); giá trị mặc định cho môi trường demo là `careconnect` / `careconnect_dev`. Đổi các giá trị trong `.env` trước khi sử dụng ngoài môi trường local. Giao diện tải thư viện SignalR JavaScript từ cdnjs nên cần kết nối Internet từ trình duyệt.

Dừng hệ thống nhưng giữ dữ liệu:

```powershell
docker compose down
```

Muốn xóa cả dữ liệu PostgreSQL demo:

```powershell
docker compose down --volumes
```

## Chạy và build riêng

Có .NET 10 SDK. Chạy PostgreSQL và RabbitMQ trước, sau đó cấu hình `ConnectionStrings__ChatDatabase`, `RabbitMq__Host`, `RabbitMq__UserName` và `RabbitMq__Password` qua environment variables.

```powershell
dotnet restore src/CareConnect.Chat.Api/CareConnect.Chat.Api.csproj
dotnet build src/CareConnect.Chat.Api/CareConnect.Chat.Api.csproj
dotnet restore src/CareConnect.Realtime/CareConnect.Realtime.csproj
dotnet build src/CareConnect.Realtime/CareConnect.Realtime.csproj
```

## Ghi chú

- Dữ liệu demo được seed tự động khi Chat API khởi động; các phiên seed không bị ghi đè ở những lần chạy tiếp theo.
- Thiết lập tài khoản mặc định trong `.env.example` chỉ dành cho demo local. Bản triển khai thực tế cần bổ sung xác thực, phân quyền, quản lý secret và chính sách retention.
- Mỗi service .NET có Dockerfile độc lập. Docker Compose tạo network mặc định để các container truy cập nhau qua service name.
