// Soi giao diện (không thuộc bản build): điều khiển Client trong Play Mode — tạo phòng, gửi sự kiện, mở bảng bên phải.
using System.Linq;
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

    // Chơi thay mình trong `seconds` giây (chọn nhân vật đầu tiên, lấy vàng, xây lá đầu tiên xây được, hết lượt)
    public static async Task<string> AutoMe(int seconds)
    {
        var t = typeof(Client);
        int acts = 0;
        for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end; await Task.Delay(700))
        {
            var g = t.GetField("game", F).GetValue(C) as JObject;
            if (g == null || (string)g["phase"] == "ended") continue;
            JObject a = null;
            if (g["draft"]?["options"] is JArray o && o.Count > 0) a = new JObject { ["type"] = "pick", ["rank"] = o[0] };
            else if (g["turn"] is JObject tr && (int?)tr["pi"] == (int?)g["me"])
            {
                if (tr["drawn"] is JArray d && d.Count > 0) a = new JObject { ["type"] = "keepCard", ["cardId"] = d[0]["id"] };
                else if ((bool?)tr["actionTaken"] != true) a = new JObject { ["type"] = "takeGold" };
                else
                {
                    var costs = g["costs"] as JObject;
                    var c = (g["hand"] as JArray)?.FirstOrDefault(h => costs?[(string)h["id"]]?["why"]?.Type == JTokenType.Null);
                    a = c != null && (int?)tr["builds"] == 0 ? new JObject { ["type"] = "build", ["cardId"] = c["id"] } : new JObject { ["type"] = "endTurn" };
                }
            }
            if (a == null) continue;
            t.GetMethod("Emit", F).Invoke(C, new object[] { "action", a });
            acts++;
        }
        return "acts=" + acts;
    }

    // Chơi thay mình tới khi tới lượt mình và đã nhận tài nguyên (lấy vàng) — dừng ở đó để thử các nút trên thanh lượt
    public static async Task<string> UntilMyTurn(int seconds)
    {
        var t = typeof(Client);
        for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end; await Task.Delay(500))
        {
            var g = t.GetField("game", F).GetValue(C) as JObject;
            if (g == null) continue;
            if (g["draft"]?["options"] is JArray o && o.Count > 0) { t.GetMethod("Emit", F).Invoke(C, new object[] { "action", new JObject { ["type"] = "pick", ["rank"] = o[0] } }); continue; }
            if (!(g["turn"] is JObject tr) || (int?)tr["pi"] != (int?)g["me"]) continue;
            if (tr["drawn"] is JArray d && d.Count > 0) { t.GetMethod("Emit", F).Invoke(C, new object[] { "action", new JObject { ["type"] = "keepCard", ["cardId"] = d[0]["id"] } }); continue; }
            if ((bool?)tr["actionTaken"] != true) { t.GetMethod("Emit", F).Invoke(C, new object[] { "action", new JObject { ["type"] = "takeGold" } }); continue; }
            var costs = g["costs"] as JObject;
            int can = (g["hand"] as JArray)?.Count(h => costs?[(string)h["id"]]?["why"]?.Type == JTokenType.Null) ?? 0;
            return $"my turn: {tr["key"]} gold={g["players"][(int)g["me"]]["gold"]} buildable={can} ability={tr["abilityUsed"]} income={tr["incomeTaken"]}";
        }
        return "timeout";
    }

    // Bấm nút có chữ đúng label (nút vẽ sau cùng — vd nút trong hộp xác nhận nằm trên thanh lượt)
    public static string Click(string label)
    {
        var b = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)
            .Where(x => x.isActiveAndEnabled && x.interactable && x.GetComponentInChildren<UnityEngine.UI.Text>()?.text == label)
            .OrderBy(x => x.GetComponentsInParent<Transform>().Any(p => p.name == "dim") ? 1 : 0).LastOrDefault();
        if (b == null) return "not found";
        b.onClick.Invoke();
        return "clicked";
    }

    // Hộp xác nhận đang mở: chữ trong hộp (null = không có)
    public static string Asking() => typeof(Client).GetField("askYes", F).GetValue(C) == null ? "none" : (string)typeof(Client).GetField("askText", F).GetValue(C);

    // Giả lập bấm vào 1 công trình trên bàn (của người khác nếu có)
    public static string InspectOne()
    {
        var tags = Object.FindObjectsByType<DistrictTag>(FindObjectsSortMode.None);
        var me = (int?)(typeof(Client).GetField("game", F).GetValue(C) as JObject)?["me"] ?? -1;
        var tag = tags.FirstOrDefault(x => x.owner != me) ?? tags.FirstOrDefault();
        if (tag == null) return "no districts";
        Table.Picked(tag.card, tag.owner);
        return (string)tag.card["name"];
    }

    public static string Sheet(string s)
    {
        typeof(Client).GetField("sheet", F).SetValue(C, s == "" ? null : s);
        typeof(Client).GetMethod("Render", F).Invoke(C, null);
        return "ok";
    }
}
