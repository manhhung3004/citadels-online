using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

// Bàn 3D: bàn gỗ tròn, mỗi người 1 khu đất quanh bàn (mình ở phía trước camera), công trình ráp từ mảnh
// Kenney Fantasy Town Kit (CC0, Resources/Kenney). Kéo chuột / vuốt ngang để xoay bàn, lăn chuột để phóng to.
// Chưa vào ván thì bàn tự xoay chậm.
public class Table : MonoBehaviour
{
    const float R = 3.9f; // bán kính vòng khu đất
    public Camera Cam { get; private set; }
    public readonly List<Vector3> Anchors = new List<Vector3>(); // chỗ đặt nhãn tên từng người (toạ độ thế giới)
    float yaw, dist = 12.5f, lastX, busyUntil;
    bool dragging, idle = true;
    readonly List<Transform> plots = new List<Transform>();
    readonly List<string> sigs = new List<string>();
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

        // Bàn: mặt gỗ, vòng gỗ sáng, nỉ xanh ở giữa, chân bàn (trụ mịn), sàn
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#3e2818"), new Vector3(0, -0.3f, 0), new Vector3(11.4f, 0.3f, 11.4f)));
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#5c3c24"), new Vector3(0, -0.02f, 0), new Vector3(10.8f, 0.03f, 10.8f)));
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#22392c"), Vector3.zero, new Vector3(3.4f, 0.03f, 3.4f)));
        Round(Part(transform, PrimitiveType.Cylinder, Ui.Hex("#3b2616"), new Vector3(0, -2.5f, 0), new Vector3(1.6f, 2.2f, 1.6f)));
        Part(transform, PrimitiveType.Plane, Ui.Hex("#151a26"), new Vector3(0, -4.6f, 0), new Vector3(6, 1, 6));
    }

    // Vẽ lại theo trạng thái ván (null = chưa vào ván); chỉ dựng lại khu đất nào có thay đổi
    public void Sync(JObject g)
    {
        if (idle && g != null) yaw = 0; // vào ván: quay về nhìn từ chỗ mình ngồi
        busyUntil = Time.unscaledTime + 1.5f;
        idle = g == null;
        var players = g?["players"] as JArray;
        int n = players?.Count ?? 0, me = Mathf.Max(0, (int?)g?["me"] ?? 0), actor = (int?)g?["actor"] ?? -1;
        if (plots.Count != n)
        {
            foreach (var p in plots) Destroy(p.gameObject);
            plots.Clear();
            sigs.Clear();
        }
        Anchors.Clear();
        float width = Mathf.Min(3.1f, 2 * Mathf.PI * R / Mathf.Max(n, 1) * 0.86f);
        for (int i = 0; i < n; i++)
        {
            float a = (i - me) * Mathf.PI * 2 / n;
            var dir = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
            if (plots.Count <= i)
            {
                var t = new GameObject("plot" + i).transform;
                t.SetParent(transform, false);
                plots.Add(t);
                sigs.Add("");
            }
            var plot = plots[i];
            plot.localPosition = dir * R;
            plot.localRotation = Quaternion.LookRotation(-dir);
            Anchors.Add(dir * (R + 1.4f) + Vector3.up * 0.3f);
            var p = players[i];
            string sig = $"{p["city"]}|{p["gold"]}|{p["hasCrown"]}|{i == actor}|{width}";
            if (sig == sigs[i]) continue;
            sigs[i] = sig;
            foreach (Transform c in plot) Destroy(c.gameObject);
            BuildPlot(plot, p, width, i == actor);
        }
    }

    void LateUpdate()
    {
        var es = EventSystem.current;
        bool overUi = es && (Input.touchCount > 0 ? es.IsPointerOverGameObject(Input.GetTouch(0).fingerId) : es.IsPointerOverGameObject());
        if (Input.GetMouseButtonDown(0)) { dragging = !overUi; lastX = Input.mousePosition.x; }
        if (!Input.GetMouseButton(0)) dragging = false;
        if (dragging) { yaw += (Input.mousePosition.x - lastX) * 0.3f; lastX = Input.mousePosition.x; }
        else if (idle) yaw += Time.deltaTime * 5;
        if (!overUi) dist = Mathf.Clamp(dist - Input.mouseScrollDelta.y * 0.8f, 7, 22);
        float d = Cam.aspect < 1 ? dist * 1.5f : dist; // màn dọc: lùi xa để thấy cả bàn
        var rot = Quaternion.Euler(0, yaw, 0);
        Cam.transform.position = rot * (Quaternion.Euler(40, 0, 0) * new Vector3(0, 0, -d)); // 40°: thấy mặt tiền nhà, không chỉ mái
        Cam.transform.LookAt(rot * new Vector3(0, 0, -2.6f)); // nhìn lệch về phía mình để khu đất của mình không bị hàng bài che
        spinners.RemoveAll(t => !t);
        foreach (var t in spinners) t.Rotate(Time.deltaTime * 40, 0, 0, Space.Self);
        // Đỡ nóng máy: đang chạm / kéo / vừa đổi trạng thái thì vẽ đủ khung hình; đứng yên thì vẽ 1/3 (phòng chờ bàn tự xoay: 1/2)
        if (Input.GetMouseButton(0) || Input.mouseScrollDelta.y != 0) busyUntil = Time.unscaledTime + 1f;
        UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = Time.unscaledTime < busyUntil ? 1 : idle ? 2 : 3;
    }

    void BuildPlot(Transform plot, JToken p, float width, bool active)
    {
        Part(plot, PrimitiveType.Cube, active ? Ui.Hex("#c9a24a") : Ui.Hex("#6f6a62"), new Vector3(0, 0.04f, 0), new Vector3(width, 0.08f, 2.1f));
        Part(plot, PrimitiveType.Cube, Ui.Hex("#4f6b3a"), new Vector3(0, 0.085f, 0), new Vector3(width - 0.14f, 0.02f, 1.96f));
        // Cây ở 2 góc phía trong bàn
        foreach (float sx in new[] { -1f, 1f })
            Piece(plot, sx < 0 ? "tree" : "tree-high", new Vector3(sx * (width / 2 - 0.2f), 0.095f, 0.85f)).localScale = Vector3.one * 0.3f;
        var city = p["city"] as JArray;
        int k = city?.Count ?? 0, cols = Mathf.Max(4, Mathf.CeilToInt(k / 2f));
        float cell = (width - 0.2f) / cols, s = Mathf.Min(0.7f, cell * 0.85f);
        for (int j = 0; j < k; j++)
        {
            var b = new GameObject("district").transform;
            b.SetParent(plot, false);
            b.localPosition = new Vector3(-(width - 0.2f) / 2 + cell * (j % cols + 0.5f), 0.095f, j < cols ? 0.38f : -0.32f);
            District(b, city[j], s);
        }
        // Vàng: chồng xu ở góc ngoài bên phải (tối đa 15 xu)
        int gold = Mathf.Min(15, (int?)p["gold"] ?? 0);
        for (int j = 0; j < gold; j++)
            Part(plot, PrimitiveType.Cylinder, Ui.Gold, new Vector3(width / 2 - 0.22f - (j / 5) * 0.27f, 0.11f + (j % 5) * 0.045f, -0.85f), new Vector3(0.22f, 0.02f, 0.22f));
        if ((bool?)p["hasCrown"] == true) Crown(plot, new Vector3(-width / 2 + 0.3f, 0.1f, -0.83f));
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

    public static Texture Art(JToken c)
    {
        string id = $"{c["color"]}|{c["cost"]}|{c["key"]}";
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
        District(b, c, 1);
        // Canh khung theo kích thước công trình (sạp chợ thấp, tháp cao): nhìn chéo từ trước-trái, hơi cao
        var rs = b.GetComponentsInChildren<Renderer>();
        var box = rs[0].bounds;
        foreach (var r in rs) box.Encapsulate(r.bounds);
        float fit = box.extents.magnitude / Mathf.Sin(studio.fieldOfView * 0.5f * Mathf.Deg2Rad);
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

    static void Crown(Transform plot, Vector3 at)
    {
        Part(plot, PrimitiveType.Cylinder, Ui.GoldHi, at + Vector3.up * 0.06f, new Vector3(0.34f, 0.06f, 0.34f));
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2 / 5;
            Part(plot, PrimitiveType.Sphere, Ui.Gold, at + new Vector3(Mathf.Cos(a) * 0.15f, 0.17f, Mathf.Sin(a) * 0.15f), Vector3.one * 0.07f);
        }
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
    static Material Mat(Color c)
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
