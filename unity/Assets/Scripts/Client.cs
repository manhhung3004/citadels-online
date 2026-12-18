using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

// Client Unity cho Citadels Online: nói chuyện với server có sẵn (Node hoặc Cloudflare) qua WebSocket.
// Server vẫn quyết định luật — client chỉ vẽ 'state' và gửi ý định { type, ... } (giống public/app.js).
// Không cần scene: tự dựng khi bấm Play. Giao diện vẽ lại toàn bộ mỗi lần trạng thái đổi.
[DefaultExecutionOrder(100)] // chạy sau Table để nhãn tên bám đúng vị trí camera mới
public class Client : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => new GameObject("Citadels").AddComponent<Client>();

    const string CODE_CHARS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    static readonly Regex CODE_RE = new Regex("^[A-HJ-NP-Z2-9]{4}$");
    // Nhân vật có kỹ năng phải bấm (còn lại là kỹ năng tự động: thu thuế, vương miện, rút thêm bài…)
    static readonly HashSet<string> ACTIVE = new HashSet<string> { "assassin", "witch", "magistrate", "thief", "spy", "blackmailer", "magician",
        "wizard", "seer", "emperor", "abbot", "navigator", "scholar", "warlord", "marshal", "diplomat", "artist" };
    static readonly string[] COLORS = { "yellow", "blue", "green", "red", "purple" };
    // Hình đại diện: đầu thú Kenney Animal Pack Redux (CC0, Resources/Avatars) — khác hẳn icon nhân vật để không nhìn nhầm. Server nhận đúng danh sách này
    static readonly string[] AVATARS = { "bear", "chick", "chicken", "cow", "crocodile", "dog", "duck", "frog", "giraffe", "gorilla", "hippo", "horse",
        "monkey", "narwhal", "owl", "panda", "parrot", "penguin", "pig", "rabbit", "rhino", "sloth", "walrus", "zebra" };
    static bool En;
    static string T(string vi, string en) => En ? en : vi;
    // Đọc JToken con an toàn (trả null nếu container không phải JObject)
    static JToken GetVal(JToken container, string key) => container is JObject o ? o[key] : null;
    // Đọc string an toàn từ JToken
    static string Str(JToken tok, string key)
    {
        var v = GetVal(tok, key);
        return v == null || v.Type == JTokenType.Null ? null : v is JValue jv ? jv.Value?.ToString() : v.ToString();
    }
    // Đọc bool? an toàn từ JToken
    static bool? Bool(JToken tok, string key)
    {
        var v = GetVal(tok, key);
        return v is JValue jv && jv.Type == JTokenType.Boolean ? (bool?)jv : null;
    }
    // Đọc int? an toàn từ JToken (JSON integer là Int64 trong Newtonsoft.Json)
    static int? GetInt(JToken container, string key)
    {
        var v = GetVal(container, key);
        return v is JValue jv && jv.Type == JTokenType.Integer ? (int?)(int)jv : null;
    }

    readonly Net net = new Net();
    string id; // id người chơi cố định trên máy này (PlayerPrefs): F5 / mở lại trang vẫn là người đó → vào lại đúng bàn
    readonly List<(RectTransform label, int pi)> seats = new List<(RectTransform, int)>();
    Table table;
    Canvas canvas;
    RectTransform root;
    Text clock, toast;
    string server, nick, avatar, room, pendingEv, toastText = ""; // room: mã phòng đang ở (null = trang chủ)
    JObject roomInfo, game;
    float deadline = -1, nextPing, retryAt = -1, toastUntil;
    bool online, opened, wizBuild;
    string skill, skillTurn, spiedTurn; // cửa sổ kỹ năng đang mở (key nhân vật, "redraw", "lab"); đổi lượt thì đóng
    readonly List<int> picks = new List<int>(); // lựa chọn ở các bước trước của cửa sổ kỹ năng
    RectTransform popBar; // hàng nút dưới đáy cửa sổ Popup(…, bar: true)
    string sheet; // bảng bên phải: "log" | "chat" | "city<số ghế>" | null
    string logGameId; // ghép các dòng nhật ký cũ hơn 80 dòng theo gameId
    readonly List<JToken> logs = new List<JToken>();
    readonly HashSet<int> logIds = new HashSet<int>();
    bool logImportant; // lọc nhật ký chỉ hiện sự kiện quan trọng
    double chatSeenAt; // mốc tin chat cuối đã đọc (đếm tin mới trên nút Chat)
    RectTransform chatBox; // ô gõ chat: tạo 1 lần, không vẽ lại theo state (đang gõ không mất chữ)
    InputField chatIn;
    JToken inspect; // công trình đang soi (bấm nhà trên bàn)
    int inspectOwner;
    RectTransform tip; // tên công trình khi rê chuột lên nhà (máy tính)
    Text tipText;
    readonly HashSet<int> handSeen = new HashSet<int>(); // lá đã có trên tay ở lần vẽ trước (lá mới thì bay vào)
    float dockW = 260; // bề rộng ô thông tin của mình (đổi theo số huy hiệu nhân vật) — hàng bài tránh ra
    string askText, askYesText; // hộp xác nhận đang mở (rời bàn, kết thúc lượt khi còn quyền chưa dùng)
    Action askYes;
    bool askTurn; // hộp gắn với lượt hiện tại: sang lượt khác thì tự đóng
    int lastTick; // số giây đồng hồ lần trước (tích tắc chỉ kêu khi đổi giây)
    bool myMove; // lần state trước đang tới mình hành động (chọn nhân vật / lượt)
    // Hiệu ứng hiện ra chỉ chạy lần đầu (giao diện vẽ lại cả khi có tin chat): cửa sổ chọn theo tiêu đề, thanh lượt theo lượt
    string popShown, popNow, barShown, barNow;
    bool askPop;
    // Biểu cảm nhanh: bảng chọn đang mở; khung để bong bóng bám theo (ô của mình, hàng phòng chờ — dựng lại mỗi lần vẽ)
    bool emotePick;
    // Bàn có mật khẩu: mã bàn đang định vào + mật khẩu gửi kèm "join"; needPass = hiện ô mật khẩu ở trang đầu
    string joinCode, joinPass = "";
    string draftCode = "", draftPass = "", draftLobbyPass = "";
    bool needPass, joinSpectate;
    int payCard; // lá đang chọn cách trả (Giàn giáo / Nghĩa trang / Hang trộm)
    // Link mời: mã phòng đọc từ ?room= lúc mở trang (đọc 1 lần rồi xoá khỏi thanh địa chỉ); khung mời trong phòng chờ + mã QR
    string invited, qrFor;
    bool inviteOpen;
    Texture2D qrTex;
    RectTransform dock;
    readonly Dictionary<string, RectTransform> memberRows = new Dictionary<string, RectTransform>();
    static readonly Vector3[] corners = new Vector3[4];
    // Thoại: viền xanh trên nhãn ghế / ô của mình khi người đó đang nói (bật / tắt mỗi khung hình, không vẽ lại)
    readonly List<(Outline o, string id, bool speaking)> speakers = new List<(Outline, string, bool)>();
    RectTransform vignette;

    // Cỡ canvas tính thẳng từ màn + CanvasScaler (khớp 0,5) — rect của canvas chỉ đổi khi vẽ khung (web vẽ thưa lúc đứng yên)
    // nên lần dựng đầu / ngay sau xoay máy đọc rect sẽ ra cỡ cũ
    Vector2 size;
    float W => size.x;
    float H => size.y;

    // Màn nhỏ (điện thoại: cạnh ngắn < 560 px CSS): giao diện to ~1,6 lần (CanvasScaler 450×800 / 800×450 thay cho 1280×720)
    // để nút ≥ 40 px; màn dọc xếp lại: ô của mình lên trên, thanh lượt 2 cột, các nút phụ gom vào Menu
    static bool Compact;
    bool Portrait => Compact && H > W;
    Vector2Int screen;
    bool refit, menu;
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern float CitadelsDpr();
#else
    static float CitadelsDpr() => 1;
#endif

    void Fit()
    {
        screen = new Vector2Int(Screen.width, Screen.height);
        Compact = Mathf.Min(Screen.width, Screen.height) / CitadelsDpr() < 560;
        var r = !Compact ? new Vector2(1280, 720) : Screen.height > Screen.width ? new Vector2(450, 800) : new Vector2(800, 450);
        canvas.GetComponent<CanvasScaler>().referenceResolution = r;
        size = new Vector2(Screen.width, Screen.height) / Mathf.Sqrt(Screen.width / r.x * Screen.height / r.y);
        Table.Low = Compact && Screen.width > Screen.height;
        refit = true; // vẽ lại theo cỡ mới
    }

    void Awake()
    {
        Application.runInBackground = true;
        Ui.Init();
        table = new GameObject("Table").AddComponent<Table>();
        Table.Picked = (card, owner) => { inspect = card; inspectOwner = owner; Render(); }; // bấm chỗ trống: đóng
        canvas = Ui.MakeCanvas();
        Anim.Hud = canvas;
        vignette = Ui.Vignette(canvas.transform);
        vignette.SetAsFirstSibling();
        Fit();
        nick = PlayerPrefs.GetString("citadels-name", "");
        id = PlayerPrefs.GetString("citadels-id", "");
        if (id.Length != 32) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("citadels-id", id); }
        avatar = PlayerPrefs.GetString("citadels-avatar", "");
        if (Array.IndexOf(AVATARS, avatar) < 0) avatar = AVATARS[UnityEngine.Random.Range(0, AVATARS.Length)]; // chưa chọn / còn lưu icon nhân vật kiểu cũ
        En = PlayerPrefs.GetInt("citadels-en", 0) == 1;
        invited = Invite.RoomFromUrl();
        Invite.ClearUrl();
#if UNITY_WEBGL && !UNITY_EDITOR
        var u = new Uri(Application.absoluteURL); // bản build nằm ở /unity/ của chính server game
        server = (u.Scheme == "https" ? "wss://" : "ws://") + u.Authority;
#else
        server = "ws://localhost:3000";
#endif
        string last = PlayerPrefs.GetString("citadels-room", "");
        if (invited != null && nick != "") { opened = false; Connect(invited, "join"); invited = null; }
        else if (invited == null && CODE_RE.IsMatch(last)) { opened = false; Connect(last, "hello"); } // F5 / mở lại trang: vào lại bàn đang ngồi
        Render();
    }

    void Update()
    {
        if (Input.touchCount > 0) Hover.Touched = true;
        if (refit) { refit = false; Render(); }
        // xoay máy / đổi cỡ cửa sổ; đang gõ thì thôi (bàn phím ảo làm màn co lại — dựng lại sẽ mất ô đang gõ)
        var sel = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
        bool typing = sel && sel.GetComponent<InputField>() is InputField f && f.isFocused;
        if ((Screen.width != screen.x || Screen.height != screen.y) && !typing) Fit();
        while (net.TryRead(out var m)) OnMessage(m);
        if (Voice.Poll()) { if (Voice.Error != null) Toast(Voice.ErrorText(En)); Render(); } // bật / tắt / lỗi micro
        float now = Time.unscaledTime;
        if (online && now > nextPing) { nextPing = now + 30; net.Send("ping"); }
        if (retryAt > 0 && now > retryAt) { retryAt = -1; Connect(room, "hello"); }
        if (clock)
        {
            int left = Mathf.Max(0, Mathf.CeilToInt(deadline - now));
            if (left != lastTick)
            {
                clock.text = $"{left}s";
                clock.color = left <= 10 ? Ui.Hex("#ff6b5a") : Ui.GoldHi;
            }
            // đồng hồ chỉ có khi tới mình (xem TopBar): 10 giây cuối tích tắc mỗi giây
            if (left > 0 && left <= 10 && left != lastTick) Sfx.Play("tick");
            lastTick = left;
        }
        if (toast) toast.transform.parent.gameObject.SetActive(now < toastUntil);
    }

    void LateUpdate()
    {
        float k = canvas.scaleFactor;
        for (int i = 0; i < speakers.Count; i++)
        {
            var (o, sid, oldSpeaking) = speakers[i];
            if (!o) continue;
            bool speaking = Voice.On && Voice.IsSpeaking(sid);
            if (speaking != oldSpeaking)
            {
                o.enabled = speaking;
                speakers[i] = (o, sid, speaking);
            }
        }
        foreach (var (label, pi) in seats)
        {
            if (!label || pi >= table.Anchors.Count) continue;
            var s = table.Cam.WorldToScreenPoint(table.Anchors[pi]);
            bool visible = s.z > 0;
            if (label.gameObject.activeSelf != visible) label.gameObject.SetActive(visible);
            // canvas Overlay: position = pixel trên màn; chừa thanh trên và hàng bài + khu của mình ở dưới
            float hw = (label.rect.width * label.localScale.x / 2 + 6) * k; // nửa bề rộng nhãn (có huy hiệu thì rộng hơn) + lề: không bị cắt ở mép màn
            var position = new Vector3(Mathf.Clamp(s.x, hw, Screen.width - hw), Mathf.Clamp(s.y, (Portrait ? 240 : 200) * k, Screen.height - (Portrait ? 196 : 80) * k), 0);
            if ((label.position - position).sqrMagnitude > 0.0625f) label.position = position;
        }
        // Rê chuột lên nhà (máy tính, không có cảm ứng): hộp nhỏ ghi tên · giá · chủ, đi theo chuột
        var hv = Hover.Touched || game == null ? null : table.Hover;
        if (hv != null && !tip)
        {
            tip = Ui.Box(canvas.transform, new Color(0.07f, 0.05f, 0.04f, 0.92f));
            tip.anchorMin = tip.anchorMax = Vector2.zero;
            tip.pivot = new Vector2(0, 0);
            tipText = Ui.Label(tip, "", 14, Ui.Cream, false, TextAnchor.MiddleLeft);
            tipText.rectTransform.Fill(10, 4, 10, 4);
            tipText.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
        if (tip)
        {
            tip.gameObject.SetActive(hv != null);
            if (hv != null)
            {
                tipText.text = $"<b>{Name(hv)}</b> · {hv["cost"]} {T("vàng", "gold")} · {PName(table.HoverOwner)}";
                tip.sizeDelta = new Vector2(tipText.preferredWidth + 22, 30);
                tip.position = Input.mousePosition + new Vector3(16, 12) * k;
                tip.SetAsLastSibling();
            }
        }
    }

    void OnDestroy() => net.Close();

    // ---------- kết nối ----------
    void Connect(string code, string ev)
    {
        room = code;
        PlayerPrefs.SetString("citadels-room", code);
        pendingEv = ev;
        online = false;
        net.Connect($"{server.TrimEnd('/')}/ws?room={code}&id={id}");
    }

    void Leave()
    {
        if (online) { Emit("leave"); return; } // server trả state room = null → OnState đóng kết nối
        net.Close();
        room = null;
        PlayerPrefs.DeleteKey("citadels-room");
        retryAt = -1;
        Render();
    }

    void OnMessage(string m)
    {
        if (m == Net.OPEN)
        {
            online = opened = true;
            nextPing = Time.unscaledTime + 30;
            Emit(pendingEv, pendingEv == "hello" ? null : new JObject { ["name"] = nick, ["avatar"] = avatar, ["password"] = joinPass, ["spectate"] = joinSpectate });
            joinSpectate = false;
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
            case "errorMsg":
                Toast((string)data?[En ? "en" : "vi"]);
                Sfx.Play("error");
                if ((string)data?["vi"] == "Sai mật khẩu") needPass = true; // trang đầu hiện ô mật khẩu, giữ sẵn mã bàn
                break;
            case "emote": OnEmote((string)data?["id"], (string)data?["key"]); break;
            case "voice:peers": case "voice:signal": Voice.Handle(m); break; // tín hiệu WebRTC: chuyển nguyên văn cho jslib
        }
    }

    void OnState(JObject data)
    {
        roomInfo = data?["room"] as JObject;
        if (roomInfo != null) { needPass = false; joinCode = null; } // đã vào bàn
        Voice.Sync(roomInfo?["members"]); // dọn kết nối tới người đã rời thoại; nối lại server thì tự vào lại thoại
        var prev = game;
        game = data?["game"] as JObject;
        Announce(prev, game);
        if (roomInfo == null && room != null)
        {
            // bị mời ra / tự rời / phòng không còn → về trang chủ
            net.Close();
            joinCode = room; // bị từ chối (sai mật khẩu…) → trang đầu điền sẵn mã để thử lại
            room = null;
            PlayerPrefs.DeleteKey("citadels-room"); // rời / bị mời ra / bàn không còn: F5 không vào lại nữa
            online = false;
            retryAt = -1;
            sheet = null;
            emotePick = false;
            inviteOpen = false;
        }
        var left = (int?)roomInfo?["deadlineIn"];
        deadline = left.HasValue ? Time.unscaledTime + left.Value / 1000f : -1;
        // Sang lượt khác → đóng cửa sổ kỹ năng (tin khác trong lượt, như chat, không làm mất lựa chọn đang dở)
        var tt = game?["turn"] as JObject;
        string turnId = tt == null ? null : $"{game["round"]}|{tt["rank"]}|{tt["pi"]}";
        if (turnId != skillTurn)
        {
            skillTurn = turnId;
            skill = null;
            picks.Clear();
            wizBuild = false;
            if (askTurn) askYes = null;
        }
        // Gián điệp vừa soi bài: tự mở cửa sổ xem bài đối thủ 1 lần trong lượt
        if (tt?["spied"] is JObject && turnId != spiedTurn) { spiedTurn = turnId; skill = "spied"; }
        if (tt?["spied"] == null) spiedTurn = null;
        if (roomInfo == null) askYes = null;
        // Màn dọc: bảng bên phải che thanh lượt / cửa sổ chọn nhân vật → vừa tới mình thì đóng bảng
        bool move = game != null && (int?)game["actor"] == (int?)game["me"];
        if (move && !myMove && Screen.height > Screen.width) sheet = null;
        myMove = move;
        if (game == null) { handSeen.Clear(); logs.Clear(); logIds.Clear(); logGameId = null; } // ván sau đánh số lá lại từ đầu: lá chia đầu ván vẫn phải bay vào tay
        else
        {
            string gid = (string)game["gameId"];
            if (gid != logGameId) { logGameId = gid; logs.Clear(); logIds.Clear(); }
            foreach (var l in game["log"] as JArray ?? new JArray())
                if (logIds.Add((int?)l["id"] ?? -1)) logs.Add(l);
        }
        table.Sync(game);
        // Kết thúc ván: bục vinh danh 3 người đứng đầu (bảng avatar đầu thú); Chơi lại: về phòng chờ xong thì bắt đầu luôn
        if ((string)game?["phase"] == "ended" && game["results"] is JArray res)
            table.Podium(res.Take(3).Select(r => { var av = AvatarOf(game["players"][(int)r["pi"]]); return (av, Face(av)); }).ToList());
        if (restart && game == null && roomInfo != null)
        {
            restart = false;
            if ((string)roomInfo["hostId"] == id) Emit("start");
        }
        Render();
    }

    // Chữ thông báo lớn khi có mốc mới: vòng mới, nhân vật được gọi (lượt của mình nổi bật), kết thúc ván
    void Announce(JObject a, JObject b)
    {
        if (b == null) return;
        string phase = (string)b["phase"];
        if (phase == "ended")
        {
            if ((string)a?["phase"] != "ended" && b["results"] is JArray res && res.Count > 0)
            {
                Sfx.Play("win");
                Anim.Banner(canvas, T("Kết thúc ván", "Game over"), T($"{Esc((string)res[0]["name"])} thắng với {res[0]["total"]} điểm", $"{Esc((string)res[0]["name"])} wins with {res[0]["total"]} points"), Ui.GoldHi);
            }
            return;
        }
        int round = (int?)b["round"] ?? 0;
        if (a == null || (int?)a["round"] != round)
        {
            Sfx.Play("round");
            Anim.Banner(canvas, T($"Vòng {round}", $"Round {round}"), T("Chọn nhân vật", "Choose characters"), Ui.GoldHi);
            return;
        }
        // Sát thủ / Kẻ trộm / Phù thuỷ vừa chọn mục tiêu (server công khai số đó): chữ lớn kèm huy hiệu người ra tay
        foreach (var (field, vi, en, by, rk, snd) in new[] { ("killed", "Bị ám sát", "Assassinated", "assassin", 1, "destroy"),
            ("robbed", "Bị trộm", "Robbed", "thief", 2, "coin"), ("bewitched", "Bị yểm bùa", "Bewitched", "witch", 1, "crown") })
            if (b[field]?.Type == JTokenType.Integer && !JToken.DeepEquals(a[field], b[field]))
            {
                Sfx.Play(snd);
                Anim.Banner(canvas, T(vi, en), CharName((int)b[field]), field == "robbed" ? Ui.GoldHi : Ui.Danger, Icon(by), Table.Robe(rk));
                return;
            }
        var ta = a["turn"] as JObject;
        var tb = b["turn"] as JObject;
        if (tb == null || (ta != null && (int?)ta["rank"] == (int?)tb["rank"])) return;
        bool mine = (int?)tb["pi"] == (int?)b["me"];
        int rank = (int)tb["rank"];
        if (mine) Sfx.Play("turn");
        else if (sheet != null) return; // đang mở bảng bên phải: chữ lớn lượt người khác đè lên bảng → bỏ
        Anim.Banner(canvas, CharName(rank), mine ? T("Lượt của bạn!", "Your turn!") : PName((int)tb["pi"]), mine ? Ui.GoldHi : Ui.Cream, Icon((string)tb["key"]), Table.Robe(rank));
    }

    void Emit(string ev, JToken data = null) =>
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
        try
        {
            if (root) Destroy(root.gameObject);
            seats.Clear();
            memberRows.Clear();
            speakers.Clear();
            popNow = barNow = null;
            root = Ui.Rect(canvas.transform, "screen").Fill();
            if (room == null) Home();
            else if (roomInfo == null) Ui.Label(root, T("Đang kết nối…", "Connecting…"), 22, Ui.Cream);
            else if (game == null) Lobby();
            else Play();
            if (sheet != "rules" && (roomInfo == null || (game == null && sheet != "chat"))) sheet = null; // nhật ký / thành phố chỉ có khi đang chơi
            if (game == null) inspect = null;
            if (inspect != null) Inspect();
            if (sheet != null) Sheet();
            TopBar();
            if (emotePick && roomInfo != null)
                Emotes.Picker(root, En, k => { emotePick = false; Emit("emote", k); Render(); }).At(1, 1, -12, -70, Emotes.PickerW, Emotes.PickerH);
            if (avatarPick) AvatarPicker();
            if (askYes != null) Confirm();
            var box = Ui.Box(root, new Color(0.5f, 0.12f, 0.08f, 0.95f)).At(0.5f, 1, 0, Portrait ? -198 : -74, Mathf.Min(520, W - 24), 44);
            toast = Ui.Label(box, toastText, 16, Color.white);
            box.gameObject.SetActive(Time.unscaledTime < toastUntil);
            ChatBox();
            popShown = popNow;
            barShown = barNow;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Render lỗi: {ex}");
            if (root == null)
            {
                root = Ui.Rect(canvas.transform, "screen").Fill();
            }
            var lblErr = Ui.Label(root, T("Lỗi hiển thị game", "Game display error"), 20, Ui.Cream);
            lblErr.rectTransform.At(0.5f, 0.5f, 0, 0, 400, 100);
            popShown = popNow = null;
            barShown = barNow = null;
        }
    }

    void Ask(string text, string yesText, Action yes, bool turn = false)
    {
        askText = text;
        askYesText = yesText;
        askYes = yes;
        askTurn = turn;
        askPop = true;
        Render();
    }

    // Hộp xác nhận giữa màn, phủ tối phía sau (chặn bấm nhầm chỗ khác)
    void Confirm()
    {
        var dim = Ui.Rect(root, "dim").Fill();
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.88f); // màu tuyến tính: alpha 0.88 ≈ tối đi 60% khi nhìn
        var p = Ui.Box(dim, Ui.Panel).At(0.5f, 0.5f, 0, 0, Mathf.Min(460, W - 24), 200);
        if (askPop) { askPop = false; Anim.Pop(p); }
        Ui.Label(p, askText, 19, Ui.Cream).rectTransform.Fill(24, 78, 24, 18);
        var bar = Ui.Row(p, 12).At(0.5f, 0, 0, 20, 292, 46);
        Ui.Btn(bar, T("Huỷ", "Cancel"), () => { askYes = null; Render(); }, Ui.FieldBg, Ui.Cream).Size(130, 46);
        var yes = askYes;
        Ui.Btn(bar, askYesText, () => { askYes = null; yes(); Render(); }, Ui.Danger, Color.white).Size(150, 46);
    }

    bool avatarPick;

    // Avatar của mình: bấm để mở bảng chọn hình (cỡ lớn thì có nhãn "Đổi" ở góc). before: cất dữ liệu đang gõ trước khi vẽ lại
    void MyAvatar(RectTransform holder, float size, string key, Action before = null)
    {
        holder.gameObject.AddComponent<Image>().color = Color.clear; // vùng bấm
        Ui.Avatar(holder, size, Face(key));
        if (size >= 40) Ui.Label(Ui.Box(holder, Ui.Gold).At(1, 0, 8, -4, 34, 17), T("Đổi", "Edit"), 10, Ui.Ink, true);
        holder.gameObject.AddComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); before?.Invoke(); avatarPick = true; Render(); });
    }

    // Bảng chọn hình đại diện (24 đầu thú). Đang ở trong bàn thì báo server (setAvatar) để mọi người thấy ngay
    void AvatarPicker()
    {
        var dim = Ui.Rect(root, "dim").Fill();
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
        dim.gameObject.AddComponent<Button>().onClick.AddListener(() => { avatarPick = false; Render(); }); // bấm ra ngoài: đóng
        int cols = W > H ? 8 : W < 420 ? 5 : 6, rows = (AVATARS.Length + cols - 1) / cols;
        float cell = Mathf.Min(64, (Mathf.Min(W > H ? 620 : 460, W - 24) - 40 - (cols - 1) * 10) / cols), gh = rows * cell + (rows - 1) * 10;
        float pw = cols * cell + (cols - 1) * 10 + 40;
        var p = Ui.Box(dim, Ui.Panel).At(0.5f, 0.5f, 0, 0, pw, gh + 116);
        p.gameObject.AddComponent<Button>(); // bấm trong khung không lọt xuống lớp tối
        popNow = "avatar";
        if (popShown != popNow) Anim.Pop(p);
        Ui.Label(p, T("Chọn hình đại diện", "Choose your avatar"), 19, Ui.GoldHi, true).rectTransform.At(0.5f, 1, 0, -14, pw - 40, 30);
        var g = Ui.Grid(p, cell, cell, cols).At(0.5f, 1, 0, -56, pw - 40, gh);
        g.GetComponent<GridLayoutGroup>().spacing = new Vector2(10, 10);
        foreach (var key in AVATARS)
        {
            var h = Ui.Rect(g, key);
            h.gameObject.AddComponent<Image>().color = key == avatar ? new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.35f) : Color.clear; // nền sáng: hình đang chọn
            Ui.Avatar(h, cell * 0.78f, Face(key));
            h.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                Sfx.Play("click");
                avatar = key;
                PlayerPrefs.SetString("citadels-avatar", key);
                avatarPick = false;
                if (roomInfo != null) Emit("setAvatar", new JObject { ["avatar"] = key });
                Render();
            });
        }
        Ui.Btn(p, T("Đóng", "Close"), () => { avatarPick = false; Render(); }, Ui.FieldBg, Ui.Cream, 14).GetComponent<RectTransform>().At(0.5f, 0, 0, 14, 110, 36);
    }

    // Bảng bên phải (đóng / mở bằng nút trên thanh trên hoặc bấm ghế): nhật ký, chat, thành phố 1 người
    void Sheet()
    {
        var p = Ui.Box(root, Ui.Panel);
        p.anchorMin = new Vector2(1, 0);
        p.anchorMax = Vector2.one;
        p.pivot = new Vector2(1, 0.5f);
        p.sizeDelta = new Vector2(Mathf.Min(400, W - 24), -88);
        p.anchoredPosition = new Vector2(-12, -32);
        string title = sheet == "log" ? T("Nhật ký", "Log") : sheet == "chat" ? T("Chat", "Chat") : sheet == "rules" ? T("Luật chơi", "Rules") : "";
        int pi = sheet.StartsWith("city") ? int.Parse(sheet.Substring(4)) : -1;
        if (pi >= 0) title = T("Thành phố của ", "City of ") + PName(pi);
        Ui.Label(p, title, 19, Ui.GoldHi, true, TextAnchor.MiddleLeft).rectTransform.At(0, 1, 16, -10, sheet == "log" ? 180 : 300, 32);
        if (sheet == "log")
            Ui.Btn(p, logImportant ? T("Quan trọng", "Important") : T("Tất cả", "All"), () => { logImportant = !logImportant; Render(); },
                logImportant ? Ui.Gold : Ui.FieldBg, logImportant ? Ui.Ink : Ui.Cream, 13).GetComponent<RectTransform>().At(1, 1, -54, -8, 108, 36);
        Ui.Btn(p, "×", () => { sheet = null; Render(); }, Ui.FieldBg, Ui.Cream, 22).GetComponent<RectTransform>().At(1, 1, -10, -8, 36, 36);
        var area = Ui.Rect(p, "area").Fill(10, sheet == "chat" ? 64 : 10, 10, 50);
        var list = Ui.Scroll(area, out var sr);
        if (sheet == "log")
        {
            int round = -1;
            foreach (var l in logs)
            {
                string tone = (string)l["tone"] ?? "info";
                if (logImportant && (tone == "info" || tone == "muted")) continue;
                if ((int?)l["round"] != round) { round = (int?)l["round"] ?? 0; Ui.Label(list, T($"Vòng {round}", $"Round {round}"), 15, Ui.Gold, true, TextAnchor.MiddleLeft); }
                Color c = tone switch
                {
                    "round" => Ui.Gold,
                    "attack" or "timeout" => Ui.Hex("#f28b7d"),
                    "gain" => Ui.Hex("#8fe0a8"),
                    "build" => Ui.Hex("#9fd0ff"),
                    "crown" or "finish" => Ui.GoldHi,
                    "muted" => Ui.Muted,
                    _ => Ui.Cream,
                };
                Ui.Label(list, Md(Esc((string)l[En ? "en" : "text"] ?? (string)l["text"])), 14, c, false, TextAnchor.UpperLeft);
            }
        }
        else if (sheet == "rules") Rules(list);
        else if (sheet == "chat")
        {
            var chat = roomInfo["chat"] as JArray ?? new JArray();
            if (chat.Count == 0) Ui.Label(list, T("Chưa có tin nhắn", "No messages yet"), 14, Ui.Muted);
            foreach (var m in chat) Ui.Label(list, $"<color=#ffd987><b>{Esc((string)m["name"])}</b></color>: {Esc((string)m["text"])}", 15, Ui.Cream, false, TextAnchor.UpperLeft);
            chatSeenAt = chat.Count > 0 ? (double)chat[chat.Count - 1]["at"] : chatSeenAt;
        }
        else
        {
            var pl = game["players"][pi];
            Ui.Label(list, $"{Crown(pl)}{Chars(pl)}\n{Stats(pl)}", 15, Ui.Cream, false, TextAnchor.UpperLeft);
            var city = pl["city"] as JArray ?? new JArray();
            if (city.Count == 0) Ui.Label(list, T("Chưa xây công trình nào", "No districts built yet"), 14, Ui.Muted);
            var g = Ui.Grid(list, 104, 150, Mathf.Max(1, Mathf.FloorToInt((p.sizeDelta.x - 28) / 116)));
            g.GetComponent<GridLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            foreach (var c in city) Ui.Card(g, Name(c), (int?)c["cost"] ?? 0, (string)c["color"], Desc(c), null, ArtOf(c), TintOf(c));
        }
        if (sheet == "log" || sheet == "chat") { LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content); sr.verticalNormalizedPosition = 0; } // xem tin mới nhất ở đáy
    }

    // Luật chơi tóm tắt + nhân vật (của ván đang chơi, hoặc cả 27) + công trình tím
    void Rules(Transform list)
    {
        NeedCards();
        Ui.Label(list, T(
            "• Mỗi vòng, lần lượt chọn bí mật 1 nhân vật (người giữ vương miện chọn trước).\n• Gọi nhân vật từ số 1 trở đi. Tới lượt: lấy 2 vàng hoặc rút 2 lá giữ 1, dùng kỹ năng, xây tối đa 1 công trình (trả đúng giá).\n• Nhân vật có màu thu thuế theo số công trình cùng màu của mình.\n• Có người đủ công trình mục tiêu thì ván kết thúc ở cuối vòng đó.\n• Điểm: tổng giá công trình, +3 nếu đủ 5 màu, +4 cho người hoàn thành đầu tiên, +2 cho người hoàn thành sau, cộng điểm công trình tím.",
            "• Each round, players secretly pick 1 character in turn (the crown holder picks first).\n• Characters are called from rank 1 up. On your turn: take 2 gold or draw 2 cards and keep 1, use your ability, build up to 1 district (pay its cost).\n• Colored characters collect taxes for each district of their color.\n• When someone reaches the goal, the game ends after that round.\n• Score: total district costs, +3 for all 5 colors, +4 for finishing first, +2 for finishing later, plus unique district bonuses."),
            14, Ui.Cream, false, TextAnchor.UpperLeft);
        if (cards == null) { Ui.Label(list, T("Đang tải…", "Loading…"), 14, Ui.Muted); return; }
        Ui.Label(list, game != null ? T("Nhân vật trong ván", "Characters this game") : T("Nhân vật", "Characters"), 16, Ui.Gold, true, TextAnchor.MiddleLeft);
        var inGame = (game?["cast"] as JObject)?.Properties().Select(x => (string)(x.Value as JObject)?["key"]).Where(k => k != null).ToHashSet();
        foreach (var c in (cards["characters"] as JArray).OrderBy(c => (int)c["rank"]))
            if (inGame == null || inGame.Count == 0 || inGame.Contains((string)c["key"]))
                Ui.Label(list, $"<b>{c["rank"]}·{(string)c[En ? "nameEn" : "name"]}</b> — {(string)c[En ? "descEn" : "desc"]}", 13, Ui.Cream, false, TextAnchor.UpperLeft);
        Ui.Label(list, T("Công trình tím", "Unique districts"), 16, Ui.Gold, true, TextAnchor.MiddleLeft);
        foreach (var u in cards["uniques"] as JArray ?? new JArray())
            Ui.Label(list, $"<b>{(string)u[En ? "nameEn" : "name"]}</b> ({u["cost"]}) — {(string)u[En ? "descEn" : "desc"]}", 13, Ui.Cream, false, TextAnchor.UpperLeft);
        Ui.Label(list, T("Icon: game-icons.net (Lorc, Delapouite & cộng sự) — CC BY 3.0 · Mô hình nhà: Kenney — CC0",
            "Icons: game-icons.net (Lorc, Delapouite & contributors) — CC BY 3.0 · Building models: Kenney — CC0"), 12, Ui.Muted, false, TextAnchor.UpperLeft);
    }

    void Toggle(string s) { sheet = sheet == s ? null : s; Render(); }

    // Biểu cảm nhanh của người sid: bong bóng bám theo nhãn ghế / ô của mình / hàng phòng chờ, màu theo avatar
    void OnEmote(string sid, string key)
    {
        var m = (roomInfo?["members"] as JArray)?.FirstOrDefault(x => (string)x["id"] == sid);
        string text = Emotes.Text(key, En);
        if (m == null || text == null) return;
        Emotes.Show(canvas, sid, () => EmotePos(sid), text, AvatarColor(AvatarOf(m)));
    }

    // Giữa mép trên khung của người sid (pixel; canvas Overlay: toạ độ thế giới = pixel); null = đang không thấy.
    // Tra lại mỗi khung hình vì nhãn ghế / ô của mình / hàng phòng chờ dựng lại mỗi lần vẽ
    Vector2? EmotePos(string sid)
    {
        RectTransform r = null;
        if (game != null)
        {
            int pi = ((JArray)game["players"]).ToList().FindIndex(p => (string)p["id"] == sid);
            r = pi >= 0 && pi == (int?)game["me"] ? dock : seats.FirstOrDefault(x => x.pi == pi).label;
        }
        else if (roomInfo != null) memberRows.TryGetValue(sid, out r);
        if (!r || !r.gameObject.activeInHierarchy) return null;
        r.GetWorldCorners(corners);
        return new Vector2((corners[1].x + corners[2].x) / 2, corners[1].y);
    }

    // Soi 1 công trình (bấm nhà trên bàn): lá bài đầy đủ mô tả + chủ + nút xem cả thành phố
    void Inspect()
    {
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, 50, 280, 340);
        Ui.Label(p, T("Công trình của ", "District of ") + PName(inspectOwner), 17, Ui.GoldHi, true).rectTransform.At(0.5f, 1, 0, -10, 260, 30);
        string beauty = inspect["beauty"] != null && inspect["beauty"].Type != JTokenType.Null ? T(" · trang trí +1", " · beautified +1") : "";
        Ui.Card(p, Name(inspect), (int?)inspect["cost"] ?? 0, (string)inspect["color"], Desc(inspect) + beauty, null, ArtOf(inspect), TintOf(inspect)).At(0.5f, 1, 0, -46, 160, 220);
        var bar = Ui.Row(p, 10);
        bar.At(0.5f, 0, 0, 14, 250, 40);
        int owner = inspectOwner;
        Ui.Btn(bar, T("Xem cả thành phố", "Whole city"), () => { inspect = null; sheet = "city" + owner; Render(); }, Ui.Gold, Ui.Ink, 14).Size(150, 38);
        Ui.Btn(bar, T("Đóng", "Close"), () => { inspect = null; Render(); }, Ui.FieldBg, Ui.Cream, 14).Size(80, 38);
    }

    // Ô gõ chat nằm ngoài root nên không bị dựng lại mỗi lần đổi state
    void ChatBox()
    {
        if (!chatBox)
        {
            chatBox = Ui.Rect(canvas.transform, "chat");
            chatIn = Ui.TextInput(chatBox, T("Nhắn gì đó…", "Say something…"), "");
            chatIn.characterLimit = 200;
            chatIn.GetComponent<RectTransform>().Fill(0, 0, 80, 0);
            chatIn.onEndEdit.AddListener(_ =>
            {
                // máy tính: Enter; điện thoại: nút OK / Xong của bàn phím ảo
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || chatIn.touchScreenKeyboard?.status == TouchScreenKeyboard.Status.Done) SendChat();
            });
            Ui.Btn(chatBox, T("Gửi", "Send"), SendChat).GetComponent<RectTransform>().At(1, 0.5f, 0, 0, 72, 44);
        }
        chatBox.gameObject.SetActive(sheet == "chat");
        float w = Mathf.Min(400, W - 24);
        chatBox.At(1, 0, -22, 22, w - 20, 44);
        ((Text)chatIn.placeholder).text = T("Nhắn gì đó…", "Say something…");
        chatBox.SetAsLastSibling();
    }

    void SendChat()
    {
        var text = chatIn.text.Trim();
        if (text.Length == 0) return;
        Emit("chat", text);
        chatIn.text = "";
        if (!Hover.Touched) chatIn.ActivateInputField(); // điện thoại: không bật lại bàn phím ảo sau khi gửi
    }

    // Trang đầu (phương án B người dùng duyệt): 1 khung chia 2 cột bằng đường kẻ — trái: logo, avatar lớn + tên, chọn avatar,
    // Tạo bàn mới, mã bàn (+ mật khẩu khi cần); phải: danh sách bàn. Màn dọc: xếp chồng. Ô địa chỉ server chỉ có trong Editor
    void Home()
    {
        bool side = W > H || W >= 700; // iPad dọc cũng đủ rộng cho 2 cột
        float pw = side ? Mathf.Min(820, W - 24) : W - 24, lw = side ? 290 : pw, pad = side ? 22 : 14, iw = lw - 2 * pad;
        // cột hồ sơ: logo, (lời mời), avatar + tên, [server], Tạo bàn, [mật khẩu], mã bàn
        float need = pad * 2 + (invited != null ? 30 : 0) + 74 + (Application.isEditor ? 54 : 0) + 58 + (needPass ? 54 : 0) + 44;
        bool logo = !side || need + 56 <= H - 88; // điện thoại xoay ngang mà thêm ô mật khẩu: bỏ logo cho vừa
        if (logo) need += 56;
        // khung không cao quá màn, mép trên luôn nằm dưới thanh nút góc phải (Menu / Luật…)
        float ph = side ? Mathf.Min(Mathf.Max(need + 70, 440, H * 0.55f), H - 88) : H - 82, top = side ? ph : need;
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, side ? Mathf.Min(-20, H / 2 - 76 - ph / 2) : -35, pw, ph);
        var left = Ui.Rect(p, "me").At(0, 1, 0, 0, lw, top);
        var col = Ui.Column(left, 10, (int)pad);
        col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
        if (logo) Ui.Label(col, "Citadels", side ? 34 : 28, Ui.Gold, true, TextAnchor.MiddleLeft).Size(iw, 46);
        if (invited != null)
            Ui.Label(col, T($"Bạn được mời vào bàn {invited} — nhập tên rồi bấm Vào", $"Invited to table {invited} — enter your name, then Join"), 13, Ui.GoldHi, false, TextAnchor.MiddleLeft).Size(iw, 30);
        // avatar lớn (bấm để chọn hình khác) + tên
        var me = Ui.Row(col, 14).Size(iw, 64);
        me.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        var big = Ui.Rect(me, "avatar").Size(60, 60);
        var nameIn = Ui.TextInput(me, T("Tên của bạn", "Your name"), nick).Size(iw - 74, 44);
        MyAvatar(big, 60, avatar, () => nick = nameIn.text.Trim()); // giữ chữ đang gõ khi vẽ lại
        var serverIn = Application.isEditor ? Ui.TextInput(col, "ws://…", server).Size(iw, 44) : null; // bản web: server = chính trang
        if (side) Ui.Rect(col, "gap").gameObject.AddComponent<LayoutElement>().flexibleHeight = 1; // đẩy nút xuống đáy cột
        void Remember()
        {
            nick = nameIn.text.Trim();
            if (serverIn) server = serverIn.text.Trim();
            PlayerPrefs.SetString("citadels-name", nick);
        }
        Ui.Btn(col, T("Tạo bàn mới", "New table"), () =>
        {
            Remember();
            opened = false;
            Connect(new string(Enumerable.Range(0, 4).Select(_ => CODE_CHARS[UnityEngine.Random.Range(0, CODE_CHARS.Length)]).ToArray()), "create");
            Render();
        }, null, null, 18).Size(iw, 48);
        InputField passIn = null;
        if (needPass)
        {
            passIn = Ui.TextInput(col, T("Mật khẩu bàn", "Table password"), draftPass).Size(iw, 44);
            passIn.contentType = InputField.ContentType.Password;
            passIn.onValueChanged.AddListener(v => draftPass = v);
        }
        var row = Ui.Row(col, 8).Size(iw, 44);
        var codeIn = Ui.TextInput(row, T("Mã bàn…", "Table code…"), invited ?? (draftCode.Length > 0 ? draftCode : joinCode) ?? "").Size(iw - 84, 44);
        codeIn.onValueChanged.AddListener(v => draftCode = v);
        Ui.Btn(row, T("Vào", "Join"), () =>
        {
            var code = codeIn.text.Trim().ToUpperInvariant();
            if (!CODE_RE.IsMatch(code)) { Toast(T("Mã bàn gồm 4 ký tự", "Table codes have 4 characters")); return; }
            Remember();
            opened = false;
            invited = null;
            if (code != joinCode) joinSpectate = false;
            joinPass = passIn ? passIn.text : "";
            Connect(code, "join");
            Render();
        }, Ui.Cream).Size(76, 44);
        // đường kẻ chia 2 phần + danh sách bàn
        var line = Ui.Rect(p, "line");
        if (side) line.At(0, 0.5f, lw, 0, 1, ph - 24); else line.At(0.5f, 1, 0, -top, pw - 24, 1);
        line.gameObject.AddComponent<Image>().color = new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.3f);
        var lp = Ui.Rect(p, "list").Fill(side ? lw + 1 : 0, 0, 0, side ? 0 : top + 1);
        RoomList.Server = server;
        RoomList.Mine = PlayerPrefs.GetString("citadels-room", "");
        RoomList.Build(lp, side ? pw - lw - 1 : pw, En, (code, hasPw, spectate) =>
        {
            Remember();
            opened = false;
            invited = null;
            joinSpectate = spectate;
            if (code == RoomList.Mine) { joinSpectate = false; Connect(code, "hello"); Render(); return; } // bàn của mình: vào lại, không cần mật khẩu
            if (hasPw) { joinCode = code; needPass = true; Render(); return; } // hiện ô mật khẩu, mã điền sẵn
            joinPass = "";
            Connect(code, "join");
            Render();
        });
    }

    // Phòng chờ (phương án A người dùng duyệt): 1 khung chia 2 cột — trái: mã bàn + Mời bạn, các ghế (còn chỗ: ô "+ Thêm bot");
    // phải: Luật chơi, Ai được vào, Bắt đầu ở đáy. Màn dọc hẹp: xếp chồng, phần giữa cuộn được, "Ai được vào" thu gọn 1 dòng
    void Lobby()
    {
        string hostId = (string)roomInfo["hostId"];
        bool host = hostId == id;
        var members = (JArray)roomInfo["members"];
        var o = roomInfo["options"] as JObject ?? new JObject();
        int max = (int?)roomInfo["maxPlayers"] ?? 8, free = max - members.Count, specs = (int?)roomInfo["spectatorCount"] ?? 0;
        bool inSeats = members.Any(m => (string)m["id"] == id);
        string seatsTitle = T($"Người chơi · {members.Count}/{max}", $"Players · {members.Count}/{max}")
            + (specs > 0 ? T($" · {specs} xem", $" · {specs} watching") : "");
        bool side = W > H || W >= 700; // giống trang đầu: iPad dọc cũng 2 cột
        float pad = side ? 20 : 12;
        ScrollRect sr;
        if (side)
        {
            float pw = Mathf.Min(820, W - 24), lw = 300;
            float ph = Mathf.Min(Mathf.Max(440, pad * 2 + 100 + (members.Count + 1) * 42, (string)o["castMode"] == "custom" ? 560 : 0), H - 88);
            var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, Mathf.Min(-20, H / 2 - 76 - ph / 2), pw, ph);
            var left = Ui.Column(Ui.Rect(p, "seats").At(0, 1, 0, 0, lw, ph), 8, (int)pad);
            LobbyHead(left, lw - 2 * pad, true);
            Heading(left, seatsTitle, lw - 2 * pad);
            var seats = Ui.Scroll(Flex(left), out _);
            foreach (var m in members) Seat(seats, m, hostId, host, false);
            if (free > 0) FreeSeat(seats, host, free, false);
            var line = Ui.Rect(p, "line").At(0, 0.5f, lw, 0, 1, ph - 24);
            line.gameObject.AddComponent<Image>().color = new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.3f);
            float rw = pw - lw - 1 - 2 * pad;
            var right = Ui.Column(Ui.Rect(p, "options").Fill(lw + 1, 0, 0, 0), 8, (int)pad);
            var opts = Ui.Scroll(Flex(right), out sr);
            Heading(opts, T("Luật chơi", "Rules"));
            LobbyRules(opts, host, rw - 8, o);
            Ui.Rect(opts, "line").Size(0, 1).gameObject.AddComponent<Image>().color = new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.3f);
            Heading(opts, T("Ai được vào", "Who can join"));
            Access(opts, host, rw - 8, o);
            StartBar(right, host, rw, inSeats);
        }
        else
        {
            float pw = W - 24, iw = pw - 2 * pad;
            var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, -35, pw, H - 82);
            var col = Ui.Column(p, 8, (int)pad);
            LobbyHead(col, iw, false);
            var list = Ui.Scroll(Flex(col), out sr);
            Heading(list, seatsTitle);
            var g = Ui.Grid(list, (iw - 14) / 2, 36, 2);
            g.GetComponent<GridLayoutGroup>().spacing = new Vector2(6, 6);
            foreach (var m in members) Seat(g, m, hostId, host, true);
            if (free > 0) FreeSeat(g, host, free, true);
            Heading(list, T("Luật chơi", "Rules"));
            LobbyRules(list, host, iw - 8, o);
            // Ai được vào: 1 dòng tóm tắt, bấm để mở / đóng phần chỉnh
            bool hasPass = (bool?)o["hasPassword"] == true;
            string sum = ((bool?)o["private"] == true ? T("Riêng tư", "Private") : T("Công khai", "Public"))
                + ((bool?)o["locked"] == true ? T(", khoá", ", locked") : "") + (hasPass ? T(", có mật khẩu", ", password") : "");
            var t = Ui.Tile(list, new Color(1, 1, 1, 0.05f), 6, 10).Size(0, 40);
            Ui.Label(t, $"<color=#e8b54f><b>{T("Ai được vào", "Who can join")}</b></color>  {sum}", 13, Ui.Cream, false, TextAnchor.MiddleLeft).Size(iw - 90, 40);
            Ui.Label(t, accessOpen ? T("Đóng", "Close") : T("Đổi", "Change"), 13, Ui.GoldHi, true, TextAnchor.MiddleRight).Size(50, 40);
            var tb = t.gameObject.AddComponent<Button>();
            tb.targetGraphic = t.GetComponent<Image>();
            tb.onClick.AddListener(() => { Sfx.Play("click"); accessOpen = !accessOpen; Render(); });
            if (accessOpen) Access(list, host, iw - 8, o);
            StartBar(col, host, iw, inSeats);
        }
        // giữ chỗ đang cuộn khi vẽ lại (bấm tuỳ chọn → state mới → dựng lại cả màn)
        LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
        sr.content.anchoredPosition = new Vector2(0, lobbyScroll);
        sr.onValueChanged.AddListener(_ => lobbyScroll = sr.content.anchoredPosition.y);
        if (inviteOpen) InvitePanel();
    }

    float lobbyScroll;
    bool accessOpen;

    static RectTransform Flex(Transform col) // vùng giãn hết phần còn lại của cột
    {
        var r = Ui.Rect(col, "area");
        var le = r.gameObject.AddComponent<LayoutElement>();
        le.flexibleWidth = le.flexibleHeight = 1;
        return r;
    }

    static Text Heading(Transform col, string s, float w = 0) => Ui.Label(col, s.ToUpperInvariant(), 12, Ui.Gold, true, TextAnchor.MiddleLeft).Size(w, 22);

    // Mã bàn to + nút Mời bạn (QR)
    void LobbyHead(Transform col, float w, bool big)
    {
        float h = big ? 62 : 52;
        var row = Ui.Row(col, 8).Size(w, h);
        var code = Ui.Rect(row, "code").Size(w - 140, h);
        Ui.Label(code, T("Mã bàn", "Table code"), 12, Ui.Muted, false, TextAnchor.UpperLeft);
        Ui.Label(code, room, big ? 36 : 28, Ui.GoldHi, true, TextAnchor.LowerLeft);
        Ui.Btn(row, T("Mời bạn · QR", "Invite · QR"), () => { inviteOpen = !inviteOpen; Render(); }, Ui.FieldBg, Ui.Cream, 14).Size(132, 40);
    }

    // 1 ghế: avatar, tên, nhãn Chủ phòng / Bot / Bạn (màn hẹp bỏ nhãn), nút × để chủ phòng mời ra
    void Seat(Transform parent, JToken m, string hostId, bool host, bool small)
    {
        string mid = (string)m["id"], mname = Esc((string)m["name"]);
        var row = Ui.Tile(parent, new Color(1, 1, 1, 0.05f), 8, 6).Size(0, 36);
        memberRows[mid] = row;
        var av = AvatarOf(m);
        float a = small ? 22 : 26;
        var holder = Ui.Rect(row, "avatar").Size(a, a);
        if (mid == id) MyAvatar(holder, a, av); else Ui.Avatar(holder, a, Face(av)); // avatar của mình: bấm để đổi
        Ui.Label(row, mname, small ? 13 : 15, Ui.Cream, false, TextAnchor.MiddleLeft).verticalOverflow = VerticalWrapMode.Truncate;
        void Tag(string s, Color bg, Color fg) => Ui.Label(Ui.Box(row, bg).Size(12 + 6.5f * s.Length, 18), s, 10, fg, true);
        if (!small)
        {
            if (mid == hostId) Tag(T("Chủ phòng", "Host"), new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.18f), Ui.GoldHi);
            if ((bool?)m["isBot"] == true) Tag("Bot", new Color(1, 1, 1, 0.1f), Ui.Muted);
            if (mid == id) Tag(T("Bạn", "You"), new Color(0.21f, 0.6f, 0.35f, 0.3f), Ui.Hex("#8fe0a8"));
        }
        Flex(row).GetComponent<LayoutElement>().flexibleHeight = 0; // đẩy nút × sang mép phải
        if (host && mid != id) Ui.Btn(row, "×", () => Ask(T($"Mời {mname} ra khỏi phòng?", $"Remove {mname} from the room?"), T("Mời ra", "Remove"),
            () => Emit("kick", new JObject { ["id"] = mid })), Color.clear, Ui.Muted, 18).Size(34, 30); // hẹp quá thì chữ × rớt xuống dòng 2
    }

    // Ô còn chỗ: chủ phòng bấm để thêm bot, người khác chỉ thấy số ghế trống
    void FreeSeat(Transform parent, bool host, int free, bool small)
    {
        var t = Ui.Tile(parent, new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, host ? 0.12f : 0.05f), 8, 10).Size(0, 36);
        string left = T($"còn {free} ghế", $"{free} seats left");
        Ui.Label(t, !host ? T($"{free} ghế trống", $"{free} empty seats") : small ? T("+ Thêm bot", "+ Add bot")
            : T("+ Thêm bot", "+ Add bot") + $"<color=#a89c86>  · {left}</color>", 14, host ? Ui.GoldHi : Ui.Muted, host, TextAnchor.MiddleLeft);
        if (!host) return;
        var b = t.gameObject.AddComponent<Button>();
        b.targetGraphic = t.GetComponent<Image>();
        b.onClick.AddListener(() => { Sfx.Play("click"); Emit("addBot"); });
    }

    void LobbyRules(Transform col, bool host, float w, JObject o)
    {
        OptRow(col, host, w, T("Mục tiêu", "Goal"), "target", o["target"], (T("7 công trình", "7 districts"), 7), (T("8 công trình", "8 districts"), 8));
        OptRow(col, host, w, T("Nhân vật", "Characters"), "castMode", o["castMode"], (T("Ngẫu nhiên", "Random"), "random"), (T("Tự chọn", "Custom"), "custom"), (T("Luật rừng", "Jungle"), "jungle"));
        if ((string)o["castMode"] == "custom") CastGrid(col, host, w, o);
        OptRow(col, host, w, T("Tốc độ bot", "Bot speed"), "botSpeed", o["botSpeed"], (T("Chậm", "Slow"), "slow"), (T("Vừa", "Normal"), "normal"), (T("Nhanh", "Fast"), "fast"));
        OptRow(col, host, w, T("Độ khó bot", "Bot level"), "botDifficulty", o["botDifficulty"] ?? "normal", (T("Thường", "Normal"), "normal"), (T("Khó", "Hard"), "hard"));
        OptRow(col, host, w, T("Giờ mỗi lượt", "Turn time"), "turnTime", (int?)o["turnTime"] ?? 90000, (T("45 giây", "45s"), 45000), (T("90 giây", "90s"), 90000), (T("3 phút", "3m"), 180000), (T("Không", "Off"), 0));
    }

    // Riêng tư / Khoá bàn (công tắc có giải thích) + mật khẩu
    void Access(Transform col, bool host, float w, JObject o)
    {
        Switch(col, host, w, T("Riêng tư", "Private"), T("ẩn khỏi danh sách bàn", "hidden from the table list"), "private", (bool?)o["private"] == true);
        Switch(col, host, w, T("Khoá bàn", "Locked"), T("không nhận người mới", "no newcomers"), "locked", (bool?)o["locked"] == true);
        bool hasPass = (bool?)o["hasPassword"] == true;
        if (host)
        {
            var pr = Ui.Row(col, 8).Size(w, 38);
            if (hasPass)
            {
                Ui.Label(pr, T("Đã đặt mật khẩu", "Password set"), 14, Ui.GoldHi, false, TextAnchor.MiddleLeft).Size(w - 128, 36);
                Ui.Btn(pr, T("Bỏ mật khẩu", "Remove"), () => Emit("setOption", new JObject { ["password"] = "" }), Ui.FieldBg, Ui.Cream, 13).Size(120, 34);
            }
            else
            {
                var pin = Ui.TextInput(pr, T("Mật khẩu (để trống = không)", "Password (blank = none)"), draftLobbyPass).Size(w - 78, 36);
                pin.onValueChanged.AddListener(v => draftLobbyPass = v);
                Ui.Btn(pr, T("Đặt", "Set"), () => { var pw = pin.text.Trim(); if (pw != "") { draftLobbyPass = ""; Emit("setOption", new JObject { ["password"] = pw }); } }, Ui.FieldBg, Ui.Cream, 13).Size(70, 34);
            }
        }
        else if (hasPass) Ui.Label(col, T("Bàn có mật khẩu", "Password-protected table"), 14, Ui.Muted, false, TextAnchor.MiddleLeft).Size(w, 30);
    }

    void Switch(Transform col, bool host, float w, string label, string hint, string field, bool on)
    {
        var row = Ui.Row(col, 10).Size(w, 30);
        row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        row.gameObject.AddComponent<Image>().color = Color.clear; // cả hàng là vùng bấm
        var sw = Ui.Box(row, on ? Ui.District("green") : new Color(1, 1, 1, 0.15f)).Size(38, 22);
        Ui.Box(sw, Ui.Cream).At(on ? 1 : 0, 0.5f, on ? -3 : 3, 0, 16, 16);
        Ui.Label(row, $"{label}  <color=#a89c86><size=12>— {hint}</size></color>", 14, Ui.Cream, false, TextAnchor.MiddleLeft).Size(w - 48, 30);
        var b = row.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.interactable = host;
        b.onClick.AddListener(() => { Sfx.Play("click"); Emit("setOption", new JObject { [field] = !on }); });
    }

    // Nút Bắt đầu (chủ phòng) / dòng chờ (người khác) ở đáy cột
    void StartBar(Transform col, bool host, float w, bool inSeats)
    {
        var bar = Ui.Row(col, 10).Size(w, 50);
        if (!inSeats) { Ui.Label(bar, T("Đang xem phòng chờ…", "Spectating the lobby…"), 16, Ui.Muted).Size(w, 50); return; }
        if (!host) { Ui.Label(bar, T("Chờ chủ phòng bắt đầu…", "Waiting for the host…"), 16, Ui.Muted).Size(w, 50); return; }
        bool wide = w > 380;
        if (wide) Ui.Label(bar, T("Cần ít nhất 2 người · ghế trống không cần lấp", "At least 2 players · empty seats are fine"), 12, Ui.Muted, false, TextAnchor.MiddleLeft).Size(w - 210, 50);
        Ui.Btn(bar, T("Bắt đầu", "Start"), () => Emit("start"), null, null, 19).Size(wide ? 200 : w, 50);
    }

    // Khung mời: mã QR (điện thoại quét), link, nút Chép link / Chia sẻ (máy có bảng chia sẻ) / Đóng
    void InvitePanel()
    {
        string link = Invite.Link(room);
        if (qrFor != link) { if (qrTex) Destroy(qrTex); qrTex = Invite.Qr(link, 4); qrFor = link; }
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, 0, Mathf.Min(360, W - 24), 440);
        popNow = "invite";
        if (popShown != popNow) Anim.Pop(p);
        var col = Ui.Column(p, 10, 18);
        Ui.Label(col, T("Mời bạn vào phòng", "Invite friends"), 21, Ui.GoldHi, true).Size(300, 30);
        var qr = Ui.Rect(col, "qr").Size(220, 220).gameObject.AddComponent<RawImage>();
        qr.texture = qrTex;
        Ui.Label(col, link, 14, Ui.Cream).Size(320, 22);
        var row = Ui.Row(col, 10).Size(320, 44);
        Ui.Btn(row, T("Chép link", "Copy link"), () => Toast(Invite.Copy(link) ? T("Đã chép link", "Link copied") : T("Chạm lần nữa để chép", "Tap again to copy"))).Size(120, 42);
        if (Invite.CanShare)
            Ui.Btn(row, T("Chia sẻ", "Share"), () => { if (!Invite.Share("Citadels", T($"Vào phòng {room} chơi Citadels", $"Join room {room} in Citadels"), link)) Toast(T("Chạm lần nữa để chia sẻ", "Tap again to share")); }, Ui.Cream).Size(100, 42);
        Ui.Btn(row, T("Đóng", "Close"), () => { inviteOpen = false; Render(); }, Ui.FieldBg, Ui.Cream).Size(80, 42);
    }

    // 1 hàng tuỳ chọn phòng: nhãn + nút gạt liền khối (đang chọn tô vàng); chỉ chủ phòng đổi được. Hẹp: nhãn nằm trên
    void OptRow(Transform col, bool host, float w, string label, string field, JToken cur, params (string text, JToken val)[] opts)
    {
        bool stack = w < 360;
        if (stack) Ui.Label(col, label, 12, Ui.Muted, false, TextAnchor.LowerLeft).Size(w, 16);
        var row = Ui.Row(col, 10).Size(w, 38);
        if (!stack) Ui.Label(row, label, 14, Ui.Muted, false, TextAnchor.MiddleLeft).Size(96, 38);
        var seg = Ui.Tile(row, new Color(1, 1, 1, 0.07f), 3, 3).Size(stack ? w : w - 106, 38);
        seg.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
        foreach (var (text, val) in opts)
        {
            bool on = JToken.DeepEquals(cur, val);
            Ui.Btn(seg, text, () => Emit("setOption", new JObject { [field] = val }), on ? Ui.Gold : Color.clear, on ? Ui.Ink : Ui.Cream, 13).Size(10, 32).interactable = host;
        }
    }

    // Bộ nhân vật tự chọn: mỗi ô 1 số, bấm để đổi sang nhân vật khác cùng số (số 9 có thể bỏ)
    void CastGrid(Transform col, bool host, float w, JObject o)
    {
        NeedCards();
        var all = cards?["characters"] as JArray ?? new JArray();
        var chars = (o["chars"] as JArray ?? new JArray()).Select(x => (string)x).ToList();
        var g = Ui.Grid(col, Mathf.Min(150, (w - 16) / 3), 34, 3);
        g.GetComponent<GridLayoutGroup>().spacing = new Vector2(8, 8);
        for (int r = 1; r <= 9; r++)
        {
            var ofRank = all.Where(c => (int)c["rank"] == r).Select(c => (string)c["key"]).ToList();
            string cur = chars.FirstOrDefault(ofRank.Contains);
            var cc = all.FirstOrDefault(c => (string)c["key"] == cur);
            string label = cur == null ? $"{r}·{(r == 9 ? T("không", "none") : "?")}" : $"{r}·{(string)cc[En ? "nameEn" : "name"]}";
            if (r == 9) ofRank.Add(null);
            Ui.Btn(g, label, () =>
            {
                string next = ofRank[(ofRank.IndexOf(cur) + 1) % ofRank.Count];
                var list = chars.Where(k => k != cur).ToList();
                if (next != null) list.Add(next);
                Emit("setOption", new JObject { ["chars"] = new JArray(list) });
            }, Ui.Wood, Ui.Cream, 13).interactable = host && all.Count > 0;
        }
    }

    // Dữ liệu nhân vật / công trình (luật chơi, bộ nhân vật tự chọn): lấy 1 lần từ /cards.json của chính server game
    JObject cards;
    bool fetchingCards;
    void NeedCards()
    {
        if (cards != null || fetchingCards) return;
        fetchingCards = true;
        StartCoroutine(FetchCards());
    }

    System.Collections.IEnumerator FetchCards()
    {
        string http = Regex.Replace(server.TrimEnd('/'), "^ws", "http");
        using (var req = UnityEngine.Networking.UnityWebRequest.Get(http + "/cards.json"))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                try { cards = JObject.Parse(req.downloadHandler.text); } catch (JsonException) { }
        }
        fetchingCards = false;
        if (cards != null) Render();
    }

    void Play()
    {
        int me = (int?)game["me"] ?? -1;
        var players = (JArray)game["players"];
        var turn = game["turn"] as JObject;
        bool mine = turn != null && (int?)turn["pi"] == me;
        // Nhãn quanh bàn cho người khác; thông tin của mình nằm ở khu dưới
        for (int i = 0; i < players.Count; i++) if (i != me) seats.Add((Seat(players[i], i), i));
        if (me >= 0) Dock(players[me], me);
        bool ended = (string)game["phase"] == "ended";
        if (!ended) CastBar(me);
        if (!ended && me >= 0) Hand(mine); // kết thúc ván / khán giả: không vẽ bài trên tay
        if (!(ended && Portrait)) ZoomBar(); // màn dọc: bảng điểm che cột nút
        if (ended) Results();
        else if (me >= 0 && GetVal(game, "draft") is JObject d && d["options"] is JArray opts) Picker(opts);
        else if (me >= 0 && game["theater"] is JObject th && (int?)th["pi"] == me) Theater(th);
        else if (mine) TurnBar(turn);
    }

    // Thanh thứ tự nhân vật (1..maxRank): hiện nhân vật đã lộ / bị loại / đang tới lượt / bị nhắm; bấm để xem chi tiết
    void CastBar(int me)
    {
        int maxRank = (int?)game["maxRank"] ?? 8;
        var cast = game["cast"] as JObject;
        var faceUp = (game["faceUp"] as JArray ?? new JArray()).Select(x => (int)x).ToHashSet();
        var warrantsObj = GetVal(game, "warrants");
        var warrants = (warrantsObj is JObject wo ? wo["ranks"] as JArray : null ?? new JArray()).Select(x => (int)x).ToHashSet();
        int? warrantSigned = GetInt(warrantsObj, "signed");
        var threatsObj = GetVal(game, "threats");
        var threats = (threatsObj is JObject to ? to["ranks"] as JArray : null ?? new JArray()).Select(x => (int)x).ToHashSet();
        int? threatReal = GetInt(threatsObj, "real");
        var playersObj = GetVal(game, "players");
        var myChars = me >= 0 && playersObj is JArray pa && me < pa.Count ? ((pa[me] as JObject)?["chars"] as JArray ?? new JArray()).Select(x => (int)x).ToHashSet() : new HashSet<int>();
        int? killed = GetInt(game, "killed"), robbed = GetInt(game, "robbed"), bewitched = GetInt(game, "bewitched"), cur = GetInt(game, "currentRank");
        int taxPool = GetInt(game, "taxPool") ?? 0;

        float cw = Portrait ? Mathf.Floor((W - 36 - (maxRank - 1) * 3) / maxRank) : Compact ? 32 : 34;
        float ch = Portrait ? 36 : 40;
        float barW = maxRank * cw + (maxRank - 1) * 3 + 12;
        float x = Portrait ? 0 : 12, y = Portrait ? -146 : (!Compact && W < 1160) ? -70 : -12;
        var p = Ui.Box(root, Ui.Panel).At(Portrait ? 0.5f : 0, 1, x, y, Portrait ? W - 24 : barW, ch + 8);
        var row = Ui.Row(p, 3).At(0.5f, 0.5f, 0, 0, maxRank * cw + (maxRank - 1) * 3, ch);
        for (int r = 1; r <= maxRank; r++)
        {
            int rank = r;
            var c = cast?[r.ToString()] as JObject;
            bool isCur = cur == r, isKilled = killed == r, isFaceUp = faceUp.Contains(r), isMine = myChars.Contains(r);
            Color bg = isCur ? Ui.Gold : isKilled ? Ui.Hex("#5a1c1c") : isFaceUp ? new Color(0.14f, 0.12f, 0.11f, 0.7f) : isMine ? new Color(0.18f, 0.42f, 0.25f, 0.88f) : Ui.FieldBg;
            var chip = Ui.Box(row, bg).Size(cw, ch);
            if (isCur)
            {
                var ol = Ui.Surface(chip).gameObject.AddComponent<Outline>();
                ol.effectColor = Ui.GoldHi;
                ol.effectDistance = new Vector2(1.5f, -1.5f);
            }
            Ui.Box(chip, Table.Robe(r)).At(0.5f, 1, 0, 0, cw, 3);
            if (c != null)
            {
                var ic = Ui.Rect(chip, "icon").At(0.5f, 0.5f, 0, -1, ch * 0.55f, ch * 0.55f).gameObject.AddComponent<RawImage>();
                ic.texture = Icon(Str(c, "key"));
                ic.color = isCur ? Ui.Ink : (isFaceUp || isKilled) ? new Color(1, 1, 1, 0.35f) : Color.white;
                ic.raycastTarget = false;
            }
            else Ui.Label(chip, "?", 14, isCur ? Ui.Ink : Ui.Muted, true).rectTransform.At(0.5f, 0.5f, 0, -2, cw, ch * 0.6f);
            Ui.Label(chip, r.ToString(), 10, isCur ? Ui.Ink : Ui.GoldHi, true, TextAnchor.UpperLeft).rectTransform.Fill(3, 0, 0, 3);
            string tag = isKilled ? "×" : robbed == r ? "-$" : bewitched == r ? "*" : warrants.Contains(r) ? (warrantSigned == r ? "L!" : "L?") : threats.Contains(r) ? (threatReal == r ? "T!" : "T?") : null;
            if (tag != null)
            {
                Color tc = isKilled ? Ui.Hex("#ff7b70") : robbed == r ? Ui.GoldHi : bewitched == r ? Ui.Hex("#c58bff") : Ui.Gold;
                Ui.Label(chip, tag, 10, tc, true, TextAnchor.LowerRight).rectTransform.Fill(0, 1, 2, 0);
            }
            var btn = chip.gameObject.AddComponent<Button>();
            btn.targetGraphic = Ui.Surface(chip);
            btn.onClick.AddListener(() =>
            {
                Sfx.Play("click");
                string nm = c == null ? $"{rank}·?" : $"{rank}·{Str(c, En ? "nameEn" : "name")}";
                var st = new List<string>();
                if (isMine) st.Add(T("Bạn", "You"));
                if (isCur) st.Add(T("Đang tới lượt", "Acting now"));
                if (isFaceUp) st.Add(T("Bị loại đầu vòng", "Face-up discard"));
                if (isKilled) st.Add(T("Bị ám sát", "Assassinated"));
                if (robbed == rank) st.Add(T("Bị trộm", "Robbed"));
                if (bewitched == rank) st.Add(T("Bị yểm bùa", "Bewitched"));
                if (warrants.Contains(rank)) st.Add(warrantSigned == rank ? T("Lệnh bắt thật", "Signed warrant") : T("Có lệnh bắt", "Warrant"));
                if (threats.Contains(rank)) st.Add(threatReal == rank ? T("Thư đe doạ thật", "Real threat") : T("Có thư đe doạ", "Threat"));
                string head = st.Count > 0 ? $"{nm} ({string.Join(", ", st)})" : nm;
                string desc = c != null ? (string)c[En ? "descEn" : "desc"] : T("Chưa lộ diện", "Not yet revealed");
                Toast($"{head}: {desc}");
            });
        }
        // Dòng trạng thái phụ ngay dưới thanh nhân vật: lượt chọn nhân vật / quỹ thuế / khán giả
        string sub = null;
        bool subGold = false;
        if ((string)game["phase"] == "draft" && game["draft"] is JObject d)
        {
            int actor = (int?)game["actor"] ?? -1;
            sub = actor == me ? T($"Vòng {game["round"]} · Tới lượt bạn chọn nhân vật!", $"Round {game["round"]} · Your turn to draft!")
                : actor >= 0 ? T($"Vòng {game["round"]} · {PName(actor)} đang chọn…", $"Round {game["round"]} · {PName(actor)} is drafting…") : null;
            subGold = actor == me;
        }
        else
        {
            var notes = new List<string>();
            if (me < 0) notes.Add(T("Đang xem (Khán giả)", "Spectating"));
            if (taxPool > 0) notes.Add(T($"Quỹ thuế: {taxPool} vàng", $"Tax pool: {taxPool} gold"));
            if (notes.Count > 0) sub = string.Join(" · ", notes);
        }
        if (sub != null)
        {
            var sb = Ui.Box(root, subGold ? new Color(0.32f, 0.23f, 0.06f, 0.94f) : Ui.Panel).At(Portrait ? 0.5f : 0, 1, x, y - (ch + 12), Portrait ? Mathf.Min(360, W - 24) : barW, 24);
            Ui.Label(sb, sub, 12, subGold ? Ui.GoldHi : Ui.Cream, subGold);
        }
    }

    // Phóng to / thu nhỏ / đặt lại góc nhìn: cột nút nhỏ sát mép phải — máy tính ở góc dưới (hàng bài ở giữa không chạm tới),
    // màn dọc nhỏ trên thanh lượt, màn ngang nhỏ trên hàng bài
    void ZoomBar()
    {
        float bw = Compact ? 60 : 52, bh = Compact ? 36 : 30;
        var p = Ui.Box(root, Ui.Panel).At(1, 0, -12, Portrait ? 292 : Compact ? 132 : 12, bw + 12, bh * 3 + 24);
        var col = Ui.Column(p, 6, 6);
        Ui.Btn(col, "+", () => table.Zoom(-2.5f), Ui.FieldBg, Ui.Cream, Compact ? 22 : 18).Size(bw, bh);
        Ui.Btn(col, "–", () => table.Zoom(2.5f), Ui.FieldBg, Ui.Cream, Compact ? 22 : 18).Size(bw, bh);
        Ui.Btn(col, T("Đặt lại", "Reset"), table.ResetView, Ui.FieldBg, Ui.Cream, Compact ? 12 : 11).Size(bw, bh);
    }

    void Speaker(RectTransform box, string sid)
    {
        var o = Ui.Surface(box).gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.4f, 1f, 0.55f, 0.95f);
        o.effectDistance = new Vector2(3, -3);
        o.enabled = false;
        speakers.Add((o, sid, false));
    }

    // Nhãn ghế người khác (ngoài mép bàn): nhỏ, mờ; tới lượt người đó thì sáng, to hơn, viền vàng. Bấm: xem thành phố
    RectTransform Seat(JToken p, int i)
    {
        bool acting = (int?)game["actor"] == i;
        int badges = (p["chars"] as JArray)?.Count ?? 0;
        float s = Portrait ? 0.52f : 0.60f; // nhãn gọn quanh bàn, không che khu đất
        var r = Ui.Box(root, acting ? new Color(0.3f, 0.22f, 0.07f, 0.96f) : Ui.Panel).At(0.5f, 0.5f, 0, 0, (228 + badges * 52) * s, 64 * s);
        r.anchorMin = r.anchorMax = Vector2.zero; // vị trí đặt theo pixel trong LateUpdate
        PlayerInfo(r, p, s);
        Speaker(r, (string)p["id"]);
        if (acting)
        {
            var o = Ui.Surface(r).gameObject.AddComponent<Outline>();
            o.effectColor = Ui.GoldHi;
            o.effectDistance = new Vector2(2, -2);
            r.localScale = Vector3.one * 1.06f;
        }
        else r.gameObject.AddComponent<CanvasGroup>().alpha = 0.68f;
        r.gameObject.AddComponent<Button>().onClick.AddListener(() => { sheet = "city" + i; Render(); });
        return r;
    }

    // Hàng bài dạng quạt ở mép dưới; tới lượt mình: chạm lá xây được để xây
    // Ô thông tin của mình (góc dưới trái): tên (+ vương miện), vàng / bài / công trình bằng icon,
    // huy hiệu nhân vật của mình; bấm để xem thành phố mình
    void Dock(JToken p, int me)
    {
        float ds = Portrait ? 0.92f : 0.84f;
        dockW = Mathf.Max(216, (228 + ((p["chars"] as JArray)?.Count ?? 0) * 52) * ds);
        // màn dọc nhỏ: lên trên (dưới thanh trên), rộng hết màn → hàng bài ở đáy được cả bề ngang
        var d = Portrait ? Ui.Box(root, Ui.Panel).At(0, 1, 12, -70, W - 24, 64) : Ui.Box(root, Ui.Panel).At(0, 0, 14, 12, dockW, 58);
        dock = d;
        d.gameObject.AddComponent<Button>().onClick.AddListener(() => { sheet = "city" + me; Render(); });
        PlayerInfo(d, p, ds);
        Speaker(d, id);
    }

    // Thông tin 1 người trong khung box: (vương miện +) tên ở trên, icon vàng / bài / công trình ở dưới,
    // huy hiệu nhân vật (của mình: mọi nhân vật; người khác: nhân vật đã lộ diện) bên phải. s = tỉ lệ cỡ
    void PlayerInfo(RectTransform box, JToken p, float s)
    {
        var ranks = (p["chars"] as JArray ?? new JArray()).Select(r => (int)r).ToList();
        float x0 = 54 * s, x = x0, badge = 50 * s, right = ranks.Count * (badge + 4 * s) + 8 * s;
        var av = AvatarOf(p);
        Ui.Avatar(box, 42 * s, Face(av)).At(0, 0.5f, 7 * s, 0, 42 * s, 42 * s);
        if ((bool?)p["hasCrown"] == true)
        {
            var crown = Ui.Rect(box, "crown").At(0, 1, x, -9 * s, 20 * s, 20 * s).gameObject.AddComponent<RawImage>();
            crown.texture = Icon("king");
            crown.color = Ui.GoldHi;
            crown.raycastTarget = false;
            x += 24 * s;
        }
        var nm = Ui.Label(box, Esc((string)p["name"]), Mathf.RoundToInt(15 * s + 1), Ui.Cream, true, TextAnchor.MiddleLeft);
        nm.rectTransform.At(0, 1, x, -6 * s, box.sizeDelta.x - x - right, 26 * s);
        nm.verticalOverflow = VerticalWrapMode.Truncate;
        var stats = Ui.Row(box, 4 * s);
        stats.At(0, 0, x0 - 2 * s, 7 * s, 170 * s, 26 * s);
        stats.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        void Stat(string icon, Color c, string text, float w)
        {
            var ri = Ui.Rect(stats, icon).gameObject.AddComponent<RawImage>();
            ri.texture = Icon(icon);
            ri.color = c;
            ri.raycastTarget = false;
            ri.Size(18 * s, 18 * s);
            Ui.Label(stats, text, Mathf.RoundToInt(15 * s + 1), Ui.Cream, true, TextAnchor.MiddleLeft).Size(w * s, 24 * s);
        }
        Stat("ui-gold", Ui.Gold, $"{p["gold"]}", 26);
        Stat("ui-cards", Ui.Cream, $"{p["handCount"]}", 22);
        Stat("ui-city", Ui.Cream, $"{p["citySize"]}/{game["target"]}", 40);
        for (int i = 0; i < ranks.Count; i++)
        {
            string key = Str((game["cast"] as JObject)?[ranks[i].ToString()], "key");
            Ui.Badge(box, badge, Table.Robe(ranks[i]), Icon(key)).At(1, 0.5f, -8 * s - i * (badge + 4 * s), 0, badge, badge);
        }
    }

    void Hand(bool mine)
    {
        var hand = (JArray)game["hand"];
        var costs = game["costs"] as JObject;
        int n = hand.Count;
        // màn ngang thấp: lá nhỏ lại (0,7) cho đỡ che khu đất của mình; tính vị trí theo đơn vị của hàng bài (wl = W / hs)
        float hs = Compact && !Portrait ? 0.7f : 1, wl = W / hs, dock = dockW / hs;
        float step = n > 1 ? Mathf.Clamp((wl - (Portrait ? 136 : 152)) / (n - 1), 30, 120) : 0, cx = 0;
        if (!Portrait && wl / 2 - (step * (n - 1) + 112) / 2 < dock + 30) // hàng bài đè ô thông tin của mình (màn hẹp) → dồn sang phải
        {
            float avail = wl - dock - 46;
            step = n > 1 ? Mathf.Clamp((avail - 112) / (n - 1), 26, 120) : 0;
            cx = dock + 30 + avail / 2 - wl / 2;
        }
        var area = Ui.Rect(root, "hand").At(0.5f, 0, cx * hs, 12, 0, 160);
        area.localScale = Vector3.one * hs;
        for (int i = 0; i < n; i++)
        {
            var c = hand[i];
            int cid = (int)c["id"], baseCost = (int?)c["cost"] ?? 0;
            var info = mine ? costs?[cid.ToString()] as JObject : null;
            int effCost = info != null ? (int?)info["cost"] ?? baseCost : baseCost;
            bool normal = info?["why"]?.Type == JTokenType.Null, alt = info?["destroy"] is JArray || info?["den"] != null;
            bool can = normal || alt;
            string why = mine && !can && info != null ? (string)(En ? info["whyEn"] ?? info["why"] : info["why"]) : null;
            Action click = can
                ? alt ? () => { payCard = cid; skill = "pay"; picks.Clear(); Render(); } : () => Act("build", "cardId", cid)
                : why != null ? () => { Sfx.Play("error"); Toast(why); } : (Action)null;
            float off = i - (n - 1) / 2f;
            var card = Ui.Card(area, Name(c), effCost, (string)c["color"], Desc(c), click, ArtOf(c), TintOf(c));
            if (effCost < baseCost && card.Find("coin") is Transform coin)
            {
                coin.GetComponent<Image>().color = Ui.District("green");
                coin.GetComponentInChildren<Text>().color = Color.white;
            }
            if (mine && info?["borrow"] is JObject br)
            {
                var bp = Ui.Box(card, Ui.District("purple")).At(0.5f, 0, 0, 4, 98, 17);
                Ui.Label(bp, T($"Mượn {br["n"]} vàng", $"Borrow {br["n"]}g"), 10, Color.white, true);
            }
            if (why != null)
            {
                var wp = Ui.Box(card, new Color(0.45f, 0.1f, 0.08f, 0.92f)).At(0.5f, 0, 0, 4, 102, 18);
                var wlabel = Ui.Label(wp, why, 10, Color.white, true);
                wlabel.rectTransform.Fill(4, 1, 4, 1);
                wlabel.verticalOverflow = VerticalWrapMode.Truncate;
                wlabel.resizeTextForBestFit = true;
                wlabel.resizeTextMinSize = 7;
                wlabel.resizeTextMaxSize = 10;
            }
            card.At(0.5f, 0, off * step, -off * off * 1.5f, 112, 160);
            card.localRotation = Quaternion.Euler(0, 0, -off * 2.5f);
            var hv = card.gameObject.AddComponent<Hover>();
            if (!handSeen.Contains(cid)) hv.enter = new Vector2(0, 260); // lá mới rút: bay từ trên xuống vào tay
            if (mine && !can) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.62f;
        }
        handSeen.Clear();
        foreach (var c in hand) handSeen.Add((int)c["id"]);
    }

    void TurnBar(JObject t)
    {
        try
        {
            if (t["drawn"] is JArray drawn && drawn.Count > 0)
            {
                var g = Popup(T($"Chọn {Str(t, "keepLeft")} lá giữ lại", $"Keep {Str(t, "keepLeft")} card(s)"), drawn.Count, 112, 160);
                foreach (var c in drawn)
                {
                    int cid = GetInt(c, "id") ?? 0;
                    Ui.Card(g, Name(c), GetInt(c, "cost") ?? 0, Str(c, "color"), Desc(c), () => Act("keepCard", "cardId", cid), ArtOf(c), TintOf(c));
                }
                return;
            }
            // Bước bắt buộc sau kỹ năng: Thầy phép lấy 1 lá vừa xem, Nhà tiên tri trả bài cho từng người
            if (GetVal(t, "peek") is JObject pk && pk["cards"] is JArray peek) { WizardTake(GetInt(pk, "target") ?? 0, peek); return; }
            if (t["seerGive"] is JArray give && give.Count > 0) { SeerGive((int)(give[0] is JValue jvG ? jvG : give[0])); return; }
            string key = Str(t, "key");
            bool acted = Bool(t, "actionTaken") == true;
            int meIdx = GetInt(game, "me") ?? -1;
            var playersArr = game["players"] as JArray;
            var me = meIdx >= 0 && playersArr != null && meIdx < playersArr.Count ? playersArr[meIdx] : null;
            var left = new List<string>(); // quyền còn chưa dùng (kết thúc lượt sớm thì hỏi lại)
            var costs = game["costs"] as JObject;
            if (acted && me != null && (game["hand"] as JArray ?? new JArray()).Any(c => costs?[Str(c, "id") ?? ""] is JObject info && info["why"]?.Type == JTokenType.Null))
                left.Add(T("xây công trình", "build a district"));
        RectTransform bar;
        if (Portrait)
        {
            // Màn dọc nhỏ: lưới 2 cột ngay trên hàng bài, xếp từ góc dưới phải → nút Kết thúc lượt (đưa lên đầu) luôn đứng 1 chỗ
            bar = Ui.Grid(root, (W - 32) / 2, 44, 2).At(0.5f, 0, 0, 180, W - 24, 200);
            var gl = bar.GetComponent<GridLayoutGroup>();
            gl.spacing = new Vector2(8, 8);
            gl.startCorner = GridLayoutGroup.Corner.LowerRight;
            gl.childAlignment = TextAnchor.LowerCenter;
        }
        else bar = Ui.Bar(root).At(0.5f, 0, 0, Compact ? 132 : 186, 0, 64);
        if (W >= 760) // màn dọc hẹp: bỏ nhãn cho đủ chỗ các nút
            Ui.Label(bar, acted ? T("Chạm lá bài để xây", "Tap a card to build") : T("Nhận tài nguyên:", "Gather resources:"), 15, Ui.Muted).Size(150, 48);
        if (!acted)
        {
            Ui.Btn(bar, T("+2 vàng", "+2 gold"), () => Act("takeGold")).Size(110, 48);
            Ui.Btn(bar, T("Rút bài", "Draw cards"), () => Act("drawCards"), Ui.Cream).Size(120, 48);
        }
        if (Bool(t, "threat") == true)
        {
            Ui.Btn(bar, T("Trả nửa vàng", "Pay half"), () => Emit("action", new JObject { ["type"] = "threat", ["pay"] = true })).Size(140, 48);
            Ui.Btn(bar, T("Từ chối", "Refuse"), () => Emit("action", new JObject { ["type"] = "threat", ["pay"] = false }), Ui.Cream).Size(100, 48);
        }
        var ch = (game["cast"] as JObject)?[Str(t, "rank") ?? ""] as JObject;
        if (ch?["color"]?.Type == JTokenType.String && Bool(t, "incomeTaken") != true)
        {
            var col = Ui.District(Str(ch, "color"));
            left.Add(T("thu thuế", "collect taxes"));
            if (Str(ch, "income") == "choose") // Tu viện trưởng: thu bằng vàng hoặc bằng bài (server tự giới hạn số lượng)
            {
                Ui.Btn(bar, T("Thuế: vàng", "Taxes: gold"), () => Emit("action", new JObject { ["type"] = "income", ["gold"] = 99 }), col, Color.white).Size(120, 48);
                Ui.Btn(bar, T("Thuế: bài", "Taxes: cards"), () => Emit("action", new JObject { ["type"] = "income", ["gold"] = 0 }), col, Color.white).Size(120, 48);
            }
            else Ui.Btn(bar, T("Thu thuế", "Taxes"), () => Act("income"), col, Color.white).Size(110, 48);
        }
        if (ACTIVE.Contains(key) && Bool(t, "abilityUsed") != true) // Nhà tiên tri, Học giả không cần chọn gì: bấm là dùng
        {
            left.Add(T("dùng kỹ năng", "use your ability"));
            Ui.Btn(bar, T("Kỹ năng", "Ability"), () => { if (key == "seer" || key == "scholar") Act("ability"); else OpenSkill(key); }, Ui.Danger, Color.white).Size(110, 48);
        }
        if (me != null && Has(me, "laboratory") && Bool(t, "labUsed") != true)
        {
            left.Add(T("dùng Phòng thí nghiệm", "use the Laboratory"));
            Ui.Btn(bar, T("Phòng thí nghiệm", "Laboratory"), () => OpenSkill("lab"), Ui.District("purple"), Color.white, 14).Size(140, 48);
        }
        if (me != null && Has(me, "museum") && Bool(t, "museumUsed") != true && ((JArray)game["hand"]).Count > 0)
        {
            left.Add(T("dùng Bảo tàng", "use the Museum"));
            Ui.Btn(bar, T("Bảo tàng", "Museum"), () => OpenSkill("museum"), Ui.District("purple"), Color.white).Size(110, 48);
        }
        if ((game["armory"] as JArray)?.Count > 0)
            Ui.Btn(bar, T("Kho vũ khí", "Armory"), () => OpenSkill("armory"), Ui.District("purple"), Color.white).Size(110, 48);
        if (me != null && Has(me, "smithy") && Bool(t, "smithyUsed") != true)
        {
            left.Add(T("dùng Lò rèn", "use the Smithy"));
            Ui.Btn(bar, T("Lò rèn", "Smithy"), () => Act("smithy"), Ui.District("purple"), Color.white).Size(100, 48);
        }
        if (t["spied"] is JObject)
            Ui.Btn(bar, T("Bài đã do thám", "Spied hand"), () => OpenSkill("spied"), Ui.District("green"), Color.white, 14).Size(136, 48);
        var end = Ui.Btn(bar, T("Kết thúc lượt", "End turn"), () =>
        {
            // Hoàng đế bắt buộc trao vương miện (server từ chối kết thúc lượt) → mở luôn kỹ năng thay vì hỏi
            if (key == "emperor" && Bool(t, "abilityUsed") != true) { Toast(T("Hoàng đế phải trao vương miện trước khi kết thúc lượt", "The Emperor must give away the crown before ending the turn")); OpenSkill(key); }
            else if (left.Count == 0) Act("endTurn");
            else Ask(T($"Bạn vẫn còn có thể {string.Join(", ", left)}.\nVẫn kết thúc lượt?", $"You can still {string.Join(", ", left)}.\nEnd your turn anyway?"),
                T("Kết thúc lượt", "End turn"), () => Act("endTurn"), true);
        }, Ui.FieldBg, Ui.Cream).Size(140, 48);
        end.interactable = acted;
        if (Portrait) end.transform.SetAsFirstSibling();
        barNow = skillTurn;
        if (barNow != barShown) Anim.Pop(bar, new Vector2(0, -90)); // đầu lượt: thanh nút trượt từ dưới lên
        if (skill != null) SkillPopup();
        }
        catch (Exception ex)
        {
            Debug.LogError($"TurnBar lỗi: {ex}");
            Toast(T("Lỗi hiển thị lượt chơi", "Turn display error"));
        }
    }

    void OpenSkill(string s) { skill = s; picks.Clear(); Render(); }
    void CloseSkill() { skill = null; picks.Clear(); Render(); }

    // Gửi kỹ năng (hoặc hành động phụ như laboratory) rồi đóng cửa sổ
    void UseSkill(JObject a, string type = "ability")
    {
        a["type"] = type;
        skill = null;
        picks.Clear();
        Emit("action", a);
        Render();
    }

    // Cửa sổ kỹ năng theo nhân vật; kỹ năng nhiều bước dùng picks để nhớ bước trước
    void SkillPopup()
    {
        var tg = game["targets"] as JObject;
        var players = (JArray)game["players"];
        int me = (int)game["me"];
        var others = Enumerable.Range(0, players.Count).Where(i => i != me).ToList();
        var opts = new List<(string label, Action go, bool on)>();
        string title;
        switch (skill)
        {
            case "magistrate":
            case "blackmailer":
                int need = skill == "magistrate" ? 3 : 2;
                if (picks.Count < need) // bước 1: chọn đủ số nhân vật (bấm lại để bỏ)
                {
                    title = skill == "magistrate" ? T("Đặt lệnh bắt lên 3 nhân vật", "Place warrants on 3 characters") : T("Gửi thư đe dọa tới 2 nhân vật", "Threaten 2 characters");
                    foreach (int r in Ints(tg?["ranks"])) opts.Add((CharName(r), () => { if (!picks.Remove(r)) picks.Add(r); Render(); }, picks.Contains(r)));
                }
                else // bước 2: lá nào là thật
                {
                    title = skill == "magistrate" ? T("Lệnh nào có chữ ký?", "Which warrant is signed?") : T("Thư nào là thật?", "Which threat is real?");
                    foreach (int r in picks) opts.Add((CharName(r), () => UseSkill(new JObject { ["targets"] = new JArray(picks), [skill == "magistrate" ? "signed" : "flower"] = r }), false));
                }
                break;
            case "spy":
                if (picks.Count == 0)
                {
                    title = T("Do thám ai?", "Spy on whom?");
                    foreach (int pi in others) opts.Add((PName(pi), () => { picks.Add(pi); Render(); }, false));
                }
                else
                {
                    title = T("Đoán màu nào? Mỗi lá đúng màu: lấy 1 vàng + rút 1 lá", "Name a color: each match takes 1 gold + draws 1 card");
                    foreach (var c in COLORS) opts.Add((ColorName(c), () => UseSkill(new JObject { ["target"] = picks[0], ["color"] = c }), false));
                }
                break;
            case "magician":
                title = T("Đổi toàn bộ bài với ai — hoặc đổi lá với chồng bài", "Swap hands with whom — or redraw cards");
                foreach (int pi in others) opts.Add(($"{PName(pi)} · {players[pi]["handCount"]} {T("lá", "cards")}", () => UseSkill(new JObject { ["mode"] = "swap", ["target"] = pi }), false));
                opts.Add((T("Đổi lá với chồng bài", "Redraw cards"), () => OpenSkill("redraw"), true));
                break;
            case "redraw":
                HandPick(T("Chọn các lá muốn đổi", "Choose cards to redraw"), true, () => UseSkill(new JObject { ["mode"] = "redraw", ["cardIds"] = new JArray(picks) }));
                return;
            case "lab":
                HandPick(T("Bỏ 1 lá để nhận 2 vàng", "Discard 1 card for 2 gold"), false, null);
                return;
            case "museum":
                HandPick(T("Úp 1 lá dưới Bảo tàng (+1 điểm cuối ván)", "Place 1 card under the Museum (+1 point at the end)"), false, null, "museum");
                return;
            case "pay": // Giàn giáo / Nghĩa trang: phá 1 công trình thay vàng; Hang trộm: bỏ lá thay vàng
                var pc = (game["costs"] as JObject)?[payCard.ToString()] as JObject;
                if (pc == null) { CloseSkill(); return; }
                title = T("Trả thế nào?", "How to pay?");
                if (pc["why"]?.Type == JTokenType.Null) opts.Add((T($"Trả {pc["cost"]} vàng", $"Pay {pc["cost"]} gold"), () => { skill = null; Act("build", "cardId", payCard); }, true));
                foreach (int did in Ints(pc["destroy"]))
                    opts.Add((T($"Phá {CityName(me, did)} (miễn phí)", $"Destroy {CityName(me, did)} (free)"), () => UseSkill(new JObject { ["cardId"] = payCard, ["destroyId"] = did }, "build"), false));
                if (pc["den"] != null) opts.Add((T("Trả bằng lá bài…", "Pay with cards…"), () => { skill = "den"; picks.Clear(); Render(); }, false));
                break;
            case "den":
                var dc = (game["costs"] as JObject)?[payCard.ToString()] as JObject;
                int dcost = (int?)((JArray)game["hand"]).FirstOrDefault(h => (int)h["id"] == payCard)?["cost"] ?? 0;
                HandPick(T("Chọn lá bỏ thay vàng (1 lá = 1 vàng)", "Choose cards to discard (1 card = 1 gold)"), true,
                    () => UseSkill(new JObject { ["cardId"] = payCard, ["cardIds"] = new JArray(picks) }, "build"), null,
                    T($"Bỏ {picks.Count} lá + {Mathf.Max(0, dcost - picks.Count)} vàng", $"{picks.Count} cards + {Mathf.Max(0, dcost - picks.Count)} gold"), payCard, (int?)dc?["den"] ?? 0);
                return;
            case "armory":
                title = T("Phá công trình nào? (phá luôn Kho vũ khí)", "Destroy which district? (the Armory is destroyed too)");
                foreach (var e in game["armory"] as JArray ?? new JArray())
                {
                    int ti = (int)e["target"], cid = (int)e["cardId"];
                    opts.Add(($"{PName(ti)}: {CityName(ti, cid)}", () => UseSkill(new JObject { ["target"] = ti, ["cardId"] = cid }, "armory"), false));
                }
                break;
            case "wizard":
                title = T("Xem bài của ai? (lấy 1 lá)", "Look at whose hand? (take 1 card)");
                foreach (int pi in others.Where(i => (int?)players[i]["handCount"] > 0)) opts.Add(($"{PName(pi)} · {players[pi]["handCount"]} {T("lá", "cards")}", () => UseSkill(new JObject { ["target"] = pi }), false));
                break;
            case "spied":
                if (GetVal(game["turn"], "spied") is JObject sp && sp["cards"] is JArray sc)
                {
                    int sti = (int)sp["target"];
                    var g = Popup(T($"Bài của {PName(sti)} ({sc.Count} lá · đoán {ColorName((string)sp["color"])})", $"{PName(sti)}'s hand ({sc.Count} cards · named {ColorName((string)sp["color"])})"),
                        Mathf.Max(1, sc.Count), 112, 160, true);
                    if (sc.Count == 0) Ui.Label(g, T("Không có lá nào trên tay", "No cards in hand"), 14, Ui.Muted);
                    foreach (var c in sc) Ui.Card(g, Name(c), (int?)c["cost"] ?? 0, (string)c["color"], Desc(c), null, ArtOf(c), TintOf(c));
                    Ui.Btn(popBar, T("Đóng", "Close"), CloseSkill, Ui.FieldBg, Ui.Cream).Size(110, 44);
                    return;
                }
                CloseSkill();
                return;
            case "emperor":
            case "abbot":
                title = skill == "emperor" ? T("Trao vương miện cho ai?", "Give the crown to whom?") : T("Ai đưa bạn 1 vàng?", "Who gives you 1 gold?");
                foreach (int pi in Ints(tg?[skill])) opts.Add((PName(pi), () => UseSkill(new JObject { ["target"] = pi }), false));
                break;
            case "navigator":
                title = T("Nhận thêm (không được xây trong lượt này)", "Gain (you cannot build this turn)");
                opts.Add((T("+4 vàng", "+4 gold"), () => UseSkill(new JObject { ["mode"] = "gold" }), true));
                opts.Add((T("+4 lá bài", "+4 cards"), () => UseSkill(new JObject { ["mode"] = "cards" }), false));
                break;
            case "warlord":
            case "marshal":
                title = skill == "warlord" ? T("Phá công trình nào?", "Destroy which district?") : T("Lấy công trình nào? (trả tiền cho chủ)", "Seize which district? (pay its owner)");
                foreach (var e in game[skill == "warlord" ? "destroyable" : "seizable"] as JArray ?? new JArray())
                {
                    int ti = (int)e["target"], cid = (int)e["cardId"];
                    opts.Add(($"{PName(ti)}: {CityName(ti, cid)} · {e["cost"]} {T("vàng", "gold")}", () => UseSkill(new JObject { ["target"] = ti, ["cardId"] = cid }), false));
                }
                break;
            case "diplomat":
                var sw = game["swappable"] as JArray ?? new JArray();
                if (picks.Count == 0)
                {
                    title = T("Đổi lấy công trình nào?", "Take which district?");
                    for (int i = 0; i < sw.Count; i++)
                    {
                        int k = i;
                        opts.Add(($"{PName((int)sw[i]["target"])}: {CityName((int)sw[i]["target"], (int)sw[i]["cardId"])} · {T("từ", "from")} {sw[i]["cost"]} {T("vàng", "gold")}", () => { picks.Add(k); Render(); }, false));
                    }
                }
                else
                {
                    var e = sw[picks[0]];
                    title = T("Đưa công trình nào của bạn?", "Give which of your districts?");
                    foreach (var m in e["mine"]) opts.Add(($"{CityName(me, (int)m["cardId"])} · {m["cost"]} {T("vàng", "gold")}",
                        () => UseSkill(new JObject { ["target"] = e["target"], ["cardId"] = e["cardId"], ["myCardId"] = m["cardId"] }), false));
                }
                break;
            case "artist":
                title = T("Trang trí công trình nào? (1 vàng, +1 điểm)", "Beautify which district? (1 gold, +1 point)");
                foreach (var c in players[me]["city"].Where(c => c["beauty"] == null || c["beauty"].Type == JTokenType.Null))
                {
                    int cid = (int)c["id"];
                    opts.Add((Name(c), () => UseSkill(new JObject { ["cardId"] = cid }), false));
                }
                break;
            default: // Sát thủ, Kẻ trộm, Phù thuỷ: chọn 1 nhân vật
                title = skill switch
                {
                    "assassin" => T("Ám sát nhân vật nào?", "Murder which character?"),
                    "thief" => T("Trộm nhân vật nào?", "Rob which character?"),
                    _ => T("Yểm bùa nhân vật nào?", "Bewitch which character?"),
                };
                foreach (int r in Ints(tg?["ranks"])) opts.Add((CharName(r), () => UseSkill(new JObject { ["target"] = r }), false));
                break;
        }
        Choices(title, opts);
    }

    // Cửa sổ chọn 1 mục (mục đã chọn / gợi ý tô vàng); luôn có nút Đóng
    void Choices(string title, List<(string label, Action go, bool on)> opts)
    {
        var g = Popup(title, opts.Count + 1, 210, 52);
        foreach (var (label, go, on) in opts) Ui.Btn(g, label, go, on ? Ui.Gold : Ui.Wood, on ? Ui.Ink : Ui.Cream, 15);
        Ui.Btn(g, T("Đóng", "Close"), CloseSkill, Ui.FieldBg, Ui.Cream, 15);
    }

    // Chọn lá trên tay: nhiều lá + nút xác nhận (Pháp sư đổi lá) hoặc 1 lá (Phòng thí nghiệm)
    void HandPick(string title, bool multi, Action confirm, string single = "laboratory", string confirmText = null, int skip = -1, int max = 99)
    {
        var hand = ((JArray)game["hand"]).Where(c => (int)c["id"] != skip).ToList();
        var g = Popup(title, hand.Count, 112, 160, true);
        foreach (var c in hand)
        {
            int cid = (int)c["id"];
            var card = Ui.Card(g, Name(c), (int?)c["cost"] ?? 0, (string)c["color"], Desc(c),
                multi ? () => { if (!picks.Remove(cid) && picks.Count < max) picks.Add(cid); Render(); } : (Action)(() => UseSkill(new JObject { ["cardId"] = cid }, single)), ArtOf(c), TintOf(c));
            if (picks.Contains(cid)) Ui.Selected(card);
        }
        if (multi) Ui.Btn(popBar, confirmText ?? T($"Đổi {picks.Count} lá", $"Redraw {picks.Count}"), confirm).Size(170, 44).interactable = picks.Count > 0;
        Ui.Btn(popBar, T("Đóng", "Close"), CloseSkill, Ui.FieldBg, Ui.Cream).Size(110, 44);
    }

    // Thầy phép: lấy 1 lá vừa xem — giữ trên tay hoặc xây ngay
    void WizardTake(int from, JArray cards)
    {
        var g = Popup(T($"Lấy 1 lá của {PName(from)}", $"Take 1 card from {PName(from)}"), cards.Count, 112, 160, true);
        foreach (var c in cards)
        {
            int cid = (int)c["id"];
            Ui.Card(g, Name(c), (int?)c["cost"] ?? 0, (string)c["color"], Desc(c), () => Emit("action", new JObject { ["type"] = "wizardTake", ["cardId"] = cid, ["build"] = wizBuild }), ArtOf(c), TintOf(c));
        }
        Ui.Btn(popBar, T("Giữ trên tay", "Keep in hand"), () => { wizBuild = false; Render(); }, wizBuild ? Ui.FieldBg : Ui.Gold, wizBuild ? Ui.Cream : Ui.Ink).Size(150, 44);
        Ui.Btn(popBar, T("Xây ngay", "Build now"), () => { wizBuild = true; Render(); }, wizBuild ? Ui.Gold : Ui.FieldBg, wizBuild ? Ui.Ink : Ui.Cream).Size(130, 44);
    }

    // Nhà tiên tri: trả 1 lá cho từng người đã bị lấy bài
    void SeerGive(int to)
    {
        var hand = (JArray)game["hand"];
        var g = Popup(T($"Trả 1 lá cho {PName(to)}", $"Give 1 card to {PName(to)}"), hand.Count, 112, 160);
        foreach (var c in hand)
        {
            int cid = (int)c["id"];
            Ui.Card(g, Name(c), (int?)c["cost"] ?? 0, (string)c["color"], Desc(c), () => Act("give", "cardId", cid), ArtOf(c), TintOf(c));
        }
    }

    // Nhà hát: đổi 1 nhân vật của mình lấy 1 nhân vật úp (ngẫu nhiên) của người khác, hoặc không đổi. Không có nút Đóng
    void Theater(JObject th)
    {
        var mineChars = Ints(game["players"][(int)game["me"]]["chars"]).ToList();
        bool pickChar = mineChars.Count > 1 && picks.Count == 0; // 2–3 người: chọn nhân vật đem đổi trước
        var targets = Ints(th["targets"]).ToList();
        var g = Popup(pickChar ? T("Nhà hát: đổi nhân vật nào của bạn?", "Theater: swap which of your characters?") : T("Nhà hát: đổi với ai? (lấy ngẫu nhiên 1 nhân vật úp)", "Theater: swap with whom? (random face-down character)"),
            (pickChar ? mineChars.Count : targets.Count) + 1, 210, 52);
        if (pickChar) foreach (int r in mineChars) Ui.Btn(g, CharName(r), () => { picks.Add(r); Render(); }, Ui.Wood, Ui.Cream, 15);
        else foreach (int ti in targets)
            {
                var a = new JObject { ["type"] = "theater", ["target"] = ti };
                if (picks.Count > 0) a["rank"] = picks[0];
                Ui.Btn(g, PName(ti), () => { picks.Clear(); Emit("action", a); }, Ui.Wood, Ui.Cream, 15);
            }
        Ui.Btn(g, T("Không đổi", "Don't swap"), () => { picks.Clear(); Emit("action", new JObject { ["type"] = "theater" }); }, Ui.FieldBg, Ui.Cream, 15);
    }

    void Picker(JArray opts)
    {
        bool discard = Bool(GetVal(game, "draft"), "awaitingDiscard") == true;
        var g = Popup(discard ? T("Chọn 1 nhân vật để bỏ úp", "Discard a character face down") : T("Chọn nhân vật của bạn", "Choose your character"), opts.Count, 140, 200);
        foreach (var o in opts)
        {
            int r = (int)o;
            var c = (game["cast"] as JObject)?[r.ToString()] as JObject;
            Ui.Card(g, c == null ? "?" : (string)c[En ? "nameEn" : "name"], r, (string)c?["color"], c == null ? "" : (string)c[En ? "descEn" : "desc"], () => Act("pick", "rank", r),
                c == null ? null : Icon((string)c["key"]), c == null ? (Color?)null : Table.Robe(r));
        }
    }

    // Kết thúc ván: bảng điểm ở dưới (chừa chỗ cho bục vinh danh giữa bàn) — mỗi người 1 dòng: hạng (huy hiệu vàng / bạc / đồng),
    // avatar, tên, tổng; dòng nhỏ tách điểm (công trình, đủ 5 màu, về đích, công trình tím). Chủ phòng: Chơi lại / Về phòng chờ
    bool restart; // bấm Chơi lại: về phòng chờ xong thì tự bắt đầu ván mới
    void Results()
    {
        var res = game["results"] as JArray;
        if (res == null) return;
        var players = (JArray)game["players"];
        float pw = Mathf.Min(560, W - 24), rh = 50;
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0, 0, 12, pw, 118 + res.Count * (rh + 4));
        popNow = "results";
        if (popShown != popNow) Anim.Pop(p, new Vector2(0, -60));
        Ui.Label(p, T("Kết thúc ván", "Game over"), 24, Ui.GoldHi, true).rectTransform.At(0.5f, 1, 0, -8, pw - 20, 36);
        Color[] medal = { Ui.Hex("#e8b54f"), Ui.Hex("#c9ced6"), Ui.Hex("#c07a3a") };
        for (int i = 0; i < res.Count; i++)
        {
            var r = res[i];
            var row = Ui.Rect(p, "row").At(0.5f, 1, 0, -48 - i * (rh + 4), pw - 24, rh);
            if ((int?)r["pi"] == (int?)game["me"]) row.gameObject.AddComponent<Image>().color = new Color(1, 0.85f, 0.5f, 0.1f); // dòng của mình
            var rank = Ui.Box(row, i < 3 ? medal[i] : Ui.FieldBg).At(0, 0.5f, 2, 0, 32, 32);
            Ui.Label(rank, (i + 1).ToString(), 17, i < 3 ? Ui.Ink : Ui.Cream, true);
            var pl = players[(int)r["pi"]];
            var av = AvatarOf(pl);
            Ui.Avatar(row, 36, Face(av)).At(0, 0.5f, 42, 0, 36, 36);
            Ui.Label(row, Esc((string)r["name"]), 17, Ui.Cream, true, TextAnchor.MiddleLeft).rectTransform.At(0, 1, 86, -2, pw - 200, 24);
            var parts = new List<string> { T($"Công trình {r["base"]}", $"Districts {r["base"]}") };
            if ((int?)r["colorBonus"] > 0) parts.Add(T($"Đủ 5 màu +{r["colorBonus"]}", $"5 colors +{r["colorBonus"]}"));
            if ((int?)r["completeBonus"] > 0) parts.Add(T($"Về đích +{r["completeBonus"]}", $"Finished +{r["completeBonus"]}"));
            if ((int?)r["extra"] > 0) parts.Add(T($"Công trình tím +{r["extra"]}", $"Unique +{r["extra"]}"));
            var detail = Ui.Label(row, string.Join(" · ", parts), 12, Ui.Muted, false, TextAnchor.MiddleLeft);
            detail.rectTransform.At(0, 0, 86, 2, pw - 200, 22);
            detail.resizeTextForBestFit = true;
            detail.resizeTextMinSize = 9;
            detail.resizeTextMaxSize = 12;
            Ui.Label(row, $"{r["total"]}", 26, i == 0 ? Ui.GoldHi : Ui.Cream, true, TextAnchor.MiddleRight).rectTransform.At(1, 0.5f, -6, 0, 90, rh);
        }
        var bar = Ui.Row(p, 12).At(0.5f, 0, 0, 12, pw - 24, 44);
        if ((string)roomInfo["hostId"] == id)
        {
            Ui.Btn(bar, T("Chơi lại", "Play again"), () => { restart = true; Emit("backToLobby"); }).Size(160, 44);
            Ui.Btn(bar, T("Về phòng chờ", "Back to lobby"), () => Emit("backToLobby"), Ui.Cream).Size(170, 44);
        }
        else Ui.Label(bar, T("Chờ chủ phòng chơi lại…", "Waiting for the host…"), 15, Ui.Muted).Size(pw - 40, 44);
    }

    // Cửa sổ giữa màn: tiêu đề + lưới n ô (tự xuống hàng theo bề ngang màn); bar: thêm hàng nút dưới đáy (popBar)
    RectTransform Popup(string title, int n, float cw, float ch, bool bar = false)
    {
        int cols = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(W - 24, 1000) - 20) / (cw + 12)), 1, Mathf.Max(n, 1));
        int rows = Mathf.CeilToInt(n / (float)cols);
        float w = Mathf.Max(cols * (cw + 12) + 20, 340), extra = bar ? 60 : 0, h = rows * (ch + 12) + 66 + extra;
        // Màn nhỏ / nhiều lá: thu cả cửa sổ cho vừa dưới thanh trên (được đè lên hàng bài); hạ xuống nếu cửa sổ cao chạm thanh trên
        float fit = Mathf.Min(1, (H - 90) / h, (W - 16) / w);
        var p = Ui.Box(root, Ui.Panel).At(0.5f, 0.5f, 0, Mathf.Min(60, H / 2 - 70 - h * fit / 2), w, h);
        p.localScale = Vector3.one * fit;
        popNow = title;
        if (title != popShown) Anim.Pop(p);
        Ui.Label(p, title, 21, Ui.GoldHi, true).rectTransform.At(0.5f, 1, 0, -12, w - 20, 36);
        if (bar)
        {
            popBar = Ui.Row(p, 10);
            popBar.anchorMin = Vector2.zero;
            popBar.anchorMax = new Vector2(1, 0);
            popBar.pivot = new Vector2(0.5f, 0);
            popBar.sizeDelta = new Vector2(-32, 44);
            popBar.anchoredPosition = new Vector2(0, 14);
        }
        return Ui.Grid(p, cw, ch, cols).Fill(16, 16 + extra, 16, 58);
    }

    void TopBar()
    {
        bool isMember = (roomInfo?["members"] as JArray)?.Any(m => (string)m["id"] == id) == true;
        float bh = Compact ? 40 : 34;
        int fs = Compact ? 16 : 14;
        var right = Ui.Bar(root).At(1, 1, -12, -12, 0, Compact ? 52 : 44);
        // Đồng hồ đếm giờ chỉ hiện khi tới mình (chọn nhân vật / hành động) — lượt người khác không để ô trống
        clock = deadline > 0 && game != null && (int?)game["actor"] == (int?)game["me"] ? Ui.Label(right, "", Compact ? 18 : 16, Ui.GoldHi, true).Size(50, bh) : null;
        if (clock) lastTick = -1;
        if (roomInfo != null)
        {
            int unread = (roomInfo["chat"] as JArray ?? new JArray()).Count(m => (double)m["at"] > chatSeenAt);
            Ui.Btn(right, unread > 0 && sheet != "chat" ? $"Chat ({unread})" : "Chat", () => Toggle("chat"), sheet == "chat" ? Ui.Gold : unread > 0 ? Ui.Danger : Ui.FieldBg, sheet == "chat" ? Ui.Ink : Ui.Cream, fs).Size(unread > 0 ? 88 : 64, bh);
            if (isMember)
                Ui.Btn(right, T("Biểu cảm", "Emote"), () => { emotePick = !emotePick; menu = false; Render(); },
                    emotePick ? Ui.Gold : Ui.FieldBg, emotePick ? Ui.Ink : Ui.Cream, fs).Size(88, bh);
        }
        // Màn nhỏ: các nút còn lại gom vào Menu — bấm mở 1 cột nút ngay dưới thanh, chọn xong thì đóng
        bool log = roomInfo != null && game != null;
        bool voice = Voice.Supported && isMember;
        var more = right;
        float bw = 0; // bề ngang nút trong cột Menu (0 = nút trên thanh, giữ cỡ riêng từng nút)
        if (Compact)
        {
            Ui.Btn(right, "Menu", () => { menu = !menu; emotePick = false; Render(); }, menu ? Ui.Gold : Ui.FieldBg, menu ? Ui.Ink : Ui.Cream, fs).Size(80, bh);
            if (!menu) return;
            int n = 4 + (log ? 1 : 0) + (room != null ? 1 : 0) + (voice ? (Voice.On ? 2 : 1) : 0);
            more = Ui.Column(Ui.Box(root, Ui.Panel).At(1, 1, -12, -70, 180, n * 48 + 12), 8, 6);
            bw = 168;
        }
        Action M(Action a) => () => { menu = false; a(); };
        if (voice && !Voice.On) // thoại: Join phải gọi ngay trong cú bấm (trình duyệt xin quyền micro)
            Ui.Btn(more, Voice.Busy ? T("Đang bật…", "Starting…") : T("Thoại", "Voice"), M(Voice.Join), Ui.District("green"), Color.white, fs).Size(bw > 0 ? bw : 72, bh).interactable = !Voice.Busy;
        if (voice && Voice.On)
        {
            Ui.Btn(more, Voice.Muted ? T("Bật mic", "Unmute") : T("Tắt mic", "Mute mic"), M(() => Voice.SetMuted(!Voice.Muted)), Voice.Muted ? Ui.Danger : Ui.District("green"), Color.white, fs).Size(bw > 0 ? bw : 84, bh);
            Ui.Btn(more, T("Rời thoại", "Leave voice"), M(Voice.Leave), Ui.FieldBg, Ui.Cream, fs).Size(bw > 0 ? bw : 94, bh);
        }
        if (log) Ui.Btn(more, T("Nhật ký", "Log"), M(() => Toggle("log")), sheet == "log" ? Ui.Gold : Ui.FieldBg, sheet == "log" ? Ui.Ink : Ui.Cream, fs).Size(bw > 0 ? bw : 82, bh);
        Ui.Btn(more, T("Luật", "Rules"), M(() => Toggle("rules")), sheet == "rules" ? Ui.Gold : Ui.FieldBg, sheet == "rules" ? Ui.Ink : Ui.Cream, fs).Size(bw > 0 ? bw : 62, bh);
        Ui.Btn(more, bw > 0 ? (En ? "Tiếng Việt" : "English") : En ? "VI" : "EN", M(() => { En = !En; PlayerPrefs.SetInt("citadels-en", En ? 1 : 0); Render(); }), Ui.FieldBg, Ui.Cream, fs).Size(bw > 0 ? bw : 48, bh);
        Ui.Btn(more, Sfx.Muted ? T("Bật âm", "Sound") : T("Tắt âm", "Mute"), M(() => { Sfx.Muted = !Sfx.Muted; Render(); }), Sfx.Muted ? Ui.Danger : Ui.FieldBg, Ui.Cream, fs).Size(bw > 0 ? bw : 76, bh);
        Ui.Btn(more, Music.Muted ? T("Bật nhạc", "Music on") : T("Tắt nhạc", "Music off"), M(() => { Music.Muted = !Music.Muted; Render(); }), Music.Muted ? Ui.Danger : Ui.FieldBg, Ui.Cream, fs).Size(bw > 0 ? bw : 94, bh);
        if (room != null) Ui.Btn(more, T("Rời", "Leave"), M(() => Ask(isMember && game != null && (string)game["phase"] != "ended"
            ? T("Rời bàn? Bot sẽ chơi thay bạn tới hết ván.", "Leave the table? A bot will play for you until the game ends.")
            : T("Rời phòng?", "Leave the room?"), T("Rời", "Leave"), Leave)), Ui.FieldBg, Ui.Cream, fs).Size(bw > 0 ? bw : 62, bh);
    }

    // ---------- chữ ----------

    string CharName(int r)
    {
        var c = (game["cast"] as JObject)?[r.ToString()] as JObject;
        string n = c == null ? "?" : (string)c[En ? "nameEn" : "name"];
        return $"{r}·{n}";
    }

    string Chars(JToken p) => string.Join(" ", (p["chars"] ?? new JArray()).Select(r => $"<color=#ffd987>{CharName((int)r)}</color>"));
    string Stats(JToken p) => $"<color=#ffd987>{p["gold"]}</color> {T("vàng", "gold")} · {p["handCount"]} {T("bài", "cards")} · {p["citySize"]}/{game["target"]} {T("công trình", "districts")}";
    string Crown(JToken p) => (bool?)p["hasCrown"] == true ? $"<color=#ffd987>[{T("Vương miện", "Crown")}]</color> " : "";
    string Name(JToken c) => (string)c[En ? "nameEn" : "name"];
    string Desc(JToken c) => ((string)c[En ? "descEn" : "desc"] ?? ColorName((string)c["color"])) + ((int?)c["under"] > 0 ? T($"\n{c["under"]} lá úp bên dưới", $"\n{c["under"]} cards underneath") : "");
    string ColorName(string color) => color switch
    {
        "yellow" => T("Quý tộc", "Noble"), "blue" => T("Tôn giáo", "Religious"), "green" => T("Thương mại", "Trade"),
        "red" => T("Quân sự", "Military"), _ => T("Đặc biệt", "Unique"),
    };
    string PName(int pi) => Esc((string)game["players"][pi]["name"]);
    string CityName(int pi, int cardId)
    {
        var c = game["players"][pi]["city"].FirstOrDefault(x => (int)x["id"] == cardId);
        return c == null ? "?" : Name(c);
    }
    static bool Has(JToken p, string key) => p["city"].Any(c => (string)c["key"] == key);
    static IEnumerable<int> Ints(JToken a) => (a as JArray ?? new JArray()).Select(x => (int)x);

    // Hình lá bài: icon game-icons.net (CC BY 3.0, Resources/Icons, tạo bởi scripts/fetch-icons.mjs) tô màu;
    // công trình chưa có icon thì dùng ảnh chụp mẫu nhà 3D
    static readonly Dictionary<string, Texture> icons = new Dictionary<string, Texture>();
    static Texture Icon(string key)
    {
        if (key == null) return null;
        if (!icons.TryGetValue(key, out var t)) icons[key] = t = Resources.Load<Texture2D>(key[0] == '@' ? "Avatars/" + key.Substring(1) : "Icons/" + key);
        return t;
    }
    // Hình đại diện của 1 người (theo id, tra trong danh sách phòng); bot / chưa chọn → nhân vật cố định theo tên
    string AvatarOf(JToken p)
    {
        string av = (string)(roomInfo?["members"] as JArray)?.FirstOrDefault(m => (string)m["id"] == (string)p["id"])?["avatar"];
        return Array.IndexOf(AVATARS, av) < 0 ? AVATARS[((string)p["name"] ?? "").Sum(ch => ch) % AVATARS.Length] : av;
    }
    static Color AvatarColor(string key) => Table.Robe(Array.IndexOf(AVATARS, key) % 9 + 1);
    static Texture Face(string key) => Icon("@" + key); // ảnh đầu thú (Resources/Avatars), chung bộ nhớ đệm với icon
    static Texture ArtOf(JToken c) => Icon((string)c["key"]) ?? Table.Art(c);
    // Màu huy hiệu công trình theo màu công trình (huy hiệu nhân vật: màu áo của số đó, xem Picker)
    static Color? TintOf(JToken c) => Icon((string)c["key"]) ? Ui.District((string)c["color"]) : (Color?)null;

    // Tên người chơi là dữ liệu không tin cậy: chặn thẻ rich text (<size>, <color>…)
    static string Esc(string s) => (s ?? "").Replace("<", "‹");
    static string Md(string s) => Regex.Replace(s, @"\*\*(.+?)\*\*", "<b>$1</b>");
}
