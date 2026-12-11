# Đưa game lên Internet

Không cần domain, server hay IP public. Nên dùng **Cách 4 — Cloudflare Workers** (miễn phí, link cố định, deploy không mất ván); 2 cách dưới đây vẫn dùng được:

| | Cách 1 — Cloudflare Quick Tunnel | Cách 2 — Render.com |
|---|---|---|
| Thời gian làm | ~2 phút | ~15 phút (lần đầu) |
| Game chạy ở đâu | Máy của bạn (phải bật trong lúc chơi) | Máy chủ của Render |
| Link | Đổi mỗi lần chạy (`https://xxxx.trycloudflare.com`) | Cố định (`https://<tên>.onrender.com`) |
| Chi phí | Miễn phí, không cần tài khoản | Miễn phí, cần tài khoản GitHub + Render |
| Hạn chế | Tắt máy / tắt terminal là mất link | Ngủ sau 15 phút không ai vào; lần vào đầu chờ 30–50 giây; ván đang chơi mất khi server ngủ/khởi động lại |

Cả hai cách đều chạy được WebSocket, bàn 3D và **thoại** (cả hai đều là HTTPS — trình duyệt chỉ cho dùng micro trên HTTPS hoặc `localhost`; vào qua `http://<IP-LAN>:3000` thì không bật thoại được).

---

## Cách 1 — Cloudflare Quick Tunnel (chơi ngay từ máy mình)

Cloudflare tạo một đường hầm từ Internet vào `localhost:3000` trên máy bạn và cấp một link HTTPS tạm thời.

### Cài đặt (chỉ làm 1 lần, trong WSL)

```bash
curl -L https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-linux-amd64 -o ~/cloudflared
chmod +x ~/cloudflared
~/cloudflared --version   # kiểm tra đã chạy được
```

> Trên Windows (không dùng WSL) có thể cài bằng `winget install Cloudflare.cloudflared` rồi chạy lệnh `cloudflared` y hệt bên dưới.

### Mỗi lần muốn chơi

Mở **2 terminal WSL**:

```bash
# Terminal 1 — chạy game
cd ~/game && npm start
# → "Citadels server chạy tại http://localhost:3000"
```

```bash
# Terminal 2 — mở đường hầm
~/cloudflared tunnel --url http://localhost:3000
```

Terminal 2 sẽ in ra một khung có dòng dạng:

```
Your quick Tunnel has been created! Visit it at:
https://random-words-1234.trycloudflare.com
```

Gửi link đó cho bạn bè. Tạo phòng như bình thường rồi bấm **Sao chép link mời** — link mời sẽ tự dùng địa chỉ `trycloudflare.com`.

### Dừng

Bấm `Ctrl+C` ở cả 2 terminal. Link cũ hết hiệu lực; lần sau chạy lại sẽ có link mới.

### Lỗi thường gặp

| Hiện tượng | Cách xử lý |
|---|---|
| `Cổng 3000 đang bị chiếm` khi `npm start` | `fuser -k 3000/tcp` rồi chạy lại (hoặc `PORT=3001 npm start` và tunnel tới `http://localhost:3001`) |
| Link báo lỗi 502 / 1033 | Terminal 1 chưa chạy hoặc đã tắt — chạy lại `npm start` |
| Bạn bè vào được nhưng bị "Mất kết nối" liên tục | Mạng chặn WebSocket (Wi-Fi công ty, proxy); thử mạng khác (4G) |
| Máy ngủ / tắt WSL | Link chết; tắt chế độ ngủ của máy trong lúc chơi |

---

## Cách 2 — Render.com (link cố định)

> **Đã tắt từ v3.0.0:** `render.yaml` đã được comment (bản chính chạy trên Cloudflare — cách 4). Muốn dùng lại Render: bỏ dấu `# ` trong `render.yaml` rồi làm như dưới. Bản v2 cũ vẫn chạy ở Render tới khi bấm **Suspend** trong dashboard.

Repo đã có sẵn những gì Render cần:

- `package.json`: `npm start` chạy `node server/index.js`, `engines.node >= 18`.
- Server đọc cổng từ biến môi trường `PORT` (Render tự đặt).
- `render.yaml`: cấu hình dịch vụ web gói miễn phí (Render đọc file này khi tạo bằng *Blueprint*).

### Bước 1 — Đưa code lên GitHub

1. Tạo tài khoản tại <https://github.com> (nếu chưa có).
2. Bấm **New repository** → đặt tên, ví dụ `citadels-online` → chọn **Private** hoặc **Public** → **không** tick "Add a README" → **Create repository**.
3. Trong WSL, tại thư mục game:

```bash
# Chỉ làm 1 lần trên máy: khai báo tên & email cho commit (dùng email GitHub của bạn)
git config --global user.name "Tên của bạn"
git config --global user.email "email-github@example.com"

cd ~/game
git add -A
git commit -m "Citadels Online: phiên bản đầu tiên"
git branch -M main
git remote add origin https://github.com/<tên-github-của-bạn>/citadels-online.git
git push -u origin main
```

Khi `git push` hỏi mật khẩu: GitHub không nhận mật khẩu tài khoản nữa — tạo **Personal access token** tại
GitHub → Settings → Developer settings → Personal access tokens → *Tokens (classic)* → Generate (tick quyền `repo`),
rồi dán token vào chỗ hỏi mật khẩu. (Hoặc cài GitHub CLI: `gh auth login`.)

### Bước 2 — Tạo dịch vụ trên Render

1. Vào <https://render.com> → **Get Started** → đăng nhập bằng GitHub.
2. Chọn **New +** → **Blueprint** → chọn repo `citadels-online` → Render đọc `render.yaml` → **Apply**.
   - (Hoặc **New +** → **Web Service** → chọn repo, điền: Runtime **Node**, Build `npm install`, Start `npm start`, Instance **Free**.)
3. Chờ build ~2–3 phút. Khi trạng thái là **Live**, link nằm ở đầu trang: `https://citadels-online-xxxx.onrender.com`.

### Bước 3 — Cập nhật phiên bản mới

Mỗi khi sửa code xong:

```bash
git add -A && git commit -m "mô tả thay đổi" && git push
```

Render tự build và deploy lại (mất ~2 phút; các ván đang chơi sẽ bị mất khi server khởi động lại).

### Lưu ý gói miễn phí

- Server **ngủ sau 15 phút** không có ai truy cập. Người đầu tiên vào lại phải chờ 30–50 giây.
- Phòng chơi lưu trong bộ nhớ: server ngủ / deploy lại = mất các phòng đang chơi. Nên deploy khi không có ai đang chơi.
- Chỉ chạy **1 instance** (phòng lưu trong RAM của 1 tiến trình) — không bật scale nhiều instance.
- Mỗi tháng gói miễn phí có giới hạn giờ chạy; chơi giữa bạn bè thường không chạm tới.

---

## Cách 3 — Kubernetes (NodePort)

Có sẵn `Dockerfile` và thư mục `k8s-manifest/` (`deployment.yaml` + `service.yaml` kiểu NodePort cổng `30080`).

```bash
# 1. Build image rồi đưa lên registry mà cluster kéo được
docker build -t <registry>/citadels-online:3.0.0 .
docker push <registry>/citadels-online:3.0.0
#    (cluster thử nghiệm: kind load docker-image ... / minikube image load ... thay cho push)

# 2. Sửa dòng image: trong k8s-manifest/deployment.yaml cho đúng tên ở trên, rồi apply
kubectl create namespace citadels
kubectl -n citadels apply -f k8s-manifest/
kubectl -n citadels get pods,svc      # chờ pod Running 1/1

# 3. (Tùy chọn) TURN cho thoại — xem mục TURN bên dưới
kubectl -n citadels create secret generic citadels-turn \
  --from-literal=TURN_URLS=... --from-literal=TURN_USERNAME=... --from-literal=TURN_CREDENTIAL=...
kubectl -n citadels rollout restart deployment/citadels
```

Vào game: `http://<IP-của-node-bất-kỳ>:30080` (mở cổng 30080 trên firewall của node nếu cần).

Lưu ý:
- **Luôn 1 pod** (phòng lưu trong RAM). Cập nhật dùng `Recreate`: pod cũ tắt rồi pod mới mới chạy → các ván đang chơi bị mất, nên cập nhật lúc không ai chơi.
- NodePort là **HTTP**: chơi được bình thường nhưng trình duyệt **không cho bật micro** (thoại cần HTTPS). Muốn có thoại thì đặt sau Ingress/Load balancer có TLS — nhớ bật WebSocket và timeout đọc dài (mỗi người giữ 1 WebSocket suốt ván).

---

## Cách 4 — Cloudflare Workers (miễn phí, khuyên dùng)

Game chạy trên Cloudflare: mỗi phòng là 1 Durable Object, ván được lưu lại sau mỗi bước nên **deploy / Cloudflare khởi động lại không mất ván** (mọi người rớt vài giây rồi tự vào lại). Link HTTPS cố định → thoại dùng được.

### Lần đầu

```bash
cd ~/game
source ~/.nvm/nvm.sh        # wrangler cần Node ≥ 22 (nvm có sẵn Node 24); npm test / npm start vẫn dùng Node 18 như cũ
npx wrangler login          # mở trình duyệt để đăng nhập / tạo tài khoản Cloudflare (miễn phí, không cần thẻ)
                            # không tự mở thì chép link nó in ra vào trình duyệt
npm run cf:deploy           # lần đầu Cloudflare hỏi đặt tên subdomain workers.dev → nhập 1 tên bất kỳ
```

Xong sẽ có link dạng `https://citadels-online.<subdomain>.workers.dev` — gửi cho bạn bè.

> Deploy tự động từ GitHub (Workers Builds) thay vì chạy lệnh trên máy: dashboard → Workers & Pages → Create → Import a repository → chọn repo; **Project name** phải trùng `name` trong `wrangler.jsonc` (`citadels-online`), **Build command** để trống (client là bản build Unity đã commit trong `public/`; trước 2026-12-11 là `node scripts/cf-vendor.js` — script này đã xoá), **Deploy command** `npx wrangler deploy`, **Production branch** `main-cloudflare`. Mỗi lần push lên nhánh đó Cloudflare tự deploy.

### Cập nhật phiên bản mới

```bash
cd ~/game && source ~/.nvm/nvm.sh && npm run cf:deploy
```

Xem log máy chủ khi có lỗi: `npx wrangler tail`. Chạy thử bản Cloudflare ngay trên máy (không cần tài khoản): `npm run cf:dev` → http://127.0.0.1:8787.

### Gói Free — không tốn tiền

- Không cần thẻ thanh toán. Gói Free **vượt giới hạn thì báo lỗi, không tính tiền** — đừng bấm nâng cấp lên Workers Paid.
- Giới hạn mỗi ngày (đặt lại 7 giờ sáng giờ Việt Nam): 100.000 request (tin nhắn WebSocket gửi lên tính 20 tin = 1 request), 13.000 GB-giây thời gian chạy Durable Object, 5 GB lưu trữ. Nhóm bạn chơi ~10 ván/ngày dùng chưa tới 10%.
- Không dùng D1, KV hay TURN của Cloudflare (TURN của Cloudflare tính phí khi vượt mức miễn phí). Cần TURN cho thoại thì dùng dịch vụ TURN miễn phí bên ngoài, khai báo bằng `npx wrangler secret put TURN_URLS` (và `TURN_USERNAME`, `TURN_CREDENTIAL`) — xem mục TURN bên dưới.

---

## Thoại: khi có người không nghe được (TURN)

Thoại nối thẳng giữa các trình duyệt (WebRTC), server chỉ làm trung gian bắt tay nên không tốn băng thông server.
Phần lớn mạng nhà / Wi-Fi nối thẳng được. Một số mạng (4G của vài nhà mạng, Wi-Fi công ty) chặn kết nối thẳng —
khi đó huy hiệu micro của người kia chuyển **xám** ("không nối được"). Cách khắc phục là thêm máy chủ chuyển tiếp **TURN**:

1. Đăng ký một dịch vụ TURN có gói miễn phí, ví dụ Metered.ca (Open Relay) hoặc Cloudflare Calls TURN, lấy địa chỉ + username + credential.
2. Trên Render: dịch vụ → **Environment** → thêm biến (đây là thông tin bí mật, **không** ghi vào code / `render.yaml`):

| Biến | Ví dụ |
|---|---|
| `TURN_URLS` | `turn:global.relay.metered.ca:80,turns:global.relay.metered.ca:443?transport=tcp` (nhiều địa chỉ cách nhau bằng dấu phẩy) |
| `TURN_USERNAME` | username dịch vụ cấp |
| `TURN_CREDENTIAL` | mật khẩu/credential dịch vụ cấp |

   Trên Cloudflare (cách 4): `npx wrangler secret put TURN_URLS` rồi dán giá trị, tương tự `TURN_USERNAME`, `TURN_CREDENTIAL`.
3. Render tự khởi động lại; mọi người tải lại trang rồi vào thoại lại. Chạy ở máy mình (cách 1): `TURN_URLS=... TURN_USERNAME=... TURN_CREDENTIAL=... npm start`.
