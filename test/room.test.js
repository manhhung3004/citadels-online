// Phòng chơi (server/room.js) — không cần mạng: send giả ghi lại tin gửi đi, hẹn giờ gọi wake() bằng tay
const test = require('node:test');
const assert = require('node:assert/strict');
const { Room } = require('../server/room');
const { botAction } = require('../server/bot');

function makeRoom() {
  const out = [];
  const cfg = { send: (pid, ev, data) => out.push({ pid, ev, data }) };
  const r = new Room('K7QX', cfg);
  return { r, out, cfg, last: (pid, ev) => out.filter((m) => m.pid === pid && m.ev === ev).pop() };
}

// Chơi tới hết ván: người thật đi bằng nước của bot, bot đi khi wake() tới botAt
function playOut(r, roundtrip) {
  for (let i = 0; r.game.phase !== 'ended'; i++) {
    assert.ok(i < 20000, 'ván không kết thúc');
    const g = r.game;
    const pi = g.currentActor();
    if (g.players[pi].isBot) { assert.ok(r.botAt, 'bot tới lượt mà không hẹn giờ'); r.wake(r.botAt); }
    else r.handle(g.players[pi].id, 'action', botAction(g, pi));
    if (roundtrip) r = Room.fromJSON(JSON.parse(JSON.stringify(r)), r.cfg);
  }
  return r;
}

test('tạo phòng, vào phòng, thêm bot, chơi hết ván', () => {
  const { r, last } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('b', 'addBot'); // không phải chủ phòng → bỏ qua
  r.handle('a', 'addBot');
  assert.deepEqual(r.members.map((m) => m.name), ['An', 'Bình', 'Bot Arthur']);
  r.handle('a', 'start');
  playOut(r);
  assert.equal(r.game.results.length, 3);
  assert.equal(last('b', 'state').data.game.phase, 'ended');
  assert.equal(r.botAt, null);
  assert.equal(r.deadlineAt, null);
});

test('alarm chạy sớm vài ms (Cloudflare, ms nguyên) → bot vẫn hành động; mốc hẹn là số nguyên', () => {
  const { r } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  for (let i = 0; i < 3; i++) r.handle('a', 'addBot');
  r.handle('a', 'start');
  for (let k = 0; k < 6; k++) {
    const g = r.game;
    const pi = g.currentActor();
    if (!g.players[pi].isBot) { r.handle(g.players[pi].id, 'action', botAction(g, pi)); continue; }
    assert.ok(Number.isInteger(r.botAt), `botAt phải là ms nguyên: ${r.botAt}`);
    const before = JSON.stringify(g.toJSON());
    r.wake(r.botAt - 3); // alarm tới sớm 3ms
    assert.notEqual(JSON.stringify(r.game.toJSON()), before, 'bot không hành động khi alarm sớm 3ms');
  }
});

test('lưu / khôi phục cả phòng sau mỗi bước vẫn chơi hết ván', () => {
  const { r } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  for (let i = 0; i < 4; i++) r.handle('a', 'addBot');
  r.handle('a', 'start');
  const end = playOut(r, true);
  assert.equal(end.game.results.length, 5);
});

test('người thật hết giờ → wake() xử lý mặc định, bước tiếp theo có đồng hồ mới', () => {
  const { r } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('a', 'start');
  const key = r.timerKey;
  assert.ok(r.deadlineAt && key);
  r.wake(r.deadlineAt);
  assert.notEqual(r.timerKey, key);
});

test('vào phòng lỗi: không có phòng / đã bắt đầu / đủ người → báo lỗi và trả "không ở phòng nào"', () => {
  const { r, last } = makeRoom();
  r.handle('x', 'join', { name: 'X' });
  assert.equal(last('x', 'errorMsg').data.en, 'Room not found');
  assert.equal(last('x', 'state').data.room, null);
  r.handle('a', 'create', { name: 'An' });
  for (let i = 0; i < 7; i++) r.handle('a', 'addBot');
  r.handle('y', 'join', { name: 'Y' });
  assert.match(last('y', 'errorMsg').data.en, /full/);
  r.handle('a', 'start');
  r.handle('z', 'join', { name: 'Z' });
  assert.match(last('z', 'errorMsg').data.en, /already started/);
  r.handle('q', 'create', { name: 'Q' }); // mã đã có người dùng
  assert.equal(last('q', 'state').data.room, null);
  assert.equal(r.hostId, 'a');
});

test('rời giữa ván → bot chơi thay, chủ phòng chuyển; người thật cuối cùng rời → phòng hết', () => {
  const { r, last } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('a', 'start');
  r.handle('a', 'leave');
  assert.equal(last('a', 'state').data.room, null);
  assert.equal(r.hostId, 'b');
  assert.ok(r.game.players.find((p) => p.id === 'a').isBot);
  r.handle('b', 'leave');
  assert.equal(r.alive(), false);
});

test('mọi người mất kết nối → 10 phút sau wake() bỏ phòng; quay lại kịp thì giữ', () => {
  const { r } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.disconnect('a');
  const t = r.nextWake();
  assert.ok(t > Date.now() + 9 * 60 * 1000);
  r.handle('a', 'hello');
  assert.equal(r.nextWake(), null);
  r.disconnect('a');
  r.wake(r.nextWake());
  assert.equal(r.alive(), false);
});

test('thoại: chỉ chuyển tín hiệu giữa 2 người cùng đang trong thoại', () => {
  const { r, out } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('a', 'voice:join');
  r.handle('a', 'voice:signal', { to: 'b', data: { sdp: 'x' } });
  assert.ok(!out.some((m) => m.ev === 'voice:signal'));
  r.handle('b', 'voice:join');
  r.handle('a', 'voice:signal', { to: 'b', data: { sdp: 'x' } });
  assert.deepEqual(out.filter((m) => m.ev === 'voice:signal').map((m) => [m.pid, m.data.from]), [['b', 'a']]);
  r.handle('a', 'constructor'); // tên sự kiện lạ không làm gì
  r.handle('a', '__proto__');
});
