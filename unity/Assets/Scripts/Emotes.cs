using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Biểu cảm nhanh: bảng chọn câu ngắn + bong bóng lời nói bám theo nhãn người gửi.
// Server chỉ chuyển tiếp key (sự kiện "emote" trong server/room.js, cùng danh sách EMOTES), không lưu vào phòng.
public class Emotes : MonoBehaviour
{
    // Chỉ chữ: font Be Vietnam Pro không có emoji / ký hiệu
    public static readonly (string key, string vi, string en)[] List =
    {
        ("nice", "Hay quá!", "Nice!"), ("gg", "GG", "GG"), ("oops", "Ối!", "Oops!"), ("hurry", "Nhanh lên…", "Hurry up…"),
        ("thanks", "Cảm ơn!", "Thanks!"), ("haha", "Haha", "Haha"), ("hmm", "Hừm…", "Hmm…"), ("wow", "Ồ!", "Wow!"),
    };
    public const float PickerW = 4 * 86 + 3 * 6 + 16, PickerH = 2 * 40 + 6 + 16; // cỡ bảng chọn (truyền vào .At); vừa màn dọc nhỏ (W ≈ 408)

    static Emotes run;
    static Emotes R => run ? run : run = new GameObject("Emotes") { hideFlags = HideFlags.HideInHierarchy }.AddComponent<Emotes>();
    static readonly Dictionary<string, RectTransform> shown = new Dictionary<string, RectTransform>(); // bong bóng đang hiện theo owner

    // Chữ của 1 key (key lạ → null)
    public static string Text(string key, bool en)
    {
        foreach (var e in List) if (e.key == key) return en ? e.en : e.vi;
        return null;
    }

    // Bảng 4×2 nút nhỏ; người gọi đặt chỗ: Picker(...).At(ax, ay, x, y, PickerW, PickerH), tự đóng bảng trong pick
    public static RectTransform Picker(Transform parent, bool en, Action<string> pick)
    {
        var p = Ui.Box(parent, Ui.Panel);
        var g = Ui.Grid(p, 86, 40, 4).Fill(8, 8, 8, 8);
        g.GetComponent<GridLayoutGroup>().spacing = new Vector2(6, 6);
        foreach (var (key, vi, enText) in List)
        {
            var t = Ui.Btn(g, en ? enText : vi, () => pick(key), Ui.FieldBg, Ui.Cream, 15).GetComponentInChildren<Text>();
            t.resizeTextForBestFit = true; // "Nhanh lên…" dài hơn ô
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = 15;
        }
        return p;
    }

    static float EaseOutBack(float x) => 1 + 2.70158f * Mathf.Pow(x - 1, 3) + 1.70158f * Mathf.Pow(x - 1, 2);

    // Bong bóng lời nói ~2,5 giây, mũi chỉ xuống điểm pos() (pixel trên màn, gọi mỗi khung; null = ẩn khung đó):
    // bật ra, đứng, mờ dần. Canvas lồng thứ tự cao → nằm trên giao diện dù giao diện vẽ lại; cùng owner thì thay bong bóng cũ
    public static void Show(Canvas canvas, string owner, Func<Vector2?> pos, string text, Color color)
    {
        if (!canvas || string.IsNullOrEmpty(text)) return;
        if (shown.TryGetValue(owner, out var old) && old) Destroy(old.gameObject);
        var r = Ui.Rect(canvas.transform, "emote").At(0, 0, 0, 0, 100, 40);
        r.pivot = new Vector2(0.5f, 0);
        var cv = r.gameObject.AddComponent<Canvas>();
        cv.overrideSorting = true;
        cv.sortingOrder = 18; // trên chữ nổi (15), dưới chữ thông báo lớn (20)
        var cg = r.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false; // không chặn bấm nhãn / lá bài bên dưới
        // mũi: ô vuông xoay 45° quanh tâm, nửa dưới lấp ló dưới đáy bong bóng
        var tail = Ui.Rect(r, "tail").At(0.5f, 0, 0, -3, 14, 14);
        tail.pivot = new Vector2(0.5f, 0.5f);
        tail.localRotation = Quaternion.Euler(0, 0, 45);
        tail.gameObject.AddComponent<Image>().color = color;
        var box = Ui.Box(r, Ui.Parch).Fill();
        var o = box.gameObject.AddComponent<Outline>();
        o.effectColor = color;
        o.effectDistance = new Vector2(2, -2);
        box.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -3);
        var t = Ui.Label(box, text, 18, Ui.Ink, true);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        r.sizeDelta = new Vector2(Mathf.Max(56, t.preferredWidth + 28), 40);
        shown[owner] = r;
        Sfx.Play("click");
        Anim.Keep(2.6f);
        R.StartCoroutine(ShowCo(canvas, owner, r, cg, pos));
    }

    static IEnumerator ShowCo(Canvas canvas, string owner, RectTransform r, CanvasGroup cg, Func<Vector2?> pos)
    {
        for (float k = 0; k < 1 && r && canvas; k += Time.unscaledDeltaTime / 2.5f)
        {
            var p = pos();
            r.gameObject.SetActive(p.HasValue);
            if (p is Vector2 s)
            {
                float sf = canvas.scaleFactor, hw = (r.sizeDelta.x / 2 + 6) * sf; // không tràn mép màn
                r.position = new Vector3(Mathf.Clamp(s.x, hw, Screen.width - hw), Mathf.Min(s.y + 14 * sf, Screen.height - 46 * sf), 0);
                r.localScale = Vector3.one * (k < 0.1f ? Mathf.LerpUnclamped(0.3f, 1, EaseOutBack(k / 0.1f)) : 1);
                cg.alpha = k > 0.84f ? (1 - k) / 0.16f : 1;
            }
            yield return null;
        }
        if (shown.TryGetValue(owner, out var cur) && cur == r) shown.Remove(owner);
        if (r) Destroy(r.gameObject);
    }
}
