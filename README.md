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

> Cập nhật sau khi chốt ngôn ngữ.

- Ngôn ngữ / phiên bản: C#, .NET 10 (net10.0), Visual Studio 2026
- Cài đặt: …
- Cấu hình: sao chép các file `Code/config/*.sample.json` thành `*.local.json` (cùng thư mục) rồi sửa IP/port.
- Chạy Backend: …
- Chạy Load Balancer: …
- Chạy Client / Stress tool: …

## Kiểm thử

> Cập nhật: kịch bản test, kết quả, bằng chứng trong `Extra/test-evidence/`.

## Video demo

> Dán link (Public hoặc Unlisted) ở đây.

## Giới hạn đã biết

> Cập nhật cuối dự án: chức năng chưa làm, hạn chế.