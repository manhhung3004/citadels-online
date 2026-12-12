using System;
using System.Collections.Generic;
using UnityEngine;

// Nhạc nền tổng hợp bằng code (không cần file): 1 đoạn 12 ô nhịp 6/8 (28,8 giây) lặp liền — đàn gảy rải hợp âm giọng Rê dorian
// trên nền ngân trầm Rê–La, giai điệu thưa ở trên, nhỏ hơn tiếng động (đỉnh 0,25). Sinh 1 lần khi Play lần đầu.
// Bản Web: trình duyệt chỉ cho phát tiếng sau cú chạm đầu tiên → gọi Play trong lúc xử lý nút bấm (gọi lại nhiều lần cũng được).
// Tắt nhạc lưu ở PlayerPrefs, riêng với Sfx.Muted.
public static class Music
{
    const int SR = 22050;
    const float Eighth = 0.4f, Peak = 0.25f;
    const string KEY = "citadels-music";
    static AudioSource src;
    static System.Random rng;

    // Mỗi ô nhịp 1 hợp âm (nốt gốc MIDI, thứ/trưởng): Rê thứ – Đô – Rê thứ – Sol (Si không giáng: màu dorian) | Fa – Đô – La thứ – Rê thứ | Fa – Sol – Đô – La thứ
    static readonly (int root, bool minor)[] Chords =
    {
        (50, true), (48, false), (50, true), (43, false), (41, false), (48, false), (45, true), (50, true), (41, false), (43, false), (48, false), (45, true),
    };
    // Giai điệu: 2 nốt mỗi ô nhịp (đầu nhịp 1 và 2 của 6/8), 0 = nghỉ
    static readonly int[] Tune = { 69, 0, 67, 64, 65, 62, 67, 71, 72, 69, 67, 0, 64, 72, 69, 0, 65, 69, 71, 74, 72, 67, 64, 0 };

    public static bool Muted
    {
        get => PlayerPrefs.GetInt(KEY, 0) == 1;
        set { PlayerPrefs.SetInt(KEY, value ? 1 : 0); PlayerPrefs.Save(); if (value) Stop(); else Play(); }
    }

    public static void Play()
    {
        if (Muted || src && src.isPlaying) return;
        if (!src)
        {
            var go = new GameObject("Music");
            if (!UnityEngine.Object.FindAnyObjectByType<AudioListener>()) go.AddComponent<AudioListener>(); // camera dựng bằng code, không có sẵn
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.clip = Make();
        }
        src.Play();
    }

    public static void Stop() { if (src) src.Stop(); }

    static AudioClip Make()
    {
        int L = (int)(Chords.Length * 6 * Eighth * SR);
        var b = new float[L];
        rng = new System.Random(3); // cố định: lần nào sinh cũng ra cùng 1 bản
        Drone(b, 146.83f, 0.12f, 3);
        Drone(b, 220f, 0.07f, 2);
        var notes = new Dictionary<(int, float), float[]>(); // mỗi cao độ chỉ gảy 1 lần rồi chép: sinh nhanh gấp mấy lần
        float[] Note(int midi, float ring) => notes.TryGetValue((midi, ring), out var w) ? w : notes[(midi, ring)] = Pluck(midi, ring);
        for (int bar = 0; bar < Chords.Length; bar++)
        {
            var (root, minor) = Chords[bar];
            int[] arp = { 0, 7, 12, minor ? 15 : 16, 12, 7 };
            for (int i = 0; i < 6; i++)
                Add(b, (bar * 6 + i) * Eighth + (R() - 0.5f) * 0.02f, Note(root + arp[i], 1.5f), (i == 0 ? 0.55f : 0.4f) * (0.85f + 0.3f * R()));
            for (int i = 0; i < 2; i++)
                if (Tune[bar * 2 + i] > 0) Add(b, (bar * 6 + i * 3) * Eighth + 0.01f, Note(Tune[bar * 2 + i], 2.5f), 0.9f);
        }
        float m = 1e-6f;
        foreach (var x in b) if (x > m || -x > m) m = x > 0 ? x : -x;
        m = Peak / m;
        for (int i = 0; i < L; i++) b[i] *= m;
        var c = AudioClip.Create("music", L, 1, SR, false);
        c.SetData(b, 0);
        return c;
    }

    static float R() => (float)rng.NextDouble();

    // Dây gảy (Karplus–Strong): 1 chu kỳ đầu là ồn đã làm mềm, mỗi mẫu sau = trung bình 2 mẫu kề của chu kỳ trước (tối dần như
    // dây thật) nhân g để còn −40 dB sau `ring` giây thì dừng
    static float[] Pluck(int midi, float ring)
    {
        float f = 440 * Mathf.Pow(2, (midi - 69) / 12f), h = 0.5f * Mathf.Pow(0.01f, 1 / (ring * f)), lp = 0, mean = 0;
        int n = Mathf.Max(2, Mathf.RoundToInt(SR / f - 0.5f)); // trung bình 2 mẫu trễ thêm nửa mẫu
        var y = new float[(int)(ring * SR)];
        for (int i = 0; i < n; i++) mean += y[i] = lp += (R() * 2 - 1 - lp) * 0.3f;
        mean /= n;
        for (int i = 0; i < n; i++) y[i] -= mean; // bỏ lệch DC (lọc trung bình không làm nó tắt)
        for (int i = n; i < y.Length; i++) y[i] = h * (y[i - n] + y[i - n + 1]);
        return y;
    }

    // Cộng tiếng w vào b từ giây t0, ghi vòng quanh b: tiếng ngân quá cuối đoạn nối sang đầu → lặp không tách
    static void Add(float[] b, float t0, float[] w, float amp)
    {
        int j = ((int)(t0 * SR) % b.Length + b.Length) % b.Length;
        for (int i = 0; i < w.Length; i++) { b[j] += amp * w[i]; if (++j == b.Length) j = 0; }
    }

    // Ngân trầm: sin + bội 2 nhỏ, phồng / lắng `swells` lần mỗi vòng. Tần số làm tròn cho đủ chu kỳ nguyên trong đoạn → nối liền.
    // Xoay số phức mỗi mẫu thay cho gọi Sin (rẻ hơn nhiều)
    static void Drone(float[] b, float f, float amp, int swells)
    {
        int L = b.Length;
        double w = 2 * Math.PI * Math.Round(f * L / SR) / L, cw = Math.Cos(w), sw = Math.Sin(w), re = 1, im = 0;
        float env = 0;
        for (int i = 0; i < L; i++)
        {
            if ((i & 63) == 0)
            {
                double r = Math.Sqrt(re * re + im * im); re /= r; im /= r; // giữ biên độ 1 trước sai số làm tròn
                env = amp * (0.6f - 0.4f * (float)Math.Cos(2 * Math.PI * swells * i / L));
            }
            b[i] += env * (float)(im + 0.25 * 2 * re * im); // sin(wi) + ¼·sin(2wi)
            double t = re * cw - im * sw; im = re * sw + im * cw; re = t;
        }
    }
}
