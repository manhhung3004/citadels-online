// Soi DayNight trong Edit Mode (không thuộc bản build, không cần Play Mode): dựng cảnh thử ở xa (0,0,5000) — bàn, 5 công trình,
// nhà có cửa sổ sáng, đèn lồng, cây Kenney — áp 4 cảnh trời, chụp PNG vào outDir, rồi trả lại RenderSettings và xoá hết.
// Khi DayNight.cs chưa vào Assets: ghép file này với DayNight.cs rồi `script run --file <ghép> --entry DayNightPreview.Run --args '["<outDir>"]'`
using System.IO;
using System.Reflection;
using UnityEngine;

public static class DayNightPreview
{
    public static string Run(string outDir)
    {
        var bf = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var keep = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.skybox);
        var root = new GameObject("daynight-preview") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = new Vector3(0, 0, 5000);
        var made = new System.Collections.Generic.List<Object> { root };
        var baseMat = Resources.Load<Material>("Base");
        Material Mat(Color c) { var m = new Material(baseMat) { color = c }; m.SetFloat("_Glossiness", 0.15f); made.Add(m); return m; }
        GameObject Part(PrimitiveType p, Color c, Vector3 pos, Vector3 s)
        {
            var go = GameObject.CreatePrimitive(p);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos; go.transform.localScale = s;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go;
        }
        Transform Piece(string name, Vector3 pos, float rotY, float s, Material tint)
        {
            var t = Object.Instantiate(Resources.Load<GameObject>("Kenney/" + name), root.transform).transform;
            t.localPosition = pos; t.localRotation = Quaternion.Euler(0, rotY, 0); t.localScale = Vector3.one * s;
            if (tint) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.sharedMaterial = tint;
            return t;
        }
        try
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            var glow = Mat(new Color(13, 10, 0.9f));
            var dim = new Material(Resources.Load<GameObject>("Kenney/tree").GetComponentInChildren<Renderer>().sharedMaterial) { color = Ui.Hex("#6a7288") };
            made.Add(dim);
            DayNight.AddGlow(glow);
            // Sân + bàn + 5 công trình (khối màu) + 1 chồng xu
            Part(PrimitiveType.Plane, Ui.Hex("#2e2f35"), Vector3.zero, new Vector3(3, 1, 3));
            Part(PrimitiveType.Cylinder, Ui.Hex("#3e2818"), new Vector3(0, 0.15f, 0), new Vector3(12, 0.15f, 12));
            Part(PrimitiveType.Cylinder, Ui.Hex("#22392c"), new Vector3(0, 0.31f, 0), new Vector3(3.4f, 0.01f, 3.4f));
            string[] cols = { "yellow", "blue", "green", "red", "purple" };
            for (int i = 0; i < 5; i++)
            {
                float a = (i - 2) * 0.5f;
                var p = new Vector3(Mathf.Sin(a) * 4, 0.3f, -Mathf.Cos(a) * 4);
                Part(PrimitiveType.Cube, Ui.District(cols[i]), p + Vector3.up * 0.4f, new Vector3(0.8f, 0.8f, 0.8f));
                Part(PrimitiveType.Cube, Ui.District(cols[i]) * 0.7f, p + Vector3.up * 0.95f, new Vector3(0.6f, 0.3f, 0.6f));
            }
            for (int j = 0; j < 6; j++) Part(PrimitiveType.Cylinder, j % 2 == 0 ? Ui.Gold : Ui.GoldHi, new Vector3(-1, 0.34f + j * 0.045f, 0.4f), new Vector3(0.22f, 0.02f, 0.22f));
            // Phía sau: nhà có cửa sổ sáng, đèn lồng có quả cầu sáng, cây, sạp chợ (mảnh Kenney)
            var house = Piece("wall-block", new Vector3(-5, 0, 9), 0, 3.2f, dim);
            house.localScale = new Vector3(4.4f, 6.4f, 3.2f);
            Piece("wall-window-shutters", new Vector3(-5, 3.2f, 8.94f), 270, 3.2f, dim);
            Part(PrimitiveType.Cube, Color.white, new Vector3(-5, 4.8f, 7.3f), new Vector3(0.83f, 0.9f, 0.06f)).GetComponent<Renderer>().sharedMaterial = glow;
            Piece("roof-point", new Vector3(-5, 6.4f, 9), 0, 3.2f, Mat(Ui.Hex("#5a3a32")));
            Piece("lantern", new Vector3(6.5f, 0, 2), 0, 2.5f, Mat(Ui.Hex("#2a2b33")));
            Part(PrimitiveType.Sphere, Color.white, new Vector3(6.5f, 3.65f, 2), Vector3.one * 0.9f).GetComponent<Renderer>().sharedMaterial = glow;
            Piece("tree", new Vector3(4, 0, 9), 30, 2.8f, dim);
            Piece("stall-red", new Vector3(-8, 0, 3), 120, 2.6f, null);
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.hideFlags = HideFlags.HideAndDontSave;

            var cam = new GameObject("cam") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            var sun = new GameObject("sun") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            var lamp = new GameObject("lamp") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            made.Add(cam.gameObject); made.Add(sun.gameObject); made.Add(lamp.gameObject);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 38;
            cam.transform.position = root.transform.position + Quaternion.Euler(30, 0, 0) * new Vector3(0, 0, -16);
            cam.transform.LookAt(root.transform.position + new Vector3(0, 1, 0));
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.75f;
            lamp.type = LightType.Point; lamp.color = Ui.Hex("#ffb35c"); lamp.range = 13;
            lamp.transform.position = root.transform.position + new Vector3(0, 5.8f, 0);
            DayNight.Attach(sun, lamp, cam);
            var dn = sun.GetComponent<DayNight>();
            var at = typeof(DayNight).GetMethod("At", bf);
            var apply = typeof(DayNight).GetMethod("Apply", bf);

            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            made.Add(rt); made.Add(tex);
            cam.targetTexture = rt;
            Directory.CreateDirectory(outDir);
            var log = new System.Text.StringBuilder();
            foreach (var (name, t) in new[] { ("1-morning", 0f), ("2-afternoon", 0.4f), ("3-dusk", DayNight.Dusk), ("4-night", 1f) })
            {
                apply.Invoke(dn, new[] { at.Invoke(null, new object[] { t }) });
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                RenderTexture.active = null;
                var path = Path.Combine(outDir, $"daynight-{name}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                log.AppendLine(path);
            }
            cam.targetTexture = null;
            return log.ToString();
        }
        finally
        {
            (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.skybox) = keep;
            foreach (var o in made) if (o) Object.DestroyImmediate(o);
        }
    }
}
