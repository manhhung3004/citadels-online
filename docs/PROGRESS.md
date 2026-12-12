# Tiến độ dự án — Citadels Online

> File bàn giao giữa các phiên làm việc. **Đọc file này đầu tiên khi tiếp tục.**
> Cập nhật lần cuối: 2026-12-11 (Unity thành client chính, gỡ UI web cũ — mục 29, 30).

## Trạng thái nhanh

- Game **chơi được trọn vẹn**: 2–7 người, phòng chơi, bot, chat, luật cổ điển đầy đủ.
- Version `3.0.0` (tag `v3.0.0`, 2026-12-05, nhánh `main-cloudflare`); các thay đổi sau đó nằm trong mục `[Unreleased]` của `CHANGELOG.md`.
- Test: `npm test` → 40 unit test + 1400 ván bot mô phỏng (có hết giờ ngẫu nhiên & Luật rừng), **tất cả pass**. Test giao diện chạy Edge thật: view `uxtest traymin clocktest sfx avatartest` (đọc kết quả qua tiêu đề trang).
- Git: mỗi tính năng 1 nhánh → người dùng tự tạo PR & merge trên GitHub (máy không có `gh`; đưa link `compare/main...<nhánh>?expand=1&title=…&body=…`). Chỉ commit/push khi được yêu cầu.

## Cách chạy

Node 18 của dự án nằm trong WSL (Ubuntu-24.04) — chạy npm/test ở đó. Windows có Node 24 chỉ dùng cho hook plugin Claude Code.

```bash
cd ~/game
npm start                 # http://localhost:3000
BOT_DELAY=5 npm start     # bot chơi siêu nhanh khi test
npm test                  # unit test + mô phỏng
```

Từ PowerShell: `wsl -d Ubuntu-24.04 -- bash -lc "cd ~/game && npm test"`.
Lỗi `EADDRINUSE` = server cũ còn chạy → `pkill -f "node server/index.js"`.
Sửa code server phải khởi động lại server; sửa client thì chỉ cần Ctrl+F5.

## Đã làm (theo thứ tự)

1. **Engine + server + client cơ bản** — luật cổ điển (8 nhân vật, 65 lá, 11 công trình tím), chọn nhân vật đúng theo số người, server quyết định mọi thứ, ẩn thông tin bí mật, bot, phòng chơi, chat, bot chơi thay khi có người rời.
2. **Giao diện v2** — icon game-icons.net (`public/icons.js`, sinh bằng `npm run icons`), lá bài có hình minh họa, thẻ nhân vật, thông báo lớn khi nhân vật lộ diện, hiệu ứng vàng/công trình, bục vinh danh. Font tiêu đề Playfair Display (Cinzel không có dấu tiếng Việt).
3. **Tốc độ bot** — Chậm/Vừa/Nhanh (2.6s / 1.7s / 0.9s), đổi được khi đang chơi.
4. **SDLC cho Claude Code** — `CLAUDE.md`, 6 agent (`.claude/agents/`), skill `/sdlc`, `/hotfix`, `/release`, `citadels-rules`; `test/` dùng `node:test`.
5. **Rõ ràng lượt chơi** — thanh tiến trình vòng (giai đoạn, thứ tự chọn, trạng thái 8 nhân vật + tóm tắt việc đã làm), bước ①→④ trong lượt của mình, diễn biến trực tiếp lượt người khác. Server ghi `history` (sự kiện từng lượt) và `lastRound`.
6. **Tên bot tiếng Anh** (Arthur, Merlin, Elena, Robin, Isabel, Edmund, Grace).
7. **Sửa chữ bị cắt** trên lá công trình (lá tự cao theo nội dung).
8. **Kiểm tra lộ nhân vật** — user nghi bị lộ; đã quét 600 ván: server KHÔNG lộ. Nguyên nhân gây nhầm là panel tóm tắt vòng trước → đã đổi thành "Xem lại vòng X · đã kết thúc", thu gọn mặc định. Thêm test quét rò rỉ cố định.
9. **Nhật ký có cấu trúc** — server `addLog(text, tone, extra)` với tone `round|reveal|info|gain|build|attack|crown|finish|muted`, `**...**` để nhấn mạnh; client nhóm theo vòng → lượt, tô màu theo tone, bộ lọc "Quan trọng".
10. **Nút "Luật chơi & mẹo"** — cửa sổ 4 tab (Luật chơi, Nhân vật, Công trình, Mẹo chơi); dữ liệu công trình lấy từ endpoint `/cards.json`.
11. **Đồ họa 3D (phiên 2)** — người dùng chọn "kết hợp cả hai":
    - Đợt 1 — `public/city3d.js` (Three.js 0.160): bàn tròn, khu đất mỗi người, 28 mẫu nhà low-poly (object `BUILD`), bóng đổ, OrbitControls, nhãn tên CSS2D đặt trước mỗi khu đất, nhà mọc/lún có bụi, khu đất người đang chơi phát sáng, vương miện bay, Lãnh chúa bấm nhà 3D để phá (raycast), nút bật/tắt 3D (localStorage `citadels-3d`).
    - Đợt 2 — hiệu ứng 2.5D trong `app.js`/`style.css`: lá bài nghiêng theo chuột + vệt sáng (`.tilt`), nhân vật lật 3D khi lộ diện (`.flipcard`), đồng xu bay (`flyCoins`), nút nổi khối.
    - Công cụ xem trước lưu vào repo: `npm run preview` + `scripts/preview/shoot.ps1`.
12. **Bảng chọn nhân vật bật lên + quạt bài** — `renderPicker()` (cửa sổ khi tới lượt chọn, `ui.pickerHidden` để tạm ẩn, hiệu ứng chia bài chỉ chạy 1 lần theo `ui.pickKey`); `renderHand()` giờ là khay cố định ở đáy màn hình (`.hand-tray .fan`, biến CSS `--rot/--arc/--ov` tính trong JS). Sửa lỗi nhãn 3D nhân đôi khi dựng lại bàn (phải gỡ `labelEl` thủ công). Preview: view `relayout` kiểm tra số nhãn.
13. **Ô thông tin của mình + lượt của mình dạng cửa sổ + nhật ký lớn** — `renderMeHud()` (góc dưới trái: nhân vật, cảnh báo bị ám sát/trộm, vàng/bài/công trình, 5 màu, trạng thái lượt); `renderTurnPopup()` (cửa sổ Nhận tài nguyên / chọn lá giữ / mục tiêu kỹ năng; `ui.turnPopupHidden`, `ui.abilityPopup`) + `renderDock()` (thanh điều khiển góc dưới phải). Khung hành động trên cùng giờ luôn là dải 1 dòng (`.action.slim`). Đã THỬ noti góc phải rồi BỎ theo yêu cầu (rối mắt) → thay bằng nhật ký to hơn, cột phải sticky, dòng mới sáng lên (`log[].id` từ server, `ui.freshFrom`). Preview views mới: `myturn keep ability dock logfresh`.
14. **Ô thông tin vào cột phải, chat thành nút** — màn ≥1021px: `renderMeHud` nằm trong `.side` (dưới nhật ký), khay bài `.hand-tray { right: 414px }` chỉ phủ cột chính, `has-dock` chừa chỗ thanh điều khiển; màn hẹp: ô thông tin vẫn nằm trong khay bài. Chat: `chatButton()` (badge chưa đọc theo `chat[].at` / `ui.chatSeenAt`) + `renderChatPop()`; phòng chờ vẫn hiện chat đầy đủ. Preview: `chat`, `chatbadge`.
15. **Bảng người chơi gọn + khay bài có khung** — `renderPlayer` thành hàng `.prow` (ô công trình nhỏ `.mt`); khay bài là khung bo góc cùng chất liệu; `placeTray()` đặt khay theo vị trí đo thật của `.main` (bố cục căn giữa tối đa 1600px).
16. **LUẬT CITADELS 2016** — target mặc định 7; `cards.js`: `DISTRICTS` (54 lá thường) + `UNIQUES` (kho 24 loại tím), `buildDeck(uniqueKeys?)` rút ngẫu nhiên `UNIQUE_PER_GAME`=14; `Game`: `citySize` (Đài kỷ niệm = 2), `buildCost` (Xưởng), `buildBlock` (Kho bí mật, Mỏ đá, Đài kỷ niệm, thiếu vàng), Chuồng ngựa không tính lượt xây, Mỏ vàng, Thư viện giữ tất cả, Phòng thí nghiệm +2, Nhà tế bần/Công viên cuối lượt, `scoreOf().extras` (điểm thưởng tím). Bỏ Nghĩa địa/Đại học. View mới: `players[].citySize`, `costs` (giá & lý do cho lá trên tay), `uniqueKeys`. `/cards.json` → `{ base, uniques, uniquePerGame }`. 15 unit test (6 test luật 2016). Chưa cài: nhân vật số 9 / bộ nhân vật thay thế, 6 công trình tím cần thao tác đặc biệt.
17. **Hover chống giật + lá bài phong cách 2016 (tự vẽ, KHÔNG dùng tranh gốc — bản quyền)** — app.js: `sceneSvg(key, color)` dựng cảnh SVG (trời theo màu, đồi/tháp sinh theo key, công trình tô gradient), gradient chung chèn 1 lần bằng `ensureSceneDefs()`; `cardHtml` có chồng xu giá `.cost/.cc`, dải tên `.banner`, ngọc màu `.gem`; `charCard(r, act, {off, desc, style})` khung vòm + số lớn `.c-rank`. Hover: lớp `.hov` do JS quản lý (`updateHov`, quạt bài chọn lá theo `offsetLeft`, lá khác giữ theo vị trí gốc), `restoreHov()` sau mỗi `render()` (lớp `.snap` tắt transition 2 frame); mọi phần tử trỏ được cần `data-k` ổn định. Hiệu ứng xuất hiện (`ENTER_SEL`) chỉ chạy lần đầu. KHÔNG dùng `:hover` để transform phần tử.
18. **27 nhân vật bản 2016 + số 9 + 8 người** (theo luật thegioiboardgame.vn) — `cards.js`: `CHARACTERS` theo key (rank, color, income), `BASE_CAST`, `castProblem(keys, n)`. `game.js` viết lại: `this.cast` {rank→key}, `maxRank`, lượt = `newTurn()` có `key`; kỹ năng switch theo `t.key`; Phù thủy (`bewitched`, `witchPi`, `afterResources()` → tiếp quản), Thẩm phán (`warrants`, tịch thu trong `placeDistrict`), Kẻ tống tiền (`threats`, action `threat`), Thầy phép (`t.peek`, action `wizardTake`), Nhà tiên tri (`t.seerGive`, action `give`), Hoàng đế (`giveCrown`, bắt buộc trước endTurn), Hồng y (`buildInfo().borrow`), Người thu thuế (`taxPool`), Nghệ sĩ (`card.beauty`, `value()`). `index.js`: `options.chars`, `maxPlayers` 8 khi có số 9. Client: `CHARS` lấy từ `g.cast`; `SKILL`/`TILE_MODE`/`MODE_HINT`, `abilityPopup()`, `skillMarks()` + `skillTile()`, `renderCastPicker()`, `charMarks()`, `CHAR_TIPS`. Preview: `lobby2 alt threat peek`. 30 unit test + 1400 ván mô phỏng + e2e 3 bộ nhân vật đều pass. Bộ nhân vật mặc định ngẫu nhiên mỗi ván (`options.castMode`, `randomCast`) và bí mật (`opts.secretCast`: mỗi người chỉ biết nhân vật đã thấy khi chọn / được nêu tên qua `charName` → `publicRanks`; mọi log dùng `charName` nên tự công khai số đó). Preview: `secret`. Đơn giản hóa (ghi trong README): Thẩm phán tự tịch thu, Hồng y tự chọn người mượn & lá trả, Hoàng đế bị ám sát tự trao vương miện cho người kế bên.

19. **Thoại theo phòng** (phiên 4) — `public/voice.js` (WebRTC mesh, Socket.IO bắt tay), `server/index.js` (`voice:join|leave|mute|signal`, `voice:peers`, `/ice.json`, `members[].voice`), UI `voiceCtl()` + huy hiệu `voiceBadge()` trên avatar + `updateVoiceDom()`. Đã kiểm tra: Edge headless 2 người với micro giả (`--use-fake-device-for-media-stream`, chạy thật bằng `--remote-debugging-port`, đọc kết quả qua `/json` title) — nối, nghe được, tắt mic, nối lại, rời thoại, rời phòng đều OK; script socket kiểm tra chặn tín hiệu khác phòng/giả danh/gói lớn. Chưa thử: điện thoại thật (iOS Safari), mạng 4G cần TURN.

20. **Skill bên thứ ba + giao diện 3D ít chữ** (phiên 4) — xem `.claude/skills/THIRD_PARTY.md` và `docs/design/2026-10-10-giao-dien-3d.md`. `renderStage()` (bàn 3D là sân khấu, `--stage-h`), `renderCallOrder()` → `.rail/.tok` + `ui.tokInfo`, `renderMeHud` chỉ icon + số, `City3D.update(g, { label })`, chất lượng 3D thích ứng (`lowEnd`, `measure()`, `kick()`/`busyUntil` → 30 FPS khi đứng yên). Người dùng chưa xem bản này — cần phản hồi (nhật ký vẫn nhiều chữ; có thể rút gọn tiếp).

21. **Tối ưu điện thoại iOS/Android** (phiên 5) — xem mục đầu `[Unreleased]` trong CHANGELOG. Chạm 2 bước cho quạt bài, bàn 3D cho cuộn trang + chụm phóng to, bố cục dọc/ngang, vùng an toàn, svh/dvh, ô nhập 16px. Đã kiểm tra bằng Edge giả lập cảm ứng (`shoot.ps1 -Touch`, view `touchtap`); **chưa thử trên máy thật** — cần người dùng thử iPhone (Safari) và Android (Chrome), nhất là chụm 2 ngón trên bàn 3D và thoại.

22. **Âm thanh, hiệu năng, khay bài, hết giờ** (phiên 5–6, đã merge, v1.2.0+) — `public/sfx.js` (hiệu ứng + nhạc nền Web Audio), bàn 3D chỉ vẽ dồn khi cảnh đổi, bấm "Bài trên tay" mở khay đang thu gọn, 90 giây mỗi lượt (`Game.timeout`, `syncTimer`).

23. **Phản hồi người chơi đợt 1** (phiên 6, đã merge vào main, phát hành v2.0.0) — server không còn sập vì gói tin lỗi (hàm bọc `on()`), gói trạng thái nhỏ hơn (80 dòng nhật ký + `mergeLog`), dọn phòng bỏ dở; UX gọn 1 màn hình (nút Rời luôn thấy, tài nguyên trên thanh điều khiển, kéo lá lên bàn để xây, tab/bảng trượt Thành phố & Nhật ký, bảng tên 3D mở thành phố); chế độ 🌲 Luật rừng NNHP; avatar; font không chân. Chưa có log máy chủ thật để xác nhận nguyên nhân sập — nếu còn sập, xin log (Render: tab Logs; Cloudflare: terminal `npm start`).

24. **Xác nhận kết thúc lượt** (2026-11-29, chưa commit) — nút Kết thúc lượt bấm 2 lần (`endTurnBtn`, `ui.endArmed`, giống nút Rời); tự kết thúc khi xong hết việc giữ nguyên. Preview: `endtest endarmed dockarmed`.
25. **Kubernetes** (2026-12-04) — `Dockerfile` + `k8s-manifest/` (Deployment 1 pod + Service NodePort 30080), hướng dẫn ở `docs/DEPLOY.md` cách 3. Chưa build thử image (user WSL không có quyền Docker) và chưa apply lên cluster thật.
26. **Cloudflare Workers (gói Free)** (2026-12-04, chưa commit) — người dùng chọn chạy hoàn toàn miễn phí. `server/room.js` (logic phòng dùng chung), `server/index.js` (Node + `ws`), `cf/worker.js` (Worker + Durable Object, hibernation, alarm, lưu ván), `public/net.js` (client WebSocket, thay socket.io). Đã test: 49 unit + 1400 mô phỏng, e2e Node & `wrangler dev`, tắt đột ngột giữa ván, giao diện thật trong Edge. **Chưa deploy lên Cloudflare thật** — cần người dùng `npx wrangler login` (OAuth trình duyệt) rồi `npm run cf:deploy` (docs/DEPLOY.md cách 4). Sau khi lên: thử thoại trên điện thoại thật qua HTTPS, xem `npx wrangler tail`, theo dõi mức dùng ở dashboard (Workers & Pages → citadels → Metrics).

27. **Màn chơi 1 bàn 3D, người chơi ngồi quanh bàn** (2026-12-04, nhánh `main-cloudflare`) — thiết kế duyệt trên Figma (file "Citadels Online — Giao diện mới (bản duyệt)", key `qdj5k0w0DQJsBZKjjUWZlm`), người dùng chốt **giữ màu hiện tại**, chỉ đổi bố cục. Code: `renderStage` / `renderCallBar` / `renderSeats` / `renderDock` + `turnActions` / `renderMenu` / `renderResults`; bỏ cột phải, ô thông tin cũ, bảng tên 3D, thanh vòng, bảng lượt `main`, khay thu gọn; CSS cũ dọn 546 rule. Kiểm tra: `npm test` pass; ảnh 1366 / 390×844 / 844×390 / 820×1180; view tự kiểm thử uxtest, endtest, autoendtest, clocktest, avatartest, touchtap, logscroll đạt (sfx: 2 mục nhạc nền false & searchtest treo — giống hệt bản HEAD cũ, do Edge headless). Lưu ý tên lớp CSS mới không được trùng lớp cũ (đã dính `.in-game`, `.seats`). 5 skill Figma trong `.claude/skills/`. **Việc tiếp:** người dùng chơi thử thật (nhất là điện thoại), góp ý vị trí ghế khi 6–8 người.
28. **Kiểm giao diện bằng ván mô phỏng** (2026-12-05, nhánh `main-cloudflare`) — `mkstates.js` sinh `window.SIM` (6 ván bot 2–8 người, ~380 trạng thái); view `uisim` + `scripts/preview/uisim.ps1` kiểm 7 cỡ màn, hiện OK hết. Sửa: lá bài cao bằng nhau, nhãn lý do không tràn, ghế bàn 6–8 người (`.table-seats.many`) trên điện thoại dọc/ngang. Sau đó: trỏ lá bài không còn giật (`lockFan`, view `hovtest`), lá cách nhau 6px, bong bóng ghế sát mép, ghế gọn khi vùng bàn thấp (container query). Ván mô phỏng sinh ngẫu nhiên mỗi lần chạy `npm run preview` → số trạng thái trong báo lỗi chỉ đúng với lần chạy server đó.
29. **Dọn skill + bản thử giao diện Unity** (2026-12-11, chưa commit) — người dùng chê giao diện xấu, muốn thử Unity (đã được báo: máy chưa cài Unity, WebGL nặng hơn nhiều, phải viết lại client). Skill: chỉ giữ `sdlc hotfix release citadels-rules systematic-debugging` (gỡ 29 skill bên thứ ba + lệnh `/revise-claude-md`; tắt plugin `example-skills` trong `~/.claude/settings.json`). Unity: thư mục `unity/` (xem `unity/README.md`) — client C# dùng chung giao thức WebSocket, không scene (tự dựng lúc Play), bàn 3D bằng khối cơ bản, uGUI dựng bằng code, build WebGL vào `public/unity/` (gitignore). Sau đó cài Unity 6000.3.30f1 + WebGL (`D:\Unity`, qua Unity CLI, license Personal của người dùng), build WebGL thành công — bản build commit trong `public/unity/` (bỏ khỏi gitignore), chạy tại `/unity/` trên Cloudflare. Đã chạy thử thật bằng Edge headless + CDP (script tạm: tạo phòng → 3 bot → vào ván → chọn nhân vật đều chạy). Sửa: shader Standard bị cắt khi build (màu hồng) → vật liệu `Assets/Resources/Base.mat`; template trang `Assets/WebGLTemplates/Citadels`. Còn: màn "Made with Unity" lúc mở, camera giữ góc xoay của phòng chờ khi vào ván, nhãn ghế đè khu của mình. **Việc tiếp:** người dùng chơi thử bản Unity rồi quyết định đi tiếp Unity hay quay lại làm đẹp bản web (mẫu nhà CC0 như Kenney dùng được cho cả hai).
30. **Unity thành client chính, gỡ UI web cũ** (2026-12-11, nhánh `main-cloudflare`) — người dùng chọn "xoá hẳn UI cũ ngay" (đã được báo các phần còn thiếu). Bản build Unity ở `public/` (trang chính). Làm đẹp: nhà Kenney Fantasy Town Kit (CC0, 30 mảnh trong `unity/Assets/Resources/Kenney`), hình lá bài chụp từ mẫu nhà (`Table.Art`), camera 40°, bàn tròn mịn, viền tối, tắt splash. Cách làm: Editor mở bản ở ổ D + gói `com.unity.pipeline` → CLI biên dịch / Play / chụp màn hình trong vài giây (`unity/README.md`); 7 skill Unity trong `.claude/skills/`. Workers Builds: Build command phải để trống. **Việc tiếp (theo ưu tiên):** bù kỹ năng nhiều bước cho nhân vật (Pháp sư, Lãnh chúa, Thẩm phán, Kẻ tống tiền, Gián điệp, Thầy phép, Nhà tiên tri…), chat, âm thanh, tuỳ chọn phòng, xem thành phố / nhật ký; thử trên điện thoại thật (bản WebGL ~11,6MB, WASM 9,1MB — gói pipeline có thể làm nặng thêm, xem skill `optimize-web`); cân nhắc URP + hậu kỳ (skill `migrate-birp-to-urp`, `urp-postprocessing`).
31. **Tối ưu bản web** (2026-12-11) — 11,9MB → 7,0MB (WASM 9,1 → 5,1MB), Brotli + server gửi `Content-Encoding: br` (Node + Worker `run_worker_first`), cắt code High, LTO, Wasm 2023, chất lượng High, vẽ thưa khi đứng yên. Đã chạy thử trên Node (có / không nhận br) và `wrangler dev`; chưa thử trên Cloudflare thật và điện thoại thật. `AgentScripts/PreFlight.cs` đọc lại các thiết lập.
32. **Bản Unity bù đủ lối chơi + làm đẹp** (2026-12-12) — đủ kỹ năng nhân vật (payload kiểm với engine cho 20 trường hợp), chat / nhật ký / thành phố / luật chơi, tuỳ chọn phòng, hiệu ứng (`Anim.cs`), tượng 27 nhân vật, icon game-icons trên huy hiệu màu (người dùng chọn kiểu B trong trang so 8 bộ), bỏ ô góc trên trái, ô của mình xuống góc dưới trái. Còn thiếu: thoại, âm thanh, avatar. **Việc tiếp:** tên lá dài (vd "Trạm giao thương") tràn dải màu → thu chữ; người dùng có hỏi tìm mô hình nhân vật 3D CC0 giống người thật hơn (chưa làm, đang dùng tượng kiểu quân cờ); build khi đang làm nên tắt LTO (build có LTO 10–25 phút).
33. **Nhãn ghế gọn, soi công trình, hoạt ảnh + avatar + xác nhận** (2026-12-12, nhánh `main-cloudflare`) — commit 6686d27: nhãn ghế người khác nhỏ / mờ ngoài mép bàn, sáng khi tới lượt; rê / bấm nhà trên bàn để soi (`DistrictTag`, `Table.Picked`); `CitadelsBuild.BuildFast()` (không LTO, ~8 phút). Tiếp theo: ngân khố + chồng bài úp giữa bàn, xu lật bay vòng cung từ ngân khố (bị trộm: bay từ chồng xu người mất; trả tiền xây: bay về ngân khố), lá úp bay từ chồng bài tới khu đất khi rút (`Anim.Arc` / `Anim.Fly`), lá mới bay vào tay (`Hover.enter`), banner nhân vật có huy hiệu; trang đầu / phòng chờ bày sẵn vòng nhà + 8 tượng (`Table.Showcase`); avatar (8 nhân vật gốc, chọn ở trang đầu, lưu `PlayerPrefs`, gửi `avatar` khi tạo / vào phòng — server có sẵn; bot / chưa chọn: nhân vật cố định theo tên) hiện ở phòng chờ, nhãn ghế, ô của mình; hộp xác nhận khi bấm Rời và khi Kết thúc lượt mà còn quyền chưa dùng (xây được, thu thuế, kỹ năng, Phòng thí nghiệm, Lò rèn). **Việc tiếp:** âm thanh, thoại; trang trí khu đất (đèn lồng, hàng rào — mảnh Kenney `lantern` `fence` `hedge` `rock-small` có sẵn, chưa dùng); thử điện thoại thật.

## Điểm cần nhớ khi sửa code

- Mọi hành động: `Game.act()` → thêm cả `botAction` (nếu bot cần) → `renderAction` → case `data-act` trong click handler.
- Mỗi hành động có ý nghĩa nên gọi cả `addLog(...)` (nhật ký) và `note(...)` (tóm tắt lượt trên thanh tiến trình).
- `viewFor()` là ranh giới bảo mật; test `không bao giờ lộ nhân vật...` sẽ bắt lỗi rò rỉ.
- Client vẽ lại toàn bộ `#app` mỗi lần nhận state; trạng thái UI cục bộ nằm trong object `ui` (mode, logOpen, logFilter, rulesOpen...). Cửa sổ luật chơi vẽ riêng vào `#modal`, overlay thông báo vào `#overlay`.
- Đơn giản hóa so với luật giấy: Nghĩa địa tự động, Kiến trúc sư nhận 2 lá đầu lượt, bài bỏ xuống đáy chồng.

## Công cụ kiểm tra giao diện

Công cụ preview của UI web cũ (`scripts/preview/`) đã gỡ cùng UI cũ (2026-12-11). Giờ soi giao diện bằng Unity Editor + gói Pipeline (Play Mode, `capture game_view`) — xem `unity/README.md`. Chạy thử bản WebGL: Edge headless qua DevTools (CDP) — script tạm trong scratchpad, nhớ tắt Edge headless sau khi chạy; Unity WASM tải lâu trên SwiftShader → chờ ~10 giây sau khi tải xong rồi mới bấm.

## Việc tiếp theo (gợi ý, theo ưu tiên)

0a. **Song ngữ VI/EN** (xem CHANGELOG và quy ước trong CLAUDE.md): server gửi `text`+`en`, `events`+`eventsEn`, `{vi,en}` lỗi; client `tx()`. Thêm chữ mới nhớ viết cả tiếng Anh. Cần người dùng đọc thử bản tiếng Anh.
0. Người dùng **chơi thử bộ nhân vật 2016** (chọn ở phòng chờ) và phản hồi; cân nhắc cho Thẩm phán / Hồng y / Hoàng đế bị ám sát tự chọn thay vì tự động. Còn thiếu 6 công trình tím 2016 (Hang trộm, Giàn giáo, Kho vũ khí, Nghĩa trang, Bảo tàng, Nhà hát).
1. Người dùng **chơi thử bản 3D** và phản hồi (góc camera, kích thước nhà, hiệu năng máy yếu).
2. **Commit lần đầu** khi người dùng hài lòng, rồi chốt `[Unreleased]` thành `1.2.0` (`/release minor`).
3. Ý tưởng 3D tiếp: camera tự bay tới thành phố người đang chơi; hiệu ứng ám sát/trộm trong cảnh 3D; trời ngày/đêm theo vòng; mô hình chi tiết hơn cho công trình tím.
4. Kiểm tra trên điện thoại thật: khung 3D (cảm ứng xoay/zoom), overlay thông báo, cửa sổ luật chơi.
4. Nghĩa địa: hỏi người chơi có muốn trả 1 vàng không (hiện tự động).
5. Âm thanh / rung nhẹ khi đến lượt mình.
6. Chơi qua Internet: deploy (Render/Railway/Fly.io/VPS — cần WebSocket, 1 instance vì phòng lưu trong RAM), hoặc tạm `cloudflared tunnel --url http://localhost:3000`.
7. Bot thông minh hơn (đoán nhân vật, nhắm người dẫn đầu).
8. Lưu phòng ra file/Redis để restart server không mất ván.

## Sở thích của người dùng (rút ra từ các phiên)

- Giao tiếp và toàn bộ giao diện bằng **tiếng Việt**.
- Rất quan tâm **giao diện đẹp và dễ hiểu**: phải biết rõ đang lượt ai, làm gì, điều gì thay đổi.
- Muốn quy trình phát triển chuẩn (SDLC) với agent/skill của Claude Code.
