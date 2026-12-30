# LoadBalancer.Core - phần nhận kết nối và chuyển tiếp (TV2)

Luồng xử lý: nhận kết nối -> đọc gói -> kiểm tra -> chọn Backend
-> chuyển tiếp -> nhận trả lời -> ghi log -> trả Client -> đóng.

Phụ thuộc: Shared/Protocol (Leader), BackendPool và thuật toán (TV3), Config và Logging (TV6).

## Interface cho GUI

GUI dùng `ILoadBalancerControl` (file `ILoadBalancerControl.cs`):

| Thành viên | Dùng để |
|---|---|
| `GetBackends()` | Lấy tên, trạng thái, số kết nối, tổng request của từng backend |
| `SetBackendEnabled(name, bool)` | Nút bật/tắt backend |
| `SetAlgorithm(name)` / `Algorithm` | Chọn Round Robin hoặc Least Connections |
| `BackendStateChanged` | Backend đổi trạng thái |
| `RequestRouted` | Một request vừa xong (backend nào, bao lâu, kết quả) |
| `LogWritten` | Từng dòng log để hiện trong khung log |

Các event chạy trên luồng mạng, GUI phải chuyển sang luồng giao diện trước khi cập nhật màn hình.

## Cách khởi tạo Load Balancer (GUI hoặc chương trình chạy LB)

```csharp
var config = ConfigLoader.Load<LoadBalancerConfig>("lb");
config.Validate();
var logger = new Logger("LB", config.LogDir, writeConsole: false);
using var server = new LoadBalancerServer(config, logger);   // tự chạy HealthChecker
server.Start();   // nghe mọi địa chỉ, máy khác trong LAN kết nối được
```

`LoadBalancerServer` cài đặt `ILoadBalancerControl`, GUI truyền thẳng vào form thay cho `CoreAdapter`.
Gọi `Dispose()` (hoặc `StopAsync()`) khi đóng ứng dụng.
