# Kế Hoạch Khắc Phục Toàn Diện — Khí Vận Chi Tử
> **Trọng tâm bổ sung theo yêu cầu:** Thiết kế lại thật kỹ **Hệ thống Đăng nhập / Đăng xuất / Email / Quên mật khẩu**, **Hệ thống Lưu trữ 5 lớp (Local + WebGL IndexedDB + Cloud PostgreSQL)**, và chuẩn hóa toàn bộ **UI Ergonomics, Lối chơi QoL, Game Feel & Tự phục hồi khi gặp lỗi** theo góc nhìn người chơi khó tính và cầu toàn — cam kết **tương thích ngược 100%** với tài khoản & save đang live.
>
> ### 2 Quyết Định Kiến Trúc Đã Chốt (Tối ưu cho người chơi kỹ tính)
> 1. **Thông báo lỗi đăng nhập sai (Rõ ràng + An toàn):** Tách rõ *"Tài khoản/Email chưa được đăng ký"* và *"Mật khẩu chưa đúng (còn X lần thử)"* để người chơi không bị mù mờ hay hiểu nhầm lỗi game, đồng thời siết khóa lũy tiến `429` (`60s → 300s → 900s`) theo **cả IP lẫn tài khoản** để vẫn chặn triệt để brute-force.
> 2. **Xung đột 2 thiết bị (`CLOUD_CONFLICT` — Lai thông minh):** Tự động hợp nhất êm ái nếu 2 máy chơi ở **2 ô nhân vật khác nhau**; chỉ dừng auto-push và mở **Popup So Sánh 2 Bản Lưu** (Cảnh giới, Ải, Lực chiến, Thời gian, Tên thiết bị) khi **cùng 1 ô nhân vật bị lệch tiến trình**, và luôn tự chụp 1 Cloud Snapshot bản cũ trước khi ghi đè.

---

## Kiến Trúc Mục Tiêu: Đăng Nhập / Đăng Xuất & Hệ Thống Lưu Trữ

```mermaid
flowchart LR
    UI["MainMenu / Settings / CharSelect<br/>(Touch Native Input + isPassword)"]
    Auth["RemakeOnlineService<br/>(SessionEpoch + Single-Flight Refresh)"]
    Local["SaveService v8<br/>(Atomic .tmp -> .bak -> .json + IndexedDB)"]
    GW["Node Gateway server.mjs<br/>(Path Guard + Rate Limit + Body Cap)"]
    NK["Nakama Lua + PostgreSQL<br/>(bcrypt Auth + slots_v2 OCC + Tombstones)"]

    UI --> Auth
    UI --> Local
    Auth -->|"HTTPS / WSS (Bearer JWT + Refresh)"| GW
    GW --> NK
    Local <-->|"Sync (cloudSeq OCC + Per-Slot Revision + Tombstone)"| Auth
```

---

## Đợt 1 — Vá Khẩn P0 Bảo Mật Server & Ổn Định Gateway (Live Public Host)

> [!CAUTION]
> Các mục dưới đây bảo vệ trực tiếp máy host đang mở Cloudflare Tunnel. Không làm thay đổi DB người chơi hiện có.

### 1.1 Chặn đọc tệp tùy ý & crash Node Gateway (`Tools/LocalServer/server.mjs`)
- **Path Traversal Guard (`serveGame`, dòng 135–140, 215):**
  - Từ chối ngay URL thô chứa `\`, `:`, `%5c`, `%2f` (trên route API), `..` hoặc ký tự `\0`.
  - Kiểm tra `!path.isAbsolute(scoped)` và so khớp tiền tố (không phân biệt hoa thường trên Windows) theo `fs.realpathSync(gameDir) + path.sep` trước khi gọi `stat()` / `createReadStream()`.
- **Chống Crash `ERR_HTTP_HEADERS_SENT` (`send`, dòng 91–94, 129–133, 240–242):**
  - Kiểm tra `if (res.headersSent || res.writableEnded) { res.destroy(); return; }` trước khi `writeHead`/`end`.
- **Siết bề mặt tấn công HTTP & CORS:**
  - **Gỡ hẳn proxy `/v2/storage`** và **`POST/PUT /v2/leaderboard/*`** (chỉ cho phép ghi BXH qua RPC server kiểm duyệt).
  - Thêm giới hạn dung lượng body (`256 KB` cho RPC/Cloud, `16 KB` cho auth/chat), timeout upstream và rate-limit theo `CF-Connecting-IP` (ví dụ: `10 req/phút` cho auth, `60 req/phút` cho RPC).
  - Siết CORS `Access-Control-Allow-Origin` khớp đúng danh sách `isAllowedWsOrigin` (bỏ wildcard phản chiếu mọi `Origin`), và tắt route không dùng (`/`, `/client.js`, `/ws?`, `/v2/channel/`, `GET /v2/rpc/`) khi chạy chế độ `publicTunnel`.
  - Chuyển mật khẩu/khóa Nakama khỏi đối số CLI sang biến môi trường / file config riêng trong `%LOCALAPPDATA%`.

### 1.2 Khóa lỗ hổng RPC Nakama (`Tools/LocalServer/nakama-modules/khivanchitu.lua`)
- **Chat & DM (`rpc_post_world_chat`, `rpc_post_dm`):**
  - Chặn hoàn toàn client gửi `kind == "announce"` (chỉ phát nội bộ từ server); bắt buộc `context.user_id` hợp lệ.
  - Tự tra `daoName` từ `COLLECTION_NAMES` phía server (không tin `req.daoName` client gửi).
  - Sửa `check_and_mark_chat_cooldown`: trả `false` ngay khi `pcall` ghi OCC thất bại để chống bypass race condition.
  - Lọc bỏ ký tự `<`, `>` (chống Rich Text injection), loại bỏ ký tự ẩn (`\u200B`/`\u200C`/`\u200D`/`\uFEFF`), chuẩn hóa NFC và cắt chuỗi theo UTF-8 codepoint.
  - `rpc_post_dm` & `rpc_assist_hophap`: kiểm tra định dạng UUID, xác minh bạn bè 2 chiều qua `nk.friends_list`, thêm trần số lượt mỗi ngày.
- **BXH Authoritative (`authoritative = true`):**
  - Đặt 5 BXH thành `authoritative = true` và tạo `rpc_submit_leaderboards` kiểm duyệt biên hợp lý (cảnh giới `0..8`, tầng tháp `0..999`, lực chiến trong ngưỡng vật lý của cảnh giới) trước khi ghi `nk.leaderboard_record_write`.
- **Tên Đạo Hiệu & Bảo vệ Storage:**
  - `rpc_claim_dao_name`: bắt buộc `context.user_id`, kẹp `slotIndex` trong `0..2`, tự động thu hồi tên cũ của cùng `(userId, slotIndex)` trên server, đặt `permission_read = 0` cho `COLLECTION_NAMES` và `COLLECTION_AUTH`.

### 1.3 An toàn vận hành Control Console & Script Host (`control-console.mjs`, `Start-PublicHost.ps1`)
- Bỏ `urls.nakamaPassword` khỏi `GET /api/status`; yêu cầu header `Origin` hợp lệ + token phiên CSRF cho mọi `POST /api/*`; bọc `new URL` trong `try/catch`; đổi `badge.innerHTML` (`941`) thành `textContent`.
- Đọc log `tailFile` theo byte offset cuối file (ví dụ 64 KB cuối) + giới hạn xoay log để chạy 24/7 không OOM.
- Gửi tín hiệu dừng êm ái (`SIGINT`/HTTP shutdown) cho `server.mjs` → `nakama.exe` → `pg_ctl stop` trước khi dùng `Stop-Process -Force` (tránh hỏng WAL PostgreSQL và tránh bỏ rơi tiến trình mồ côi).
- Bổ sung trang **Cấu hình Email SMTP** (Host/Port/User/App Password + nút *"Gửi Email Test"*) và mục **Hỗ trợ Tài khoản** (xem yêu cầu OTP dự phòng khi chưa bật SMTP, xem & khôi phục 5 bản Cloud Snapshot giúp người chơi) trong `control-console.mjs`.
- Cố định phiên bản + kiểm tra SHA-256 cho `cloudflared.exe` trong `Start-PublicHost.ps1` (tương tự `Install-Nakama.ps1`).

---

## Đợt 2 — Thiết Kế & Làm Lại Chuyên Sâu: Đăng Nhập / Đăng Xuất & Hệ Thống Lưu Trữ

> [!IMPORTANT]
> **Cam kết tương thích ngược cho người chơi đang live:**
> - **0 mất tài khoản:** Tài khoản cũ đăng ký bằng `custom_id` (SHA-256) sẽ tự động nâng cấp âm thầm sang **bcrypt (`email` nội bộ `{user}@kvct.local`)** ở lần đăng nhập tiếp theo mà người chơi không cần đăng ký lại.
> - **0 mất nhân vật:** Save cục bộ Schema v7 và Cloud `slots_v1` tự động nâng cấp lên Schema v8 và Cloud `slots_v2` khi mở game.

### 2.1 Kiến trúc Đăng Nhập, Đăng Ký (Kèm Email), Quên Mật Khẩu, Liên Kết Khách & Quản Lý Phiên

1. **Xác thực mật khẩu an toàn (bcrypt) + Đăng ký kèm Email + Tương thích 100% tài khoản cũ:**
   - **Quy tắc Username đồng nhất 3 tầng (UXML / C# / Lua):** Cho phép `[a-z0-9_]` (4–20 ký tự, không dấu `.` cho tài khoản mới). Với tài khoản cũ lỡ có dấu `.`, thêm hàm `SaveService.BuildAccountProfileId(username)` mã hóa an toàn về `[a-z0-9_-]` (≤ 40 ký tự) để không bao giờ gây crash `WorkspaceSaveProfile.ValidateId`.
   - **Đăng ký mới có Email khôi phục (`RegisterNewAccount`):**
     - Form Đăng ký gồm: **Tên tài khoản** (`username`), **Email khôi phục** (`email`, bắt buộc khi đăng ký mới — giúp tự lấy lại mật khẩu), **Mật khẩu**, **Nhập lại mật khẩu**.
     - Backend kiểm tra trùng lặp nguyên tử cho **cả `username` lẫn `email`** (lưu `email` thật vào Nakama `users.email` + chỉ mục `COLLECTION_AUTH` / `COLLECTION_EMAIL` để người chơi có thể **đăng nhập bằng Tên tài khoản HOẶC Email**!).
     - Mật khẩu được Nakama băm bằng **bcrypt** phía server PostgreSQL (không còn shadow account do chia 2 pha).
   - **Đăng nhập linh hoạt + Tự động nâng cấp tài khoản cũ (`LoginWithAccount`):**
     1. Người chơi nhập **Tên tài khoản hoặc Email** + **Mật khẩu**. Backend phân giải ra `email` thật (hoặc `{normUser}@kvct.local` với tài khoản cũ) và gọi `POST /v2/account/authenticate/email?create=false`.
     2. Nếu gặp tài khoản cũ chưa nâng cấp (tạo trước bản vá bằng `custom_id` SHA-256): tự động thử lại 1 lần bằng `custom_id` cũ → nếu đúng mật khẩu sẽ **tự động nâng cấp âm thầm** sang bcrypt (`link/email` với email tạm `{normUser}@kvct.local`, chuẩn hóa `username`, rồi `unlink/custom` xóa mã SHA-256 yếu cũ).
     3. Với tài khoản cũ chưa gắn Email thật: trong **Cài Đặt → Tài Khoản** hiện lời nhắc thân thiện *"Chưa gắn Email khôi phục — Gắn ngay để bảo vệ tài khoản khi quên mật khẩu"*.

2. **Luồng "Quên Mật Khẩu" & Mã Khôi Phục Khẩn Cấp (Đặt mình vào người chơi mất mật khẩu):**
   - **Bước 1 — Yêu cầu khôi phục (`rpc_request_password_reset`):**
     - Ở màn hình Đăng nhập thêm nút **"Quên mật khẩu?"** → nhập **Email hoặc Tên tài khoản**.
     - Backend sinh **Mã OTP 6 chữ số** ngẫu nhiên an toàn (lưu dạng băm SHA-256 + salt trong PostgreSQL, **hết hạn sau 10 phút**, tối đa **5 lần nhập sai**, cooldown gửi lại **60 giây**, giới hạn **5 yêu cầu/giờ/IP**).
   - **Bước 2 — Kênh giao mã OTP linh hoạt cho Host Local/Public:**
     - **Kênh chính (Tự động 100%):** Tích hợp gửi Email qua **SMTP** (Gmail App Password / Brevo / Resend — cấu hình dễ dàng qua env hoặc trang Cấu hình SMTP trong `control-console.mjs` kèm nút *"Gửi Email Test"*), gửi thư tiếng Việt rõ ràng chứa mã OTP 6 số.
     - **Kênh dự phòng (GM Fallback khi host chưa cấu hình SMTP):** Ghi yêu cầu vào bảng *"Hỗ trợ Khôi phục Mật khẩu"* trên `control-console.mjs` để Admin xem/cấp mã 10 phút gửi cho người chơi (tuyệt đối **không** trả OTP ra HTTP response của client), đồng thời hiện hướng dẫn rõ ràng cho người chơi.
   - **Bước 3 — Xác nhận OTP & Đặt mật khẩu mới (`rpc_confirm_password_reset`):**
     - Xác minh OTP + kiểm tra chuẩn mạnh của mật khẩu mới → cập nhật mật khẩu bcrypt phía server → hủy OTP đã dùng → **thu hồi toàn bộ JWT & Refresh Token cũ** trên mọi thiết bị khác để bảo vệ tài khoản.
   - **Cứu hộ không cần Email — Mã Khôi Phục 1 Lần (`Recovery Backup Code`):**
     - Trong **Cài Đặt → Tài Khoản** (và gợi ý chụp lại ngay sau khi đăng ký), người chơi có thể tạo **Mã Khôi Phục Khẩn Cấp** (`KVCT-XXXX-XXXX-XXXX`, lưu dạng băm trên server). Nếu quên cả mật khẩu lẫn mất quyền truy cập email, vẫn có thể dùng mã này tại màn hình *"Quên mật khẩu?"* để tự đặt lại mật khẩu mới 100% tự động.

3. **Không lưu mật khẩu hay mã băm tĩnh trong `PlayerPrefs`:**
   - Xóa hoàn toàn `KVCT_LAN_ACCOUNT_CUSTOM_ID` khỏi `PlayerPrefs` (chỉ dọn sạch key cũ khi migrate).
   - Lưu duy nhất **Nakama Refresh Token** (`KVCT_LAN_REFRESH_TOKEN`) + `SessionMode` + `AccountUsername` + `DeviceSessionNonce`.
   - Khi mở game: tự động gọi `POST /v2/account/session/refresh` lấy JWT mới và xoay Refresh Token mới. Nếu Refresh Token hết hạn/bị thu hồi (`401`) → thông báo rõ *"Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại"* (giữ sẵn tên tài khoản trên ô nhập, không tự động đăng nhập bằng mật khẩu lưu sẵn).

4. **Liên Kết Tài Khoản Khách (`LinkGuestToAccount`) — Nguyên tử, Gắn Email & Chống chiếm tài khoản:**
   - Form Liên Kết gồm: Tên tài khoản, **Email khôi phục**, Mật khẩu, Nhập lại mật khẩu.
   - Bước 1: Kiểm tra trống đồng thời cả `username` và `email` trên cả `users` và `COLLECTION_AUTH`.
   - Bước 2: Gọi `POST /v2/account/link/email` + `PUT /v2/account` (`username = normUser`).
   - Bước 3: Ghi `rpc_register_account_meta` (nếu lỗi → rollback `unlink/email` ngay, không bỏ dở nửa chừng).
   - Bước 4 (**Bắt buộc**): Gọi `POST /v2/account/unlink/device` với `KVCT_LAN_GUEST_DEVICE_ID` hiện tại **VÀ sinh GUID mới** cho `KVCT_LAN_GUEST_DEVICE_ID`! Sau khi đăng xuất, bấm *"Chơi Nhanh (Khách)"* sẽ tạo phiên Khách mới tinh, không bao giờ đăng nhập ngược vào tài khoản đã liên kết.
   - Bước 5: Sao chép nguyên tử 3 ô lưu từ Khách sang profile tài khoản mới (`SaveService.CopyAllSlotsToProfileAtomic`), dọn sạch 3 ô cục bộ của Khách, đẩy lên Cloud `slots_v2` xác nhận thành công rồi mới báo hoàn tất.

5. **Đăng Xuất & Quản Lý Tài Khoản Trong Cài Đặt (`Tài Khoản & Bảo Mật`):**
   - **Đăng xuất máy này (`LogoutToLoginScreen`) — Flush trước, Xóa sạch sau:**
     - **Pha 1 (tối đa 3 giây):** Gọi `SaveService.Save()` → đẩy bản lưu mới nhất lên Cloud (`PushCloudSlotsRoutine`) để không mất tiến trình vừa chơi. Nếu rớt mạng, hiện cảnh báo *"Chưa thể đồng bộ Đám Mây — bạn có muốn vẫn đăng xuất (dữ liệu vẫn lưu cục bộ trên máy này)?"* thay vì đăng xuất mù.
     - **Pha 2:** Gọi `POST /v2/session/logout` thu hồi JWT & Refresh Token phía Nakama.
     - **Pha 3:** Tăng `_sessionEpoch++`, hủy mọi coroutine mạng, xóa sạch token/cache/dữ liệu chat/BXH/bạn bè + gọi `GameplayEngine.Instance?.ResetSessionTransientState()`, xóa key phiên `PlayerPrefs`, reset profile về `null` và chuyển về `01_MainMenu`.
   - **Đăng xuất tất cả thiết bị khác (`rpc_logout_all_devices`):** Hữu ích khi người chơi lỡ đăng nhập máy công cộng/máy bạn — tăng `minSessionEpoch` trên server và thu hồi toàn bộ phiên cũ.
   - **Đổi Mật Khẩu & Gắn/Đổi Email Khôi Phục:** Yêu cầu xác minh mật khẩu hiện tại; đổi mật khẩu thành công tự động đá các phiên thiết bị khác.
   - **Hiển thị thông tin minh bạch:** Tên tài khoản, Email (che một phần `t***@gmail.com`), trạng thái Đám Mây (*"Đã đồng bộ lúc HH:mm · Bản #cloudSeq"*), nút **Đồng Bộ Ngay**.

6. **Chuẩn hóa Kiểm duyệt & Thông báo Lỗi Đăng Nhập / Đăng Ký Phía Backend (`server.mjs` + `khivanchitu.lua` + `RemakeOnlineService.cs`):**
   - **Hợp đồng lỗi chuẩn JSON (không đoán lỗi bằng `Contains("already")`):** Mọi endpoint/RPC đăng ký, đăng nhập, quên mật khẩu, liên kết khách, đổi mật khẩu trả về cấu trúc thống nhất `{ "ok": false, "code": "...", "field": "username|email|password|confirm|otp|general", "message": "...", "retryAfterSec": 0, "remainingAttempts": null }`.
   - **Kiểm duyệt Đăng Ký Không Hợp Lệ (đồng bộ 100% ở cả Backend Lua/Node lẫn Client C#):**
     | Mã lỗi (`code`) | Trường (`field`) | Điều kiện kiểm tra phía Backend | Thông báo trả về cho người chơi |
     |---|---|---|---|
     | `AUTH_USERNAME_EMPTY` | `username` | Rỗng hoặc chỉ khoảng trắng | *"Vui lòng nhập tên tài khoản."* |
     | `AUTH_USERNAME_LENGTH` | `username` | `< 4` hoặc `> 20` ký tự | *"Tên tài khoản phải dài từ 4 đến 20 ký tự."* |
     | `AUTH_USERNAME_INVALID_CHARS` | `username` | Ngoài `[a-z0-9_]` (có dấu, khoảng trắng, ký tự đặc biệt) | *"Tên tài khoản chỉ dùng chữ thường không dấu (a-z), số (0-9) và dấu gạch dưới (_)."* |
     | `AUTH_USERNAME_RESERVED` | `username` | Thuộc danh sách cấm (`admin`, `gm`, `mod`, `system`, `thiendao`...) | *"Tên tài khoản này thuộc danh xưng hệ thống, vui lòng chọn tên khác."* |
     | `AUTH_USERNAME_PROFANITY` | `username` | Trùng từ cấm (sau chuẩn hóa NFC & lọc ký tự ẩn `\u200B`) | *"Tên tài khoản chứa từ ngữ không phù hợp thuần phong mỹ tục."* |
     | `AUTH_USERNAME_TAKEN` (`409`) | `username` | Đã tồn tại trong Nakama `users` hoặc `COLLECTION_AUTH` | *"Tên tài khoản đã tồn tại! Hãy chọn tên khác hoặc chuyển sang tab Đăng Nhập."* |
     | `AUTH_EMAIL_EMPTY` | `email` | Rỗng khi đăng ký / liên kết | *"Vui lòng nhập Email để khôi phục khi quên mật khẩu."* |
     | `AUTH_EMAIL_INVALID` | `email` | Sai định dạng email hoặc dài `> 120` ký tự | *"Địa chỉ Email không hợp lệ (ví dụ: tenban@gmail.com)."* |
     | `AUTH_EMAIL_TAKEN` (`409`) | `email` | Email đã gắn cho tài khoản khác | *"Email này đã được đăng ký! Hãy dùng Email khác hoặc bấm Quên mật khẩu."* |
     | `AUTH_PASSWORD_EMPTY` | `password` | Rỗng | *"Vui lòng nhập mật khẩu."* |
     | `AUTH_PASSWORD_LENGTH` | `password` | `< 6` hoặc `> 64` ký tự | *"Mật khẩu phải dài từ 6 đến 64 ký tự."* |
     | `AUTH_PASSWORD_INVALID` | `password` | Chỉ khoảng trắng hoặc chứa ký tự điều khiển / xuống dòng | *"Mật khẩu không được chỉ gồm khoảng trắng hoặc ký tự điều khiển."* |
     | `AUTH_PASSWORD_TOO_WEAK` | `password` | Trùng username/email hoặc mật khẩu quá yếu (`123456`, `000000`, `password`, `qwerty`...) | *"Mật khẩu quá đơn giản (không trùng tên tài khoản hoặc dãy dễ đoán)."* |
     | `AUTH_PASSWORD_MISMATCH` | `confirm` | Nhập lại mật khẩu không khớp | *"Mật khẩu nhập lại không khớp."* |
     | `AUTH_OTP_INVALID` / `AUTH_OTP_EXPIRED` | `otp` | Sai mã OTP hoặc quá 10 phút / vượt 5 lần thử | *"Mã xác nhận không đúng hoặc đã hết hạn (10 phút). Còn X lần thử."* |
   - **Kiểm duyệt Đăng Nhập Sai & Khóa Chống Dò Mật Khẩu (Backend State + HTTP `401`/`403`/`429`):**
     - `AUTH_INVALID_CREDENTIALS` (`401`): *"Sai tên tài khoản/email hoặc mật khẩu. Vui lòng kiểm tra lại (lưu ý tắt bộ gõ Tiếng Việt / Caps Lock)."* *(Hỗ trợ tùy chọn tách riêng `AUTH_ACCOUNT_NOT_FOUND` vs `AUTH_WRONG_PASSWORD` + số lần thử còn lại theo lựa chọn của bạn.)*
     - `AUTH_RATE_LIMITED` (`429`, kèm `retryAfterSec`): Theo dõi số lần nhập sai theo **cả `CF-Connecting-IP` lẫn `username`/`email`** trên `server.mjs`/Nakama (không bị vượt qua bằng F5): sai 5 lần liên tiếp → tạm khóa lũy tiến (`60s` → `300s` → `900s`), trả thông báo *"Nhập sai quá nhiều lần. Vui lòng thử lại sau X giây."*
     - `AUTH_ACCOUNT_BANNED` (`403`): *"Tài khoản đang bị tạm khóa (Lý do: ...)."*
     - `AUTH_SESSION_EXPIRED` (`401` khi refresh): *"Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại."*
     - `AUTH_SERVER_UNREACHABLE` / `AUTH_SERVER_TIMEOUT` (`502`/`503`/`504`/mất mạng): Phân biệt rõ lỗi mạng/timeout với lỗi sai tài khoản (*"Máy chủ đang bận hoặc không phản hồi, vui lòng thử lại sau giây lát — dữ liệu của bạn không bị ảnh hưởng."*).
   - **Phản hồi UI Form rõ ràng (`MainMenuController.cs`, `RemakeDrawerViews.cs`):**
     - Highlight viền đỏ đúng ô lỗi dựa vào `field` (`username`/`email`/`password`/`confirm`/`otp`), giữ nguyên tên tài khoản/email đã gõ, chỉ xóa ô mật khẩu khi sai mật khẩu.
     - Khóa nút + đổi chữ *"Đang xác thực..."* khi đang gửi request để chống bấm đúp; hiện đếm ngược trực tiếp nếu đang bị `AUTH_RATE_LIMITED`.

7. **Ổn định phiên treo 24/7 & Chống văng khi rớt mạng (`SendAuthedRequestRoutine`):**
   - Gom mọi HTTP request cần Bearer JWT (RPC, BXH, Tài khoản, Kết bạn) qua một hàm trung tâm có khóa `_isRefreshingToken` (single-flight: nếu nhiều request cùng gặp `401`, chỉ 1 request gọi `/v2/account/session/refresh`, các request khác chờ rồi chạy lại với JWT mới).
   - **Không văng game khi rớt Wi-Fi / bảo trì 10 giây:** Khi gặp lỗi mạng/5xx, giữ người chơi tiếp tục chơi & lưu cục bộ atomic, hiện chấm trạng thái nhỏ *"Đang chờ kết nối lại để đồng bộ Đám Mây..."* và tự động đồng bộ bù ngay khi có mạng trở lại. Chỉ yêu cầu đăng nhập lại khi Refresh Token thực sự bị từ chối `401` (hết hạn hoặc bị thu hồi từ thiết bị khác).
   - Thêm cờ chống chồng lặp (`_isPushingCloud`, `_isPollingChat`, `_isSyncingScores`) cho các timer trong `Update()`.

8. **Trải nghiệm Đăng nhập trên Điện thoại (iPhone Safari / Android):**
   - Gắn `PromptTextInput` (`KhiVanWebBridge.openInput`) cho toàn bộ `TextField` ở Đăng nhập, Đăng ký (kèm Email), Quên mật khẩu (OTP), Liên kết Khách, Đổi mật khẩu và Đạo Hữu/DM.
   - Bổ sung tham số `isPassword` và `inputMode` (`email` / `numeric` cho OTP) cho `KhiVanWebBridge.openInput` để iOS mở đúng bàn phím Email / Số / Ẩn mật khẩu.
   - Bọc modal Đăng nhập / Đăng ký / Quên mật khẩu / Chọn nhân vật bằng `ScrollView` để không bị cắt nút trên màn hình nhỏ (iPhone SE / thanh địa chỉ Safari).

---

### 2.2 Kiến Trúc Hệ Thống Lưu Trữ Phòng Thủ 5 Lớp (Chống Mất Save / Hỏng File / Đè Save 2 Máy)

> [!WARNING]
> **6 nguyên nhân gây mất save phổ biến nhất ở game WebGL + Mobile Idle đã được khóa chặt trong thiết kế này:**
> 1. Trình duyệt/Safari xóa IndexedDB hoặc WebGL chưa kịp load IndexedDB xong đã lưu đè save rỗng lên Đám Mây (**Anti-Wipe + Boot Hydration Guard**).
> 2. Tắt tab/vuốt đóng Safari iPhone trước chu kỳ đồng bộ 18 giây (**`visibilitychange` + `pagehide` `keepalive` flush**).
> 3. Crash giữa lúc ghi file làm cắt cụt JSON (**Atomic `.tmp` → `.bak` → `.json` cho mọi thao tác ghi**).
> 4. Mở cùng 1 tài khoản trên 2 máy làm máy cũ đè mất tiến trình máy mới (**OCC `cloudSeq` + `deviceSessionNonce` + Popup Chọn Bản Lưu**).
> 5. Xóa nhân vật trên máy A nhưng máy B lại hồi sinh nhân vật đã xóa sau 18 giây (**Deletion Tombstones**).
> 6. Lỡ tay xóa nhầm nhân vật hoặc file save bị lỗi không có đường lui (**5 Bản Chụp Lăn Vòng trên Cloud + Thùng Rác 7 Ngày + Xuất File `.json`**).

1. **Lớp 1 — Schema v8 & Toàn Vẹn Dữ Liệu (`RemakeSaveData.cs` & `SaveService.cs`):**
   - Nâng `CurrentSchemaVersion = 8` (tự động migrate từ v7 không mất 1 điểm Tu Vi nào), bổ sung:
     - `public long saveRevision;` — tăng nghiêm ngặt `+1` sau mỗi lần `Save()` thành công (không lệ thuộc đồng hồ OS).
     - `public string ownerUserId;` — gắn mã chủ sở hữu, ngăn tuyệt đối nạp nhầm save của tài khoản khác hoặc save Khách cũ.
     - `public string integrityChecksum;` — chữ ký kiểm tra tính toàn vẹn cục bộ phát hiện file bị cắt cụt/hỏng byte (tự động fallback sang `.bak` hoặc Cloud khi sai checksum).
   - Thêm **Manifest trạng thái 3 ô (`slots_meta.json`)** cho mỗi profile chứa `slotDeletedAtMs[3]`, `slotDeletedRevision[3]`, `lastCloudSeq`, `lastDeviceLabel`.

2. **Lớp 2 — Ghi Atomic + WebGL Boot Hydration & Flush Khi Đóng Tab:**
   - Hợp nhất toàn bộ thao tác ghi đĩa qua `SaveService.WriteFileAtomic(path, json, keepBackup)` (dùng cho **cả `Save()` lẫn `ImportSlotJsonIfNewer()`**, xóa bỏ hoàn toàn `File.WriteAllText` trực tiếp ở dòng 260).
   - **WebGL Boot Hydration Guard (`WebGLPlatformBridge.jslib` + `GameBootstrap`):** Chờ `FS.syncfs(true)` hoàn tất trước khi `SaveService.Load()` đọc dữ liệu lần đầu; không bao giờ cho phép `PushCloudSlotsRoutine` chạy trước khi đã kéo `rpc_load_cloud_slots` lần đầu của phiên!
   - **Flush tức thì khi chuyển tab / đóng trình duyệt:** Đăng ký sự kiện JS `visibilitychange` (khi `hidden`) và `pagehide` → đồng bộ IndexedDB + bắn gói lưu cuối lên `/v2/rpc/rpc_save_cloud_slots` bằng `fetch(..., { keepalive: true })` để người chơi vuốt tắt Safari hay đóng tab Chrome vẫn giữ trọn tiến trình.
   - **Tải phòng thủ & Chuẩn hóa toàn diện trong `Migrate()`:** Tự fallback sang `.bak` khi file chính hỏng; từ chối ghi đè nếu `schemaVersion > CurrentSchemaVersion` (hiện thông báo cập nhật phiên bản); kẹp sạch `NaN`/`Infinity`/âm cho mọi trường tiền tệ, `realmIndex (0..8)`, `subStage (1..10)`, `loiPhatLevel (>= 1)`, `activeDifficulty/Act/Stage`, `equippedSwordLevels.Count >= 1`, `daoName` không rỗng.

3. **Lớp 3 — Cloud Storage `slots_v2` với Anti-Wipe & Xử Lý Xung Đột 2 Máy (OCC):**
   - **Định dạng `slots_v2` (tự động đọc fallback `slots_v1` cho tài khoản cũ):**
     ```json
     {
       "cloudSeq": 42,
       "activeSlot": 0,
       "updatedAtMs": 1796441391377,
       "lastDevice": "Safari iPhone",
       "lastSessionNonce": "sess_9f2a...",
       "slots": [
         { "rev": 19, "deletedAtMs": 0, "json": "..." },
         { "rev": 5,  "deletedAtMs": 1796440000000, "json": "" },
         { "rev": 0,  "deletedAtMs": 0, "json": "" }
       ]
     }
     ```
   - **Chặn Ghi Đè Rỗng (Anti-Wipe Guard phía Server):** Nếu ô `i` trên Cloud đang có nhân vật mà client gửi ô `i` rỗng **không có cờ xóa chủ động** (`deletedAtMs > 0` từ hành động bấm Xóa có xác nhận) → server **từ chối ghi (`CLOUD_EMPTY_OVERWRITE_BLOCKED`)** và trả bản Cloud để client phục hồi!
   - **Kiểm soát đồng thời lạc quan (OCC + 2-Device Conflict Resolution):**
     - Client gửi kèm `expectedCloudSeq` và `sessionNonce`. Nếu thiết bị khác đã đẩy bản mới hơn (`serverSeq > expectedCloudSeq`) → server trả `{ ok: false, code: "CLOUD_CONFLICT", serverSeq, serverDevice, serverSummary, ... }`.
     - **Xử lý thân thiện cho người chơi:** Dừng auto-push ngay lập tức và hiện **Popup So Sánh 2 Bản Lưu** (Cảnh giới, Ải, Lực chiến, Thời gian lưu, Tên thiết bị) với 2 lựa chọn rõ ràng: **"Tải bản mới từ Đám Mây (Khuyên dùng)"** hoặc **"Giữ bản trên máy này & Ghi đè Đám Mây"** (tự động lưu snapshot bản cũ trên Cloud trước khi ghi đè!).
   - **Giới hạn dung lượng & Whitelist `publicProfile`:** Chặn mỗi slot JSON `<= 64 KB`, kiểm tra giải mã JSON hợp lệ phía Lua; whitelist rõ từng trường công khai và lọc `<`/`>` trước khi ghi `permission_read = 2`.

4. **Lớp 4 — 5 Bản Chụp Lịch Sử Lăn Vòng + Thùng Rác Nhân Vật 7 Ngày + Xuất File `.json`:**
   - **5 Rolling Cloud Snapshots (`COLLECTION_CLOUD_HISTORY`):** Server tự động lưu tối đa 5 mốc sao lưu gần nhất (mỗi 30 phút 1 lần, trước khi xóa nhân vật, và trước mọi lần ghi đè xung đột). Người chơi có thể mở **Cài Đặt → Khôi Phục Bản Lưu** để xem thông tin 5 mốc và khôi phục bằng 1 chạm (Admin cũng xem/khôi phục giúp được từ `control-console.mjs`).
   - **Thùng Rác Nhân Vật 7 Ngày (Soft-Delete):** Khi xóa nhân vật ở `CharacterSelect`, ngoài việc ghi Deletion Tombstone để các máy khác không hồi sinh nhầm vào ô chính, server lưu bản sao nhân vật vào `deletedSlotsBackup` trong 7 ngày để người chơi tự bấm **"Khôi phục nhân vật đã xóa"** nếu lỡ tay.
   - **Xuất / Nhập File Sao Lưu Cục Bộ (`.json`):** Thêm nút **"Tải File Sao Lưu (.json)"** trong Cài Đặt (cực kỳ hữu ích cho người chơi Khách trước khi đổi máy hoặc dọn trình duyệt) + nhắc nhẹ ở chế độ Khách về rủi ro Safari xóa bộ nhớ sau 7 ngày.

5. **Lớp 5 — Chống Thao Túng Đồng Hồ & Đồng Bộ Đa Ô Sạch:**
   - `BackgroundCatchupService`: chỉ cập nhật `lastTickUtcTicks` theo chiều tăng đơn điệu (`nowTicks > lastTickUtcTicks`), ưu tiên mốc thời gian server `nk.time()` khi online, kẹp trần offline `<= 12h`.
   - 5 bộ reset ngày (`EnsureDaily*`): chuyển từ `!= todayKey` sang so sánh đơn điệu `todayKey > lastResetDay` (UTC YYYYMMDD từ server khi online).
   - Xóa sạch toàn bộ cache phiên tạm (`LastOfflineSummary`, `ActiveReforgePreview`, `FormationShieldHp`, `PendingAutoReveals`, `_isEnteringChallenge`) ở mọi lần đổi ô nhân vật, đổi tài khoản, đăng nhập hoặc đăng xuất.

---

## Đợt 3 — Vá P0/P1 Lỗi Logic Gameplay, Kinh Tế, Combat & Cân Bằng

1. **Chặn 6 lỗi Critical Gameplay:**
   - **Chặn dupe kiếm Lv.1:** `TryUnequipSword` yêu cầu `equippedSwordLevels.Count > 1` (và khóa nút tháo trên UI).
   - **Khóa đột phá quá cảnh giới 8 (`Độ Kiếp T10`):** Chặn độ kiếp/đột phá khi đạt Viên Mãn tối đa; kẹp `realmIndex` trong `0..8`.
   - **Sửa ải Boss `X-10` & Offline Catchup:** Đợt 1 của `X-10` dùng HP/Sát thương/Thưởng mức ải thường (chỉ nhân thưởng Boss khi `wasBoss == true`); giới hạn KPS offline, loại buff tạm x2 Tu Vi khỏi offline và đặt trần thảo dược offline.
   - **Chặn cày lại tầng Vạn Yêu Tháp vô hạn:** Thưởng mốc (`daoPoints`, `skillScrollCount`, `fairyDust`, `legacyTokens`, trứng) chỉ trao khi `ActiveChallengeFloor > save.demonTowerHighestFloor`.
   - **Sửa kinh tế Luyện Đan:** Hạ hoàn trả `TryRefinePillToLinhThach` xuống dưới giá luyện (tối đa `~0.83x`), mở khóa công thức dùng Thảo Dược Bậc 6 và đồng bộ giá phân rã Đan theo cảnh giới.
   - **Sửa Bí Cảnh 3 đợt & `HerbGarden`:** Đặt đủ 3 đợt cho `OreCavern` / `HerbGarden` và gọi `NotifyHerbGuardInvaderDefeated()` ngay trong `Die()` trước `OnMonsterKilled()`.
2. **Sửa kẹt trạng thái & lỗi Combat / Cân bằng (P0–P1):**
   - Gọi `NotifyArenaReady()` ở nhánh cùng scene trong `SwitchToArenaScene` (chống kẹt `_isEnteringChallenge`); chặn kỹ năng/vào phó bản khi `IsRespawning` hoặc `IsInTribulation`.
   - Thêm cờ `_challengeTransitionPending` chống AoE giết nhiều mục tiêu tràn sang ải thường / tầng Tháp kế tiếp.
   - Sửa thứ tự trừ Bùa Hộ Kiếm (tính tỷ lệ trước khi trừ); đổi Truyền Thừa dùng `ConsumeSwordsAtOrAboveLevel` tôn trọng khóa kiếm; giữ nguyên vé Bí Cảnh đã mua qua reset ngày (`Math.Max(3, ...)`).
   - Cân bằng lại máu Boss `X-10` (60s) & Boss Tháp (55s) về TTK mục tiêu 35–50s; sửa bit `bossFirstClearChoiceShownMask` ở ải `12-10`; gắn `reforgeStoneCount` hoặc đổi thưởng shop PvP sang `fairyDust`.
   - Giữ Auto-Battle khi bật Tĩnh Tọa (`afkDimMode`); sửa kỹ năng trừ khiên Boss 2 lần, Trận #1/#3 đánh trúng Boss, Horde áp dụng `armorMitigation`, `LifeLeech` không hút khi bị né, hủy `_pendingSkillVfx` khi đổi trạng thái.
   - Sửa sai lệch `q3_reach_t4`, % Đạo Vận đột phá, tooltip đan 2 tham số, điểm `van_yeu_thap` trên BXH (`r.score / 1000`), % Hộ Pháp đồng nhất 4 tầng, giới hạn Kho Trang Bị thống nhất theo `GetMaxInventorySlots()`, Lực Chiến không lạm phát ảo theo tốc bay kiếm, và giải phóng GPU `Material` trong `OnDestroy()`.

---

## Đợt 4 — Vá P0/P1/P2 Giao Diện PC → Tablet → Mobile & Xanh 100% Test

1. **Mobile Usability (P0):**
   - Cầu nối CSS `env(safe-area-inset-*)` trong `index.html` → Unity, áp dụng safe-area cho cả 4 UI controller và cộng `botPad` vào các cụm `position: absolute`.
   - Sửa `WebGLBridge_IsTouchBrowser` bằng `matchMedia("(pointer: coarse)")` để không nhận nhầm laptop Windows cảm ứng.
   - Sửa xoay ngang điện thoại (`844x390`) không bị khóa trong `mini-mode`; kiểm tra `!_isMiniMode` trước mọi inline `DisplayStyle.Flex`; thêm nút mở rộng/menu trên thanh Mini-Mode.
2. **Chống đè chồng & Nâng trải nghiệm chạm (P1):**
   - Tách Cụm Bát Quái khỏi 3 nút Chiến Đấu (ẩn/dịch cụm nút hành động khi mở dock); đẩy `.combat-ticker-stack` lên trên joystick/kho đồ.
   - Neo Toast `GrandTop` gọn trên cùng (`safeAreaTop + 6px`) khi có modal hoặc Mini-Mode, và chuyển `+Lực Chiến` vào `DrawerInline` khi đang mở modal.
   - Thay cơ chế `_modalBody.Clear()` mỗi `0.40s` bằng cập nhật số liệu tại chỗ (chỉ rebuild DOM khi version túi/trang bị thay đổi) để chạm, cuộn và xoay nhân vật 3D mượt tuyệt đối.
   - Nâng toàn bộ vùng chạm mobile lên tối thiểu `44x44px` (nút Auto Skill, `Cường`, Auto/Tĩnh, nút đóng `X`, Đạo Vận).
   - Đặt `enableRichText = false` cho mọi `Label` hiển thị dữ liệu từ người chơi/mạng.
3. **Đánh bóng P2 & Xanh 100% Test Tự Động:**
   - Sửa tương phản tiêu đề `StageRunSummary`, sửa `LiftForDarkSurface` không biến màu vàng thành đỏ thẫm, sửa cắt chữ (`Đột Phá`, `Khinh Công`, `Cổng Đăng Nhập Tiên Giới`), dời badge `F` khỏi chữ `Bay`, thêm `CapturePointer` + cảm ứng cho bản đồ Đạo Vận, rebuild `CormorantBoldSDF` với padding ≥ 6px.
   - Sửa 3 đường dẫn asset thiếu (`gp_btn_primary`, `stage_alchemy_cauldron`, `mat_calm_incense`), sửa `"btn-nav-swordpath"`, sửa `.text-title` ở `RemakeRevealOverlay`, tối ưu cache cho `RemakeUiMarquee`.
   - Sửa 2 EditMode test fail (`RemakeCoreTests.cs:104`, `RemakeRecoveryRegressionTests.cs:110`) → **97/97 Passed**, cô lập `localserver.test.mjs` sang `os.tmpdir()` + cổng tạm và bổ sung bộ unit/integration test mới cho **Auth (bcrypt/migrate/link-unlink/logout/refresh/dotted-username)** và **Storage (atomic/tombstone/OCC conflict/migration v7→v8)**.

---

---

## Đợt 5 — Chuẩn Người Chơi Khó Tính: UI Ergonomics, Lối Chơi QoL, Game Feel & Tự Phục Hồi Khi Gặp Lỗi

### 5.1 Thao Tác UI Không Ma Sát & Chống Bấm Nhầm
- **Xác nhận an toàn (Confirm Guard) cho hành động rủi ro cao:**
  - Xóa nhân vật (hiện rõ tên + cảnh giới nhân vật sắp xóa + nhắc có thể khôi phục trong Thùng Rác 7 ngày).
  - Phân rã trang bị phẩm `Địa`/`Thiên` chưa khóa hoặc Tẩy luyện khi đang có dòng hiếm chưa khóa.
  - Đăng xuất khi còn dữ liệu chưa đẩy lên Đám Mây.
- **Điều khiển PC chuẩn mực:** Hỗ trợ `ESC` đóng modal/popup theo đúng lớp trên cùng, `Tab`/`Enter` chuyển ô & gửi form Đăng nhập/Đăng ký/Quên mật khẩu/Chat, và **tắt hoàn toàn đọc phím `WASD/J/F/G/Space` khi con trỏ đang nằm trong `TextField`** (`RemakePlayerActionController.cs:543-578`).
- **Phản hồi tức thì (<50ms) & Chống bấm đúp:** Mọi nút gửi hành động/mạng đều khóa nhẹ trong lúc chờ + hiện trạng thái rõ; tách riêng âm thanh phản hồi **Thành công** vs **Không đủ điều kiện/Lỗi** (`PlayError` trầm nhẹ thay vì im lặng hoặc dùng chung tiếng `PlayClick`).
- **Số liệu sống động & dễ đọc:** Thanh HP/Tu Vi có chuyển tiếp mượt (thanh HP có **thanh trễ sáng "trailing bar"** tụt theo sau `0.35s`), số Lực Chiến / Linh Thạch chạy trượt êm khi tăng.

### 5.2 Lối Chơi, Cảm Giác Mạnh Lên & QoL Tôn Trọng Người Chơi
- **Auto-Battle nhường quyền mượt cho người chơi:** Khi bật Auto nhưng người chơi chủ động chạm Joystick hoặc nhấn WASD để né chiêu Boss → Auto tạm nhường điều khiển `1.8s` rồi mới tự tiếp quản mượt (không giật kéo nhân vật quay ngược vào vùng sát thương).
- **Minh bạch sức mạnh & So sánh trang bị trực quan:**
  - Hiển thị mũi tên **▲ Xanh (Tăng) / ▼ Đỏ (Giảm)** và nhãn `"MẠNH HƠN"` khi so trang bị trong túi với món đang mặc; luôn báo `Δ Lực Chiến` chính xác theo công thức đã sửa hết lạm phát ảo.
  - Giữ đúng tab/vị trí cuộn cũ khi người chơi bấm `Đi lấy →` rồi quay lại bảng trước.
- **Giảm thao tác lặp (Idle QoL):** Bổ sung nút **"Nhận Tất Cả"** ở Nhật Ký Tiên Lộ, Đồ Giám và Kho Lưu Trữ Tạm; cảnh báo tinh tế khi Kho Đồ đạt `>= 90%` sức chứa.

### 5.3 Nâng Cấp Game Feel ("Juice" Có Trọng Lượng, Không Gây Mỏi Mắt 24/7)
- **Damage Popups có đường cong Ease-Out + Pop-Scale (`InGameHudController.cs:2910-2969`):**
  - Nâng cấp từ trượt thẳng tuyến tính sang **nhảy nảy `EaseOutBack`** (`1.45 → 1.0`, Crit `1.75 → 1.08` trong `0.12s` đầu) kèm quỹ đạo vồng nhẹ; phân màu rõ 5 loại: **Thường (trắng ngà) / Chí mạng (vàng cam lớn) / Né ("Né!") / Hồi máu (xanh ngọc) / Khiên chặn (xanh lam)**.
  - Tăng pool từ `16 → 28` slot (zero GC) và ưu tiên giữ Crit không bị đòn thường ghi đè.
- **Phản hồi Trúng Đòn cho Người Chơi (Player Hurt Feedback):**
  - Thêm **viền đỏ mỏng góc màn hình (hurt vignette `0.28s`)** + rung nhẹ theo % HP mất + chớp thanh HP khi nhận sát thương nặng từ Boss/Tinh Anh.
- **Hit-Stop & Camera Trauma phân tầng hợp lý (`RemakeVfxPool.cs:564-575`):**
  - Thêm cooldown tối thiểu `0.22s` cho Hit-Stop để tránh khựng liên tục khi 6 phi kiếm crit trên bầy 80 quái; giữ Hit-Stop ngắn gọn, sắc nét theo 3 bậc: **Combo 3 (`0.035s`) · Phá khiên Boss (`0.055s`) · Kết liễu Boss (`0.08s`)**.
- **Âm thanh đa sắc & Haptic nhẹ trên Mobile (`RemakeAudioService.cs`, `WebGLPlatformBridge.jslib`):**
  - Biến thiên pitch `±6%` cho SFX đánh/nhặt đồ chống chai tai khi treo lâu; thêm tùy chọn bật/tắt **Rung xúc giác nhẹ (`12–35ms`)** khi phá khiên Boss, đột phá thành công, rèn kiếm thành công.
  - Toàn bộ rung/chớp/Hit-Stop tôn trọng nghiêm ngặt chế độ **"Giảm Chớp & Rung" (`ReduceFlash`)**, tự tắt ở Tĩnh Tọa (`afkDimMode`) và Mini-Mode.

### 5.4 Kịch Bản Tự Phục Hồi Khi Gặp Lỗi ("Nếu Gặp Lỗi Thì Game Xử Lý Ra Sao?")
| Tình huống sự cố | Cách game xử lý mượt mà (Không mất dữ liệu, không đứng hình) |
|---|---|
| **Rớt Wi-Fi / Chuyển 4G↔Wi-Fi / Server bảo trì 10s** | **Không văng game, không dừng combat.** Lưu cục bộ atomic + hiện thanh trạng thái nhỏ *"Ngoại tuyến · Đang lưu trên máy · Thử lại sau Xs"* kèm nút *"Thử lại ngay"*; tự động đẩy bù Cloud + Đạo Hiệu ngay khi mạng xanh trở lại. |
| **Timeout / Lỗi `5xx` khi bấm Đăng nhập, Mua đồ, Chat, BXH** | Mọi request đều có timeout cứng `5s–8s` + khối `finally` mở khóa nút chống kẹt *"Đang xử lý..."*. Hiện thông báo tiếng Việt rõ + mã ngắn (VD `[ERR_NET_TIMEOUT]`) + nút **"Thử lại"**. |
| **Hỏng/cắt cụt file save cục bộ hoặc Safari xóa cache** | Tự phục hồi theo chuỗi ưu tiên: `Primary .json` → `Backup .bak` → `Cloud slots_v2` → `Cloud Rolling Snapshot gần nhất`. Chặn ghi đè save rỗng lên Cloud (**Anti-Wipe**). |
| **Save từ phiên bản game mới hơn** | Khóa ghi đè để giữ nguyên vẹn dữ liệu, hiện bảng thông báo rõ *"Dữ liệu thuộc phiên bản mới hơn — bấm Tải lại trang (F5) để cập nhật"*. |
| **Mở cùng tài khoản trên 2 máy lệch tiến trình** | Dừng auto-push, chụp sẵn 1 bản snapshot an toàn trên Cloud, mở **Popup So Sánh 2 Bản Lưu** để người chơi tự chọn bản giữ lại. |
| **Kẹt nhân vật / kẹt phó bản / `Time.timeScale` lỗi** | Thêm nút **"Thoát Kẹt / Về Thành An Toàn"** trong **Cài Đặt → Hỗ Trợ** (đưa về tâm bản đồ, reset `_isEnteringChallenge`, đặt lại `Time.timeScale = 1f`, lưu an toàn). |
| **Lỗi ngoại lệ hiếm cần báo Admin** | Thêm nút **"Sao chép mã chẩn đoán"** trong Cài Đặt → Hỗ Trợ (xuất 1 dòng gọn gồm: phiên bản, scene, cảnh giới, `cloudSeq`, mã lỗi gần nhất — **tuyệt đối không kèm mật khẩu/token**). |

---

## Kế Hoạch Kiểm Thử & Bàn Giao Sau Khi Thực Thi
1. **Unit & Integration Tests:**
   - `node --test Tools/LocalServer/localserver.test.mjs` (cô lập hoàn toàn trong `os.tmpdir()`, kiểm thử path traversal, auth bcrypt + đăng nhập bằng username/email + legacy migration, đủ ma trận mã lỗi đăng ký/email không hợp lệ & đăng nhập sai + khóa `429` theo IP/username, luồng Quên mật khẩu OTP 6 số + Recovery Backup Code + thu hồi session cũ, guest unlink, chat announce guard, `slots_v2` Anti-Wipe + OCC conflict + 5 Rolling Cloud Backups + Soft-Delete Tombstones).
   - `unity command test run --mode EditMode` → đạt **100% Pass** (tất cả `97/97` test cũ + bộ test mới cho Auth profile ID có dấu `.`, Save v7→v8 Migration/Checksum/`.bak`, Anti-Dupe, Boss `X-10`, Offline catchup, Hit-Stop & Damage Popup easing, nút Thoát Kẹt).
2. **Kiểm thử thị giác & tương tác đa độ phân giải (Unity PlayMode, profile cô lập):**
   - Chụp & soi lại đủ 5 độ phân giải (`390x844`, `844x390`, `800x600`, `1600x900`, `420x250`) xác nhận `0` console error/warning, hết đè chồng, mọi nút mobile `>= 44px`, hết kẹt Mini-Mode, và kiểm tra mượt mà luồng kéo/chạm/xoay 3D/popup.
3. **Deploy an toàn (chỉ thực hiện khi bạn cho phép):**
   - Build WebGL Release vào `Builds/LocalWeb/` và chỉ restart server vào khung giờ bạn chọn (vì thay đổi `server.mjs` + `khivanchitu.lua` cần reload Node/Nakama một lần để kích hoạt bản vá bảo mật mới).
