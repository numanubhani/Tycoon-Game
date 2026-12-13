using BusinessEmpire.Core;
using BusinessEmpire.Inventory;
using BusinessEmpire.Missions;
using BusinessEmpire.SaveSystem;
using BusinessEmpire.Suppliers;
using BusinessEmpire.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using static BusinessEmpire.EditorTools.GreyboxUtility;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Adds M6 (the daily loop) to the open store scene: Tools > Greybox > Setup M6 Day Loop.
    /// - GameSystems: clock, day/night sun, first-day guide, missions, save manager, day flow
    /// - Delivery truck prefab (parks in the back alley)
    /// - New stores start empty (no free stock)
    /// - UI_GameFlow prefab: clock, guide/missions panel, Open button, day summary, start menu
    /// Safe to run again.
    /// </summary>
    public static class GameFlowBuilder
    {
        const string TruckPath = "Assets/_Project/Prefabs/Vehicles/GB_DeliveryTruck.prefab";
        const string HudPath   = "Assets/_Project/Prefabs/UI/UI_GameFlow.prefab";

        [MenuItem("Tools/Greybox/Setup M6 Day Loop")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            var inventory = Object.FindAnyObjectByType<StoreInventory>();
            var supplier = Object.FindAnyObjectByType<SupplierOrderService>();
            if (inventory == null || supplier == null) { Debug.LogError("[M6] Needs the store with M4 set up."); return; }

            // New stores start with empty shelves and no free boxes
            var so = new SerializedObject(inventory);
            so.FindProperty("startShelfFill").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (var box in Object.FindObjectsByType<StockBox>(FindObjectsInactive.Include))
                Object.DestroyImmediate(box.gameObject);

            // Truck
            SetSerialized(supplier, "truckPrefab", CreateTruckPrefab().GetComponent<DeliveryTruck>());

            // Game systems
            var systems = GameObject.Find("GameSystems") ?? new GameObject("GameSystems");
            GetOrAdd<GameClock>(systems);
            var lighting = GetOrAdd<DayNightLighting>(systems);
            var sun = GameObject.Find("Directional Light");
            if (sun != null) SetSerialized(lighting, "sun", sun.GetComponent<Light>());
            GetOrAdd<GuideManager>(systems);
            GetOrAdd<MissionManager>(systems);
            GetOrAdd<SaveManager>(systems);
            GetOrAdd<DayFlowController>(systems);

            if (Object.FindAnyObjectByType<GameFlowHUD>(FindObjectsInactive.Include) == null)
            {
                var hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath) ?? CreateHudPrefab();
                PrefabUtility.InstantiatePrefab(hud);
            }

            EditorSceneManager.MarkSceneDirty(supplier.gameObject.scene);
            Debug.Log("[M6] Day loop, guide, missions, save/load and delivery truck set up.");
        }

        // ------------------------------------------------------------------ truck

        static GameObject CreateTruckPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(TruckPath);
            if (existing != null) return existing;
            EnsureFolder("Assets/_Project/Prefabs/Vehicles");

            var paint = Material("M_Greybox_Truck", new Color(0.88f, 0.88f, 0.84f));
            var dark = Material("M_Greybox_Dark", Dark);
            var root = new GameObject("GB_DeliveryTruck");

            // Length along X, cab at +X. Bed top is 1.0 m high.
            Block(root.transform, "Bed", new Vector3(-0.8f, 0.5f, 0f), new Vector3(4.4f, 1.0f, 2.2f), paint);
            Block(root.transform, "Cab", new Vector3(2.25f, 1.15f, 0f), new Vector3(1.5f, 2.3f, 2.2f), paint);
            Block(root.transform, "Windscreen", new Vector3(3.0f, 1.6f, 0f), new Vector3(0.02f, 0.7f, 1.9f), dark, false);
            foreach (var x in new[] { -2.2f, 1.9f })
                foreach (var z in new[] { -1.1f, 1.1f })
                {
                    var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name = "Wheel";
                    Object.DestroyImmediate(wheel.GetComponent<Collider>());
                    wheel.transform.SetParent(root.transform, false);
                    wheel.transform.localPosition = new Vector3(x, 0.4f, z);
                    wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    wheel.transform.localScale = new Vector3(0.8f, 0.12f, 0.8f);
                    wheel.GetComponent<Renderer>().sharedMaterial = dark;
                }

            // Rear corner of the bed on the store side (-Z): boxes are laid out from here
            var bedOrigin = new GameObject("BedOrigin").transform;
            bedOrigin.SetParent(root.transform, false);
            bedOrigin.localPosition = new Vector3(-3.0f, 1.0f, -1.1f);

            // Agents walk around the parked truck
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(6.0f, 2.6f, 2.2f);
            obstacle.center = new Vector3(0f, 1.3f, 0f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            var truck = root.AddComponent<DeliveryTruck>();
            SetSerialized(truck, "bedOrigin", bedOrigin);
            var tso = new SerializedObject(truck);
            tso.FindProperty("columns").intValue = 2;   // two rows across: reachable from the store side
            tso.FindProperty("rows").intValue = 7;
            tso.FindProperty("layers").intValue = 3;
            tso.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, TruckPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ HUD

        static GameObject CreateHudPrefab()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject("UI_GameFlow", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25; // above the phone; the start menu covers everything
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            // Clock (top-left, under the FPS counter)
            var clock = TextAt(root.transform, "Clock", font, 32, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -75f), new Vector2(760f, 50f));
            clock.fontStyle = FontStyle.Bold;

            // Guide / missions panel
            var panel = PanelAt(root.transform, "MissionPanel", sprite, new Color(0f, 0f, 0f, 0.55f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -130f), new Vector2(640f, 320f));
            panel.GetComponent<Image>().raycastTarget = false;
            var title = TextAt(panel, "Title", font, 28, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.4f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(604f, 44f));
            title.fontStyle = FontStyle.Bold;
            var body = TextAt(panel, "Body", font, 24, TextAnchor.UpperLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -60f), new Vector2(604f, 250f));

            // Open the store
            var open = ButtonAt(root.transform, "OpenStoreButton", "Open the store", font, sprite, new Color(0.25f, 0.7f, 0.35f),
                new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(400f, 96f), 36);

            // Day summary
            var summary = PanelAt(root.transform, "DaySummary", sprite, new Color(0.06f, 0.07f, 0.1f, 0.97f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1150f, 900f));
            var summaryText = TextAt(summary, "Text", font, 30, TextAnchor.UpperLeft, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1060f, 700f));
            var sleep = ButtonAt(summary, "SleepButton", "Sleep  (start the next day)", font, sprite, new Color(0.36f, 0.56f, 0.86f),
                new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(560f, 100f), 36);

            // Start menu
            var menu = PanelAt(root.transform, "StartMenu", sprite, new Color(0.05f, 0.06f, 0.09f, 0.98f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var mt = TextAt(menu, "Title", font, 92, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1400f, 120f));
            mt.fontStyle = FontStyle.Bold;
            mt.text = "Business Empire";
            var sub = TextAt(menu, "Subtitle", font, 44, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(1400f, 70f));
            sub.text = "Rise of a Tycoon";
            var cont = ButtonAt(menu, "ContinueButton", "Continue", font, sprite, new Color(0.25f, 0.7f, 0.35f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(600f, 120f), 40);
            var newGame = ButtonAt(menu, "NewGameButton", "New Game", font, sprite, new Color(0.36f, 0.56f, 0.86f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(600f, 120f), 40);

            var hud = root.AddComponent<GameFlowHUD>();
            SetSerialized(hud, "clockText", clock);
            SetSerialized(hud, "missionTitle", title);
            SetSerialized(hud, "missionBody", body);
            SetSerialized(hud, "openButton", open);
            SetSerialized(hud, "summaryPanel", summary.gameObject);
            SetSerialized(hud, "summaryText", summaryText);
            SetSerialized(hud, "sleepButton", sleep);
            SetSerialized(hud, "startMenu", menu.gameObject);
            SetSerialized(hud, "continueButton", cont);
            SetSerialized(hud, "continueLabel", cont.GetComponentInChildren<Text>());
            SetSerialized(hud, "newGameButton", newGame);
            SetSerialized(hud, "newGameLabel", newGame.GetComponentInChildren<Text>());
            summary.gameObject.SetActive(false);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, HudPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static RectTransform PanelAt(Transform parent, string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin == anchorMax ? anchorMin : new Vector2(0.5f, 0.5f);
            if (anchorMin == anchorMax) { rt.anchoredPosition = pos; rt.sizeDelta = size; }
            else { rt.offsetMin = rt.offsetMax = Vector2.zero; }
            var img = rt.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return rt;
        }

        static Text TextAt(Transform parent, string name, Font font, int size, TextAnchor align, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
        {
            var rt = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var t = rt.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static Button ButtonAt(Transform parent, string name, string label, Font font, Sprite sprite, Color color, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize)
        {
            var button = InventoryEconomyBuilder.MakeButton(parent, name, label, font, sprite, fontSize);
            button.image.color = color;
            var rt = (RectTransform)button.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return button;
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
