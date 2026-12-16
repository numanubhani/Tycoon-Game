using BusinessEmpire.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// Top-of-screen money bar:  [coin] $325.00   |   [calendar] Today $46.06 · 12 sales
    /// A rounded pill that sizes itself to its content. Built in code on start
    /// (the old single text label from the prefab is hidden).
    /// </summary>
    public class MoneyHUD : MonoBehaviour
    {
        [SerializeField] Text label;   // old prefab label - hidden, kept for compatibility

        static readonly Color PillColor = new Color(0.06f, 0.08f, 0.12f, 0.78f);
        static readonly Color Gold = new Color(1f, 0.84f, 0.3f);
        static readonly Color Green = new Color(0.5f, 0.92f, 0.55f);
        static readonly Color Grey = new Color(0.72f, 0.76f, 0.84f);

        BusinessAccount account;
        Text balanceText, todayText, salesText;

        void Start()
        {
            account = FindAnyObjectByType<BusinessAccount>();
            Build();
            if (account != null) account.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (account != null) account.Changed -= Refresh;
        }

        void Build()
        {
            if (label == null) return;
            var bar = (RectTransform)label.transform.parent;   // the old "Money" background
            label.gameObject.SetActive(false);
            var bg = bar.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = UiIcons.Rounded;
                bg.type = Image.Type.Sliced;
                bg.color = PillColor;
            }
            bar.anchoredPosition = new Vector2(0f, -46f);

            var row = bar.gameObject.GetComponent<HorizontalLayoutGroup>() ?? bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(18, 26, 8, 8);
            row.spacing = 12f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            var fit = bar.gameObject.GetComponent<ContentSizeFitter>() ?? bar.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            bar.sizeDelta = new Vector2(bar.sizeDelta.x, 66f);

            var font = label.font;
            Icon(bar, UiIcons.Coin, 46f);
            balanceText = Txt(bar, font, 34, Gold, true);
            Divider(bar);
            Icon(bar, UiIcons.Calendar, 42f);
            Txt(bar, font, 26, Grey, false).text = "Today";
            todayText = Txt(bar, font, 34, Green, true);
            salesText = Txt(bar, font, 24, Grey, false);
        }

        static void Icon(RectTransform parent, Sprite sprite, float size)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = le.minWidth = size;
        }

        static void Divider(RectTransform parent)
        {
            var go = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.22f);
            go.GetComponent<Image>().raycastTarget = false;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = 2f;
            le.preferredHeight = 38f;
        }

        static Text Txt(RectTransform parent, Font font, int size, Color color, bool bold)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        void Refresh()
        {
            if (account == null) return;
            if (balanceText == null)   // no new bar (prefab without a label) - old behaviour
            {
                if (label != null)
                    label.text = $"Store  {Money.Format(account.BalanceCents)}     Today  {Money.Format(account.TodayRevenueCents)}  ({account.TodaySalesCount} sales)";
                return;
            }
            balanceText.text = Money.Format(account.BalanceCents);
            balanceText.color = account.BalanceCents < 0 ? new Color(1f, 0.45f, 0.45f) : Gold;
            todayText.text = Money.Format(account.TodayRevenueCents);
            salesText.text = account.TodaySalesCount == 1 ? "1 sale" : $"{account.TodaySalesCount} sales";
        }
    }
}
