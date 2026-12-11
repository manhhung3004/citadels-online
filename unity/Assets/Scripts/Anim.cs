using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Chuyển động & hiệu ứng nhỏ, không cần thư viện: mọc lên có nảy, xu rơi, hạt bụi / khói / lấp lánh
// (khối nhỏ bay ra rồi nhỏ dần), chữ thông báo lớn giữa màn. Đang có chuyển động thì giữ đủ khung hình (BusyUntil).
public class Anim : MonoBehaviour
{
    public static float BusyUntil; // Table đọc để không vẽ thưa khi đang có chuyển động
    static Anim run;
    static Anim R => run ? run : run = new GameObject("Anim").AddComponent<Anim>();
    static RectTransform banner;

    public static void Keep(float sec) => BusyUntil = Mathf.Max(BusyUntil, Time.unscaledTime + sec);

    static float EaseOutBack(float x) => 1 + 2.70158f * Mathf.Pow(x - 1, 3) + 1.70158f * Mathf.Pow(x - 1, 2);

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

    // Rơi từ trên xuống, nảy nhẹ khi chạm (xu vàng)
    public static void Drop(Transform t, float delay = 0)
    {
        Keep(delay + 0.7f);
        R.StartCoroutine(DropCo(t, delay));
    }

    static IEnumerator DropCo(Transform t, float delay)
    {
        var end = t.localPosition;
        t.localPosition = end + Vector3.up * 0.9f;
        if (delay > 0) yield return new WaitForSeconds(delay);
        for (float k = 0; k < 1 && t; k += Time.deltaTime / 0.45f)
        {
            float b = k < 0.7f ? 1 - (k / 0.7f) * (k / 0.7f) : 0.12f * Mathf.Sin((k - 0.7f) / 0.3f * Mathf.PI); // rơi nhanh dần rồi nảy
            t.localPosition = end + Vector3.up * 0.9f * Mathf.Max(0, b);
            yield return null;
        }
        if (t) t.localPosition = end;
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
    public static void Banner(Canvas canvas, string text, string sub, Color col)
    {
        if (banner) Destroy(banner.gameObject);
        banner = Ui.Rect(canvas.transform, "banner").At(0.5f, 0.5f, 0, 90, 700, 130);
        var cv = banner.gameObject.AddComponent<Canvas>();
        cv.overrideSorting = true;
        cv.sortingOrder = 20;
        var cg = banner.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        var bg = Ui.Box(banner, new Color(0.07f, 0.05f, 0.04f, 0.88f)).Fill();
        bg.gameObject.AddComponent<Outline>().effectColor = new Color(col.r, col.g, col.b, 0.6f);
        Ui.Label(bg, text, 42, col, true).rectTransform.Fill(12, sub == null ? 8 : 44, 12, 8);
        if (sub != null) Ui.Label(bg, sub, 20, Ui.Cream).rectTransform.Fill(12, 10, 12, 82);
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

// Rê chuột / chạm vào lá bài trên tay: nhô lên và to ra cho dễ đọc
public class Hover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    Vector2 home;
    bool on, started;

    void Start() { home = ((RectTransform)transform).anchoredPosition; started = true; }
    public void OnPointerEnter(PointerEventData e) { on = true; transform.SetAsLastSibling(); }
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
