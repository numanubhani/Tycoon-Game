using BusinessEmpire.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// The till's computer screen at the checkout (a small world-space display on the monitor):
    /// shows the bill live - every scanned item with quantity and price, the total,
    /// and how the customer pays (change due for cash). Built in code, updates 5 times a second.
    /// </summary>
    [RequireComponent(typeof(CheckoutCounter))]
    public class TillScreen : MonoBehaviour
    {
        [SerializeField] Vector3 screenLocalPosition = new Vector3(0.65f, 1.36f, 0.265f);
        [SerializeField] Vector2 screenSizeMetres = new Vector2(0.46f, 0.33f);
        [SerializeField] float pixelsPerMetre = 1400f;
        [SerializeField] int maxLines = 8;

        CheckoutCounter counter;
        Text header, names, amounts, total, footer;
        float timer;

        void Start()
        {
            counter = GetComponent<CheckoutCounter>();
            Build();
        }

        void Build()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("TillScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = screenLocalPosition;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // readable from the cashier's side (+Z)
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var rt = (RectTransform)go.transform;
            Vector2 px = screenSizeMetres * pixelsPerMetre;
            rt.sizeDelta = px;
            rt.localScale = Vector3.one / pixelsPerMetre;

            var bg = Panel(rt, "Background", new Color(0.05f, 0.09f, 0.16f, 1f));
            Stretch(bg, Vector2.zero, Vector2.zero);
            var bar = Panel(rt, "HeaderBar", new Color(0.15f, 0.42f, 0.85f, 1f));
            bar.anchorMin = new Vector2(0f, 1f); bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(0.5f, 1f); bar.sizeDelta = new Vector2(0f, px.y * 0.14f);

            header = Label(bar, font, 30, TextAnchor.MiddleLeft, Color.white);
            Stretch(header.rectTransform, new Vector2(16f, 0f), new Vector2(-16f, 0f));

            names = Label(rt, font, 26, TextAnchor.UpperLeft, Color.white);
            amounts = Label(rt, font, 26, TextAnchor.UpperRight, Color.white);
            foreach (var t in new[] { names, amounts })
            {
                var r = t.rectTransform;
                r.anchorMin = new Vector2(0f, 0.27f); r.anchorMax = new Vector2(1f, 0.85f);
                r.offsetMin = new Vector2(16f, 0f); r.offsetMax = new Vector2(-16f, -6f);
                t.lineSpacing = 0.95f;
            }

            var line = Panel(rt, "Divider", new Color(1f, 1f, 1f, 0.35f));
            line.anchorMin = new Vector2(0f, 0.26f); line.anchorMax = new Vector2(1f, 0.26f);
            line.offsetMin = new Vector2(16f, -1.5f); line.offsetMax = new Vector2(-16f, 1.5f);

            total = Label(rt, font, 38, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.3f));
            total.fontStyle = FontStyle.Bold;
            total.rectTransform.anchorMin = new Vector2(0f, 0.11f); total.rectTransform.anchorMax = new Vector2(1f, 0.25f);
            total.rectTransform.offsetMin = new Vector2(16f, 0f); total.rectTransform.offsetMax = new Vector2(-16f, 0f);

            footer = Label(rt, font, 22, TextAnchor.MiddleLeft, new Color(0.7f, 0.85f, 1f));
            footer.rectTransform.anchorMin = Vector2.zero; footer.rectTransform.anchorMax = new Vector2(1f, 0.11f);
            footer.rectTransform.offsetMin = new Vector2(16f, 0f); footer.rectTransform.offsetMax = new Vector2(-16f, 0f);
            Refresh();
        }

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 0.2f;
            Refresh();
        }

        void Refresh()
        {
            if (counter == null || header == null) return;
            var s = counter.Session;
            if (s == null)
            {
                header.text = "BUSINESS EMPIRE  ·  Till 1";
                names.text = counter.WaitingCount > 0 ? "Next customer coming..." : "Ready for the next customer";
                amounts.text = string.Empty;
                total.text = "TOTAL  " + Money.Format(0);
                footer.text = string.Empty;
                return;
            }
            header.text = $"{s.Customer.CustomerName}  ·  {s.ScannedCount}/{s.ItemCount} items";
            BillFormatter.Columns(s, maxLines, out string n, out string a);
            names.text = n;
            amounts.text = a;
            total.text = "TOTAL  " + Money.Format(s.ScannedTotalCents);
            if (s.Stage == CheckoutStage.Scanning) footer.text = $"Pays by {s.Method.DisplayName()}";
            else if (s.Method == PaymentMethod.Cash) footer.text = $"Cash {Money.Format(s.CashGivenCents)}  ·  Change {Money.Format(s.ChangeDueCents)}";
            else footer.text = s.Method == PaymentMethod.Card ? "Card payment - tap to confirm" : "Phone (NFC) payment - tap to confirm";
        }

        static RectTransform Panel(RectTransform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        static Text Label(RectTransform parent, Font font, int size, TextAnchor anchor, Color c)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = anchor; t.color = c;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r, Vector2 min, Vector2 max)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = min; r.offsetMax = max;
        }
    }
}
