# 02 – Quy trình Git

## Nguyên tắc

- `main` luôn ở trạng thái chạy được. **Không push trực tiếp lên `main`** (sau commit khởi tạo).
- Mỗi người làm trên nhánh riêng, xong thì tạo Pull Request (PR) vào `main`, leader review rồi merge.
- Commit bằng **tài khoản GitHub cá nhân**. Kiểm tra trước khi commit:

```bash
git config user.name  "Họ Tên"
git config user.email "email-gắn-với-github@..."
```

## Nhánh

| Nhánh | Chủ | Phạm vi |
|---|---|---|
| `main` | Leader | Bản ổn định |
| `feature/shared-protocol` | Leader | `Code/Shared/Protocol`, `Code/config`, đặc tả protocol |
| `feature/lb-core` | TV2 | `Code/LoadBalancer.Core` (nhận kết nối, forward, retry) |
| `feature/algo-health` | TV3 | `Code/LoadBalancer.Core` (thuật toán RR/LC, health check, máy trạng thái) |
| `feature/backend` | TV4 | `Code/Backend`, `Code/Client.Core`, `Code/Client.App` |
| `feature/gui` | TV5 | `Code/LoadBalancer.App` |
| `feature/stress-test` | TV6 | `Code/StressTool`, `Code/Shared/Config`, `Code/Shared/Logging` |

Việc nhỏ hơn thì tách tiếp từ nhánh của mình, đặt tên: `feature/<module>-<việc>`, `fix/<mô-tả>`, `docs/<mô-tả>`.

## Quy trình làm việc hằng ngày

```bash
git checkout main && git pull            # lấy bản mới nhất
git checkout feature/<nhánh-của-mình>
git merge main                           # cập nhật nhánh với main (giải xung đột nếu có)
# ... làm việc ...
git add <file cụ thể>
git commit -m "Add least-connections selection with tie-break"
git push -u origin feature/<nhánh-của-mình>
# Tạo PR trên GitHub → leader review → merge
```

## Quy tắc commit

- Commit nhỏ, mỗi commit một thay đổi rõ ràng, câu lệnh mệnh lệnh, tiếng Anh hoặc tiếng Việt thống nhất.
- Tốt: `Add health checker with 3-fail threshold`, `Fix socket leak when client disconnects`.
- Không dùng: `update`, `fix`, `final`, `abc`.
- Không commit: file build, log, password/secret, `config.local.json`.

## Quy tắc PR

- Tiêu đề rõ ràng, mô tả: làm gì, test thế nào, ảnh hưởng phần nào.
- PR nhỏ (dưới ~400 dòng) để review nhanh.
- Cần ≥1 approve (leader) trước khi merge. Chọn "Squash and merge" hoặc "Merge commit" (thống nhất một kiểu).
- Sau khi merge: tất cả `git pull` main và merge vào nhánh của mình.

## Tránh xung đột

- Mỗi người chỉ sửa trong thư mục/module của mình. Cần sửa `Shared` thì báo leader.
- Thay đổi protocol/config phải được thống nhất trước trong nhóm, ghi vào tài liệu.

## Yêu cầu của giảng viên (nhắc lại)

Giảng viên kiểm tra repo cuối **mỗi tuần**. Mỗi tuần mỗi người cần có ít nhất một commit có nội dung thật. 3 tuần liên tiếp không có tiến độ là không đạt.
