/* Kết nối tới server game: mỗi phòng 1 WebSocket /ws?room=MÃ&id=… (server Node và Cloudflare Durable Object cùng giao thức).
   Giữ API kiểu socket.io (io(), on, emit, connected) để app.js / voice.js không phải đổi.
   Chưa vào phòng thì không mở kết nối: 'hello' được trả lời tại chỗ là "không ở phòng nào". */
window.io = () => {
  const handlers = {};
  const fire = (ev, data) => (handlers[ev] || []).forEach((f) => f(data));
  const CODE_CHARS = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  const newCode = () => Array.from({ length: 4 }, () => CODE_CHARS[Math.floor(Math.random() * CODE_CHARS.length)]).join('');
  let room = sessionStorage.getItem('citadels-room'); // nhớ phòng để tải lại trang / mất mạng thì vào lại
  let ws = null;
  let retry = 0;
  let retryTimer = null;
  let beat = null;

  const sock = {
    get connected() { return !!ws && ws.readyState === 1; },
    on(ev, f) { (handlers[ev] = handlers[ev] || []).push(f); },
    emit(ev, data) {
      if (ev === 'create') return open(newCode(), { ev, data });
      if (ev === 'join') {
        const code = String((data && data.code) || '').toUpperCase().trim();
        if (!/^[A-HJ-NP-Z2-9]{4}$/.test(code)) return fire('errorMsg', { vi: 'Không tìm thấy phòng', en: 'Room not found' });
        return open(code, { ev, data });
      }
      if (sock.connected) ws.send(JSON.stringify({ ev, data }));
      else if (ev === 'hello' && !room) fire('state', { you: data && data.id, room: null, game: null });
    },
  };

  function stop() {
    clearTimeout(retryTimer);
    clearInterval(beat);
    if (ws) { ws.onclose = null; ws.close(); ws = null; }
  }
  // Rời phòng (bị mời ra, tự rời, phòng không còn): đóng kết nối, về trang chủ — không báo "mất kết nối"
  function forget() {
    stop();
    room = null;
    sessionStorage.removeItem('citadels-room');
  }

  function open(code, intent) {
    stop();
    room = code;
    const id = sessionStorage.getItem('citadels-id');
    const s = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws?room=${encodeURIComponent(code)}&id=${encodeURIComponent(id)}`);
    ws = s;
    let opened = false;
    let lastMsg = Date.now();
    s.onopen = () => {
      opened = true;
      retry = 0;
      if (intent) s.send(JSON.stringify(intent));
      // Nhịp 30 giây giữ kết nối qua proxy; 75 giây không nghe gì → coi như chết, nối lại
      beat = setInterval(() => { if (Date.now() - lastMsg > 75000) s.close(); else s.send('ping'); }, 30000);
      fire('connect');
    };
    s.onmessage = (e) => {
      lastMsg = Date.now();
      if (e.data === 'pong') return;
      let m;
      try { m = JSON.parse(e.data); } catch { return; }
      if (m.ev === 'state') {
        if (m.data && m.data.room) sessionStorage.setItem('citadels-room', m.data.room.code);
        else forget();
      }
      fire(m.ev, m.data);
    };
    s.onclose = () => {
      if (ws !== s) return;
      ws = null;
      clearInterval(beat);
      if (opened) fire('disconnect');
      // Nối lại sau 1, 2, 4… tối đa 10 giây; vào lại phòng bằng 'hello' (app.js gửi khi có 'connect')
      if (room) retryTimer = setTimeout(() => open(room), Math.min(10000, 1000 * 2 ** retry++));
    };
  }

  // Đợi app.js đăng ký xong các handler (và tạo citadels-id) rồi mới kết nối
  setTimeout(() => (room ? open(room) : fire('connect')), 0);
  return sock;
};
