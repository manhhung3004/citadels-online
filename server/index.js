// Server Node: Express phục vụ client + WebSocket /ws?room=MÃ&id=… (mỗi phòng 1 Room trong RAM).
// Cùng giao thức với bản Cloudflare (cf/worker.js); logic phòng nằm ở server/room.js.
const fs = require('fs');
const path = require('path');
const http = require('http');
const zlib = require('zlib');
const express = require('express');
const { WebSocketServer } = require('ws');
const { Room, limiter, iceServers, cleanId, CODE_RE } = require('./room');
const { cardsData } = require('./cards');

const PORT = process.env.PORT || 3000;
// BOT_DELAY (ms) ghi đè thời gian bot suy nghĩ; TURN_TIME (giây) ghi đè 90 giây mỗi lượt — dùng khi test
const cfg = { botDelay: Number(process.env.BOT_DELAY) || 0, turnTime: (Number(process.env.TURN_TIME) || 90) * 1000 };

const app = express();
// Bản build Unity nén Brotli (public/Build/*.br): gửi kèm Content-Encoding để trình duyệt tự giải nén + biên dịch WASM
// trong lúc tải. Trình duyệt chỉ nhận br qua HTTPS / localhost — vào bằng http://IP-LAN thì giải nén sẵn ở server.
const BUILD = path.join(__dirname, '..', 'public', 'Build');
const BR_TYPES = { '.wasm': 'application/wasm', '.js': 'application/javascript' };
const unbr = new Map(); // tên file + mtime → nội dung đã giải nén
app.get('/Build/*.br', (req, res, next) => {
  const name = path.basename(req.path);
  const file = path.join(BUILD, name);
  if (!fs.existsSync(file)) return next();
  res.type(BR_TYPES[path.extname(name.slice(0, -3))] || 'application/octet-stream');
  if (/\bbr\b/.test(req.get('Accept-Encoding') || '')) return res.set('Content-Encoding', 'br').sendFile(name, { root: BUILD });
  const key = name + fs.statSync(file).mtimeMs;
  if (!unbr.has(key)) unbr.set(key, zlib.brotliDecompressSync(fs.readFileSync(file)));
  res.send(unbr.get(key));
});
app.use(express.static(path.join(__dirname, '..', 'public')));
// Dữ liệu công trình (k8s dùng làm health check)
app.get('/cards.json', (req, res) => res.json(cardsData()));
app.get('/ice.json', (req, res) => res.json(iceServers(process.env)));
// Danh sách phòng (trang chủ): phòng chờ trước rồi tới bàn đang chơi, trong mỗi nhóm mới tạo trước — Map giữ thứ tự thêm vào, sort ổn định
app.get('/rooms.json', (req, res) => res.json([...rooms.values()].reverse().map((r) => r.listing()).filter(Boolean)
  .sort((a, b) => (a.status === 'playing') - (b.status === 'playing')).slice(0, 30)));
const server = http.createServer(app);
// Gói từ client tối đa 64KB. Nén WebSocket bật qua WS_COMPRESS=1 (bớt băng thông nhưng tốn CPU — máy chủ yếu thì để tắt)
const wss = new WebSocketServer({ server, path: '/ws', maxPayload: 64 * 1024, perMessageDeflate: process.env.WS_COMPRESS === '1' ? { threshold: 2048 } : false });

// Không để 1 lỗi bất ngờ làm sập cả server (mọi phòng đang chơi sẽ mất): ghi log rồi chạy tiếp
process.on('uncaughtException', (e) => console.error('Lỗi chưa bắt:', e));
process.on('unhandledRejection', (e) => console.error('Promise lỗi chưa bắt:', e));
process.on('SIGTERM', () => process.exit(0)); // Node chạy là PID 1 trong container sẽ bỏ qua SIGTERM → pod dừng chậm 30s

const rooms = new Map(); // mã → Room
const sockets = new Map(); // `${mã} ${playerId}` → WebSocket mới nhất của người đó
const timers = new Map(); // mã → setTimeout tới lần wake() kế tiếp

const sendIn = (code) => (pid, ev, data) => {
  const ws = sockets.get(`${code} ${pid}`);
  if (ws && ws.readyState === ws.OPEN) ws.send(JSON.stringify({ ev, data }));
};

// Sau mỗi thay đổi: phòng hết người thật thì xóa, còn thì hẹn lần wake() kế tiếp
function settle(room) {
  clearTimeout(timers.get(room.code));
  if (!room.alive()) { rooms.delete(room.code); timers.delete(room.code); return; }
  rooms.set(room.code, room);
  const t = room.nextWake();
  if (t) timers.set(room.code, setTimeout(() => { room.wake(); settle(room); }, Math.max(0, t - Date.now())));
}

wss.on('connection', (ws, req) => {
  const q = new URL(req.url, 'http://x').searchParams;
  const code = String(q.get('room') || '').toUpperCase();
  const pid = cleanId(q.get('id'));
  if (!CODE_RE.test(code) || !pid) return ws.close(1008, 'bad room');
  const key = `${code} ${pid}`;
  sockets.set(key, ws);
  const limited = limiter();
  ws.on('message', (raw) => {
    if (sockets.get(key) !== ws) return; // kết nối cũ của cùng người chơi
    const s = raw.toString();
    if (s === 'ping') return ws.send('pong');
    let m;
    try { m = JSON.parse(s); } catch { return; }
    if (!m || typeof m.ev !== 'string' || limited(m.ev)) return;
    const room = rooms.get(code) || new Room(code, { ...cfg, send: sendIn(code) });
    room.handle(pid, m.ev, m.data);
    settle(room);
  });
  ws.on('close', () => {
    if (sockets.get(key) !== ws) return;
    sockets.delete(key);
    const room = rooms.get(code);
    if (room) { room.disconnect(pid); settle(room); }
  });
});

server.on('error', (e) => {
  if (e.code === 'EADDRINUSE') {
    console.error(`Cổng ${PORT} đang bị chiếm. Tắt tiến trình cũ (pkill -f "node server/index.js") hoặc chạy cổng khác: PORT=3001 npm start`);
    process.exit(1);
  }
  throw e;
});

server.listen(PORT, () => console.log(`Citadels server chạy tại http://localhost:${PORT}`));
