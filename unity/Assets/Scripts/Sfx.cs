using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Tiếng động tổng hợp bằng code, không cần file âm thanh: mỗi tiếng sinh mẫu PCM 1 lần khi dùng lần đầu rồi giữ lại.
// Bản Web không có OnAudioFilterRead / hiệu ứng AudioMixer nên trộn sẵn vào AudioClip.Create (không stream) + PlayOneShot.
// Gọi Sfx.Play("coin"); tên lạ thì bỏ qua. Tắt tiếng lưu ở PlayerPrefs.
public static class Sfx
{
    const int SR = 22050;
    const string KEY = "citadels-mute";
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly Dictionary<string, float> last = new Dictionary<string, float>();
    static AudioSource[] pool;
    static int next;
    static System.Random rng;

    public static bool Muted
    {
        get => PlayerPrefs.GetInt(KEY, 0) == 1;
        set { PlayerPrefs.SetInt(KEY, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // Mỗi tiếng: độ dài (giây), đỉnh sau chuẩn hoá (nhỏ cho điện thoại), cách trộn
    static readonly Dictionary<string, (float len, float peak, Action<float[]> make)> Defs = new Dictionary<string, (float, float, Action<float[]>)>
    {
        // ting kim loại: 2 đồng xu chạm nhau, bội không nguyên (×2.76) cho chất kim loại
        ["coin"] = (0.4f, 0.4f, b =>
        {
            Noise(b, 0, 0.01f, 0.3f, 3000, 9000);
            Tone(b, 0, 2637, 1, 0.12f); Tone(b, 0, 2637 * 2.76f, 0.4f, 0.04f);
            Tone(b, 0.05f, 3520, 0.55f, 0.1f); Tone(b, 0.05f, 3520 * 2.76f, 0.2f, 0.03f);
        }),
        // giấy lướt: ồn lọc dải, dải trượt lên cao
        ["card"] = (0.22f, 0.35f, b => Noise(b, 0, 0.22f, 1, 800, 3000, 0.35f, 2.2f)),
        // gỗ đặt xuống (trầm, tụt cao độ) + chuông nhỏ 2 tiếng
        ["build"] = (0.8f, 0.5f, b =>
        {
            Tone(b, 0, 120, 1, 0.09f, 60);
            Tone(b, 0, 380, 0.35f, 0.03f);
            Noise(b, 0, 0.06f, 0.6f, 100, 1200, 0.05f);
            Chime(b, 0.14f, 1568, 0.3f, 0.25f);
            Chime(b, 0.21f, 2093, 0.22f, 0.3f);
        }),
        // đổ sập: ầm trầm + đá rơi lách cách thưa dần
        ["destroy"] = (0.9f, 0.55f, b =>
        {
            Tone(b, 0, 70, 1, 0.25f, 40);
            Noise(b, 0, 0.8f, 0.7f, 40, 400, 0.05f);
            for (int i = 0; i < 16; i++)
            {
                float t = R() * 0.55f;
                Noise(b, t, 0.04f + R() * 0.08f, (0.3f + R() * 0.5f) * (1 - t), 150, 900 + R() * 800);
            }
        }),
        // tới lượt mình: 3 nốt đi lên G5 C6 E6
        ["turn"] = (1f, 0.45f, b => { Chime(b, 0, 784, 1, 0.3f); Chime(b, 0.12f, 1047, 1, 0.3f); Chime(b, 0.24f, 1319, 1, 0.5f); }),
        // chuông nhà thờ nhỏ: các bội của chuông thật (0.5 · 1 · 1.2 · 1.5 · 2)
        ["round"] = (1.6f, 0.4f, b =>
        {
            const float f = 660;
            Tone(b, 0, f * 0.5f, 0.35f, 0.5f); Tone(b, 0, f, 1, 0.35f); Tone(b, 0, f * 1.2f, 0.35f, 0.25f);
            Tone(b, 0, f * 1.5f, 0.2f, 0.2f); Tone(b, 0, f * 2, 0.25f, 0.15f);
        }),
        // tích tắc đồng hồ
        ["tick"] = (0.06f, 0.3f, b => { Noise(b, 0, 0.012f, 1, 2000, 6000); Tone(b, 0, 1900, 0.5f, 0.008f); Tone(b, 0, 900, 0.4f, 0.01f); }),
        // bấm nút
        ["click"] = (0.06f, 0.25f, b => { Tone(b, 0, 1400, 1, 0.012f, 900); Noise(b, 0, 0.006f, 0.4f, 2000, 7000); }),
        // kèn chiến thắng: rải C5 E5 G5 rồi hợp âm có C6
        ["win"] = (1.4f, 0.5f, b =>
        {
            Brass(b, 0, 523, 1, 0.25f); Brass(b, 0.11f, 659, 1, 0.25f); Brass(b, 0.22f, 784, 1, 0.25f);
            foreach (var f in new[] { 523f, 659, 784, 1047 }) Brass(b, 0.36f, f, 0.6f, 0.45f);
            Chime(b, 0.36f, 2093, 0.3f, 0.4f);
        }),
        // sai: 2 tiếng ù trầm ngắn, đi xuống
        ["error"] = (0.35f, 0.3f, b => { Buzz(b, 0, 165); Buzz(b, 0.13f, 147); }),
        // vương miện: lấp lánh — nhiều tiếng ting cao (ngũ cung) đi lên + hơi gió
        ["crown"] = (1.1f, 0.4f, b =>
        {
            float[] notes = { 1568, 1760, 2093, 2349, 2637, 3136, 3520 };
            Noise(b, 0, 0.8f, 0.15f, 5000, 9500, 0.3f);
            for (int i = 0; i < 14; i++)
            {
                float f = notes[Math.Min(6, i / 2 + rng.Next(2))], a = (0.4f + 0.6f * R()) * (1 - i / 20f), t = i * 0.045f + R() * 0.02f;
                Tone(b, t, f, a, 0.2f); Tone(b, t, f * 2, a * 0.2f, 0.08f);
            }
        }),
    };

    public static void Play(string name, float volume = 1f)
    {
        if (name == null || Muted || !Defs.ContainsKey(name)) return;
        float now = Time.unscaledTime;
        if (last.TryGetValue(name, out var t) && now - t < 0.045f) return; // nhiều xu cùng lúc: không chồng thành 1 tiếng to
        last[name] = now;
        var s = Src();
        s.pitch = Random.Range(0.95f, 1.05f); // lệch cao độ chút ít cho đỡ máy móc
        s.PlayOneShot(Clip(name), volume);
    }

    // Vài AudioSource xoay vòng: đổi pitch không làm méo tiếng đang vang của nguồn khác
    static AudioSource Src()
    {
        if (pool == null || !pool[0])
        {
            var go = new GameObject("Sfx");
            if (!UnityEngine.Object.FindAnyObjectByType<AudioListener>()) go.AddComponent<AudioListener>(); // camera dựng bằng code, không có sẵn
            pool = new AudioSource[6];
            for (int i = 0; i < pool.Length; i++) { pool[i] = go.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
        }
        return pool[next++ % pool.Length];
    }

    static AudioClip Clip(string name)
    {
        if (clips.TryGetValue(name, out var c) && c) return c;
        var b = Make(name);
        c = AudioClip.Create(name, b.Length, 1, SR, false);
        c.SetData(b, 0);
        return clips[name] = c;
    }

    static float[] Make(string name)
    {
        var (len, peak, make) = Defs[name];
        var b = new float[(int)(len * SR)];
        rng = new System.Random(7); // cố định: lần nào sinh cũng ra cùng 1 tiếng
        make(b);
        // chuẩn hoá đỉnh, vào 3 ms / ra 20 ms cho khỏi tiếng "tách" ở 2 đầu
        float m = 1e-6f;
        foreach (var x in b) m = Mathf.Max(m, Mathf.Abs(x));
        int fi = SR * 3 / 1000, fo = SR / 50;
        for (int i = 0; i < b.Length; i++) b[i] *= peak / m * Mathf.Min(1, Mathf.Min((float)i / fi, (float)(b.Length - 1 - i) / fo));
        return b;
    }

    static float R() => (float)rng.NextDouble();

    // Cộng 1 âm sin vào b từ giây t0: vào nhanh (attack), tắt dần theo hàm mũ (decay giây); glide > 0: tần số trượt từ f về glide
    static void Tone(float[] b, float t0, float f, float amp, float decay, float glide = 0, float attack = 0.004f)
    {
        if (Math.Max(f, glide) > SR * 0.45f) return; // quá gần Nyquist thì bỏ (méo răng cưa)
        int s0 = (int)(t0 * SR), n = Math.Min((int)(decay * 5 * SR), b.Length - s0);
        float k = Mathf.Exp(-1f / (decay * SR)), e = 1, ia = 1 / (attack * SR);
        double ph = 0, w = 2 * Math.PI * f / SR, c2 = 2 * Math.Cos(w), y1 = 0, y2 = -Math.Sin(w);
        for (int i = 0; i < n; i++, e *= k)
        {
            double y;
            if (glide > 0) y = Math.Sin(ph += 2 * Math.PI * (glide + (f - glide) * e) / SR);
            else { y = c2 * y1 - y2; y2 = y1; y1 = y; } // sin(i·w) theo công thức truy hồi, rẻ hơn gọi Sin mỗi mẫu
            b[s0 + i] += amp * Math.Min(1, i * ia) * e * (float)y;
        }
    }

    // Cộng tiếng ồn lọc dải [lo, hi] Hz (hiệu 2 bộ lọc 1 cực) dài dur giây: to dần trong phần đầu rise rồi nhỏ dần; dải trượt tới ×bend
    static void Noise(float[] b, float t0, float dur, float amp, float lo, float hi, float rise = 0.1f, float bend = 1)
    {
        int s0 = (int)(t0 * SR), n = Math.Min((int)(dur * SR), b.Length - s0);
        float a = 0, c = 0, ka = 0, kc = 0;
        for (int i = 0; i < n; i++)
        {
            float p = (float)i / n, x = R() * 2 - 1;
            if (i % 32 == 0) { float m = Mathf.Lerp(1, bend, p); ka = Coef(hi * m); kc = Coef(lo * m); } // dải trượt chậm: tính lại hệ số thưa thôi
            a += (x - a) * ka;
            c += (x - c) * kc;
            float q = (1 - p) / (1 - rise), env = p < rise ? p / rise : q * q;
            b[s0 + i] += amp * env * (a - c);
        }
    }

    static float Coef(float f) => 1 - Mathf.Exp(-2 * Mathf.PI * Mathf.Min(f, SR * 0.45f) / SR);

    // Chuông nhỏ: âm gốc + bội 2, 3 tắt nhanh hơn
    static void Chime(float[] b, float t0, float f, float amp, float decay)
    {
        Tone(b, t0, f, amp, decay);
        Tone(b, t0, f * 2, amp * 0.3f, decay * 0.5f);
        Tone(b, t0, f * 3, amp * 0.12f, decay * 0.3f);
    }

    // Kèn: 3 bội (biên độ 1/h), vào chậm hơn chuông
    static void Brass(float[] b, float t0, float f, float amp, float decay)
    {
        for (int h = 1; h <= 3; h++) Tone(b, t0, f * h, amp / h, decay, 0, 0.015f);
    }

    // Ù trầm ngắn: bội 1–3 giảm dần (đủ nghe trên loa điện thoại mà không gắt)
    static void Buzz(float[] b, float t0, float f)
    {
        Tone(b, t0, f, 1, 0.07f, 0, 0.01f); Tone(b, t0, f * 2, 0.45f, 0.07f, 0, 0.01f); Tone(b, t0, f * 3, 0.25f, 0.06f, 0, 0.01f);
    }
}
