using BusinessEmpire.Player;
using BusinessEmpire.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Wires the M1 player into the open scene: Tools > Greybox > Setup M1 Player and HUD.
    /// - Adds input, movement, carry and interaction components to "Player"
    /// - Adds the third-person camera to "Main Camera"
    /// - Makes GB_ProductBox_30cm a PickupItem
    /// - Creates/places the mobile HUD prefab (joystick, look area, interact button, FPS)
    /// Safe to run again.
    /// </summary>
    public static class PlayerRigBuilder
    {
        const string PlayerLayerName = "Player";
        const string HudPrefabPath   = "Assets/_Project/Prefabs/UI/UI_MobileHUD.prefab";
        const string BoxPrefabPath   = "Assets/_Project/Prefabs/Greybox/GB_ProductBox_30cm.prefab";

        [MenuItem("Tools/Greybox/Setup M1 Player and HUD")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            int playerLayer = EnsureLayer(PlayerLayerName);

            MakeBoxPickup();

            // ---- Player ----
            var player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("[Rig] No 'Player' object in the scene. Build the test room first.");
                return;
            }
            SetLayerRecursive(player, playerLayer);
            var reader = GetOrAdd<PlayerInputReader>(player);
            var motor  = GetOrAdd<PlayerMotor>(player);
            var carry  = GetOrAdd<PlayerCarry>(player);
            var interactor = GetOrAdd<PlayerInteractor>(player);

            var hold = player.transform.Find("HoldPoint");
            if (hold == null)
            {
                hold = new GameObject("HoldPoint").transform;
                hold.SetParent(player.transform, false);
                hold.localPosition = new Vector3(0f, 1.0f, 0.55f);
            }
            SetRef(carry, "holdPoint", hold);
            SetRef(motor, "input", reader);
            SetRef(interactor, "input", reader);
            SetMask(interactor, "mask", ~(1 << playerLayer));

            // ---- Camera ----
            var cam = Camera.main != null ? Camera.main.gameObject : GameObject.Find("Main Camera");
            if (cam != null)
            {
                cam.GetComponent<Camera>().nearClipPlane = 0.1f; // fewer clipped shelves when the camera is pushed in
                var tpc = GetOrAdd<ThirdPersonCamera>(cam);
                SetRef(tpc, "target", player.transform);
                SetRef(tpc, "input", reader);
                SetMask(tpc, "collisionMask", ~(1 << playerLayer));
                SetRef(motor, "cameraTransform", cam.transform);
                cam.transform.position = player.transform.position + new Vector3(0f, 2.6f, -3.9f);
                cam.transform.LookAt(player.transform.position + Vector3.up * 1.6f);
            }

            // ---- Pickups must not be static (static objects can't move) ----
            foreach (var item in Object.FindObjectsByType<PickupItem>(FindObjectsInactive.Include))
                foreach (var t in item.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            // ---- HUD ----
            if (Object.FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            if (Object.FindAnyObjectByType<InteractButtonUI>() == null)
            {
                var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath) ?? CreateHudPrefab();
                PrefabUtility.InstantiatePrefab(hudPrefab);
            }

            EditorSceneManager.MarkSceneDirty(player.scene);
            Debug.Log("[Rig] M1 player, camera and HUD set up.");
        }

        // ------------------------------------------------------------------

        static void MakeBoxPickup()
        {
            var root = PrefabUtility.LoadPrefabContents(BoxPrefabPath);
            if (root == null) return;
            if (root.GetComponent<PickupItem>() == null)
            {
                root.AddComponent<PickupItem>();
                PrefabUtility.SaveAsPrefabAsset(root, BoxPrefabPath);
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        static GameObject CreateHudPrefab()
        {
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var hud = new GameObject("UI_MobileHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; // landscape: scale by height

            // Look area: right 60% of the screen, invisible
            var look = NewUI("TouchLookArea", hud.transform);
            Stretch(look, new Vector2(0.4f, 0f), Vector2.one);
            var lookImage = look.gameObject.AddComponent<Image>();
            lookImage.color = new Color(0f, 0f, 0f, 0f);
            look.gameObject.AddComponent<TouchLookArea>();

            // Joystick: bottom-left
            var stickBase = NewUI("Joystick", hud.transform);
            Anchor(stickBase, Vector2.zero, new Vector2(310f, 310f), new Vector2(400f, 400f));
            stickBase.gameObject.AddComponent<JoystickSizer>();
            var baseImage = stickBase.gameObject.AddComponent<Image>();
            baseImage.sprite = knob;
            baseImage.color = new Color(1f, 1f, 1f, 0.25f);
            baseImage.raycastTarget = false;

            var handle = NewUI("Handle", stickBase);
            Anchor(handle, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 200f));
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = knob;
            handleImage.color = new Color(1f, 1f, 1f, 0.65f);
            var stick = handle.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 150f;

            // Interact button: bottom-right, hidden until there is something to do
            var interactRoot = NewUI("InteractButton", hud.transform);
            Anchor(interactRoot, new Vector2(1f, 0f), new Vector2(-240f, 240f), new Vector2(220f, 220f));
            var buttonRect = NewUI("Button", interactRoot);
            Stretch(buttonRect, Vector2.zero, Vector2.one);
            var buttonImage = buttonRect.gameObject.AddComponent<Image>();
            buttonImage.sprite = knob;
            buttonImage.color = new Color(0.36f, 0.56f, 0.86f, 0.9f);
            var button = buttonRect.gameObject.AddComponent<Button>();
            var labelRect = NewUI("Label", buttonRect);
            Stretch(labelRect, Vector2.zero, Vector2.one);
            var label = labelRect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = 38;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.text = "Pick up";
            label.raycastTarget = false;
            var interactUI = interactRoot.gameObject.AddComponent<InteractButtonUI>();
            SetRef(interactUI, "button", button);
            SetRef(interactUI, "label", label);

            // FPS counter: top-left
            var fpsRect = NewUI("FpsCounter", hud.transform);
            Anchor(fpsRect, new Vector2(0f, 1f), new Vector2(150f, -45f), new Vector2(260f, 60f));
            var fpsText = fpsRect.gameObject.AddComponent<Text>();
            fpsText.font = font;
            fpsText.fontSize = 34;
            fpsText.alignment = TextAnchor.MiddleLeft;
            fpsText.color = Color.green;
            fpsText.text = "-- FPS";
            fpsText.raycastTarget = false;
            var fps = fpsRect.gameObject.AddComponent<FpsCounter>();
            SetRef(fps, "label", fpsText);

            var prefab = PrefabUtility.SaveAsPrefabAsset(hud, HudPrefabPath);
            Object.DestroyImmediate(hud);
            return prefab;
        }

        // ---- helpers ----

        static RectTransform NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        static T GetOrAdd<T>(GameObject go) where T : Component =>
            go.GetComponent<T>() != null ? go.GetComponent<T>() : go.AddComponent<T>();

        static void SetRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            if (p == null) { Debug.LogWarning($"[Rig] {target.GetType().Name}.{property} not found"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetMask(Object target, string property, int mask)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            if (p == null) return;
            p.intValue = mask;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetLayerRecursive(GameObject root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < 32; i++)
            {
                var slot = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(slot.stringValue)) continue;
                slot.stringValue = name;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            Debug.LogError("[Rig] No free layer slot for " + name);
            return 0;
        }
    }
}
