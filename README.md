# LapTrinhMang-PJ-LoadBalancerAndServerHealthMonitoring

Project Code: UDM_23 

Project Name: Load Balancer And Server Health Monitoring

# UDM_23 – Load Balancer và giám sát Server

**Môn:** Lập trình mạng – CNTT | **Mã đề:** UDM_23 | **Nhóm:** NET_262702304_08

## Thành viên

| STT | Họ tên | GitHub | Vai trò |
|---|---|---|---|
| 1 | Lê Trần Đức Duy | Yud63 | Leader: kiến trúc, giao thức, Shared/Protocol, review, tích hợp |
| 2 | Đỗ Văn Hùng | simla503 | LB core |
| 3 | Trần Thị Kim Ngân | tkimngan040 | Thuật toán + health check |
| 4 | Phạm Trần Trà My | trmyy08 | Backend, Client.Core, Client.App |
| 5 | Trần Thị Ánh Loan | loantran06-it | GUI quản trị Load Balancer, slide, video |
| 6 | Trần Lê Thái Học | TranHoc2k6 | Stress test, Shared/Config, Shared/Logging, đo đạc |

## Mô tả

Load Balancer nhận request từ Client, phân phối đến nhiều Backend Server và giám sát
trạng thái hệ thống. Hỗ trợ Round Robin và Least Connections, health check định kỳ,
tự đưa backend phục hồi trở lại, GUI quản trị, ghi log, stress test so sánh hai thuật toán.

Ứng dụng desktop (không phải Web App), giao tiếp TCP socket.

## Kiến trúc

```
Client ──TCP──► Load Balancer (+GUI) ──TCP──► Backend 1..n
                     ▲── health check (PING/PONG) ──┘
```

Chi tiết: [Extra/docs/01-TONG-QUAN.md](Extra/docs/01-TONG-QUAN.md)

## Cấu trúc repo

| Thư mục | Nội dung |
|---|---|
| `Code/` | Mã nguồn: Shared, LoadBalancer.Core, LoadBalancer.App, Backend, Client.Core, Client.App, StressTool, Tests, config |
| `DOCX/` | Báo cáo |
| `PPTX/` | Slide thuyết trình |
| `Extra/` | Tài liệu nội bộ, bằng chứng test, ảnh, log, số liệu |

## Môi trường và cách chạy

**Cần có:** Windows 10/11 và [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (C#, net10.0). Visual Studio 2026 là tùy chọn, dùng để mở `Code/LoadBalancer.slnx`.

### 1. Tải và build

Mở PowerShell:

```powershell
git clone https://github.com/Yud63/LapTrinhMang-PJ-LoadBalancerAndServerHealthMonitoring.git
cd LapTrinhMang-PJ-LoadBalancerAndServerHealthMonitoring\Code
dotnet build LoadBalancer.slnx
dotnet test LoadBalancer.slnx
```

Các lệnh bên dưới đều chạy trong thư mục `Code`. Khi lấy code mới, đóng các chương trình đang chạy rồi build lại, vì chương trình đang mở sẽ khóa file build.

### 2. Cấu hình

Chạy trên một máy thì dùng luôn cấu hình mẫu, không cần sửa gì. Muốn đổi IP, cổng hoặc thuật toán ban đầu thì sao chép `config/<tên>.sample.json` thành `config/<tên>.local.json` rồi sửa. Chương trình ưu tiên đọc file `*.local.json`; file này không được commit.

| File | Dùng cho | Mặc định |
|---|---|---|
| `lb.sample.json` | Load Balancer | cổng 5000, Round Robin, backend B1–B3 ở cổng 6001–6003 |
| `backend.sample.json` | Backend | B1, cổng 6001 |
| `client.sample.json` | Client và StressTool | gửi tới `127.0.0.1:5000` |

### 3. Chạy hệ thống

Mỗi lệnh chạy trong một cửa sổ PowerShell riêng, theo thứ tự:

```powershell
# Backend: tham số là tên và cổng
dotnet run --no-build --project Backend -- B1 6001
dotnet run --no-build --project Backend -- B2 6002
dotnet run --no-build --project Backend -- B3 6003

# Load Balancer (có giao diện quản trị)
dotnet run --no-build --project LoadBalancer.App

# Client
dotnet run --no-build --project Client.App
```

Sau vài giây, giao diện Load Balancer hiện `3/3 backend UP`. Nhấn `Ctrl+C` trong cửa sổ của một Backend để tắt nó; Load Balancer tự chuyển backend đó sang DOWN, và về UP khi backend được chạy lại.

### 4. Stress test

```powershell
dotnet run --no-build --project StressTool -- --algo RR --op ECHO --clients 5 --requests 10 --out "$env:TEMP\udm23"
```

`--algo` chỉ là nhãn ghi vào kết quả. Thuật toán thật chọn trên giao diện Load Balancer, nên hai bên phải khớp nhau. Các ca test: [Extra/docs/05-KE-HOACH-TEST.md](Extra/docs/05-KE-HOACH-TEST.md).

### 5. Chạy trên nhiều máy

Load Balancer và Backend nhận kết nối từ máy khác trong cùng mạng LAN. Cần sửa IP trong file `*.local.json` và mở cổng tường lửa Windows. Các bước: [Extra/docs/06-CHAY-THU-NHIEU-MAY.md](Extra/docs/06-CHAY-THU-NHIEU-MAY.md).

## Kiểm thử

- Test tự động: `dotnet test LoadBalancer.slnx` trong thư mục `Code`.
- Các ca stress test và bảng kết quả: [Extra/docs/05-KE-HOACH-TEST.md](Extra/docs/05-KE-HOACH-TEST.md).
- Ảnh, CSV và kết quả thử gửi dữ liệu sai: [Extra/test-evidence/](Extra/test-evidence/).

## Video demo

> Dán link (Public hoặc Unlisted) ở đây.

## Giới hạn đã biết

> Cập nhật cuối dự án: chức năng chưa làm, hạn chế.
