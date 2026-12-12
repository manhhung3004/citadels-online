using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// Thoại trong phòng (WebRTC, micro): mọi việc nằm trong Plugins/WebGL/CitadelsVoice.jslib, đây chỉ là lớp gọi.
// Editor / PC: không có thoại (Supported = false, các hàm không làm gì).
// Client: Handle(tin) cho voice:peers / voice:signal, Sync(room.members) mỗi state, Poll() trong Update.
public static class Voice
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int CitadelsVoiceSupported();
    [DllImport("__Internal")] static extern void CitadelsVoiceJoin();
    [DllImport("__Internal")] static extern void CitadelsVoiceLeave();
    [DllImport("__Internal")] static extern void CitadelsVoiceMute(int on);
    [DllImport("__Internal")] static extern void CitadelsVoiceSignal(string msg);
    [DllImport("__Internal")] static extern void CitadelsVoiceSync(string members);
    [DllImport("__Internal")] static extern string CitadelsVoiceState();
#else
    static int CitadelsVoiceSupported() => 0;
    static void CitadelsVoiceJoin() { }
    static void CitadelsVoiceLeave() { }
    static void CitadelsVoiceMute(int on) { }
    static void CitadelsVoiceSignal(string msg) { }
    static void CitadelsVoiceSync(string members) { }
    static string CitadelsVoiceState() => null;
#endif

    static readonly HashSet<string> speaking = new HashSet<string>();

    public static readonly bool Supported = CitadelsVoiceSupported() != 0;
    public static bool On { get; private set; }
    public static bool Muted { get; private set; }
    public static bool Busy { get; private set; } // đang xin quyền micro
    // Lần bật gần nhất thất bại: "insecure" | "unsupported" | "denied" | "nomic" (null = không lỗi)
    public static string Error { get; private set; }

    // Gọi từ cú bấm nút (trình duyệt chỉ cho xin micro / phát tiếng sau cử chỉ người dùng)
    public static void Join() { Error = null; CitadelsVoiceJoin(); }
    public static void Leave() => CitadelsVoiceLeave();
    public static void SetMuted(bool muted) => CitadelsVoiceMute(muted ? 1 : 0);
    // Tin nguyên văn { ev, data } của voice:peers / voice:signal
    public static void Handle(string msg) => CitadelsVoiceSignal(msg);
    // room.members (null = không còn ở phòng → rời thoại)
    public static void Sync(JToken members)
    {
        if (On) CitadelsVoiceSync(members?.ToString(Formatting.None) ?? "null");
    }
    public static bool IsSpeaking(string playerId) => playerId != null && speaking.Contains(playerId);

    // Mỗi khung hình (JS chỉ trả chuỗi khi có thay đổi). true = On / Muted / Busy / Error vừa đổi → vẽ lại nút micro
    public static bool Poll()
    {
        var s = CitadelsVoiceState();
        if (s == null) return false;
        var o = JObject.Parse(s);
        bool on = (bool)o["on"], muted = (bool)o["muted"], busy = (bool)o["busy"];
        var err = (string)o["error"];
        if (err == "") err = null;
        speaking.Clear();
        foreach (var id in o["speaking"]) speaking.Add((string)id);
        bool changed = on != On || muted != Muted || busy != Busy || err != Error;
        On = on; Muted = muted; Busy = busy; Error = err;
        return changed;
    }

    public static string ErrorText(bool en) => Error switch
    {
        "insecure" => en ? "Voice needs HTTPS (or localhost). Open the game via an https link." : "Thoại cần kết nối HTTPS (hoặc localhost). Hãy mở game bằng link https.",
        "unsupported" => en ? "This browser does not support voice chat." : "Trình duyệt này không hỗ trợ thoại.",
        "nomic" => en ? "No microphone found." : "Không tìm thấy micro.",
        "denied" => en ? "Microphone permission denied — allow it from the lock icon in the address bar." : "Chưa được cấp quyền micro — bấm biểu tượng ổ khóa trên thanh địa chỉ để cho phép.",
        _ => null,
    };
}
