using System.Collections.Generic;
using BusinessEmpire.Economy;
using BusinessEmpire.Restaurants;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.Upgrades
{
    /// <summary>
    /// Main-screen "Upgrades" button (top right, under Phone) that opens a compact upgrades panel.
    /// Everything is built in code; the panel is hidden until tapped so the screen stays clear.
    /// </summary>
    [NoAutoStaticsCleanup] // only constant colours are static
    public class UpgradesHUD : MonoBehaviour
    {
        UpgradeManager upgrades;
        BusinessAccount wallet;
        RestaurantBusiness restaurant;
        Sprite rounded;
        Font font;

        GameObject button;
        GameObject panel;
        RectTransform list;
        Text balanceText, feedbackText;
        int tab; // 0 = grocery, 1 = restaurant
        float feedbackTimer;
        readonly List<System.Action> refreshers = new List<System.Action>();

        static readonly Color Panel = new Color(0.07f, 0.08f, 0.11f, 0.96f);
        static readonly Color Card = new Color(0.14f, 0.15f, 0.2f, 1f);
        static readonly Color Accent = new Color(0.25f, 0.55f, 0.95f);
        static readonly Color Grey = new Color(0.3f, 0.32f, 0.38f);
        static readonly Color Good = new Color(0.45f, 0.9f, 0.5f);
        static readonly Color Sub = new Color(0.7f, 0.74f, 0.82f);

        void Start()
        {
            upgrades = FindAnyObjectByType<UpgradeManager>();
            wallet = FindAnyObjectByType<BusinessAccount>();
            restaurant = FindAnyObjectByType<RestaurantBusiness>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var phoneButton = GameObject.Find("PhoneButton");
            if (phoneButton != null && phoneButton.TryGetComponent(out Image pi)) rounded = pi.sprite;

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 26;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            button = Box("UpgradesButton", transform, new Color(0.55f, 0.35f, 0.85f, 0.95f)).gameObject;
            Place((RectTransform)button.transform, new Vector2(1f, 1f), new Vector2(-115f, -140f), new Vector2(180f, 64f));
            button.AddComponent<Button>().onClick.AddListener(() => Show(!panel.activeSelf));
            Fill(Txt(button.transform, "Upgrades", 26, Color.white, TextAnchor.MiddleCenter, true));

            BuildPanel();
            if (upgrades != null) upgrades.Changed += RebuildIfOpen;
        }

        void OnDestroy() { if (upgrades != null) upgrades.Changed -= RebuildIfOpen; }

        void RebuildIfOpen() { if (panel != null && panel.activeSelf) Rebuild(); }

        public void Show(bool show)
        {
            panel.SetActive(show);
            if (show) Rebuild();
        }

        void Update()
        {
            // hide the button while driving or when a full-screen menu is up
            bool driving = BusinessEmpire.Vehicles.CarController.Driven != null;
            if (button.activeSelf == driving) button.SetActive(!driving);
            if (driving && panel.activeSelf) panel.SetActive(false);
            if (!panel.activeSelf) return;
            if (balanceText != null && wallet != null) balanceText.text = $"Balance {Money.Format(wallet.BalanceCents)}";
            foreach (var r in refreshers) r();
            if (feedbackTimer > 0f)
            {
                feedbackTimer -= Time.unscaledDeltaTime;
                if (feedbackTimer <= 0f) feedbackText.text = "";
            }
        }

        // ---------------- panel ----------------

        void BuildPanel()
        {
            // dim backdrop - tap outside to close
            var dim = Box("UpgradesPanel", transform, new Color(0f, 0f, 0f, 0.45f), null);
            panel = dim.gameObject;
            var dr = dim.rectTransform;
            dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.offsetMin = dr.offsetMax = Vector2.zero;
            dim.gameObject.AddComponent<Button>().onClick.AddListener(() => Show(false));

            var body = Box("Body", dr, Panel);
            Place(body.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 640f));
            body.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // swallow taps

            var title = Txt(body.transform, "Upgrades", 38, Color.white, TextAnchor.MiddleLeft, true);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(400f, 60f), new Vector2(0f, 0.5f));
            balanceText = Txt(body.transform, "", 26, Good, TextAnchor.MiddleRight, true);
            Place(balanceText.rectTransform, new Vector2(1f, 1f), new Vector2(-120f, -40f), new Vector2(380f, 60f), new Vector2(1f, 0.5f));
            var close = Box("Close", body.transform, Grey);
            Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(-55f, -40f), new Vector2(64f, 64f));
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => Show(false));
            Fill(Txt(close.transform, "X", 30, Color.white, TextAnchor.MiddleCenter, true));

            var listGo = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listGo.transform.SetParent(body.transform, false);
            list = (RectTransform)listGo.transform;
            list.anchorMin = Vector2.zero; list.anchorMax = Vector2.one;
            list.offsetMin = new Vector2(30f, 70f); list.offsetMax = new Vector2(-30f, -90f);
            var v = listGo.GetComponent<VerticalLayoutGroup>();
            v.spacing = 12f; v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;

            feedbackText = Txt(body.transform, "", 24, Good, TextAnchor.MiddleCenter, false);
            Place(feedbackText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(840f, 50f));
            panel.SetActive(false);
        }

        void Rebuild()
        {
            refreshers.Clear();
            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
            bool ownsRestaurant = restaurant != null && restaurant.Owned;
            if (!ownsRestaurant) tab = 0;

            var tabs = Row(list, 60f);
            TabButton(tabs, "Grocery Store", 0);
            if (ownsRestaurant) TabButton(tabs, restaurant.DisplayName, 1);

            if (upgrades == null) return;
            var business = tab == 0 ? UpgradeBusiness.GroceryStore : UpgradeBusiness.Restaurant;
            foreach (var u in UpgradeManager.All)
                if (u.Business == business) UpgradeCard(u);
            if (!ownsRestaurant)
            {
                var note = Txt(list, "Restaurant upgrades unlock when you buy Tycoon Burger.", 22, Sub, TextAnchor.MiddleLeft, false);
                note.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            }
        }

        void TabButton(RectTransform row, string label, int index)
        {
            var b = Box(label, row, tab == index ? Accent : Grey);
            b.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            b.gameObject.AddComponent<Button>().onClick.AddListener(() => { tab = index; Rebuild(); });
            Fill(Txt(b.transform, label, 26, Color.white, TextAnchor.MiddleCenter, true));
        }

        void UpgradeCard(UpgradeInfo u)
        {
            var card = Box(u.Title, list, Card);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 130f;
            var rt = card.rectTransform;

            var title = Txt(rt, u.Title, 28, Color.white, TextAnchor.UpperLeft, true);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(520f, 40f), new Vector2(0f, 1f));
            var info = Txt(rt, "", 22, Sub, TextAnchor.UpperLeft, false);
            Place(info.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -60f), new Vector2(540f, 60f), new Vector2(0f, 1f));

            var buy = Box("Buy", rt, Accent);
            Place(buy.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(220f, 76f));
            var buyButton = buy.gameObject.AddComponent<Button>();
            var buyLabel = Txt(buy.transform, "", 25, Color.white, TextAnchor.MiddleCenter, true);
            Fill(buyLabel);
            buyButton.onClick.AddListener(() =>
            {
                upgrades.Buy(u.Id, out string message);
                feedbackText.text = message;
                feedbackTimer = 4f;
            });

            refreshers.Add(() =>
            {
                int level = upgrades.Level(u.Id);
                bool maxed = upgrades.IsMaxed(u.Id);
                string now = level > 0 ? $"Now: {u.LevelEffect[level - 1]}" : "Not bought yet";
                string next = maxed ? "Fully upgraded" : $"Next: {u.LevelEffect[level]}";
                info.text = $"Level {level}/{u.MaxLevel}  ·  {now}\n{next}";
                long cost = upgrades.NextCost(u.Id);
                bool afford = wallet != null && wallet.BalanceCents >= cost;
                buyLabel.text = maxed ? "MAX" : Money.Format(cost);
                buy.color = maxed ? Grey : afford ? new Color(0.25f, 0.7f, 0.35f) : new Color(0.45f, 0.35f, 0.3f);
                buyButton.interactable = !maxed;
            });
        }

        // ---------------- tiny UI helpers ----------------

        RectTransform Row(RectTransform parent, float height)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = height;
            le.flexibleHeight = 0f; // otherwise the row's force-expand makes it soak up all spare height
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 12f; h.childControlHeight = h.childControlWidth = true; h.childForceExpandHeight = true; h.childForceExpandWidth = false;
            return (RectTransform)go.transform;
        }

        Image Box(string name, Transform parent, Color color) => Box(name, parent, color, rounded);

        static Image Box(string name, Transform parent, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            return img;
        }

        Text Txt(Transform parent, string text, int size, Color color, TextAnchor anchor, bool bold)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = anchor; t.text = text;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.raycastTarget = false;
            return t;
        }

        static void Fill(Text t)
        {
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
