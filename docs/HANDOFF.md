# Bàn giao — Citadels Online (2026-12-18)

Viết cho model / agent tiếp quản dự án. Đọc theo thứ tự: `CLAUDE.md` (kiến trúc, lệnh, quy ước) → file này → `docs/PROGRESS.md` (lịch sử chi tiết, mục 33–44 là phiên gần nhất) → `unity/README.md` (thao tác Unity).

## 1. Trạng thái hiện tại

- Nhánh làm việc: **`main-cloudflare`** (không dùng `main`). Các thay đổi đã được test và push; giữ `optimize.md` đồng bộ với các mục đã hoàn tất.
- Bản đang chạy: https://citadels-online.manhhung20033004.workers.dev/. Push `main-cloudflare` thì Cloudflare tự build và deploy, mất khoảng 2–4 phút.
- Test: `node --test test/*.test.js && node server/simulate.js` → 65 test + 1.400 ván bot mô phỏng, tất cả pass.
- Client là Unity 6 WebGL (`unity/`), build release hiện ở `public/Build/` dùng Brotli + Disk Size LTO. Bản mới: `public.wasm.br` 5.532.453 byte, `public.data.br` 2.039.124 byte.
- OPT-1.1 (nhãn ghế/raycast), OPT-1.3 (uGUI Outline/Shadow) và OPT-5.2 (build release LTO) đã xong. Unity recompile / Play Mode pass; raycast tới công trình mẫu hoạt động; OPT-1.3 giảm `Outline` + `Shadow` trong mẫu Play Mode từ 69 xuống 33. Local Brotli response có `Content-Encoding: br`, WASM có `Content-Type: application/wasm`. Browser tích hợp không hỗ trợ WebGL nên chưa có E2E trình duyệt.
- Đã làm xong (chi tiết ở PROGRESS):
  - 6 công trình tím 2016; ngày–đêm, nhạc, âm thanh; thoại WebRTC; biểu cảm nhanh;
  - link mời + QR; danh sách bàn; giữ bàn khi F5; khoá bàn / mật khẩu / bàn riêng tư;
  - bố cục điện thoại; màn kết thúc ván (bục avatar đầu thú);
  - thanh thứ tự nhân vật (`CastBar`), lý do không xây được + bài Gián điệp, nhật ký phân màu & lọc;
  - tuỳ chọn thời gian mỗi lượt (`turnTime`), độ khó bot (`botDifficulty`: `normal`/`hard`), chế độ khán giả (`spectate`).

## 2. Việc nên làm tiếp

| # | Việc | Ghi chú |
|---|---|---|
| 1 | Tiếp tục danh sách trong `optimize.md` (bắt đầu OPT-2.1) | OPT-1.3 đã xong; build Brotli mới tăng khoảng 6 KB tổng |
| 2 | Chưa soi màn phòng chờ của người **không phải** chủ phòng & khán giả | Code đã có: nút gạt chỉ để xem, dòng "Chờ chủ phòng bắt đầu…" / "Đang xem phòng chờ…" |
| 3 | Chưa thử trên thiết bị thật, nhất là Safari iOS | Cần người dùng thử trên iPhone (Safari) và Android (Chrome) |
| 4 | Câu hỏi luật đang treo: Kho vũ khí có được phá công trình trong thành phố đã hoàn thành không | Dòng `armoryOk` trong `server/game.js`. **Hỏi người dùng**, đừng tự quyết |
| 5 | Tính năng nâng cao: chọn mục tiêu trực tiếp trên bàn 3D, bảng xếp hạng, gợi ý cho người mới | Chỉ làm khi người dùng chọn |

## 3. Quy trình làm việc đã kiểm chứng (máy Windows + WSL)

1. **Sửa code** trong repo WSL `\\wsl.localhost\Ubuntu-24.04\home\hungnm12\game`.
2. **Chép sang bản Unity ở ổ D** (Unity không chạy được trên đường dẫn WSL). Chạy trong **PowerShell**; mã trả về 1 là thành công. Gọi robocopy từ Git Bash sẽ báo lỗi mã 16:
   ```powershell
   robocopy "\\wsl.localhost\Ubuntu-24.04\home\hungnm12\game\unity\Assets\Scripts" "D:\Unity\citadels-build\unity\Assets\Scripts" Client.cs Ui.cs /NJH /NJS /NP
   ```
   File mới (ảnh, .cs): chép sang D rồi chạy `script eval "UnityEditor.AssetDatabase.Refresh(); return 1;"`. Sau đó chép **ngược** các file `.meta` mà Unity sinh ra về repo, rồi commit cả `.meta`.
3. **Biên dịch** (Editor đang mở):
   ```bash
   U="$LOCALAPPDATA/Unity/bin/unity.exe"; P="D:/Unity/citadels-build/unity"
   "$U" command --project-path $P script recompile        # trả về id → gọi script recompile_status --id <id> tới khi "completed"
   "$U" command --project-path $P console status --format json   # consoleErrors phải bằng 0
   ```
4. **Soi giao diện** trong Play Mode (cần server ở cổng 3000):
   - Vào Play Mode: `editor.playmode start`.
   - Tạo phòng: `script run --file AgentScripts/Dev.cs --entry Dev.Create`.
   - Gửi sự kiện: `Dev.Emit --args '["addBot", ""]'`, hoặc `'["setOption", "{\"castMode\":\"custom\"}"]'`.
   - Đổi cỡ màn: `script eval "UnityEditor.PlayModeWindow.SetCustomRenderingResolution(390, 844, \"Phone\"); return 1;"`.
   - Chụp: `capture game_view --output-path x.png`. Ảnh luôn bị kéo về 1280×720, nên chỉ dùng để xem bố cục, không đo tỉ lệ.
   - Muốn mở một trạng thái riêng của `Client` (ví dụ `avatarPick`): dùng reflection trong `script eval`, rồi gọi `Render`.
5. **Build WebGL** (khoảng 5 phút):
   ```bash
   "$U" command --project-path $P editor.playmode stop
   "$U" command --project-path $P script eval "CitadelsBuild.Build(); return 1;" --detach --timeout 120
   ```
   Cách biết build xong: chạy nền một vòng lặp chờ `D:/Unity/citadels-build/public/Build/public.wasm.br` mới hơn 5 phút **và** không còn tiến trình `bee_backend` / `clang` (`tasklist`). Sau đó chạy trong PowerShell:
   ```powershell
   robocopy "D:\Unity\citadels-build\public" "\\wsl.localhost\Ubuntu-24.04\home\hungnm12\game\public" /MIR
   ```
6. **Server ở máy**: `wsl -d Ubuntu-24.04 -- bash -lc "cd ~/game && BOT_DELAY=800 exec node server/index.js"` (chạy nền).
   - Sửa `server/*.js` thì phải dừng tác vụ nền rồi chạy lại.
   - Đừng dùng `pkill -f 'node server/index.js'` bên trong chính lệnh `bash -lc`: chuỗi tìm khớp luôn tiến trình bash đó nên nó tự giết mình.
7. **Test e2e** bằng Edge headless, chạy bằng Node 24 của Windows từ Git Bash:
   - `node scripts/e2e/unity-e2e.mjs http://localhost:3000/ <thư mục ảnh> [phone]`: tạo bàn → thêm 3 bot → Bắt đầu, chụp 5–8 ảnh. Toạ độ bấm tính cho cửa sổ 1280×720 và ghi trong file; đổi bố cục thì phải sửa lại toạ độ.
   - `node scripts/e2e/sizes.mjs <url> <thư mục ảnh>`: chụp trang đầu ở 5 cỡ màn, **mỗi cỡ tải lại trang** với DPR 2. Nếu đổi cỡ giữa chừng thì `Compact` sai, vì DPR của canvas đã chốt lúc tải trang.
   - **Trước mỗi lần chạy** xoá `%TEMP%/claude-edge-unity`, vì client nhớ bàn cũ.
   - **Sau mỗi lần chạy** tắt Edge headless còn sót (máy người dùng bị lag): `Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | ? { $_.CommandLine -match 'headless|remote-debugging' } | % { Stop-Process -Id $_.ProcessId -Force }`.
   - Mỗi bước giới hạn thời gian ngắn (15–30 giây, cả lượt chạy ≤ 150 giây).
8. **Test + commit + deploy**:
   ```powershell
   wsl -d Ubuntu-24.04 -- bash -lc "cd ~/game && npm test"
   wsl -d Ubuntu-24.04 -- bash -lc "cd ~/game && git add ... && git commit -F - <<'EOF' ... EOF && git push -q origin main-cloudflare"
   ```
   Kiểm deploy xong bằng cách so số byte tải về của `/Build/public.wasm.br` (hoặc `.data.br`) trên trang thật với file ở `D:\Unity\citadels-build\public\Build` (`curl -s -o /dev/null -w "%{size_download}" -H "Accept-Encoding: br" <url>`). Sau đó chạy lại e2e trên trang thật.
   - Cập nhật `CHANGELOG.md` (mục `[Unreleased]`) và thêm một mục mới cuối danh sách "Đã làm" trong `docs/PROGRESS.md`.
   - Message commit kết thúc bằng dòng `Co-Authored-By` theo quy định của harness.

## 4. Bẫy đã gặp (đọc trước khi sửa UI Unity)

- **Kích thước canvas**:
  - `Client.W` / `H` tính thẳng từ `Screen` + tham chiếu CanvasScaler (khớp 0,5) trong `Fit()`. Đừng quay lại đọc `canvas.rect`: rect chỉ cập nhật khi vẽ khung, mà web vẽ thưa khi đứng yên.
  - Khung mới phải co theo `W` / `H`, và mép trên không được che thanh nút góc phải (cao khoảng 64px). Xem `Home()` / `Lobby()`: `ph = min(..., H - 88)`, độ lệch tâm `min(-20, H/2 - 76 - ph/2)`.
- **Layout uGUI**:
  - `Ui.Column` có `childForceExpandWidth = false` → con không có `Size(w, h)` sẽ rộng 0. Muốn vùng giãn hết phần còn lại thì dùng `Flex(col)` (`LayoutElement` flexible 1/1).
  - Mỗi object chỉ gọi `.Size()` **một lần**: hàm này thêm `LayoutElement`.
  - Vùng cuộn: `Ui.Scroll(area, out sr)`; con bên trong tự giãn hết bề ngang.
- **Chữ**: nút hẹp quá thì Unity đẩy cả chữ (kể cả một ký tự như ×) xuống dòng 2, trông như bị lệch. Font Be Vietnam Pro không có ♛ ★ ● ▸ ▲ — dùng chữ thay.
- **Bấm xuyên**: click nổi bọt lên object cha. Popup có lớp tối bấm-để-đóng thì phải gắn một `Button` rỗng lên khung để chặn (xem `AvatarPicker()`).
- **Vẽ lại toàn màn** mỗi khi có state mới:
  - Chữ đang gõ trong ô nhập sẽ mất. Phải cất vào biến trước khi gọi `Render()` (xem `MyAvatar(..., before)`).
  - Vị trí cuộn cũng mất. Phòng chờ giữ bằng `lobbyScroll`.
- **Resources**: mọi thứ trong `Assets/Resources` đều vào bản build. Thôi dùng thì xoá. Ảnh mới trong `Icons/` / `Avatars/` được nén tự động nhờ `Editor/IconImport.cs`.
- **Avatar**: danh sách nằm ở **2 nơi**: `Client.AVATARS` và `AVATARS` trong `server/room.js`. Thêm con mới thì sửa cả hai + thêm ảnh 128px vào `Resources/Avatars`. Ảnh chuẩn hoá: mặt tròn chiếm 128/176 bề ngang, tâm mặt ở 43% tính từ đáy. Nguồn: Kenney Animal Pack Redux trên OpenGameArt (`kenney_animalPackRedux.zip`), vì kenney.nl chặn tải thẳng.
- **Công cụ trên máy**: Windows không có `python` → sửa file hàng loạt bằng `node -e` (Node 24 của Windows). Đường dẫn WSL dùng dạng `//wsl.localhost/...` trong Git Bash.
- **Tên người chơi** là dữ liệu không tin cậy: luôn qua `Esc()` trước khi đưa vào rich text. Mật khẩu bàn **không bao giờ** gửi ra client (chỉ gửi `hasPassword`).

## 5. Cách làm việc với người dùng (hungnm12)

- Nói tiếng Việt. Mọi chữ trong game phải song ngữ (`T(vi, en)`), tiếng Việt có dấu.
- Rất kỹ về giao diện. **Đổi bố cục / thiết kế lại một màn** thì làm như sau:
  1. Dựng mockup HTML cục bộ, 3 phương án, cỡ máy tính + điện thoại (ví dụ: dựng HTML rồi chụp bằng `msedge --headless --screenshot`).
  2. Gửi ảnh cho người dùng.
  3. Hỏi chọn bằng câu hỏi trắc nghiệm.
  4. Chọn xong mới sửa Unity.
  - Lỗi nhỏ người dùng chỉ ra trên ảnh chụp thì sửa thẳng.
- **Không tự ý dùng MCP / connector** (Figma chỉ khi người dùng yêu cầu).
- Đã cho phép push `main-cloudflare` sau khi test đạt. Mỗi việc xong: build → e2e → commit → push → kiểm trang thật → báo ngắn gọn.
- Thích chạy nhiều agent song song cho việc lớn. Agent chỉ nên tạo file mới hoặc sửa server, còn `Client.cs` / `Table.cs` thì để model chính ráp vào, tránh đụng nhau.
- Nhắc canh token: đừng để việc dở dang. Việc dài thì chia bước, mỗi bước đều push được.
- Dặn dọn file không còn dùng sau khi xong việc.
