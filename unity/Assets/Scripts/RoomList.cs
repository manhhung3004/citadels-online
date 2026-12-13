using System;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Danh sách phòng trên trang chủ: đang chờ trước, đang chơi sau (GET /rooms.json — mục do Room.listing() trong server/room.js tạo).
// Component nằm trên khung danh sách: Client vẽ lại / rời trang chủ thì khung bị xoá → tự thôi hỏi server.
// Có dữ liệu mới chỉ dựng lại phần danh sách, không vẽ lại cả trang (sẽ mất chữ đang gõ ở ô tên / mã phòng).
public class RoomList : MonoBehaviour
{
    public const float H = 216; // cao khung: người gọi tạo khung .At(..., width, RoomList.H) rồi Build(khung, width, ...)
    public static string Server = "ws://localhost:3000"; // Client đặt = địa chỉ server đang dùng (ws:// hoặc wss://)
    public static string Mine; // Client đặt = mã phòng gần nhất của mình: phòng này luôn có nút Vào lại
    const float Every = 10; // giây giữa 2 lần hỏi

    // Dùng chung giữa các lần vẽ lại trang chủ → không hỏi lại mỗi lần Render
    static JArray rooms; // null = chưa tải được lần nào
    static string last; // nội dung lần tải trước ("!" = lỗi): giống thì không dựng lại
    static bool loading;
    static float nextAt;
    static int version;

    RectTransform list;
    float width;
    bool en;
    Action<string, bool, bool> join;
    int shown = -1;

    string T(string vi, string e) => en ? e : vi;
    static string Esc(string s) => (s ?? "").Replace("<", "‹"); // tên chủ phòng do người chơi đặt: chặn thẻ rich text

    // Phủ kín parent (khung đã đặt cỡ width × H): tiêu đề + nút Làm mới, bên dưới danh sách cuộn; join(mã, có mật khẩu, xem) khi bấm Vào / Xem
    public static void Build(Transform parent, float width, bool en, Action<string, bool, bool> join)
    {
        var p = Ui.Rect(parent, "rooms").Fill();
        var me = p.gameObject.AddComponent<RoomList>();
        me.width = width;
        me.en = en;
        me.join = join;
        Ui.Label(p, me.T("Danh sách bàn", "Tables"), 17, Ui.GoldHi, true, TextAnchor.MiddleLeft).rectTransform.At(0, 1, 16, -8, width - 140, 32);
        Ui.Btn(p, me.T("Làm mới", "Refresh"), () => nextAt = 0, Ui.FieldBg, Ui.Cream, 14).GetComponent<RectTransform>().At(1, 1, -10, -8, 104, 32);
        me.list = Ui.Scroll(Ui.Rect(p, "area").Fill(8, 8, 8, 46), out _);
        me.Draw();
    }

    void Update()
    {
        if (!loading && Time.unscaledTime >= nextAt) Fetch();
        if (shown != version) Draw();
    }

    static void Fetch()
    {
        loading = true;
        var req = UnityWebRequest.Get(Regex.Replace(Server.TrimEnd('/'), "^ws", "http") + "/rooms.json");
        req.SendWebRequest().completed += _ =>
        {
            string text = req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : "!";
            req.Dispose();
            loading = false;
            nextAt = Time.unscaledTime + Every;
            if (text == last) return;
            try { if (text != "!") rooms = JArray.Parse(text); } catch (JsonException) { text = "!"; }
            last = text;
            version++;
        };
    }

    void Draw()
    {
        shown = version;
        foreach (Transform c in list) { c.gameObject.SetActive(false); Destroy(c.gameObject); } // ẩn ngay: Destroy chờ hết khung hình
        float iw = width - 24;
        if (rooms == null || rooms.Count == 0)
        {
            string s = last == "!" ? T("Không tải được danh sách phòng", "Couldn't load the room list")
                : rooms == null ? T("Đang tải…", "Loading…") : T("Chưa có bàn nào", "No tables yet");
            Ui.Label(list, s, 15, Ui.Muted).Size(iw, 40);
            return;
        }
        foreach (var r in rooms)
        {
            string code = (string)r["code"];
            bool playing = (string)r["status"] == "playing", pw = (bool?)r["hasPassword"] == true, mine = Mine != null && code == Mine;
            var row = Ui.Row(list, 6).Size(iw, 46);
            if (playing && !mine) row.gameObject.AddComponent<CanvasGroup>().alpha = 0.72f;
            Ui.Label(row, code, 18, Ui.GoldHi, true).Size(58, 46);
            var info = Ui.Label(row, $"{Esc((string)r["host"])}  <size=12>{Tags(r)}</size>\n<size=12><color=#a89c86>{Opts(r)}</color></size>", 15, Ui.Cream, false, TextAnchor.MiddleLeft);
            info.resizeTextForBestFit = true; // tên dài / chữ to vẫn nằm gọn 2 dòng
            info.resizeTextMinSize = 10;
            info.resizeTextMaxSize = 15;
            info.Size(iw - 198, 46);
            Ui.Label(row, $"{(int?)r["players"]}/{(int?)r["max"]}", 15, Ui.Cream).Size(40, 46);
            // Đang chờ / của mình: nút Vào / Vào lại; đang chơi và không khoá: nút Xem (khán giả)
            if (mine || !playing && (bool?)r["locked"] != true)
                Ui.Btn(row, mine ? T("Vào lại", "Rejoin") : T("Vào", "Join"), () => join(code, pw, false), Ui.Gold, Ui.Ink, 15).Size(76, 38);
            else if (playing && (bool?)r["locked"] != true)
                Ui.Btn(row, T("Xem", "Watch"), () => join(code, pw, true), Ui.FieldBg, Ui.Cream, 14).Size(76, 38);
            else Ui.Rect(row, "gap").Size(76, 38); // giữ thẳng cột số người
        }
    }

    // Trạng thái + nhãn Khoá / Mật khẩu (server cũ không gửi → coi là đang chờ, không khoá)
    string Tags(JToken r)
    {
        string s = (string)r["status"] == "playing" ? $"<color=#a89c86>{T("Đang chơi", "Playing")}</color>" : $"<color=#8fd19e>{T("Đang chờ", "Waiting")}</color>";
        if ((bool?)r["locked"] == true) s += $" · <color=#e8b54f>{T("Khoá", "Locked")}</color>";
        if ((bool?)r["hasPassword"] == true) s += $" · <color=#e8b54f>{T("Mật khẩu", "Password")}</color>";
        return s;
    }

    // Tuỳ chọn phòng gọn 1 dòng: mục tiêu · bộ nhân vật · tốc độ bot
    string Opts(JToken r)
    {
        string cast = (string)r["castMode"] switch { "custom" => T("Tự chọn", "Custom"), "jungle" => T("Luật rừng", "Jungle"), _ => T("Ngẫu nhiên", "Random") };
        string speed = (string)r["botSpeed"] switch { "slow" => T("chậm", "slow"), "fast" => T("nhanh", "fast"), _ => T("vừa", "normal") };
        return T($"{(int?)r["target"]} công trình · {cast} · bot {speed}", $"{(int?)r["target"]} districts · {cast} · {speed} bots");
    }
}
