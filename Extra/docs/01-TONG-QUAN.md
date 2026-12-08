# 01 – Tổng quan đề tài UDM_23

## 1. Đề bài

Load Balancer tiếp nhận request từ Client, phân phối đến nhiều Backend Server và giám sát
trạng thái hệ thống. Tối đa 2 nhóm đăng ký đề này.

## 2. Mục tiêu dự án

1. Xây dựng hệ thống 3 thành phần (Client, Load Balancer, Backend) giao tiếp bằng TCP.
2. Cài đặt 2 thuật toán phân phối: Round Robin, Least Connections.
3. Health check định kỳ, tự loại backend lỗi và tự đưa lại khi phục hồi.
4. GUI quản trị hiển thị trạng thái và cho phép bật/tắt backend.
5. Stress test, so sánh phân bố tải và thời gian phản hồi giữa hai thuật toán.
6. Demo được trên nhiều máy trong cùng mạng LAN.

## 3. Phạm vi

**Làm:** mọi mục trong "Basic Requirements" của đề và "Yêu cầu chung" của môn.

**Không làm:** Web App (bị cấm), mã hóa/TLS, lưu trữ database, cân bằng tải tầng HTTP.

## 4. Ràng buộc bắt buộc (vi phạm là mất điểm)

- Không dùng Web App. GUI là ứng dụng desktop.
- Giao tiếp thật qua mạng. LB không được gọi hàm của Backend trong cùng process.
- IP, port, tham số nằm trong file cấu hình, không hard-code.
- Không để lỗi chưa xử lý làm sập chương trình trong kịch bản demo.
- Một client lỗi/ngắt đột ngột không được làm Server hay client khác dừng.
- Mọi thao tác mạng có timeout. Socket/file được giải phóng khi kết thúc hoặc lỗi.
- Dữ liệu chưa nhận đủ không được coi là hợp lệ. Dữ liệu sai thì trả lỗi rõ ràng.
- Không lưu password/secret/key trong source.
- Server ghi log: thời gian, kết nối, ngắt kết nối, lỗi, thao tác quản trị.
- Mỗi thành viên commit bằng tài khoản cá nhân, commit message mô tả thay đổi.
- Mỗi tuần phải có tiến độ. 3 tuần liên tiếp không có tiến độ là không đạt.

## 5. Thuật ngữ thống nhất

| Thuật ngữ | Định nghĩa |
|---|---|
| Request | Một message nghiệp vụ do Client gửi (ECHO, COMPUTE, DELAY, INFO) |
| Kết nối đang hoạt động | Kết nối TCP LB→Backend đã mở và chưa đóng. Dùng cho Least Connections |
| Round Robin | Chọn lần lượt B1→B2→B3→B1…, bỏ qua backend không khả dụng |
| Least Connections | Chọn backend có số kết nối đang hoạt động ít nhất (hòa thì chọn theo thứ tự) |
| Health check | Cứ T giây LB gửi PING, backend trả PONG. Quá timeout là một lần lỗi |
| UP | Backend đang phục vụ |
| DOWN | Health check phát hiện lỗi, tự phục hồi được khi PONG trở lại |
| DISABLED | Admin tắt từ GUI, chỉ admin bật lại. Request đang xử lý được chạy xong |
| Không còn backend | LB trả lỗi NO_BACKEND_AVAILABLE và vẫn chạy bình thường |

Các tham số (T, timeout, ngưỡng DOWN/UP) chốt trong tài liệu protocol (việc tiếp theo).

## 6. Ba thành phần

| Thành phần | Nhiệm vụ |
|---|---|
| Client | Gửi request, hiển thị trạng thái và kết quả. Có chế độ stress gửi nhiều request đồng thời |
| Load Balancer + GUI | Nhận request, chọn backend theo thuật toán, forward, trả kết quả. Health check, log, GUI quản trị |
| Backend (≥3 instance) | Cùng một chương trình, chạy nhiều lần với port khác nhau. Xử lý request, trả lời PING |

## 7. Loại request đề xuất

| Op | Backend làm gì | Mục đích |
|---|---|---|
| ECHO | Trả lại chuỗi | Test chức năng |
| COMPUTE | Tính tốn CPU (đếm số nguyên tố ≤ n) | Tải thật, máy khác nhau cho thời gian khác nhau |
| DELAY | Chờ ms mili giây | Tải kiểm soát được để so sánh thuật toán |
| INFO | Trả tên, uptime, số request đang xử lý | GUI, health check |

## 8. Tiêu chí hoàn thành (Definition of Done)

Một chức năng chỉ tính là xong khi:
1. Chạy được trong chế độ 1 máy và nhiều máy.
2. Có xử lý lỗi và timeout.
3. Có ghi log.
4. Có ít nhất một test ghi lại trong `Extra/test-evidence/`.
5. Đã merge vào `main` qua PR đã được review.

## 9. Demo (kịch bản tối thiểu)

1. Khởi động 3 backend, LB, client. GUI hiện 3 backend UP.
2. Gửi request với RR, quan sát phân phối trong log. Đổi sang LC, quan sát lại.
3. Kill một backend: GUI chuyển DOWN, không còn request tới backend đó.
4. Chạy lại backend: GUI chuyển UP, request lại tới backend đó.
5. Tắt/bật một backend từ GUI.
6. Gửi dữ liệu sai: LB trả lỗi, không sập.
7. Chạy stress test, hiển thị số liệu.