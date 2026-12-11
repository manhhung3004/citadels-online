using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

// Bàn 3D: bàn gỗ tròn, mỗi người 1 khu đất quanh bàn (mình ở phía trước camera), công trình dựng từ khối cơ bản theo màu.
// Kéo chuột / vuốt ngang để xoay bàn, lăn chuột để phóng to. Chưa vào ván thì bàn tự xoay chậm.
public class Table : MonoBehaviour
{
    const float R = 3.7f; // bán kính vòng khu đất
    public Camera Cam { get; private set; }
    public readonly List<Vector3> Anchors = new List<Vector3>(); // chỗ đặt nhãn tên từng người (toạ độ thế giới)
    float yaw, dist = 12f, lastX;
    bool dragging, idle = true;
    readonly List<Transform> plots = new List<Transform>();
    readonly List<string> sigs = new List<string>();
    static Material baseMat;
    static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
    // Nhắc tên các component CreatePrimitive cần để bản build WebGL không cắt mất (theo tài liệu Unity về CreatePrimitive)
    static readonly System.Type[] keep = { typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider) };

    void Awake()
    {
        Cam = new GameObject("Camera").AddComponent<Camera>();
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = Ui.Bg;
        Cam.fieldOfView = 38;

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Ui.Hex("#56607a");
        RenderSettings.ambientEquatorColor = Ui.Hex("#3a3028");
        RenderSettings.ambientGroundColor = Ui.Bg;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.025f;
        RenderSettings.fogColor = Ui.Bg;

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

        // Bàn: mặt gỗ, vòng gỗ sáng, nỉ xanh ở giữa, chân bàn, sàn
        Part(transform, PrimitiveType.Cylinder, Ui.Hex("#5a3a22"), new Vector3(0, -0.3f, 0), new Vector3(11.6f, 0.3f, 11.6f));
        Part(transform, PrimitiveType.Cylinder, Ui.Hex("#7a5130"), new Vector3(0, -0.02f, 0), new Vector3(11f, 0.03f, 11f));
        Part(transform, PrimitiveType.Cylinder, Ui.Hex("#1f3b2e"), Vector3.zero, new Vector3(4.2f, 0.03f, 4.2f));
        Part(transform, PrimitiveType.Cylinder, Ui.Hex("#3b2616"), new Vector3(0, -2.5f, 0), new Vector3(1.6f, 2.2f, 1.6f));
        Part(transform, PrimitiveType.Plane, Ui.Hex("#151a26"), new Vector3(0, -4.6f, 0), new Vector3(6, 1, 6));
    }

    // Vẽ lại theo trạng thái ván (null = chưa vào ván); chỉ dựng lại khu đất nào có thay đổi
    public void Sync(JObject g)
    {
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
        float width = Mathf.Min(2.7f, 2 * Mathf.PI * R / Mathf.Max(n, 1) * 0.86f);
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
            Anchors.Add(dir * (R + 1.3f) + Vector3.up * 0.3f);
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
        Cam.transform.position = rot * (Quaternion.Euler(50, 0, 0) * new Vector3(0, 0, -d));
        Cam.transform.LookAt(rot * new Vector3(0, 0, -1.5f)); // nhìn lệch về phía mình để khu đất của mình không bị hàng bài che
    }

    void BuildPlot(Transform plot, JToken p, float width, bool active)
    {
        Part(plot, PrimitiveType.Cube, active ? Ui.Hex("#c9a24a") : Ui.Hex("#6f6a62"), new Vector3(0, 0.04f, 0), new Vector3(width, 0.08f, 1.9f));
        Part(plot, PrimitiveType.Cube, Ui.Hex("#4f6b3a"), new Vector3(0, 0.085f, 0), new Vector3(width - 0.14f, 0.02f, 1.76f));
        var city = p["city"] as JArray;
        int k = city?.Count ?? 0, cols = Mathf.Max(4, Mathf.CeilToInt(k / 2f));
        float cell = (width - 0.2f) / cols, s = Mathf.Min(0.5f, cell * 0.8f);
        for (int j = 0; j < k; j++)
        {
            var b = new GameObject("district").transform;
            b.SetParent(plot, false);
            b.localPosition = new Vector3(-(width - 0.2f) / 2 + cell * (j % cols + 0.5f), 0.095f, j < cols ? 0.35f : -0.25f);
            District(b, (string)city[j]["color"], (int?)city[j]["cost"] ?? 1, s);
        }
        // Vàng: chồng xu ở góc ngoài bên phải (tối đa 15 xu)
        int gold = Mathf.Min(15, (int?)p["gold"] ?? 0);
        for (int j = 0; j < gold; j++)
            Part(plot, PrimitiveType.Cylinder, Ui.Gold, new Vector3(width / 2 - 0.22f - (j / 5) * 0.27f, 0.11f + (j % 5) * 0.045f, -0.72f), new Vector3(0.22f, 0.02f, 0.22f));
        if ((bool?)p["hasCrown"] == true) Crown(plot, new Vector3(-width / 2 + 0.3f, 0.1f, -0.7f));
    }

    // Mỗi màu 1 kiểu nhà, cao theo giá
    static void District(Transform b, string color, int cost, float s)
    {
        var roof = Ui.District(color);
        float h = s * (0.5f + 0.13f * cost);
        Color wall = Ui.Hex("#e9dfc8"), stone = Ui.Hex("#9c968c");
        switch (color)
        {
            case "red": // pháo đài: khối đá, răng cưa 4 góc, cờ
                Part(b, PrimitiveType.Cube, stone, new Vector3(0, h / 2, 0), new Vector3(s, h, s));
                for (int i = 0; i < 4; i++)
                    Part(b, PrimitiveType.Cube, stone, new Vector3((i % 2 - 0.5f) * s * 0.8f, h + s * 0.08f, (i / 2 - 0.5f) * s * 0.8f), Vector3.one * s * 0.2f);
                Part(b, PrimitiveType.Cube, roof, new Vector3(0, h * 0.7f, -s * 0.505f), new Vector3(s * 0.35f, h * 0.45f, 0.01f));
                break;
            case "blue": // đền: gian thờ + tháp mái vòm
                Part(b, PrimitiveType.Cube, wall, new Vector3(0, h * 0.3f, 0.06f), new Vector3(s * 0.9f, h * 0.6f, s * 0.7f));
                Gable(b, roof, h * 0.6f, 0.06f, s * 0.98f, s * 0.78f);
                Part(b, PrimitiveType.Cylinder, wall, new Vector3(0, h * 0.5f, -s * 0.3f), new Vector3(s * 0.3f, h * 0.5f, s * 0.3f));
                Part(b, PrimitiveType.Sphere, roof, new Vector3(0, h, -s * 0.3f), Vector3.one * s * 0.32f);
                break;
            case "purple": // kỳ quan: tháp tròn cao + quả cầu
                Part(b, PrimitiveType.Cylinder, Ui.Hex("#6b5a8a"), new Vector3(0, h * 0.6f, 0), new Vector3(s * 0.55f, h * 0.6f, s * 0.55f));
                Part(b, PrimitiveType.Cylinder, roof, new Vector3(0, h * 1.2f, 0), new Vector3(s * 0.68f, s * 0.06f, s * 0.68f));
                Part(b, PrimitiveType.Sphere, Ui.Hex("#d9b8ff"), new Vector3(0, h * 1.2f + s * 0.22f, 0), Vector3.one * s * 0.3f);
                break;
            case "green": // nhà buôn: nhà thấp + mái hiên
                Part(b, PrimitiveType.Cube, wall, new Vector3(0, h * 0.35f, 0), new Vector3(s * 0.85f, h * 0.7f, s * 0.7f));
                Gable(b, roof, h * 0.7f, 0, s * 0.95f, s * 0.78f);
                Part(b, PrimitiveType.Cube, roof, new Vector3(0, h * 0.4f, -s * 0.42f), new Vector3(s * 0.7f, 0.02f, s * 0.18f), Quaternion.Euler(-20, 0, 0));
                break;
            default: // quý tộc: dinh thự rộng + ống khói
                Part(b, PrimitiveType.Cube, wall, new Vector3(0, h * 0.4f, 0), new Vector3(s, h * 0.8f, s * 0.75f));
                Gable(b, roof, h * 0.8f, 0, s * 1.06f, s * 0.82f);
                Part(b, PrimitiveType.Cube, stone, new Vector3(s * 0.3f, h * 0.95f, s * 0.1f), new Vector3(s * 0.12f, h * 0.35f, s * 0.12f));
                break;
        }
    }

    // Mái hai dốc: khối lập phương xoay 45° quanh trục x, nửa dưới chìm trong tường
    static void Gable(Transform b, Color c, float y, float z, float w, float d)
    {
        float e = d / Mathf.Sqrt(2);
        Part(b, PrimitiveType.Cube, c, new Vector3(0, y, z), new Vector3(w, e, e), Quaternion.Euler(45, 0, 0));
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

    // 1 vật liệu cho mỗi màu (dùng chung), nhân bản từ vật liệu mặc định của khối cơ bản
    static Material Mat(Color c)
    {
        if (mats.TryGetValue(c, out var m)) return m;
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
