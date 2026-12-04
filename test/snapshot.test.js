// Lưu / khôi phục ván giữa chừng (server Cloudflare lưu ván sau mỗi bước): node --test test/
const test = require('node:test');
const assert = require('node:assert/strict');
const { Game } = require('../server/game');
const { botAction } = require('../server/bot');
const { randomCast } = require('../server/cards');

// Math.random có hạt cố định → 2 lần chạy cùng hạt phải ra cùng ván
function seeded(seed, fn) {
  const orig = Math.random;
  let s = seed >>> 0;
  Math.random = () => { s = (s + 0x6d2b79f5) >>> 0; let t = s; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  try { return fn(); } finally { Math.random = orig; }
}

function play(n, opts, roundtrip) {
  let g = new Game(Array.from({ length: n }, (_, i) => ({ id: `b${i}`, name: `Bot ${i}`, isBot: true })), opts);
  for (let steps = 0; g.phase !== 'ended'; steps++) {
    assert.ok(steps < 20000, 'game không kết thúc');
    const pi = g.currentActor();
    if (Math.random() < 0.04) g.timeout(pi); else g.act(pi, botAction(g, pi));
    if (roundtrip) g = Game.fromJSON(JSON.parse(JSON.stringify(g)));
  }
  return JSON.stringify({ results: g.results, log: g.log, players: g.players });
}

test('khôi phục ván sau mỗi bước cho kết quả giống hệt chơi liền mạch', () => {
  for (let k = 0; k < 120; k++) {
    const n = 2 + (k % 7);
    const opts = { chars: k % 3 || n === 8 ? seeded(k, () => randomCast(n)) : undefined, secretCast: k % 2 === 1, reshuffle: k % 4 === 3 };
    const a = seeded(1000 + k, () => play(n, opts, false));
    const b = seeded(1000 + k, () => play(n, opts, true));
    assert.equal(b, a, `ván ${k} (${n} người) khác nhau sau khi khôi phục`);
  }
});
