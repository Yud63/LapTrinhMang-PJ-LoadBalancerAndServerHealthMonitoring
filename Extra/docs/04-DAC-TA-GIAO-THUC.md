# 04 – Đặc tả giao thức v0.1

> Trạng thái: bản nháp v0.1 để cả nhóm góp ý. Sau khi cả nhóm đồng ý thì đóng băng. Mọi thay đổi sau đó mở một Issue gắn nhãn `contract-change`, cả nhóm đồng ý rồi mới sửa file này và code.

## 1. Nguyên tắc chung

- Giao thức nền: TCP. Mỗi message là một JSON mã hóa UTF-8, đóng gói bằng tiền tố độ dài (mục 2).
- **Mỗi request dùng một kết nối** Client → Load Balancer và một kết nối Load Balancer → Backend; xử lý xong thì đóng. Mỗi lần PING của health check dùng một kết nối riêng.
- Tên trường dùng camelCase. Giá trị `type`, `op`, `code` viết HOA.
- Mọi con số cấu hình (port, timeout, ngưỡng) lấy từ file config, không ghi cứng trong code.

## 2. Khung gói (framing)

| Phần | Kích thước | Nội dung |
|---|---|---|
| Độ dài | 4 byte, số nguyên không dấu, big-endian | Số byte của phần nội dung |
| Nội dung | `độ dài` byte | JSON UTF-8 |

Quy tắc đọc:

1. Đọc cho đủ 4 byte đầu (một lần đọc TCP có thể trả ít hơn, phải lặp).
2. Độ dài bằng 0 hoặc lớn hơn `maxMessageBytes` (mặc định 65536) thì trả `ERROR INVALID_FRAME` rồi đóng kết nối, không đọc tiếp.
3. Đọc cho đủ `độ dài` byte. Hết giờ hoặc đứt kết nối giữa chừng thì coi là gói không hợp lệ, đóng kết nối, không xử lý dữ liệu dở.
4. Giải mã UTF-8 và parse JSON. Lỗi thì trả `ERROR INVALID_JSON`.

Ví dụ: message `{"type":"PING"}` dài 15 byte, nên gói gửi đi là 4 byte `00 00 00 0F` rồi 15 byte nội dung.

## 3. Các loại message

| `type` | Hướng | Trường bắt buộc | Ghi chú |
|---|---|---|---|
| `REQUEST` | Client → LB → Backend | `id`, `op`, `payload` | `payload` là object, có thể rỗng `{}` |
| `RESPONSE` | Backend → LB → Client | `id`, `status`, `backend`, `result`, `elapsedMs` | `status` luôn là `"OK"`; `elapsedMs` là thời gian Backend xử lý (ms) |
| `ERROR` | Mọi hướng | `id`, `code`, `message` | `id` là `null` nếu chưa đọc được id; `message` cho người đọc |
| `PING` | LB → Backend | không có | Chỉ có `type` |
| `PONG` | Backend → LB | `backend`, `active` | `active` là số request đang xử lý trên Backend |

Quy tắc chung:
- `id` là chuỗi 1 đến 64 ký tự, duy nhất trong từng Client, dạng `<mã client>-<số thứ tự 6 chữ số>`, ví dụ `c01-000123`. Load Balancer giữ nguyên `id`, không sửa.
- Trường thừa thì bỏ qua. Trường thiếu hoặc sai kiểu thì trả `INVALID_REQUEST`.
- `type` lạ thì trả `INVALID_REQUEST`.

## 4. Các `op` (loại request)

| `op` | `payload` | `result` | Giới hạn |
|---|---|---|---|
| `ECHO` | `{"text": "<chuỗi>"}` | `{"text": "<chuỗi>"}` | `text` tối đa 1024 ký tự |
| `COMPUTE` | `{"n": <số nguyên>}` | `{"primeCount": <số nguyên>}` (số nguyên tố ≤ n) | 1 ≤ n ≤ 10000000 |
| `DELAY` | `{"ms": <số nguyên>}` | `{"sleptMs": <số nguyên>}` | 0 ≤ ms ≤ 3000 |
| `INFO` | `{}` | `{"name": "B1", "uptimeSec": 120, "active": 2, "totalHandled": 340}` | không |

`op` không có trong bảng thì trả `UNKNOWN_OP`. Payload sai kiểu hoặc ngoài giới hạn thì trả `INVALID_REQUEST`.

Cả bốn `op` đều **idempotent** (chạy lại không đổi kết quả), nên Load Balancer thử lại sang Backend khác là an toàn.

## 5. Mã lỗi

| `code` | Khi nào | Ai gửi |
|---|---|---|
| `INVALID_FRAME` | Độ dài gói bằng 0, quá lớn, hoặc dữ liệu đứt giữa chừng | LB, Backend |
| `INVALID_JSON` | Nội dung không phải JSON hợp lệ | LB, Backend |
| `INVALID_REQUEST` | Thiếu trường, sai kiểu, ngoài giới hạn, `type` lạ | LB, Backend |
| `UNKNOWN_OP` | `op` không được hỗ trợ | LB, Backend |
| `NO_BACKEND_AVAILABLE` | Không có Backend nào ở trạng thái UP | LB |
| `BACKEND_ERROR` | Chọn được Backend nhưng lỗi kết nối hoặc đứt giữa chừng, đã thử lại một lần vẫn lỗi | LB |
| `TIMEOUT` | Hết giờ chờ kết nối hoặc chờ đọc | LB, Client |
| `INTERNAL` | Lỗi không lường trước ở phía gửi | LB, Backend |

Sau khi trả `ERROR`, bên gửi đóng kết nối (đã là kết nối một request nên không có gì phải giữ lại).

## 6. Timeout (giá trị mặc định, nằm trong config)

| Tham số | Mặc định | Dùng ở đâu |
|---|---|---|
| `connectMs` | 2000 | Mọi lần mở kết nối |
| `readMs` | 5000 | LB đọc trả lời từ Backend |
| `healthCheck.timeoutMs` | 1000 | Chờ PONG |
| `client.readTimeoutMs` | 15000 | Client chờ trả lời từ LB |

Hai quy tắc để các timeout không đá nhau:
- `client.readTimeoutMs ≥ 2 × (connectMs + readMs) + 1000`. Lý do: trường hợp xấu nhất LB thử Backend đầu rồi thử lại Backend thứ hai. Với số mặc định cần ≥ 15000.
- `DELAY.ms` tối đa 3000, nhỏ hơn `readMs`, để request `DELAY` hợp lệ không bị coi là timeout.

## 7. Health check và trạng thái Backend

- Cứ `intervalMs` (mặc định 2000) LB mở một kết nối riêng tới từng Backend không ở trạng thái DISABLED, gửi `PING`, chờ `PONG` trong `timeoutMs`.
- Lỗi connect, quá timeout, hoặc phản hồi không phải `PONG` đều tính là **một lần lỗi**.
- Lỗi connect lúc forward request cũng tính là một lần lỗi (để phát hiện Backend chết nhanh hơn).

| Chuyển trạng thái | Điều kiện |
|---|---|
| UP → DOWN | `failThreshold` (mặc định 3) lần lỗi liên tiếp |
| DOWN → UP | `recoverThreshold` (mặc định 2) lần PONG hợp lệ liên tiếp |
| UP hoặc DOWN → DISABLED | Admin tắt từ GUI. Request đang xử lý vẫn chạy xong |
| DISABLED → UP | Admin bật lại từ GUI (sau đó health check xử lý như bình thường) |

Backend DISABLED không được health check và không nhận request mới. Chỉ Backend UP mới được chọn.

## 8. Quy tắc của Load Balancer khi xử lý một request

1. Đọc gói theo mục 2. Kiểm tra `REQUEST` hợp lệ (mục 3, 4). Không hợp lệ thì trả lỗi ngay, **không** gửi tới Backend.
2. Chọn Backend UP theo thuật toán đang bật (Round Robin hoặc Least Connections). Không có Backend UP thì trả `NO_BACKEND_AVAILABLE`.
3. Tăng số kết nối đang hoạt động của Backend đã chọn, mở kết nối, chuyển tiếp nguyên văn `REQUEST`.
4. Nhận `RESPONSE` hoặc `ERROR` từ Backend. Nếu Backend trả `ERROR` (ví dụ `INVALID_REQUEST`) thì chuyển tiếp nguyên văn cho Client, **không** thử lại.
5. Nếu lỗi connect hoặc kết nối đứt trước khi có trả lời thì thử lại **một lần** với Backend UP khác (loại Backend vừa lỗi). Vẫn lỗi thì trả `BACKEND_ERROR`.
6. Giảm số kết nối đang hoạt động (luôn thực hiện, kể cả khi lỗi), ghi log (mục 9), trả kết quả về Client rồi đóng kết nối.
7. Mọi lỗi trong một kết nối chỉ ảnh hưởng kết nối đó. Load Balancer không dừng.

## 9. Định dạng log (một sự kiện một dòng)

```text
<thời điểm ISO 8601> | <mức> | <thành phần> | <nội dung dạng khóa=giá trị>
2026-12-10T22:30:15.123+07:00 | INFO | LB | request id=c01-000123 op=COMPUTE algo=ROUND_ROBIN backend=B2 elapsedMs=142 status=OK
```

Các sự kiện bắt buộc phải có log: khởi động và dừng, kết nối đến và ngắt, mỗi request (như dòng trên), lỗi, đổi trạng thái Backend, thao tác quản trị trên GUI (bật, tắt, đổi thuật toán).

## 10. Ví dụ

Các ví dụ viết dạng JSON thuần, trên đường truyền mỗi message có thêm 4 byte độ dài ở đầu.

```json
{"type":"REQUEST","id":"c01-000123","op":"COMPUTE","payload":{"n":100000}}
{"type":"RESPONSE","id":"c01-000123","status":"OK","backend":"B2","result":{"primeCount":9592},"elapsedMs":42}
{"type":"REQUEST","id":"c01-000124","op":"ECHO","payload":{"text":"xin chao"}}
{"type":"RESPONSE","id":"c01-000124","status":"OK","backend":"B1","result":{"text":"xin chao"},"elapsedMs":1}
{"type":"ERROR","id":"c01-000125","code":"UNKNOWN_OP","message":"op khong duoc ho tro: SORT"}
{"type":"ERROR","id":"c01-000126","code":"NO_BACKEND_AVAILABLE","message":"khong co Backend nao dang UP"}
{"type":"PING"}
{"type":"PONG","backend":"B1","active":4}
```

## 11. Việc cần cả nhóm chốt

- Các ngưỡng mặc định (chu kỳ health check, `failThreshold`, `recoverThreshold`, các timeout) có hợp lý không.
- Giới hạn `n` của `COMPUTE` (10 triệu) có chạy dưới 5 giây trên máy yếu nhất của nhóm không.
- Số lần thử lại là 1 (như hiện tại) hay nhiều hơn.