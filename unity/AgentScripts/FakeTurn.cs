// Soi giao diện kỹ năng (không thuộc bản build): nạp trạng thái "tới lượt mình làm nhân vật key" rồi mở cửa sổ kỹ năng.
// Tham số: [key, picks...] — picks giả lập các bước đã chọn trước (vd. ["magistrate", 2, 3, 4] → tới bước chọn lệnh có chữ ký)
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static class FakeTurn
{
    static JObject D(int id, string color, int cost, string name) => new JObject { ["id"] = id, ["color"] = color, ["cost"] = cost, ["key"] = name, ["name"] = name, ["nameEn"] = name };

    public static string Show(string key, int p1 = -1, int p2 = -1, int p3 = -1)
    {
        var c = Object.FindAnyObjectByType<Client>();
        var t = typeof(Client);
        var f = BindingFlags.NonPublic | BindingFlags.Instance;
        string you = (string)t.GetField("id", f).GetValue(c);
        var names = new[] { "Người chơi", "Bot Arthur", "Bot Merlin", "Bot Elena" };
        var cities = new[] { new JArray(D(1, "yellow", 3, "Trang viên"), D(2, "blue", 2, "Nhà thờ")), new JArray(D(3, "red", 3, "Doanh trại"), D(4, "green", 2, "Khu chợ")),
            new JArray(D(5, "purple", 6, "Thư viện")), new JArray(D(6, "blue", 1, "Đền thờ"), D(7, "green", 4, "Hải cảng")) };
        var players = new JArray();
        for (int i = 0; i < 4; i++) players.Add(new JObject { ["id"] = i == 0 ? you : "b" + i, ["name"] = names[i], ["gold"] = 5 + i, ["handCount"] = 3, ["citySize"] = cities[i].Count, ["city"] = cities[i], ["chars"] = new JArray(), ["hasCrown"] = i == 2 });
        var cast = new JObject();
        string[] cn = { "Sát thủ", "Kẻ trộm", "Pháp sư", "Vua", "Giám mục", "Thương gia", "Kiến trúc sư", "Lãnh chúa" };
        for (int r = 1; r <= 8; r++) cast[r.ToString()] = new JObject { ["key"] = "k" + r, ["name"] = cn[r - 1], ["nameEn"] = cn[r - 1] };
        var hand = new JArray(D(10, "yellow", 5, "Cung điện"), D(11, "green", 1, "Quán rượu"), D(12, "red", 2, "Nhà ngục"), D(13, "purple", 6, "Trường phép thuật"));
        var costs = new JObject(); foreach (var h in hand) costs[(string)h["id"]] = new JObject { ["cost"] = h["cost"], ["why"] = null };
        var turn = new JObject { ["rank"] = 3, ["key"] = key, ["pi"] = 0, ["actionTaken"] = true, ["abilityUsed"] = false, ["incomeTaken"] = true, ["threat"] = false, ["keepLeft"] = 1, ["builds"] = 0, ["maxBuilds"] = 1 };
        if (key == "wizardPeek") turn["peek"] = new JObject { ["target"] = 1, ["cards"] = new JArray(D(20, "blue", 5, "Thánh đường"), D(21, "yellow", 4, "Lâu đài")) };
        var game = new JObject
        {
            ["phase"] = "turns", ["round"] = 2, ["target"] = 8, ["me"] = 0, ["actor"] = 0, ["players"] = players, ["hand"] = hand, ["costs"] = costs, ["cast"] = cast, ["log"] = new JArray(), ["turn"] = turn,
            ["targets"] = new JObject { ["ranks"] = new JArray(2, 3, 4, 5, 6, 7, 8), ["emperor"] = new JArray(1, 3), ["abbot"] = new JArray(3) },
            ["destroyable"] = new JArray(new JObject { ["target"] = 1, ["cardId"] = 3, ["cost"] = 2 }, new JObject { ["target"] = 3, ["cardId"] = 6, ["cost"] = 0 }),
            ["swappable"] = new JArray(new JObject { ["target"] = 1, ["cardId"] = 3, ["cost"] = 0, ["mine"] = new JArray(new JObject { ["cardId"] = 1, ["cost"] = 0 }, new JObject { ["cardId"] = 2, ["cost"] = 1 }) }),
        };
        var room = new JObject { ["code"] = "TEST", ["hostId"] = you, ["members"] = new JArray(), ["started"] = true };
        t.GetField("room", f).SetValue(c, "TEST");
        t.GetMethod("OnState", f).Invoke(c, new object[] { new JObject { ["you"] = you, ["room"] = room, ["game"] = game } });
        if (key != "wizardPeek")
        {
            t.GetField("skill", f).SetValue(c, key);
            var picks = (List<int>)t.GetField("picks", f).GetValue(c);
            picks.Clear();
            foreach (var p in new[] { p1, p2, p3 }) if (p >= 0) picks.Add(p);
            t.GetMethod("Render", f).Invoke(c, null);
        }
        return "ok";
    }
}
