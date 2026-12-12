// Đo nhạc nền (không thuộc bản build, không phát tiếng): thời gian sinh, độ dài, đỉnh; ghi WAV ra wavPath để nghe thử.
// Khi Music.cs chưa vào Assets: ghép file này với Music.cs rồi `script run --file <ghép> --entry MusicCheck.Run --args '["<wav>"]'`
using System.IO;
using System.Reflection;
using UnityEngine;

public static class MusicCheck
{
    public static string Run(string wavPath)
    {
        var make = typeof(Music).GetMethod("Make", BindingFlags.NonPublic | BindingFlags.Static);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var c = (AudioClip)make.Invoke(null, null);
        long cold = sw.ElapsedMilliseconds;
        UnityEngine.Object.DestroyImmediate(c);
        sw.Restart();
        c = (AudioClip)make.Invoke(null, null);
        long warm = sw.ElapsedMilliseconds;
        var b = new float[c.samples];
        c.GetData(b, 0);
        float peak = 0, rms = 0;
        foreach (var x in b) { peak = Mathf.Max(peak, Mathf.Abs(x)); rms += x * x; }
        rms = Mathf.Sqrt(rms / b.Length);
        float len = c.length, seam = Mathf.Abs(b[0] - b[b.Length - 1]); // bước nhảy chỗ nối vòng lặp
        using (var w = new BinaryWriter(File.Create(wavPath)))
        {
            int n = b.Length, sr = c.frequency;
            w.Write("RIFF".ToCharArray()); w.Write(36 + n * 4); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(sr); w.Write(sr * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(n * 4);
            for (int i = 0; i < 2 * n; i++) w.Write((short)(Mathf.Clamp(b[i % n], -1, 1) * 32767)); // 2 vòng liền để nghe chỗ nối
        }
        UnityEngine.Object.DestroyImmediate(c);
        return $"len={len:F1}s cold={cold}ms warm={warm}ms peak={peak:F3} rms={rms:F3} seam={seam:F4} wav={wavPath}";
    }
}
