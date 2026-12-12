using System.Collections.Generic;
using UnityEngine;

// Trời theo vòng chơi: sáng sớm (vòng 1) → chiều vàng → chạng vạng → đêm. Tới vòng `rounds` là đêm rồi giữ nguyên:
// ván càng về cuối càng tối, không quay lại sáng giữa ván. Trang đầu / phòng chờ = chạng vạng (đúng nhìn cũ của Table).
// Đổi mốc thì chuyển dần 2 giây rồi tắt Update (cảnh đứng yên vẫn vẽ thưa được); trong lúc chuyển Anim.Keep giữ đủ khung hình.
public class DayNight : MonoBehaviour
{
    // 1 cảnh trời: mặt trời (màu, độ sáng, góc cao, hướng), môi trường 3 tầng (trời / ngang / đất), nền camera, đèn bàn, đèn lồng (0 tắt → 1 sáng)
    struct Look
    {
        public Color sun, sky, eq, ground, bg;
        public float sunI, pitch, yaw, lamp, glow;
        public Look(string sun, float sunI, float pitch, float yaw, string sky, string eq, string ground, string bg, float lamp, float glow)
        {
            this.sun = Ui.Hex(sun); this.sky = Ui.Hex(sky); this.eq = Ui.Hex(eq); this.ground = Ui.Hex(ground); this.bg = Ui.Hex(bg);
            this.sunI = sunI; this.pitch = pitch; this.yaw = yaw; this.lamp = lamp; this.glow = glow;
        }
    }

    public const float Dusk = 0.7f;
    // Mốc theo thời điểm t (0 sáng sớm → 1 đêm). Hướng nắng chỉ xoay trong khoảng sau lưng người xem: mặt tiền nhà luôn sáng
    static readonly float[] T = { 0, 0.4f, Dusk, 1 };
    static readonly Look[] Keys =
    {
        new Look("#fff4e0", 1.3f, 46, -70, "#9fb6d8", "#8c8676", "#3c3a3a", "#7d9cc4", 0.35f, 0),   // sáng sớm: nắng trắng, trời lam nhạt
        new Look("#ffb866", 1.35f, 42, -52, "#9a8fa8", "#8a6040", "#2a201a", "#b98a6e", 0.7f, 0.15f), // chiều vàng: nắng cam, trời hoe đào
        new Look("#ffe2b0", 1.15f, 52, -35, "#56607a", "#3a3028", "#0b0f1a", "#0b0f1a", 1.4f, 1),    // chạng vạng: y như Table.Awake
        new Look("#a8bcf0", 0.8f, 50, -25, "#3a4566", "#302e3e", "#05070d", "#04060c", 2.6f, 1),    // đêm: trăng lam đủ sáng mặt tiền, đèn bàn sáng hơn
    };
    static readonly Color Off = new Color(0.75f, 0.68f, 0.5f); // kính đèn lúc tắt (ban ngày)
    static readonly List<(Material m, Color on)> glows = new List<(Material, Color)>();
    static DayNight inst;

    Light sun, lamp;
    Camera cam;
    Look from, cur, to;
    float k = 1, target = Dusk;

    // Gọi 1 lần sau khi tạo đèn + camera; áp ngay cảnh chạng vạng
    public static void Attach(Light sun, Light lamp, Camera cam)
    {
        inst = sun.gameObject.AddComponent<DayNight>();
        inst.sun = sun; inst.lamp = lamp; inst.cam = cam;
        inst.Apply(inst.cur = inst.to = At(Dusk));
        inst.enabled = false;
    }

    // Vật liệu "đèn" (màu > 1, sáng rực không cần nguồn sáng): ban ngày tắt về màu kính, tối dần sáng lên
    public static void AddGlow(Material m) => glows.Add((m, m.color));

    // round ≤ 0: chưa vào ván (chạng vạng); vòng 1 = sáng sớm, vòng `rounds` trở đi = đêm
    public static void SetRound(int round, int rounds = 8)
    {
        float t = round <= 0 ? Dusk : Mathf.Clamp01((round - 1f) / Mathf.Max(1, rounds - 1));
        if (!inst || t == inst.target) return;
        inst.target = t;
        inst.from = inst.cur; inst.to = At(t); inst.k = 0; // trộn thẳng từ cảnh đang thấy (phòng chờ → vòng 1 không tua qua chiều)
        inst.enabled = true;
    }

    void Update()
    {
        k = Mathf.Min(1, k + Time.unscaledDeltaTime / 2);
        Apply(cur = Mix(from, to, Mathf.SmoothStep(0, 1, k)));
        Anim.Keep(0.2f);
        if (k >= 1) enabled = false;
    }

    static Look At(float t)
    {
        int i = 1;
        while (i < T.Length - 1 && t > T[i]) i++;
        return Mix(Keys[i - 1], Keys[i], Mathf.InverseLerp(T[i - 1], T[i], t));
    }

    static Look Mix(Look a, Look b, float x) => new Look
    {
        sun = Color.Lerp(a.sun, b.sun, x), sky = Color.Lerp(a.sky, b.sky, x), eq = Color.Lerp(a.eq, b.eq, x),
        ground = Color.Lerp(a.ground, b.ground, x), bg = Color.Lerp(a.bg, b.bg, x),
        sunI = Mathf.Lerp(a.sunI, b.sunI, x), pitch = Mathf.Lerp(a.pitch, b.pitch, x), yaw = Mathf.Lerp(a.yaw, b.yaw, x),
        lamp = Mathf.Lerp(a.lamp, b.lamp, x), glow = Mathf.Lerp(a.glow, b.glow, x),
    };

    void Apply(Look l)
    {
        sun.color = l.sun;
        sun.intensity = l.sunI;
        sun.transform.rotation = Quaternion.Euler(l.pitch, l.yaw, 0);
        RenderSettings.ambientSkyColor = l.sky;
        RenderSettings.ambientEquatorColor = l.eq;
        RenderSettings.ambientGroundColor = l.ground;
        cam.backgroundColor = l.bg;
        lamp.intensity = l.lamp;
        foreach (var (m, on) in glows) if (m) m.color = Color.Lerp(Off, on, l.glow);
    }
}
