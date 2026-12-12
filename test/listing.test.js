// Danh sách phòng công khai (/rooms.json): Room.listing() quyết định phòng nào hiện, cả 2 host dùng chung
const test = require('node:test');
const assert = require('node:assert/strict');
const { Room } = require('../server/room');

function lobby() {
  const r = new Room('K7QX');
  r.handle('a', 'create', { name: '<b>An</b>' });
  return r;
}

test('phòng chờ có người thật → hiện đủ trường, không có id', () => {
  const r = lobby();
  r.handle('a', 'addBot');
  const base = { code: 'K7QX', host: '<b>An</b>', players: 2, max: 8, status: 'waiting', locked: false, hasPassword: false };
  assert.deepEqual(r.listing(), { ...base, target: 7, castMode: 'random', botSpeed: 'normal' });
  r.handle('a', 'setOption', { target: 8, botSpeed: 'fast', castMode: 'jungle' });
  assert.deepEqual(r.listing(), { ...base, target: 8, castMode: 'jungle', botSpeed: 'fast' });
  assert.ok(!JSON.stringify(r.listing()).includes('"a"'));
  r.handle('a', 'setOption', { locked: true, password: ' bí mật ' });
  assert.deepEqual(r.listing(), { ...base, target: 8, castMode: 'jungle', botSpeed: 'fast', locked: true, hasPassword: true });
  assert.ok(!JSON.stringify(r.listing()).includes('bí mật'));
});

test('bàn đang chơi → status playing (đủ người vẫn hiện); ván kết thúc → ẩn; về phòng chờ → waiting', () => {
  const r = lobby();
  for (let i = 0; i < 7; i++) r.handle('a', 'addBot');
  r.handle('a', 'start');
  assert.deepEqual(r.listing(), { code: 'K7QX', host: '<b>An</b>', players: 8, max: 8, target: 7, castMode: 'random', botSpeed: 'normal', status: 'playing', locked: false, hasPassword: false });
  r.disconnect('a');
  assert.equal(r.listing(), null);
  r.handle('a', 'hello');
  r.game.phase = 'ended';
  assert.equal(r.listing(), null);
  r.handle('a', 'backToLobby');
  assert.equal(r.listing(), null); // về phòng chờ nhưng đủ 8 người
  r.handle('a', 'kick', { id: r.members[1].id });
  assert.equal(r.listing().status, 'waiting');
});

test('riêng tư: chỉ chủ phòng bật / tắt được, bật thì ẩn', () => {
  const r = lobby();
  r.handle('b', 'join', { name: 'Bình' });
  r.handle('b', 'setOption', { private: true });
  assert.ok(r.listing());
  r.handle('a', 'setOption', { private: 'yes' }); // không phải boolean → bỏ qua
  assert.ok(r.listing());
  r.handle('a', 'setOption', { private: true });
  assert.equal(r.listing(), null);
  r.handle('a', 'setOption', { private: false });
  assert.ok(r.listing());
});

test('đủ người / không ai kết nối / hết người → ẩn', () => {
  const full = lobby();
  for (let i = 0; i < 7; i++) full.handle('a', 'addBot');
  assert.equal(full.members.length, full.maxPlayers());
  assert.equal(full.listing(), null);

  const custom = lobby(); // bộ tự chọn không có số 9 → tối đa 7
  custom.handle('a', 'setOption', { castMode: 'custom' });
  for (let i = 0; i < 6; i++) custom.handle('a', 'addBot');
  assert.equal(custom.maxPlayers(), 7);
  assert.equal(custom.listing(), null);

  const off = lobby();
  off.handle('a', 'addBot');
  off.disconnect('a'); // chỉ còn bot
  assert.equal(off.listing(), null);
  off.handle('a', 'hello');
  assert.equal(off.listing().players, 2);
  off.handle('a', 'leave');
  assert.equal(off.listing(), null);
});

test('phòng lưu từ bản cũ (không có tuỳ chọn private / locked / password) vẫn hiện', () => {
  const o = JSON.parse(JSON.stringify(lobby()));
  for (const k of ['private', 'locked', 'password']) delete o.options[k];
  const r = Room.fromJSON(o);
  assert.equal(r.listing().locked, false);
  assert.equal(r.listing().hasPassword, false);
  r.handle('b', 'join', { name: 'Bình' });
  assert.equal(r.members.length, 2);
});
