using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Chuyển động & hiệu ứng nhỏ, không cần thư viện: mọc lên có nảy, xu / lá bài bay vòng cung, hạt bụi / khói / lấp lánh
// (khối nhỏ bay ra rồi nhỏ dần), chữ thông báo lớn giữa màn (có huy hiệu nhân vật). Đang có chuyển động thì giữ đủ khung hình (BusyUntil).
public class Anim : MonoBehaviour
{
    public static float BusyUntil; // Table đọc để không vẽ thưa khi đang có chuyển động
    public static Camera Cam; // camera bàn (Table đặt) — chữ nổi bám theo điểm 3D
    public static Canvas Hud; // canvas giao diện (Client đặt)
    static Anim run;
    static Anim R => run ? run : run = new GameObject("Anim").AddComponent<Anim>();
    static RectTransform banner;

    public static void Keep(float sec) => BusyUntil = Mathf.Max(BusyUntil, Time.unscaledTime + sec);

    static float EaseOutBack(float x) => 1 + 2.70158f * Mathf.Pow(x - 1, 3) + 1.70158f * Mathf.Pow(x - 1, 2);

    // Chữ nổi (+2 vàng, −3, +5 điểm…) bật ra ở điểm 3D world rồi bay lên, mờ dần. Canvas lồng thứ tự cao → nằm trên giao diện
    public static void Float(Vector3 world, string text, Color col, float delay = 0)
    {
        if (!Cam || !Hud) return;
        var r = Ui.Rect(Hud.transform, "float").At(0, 0, 0, 0, 160, 44);
        r.pivot = new Vector2(0.5f, 0);
        var cv = r.gameObject.AddComponent<Canvas>();
        cv.overrideSorting = true;
        cv.sortingOrder = 15;
        var t = Ui.Label(r, text, 30, col, true);
        t.raycastTarget = false;
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
        r.gameObject.SetActive(false);
        Keep(delay + 1.6f);
        R.StartCoroutine(FloatCo(r, t, world, delay));
    }

    static IEnumerator FloatCo(RectTransform r, Text t, Vector3 world, float delay)
    {
        if (delay > 0) yield return new WaitForSeconds(delay);
        if (!r) yield break;
        r.gameObject.SetActive(true);
        var c = t.color;
        for (float k = 0; k < 1 && r && Cam; k += Time.unscaledDeltaTime / 1.4f)
        {
            var s = Cam.WorldToScreenPoint(world);
            r.position = new Vector3(s.x, s.y + 90 * k * Hud.scaleFactor, 0); // canvas Overlay: position = pixel trên màn
            r.localScale = Vector3.one * (k < 0.15f ? EaseOutBack(k / 0.15f) : 1);
            t.color = new Color(c.r, c.g, c.b, k < 0.6f ? 1 : (1 - k) / 0.4f);
            yield return null;
        }
        if (r) Destroy(r.gameObject);
    }

    // Hiện ra: bật từ nhỏ + mờ → rõ (cửa sổ chọn), off ≠ 0: trượt từ chỗ lệch off về (thanh nút lượt)
    public static void Pop(RectTransform r, Vector2 off = default)
    {
        var cg = r.GetComponent<CanvasGroup>();
        if (!cg) cg = r.gameObject.AddComponent<CanvasGroup>();
        Keep(0.4f);
        R.StartCoroutine(PopCo(r, cg, off));
    }

    static IEnumerator PopCo(RectTransform r, CanvasGroup cg, Vector2 off)
    {
        var end = r.anchoredPosition;
        var s = r.localScale;
        for (float k = 0; k < 1 && r; k += Time.unscaledDeltaTime / 0.22f)
        {
            float e = EaseOutBack(k);
            r.anchoredPosition = end + off * (1 - k) * (1 - k);
            if (off == Vector2.zero) r.localScale = s * Mathf.Lerp(0.85f, 1, e);
            cg.alpha = k;
            yield return null;
        }
        if (!r) yield break;
        r.anchoredPosition = end;
        r.localScale = s;
        cg.alpha = 1;
    }

    // Mọc lên từ 0, vượt quá một chút rồi về đúng cỡ
    public static void Rise(Transform t, float delay = 0, float dur = 0.55f)
    {
        Keep(delay + dur + 0.2f);
        R.StartCoroutine(RiseCo(t, delay, dur));
    }

    static IEnumerator RiseCo(Transform t, float delay, float dur)
    {
        var end = t.localScale;
        t.localScale = Vector3.zero;
        if (delay > 0) yield return new WaitForSeconds(delay);
        for (float k = 0; k < 1 && t; k += Time.deltaTime / dur)
        {
            t.localScale = end * EaseOutBack(k);
            yield return null;
        }
        if (t) t.localScale = end;
    }

    // Bay theo đường vòng cung từ fromWorld về đúng chỗ hiện tại của t (xu từ ngân khố về chồng xu…)
    public static void Arc(Transform t, Vector3 fromWorld, float delay = 0, float dur = 0.5f, float height = 1.2f)
    {
        Keep(delay + dur + 0.2f);
        R.StartCoroutine(ArcCo(t, fromWorld, delay, dur, height));
    }

    static IEnumerator ArcCo(Transform t, Vector3 from, float delay, float dur, float height)
    {
        var endLocal = t.localPosition;
        var rot = t.localRotation;
        t.position = from;
        t.gameObject.SetActive(delay <= 0);
        if (delay > 0) { yield return new WaitForSeconds(delay); if (!t) yield break; t.gameObject.SetActive(true); }
        for (float k = 0; k < 1 && t; k += Time.deltaTime / dur)
        {
            var to = t.parent ? t.parent.TransformPoint(endLocal) : endLocal;
            float e = k * k * (3 - 2 * k); // chậm – nhanh – chậm
            t.position = Vector3.Lerp(from, to, e) + Vector3.up * height * 4 * e * (1 - e);
            t.localRotation = rot * Quaternion.Euler(720 * e, 0, 0);
            yield return null;
        }
        if (!t) yield break;
        t.localPosition = endLocal;
        t.localRotation = rot;
    }

    // Vật tạm t bay vòng cung từ a tới b (toạ độ thế giới) rồi thu nhỏ, biến mất: lá bài rút từ chồng bài, xu trả ngân khố
    public static void Fly(Transform t, Vector3 a, Vector3 b, float delay = 0)
    {
        var holder = new GameObject("fly").transform;
        holder.position = b;
        t.SetParent(holder, false);
        t.localPosition = Vector3.zero;
        Keep(delay + 0.8f);
        R.StartCoroutine(FlyToCo(holder, t, a, delay));
    }

    static IEnumerator FlyToCo(Transform holder, Transform t, Vector3 a, float delay)
    {
        yield return ArcCo(t, a, delay, 0.5f, 1.4f);
        for (float k = 0; k < 1 && t; k += Time.deltaTime / 0.15f) { t.localScale *= 0.8f; yield return null; }
        if (holder) Destroy(holder.gameObject);
    }

    // Hạt: n khối nhỏ bay ra từ điểm at (toạ độ thế giới), quay, nhỏ dần rồi biến mất
    public static void Puff(Vector3 at, Color c, int n, float speed, float up, float size, float life)
    {
        Keep(life + 0.3f);
        for (int i = 0; i < n; i++)
        {
            var go = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = Table.Mat(c);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.2f);
            var v = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.right * Random.Range(0.3f, 1f) * speed + Vector3.up * up * Random.Range(0.6f, 1.2f);
            R.StartCoroutine(FlyCo(go.transform, v, life * Random.Range(0.7f, 1.2f)));
        }
    }

    static IEnumerator FlyCo(Transform t, Vector3 v, float life)
    {
        var s0 = t.localScale;
        for (float k = 0; k < 1; k += Time.deltaTime / life)
        {
            t.position += v * Time.deltaTime;
            v *= 1 - 2.5f * Time.deltaTime; // cản gió
            t.localScale = s0 * (1 - k);
            t.Rotate(200 * Time.deltaTime, 300 * Time.deltaTime, 0);
            yield return null;
        }
        Destroy(t.gameObject);
    }

    // Chữ thông báo lớn giữa màn (vòng mới, nhân vật được gọi, kết thúc ván): bật ra, đứng, mờ dần.
    // Canvas lồng có sortingOrder cao → luôn nằm trên giao diện dù giao diện vẽ lại.
    public static void Banner(Canvas canvas, string text, string sub, Color col, Texture icon = null, Color? badge = null)
    {
        if (banner) Destroy(banner.gameObject);
        banner = Ui.Rect(canvas.transform, "banner").At(0.5f, 0.5f, 0, 90, Mathf.Min(700, ((RectTransform)canvas.transform).rect.width - 16), 130);
        var cv = banner.gameObject.AddComponent<Canvas>();
        cv.overrideSorting = true;
        cv.sortingOrder = 20;
        var cg = banner.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        var bg = Ui.Box(banner, new Color(0.07f, 0.05f, 0.04f, 0.88f)).Fill();
        bg.gameObject.AddComponent<Outline>().effectColor = new Color(col.r, col.g, col.b, 0.6f);
        float left = 12;
        if (icon) { Ui.Badge(bg, 104, badge ?? Ui.Gold, icon).At(0, 0.5f, 14, 0, 104, 104); left = 130; } // huy hiệu nhân vật
        var title = Ui.Label(bg, text, 42, col, true);
        title.rectTransform.Fill(left, sub == null ? 8 : 44, 12, 8);
        title.resizeTextForBestFit = true; // màn dọc nhỏ: tên nhân vật dài tự thu chữ
        title.resizeTextMinSize = 20;
        title.resizeTextMaxSize = 42;
        if (sub != null) Ui.Label(bg, sub, 20, Ui.Cream).rectTransform.Fill(left, 10, 12, 82);
        Keep(2f);
        R.StartCoroutine(BannerCo(banner, cg));
    }

    static IEnumerator BannerCo(RectTransform r, CanvasGroup cg)
    {
        for (float k = 0; k < 1 && r; k += Time.unscaledDeltaTime / 1.9f)
        {
            cg.alpha = k < 0.1f ? k / 0.1f : k > 0.75f ? (1 - k) / 0.25f : 1;
            r.localScale = Vector3.one * (k < 0.1f ? Mathf.Lerp(0.6f, 1f, EaseOutBack(k / 0.1f)) : 1 + (k - 0.1f) * 0.05f);
            yield return null;
        }
        if (r) Destroy(r.gameObject);
    }
}

// Rê chuột / chạm vào lá bài trên tay: nhô lên và to ra cho dễ đọc. enter ≠ 0: lá mới — bắt đầu lệch enter, nhỏ, rồi bay về chỗ
public class Hover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // Đã từng chạm màn hình (Client đặt): tắt hiệu ứng rê. Không dùng Input.touchSupported — nhiều laptop / trình duyệt
    // máy tính cũng báo có cảm ứng → mất hiệu ứng lá nhô lên khi rê chuột
    public static bool Touched;
    public Vector2 enter;
    Vector2 home;
    bool on, started;

    void Start()
    {
        var r = (RectTransform)transform;
        home = r.anchoredPosition;
        started = true;
        if (enter == Vector2.zero) return;
        r.anchoredPosition = home + enter;
        r.localScale = Vector3.one * 0.6f;
    }
    public void OnPointerEnter(PointerEventData e)
    {
        if (Touched) return; // điện thoại: chạm xong "chuột" vẫn nằm đó → lá cứ nhô lên mãi
        on = true;
        transform.SetAsLastSibling();
    }
    public void OnPointerExit(PointerEventData e) => on = false;

    void Update()
    {
        if (!started) return;
        var r = (RectTransform)transform;
        var to = home + (on ? new Vector2(0, 28) : Vector2.zero);
        r.anchoredPosition = Vector2.Lerp(r.anchoredPosition, to, Time.unscaledDeltaTime * 14);
        r.localScale = Vector3.Lerp(r.localScale, Vector3.one * (on ? 1.1f : 1f), Time.unscaledDeltaTime * 14);
        if ((r.anchoredPosition - to).sqrMagnitude > 0.5f) Anim.Keep(0.1f);
    }
}
