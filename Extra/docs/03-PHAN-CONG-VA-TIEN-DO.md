# 03 – Phân công và tiến độ

## Phân công

| Thành viên | Nhánh | Nhiệm vụ chính | Sản phẩm bàn giao |
|---|---|---|---|
| Leader | feature/shared-protocol | Kiến trúc, đặc tả giao thức, `Shared/Protocol`, review PR, tích hợp, README | Đặc tả giao thức, FrameCodec và Message, README |
| TV2 | feature/lb-core | Nhận kết nối, xử lý đồng thời, forward, thử lại, xử lý lỗi | Load Balancer chạy end-to-end |
| TV3 | feature/algo-health | BackendPool, RR, LC, health check, trạng thái UP/DOWN/DISABLED, unit test | Module thuật toán, health checker, test |
| TV4 | feature/backend | Backend (ECHO/COMPUTE/DELAY/INFO, PING/PONG), Client.Core, Client.App | Backend nhiều instance, client có GUI |
| TV5 | feature/gui | GUI quản trị Load Balancer, slide, video demo | GUI quản trị, slide, video |
| TV6 | feature/stress-test | Shared/Config, Shared/Logging, StressTool, kế hoạch test, số liệu, biểu đồ | Config và log dùng chung, CSV số liệu, biểu đồ |

Báo cáo, slide và video chia theo phần mỗi người làm. Leader gom và hiệu đính.

## Tiến độ (7-8 tuần)

| Tuần | Mục tiêu | Mốc kiểm tra | Tình trạng (23/12/2026) |
|---|---|---|---|
| 1 | Chốt ngôn ngữ, protocol, dựng repo, mọi người commit thử | Mỗi người ≥1 commit | Xong |
| 2 | Shared, Backend, Client CLI | Client → Backend chạy được | Client → Backend chạy được với `ECHO`; còn `COMPUTE`, `DELAY`, `INFO` |
| 3 | LB core + Round Robin, thử 2 máy | Demo end-to-end | Demo end-to-end trên một máy đạt, qua adapter tạm trong `LoadBalancer.App`; còn LB core chính thức và thử 2 máy |
| 4 | Least Connections, health check, retry | Kill backend, LB vẫn chạy | Làm sớm: Least Connections, health check, retry chạy được; tắt B2 vẫn 50/50 request thành công (23/12) |
| 5 | GUI quản trị và GUI client | GUI chạy 1 máy và nhiều máy | Làm sớm: GUI quản trị và GUI client chạy trên một máy; chưa thử nhiều máy |
| 6 | Stress test, đo 2 mức tải × 2 thuật toán, test lỗi | CSV số liệu | Đã có StressTool và kế hoạch test; chưa đo các ca T1–T6 |
| 7 | Báo cáo, slide, thử demo đủ máy | Bản nháp báo cáo | Chưa bắt đầu |
| 8 | Video demo, sửa lỗi, rà checklist, chốt README | Nộp | Chưa bắt đầu |

## Theo dõi

Dùng **GitHub Issues + Projects (Kanban: To do / Doing / Review / Done)**. Mỗi việc là một issue gán người và milestone theo tuần. Cuối mỗi tuần leader rà số commit từng người.
