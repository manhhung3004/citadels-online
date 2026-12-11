using System;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#endif

// WebSocket tối giản tới server game (/ws?room=MÃ&id=…, tin JSON { ev, data } — cùng giao thức với public/net.js).
// Editor / PC: ClientWebSocket của .NET. Bản WebGL: WebSocket của trình duyệt qua Plugins/WebGL/CitadelsSocket.jslib.
// Client đọc tin bằng TryRead() trong Update (luồng chính); OPEN / CLOSED là tin báo trạng thái kết nối.
public class Net
{
    public const string OPEN = "\u0001open", CLOSED = "\u0001closed";

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void CitadelsWsOpen(string url);
    [DllImport("__Internal")] static extern void CitadelsWsSend(string msg);
    [DllImport("__Internal")] static extern void CitadelsWsClose();
    [DllImport("__Internal")] static extern string CitadelsWsPoll();

    public void Connect(string url) => CitadelsWsOpen(url);
    public void Send(string msg) => CitadelsWsSend(msg);
    public void Close() => CitadelsWsClose();
    public bool TryRead(out string msg) => (msg = CitadelsWsPoll()) != null;
#else
    ClientWebSocket ws;
    CancellationTokenSource cts;
    ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
    Task sending = Task.CompletedTask;

    public async void Connect(string url)
    {
        Close();
        var me = ws = new ClientWebSocket();
        var q = inbox = new ConcurrentQueue<string>(); // mỗi kết nối 1 hàng: tin muộn của kết nối cũ không lẫn vào
        var stop = (cts = new CancellationTokenSource()).Token;
        try
        {
            await me.ConnectAsync(new Uri(url), stop);
            q.Enqueue(OPEN);
            var buf = new byte[1 << 16];
            var msg = new MemoryStream();
            while (me.State == WebSocketState.Open)
            {
                var r = await me.ReceiveAsync(new ArraySegment<byte>(buf), stop);
                if (r.MessageType == WebSocketMessageType.Close) break;
                msg.Write(buf, 0, r.Count);
                if (!r.EndOfMessage) continue;
                q.Enqueue(Encoding.UTF8.GetString(msg.GetBuffer(), 0, (int)msg.Length));
                msg.SetLength(0);
            }
        }
        catch (Exception) { } // mất mạng / server tắt → báo CLOSED bên dưới
        if (!stop.IsCancellationRequested) q.Enqueue(CLOSED);
    }

    public void Send(string msg)
    {
        var me = ws;
        if (me == null || me.State != WebSocketState.Open) return;
        var bytes = new ArraySegment<byte>(Encoding.UTF8.GetBytes(msg));
        // ClientWebSocket chỉ cho 1 lần gửi chạy cùng lúc → xếp nối tiếp
        sending = sending.ContinueWith(_ => me.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None)).Unwrap();
    }

    public void Close()
    {
        cts?.Cancel();
        ws?.Abort();
        ws = null;
        cts = null;
    }

    public bool TryRead(out string msg) => inbox.TryDequeue(out msg);
#endif
}
