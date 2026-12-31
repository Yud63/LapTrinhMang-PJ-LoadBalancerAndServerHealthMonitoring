# 06 – Chạy thử trên nhiều máy

Máy A chạy Load Balancer. Máy B chạy Backend, sau đó chạy Client. Hai máy cùng một mạng LAN và đã build code mới nhất của `main` theo README.

| Giai đoạn | Nội dung | Điều kiện |
|---|---|---|
| 1 | Backend ở máy B, Load Balancer và Client ở máy A | Làm được với bản hiện tại |
| 2 | Client ở máy B, Load Balancer ở máy A | Giai đoạn 1 đã đạt; cổng 5000 ở máy A đã mở |

Các lệnh chạy trong thư mục `Code`, trừ khi có ghi khác.

## 1. Chuẩn bị

1. Trên mỗi máy, chạy `ipconfig` và ghi lại dòng `IPv4 Address`. Ví dụ dưới đây dùng máy A `192.168.1.10`, máy B `192.168.1.20`; thay bằng IP thật.
2. Đặt mạng Wi-Fi ở chế độ **Private** trên cả hai máy.
3. Mở cổng tường lửa trong PowerShell chạy bằng quyền Administrator:

```powershell
# Máy B: cổng của các Backend
New-NetFirewallRule -DisplayName "UDM23 Backend" -Direction Inbound -Protocol TCP -LocalPort 6001-6003 -Action Allow -Profile Private

# Máy A: cổng của Load Balancer (giai đoạn 2)
New-NetFirewallRule -DisplayName "UDM23 LB" -Direction Inbound -Protocol TCP -LocalPort 5000 -Action Allow -Profile Private
```

## 2. Giai đoạn 1: Backend ở máy khác

1. Máy A: sao chép `config/lb.sample.json` thành `config/lb.local.json`, đổi `host` của B2 và B3 thành IP máy B. Giữ B1 ở `127.0.0.1`.
2. Máy A chạy B1, máy B chạy B2 và B3, mỗi lệnh một cửa sổ:

```powershell
dotnet run --no-build --project Backend -- B1 6001   # máy A
dotnet run --no-build --project Backend -- B2 6002   # máy B
dotnet run --no-build --project Backend -- B3 6003   # máy B
```

3. Máy A kiểm tra đường mạng: `Test-NetConnection 192.168.1.20 -Port 6002`, cần thấy `TcpTestSucceeded : True`.
4. Máy A chạy Load Balancer: `dotnet run --no-build --project LoadBalancer.App`. Chờ giao diện hiện `3/3 backend UP`.
5. Máy A gửi request:

```powershell
dotnet run --no-build --project StressTool -- --algo RR --op ECHO --clients 5 --requests 10 --tag 2may --out ../Extra/test-evidence
```

6. Máy B nhấn `Ctrl+C` ở cửa sổ B2, chờ giao diện hiện B2 `DOWN`, gửi lại request ở bước 5. Chạy lại B2, chờ B2 `UP`.

## 3. Giai đoạn 2: Client ở máy khác

1. Máy B: sao chép `config/client.sample.json` thành `config/client.local.json`, đổi `lbHost` thành IP máy A.
2. Máy B kiểm tra: `Test-NetConnection 192.168.1.10 -Port 5000`.
3. Máy B chạy `dotnet run --no-build --project Client.App`, gửi vài request ECHO.
4. Máy B chạy StressTool như bước 5 của giai đoạn 1, với `--tag client-may-b`.

## 4. Bằng chứng cần lưu vào `Extra/test-evidence/`

| Bằng chứng | Đạt khi |
|---|---|
| Ảnh giao diện Load Balancer, thấy IP máy B | `3/3 backend UP` |
| Ảnh lúc tắt B2 ở máy B | B2 `DOWN`, B1 và B3 vẫn `UP` |
| Ảnh sau khi chạy lại B2 | B2 tự về `UP` |
| CSV của StressTool | Không có request lỗi |
| Ảnh Client.App ở máy B (giai đoạn 2) | Nhận được trả lời từ backend |

Log nằm trong thư mục `logs`, Git bỏ qua thư mục này. Cần dẫn chứng thì chụp ảnh đoạn log liên quan.

## 5. Lỗi thường gặp

| Hiện tượng | Kiểm tra |
|---|---|
| `TcpTestSucceeded : False` | Đúng IP chưa, Backend đang chạy chưa, tường lửa đã mở chưa, mạng có đang là Public không |
| Hai máy cùng Wi-Fi nhưng không thấy nhau | Wi-Fi trường có thể chặn máy với máy; dùng hotspot điện thoại |
| Backend ở máy B luôn `DOWN` | `host` trong `lb.local.json` ở máy A |
| Client ở máy B không kết nối được | `lbHost` trong `client.local.json` ở máy B, tường lửa cổng 5000 ở máy A, máy A đã kéo `main` mới nhất chưa |

Thử xong, xóa hai luật tường lửa:

```powershell
Remove-NetFirewallRule -DisplayName "UDM23 Backend", "UDM23 LB" -ErrorAction SilentlyContinue
```
