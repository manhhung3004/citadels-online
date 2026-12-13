// Một phòng chơi — dùng chung cho server Node (server/index.js) và Cloudflare Durable Object (cf/worker.js).
// Không tự gửi tin hay hẹn giờ: host đưa vào cfg.send(playerId, ev, data); hẹn giờ chỉ là mốc thời gian (botAt, deadlineAt),
// host gọi wake() khi tới nextWake(). Nhờ vậy lưu / khôi phục cả phòng chỉ là JSON.
const { Game, GameError } = require('./game');
const { botAction } = require('./bot');
const { CHARACTERS, BASE_CAST, castProblem, randomCast } = require('./cards');

// Thời gian bot "suy nghĩ" (ms) theo tốc độ phòng; cfg.botDelay ghi đè (dùng khi test)
const BOT_SPEEDS = { slow: 2600, normal: 1700, fast: 900 };
const BOT_DIFFS = new Set(['normal', 'hard']);
const TURN_TIMES = new Set([45000, 90000, 180000, 0]);
const WAKE_SLACK = 50; // ms: wake() coi như tới giờ khi chỉ còn ≤ 50ms (xem wake())
const BOT_NAMES = ['Bot Arthur', 'Bot Merlin', 'Bot Elena', 'Bot Robin', 'Bot Isabel', 'Bot Edmund', 'Bot Grace', 'Bot Percival'];
// Không còn người thật nào kết nối trong 10 phút → bỏ phòng
const IDLE_ROOM_MS = 10 * 60 * 1000;
// Mã phòng 4 ký tự, bỏ I O 0 1 dễ nhầm — client tự sinh khi tạo phòng, server chỉ kiểm tra
const CODE_RE = /^[A-HJ-NP-Z2-9]{4}$/;
const NO_ROOM = (pid) => ({ you: pid, room: null, game: null });

const cleanId = (s) => String(s || '').slice(0, 64);
const cleanName = (s) => String(s || '').trim().slice(0, 20) || 'Người chơi';
// Avatar: 1 trong các icon nhân vật (client vẽ từ icons.js); '' = chữ cái đầu tên
// Hình đại diện: đầu thú (unity/Assets/Resources/Avatars, Client.AVATARS) — không dùng icon nhân vật để khỏi nhìn nhầm
const AVATARS = new Set(['bear', 'chick', 'chicken', 'cow', 'crocodile', 'dog', 'duck', 'frog', 'giraffe', 'gorilla', 'hippo', 'horse',
  'monkey', 'narwhal', 'owl', 'panda', 'parrot', 'penguin', 'pig', 'rabbit', 'rhino', 'sloth', 'walrus', 'zebra']);
const cleanAvatar = (a) => (AVATARS.has(a) ? a : '');
// Dữ liệu client gửi lên: chỉ nhận object / chuỗi / boolean
const cleanArg = (arg) => (arg && typeof arg === 'object' ? arg : typeof arg === 'string' || typeof arg === 'boolean' ? arg : {});

// Biểu cảm nhanh: client hiện chữ theo key (unity/Assets/Scripts/Emotes.cs) — server chỉ nhận key trong danh sách này
const EMOTES = new Set(['nice', 'gg', 'oops', 'hurry', 'thanks', 'haha', 'hmm', 'wow']);

// Giới hạn tần suất mỗi kết nối: tối đa max sự kiện loại ev trong ms
// join: chậm dò mật khẩu
const LIMITS = { chat: [5, 5000], emote: [3, 4000], action: [20, 2000], join: [5, 10000], 'voice:signal': [200, 5000] };
function limiter() {
  const hits = {};
  return (ev) => {
    const [max, ms] = LIMITS[ev] || [30, 5000];
    const now = Date.now();
    const h = (hits[ev] = (hits[ev] || []).filter((t) => now - t < ms));
    if (h.length >= max) return true;
    h.push(now);
    return false;
  };
}

// Máy chủ ICE cho thoại (WebRTC): STUN công khai; TURN tùy chọn qua biến môi trường (không ghi khóa vào code)
function iceServers(env) {
  const ice = [{ urls: ['stun:stun.l.google.com:19302', 'stun:stun1.l.google.com:19302'] }];
  if (env.TURN_URLS) {
    ice.push({ urls: env.TURN_URLS.split(',').map((u) => u.trim()).filter(Boolean),
      username: env.TURN_USERNAME || '', credential: env.TURN_CREDENTIAL || '' });
  }
  return ice;
}

// Mỗi lượt / mỗi lần chọn nhân vật của người thật có turnTime; đồng hồ chỉ đặt lại khi người phải hành động / bước thay đổi
function stepKey(g) {
  if (g.phase === 'draft') return `d${g.round}-${g.draft.idx}-${g.draft.awaitingDiscard}`;
  return `t${g.round}-${g.currentRank}-${g.turn ? g.turn.pi : ''}`;
}

// Các trường được lưu (phần còn lại là cấu hình của host)
const SAVED = ['code', 'hostId', 'options', 'chat', 'members', 'spectators', 'game', 'botAt', 'deadlineAt', 'timerKey', 'idleSince'];

class Room {
  // cfg: { send(playerId, ev, data), turnTime (ms), botDelay (ms) }
  constructor(code, cfg = {}) {
    this.cfg = { turnTime: 90000, botDelay: 0, send: () => {}, ...cfg };
    this.code = code;
    this.hostId = null;
    // password: chỉ server giữ, không bao giờ gửi cho client (client nhận hasPassword)
    this.options = { target: 7, botSpeed: 'normal', botDifficulty: 'normal', turnTime: 90000, castMode: 'random', chars: BASE_CAST.slice(), private: false, locked: false, password: '' };
    this.chat = [];
    this.members = []; // { id, name, isBot, online, voice, avatar }
    this.spectators = []; // { id, name, online, avatar }
    this.game = null;
    this.botAt = null; // lúc bot đang tới lượt sẽ hành động
    this.deadlineAt = null; // hết giờ bước hiện tại của người thật
    this.timerKey = null;
    this.idleSince = null;
    this.dirty = false; // có thay đổi cần lưu
  }

  toJSON() { return Object.fromEntries(SAVED.map((k) => [k, this[k]])); }
  static fromJSON(o, cfg) {
    const r = Object.assign(new Room(o.code, cfg), o);
    if (!Array.isArray(r.spectators)) r.spectators = [];
    if (o.game) r.game = Game.fromJSON(o.game);
    return r;
  }

  alive() { return this.members.some((m) => !m.isBot); }
  me(pid) { return this.members.find((m) => m.id === pid); }
  spectator(pid) { return this.spectators.find((s) => s.id === pid); }
  viewer(pid) { const m = this.me(pid); return m && !m.isBot ? m : this.spectator(pid); }
  turnLimit() { return this.cfg.turnTime !== 90000 ? this.cfg.turnTime : (this.options.turnTime ?? 90000); }
  send(pid, ev, data) { this.cfg.send(pid, ev, data); }
  // Thông báo lỗi song ngữ: client chọn theo ngôn ngữ đang dùng
  err(pid, vi, en) { this.send(pid, 'errorMsg', { vi, en: en || vi }); }
  maxPlayers() {
    // 8 khi có nhân vật số 9 (chế độ ngẫu nhiên: 8 — bộ rút ra sẽ có số 9 khi đủ 8 người), ngược lại 7
    return this.options.castMode !== 'custom' || this.options.chars.some((k) => CHARACTERS[k].rank === 9) ? 8 : 7;
  }
  // Mục trong danh sách phòng công khai (/rooms.json, cả 2 host): phòng chờ còn chỗ hoặc ván đang chơi (chưa kết thúc),
  // có người thật đang kết nối, không để riêng tư; ngược lại null. Không có id người chơi, không có mật khẩu.
  // players = mọi người ở bàn (kể cả bot) → người rời giữa ván (bot thay) không đổi mục, không tốn thêm lần ghi LobbyDO
  listing() {
    const o = this.options;
    const g = this.game;
    if (o.private || (g ? g.phase === 'ended' : this.members.length >= this.maxPlayers()) || !this.members.some((m) => !m.isBot && m.online)) return null;
    const host = this.me(this.hostId);
    return { code: this.code, host: host ? host.name : '', players: this.members.length, max: this.maxPlayers(), target: o.target, castMode: o.castMode, botSpeed: o.botSpeed,
      status: g ? 'playing' : 'waiting', locked: !!o.locked, hasPassword: !!o.password };
  }

  // Xử lý 1 sự kiện từ người chơi pid (lỗi bất ngờ chỉ ghi log, không làm hỏng phòng)
  handle(pid, ev, arg) {
    if (!Object.hasOwn(HANDLERS, ev)) return;
    try { HANDLERS[ev](this, pid, cleanArg(arg)); } catch (e) { console.error(`Lỗi xử lý "${ev}":`, e); }
  }

  // Người chơi mất kết nối (host gọi khi WebSocket cuối cùng của họ đóng)
  disconnect(pid) {
    const v = this.viewer(pid);
    if (!v || !v.online) return;
    v.online = false;
    v.voice = null;
    this.broadcast();
  }

  broadcast() {
    this.syncTimer();
    const anyOnline = this.members.some((m) => !m.isBot && m.online) || this.spectators.some((s) => s.online);
    this.idleSince = anyOnline ? null : this.idleSince || Date.now();
    this.dirty = true;
    const { password, ...opts } = this.options;
    const pub = {
      code: this.code,
      hostId: this.hostId,
      options: { ...opts, botDifficulty: opts.botDifficulty || 'normal', turnTime: opts.turnTime ?? 90000, locked: !!opts.locked, hasPassword: !!password },
      maxPlayers: this.maxPlayers(),
      spectatorCount: this.spectators.filter((s) => s.online).length,
      chat: this.chat.slice(-50),
      members: this.members.map((m) => ({ id: m.id, name: m.name, isBot: m.isBot, online: m.isBot || !!m.online, voice: m.voice || null, avatar: m.avatar || '' })),
      started: !!this.game,
      turnTime: this.turnLimit(),
      deadlineIn: this.deadlineAt ? Math.max(0, this.deadlineAt - Date.now()) : null,
    };
    for (const m of this.members) {
      if (m.isBot || !m.online) continue;
      this.send(m.id, 'state', { you: m.id, room: pub, game: this.game ? this.game.viewFor(m.id) : null });
    }
    for (const s of this.spectators) {
      if (!s.online) continue;
      this.send(s.id, 'state', { you: s.id, room: pub, game: this.game ? this.game.viewFor(s.id) : null });
    }
  }

  // ---- Hẹn giờ ----
  nextWake() {
    const t = [this.botAt, this.deadlineAt, this.idleSince && this.idleSince + IDLE_ROOM_MS].filter(Boolean);
    return t.length ? Math.min(...t) : null;
  }
  // Alarm của Cloudflare chạy theo ms nguyên, có thể đúng ms tròn / sớm vài ms so với mốc hẹn (Date.now() trong Worker đứng yên
  // trong 1 sự kiện) → nới 50ms. Không nới thì wake() bỏ qua, alarm đặt lại trùng giờ alarm đang chạy bị xóa → ván đứng im.
  wake(now = Date.now()) {
    if (this.botAt && now >= this.botAt - WAKE_SLACK) this.botStep();
    if (this.deadlineAt && now >= this.deadlineAt - WAKE_SLACK) this.expire();
    if (this.idleSince && now - this.idleSince >= IDLE_ROOM_MS) this.members = []; // bỏ phòng
  }

  botDelay(g) {
    if (this.cfg.botDelay) return this.cfg.botDelay;
    const base = BOT_SPEEDS[this.options.botSpeed] || BOT_SPEEDS.normal;
    const t = g.turn;
    // Nhân vật vừa lộ diện: chờ lâu hơn để mọi người kịp xem thông báo
    if (g.phase === 'turns' && t && !t.actionTaken && !t.abilityUsed) return base * 1.6;
    return base * (0.8 + Math.random() * 0.4);
  }
  scheduleBots() {
    const g = this.game;
    const pi = g && g.phase !== 'ended' ? g.currentActor() : null;
    this.botAt = pi !== null && g.players[pi].isBot ? Date.now() + Math.round(this.botDelay(g)) : null; // ms nguyên như alarm
  }
  botStep() {
    this.botAt = null;
    const g = this.game;
    const pi = g && g.phase !== 'ended' ? g.currentActor() : null;
    if (pi === null || !g.players[pi].isBot) return;
    try {
      const a = botAction(g, pi, this.options.botDifficulty || 'normal');
      if (a) g.act(pi, a);
    } catch (e) {
      console.error('Bot lỗi:', e);
      try { g.act(pi, { type: 'endTurn' }); } catch (_) { /* bỏ qua */ }
    }
    try { this.broadcast(); } catch (e) { console.error('Gửi trạng thái lỗi:', e); }
    this.scheduleBots();
  }
  syncTimer() {
    const limit = this.turnLimit();
    const g = this.game;
    const pi = g && g.phase !== 'ended' ? g.currentActor() : null;
    if (!limit || pi === null || g.players[pi].isBot) { this.stopTimer(); return; }
    const key = stepKey(g);
    if (this.timerKey === key) return;
    this.timerKey = key;
    this.deadlineAt = Date.now() + limit;
  }
  stopTimer() { this.timerKey = null; this.deadlineAt = null; }
  // Hết giờ: chọn nhân vật ngẫu nhiên / mất lượt
  expire() {
    const g = this.game;
    const pi = g && g.phase !== 'ended' ? g.currentActor() : null;
    this.stopTimer();
    if (pi === null || g.players[pi].isBot) return;
    try { g.timeout(pi); this.broadcast(); } catch (e) { console.error('Hết giờ lỗi:', e); }
    this.scheduleBots();
  }

  removeMember(id) {
    this.members = this.members.filter((m) => m.id !== id);
    if (this.alive() && this.hostId === id) this.hostId = this.members.find((m) => !m.isBot).id;
  }
  // Người chơi rời giữa ván → bot điều khiển thay
  botify(id) {
    const gp = this.game.players.find((p) => p.id === id);
    if (gp) { gp.isBot = true; this.game.addLog(`${gp.name} rời phòng — **bot chơi thay**`, `${gp.name} left the room — **a bot plays for them**`, 'muted'); }
    const m = this.me(id);
    if (m) { m.isBot = true; m.online = false; m.voice = null; m.name = gp ? gp.name : m.name; }
    if (this.alive() && this.hostId === id) this.hostId = this.members.find((x) => !x.isBot).id;
    this.scheduleBots();
  }
}

// Sự kiện từ client: (room, playerId, dữ liệu đã lọc)
const HANDLERS = {
  hello(r, pid) {
    const v = r.viewer(pid);
    if (!v) return r.send(pid, 'state', NO_ROOM(pid));
    v.online = true;
    v.voice = null; // kết nối mới → client tự vào lại thoại nếu đang bật
    r.broadcast();
  },

  create(r, pid, { name, avatar }) {
    if (r.members.length) {
      r.err(pid, 'Mã phòng vừa có người dùng — bấm Tạo phòng lần nữa', 'That room code was just taken — press Create room again');
      return r.send(pid, 'state', NO_ROOM(pid));
    }
    r.hostId = pid;
    r.members.push({ id: pid, name: cleanName(name), isBot: false, online: true, avatar: cleanAvatar(avatar) });
    r.broadcast();
  },

  join(r, pid, { name, avatar, password, spectate }) {
    const fail = (vi, en) => { r.err(pid, vi, en); r.send(pid, 'state', NO_ROOM(pid)); };
    if (!r.alive()) return fail('Không tìm thấy phòng', 'Room not found');
    const m = r.me(pid);
    const sp = r.spectator(pid);
    if (m && !m.isBot) m.online = true; // người đang trong phòng: luôn vào lại được, bỏ qua khoá / mật khẩu
    else if (sp) sp.online = true;
    else {
      if (r.options.locked) return fail('Bàn đã khoá', 'This table is locked');
      if (r.options.password && password !== r.options.password) return fail('Sai mật khẩu', 'Wrong password');
      if (r.game) {
        if (spectate === true) {
          r.spectators.push({ id: pid, name: cleanName(name), online: true, avatar: cleanAvatar(avatar) });
          r.broadcast();
          return;
        }
        return fail('Phòng đã bắt đầu chơi', 'This room has already started');
      }
      if (m) r.removeMember(pid); // đã rời ván trước (bot chơi thay) → vào lại như người mới
      if (r.members.length >= r.maxPlayers()) return fail(`Phòng đã đủ ${r.maxPlayers()} người`, `The room is full (${r.maxPlayers()} players)`);
      r.members.push({ id: pid, name: cleanName(name), isBot: false, online: true, avatar: cleanAvatar(avatar) });
    }
    r.broadcast();
  },

  addBot(r, pid) {
    if (r.hostId !== pid || r.game) return;
    if (r.members.length >= r.maxPlayers()) return r.err(pid, `Phòng đã đủ ${r.maxPlayers()} người`, `The room is full (${r.maxPlayers()} players)`);
    const used = new Set(r.members.map((m) => m.name));
    const name = BOT_NAMES.find((n) => !used.has(n)) || `Bot ${r.members.length}`;
    r.members.push({ id: `bot-${Math.random().toString(36).slice(2, 9)}`, name, isBot: true });
    r.broadcast();
  },

  kick(r, pid, { id }) {
    if (r.hostId !== pid || id === pid) return;
    const target = r.me(id);
    if (!target) return;
    if (r.game) {
      if (target.isBot) return;
      if (target.online) r.send(id, 'state', NO_ROOM(id));
      r.botify(id);
    } else {
      if (target.online) r.send(id, 'state', NO_ROOM(id));
      r.removeMember(id);
    }
    r.broadcast();
  },

  setOption(r, pid, { target, botSpeed, botDifficulty, turnTime, chars, castMode, private: priv, locked, password }) {
    if (r.hostId !== pid) return;
    const o = r.options;
    // Mục tiêu & bộ nhân vật chỉ đổi được ở phòng chờ; tốc độ bot / độ khó / thời gian lượt đổi được cả khi đang chơi
    if (!r.game && [7, 8].includes(Number(target))) o.target = Number(target);
    if (!r.game && ['random', 'custom', 'jungle'].includes(castMode)) {
      if (castMode === 'custom' && r.members.length > 7 && !o.chars.some((k) => CHARACTERS[k].rank === 9)) {
        o.chars = randomCast(r.members.length); // 8 người: bộ tự chọn phải có số 9
      }
      o.castMode = castMode;
    }
    if (!r.game && Array.isArray(chars)) {
      o.castMode = 'custom';
      const keys = chars.map(String).filter((k) => Object.hasOwn(CHARACTERS, k));
      const ranks = keys.map((k) => CHARACTERS[k].rank);
      const valid = keys.length === new Set(ranks).size && [1, 2, 3, 4, 5, 6, 7, 8].every((x) => ranks.includes(x));
      if (!valid) return r.err(pid, 'Bộ nhân vật không hợp lệ', 'Invalid character set');
      if (!keys.some((k) => CHARACTERS[k].rank === 9) && r.members.length > 7) return r.err(pid, 'Phòng đang có 8 người — cần giữ nhân vật số 9', 'The room has 8 players — a rank 9 character is required');
      o.chars = keys.sort((a, b) => CHARACTERS[a].rank - CHARACTERS[b].rank);
    }
    if (Object.hasOwn(BOT_SPEEDS, botSpeed)) o.botSpeed = botSpeed;
    if (BOT_DIFFS.has(botDifficulty)) o.botDifficulty = botDifficulty;
    if (typeof turnTime === 'number' && TURN_TIMES.has(turnTime)) { o.turnTime = turnTime; r.timerKey = null; }
    if (typeof priv === 'boolean') o.private = priv; // riêng tư: không hiện trong danh sách phòng
    // Khoá bàn / mật khẩu ('' = không có): chỉ chặn người mới vào, đổi được cả khi đang chơi
    if (typeof locked === 'boolean') o.locked = locked;
    if (typeof password === 'string') o.password = password.trim().slice(0, 32);
    r.broadcast();
  },

  start(r, pid) {
    if (r.hostId !== pid || r.game) return;
    if (r.members.length < 2) return r.err(pid, 'Cần ít nhất 2 người chơi (có thể thêm bot)', 'At least 2 players are needed (you can add bots)');
    // Ngẫu nhiên mỗi ván: rút lại bộ nhân vật mỗi lần bắt đầu (kể cả "Chơi ván mới")
    const chars = r.options.castMode === 'custom' ? r.options.chars : randomCast(r.members.length);
    const bad = castProblem(chars, r.members.length);
    if (bad) return r.err(pid, bad.vi, bad.en);
    r.game = new Game(r.members, { ...r.options, chars, secretCast: r.options.castMode !== 'custom', reshuffle: r.options.castMode === 'jungle' });
    r.broadcast();
    r.scheduleBots();
  },

  action(r, pid, a) {
    const g = r.game;
    if (!g || typeof a !== 'object') return;
    const pi = g.indexOf(pid);
    if (pi < 0) return;
    try {
      g.act(pi, a);
    } catch (e) {
      if (e instanceof GameError) return r.err(pid, e.message, e.en);
      console.error(e);
      return r.err(pid, 'Lỗi máy chủ', 'Server error');
    }
    r.broadcast();
    r.scheduleBots();
  },

  // Đổi avatar trong phòng (phòng chờ hoặc đang chơi)
  setAvatar(r, pid, { avatar }) {
    const m = r.me(pid);
    if (!m || m.isBot) return;
    m.avatar = cleanAvatar(avatar);
    r.broadcast();
  },

  chat(r, pid, text) {
    const v = r.viewer(pid);
    const t = String(typeof text === 'string' ? text : '').trim().slice(0, 200);
    if (!v || !t) return;
    r.chat.push({ name: v.name, text: t, at: Date.now() });
    if (r.chat.length > 100) r.chat.shift();
    r.broadcast();
  },

  // Không lưu vào phòng (không broadcast, không dirty): chuyển ngay cho mọi người đang kết nối, kể cả người gửi
  emote(r, pid, key) {
    const m = r.me(pid);
    if (!m || m.isBot || !EMOTES.has(key)) return;
    for (const x of r.members) if (!x.isBot && x.online) r.send(x.id, 'emote', { id: pid, key });
    for (const s of r.spectators) if (s.online) r.send(s.id, 'emote', { id: pid, key });
  },

  // ---- Thoại: server chỉ chuyển tiếp tín hiệu WebRTC giữa người cùng phòng, âm thanh đi thẳng giữa các trình duyệt ----
  // voice: null (không tham gia) | 'on' | 'muted'. Người mới vào gửi offer tới từng người đang trong thoại.
  'voice:join'(r, pid) {
    const m = r.me(pid);
    if (!m || m.isBot || !m.online) return;
    m.voice = 'on';
    r.send(pid, 'voice:peers', r.members.filter((x) => x !== m && x.voice && x.online).map((x) => x.id));
    r.broadcast();
  },

  'voice:mute'(r, pid, muted) {
    const m = r.me(pid);
    if (!m || !m.voice) return;
    m.voice = muted === true ? 'muted' : 'on';
    r.broadcast();
  },

  'voice:leave'(r, pid) {
    const m = r.me(pid);
    if (!m || !m.voice) return;
    m.voice = null;
    r.broadcast();
  },

  // data: { sdp } hoặc { candidate } — chỉ chuyển cho người cùng phòng, cả hai đang trong thoại
  'voice:signal'(r, pid, { to, data }) {
    const m = r.me(pid);
    const target = r.me(to);
    if (!m || !m.voice || !target || !target.voice || !target.online || !data) return;
    if (JSON.stringify(data).length > 20000) return;
    r.send(to, 'voice:signal', { from: pid, data });
  },

  backToLobby(r, pid) {
    if (r.hostId !== pid || !r.game || r.game.phase !== 'ended') return;
    r.game = null;
    r.botAt = null;
    r.stopTimer();
    while (r.spectators.length && r.members.length < r.maxPlayers()) {
      const s = r.spectators.shift();
      if (s.online) r.members.push({ id: s.id, name: s.name, isBot: false, online: true, avatar: s.avatar || '' });
    }
    r.broadcast();
  },

  leave(r, pid) {
    const m = r.me(pid);
    if (m && !m.isBot) {
      m.voice = null;
      if (r.game && r.game.phase !== 'ended') r.botify(pid);
      else r.removeMember(pid);
    } else if (r.spectator(pid)) {
      r.spectators = r.spectators.filter((s) => s.id !== pid);
    }
    r.send(pid, 'state', NO_ROOM(pid));
    r.broadcast();
  },
};

module.exports = { Room, limiter, iceServers, cleanId, CODE_RE };
