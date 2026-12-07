# Khí Vận Chi Tử — Commercial Remake

**Idle RPG tu tiên 3D kết hợp ngự kiếm, ghép phi kiếm, luyện đan, đột phá thiên kiếp và luận kiếm đối kháng — xây dựng trên Unity 6.3 LTS (6000.6.4f1), UI Toolkit và máy chủ Nakama + PostgreSQL.**

**Nền tảng hỗ trợ:** WebGL (PC 16:9 · Mobile Safari / Chrome 9:16 · Taskbar Mini-Mode), Android & Windows PC.

[Tính năng hiện tại](#tính-năng-hiện-tại) · [Kiến trúc & Đa Scene](#kiến-trúc--đa-scene) · [Máy chủ Nakama](#máy-chủ-online-nakama--postgresql) · [Cài đặt & Git LFS](#cài-đặt-trên-máy-mới-git-lfs) · [Kiểm thử](#kiểm-thử-tự-động) · [Báo lỗi](#báo-lỗi)

---

## Tính năng hiện tại

### 1. Chiến đấu Phi Kiếm, Ngự Kiếm & 4 Đại Chiêu Thức
- **Đàn phi kiếm 3D tự động:** Phi kiếm xoay đều quanh nhân vật, tự động truy kích mục tiêu kết hợp cơ chế AI né chướng ngại vật / giữ cự ly.
- **Ngự Kiếm phi hành:** Mở khóa từ Trúc Cơ, cho phép cưỡi kiếm lướt nhanh và xuyên giáp quái Tinh Anh (*Thạch Giáp*).
- **4 Đại Chiêu Thức** mở khóa & nâng cấp theo cảnh giới bằng tàn quyển:
  1. **Cửu Tiêu Lôi Phạt** — giáng thiên lôi diện rộng.
  2. **Âm Dương Luân Chuyển** — công kích kết hợp hồi phục khí huyết.
  3. **Vạn Kiếm Quy Tông** — triệu hồi kiếm trận trút mưa phi kiếm.
  4. **Phiên Thiên Ấn Chưởng** — giáng chưởng ấn 3D uy lực lớn.
- **Điều khiển & Góc nhìn linh hoạt:** Chuyển đổi mượt giữa góc nhìn trên cao (top-down) và **góc nhìn 360° sau lưng** (xoay tự do, lướt khinh công, trảm kích thủ công). Tự động khóa xoay góc nhìn xuống trong lúc **Đột Phá / Bế Quan / Thiền Định** để giữ trọn trạng thái nhập định.

### 2. Tu Luyện, Đột Phá Đại Cảnh Giới & Thiên Kiếp 15 Giây
- **Lộ trình tu tiên dài hạn:** Cân bằng theo mục tiêu 30 ngày (720 giờ) đạt **Đại Thừa** (Luyện Khí → Trúc Cơ → Kết Đan → Nguyên Anh → Hóa Thần → Luyện Hư → Hợp Thể → Đại Thừa).
- **Độ Kiếp 15 giây:** Khi đột phá đại cảnh giới, nhân vật bế quan đón **9 đạo Thiên Lôi** đánh xuống theo tiến trình.
- **Cơ chế xác suất & Trấn Tâm:** Dùng Đan Đột Phá (5 phẩm chất) + Điểm Đốn Ngộ + **Hộ Pháp** từ Đạo Hữu để tăng tỷ lệ thành công; thất bại tổn thất Tu Vi theo bậc (-50% / -75% / -100% tiểu cảnh) kèm cơ chế Trấn Tâm reset sau 24 giờ.

### 3. Kiếm Lộ, Luyện Đan, Cây Đạo Vận & 6 Đại Trận Pháp
- **Kiếm Lộ:** Săn kiếm rơi từ quái, sắp xếp bàn kiếm xuất trận, kéo-thả hoặc ghép nhanh nâng bậc phi kiếm với cơ chế bảo hiểm Pity.
- **Luyện Đan thời gian thực:** Chế tác chuyên biệt **Đan Đột Phá** với thanh khai lò đếm ngược trực tiếp, phân 5 phẩm chất Đan và cấp bậc **Đan Sư** riêng.
- **Cây Kỹ Năng Đạo Vận:** 4 nhánh thiên phú (*Đạo Tâm*, *Kiếm Đạo*, *Thể Phách* — đã tích hợp 6 chỉ số Luyện Thể, *Tài Lộc / Bách Nghệ*), hỗ trợ nâng nhanh nhiều cấp.
- **6 Đại Trận Pháp 3D:** Mở khóa theo tầng cảnh giới, kích hoạt Trận Chính & Trận Phụ với vòng trận pháp 3D xoay ngược chiều dưới chân nhân vật.

### 4. Trang Bị RPG, Linh Thú, Đồ Giám & Nhật Ký
- **Kho Đồ 2 trang (40 ô) & Hòm thư tràn đồ:** Tách biệt rạch ròi Kho Kiếm và Kho Trang Bị, hỗ trợ khóa vật phẩm và phân rã lọc hàng loạt.
- **Cường Hóa & Tẩy Luyện:** Nâng cấp ô trang bị tăng **Lực Chiến** tức thì; tẩy luyện lại dòng phụ bằng **Bột Tiên** có khóa tối đa 2 dòng ưng ý.
- **Trân Bảo Các:** Cửa hàng tiêu thụ Linh Thạch & Cơ Duyên (đã bỏ hoàn toàn cửa hàng thuốc cũ).
- **5 Linh Thú Đồng Hành:** Mở khóa, ấp trứng và đổi xuất chiến trực tiếp (*Thanh Loan Tiên Hạc*, *Bạch Hồ Linh Thú*, *Huyền Quy Hộ Đạo*, *Cửu Tiêu Lôi Linh*…).
- **Đồ Giám Vạn Giới & Nhật Ký Tiên Đồ:** Theo dõi tiến độ sưu tập, thành tựu, kỳ ngộ và mốc thưởng hành trình.

### 5. Đa Vùng Đất, Boss X-10, Vạn Yêu Tháp & Thái Hư Bí Cảnh
- **3 Vùng Đất ban ngày tươi sáng:** *Thảo Nguyên Thanh Vân* (Act 1), *Hoang Mạc Nắng Vàng* (Act 2), *Ngọc Sơn Tiên Cảnh* (Act 3) cùng hệ thống Vực – Ải – Độ Khó.
- **Thủ Lĩnh Boss Ải X-10:** Tích hợp **Khiên Hộ Thể**, phân pha sát thương chống dồn dame tức thì và giữ cự ly giao chiến hợp lý.
- **Vạn Yêu Tháp (100 tầng):** Leo tháp tuyến tính nhiều đợt quái kèm chế độ tự động leo.
- **3 Thái Hư Bí Cảnh:** *Kiếm Mộ Cổ* (săn kiếm), *Linh Dược Viên* (săn thảo dược luyện đan), *Cổ Khoáng Động* (săn quặng cường hóa) với đường cầu dẫn hướng mở phong ấn từng chặng.

### 6. Luận Kiếm Đài 3D (PvP) & Cộng Đồng Online
- **Luận Kiếm Đài 3D:** Đấu trường đối kháng theo lượt 3D riêng biệt; khi 2 người chơi chấp nhận tỷ thí, máy chủ Nakama cấp chung `sharedSeed` để mô phỏng trận đấu đồng nhất.
- **Đạo Hữu & Hộ Pháp:** Kết bạn 2 chiều, kiểm tra trạng thái online, gửi lời mời Tỷ Thí và **Hộ Pháp Đột Phá** cho nhau.
- **Chat Thế Giới & Nhắn Riêng (DM):** Nhập tiếng Việt trực tiếp (hỗ trợ IME trên WebGL), kiểm soát cooldown chống spam và bộ lọc ngôn từ đồng bộ C# ↔ Lua.
- **5 Bảng Xếp Hạng Authoritative:** *Lực Chiến*, *Thiên Kiêu*, *Vạn Yêu Tháp*, *Trảm Yêu*, *Đan Tông* (chỉ máy chủ xác thực mới được ghi điểm).
- **Giftcode trên Server:** Xác thực nhận 1 lần duy nhất theo tài khoản bằng OCC nguyên tử.

### 7. Âm Thanh Studio & Giao Diện UI Toolkit Đa Chế Độ
- **68 lời thoại tiếng Việt chuẩn phòng thu** (34 Nữ · 34 Nam) với cơ chế **Fisher-Yates shuffle bag** cho thoại nhàn rỗi và luân phiên 2 biến thể thoại chiêu thức để tránh lặp nhàm chán.
- **Hệ sinh thái âm thanh đầy đủ:** 9 vòng lặp ambience stereo theo từng vùng đất/bí cảnh, 17 hiệu ứng quái/Boss, SFX Khiên Boss & lời mời PvP; giữ nguyên **âm thanh kiếm thu âm gốc** (`sword.mp3`, `mergesword.mp3`) và **âm thanh Thiên Lôi gốc** (`LoiPhat.mp3`) kèm cooldown chống mỏi tai và giảm âm theo mật độ quái đông.
- **Bộ trộn 5 thanh âm lượng độc lập:** Tổng, Nhạc nền, Môi trường, Giọng nói, Hiệu ứng + công tắc **Giảm âm chiến đấu AFK**.
- **UI Toolkit (`UXML` + `USS` + `Painter2D`):** Hỗ trợ chuyển trực tiếp **Giao diện Sáng / Tối**, 2 cụm nút tròn gập/mở độc lập, **3 bố cục** (Mobile 9:16, Web PC 16:9, Taskbar Mini-Mode), hiển thị FPS và cài đặt đồ họa 3D (*Thấp / Trung / Cao*, Render Scale, Bóng đổ, Giới hạn FPS, Chế độ Tĩnh Tọa tiết kiệm pin tối ưu cho iPhone Safari WebGL).

---

## Kiến trúc & Đa Scene

Toàn bộ mã nguồn và tài nguyên bản Remake nằm trong `Assets/_Game/`. Tại một thời điểm chỉ tải đúng 1 World Scene cùng lớp HUD phủ:

| Nhóm | Scene (`Assets/_Game/Scenes/`) | Vai trò |
| :--- | :--- | :--- |
| **Khởi động & Menu** | `00_Boot.unity`, `01_MainMenu.unity`, `01b_CharacterSelect.unity` | Khởi tạo dịch vụ, chọn/tạo 3 ô nhân vật Nam/Nữ |
| **3 Vùng Đất Chính** | `02_World_Act1_Meadow.unity`, `03_World_Act2_Wasteland.unity`, `04_World_Act3_JadePeaks.unity` | Thảo Nguyên, Hoang Mạc, Ngọc Sơn & Boss X-10 |
| **Tháp & Bí Cảnh** | `05_World_DemonTower.unity`, `06_World_Secret_SwordTomb.unity`, `07_World_Secret_HerbGarden.unity`, `08_World_Secret_OreCavern.unity` | Vạn Yêu Tháp & 3 Thái Hư Bí Cảnh tuyến tính |
| **PvP & HUD Phủ** | `09_World_PvpArena.unity`, `99_UI_Overlay.unity` | Đấu trường Luận Kiếm Đài 3D & UI Toolkit HUD dùng chung |

---

## Máy chủ Online (Nakama + PostgreSQL)

Hệ thống backend nằm trong `Tools/LocalServer/`, chạy hoàn toàn khép kín sau lớp cổng Node.js:

```text
Unity Client (WebGL / Editor / Mobile)
   │  HTTPS / HTTP (:8080 hoặc Cloudflare Tunnel)
   ▼
Node.js Gateway & Reverse Proxy (server.mjs + auth-gateway.mjs)
   │  • Phục vụ WebGL (/game/), bảo mật CSP/CORS, Rate Limiter O(1)
   │  • Cổng xác thực /api/auth/* (Đăng ký, Đăng nhập, OTP, Liên kết Khách, Thu hồi JWT)
   │  • Chặn truy cập trực tiếp /v2/storage & /v2/rpc/rpc_internal_*
   ▼ Loopback 127.0.0.1:7350
Nakama Server v3.42.0 (nakama-modules/khivanchitu.lua — 38 RPC + 5 BXH)
   │  • Cloud Save 5 lớp (slots_v2 OCC, chống xóa trắng, 5 snapshot luân phiên, thùng rác 7 ngày)
   │  • Đạo Hiệu duy nhất, Chat/DM/Hộ Pháp/PvP Seed, Giftcode server-authoritative
   ▼ Loopback 127.0.0.1:55432
PostgreSQL (Embedded trên Windows / External trên Linux VPS & Pterodactyl)
```

---

## Cài đặt trên máy mới (Git LFS)

### 1. Clone đầy đủ mã nguồn & tài nguyên (bắt buộc có Git LFS)

Ảnh `.png`, âm thanh `.wav`/`.mp3`, model `.fbx` và font `.ttf` được quản lý qua **Git LFS**. Hãy cài sẵn **Git**, **Git LFS** và chạy đúng các lệnh sau:

```powershell
git lfs install
git clone https://github.com/tungvu373/KhiVanChiTu.git
cd KhiVanChiTu
git lfs pull
```

> **Lưu ý:**
> - Nếu muốn phát triển tiếp trên nhánh phát hành Android/Remake, chạy thêm `git switch codex/android-release` rồi `git lfs pull`.
> - Khi clone về máy mới sẽ có **100% source game và source server**, nhưng **không kèm dữ liệu database người chơi** (tài khoản/save/BXH nằm ngoài Git tại `%LOCALAPPDATA%\KhiVanChiTu\LocalServer\`) và không kèm thư mục `Builds/`.

### 2. Mở dự án trong Unity

1. Cài **Unity Editor `6000.6.4f1`** qua Unity Hub.
2. Chọn **Add project from disk** trỏ vào thư mục `KhiVanChiTu`.
3. Mở scene khởi động `Assets/_Game/Scenes/00_Boot.unity` và nhấn **Play** để trải nghiệm đầy đủ trong Editor.

### 3. Chạy máy chủ Nakama & Build WebGL

1. Cài **Node.js 22+**.
2. Chạy `Tools/LocalServer/Open-ServerConsole.bat` (hoặc `Install-DesktopApp.bat`) để mở bảng điều khiển tại `http://khivan.localhost:9090/` — lần đầu sẽ tự cài gói npm và tải binary `nakama` + `cloudflared` về `%LOCALAPPDATA%\KhiVanChiTu\LocalServer\`.
3. Trong Unity Editor, chọn menu **`KhiVan > Remake > Build Local WebGL (Builds/LocalWeb)`** để xuất bản web, sau đó mở trình duyệt tại `http://127.0.0.1:8080/game/` (hoặc URL LAN/Public trên Console).

Chi tiết vận hành máy chủ xem tại [Tools/LocalServer/README.md](Tools/LocalServer/README.md) và hướng dẫn cộng tác PC tại [HUONG_DAN_CONG_TAC.md](HUONG_DAN_CONG_TAC.md).

---

## Kiểm thử tự động

- **Unity EditMode Tests (173 bài test):** Mở **Window > General > Test Runner > EditMode** (hoặc chạy qua Unity CLI `unity command test run --mode EditMode`) để kiểm tra toàn bộ combat, kinh tế, đột phá, âm thanh, UI và WebGL resilience.
- **Backend LocalServer + Nakama E2E Tests (7 bài test):**
  ```powershell
  node --test Tools/LocalServer/localserver.test.mjs
  ```

---

## Tài liệu tham khảo

- [Kiến trúc Remake & Đa Scene](Docs/REMAKE_ARCHITECTURE_AND_MULTISCENE.md)
- [Hướng dẫn Máy chủ Local / Public & Nakama](Tools/LocalServer/README.md)
- [Hướng dẫn cộng tác nhánh PC](HUONG_DAN_CONG_TAC.md)

---

## Báo lỗi

Tạo [GitHub Issue](https://github.com/tungvu373/KhiVanChiTu/issues) kèm:

```text
Phiên bản build / commit:
Nền tảng & thiết bị (WebGL PC / iPhone Safari / Android / Editor):
Bước tái hiện:
Kết quả mong đợi / thực tế:
Ảnh hoặc log lỗi (nếu có):
```

*(Không đính kèm mật khẩu, JWT token, `keys.json` hoặc thông tin tài khoản cá nhân vào Issue.)*
