\# LoadBalancer.Core - phần nhận kết nối và chuyển tiếp (TV2)



Luồng xử lý: nhận kết nối -> đọc gói -> kiểm tra -> chọn Backend

\-> chuyển tiếp -> nhận trả lời -> ghi log -> trả Client -> đóng.



Phụ thuộc: Shared/Protocol (Leader), BackendPool (TV3), Config và Logging (TV6).

