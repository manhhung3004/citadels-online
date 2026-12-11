# Citadels Online

Web chơi board game Citadels online nhiều người (2–7), có bot. Server Node.js + Express + WebSocket (`ws`); client là **Unity 6 build WebGL** (thư mục `unity/`, bản build commit ở `public/`). Chạy được cả trên Cloudflare Workers + Durable Objects (gói Free).

**Bắt đầu phiên mới: đọc `docs/PROGRESS.md`** (tiến độ, việc dang dở, việc tiếp theo). Cuối phiên: cập nhật lại file đó.

## Lệnh

- `npm start` — chạy server tại http://localhost:3000 (`PORT=3001 npm start` để đổi cổng)
- `npm test` — mô phỏng 1200 ván toàn bot (2–7 người) để kiểm tra luật; PHẢI pass trước khi merge
- `BOT_DELAY=5 npm start` — bot chơi siêu nhanh, dùng khi test thủ công / e2e; `TURN_TIME=5` — giới hạn mỗi lượt 5 giây thay vì 90 (test hết giờ)
- `npm run cf:dev` / `npm run cf:deploy` — chạy thử bản Cloudflare ở máy (http://127.0.0.1:8787, thêm `-- --var BOT_DELAY:5`) / đưa lên Cloudflare. Wrangler cần Node ≥ 22: chạy sau `source ~/.nvm/nvm.sh` (nvm có Node 24). Deploy thật: push nhánh `main-cloudflare` (Workers Builds tự deploy).
- `node scripts/loadtest.js <url> [s1|load|all]` — test tải bản đang chạy bằng người chơi giả qua WebSocket (độ trễ thao tác, nhiều phòng cùng lúc). Bản Cloudflare: cả bộ tốn ~6% hạn mức dòng ghi/ngày của gói Free — không chạy liên tục.
- Node của dự án chạy trong WSL (Ubuntu-24.04, Node 18) — luôn chạy npm/test ở đó (node_modules nằm trong WSL). Windows có Node 24 chỉ để chạy hook của plugin Claude Code (Ponytail), không dùng cho dự án. Từ PowerShell: `wsl -d Ubuntu-24.04 -- bash -lc "cd ~/game && npm test"`. Sửa `package-lock.json` bằng npm của Node 24 (nvm) — npm của Node 18 xoá trường `libc` của gói wrangler.
- Unity (chi tiết: `unity/README.md`, skill `unity-cli` / `unity-pipeline`): Unity 6000.3.30f1 + WebGL ở `D:\Unity\Editor`, CLI `%LOCALAPPDATA%\Unity\bin\unity.exe`. Unity chạy không ổn với project trên `\\wsl.localhost` → làm trên bản chép `D:\Unity\citadels-build\unity` (robocopy 2 chiều, bỏ `Library Temp Logs obj UserSettings`). Editor mở sẵn thì điều khiển bằng `unity command --project-path D:\Unity\citadels-build\unity …` (biên dịch, Play Mode, `capture game_view`); soi giao diện: `AgentScripts/AutoPlay.cs` (tự tạo phòng + bot, cần `npm start` ở cổng 3000), `FakeCity.cs` (thành phố mẫu đủ màu), `Cam.cs` (đặt góc camera). Build: `script eval "CitadelsBuild.Build()"` trong Editor (hoặc batch mode khi Editor đóng) → `D:\Unity\citadels-build\public` → robocopy `/MIR` vào `public/` của repo.

## Kiến trúc

- `server/game.js` — engine luật chơi, class `Game`. **Nguồn sự thật duy nhất.** Mọi hành động đi qua `act(playerIndex, action)`; lỗi luật ném `GameError` (thông điệp tiếng Việt, hiện cho người chơi). `viewFor(playerId)` trả trạng thái đã ẩn thông tin bí mật.
- `server/cards.js` — dữ liệu nhân vật & công trình (key, tên, giá, màu, mô tả).
- `server/bot.js` — `botAction(game, pi)` trả 1 hành động hợp lệ hoặc null. Mọi hành động bot phải hợp lệ với engine.
- `server/room.js` — class `Room`: 1 phòng chơi, **dùng chung cho cả server Node và Cloudflare**. Sự kiện từ client nằm trong object `HANDLERS` (`hello create join addBot kick setOption start action setAvatar chat voice:* backToLobby leave`), gửi tin qua `cfg.send(playerId, ev, data)` do host đưa vào. Không dùng `setTimeout`: hẹn giờ là mốc thời gian (`botAt` — bot theo `options.botSpeed`, `deadlineAt` — 90 giây mỗi bước của người thật do `syncTimer()` đặt trong `broadcast()`, `idleSince` — dọn phòng sau 10 phút không ai kết nối); host gọi `wake()` khi tới `nextWake()`. Hết giờ gọi `Game.timeout(pi)`; client nhận `room.deadlineIn` để vẽ đồng hồ. Lưu / khôi phục cả phòng = `JSON.stringify(room)` / `Room.fromJSON` (`Game` có `toJSON` / `fromJSON`; thêm trường kiểu `Set`/`Map` vào `Game` thì phải sửa 2 hàm này — test `test/snapshot.test.js`).
- Giao thức: mỗi phòng 1 WebSocket `/ws?room=MÃ&id=playerId`, tin dạng JSON `{ ev, data }`; client gửi chuỗi `ping` mỗi 30 giây, server trả `pong`. Mã phòng 4 ký tự (`CODE_RE`) do client sinh khi tạo phòng.
- `server/index.js` — host Node: Express (file tĩnh `public/`, `/cards.json`, `/ice.json`) + `ws` tại `/ws`, `rooms` trong RAM, `settle()` hẹn `setTimeout` tới `nextWake()` và xóa phòng hết người thật. Dùng cho `npm start`, Docker/k8s (k8s dùng `/cards.json` làm health check).
- `cf/worker.js` + `wrangler.jsonc` — host Cloudflare: Worker phục vụ `public/` + `/cards.json` `/ice.json`, `/ws` chuyển tới Durable Object `RoomDO` (`idFromName(mã)`). DO dùng WebSocket Hibernation (`acceptWebSocket`, tag = playerId, `ping` tự trả lời không đánh thức DO), lưu phòng vào SQLite của DO sau mỗi thay đổi (`room.dirty`), hẹn giờ bằng alarm → ngủ dậy / deploy lại vẫn chơi tiếp. Chỉ dùng tính năng của gói Free (DO SQLite, không D1/KV/TURN trả phí).
- `server/simulate.js` — test bất biến: không mất bài, không âm vàng, game luôn kết thúc.
- `public/` — **chỉ chứa bản build WebGL** (`index.html` + `Build/*.br`), sinh bởi Unity, không sửa tay. Nén Brotli, không kèm bộ giải nén JS → server phải gửi `Content-Encoding: br` + `Content-Type` đúng cho `/Build/*.br`: Node làm trong route `/Build/*.br` của `server/index.js` (trình duyệt không nhận br thì giải nén sẵn), Cloudflare làm trong `cf/worker.js` (`/Build/*` chạy qua Worker nhờ `run_worker_first` trong `wrangler.jsonc`, trả `encodeBody: 'manual'`). Lưu ý `wrangler dev` tự đổi WASM/JS sang gzip — bình thường, bản thật giữ br.
- `unity/Assets/Scripts/Client.cs` — client: không cần scene (`RuntimeInitializeOnLoadMethod` tự dựng). Nhận `state`, vẽ lại toàn bộ uGUI mỗi lần đổi (`Render()` → `Home` / `Lobby` / `Play`: nhãn ghế `Seat`, hàng bài `Hand`, thanh lượt `TurnBar`, cửa sổ `Popup` cho chọn nhân vật / giữ lá / kỹ năng / kết quả). Gửi ý định bằng `Act(type, key, val)` / `Emit(ev, data)`. Bản WebGL lấy địa chỉ server từ chính trang (`Application.absoluteURL`), Editor dùng `ws://localhost:3000`.
- `unity/Assets/Scripts/Table.cs` — bàn 3D (Built-in Render Pipeline): mỗi người 1 khu đất (góc = (i − mình)/n · 360°, mình ở phía trước), `Sync(game)` chỉ dựng lại khu đất có thay đổi. Công trình ráp từ mảnh Kenney Fantasy Town Kit (CC0, `Assets/Resources/Kenney`) trong `District()`: mỗi màu 1 kiểu, mái tô màu công trình, giá ≥ 3 thành 2 tầng; mảnh tường nằm ở mặt −x của ô 1×1 (xoay 270° ra mặt trước). `Table.Art(card)` chụp mẫu nhà làm hình minh hoạ lá bài (lưu theo màu|giá|tên).
- `unity/Assets/Scripts/Ui.cs` — dựng uGUI bằng code (khung bo góc sinh lúc chạy, `Btn`, `Card`, `Bar`, `Grid`, `Vignette`); màu theo token cũ của web (`Ui.Gold`, `Ui.District(color)`…). `Net.cs` + `Plugins/WebGL/CitadelsSocket.jslib` — WebSocket (Editor: `ClientWebSocket`, WebGL: WebSocket của trình duyệt, C# lấy tin bằng `TryRead()` mỗi khung hình).
- `unity/Assets/Editor/CitadelsBuild.cs` — thiết lập project (màu tuyến tính, nén gzip, template `Assets/WebGLTemplates/Citadels`, tắt splash) + `CitadelsBuild.Build()`. Vật liệu gốc `Assets/Resources/Base.mat` (shader Standard) bắt buộc phải có: vật liệu mặc định của `CreatePrimitive` bị cắt khi build WebGL → khối 3D hiện màu hồng.

## Quy ước

- Song ngữ: tiếng Việt (mặc định) + tiếng Anh. Client Unity: `T(vi, en)`, tên/mô tả thẻ lấy `name`/`nameEn`, `desc`/`descEn`; server: `addLog(vi, en, tone)`, `note(vi, en)`, `fail(vi, en?)` (câu cố định tra bảng `FAIL_EN`), tên nhân vật trong log dùng `charName`/`charNameEn` (cả hai đều đánh dấu số đó là công khai). Mọi chữ mới phải có cả 2 ngôn ngữ.
- Toàn bộ text tiếng Việt hiển thị cho người chơi phải **có dấu**. Font: Be Vietnam Pro (`Assets/Resources/Fonts`, có đủ dấu tiếng Việt); font này không có ký hiệu như ♛ ★ ● ▸ — dùng chữ thay.
- Server-authoritative: client không bao giờ tự quyết định luật; chỉ gửi ý định `{ type, ... }`.
- Không lộ thông tin bí mật trong `viewFor`: bài trên tay người khác, nhân vật chưa lộ diện, lá úp, bài vừa rút của người khác.
- Thêm loại hành động mới: thêm vào `Game.act` switch + `botAction` (nếu bot cần) + nút trong `Client.TurnBar` (hoặc cửa sổ `Popup`).
- Tên người chơi là dữ liệu không tin cậy: qua `Esc()` trước khi đưa vào chữ rich text (chặn thẻ `<size>`, `<color>`).
- Sửa giao diện: tự soi bằng Editor (Play Mode + `capture game_view`, xem ảnh) trước khi build; sau khi build, chạy thử bản WebGL trong trình duyệt (Edge headless + CDP) trước khi commit. Điện thoại: canvas `CanvasScaler` tham chiếu 1280×720, màn dọc camera lùi xa (`Cam.aspect < 1`); không dựa vào rê chuột.
- Hiệu năng (điện thoại hay nóng máy): template giới hạn `devicePixelRatio` 2; `Table.Awake` chọn mức chất lượng High + tắt vSync; `Table.LateUpdate` hạ `OnDemandRendering.renderFrameInterval` khi cảnh đứng yên (thêm chuyển động liên tục mới → đặt `busyUntil`); thiết lập build tối ưu nằm trong `CitadelsBuild.Apply()` (skill `optimize-web`; `codeOptimization` lưu ở `Library/`, theo máy). Giữ bản build nhỏ: mô hình chỉ chép mảnh dùng vào `Resources/Kenney` (mọi thứ trong `Resources` đều vào bản build), `Editor/KenneyImport.cs` bỏ hoạt hình / rig khi nhập.
- Server: sự kiện mới thêm vào `HANDLERS` trong `server/room.js` (đã có sẵn bọc lỗi `handle()`, lọc dữ liệu `cleanArg`, giới hạn tần suất `limiter()`/`LIMITS` ở cả 2 host) — không xử lý tin nhắn riêng trong `index.js` hay `cf/worker.js`. Dữ liệu client gửi lên luôn coi là không tin cậy. Sửa logic phòng phải chạy được ở cả 2 host: không dùng API riêng của Node trong `server/room.js`, `game.js`, `bot.js`, `cards.js`.
- Comment ngắn bằng tiếng Việt, theo mật độ hiện có. Không thêm dependency khi chưa cần.
- Mô hình 3D: Kenney (CC0, giữ `Assets/Resources/Kenney/License.txt`); font Be Vietnam Pro (SIL OFL, giữ `OFL.txt`).

## Quy trình phát triển (SDLC)

Dùng skill `/sdlc <yêu cầu>` để chạy trọn quy trình với các agent trong `.claude/agents/`. Tài liệu sinh ra nằm ở `docs/`:
`docs/specs/` (yêu cầu) → `docs/design/` (thiết kế) → code + test → review → `CHANGELOG.md`.
