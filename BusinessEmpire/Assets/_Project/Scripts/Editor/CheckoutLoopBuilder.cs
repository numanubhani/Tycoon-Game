using System.IO;
using BusinessEmpire.Business;
using BusinessEmpire.Customers;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using BusinessEmpire.Player;
using BusinessEmpire.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using static BusinessEmpire.EditorTools.GreyboxUtility;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Adds the M3 checkout loop to the open store scene:
    /// Tools > Greybox > Setup M3 Customers and Checkout.
    /// - Product assets (one file each) + the store's product catalog
    /// - Greybox customer prefab (NavMeshAgent + CustomerController)
    /// - Business account, customer spawner, baked NavMesh
    /// - Store HUD prefab: money readout, "customer waiting" banner, till panel
    /// Safe to run again.
    /// </summary>
    public static class CheckoutLoopBuilder
    {
        const string ProductDir   = "Assets/_Project/Data/Products";
        const string CatalogPath  = "Assets/_Project/Data/Catalog_GroceryStore.asset";
        const string CustomerPath = "Assets/_Project/Prefabs/Characters/CH_Customer_Greybox.prefab";
        const string StoreHudPath = "Assets/_Project/Prefabs/UI/UI_StoreHUD.prefab";

        [MenuItem("Tools/Greybox/Setup M3 Customers and Checkout")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            var store = Object.FindAnyObjectByType<Store>();
            var counter = Object.FindAnyObjectByType<CheckoutCounter>();
            if (store == null || counter == null)
            {
                Debug.LogError("[M3] Open the grocery store scene first (needs a Store and a CheckoutCounter).");
                return;
            }

            var catalog = CreateCatalog();
            var customerPrefab = CreateCustomerPrefab();

            // Money
            var account = store.GetComponent<BusinessAccount>();
            if (account == null) account = store.gameObject.AddComponent<BusinessAccount>();
            SetSerialized(counter, "account", account);

            // Player: customers steer around the player
            var player = Object.FindAnyObjectByType<PlayerMotor>();
            if (player != null && player.GetComponent<NavMeshObstacle>() == null)
            {
                var obstacle = player.gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Capsule;
                obstacle.radius = 0.35f;
                obstacle.height = 1.8f;
                obstacle.center = new Vector3(0f, 0.9f, 0f);
                obstacle.carving = false;
            }

            // Customer spawner
            var spawner = Object.FindAnyObjectByType<CustomerSpawner>();
            if (spawner == null) spawner = new GameObject("Customers").AddComponent<CustomerSpawner>();
            SetSerialized(spawner, "customerPrefab", customerPrefab.GetComponent<CustomerController>());
            SetSerialized(spawner, "catalog", catalog);
            SetSerialized(spawner, "checkout", counter);

            // HUD
            if (Object.FindAnyObjectByType<CheckoutPanelUI>() == null)
            {
                var hud = AssetDatabase.LoadAssetAtPath<GameObject>(StoreHudPath) ?? CreateStoreHudPrefab();
                PrefabUtility.InstantiatePrefab(hud);
            }

            BakeNavMesh();

            EditorSceneManager.MarkSceneDirty(store.gameObject.scene);
            Debug.Log("[M3] Customers, checkout, money and NavMesh set up.");
        }

        // ------------------------------------------------------------------ products

        static ProductCatalog CreateCatalog()
        {
            EnsureFolder(ProductDir);
            var catalog = AssetDatabase.LoadAssetAtPath<ProductCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ProductCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var products = new[]
            {
                P("apples_1kg", "Apples 1kg", ProductCategory.Produce, 249),
                P("bananas", "Bananas", ProductCategory.Produce, 129),
                P("tomatoes_1kg", "Tomatoes 1kg", ProductCategory.Produce, 189),
                P("white_bread", "White Bread", ProductCategory.Bakery, 199),
                P("croissant", "Croissant", ProductCategory.Bakery, 99),
                P("milk_1l", "Milk 1L", ProductCategory.Dairy, 149),
                P("eggs_12", "Eggs (12)", ProductCategory.Dairy, 299),
                P("yogurt", "Yogurt", ProductCategory.Dairy, 89),
                P("cola_1_5l", "Cola 1.5L", ProductCategory.Drinks, 179),
                P("water_1_5l", "Water 1.5L", ProductCategory.Drinks, 69),
                P("orange_juice_1l", "Orange Juice 1L", ProductCategory.Drinks, 249),
                P("potato_chips", "Potato Chips", ProductCategory.Snacks, 159),
                P("salted_peanuts", "Salted Peanuts", ProductCategory.Snacks, 119),
                P("chocolate_bar", "Chocolate Bar", ProductCategory.Sweets, 109),
                P("gummy_bears", "Gummy Bears", ProductCategory.Sweets, 139),
                P("rice_2kg", "Rice 2kg", ProductCategory.Pantry, 349),
                P("flour_1kg", "Flour 1kg", ProductCategory.Pantry, 129),
                P("canned_beans", "Canned Beans", ProductCategory.Pantry, 99),
                P("bar_soap", "Bar Soap", ProductCategory.PersonalCare, 89),
                P("toothpaste", "Toothpaste", ProductCategory.PersonalCare, 229),
                P("shampoo", "Shampoo", ProductCategory.PersonalCare, 399),
                P("dish_soap", "Dish Soap", ProductCategory.Household, 199),
                P("paper_towels", "Paper Towels", ProductCategory.Household, 279),
                P("laundry_detergent", "Laundry Detergent", ProductCategory.Household, 599),
            };

            var so = new SerializedObject(catalog);
            var list = so.FindProperty("products");
            list.arraySize = products.Length;
            for (int i = 0; i < products.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = products[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static ProductDefinition P(string id, string name, ProductCategory category, long priceCents)
        {
            string fileName = "Product_" + ToPascal(id);
            string path = $"{ProductDir}/{fileName}.asset";
            var product = AssetDatabase.LoadAssetAtPath<ProductDefinition>(path);
            if (product == null)
            {
                product = ScriptableObject.CreateInstance<ProductDefinition>();
                AssetDatabase.CreateAsset(product, path);
            }
            var so = new SerializedObject(product);
            so.FindProperty("productId").stringValue = id;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("category").enumValueIndex = (int)category;
            so.FindProperty("priceCents").longValue = priceCents;
            so.ApplyModifiedPropertiesWithoutUndo();
            return product;
        }

        static string ToPascal(string id)
        {
            var parts = id.Split('_');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            return string.Join("_", parts);
        }

        // ------------------------------------------------------------------ customer

        static GameObject CreateCustomerPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CustomerPath);
            if (existing != null) return existing;
            EnsureFolder(Path.GetDirectoryName(CustomerPath).Replace('\\', '/'));

            var bodyMat = Material("M_Greybox_Customer", new Color(0.62f, 0.45f, 0.85f));
            var blue = Material("M_Greybox_Blue", Blue);

            var root = new GameObject("CH_Customer_Greybox");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 1.8f;
            agent.speed = 1.2f;          // relaxed shopping stroll
            agent.angularSpeed = 540f;
            agent.acceleration = 8f;
            agent.stoppingDistance = 0.1f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "FacingMarker";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.5f, 0.3f);
            nose.transform.localScale = new Vector3(0.18f, 0.08f, 0.18f);
            nose.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var basket = GameObject.CreatePrimitive(PrimitiveType.Cube);
            basket.name = "Basket";
            Object.DestroyImmediate(basket.GetComponent<Collider>());
            basket.transform.SetParent(root.transform, false);
            basket.transform.localPosition = new Vector3(0.35f, 0.75f, 0.15f);
            basket.transform.localScale = new Vector3(0.25f, 0.2f, 0.4f);
            basket.GetComponent<Renderer>().sharedMaterial = blue;

            var controller = root.AddComponent<CustomerController>();
            SetSerialized(controller, "basketVisual", basket);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CustomerPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ navmesh

        /// <summary>
        /// Sizes the default "Humanoid" NavMesh agent to our people: 1.8 m tall, 0.35 m radius.
        /// (Unity's default 2.0 m / 0.5 m does not fit under a 2.1 m door frame reliably.)
        /// </summary>
        static void ConfigureHumanoidAgent()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var settings = so.FindProperty("m_Settings");
            if (settings == null || settings.arraySize == 0) return;
            var humanoid = settings.GetArrayElementAtIndex(0);
            humanoid.FindPropertyRelative("agentRadius").floatValue = 0.35f;
            humanoid.FindPropertyRelative("agentHeight").floatValue = 1.8f;
            humanoid.FindPropertyRelative("agentClimb").floatValue = 0.3f;
            humanoid.FindPropertyRelative("agentSlope").floatValue = 45f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void BakeNavMesh()
        {
            ConfigureHumanoidAgent();
            var surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface == null) surface = new GameObject("NavMesh").AddComponent<NavMeshSurface>();

            int playerLayer = LayerMask.NameToLayer("Player");
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; // includes invisible walls, ignores floor markings
            surface.layerMask = playerLayer >= 0 ? ~(1 << playerLayer) : ~0;

            surface.BuildNavMesh();

            // Save the baked data next to the scene so it loads with it.
            string scenePath = surface.gameObject.scene.path;
            string folder = Path.Combine(Path.GetDirectoryName(scenePath), Path.GetFileNameWithoutExtension(scenePath)).Replace('\\', '/');
            EnsureFolder(folder);
            string assetPath = $"{folder}/NavMesh_{Path.GetFileNameWithoutExtension(scenePath)}.asset";
            AssetDatabase.DeleteAsset(assetPath);
            var data = surface.navMeshData;
            AssetDatabase.CreateAsset(data, assetPath);
            surface.RemoveData();
            surface.navMeshData = data;
            surface.AddData();
            EditorUtility.SetDirty(surface);
        }

        // ------------------------------------------------------------------ HUD

        static GameObject CreateStoreHudPrefab()
        {
            EnsureFolder("Assets/_Project/Prefabs/UI");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var hud = new GameObject("UI_StoreHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10; // above the joystick / look area
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            // Money readout: top centre
            var moneyBg = Panel("Money", hud.transform, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(1100f, 64f), new Color(0f, 0f, 0f, 0.45f), sprite);
            moneyBg.GetComponent<Image>().raycastTarget = false;
            var moneyText = Label("Label", moneyBg, font, 32, TextAnchor.MiddleCenter, Color.white);
            var moneyHud = hud.AddComponent<MoneyHUD>();
            SetSerialized(moneyHud, "label", moneyText);

            // Waiting banner: under the money readout
            var banner = Panel("WaitingBanner", hud.transform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(900f, 60f), new Color(0.98f, 0.66f, 0.2f, 0.92f), sprite);
            banner.GetComponent<Image>().raycastTarget = false;
            var bannerText = Label("Label", banner, font, 30, TextAnchor.MiddleCenter, Color.black);
            bannerText.fontStyle = FontStyle.Bold;

            // Till panel: right side
            var panel = Panel("TillPanel", hud.transform, new Vector2(1f, 0.5f), new Vector2(-330f, 130f), new Vector2(600f, 640f), new Color(0.08f, 0.1f, 0.14f, 0.9f), sprite);
            var header  = Row(panel, "Header", font, 34, 20f, 56f, TextAnchor.MiddleLeft, Color.white);
            header.fontStyle = FontStyle.Bold;
            var items   = Row(panel, "Items", font, 28, 84f, 300f, TextAnchor.UpperLeft, new Color(0.9f, 0.92f, 0.95f));
            items.supportRichText = true;
            var total   = Row(panel, "Total", font, 46, 392f, 64f, TextAnchor.MiddleLeft, new Color(0.55f, 0.95f, 0.55f));
            total.fontStyle = FontStyle.Bold;
            var payment = Row(panel, "Payment", font, 26, 458f, 44f, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.5f));

            var buttonRect = new GameObject("PrimaryButton", typeof(RectTransform)).GetComponent<RectTransform>();
            buttonRect.SetParent(panel, false);
            buttonRect.anchorMin = new Vector2(0f, 0f);
            buttonRect.anchorMax = new Vector2(1f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
            buttonRect.offsetMin = new Vector2(20f, 20f);
            buttonRect.offsetMax = new Vector2(-20f, 130f);
            var buttonImage = buttonRect.gameObject.AddComponent<Image>();
            buttonImage.sprite = sprite;
            buttonImage.type = Image.Type.Sliced;
            buttonImage.color = new Color(0.36f, 0.56f, 0.86f, 1f);
            var button = buttonRect.gameObject.AddComponent<Button>();
            var buttonLabel = Label("Label", buttonRect, font, 34, TextAnchor.MiddleCenter, Color.white);
            buttonLabel.fontStyle = FontStyle.Bold;

            var ui = hud.AddComponent<CheckoutPanelUI>();
            SetSerialized(ui, "panel", panel.gameObject);
            SetSerialized(ui, "headerText", header);
            SetSerialized(ui, "itemsText", items);
            SetSerialized(ui, "totalText", total);
            SetSerialized(ui, "paymentText", payment);
            SetSerialized(ui, "primaryButton", button);
            SetSerialized(ui, "primaryButtonLabel", buttonLabel);
            SetSerialized(ui, "waitingBanner", banner.gameObject);
            SetSerialized(ui, "waitingBannerText", bannerText);

            var prefab = PrefabUtility.SaveAsPrefabAsset(hud, StoreHudPath);
            Object.DestroyImmediate(hud);
            return prefab;
        }

        static RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color, Sprite sprite)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return rt;
        }

        static Text Label(string name, Transform parent, Font font, int size, TextAnchor align, Color color)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(16f, 0f);
            rt.offsetMax = new Vector2(-16f, 0f);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>A full-width text row at a fixed distance from the panel's top.</summary>
        static Text Row(RectTransform panel, string name, Font font, int size, float top, float height, TextAnchor align, Color color)
        {
            var t = Label(name, panel, font, size, align, color);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(24f, -top - height);
            rt.offsetMax = new Vector2(-24f, -top);
            return t;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
