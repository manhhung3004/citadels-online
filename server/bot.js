// Bot đơn giản: trả về 1 hành động hợp lệ cho người chơi pi, hoặc null.
const { CHARACTERS } = require('./cards');

const rand = (arr) => arr[Math.floor(Math.random() * arr.length)];
const shuffled = (arr) => arr.slice().sort(() => Math.random() - 0.5);
const COLORS = ['yellow', 'blue', 'green', 'red', 'purple'];

const colorCount = (g, p) => COLORS.filter((c) => p.city.some((d) => d.color === c)).length;
const leaderOrder = (g, pi) => g.players
  .map((o, i) => ({ i, o, s: g.citySize(o) * 5 + o.gold + o.hand.length * 0.5 + (g.citySize(o) >= g.target - 1 ? 15 : 0) }))
  .filter((x) => x.i !== pi)
  .sort((a, b) => b.s - a.s);

function pickCharacter(g, p, options, hard = false) {
  const count = (color) => p.city.filter((c) => c.color === color).length;
  const maxEnemyCity = Math.max(0, ...g.players.filter((o) => o !== p).map((o) => g.citySize(o)));
  const maxEnemyGold = Math.max(0, ...g.players.filter((o) => o !== p).map((o) => o.gold));
  const myCity = g.citySize(p);
  const score = (r) => {
    const key = g.cast[r];
    const info = CHARACTERS[key];
    let s = Math.random() * (hard ? 1.2 : 3);
    if (info.color) s += count(info.color) * (hard ? 2 : 1.5) + (r === 4 || r === 6 || r === 8 ? 1 : 0);
    if (r === 7) s += p.gold >= 4 && p.hand.length >= 2 ? (hard ? 4 : 3) : 0;
    if (key === 'navigator') s -= hard && p.gold >= 4 && p.hand.length > 0 ? 4 : 2;
    if (r === 3) s += p.hand.length === 0 ? 4.5 : 0;
    if (r === 1 || r === 2) s += 1.5;
    if (key === 'alchemist') s += p.gold >= 3 ? 2.5 : 0;
    if (hard) {
      if (maxEnemyCity >= g.target - 2 && ['assassin', 'witch', 'warlord', 'marshal', 'diplomat'].includes(key)) s += 3.5;
      if (maxEnemyGold >= 5 && (key === 'thief' || key === 'abbot')) s += 3;
      if (myCity >= g.target - 2 && (key === 'bishop' || r === 4)) s += 4;
      if (p.hand.length <= 1 && (key === 'architect' || key === 'scholar' || key === 'seer')) s += 2.5;
    }
    return s;
  };
  return options.slice().sort((a, b) => score(b) - score(a))[0];
}

// Kỹ năng chủ động cho nhân vật đang chơi (hoặc null)
function abilityAction(g, pi, t, hard = false) {
  const p = g.players[pi];
  const mine = new Set(p.chars);
  const faceUp = g.draft ? g.draft.faceUp : [];
  const others = g.players.map((_, i) => i).filter((i) => i !== pi);
  const enemyRanks = (key) => g.rankTargets(key).filter((r) => !mine.has(r) && !faceUp.includes(r));
  const leaders = leaderOrder(g, pi);
  const top = leaders[0];
  // Ưu tiên nhắm nhân vật hợp với tình trạng người dẫn đầu (Sát thủ / Phù thủy / Kẻ trộm)
  const smartRank = (opts, forThief = false) => {
    if (!hard || !opts.length || !top) return rand(opts);
    const ranked = opts.slice().sort((a, b) => {
      const scoreRank = (r) => {
        const k = g.cast[r];
        let v = Math.random() * 0.5;
        if (forThief) {
          if (k === 'merchant' || k === 'trader' || k === 'architect') v += 3;
          if (r === 4 || r === 8) v += 1.5;
        } else {
          if (g.citySize(top.o) >= g.target - 2 && (r === 4 || r === 5 || r === 7 || r === 8)) v += 3;
          if (top.o.hand.length >= 4 && r === 7) v += 2.5;
          if (top.o.gold >= 5 && (r === 6 || r === 7)) v += 2;
        }
        return v;
      };
      return scoreRank(b) - scoreRank(a);
    });
    return ranked[0];
  };
  switch (t.key) {
    case 'assassin': {
      const opts = enemyRanks('assassin');
      return opts.length ? { type: 'ability', target: smartRank(opts) } : null;
    }
    case 'witch': {
      if (!t.actionTaken) return null;
      const opts = enemyRanks('witch');
      return opts.length ? { type: 'ability', target: smartRank(opts) } : null;
    }
    case 'thief': {
      const opts = enemyRanks('thief');
      return opts.length ? { type: 'ability', target: smartRank(opts, true) } : null;
    }
    case 'magistrate': {
      let opts = enemyRanks('magistrate');
      if (opts.length < 3) opts = g.rankTargets('magistrate');
      const ranks = shuffled(opts).slice(0, 3);
      return ranks.length === 3 ? { type: 'ability', targets: ranks, signed: rand(ranks) } : null;
    }
    case 'blackmailer': {
      let opts = enemyRanks('blackmailer');
      if (opts.length < 2) opts = g.rankTargets('blackmailer');
      const ranks = shuffled(opts).slice(0, 2);
      return ranks.length === 2 ? { type: 'ability', targets: ranks, flower: rand(ranks) } : null;
    }
    case 'spy': {
      const ti = others.sort((a, b) => g.players[b].hand.length - g.players[a].hand.length)[0];
      return { type: 'ability', target: ti, color: rand(COLORS) };
    }
    case 'magician': {
      const richest = others.map((i) => ({ i, n: g.players[i].hand.length })).sort((a, b) => b.n - a.n)[0];
      if (richest && richest.n > p.hand.length + 1) return { type: 'ability', mode: 'swap', target: richest.i };
      const dup = p.hand.filter((c) => g.has(p, c.key));
      if (dup.length) return { type: 'ability', mode: 'redraw', cardIds: dup.map((c) => c.id) };
      return null;
    }
    case 'wizard': {
      const ti = others.filter((i) => g.players[i].hand.length).sort((a, b) => g.players[b].hand.length - g.players[a].hand.length)[0];
      return ti === undefined ? null : { type: 'ability', target: ti };
    }
    case 'seer':
      return others.some((i) => g.players[i].hand.length) ? { type: 'ability' } : null;
    case 'emperor': {
      const opts = g.emperorTargets(pi);
      return opts.length ? { type: 'ability', target: rand(opts) } : null;
    }
    case 'abbot':
      return g.abbotTargets(pi).length ? { type: 'ability' } : null;
    case 'navigator':
      return t.actionTaken ? { type: 'ability', mode: p.hand.length < 2 ? 'cards' : 'gold' } : null;
    case 'scholar':
      return g.deck.length ? { type: 'ability' } : null;
    case 'warlord': {
      if (!t.actionTaken) return null;
      let best = null;
      g.players.forEach((o, ti) => {
        if (ti === pi) return;
        const threat = hard && g.citySize(o) >= g.target - 1 ? 8 : 0;
        for (const c of o.city) {
          const cost = g.destroyCost(pi, ti, c);
          if (cost === null || cost > p.gold - (hard ? 1 : 2)) continue;
          const val = o.city.length * 2 + c.cost - cost * 2 + threat;
          if (!best || val > best.val) best = { val, target: ti, cardId: c.id };
        }
      });
      return best && (hard || Math.random() < 0.7) ? { type: 'ability', target: best.target, cardId: best.cardId } : null;
    }
    case 'marshal': {
      if (!t.actionTaken) return null;
      let best = null;
      g.players.forEach((o, ti) => o.city.forEach((c) => {
        const cost = g.seizeCost(pi, ti, c);
        const val = c.cost + (hard && g.citySize(o) >= g.target - 1 ? 3 : 0);
        if (cost !== null && cost <= p.gold - 1 && (!best || val > best.v)) best = { v: val, target: ti, cardId: c.id };
      }));
      return best && (hard || Math.random() < 0.8) ? { type: 'ability', target: best.target, cardId: best.cardId } : null;
    }
    case 'diplomat': {
      if (!t.actionTaken) return null;
      let best = null;
      g.players.forEach((o, ti) => o.city.forEach((c) => p.city.forEach((m) => {
        const cost = g.swapCost(pi, ti, c, m);
        if (cost === null || cost > p.gold) return;
        const gain = g.value(c) - g.value(m) + (hard && g.citySize(o) >= g.target - 1 ? 1.5 : 0);
        if (gain >= (hard ? 1 : 2) && (!best || gain > best.gain)) best = { gain, target: ti, cardId: c.id, myCardId: m.id };
      })));
      return best && (hard || Math.random() < 0.7) ? { type: 'ability', target: best.target, cardId: best.cardId, myCardId: best.myCardId } : null;
    }
    case 'artist': {
      if (!t.actionTaken || p.gold < 3) return null;
      const c = p.city.filter((x) => !x.beauty).sort((a, b) => b.cost - a.cost)[0];
      return c ? { type: 'ability', cardId: c.id } : null;
    }
    default:
      return null;
  }
}

function botAction(g, pi, level = 'normal') {
  const hard = level === 'hard';
  const p = g.players[pi];
  if (g.phase === 'draft') {
    if (g.draft.steps[g.draft.idx].p !== pi) return null;
    const opts = g.draftOptions();
    if (g.draft.awaitingDiscard) return { type: 'pick', rank: rand(opts) };
    return { type: 'pick', rank: pickCharacter(g, p, opts, hard) };
  }
  // Nhà hát: thỉnh thoảng đổi 1 nhân vật với người ngẫu nhiên
  if (g.phase === 'turns' && g.theater) {
    if (g.theater.pi !== pi) return null;
    const to = g.theaterTargets(pi);
    return to.length && Math.random() < 0.4 ? { type: 'theater', target: rand(to), rank: rand(p.chars) } : { type: 'theater' };
  }
  if (g.phase !== 'turns' || !g.turn || g.turn.pi !== pi) return null;
  const t = g.turn;

  if (t.drawn) {
    const scoreKeep = (c) => (!g.has(p, c.key) ? 20 : 0) + (hard && !p.city.some((d) => d.color === c.color) ? 3 : 0) + (c.cost <= p.gold + 2 ? 2 : 0) + c.cost;
    const best = hard ? t.drawn.slice().sort((a, b) => scoreKeep(b) - scoreKeep(a))[0] : (t.drawn.filter((c) => !g.has(p, c.key)).sort((a, b) => b.cost - a.cost)[0] || t.drawn[0]);
    return { type: 'keepCard', cardId: best.id };
  }
  // Thầy phép: lấy lá đắt nhất; xây ngay nếu được
  if (t.peek) {
    const hand = g.players[t.peek.target].hand;
    const best = hand.slice().sort((a, b) => b.cost - a.cost)[0];
    return { type: 'wizardTake', cardId: best.id, build: !g.buildBlock(p, best) };
  }
  // Nhà tiên tri: trả lá rẻ nhất
  if (t.seerGive && t.seerGive.length) {
    const c = p.hand.slice().sort((a, b) => a.cost - b.cost)[0];
    return { type: 'give', cardId: c.id };
  }

  if (!t.actionTaken) {
    // Kỹ năng nên dùng trước khi nhận tài nguyên (không áp dụng khi bị yểm bùa / đe dọa)
    if (!t.bewitched && !t.threat && !t.abilityUsed && ['assassin', 'thief', 'magistrate', 'blackmailer', 'magician', 'spy'].includes(t.key)) {
      const a = abilityAction(g, pi, t, hard);
      if (a) return a;
    }
    const affordableSoon = p.hand.filter((c) => !c.noBuild && (!g.has(p, c.key) || g.has(p, 'quarry')) && (!hard || g.buildCost(p, c) <= p.gold + 2));
    return affordableSoon.length === 0 ? { type: 'drawCards' } : { type: 'takeGold' };
  }
  // Thư đe dọa: trả nếu số vàng mất ít, ngược lại đánh cược
  if (t.threat) return { type: 'threat', pay: Math.floor(p.gold / 2) <= 2 || Math.random() < 0.5 };

  if (!t.abilityUsed) {
    const a = abilityAction(g, pi, t, hard);
    if (a) return a;
  }
  if (!t.incomeTaken) return { type: 'income' };

  if (g.has(p, 'smithy') && !t.smithyUsed && p.gold >= 6 && p.hand.length < 2) return { type: 'smithy' };
  if (g.has(p, 'laboratory') && !t.labUsed) {
    const dup = p.hand.find((c) => g.has(p, c.key) && c.key !== 'secretvault');
    if (dup) return { type: 'laboratory', cardId: dup.id };
  }

  // Dùng đúng quy tắc xây của engine (giới hạn lượt, Hồng y, Lái buôn, Mỏ đá...)
  const buildScore = (x) => x.cost + (hard && colorCount(g, p) < 5 && !p.city.some((d) => d.color === x.color) ? 2 : 0) + (hard && g.citySize(p) >= g.target - 1 ? 10 : 0);
  const c = p.hand.filter((x) => !g.buildInfo(pi, x).why).sort((a, b) => (hard ? buildScore(b) - buildScore(a) : b.cost - a.cost))[0];
  if (c) return { type: 'build', cardId: c.id };
  const alt = altBuild(g, pi, p);
  if (alt) return alt;

  // Bảo tàng: úp lá trùng tên / lá rẻ nhất khi tay còn nhiều bài
  if (g.has(p, 'museum') && !t.museumUsed && p.hand.length) {
    const m = p.hand.find((x) => g.has(p, x.key) && x.key !== 'secretvault') || (p.hand.length >= 3 && p.hand.slice().sort((a, b) => a.cost - b.cost)[0]);
    if (m) return { type: 'museum', cardId: m.id };
  }
  // Kho vũ khí: phá công trình đắt nhất (≥ 4) của người khác
  if (g.has(p, 'armory')) {
    let best = null;
    g.players.forEach((o, ti) => {
      if (ti !== pi) for (const x of o.city) {
        const sc = g.value(x) + (hard && g.citySize(o) >= g.target - 1 ? 5 : 0);
        if (g.armoryOk(ti, x) && g.value(x) >= (hard ? 3 : 4) && (!best || sc > best.v)) best = { v: sc, target: ti, cardId: x.id };
      }
    });
    if (best && (hard || Math.random() < 0.5)) return { type: 'armory', target: best.target, cardId: best.cardId };
  }
  return { type: 'endTurn' };
}

// Không đủ vàng xây theo cách thường: phá Giàn giáo để xây lá ≥ 4, xây Nghĩa trang bằng công trình rẻ nhất (≤ 2),
// hoặc trả Hang trộm bằng các lá rẻ nhất (đúng số vàng còn thiếu)
function altBuild(g, pi, p) {
  for (const c of p.hand) {
    if (c.key === 'thievesden') {
      const need = g.buildCost(p, c) - p.gold;
      const cards = p.hand.filter((x) => x !== c).sort((a, b) => a.cost - b.cost).slice(0, need);
      if (need > 0 && cards.length === need && !g.buildInfo(pi, c, { discards: cards }).why) return { type: 'build', cardId: c.id, cardIds: cards.map((x) => x.id) };
      continue;
    }
    const d = c.key === 'necropolis' ? p.city.filter((x) => x.cost <= 2).sort((a, b) => a.cost - b.cost)[0]
      : c.cost >= 4 && p.city.find((x) => x.key === 'framework');
    if (d && !g.buildInfo(pi, c, { destroy: d }).why) return { type: 'build', cardId: c.id, destroyId: d.id };
  }
  return null;
}

module.exports = { botAction };
