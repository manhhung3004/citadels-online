# Citadels Online

Web chơi board game Citadels online nhiều người (2–7), có bot. Node.js + Express + WebSocket (`ws`), client HTML/CSS/JS thuần (không build step). Chạy được cả trên Cloudflare Workers + Durable Objects (gói Free).

**Bắt đầu phiên mới: đọc `docs/PROGRESS.md`** (tiến độ, việc dang dở, việc tiếp theo). Cuối phiên: cập nhật lại file đó.

## Lệnh

- `npm start` — chạy server tại http://localhost:3000 (`PORT=3001 npm start` để đổi cổng)
- `npm test` — mô phỏng 1200 ván toàn bot (2–7 người) để kiểm tra luật; PHẢI pass trước khi merge
- `BOT_DELAY=5 npm start` — bot chơi siêu nhanh, dùng khi test thủ công / e2e; `TURN_TIME=5` — giới hạn mỗi lượt 5 giây thay vì 90 (test hết giờ)
- `node scripts/fetch-icons.js` — tải lại icon vào `public/icons.js` (sửa map `ICONS` trong script khi cần thêm icon)
- `npm run preview` — server xem trước giao diện với trạng thái mẫu (http://localhost:3200/preview.html#turn); chụp ảnh từ Windows bằng `scripts/preview/shoot.ps1` (`-Device 390x844` cho điện thoại, `-Device 1366x768` cho laptop; `-Query "?lang=en"` cho tiếng Anh; `-Touch` giả lập màn cảm ứng như iOS/Android; `-Device 844x390 -Touch` cho điện thoại xoay ngang). Luôn tự chụp & xem ảnh sau khi sửa giao diện, cả màn rộng lẫn điện thoại.
- `npm run cf:dev` / `npm run cf:deploy` — chạy thử bản Cloudflare ở máy (http://127.0.0.1:8787, thêm `-- --var BOT_DELAY:5`) / đưa lên Cloudflare. Wrangler cần Node ≥ 22: chạy sau `source ~/.nvm/nvm.sh` (nvm có Node 24).
- `node scripts/loadtest.js <url> [s1|load|all]` — test tải bản đang chạy bằng người chơi giả qua WebSocket (độ trễ thao tác, nhiều phòng cùng lúc). Bản Cloudflare: cả bộ tốn ~6% hạn mức dòng ghi/ngày của gói Free — không chạy liên tục.
- Node của dự án chạy trong WSL (Ubuntu-24.04, Node 18) — luôn chạy npm/test ở đó (node_modules nằm trong WSL). Windows có Node 24 chỉ để chạy hook của plugin Claude Code (Ponytail), không dùng cho dự án. Từ PowerShell: `wsl -d Ubuntu-24.04 -- bash -lc "cd ~/game && npm test"`

## Kiến trúc

- `server/game.js` — engine luật chơi, class `Game`. **Nguồn sự thật duy nhất.** Mọi hành động đi qua `act(playerIndex, action)`; lỗi luật ném `GameError` (thông điệp tiếng Việt, hiện cho người chơi). `viewFor(playerId)` trả trạng thái đã ẩn thông tin bí mật.
- `server/cards.js` — dữ liệu nhân vật & công trình (key, tên, giá, màu, mô tả).
- `server/bot.js` — `botAction(game, pi)` trả 1 hành động hợp lệ hoặc null. Mọi hành động bot phải hợp lệ với engine.
- `server/room.js` — class `Room`: 1 phòng chơi, **dùng chung cho cả server Node và Cloudflare**. Sự kiện từ client nằm trong object `HANDLERS` (`hello create join addBot kick setOption start action setAvatar chat voice:* backToLobby leave`), gửi tin qua `cfg.send(playerId, ev, data)` do host đưa vào. Không dùng `setTimeout`: hẹn giờ là mốc thời gian (`botAt` — bot theo `options.botSpeed`, `deadlineAt` — 90 giây mỗi bước của người thật do `syncTimer()` đặt trong `broadcast()`, `idleSince` — dọn phòng sau 10 phút không ai kết nối); host gọi `wake()` khi tới `nextWake()`. Hết giờ gọi `Game.timeout(pi)`; client nhận `room.deadlineIn` và vẽ `renderClock()` / `tickClock()`. Lưu / khôi phục cả phòng = `JSON.stringify(room)` / `Room.fromJSON` (`Game` có `toJSON` / `fromJSON`; thêm trường kiểu `Set`/`Map` vào `Game` thì phải sửa 2 hàm này — test `test/snapshot.test.js`).
- Giao thức: mỗi phòng 1 WebSocket `/ws?room=MÃ&id=playerId`, tin dạng JSON `{ ev, data }`; client gửi chuỗi `ping` mỗi 30 giây, server trả `pong`. Mã phòng 4 ký tự (`CODE_RE`) do client sinh khi tạo phòng.
- `server/index.js` — host Node: Express (file tĩnh, `/cards.json`, `/ice.json`) + `ws` tại `/ws`, `rooms` trong RAM, `settle()` hẹn `setTimeout` tới `nextWake()` và xóa phòng hết người thật. Dùng cho `npm start`, Docker/k8s.
- `cf/worker.js` + `wrangler.jsonc` — host Cloudflare: Worker phục vụ `public/` + `/cards.json` `/ice.json`, `/ws` chuyển tới Durable Object `RoomDO` (`idFromName(mã)`). DO dùng WebSocket Hibernation (`acceptWebSocket`, tag = playerId, `ping` tự trả lời không đánh thức DO), lưu phòng vào SQLite của DO sau mỗi thay đổi (`room.dirty`), hẹn giờ bằng alarm → ngủ dậy / deploy lại vẫn chơi tiếp. Three.js được `scripts/cf-vendor.js` chép vào `public/vendor/` (không commit). Chỉ dùng tính năng của gói Free (DO SQLite, không D1/KV/TURN trả phí).
- `server/simulate.js` — test bất biến: không mất bài, không âm vàng, game luôn kết thúc.
- `public/net.js` — kết nối của client: `io()` giả lập API socket.io (`on`, `emit`, `connected`, sự kiện `connect`/`disconnect`) trên WebSocket gốc. Chưa vào phòng thì không mở kết nối; `create`/`join` mở WebSocket tới phòng, nhớ mã ở `sessionStorage['citadels-room']` để tải lại trang / mất mạng thì tự nối lại (chờ tăng dần tới 10 giây); nhận `state` có `room: null` thì đóng kết nối và quên mã.
- `public/app.js` — client: nhận `state`, vẽ lại toàn bộ bằng template string, sự kiện qua `data-act`. `public/style.css` — theme tối trung cổ, token màu ở `:root`. `public/icons.js` — sinh tự động, không sửa tay.
- `public/voice.js` — thoại theo phòng (`window.Voice`): WebRTC mesh, người vào sau gửi offer; server chỉ chuyển `voice:signal` giữa người cùng phòng đang trong thoại, trạng thái ở `members[].voice` (`null|'on'|'muted'`). Viền "đang nói" cập nhật bằng `updateVoiceDom()` (không vẽ lại cả trang). TURN tùy chọn qua env `TURN_URLS/TURN_USERNAME/TURN_CREDENTIAL` → `/ice.json`. Preview: view `voice`, `voicelobby`.
- `public/sfx.js` — âm thanh (`window.Sfx.play(name)`): tổng hợp bằng Web Audio trong object `SOUNDS` (thêm tiếng mới → thêm hàm vào đó), không dùng file âm thanh. app.js phát tiếng ở `announce()` (vòng mới / lộ diện / kết thúc), `sfxFor()` (tone của dòng nhật ký mới + vàng của mình), `sfxChat()`. Nhạc nền cũng trong file này: bộ lập lịch đặt nốt trước 0.4s, vòng hợp âm `PROG`, giai điệu ngẫu nhiên theo `SCALE`; app.js gọi `Sfx.music(want, duck)` mỗi lần `render()`. Nút `data-act="music"` / `data-act="sfx"` (`sfxBtn()`), lưu ở localStorage. Preview: view `sfx`.
- Giao diện 3D ít chữ (`docs/design/2026-10-10-giao-dien-3d.md`): thông tin hiện bằng icon + số, câu dài để trong `title` (tooltip) hoặc bảng bật ra khi chạm (điện thoại không có tooltip). Panel dùng token chất liệu `--wood`, `--slab`; không thêm đoạn giải thích cố định trên màn chơi.
- `public/city3d.js` — ES module Three.js (`window.City3D`): bàn tròn, mỗi người 1 khu đất, mỗi loại công trình 1 mẫu nhà low-poly dựng bằng code trong object `BUILD` (thêm công trình mới → thêm hàm dựng). Canvas được giữ nguyên qua các lần vẽ lại: `sync3d()` trong app.js chuyển nó vào `#board-slot`. Three.js phục vụ từ `node_modules` qua `/vendor/three` + importmap trong `index.html`.

## Quy ước

- Song ngữ: tiếng Việt (mặc định) + tiếng Anh. Client: `tx(vi, en)`, `cName/cDesc` (thẻ có `nameEn/descEn`), `chName(r)`; server: `addLog(vi, en, tone)`, `note(vi, en)`, `fail(vi, en?)` (câu cố định tra bảng `FAIL_EN`), tên nhân vật trong log dùng `charName`/`charNameEn` (cả hai đều đánh dấu số đó là công khai). Mọi chữ mới phải có cả 2 ngôn ngữ.
- Toàn bộ text tiếng Việt hiển thị cho người chơi phải **có dấu**. Font: toàn bộ không chân — Be Vietnam Pro (`var(--display)` tiêu đề, `var(--brand)` chữ "Citadels" & số); không dùng font có chân.
- Server-authoritative: client không bao giờ tự quyết định luật; chỉ gửi ý định `{ type, ... }`.
- Không lộ thông tin bí mật trong `viewFor`: bài trên tay người khác, nhân vật chưa lộ diện, lá úp, bài vừa rút của người khác.
- Thêm loại hành động mới: thêm vào `Game.act` switch + `botAction` (nếu bot cần) + UI trong `renderAction` + case trong click handler.
- Điện thoại: không dựa vào rê chuột (`title`, `:hover`) cho thông tin quan trọng; chiều cao dùng `svh/dvh` kèm `vh` dự phòng; phần tử cố định mép màn hình cộng `env(safe-area-inset-*)`. Quạt bài trên màn cảm ứng: chạm 1 = xem, chạm 2 = làm (listener `click` capture trong app.js).
- Hiệu năng (điện thoại hay nóng máy): animation lặp vô hạn chỉ đổi `opacity` / `transform` (glow thì đặt ở `::after` rồi đổi opacity) — không animate `box-shadow`, `filter`, `outline`, không animate phần tử trong SVG lớn; không dùng `backdrop-filter`, `background-attachment: fixed`. Bàn 3D: `update()` chỉ `kick()` + tính lại bóng khi cảnh thật sự đổi; đo bằng view xem trước `perf` (`renderer.info.render.frame`).
- Màn chơi = 1 bàn 3D lấp cả màn hình (`renderStage`, `body.on-table`, không cuộn trang), người chơi ngồi quanh bàn: ghế `renderSeats` đặt theo đúng góc khu đất 3D (góc = (i − mình)/n · 360°, mình ở phía trước) — tên & số liệu không nổi trên cảnh 3D (`label: () => ''`). Mép trên: dải gọi nhân vật + đồng hồ (`renderCallBar`). Mép dưới: hàng bài (`renderHand`) + khu của mình (`renderDock`: nhân vật & tài nguyên · bước đang làm · nút việc trong lượt `turnActions`). Không còn bảng lượt che bàn; cửa sổ chỉ dùng khi phải chọn mục tiêu (`renderTurnPopup`: giữ lá, kỹ năng nhắm người…), chọn nhân vật (`renderPicker`) và kết quả (`renderResults`). Nhật ký / Thành phố: bảng trượt `renderSheet` (`ui.sheet`; màn rộng là ngăn kéo phải), bấm ghế mở thành phố người đó. Thanh trên chỉ còn Chat · Thoại · ☰ (`renderMenu`: luật, âm thanh, ngôn ngữ, tốc độ bot, bàn 3D, rời phòng). Xây bằng kéo lá lên bàn (`drag`) hoặc bấm.
- Màn ≥1021px được thu nhỏ bằng CSS `zoom` (`applyUiZoom`, hệ số `UIZ`): tọa độ chuột & `getBoundingClientRect` là px thật trên màn, còn px gán cho phần tử bị nhân zoom → đo rồi đặt vị trí thì chia cho `UIZ`; chiều cao theo màn hình ở màn rộng dùng `var(--vh100)` thay `vh`. Test giao diện ở cả điện thoại (390×844, 844×390), iPad (820×1180, 1180×820, `-Touch`) và máy tính (1366, 1920).
- Server: sự kiện mới thêm vào `HANDLERS` trong `server/room.js` (đã có sẵn bọc lỗi `handle()`, lọc dữ liệu `cleanArg`, giới hạn tần suất `limiter()`/`LIMITS` ở cả 2 host) — không xử lý tin nhắn riêng trong `index.js` hay `cf/worker.js`. Dữ liệu client gửi lên luôn coi là không tin cậy. Sửa logic phòng phải chạy được ở cả 2 host: không dùng API riêng của Node trong `server/room.js`, `game.js`, `bot.js`, `cards.js`.
- Comment ngắn bằng tiếng Việt, theo mật độ hiện có. Không thêm dependency khi chưa cần.
- Icon từ game-icons.net (CC BY 3.0) — giữ dòng ghi công ở footer.

## Quy trình phát triển (SDLC)

Dùng skill `/sdlc <yêu cầu>` để chạy trọn quy trình với các agent trong `.claude/agents/`. Tài liệu sinh ra nằm ở `docs/`:
`docs/specs/` (yêu cầu) → `docs/design/` (thiết kế) → code + test → review → `CHANGELOG.md`.
