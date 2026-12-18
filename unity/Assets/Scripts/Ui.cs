using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Dựng giao diện uGUI bằng code (không prefab / scene): khung bo góc, chữ, nút, ô nhập, lá bài.
// Màu lấy theo token ở public/style.css để 2 bản cùng tông.
public static class Ui
{
    public static readonly Color Bg = Hex("#0b0f1a"), Cream = Hex("#f3e8d2"), Muted = Hex("#a89c86"),
        Gold = Hex("#e8b54f"), GoldHi = Hex("#ffd987"), Ink = Hex("#2b1f12"), Parch = Hex("#efe2c4"),
        Danger = Hex("#c4402f"), Wood = Hex("#6b4a2b"), Panel = new Color(0.09f, 0.07f, 0.06f, 0.92f), FieldBg = new Color(1, 1, 1, 0.1f);

    public static Font Font, Bold;
    static Sprite round, circle, panel, shadow3, shadow4;

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

    public static Color District(string color) => color switch
    {
        "yellow" => Hex("#d9a520"), "blue" => Hex("#3c78d0"), "green" => Hex("#36985a"),
        "red" => Hex("#c4402f"), "purple" => Hex("#8a52cf"), _ => Hex("#6b6258"),
    };

    public static void Init()
    {
        Font = Resources.Load<Font>("Fonts/BeVietnamPro-Medium");
        Bold = Resources.Load<Font>("Fonts/BeVietnamPro-Bold");
        if (!Font) Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!Bold) Bold = Font;
        var boxSprites = BoxSprites();
        round = boxSprites[0];
        panel = boxSprites[1];
        shadow3 = boxSprites[2];
        shadow4 = boxSprites[3];
        circle = RoundSprite(64, 32);
    }

    public static Canvas MakeCanvas()
    {
        var go = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1280, 720);
        s.matchWidthOrHeight = 0.5f;
        if (!UnityEngine.Object.FindAnyObjectByType<EventSystem>()) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        return c;
    }

    public static RectTransform Rect(Transform parent, string name = "node")
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static RectTransform Box(Transform parent, Color c)
    {
        var r = Rect(parent, "box");
        var img = r.gameObject.AddComponent<Image>();
        bool framed = c == Panel;
        img.sprite = framed ? panel : round;
        img.type = Image.Type.Sliced;
        img.color = framed ? Color.white : c;
        return r;
    }

    public static Image Surface(RectTransform box)
    {
        var surface = box.Find("surface");
        return surface ? surface.GetComponent<Image>() : box.GetComponent<Image>();
    }

    public static void DropShadow(RectTransform box, float distance)
    {
        var hitTarget = box.GetComponent<Image>();
        var surface = Rect(box, "surface").Fill();
        var image = surface.gameObject.AddComponent<Image>();
        image.sprite = distance <= -3.5f ? shadow4 : shadow3;
        image.type = Image.Type.Sliced;
        image.color = hitTarget.sprite == panel ? Panel : hitTarget.color;
        image.raycastTarget = false;
        surface.offsetMin = new Vector2(0, -4);
        surface.offsetMax = Vector2.zero;
        hitTarget.sprite = round;
        hitTarget.type = Image.Type.Simple;
        hitTarget.color = Color.clear;
    }

    // Lớp tối dần ra mép màn hình (vẽ dưới cùng) cho cảnh có chiều sâu
    static Texture2D vignette;
    public static RectTransform Vignette(Transform parent)
    {
        if (!vignette)
        {
            const int n = 128;
            vignette = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(200 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1.35f, d))));
                }
            vignette.SetPixels32(px);
            vignette.Apply();
        }
        var img = Rect(parent, "vignette").Fill().gameObject.AddComponent<RawImage>();
        img.texture = vignette;
        img.raycastTarget = false;
        return img.rectTransform;
    }

    // Neo + tâm xoay cùng 1 điểm (0..1), pos tính từ điểm neo
    public static RectTransform At(this RectTransform r, float ax, float ay, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    // Phủ kín cha, chừa lề trái / dưới / phải / trên
    public static RectTransform Fill(this RectTransform r, float l = 0, float b = 0, float rt = 0, float t = 0)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(l, b);
        r.offsetMax = new Vector2(-rt, -t);
        return r;
    }

    // Kích thước mong muốn khi nằm trong layout group (gọi 1 lần mỗi phần tử)
    public static T Size<T>(this T c, float w, float h) where T : Component
    {
        var le = c.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        return c;
    }

    public static Text Label(Transform parent, string s, int size, Color c, bool bold = false, TextAnchor a = TextAnchor.MiddleCenter)
    {
        var t = Rect(parent, "text").gameObject.AddComponent<Text>();
        t.font = bold ? Bold : Font;
        t.fontSize = size;
        t.color = c;
        t.alignment = a;
        t.text = s;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.rectTransform.Fill();
        return t;
    }

    public static Button Btn(Transform parent, string s, Action click, Color? bg = null, Color? fg = null, int size = 17)
    {
        var r = Box(parent, bg ?? Gold);
        DropShadow(r, -3);
        var b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = Surface(r);
        b.onClick.AddListener(() => { Sfx.Play("click"); Music.Play(); click(); }); // nhạc nền chỉ phát được sau cú bấm đầu tiên
        Label(r, s, size, fg ?? Ink, true).rectTransform.Fill(8, 2, 8, 2);
        return b;
    }

    public static InputField TextInput(Transform parent, string placeholder, string value)
    {
        var r = Box(parent, FieldBg);
        var t = Label(r, "", 18, Cream, false, TextAnchor.MiddleLeft);
        t.supportRichText = false;
        t.rectTransform.Fill(14, 2, 14, 2);
        var ph = Label(r, placeholder, 18, Muted, false, TextAnchor.MiddleLeft);
        ph.rectTransform.Fill(14, 2, 14, 2);
        var f = r.gameObject.AddComponent<InputField>();
        f.textComponent = t;
        f.placeholder = ph;
        f.text = value;
        return f;
    }

    public static RectTransform Column(Transform parent, float spacing, int pad)
    {
        var r = Rect(parent, "col").Fill();
        var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(pad, pad, pad, pad);
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = false;
        return r;
    }

    public static RectTransform Row(Transform parent, float spacing)
    {
        var r = Rect(parent, "row");
        var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        return r;
    }

    // Hàng có nền bo góc (ô ghế ngồi, nút gạt liền khối): con xếp ngang từ trái, lề ngang pad
    public static RectTransform Tile(Transform parent, Color c, float spacing, int pad)
    {
        var r = Box(parent, c);
        var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(pad, pad, 0, 0);
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        return r;
    }

    // Khung ngang tự co theo nội dung (thanh nút)
    public static RectTransform Bar(Transform parent)
    {
        var r = Box(parent, Panel);
        var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(10, 10, 6, 6);
        h.spacing = 8;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        r.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        return r;
    }

    public static RectTransform Grid(Transform parent, float w, float h, int cols)
    {
        var r = Rect(parent, "grid");
        var g = r.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(w, h);
        g.spacing = new Vector2(12, 12);
        g.childAlignment = TextAnchor.UpperCenter;
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = cols;
        return r;
    }

    // Lá bài: dải màu + tên, đồng vàng ở góc (giá công trình / số nhân vật), ảnh minh hoạ (nếu có), dòng mô tả.
    // badge: art là icon trắng → đặt trên huy hiệu tròn màu badge (viền vàng, điểm sáng); không có → ảnh chụp mẫu nhà 3D
    public static RectTransform Card(Transform parent, string name, int num, string color, string desc, Action click, Texture art = null, Color? badge = null)
    {
        var r = Box(parent, Parch);
        DropShadow(r, -4);
        if (click != null)
        {
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = Surface(r);
            b.onClick.AddListener(() => click());
        }
        var band = Box(r, District(color));
        band.anchorMin = new Vector2(0, 1);
        band.anchorMax = Vector2.one;
        band.pivot = new Vector2(0.5f, 1);
        band.sizeDelta = new Vector2(-10, 46);
        band.anchoredPosition = new Vector2(0, -5);
        var title = Label(band, name, 15, Color.white, true);
        title.rectTransform.Fill(24, 2, 6, 2);
        title.verticalOverflow = VerticalWrapMode.Truncate;
        title.resizeTextForBestFit = true; // tên dài (vd. "Trạm giao thương") tự thu chữ cho vừa dải màu
        title.resizeTextMinSize = 8;
        title.resizeTextMaxSize = 15;
        if (art)
        {
            var pic = Rect(r, "art");
            pic.anchorMin = new Vector2(0, 1);
            pic.anchorMax = Vector2.one;
            pic.pivot = new Vector2(0.5f, 1);
            pic.sizeDelta = new Vector2(0, 66);
            pic.anchoredPosition = new Vector2(0, -50);
            if (badge is Color bc) Badge(pic, 62, bc, art);
            else
            {
                var ri = pic.gameObject.AddComponent<RawImage>();
                ri.texture = art;
                ri.raycastTarget = false;
                ri.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            }
        }
        var d = Label(r, desc, 11, Ink, false, TextAnchor.UpperCenter);
        d.rectTransform.Fill(8, 6, 8, art ? 118 : 58);
        d.verticalOverflow = VerticalWrapMode.Truncate;
        d.resizeTextForBestFit = true; // mô tả dài (Nhà ngoại giao, Hoàng đế…) thu chữ cho đủ thay vì bị cắt
        d.resizeTextMinSize = 8;
        d.resizeTextMaxSize = 11;
        var coin = Rect(r, "coin").At(0, 1, -6, 6, 32, 32);
        var ci = coin.gameObject.AddComponent<Image>();
        ci.sprite = circle;
        ci.color = Gold;
        Label(coin, num.ToString(), 17, Ink, true);
        return r;
    }

    // Khung cuộn dọc phủ kín area: trả về content (xếp dọc, tự cao theo nội dung)
    public static RectTransform Scroll(RectTransform area, out ScrollRect sr)
    {
        sr = area.gameObject.AddComponent<ScrollRect>();
        var view = Rect(area, "viewport").Fill();
        view.gameObject.AddComponent<RectMask2D>();
        view.gameObject.AddComponent<Image>().color = Color.clear; // để kéo cuộn được ở chỗ trống
        var content = Rect(view, "content");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 6;
        v.padding = new RectOffset(4, 4, 4, 8);
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = view;
        sr.content = content;
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 30;
        return content;
    }

    // Huy hiệu tròn (giữa parent): viền vàng, nền màu c có bóng, icon trắng ở giữa
    static Image Disc(Transform p, float s, Color col)
    {
        var img = Rect(p, "disc").At(0.5f, 0.5f, 0, 0, s, s).gameObject.AddComponent<Image>();
        img.sprite = circle;
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    // Hình đại diện người chơi (giữa parent): đầu thú màu (Resources/Avatars) trên vòng vàng, tai / sừng nhô ra ngoài vòng
    public static RectTransform Avatar(Transform parent, float size, Texture art)
    {
        var ring = Disc(parent, size, Gold);
        ring.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -2);
        Disc(ring.transform, size * 0.9f, Ink);
        // ảnh 128px: mặt tròn ≈ 73% bề ngang, tâm mặt ở 43% từ đáy → đẩy ảnh lên 7% để mặt trùng tâm vòng
        var ri = Rect(ring.transform, "art").At(0.5f, 0.5f, 0, size * 0.083f, size * 1.18f, size * 1.18f).gameObject.AddComponent<RawImage>();
        ri.texture = art;
        ri.raycastTarget = false;
        return ring.rectTransform;
    }

    public static RectTransform Badge(Transform parent, float size, Color c, Texture icon)
    {
        var ring = Disc(parent, size, Gold);
        ring.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -2);
        Disc(ring.transform, size * 0.89f, Color.Lerp(c, Ink, 0.25f));
        Disc(ring.transform, size * 0.76f, c); // đúng tâm (điểm sáng lệch góc trước đây nhìn như vòng trắng bị lệch)
        if (icon)
        {
            var ri = Rect(ring.transform, "icon").At(0.5f, 0.5f, 0, 0, size * 0.58f, size * 0.58f).gameObject.AddComponent<RawImage>();
            ri.texture = icon;
            ri.raycastTarget = false;
            ri.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.45f);
        }
        return ring.rectTransform;
    }

    // Đánh dấu lá đang được chọn: viền vàng dày + nhô lên
    public static void Selected(RectTransform card)
    {
        var o = Surface(card).gameObject.AddComponent<Outline>();
        o.effectColor = GoldHi;
        o.effectDistance = new Vector2(4, -4);
        card.localScale = Vector3.one * 1.06f;
    }

    // Ảnh bo góc trắng (tô màu bằng Image.color), sinh lúc chạy — không cần file ảnh
    static Sprite RoundSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var c = new Vector2(Mathf.Clamp(p.x, radius, size - radius), Mathf.Clamp(p.y, radius, size - radius));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(radius - Vector2.Distance(p, c) + 0.5f)));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    static Sprite[] BoxSprites()
    {
        const int size = 32, radius = 12, extent = 4, gutter = 1;
        int tile = size + gutter * 2;
        var tex = new Texture2D(tile * 4, size + extent + gutter * 2, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        tex.SetPixels32(gutter, gutter + extent, size, size, RoundedPixels(size, radius, Color.white, Color.white));
        Color edge = Color.Lerp(Panel, new Color(Gold.r, Gold.g, Gold.b, Panel.a), 0.25f);
        tex.SetPixels32(tile + gutter, gutter + extent, size, size, RoundedPixels(size, radius, Panel, edge));
        tex.SetPixels32(tile * 2 + gutter, gutter, size, size + extent, ShadowedPixels(size, radius, extent, 3));
        tex.SetPixels32(tile * 3 + gutter, gutter, size, size + extent, ShadowedPixels(size, radius, extent, 4));
        tex.Apply();
        return new[]
        {
            Sprite.Create(tex, new UnityEngine.Rect(gutter, gutter + extent, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius)),
            Sprite.Create(tex, new UnityEngine.Rect(tile + gutter, gutter + extent, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius)),
            Sprite.Create(tex, new UnityEngine.Rect(tile * 2 + gutter, gutter, size, size + extent), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius + extent, radius, radius)),
            Sprite.Create(tex, new UnityEngine.Rect(tile * 3 + gutter, gutter, size, size + extent), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius + extent, radius, radius)),
        };
    }

    static Color32[] RoundedPixels(int size, int radius, Color fill, Color edge)
    {
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = RoundedDistance(x + 0.5f, y + 0.5f, size, size, radius);
                float coverage = Mathf.Clamp01(0.5f - d);
                Color c = d > -1.5f ? edge : fill;
                c.a *= coverage;
                pixels[y * size + x] = c;
            }
        return pixels;
    }

    static Color32[] ShadowedPixels(int size, int radius, int extent, int distance)
    {
        var pixels = new Color32[size * (size + extent)];
        for (int y = 0; y < size + extent; y++)
            for (int x = 0; x < size; x++)
            {
                float fill = Mathf.Clamp01(0.5f - RoundedDistance(x + 0.5f, y + 0.5f - extent, size, size, radius));
                float shadow = 0.5f * Mathf.Clamp01(0.5f - RoundedDistance(x + 0.5f, y + 0.5f - (extent - distance), size, size, radius));
                float alpha = fill + shadow * (1 - fill);
                byte channel = (byte)(alpha > 0 ? 255 * fill / alpha : 0);
                pixels[y * size + x] = new Color32(channel, channel, channel, (byte)(255 * alpha));
            }
        return pixels;
    }

    static float RoundedDistance(float x, float y, float width, float height, float radius)
    {
        float qx = Mathf.Abs(x - width / 2) - (width / 2 - radius);
        float qy = Mathf.Abs(y - height / 2) - (height / 2 - radius);
        float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
        return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
    }
}
