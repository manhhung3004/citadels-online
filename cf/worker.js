// Bản Cloudflare (gói Free): Worker phục vụ file tĩnh public/ + mỗi phòng 1 Durable Object (RoomDO).
// Cùng giao thức WebSocket với server Node (server/index.js); logic phòng dùng chung server/room.js.
// WebSocket Hibernation: phòng không ai thao tác thì DO "ngủ" (không tính thời gian chạy). Trạng thái phòng lưu vào
// SQLite của DO sau mỗi thay đổi, hẹn giờ (bot, 90 giây/lượt, dọn phòng) bằng alarm → ngủ dậy / deploy lại vẫn chơi tiếp.
import { DurableObject } from 'cloudflare:workers';
import { Room, limiter, iceServers, cleanId, CODE_RE } from '../server/room.js';
import { cardsData } from '../server/cards.js';

const BR_TYPES = { '.wasm': 'application/wasm', '.js': 'application/javascript' };
const LIST_DEBOUNCE = 2000; // ms: gộp các thay đổi mục danh sách phòng (thêm bot, đổi tuỳ chọn liên tiếp) thành 1 lần báo LobbyDO
// shortcut: mục không được gỡ (DO khởi động lại đúng lúc đang chờ báo) sẽ tự bỏ sau 6 giờ; cần chính xác hơn thì RoomDO báo lại định kỳ
const LIST_TTL = 6 * 3600 * 1000;
const lobby = (env) => env.LOBBY.get(env.LOBBY.idFromName('lobby'));
// /rooms.json giữ 5 giây trong isolate (mỗi người ở trang chủ hỏi 10 giây/lần) → ít request tới LobbyDO.
// Biến trong isolate thay cho Cache API: chạy cả ở *.workers.dev lẫn wrangler dev
let roomsCache = { at: 0, body: '[]' };

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    // Bản build Unity nén Brotli (wrangler.jsonc: run_worker_first cho /Build/*): trả nguyên byte đã nén kèm
    // Content-Encoding — encodeBody 'manual' để Cloudflare không nén lại; trình duyệt tự giải nén + biên dịch WASM khi tải
    if (url.pathname.startsWith('/Build/')) {
      const res = await env.ASSETS.fetch(req);
      if (!res.ok || !url.pathname.endsWith('.br')) return res;
      const headers = new Headers(res.headers);
      headers.set('Content-Encoding', 'br');
      headers.set('Content-Type', BR_TYPES[url.pathname.slice(0, -3).match(/\.\w+$/)?.[0]] || 'application/octet-stream');
      return new Response(res.body, { status: res.status, headers, encodeBody: 'manual' });
    }
    if (url.pathname === '/cards.json') return Response.json(cardsData());
    if (url.pathname === '/ice.json') return Response.json(iceServers(env));
    if (url.pathname === '/rooms.json') {
      if (Date.now() - roomsCache.at > 5000) roomsCache = { at: Date.now(), body: JSON.stringify(await lobby(env).list()) };
      return new Response(roomsCache.body, { headers: { 'Content-Type': 'application/json' } });
    }
    if (url.pathname === '/ws') {
      const code = String(url.searchParams.get('room') || '').toUpperCase();
      if (!CODE_RE.test(code) || !cleanId(url.searchParams.get('id'))) return new Response('Bad room', { status: 400 });
      if (req.headers.get('Upgrade') !== 'websocket') return new Response('Expected WebSocket', { status: 426 });
      return env.ROOMS.get(env.ROOMS.idFromName(code)).fetch(req);
    }
    return new Response('Not found', { status: 404 });
  },
};

export class RoomDO extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    this.cfg = { botDelay: Number(env.BOT_DELAY) || 0, turnTime: (Number(env.TURN_TIME) || 90) * 1000, send: (pid, ev, data) => this.sendTo(pid, ev, data) };
    this.limits = new Map(); // WebSocket → bộ đếm tần suất (mất khi DO ngủ — chỉ là bộ đếm)
    // Nhịp 'ping' của client được trả lời tự động, không đánh thức DO
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair('ping', 'pong'));
    ctx.blockConcurrencyWhile(async () => {
      const s = await ctx.storage.get('room');
      this.saved = !!s;
      this.room = s ? Room.fromJSON(JSON.parse(s), this.cfg) : null;
      // Mục LobbyDO đang giữ cho phòng này = mục của phòng đã lưu (đã báo trước khi DO ngủ); chưa có phòng: chưa rõ → báo lần đầu
      this.listed = s ? JSON.stringify(this.room.listing()) : undefined;
      this.alarmAt = await ctx.storage.getAlarm();
      // Vừa khởi động lại (deploy): kết nối cũ đã mất → ai không còn WebSocket thì coi là offline, hẹn dọn phòng nếu không ai quay lại
      if (this.room) {
        for (const m of this.room.members) if (m.online && !ctx.getWebSockets(m.id).length) { m.online = false; m.voice = null; }
        if (!this.room.members.some((m) => !m.isBot && m.online) && !this.room.idleSince) { this.room.idleSince = Date.now(); this.room.dirty = true; await this.save(); }
      }
    });
  }

  sendTo(pid, ev, data) {
    const msg = JSON.stringify({ ev, data });
    for (const ws of this.ctx.getWebSockets(pid)) {
      try { ws.send(msg); } catch { /* kết nối vừa đóng */ }
    }
  }

  async fetch(req) {
    const url = new URL(req.url);
    const code = String(url.searchParams.get('room')).toUpperCase();
    const pid = cleanId(url.searchParams.get('id'));
    const { 0: client, 1: server } = new WebSocketPair();
    this.ctx.acceptWebSocket(server, [pid]);
    server.serializeAttachment({ code, pid });
    return new Response(null, { status: 101, webSocket: client });
  }

  async webSocketMessage(ws, raw) {
    if (typeof raw !== 'string' || raw.length > 64 * 1024) return;
    let m;
    try { m = JSON.parse(raw); } catch { return; }
    if (!m || typeof m.ev !== 'string') return;
    let limited = this.limits.get(ws);
    if (!limited) this.limits.set(ws, (limited = limiter()));
    if (limited(m.ev)) return;
    const { code, pid } = ws.deserializeAttachment();
    this.room = this.room || new Room(code, this.cfg);
    this.room.handle(pid, m.ev, m.data);
    await this.save();
  }

  async webSocketClose(ws) {
    this.limits.delete(ws);
    try { ws.close(); } catch { /* đã đóng */ }
    const { pid } = ws.deserializeAttachment();
    if (this.room && !this.ctx.getWebSockets(pid).some((w) => w !== ws && w.readyState === 1)) {
      this.room.disconnect(pid);
      await this.save();
    }
  }

  async webSocketError(ws) { await this.webSocketClose(ws); }

  async alarm() {
    this.alarmAt = null;
    if (!this.room) return;
    this.room.wake();
    await this.save();
  }

  // Lưu phòng nếu đổi + đặt alarm cho lần wake() kế tiếp; phòng hết người thật thì xóa sạch
  async save() {
    const r = this.room;
    const st = this.ctx.storage;
    this.code = r.code;
    // Mục danh sách phòng đổi → hẹn báo LobbyDO (setTimeout giữ DO thức tới lúc báo)
    if (JSON.stringify(r.alive() ? r.listing() : null) !== this.listed && !this.listTimer) this.listTimer = setTimeout(() => this.relist(), LIST_DEBOUNCE);
    if (!r.alive()) {
      this.room = null;
      if (this.saved || this.alarmAt) { await st.deleteAlarm(); await st.deleteAll(); }
      this.saved = false;
      this.alarmAt = null;
      return;
    }
    if (r.dirty) { r.dirty = false; this.saved = true; await st.put('room', JSON.stringify(r)); }
    let t = r.nextWake();
    // Mốc đã qua (vd. đang trong alarm): hẹn sau hiện tại 20ms — alarm đặt trùng/trước giờ alarm đang chạy bị xóa khi nó xong
    if (t) t = Math.max(t, Date.now() + 20);
    if (t !== this.alarmAt) { this.alarmAt = t; await (t ? st.setAlarm(t) : st.deleteAlarm()); }
  }

  // Báo LobbyDO mục hiện tại (null = gỡ) nếu khác lần báo trước; lỗi thì lần lưu sau báo lại
  async relist() {
    this.listTimer = null;
    const item = this.room ? this.room.listing() : null;
    const s = JSON.stringify(item);
    if (s === this.listed) return;
    this.listed = s;
    try { await lobby(this.env).update(this.code, item); } catch (e) { this.listed = undefined; console.error('Báo danh sách phòng lỗi:', e); }
  }
}

// Danh sách phòng chờ + bàn đang chơi (GET /rooms.json): 1 DO duy nhất (idFromName('lobby')), mỗi phòng 1 khoá trong SQLite.
// RoomDO chỉ gọi update() khi mục của phòng thật sự đổi → mỗi lần gọi ghi đúng 1 dòng
export class LobbyDO extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    ctx.blockConcurrencyWhile(async () => { this.rooms = await ctx.storage.list(); }); // mã → { ...mục, at: lúc vào danh sách }
  }

  async update(code, item) {
    if (!item) { if (this.rooms.delete(code)) await this.ctx.storage.delete(code); return; }
    const v = { ...item, at: this.rooms.get(code)?.at || Date.now() };
    this.rooms.set(code, v);
    await this.ctx.storage.put(code, v);
  }

  // Tối đa 30 phòng: phòng chờ trước rồi tới bàn đang chơi, trong mỗi nhóm mới vào danh sách trước; bỏ mục quá LIST_TTL
  list() {
    const old = Date.now() - LIST_TTL;
    for (const [k, v] of this.rooms) if (v.at < old) { this.rooms.delete(k); this.ctx.storage.delete(k); }
    return [...this.rooms.values()].sort((a, b) => (a.status === 'playing') - (b.status === 'playing') || b.at - a.at).slice(0, 30).map(({ at, ...item }) => item);
  }
}
