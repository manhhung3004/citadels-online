// Phòng chơi (server/room.js) — không cần mạng: send giả ghi lại tin gửi đi, hẹn giờ gọi wake() bằng tay
const test = require('node:test');
const assert = require('node:assert/strict');
const { Room, limiter } = require('../server/room');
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

test('khoá bàn / mật khẩu: chặn người mới, người trong phòng vẫn vào lại; mật khẩu không bao giờ gửi cho client', () => {
  const { r, out, last } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('b', 'setOption', { locked: true, password: 'x' }); // không phải chủ phòng → bỏ qua
  assert.deepEqual([r.options.locked, r.options.password], [false, '']);
  r.handle('a', 'setOption', { locked: 'yes', password: 123 }); // sai kiểu → bỏ qua
  assert.deepEqual([r.options.locked, r.options.password], [false, '']);
  r.handle('a', 'setOption', { password: `  ${'m'.repeat(40)}  ` });
  assert.equal(r.options.password, 'm'.repeat(32));
  assert.deepEqual(last('b', 'state').data.room.options.hasPassword, true);
  assert.ok(!('password' in last('b', 'state').data.room.options));

  for (const pw of [undefined, '', 'M'.repeat(32), ` ${'m'.repeat(32)}`, { toString: () => 'm'.repeat(32) }]) {
    r.handle('c', 'join', { name: 'Chi', password: pw });
    assert.deepEqual(last('c', 'errorMsg').data, { vi: 'Sai mật khẩu', en: 'Wrong password' });
    assert.equal(last('c', 'state').data.room, null);
  }
  r.handle('c', 'join', { name: 'Chi', password: 'm'.repeat(32) });
  assert.equal(r.members.length, 3);

  r.handle('a', 'setOption', { locked: true, password: '' });
  assert.deepEqual(last('a', 'state').data.room.options.locked, true);
  assert.deepEqual(last('a', 'state').data.room.options.hasPassword, false);
  r.handle('d', 'join', { name: 'Dũng' });
  assert.deepEqual(last('d', 'errorMsg').data, { vi: 'Bàn đã khoá', en: 'This table is locked' });
  assert.equal(last('d', 'state').data.room, null);
  r.disconnect('c');
  r.handle('c', 'join', { name: 'Chi' }); // đã ở trong phòng → vào lại dù khoá
  assert.ok(r.me('c').online);

  r.handle('a', 'setOption', { locked: false, password: 'pw' });
  r.handle('a', 'start');
  r.handle('c', 'leave'); // rời giữa ván (bot thay) → coi như người mới
  r.game.phase = 'ended';
  r.handle('a', 'backToLobby');
  r.handle('c', 'join', { name: 'Chi' });
  assert.equal(last('c', 'errorMsg').data.en, 'Wrong password');
  r.handle('c', 'join', { name: 'Chi', password: 'pw' });
  assert.ok(r.me('c').online && !r.me('c').isBot);

  // Mật khẩu không có trong tin gửi đi lẫn trong log ván
  const sent = JSON.stringify(out);
  assert.ok(!sent.includes('m'.repeat(32) + '"') && !sent.includes('"pw"'));
  const limited = limiter();
  assert.deepEqual([1, 2, 3, 4, 5, 6].map(() => limited('join')), [false, false, false, false, false, true]);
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

test('biểu cảm nhanh: chuyển cho mọi người đang kết nối, không lưu vào phòng; key lạ / bot / người ngoài bỏ qua', () => {
  const { r, out } = makeRoom();
  const emotes = () => out.splice(0).filter((m) => m.ev === 'emote').map((m) => [m.pid, m.data.id, m.data.key]);
  r.handle('a', 'create', { name: 'An' });
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('c', 'join', { name: 'Chi' });
  r.handle('a', 'addBot');
  const bot = r.members.find((m) => m.isBot).id;
  r.disconnect('c');
  r.dirty = false;
  const saved = JSON.stringify(r);
  emotes();
  r.handle('b', 'emote', 'gg');
  assert.deepEqual(emotes(), [['a', 'b', 'gg'], ['b', 'b', 'gg']]);
  for (const [pid, key] of [['b', 'xyz'], ['b', { key: 'gg' }], ['b', '__proto__'], ['x', 'gg'], [bot, 'gg']]) r.handle(pid, 'emote', key);
  assert.deepEqual(emotes(), []);
  assert.equal(r.dirty, false);
  assert.equal(JSON.stringify(r), saved);
  // Đang chơi và sau khi ván kết thúc vẫn gửi được
  r.handle('c', 'hello');
  r.handle('a', 'start');
  r.handle('c', 'emote', 'wow');
  assert.deepEqual(emotes().map((e) => e[0]), ['a', 'b', 'c']);
  playOut(r);
  r.handle('a', 'emote', 'thanks');
  assert.deepEqual(emotes(), [['a', 'a', 'thanks'], ['b', 'a', 'thanks'], ['c', 'a', 'thanks']]);
  const limited = limiter();
  assert.deepEqual([1, 2, 3, 4].map(() => limited('emote')), [false, false, false, true]);
});

test('avatar: chỉ nhận đầu thú trong danh sách, icon nhân vật kiểu cũ bị bỏ', () => {
  const { r } = makeRoom();
  r.handle('a', 'create', { name: 'An', avatar: 'panda' });
  r.handle('b', 'join', { name: 'Bình', avatar: 'assassin' });
  assert.deepEqual(r.members.map((m) => m.avatar), ['panda', '']);
  r.handle('b', 'setAvatar', { avatar: 'owl' });
  r.handle('a', 'setAvatar', { avatar: '<b>x' });
  assert.deepEqual(r.members.map((m) => m.avatar), ['', 'owl']);
});

test('thời gian lượt (turnTime) & độ khó bot (botDifficulty): chủ phòng đổi được, 0 = tắt đồng hồ', () => {
  const { r, last } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('b', 'setOption', { turnTime: 45000, botDifficulty: 'hard' }); // không phải chủ phòng → bỏ qua
  assert.equal(r.options.turnTime, 90000);
  assert.equal(r.options.botDifficulty, 'normal');

  r.handle('a', 'setOption', { turnTime: 12345, botDifficulty: 'god' }); // giá trị lạ → bỏ qua
  assert.equal(r.options.turnTime, 90000);
  assert.equal(r.options.botDifficulty, 'normal');

  r.handle('a', 'setOption', { turnTime: 45000, botDifficulty: 'hard' });
  assert.equal(r.options.turnTime, 45000);
  assert.equal(r.options.botDifficulty, 'hard');
  r.handle('a', 'start');
  assert.ok(r.deadlineAt && r.deadlineAt <= Date.now() + 45500);
  assert.equal(last('a', 'state').data.room.turnTime, 45000);

  // Tắt đồng hồ giữa ván → xóa deadlineAt; bot khó chơi hết ván không lỗi
  r.handle('a', 'setOption', { turnTime: 0 });
  assert.equal(r.deadlineAt, null);
  assert.equal(last('a', 'state').data.room.options.turnTime, 0);
  r.handle('a', 'addBot'); // bỏ qua khi đang chơi
  playOut(r);
  assert.equal(r.game.phase, 'ended');
});

test('khán giả (spectate): xem được bàn đang chơi không lộ bài bí mật, chat được, không hành động được, về phòng chờ tự vào ghế nếu còn chỗ', () => {
  const { r, last } = makeRoom();
  r.handle('a', 'create', { name: 'An' });
  r.handle('a', 'addBot');
  r.handle('a', 'start');

  // Vào thường vẫn bị từ chối như cũ
  r.handle('s', 'join', { name: 'Khách' });
  assert.match(last('s', 'errorMsg').data.en, /already started/);
  assert.equal(last('s', 'state').data.room, null);

  // Bật khoá bàn hoặc sai mật khẩu vẫn chặn khán giả
  r.handle('a', 'setOption', { locked: true });
  r.handle('s', 'join', { name: 'Khách', spectate: true });
  assert.equal(last('s', 'errorMsg').data.en, 'This table is locked');
  r.handle('a', 'setOption', { locked: false, password: '123' });
  r.handle('s', 'join', { name: 'Khách', spectate: true, password: '999' });
  assert.equal(last('s', 'errorMsg').data.en, 'Wrong password');

  // Vào xem hợp lệ: me = -1, không thấy bài trên tay người chơi, vẫn thấy viewFor(null) sạch
  r.handle('s', 'join', { name: 'Khách', spectate: true, password: '123' });
  const st = last('s', 'state').data;
  assert.equal(st.room.spectatorCount, 1);
  assert.equal(st.game.me, -1);
  assert.deepEqual(st.game.hand, []);
  assert.equal(st.game.players.some((p) => p.hand), false);

  // Khán giả không hành động được nhưng chat và F5 (hello) được
  const before = JSON.stringify(r.game.toJSON());
  r.handle('s', 'action', { type: 'pick', rank: 1 });
  assert.equal(JSON.stringify(r.game.toJSON()), before);
  r.handle('s', 'chat', 'Hay quá');
  assert.equal(r.chat.at(-1).text, 'Hay quá');
  r.disconnect('s');
  assert.equal(last('a', 'state').data.room.spectatorCount, 0);
  r.handle('s', 'hello');
  assert.equal(last('s', 'state').data.room.spectatorCount, 1);

  // Khôi phục từ JSON vẫn giữ khán giả
  const restored = Room.fromJSON(JSON.parse(JSON.stringify(r)), r.cfg);
  assert.equal(restored.spectators.length, 1);

  // Chơi xong về phòng chờ → khán giả đang kết nối được xếp vào ghế trống
  playOut(restored);
  restored.handle('a', 'backToLobby');
  assert.equal(restored.members.some((m) => m.id === 's'), true);
  assert.equal(restored.spectators.length, 0);
});
