# Đưa Citadels Online lên Cloudflare — đánh giá & kế hoạch

> Trạng thái: **đã làm phương án B, chạy hoàn toàn trên gói Free** (người dùng chọn 2026-12-04: không Containers, không Paid, không D1, tên miền `*.workers.dev`). Đo thực tế: mỗi bước p99 1,4 ms CPU (tối đa 3 ms) ở ván 8 người → dưới giới hạn 10 ms của gói Free. Ngày: 2026-12-04. Giá/giới hạn tra trên trang Cloudflare cùng ngày (nguồn cuối file).

## 1. Kết luận nhanh

- **Workers + Durable Objects (DO) hợp với game này** — mỗi phòng chơi = 1 Durable Object (1 "máy chủ mini" giữ trạng thái phòng, nhận WebSocket của người trong phòng). Đúng mô hình hiện tại (`rooms` trong RAM, 1 phòng = 1 nguồn sự thật), lại thêm được thứ hiện chưa có: **ván không mất khi deploy / khởi động lại**.
- **D1 không cần** cho việc chơi. Mỗi DO có sẵn SQLite riêng (đọc/ghi tại chỗ, nhất quán mạnh) — đủ để lưu ván. D1 chỉ đáng dùng sau này nếu muốn **lịch sử ván / bảng xếp hạng / danh sách phòng công khai** (truy vấn xuyên nhiều phòng).
- **Không chạy thẳng code hiện tại trên Workers được**: Workers không có `http.createServer`, Socket.IO server không chạy trên đó. Phải thay lớp mạng (Socket.IO → WebSocket gốc) — engine luật (`game.js`, `bot.js`, `cards.js`) là JS thuần, **mang sang nguyên vẹn**.
- Có đường tắt: **Cloudflare Containers** chạy luôn `Dockerfile` vừa viết, gần như không sửa code — nhưng tốn $5/tháng và vẫn mất ván khi container ngủ / deploy.

**Đề xuất:** làm phương án B (Workers + DO). Nếu cần online ngay trong tuần, dựng tạm phương án A rồi chuyển.

## 2. Hiện trạng code (cái gì phải đổi)

| Phần | Phụ thuộc | Sang Cloudflare |
|---|---|---|
| `server/game.js`, `bot.js`, `cards.js` (~1.700 dòng) | không dùng API Node | giữ nguyên; chỉ thêm lưu/khôi phục trạng thái (`publicRanks`, `seen` là `Set` → cần chuyển khi ghi JSON) |
| `server/index.js` (406 dòng) | Express + Socket.IO + `setTimeout` | viết lại thành Worker + class DO `Room`; logic xử lý sự kiện giữ gần như nguyên |
| `public/app.js`, `voice.js` | `io()`, `socket.emit/on` (6 sự kiện nhận: `connect`, `disconnect`, `state`, `errorMsg`, `voice:peers`, `voice:signal`) | thay bằng 1 lớp nhỏ cùng API `emit/on` chạy trên WebSocket gốc + tự nối lại |
| `/vendor/three` (phục vụ từ `node_modules`, 954 file) | Express static | chép 3 file cần dùng vào thư mục tĩnh lúc build |
| `/ice.json` (TURN từ biến môi trường) | | Worker gọi API TURN của Cloudflare sinh credential ngắn hạn |

## 3. So sánh phương án

| | A. Containers (bê nguyên) | **B. Workers + Durable Objects** | C. Cloudflare Tunnel (đã có, `DEPLOY.md` cách 1) |
|---|---|---|---|
| Sửa code | ~0 (dùng `Dockerfile` + Worker ~20 dòng chuyển request vào container) | thay lớp mạng server + client | 0 |
| Công sức | ~0,5–1 ngày | ~4–6 ngày | 0 |
| Chi phí | Workers Paid **$5/tháng** (bắt buộc) + vài chục cent vượt mức | **Free** chạy được để thử; khuyên Paid **$5/tháng** khi dùng thật (xem rủi ro 1) | 0 (máy nhà phải bật) |
| Ván đang chơi mất khi | container ngủ (`sleepAfter`) hoặc deploy | **không mất** — trạng thái lưu trong SQLite của DO, người chơi tự nối lại | tắt máy / tắt terminal |
| Khởi động lạnh | vài giây sau khi ngủ | ~mili-giây | — |
| Nhiều phòng | 1 container chứa mọi phòng | mỗi phòng 1 DO, đặt gần người tạo phòng | 1 máy |
| Thoại (cần HTTPS) | có | có | có |

## 4. Kiến trúc phương án B

```
Trình duyệt ──HTTPS──► Worker (citadels)
                         ├─ file tĩnh public/ (Workers Static Assets, miễn phí)
                         ├─ GET  /cards.json, /ice.json
                         ├─ POST /api/rooms      → sinh mã phòng, khởi tạo DO
                         └─ GET  /ws?room=K7QX&id=…  ──WebSocket──► Durable Object "Room" (idFromName(mã phòng))
                                                                     ├─ room: members, options, chat, game (Game)
                                                                     ├─ sockets: playerId → WebSocket
                                                                     ├─ hẹn giờ bot + 90 giây/lượt
                                                                     └─ ctx.storage (SQLite): ảnh chụp phòng sau mỗi thay đổi
```

- Giao thức: mỗi tin WebSocket là JSON `{ ev, data }` — tên sự kiện giữ nguyên như Socket.IO hiện tại (`hello`, `create`, `join`, `action`, `chat`, `voice:*`…), nên handler chuyển gần như 1-1.
- Giữ nguyên các lớp bảo vệ của `on()`: giới hạn tần suất theo sự kiện, gói tối đa 64KB, bắt lỗi từng handler.
- `playerRoom` (map toàn cục người → phòng) bỏ đi: client tự nhớ mã phòng (sessionStorage, cạnh `citadels-id`) và nối lại `/ws?room=…`. Mất kiểm tra "Bạn đang ở phòng khác" phía server — chấp nhận được.
- Dọn phòng bỏ dở: alarm 10 phút không còn người thật → `deleteAll()` (thay `setInterval` hiện tại).
- Hẹn giờ: giai đoạn đầu dùng `setTimeout` trong DO (DO sống suốt lúc còn WebSocket mở). Khi DO bị khởi động lại (deploy), khôi phục từ ảnh chụp và đặt lại đồng hồ theo `deadlineAt` đã lưu.

## 5. Kế hoạch triển khai (phương án B)

| Bước | Việc | Ước lượng |
|---|---|---|
| 0. Chuẩn bị | Tài khoản Cloudflare; cài `wrangler`; nâng Node trong WSL lên 20/22 (Node 18 hết hỗ trợ, wrangler mới đòi Node mới hơn — kiểm tra lúc cài); chọn tên miền (`*.workers.dev` miễn phí hoặc tên miền riêng) | 0,5 ngày |
| 1. Tách logic phòng khỏi Socket.IO | `server/rooms.js`: chuyển các handler + `broadcast` / `scheduleBots` / `syncTimer` vào 1 class `Room` nhận hàm `send(playerId, ev, data)` từ bên ngoài. `index.js` còn là lớp Socket.IO mỏng → **vẫn chạy local, k8s, `npm test` như cũ**. Thêm test cho `Room` bằng transport giả. `Game`: thêm lưu/khôi phục (Set ↔ mảng) + test | 1–1,5 ngày |
| 2. Worker + Durable Object | `cf/worker.js` + `wrangler.jsonc`: file tĩnh, `/cards.json`, `/ice.json`, `POST /api/rooms`, `/ws` → DO. DO `Room` dùng lại `server/rooms.js`, lưu ảnh chụp vào `ctx.storage`, alarm dọn phòng. Script build chép 3 file three.js | 1,5–2 ngày |
| 3. Client | `public/net.js`: lớp `emit/on` trên WebSocket, sự kiện `connect`/`disconnect`, tự nối lại (chờ tăng dần), nhớ mã phòng; luồng Tạo phòng (gọi `/api/rooms` rồi nối) / Vào phòng; bỏ thẻ `socket.io.js`. `voice.js` không phải sửa nếu lớp mới giữ đúng API | 1 ngày |
| 4. Kiểm thử & lên mạng | `wrangler dev` chạy local; ván thật 2–3 trình duyệt + bot; thử deploy giữa ván (phải nối lại & chơi tiếp được); thoại trên điện thoại thật qua HTTPS; `wrangler deploy`; cập nhật `DEPLOY.md`, `CLAUDE.md` | 1 ngày |
| 5. (Tùy chọn, sau) | WebSocket Hibernation + alarm thay `setTimeout` để giảm chi phí; D1 cho lịch sử ván / bảng xếp hạng | — |

Tổng: **~5–6 ngày làm việc**. Bước 1 có ích kể cả khi không đi Cloudflare (tách mạng khỏi logic, dễ test).

## 6. Chi phí ước tính

Giả định nhóm bạn: ~10 ván/ngày × 45 phút, mỗi lúc 1–2 phòng.

| Hạng mục | Mức dùng ước tính | Free | Paid ($5/tháng) |
|---|---|---|---|
| Thời gian DO chạy (128MB × thời gian có người nối) | 10 × 2.700 s × 0,125 GB ≈ 3.400 GB-s/ngày | 13.000 GB-s/ngày | 400.000 GB-s/tháng kèm gói |
| Request (tin WebSocket gửi lên tính 20 tin = 1 request) | vài nghìn/ngày | 100.000/ngày | 1 triệu/tháng kèm gói |
| Lưu trữ DO (SQLite) | vài MB | 5 GB | dư |
| File tĩnh | — | miễn phí | miễn phí |
| TURN cho thoại (Cloudflare Realtime) | chỉ khi mạng chặn kết nối thẳng | 1.000 GB/tháng miễn phí, sau đó $0,05/GB | như Free |

→ Free đủ về **số lượng**; vướng duy nhất là giới hạn CPU (rủi ro 1).

## 7. Rủi ro & cách xử lý

1. **Free: 10 ms CPU mỗi lần gọi** (DO cũng chịu giới hạn này). Mỗi lần gửi trạng thái phải dựng `viewFor` + JSON ~20–28KB cho tối đa 8 người → có thể chạm 10 ms ở ván đông. Đo trong bước 4; nếu vượt → Workers Paid ($5/tháng, giới hạn 30 giây).
2. **Deploy khởi động lại mọi DO** → WebSocket đứt. Xử lý: ảnh chụp sau mỗi thay đổi + client tự nối lại; kiểm thử bắt buộc ở bước 4.
3. **Mất đường dự phòng long-polling của Socket.IO**: mạng chặn hẳn WebSocket sẽ không vào được (hiếm, WebSocket qua cổng 443 của Cloudflare thường thông).
4. **Hai môi trường chạy** (Node cho local/k8s, Workers cho Cloudflare) → tránh lệch nhờ `server/rooms.js` dùng chung; `npm test` vẫn chạy trên Node.
5. **Lưu `Game` ra JSON**: các trường `Set` / tham chiếu chéo phải chuyển đúng — có test riêng khôi phục giữa ván rồi chơi tiếp tới hết (chạy kèm mô phỏng 1.400 ván).

## 8. Cần anh/chị quyết

1. Chọn **B** (làm đúng, ~5–6 ngày) hay **A trước rồi B** (online sau ~1 ngày, $5/tháng)?
2. Chấp nhận Workers Paid **$5/tháng** ngay từ đầu, hay thử Free trước rồi đo CPU?
3. Dùng `*.workers.dev` hay tên miền riêng (tên miền phải quản lý DNS trên Cloudflare)?
4. Có muốn lịch sử ván / bảng xếp hạng (D1) không — nếu có, để thành bước sau.

## Nguồn

- Durable Objects — giá & gói Free: <https://developers.cloudflare.com/durable-objects/platform/pricing>, <https://developers.cloudflare.com/changelog/2025-04-07-durable-objects-free-tier>
- Durable Objects — giới hạn: <https://developers.cloudflare.com/durable-objects/platform/limits>
- Workers — giá & giới hạn: <https://developers.cloudflare.com/workers/platform/pricing/>, <https://developers.cloudflare.com/workers/platform/limits/index.md>
- Containers — giá, GA 13/04/2026: <https://developers.cloudflare.com/containers/pricing/>, <https://developers.cloudflare.com/changelog/post/2026-04-13-containers-sandbox-ga/>
- TURN (Cloudflare Realtime): <https://developers.cloudflare.com/realtime/pricing/>, <https://developers.cloudflare.com/realtime/turn/faq/>
