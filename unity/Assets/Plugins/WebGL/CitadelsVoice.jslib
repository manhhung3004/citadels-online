// Thoại trong phòng cho bản WebGL (Voice.cs gọi qua DllImport "__Internal"): WebRTC nối thẳng từng cặp người chơi (mesh),
// tín hiệu bắt tay đi qua WebSocket của game (Module.citadelsWs) bằng sự kiện voice:* của server/room.js.
// Người vào sau gửi offer tới từng người đang trong thoại → không bao giờ 2 bên cùng gửi offer.
// C# lấy trạng thái bằng CitadelsVoiceState() (chỉ trả chuỗi khi có thay đổi) — không gọi ngược vào C#.
// $CV được Emscripten chép thành `var CV = {...}`: chỉ dùng `function`, trạng thái khởi tạo trong join() (không đặt Map ở đây).
var CitadelsVoiceLib = {
  $CV: {
    on: false, muted: false, busy: false, error: '',
    ver: 0, sent: -1, // ver tăng mỗi khi trạng thái đổi; sent = ver đã trả cho C#
    myId: '', ws: null, // ws: kết nối game đã gửi voice:join (kết nối mới → phải vào lại)
    stream: null, ctx: null, ice: null, timer: 0, box: null,
    peers: null, // id -> { pc, audio, init, retries, queue }
    chains: null, // id -> Promise: xử lý tín hiệu tuần tự từng người
    meters: null, // id -> { an, buf, last }
    retryCount: null, // id -> số lần đã thử nối lại
    speaking: '', // id đang nói (gồm cả mình), nối bằng \n — so sánh nhanh

    changed: function () { CV.ver++; },
    emit: function (ev, data) {
      var ws = Module.citadelsWs;
      if (ws && ws.readyState === 1) ws.send(JSON.stringify({ ev: ev, data: data === undefined ? {} : data }));
    },
    fail: function (code) { CV.error = code; CV.busy = false; CV.changed(); },
    // id của mình = tham số id trong địa chỉ WebSocket (Net.cs nối /ws?room=…&id=…)
    idOf: function (ws) {
      try { return new URL(ws.url).searchParams.get('id') || ''; } catch (e) { return ''; }
    },
    loadIce: function () {
      if (CV.ice) return Promise.resolve(CV.ice);
      return fetch('/ice.json').then(function (r) { return r.json(); })
        .catch(function () { return [{ urls: 'stun:stun.l.google.com:19302' }]; })
        .then(function (ice) { return (CV.ice = ice); });
    },

    // Đo âm lượng (RMS) để sáng nhãn người đang nói
    addMeter: function (id, s) {
      if (!CV.ctx || CV.meters.has(id)) return;
      try {
        var an = CV.ctx.createAnalyser();
        an.fftSize = 2048;
        CV.ctx.createMediaStreamSource(s).connect(an);
        CV.meters.set(id, { an: an, buf: new Uint8Array(an.fftSize), last: 0 });
      } catch (e) { /* trình duyệt không đo được — bỏ hiệu ứng */ }
    },
    tick: function () {
      var now = Date.now(), next = [];
      CV.meters.forEach(function (m, id) {
        if (id === CV.myId && CV.muted) return;
        m.an.getByteTimeDomainData(m.buf);
        var sum = 0;
        for (var i = 0; i < m.buf.length; i++) sum += (m.buf[i] - 128) * (m.buf[i] - 128);
        if (Math.sqrt(sum / m.buf.length) / 128 > 0.035) m.last = now;
        if (now - m.last < 350) next.push(id); // giữ thêm chút cho khỏi nhấp nháy
      });
      var s = next.sort().join('\n');
      if (s !== CV.speaking) { CV.speaking = s; CV.changed(); }
    },
    // Trình duyệt chặn phát tiếng khi chưa có cử chỉ người dùng (iOS): chạm / bấm phím tiếp theo thì thử lại
    unlock: function () {
      if (CV.ctx && CV.ctx.state === 'suspended') CV.ctx.resume().catch(function () {});
      if (CV.peers) CV.peers.forEach(function (p) { if (p.audio && p.audio.paused) p.audio.play().catch(function () {}); });
    },

    closePeer: function (id) {
      var p = CV.peers.get(id);
      if (!p) return;
      CV.peers.delete(id);
      try { p.pc.close(); } catch (e) {}
      if (p.audio) { p.audio.srcObject = null; p.audio.remove(); }
      CV.meters.delete(id);
      CV.changed();
    },
    makePeer: function (id, init) {
      CV.closePeer(id);
      var pc = new RTCPeerConnection({ iceServers: CV.ice });
      var p = { pc: pc, audio: null, init: init, retries: CV.retryCount.get(id) || 0, queue: [] };
      CV.peers.set(id, p);
      CV.stream.getTracks().forEach(function (t) { pc.addTrack(t, CV.stream); });
      pc.onicecandidate = function (e) { if (e.candidate) CV.emit('voice:signal', { to: id, data: { candidate: e.candidate } }); };
      pc.ontrack = function (e) {
        if (p.audio || CV.peers.get(id) !== p) return;
        var s = e.streams[0] || new MediaStream([e.track]);
        var a = document.createElement('audio');
        a.autoplay = true;
        a.setAttribute('playsinline', '');
        a.srcObject = s;
        CV.box.appendChild(a);
        a.play().catch(function () {});
        p.audio = a;
        CV.addMeter(id, s); // Chrome: luồng WebRTC chỉ có tiếng trong WebAudio khi đang phát qua thẻ audio
      };
      pc.onconnectionstatechange = function () {
        var st = pc.connectionState;
        // Rớt hẳn: bên gửi offer thử nối lại tối đa 2 lần
        if (st === 'failed' && p.init && p.retries < 2 && CV.peers.get(id) === p) {
          CV.retryCount.set(id, p.retries + 1);
          setTimeout(function () { if (CV.on && CV.peers.get(id) === p) CV.call(id); }, 1000);
        }
        if (st === 'connected') CV.retryCount.delete(id);
      };
      return p;
    },
    // Lỗi (cả lỗi ném ngay, như cấu hình ICE sai) thành Promise bị từ chối: không để lỗi JS chạy ngược vào wasm
    call: function (id) {
      var p;
      return Promise.resolve().then(function () { p = CV.makePeer(id, true); return p.pc.createOffer(); })
        .then(function (o) { return p.pc.setLocalDescription(o); })
        .then(function () { CV.emit('voice:signal', { to: id, data: { sdp: p.pc.localDescription } }); });
    },
    flush: function (p) {
      return Promise.all(p.queue.splice(0).map(function (c) { return p.pc.addIceCandidate(c).catch(function () {}); }));
    },
    // Tín hiệu từ người khác (dữ liệu không tin cậy: sai thì WebRTC tự từ chối, lỗi bắt ở chuỗi xử lý)
    onSignal: function (from, data) {
      if (!CV.on || !data) return;
      var sdp = data.sdp, p;
      if (sdp && sdp.type === 'offer') {
        p = CV.makePeer(from, false); // offer mới luôn thay kết nối cũ (người kia vừa vào lại)
        return p.pc.setRemoteDescription(sdp).then(function () { return CV.flush(p); })
          .then(function () { return p.pc.createAnswer(); })
          .then(function (a) { return p.pc.setLocalDescription(a); })
          .then(function () { CV.emit('voice:signal', { to: from, data: { sdp: p.pc.localDescription } }); });
      }
      p = CV.peers.get(from);
      if (!p) return;
      if (sdp && sdp.type === 'answer') {
        if (p.pc.signalingState !== 'have-local-offer') return;
        return p.pc.setRemoteDescription(sdp).then(function () { return CV.flush(p); });
      }
      if (data.candidate) {
        if (p.pc.remoteDescription) return p.pc.addIceCandidate(data.candidate).catch(function () {});
        p.queue.push(data.candidate);
      }
    },

    join: function () {
      if (CV.on || CV.busy) return;
      CV.error = '';
      if (!window.isSecureContext) return CV.fail('insecure');
      if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia || !window.RTCPeerConnection) return CV.fail('unsupported');
      CV.busy = true;
      CV.changed();
      CV.peers = new Map(); CV.chains = new Map(); CV.meters = new Map(); CV.retryCount = new Map();
      if (!CV.box) { CV.box = document.createElement('div'); CV.box.hidden = true; document.body.appendChild(CV.box); }
      // Tạo AudioContext ngay lúc bấm để còn dính cử chỉ người dùng
      try { CV.ctx = new (window.AudioContext || window.webkitAudioContext)(); CV.ctx.resume().catch(function () {}); } catch (e) { CV.ctx = null; }
      var gum = Promise.resolve().then(function () {
        return navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } });
      });
      Promise.all([gum, CV.loadIce()]).then(function (r) {
        if (!CV.busy) { r[0].getTracks().forEach(function (t) { t.stop(); }); return; } // đã rời trong lúc chờ quyền micro
        CV.stream = r[0];
        CV.myId = CV.idOf(Module.citadelsWs);
        CV.addMeter(CV.myId, CV.stream);
        CV.timer = setInterval(CV.tick, 120);
        ['pointerup', 'touchend', 'keydown'].forEach(function (ev) { document.addEventListener(ev, CV.unlock, true); });
        CV.on = true; CV.busy = false; CV.muted = false;
        CV.ws = Module.citadelsWs;
        CV.emit('voice:join');
        CV.changed();
      }, function (e) {
        CV.leave(false);
        CV.fail(e && (e.name === 'NotFoundError' || e.name === 'OverconstrainedError') ? 'nomic' : 'denied');
      });
    },
    leave: function (notify) {
      if (!CV.on && !CV.busy) return;
      CV.peers.forEach(function (p, id) { CV.closePeer(id); });
      if (CV.stream) CV.stream.getTracks().forEach(function (t) { t.stop(); });
      try { if (CV.ctx) CV.ctx.close(); } catch (e) {}
      clearInterval(CV.timer);
      ['pointerup', 'touchend', 'keydown'].forEach(function (ev) { document.removeEventListener(ev, CV.unlock, true); });
      CV.stream = CV.ctx = CV.ws = null;
      CV.meters.clear();
      CV.speaking = '';
      CV.on = CV.busy = CV.muted = false;
      if (notify) CV.emit('voice:leave');
      CV.changed();
    },
    // Đồng bộ với room.members mỗi lần có state: đóng kết nối tới người đã rời thoại, vào lại sau khi nối lại server
    sync: function (members) {
      if (!CV.on) return;
      var me = null, inVoice = new Set();
      (Array.isArray(members) ? members : []).forEach(function (m) {
        if (!m || typeof m.id !== 'string') return;
        if (m.id === CV.myId) me = m;
        if (m.voice) inVoice.add(m.id);
      });
      if (!me) return CV.leave(false); // bị mời ra / đã rời phòng
      CV.peers.forEach(function (p, id) { if (!inVoice.has(id)) CV.closePeer(id); });
      // Kết nối game mới (mạng chập chờn / server khởi động lại): server đã xoá trạng thái thoại → vào lại, giữ tắt mic
      var ws = Module.citadelsWs;
      if (!me.voice && me.online && ws && CV.ws !== ws) {
        CV.peers.forEach(function (p, id) { CV.closePeer(id); });
        CV.ws = ws;
        CV.emit('voice:join');
        if (CV.muted) CV.emit('voice:mute', true);
      }
    }
  },

  CitadelsVoiceSupported: function () {
    return window.RTCPeerConnection ? 1 : 0;
  },

  CitadelsVoiceJoin: function () { CV.join(); },

  CitadelsVoiceLeave: function () { CV.leave(true); },

  CitadelsVoiceMute: function (on) {
    if (!CV.on) return;
    CV.muted = !!on;
    CV.stream.getAudioTracks().forEach(function (t) { t.enabled = !CV.muted; });
    CV.emit('voice:mute', CV.muted);
    CV.changed();
  },

  // Tin voice:peers / voice:signal nguyên văn từ server: { ev, data }
  CitadelsVoiceSignal: function (msgPtr) {
    var m;
    try { m = JSON.parse(UTF8ToString(msgPtr)); } catch (e) { return; }
    if (!CV.on || !m) return;
    if (m.ev === 'voice:peers' && Array.isArray(m.data)) {
      m.data.forEach(function (id) {
        if (typeof id === 'string' && id !== CV.myId) CV.call(id).catch(function (e) { console.warn('voice', e); });
      });
    } else if (m.ev === 'voice:signal' && m.data && typeof m.data.from === 'string') {
      var from = m.data.from, data = m.data.data;
      var prev = CV.chains.get(from) || Promise.resolve();
      CV.chains.set(from, prev.then(function () { return CV.onSignal(from, data); }).catch(function (e) { console.warn('voice', e); }));
    }
  },

  // room.members dạng JSON (null = không còn ở phòng)
  CitadelsVoiceSync: function (membersPtr) {
    var ms;
    try { ms = JSON.parse(UTF8ToString(membersPtr)); } catch (e) { return; }
    CV.sync(ms);
  },

  // { on, muted, busy, error, speaking: [id…] } khi có thay đổi so với lần gọi trước, ngược lại null
  CitadelsVoiceState: function () {
    if (CV.on && !Module.citadelsWs) CV.leave(false); // C# đã đóng kết nối game (rời phòng)
    if (CV.ver === CV.sent) return null;
    CV.sent = CV.ver;
    var s = JSON.stringify({ on: CV.on, muted: CV.muted, busy: CV.busy, error: CV.error, speaking: CV.speaking ? CV.speaking.split('\n') : [] });
    var n = lengthBytesUTF8(s) + 1;
    var p = _malloc(n); // C# nhận string và tự giải phóng
    stringToUTF8(s, p, n);
    return p;
  }
};

// Hàm nào cũng dùng $CV (Emscripten chỉ đưa $CV vào bản build khi có hàm phụ thuộc)
Object.keys(CitadelsVoiceLib).forEach(function (k) { if (k[0] !== '$') CitadelsVoiceLib[k + '__deps'] = ['$CV']; });
mergeInto(LibraryManager.library, CitadelsVoiceLib);
