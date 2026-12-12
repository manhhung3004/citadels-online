// WebSocket của trình duyệt cho bản WebGL (Net.cs gọi qua DllImport "__Internal").
// Tin nhận về xếp hàng trong JS, C# lấy dần bằng CitadelsWsPoll() mỗi khung hình — không cần gọi ngược vào C#.
mergeInto(LibraryManager.library, {
  CitadelsWsOpen: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    var old = Module.citadelsWs;
    if (old) { old.onclose = null; old.close(); }
    var q = (Module.citadelsQ = []); // mỗi kết nối 1 hàng: tin muộn của kết nối cũ không lẫn vào
    var ws = (Module.citadelsWs = new WebSocket(url));
    ws.onopen = function () { q.push('\u0001open'); };
    ws.onmessage = function (e) { if (typeof e.data === 'string') q.push(e.data); };
    ws.onclose = function () { q.push('\u0001closed'); };
  },

  CitadelsWsSend: function (msgPtr) {
    var ws = Module.citadelsWs;
    if (ws && ws.readyState === 1) ws.send(UTF8ToString(msgPtr));
  },

  CitadelsWsClose: function () {
    var ws = Module.citadelsWs;
    if (ws) { ws.onclose = null; ws.close(); }
    Module.citadelsWs = null;
  },

  CitadelsWsPoll: function () {
    var q = Module.citadelsQ;
    if (!q || !q.length) return null;
    var s = q.shift();
    var n = lengthBytesUTF8(s) + 1;
    var p = _malloc(n); // C# nhận string và tự giải phóng
    stringToUTF8(s, p, n);
    return p;
  },

  // Tỉ lệ pixel thật / px CSS của canvas (template giới hạn 2): Screen.width / tỉ lệ này = bề ngang màn theo px CSS
  CitadelsDpr: function () {
    return Math.min(window.devicePixelRatio || 1, 2);
  }
});
