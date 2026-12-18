# Kế hoạch tối ưu giao diện Unity WebGL — Citadels Online

Tài liệu giao việc cho các agent tối ưu hiệu năng, trải nghiệm (UX) và dung lượng bản build cho client Unity trong `unity/`.

---

## 0. Quy tắc bắt buộc trước khi sửa code

1. **Đọc ngữ cảnh dự án trước khi làm:**
   - [CLAUDE.md](CLAUDE.md) (kiến trúc, quy ước, song ngữ)
   - [docs/HANDOFF.md](docs/HANDOFF.md) (quy trình build/test trên Windows + WSL và các bẫy uGUI đã gặp)
   - [unity/README.md](unity/README.md) (thao tác Unity CLI & `AgentScripts/`)
2. **Không làm gãy các ràng buộc hiện có:**
   - Mọi chữ hiển thị phải qua `T(vi, en)` và có dấu tiếng Việt đầy đủ. Font Be Vietnam Pro không có ký hiệu `♛ ★ ● ▸ ▲` — dùng chữ hoặc icon.
   - Tên người chơi là dữ liệu không tin cậy → luôn qua `Esc(...)` trước khi đưa vào rich text.
   - Không đọc `canvas.rect` để bố cục — dùng `Client.W` / `H` tính trong `Fit()`. Giữ đúng cơ chế `Compact`, `Portrait`, `Table.Low` và mép trên `TopBar`.
   - Hiệu ứng / chuyển động mới phải gọi `Anim.Keep(...)` để `OnDemandRendering` không hạ FPS giữa chừng.
   - Nếu chỉnh sửa bố cục/vị trí nút trên màn `1280×720`, kiểm tra và cập nhật lại toạ độ bấm trong `scripts/e2e/unity-e2e.mjs` nếu cần.
3. **Quy tắc phối hợp nhiều agent:**
   - Không để 2 agent sửa song song cùng lúc `Client.cs` hoặc `Table.cs` để tránh xung đột.
   - Làm xong từng nhóm (Phase) thì kiểm chứng ngay trong Unity Editor (Play Mode + `capture game_view` ở cả `1280×720` và `390×844`) rồi mới làm tiếp.

---

## Phase 1 — Hiệu năng uGUI & Chống dirty mỗi frame (Ưu tiên cao, rủi ro thấp)

### [OPT-1.3] Giảm vertex thừa & overdraw từ `Outline`, `Shadow`, `CanvasGroup`
- **File:** `unity/Assets/Scripts/Ui.cs`, `unity/Assets/Scripts/Client.cs`, `unity/Assets/Scripts/Emotes.cs`
- **Vấn đề hiện tại:**
  - `Ui.Box` gắn `Outline` (nhân 5× mesh) cho mọi `Ui.Panel` (`Ui.cs:62`).
  - `Ui.Btn` gắn `Shadow` (nhân 2× mesh) cho **mọi** nút (`Ui.cs:135`).
  - `Ui.Card` gắn `Shadow` trên nền lá, `coin`, `Badge` và `icon` (`Ui.cs:225, 271, 329, 337`).
  - `Client.Speaker` gắn thêm `Outline` vào `Seat` và `Dock` (`Client.cs:1155`).
  - `Seat` và `Hand` dùng `CanvasGroup` (`alpha < 1`) để làm mờ (`Client.cs:1179, 1294`).
- **Việc cần làm:**
  1. Trong `Ui.Init()`: sinh thêm 1 sprite 9-slice có sẵn viền vàng mảnh / đổ bóng nhẹ trong texture (ví dụ `panelSprite` / `btnSprite`), thay thế component `Outline` ở `Ui.Box(..., Ui.Panel)` và `Shadow` ở `Ui.Btn` / `Ui.Card` bằng sprite 1 quad duy nhất.
  2. Giữ lại `Outline` cho các trạng thái đặc biệt cần bật/tắt động (`Ui.Selected`, `Speaker`, `Seat` đang tới lượt) hoặc thay `Speaker` bằng một khung viền `Image` có sẵn alpha 0/1 để tránh 5× vertex.
  3. Với `Seat` không tới lượt và lá bài không xây được ở `Hand()`: ưu tiên giảm màu trực tiếp (hoặc tắt tương tác/tối màu nền) nếu không cần hiệu ứng mờ xuyên thấu đồng loạt của `CanvasGroup`, hoặc giữ `CanvasGroup` chỉ ở chỗ thực sự cần fade.
- **Nghiệm thu:** Giao diện giữ nguyên thẩm mỹ (viền vàng mảnh của panel, cảm giác nổi của nút & lá bài), giảm tối thiểu ~50% số lượng UI `Outline`/`Shadow` components trên scene.

---

## Phase 2 — Tách `Client.Render()` theo vùng (tránh `Destroy(root)` toàn màn hình)

### [OPT-2.1] Phân rã `Render()` thành các vùng cập nhật độc lập theo chữ ký (signature)
- **File:** `unity/Assets/Scripts/Client.cs`
- **Vấn đề hiện tại:** Mọi thay đổi (tin chat mới, mở/đóng `Sheet`, chọn nhiều lá trong `HandPick`, đổi ngôn ngữ/âm thanh, trạng thái lượt mới) đều chạy `Destroy(root.gameObject)` và dựng lại từ đầu, gây GC spike và giật khung hình trên điện thoại.
- **Việc cần làm:**
  1. Thiết lập các container con cố định dưới `canvas` hoặc `screenRoot` (tương tự `chatBox` đã tách sẵn):
     - `screenLayer` (chuyển giữa `Home`, `Connecting`, `Lobby`, `Play` — chỉ rebuild khi đổi màn).
     - Trong `Play`: tách các vùng `seatsLayer`, `dockLayer`, `castBarLayer`, `handLayer`, `turnBarLayer`, `zoomBarLayer`, `resultsLayer`.
     - Các lớp phủ độc lập: `inspectLayer`, `sheetLayer`, `topBarLayer`, `emoteLayer`, `avatarPickLayer`, `confirmLayer`, `toastLayer`.
  2. Mỗi vùng tính chuỗi `sig` (hoặc dirty flag) từ các trường liên quan trong `roomInfo`/`game`/UI state:
     - Ví dụ: chỉ có tin chat mới → chỉ cập nhật badge số tin chưa đọc trên `TopBar` và nội dung `sheetLayer` (nếu đang mở `"chat"`), **không** dựng lại `CastBar`, `Hand`, `Seats`, `TurnBar`.
     - Mở/đóng `Sheet` hoặc `Inspect` → chỉ rebuild đúng `sheetLayer` / `inspectLayer`.
     - Đổi `picks` trong `HandPick` / `SkillPopup` → chỉ cập nhật phần `Popup` (hoặc trạng thái chọn trên lá bài), không dựng lại `Hand` hay `CastBar`.
  3. Lưu ý giữ đúng thứ tự hiển thị (`SetSiblingIndex`) của các lớp từ dưới lên: `Vignette` → `screenLayer` → `inspectLayer` → `sheetLayer` → `topBarLayer` → `emoteLayer` → `avatarPickLayer` → `confirmLayer` → `toastLayer` → `chatBox`.
- **Nghiệm thu:**
  - Khi nhận tin chat mới hoặc mở/đóng Nhật ký/Luật/Thành phố, `Hand` và `Seats` không bị huỷ/tạo lại (không nháy animation `Hover.enter`).
  - Hiệu ứng `Pop` của `TurnBar`/`Popup` vẫn chỉ chạy 1 lần khi đổi lượt/mở cửa sổ (`popShown`/`barShown`).
  - Không có `GameObject` mồ côi rò rỉ sau nhiều vòng chơi.

---

## Phase 3 — Tối ưu Draw Call & Text (WebGL / Mobile)

### [OPT-3.1] Đóng gói `Icons/` & `Avatars/` vào `SpriteAtlas`, chuyển `RawImage` → `Image`
- **File:** `unity/Assets/Scripts/Ui.cs`, `unity/Assets/Scripts/Client.cs`, `unity/Assets/Editor/IconImport.cs`, thư mục `unity/Assets/Resources/`
- **Vấn đề hiện tại:** Mỗi icon/avatar đang load là `Texture2D` rời và vẽ bằng `RawImage`, không batch được draw call trong `CastBar`, `Hand`, `Seat`, `AvatarPicker`.
- **Lưu ý quan trọng:**
  - `Table.Art(c)` (ảnh chụp 3D trong `Table.cs`) vẫn trả `RenderTexture` nên giữ `RawImage` cho trường hợp `ArtOf(c)` fallback về `Table.Art(c)`.
  - `Client.cs` hiện có `Icon(key)` dùng chung cho cả UI và `Announce(...)`.
- **Việc cần làm:**
  1. Tạo `SpriteAtlas` cho `Icons` và `Avatars` (kiểm tra kích thước đóng gói vào `public.data.br` không bị phình so với hiện tại ~2.0 MB).
  2. Chuyển `Ui.Badge`, `Ui.Avatar`, `PlayerInfo` (`crown`, `ui-gold`, `ui-cards`, `ui-city`), `CastBar` sang dùng `Image` với `Sprite` từ atlas (chỉ giữ `RawImage` khi nguồn ảnh là `RenderTexture` từ `Table.Art` hoặc `qrTex`).
- **Nghiệm thu:** Giảm mạnh số batches/draw calls khi mở `CastBar` + `Hand` + 7 `Seat` (kiểm bằng Frame Debugger hoặc stats trong Editor).

### [OPT-3.2] Giảm `resizeTextForBestFit` trên Legacy `Text` (hoặc đánh giá TMP)
- **File:** `unity/Assets/Scripts/Ui.cs`, `unity/Assets/Scripts/Client.cs`, `unity/Assets/Scripts/RoomList.cs`, `unity/Assets/Scripts/Emotes.cs`, `unity/Assets/Scripts/Anim.cs`
- **Việc cần làm:**
  1. Rà soát các `Text` đang bật `resizeTextForBestFit = true`; chỗ nào kích thước chữ cố định được hoặc chỉ cần cắt gọn (`Truncate`) thì tắt `BestFit` để tránh font atlas rasterize lại nhiều cỡ chữ.
  2. *(Tuỳ chọn — hỏi người dùng trước nếu muốn làm)* Đánh giá chuyển `Ui.Label` sang TextMeshPro SDF (package `com.unity.ugui` 2.0 đã có sẵn): kiểm tra dung lượng `TMP_FontAsset` cho tiếng Việt đủ dấu trước khi quyết định để tránh làm `public.data.br` tăng quá lớn.

---

## Phase 4 — Tối ưu UX Mobile & Tương tác bàn 3D

### [OPT-4.1] Thêm chụm 2 ngón (pinch-to-zoom) trên điện thoại
- **File:** `unity/Assets/Scripts/Table.cs` (`LateUpdate()`)
- **Việc cần làm:**
  - Khi `Input.touchCount == 2`: tính độ chênh khoảng cách giữa 2 ngón tay so với frame trước để điều chỉnh `distTo` (trong khoảng `7..22`), đặt `busyUntil = Time.unscaledTime + 1f`, đồng thời tạm ngưng xoay `yaw` 1 ngón (`dragging = false`) trong lúc đang pinch để tránh bàn bị giật xoay.
  - Kiểm tra không kích hoạt pinch nếu ngón tay đặt lên UI (`IsPointerOverGameObject(fingerId)`).
- **Nghiệm thu:** Chụm/tách 2 ngón thu phóng mượt trên trình duyệt giả lập cảm ứng; nhả 1 ngón không làm nhảy góc xoay `yaw`.

### [OPT-4.2] Xem trước lá bài trên thiết bị cảm ứng (`Hover.Touched == true`)
- **File:** `unity/Assets/Scripts/Client.cs` (`Hand()`), `unity/Assets/Scripts/Anim.cs` (`Hover`)
- **Vấn đề hiện tại:** Khi cầm 7–10 lá trên màn dọc (`Portrait`), khoảng cách `step` co về `26–30px` làm lá bài bị che phần lớn chữ, trong khi `Hover` bị tắt khi `Hover.Touched == true` (`Anim.cs:235`).
- **Việc cần làm:**
  - Trên thiết bị cảm ứng (`Hover.Touched`): chạm lần 1 vào lá bài trên `Hand()` → lá đó nhô lên (`SetAsLastSibling()`, nâng lên giống hover + hiện rõ toàn bộ lá và lý do không xây được nếu có); chạm lần 2 vào chính lá đang xem trước → thực hiện hành động (xây / báo lỗi); chạm ra ngoài hoặc lá khác → chuyển lá xem trước.
  - Hoặc bổ sung vuốt ngang nhẹ khay `Hand()` khi số lá vượt bề ngang màn dọc.
- **Nghiệm thu:** Trên cỡ `390×844`, cầm 8+ lá vẫn đọc được tên, giá, mô tả từng lá và xây đúng khi chạm xác nhận.

### [OPT-4.3] Chọn mục tiêu trực tiếp trên bàn 3D *(Cần hỏi người dùng xác nhận UX trước khi làm)*
- **File:** `unity/Assets/Scripts/Client.cs`, `unity/Assets/Scripts/Table.cs`
- **Lưu ý:** Mục #5 trong `docs/HANDOFF.md` ghi rõ *"Chỉ làm khi người dùng chọn"*. Agent cần hỏi người dùng (hoặc dựng mockup so sánh) trước khi thay `Choices()` của `warlord`, `diplomat`, `marshal`, `armory` sang chế độ highlight và bấm trực tiếp công trình trên bàn 3D.

---

## Phase 5 — Tối ưu dung lượng bản build WebGL (`public/Build/`)

### [OPT-5.1] Thay `Physics.Raycast` + `BoxCollider` bằng kiểm tra `Bounds` thuần toán học
- **File:** `unity/Assets/Scripts/Table.cs`, `unity/Packages/manifest.json`
- **Hiện trạng:** Cả project chỉ dùng `BoxCollider` + `Physics.Raycast` trong `Table` (`Table.cs:430, 542`) để pick/hover công trình trên bàn 3D.
- **Việc cần làm:**
  1. Lưu `Bounds` (hoặc tâm + kích thước cục bộ) trực tiếp trong `DistrictTag` và duy trì danh sách `List<DistrictTag>` cho các công trình đang dựng trên bàn.
  2. Trong `Table.LateUpdate()`: chuyển `Ray` về local space của từng `DistrictTag` (hoặc dùng `Bounds.IntersectRay`) để tìm công trình gần camera nhất, bỏ `AddComponent<BoxCollider>()`, bỏ `keep` collider types (`Table.cs:118`), và bỏ `Destroy(go.GetComponent<Collider>())` ở `Table.Part` / `Anim.Puff` (hoặc tạo mesh trực tiếp không gắn collider).
  3. Gỡ `"com.unity.modules.physics": "1.0.0"` khỏi `unity/Packages/manifest.json` và kiểm tra build WebGL.
- **Nghiệm thu:** Hover + click công trình hoạt động y hệt trước; kích thước `public.wasm.br` giảm so với mốc trước đó (~5.8 MB).

---

## Quy trình kiểm thử & bàn giao sau mỗi Phase

1. **Test logic server:**
   ```bash
   npm test
   ```
2. **Kiểm tra trong Unity Editor (theo `docs/HANDOFF.md`):**
   - `script recompile` + `console status` → `0` compile errors.
   - Vào Play Mode, chạy `AgentScripts/AutoPlay.cs` + `AgentScripts/FakeCity.cs`.
   - `capture game_view` ở **2 cỡ màn hình**: Desktop (`1280×720`) và Phone (`390×844` qua `PlayModeWindow.SetCustomRenderingResolution(390, 844, "Phone")`), xem ảnh xác nhận không bị lệch/cắt/đè nút.
3. **Build WebGL & E2E trên trình duyệt thật / Edge headless:**
   - Build bằng `CitadelsBuild.BuildFast()` (lúc dev) hoặc `CitadelsBuild.Build()` (lúc release), copy `public/` về repo.
   - Chạy `BOT_DELAY=800 node server/index.js` và chạy:
     - `node scripts/e2e/unity-e2e.mjs http://localhost:3000/ <thư mục ảnh>`
     - `node scripts/e2e/sizes.mjs http://localhost:3000/ <thư mục ảnh>`
   - Đọc console trình duyệt kiểm không có lỗi JS / WebGL / `class with ID 115`.
4. **Cập nhật tài liệu:** Ghi lại các thay đổi và số đo trước/sau (số draw calls / dung lượng `.wasm.br`, `.data.br`) vào `CHANGELOG.md`, `docs/PROGRESS.md`, và `docs/HANDOFF.md`.
