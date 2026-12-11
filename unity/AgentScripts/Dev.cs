// Soi giao diện (không thuộc bản build): điều khiển Client trong Play Mode — tạo phòng, gửi sự kiện, mở bảng bên phải.
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static class Dev
{
    static readonly BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
    static Client C => Object.FindAnyObjectByType<Client>();

    public static async Task<string> Create()
    {
        string code = "D" + "ABCDEFGHJK"[Random.Range(0, 10)] + "Z" + "23456789"[Random.Range(0, 8)];
        typeof(Client).GetMethod("Connect", F).Invoke(C, new object[] { code, "create" });
        for (int i = 0; i < 50 && typeof(Client).GetField("roomInfo", F).GetValue(C) == null; i++) await Task.Delay(100);
        return code;
    }

    public static async Task<string> Emit(string ev, string json)
    {
        typeof(Client).GetMethod("Emit", F).Invoke(C, new object[] { ev, json == "" ? null : JToken.Parse(json) });
        await Task.Delay(600);
        return "ok";
    }

    // Vẽ đủ khung hình (tắt chế độ vẽ thưa khi đứng yên) để ảnh chụp không lấy khung cũ
    public static string Busy()
    {
        var t = Object.FindAnyObjectByType<Table>();
        typeof(Table).GetField("busyUntil", F).SetValue(t, Time.unscaledTime + 3600);
        return "ok";
    }

    // Chụp đúng khung hình game đang vẽ (gồm UI) — capture game_view có lúc đọc nhầm cửa sổ Game cũ
    public static async Task<string> Shot(string path)
    {
        Busy();
        await Task.Delay(300);
        ScreenCapture.CaptureScreenshot(path);
        await Task.Delay(1200);
        return System.IO.File.Exists(path) ? "saved" : "missing";
    }

    public static string Sheet(string s)
    {
        typeof(Client).GetField("sheet", F).SetValue(C, s == "" ? null : s);
        typeof(Client).GetMethod("Render", F).Invoke(C, null);
        return "ok";
    }
}
