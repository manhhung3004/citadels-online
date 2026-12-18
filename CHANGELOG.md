# Changelog

Định dạng theo [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/), version theo [SemVer](https://semver.org/lang/vi/).

## [Unreleased]

### Tối ưu — giảm cập nhật UI và raycast của bàn Unity
- `Client.LateUpdate()` chỉ đổi trạng thái hiện/ẩn khi cần và chỉ cập nhật vị trí nhãn ghế khi lệch hơn 0,25 px; tránh làm Canvas dirty liên tục khi bàn đứng yên.
- `Table.LateUpdate()` chỉ raycast lại khi con trỏ, camera, kích thước màn hình hoặc trạng thái UI thay đổi; trên thiết bị cảm ứng raycast khi nhả chạm để chọn công trình.
- Build phát hành bằng `CitadelsBuild.Build()` (Disk Size + LTO): WASM Brotli **6.000.202 → 5.528.812 byte**, data Brotli **2.049.163 → 2.036.759 byte**; framework Brotli **74.965 → 74.983 byte**.

### Tối ưu — giảm Outline / Shadow của uGUI
- Viền panel và bóng nút / lá bài dùng sprite 9-slice dùng chung; giữ `Outline` động cho trạng thái chọn / lượt nói và `CanvasGroup` cho trạng thái mờ, hoạt ảnh có chủ đích. Mẫu Play Mode: `Outline` + `Shadow` **69 → 33** (giảm khoảng **52%**).
- Build Brotli mới: WASM **5.528.812 → 5.532.453 byte**, data **2.036.759 → 2.039.124 byte**, framework không đổi (**74.983 byte**); local server trả `Content-Encoding: br` đúng.

### Tính năng & giao diện — thanh nhân vật, bục avatar, bot khó, giờ lượt, khán giả
- Sửa lỗi tràn tên lá bài dài trên dải màu (`Ui.Card` đặt `Truncate`, `minSize = 8`, chừa đồng xu 24px).
- Bục vinh danh cuối ván (`Table.Podium`) dùng bảng chân dung đầu thú quay theo camera (`Ui.Avatar`) thay cho tượng đội mũ nhân vật cũ.
- Thêm thanh thứ tự gọi nhân vật (`CastBar`: icon / `?`, nhân vật đang gọi, bị loại ngửa, bị ám sát / trộm / yểm bùa, lệnh bắt / thư đe doạ, quỹ thuế, lượt chọn ở pha draft; bấm để xem mô tả).
- Bài trên tay (`Hand`) hiển thị giá thực tế khi được giảm giá, nhãn mượn vàng Hồng y, nhãn lý do không xây được (`costs.why` / `whyEn`, chạm vào để xem thông báo); Gián điệp xem lại bài đã do thám qua cửa sổ `Popup`.
- Nhật ký (`Sheet`) lưu gộp theo `gameId` (không mất các vòng đầu khi vượt 80 dòng), tô màu theo `tone` và thêm nút lọc `Tất cả` / `Quan trọng`.
- Thêm tuỳ chọn **Thời gian mỗi lượt** (`45s` / `90s` / `3m` / `Không`), **Độ khó bot** (`Thường` / `Khó` nhắm người dẫn đầu trong `server/bot.js`), và **Chế độ Khán giả** (nút `Xem` ở danh sách bàn đang chơi, `me = -1` không lộ bí mật, chat được, tự xếp vào ghế trống khi về phòng chờ).

### Dọn dẹp
- Gỡ hồ sơ trình duyệt của bộ test thoại bị commit nhầm (511 file), 3 mô hình Kenney không dùng (bản build nhẹ hơn), 3 script soi giao diện đã hết dùng.

### Thay đổi — hình đại diện đầu thú
- Avatar người chơi không còn dùng icon nhân vật (dễ nhìn nhầm với nhân vật đang chơi): 24 đầu thú nhiều màu (Kenney Animal Pack Redux, CC0). Trang đầu: bấm avatar (nhãn "Đổi") để mở bảng chọn; phòng chờ: bấm avatar của mình để đổi, mọi người thấy ngay. Avatar cũ đã lưu được đổi ngẫu nhiên sang đầu thú.

### Thay đổi — phòng chờ 2 cột (phương án A người dùng duyệt từ mockup)
- Trái: mã bàn to + Mời bạn · QR, danh sách ghế (Chủ phòng / Bot / Bạn, × mời ra) và ô "+ Thêm bot · còn k ghế". Phải: Luật chơi (nút gạt liền khối, nhãn thẳng cột) và Ai được vào (công tắc Riêng tư / Khoá bàn có giải thích, mật khẩu); nút Bắt đầu to ở góc dưới phải. Điện thoại: xếp chồng, ghế 2 cột, phần quyền vào bàn thu gọn 1 dòng.

### Sửa lỗi — trang đầu trên điện thoại xoay ngang và iPad
- Khung trang đầu không còn tràn khỏi màn / bị nút Menu đè: cỡ giao diện tính thẳng từ màn hình thay vì đọc canvas (canvas chỉ cập nhật khi vẽ khung nên lần dựng đầu ra cỡ sai). iPad dọc dùng bố cục 2 cột; màn ngang thấp tự bỏ logo khi cần chỗ cho ô mật khẩu.

### Thay đổi — trang đầu 1 khung 2 cột (phương án B người dùng duyệt từ mockup)
- Thay 2 khung rời bằng 1 khung chia đôi: trái logo, avatar lớn + tên, chọn avatar, Tạo bàn mới, mã bàn (+ mật khẩu khi cần); phải danh sách bàn. Điện thoại: xếp chồng. Bỏ ô địa chỉ server ở bản web (chỉ còn trong Editor).

### Tính năng — giữ bàn khi F5, danh sách bàn đang chơi, khoá bàn, mật khẩu
- F5 / mở lại trang: tự vào lại đúng bàn đang ngồi (id người chơi lưu cố định trên máy, nhớ mã bàn; rời / bị mời ra / bàn không còn thì quên).
- Danh sách bàn trên trang đầu có cả bàn đang chơi; nhãn Đang chờ / Đang chơi, Khoá, Mật khẩu; bàn của mình có nút Vào lại.
- Chủ phòng: Khoá bàn (không cho người mới vào, người cũ vẫn vào lại được) và đặt / bỏ mật khẩu; người vào bàn có mật khẩu nhập ở trang đầu. Server không bao giờ gửi mật khẩu ra client (chỉ `hasPassword`), giới hạn 5 lần `join` / 10 giây mỗi kết nối.

### Tính năng — link mời, sảnh danh sách phòng, 6 công trình tím 2016, ngày–đêm + nhạc nền
- Link mời: nút Mời bạn trong phòng chờ (mã QR, Chép link, Chia sẻ trên điện thoại); mở `…/?room=ABCD` là vào thẳng phòng (chưa có tên thì điền sẵn mã).
- Sảnh: trang đầu có danh sách phòng đang chờ người (`/rooms.json`; Cloudflare dùng thêm Durable Object `LobbyDO` làm sổ phòng); chủ phòng chọn Công khai / Riêng tư.
- Thêm 6 công trình tím: Hang trộm (trả bằng lá bài), Giàn giáo (phá để xây miễn phí), Nghĩa trang (phá 1 công trình của mình thay vàng), Kho vũ khí (tự phá để phá 1 công trình), Bảo tàng (úp lá, +1 điểm mỗi lá), Nhà hát (đổi nhân vật sau khi chọn) — luật, bot, test, icon và giao diện chọn cách trả / nút Bảo tàng / Kho vũ khí / cửa sổ Nhà hát.
- Ngày–đêm: ánh sáng đổi theo vòng (sáng sớm → chiều → chạng vạng → đêm, đèn lồng sáng dần); nhạc nền tổng hợp bằng code (đàn gảy giọng Rê dorian, lặp 29 giây), nút Tắt nhạc / Bật nhạc.

### Tính năng — màn kết thúc ván, biểu cảm nhanh, thoại
- Kết thúc ván: bục vinh danh 1-2-3 (vàng / bạc / đồng) giữa bàn với tượng theo avatar 3 người đứng đầu, pháo giấy; bảng điểm chi tiết (công trình, đủ 5 màu, về đích, công trình tím), dòng của mình tô sáng; chủ phòng có nút Chơi lại (về phòng chờ rồi bắt đầu luôn) và Về phòng chờ.
- Biểu cảm nhanh: nút Biểu cảm → 8 câu (Hay quá!, GG, Ối!, Nhanh lên…, Cảm ơn!, Haha, Hừm…, Ồ!), bong bóng hiện cạnh tên người gửi cho cả phòng. Server: sự kiện `emote` (chỉ nhận 8 key, tối đa 3 lần / 4 giây, không lưu vào phòng) + test.
- Thoại: nút Thoại (máy tính: thanh trên; điện thoại: Menu) → Tắt mic / Bật mic, Rời thoại; người đang nói có viền xanh trên nhãn ghế / ô của mình; nối lại server thì tự vào lại thoại. WebRTC chạy trong `CitadelsVoice.jslib`, server giữ nguyên (`voice:*` có sẵn). Test: `scripts/voice-test/voice-test.mjs`.

### Tính năng / sửa lỗi — hoạt ảnh mới, vương miện mới
- Chữ nổi: +N / −N trên chồng xu khi vàng đổi, +giá trên nhà vừa xây.
- Cửa sổ chọn và hộp xác nhận bật ra khi hiện; thanh nút lượt trượt lên đầu mỗi lượt.
- Chữ lớn "Bị ám sát / Bị trộm / Bị yểm bùa" kèm huy hiệu người ra tay và âm thanh.
- Vương miện làm lại (trên gối nhung đỏ, chóp nhọn, đá quý), to hơn, đặt trước khu đất người giữ (phía tâm bàn); đổi chủ thì lật bay vòng cung sang người mới.
- Sửa: console báo hàng nghìn dòng "Could not produce class with ID 115" (lớp MonoScript bị cắt khi build) — thêm object `KeepScripts` vào scene.
- Sửa: icon trên huy hiệu tròn có vòng trắng lệch; trên máy tính lá bài không nhô lên khi rê chuột và mất hộp tên khi rê lên nhà.
- Nút + / – / Đặt lại ở góc dưới phải (phóng to, thu nhỏ, về góc nhìn từ chỗ mình ngồi); lăn chuột / nút phóng mượt.
- Bàn to hơn (bán kính 5,7 → 6), khu đất dời ra xa tâm và tính bề rộng theo mép trong — các khu đất luôn cách nhau một khe (6–8 người trước đây dính sát).
- Ô đếm giờ chỉ hiện khi tới lượt mình, 10 giây cuối chữ đỏ; lượt người khác không còn ô trống trên thanh trên.

### Tính năng — bố cục riêng cho điện thoại
- Màn nhỏ (cạnh ngắn < 560 px): giao diện to ~1,6 lần — nút cao ~40 px, chữ to hơn; xoay máy thì tự xếp lại.
- Màn dọc: thanh trên chỉ còn đồng hồ, Chat và nút Menu (Nhật ký, Luật, ngôn ngữ, âm thanh, Rời); ô thông tin của mình lên trên; hàng bài dùng hết bề ngang; thanh lượt 2 cột, nút Kết thúc lượt luôn ở góc phải; nhãn ghế nhỏ hơn.
- Màn ngang thấp: hàng bài nhỏ lại, camera lùi xa và đẩy bàn lên để thấy khu đất của mình.
- Trang đầu, phòng chờ, hộp xác nhận, kết quả, chữ thông báo lớn co theo bề ngang màn; cửa sổ chọn (nhân vật, giữ lá…) tự thu cho vừa; mô tả lá bài tự thu chữ thay vì bị cắt.

### Tính năng — âm thanh, cảnh quanh bàn, trang trí khu đất, sửa lỗi trên điện thoại
- Âm thanh tổng hợp bằng code (`Sfx.cs`, không file âm thanh): xu, rút bài, xây, phá nhà, vương miện, vòng mới, tới lượt mình, kết thúc ván, tích tắc 10 giây cuối, bấm nút, lỗi. Nút Tắt âm / Bật âm trên thanh trên (nhớ cho lần sau). Bật lại module Audio của Unity.
- Quanh bàn: quảng trường lát đá lúc chạng vạng — bục đá, 8 đèn lồng sáng, sạp chợ, cây, dãy nhà sáng đèn ở xa (tĩnh, không thêm nguồn sáng; đèn bàn không chiếu lên cảnh quanh bàn).
- Khu đất: đường đất mép ngoài, lối nhỏ giữa 2 hàng nhà có 2 đèn lồng, hàng rào gỗ phía trong bàn.
- Sửa: bấm nút trong hộp thoại không còn "xuyên" xuống chọn nhà phía sau; Hoàng đế bấm Kết thúc lượt khi chưa trao vương miện → mở luôn cửa sổ trao; lá chia đầu ván từ ván thứ 2 vẫn bay vào tay; nhãn ghế không bị cắt ở mép màn; lá trên tay không nhô lên mãi sau khi chạm (điện thoại); nhớ ngôn ngữ EN / VI; chat trên điện thoại gửi bằng nút OK của bàn phím, không bật lại bàn phím sau khi gửi; hỏi lại trước khi mời người ra khỏi phòng.
- Màn dọc: camera lùi xa theo độ hẹp màn (thấy khu đất 2 bên), thanh lượt bỏ nhãn cho đủ chỗ nút, tới lượt mình thì tự đóng bảng bên phải; chữ lớn lượt người khác không đè lên bảng đang mở.

### Tính năng — hoạt ảnh trên bàn, avatar, hộp xác nhận
- Giữa bàn có ngân khố (chồng xu) và chồng bài úp (cao theo số lá còn lại). Xu mới lật bay vòng cung từ ngân khố về chồng xu; bị trộm thì xu bay từ chồng xu người mất; trả tiền xây thì xu bay về ngân khố. Rút bài: lá úp bay từ chồng bài tới khu đất; lá mới bay vào tay.
- Chữ thông báo nhân vật được gọi có huy hiệu nhân vật.
- Trang đầu và phòng chờ: bàn bày sẵn vòng nhà đủ màu xen 8 tượng nhân vật.
- Avatar: chọn 1 trong 8 nhân vật ở trang đầu (nhớ cho lần sau), hiện ở phòng chờ, nhãn ghế và ô thông tin của mình.
- Hỏi lại trước khi Rời bàn (đang chơi: báo bot sẽ chơi thay) và khi Kết thúc lượt mà còn quyền chưa dùng (còn xây được, chưa thu thuế, chưa dùng kỹ năng / Phòng thí nghiệm / Lò rèn).
- Nhãn ghế người khác nhỏ, mờ, ngoài mép bàn, sáng lên khi tới lượt; rê / bấm nhà trên bàn để soi công trình.

### Tính năng — bản Unity bù đủ lối chơi + hiệu ứng, tượng nhân vật, icon
- Đủ kỹ năng nhân vật bằng cửa sổ chọn nhiều bước (Thẩm phán, Kẻ tống tiền, Gián điệp, Pháp sư, Thầy phép, Nhà tiên tri, Tu viện trưởng, Nhà hàng hải, Học giả, Lãnh chúa, Thống chế, Nhà ngoại giao, Nghệ sĩ…), Phòng thí nghiệm, Lò rèn, thuế chọn vàng / bài.
- Chat (đếm tin mới), nhật ký, xem thành phố từng người (bấm ghế / ô của mình), bảng luật chơi; phòng chờ có tuỳ chọn (mục tiêu 7/8, nhân vật ngẫu nhiên / tự chọn / Luật rừng, tốc độ bot) và mời ra.
- Hiệu ứng & chuyển động: nhà mới mọc lên + bụi, nhà bị phá → khói, xu rơi + lấp lánh, chữ thông báo lớn (vòng mới, nhân vật được gọi, "Lượt của bạn!", kết thúc ván), lá trên tay nhô lên khi rê.
- Tượng 3D cho 27 nhân vật (kiểu quân cờ: mũ theo số, đồ cầm theo nhân vật): nhân vật đang gọi đứng giữa bàn, nhân vật đã lộ diện đứng trên khu đất.
- Lá bài dùng icon game-icons.net trên huy hiệu tròn màu (người dùng chọn kiểu "B" sau khi so 8 bộ icon).
- Bỏ ô thông tin lượt ở góc trên trái; ô thông tin của mình chuyển xuống góc dưới trái, gọn (icon vàng / bài / công trình + huy hiệu nhân vật).

### Tối ưu — bản web nhẹ gần một nửa, mở nhanh hơn, đỡ nóng máy
- Tải về **11,9MB → 7,0MB** (WASM 9,1 → 5,1MB): nén Brotli, cắt code mức High, IL2CPP OptimizeSize, Disk Size + LTO, WebAssembly 2023, bỏ dữ liệu mesh thừa; mô hình Kenney không nhập hoạt hình / rig (`Editor/KenneyImport.cs`).
- Bỏ bộ giải nén JavaScript: server gửi `Content-Encoding: br` + `Content-Type: application/wasm` → trình duyệt tự giải nén và **biên dịch WASM ngay trong lúc tải**. Node (`server/index.js`): trình duyệt không nhận br (vào bằng `http://IP-LAN`) thì giải nén sẵn ở server. Cloudflare: `/Build/*` đi qua Worker (`run_worker_first`, `encodeBody: 'manual'`).
- Đồ hoạ: mức chất lượng Ultra → High (vẫn có bóng mềm), tắt vSync (trình duyệt tự canh nhịp), cảnh đứng yên chỉ vẽ 1/3 số khung hình (`OnDemandRendering`) — chạm / kéo / có thay đổi thì vẽ đủ.

### Thay đổi lớn — client Unity thay UI web cũ
- Trang chính (`/`) là client **Unity 6 WebGL** (`unity/`, bản build trong `public/`): bàn 3D với nhà ráp từ Kenney Fantasy Town Kit (CC0) — mỗi màu 1 kiểu (dinh thự gỗ, đền mái nhọn, sạp chợ / nhà buôn, tháp canh cờ đỏ, kỳ quan: cối xay gió / cối xay nước / đài phun nước / tháp phù thuỷ), cối xay quay; lá bài có hình minh hoạ chụp từ chính mẫu nhà; bàn gỗ tròn mịn, viền tối, khung viền vàng; không còn màn "Made with Unity".
- Gỡ UI web cũ: `public/app.js`, `style.css`, `city3d.js`, `voice.js`, `sfx.js`, `net.js`, `icons.js`, công cụ `scripts/preview/`, `fetch-icons.js`, `cf-vendor.js`, thư viện `three`. Server giữ nguyên (`/cards.json`, `/ice.json`, sự kiện chat / thoại vẫn còn cho bản Unity sau này).
- **Tạm thiếu so với UI cũ:** chat, thoại, âm thanh, tuỳ chọn phòng, avatar, nhật ký đầy đủ, xem thành phố người khác, luật chơi, kỹ năng nhiều bước của ~14 nhân vật (hết giờ server tự xử lý) — xem `unity/README.md`.
- Workers Builds: **Build command phải để trống** (trước là `node scripts/cf-vendor.js`).

### Thay đổi — tới lượt mình dễ nhận ra hơn
- Bảng báo khi tới lượt mình khác hẳn lượt người khác: chữ lớn "⭐ Lượt của bạn!" (tên nhân vật xuống dòng dưới), viền vàng đậm, vòng sáng lan ra 2 lần, hiện lâu hơn (2,9 giây).
- Suốt lượt của mình: khung sáng vàng ôm quanh màn chơi, nhấp nháy nhẹ (`body.my-turn .stage::after`, chỉ đổi opacity). Tắt khi máy bật giảm chuyển động. Preview: view `myturnfx`.

### Sửa lỗi — build trên Cloudflare hỏng từ v3.0.0
- Lúc tăng version, `package-lock.json` bị đổi nhầm cả 3 thư viện `depd`, `encodeurl`, `ms` từ 2.0.0 lên 3.0.0 → `npm ci` báo lock không khớp, Workers Builds dừng sau 13 giây. Trả về đúng 2.0.0 (đã thử `npm ci` sạch).

### Thay đổi — tắt cấu hình deploy Render (bản v2)
- `render.yaml` được comment toàn bộ (ghi chú cách bật lại): bản chính chạy trên Cloudflare Workers. Dịch vụ v2 đang chạy trên Render (deploy từ nhánh `main`) phải dừng bằng **Suspend** trong dashboard Render.

## [3.0.0] - 2026-12-05

Chạy hoàn toàn trên Cloudflare (gói Free) và màn chơi mới: 1 bàn 3D lấp cả màn hình, người chơi ngồi quanh bàn. Tối ưu điện thoại / iPad, bàn 3D nhẹ hơn, sửa ván có bot đứng im, kiểm tra giao diện tự động bằng ván mô phỏng.

**Không tương thích bản cũ:** giao thức mới (WebSocket `/ws?room=…` thay Socket.IO) — client và server phải cùng bản 3.x; mã phòng do client sinh; mạng chặn WebSocket không còn dự phòng long-polling.

### Thay đổi — khu của mình gọn hơn
- Khung thông tin của mình ở mép dưới không còn trải dài 1120px: rộng vừa nội dung (ít nhất bằng hàng bài), căn giữa; thấp hơn (huy hiệu 34px, chữ nhỏ lại, vạch chia giữa các phần, bóng nhẹ); bỏ nhãn "bạn". Lúc chờ lượt chỉ còn 1 dải ngắn; tới lượt thì dài vừa đủ cho các nút.
- Điện thoại ngang: dòng bước + bài Gián điệp xem được không còn bị ép xuống 3 dòng (cột nút vừa số nút).
- Công cụ xem trước: `device.html` chuyển tiếp `?dbg=`… cho khung điện thoại.

### Sửa lỗi — chọn nhân vật trên điện thoại dọc
- Bảng chọn nhân vật (và bảng chọn mục tiêu của Sát thủ / Kẻ trộm…) trên điện thoại dọc thành danh sách: chân dung nhỏ + số bên trái, tên + kỹ năng bên phải, mỗi hàng cao theo nội dung. Trước: 3 lá dọc / hàng, tên xuống 2–3 dòng, mọi lá kéo cao bằng lá dài nhất, hàng 2 bị khuất phải cuộn. Màn ngang / máy tính giữ nguyên dạng lá.
- Công cụ xem trước: `?dbg=` in thêm display / padding / min-height và tự xuống dòng.

### Sửa lỗi — trỏ chuột vào lá bài bị giật, lá dính liền nhau
- Trỏ vào lá trên tay: trước đây lá hiện thêm mô tả làm hàng bài cao lên → vùng bàn co lại 30–95px → bàn 3D đổi kích thước (nháy) mỗi lần trỏ; lá bên cạnh bị đẩy bằng `margin` làm cả hàng lệch, con trỏ nhảy sang lá khác. Giờ quạt bài giữ nguyên chiều cao (`lockFan`), mô tả mở dần, lá chỉ animate `transform` (lá khác tối đi bằng lớp phủ đổi `opacity` thay cho `filter`), không đẩy lá bên cạnh. View tự kiểm `hovtest` (trỏ lần lượt 24 lá, bố cục không được xê dịch).
- Lá trên tay cách nhau 6px khi đủ chỗ (trước luôn chồng ≥10px); hết chỗ mới chồng lên nhau.
- Bong bóng "vừa làm gì" của ghế sát mép bám mép ghế phía trong (không thò ra ngoài màn). Bàn 6–8 người khi vùng bàn thấp (laptop 720p, khu của mình 2 hàng nút): ghế gọn hơn, không chồng nhau.

### Sửa lỗi — giao diện bàn chơi trên điện thoại, kiểm tra bằng ván mô phỏng
- Lá bài trên tay luôn cao bằng nhau: tên công trình tối đa 2 dòng trong dải tên cao cố định, nhãn màu ("THƯƠNG MẠI") 1 dòng; nhãn lý do trên lá (vd. "Nhà hàng hải không được xây") không thò ra mép màn.
- Bàn 6–8 người: ghế gọn hơn; điện thoại dọc là 1 hàng ghế vuốt ngang (không đẩy bàn xuống đè lá bài / khu của mình); điện thoại ngang ghế thành thẻ nhỏ không chồng nhau. Nút trong khu của mình không bị bóp chữ.
- Kiểm tra giao diện tự động: `npm run preview` sinh thêm 6 ván bot chơi trọn (2–8 người, tên dài, bộ nhân vật ngẫu nhiên, ~380 trạng thái); view `uisim` vẽ từng trạng thái và kiểm lỗi JS, tràn ngang, phần tử ra ngoài màn, lá bài lệch chiều cao, ghế chồng nhau / đè lá bài / khu của mình, chữ trong nút bị cắt. `scripts/preview/uisim.ps1` chạy ở 7 cỡ màn (điện thoại dọc/ngang, iPad, laptop, 1920) — hiện đạt cả 7. View `sim<số>` để chụp đúng trạng thái bị báo lỗi.

### Sửa lỗi — ván có bot đứng im trên Cloudflare
- Trên Cloudflare, bot tới lượt có thể không bao giờ hành động (ván đứng im, không phản hồi): mốc hẹn `botAt` là số lẻ phần ms, alarm chạy theo ms nguyên đúng/sớm hơn mốc → `wake()` tưởng chưa tới giờ, alarm đặt lại trùng giờ alarm đang chạy nên bị xóa. Sửa: mốc hẹn luôn là ms nguyên, `wake()` nới 50 ms (`WAKE_SLACK`), Durable Object không bao giờ đặt alarm vào mốc đã qua (`Date.now() + 20`). Test mới: alarm sớm 3 ms vẫn cho bot đi.

### Sửa lỗi / tối ưu — bàn 3D chạy nhẹ hơn, điện thoại & iPad dễ nhìn hơn
- Bàn 3D không còn cấp phát lại cả canvas mỗi lần giao diện vẽ lại (trước: 1–2 lần `setSize` + 0,3 giây vẽ 60 khung/giây cho mỗi trạng thái nhận được); giới hạn tổng số điểm ảnh (máy tính ~2,4 triệu, điện thoại ~1,1 triệu); đứng yên vẽ 15 khung/giây (điện thoại 10). Kiểm tra: view `resizetest`.
- Màn dọc (điện thoại, iPad dọc): camera nhìn từ cao, lùi xa cho thấy cả bàn (trước chỉ thấy ~40% bề ngang); xoay máy tự đặt lại góc nhìn. Màn cảm ứng: kéo 1 ngón chỉ xoay ±40° quanh góc ban đầu, chậm hơn.
- Vương miện to gấp đôi, nằm trên mặt nỉ giữa khu đất người giữ và tâm bàn (không bị dải gọi nhân vật che).
- Nút Nhật ký / Thành phố lên thanh trên cùng (không đè lên bàn). Dòng trạng thái ở khu của mình gọn 1 dòng chữ nhỏ; điện thoại ẩn chữ phụ, chỉ hiện cảnh báo. Ghế trên điện thoại nhỏ gọn hơn, nút không kéo dài hết hàng.
- Đo bản đang chạy trên Cloudflare: thao tác → trạng thái p50 114 ms / p95 200 ms, không lỗi. Các dòng `info` trong Workers Logs là log lượt gọi (tin WebSocket / alarm); alarm trễ 45–59 giây rơi đúng lúc deploy bản mới (Durable Object khởi động lại).

### Thay đổi — màn chơi: 1 bàn 3D, người chơi ngồi quanh bàn
- Bàn 3D lấp cả màn hình, đúng 1 màn (không cuộn trang). Mỗi người chơi là 1 **ghế quanh bàn** đặt cạnh khu đất 3D của họ: tên, nhân vật đã lộ, vàng, bài, công trình, dải màu thành phố; người đang chơi viền vàng + bong bóng việc vừa làm; bấm ghế mở thành phố người đó.
- Bỏ: cột phải (tab Thành phố / Nhật ký, ô thông tin của mình), bảng tên nổi trên cảnh 3D, thanh vòng có bước "Chọn › Gọi" và nút "?", thứ tự chọn nhân vật, khung "Xem lại vòng trước", bảng lượt che bàn.
- Mép trên bàn: dải gọi nhân vật 1→8 (chạm để xem chi tiết) + ai đang chơi + đồng hồ lượt. Mép dưới: hàng bài trên tay + **khu của mình** (nhân vật, vàng, bài, công trình, 5 màu · bước đang làm · nút Lấy vàng / Rút bài, kỹ năng, thu thuế, công trình hỗ trợ, Kết thúc lượt).
- Thanh trên cùng chỉ còn Chat · Thoại · ☰ Menu (luật chơi, nhạc / hiệu ứng, ngôn ngữ, tốc độ bot, bàn 3D, rời phòng). Nhật ký / Thành phố mở bằng 2 nút góc dưới trái bàn (màn rộng: ngăn kéo bên phải). Kết quả ván là cửa sổ trên bàn (có "Xem bàn chơi").
- Trang chủ bỏ hàng 8 huy hiệu và "Tóm tắt nhanh"; phòng chờ bỏ 9 lá "?" và các đoạn giải thích (để trong tooltip). Giữ nguyên màu, hình nền, lá bài và mọi hiệu ứng (nhà 3D mọc / lún, xu bay, lật nhân vật, chia bài, kéo lá để xây).
- Thiết kế: Figma "Citadels Online — Giao diện mới (bản duyệt)"; thêm 5 skill Figma vào `.claude/skills/`.

### Thêm — chạy trên Cloudflare Workers (gói Free), bỏ Socket.IO
- **Cloudflare Workers + Durable Objects** (`cf/worker.js`, `wrangler.jsonc`, `npm run cf:dev` / `cf:deploy`): mỗi phòng 1 Durable Object, ván lưu vào SQLite của DO sau mỗi thay đổi, hẹn giờ bằng alarm → **deploy / khởi động lại không mất ván**. WebSocket Hibernation + `ping` tự trả lời để phòng không ai thao tác không tốn thời gian chạy. Chỉ dùng tính năng của gói Free. Hướng dẫn: `docs/DEPLOY.md` cách 4; đánh giá: `docs/design/2026-12-04-cloudflare.md`.
- **Logic phòng tách khỏi lớp mạng** (`server/room.js`, class `Room`): dùng chung cho server Node và Cloudflare; hẹn giờ thành mốc thời gian (`botAt`, `deadlineAt`, `idleSince`) + `wake()`. `server/index.js` còn là host mỏng (Express + `ws`).
- **Giao thức mới**: mỗi phòng 1 WebSocket `/ws?room=MÃ&id=…`, tin `{ ev, data }`; thay `socket.io` bằng `ws`. Client `public/net.js` giữ nguyên API kiểu socket.io cho `app.js`/`voice.js`, tự nối lại (1→10 giây), nhịp `ping` 30 giây phát hiện kết nối chết, nhớ phòng trong `sessionStorage` (tải lại trang vào lại đúng ván).
- `Game.toJSON()` / `Game.fromJSON()`; test mới: khôi phục ván sau mỗi bước cho kết quả giống hệt (120 ván, cùng hạt ngẫu nhiên), 7 test cho `Room`. Đã chạy e2e qua WebSocket thật trên cả server Node và `wrangler dev` (tạo/vào phòng, chat, bot, rớt mạng nối lại, chơi hết ván, rời phòng), tắt đột ngột `wrangler dev` giữa ván rồi bật lại → ván chơi tiếp, và giao diện thật trong Edge (tạo phòng, bắt đầu, bàn 3D, tải lại trang, rời phòng).
- Khác trước: mã phòng do client sinh (server chỉ kiểm tra & từ chối mã trùng); bỏ kiểm tra "đang ở phòng khác" phía server; mạng chặn hẳn WebSocket không còn dự phòng long-polling.

### Thêm — chạy trên Kubernetes
- `Dockerfile` (node:24-alpine, chỉ `server/` + `public/`, chạy bằng user `node`) và `k8s-manifest/` gồm `deployment.yaml` (1 pod, `Recreate`, probe `/cards.json`, TURN lấy từ secret `citadels-turn` nếu có) + `service.yaml` (NodePort `30080`). Hướng dẫn: `docs/DEPLOY.md` — Cách 3.
- Server thoát ngay khi nhận SIGTERM (Node là PID 1 trong container sẽ bỏ qua tín hiệu này → pod mất 30 giây mới tắt).

### Thay đổi — xác nhận trước khi kết thúc lượt
- Nút **Kết thúc lượt** (bảng lượt & thanh điều khiển) phải bấm 2 lần như nút Rời: lần 1 nút chuyển đỏ "⚠️ Bấm lần nữa để kết thúc", 3 giây không bấm lại thì thôi (`endTurnBtn`, `ui.endArmed`). Nút "Kết thúc ngay" lúc đang đếm tự kết thúc vẫn 1 lần bấm. Kiểm tra: view `endtest`, ảnh `endarmed` / `dockarmed`.

### Sửa lỗi — bàn 3D không xoay / phóng to được
- Bảng tên người chơi trên bàn 3D (to, nằm khắp giữa bàn) nhận chuột để bấm mở thành phố → kéo xoay hay lăn phóng to bắt đầu trên bảng tên thì bàn không nhận. Bảng tên trở lại không nhận chuột; bấm mà không kéo trúng bảng tên vẫn mở thành phố (`c3Down` trong app.js). Kiểm tra bằng chuột / chạm thật (CDP) ở 1920, 1366, điện thoại, iPad.
- Bóng đổ không được tính lại nếu nhà mới xây đúng lúc bàn 3D đang khuất (cuộn đi / tab ẩn): giờ bắt đầu đếm từ khung vẽ thật đầu tiên (`shadowDirty`).

### Thay đổi — Luật rừng NNHP giấu kỹ hơn
- Chỉ ở chế độ 🌲 Luật rừng NNHP (Ngẫu nhiên / Tự chọn giữ nguyên): tên nhân vật của mỗi số chỉ hiện khi số đó **được gọi lộ diện**. Lá thấy lúc chọn mà không lấy quay về "?" ngay sau khi chọn; lá bị loại đầu vòng cũng úp; nhật ký ghi "nhân vật số N" thay vì tên cho số chưa lộ diện (vd. "Sát thủ ám sát nhân vật số 4"). Luôn biết nhân vật của mình; hết ván lộ toàn bộ (`Game.hiddenRank`, `charName`, `viewFor` → `knows`). Test mới quét toàn ván ở 4–7 người.

## [2.0.0] - 2026-10-14

### Sửa lỗi — server sập / quá tải
- **Một gói tin sai dạng làm sập cả server** (vd. `create` với dữ liệu `null` → `TypeError: Cannot destructure property 'name' of null` → tiến trình Node thoát, mọi phòng mất). Mọi sự kiện socket giờ đi qua hàm bọc `on()` (bắt lỗi + chuẩn hóa dữ liệu + giới hạn tần suất: chat 5 tin/5s, hành động 20/2s); thêm `uncaughtException` / `unhandledRejection` ghi log rồi chạy tiếp; gói từ client tối đa 64KB; gửi trạng thái trong đồng hồ bot / hết giờ cũng được bọc lỗi. Đã kiểm chứng: cùng chuỗi gói lỗi, bản cũ thoát, bản mới vẫn phục vụ người khác.
- **Gói trạng thái nhỏ lại**: nhật ký chiếm ~70% mỗi gói và bị gửi lại toàn bộ mỗi lần cập nhật. Server chỉ gửi 80 dòng cuối, client gộp theo `gameId` (`mergeLog`). Thử tải 10 phòng × 8 người: gói trung bình 27.9 → 19.8KB, lớn nhất 52 → 28KB, CPU 12% → 10%. Nén WebSocket bật được bằng `WS_COMPRESS=1` (tốn CPU — máy chủ yếu để tắt).
- **Phòng bỏ dở được dọn**: không còn người thật nào kết nối trong 10 phút → xóa phòng và mọi đồng hồ (`deleteRoom`).

### Thay đổi — dễ chơi hơn, gọn 1 màn hình (phản hồi người chơi)
- **Nút Rời phòng luôn thấy** trên điện thoại dọc / ngang (ghim mép phải thanh trên cùng; trước bị đẩy ra ngoài, phải vuốt / xoay ngang).
- **Bảng lượt kiểu bảng chọn nhân vật**: tới lượt mình, bảng lớn bật lên với mỗi việc là 1 thẻ lớn — Bước 1: Lấy vàng / Rút bài (💡 thẻ nên chọn), Bước 2: Xây công trình (đóng bảng để kéo lá), kỹ năng nhân vật (kèm mô tả), Thu thuế theo màu (nói rõ +1 mỗi công trình màu gì), công trình hỗ trợ (chỉ hiện khi dùng được); nút "Kết thúc lượt" lớn. Thanh điều khiển nhỏ chỉ còn "☰ Hành động" (mở lại bảng) + "Kết thúc lượt". Trước đây là ô nhỏ nhiều nút na ná nhau ("Thu 1 vàng" của kỹ năng Tu viện trưởng lẫn "Thu +1 vàng" thu thuế), khó nhìn.
- **Kéo lá lên bàn để xây** (chuột & cảm ứng): nhấn lá đang sáng, kéo lên khỏi khay, thả → xây; có lá "ma" theo tay và nhãn "Thả lên bàn để xây · giá". Bấm như cũ vẫn xây được. Trước đây trên điện thoại phải chạm 2 lần đúng lá trong quạt bài chồng nhau → hay chạm nhầm lá bên cạnh, "bấm chục lần".
- **Thành phố người chơi đưa lên**: màn rộng — cột phải có tab **Thành phố** / **Nhật ký**, mặc định đóng cả hai (bấm tab mở, bấm lại đóng); màn hẹp — nút 🏰 / 📜 trên bàn 3D mở bảng trượt từ dưới (thành phố vuốt ngang từng người). Chạm bảng tên người chơi trên bàn 3D → mở thành phố người đó. Trước đây danh sách nằm dưới bàn 3D, không ai cuộn xuống xem.
- **Nhật ký thu gọn mặc định** (tab / bảng trượt, mở khi cần); chat vẫn là nút + khung bật ra.
- **Tới lượt mình rõ hơn**: dải "Lượt của bạn" nền vàng, viền sáng nhấp 3 lần, ghi đúng 1 việc cần làm ("Bước 1: chọn Lấy vàng hoặc Rút bài…", "Bước 2: kéo lá sáng lên bàn để xây…"); điện thoại rung nhẹ khi tới lượt chơi / lượt chọn nhân vật.
- **Bớt thông tin trên điện thoại dọc**: ô thông tin của mình còn 1 hàng; thanh vòng chơi thấp hơn; nhóm nút bàn 3D thành 1 hàng trên bàn (trước nằm góc dưới, bị khay bài che).
- Xem trước / kiểm tra: view `uxtest` (bảng trượt, mở thành phố từ bảng tên, kéo xây / kéo ít không xây), `sheetcities`, `sheetlog`.

### Thêm — chế độ "Luật rừng NNHP"
- Phòng chờ → Bộ nhân vật → **🌲 Luật rừng NNHP**: **mỗi vòng** rút lại bộ nhân vật (mỗi số ngẫu nhiên 1 trong 3, luôn hợp lệ với số người) thay vì cố định cả ván; bộ giữ bí mật như chế độ ngẫu nhiên, kiến thức vòng trước bị xóa (`Game.rerollCast`, `opts.reshuffle`). Nhật ký báo "🌲 Luật rừng NNHP — bộ nhân vật vòng này đã được rút lại"; huy hiệu 🌲 trên thanh vòng chơi. Client nhớ bộ nhân vật từng vòng (`ui.castByRound`, `withCast`) để nhật ký / xem lại vòng cũ hiện đúng tên.
- Test: unit test mới; test quét rò rỉ nhân vật chạy cả chế độ này; mô phỏng: 1/4 số ván dùng Luật rừng.

### Thay đổi — cỡ giao diện, tự kết thúc lượt, máy tính bảng
- **Màn lớn tự thu nhỏ** (giống zoom trình duyệt ~75% trên Full HD): CSS `zoom` = 1440 / bề rộng màn (0.72–1, chỉ từ 1021px), khung trang dùng hết bề ngang. Mọi chỗ đo rồi đặt vị trí chia cho `UIZ` (khay bài, kéo lá, xu bay, độ rộng quạt, tooltip 3D); chiều cao theo màn hình dùng `--vh100` thay `vh` (vh bị zoom làm co). Ai đang zoom trình duyệt 75% nên đưa về 100%.
- **Tự kết thúc lượt** khi đã làm hết việc làm được (đã nhận tài nguyên, xây đủ / không còn lá xây được, kỹ năng đã dùng hoặc không có mục tiêu, Hoàng đế đã trao vương miện, đã chọn thu thuế vàng/lá, công trình hỗ trợ đã dùng): thanh điều khiển báo "Đã xong lượt — tự kết thúc…" kèm thanh đếm 1.6 giây, nút "Ở lại" để hủy / "Kết thúc ngay". Còn việc thì không tự kết thúc — vừa làm xong 1 việc (vd. kéo lá xây) mà vẫn còn việc → bảng lượt tự mở lại (`turnLeft`, `autoTurn`). Kiểm tra: view `autoendtest`.
- **Máy tính bảng dọc (601–1020px)**: thanh trên cùng 1 dòng, "Rời phòng" ghim phải; dải "đang chơi" không còn đè nhóm nút Thành phố / Nhật ký. **Điện thoại xoay ngang**: bảng lượt 3 thẻ / hàng, vừa 1 màn.
- **Vào ván / đổi màn luôn về đầu trang** (trước: bấm "Bắt đầu" ở cuối phòng chờ → màn chơi mở lưng chừng). Kiểm tra: view `scrolltest`.
- **Danh sách Thành phố ở cột phải** (hẹp 300px): tên + nhân vật / hàng số liệu / hàng công trình — trước bị ép 1 hàng, tên cắt còn "Bot …", số đè lên chữ.
- **Tìm trong luật**: tab đang mở lên đầu kết quả, bấm tab khi đang tìm = đổi ưu tiên (giữ từ khóa); giãn khoảng cách tab / ô tìm / kết quả.
- Đã chạy test giao diện ở 390×844, 844×390 (điện thoại), 820×1180, 1180×820 (iPad, giả lập cảm ứng), 1366, 1530, 1920 (máy tính).

### Thêm — tìm kiếm trong "Luật chơi & mẹo"
- Ô tìm dưới các tab: tìm cùng lúc cả 4 tab (Luật chơi, Nhân vật, Công trình, Mẹo chơi), **không cần gõ dấu** ("thu thue" ra "Thu thuế", "ke trom" ra "Kẻ trộm"), kết quả gom theo tab kèm ngữ cảnh (mục luật / màu công trình), từ khớp tô sáng. Gõ tới đâu cập nhật tới đó (chỉ vẽ lại phần kết quả, ô nhập giữ con trỏ); Esc xóa từ khóa, Esc lần nữa đóng cửa sổ; bấm tab để thoát tìm. Kiểm tra: view `searchtest`; ảnh: `rulessearch`.

### Thêm — đổi avatar
- 24 avatar vẽ từ icon nhân vật + "chữ cái đầu tên". Đổi ở trang chủ (nút cạnh ô tên) hoặc phòng chờ (bấm avatar của mình); lưu trên máy (`citadels-avatar`), gửi server (`create` / `join` / `setAvatar`) để mọi người cùng thấy. Server chỉ nhận tên trong danh sách (chặn chèn HTML). Xem trước: view `avatarpick`, `avatartest`, `lobbyjungle`.

### Thay đổi — font không chân
- Bỏ Playfair Display (tiêu đề) và Cinzel (chữ "Citadels", số) — toàn bộ dùng **Be Vietnam Pro** (không chân, đủ dấu tiếng Việt); `--display` / `--brand` vẫn giữ để chỉnh 1 chỗ.

### Thêm — giới hạn thời gian: chờ quá 90 giây thì mất lượt
- Mỗi lượt chơi và mỗi lần chọn / bỏ nhân vật của người thật có **90 giây** (cố định, bot không bị tính giờ). Hết giờ khi đang chọn nhân vật → chọn / bỏ ngẫu nhiên 1 lá; hết giờ trong lượt → **mất lượt**: không nhận tài nguyên, không thu theo màu, không xây (`Game.timeout(pi)`). Việc dở dang được xử lý mặc định để không mất bài, không kẹt ván: giữ lá vừa rút, Nhà tiên tri trả đủ bài, Thầy phép không lấy lá, thư đe dọa coi như từ chối, Hoàng đế trao vương miện ngẫu nhiên (không nhận cống), bị yểm bùa → Phù thủy tiếp quản như thường. Nhật ký ghi "⏳ … hết giờ — mất lượt".
- Server giữ đồng hồ (`syncTimer` trong `server/index.js`, chỉ đặt lại khi sang bước mới), gửi số ms còn lại (`room.deadlineIn`) — client tự tính theo đồng hồ máy mình nên không lệch giờ. `TURN_TIME` (giây) ghi đè khi test.
- Viên đồng hồ đếm ngược nổi ở mép trên (vòng tròn + số giây + tên người đang chơi; điện thoại: chỉ vòng + số ở góc phải); 10 giây cuối chuyển đỏ, nhấp sáng, có tiếng tích tắc nếu là lượt mình; ai hết giờ có tiếng chuông trầm. Thêm dòng này vào phần luật.
- Kiểm tra: 5 unit test mới (`test/characters.test.js`), mô phỏng 1400 ván nay có ~4% bước hết giờ ngẫu nhiên (không mất bài / vàng, ván luôn kết thúc), xem trước view `clock`, `clockurgent`, `clocktest`.

### Thêm — mở bài trên tay khi khay đang thu gọn
- Khay bài đang thu gọn (cuộn khỏi bàn 3D): bấm viên "Bài trên tay ▲" → khay trượt lên ngay tại chỗ, không cuộn trang; quạt bài nâng hẳn lên để đọc tên & giá, nền phía sau tối mờ cho dễ nhìn. Bấm viên lần nữa (▼), chạm ra ngoài khay hoặc Esc → thu lại; cuộn về bàn 3D → khay về bình thường, lần sau cuộn đi lại tự thu gọn (`ui.trayOpen`, `body.tray-peek`). Trước đây bấm viên chỉ cuộn trang về bàn. Xem trước: view `traypeek`; kiểm tra: view `traymin`.

## [1.2.0] - 2026-10-12

### Hiệu năng — mượt hơn, đỡ nóng máy (nhất là điện thoại)
- Bàn 3D: chỉ vẽ dồn 60 khung/giây khi cảnh thật sự đổi (nhà mọc / lún / dời, vương miện đổi chủ) hoặc đang xoay / phóng; trước đây mỗi lần giao diện vẽ lại (rất thường xuyên khi bot chơi) đều bắt bàn vẽ hết tốc lực 1.6 giây. Đứng yên: 20 khung/giây (điện thoại 12), trước là 30–70. Đo bằng view xem trước `perf`: máy tính 38 → 19 (đứng yên), 70 → 19 (giao diện vẽ lại).
- Bàn 3D: bóng đổ chỉ tính lại khi nhà thay đổi (`shadowMap.autoUpdate = false`), vương miện không đổ bóng; nhãn tên chỉ cập nhật khi camera / nội dung đổi; không xin GPU rời (`powerPreference`) — laptop 2 card không bật card rời; điện thoại dùng bóng PCF thường; quả cầu lơ lửng không duyệt cây mỗi khung; giải phóng vật liệu của bụi.
- Bỏ mọi `backdrop-filter` (khung "Lượt của bạn" nằm trên canvas 3D phải làm mờ lại mỗi khung hình 3D; thanh trên cùng làm mờ khi cuộn) — nền các khung vốn đã gần đặc nên nhìn gần như không đổi.
- Bỏ `background-attachment: fixed` (Android vẽ lại cả màn mỗi lần cuộn) → lớp nền cố định `body::before`.
- Hình nền thành phố (trang chủ / phòng chờ) thành tĩnh: trước đây ~40 sao + ~cửa sổ nhấp nháy nằm trong SVG toàn màn có `drop-shadow` → vẽ lại cả màn 60 lần/giây. Giờ chỉ 14 sao HTML riêng đổi opacity (GPU làm).
- Nhịp sáng (nhân vật đang chơi, ô công trình mục tiêu, viền đang nói, chấm chờ) đổi opacity / transform của lớp `::after` thay vì animate `box-shadow` / `outline` (vẽ lại mỗi khung).
- Hệ điều hành bật "giảm chuyển động" → tắt animation lặp.
- Đang trong thoại ở màn ≤ 1500px: nút trên thanh trên cùng chỉ còn icon để thanh không xuống 2 dòng.

### Thêm — âm thanh
- Hiệu ứng âm thanh tổng hợp bằng Web Audio (`public/sfx.js`, `window.Sfx`), không cần file âm thanh: chuông khi đến lượt bạn, lật bài khi nhân vật khác lộ diện, tù và khi sang vòng mới, búa khi xây, nhát chém khi bị tấn công (ám sát / trộm / phá), xu leng keng khi vàng của bạn tăng / giảm, kèn khi trao vương miện / đủ công trình / kết thúc ván, tiếng "ting" khi có tin nhắn mới, tiếng "tách" nhẹ khi bấm nút. Âm sắc mềm: chuông FM + sóng sin / tam giác (không dùng sóng vuông / răng cưa), đường bao lên tuyến tính – tắt dần theo hàm mũ (không "tách" đầu / cuối nốt), mọi tiếng theo giọng Rê như nhạc nền, lọc bớt dải cao + vang nhẹ; tiếng quan trọng (đến lượt, vòng mới, tấn công, vương miện, thắng) làm nhạc nền nhỏ đi 1 giây.
- Nhạc nền trung cổ tự sáng tác bằng Web Audio (giọng D thứ: pad hợp âm, bass, đàn hạc rải, đàn lute giai điệu ngẫu nhiên nên không lặp y hệt, trống da, vang nhẹ). Phát ở mọi màn sau lần chạm đầu tiên; nhỏ lại khi đang trong thoại; dừng hẳn khi ẩn tab (không tốn CPU).
- Nút 🎵 (nhạc nền) và 🔊 / 🔇 (hiệu ứng) bật / tắt riêng, ở trang chủ và thanh trên cùng (phòng chờ & trong ván); lựa chọn được lưu trên trình duyệt. iOS / Android: tiếng chỉ phát sau lần chạm đầu tiên (luật của trình duyệt). Xem trước: view `sfx`.
- Bỏ dòng "bản fan làm để chơi cùng bạn bè" ở chân trang.

### Thay đổi — đồng bộ phòng chờ & màn chơi
- Phòng chờ dùng chung thanh trên cùng với màn chơi (`renderTopbar()`): Luật chơi, Thoại, Trò chuyện, ngôn ngữ, Rời phòng luôn cùng vị trí, cùng kiểu. Bỏ khung chat lớn và khung "Xem luật đầy đủ" ở phòng chờ — chat là nút có số tin chưa đọc + khung bật ra như trong ván.
- Rời phòng: 1 kiểu duy nhất ở mọi nơi — bấm 2 lần (lần 1 nút chuyển đỏ "Bấm lần nữa để rời", tự trở lại sau 3 giây, `ui.leaveArmed`); bỏ hộp `confirm()` của trình duyệt khi đang chơi (tooltip vẫn báo bot sẽ chơi thay). Nút không còn nằm cạnh "Bắt đầu chơi".
- Điện thoại: nút Bắt đầu / Thêm bot ở phòng chờ giãn hết chiều ngang. Xem trước: view `lobbyleave`, `lobbychat`.
- Khay bài trên tay tự thu gọn khi cuộn khỏi bàn 3D (chỉ còn nút "Bài trên tay", chạm để cuộn về bàn), mở lại khi cuộn về; tới lượt mình thì luôn mở (`updateTray()`, `body.tray-min`). Khay không còn che dòng ghi công, bỏ khoảng trống thừa cuối trang. Bàn 3D giữ sẵn chiều cao khi Three.js chưa tải xong (tránh trang nhảy). Xem trước: view `traymin`.

### Thay đổi — tối ưu điện thoại (iOS Safari / Android Chrome)
- Chạm lá bài trong quạt: lần 1 nâng lên phóng to để đọc, lần 2 mới xây / chọn; chạm ra ngoài thì hạ bài (trước đây chạm 1 lần là xây ngay). Màn cảm ứng: quạt bài mặc định hạ thấp, chỉ ló giá + tên, không che bàn 3D.
- Bàn 3D trên màn cảm ứng: vuốt dọc cuộn trang (trước đây bàn chặn cuộn), vuốt ngang xoay bàn, chụm 2 ngón phóng to (`zoomBy()`), chạm vào nhà để xem tên & mô tả.
- Điện thoại dọc: thanh trên cùng 1 dòng (logo, mã phòng, vòng + nút icon; thừa thì vuốt ngang); thanh điều khiển lượt gọn 1 hàng; bảng chọn nhân vật 3 lá / hàng (thấy đủ 6 lá trong 1 màn).
- Điện thoại xoay ngang: bố cục riêng (`max-height: 500px`) — thanh nhân vật thấp gọn, quạt bài thu nhỏ 0.68 (`LANDSCAPE_PHONE`), thanh điều khiển lượt nằm góc phải cạnh quạt bài, bàn 3D cao theo màn hình.
- iOS/Android: `viewport-fit=cover` + vùng an toàn (tai thỏ, thanh home), chiều cao theo `svh/dvh` (thanh địa chỉ Safari), ô nhập 16px (không tự phóng to), tắt kéo-để-tải-lại giữa ván, bỏ viền xanh khi chạm, `touch-action: manipulation`, tiền tố `-webkit-backdrop-filter` (Safari ≤ 17), màu dự phòng khi trình duyệt chưa có `color-mix()`, thẻ meta thêm vào màn hình chính (`theme-color`, `apple-mobile-web-app-*`).
- Công cụ: `shoot.ps1 -Touch` (giả lập màn cảm ứng); view kiểm tra `touchtap` (tiêu đề `TOUCHTEST true,true,true,true`).

### Thay đổi — giao diện 3D, ít chữ (docs/design/2026-10-10-giao-dien-3d.md)
- Bàn 3D thành sân khấu chính: cao gần hết màn hình (`--stage-h`), dải hành động và nút ↺ / 3D nổi trên bàn; bỏ tiêu đề và dòng gợi ý của khung 3D (`renderStage()` thay `renderBoard3d()`).
- Thanh nhân vật 1→9 thành hàng đồng xu nổi khối trên rãnh gỗ (`.rail` / `.tok`): trạng thái bằng icon (✓ ▶ 💀 ✕ –), dấu nhắm (💀 🦹 🧙 📜 ✉️, phát sáng nếu là thật); sự kiện chi tiết trong tooltip và bảng bật ra khi chạm (`ui.tokInfo`).
- Thanh vòng: chỉ còn "Chọn › Gọi 1→8", giải thích chuyển vào nút `?`. Thứ tự chọn: ✔ / ✋ / ⏳ thay chữ.
- Ô thông tin của mình: bỏ mô tả kỹ năng và nhãn chữ (chỉ icon + số), trạng thái rút gọn (⭐ Lượt bạn, ⏳ 2, ✔), câu đầy đủ trong tooltip.
- Nhãn người chơi trên bàn 3D: icon vàng · bài · công trình + đồng xu nhân vật đã lộ (`opts.label` do app.js dựng).
- Nhật ký mặc định "Quan trọng", bỏ dòng "Không có thay đổi đáng kể". Bảng người chơi đổi tên "Thành phố", bỏ gợi ý.
- Chất liệu: panel gỗ có cạnh dày, nút lún khi bấm, huy hiệu đồng xu có vành đồng thau (token `--walnut --oak --brass --slab --wood`).
- Hiệu năng 3D: điện thoại / màn cảm ứng bắt đầu ở pixel ratio 1.25, bóng 1024, tắt khử răng cưa; đo FPS lúc đầu, máy yếu (< 40 FPS) tự hạ chất lượng; đứng yên thì vẽ 30 khung/giây; nhãn chỉ cập nhật khi nội dung đổi.
- Xem trước: view `tokinfo`.
- Đổi tông nền nâu → xanh đêm phối đồng thau (nền tách khỏi lá bài & bàn gỗ; nền cảnh 3D cùng tông). Lá nhân vật trong bảng chọn cao bằng nhau kể cả khi xuống 2 hàng (`equalCards()`).
- Hình nền trang chủ & phòng chờ: thành phố trung cổ về đêm tự vẽ bằng SVG (trăng, sao lấp lánh, 3 lớp tháp/lâu đài, cửa sổ thắp đèn) — `ensureBackdrop()`, dựng 1 lần ngoài `#app`, ẩn khi đang chơi.
- Sửa: nhóm nút thoại bị cạnh dày của nút tràn đè lên viền khung.
- Sửa: trang chủ — dòng ghi công icon luôn ở đáy màn hình; mở "Tóm tắt nhanh" không còn kéo logo/tiêu đề bên trái tụt xuống (2 cột căn mép trên). Xem trước: view `homesum`.
- Sửa: nhật ký luôn cuộn tới dòng mới nhất khi có sự kiện mới (trước đây chỉ cuộn nếu đang ở sát đáy); không có sự kiện mới thì giữ nguyên chỗ đang xem thay vì nhảy về đầu (`ui.logSeenId`). Xem trước / kiểm tra: view `logscroll` (tiêu đề trang `LOGTEST true,true,true`).

### Thêm — skill cho Claude Code
- 29 skill bên thứ ba trong `.claude/skills/` (frontend-design, design, ui-ux-pro-max, tailwind-design-system, claude-md-improver, superpowers) + lệnh `/revise-claude-md`; nguồn & giấy phép ở `.claude/skills/THIRD_PARTY.md`.

## [1.1.0] - 2026-10-09

### Thêm — thoại theo phòng (voice chat)
- Nút **Thoại** ở phòng chờ và thanh trên cùng: vào kênh thoại của phòng, tắt/bật micro (phím **M**), tắt loa, rời thoại; số người đang trong thoại hiện trên nút.
- Huy hiệu micro trên avatar (phòng chờ, bảng người chơi): xanh = đang trong thoại, đỏ = tắt micro; bấm vào huy hiệu người khác để tắt tiếng riêng họ (chỉ ở máy mình). Viền xanh nhấp nháy quanh avatar người đang nói. Huy hiệu nhấp nháy vàng = đang nối, xám = không nối được.
- Kỹ thuật: WebRTC nối trực tiếp từng cặp (mesh, tối đa 8 người), Socket.IO chỉ chuyển tín hiệu bắt tay (`voice:join|leave|mute|signal`, `voice:peers`), âm thanh không đi qua server. Người vào sau gửi offer. Tự vào lại thoại khi socket nối lại; tự tắt khi rời phòng / bị mời ra / bot thay chỗ. `members[].voice`: `null | 'on' | 'muted'`.
- Máy chủ ICE ở `/ice.json`: STUN công khai của Google; TURN tùy chọn qua biến môi trường `TURN_URLS`, `TURN_USERNAME`, `TURN_CREDENTIAL` (xem docs/DEPLOY.md).
- Cần HTTPS hoặc localhost (quy định của trình duyệt về micro).

### Thay đổi — giao diện co giãn theo thiết bị
- Thanh trên cùng bớt chữ dần theo bề rộng (≤1500px: chỉ icon + số; ≤1180px: nút chỉ còn icon, có tooltip); điện thoại ẩn mục tiêu & tốc độ bot, gọn 2 dòng.
- Laptop màn thấp (≤820px chiều cao): thu gọn thanh gọi nhân vật, bàn 3D 360px, nhật ký theo chiều cao màn hình, ô thông tin & thanh điều khiển gọn hơn.
- Màn hẹp (≤1020px): ô thông tin của mình nằm trong trang (dưới dải hành động) thay vì nổi đè lên khay bài.
- Điện thoại: thanh gọi nhân vật & thứ tự chọn thành 1 hàng vuốt ngang; phòng chờ 2 cột ghế, tùy chọn xếp dọc; cửa sổ lượt/chọn gọn hơn.
- Màn hình cảm ứng: quạt bài luôn nâng (không có rê chuột).
- Sửa: khay bài lúc tới lượt mình bị đẩy cao 70px (chiều cao tối thiểu cũ).
- Công cụ: `scripts/preview/device.html` + `shoot.ps1 -Device 390x844` để chụp đúng kích thước điện thoại/laptop.

### Thay đổi — quạt bài
- Bỏ khung nền phía sau quạt bài. Bài trên tay mặc định hạ thấp (chỉ ló phần đầu lá: giá, tên, tranh); trỏ chuột vào quạt bài thì cả quạt nâng lên, lá đang trỏ nhô cao như trước (biến CSS `--drop`).

### Thêm — chuyển ngôn ngữ Tiếng Việt ⇄ English
- Nút **🌐 EN / VI** ở trang chủ, phòng chờ và thanh trên cùng khi chơi; trình duyệt nhớ lựa chọn (`localStorage` `citadels-lang`). Tiếng Việt vẫn là mặc định.
- Server gửi song ngữ: mỗi dòng nhật ký có `text` (vi) + `en`; tóm tắt lượt `events` + `eventsEn`; lỗi luật `GameError.en`; `errorMsg` gửi `{ vi, en }`. Tên & mô tả tiếng Anh chính thức bản 2016 cho 27 nhân vật và 41 loại công trình (`nameEn`, `descEn`; `cardsData()` cho `/cards.json`).
- Client dịch toàn bộ giao diện, cửa sổ kỹ năng, bảng điểm, trang Luật chơi (luật, nhân vật, công trình, mẹo) và tooltip/nhãn bàn 3D. Bộ nhân vật bí mật không lộ cả tên tiếng Anh (có test).
- Trang xem trước: `?lang=en`.

### Sửa lỗi
- Phù thủy chơi thay Kẻ trộm: vàng trộm được trả nhầm cho chủ lá Kẻ trộm, và nếu người đó cũng là người bị trộm thì mất sạch vàng. Giờ vàng về tay người dùng kỹ năng (`robberPi`), không bao giờ tự trộm của mình (có test). Mô phỏng in nhật ký quanh bước lỗi khi phát hiện vàng biến mất.

### Thêm — đủ 27 nhân vật bản 2016 + nhân vật số 9 + chơi 8 người
- Bộ nhân vật mặc định **ngẫu nhiên mỗi ván**: mỗi lần bắt đầu (kể cả "Chơi ván mới"), server rút 1 trong 3 nhân vật cho mỗi số (`randomCast`; số 9 có thể có hoặc không, luôn có khi 8 người). Bộ ngẫu nhiên được **giữ bí mật**: phòng chờ chỉ hiện 9 lá úp "?", không báo trong nhật ký (`opts.secretCast`); bộ tự chọn thì báo ở dòng nhật ký đầu ván. Trong ván, mỗi người chỉ thấy tên nhân vật mình đã gặp trong bảng chọn hoặc đã được nêu tên công khai (lật ngửa, được gọi, bị nhắm…); số khác hiện "Số N · ?" — lọc ở server (`viewFor` gửi `cast[r] = null`; `Game.publicRanks`, `seen`, `markSeen`). Test quét toàn ván đảm bảo không lộ tên. Mô tả Thành lũy / Tường thành lớn ghi "nhân vật số 8" thay vì tên riêng. Chủ phòng có thể chuyển sang "Tự chọn" (`options.castMode`), có nút "Bộ cơ bản" / "Rút thử 1 bộ" và cảnh báo khi bộ không hợp lệ với số người.
- 18 nhân vật thay thế: Phù thủy, Thẩm phán, Gián điệp, Kẻ tống tiền, Thầy phép, Nhà tiên tri, Hoàng đế, Nguyên lão, Tu viện trưởng, Hồng y, Nhà giả kim, Lái buôn, Nhà hàng hải, Học giả, Nhà ngoại giao, Thống chế. Nhân vật số 9: Hoàng hậu, Nghệ sĩ, Người thu thuế (kho thuế hiện trên thanh trên cùng).
- Chơi tối đa 8 người khi có nhân vật số 9; số lá lật ngửa theo bảng 9 nhân vật (4 người: 3, 5: 2, 6: 1); 7–8 người: người chọn cuối được lấy lá úp.
- Cửa sổ kỹ năng mới: chọn nhiều nhân vật + lệnh/thư thật, chọn người + màu (Gián điệp), xem bài & lấy/xây (Thầy phép), trả bài (Nhà tiên tri), trả tiền/từ chối thư đe dọa, chọn công trình để đổi (Nhà ngoại giao). Lấy / đổi / trang trí công trình bấm trực tiếp trên ô công trình hoặc nhà 3D.
- Thanh gọi nhân vật 1 → 9 hiện dấu hiệu công khai: bị ám sát, bị nhắm trộm, bị yểm bùa, lệnh bắt, thư đe dọa (lá thật chỉ người đặt thấy). Ô thông tin của mình cảnh báo tương ứng.
- Trang Luật chơi: tab Nhân vật liệt kê đủ 27 nhân vật kèm mẹo, đánh dấu nhân vật trong ván; bảng lá lật ngửa cho 8/9 nhân vật.
- Bot chơi được mọi nhân vật; mô phỏng 1400 ván (2–8 người, bộ nhân vật ngẫu nhiên, kiểm tra đủ 27 nhân vật); 15 unit test mới (`test/characters.test.js`).
- Engine: `Game.cast` (số → nhân vật), `maxRank`, `buildInfo()` (giá/lý do/Hồng y mượn vàng/Lái buôn…), `castProblem()` trong `cards.js`; hành động mới `threat`, `wizardTake`, `give`; `/cards.json` có `characters`, `baseCast`.

### Thay đổi lớn — chuyển sang luật Citadels 2016
- Hoàn thành thành phố ở **7 công trình** (mặc định; phòng vẫn chọn được 8 cho ván dài).
- Công trình tím theo bản 2016: kho 24 loại, mỗi ván rút ngẫu nhiên 14 loại vào chồng bài (54 lá thường + 14). Bỏ Nghĩa địa, Đại học. Thêm: Chuồng ngựa, Tượng đài, Đại giáo đường, Đài kỷ niệm, Nhà tế bần, Kho bạc hoàng gia, Phòng bản đồ, Giếng ước, Tháp ngà, Điện Capitol, Mỏ đá, Xưởng thủ công, Mỏ vàng, Công viên, Kho bí mật.
- Chỉnh theo 2016: Phòng thí nghiệm +2 vàng; Thư viện giữ tất cả lá rút; Đài thiên văn giá 4; Khu phố ma (đổi tên) tính màu bất kỳ, bỏ điều kiện vòng cuối; Chiến trường đổi tên Doanh trại.
- Tính điểm thêm cột "Công trình tím" (Cổng Rồng, Kho bạc, Phòng bản đồ, Tượng đài, Giếng ước, Tháp ngà, Đại giáo đường, Capitol, Kho bí mật).
- Server tính sẵn giá xây thực tế & lý do không xây được cho từng lá trên tay (`view.costs`); bot dùng chung `Game.buildBlock`.
- Chưa cài 6 công trình 2016 cần thao tác đặc biệt: Hang trộm, Giàn giáo, Kho vũ khí, Nghĩa trang, Bảo tàng, Nhà hát. Nhân vật dùng bộ 8 nhân vật cơ bản của bản 2016 (kỹ năng giống bản cổ điển); chưa có nhân vật số 9 và các bộ nhân vật thay thế.

### Thêm
- Thanh tiến trình vòng: giai đoạn hiện tại (Chọn nhân vật / Gọi nhân vật 1→8), thứ tự lượt chọn, trạng thái từng nhân vật và tóm tắt việc đã làm trong lượt.
- Lượt của người khác: hiện trực tiếp từng việc họ vừa làm. Lượt của mình: các bước ① Nhận tài nguyên → ② Kỹ năng → ③ Xây → ④ Kết thúc, có đánh dấu.
- Bảng "Tóm tắt vòng trước" khi chọn nhân vật vòng mới.
- Nhãn trên thẻ người chơi cho biết người đó đang làm gì ("Đang chọn nhân vật", "Đang chơi · Kẻ trộm").
- Nhật ký nhóm theo vòng (vòng cũ thu gọn kèm tóm tắt số lần xây/tấn công) và theo lượt nhân vật; tô màu theo loại sự kiện (tấn công, nhận thêm, xây, vương miện, hoàn thành), nhấn mạnh số tiền và đối tượng bị ảnh hưởng; bộ lọc "Quan trọng".
- Nút "Luật chơi & mẹo": cửa sổ 4 tab — luật đầy đủ, 8 nhân vật, toàn bộ công trình, mẹo chơi chung & theo nhân vật.
- Endpoint `/cards.json` cung cấp dữ liệu công trình cho trang luật chơi.
- **Vương quốc 3D** (Three.js): bàn tròn với thành phố của mọi người chơi; 28 mẫu nhà low-poly riêng cho từng loại công trình, ánh sáng & đổ bóng, xoay/phóng to camera; nhà mới mọc lên kèm bụi, nhà bị phá lún xuống; khu đất người đang chơi phát sáng; vương miện vàng bay trên thành phố người giữ; Lãnh chúa bấm thẳng vào nhà 3D để phá. Nút bật/tắt 3D (ghi nhớ trên trình duyệt).
- Hiệu ứng 2.5D: lá bài nghiêng theo chuột kèm vệt sáng, nhân vật lật 3D khi lộ diện, đồng xu bay khi vàng thay đổi (bị trộm: xu bay từ nạn nhân sang Kẻ trộm), nút bấm nổi khối.
- `npm run preview` + `scripts/preview/`: xem trước và chụp ảnh giao diện với trạng thái mẫu.
- Phụ thuộc mới: `three@0.160`.
- Bảng chọn nhân vật bật lên giữa màn hình chỉ khi tới lượt mình (lá nhân vật được chia ra kèm hiệu ứng lật; có nút tạm ẩn để xem bàn). Khi chưa tới lượt chỉ còn 1 dòng chờ.
- Bảng người chơi gọn: mỗi người 1 hàng (tên, nhân vật đã lộ diện, vàng · bài · công trình + thanh tiến độ), thành phố hiển thị bằng ô vuông nhỏ có màu/icon/giá (rê chuột xem chi tiết); Lãnh chúa vẫn bấm ô nhỏ để phá.
- Ô thông tin của mình chuyển vào cột phải (dưới nhật ký); trò chuyện khi đang chơi thu thành nút 💬 trên thanh trên cùng, có số tin chưa đọc, bấm mới mở khung chat. Khay bài chỉ chiếm cột chính, không che cột phải.
- (trước đó) Ô thông tin của mình cố định góc dưới trái: nhân vật vòng này (kèm cảnh báo bị ám sát / bị nhắm trộm), vàng, số lá bài, số công trình + thanh tiến độ, 5 ô màu đã có (thưởng +3), trạng thái lượt ("Lượt bạn: số 8 · đang gọi số 2"). Màn hẹp: thu thành 1 hàng phía trên quạt bài.
- Lượt của người khác: khung hành động thu thành 1 dải trạng thái mỏng (việc vừa làm tô màu theo loại).
- Lượt của mình làm lại giống bảng chọn nhân vật: cửa sổ "Nhận tài nguyên" với 2 lá lựa chọn lớn (kèm gợi ý nên chọn gì), cửa sổ chọn lá giữ sau khi rút, cửa sổ chọn mục tiêu kỹ năng (Sát thủ / Kẻ trộm / Pháp sư) dạng thẻ; nút điều khiển (kỹ năng, thu thuế, Phòng thí nghiệm, Lò rèn, Kết thúc lượt) gom vào thanh góc dưới phải cạnh quạt bài.
- Nhật ký to & rõ hơn: cột phải rộng hơn, cố định khi cuộn, chữ lớn hơn; dòng mới sáng lên vài giây. Mỗi dòng nhật ký có `id` tăng dần từ server.
- Bài trên tay xòe hình quạt ở mép dưới màn hình như cầm bài thật: rê chuột tới lá nào lá đó nhô lên, phóng to, sáng lên, các lá khác tối đi; lá xây được có viền vàng.

### Thay đổi — giao diện lá bài phong cách 2016
- Lá công trình: tranh cảnh vẽ bằng SVG (bầu trời theo màu: hoàng hôn vàng / chạng vạng xanh / buổi sáng / khói lửa đỏ / đêm tím, đồi & thành phố xa riêng cho từng lá), chồng đồng xu thể hiện giá, dải tên giấy da, ngọc màu loại công trình.
- Lá nhân vật: chân dung trong khung vòm có tia sáng, số thứ tự lớn góc trái, ngọc màu (Vua, Giám mục, Thương gia, Lãnh chúa). Minh họa tự vẽ, không dùng tranh gốc của bản 2016.

### Sửa lỗi
- Lá bài / thẻ nhân vật / thẻ lựa chọn bị giật khi rê chuột: không còn dùng `:hover` cho hiệu ứng nhô lên (lá rời khỏi con trỏ → hover bật/tắt liên tục); quạt bài chọn lá theo vị trí ngang cố định; độ nghiêng tính theo vị trí gốc; giữ nguyên trạng thái trỏ khi giao diện vẽ lại; hiệu ứng xuất hiện (cửa sổ, thanh lượt, chat) không chạy lại mỗi lần cập nhật; nút không còn dịch lên khi trỏ.
- Nhãn tên trên bàn 3D bị nhân đôi khi bàn được dựng lại (bắt đầu ván mới / người chơi thay đổi).

### Thay đổi
- Tên bot đổi sang tiếng Anh (Bot Arthur, Bot Merlin, ...).
- Panel xem lại vòng trước thu gọn mặc định, ghi rõ "đã kết thúc" để không bị nhầm là nhân vật của vòng hiện tại.

### Sửa lỗi
- Mô tả dài trên lá công trình bị cắt chữ: lá bài giờ tự cao theo nội dung.
- Thêm test quét toàn bộ ván để đảm bảo không bao giờ lộ nhân vật chưa được gọi.
- Khay bài che đen một phần ô thông tin ở cột phải trên màn hình rộng (bố cục căn giữa): khay bài giờ được đặt theo vị trí đo thật của cột chính (`placeTray`).

### Thêm
- Hình minh họa cho 8 nhân vật và 28 loại công trình (icon game-icons.net, CC BY 3.0, lưu cục bộ trong `public/icons.js`).
- Thông báo lớn giữa màn hình khi sang vòng mới, khi nhân vật lộ diện và khi kết thúc game.
- Hiệu ứng: số vàng tăng/giảm, công trình mới xây xuất hiện, bục vinh danh khi kết thúc.
- Tùy chọn tốc độ bot (Chậm / Vừa / Nhanh), chủ phòng đổi được cả khi đang chơi.
- Unit test luật chơi (`test/`, chạy bằng `node:test`) và quy trình SDLC với agent/skill trong `.claude/`.

### Thay đổi
- Thiết kế lại toàn bộ giao diện: trang chủ, phòng chờ, bàn chơi, lá bài, thẻ nhân vật.
- Bot chơi chậm hơn (mặc định ~1.7 giây mỗi bước, chờ lâu hơn khi nhân vật vừa lộ diện).
- Font tiêu đề chuyển sang Playfair Display để hiển thị đúng tiếng Việt có dấu.
- Server báo lỗi dễ hiểu khi cổng đã bị chiếm.

## [1.0.0] - 2026-10-09

### Thêm
- Phiên bản đầu tiên: chơi Citadels online 2–7 người, phòng chơi, bot, chat, luật cổ điển đầy đủ.
