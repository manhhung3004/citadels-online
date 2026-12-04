// Test tải bản đang chạy (Node hoặc Cloudflare): node scripts/loadtest.js <https://...> [s1|load|all]
// Mỗi người chơi giả = 1 WebSocket, tự chơi đúng luật (chọn nhân vật, lấy vàng/rút bài, xây nếu đủ tiền, kết thúc lượt).
// Gói Free của Cloudflare: cả bộ (all) ~3000 bước chơi ≈ 6.000 dòng ghi DO (hạn mức 100.000/ngày) — đừng chạy liên tục.
const WebSocket = require('ws');
const { monitorEventLoopDelay } = require('perf_hooks');
const http = (process.argv[2] || 'http://localhost:3000').replace(/\/$/, '');
const wsBase = http.replace(/^http/, 'ws');
const ABC = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
const newCode = () => Array.from({ length: 4 }, () => ABC[Math.floor(Math.random() * ABC.length)]).join('');
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const pct = (a, p) => { const s = [...a].sort((x, y) => x - y); return s[Math.min(s.length - 1, Math.floor((p / 100) * s.length))]; };
const fmt = (a) => (a.length ? `n=${a.length} p50=${pct(a, 50).toFixed(0)} p95=${pct(a, 95).toFixed(0)} p99=${pct(a, 99).toFixed(0)} max=${Math.max(...a).toFixed(0)} ms` : 'n=0');
const now = () => performance.now();
const totals = { conns: 0, msgsUp: 0, steps: 0 };

// Hành động kế tiếp của người chơi giả (null = chưa tới lượt)
function decide(g, forceEnd) {
  if (!g || g.phase === 'ended') return null;
  if (g.phase === 'draft') return g.draft && g.draft.options && g.draft.options.length ? { type: 'pick', rank: g.draft.options[0] } : null;
  const t = g.turn;
  if (g.phase !== 'turns' || !t || t.pi !== g.me) return null;
  if (t.choosing && t.drawn && t.drawn.length) return { type: 'keepCard', cardId: t.drawn[0].id };
  if (!t.actionTaken) return g.hand.length < 2 ? { type: 'drawCards' } : { type: 'takeGold' };
  if (t.threat) return { type: 'threat', pay: false };
  // Hoàng đế bắt buộc trao vương miện trước khi kết thúc lượt
  if (t.key === 'emperor' && !t.abilityUsed && g.targets && g.targets.emperor.length) return { type: 'ability', target: g.targets.emperor[0] };
  if (forceEnd) return { type: 'endTurn' };
  const gold = g.players[g.me].gold;
  const c = t.builds < t.maxBuilds && g.hand.find((h) => g.costs && g.costs[h.id] && !g.costs[h.id].why && g.costs[h.id].cost <= gold);
  if (c) return { type: 'build', cardId: c.id };
  return { type: 'endTurn' };
}

function client(code, id, m) {
  const c = { id, last: null, errors: [], errStreak: 0, inflight: null, acting: false, think: 0, forceEnd: false, closedByUs: false, waiters: [] };
  c.connect = () => new Promise((res, rej) => {
    const t0 = now();
    c.ws = new WebSocket(`${wsBase}/ws?room=${code}&id=${id}`);
    totals.conns++;
    c.ws.on('open', () => { m.connect.push(now() - t0); res(); });
    c.ws.on('error', (e) => { m.wsErrors.push(e.message); rej(e); });
    c.ws.on('close', (n) => { if (!c.closedByUs) m.unexpectedClose.push(n); });
    c.ws.on('message', (raw) => {
      const s = raw.toString();
      if (s === 'pong') { if (c.pingAt) { m.ping.push(now() - c.pingAt); c.pingAt = null; } return; }
      const msg = JSON.parse(s);
      if (msg.ev === 'state') {
        m.bytes.push(s.length);
        c.last = msg.data;
        if (c.inflight) { m.rtt.push(now() - c.inflight); c.inflight = null; c.errStreak = 0; }
        c.waiters.forEach((w) => w());
        c.maybeAct();
      } else if (msg.ev === 'errorMsg') {
        c.errors.push(msg.data.en);
        c.waiters.forEach((w) => w());
        if (!c.inflight) return;
        c.inflight = null;
        // Lỗi lần đầu → thử kết thúc lượt; vẫn lỗi thì chờ server tự hết giờ
        if (++c.errStreak === 1) { c.forceEnd = true; setTimeout(() => c.maybeAct(), 50); }
      }
    });
  });
  c.emit = (ev, data) => { totals.msgsUp++; c.ws.send(JSON.stringify({ ev, data })); };
  c.until = (pred, ms, what) => new Promise((res, rej) => {
    const f = () => { if (pred()) { clearTimeout(timer); c.waiters = c.waiters.filter((w) => w !== f); res(); } };
    const timer = setTimeout(() => { c.waiters = c.waiters.filter((w) => w !== f); rej(new Error(`${id}: quá giờ chờ ${what}`)); }, ms);
    c.waiters.push(f);
    f();
  });
  // Tới lượt mình: chờ thời gian suy nghĩ rồi gửi 1 hành động, đợi phản hồi mới tính bước tiếp
  c.maybeAct = () => {
    if (!c.acting || c.inflight || c.scheduled || c.errStreak > 1 || !c.last || !decide(c.last.game, c.forceEnd)) return;
    c.scheduled = true;
    setTimeout(() => {
      c.scheduled = false;
      const a = c.acting && !c.inflight && decide(c.last.game, c.forceEnd);
      if (!a) return;
      c.forceEnd = false;
      const sent = (c.inflight = now());
      totals.steps++;
      m.steps++;
      c.emit('action', a);
      // 10 giây không phản hồi (bị giới hạn tần suất / mất tin) → ghi nhận rồi thả
      setTimeout(() => { if (c.inflight === sent) { m.timeouts++; c.inflight = null; } }, 10000);
    }, c.think);
  };
  return c;
}

async function room(n, think, m) {
  let code, host;
  for (let tries = 0; tries < 3; tries++) {
    code = newCode();
    host = client(code, `perf-${code}-0`, m);
    await host.connect();
    const t0 = now();
    host.emit('create', { name: 'Perf 0' });
    await host.until(() => host.last && 'room' in host.last, 10000, 'tạo phòng');
    if (host.last.room) { m.create.push(now() - t0); break; }
    host.closedByUs = true; host.ws.close(); // trùng mã phòng đang có người → thử mã khác
  }
  const cs = [host];
  await Promise.all(Array.from({ length: n - 1 }, async (_, i) => {
    const c = client(code, `perf-${code}-${i + 1}`, m);
    cs.push(c);
    await c.connect();
    const t0 = now();
    c.emit('join', { name: `Perf ${i + 1}` });
    await c.until(() => c.last && c.last.room, 10000, 'vào phòng');
    m.join.push(now() - t0);
  }));
  await host.until(() => host.last.room.members.length === n, 10000, 'đủ người');
  cs.forEach((c) => { c.think = think; c.acting = true; });
  const t0 = now();
  host.emit('start');
  await Promise.all(cs.map((c) => c.until(() => c.last.game, 10000, 'bắt đầu')));
  m.start.push(now() - t0);
  return cs;
}

async function stage(label, rooms, n, think, ms) {
  const m = { connect: [], create: [], join: [], start: [], rtt: [], ping: [], bytes: [], steps: 0, timeouts: 0, wsErrors: [], unexpectedClose: [] };
  const lag = monitorEventLoopDelay({ resolution: 10 });
  lag.enable();
  console.log(`\n=== ${label}: ${rooms} phòng × ${n} người = ${rooms * n} kết nối, suy nghĩ ${think}ms, chạy ${ms / 1000}s ===`);
  const t0 = now();
  const res = await Promise.allSettled(Array.from({ length: rooms }, () => room(n, think, m)));
  res.filter((r) => r.status === 'rejected').forEach((r) => console.log('  phòng lỗi:', r.reason.message));
  const ok = res.filter((r) => r.status === 'fulfilled').map((r) => r.value);
  console.log(`  dựng ${ok.length}/${rooms} phòng trong ${((now() - t0) / 1000).toFixed(1)}s`);
  await sleep(ms);
  const all = ok.flat();
  all.forEach((c) => { c.acting = false; });
  // 'ping' được Cloudflare trả lời tự động (không đánh thức phòng) = độ trễ mạng nền
  for (const c of all.slice(0, 5)) for (let i = 0; i < 5; i++) { c.pingAt = now(); c.ws.send('ping'); await sleep(150); }
  const rounds = ok.map((cs) => cs[0].last.game.round);
  const ended = ok.filter((cs) => cs[0].last.game.phase === 'ended').length;
  // Rời phòng → phòng hết người thật bị xóa khỏi bộ nhớ
  all.forEach((c) => { if (c.ws.readyState === 1) c.emit('leave'); });
  await sleep(1500);
  all.forEach((c) => { c.closedByUs = true; c.ws.close(); });
  lag.disable();
  const errs = {};
  all.flatMap((c) => c.errors).forEach((e) => { errs[e] = (errs[e] || 0) + 1; });
  console.log(`  mở WebSocket      ${fmt(m.connect)}`);
  console.log(`  tạo phòng         ${fmt(m.create)}`);
  console.log(`  vào phòng         ${fmt(m.join)}`);
  console.log(`  bắt đầu ván       ${fmt(m.start)}`);
  console.log(`  thao tác → state  ${fmt(m.rtt)}`);
  console.log(`  ping mạng nền     ${fmt(m.ping)}`);
  console.log(`  bước đã chơi ${m.steps} (${(m.steps / (ms / 1000)).toFixed(1)}/s), vòng ${Math.min(...rounds)}–${Math.max(...rounds)}, ván kết thúc ${ended}`);
  console.log(`  gói state trung bình ${(m.bytes.reduce((a, b) => a + b, 0) / m.bytes.length / 1024).toFixed(1)} KB, nhận ${m.bytes.length} gói`);
  console.log(`  không phản hồi ${m.timeouts}, lỗi WS ${m.wsErrors.length}, đóng bất ngờ ${m.unexpectedClose.length} ${JSON.stringify([...new Set(m.unexpectedClose)])}, lỗi luật ${JSON.stringify(errs)}`);
  console.log(`  event loop máy test p99 ${(lag.percentile(99) / 1e6).toFixed(0)} ms (cao → số đo bị máy test làm chậm)`);
}

async function staticTest() {
  console.log('=== Tải trang ===');
  const trace = await (await fetch(`${http}/cdn-cgi/trace`)).text().catch(() => '');
  console.log('  điểm Cloudflare:', (trace.match(/colo=(\w+)/) || [])[1] || '-');
  for (const p of ['/', '/app.js', '/style.css', '/city3d.js', '/vendor/three/build/three.module.js', '/cards.json']) {
    const ts = [];
    let size = 0, status = 0;
    for (let i = 0; i < 5; i++) {
      const t0 = now();
      const r = await fetch(http + p);
      size = (await r.arrayBuffer()).byteLength;
      status = r.status;
      ts.push(now() - t0);
    }
    console.log(`  ${p.padEnd(36)} ${status} ${(size / 1024).toFixed(0).padStart(5)} KB  lần đầu ${ts[0].toFixed(0)} ms, sau đó ${fmt(ts.slice(1))}`);
  }
}

(async () => {
  const only = process.argv[3] || 'all';
  if (only === 'all' || only === 's1') { await staticTest(); await stage('S1 — 1 phòng bấm liên tục (sức chịu 1 phòng)', 1, 4, 0, 20000); }
  if (only === 'all' || only === 'load') {
    await stage('S2 — 10 phòng cùng lúc', 10, 4, 500, 30000);
    await stage('S3 — 40 phòng × 6 người', 40, 6, 500, 30000);
  }
  console.log(`\nTổng: ${totals.conns} kết nối, ${totals.msgsUp} tin gửi lên, ${totals.steps} bước chơi`);
  console.log(`Ước tính hạn mức Cloudflare đã dùng: request ≈ ${Math.round(totals.conns + totals.msgsUp / 20)} / 100.000, dòng ghi DO ≈ ${totals.steps * 2 + totals.conns * 3} / 100.000`);
  process.exit(0);
})().catch((e) => { console.error('LỖI:', e); process.exit(1); });
