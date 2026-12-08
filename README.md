# LapTrinhMang-PJ-LoadBalancerAndServerHealthMonitoring

Project Code: UDM_23 

Project Name: Load Balancer And Server Health Monitoring

# UDM_23 – Load Balancer và giám sát Server

**Môn:** Lập trình mạng – CNTT | **Mã đề:** UDM_23 | **Nhóm:** NET_262702304_08

## Thành viên

| STT | Họ tên | MSSV | GitHub | Vai trò |
|---|---|---|---|---|
| 1 | Duy | | | Leader – kiến trúc, protocol, Shared |
| 2 | | | | LB core |
| 3 | | | | Thuật toán + health check |
| 4 | | | | Backend server |
| 5 | | | | GUI (quản trị LB + client) |
| 6 | | | | Stress test + đo đạc |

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
| `Shared/` | Protocol, message, đọc config, logging dùng chung |
| `LoadBalancer.Core/` | Lõi Load Balancer: nhận kết nối, thuật toán, health check |
| `LoadBalancer.App/` | GUI quản trị Load Balancer |
| `Backend/` | Backend server |
| `Client.Core/` | Thư viện gửi request |
| `Client.App/` | GUI client |
| `StressTool/` | Công cụ stress test |
| `Tests/` | Kiểm thử |
| `config/` | File cấu hình mẫu |
| `DOCX/` | Báo cáo |
| `PPTX/` | Slide thuyết trình |
| `Extra/` | Tài liệu nội bộ, bằng chứng test, ảnh, log, số liệu |

## Môi trường và cách chạy

> Cập nhật sau khi chốt ngôn ngữ.

- Ngôn ngữ / phiên bản: …
- Cài đặt: …
- Cấu hình: sao chép `config/config.sample.json` thành `config.local.json` rồi sửa IP/port.
- Chạy Backend: …
- Chạy Load Balancer: …
- Chạy Client / Stress tool: …

## Kiểm thử

> Cập nhật: kịch bản test, kết quả, bằng chứng trong `Extra/test-evidence/`.

## Video demo

> Dán link (Public hoặc Unlisted) ở đây.

## Giới hạn đã biết

> Cập nhật cuối dự án: chức năng chưa làm, hạn chế.