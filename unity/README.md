# Bản thử giao diện Unity

Client Unity nói chuyện với **server có sẵn** (`npm start` hoặc bản Cloudflare) qua cùng giao thức WebSocket với `public/net.js`. Server vẫn quyết định luật; Unity chỉ vẽ và gửi ý định.

## Chạy thử trong Editor

1. Cài **Unity 6** (Unity Hub → Installs), thêm module **WebGL Build Support** nếu muốn build web.
2. Unity Hub → Add → chọn thư mục `unity/`. Lần mở đầu Unity tải gói (Newtonsoft JSON, uGUI) và tự sinh `Library/`.
3. Trong WSL: `BOT_DELAY=5 npm start` (server ở `ws://localhost:3000`).
4. Bấm **Play** (scene trống là đủ — `Client.cs` tự dựng camera, bàn, giao diện). Tạo phòng → `+ Bot` → Bắt đầu.

## Build web

Menu **Citadels → Build WebGL → public/unity** → mở http://localhost:3000/unity/. Bản build **được commit** (khoảng 9MB) — push `main-cloudflare` là lên https://citadels-online.manhhung20033004.workers.dev/unity/.

Máy hiện tại: Unity 6000.3.30f1 + WebGL ở `D:\Unity\Editor`, build từ bản chép ở `D:\Unity\citadels-build\unity` (Unity chạy không ổn với project trên `\\wsl.localhost`):

```powershell
robocopy \\wsl.localhost\Ubuntu-24.04\home\hungnm12\game\unity D:\Unity\citadels-build\unity /E /XD Library Temp Logs obj UserSettings
D:\Unity\Editor\6000.3.30f1\Editor\Unity.exe -batchmode -quit -nographics -projectPath D:\Unity\citadels-build\unity -buildTarget WebGL -executeMethod CitadelsBuild.Build -logFile D:\Unity\citadels-build\build.log
robocopy D:\Unity\citadels-build\public\unity \\wsl.localhost\Ubuntu-24.04\home\hungnm12\game\public\unity /MIR
```

## Có gì / chưa có gì

| Có | Chưa có (vẫn chơi ở bản web) |
|---|---|
| Trang chủ, phòng chờ, thêm bot, bắt đầu | Chat, thoại, âm thanh, tuỳ chọn phòng |
| Bàn 3D xoay được, khu đất + công trình theo màu, xu vàng, vương miện | Mẫu nhà chi tiết như `city3d.js` (đang là khối cơ bản) |
| Chọn nhân vật, lấy vàng / rút bài, giữ lá, xây, thu thuế, kết thúc lượt | Kỹ năng nhiều bước (Pháp sư, Lãnh chúa, Thẩm phán…) và công trình tím có thao tác — hết giờ thì server tự xử lý |
| Kỹ năng 1 mục tiêu: Sát thủ, Kẻ trộm, Phù thuỷ, Hoàng đế | Nhật ký đầy đủ, xem thành phố người khác |
| Song ngữ VI/EN, đồng hồ lượt, tự nối lại khi mất mạng | |

## File

- `Assets/Scripts/Client.cs` — kết nối, trạng thái, toàn bộ màn hình (vẽ lại mỗi lần nhận `state`).
- `Assets/Scripts/Table.cs` — cảnh 3D. `Ui.cs` — dựng uGUI bằng code. `Net.cs` + `Plugins/WebGL/CitadelsSocket.jslib` — WebSocket (Editor / WebGL).
- `Assets/Editor/CitadelsBuild.cs` — thiết lập project + menu build.
- Font Be Vietnam Pro (SIL OFL, `Assets/Resources/Fonts/OFL.txt`).
