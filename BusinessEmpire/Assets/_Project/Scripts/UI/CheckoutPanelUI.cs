using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// The bill on screen while you run the till (third person - no camera change):
    /// a compact panel on the right that only appears when a customer is at the till.
    ///   [cart] Customer 2 · 4/4 items
    ///   Tomatoes 1kg  x2 @ $1.89 ............ $3.78
    ///   Orange Juice 1L ..................... $2.49
    ///   TOTAL ............................... $6.96
    ///   Change $3.04 / card / phone
    ///   [ big button: Scan item / Take payment / Give change ]
    /// The panel grows upward with the number of bill lines; the button stays in one place. Keyboard: Space = main button (editor testing).
    /// The prefab's panel and texts are re-laid-out in code on start.
    /// </summary>
    public class CheckoutPanelUI : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Text headerText;
        [SerializeField] Text itemsText;
        [SerializeField] Text totalText;
        [SerializeField] Text paymentText;
        [SerializeField] Button primaryButton;
        [SerializeField] Text primaryButtonLabel;
        [SerializeField] GameObject waitingBanner;
        [SerializeField] Text waitingBannerText;

        const float Width = 540f;
        const float Pad = 22f;
        const float LineHeight = 34f;
        const int MaxLines = 7;   // tallest panel still stays under the Phone / Upgrades buttons

        static readonly Color PanelColor = new Color(0.06f, 0.08f, 0.12f, 0.93f);
        static readonly Color Gold = new Color(1f, 0.84f, 0.3f);
        static readonly Color Grey = new Color(0.72f, 0.76f, 0.84f);

        CheckoutCounter counter;
        RectTransform panelRect, divider, totalLabelRect;
        Text amountsText, totalLabel;

        void Start()
        {
            counter = FindAnyObjectByType<CheckoutCounter>();
            if (primaryButton != null) primaryButton.onClick.AddListener(OnPrimary);
            Restyle();
            Refresh();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) OnPrimary();
            Refresh(); // cheap: a few text assignments
        }

        void OnPrimary()
        {
            if (counter != null) counter.PrimaryAction();
        }

        // ---------------------------------------------------------------- look

        void Restyle()
        {
            if (panel == null) return;
            panelRect = (RectTransform)panel.transform;
            // Bottom edge is fixed (360 px above the screen bottom, clear of the interact button):
            // the panel grows UPWARD as items are added, so the big button never moves.
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(1f, 0f);
            panelRect.pivot = new Vector2(1f, 0f);
            panelRect.anchoredPosition = new Vector2(-28f, 360f);
            var bg = panel.GetComponent<Image>();
            if (bg != null) { bg.sprite = UiIcons.Rounded; bg.type = Image.Type.Sliced; bg.color = PanelColor; }

            // header: cart icon + "Customer 2 · 4/4 items"
            var icon = new GameObject("CartIcon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(panelRect, false);
            var iconImg = icon.GetComponent<Image>();
            iconImg.sprite = UiIcons.Cart;
            iconImg.color = Gold;
            iconImg.raycastTarget = false;
            Place((RectTransform)icon.transform, Pad, Pad - 2f, 40f, 40f);
            Style(headerText, 28, Color.white, true, TextAnchor.MiddleLeft);

            divider = Line("Divider");
            Style(itemsText, 26, new Color(0.92f, 0.94f, 0.97f), false, TextAnchor.UpperLeft);
            amountsText = Instantiate(itemsText, itemsText.transform.parent);
            amountsText.name = "Amounts";
            amountsText.alignment = TextAnchor.UpperRight;

            // TOTAL row: label on the left, amount on the right (gold)
            totalLabel = Instantiate(totalText, totalText.transform.parent);
            totalLabel.name = "TotalLabel";
            Style(totalLabel, 34, Color.white, true, TextAnchor.MiddleLeft);
            totalLabel.text = "TOTAL";
            totalLabelRect = totalLabel.rectTransform;
            Style(totalText, 40, Gold, true, TextAnchor.MiddleRight);
            Style(paymentText, 24, Grey, false, TextAnchor.MiddleLeft);

            if (primaryButton != null)
            {
                var img = primaryButton.GetComponent<Image>();
                if (img != null) { img.sprite = UiIcons.Rounded; img.type = Image.Type.Sliced; img.color = new Color(0.2f, 0.62f, 0.34f); }
                var br = (RectTransform)primaryButton.transform;
                br.offsetMin = new Vector2(Pad, Pad);
                br.offsetMax = new Vector2(-Pad, Pad + 86f);
                if (primaryButtonLabel != null) primaryButtonLabel.fontSize = 32;
            }

            if (waitingBanner != null && waitingBanner.TryGetComponent(out Image wb))
            {
                wb.sprite = UiIcons.Rounded;
                wb.type = Image.Type.Sliced;
            }
        }

        RectTransform Line(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panelRect, false);
            var img = go.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.18f);
            img.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        static void Style(Text t, int size, Color color, bool bold, TextAnchor anchor)
        {
            if (t == null) return;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor;
            t.supportRichText = true;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
        }

        /// <summary>Puts a rect at (x, y) from the panel's top-left corner.</summary>
        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Stacks header, bill lines, total, payment and button; the panel height follows the bill.</summary>
        void Layout(int billLines, bool hasButton)
        {
            if (panelRect == null) return;
            float inner = Width - Pad * 2f;
            float y = Pad - 2f;
            Place(headerText.rectTransform, Pad + 52f, y, inner - 52f, 40f);
            y += 52f;
            Place(divider, Pad, y, inner, 2f);
            y += 12f;
            float itemsH = Mathf.Max(1, billLines) * LineHeight;
            Place(itemsText.rectTransform, Pad, y, inner, itemsH);
            Place(amountsText.rectTransform, Pad, y, inner, itemsH);
            y += itemsH + 6f;
            Place(totalLabelRect, Pad, y, inner, 50f);
            Place(totalText.rectTransform, Pad, y, inner, 50f);
            y += 50f;
            Place(paymentText.rectTransform, Pad, y, inner, 34f);
            y += 40f;
            if (hasButton) y += 86f + 10f;
            panelRect.sizeDelta = new Vector2(Width, y + Pad - 8f);
        }

        // ---------------------------------------------------------------- data

        void Refresh()
        {
            if (counter == null)
            {
                panel.SetActive(false);
                waitingBanner.SetActive(false);
                return;
            }

            bool staffed = counter.IsCashierPresent;
            var session = counter.Session;

            // Banner: customers are waiting but nobody is at the till
            bool someoneWaiting = counter.WaitingCount > 0;
            waitingBanner.SetActive(someoneWaiting && !staffed);
            if (someoneWaiting && !staffed)
                waitingBannerText.text = counter.WaitingCount == 1 ? "Grocery store: a customer is waiting at the checkout" : $"Grocery store: {counter.WaitingCount} customers waiting at the checkout";

            // the bill only shows while YOU run the till and a customer is being served
            bool show = counter.IsPlayerAtTill && session != null;
            panel.SetActive(show);
            if (!show) return;

            headerText.text = $"{session.Customer.CustomerName}  <color=#9AA6B8>·  {session.ScannedCount}/{session.ItemCount} items</color>";
            BillFormatter.Columns(session, MaxLines, out string names, out string amounts);
            itemsText.text = names;
            if (amountsText != null) amountsText.text = amounts;
            totalText.text = Money.Format(session.ScannedTotalCents);
            paymentText.text = BuildPaymentLine(session);

            string label = counter.PrimaryActionLabel;
            primaryButton.gameObject.SetActive(label != null);
            primaryButton.interactable = counter.CanUsePrimaryAction;
            if (label != null) primaryButtonLabel.text = label;

            Layout(CountLines(names), label != null);
        }

        static int CountLines(string s)
        {
            if (string.IsNullOrEmpty(s)) return 1;
            int n = 1;
            foreach (char c in s) if (c == '\n') n++;
            if (s.EndsWith("\n")) n--;
            return n;
        }

        static string BuildPaymentLine(CheckoutSession session)
        {
            if (session.Stage == CheckoutStage.Scanning) return $"Pays by {session.Method.DisplayName()}";
            if (session.Method == PaymentMethod.Cash)
                return $"Cash given {Money.Format(session.CashGivenCents)}  ·  <color=#7CFC7C>Change {Money.Format(session.ChangeDueCents)}</color>";
            return session.Method == PaymentMethod.Card ? "Customer pays by card" : "Customer pays with phone (NFC)";
        }
    }
}
