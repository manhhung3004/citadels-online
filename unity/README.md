# Client Unity

Client chính của Citadels Online (UI web cũ đã gỡ 2026-12-11). Nói chuyện với server (`npm start` hoặc Cloudflare) qua WebSocket `/ws`; server vẫn quyết định luật, Unity chỉ vẽ `state` và gửi ý định.

## Máy hiện tại

- Unity 6000.3.30f1 + WebGL ở `D:\Unity\Editor`, Unity CLI ở `%LOCALAPPDATA%\Unity\bin\unity.exe` (license Personal).
- Unity chạy không ổn với project trên `\\wsl.localhost` → làm trên bản chép `D:\Unity\citadels-build\unity`:

```powershell
# repo (WSL) → D:   (chiều ngược lại: đổi chỗ 2 đường dẫn để lấy file .meta / ProjectSettings Unity sinh)
robocopy \\wsl.localhost\Ubuntu-24.04\home\hungnm12\game\unity D:\Unity\citadels-build\unity /E /XD Library Temp Logs obj UserSettings
```

## Soi giao diện trong Editor (nhanh, không cần build)

Editor mở project ở ổ D (gói `com.unity.pipeline` cho CLI điều khiển), `npm start` chạy ở cổng 3000:

```powershell
$pp = 'D:\Unity\citadels-build\unity'
unity command --project-path $pp script recompile
unity command --project-path $pp editor.playmode start
unity command --project-path $pp script eval --file AgentScripts/AutoPlay.cs   # tạo phòng + 3 bot + bắt đầu
unity command --project-path $pp script eval --file AgentScripts/FakeCity.cs   # thành phố mẫu đủ màu
unity command --project-path $pp capture game_view --output-path shot.png
```

Editor phải mở scene `Assets/Main.unity` (trống) — scene mặc định của Unity có sẵn camera + đèn, cảnh sẽ khác bản build.

## Build web

- Editor đang mở: `unity command --project-path $pp script eval "CitadelsBuild.Build(); return 1;" --detach` rồi `unity job wait <id>`.
- Editor đóng: `Unity.exe -batchmode -quit -nographics -projectPath D:\Unity\citadels-build\unity -buildTarget WebGL -executeMethod CitadelsBuild.Build -logFile build.log`.
- Kết quả ở `D:\Unity\citadels-build\public` → `robocopy D:\Unity\citadels-build\public \\wsl.localhost\Ubuntu-24.04\home\hungnm12\game\public /MIR` → commit → push `main-cloudflare`.

## Có gì / chưa có gì

Đã đủ tính năng của bản web cũ và hơn (xem `docs/PROGRESS.md`, việc còn lại ở `docs/HANDOFF.md`). Test e2e bản build: `scripts/e2e/`.

## File

- `Assets/Scripts/Client.cs` — kết nối, trạng thái, toàn bộ màn hình. `Table.cs` — cảnh 3D + hình lá bài. `Ui.cs` — dựng uGUI bằng code. `Net.cs` + `Plugins/WebGL/CitadelsSocket.jslib` — WebSocket.
- `Assets/Editor/CitadelsBuild.cs` — thiết lập project + build. `Assets/WebGLTemplates/Citadels` — trang HTML bọc canvas.
- `AgentScripts/` — script soi giao diện (ngoài `Assets/`, không vào bản build): `Dev.cs` (tạo phòng, gửi sự kiện), `AutoPlay.cs`, `FakeCity.cs`, `FakeTurn.cs`, `Cam.cs`, `PreFlight.cs`.
- Tài nguyên: Kenney Fantasy Town Kit (CC0, `Assets/Resources/Kenney`), đầu thú Kenney Animal Pack Redux (CC0, `Assets/Resources/Avatars`), font Be Vietnam Pro (SIL OFL, `Assets/Resources/Fonts`).
