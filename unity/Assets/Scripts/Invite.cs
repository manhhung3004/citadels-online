using System;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// Mời bạn vào phòng: link /?room=MÃ, chép / chia sẻ (bản WebGL qua Plugins/WebGL/CitadelsShare.jslib), mã QR.
// Editor / PC: Copy dùng clipboard của hệ thống, không có Share, không có ?room=.
public static class Invite
{
    static readonly Regex CODE = new Regex("^[A-HJ-NP-Z2-9]{4}$");

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int CitadelsCopy(string text);
    [DllImport("__Internal")] static extern int CitadelsShare(string title, string text, string url);
    [DllImport("__Internal")] static extern int CitadelsCanShare();
    [DllImport("__Internal")] static extern void CitadelsClearRoom();

    // false = trình duyệt chặn (Safari: cú bấm đã qua) → sẽ chép / mở ở lần chạm kế tiếp
    public static bool Copy(string text) => CitadelsCopy(text) == 1;
    public static bool Share(string title, string text, string url) => CitadelsShare(title, text, url) == 1;
    public static bool CanShare => CitadelsCanShare() == 1;
    public static void ClearUrl() => CitadelsClearRoom();
#else
    public static bool Copy(string text) { GUIUtility.systemCopyBuffer = text; return true; }
    public static bool Share(string title, string text, string url) => false;
    public static bool CanShare => false;
    public static void ClearUrl() { }
#endif

    // Mã phòng trong link mời (?room=MÃ); không có / sai dạng → null
    public static string RoomFromUrl()
    {
        var url = Application.absoluteURL ?? "";
        int q = url.IndexOf('?'), h = url.IndexOf('#');
        if (q < 0) return null;
        var query = h > q ? url.Substring(q + 1, h - q - 1) : url.Substring(q + 1);
        foreach (var kv in query.Split('&'))
            if (kv.StartsWith("room="))
            {
                var code = Uri.UnescapeDataString(kv.Substring(5)).Trim().ToUpperInvariant();
                return CODE.IsMatch(code) ? code : null;
            }
        return null;
    }

    // Link mời = gốc của trang + /?room=MÃ (Editor: server ở máy)
    public static string Link(string code)
    {
        bool web = Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var u) && u.Scheme.StartsWith("http");
        return (web ? u.GetLeftPart(UriPartial.Authority) : "http://localhost:3000") + "/?room=" + code;
    }

    // ---- Mã QR tối giản: chế độ byte, mức sửa lỗi M, phiên bản 1–6 (≤ 106 byte, đủ cho link mời) ----
    // Mức M bản 1–6: mã sửa lỗi mỗi khối, số khối, mã dữ liệu mỗi khối (các khối bằng nhau)
    static readonly int[] EC = { 10, 16, 26, 18, 24, 16 }, BLOCKS = { 1, 1, 1, 2, 2, 4 }, DATA = { 16, 28, 44, 32, 43, 27 };

    // Ảnh QR đen trên nền trắng, chừa lề 4 ô, mỗi ô = scale px; chữ dài quá → null
    public static Texture2D Qr(string text, int scale)
    {
        var m = Modules(Encoding.UTF8.GetBytes(text));
        if (m == null) return null;
        int n = m.GetLength(0), size = (n + 8) * scale;
        var px = new Color32[size * size];
        for (int py = 0; py < size; py++)
            for (int x = 0; x < size; x++)
            {
                int r = n + 3 - py / scale, c = x / scale - 4; // hàng 0 của texture nằm dưới đáy
                bool dark = r >= 0 && r < n && c >= 0 && c < n && m[r, c];
                px[py * size + x] = dark ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
            }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // Ma trận ô [hàng, cột], true = đen
    static bool[,] Modules(byte[] data)
    {
        int v = 0;
        while (v < 6 && data.Length + 2 > BLOCKS[v] * DATA[v]) v++; // +2 byte: 4 bit chế độ + 8 bit độ dài
        if (v == 6) return null;
        int n = 21 + 4 * v, nb = BLOCKS[v], nd = DATA[v], ne = EC[v];

        // Chuỗi bit: chế độ byte 0100, độ dài, dữ liệu, tối đa 4 bit 0 kết thúc, đệm 0xEC 0x11
        var cw = new byte[nb * nd];
        int bit = 0;
        void Put(int val, int len) { for (int i = len - 1; i >= 0; i--, bit++) if ((val >> i & 1) != 0) cw[bit >> 3] |= (byte)(0x80 >> (bit & 7)); }
        Put(4, 4);
        Put(data.Length, 8);
        foreach (var b in data) Put(b, 8);
        Put(0, Math.Min(4, cw.Length * 8 - bit));
        for (int i = (bit + 7) >> 3, p = 0; i < cw.Length; i++, p++) cw[i] = (byte)(p % 2 == 0 ? 0xEC : 0x11);

        // Reed–Solomon từng khối rồi xen kẽ: dữ liệu các khối trước, mã sửa lỗi sau
        var gen = RsGenerator(ne);
        var all = new byte[nb * (nd + ne)];
        for (int b = 0; b < nb; b++)
        {
            var ec = RsRemainder(cw, b * nd, nd, gen);
            for (int i = 0; i < nd; i++) all[i * nb + b] = cw[b * nd + i];
            for (int i = 0; i < ne; i++) all[nb * nd + i * nb + b] = (byte)ec[i];
        }

        var mod = new bool[n, n];
        var fn = new bool[n, n]; // ô chức năng: không chứa dữ liệu, không áp mặt nạ
        void Set(int r, int c, bool dark) { mod[r, c] = dark; fn[r, c] = true; }
        for (int i = 0; i < n; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); } // vạch định thời
        foreach (var (r0, c0) in new[] { (3, 3), (3, n - 4), (n - 4, 3) }) // 3 ô định vị kèm viền trắng
            for (int dr = -4; dr <= 4; dr++)
                for (int dc = -4; dc <= 4; dc++)
                {
                    int r = r0 + dr, c = c0 + dc, d = Math.Max(Math.Abs(dr), Math.Abs(dc));
                    if (r >= 0 && r < n && c >= 0 && c < n) Set(r, c, d != 2 && d != 4);
                }
        if (v > 0) // bản 2–6: 1 ô căn chỉnh ở (n−7, n−7)
            for (int dr = -2; dr <= 2; dr++)
                for (int dc = -2; dc <= 2; dc++)
                    Set(n - 7 + dr, n - 7 + dc, Math.Max(Math.Abs(dr), Math.Abs(dc)) != 1);

        // Thông tin định dạng (mức M = 00 + mặt nạ, BCH 15 bit), 2 bản sao + 1 ô đen cố định
        void Format(int mask)
        {
            int rem = mask;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = (mask << 10 | rem) ^ 0x5412;
            bool B(int i) => (bits >> i & 1) != 0;
            for (int i = 0; i <= 5; i++) Set(i, 8, B(i));
            Set(7, 8, B(6)); Set(8, 8, B(7)); Set(8, 7, B(8));
            for (int i = 9; i < 15; i++) Set(8, 14 - i, B(i));
            for (int i = 0; i < 8; i++) Set(8, n - 1 - i, B(i));
            for (int i = 8; i < 15; i++) Set(n - 15 + i, 8, B(i));
            Set(n - 8, 8, true);
        }
        Format(0); // đánh dấu chỗ trước khi đặt dữ liệu

        // Dữ liệu: zigzag từng cặp cột từ góc phải dưới, bỏ cột 6 (vạch định thời)
        int k = 0;
        for (int right = n - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < n; vert++)
                for (int j = 0; j < 2; j++)
                {
                    int c = right - j, r = ((right + 1) & 2) == 0 ? n - 1 - vert : vert;
                    if (!fn[r, c] && k < all.Length * 8) { mod[r, c] = (all[k >> 3] >> (7 - (k & 7)) & 1) != 0; k++; }
                }
        }

        // Thử đủ 8 mặt nạ, giữ cái có điểm phạt thấp nhất
        int best = 0, bestScore = int.MaxValue;
        for (int mask = 0; mask < 8; mask++)
        {
            Mask(mod, fn, mask);
            Format(mask);
            int s = Penalty(mod);
            if (s < bestScore) { best = mask; bestScore = s; }
            Mask(mod, fn, mask); // XOR lần nữa = gỡ mặt nạ
        }
        Mask(mod, fn, best);
        Format(best);
        return mod;
    }

    static void Mask(bool[,] m, bool[,] fn, int k)
    {
        int n = m.GetLength(0);
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                if (fn[r, c]) continue;
                bool flip = k switch
                {
                    0 => (r + c) % 2 == 0,
                    1 => r % 2 == 0,
                    2 => c % 3 == 0,
                    3 => (r + c) % 3 == 0,
                    4 => (r / 2 + c / 3) % 2 == 0,
                    5 => r * c % 2 + r * c % 3 == 0,
                    6 => (r * c % 2 + r * c % 3) % 2 == 0,
                    _ => ((r + c) % 2 + r * c % 3) % 2 == 0,
                };
                if (flip) m[r, c] = !m[r, c];
            }
    }

    // Điểm phạt theo chuẩn: dải ≥ 5 ô cùng màu, khối 2×2, mẫu giống ô định vị, lệch tỉ lệ đen / trắng
    static int Penalty(bool[,] m)
    {
        int n = m.GetLength(0), s = 0, dark = 0;
        bool At(bool rows, int a, int b) => rows ? m[a, b] : m[b, a];
        for (int pass = 0; pass < 2; pass++)
            for (int a = 0; a < n; a++)
            {
                int run = 0;
                for (int b = 0; b < n; b++)
                {
                    run = b > 0 && At(pass == 0, a, b) == At(pass == 0, a, b - 1) ? run + 1 : 1;
                    if (run == 5) s += 3; else if (run > 5) s++;
                    if (b + 11 > n) continue;
                    int bits = 0; // 1011101 kèm 4 ô trắng một bên
                    for (int t = 0; t < 11; t++) bits = bits << 1 | (At(pass == 0, a, b + t) ? 1 : 0);
                    if (bits == 0x5D0 || bits == 0x05D) s += 40;
                }
            }
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                if (m[r, c]) dark++;
                if (r + 1 < n && c + 1 < n && m[r, c] == m[r + 1, c] && m[r, c] == m[r, c + 1] && m[r, c] == m[r + 1, c + 1]) s += 3;
            }
        return s + Math.Abs(dark * 20 - n * n * 10) / (n * n) * 10;
    }

    // Nhân trong GF(256), đa thức 0x11D
    static int Mul(int x, int y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >> 7) * 0x11D); z ^= ((y >> i) & 1) * x; }
        return z;
    }

    // Đa thức sinh bậc deg (bỏ hệ số đầu = 1), hệ số từ bậc cao xuống
    static int[] RsGenerator(int deg)
    {
        var g = new int[deg];
        g[deg - 1] = 1;
        for (int i = 0, root = 1; i < deg; i++, root = Mul(root, 2))
            for (int j = 0; j < deg; j++) { g[j] = Mul(g[j], root); if (j + 1 < deg) g[j] ^= g[j + 1]; }
        return g;
    }

    static int[] RsRemainder(byte[] d, int off, int len, int[] g)
    {
        var r = new int[g.Length];
        for (int k = 0; k < len; k++)
        {
            int f = d[off + k] ^ r[0];
            Array.Copy(r, 1, r, 0, r.Length - 1);
            r[r.Length - 1] = 0;
            for (int i = 0; i < r.Length; i++) r[i] ^= Mul(g[i], f);
        }
        return r;
    }
}
