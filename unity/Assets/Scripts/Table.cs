using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

// Bàn 3D: bàn gỗ tròn, mỗi người 1 khu đất quanh bàn (mình ở phía trước camera), công trình ráp từ mảnh
// Kenney Fantasy Town Kit (CC0, Resources/Kenney). Kéo chuột / vuốt ngang để xoay bàn, lăn chuột để phóng to.
// Chưa vào ván thì bàn tự xoay chậm.
public class Table : MonoBehaviour
{
    const float R = 4.4f, Dist0 = 13f; // bán kính vòng khu đất (tâm khu đất), khoảng cách camera mặc định
    public Camera Cam { get; private set; }
    public readonly List<Vector3> Anchors = new List<Vector3>(); // chỗ đặt nhãn tên từng người (toạ độ thế giới)
    float yaw, dist = Dist0, distTo = Dist0, lastX, busyUntil; // distTo: mức phóng muốn tới (lăn chuột / nút), dist trượt dần theo
    bool dragging, idle = true, homing; // homing: đang quay về góc nhìn từ chỗ mình ngồi (nút Đặt lại)

    // Nút phóng to / thu nhỏ / đặt lại ở góc dưới phải (Client)
    public void Zoom(float d) { distTo = Mathf.Clamp(distTo + d, 7, 22); busyUntil = Time.unscaledTime + 1; }
    public void ResetView()
    {
        distTo = Dist0;
        yaw = Mathf.DeltaAngle(0, yaw); // về −180..180 để quay đường ngắn nhất
        homing = true;
        busyUntil = Time.unscaledTime + 1.5f;
    }
    Vector3 downPos;
    // Soi công trình: rê chuột lên nhà → Hover (Client hiện tên); bấm / chạm (không kéo) → Picked(lá, chủ) — bấm chỗ trống: Picked(null)
    public JToken Hover { get; private set; }
    public int HoverOwner { get; private set; } = -1;
    bool hoverDirty = true, hoverCacheValid, lastRayOverUi, lastRayIdle;
    Vector3 lastRayPointer, lastRayCameraPosition;
    Quaternion lastRayCameraRotation;
    float lastRayAspect;
    int lastRayWidth, lastRayHeight;
    public static System.Action<JToken, int> Picked;
    public static bool Low; // màn ngang thấp (điện thoại xoay ngang): hàng bài + thanh lượt chiếm nửa dưới → lùi xa, đẩy bàn lên

    // 1 khu đất đã dựng: chỉ dựng lại phần thay đổi (nền / công trình / xu / vương miện / tượng nhân vật) để
    // chuyển động của phần mới không bị cắt khi state khác tới
    class Plot
    {
        public Transform root, ground, city, coins, crown, figs;
        public Renderer edge;
        public string size, citySig, crownSig, figSig;
        public int gold = -1, hand = -1, purse = -1; // gold: số xu đang vẽ (tối đa 15); purse: số vàng thật (chữ nổi +/−)
        public bool ready; // đã dựng lần đầu (lần đầu không chạy hiệu ứng)
        public HashSet<int> ids = new HashSet<int>();
    }

    readonly List<Plot> plots = new List<Plot>();
    Transform center; // tượng nhân vật đang được gọi, đứng giữa bàn
    string centerKey;
    Transform bank, deck, deckTop, showcase; // ngân khố, chồng bài úp (xu / bài bay ra từ đây), bàn bày sẵn khi chưa vào ván
    Transform podium; // bục vinh danh lúc kết thúc ván (giữa bàn)
    string podiumSig;

    // Kết thúc ván: bục 1-2-3 (vàng / bạc / đồng) giữa bàn, bảng avatar đầu thú của 3 người đứng đầu, pháo giấy.
    // top = null → dọn bục. Ngân khố / chồng bài cất đi cho thoáng
    public void Podium(List<(string key, Texture face)> top)
    {
        string sig = top == null ? null : string.Join(",", top.Select(t => t.key));
        if (sig == podiumSig) return;
        podiumSig = sig;
        if (podium) Destroy(podium.gameObject);
        bank.gameObject.SetActive(top == null);
        deck.gameObject.SetActive(top == null);
        if (top == null) return;
        podium = new GameObject("podium").transform;
        podium.SetParent(transform, false);
        // hạng 1 giữa cao nhất, hạng 2 bên trái, hạng 3 bên phải (nhìn từ chỗ mình ngồi)
        var steps = new[] { (x: 0f, h: 0.5f, col: Ui.Hex("#e8b54f")), (x: -0.95f, h: 0.34f, col: Ui.Hex("#c9ced6")), (x: 0.95f, h: 0.22f, col: Ui.Hex("#c07a3a")) };
        for (int i = 0; i < Mathf.Min(3, top.Count); i++)
        {
            var s = steps[i];
            var step = Part(podium, PrimitiveType.Cube, s.col, new Vector3(s.x, s.h / 2, 0), new Vector3(0.85f, s.h, 0.85f)).transform;
            var plaque = new GameObject("plaque").transform;
            plaque.SetParent(podium, false);
            plaque.localPosition = new Vector3(s.x, s.h, 0);
            float sc = i == 0 ? 1.08f : 0.88f;
            plaque.localScale = Vector3.one * sc;
            Round(Part(plaque, PrimitiveType.Cylinder, Ui.Hex("#2a2420"), new Vector3(0, 0.04f, 0), new Vector3(0.56f, 0.04f, 0.56f)));
            Part(plaque, PrimitiveType.Cube, s.col, new Vector3(0, 0.14f, 0), new Vector3(0.14f, 0.16f, 0.14f));
            Part(plaque, PrimitiveType.Cylinder, s.col, new Vector3(0, 0.62f, 0.03f), new Vector3(0.76f, 0.03f, 0.76f), Quaternion.Euler(90, 0, 0));
            var cgo = new GameObject("face", typeof(Canvas));
            cgo.transform.SetParent(plaque, false);
            cgo.transform.localPosition = new Vector3(0, 0.62f, -0.04f);
            cgo.transform.localScale = Vector3.one * 0.0078f;
            var cv = cgo.GetComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            cv.worldCamera = Cam;
            ((RectTransform)cgo.transform).sizeDelta = new Vector2(100, 100);
            Ui.Avatar(cgo.transform, 86, top[i].face);
            if (i == 0)
            {
                var cr = new GameObject("crown").transform;
                cr.SetParent(plaque, false);
                cr.localPosition = new Vector3(0, 1.02f, 0);
                cr.localScale = Vector3.one * 0.7f;
                Crown(cr);
            }
            Anim.Rise(step, i * 0.25f, 0.5f);
            Anim.Rise(plaque, 0.3f + i * 0.25f, 0.6f);
        }
        StartCoroutine(Confetti(podium.position + Vector3.up * 1.2f));
    }

    System.Collections.IEnumerator Confetti(Vector3 at)
    {
        Color[] cols = { Ui.GoldHi, Ui.Hex("#d23a4a"), Ui.Hex("#3c78d0"), Ui.Hex("#36985a"), Ui.Hex("#c58bff") };
        for (int k = 0; k < 5; k++)
        {
            foreach (var c in cols) Anim.Puff(at + Random.insideUnitSphere * 0.4f, c, 6, 2.2f, 2.6f, 0.06f, 1.8f);
            yield return new WaitForSeconds(0.45f);
        }
    }
    static readonly List<Transform> spinners = new List<Transform>(); // cánh cối xay gió / bánh xe nước
    static Material baseMat;
    static Mesh smooth;
    static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
    static readonly Dictionary<string, GameObject> pieces = new Dictionary<string, GameObject>();
    // Nhắc tên các component CreatePrimitive cần để bản build WebGL không cắt mất (theo tài liệu Unity về CreatePrimitive)
    static readonly System.Type[] keep = { typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider) };

    void Awake()
    {
        // Web: mặc định Unity chọn mức Ultra (bóng 4 tầng, độ phân giải rất cao) — High vẫn có bóng mềm, nhẹ hơn nhiều.
        // vSync để trình duyệt tự canh nhịp (requestAnimationFrame); bóng chỉ cần phủ quanh bàn
        int high = System.Array.IndexOf(QualitySettings.names, "High");
        if (high >= 0) QualitySettings.SetQualityLevel(high, true);
        QualitySettings.vSyncCount = 0;
        QualitySettings.shadowDistance = 30;

        Cam = new GameObject("Camera").AddComponent<Camera>();
        Anim.Cam = Cam;
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = Ui.Bg;
        Cam.fieldOfView = 38;

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Ui.Hex("#56607a");
        RenderSettings.ambientEquatorColor = Ui.Hex("#3a3028");
        RenderSettings.ambientGroundColor = Ui.Bg;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Ui.Hex("#ffe2b0");
        sun.intensity = 1.15f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.75f;
        sun.transform.rotation = Quaternion.Euler(52, -35, 0);
        var lamp = new GameObject("Lamp").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = Ui.Hex("#ffb35c");
        lamp.intensity = 1.4f;
        lamp.range = 13;
        lamp.transform.position = new Vector3(0, 5.5f, 0);
        lamp.cullingMask = ~(1 << EnvLayer); // đèn bàn không chiếu cảnh quanh bàn: đỡ ~40 lượt vẽ thêm trên điện thoại
        DayNight.Attach(sun, lamp, Cam); // ánh sáng theo vòng: sáng sớm → đêm (trang đầu / phòng chờ: chạng vạng)

        // Bàn: mặt gỗ, vòng gỗ sáng, nỉ xanh ở giữa, chân bàn (trụ mịn); sàn + cảnh quanh bàn: Surroundings()
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#3e2818"), new Vector3(0, -0.3f, 0), new Vector3(12f, 0.3f, 12f)));
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#5c3c24"), new Vector3(0, -0.02f, 0), new Vector3(11.4f, 0.03f, 11.4f)));
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#22392c"), Vector3.zero, new Vector3(3.4f, 0.03f, 3.4f)));
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#3b2616"), new Vector3(0, -2.5f, 0), new Vector3(1.6f, 2.2f, 1.6f)));
        Surroundings();

        // Ngân khố: mấy chồng xu trên nỉ; chồng bài úp ở phía đối diện (cao theo số lá còn lại)
        bank = new GameObject("bank").transform;
        bank.SetParent(transform, false);
        bank.localPosition = new Vector3(-1.05f, 0.015f, 0.55f);
        int[] stacks = { 7, 5, 4, 6, 3 };
        for (int i = 0; i < stacks.Length; i++)
            for (int j = 0; j < stacks[i]; j++)
            {
                var at = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(i * 1.6f), 0, Mathf.Sin(i * 1.6f)) * 0.24f;
                Part(bank, PrimitiveType.Cylinder, j % 2 == 0 ? Ui.Gold : Ui.GoldHi, at + Vector3.up * (0.02f + j * 0.045f), new Vector3(0.22f, 0.02f, 0.22f));
            }
        deck = new GameObject("deck").transform;
        deck.SetParent(transform, false);
        deck.localPosition = new Vector3(1.05f, 0.015f, 0.55f);
        deck.localRotation = Quaternion.Euler(0, 20, 0);
        Part(deck, PrimitiveType.Cube, Ui.Hex("#e8dcc0"), Vector3.zero, Vector3.one); // mép giấy, cao theo số lá: Deck()
        deckTop = new GameObject("top").transform;
        deckTop.SetParent(deck, false);
        Part(deckTop, PrimitiveType.Cube, CardBack, new Vector3(0, 0.005f, 0), new Vector3(0.44f, 0.01f, 0.62f));
        Part(deckTop, PrimitiveType.Cube, Ui.Gold, new Vector3(0, 0.011f, 0), new Vector3(0.14f, 0.004f, 0.14f), Quaternion.Euler(0, 45, 0));
        Deck(60);
        Showcase(true); // trang đầu chưa có state nào: Sync chưa chạy
    }

    const int EnvLayer = 31; // lớp riêng của cảnh quanh bàn (đèn bàn bỏ qua lớp này)

    // Quanh bàn: quảng trường lát đá lúc chạng vạng — bục đá dưới chân bàn, đèn lồng, sạp chợ, cây, dãy nhà sáng đèn ở xa.
    // Tối và nhạt màu hơn bàn để mắt vẫn dồn vào ván chơi; toàn khối tĩnh, không thêm đèn. Vật cao chỉ đứng ngoài
    // bán kính camera quay (≥ 9.6) và thấp hơn đường nhìn tới mép bàn → không che khu đất ở mọi góc xoay / mức phóng
    void Surroundings()
    {
        const float F = -4.6f; // mặt sàn (đáy chân bàn)
        var env = new GameObject("surroundings").transform;
        env.SetParent(transform, false);
        var dim = new Material(Resources.Load<GameObject>("Kenney/tree").GetComponentInChildren<Renderer>().sharedMaterial) { color = Ui.Hex("#6a7288") }; // mảnh Kenney tối, ngả lam
        var glow = new Color(13, 10, 0.9f); // màu > 1: sáng rực như có đèn dù không thêm nguồn sáng
        DayNight.AddGlow(Mat(glow)); // ban ngày đèn tắt, tối thì sáng dần
        Vector3 At(float deg, float r, float y = 0) => Quaternion.Euler(0, deg, 0) * Vector3.forward * r + Vector3.up * (F + y);
        // Sân lát đá tròn có vành, 8 tia đá sáng, vũng sáng dưới đèn, bục 2 bậc viền đồng dưới chân bàn
        Part(env, PrimitiveType.Plane, Ui.Hex("#1c1f27"), new Vector3(0, F, 0), new Vector3(10, 1, 10));
        Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#3a3530"), new Vector3(0, F + 0.01f, 0), new Vector3(36, 0.01f, 36)));
        Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#2e2f35"), new Vector3(0, F + 0.02f, 0), new Vector3(35, 0.01f, 35)));
        Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#3a3530"), new Vector3(0, F + 0.03f, 0), new Vector3(23, 0.01f, 23)));
        Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#34353c"), new Vector3(0, F + 0.04f, 0), new Vector3(22.2f, 0.01f, 22.2f)));
        for (int i = 0; i < 8; i++)
        {
            Part(env, PrimitiveType.Cube, Ui.Hex("#48443e"), At(i * 45, 9.25f, 0.05f), new Vector3(0.35f, 0.01f, 4.5f), Quaternion.Euler(0, i * 45, 0));
            Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#4b3e2c"), At(i * 45 + 22.5f, 9.6f, 0.05f), new Vector3(3.4f, 0.01f, 3.4f)));
        }
        Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#6b5530"), new Vector3(0, F + 0.17f, 0), new Vector3(15.2f, 0.17f, 15.2f)));
        Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#45403a"), new Vector3(0, F + 0.2f, 0), new Vector3(14.6f, 0.2f, 14.6f)));
        Round(Part(env, PrimitiveType.Cylinder, Ui.Hex("#4d4740"), new Vector3(0, F + 0.4f, 0), new Vector3(12.4f, 0.4f, 12.4f)));
        // Dãy nhà phố quay mặt vào bàn: thân khối + mặt tiền + cửa sổ sáng đèn + mái
        string[] roofs = { "#5a3a32", "#3a4250", "#4a3a52" };
        for (int i = 0; i < 6; i++)
        {
            var b = new GameObject("house").transform;
            b.SetParent(env, false);
            b.localPosition = At(i * 60 + 30, 17);
            b.localRotation = Quaternion.Euler(0, i * 60 + 30, 0);
            b.localScale = new Vector3(i % 2 == 0 ? 4.4f : 3.4f, 3.2f, 3.2f);
            int floors = 2 + i % 2;
            Piece(b, "wall-block", Vector3.zero, 0, dim).localScale = new Vector3(1, floors, 1);
            Piece(b, "wall-window-shutters", new Vector3(0, floors - 1, -0.02f), 270, dim);
            Part(b, PrimitiveType.Cube, glow, new Vector3(0, floors - 0.5f, -0.53f), new Vector3(0.26f, 0.28f, 0.02f));
            Piece(b, i % 3 == 0 ? "roof-high-point" : "roof-point", Vector3.up * floors, 0, Mat(Ui.Hex(roofs[i % 3])));
        }
        // Nền phẳng + nhà ở xa không đổ bóng (đỡ tốn cho điện thoại)
        foreach (var r in env.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Đèn lồng sắt đầu cầu sáng ấm, cây sau đèn; sạp chợ + ghế đá ở khoảng giữa
        for (int i = 0; i < 8; i++)
        {
            Piece(env, "lantern", At(i * 45 + 22.5f, 9.6f), 0, Mat(Ui.Hex("#2a2b33"))).localScale = Vector3.one * 2.5f;
            Part(env, PrimitiveType.Sphere, glow, At(i * 45 + 22.5f, 9.6f, 3.65f), Vector3.one * 0.9f);
            Piece(env, i % 2 == 0 ? "tree" : "tree-high", At(i * 45 + 22.5f, 13.6f + i % 3 * 0.6f), i * 37, dim).localScale = Vector3.one * (2.6f + i % 3 * 0.3f);
            if (i % 2 == 0) continue;
            Part(env, PrimitiveType.Cube, Ui.Hex("#3e3b38"), At(i * 45, 9.6f, 0.3f), new Vector3(2.4f, 0.6f, 0.8f), Quaternion.Euler(0, i * 45, 0));
            Piece(env, i % 4 == 1 ? "stall-red" : "stall-green", At(i * 45, 12.6f), i * 45 + 180, dim).localScale = Vector3.one * 2.6f;
        }
        foreach (var t in env.GetComponentsInChildren<Transform>()) t.gameObject.layer = EnvLayer;
    }

    static readonly Color CardBack = new Color(0.478f, 0.125f, 0.125f); // #7a2020
    Vector3 BankTop => bank.position + Vector3.up * 0.35f;
    Vector3 DeckTop => deckTop.position + Vector3.up * 0.05f;

    void Deck(int n)
    {
        float h = 0.02f + Mathf.Min(n, 80) * 0.004f;
        var pile = deck.GetChild(0);
        pile.localScale = new Vector3(0.42f, h, 0.6f);
        pile.localPosition = Vector3.up * h / 2;
        deckTop.localPosition = Vector3.up * h;
    }

    // Lá bài úp / xu tạm (bay xong thì tự huỷ)
    static Transform Temp(bool card) => card
        ? Part(null, PrimitiveType.Cube, CardBack, Vector3.zero, new Vector3(0.3f, 0.012f, 0.42f)).transform
        : Part(null, PrimitiveType.Cylinder, Ui.Gold, Vector3.zero, new Vector3(0.22f, 0.02f, 0.22f)).transform;

    // Chưa vào ván (trang đầu, phòng chờ): 1 vòng công trình đủ màu xen 8 tượng nhân vật quanh bàn cho có hình
    void Showcase(bool on)
    {
        if (on == (showcase != null)) return;
        if (!on) { Destroy(showcase.gameObject); showcase = null; return; }
        showcase = new GameObject("showcase").transform;
        showcase.SetParent(transform, false);
        string[] chars = { "assassin", "thief", "magician", "king", "bishop", "merchant", "architect", "warlord" };
        string[] colors = { "yellow", "blue", "green", "red", "purple", "blue", "yellow", "purple" };
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2 / 16;
            var dir = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
            if (i % 2 == 0)
            {
                var b = new GameObject("district").transform;
                b.SetParent(showcase, false);
                b.localPosition = dir * 4.2f;
                b.localRotation = Quaternion.LookRotation(-dir);
                District(b, new JObject { ["color"] = colors[i / 2], ["cost"] = 2 + i % 3 * 2, ["key"] = "showcase" + i, ["id"] = i }, 0.8f);
            }
            else
            {
                var f = Figure(showcase, chars[i / 2], i / 2 + 1, 0.75f);
                f.localPosition = dir * 4.3f;
                f.localRotation = Quaternion.LookRotation(-dir);
            }
        }
    }

    // Vẽ lại theo trạng thái ván (null = chưa vào ván); chỉ dựng lại khu đất nào có thay đổi
    public void Sync(JObject g)
    {
        hoverDirty = true;
        if (idle && g != null) yaw = 0; // vào ván: quay về nhìn từ chỗ mình ngồi
        DayNight.SetRound((int?)g?["round"] ?? 0);
        busyUntil = Time.unscaledTime + 1.5f;
        idle = g == null;
        var players = g?["players"] as JArray;
        int n = players?.Count ?? 0, me = Mathf.Max(0, (int?)g?["me"] ?? 0), actor = (int?)g?["actor"] ?? -1;
        if (plots.Count != n)
        {
            foreach (var p in plots) Destroy(p.root.gameObject);
            plots.Clear();
        }
        Anchors.Clear();
        Showcase(g == null);
        if (g == null || (string)g["phase"] != "ended") Podium(null);
        if (g != null) Deck((int?)g["deckCount"] ?? 0);
        // Ai mất xu / bài trong lần đổi này (bị trộm, đổi bài…): xu / bài của người được nhận bay từ chỗ người đó, không thì
        // từ ngân khố / chồng bài. Mất xu mà không ai được (trả tiền xây) → xu bay về ngân khố
        Vector3 goldFrom = BankTop, cardFrom = DeckTop;
        Vector3? crownFrom = null; // vương miện đổi chủ: bay từ chỗ người giữ cũ
        bool gained = false;
        // Bề rộng khu đất tính theo mép trong (gần tâm, R − 1.05): 2 khu kề nhau luôn chừa khe ~7° (6–8 người trước đây chạm nhau)
        float width = Mathf.Min(3.1f, 2 * (R - 1.05f) * Mathf.Tan(Mathf.PI / Mathf.Max(n, 2) - 0.06f));
        for (int i = 0; i < plots.Count; i++)
        {
            var pl = plots[i];
            if (pl.ready && pl.crown.childCount > 0 && (bool?)players[i]["hasCrown"] != true) crownFrom = pl.crown.GetChild(0).position;
            if (!pl.ready || pl.gold < 0) continue;
            int gold = Mathf.Min(15, (int?)players[i]["gold"] ?? 0);
            if (gold > pl.gold) gained = true;
            else if (gold < pl.gold && pl.coins.childCount > 0) goldFrom = pl.coins.GetChild(pl.coins.childCount - 1).position;
            if (((int?)players[i]["handCount"] ?? 0) < pl.hand) cardFrom = pl.root.position + Vector3.up * 0.3f;
        }
        for (int i = 0; i < n; i++)
        {
            float a = (i - me) * Mathf.PI * 2 / n;
            var dir = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
            if (plots.Count <= i) plots.Add(NewPlot(i));
            var pl = plots[i];
            pl.root.localPosition = dir * R;
            pl.root.localRotation = Quaternion.LookRotation(-dir);
            Anchors.Add(dir * 6.6f); // ngoài mép bàn (bán kính 6): nhãn tên không đè lên khu đất
            var p = players[i];
            Ground(pl, width);
            pl.edge.sharedMaterial = Mat(i == actor ? Ui.Hex("#c9a24a") : Ui.Hex("#6f6a62"));
            City(pl, p["city"] as JArray ?? new JArray(), width, i);
            Coins(pl, (int?)p["gold"] ?? 0, width, goldFrom, !gained);
            Cards(pl, (int?)p["handCount"] ?? 0, cardFrom);
            CrownPart(pl, (bool?)p["hasCrown"] == true, width, crownFrom);
            Figures(pl, p["chars"] as JArray ?? new JArray(), g["cast"] as JObject, width);
            pl.ready = true;
        }
        // Nhân vật đang được gọi: tượng lớn giữa bàn, mọc lên khi đổi người
        var turn = g?["turn"] as JObject;
        string key = (string)turn?["key"];
        if (key != centerKey)
        {
            if (center) Destroy(center.gameObject);
            centerKey = key;
            if (key != null)
            {
                center = Figure(transform, key, (int?)turn["rank"] ?? 1, 1.3f);
                center.localPosition = new Vector3(0, 0.03f, 0);
                Anim.Rise(center, 0, 0.7f);
                Anim.Puff(center.position + Vector3.up * 0.2f, Ui.GoldHi, 16, 1.6f, 1.2f, 0.07f, 0.9f);
            }
        }
    }

    Plot NewPlot(int i)
    {
        var pl = new Plot { root = new GameObject("plot" + i).transform };
        pl.root.SetParent(transform, false);
        Transform Child(string name) { var t = new GameObject(name).transform; t.SetParent(pl.root, false); return t; }
        pl.ground = Child("ground");
        pl.city = Child("city");
        pl.coins = Child("coins");
        pl.crown = Child("crown");
        pl.figs = Child("figures");
        return pl;
    }

    // Nền đất + viền (viền vàng = người đang hành động) + cây ở 2 góc phía trong bàn + trang trí (Decor); đổi bề rộng thì dựng lại mọi phần
    void Ground(Plot pl, float width)
    {
        string size = width.ToString("F3");
        if (pl.size == size) return;
        pl.size = size;
        pl.citySig = pl.crownSig = pl.figSig = null;
        pl.gold = -1;
        foreach (Transform c in pl.ground) Destroy(c.gameObject);
        pl.edge = Part(pl.ground, PrimitiveType.Cube, Ui.Hex("#6f6a62"), new Vector3(0, 0.04f, 0), new Vector3(width, 0.08f, 2.1f)).GetComponent<Renderer>();
        Part(pl.ground, PrimitiveType.Cube, Ui.Hex("#4f6b3a"), new Vector3(0, 0.085f, 0), new Vector3(width - 0.14f, 0.02f, 1.96f));
        foreach (float sx in new[] { -1f, 1f })
            Piece(pl.ground, sx < 0 ? "tree" : "tree-high", new Vector3(sx * (width / 2 - 0.2f), 0.095f, 0.85f)).localScale = Vector3.one * 0.3f;
        Decor(pl.ground, width);
    }

    // Trang trí khu đất (dựng 1 lần cùng nền, không phụ thuộc số nhà): đường đất mép ngoài (vương miện / tượng / xu đứng trên đó),
    // lối nhỏ giữa 2 hàng nhà có đèn ở 2 đầu, hàng rào gỗ chừa cổng giữa 2 cây phía trong bàn — đều thấp, không che nhà
    static void Decor(Transform ground, float width)
    {
        var dirt = Ui.Hex("#9b8460");
        Part(ground, PrimitiveType.Cube, dirt, new Vector3(0, 0.0915f, -0.81f), new Vector3(width - 0.14f, 0.013f, 0.34f));
        Part(ground, PrimitiveType.Cube, dirt, new Vector3(0, 0.0915f, 0.03f), new Vector3(width - 0.14f, 0.013f, 0.14f));
        float len = width / 2 - 0.45f; // mỗi nửa hàng rào: từ cổng giữa tới sát gốc cây
        foreach (float sx in new[] { -1f, 1f })
        {
            Piece(ground, "lantern", new Vector3(sx * (width / 2 - 0.09f), 0.095f, 0.03f)).localScale = Vector3.one * 0.35f;
            // Mảnh rào nằm ở mặt −x của ô, xoay 90° ra mặt sau (+z); co dày / cao, kéo dài theo len
            Piece(ground, "fence", new Vector3(sx * (len / 2 + 0.05f), 0.095f, 0.51f), 90).localScale = new Vector3(0.8f, 0.5f, len);
        }
    }

    // Công trình: nhà mới mọc lên kèm bụi; nhà bị phá / bị lấy → khói
    void City(Plot pl, JArray city, float width, int owner)
    {
        string sig = city.ToString(Newtonsoft.Json.Formatting.None);
        if (sig == pl.citySig) return;
        pl.citySig = sig;
        foreach (Transform c in pl.city) Destroy(c.gameObject);
        var now = new HashSet<int>();
        foreach (var c in city) now.Add((int)c["id"]);
        int k = city.Count, cols = Mathf.Max(4, Mathf.CeilToInt(k / 2f)), fresh = 0;
        float cell = (width - 0.2f) / cols, s = Mathf.Min(0.7f, cell * 0.85f);
        for (int j = 0; j < k; j++)
        {
            var b = new GameObject("district").transform;
            b.SetParent(pl.city, false);
            b.localPosition = new Vector3(-(width - 0.2f) / 2 + cell * (j % cols + 0.5f), 0.095f, j < cols ? 0.38f : -0.32f);
            District(b, city[j], s);
            // Vùng bấm để soi công trình: ô 1×1 (đơn vị nhà), cao bằng nhà (nhà chỉ xoay quanh trục đứng nên chiều cao đo được ở toạ độ thế giới)
            float top = 0.5f;
            foreach (var rd in b.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, (rd.bounds.max.y - b.position.y) / s);
            var col = b.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, top / 2, 0);
            col.size = new Vector3(1.15f, top, 1.15f);
            var dt = b.gameObject.AddComponent<DistrictTag>();
            dt.card = city[j];
            dt.owner = owner;
            if (pl.ready && !pl.ids.Contains((int)city[j]["id"]))
            {
                Anim.Rise(b, fresh * 0.1f);
                Anim.Puff(b.position + Vector3.up * 0.08f, Ui.Hex("#d8c8a8"), 14, 1.4f, 0.7f, 0.07f, 0.8f);
                Anim.Float(b.position + Vector3.up * 0.9f, "+" + ((int?)city[j]["cost"] ?? 0), Ui.Cream, 0.3f + fresh * 0.1f); // điểm = giá công trình
                Sfx.Play("build");
                fresh++;
            }
        }
        foreach (var id in pl.ids)
            if (pl.ready && !now.Contains(id)) { Anim.Puff(pl.city.position + Vector3.up * 0.3f, Ui.Hex("#4a4440"), 22, 0.9f, 1.6f, 0.13f, 1.4f); Sfx.Play("destroy"); break; }
        pl.ids = now;
    }

    // Xu vàng (tối đa 15) xếp chồng 5 ở góc khu đất: xu mới lật bay vòng cung từ from về chồng; mất xu mà toBank → bay về ngân khố
    static Vector3 CoinAt(int j, float width) => new Vector3(width / 2 - 0.22f - (j / 5) * 0.27f, 0.11f + (j % 5) * 0.045f, -0.85f);

    void Coins(Plot pl, int gold, float width, Vector3 from, bool toBank)
    {
        // Chữ nổi +N / −N trên chồng xu theo số vàng thật (chồng xu chỉ vẽ tối đa 15)
        if (pl.ready && pl.purse >= 0 && gold != pl.purse)
            Anim.Float(pl.coins.TransformPoint(new Vector3(width / 2 - 0.5f, 0.35f, -0.85f)), (gold > pl.purse ? "+" : "–") + Mathf.Abs(gold - pl.purse),
                gold > pl.purse ? Ui.GoldHi : Ui.Hex("#ff8a7a"), gold > pl.purse ? 0.35f : 0);
        pl.purse = gold;
        gold = Mathf.Min(15, gold);
        if (gold == pl.gold) return;
        int before = pl.gold;
        pl.gold = gold;
        bool anim = pl.ready && before >= 0;
        if (anim && toBank && gold < before)
        {
            for (int j = gold; j < before; j++) Anim.Fly(Temp(false), pl.coins.TransformPoint(CoinAt(j, width)), BankTop, (before - 1 - j) * 0.06f);
            Sfx.Play("coin", 0.6f);
        }
        foreach (Transform c in pl.coins) Destroy(c.gameObject);
        for (int j = 0; j < gold; j++)
        {
            var coin = Part(pl.coins, PrimitiveType.Cylinder, Ui.Gold, CoinAt(j, width), new Vector3(0.22f, 0.02f, 0.22f)).transform;
            if (anim && j >= before) Anim.Arc(coin, from, (j - before) * 0.07f);
        }
        if (anim && gold > before)
        {
            Anim.Puff(from, Ui.GoldHi, 8, 0.7f, 1.3f, 0.05f, 0.7f);
            Sfx.Play("coin");
        }
    }

    // Bài trên tay tăng: lá úp bay từ from (chồng bài / người vừa mất bài) tới khu đất
    void Cards(Plot pl, int hand, Vector3 from)
    {
        if (pl.ready && pl.hand >= 0)
            for (int k = 0; k < Mathf.Min(hand - pl.hand, 4); k++) Anim.Fly(Temp(true), from, pl.root.position + Vector3.up * 0.3f, k * 0.12f);
        if (pl.ready && pl.hand >= 0 && hand > pl.hand) Sfx.Play("card");
        pl.hand = hand;
    }

    // Vương miện trên gối nhung, đặt trước khu đất người giữ (phía tâm bàn): đổi chủ thì lật bay vòng cung từ người giữ cũ (from), không thì mọc lên
    void CrownPart(Plot pl, bool on, float width, Vector3? from)
    {
        string sig = on + "|" + width;
        if (sig == pl.crownSig) return;
        bool gained = pl.ready && on && pl.crownSig != null && pl.crownSig.StartsWith("False");
        pl.crownSig = sig;
        foreach (Transform c in pl.crown) Destroy(c.gameObject);
        if (!on) return;
        var piv = new GameObject("crown").transform;
        piv.SetParent(pl.crown, false);
        // trên mặt gỗ giữa khu đất và tâm bàn (trước mặt người giữ, nhìn từ chỗ ngồi): luôn thấy — mép ngoài thì bị
        // hàng bài / thanh lượt / nhãn ghế che
        piv.localPosition = new Vector3(0, 0.01f, 1.4f);
        Crown(piv);
        if (gained)
        {
            if (from.HasValue) Anim.Arc(piv, from.Value, 0, 0.8f, 2.2f);
            else Anim.Rise(piv, 0, 0.6f);
            Anim.Puff(piv.position + Vector3.up * 0.2f, Ui.GoldHi, 14, 1f, 1.4f, 0.06f, 0.9f);
            Sfx.Play("crown");
        }
    }

    // Tượng nhỏ các nhân vật đã lộ diện của người này, đứng ở mép ngoài khu đất
    void Figures(Plot pl, JArray ranks, JObject cast, float width)
    {
        var keys = new List<(string key, int rank)>();
        foreach (var r in ranks)
            if (cast?[r.ToString()] is JObject c) keys.Add(((string)c["key"], (int)r));
        string sig = string.Join(",", keys.Select(k => k.key)) + "|" + width;
        if (sig == pl.figSig) return;
        bool animate = pl.ready && pl.figSig != null;
        var old = new HashSet<string>(pl.figSig?.Split('|')[0].Split(',') ?? new string[0]);
        pl.figSig = sig;
        foreach (Transform c in pl.figs) Destroy(c.gameObject);
        for (int i = 0; i < keys.Count; i++)
        {
            var f = Figure(pl.figs, keys[i].key, keys[i].rank, 0.45f);
            f.localPosition = new Vector3(-width / 2 + 0.75f + i * 0.34f, 0.095f, -0.78f);
            if (animate && !old.Contains(keys[i].key)) Anim.Rise(f);
        }
    }

    void LateUpdate()
    {
        var es = EventSystem.current;
        bool overUi = es && (Input.touchCount > 0 ? es.IsPointerOverGameObject(Input.GetTouch(0).fingerId) : es.IsPointerOverGameObject());
        if (Input.GetMouseButtonDown(0)) { dragging = !overUi; lastX = Input.mousePosition.x; downPos = Input.mousePosition; }
        // dragging = lúc chạm xuống không nằm trên giao diện: bấm nút trong hộp thoại (hộp đóng ngay) không "xuyên" xuống chọn nhà phía sau
        bool clickRelease = Input.GetMouseButtonUp(0) && dragging && !overUi && !idle && (Input.mousePosition - downPos).sqrMagnitude < 100;
        if (!Input.GetMouseButton(0)) dragging = false;
        if (dragging) { yaw += (Input.mousePosition.x - lastX) * 0.3f; lastX = Input.mousePosition.x; homing = false; }
        else if (homing) { yaw = Mathf.Lerp(yaw, 0, Time.unscaledDeltaTime * 8); if (Mathf.Abs(yaw) < 0.1f) { yaw = 0; homing = false; } }
        else if (idle) yaw += Time.deltaTime * 5;
        if (!overUi) distTo = Mathf.Clamp(distTo - Input.mouseScrollDelta.y * 0.8f, 7, 22);
        dist = Mathf.Lerp(dist, distTo, Time.unscaledDeltaTime * 10);
        if (Mathf.Abs(dist - distTo) > 0.01f || homing) busyUntil = Time.unscaledTime + 0.2f;
        float d = dist * Mathf.Max(1, 0.95f / Cam.aspect) * (Low ? 1.2f : 1); // màn dọc: lùi xa theo độ hẹp (điện thoại 390×844 ≈ ×2) để thấy cả khu đất 2 bên
        var rot = Quaternion.Euler(0, yaw, 0);
        Cam.transform.position = rot * (Quaternion.Euler(40, 0, 0) * new Vector3(0, 0, -d)); // 40°: thấy mặt tiền nhà, không chỉ mái
        Cam.transform.LookAt(rot * new Vector3(0, 0, Low ? -4.2f : -2.6f)); // nhìn lệch về phía mình để khu đất của mình không bị hàng bài che
        var pointer = Input.mousePosition;
        bool cameraChanged = !hoverCacheValid || Cam.transform.position != lastRayCameraPosition ||
            Cam.transform.rotation != lastRayCameraRotation || Cam.aspect != lastRayAspect ||
            Screen.width != lastRayWidth || Screen.height != lastRayHeight;
        bool pointerChanged = !hoverCacheValid || pointer != lastRayPointer;
        bool contextChanged = !hoverCacheValid || overUi != lastRayOverUi || idle != lastRayIdle;
        bool shouldRaycast = global::Hover.Touched
            ? clickRelease
            : hoverDirty || cameraChanged || pointerChanged || contextChanged;
        if (shouldRaycast)
        {
            Hover = null;
            HoverOwner = -1;
            if (!overUi && !idle && Physics.Raycast(Cam.ScreenPointToRay(pointer), out var hit, 100f) &&
                hit.collider.GetComponent<DistrictTag>() is DistrictTag tag)
            {
                Hover = tag.card;
                HoverOwner = tag.owner;
            }
            hoverDirty = false;
        }
        else if (global::Hover.Touched)
        {
            Hover = null;
            HoverOwner = -1;
        }
        hoverCacheValid = true;
        lastRayPointer = pointer;
        lastRayCameraPosition = Cam.transform.position;
        lastRayCameraRotation = Cam.transform.rotation;
        lastRayAspect = Cam.aspect;
        lastRayWidth = Screen.width;
        lastRayHeight = Screen.height;
        lastRayOverUi = overUi;
        lastRayIdle = idle;
        if (clickRelease) Picked?.Invoke(Hover, HoverOwner);
        spinners.RemoveAll(t => !t);
        foreach (var t in spinners) t.Rotate(Time.deltaTime * 40, 0, 0, Space.Self);
        if (center) center.Rotate(0, Time.deltaTime * 18, 0); // tượng giữa bàn xoay chậm
        if (podium) foreach (Transform c in podium) if (c.name == "plaque") c.rotation = Quaternion.Euler(0, yaw, 0); // bảng avatar luôn quay về góc nhìn
        // Đỡ nóng máy: đang chạm / kéo / vừa đổi trạng thái / đang có hiệu ứng thì vẽ đủ khung hình;
        // đứng yên thì vẽ 1/3 (phòng chờ bàn tự xoay: 1/2)
        if (Input.GetMouseButton(0) || Input.mouseScrollDelta.y != 0) busyUntil = Time.unscaledTime + 1f;
        UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = Time.unscaledTime < Mathf.Max(busyUntil, Anim.BusyUntil) ? 1 : idle ? 2 : 3;
    }

    // Mỗi màu 1 kiểu công trình ráp từ mảnh Kenney (ô 1×1, sau đó thu nhỏ theo ô đất); giá càng cao càng nhiều tầng.
    // Mặt trước (cửa) quay về −z — phía người chơi ngồi.
    static void District(Transform b, JToken c, float s)
    {
        string color = (string)c["color"], key = (string)c["key"] ?? "";
        int cost = (int?)c["cost"] ?? 1, floors = cost >= 3 ? 2 : 1;
        var roof = Mat(Ui.District(color));
        b.localScale = Vector3.one * s;
        switch (color)
        {
            case "yellow": // dinh thự khung gỗ + ống khói
                for (int f = 0; f < floors; f++) Walls(b, f, f == 0 ? "wall-wood-door" : "wall-wood-window-shutters", "wall-wood-window-shutters", "wall-wood");
                Piece(b, "roof-point", Vector3.up * floors, 0, roof);
                Piece(b, "chimney", new Vector3(0.12f, floors - 0.3f, 0), 90);
                break;
            case "blue": // đền đá, cửa sổ tròn, mái nhọn cao
                for (int f = 0; f < floors; f++) Walls(b, f, f == 0 ? "wall-door" : "wall-window-round", "wall-window-round", "wall");
                Piece(b, "roof-high-point", Vector3.up * floors, 0, roof);
                break;
            case "red": // tháp canh: tường đá, mái bằng, 4 trụ góc, cờ đỏ 2 bên (pháo đài cao 3 tầng)
                if (cost >= 5) floors = 3;
                for (int f = 0; f < floors; f++) Walls(b, f, f == 0 ? "wall-door" : "wall-window-stone", "wall-window-stone", "wall");
                Piece(b, "roof-flat", Vector3.up * floors, 0, Mat(Ui.Hex("#9c968c"))); // mái bằng gốc là mái cỏ → tô màu đá
                for (int i = 0; i < 4; i++)
                    Piece(b, "pillar-stone", new Vector3((i % 2 - 0.5f) * 0.84f, floors, (i / 2 - 0.5f) * 0.84f)).localScale = new Vector3(1.6f, 0.3f, 1.6f);
                Piece(b, "banner-red", Vector3.up * (floors - 1), 0);
                Piece(b, "banner-red", Vector3.up * (floors - 1), 180);
                break;
            case "green": // chợ: sạp hàng; giá cao thành nhà buôn có cờ xanh
                if (cost <= 2) { Piece(b, ((int?)c["id"] ?? 0) % 2 == 0 ? "stall-green" : "stall-red", Vector3.zero); break; }
                for (int f = 0; f < floors - 1; f++) Walls(b, f, f == 0 ? "wall-wood-door" : "wall-wood-window-round", "wall-wood-window-shutters", "wall-wood");
                Piece(b, "roof-point", Vector3.up * (floors - 1), 0, roof);
                Piece(b, "banner-green", Vector3.zero, 0);
                break;
            default: // kỳ quan (tím): 4 kiểu, chọn theo tên công trình
                int h = 0;
                foreach (char ch in key) h += ch;
                switch (h % 4)
                {
                    case 0: // đài phun nước
                        Piece(b, "fountain-round", Vector3.zero).localScale = Vector3.one * 0.5f;
                        Piece(b, "fountain-center", Vector3.zero).localScale = Vector3.one * 0.5f;
                        break;
                    case 1: // cối xay gió
                        Walls(b, 0, "wall-wood-door", "wall-wood-window-shutters", "wall-wood");
                        Walls(b, 1, "wall-wood-window-round", "wall-wood", "wall-wood");
                        Piece(b, "roof-point", Vector3.up * 2, 0, roof);
                        var sails = Piece(b, "windmill", new Vector3(0, 1.5f, -0.6f), 90);
                        sails.localScale = Vector3.one * 0.45f;
                        spinners.Add(sails);
                        break;
                    case 2: // cối xay nước
                        Walls(b, 0, "wall-door", "wall-window-stone", "wall");
                        Walls(b, 1, "wall-window-round", "wall-window-round", "wall");
                        Piece(b, "roof-point", Vector3.up * 2, 0, roof);
                        var wheel = Piece(b, "watermill", new Vector3(0.62f, 0.5f, 0), 0);
                        wheel.localScale = Vector3.one * 0.5f;
                        spinners.Add(wheel);
                        break;
                    default: // tháp phù thuỷ
                        for (int f = 0; f < 3; f++) Walls(b, f, f == 0 ? "wall-door" : "wall-window-round", "wall-window-round", "wall-window-round");
                        Piece(b, "roof-high-point", Vector3.up * 3, 0, roof);
                        break;
                }
                break;
        }
    }

    // Ảnh minh hoạ lá công trình: dựng đúng mẫu nhà trên bàn ở "studio" xa bàn rồi chụp 1 lần (lưu theo màu|giá|tên)
    static readonly Dictionary<string, Texture> arts = new Dictionary<string, Texture>();
    static Camera studio;
    static readonly Vector3 Studio = new Vector3(100, 0, 100);

    public static Texture Art(JToken c) => Snap($"{c["color"]}|{c["cost"]}|{c["key"]}", b => District(b, c, 1));
    // Ảnh lá nhân vật: tượng của nhân vật đó (tượng cao gầy → kéo gần hơn)
    public static Texture CharArt(string key, int rank) => Snap("char|" + key, b => Figure(b, key, rank, 1), 0.72f);

    static Texture Snap(string id, System.Action<Transform> build, float zoom = 1)
    {
        if (arts.TryGetValue(id, out var tex)) return tex;
        if (!studio)
        {
            studio = new GameObject("Studio").AddComponent<Camera>();
            studio.enabled = false;
            studio.clearFlags = CameraClearFlags.SolidColor;
            studio.backgroundColor = Color.clear;
            studio.fieldOfView = 30;
        }
        var b = new GameObject("art").transform;
        b.position = Studio;
        build(b);
        // Canh khung theo kích thước công trình (sạp chợ thấp, tháp cao): nhìn chéo từ trước-trái, hơi cao
        var rs = b.GetComponentsInChildren<Renderer>();
        var box = rs[0].bounds;
        foreach (var r in rs) box.Encapsulate(r.bounds);
        float fit = zoom * box.extents.magnitude / Mathf.Sin(studio.fieldOfView * 0.5f * Mathf.Deg2Rad);
        studio.transform.position = box.center + new Vector3(-0.38f, 0.42f, -0.82f).normalized * fit;
        studio.transform.LookAt(box.center);
        var rt = new RenderTexture(192, 192, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        studio.targetTexture = rt;
        studio.Render();
        studio.targetTexture = null;
        DestroyImmediate(b.gameObject);
        return arts[id] = rt;
    }

    // 4 bức tường quanh ô ở tầng y. Mảnh tường Kenney nằm ở mặt −x của ô: xoay 270° ra mặt trước (−z), 90° ra sau
    static void Walls(Transform b, float y, string front, string side, string back)
    {
        Piece(b, front, Vector3.up * y, 270);
        Piece(b, side, Vector3.up * y, 0);
        Piece(b, side, Vector3.up * y, 180);
        Piece(b, back, Vector3.up * y, 90);
    }

    static Transform Piece(Transform parent, string name, Vector3 pos, float rotY = 0, Material tint = null)
    {
        if (!pieces.TryGetValue(name, out var src)) pieces[name] = src = Resources.Load<GameObject>("Kenney/" + name);
        var t = Instantiate(src, parent).transform;
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(0, rotY, 0);
        if (tint) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.sharedMaterial = tint;
        return t;
    }

    // Vương miện trên gối nhung (gốc ở đáy gối, rộng ~0,55): gối đỏ có tua vàng 4 góc, vành vàng gắn đá đỏ / xanh,
    // lòng nhung đỏ, 5 chóp nhọn có ngọc ở đỉnh
    static void Crown(Transform parent)
    {
        Color gold = Ui.Gold, hi = Ui.GoldHi, velvet = Ui.Hex("#8e1f2a");
        Part(parent, PrimitiveType.Cube, velvet, new Vector3(0, 0.05f, 0), new Vector3(0.56f, 0.1f, 0.56f));
        for (int i = 0; i < 4; i++)
            Part(parent, PrimitiveType.Sphere, hi, new Vector3((i % 2 - 0.5f) * 0.56f, 0.05f, (i / 2 - 0.5f) * 0.56f), Vector3.one * 0.07f);
        var c = new GameObject("crown").transform;
        c.SetParent(parent, false);
        c.localPosition = Vector3.up * 0.1f;
        Round(Part(c, PrimitiveType.Cylinder, gold, new Vector3(0, 0.08f, 0), new Vector3(0.42f, 0.08f, 0.42f)));
        Part(c, PrimitiveType.Sphere, velvet, new Vector3(0, 0.16f, 0), new Vector3(0.36f, 0.2f, 0.36f));
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2 / 5 + Mathf.PI / 2; // 1 chóp quay ra trước (−z)
            var d = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
            Cone(c, gold, d * 0.17f + Vector3.up * 0.14f, 0.12f, 0.2f);
            Part(c, PrimitiveType.Sphere, hi, d * 0.17f + Vector3.up * 0.35f, Vector3.one * 0.06f);
            Part(c, PrimitiveType.Sphere, i % 2 == 0 ? Ui.Hex("#d23a4a") : Ui.Hex("#3c78d0"), d * 0.215f + Vector3.up * 0.08f, Vector3.one * 0.06f);
        }
    }

    // Tượng nhân vật kiểu quân cờ: đế, áo choàng hình nón (màu theo số), đầu, mũ theo số, đồ cầm tay theo nhân vật.
    // Cao ~1 đơn vị (trước khi nhân scale), mặt quay về −z
    static readonly string[] Robes = { "#34303d", "#6b4a2b", "#5b3f8a", "#d9a520", "#3c78d0", "#36985a", "#8a7350", "#c4402f", "#a0507a" };
    public static Color Robe(int rank) => Ui.Hex(Robes[Mathf.Clamp(rank, 1, 9) - 1]);

    public static Transform Figure(Transform parent, string key, int rank, float scale)
    {
        var f = new GameObject("figure-" + key).transform;
        f.SetParent(parent, false);
        f.localScale = Vector3.one * scale;
        rank = Mathf.Clamp(rank, 1, 9);
        Color robe = Ui.Hex(Robes[rank - 1]), gold = Ui.Gold;
        Round(Part(f, PrimitiveType.Cylinder, Ui.Hex("#2a2420"), new Vector3(0, 0.03f, 0), new Vector3(0.56f, 0.03f, 0.56f)));
        Cone(f, robe, new Vector3(0, 0.06f, 0), 0.5f, 0.66f);
        Part(f, PrimitiveType.Sphere, Ui.Hex("#e9c7a1"), new Vector3(0, 0.8f, 0), Vector3.one * 0.27f);
        foreach (float ex in new[] { -0.05f, 0.05f }) Part(f, PrimitiveType.Sphere, Ui.Hex("#1a1410"), new Vector3(ex, 0.82f, -0.122f), Vector3.one * 0.035f); // mắt
        switch (rank)
        {
            case 1: Cone(f, Ui.Hex("#1e1b24"), new Vector3(0, 0.74f, 0), 0.34f, 0.34f); break; // mũ trùm đen
            case 2: Cone(f, Ui.Hex("#4a3420"), new Vector3(0, 0.75f, 0), 0.33f, 0.3f); break; // mũ trùm nâu
            case 3: // mũ phù thuỷ có vành
                Part(f, PrimitiveType.Cylinder, robe, new Vector3(0, 0.9f, 0), new Vector3(0.42f, 0.012f, 0.42f));
                Cone(f, robe, new Vector3(0, 0.9f, 0), 0.26f, 0.5f);
                break;
            case 4: // vương miện
                Part(f, PrimitiveType.Cylinder, gold, new Vector3(0, 0.95f, 0), new Vector3(0.25f, 0.04f, 0.25f));
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * 2 / 5;
                    Part(f, PrimitiveType.Sphere, Ui.GoldHi, new Vector3(Mathf.Cos(a) * 0.11f, 1.01f, Mathf.Sin(a) * 0.11f), Vector3.one * 0.05f);
                }
                break;
            case 5: // mũ giám mục
                Cone(f, Ui.Hex("#f2ead8"), new Vector3(0, 0.87f, 0), 0.22f, 0.4f);
                Part(f, PrimitiveType.Cylinder, gold, new Vector3(0, 0.89f, 0), new Vector3(0.23f, 0.015f, 0.23f));
                break;
            case 6: // mũ nồi thương nhân
                Part(f, PrimitiveType.Sphere, Ui.Hex("#2f6b45"), new Vector3(0, 0.93f, 0), new Vector3(0.32f, 0.12f, 0.32f));
                break;
            case 7: // mũ thợ xây
                Part(f, PrimitiveType.Sphere, Ui.Hex("#e0b040"), new Vector3(0, 0.9f, 0), new Vector3(0.3f, 0.2f, 0.3f));
                Part(f, PrimitiveType.Cylinder, Ui.Hex("#e0b040"), new Vector3(0, 0.88f, 0), new Vector3(0.36f, 0.01f, 0.36f));
                break;
            case 8: // mũ sắt + chùm lông đỏ
                Part(f, PrimitiveType.Sphere, Ui.Hex("#9aa0a8"), new Vector3(0, 0.86f, 0), new Vector3(0.3f, 0.25f, 0.3f));
                Part(f, PrimitiveType.Cube, Ui.Hex("#c4402f"), new Vector3(0, 1.02f, 0), new Vector3(0.04f, 0.12f, 0.16f));
                break;
            default: // vương miện nhỏ có ngọc
                Part(f, PrimitiveType.Cylinder, gold, new Vector3(0, 0.94f, 0), new Vector3(0.22f, 0.02f, 0.22f));
                Part(f, PrimitiveType.Sphere, Ui.Hex("#c58bff"), new Vector3(0, 0.97f, -0.1f), Vector3.one * 0.05f);
                break;
        }
        Prop(f, key);
        return f;
    }

    // Đồ cầm tay theo nhân vật (bên phải tượng)
    static void Prop(Transform f, string key)
    {
        Color steel = Ui.Hex("#c9ced6"), gold = Ui.Gold, wood = Ui.Hex("#6b4426"), paper = Ui.Hex("#f2ead8");
        var h = new Vector3(0.27f, 0.42f, -0.08f);
        var up = Vector3.up;
        var flat = Quaternion.Euler(90, 0, 0);
        var side = Quaternion.Euler(0, 0, 90);
        switch (key)
        {
            case "assassin": Part(f, PrimitiveType.Cube, steel, h + up * 0.12f, new Vector3(0.03f, 0.26f, 0.07f)); break; // dao
            case "witch": Part(f, PrimitiveType.Cylinder, wood, h + up * 0.15f, new Vector3(0.025f, 0.32f, 0.025f)); Cone(f, Ui.Hex("#b08a40"), h - up * 0.2f, 0.12f, 0.16f); break; // chổi
            case "magistrate": case "architect": // búa
                Part(f, PrimitiveType.Cube, wood, h + up * 0.06f, new Vector3(0.035f, 0.24f, 0.035f));
                Part(f, PrimitiveType.Cube, key == "architect" ? steel : wood, h + up * 0.19f, new Vector3(0.15f, 0.07f, 0.07f));
                break;
            case "thief": Part(f, PrimitiveType.Sphere, Ui.Hex("#7a5a30"), h, Vector3.one * 0.17f); break; // túi
            case "spy": Part(f, PrimitiveType.Cylinder, gold, h + up * 0.1f, new Vector3(0.05f, 0.1f, 0.05f), side); break; // ống nhòm
            case "blackmailer": case "diplomat": case "patrician": // thư / cuộn giấy
                if (key == "blackmailer") Part(f, PrimitiveType.Cube, paper, h + up * 0.1f, new Vector3(0.15f, 0.1f, 0.01f));
                else Part(f, PrimitiveType.Cylinder, paper, h + up * 0.1f, new Vector3(0.06f, 0.09f, 0.06f), side);
                break;
            case "magician": Part(f, PrimitiveType.Sphere, Ui.Hex("#9fd0ff"), h + up * 0.12f, Vector3.one * 0.13f); break; // quả cầu
            case "wizard": case "abbot": // gậy
                Part(f, PrimitiveType.Cylinder, key == "abbot" ? gold : wood, h + up * 0.15f, new Vector3(0.026f, 0.4f, 0.026f));
                Part(f, PrimitiveType.Sphere, key == "abbot" ? gold : Ui.Hex("#7dffb0"), h + up * 0.57f, Vector3.one * 0.08f);
                break;
            case "seer": Part(f, PrimitiveType.Sphere, Ui.Hex("#c58bff"), h + up * 0.1f, Vector3.one * 0.15f); break; // cầu pha lê
            case "king": // quyền trượng
                Part(f, PrimitiveType.Cylinder, gold, h + up * 0.12f, new Vector3(0.03f, 0.2f, 0.03f));
                Part(f, PrimitiveType.Sphere, gold, h + up * 0.34f, Vector3.one * 0.07f);
                break;
            case "emperor": Part(f, PrimitiveType.Sphere, gold, h + up * 0.1f, Vector3.one * 0.12f); Part(f, PrimitiveType.Cube, gold, h + up * 0.19f, new Vector3(0.02f, 0.06f, 0.02f)); break;
            case "bishop": case "cardinal": case "scholar": // sách
                Part(f, PrimitiveType.Cube, Ui.Hex(key == "bishop" ? "#8b2a2a" : key == "cardinal" ? "#5b2a6b" : "#6b4a2b"), h + up * 0.08f, new Vector3(0.12f, 0.15f, 0.05f));
                break;
            case "merchant": case "taxcollector": // túi vàng / chồng xu
                Part(f, PrimitiveType.Sphere, gold, h, Vector3.one * 0.15f);
                Part(f, PrimitiveType.Cylinder, Ui.GoldHi, h + new Vector3(0.02f, -0.18f, -0.05f), new Vector3(0.1f, 0.012f, 0.1f));
                break;
            case "alchemist": Part(f, PrimitiveType.Sphere, Ui.Hex("#7dffb0"), h + up * 0.08f, Vector3.one * 0.12f); Part(f, PrimitiveType.Cylinder, Ui.Hex("#cfe8d8"), h + up * 0.17f, new Vector3(0.04f, 0.05f, 0.04f)); break; // bình
            case "trader": Part(f, PrimitiveType.Cylinder, gold, h + up * 0.1f, new Vector3(0.14f, 0.012f, 0.14f), flat); break; // đồng xu lớn
            case "navigator": Part(f, PrimitiveType.Cylinder, Ui.Hex("#3c78d0"), h + up * 0.1f, new Vector3(0.14f, 0.012f, 0.14f), flat); break; // la bàn
            case "warlord": // kiếm
                Part(f, PrimitiveType.Cube, steel, h + up * 0.22f, new Vector3(0.035f, 0.42f, 0.07f));
                Part(f, PrimitiveType.Cube, gold, h + up * 0.02f, new Vector3(0.14f, 0.03f, 0.04f));
                break;
            case "marshal": Round(Part(f, PrimitiveType.Cylinder, Ui.Hex("#c4402f"), h + new Vector3(0.04f, 0.06f, 0), new Vector3(0.26f, 0.015f, 0.26f), side)); break; // khiên
            case "queen": Part(f, PrimitiveType.Sphere, Ui.Hex("#ff6b8a"), h + up * 0.14f, Vector3.one * 0.08f); Part(f, PrimitiveType.Cylinder, Ui.Hex("#36985a"), h, new Vector3(0.015f, 0.12f, 0.015f)); break; // hoa
            case "artist": Part(f, PrimitiveType.Cylinder, wood, h + up * 0.12f, new Vector3(0.025f, 0.18f, 0.025f)); Part(f, PrimitiveType.Sphere, Ui.Hex("#3c78d0"), h + up * 0.3f, Vector3.one * 0.05f); break; // cọ vẽ
        }
    }

    // Khối nón (bán kính 0.5, cao 1, đáy ở y = 0; 20 mặt, mỗi mặt phẳng — hợp kiểu low-poly) cho áo choàng & mũ
    static Mesh cone;
    static void Cone(Transform parent, Color c, Vector3 pos, float d, float h)
    {
        if (!cone)
        {
            const int n = 20;
            var v = new List<Vector3>();
            var nr = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n, am = (a0 + a1) / 2;
                var normal = new Vector3(Mathf.Cos(am), 0.5f, Mathf.Sin(am)).normalized;
                int k = v.Count;
                v.Add(new Vector3(Mathf.Cos(a0) * 0.5f, 0, Mathf.Sin(a0) * 0.5f));
                v.Add(Vector3.up);
                v.Add(new Vector3(Mathf.Cos(a1) * 0.5f, 0, Mathf.Sin(a1) * 0.5f));
                nr.Add(normal);
                nr.Add(normal);
                nr.Add(normal);
                tri.AddRange(new[] { k + 1, k + 2, k });
            }
            int c0 = v.Count;
            v.Add(Vector3.zero);
            nr.Add(Vector3.down);
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f));
                nr.Add(Vector3.down);
            }
            for (int i = 0; i < n; i++) tri.AddRange(new[] { c0, c0 + i + 1, c0 + i + 2 });
            cone = new Mesh();
            cone.SetVertices(v);
            cone.SetNormals(nr);
            cone.SetTriangles(tri, 0);
            cone.RecalculateBounds();
        }
        Part(parent, PrimitiveType.Cube, c, pos, new Vector3(d, h, d)).GetComponent<MeshFilter>().sharedMesh = cone;
    }

    static GameObject Part(Transform parent, PrimitiveType type, Color c, Vector3 pos, Vector3 scale, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.GetComponent<Renderer>().sharedMaterial = Mat(c);
        return go;
    }

    // Trụ 72 cạnh (cùng kích thước trụ của Unity: bán kính 0.5, cao 2) — trụ 20 cạnh lộ góc ở mặt bàn lớn
    static void Round(GameObject go)
    {
        if (!smooth)
        {
            const int n = 72;
            var v = new List<Vector3>();
            var nr = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i <= n; i++) // mặt bên
            {
                float a = i * Mathf.PI * 2 / n;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * 0.5f + Vector3.up);
                v.Add(d * 0.5f + Vector3.down);
                nr.Add(d);
                nr.Add(d);
                if (i < n) tri.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
            }
            foreach (int up in new[] { 1, -1 }) // nắp trên, nắp dưới
            {
                int c = v.Count;
                v.Add(Vector3.up * up);
                nr.Add(Vector3.up * up);
                for (int i = 0; i <= n; i++)
                {
                    float a = i * Mathf.PI * 2 / n;
                    v.Add(new Vector3(Mathf.Cos(a) * 0.5f, up, Mathf.Sin(a) * 0.5f));
                    nr.Add(Vector3.up * up);
                }
                for (int i = 0; i < n; i++) tri.AddRange(up > 0 ? new[] { c, c + i + 2, c + i + 1 } : new[] { c, c + i + 1, c + i + 2 });
            }
            smooth = new Mesh();
            smooth.SetVertices(v);
            smooth.SetNormals(nr);
            smooth.SetTriangles(tri, 0);
            smooth.RecalculateBounds();
        }
        go.GetComponent<MeshFilter>().sharedMesh = smooth;
    }

    // 1 vật liệu cho mỗi màu (dùng chung), nhân bản từ vật liệu gốc
    public static Material Mat(Color c)
    {
        if (mats.TryGetValue(c, out var m)) return m;
        if (!baseMat) baseMat = Resources.Load<Material>("Base"); // tạo bởi Editor/CitadelsBuild.cs
        if (!baseMat)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
            Destroy(tmp);
        }
        m = new Material(baseMat) { color = c };
        m.SetFloat("_Glossiness", 0.15f);
        return mats[c] = m;
    }
}

// Đánh dấu 1 công trình trên bàn (để soi bằng chuột / chạm)
public class DistrictTag : MonoBehaviour
{
    public JToken card;
    public int owner;
}
