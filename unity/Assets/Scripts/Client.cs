using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

// Bản thử giao diện Unity cho Citadels Online: nói chuyện với server có sẵn (Node hoặc Cloudflare) qua WebSocket.
// Server vẫn quyết định luật — client chỉ vẽ 'state' và gửi ý định { type, ... } (giống public/app.js).
// Không cần scene: tự dựng khi bấm Play. Giao diện vẽ lại toàn bộ mỗi lần trạng thái đổi.
[DefaultExecutionOrder(100)] // chạy sau Table để nhãn tên bám đúng vị trí camera mới
public class Client : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => new GameObject("Citadels").AddComponent<Client>();

    const string CODE_CHARS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    static readonly Regex CODE_RE = new Regex("^[A-HJ-NP-Z2-9]{4}$");
    static readonly string[] SKILLS = { "assassin", "thief", "witch", "emperor" }; // kỹ năng 1 mục tiêu có ở bản thử
    static bool En;
    static string T(string vi, string en) => En ? en : vi;

    readonly Net net = new Net();
    readonly string id = Guid.NewGuid().ToString("N");
    readonly List<(RectTransform label, int pi)> seats = new List<(RectTransform, int)>();
    Table table;
    Canvas canvas;
    RectTransform root;
    Text clock, toast;
    string server, nick, room, pendingEv, toastText = ""; // room: mã phòng đang ở (null = trang chủ)
    JObject roomInfo, game;
    float deadline = -1, nextPing, retryAt = -1, toastUntil;
    bool online, opened, skillOpen;

    float W => ((RectTransform)canvas.transform).rect.width;

    void Awake()
    {
        Application.runInBackground = true;
        Ui.Init();
        table = new GameObject("Table").AddComponent<Table>();
        canvas = Ui.MakeCanvas();
        nick = PlayerPrefs.GetString("citadels-name", "");
#if UNITY_WEBGL && !UNITY_EDITOR
        var u = new Uri(Application.absoluteURL); // bản build nằm ở /unity/ của chính server game
        server = (u.Scheme == "https" ? "wss://" : "ws://") + u.Authority;
#else
        server = "ws://localhost:3000";
#endif
        Render();
    }

    void Update()
    {
        while (net.TryRead(out var m)) OnMessage(m);
        float now = Time.unscaledTime;
        if (online && now > nextPing) { nextPing = now + 30; net.Send("ping"); }
        if (retryAt > 0 && now > retryAt) { retryAt = -1; Connect(room, "hello"); }
        if (clock) clock.text = deadline > 0 ? $"{Mathf.Max(0, Mathf.CeilToInt(deadline - now))}s" : "";
        if (toast) toast.transform.parent.gameObject.SetActive(now < toastUntil);
    }

    void LateUpdate()
    {
        float k = canvas.scaleFactor;
        foreach (var (label, pi) in seats)
        {
            if (!label || pi >= table.Anchors.Count) continue;
            var s = table.Cam.WorldToScreenPoint(table.Anchors[pi]);
            label.gameObject.SetActive(s.z > 0);
            // canvas Overlay: position = pixel trên màn; chừa thanh trên và hàng bài + khu của mình ở dưới
            label.position = new Vector3(Mathf.Clamp(s.x, 110 * k, Screen.width - 110 * k), Mathf.Clamp(s.y, 345 * k, Screen.height - 130 * k), 0);
        }
    }

    void OnDestroy() => net.Close();

    // ---------- kết nối ----------
    void Connect(string code, string ev)
    {
        room = code;
        pendingEv = ev;
        online = false;
        net.Connect($"{server.TrimEnd('/')}/ws?room={code}&id={id}");
    }

    void Leave()
    {
        if (online) { Emit("leave"); return; } // server trả state room = null → OnState đóng kết nối
        net.Close();
        room = null;
        retryAt = -1;
        Render();
    }

    void OnMessage(string m)
    {
        if (m == Net.OPEN)
        {
            online = opened = true;
            nextPing = Time.unscaledTime + 30;
            Emit(pendingEv, pendingEv == "hello" ? null : new JObject { ["name"] = nick });
            pendingEv = "hello"; // nối lại sau này chỉ cần chào
            return;
        }
        if (m == Net.CLOSED)
        {
            online = false;
            if (room == null) return;
            if (!opened) { room = null; Toast(T($"Không kết nối được tới {server}", $"Cannot reach {server}")); Render(); return; }
            retryAt = Time.unscaledTime + 2;
            Toast(T("Mất kết nối — đang nối lại…", "Connection lost — reconnecting…"));
            return;
        }
        if (m == "pong") return;
        JObject msg;
        try { msg = JObject.Parse(m); } catch (JsonException) { return; }
        var data = msg["data"] as JObject;
        switch ((string)msg["ev"])
        {
            case "state": OnState(data); break;
            case "errorMsg": Toast((string)data?[En ? "en" : "vi"]); break;
        }
    }

    void OnState(JObject data)
    {
        roomInfo = data?["room"] as JObject;
        game = data?["game"] as JObject;
        if (roomInfo == null && room != null)
        {
            // bị mời ra / tự rời / phòng không còn → về trang chủ
            net.Close();
            room = null;
            online = false;
            retryAt = -1;
        }
        var left = (int?)roomInfo?["deadlineIn"];
        deadline = left.HasValue ? Time.unscaledTime + left.Value / 1000f : -1;
        skillOpen = false;
        table.Sync(game);
        Render();
    }

    void Emit(string ev, JObject data = null) =>
        net.Send(new JObject { ["ev"] = ev, ["data"] = data ?? new JObject() }.ToString(Formatting.None));

    void Act(string type, string key = null, int val = 0)
    {
        var a = new JObject { ["type"] = type };
        if (key != null) a[key] = val;
        Emit("action", a);
    }

    void Toast(string s)
    {
        toastText = s ?? "";
        toastUntil = Time.unscaledTime + 3.5f;
        if (toast) toast.text = toastText;
    }

    // ---------- vẽ ----------
    void Render()
    {
        if (root) Destroy(root.gameObject);
        seats.Clear();
        root = Ui.Rect(canvas.transform, "screen").Fill();
        Ui.Vignette(root);
        if (room == null) Home();
        else if (roomInfo == null) Ui.Label(root, T("Đang kết nối…", "Connecting…"), 22, Ui.Cream);
        else if (game == null) Lobby();
        else Play();
        TopBar();
        var box = Ui.Box(root, new Color(0.5f, 0.12f, 0.08f, 0.95f)).At(0.5f, 1, 0, -74, 520, 44);
        toast = Ui.Label(box, toastText, 16, Color.white);
        box.gameObject.SetActive(Time.unscaledTime < toastUntil);
    }

    void Home()
    {
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, 0, 420, 420);
        var col = Ui.Column(p, 14, 28);
        Ui.Label(col, "Citadels", 44, Ui.Gold, true).Size(360, 60);
        Ui.Label(col, T("Bản thử giao diện Unity", "Unity UI prototype"), 16, Ui.Muted).Size(360, 22);
        var nameIn = Ui.TextInput(col, T("Tên của bạn", "Your name"), nick).Size(360, 48);
        var serverIn = Ui.TextInput(col, "ws://…", server).Size(360, 48);
        var codeIn = Ui.TextInput(col, T("Mã phòng (4 ký tự)", "Room code (4 letters)"), "").Size(360, 48);
        var row = Ui.Row(col, 12).Size(360, 50);
        void Remember()
        {
            nick = nameIn.text.Trim();
            server = serverIn.text.Trim();
            PlayerPrefs.SetString("citadels-name", nick);
        }
        Ui.Btn(row, T("Tạo phòng", "Create room"), () =>
        {
            Remember();
            opened = false;
            Connect(new string(Enumerable.Range(0, 4).Select(_ => CODE_CHARS[UnityEngine.Random.Range(0, CODE_CHARS.Length)]).ToArray()), "create");
            Render();
        }).Size(174, 50);
        Ui.Btn(row, T("Vào phòng", "Join"), () =>
        {
            var code = codeIn.text.Trim().ToUpperInvariant();
            if (!CODE_RE.IsMatch(code)) { Toast(T("Mã phòng gồm 4 ký tự", "Room codes have 4 characters")); return; }
            Remember();
            opened = false;
            Connect(code, "join");
            Render();
        }, Ui.Cream).Size(174, 50);
    }

    void Lobby()
    {
        string host = (string)roomInfo["hostId"];
        var members = (JArray)roomInfo["members"];
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, 0, 440, 150 + members.Count * 44);
        var col = Ui.Column(p, 8, 22);
        Ui.Label(col, T("Mã phòng ", "Room code ") + $"<color=#ffd987><b>{room}</b></color>", 24, Ui.Cream).Size(380, 40);
        foreach (var m in members)
        {
            string tag = (bool?)m["isBot"] == true ? " · bot" : (string)m["id"] == host ? T(" · chủ phòng", " · host") : "";
            Ui.Label(col, Esc((string)m["name"]) + $"<color=#a89c86>{tag}</color>", 19, Ui.Cream, false, TextAnchor.MiddleLeft).Size(380, 36);
        }
        var row = Ui.Row(col, 12).Size(380, 48);
        if (host == id)
        {
            Ui.Btn(row, "+ Bot", () => Emit("addBot"), Ui.Cream).Size(120, 46);
            Ui.Btn(row, T("Bắt đầu", "Start"), () => Emit("start")).Size(150, 46);
        }
        else Ui.Label(row, T("Chờ chủ phòng bắt đầu…", "Waiting for the host…"), 16, Ui.Muted).Size(270, 46);
    }

    void Play()
    {
        int me = (int?)game["me"] ?? -1;
        var players = (JArray)game["players"];
        var turn = game["turn"] as JObject;
        bool mine = turn != null && (int?)turn["pi"] == me;
        // Nhãn quanh bàn cho người khác; thông tin của mình nằm ở khu dưới
        for (int i = 0; i < players.Count; i++) if (i != me) seats.Add((Seat(players[i], i), i));
        if (me >= 0)
        {
            var dock = Ui.Box(root, Ui.Panel).At(0, 0, 16, 262, 320, 70);
            Ui.Label(dock, $"{Crown(players[me])}<b>{Esc((string)players[me]["name"])}</b>  {Chars(players[me])}\n{Stats(players[me])}", 15, Ui.Cream, false, TextAnchor.MiddleLeft)
                .rectTransform.Fill(14, 6, 10, 6);
        }
        Hand(mine);
        if ((string)game["phase"] == "ended") Results();
        else if (game["draft"]?["options"] is JArray opts) Picker(opts);
        else if (mine) TurnBar(turn);
    }

    RectTransform Seat(JToken p, int i)
    {
        bool acting = (int?)game["actor"] == i;
        var r = Ui.Box(root, acting ? new Color(0.45f, 0.33f, 0.1f, 0.95f) : Ui.Panel).At(0.5f, 0.5f, 0, 0, 200, 64);
        r.anchorMin = r.anchorMax = Vector2.zero; // vị trí đặt theo pixel trong LateUpdate
        Ui.Label(r, $"{Crown(p)}<b>{Esc((string)p["name"])}</b> {Chars(p)}\n{Stats(p)}", 13, Ui.Cream).rectTransform.Fill(8, 4, 8, 4);
        return r;
    }

    // Hàng bài dạng quạt ở mép dưới; tới lượt mình: chạm lá xây được để xây
    void Hand(bool mine)
    {
        var hand = (JArray)game["hand"];
        var costs = game["costs"] as JObject;
        int n = hand.Count;
        var area = Ui.Rect(root, "hand").At(0.5f, 0, 0, 12, 0, 160);
        float step = n > 1 ? Mathf.Clamp((W - 152) / (n - 1), 30, 120) : 0;
        for (int i = 0; i < n; i++)
        {
            var c = hand[i];
            int cid = (int)c["id"];
            bool can = mine && costs?[cid.ToString()] is JObject info && info["why"]?.Type == JTokenType.Null;
            float off = i - (n - 1) / 2f;
            var card = Ui.Card(area, Name(c), (int?)c["cost"] ?? 0, (string)c["color"], Desc(c), can ? () => Act("build", "cardId", cid) : (Action)null, Table.Art(c));
            card.At(0.5f, 0, off * step, -off * off * 1.5f, 112, 160);
            card.localRotation = Quaternion.Euler(0, 0, -off * 2.5f);
            if (mine && !can) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.55f;
        }
    }

    void TurnBar(JObject t)
    {
        if (t["drawn"] is JArray drawn && drawn.Count > 0)
        {
            var g = Popup(T($"Chọn {t["keepLeft"]} lá giữ lại", $"Keep {t["keepLeft"]} card(s)"), drawn.Count, 112, 160);
            foreach (var c in drawn)
            {
                int cid = (int)c["id"];
                Ui.Card(g, Name(c), (int?)c["cost"] ?? 0, (string)c["color"], Desc(c), () => Act("keepCard", "cardId", cid), Table.Art(c));
            }
            return;
        }
        string key = (string)t["key"];
        bool acted = (bool?)t["actionTaken"] == true;
        var bar = Ui.Bar(root).At(0.5f, 0, 0, 186, 0, 64);
        Ui.Label(bar, acted ? T("Chạm lá bài để xây", "Tap a card to build") : T("Nhận tài nguyên:", "Gather resources:"), 15, Ui.Muted).Size(170, 48);
        if (!acted)
        {
            Ui.Btn(bar, T("+2 vàng", "+2 gold"), () => Act("takeGold")).Size(120, 48);
            Ui.Btn(bar, T("Rút bài", "Draw cards"), () => Act("drawCards"), Ui.Cream).Size(130, 48);
        }
        if ((bool?)t["threat"] == true)
        {
            Ui.Btn(bar, T("Trả nửa vàng", "Pay half"), () => Emit("action", new JObject { ["type"] = "threat", ["pay"] = true })).Size(150, 48);
            Ui.Btn(bar, T("Từ chối", "Refuse"), () => Emit("action", new JObject { ["type"] = "threat", ["pay"] = false }), Ui.Cream).Size(110, 48);
        }
        var ch = game["cast"]?[t["rank"]?.ToString() ?? ""] as JObject;
        if (ch?["color"]?.Type == JTokenType.String && (bool?)t["incomeTaken"] != true)
            Ui.Btn(bar, T("Thu thuế", "Taxes"), () => Act("income"), Ui.District((string)ch["color"]), Color.white).Size(120, 48);
        if (SKILLS.Contains(key) && (bool?)t["abilityUsed"] != true)
            Ui.Btn(bar, T("Kỹ năng", "Ability"), () => { skillOpen = true; Render(); }, Ui.Danger, Color.white).Size(120, 48);
        Ui.Btn(bar, T("Kết thúc lượt", "End turn"), () => Act("endTurn"), Ui.FieldBg, Ui.Cream).Size(150, 48).interactable = acted;
        if (skillOpen) Skill(key);
    }

    // Kỹ năng nhắm 1 nhân vật (Sát thủ, Kẻ trộm, Phù thủy) hoặc 1 người (Hoàng đế trao vương miện)
    void Skill(string key)
    {
        var tg = game["targets"] as JObject;
        var opts = new List<(string label, int val)>();
        if (key == "emperor") foreach (var pi in tg?["emperor"] ?? new JArray()) opts.Add((Esc((string)game["players"][(int)pi]["name"]), (int)pi));
        else foreach (var r in tg?["ranks"] ?? new JArray()) opts.Add((CharName((int)r), (int)r));
        string title = key switch
        {
            "assassin" => T("Ám sát nhân vật nào?", "Murder which character?"),
            "thief" => T("Trộm nhân vật nào?", "Rob which character?"),
            "witch" => T("Yểm bùa nhân vật nào?", "Bewitch which character?"),
            _ => T("Trao vương miện cho ai?", "Give the crown to whom?"),
        };
        var g = Popup(title, opts.Count + 1, 160, 52);
        foreach (var (label, val) in opts) Ui.Btn(g, label, () => Act("ability", "target", val), Ui.Danger, Color.white, 15);
        Ui.Btn(g, T("Đóng", "Close"), () => { skillOpen = false; Render(); }, Ui.FieldBg, Ui.Cream, 15);
    }

    void Picker(JArray opts)
    {
        bool discard = (bool?)game["draft"]["awaitingDiscard"] == true;
        var g = Popup(discard ? T("Chọn 1 nhân vật để bỏ úp", "Discard a character face down") : T("Chọn nhân vật của bạn", "Choose your character"), opts.Count, 140, 200);
        foreach (var o in opts)
        {
            int r = (int)o;
            var c = game["cast"]?[r.ToString()] as JObject;
            Ui.Card(g, c == null ? "?" : (string)c[En ? "nameEn" : "name"], r, (string)c?["color"], c == null ? "" : (string)c[En ? "descEn" : "desc"], () => Act("pick", "rank", r));
        }
    }

    void Results()
    {
        var res = game["results"] as JArray;
        if (res == null) return;
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, 40, 420, 130 + res.Count * 38);
        var col = Ui.Column(p, 6, 20);
        Ui.Label(col, T("Kết thúc ván", "Game over"), 26, Ui.GoldHi, true).Size(380, 40);
        for (int i = 0; i < res.Count; i++)
            Ui.Label(col, $"{i + 1}. {Esc((string)res[i]["name"])}  <color=#ffd987><b>{res[i]["total"]}</b></color> {T("điểm", "pts")}", 19, Ui.Cream, false, TextAnchor.MiddleLeft).Size(360, 32);
        if ((string)roomInfo["hostId"] == id) Ui.Btn(col, T("Về phòng chờ", "Back to lobby"), () => Emit("backToLobby")).Size(200, 46);
    }

    // Cửa sổ giữa màn: tiêu đề + lưới n ô (tự xuống hàng theo bề ngang màn)
    RectTransform Popup(string title, int n, float cw, float ch)
    {
        int cols = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(W - 24, 1000) - 20) / (cw + 12)), 1, Mathf.Max(n, 1));
        int rows = Mathf.CeilToInt(n / (float)cols);
        float w = cols * (cw + 12) + 20;
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, 60, Mathf.Max(w, 320), rows * (ch + 12) + 66);
        Ui.Label(p, title, 21, Ui.GoldHi, true).rectTransform.At(0.5f, 1, 0, -12, Mathf.Max(w, 320) - 20, 36);
        return Ui.Grid(p, cw, ch, cols).Fill(16, 16, 16, 58);
    }

    void TopBar()
    {
        var right = Ui.Bar(root).At(1, 1, -12, -12, 0, 52);
        clock = Ui.Label(right, "", 18, Ui.GoldHi, true).Size(56, 40);
        Ui.Btn(right, En ? "VI" : "EN", () => { En = !En; Render(); }, Ui.FieldBg, Ui.Cream).Size(56, 40);
        if (room != null) Ui.Btn(right, T("Rời", "Leave"), Leave, Ui.FieldBg, Ui.Cream).Size(70, 40);
        if (game == null) return;
        var info = Ui.Box(root, Ui.Panel).At(0, 1, 12, -12, Mathf.Min(460, W - 250), 100);
        Ui.Label(info, $"<b>{Status()}</b>\n<size=13><color=#c8bca6>{LogTail(3)}</color></size>", 16, Ui.Cream, false, TextAnchor.UpperLeft).rectTransform.Fill(14, 8, 12, 8);
    }

    // ---------- chữ ----------
    string Status()
    {
        var players = (JArray)game["players"];
        int actor = (int?)game["actor"] ?? -1;
        bool me = actor >= 0 && actor == (int?)game["me"];
        string who = actor >= 0 && actor < players.Count ? Esc((string)players[actor]["name"]) : "";
        string round = T($"Vòng {game["round"]}", $"Round {game["round"]}");
        switch ((string)game["phase"])
        {
            case "ended": return T("Kết thúc ván", "Game over");
            case "draft":
                return $"{round} · " + (me ? T("Bạn đang chọn nhân vật", "You are choosing a character") : T($"{who} đang chọn nhân vật", $"{who} is choosing a character"));
            default:
                var t = game["turn"] as JObject;
                return t == null ? round : $"{round} · {CharName((int)t["rank"])} — " + (me ? T("lượt của bạn", "your turn") : who);
        }
    }

    string LogTail(int k)
    {
        if (!(game["log"] is JArray log)) return "";
        return string.Join("\n", log.Skip(Math.Max(0, log.Count - k)).Select(l => Md(Esc((string)l[En ? "en" : "text"] ?? (string)l["text"]))));
    }

    string CharName(int r)
    {
        var c = game["cast"]?[r.ToString()] as JObject;
        string n = c == null ? "?" : (string)c[En ? "nameEn" : "name"];
        return $"{r}·{n}";
    }

    string Chars(JToken p) => string.Join(" ", (p["chars"] ?? new JArray()).Select(r => $"<color=#ffd987>{CharName((int)r)}</color>"));
    string Stats(JToken p) => $"<color=#ffd987>{p["gold"]}</color> {T("vàng", "gold")} · {p["handCount"]} {T("bài", "cards")} · {p["citySize"]}/{game["target"]} {T("công trình", "districts")}";
    string Crown(JToken p) => (bool?)p["hasCrown"] == true ? $"<color=#ffd987>[{T("Vương miện", "Crown")}]</color> " : "";
    string Name(JToken c) => (string)c[En ? "nameEn" : "name"];
    string Desc(JToken c) => (string)c[En ? "descEn" : "desc"] ?? ((string)c["color"] switch
    {
        "yellow" => T("Quý tộc", "Noble"), "blue" => T("Tôn giáo", "Religious"), "green" => T("Thương mại", "Trade"),
        "red" => T("Quân sự", "Military"), _ => T("Đặc biệt", "Unique"),
    });

    // Tên người chơi là dữ liệu không tin cậy: chặn thẻ rich text (<size>, <color>…)
    static string Esc(string s) => (s ?? "").Replace("<", "‹");
    static string Md(string s) => Regex.Replace(s, @"\*\*(.+?)\*\*", "<b>$1</b>");
}
