// Mời bạn cho bản WebGL (Invite.cs gọi qua DllImport "__Internal"): chép link, bảng chia sẻ của máy, xoá ?room= khỏi thanh địa chỉ.
// Unity xử lý cú bấm ở khung hình sau, lúc đó trình duyệt có thể không còn coi là thao tác của người dùng (Safari)
// → chép / chia sẻ hỏng thì hẹn làm ở lần chạm kế tiếp trên canvas (pointerup / touchend vẫn nằm trong thao tác).
var CitadelsShareLib = {
  $CS: {
    pending: null, // việc chờ lần chạm kế tiếp
    doneText: null, doneAt: 0, // vừa làm xong trong lần chạm đó → cú bấm Unity theo sau coi như xong, không hẹn lại

    // execCommand trả kết quả ngay (Clipboard API thì bất đồng bộ) — dùng trước, hỏng mới thử Clipboard API
    copy: function (text) {
      var ta = document.createElement('textarea'), act = document.activeElement, ok = false;
      ta.value = text;
      ta.setAttribute('readonly', ''); // iOS: không bật bàn phím ảo
      ta.style.cssText = 'position:fixed;top:0;left:0;opacity:0;font-size:16px;';
      document.body.appendChild(ta);
      ta.select();
      ta.setSelectionRange(0, text.length);
      try { ok = document.execCommand('copy'); } catch (e) {}
      document.body.removeChild(ta);
      if (act && act.focus) act.focus(); // trả bàn phím cho canvas
      if (!ok && navigator.clipboard && window.isSecureContext) navigator.clipboard.writeText(text).catch(function () {});
      return ok;
    },

    share: function (d) {
      return navigator.share(d).catch(function (e) {
        if (e && e.name === 'NotAllowedError') CS.later(function () { CS.share(d); }, d.url); // hết hiệu lực thao tác → chạm lần nữa
      });
    },

    recent: function (key) { return CS.doneText === key && Date.now() - CS.doneAt < 2000; },

    later: function (fn, key) {
      var el = Module.canvas || document;
      if (CS.pending) CS.pending.off();
      var run = function () {
        p.off();
        fn();
        CS.doneText = key; CS.doneAt = Date.now();
      };
      var p = CS.pending = {
        off: function () {
          el.removeEventListener('pointerup', run, true);
          el.removeEventListener('touchend', run, true);
          if (CS.pending === p) CS.pending = null;
        }
      };
      el.addEventListener('pointerup', run, true);
      el.addEventListener('touchend', run, true);
    }
  },

  // 1 = đã chép; 0 = chưa được, sẽ chép ở lần chạm kế tiếp
  CitadelsCopy: function (textPtr) {
    var text = UTF8ToString(textPtr);
    if (CS.recent(text)) return 1;
    if (CS.copy(text)) return 1;
    CS.later(function () { CS.copy(text); }, text);
    return 0;
  },

  // 1 = đã mở bảng chia sẻ; 0 = trình duyệt không có / sẽ mở ở lần chạm kế tiếp
  CitadelsShare: function (titlePtr, textPtr, urlPtr) {
    if (typeof navigator.share !== 'function') return 0;
    var d = { title: UTF8ToString(titlePtr), text: UTF8ToString(textPtr), url: UTF8ToString(urlPtr) };
    if (CS.recent(d.url)) return 1;
    if (navigator.userActivation && !navigator.userActivation.isActive) {
      CS.later(function () { CS.share(d); }, d.url);
      return 0;
    }
    CS.share(d);
    return 1;
  },

  CitadelsCanShare: function () {
    return typeof navigator.share === 'function' ? 1 : 0;
  },

  // Đã đọc mã phòng từ link mời → bỏ ?room= để tải lại trang / rời phòng không tự vào lại
  CitadelsClearRoom: function () {
    try {
      var u = new URL(location.href);
      if (!u.searchParams.has('room')) return;
      u.searchParams.delete('room');
      history.replaceState(history.state, '', u.pathname + u.search + u.hash);
    } catch (e) {}
  }
};

// Hàm nào cũng dùng $CS (Emscripten chép thành `var CS = {...}` — chỉ đưa vào bản build khi có hàm phụ thuộc)
Object.keys(CitadelsShareLib).forEach(function (k) { if (k[0] !== '$') CitadelsShareLib[k + '__deps'] = ['$CS']; });
mergeInto(LibraryManager.library, CitadelsShareLib);
