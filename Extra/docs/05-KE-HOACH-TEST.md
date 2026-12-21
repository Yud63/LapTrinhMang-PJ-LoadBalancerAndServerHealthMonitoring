# 05 – Kế hoạch stress test (TV6)

## 1. Mục tiêu

So sánh **Round Robin** và **Least Connections** về:
- phân bố tải giữa các Backend (mỗi Backend nhận bao nhiêu request),
- thời gian phản hồi (trung bình, p95),
- số request xử lý được mỗi giây,

ở **hai mức tải**, và kiểm tra hệ thống khi **tắt một Backend** giữa chừng.

## 2. Chuẩn bị trước mỗi ca

1. Chạy Backend B1, B2, B3 (cổng 6001, 6002, 6003).
2. Chạy Load Balancer, **đặt đúng thuật toán** của ca đó (`algorithm` trong `lb.local.json` hoặc đổi trên GUI). StressTool **không** đổi thuật toán, `--algo` chỉ là nhãn ghi vào kết quả nên phải khớp với LB đang chạy.
3. `client.local.json` trỏ `lbHost`, `lbPort` tới Load Balancer.
4. Đóng các chương trình nặng khác; trước hết chạy cả hệ thống trên 1 máy, sau đó thử nhiều máy.
5. Mỗi ca chạy **3 lần**, ghi lại cả 3 file CSV, báo cáo dùng lần có số liệu điển hình hoặc trung bình.

## 3. Các ca test

Dùng `DELAY` (chờ 100 ms) vì đây là tải kiểm soát được (xem 01-TONG-QUAN mục 7).

| Ca | Thuật toán | Mức tải | Số client | Request / client | Tổng | Tag |
|---|---|---|---|---|---|---|
| T1 | RR | Thấp | 10 | 50 | 500 | `tai-thap` |
| T2 | RR | Cao | 50 | 100 | 5000 | `tai-cao` |
| T3 | LC | Thấp | 10 | 50 | 500 | `tai-thap` |
| T4 | LC | Cao | 50 | 100 | 5000 | `tai-cao` |
| T5 | RR | Vừa, **tắt B2 giữa chừng** | 20 | 100 | 2000 | `tat-backend` |
| T6 | LC | Vừa, **tắt B2 giữa chừng** | 20 | 100 | 2000 | `tat-backend` |

Ca tắt Backend (T5, T6):
1. Bắt đầu chạy StressTool.
2. Sau khoảng 3 giây, tắt B2 (Ctrl+C trong cửa sổ B2).
3. Quan sát GUI: B2 chuyển DOWN sau `failThreshold` lần health check lỗi.
4. Ghi lại số request lỗi và Backend nào nhận request sau khi B2 DOWN.
5. (Tùy chọn) bật lại B2 và chạy thêm một lượt để thấy B2 nhận request trở lại.

## 4. Lệnh chạy

Chạy trong thư mục `Code/StressTool`. Thay `RR`/`LC` và các số cho đúng từng ca:

```bash
dotnet run -- --algo RR --op DELAY --value 100 --clients 10 --requests 50 --tag tai-thap --out ../../Extra/test-evidence
dotnet run -- --algo LC --op DELAY --value 100 --clients 50 --requests 100 --tag tai-cao --out ../../Extra/test-evidence
```

Sau khi chạy xong các ca, vẽ biểu đồ từ mọi file CSV trong thư mục:

```bash
dotnet run -- chart --in ../../Extra/test-evidence --out ../../Extra/test-evidence/chart.html
```

Mở `chart.html` bằng trình duyệt, chụp ảnh bỏ vào `Extra/test-evidence/`.

## 5. Số liệu ghi nhận

Mỗi lần chạy StressTool ghi một file CSV `stress-<RR|LC>-<op>-<tag>-<thời điểm>.csv` với các cột
`time, algo, tag, id, op, backend, latencyMs, status, errorCode` và một dòng log `summary` gồm:
tổng request, thành công, lỗi, thời gian trung bình, p95, lớn nhất, request mỗi giây, phân bố theo Backend.

Thời gian trung bình, p95 và lớn nhất chỉ tính trên request thành công.

Bảng tổng hợp điền sau khi chạy:

| Ca | Tổng | Thành công | Lỗi | Trung bình (ms) | p95 (ms) | Request/giây | Phân bố B1 / B2 / B3 |
|---|---|---|---|---|---|---|---|
| T1 | | | | | | | |
| T2 | | | | | | | |
| T3 | | | | | | | |
| T4 | | | | | | | |
| T5 | | | | | | | |
| T6 | | | | | | | |

## 6. Tiêu chí đạt (kỳ vọng, đối chiếu với số liệu thật)

- Các ca T1 đến T4: không có request lỗi.
- Round Robin: ba Backend nhận số request gần bằng nhau.
- Least Connections: ba Backend nhận số request hợp lý, ghi nhận khác biệt so với RR (nếu có).
- Ca tắt Backend: Load Balancer không dừng; sau khi B2 DOWN, request không còn đi tới B2; ghi lại số request lỗi trong lúc chuyển trạng thái.
- Không ca nào làm StressTool hay Load Balancer sập.

## 7. Phụ thuộc và giới hạn hiện tại

- Backend hiện mới xử lý `ECHO`; `COMPUTE`, `DELAY` do TV4 bổ sung. Khi chưa có, request `DELAY` sẽ nhận lỗi `UNKNOWN_OP`.
- Chưa có chương trình chạy Load Balancer độc lập. Khi chưa có, kiểm tra công cụ bằng cách trỏ `lbPort` thẳng vào một Backend (ví dụ 6001) với `--op ECHO`.
- Ca T5, T6 cần health check của TV3 đã nối vào Load Balancer.
- Nếu các Backend có cấu hình giống nhau thì RR và LC có thể cho kết quả gần giống nhau; ghi nhận trung thực kết quả đo được.
