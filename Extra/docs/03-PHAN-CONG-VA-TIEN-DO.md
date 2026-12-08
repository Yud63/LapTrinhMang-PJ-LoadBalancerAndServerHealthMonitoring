# 03 – Phân công và tiến độ

## Phân công

| Thành viên | Nhánh | Nhiệm vụ chính | Sản phẩm bàn giao |
|---|---|---|---|
| Leader | feature/shared-protocol | Kiến trúc, protocol, `Shared`, review PR, tích hợp, README | Đặc tả protocol, thư viện Shared, README |
| TV2 | feature/lb-core | Nhận kết nối, xử lý đồng thời, forward, retry, xử lý lỗi | LB chạy end-to-end |
| TV3 | feature/algo-health | RR, LC, health check, trạng thái UP/DOWN/DISABLED | Module thuật toán và health checker |
| TV4 | feature/backend | Backend: ECHO/COMPUTE/DELAY/INFO, PING/PONG, log | Backend chạy nhiều instance |
| TV5 | feature/gui | GUI quản trị LB, GUI client | 2 giao diện desktop |
| TV6 | feature/stress-test | Stress tool, kịch bản test, số liệu, biểu đồ | CSV số liệu, biểu đồ |

Báo cáo, slide và video chia theo phần mỗi người làm. Leader gom và hiệu đính.

## Tiến độ (7-8 tuần)

| Tuần | Mục tiêu | Mốc kiểm tra |
|---|---|---|
| 1 | Chốt ngôn ngữ, protocol, dựng repo, mọi người commit thử | Mỗi người ≥1 commit |
| 2 | Shared, Backend, Client CLI | Client → Backend chạy được |
| 3 | LB core + Round Robin, thử 2 máy | Demo end-to-end |
| 4 | Least Connections, health check, retry | Kill backend, LB vẫn chạy |
| 5 | GUI quản trị và GUI client | GUI chạy 1 máy và nhiều máy |
| 6 | Stress test, đo 2 mức tải × 2 thuật toán, test lỗi | CSV số liệu |
| 7 | Báo cáo, slide, thử demo đủ máy | Bản nháp báo cáo |
| 8 | Video demo, sửa lỗi, rà checklist, chốt README | Nộp |

## Theo dõi

Dùng **GitHub Issues + Projects (Kanban: To do / Doing / Review / Done)**. Mỗi việc là một issue gán người và milestone theo tuần. Cuối mỗi tuần leader rà số commit từng người.