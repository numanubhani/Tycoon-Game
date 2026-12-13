using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using BusinessEmpire.Suppliers;
using BusinessEmpire.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BusinessEmpire.EditorTools.GreyboxUtility;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Adds M4 (inventory & economy) to the open store scene:
    /// Tools > Greybox > Setup M4 Inventory and Economy.
    /// - Product costs, case sizes and shelf capacities
    /// - StoreInventory, BusinessDay (rent/electricity), SupplierOrderService on the store
    /// - Stock box prefab, restock points + stock colour on every shelf section
    /// - Starting stock boxes in the storage room
    /// - Office computer on the desk, phone (HUD button) with Report / Stock & Prices / Orders
    /// Safe to run again.
    /// </summary>
    public static class InventoryEconomyBuilder
    {
        const string CatalogPath  = "Assets/_Project/Data/Catalog_GroceryStore.asset";
        const string StockBoxPath = "Assets/_Project/Prefabs/Props/GB_StockBox_Case.prefab";
        const string PhonePath    = "Assets/_Project/Prefabs/UI/UI_Phone.prefab";

        // id -> (units per case, shelf capacity). Everything else: 12 / 12.
        static Dictionary<string, (int caseUnits, int capacity)> Sizes() => new Dictionary<string, (int, int)>
        {
            { "rice_2kg", (6, 8) },
            { "laundry_detergent", (6, 6) },
            { "paper_towels", (6, 8) },
            { "flour_1kg", (6, 8) },
            { "eggs_12", (6, 10) },
        };

        [MenuItem("Tools/Greybox/Setup M4 Inventory and Economy")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            var store = Object.FindAnyObjectByType<Store>();
            var counter = Object.FindAnyObjectByType<CheckoutCounter>();
            var catalog = AssetDatabase.LoadAssetAtPath<ProductCatalog>(CatalogPath);
            if (store == null || counter == null || catalog == null)
            {
                Debug.LogError("[M4] Needs the grocery store scene with M3 set up (store, checkout, catalog).");
                return;
            }

            UpdateProducts(catalog);
            var boxPrefab = CreateStockBoxPrefab();

            // Store systems
            var inventory = GetOrAdd<StoreInventory>(store.gameObject);
            SetSerialized(inventory, "catalog", catalog);
            GetOrAdd<BusinessDay>(store.gameObject);
            var supplier = GetOrAdd<SupplierOrderService>(store.gameObject);
            SetSerialized(supplier, "stockBoxPrefab", boxPrefab.GetComponent<StockBox>());
            SetSerialized(counter, "inventory", inventory);

            // Shelves: restock point + stock colour
            foreach (var section in store.GetComponentsInChildren<ShelfSection>())
            {
                GetOrAdd<SectionRestocker>(section.gameObject);
                GetOrAdd<ShelfStockVisual>(section.gameObject);
            }

            PlaceStartingStock(store, boxPrefab, catalog);
            SetupOfficeComputer();

            if (Object.FindAnyObjectByType<PhoneUI>() == null)
            {
                var phone = AssetDatabase.LoadAssetAtPath<GameObject>(PhonePath) ?? CreatePhonePrefab();
                PrefabUtility.InstantiatePrefab(phone);
            }

            EditorSceneManager.MarkSceneDirty(store.gameObject.scene);
            Debug.Log("[M4] Inventory, suppliers, daily costs and phone/computer reports set up.");
        }

        // ------------------------------------------------------------------ products

        static void UpdateProducts(ProductCatalog catalog)
        {
            var sizes = Sizes();
            foreach (var p in catalog.Products)
            {
                if (p == null) continue;
                var so = new SerializedObject(p);
                long price = so.FindProperty("priceCents").longValue;
                so.FindProperty("costCents").longValue = (long)Mathf.Round(price * 0.6f); // ~40% margin at the recommended price
                var (caseUnits, capacity) = sizes.TryGetValue(p.ProductId, out var s) ? s : (12, 12);
                so.FindProperty("unitsPerCase").intValue = caseUnits;
                so.FindProperty("shelfCapacity").intValue = capacity;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(p);
            }
        }

        // ------------------------------------------------------------------ stock boxes

        static GameObject CreateStockBoxPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(StockBoxPath);
            if (existing != null) return existing;
            EnsureFolder("Assets/_Project/Prefabs/Props");

            var cardboard = Material("M_Greybox_Cardboard", new Color(0.72f, 0.55f, 0.35f));
            var root = new GameObject("GB_StockBox_Case");

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            body.transform.localScale = new Vector3(0.45f, 0.3f, 0.35f);
            body.GetComponent<Renderer>().sharedMaterial = cardboard;

            // Product name printed on the lid (readable from the third-person camera)
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var labelGO = new GameObject("Label");
            labelGO.transform.SetParent(root.transform, false);
            labelGO.transform.localPosition = new Vector3(0f, 0.305f, 0f);
            labelGO.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var tm = labelGO.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 48;
            tm.characterSize = 0.012f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.15f, 0.1f, 0.05f);
            tm.text = "Product\nx12";
            labelGO.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            var box = root.AddComponent<StockBox>();
            SetSerialized(box, "label", tm);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, StockBoxPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void PlaceStartingStock(Store store, GameObject boxPrefab, ProductCatalog catalog)
        {
            // Remove old greybox placeholders / previous starting stock
            foreach (var t in store.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (t.name.StartsWith("StockBox_") || t.name == "CounterBox" || t.name.StartsWith("StartStock_"))
                    Object.DestroyImmediate(t.gameObject);
            }

            var parent = store.transform.Find("BackOfHouse") ?? store.transform;
            string[] ids = { "milk_1l", "cola_1_5l", "water_1_5l", "potato_chips", "white_bread", "rice_2kg" };
            // 2 x 3 grid on the storage pallet (pallet top is 0.15 m)
            Vector3 origin = new Vector3(4.55f, 0.15f, 15.9f);
            int i = 0;
            foreach (var id in ids)
            {
                ProductDefinition product = null;
                foreach (var p in catalog.Products) if (p != null && p.ProductId == id) product = p;
                if (product == null) continue;

                var pos = origin + new Vector3((i % 2) * 0.5f, 0f, (i / 2) * 0.4f);
                var go = Place(boxPrefab, parent, pos, 0f, $"StartStock_{id}");
                var box = go.GetComponent<StockBox>();
                var so = new SerializedObject(box);
                so.FindProperty("product").objectReferenceValue = product;
                so.FindProperty("units").intValue = product.UnitsPerCase;
                so.ApplyModifiedPropertiesWithoutUndo();
                go.GetComponentInChildren<TextMesh>().text = $"{product.DisplayName}\nx{product.UnitsPerCase}";
                i++;
            }
        }

        // ------------------------------------------------------------------ office computer

        static void SetupOfficeComputer()
        {
            var desk = GameObject.Find("Office_Desk");
            if (desk == null) return;
            GetOrAdd<OfficeComputer>(desk);

            if (desk.transform.Find("Monitor") == null)
            {
                var dark = Material("M_Greybox_Dark", Dark);
                var monitor = Block(desk.transform, "Monitor", desk.transform.position + new Vector3(0f, 0.99f, 0.15f), new Vector3(0.6f, 0.4f, 0.05f), dark);
                monitor.transform.rotation = desk.transform.rotation;
            }
        }

        // ------------------------------------------------------------------ phone UI

        static GameObject CreatePhonePrefab()
        {
            EnsureFolder("Assets/_Project/Prefabs/UI");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject("UI_Phone", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20; // above the store HUD
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            // Phone button: top-right
            var phoneButton = MakeButton(root.transform, "PhoneButton", "Phone", font, sprite, 32);
            var pb = (RectTransform)phoneButton.transform;
            pb.anchorMin = pb.anchorMax = new Vector2(1f, 1f);
            pb.anchoredPosition = new Vector2(-115f, -55f);
            pb.sizeDelta = new Vector2(180f, 80f);

            // Window
            var window = new GameObject("Window", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            window.SetParent(root.transform, false);
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.sizeDelta = new Vector2(1100f, 860f);
            var wImg = window.GetComponent<Image>();
            wImg.sprite = sprite;
            wImg.type = Image.Type.Sliced;
            wImg.color = new Color(0.07f, 0.08f, 0.11f, 0.97f);

            var title = MakeText(window, "Title", "Business Report", font, 38, Color.white, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            TopStrip(title.rectTransform, 15f, 70f, 30f, 140f);

            var close = MakeButton(window, "Close", "X", font, sprite, 36);
            var cr = (RectTransform)close.transform;
            cr.anchorMin = cr.anchorMax = new Vector2(1f, 1f);
            cr.pivot = new Vector2(1f, 1f);
            cr.anchoredPosition = new Vector2(-15f, -15f);
            cr.sizeDelta = new Vector2(100f, 70f);
            close.image.color = new Color(0.75f, 0.3f, 0.3f);

            // Tabs
            var tabs = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            tabs.SetParent(window, false);
            TopStrip(tabs, 95f, 70f, 20f, 20f);
            var hl = tabs.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 12f;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            var reportTab = MakeButton(tabs, "ReportTab", "Report", font, sprite, 30);
            var stockTab  = MakeButton(tabs, "StockTab", "Stock & Prices", font, sprite, 30);
            var ordersTab = MakeButton(tabs, "OrdersTab", "Orders", font, sprite, 30);

            // Scrollable content
            var viewport = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect)).GetComponent<RectTransform>();
            viewport.SetParent(window, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(20f, 20f);
            viewport.offsetMax = new Vector2(-20f, -180f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var vl = content.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(14, 14, 10, 10);
            vl.spacing = 6f;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var ui = root.AddComponent<PhoneUI>();
            SetSerialized(ui, "window", window.gameObject);
            SetSerialized(ui, "windowRect", window);
            SetSerialized(ui, "titleText", title);
            SetSerialized(ui, "content", content);
            SetSerialized(ui, "scroll", scroll);
            SetSerialized(ui, "reportTab", reportTab);
            SetSerialized(ui, "stockTab", stockTab);
            SetSerialized(ui, "ordersTab", ordersTab);
            SetSerialized(ui, "closeButton", close);
            SetSerialized(ui, "phoneButton", phoneButton);
            window.gameObject.SetActive(false);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PhonePath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void TopStrip(RectTransform rt, float top, float height, float left, float right)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static Text MakeText(Transform parent, string name, string text, Font font, int size, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        internal static Button MakeButton(Transform parent, string name, string label, Font font, Sprite sprite, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.36f, 0.56f, 0.86f);
            var t = MakeText(go.transform, "Label", label, font, size, Color.white, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return go.GetComponent<Button>();
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
