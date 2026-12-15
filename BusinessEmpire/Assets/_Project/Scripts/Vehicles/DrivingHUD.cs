using BusinessEmpire.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.Vehicles
{
    /// <summary>
    /// Touch controls shown only while driving, kept small so the road stays visible:
    /// - Steering: the left joystick, or an on-screen steering wheel (Phone > Settings > Car steering)
    /// - Gas and Brake / Reverse pedals (bottom right), "Get out" (top right), speedometer (bottom centre)
    /// Built in code at start-up so the prefab stays tiny; sprites are assigned by the M7 builder.
    /// </summary>
    public class DrivingHUD : MonoBehaviour
    {
        /// <summary>PlayerPrefs key: 0 = joystick steering, 1 = steering wheel.</summary>
        public const string SteeringKey = "Settings.CarSteering";
        public static bool UseWheel => PlayerPrefs.GetInt(SteeringKey, 0) == 1;

        [SerializeField] Sprite roundedSprite;
        [SerializeField] Sprite knobSprite;

        GameObject root;
        HoldButton gas, brake;
        Text speedText;
        SteeringWheel wheel;
        GameObject joystick;
        CarController car;
        Font font;
        float settingsTimer;
        bool wheelShown;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            root = new GameObject("Controls", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Stretch((RectTransform)root.transform);

            gas = Pedal("Gas", "GAS", new Vector2(-120f, 150f), new Vector2(150f, 210f), new Color(0.25f, 0.7f, 0.35f, 0.8f));
            brake = Pedal("Brake", "BRAKE", new Vector2(-290f, 125f), new Vector2(140f, 150f), new Color(0.8f, 0.3f, 0.3f, 0.8f));

            var exit = MakeImage("GetOut", root.transform, roundedSprite, new Color(0.36f, 0.56f, 0.86f, 0.9f));
            Place(exit.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -140f), new Vector2(150f, 62f));
            exit.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (car != null) car.Exit(); });
            Label(exit.transform, "Get out", 26);

            var speedBg = MakeImage("Speed", root.transform, roundedSprite, new Color(0f, 0f, 0f, 0.4f));
            speedBg.raycastTarget = false;
            Place(speedBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(190f, 56f));
            speedText = Label(speedBg.transform, "0 km/h", 30);

            // Steering wheel (bottom left, where the joystick is)
            var w = MakeImage("SteeringWheel", root.transform, knobSprite, new Color(0.12f, 0.12f, 0.14f, 0.75f));
            Place(w.rectTransform, new Vector2(0f, 0f), new Vector2(240f, 230f), new Vector2(300f, 300f));
            var inner = MakeImage("Inner", w.transform, knobSprite, new Color(0f, 0f, 0f, 0f));
            inner.raycastTarget = false;
            Place(inner.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 220f));
            foreach (float a in new[] { 90f, 210f, 330f })
            {
                var spoke = MakeImage("Spoke", w.transform, null, new Color(0.75f, 0.75f, 0.78f, 0.85f));
                spoke.raycastTarget = false;
                var rt = spoke.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(135f, 18f);
                rt.localEulerAngles = new Vector3(0f, 0f, a);
            }
            var hub = MakeImage("Hub", w.transform, knobSprite, new Color(0.85f, 0.4f, 0.15f, 0.95f));
            hub.raycastTarget = false;
            Place(hub.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f));
            var top = MakeImage("TopMark", w.transform, null, new Color(0.95f, 0.75f, 0.2f, 1f));
            top.raycastTarget = false;
            Place(top.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(14f, 24f));
            wheel = w.gameObject.AddComponent<SteeringWheel>();
            w.gameObject.SetActive(false);

            root.SetActive(false);
            CarController.DrivingChanged += OnDrivingChanged;
        }

        void Start()
        {
            var sizer = FindAnyObjectByType<JoystickSizer>(FindObjectsInactive.Include);
            if (sizer != null) joystick = sizer.gameObject;
        }

        void OnDestroy() => CarController.DrivingChanged -= OnDrivingChanged;

        void OnDrivingChanged(CarController driven)
        {
            car = driven;
            root.SetActive(driven != null);
            ApplySteeringMode();
        }

        void ApplySteeringMode()
        {
            bool showWheel = car != null && UseWheel;
            wheelShown = showWheel;
            wheel.gameObject.SetActive(showWheel);
            if (joystick != null) joystick.SetActive(!showWheel); // never both on screen
        }

        void Update()
        {
            if (car == null) return;
            settingsTimer -= Time.unscaledDeltaTime;
            if (settingsTimer <= 0f)
            {
                settingsTimer = 0.5f;
                if (UseWheel != wheelShown) ApplySteeringMode();
            }
            car.PedalGas = gas.IsHeld ? 1f : 0f;
            car.PedalBrake = brake.IsHeld ? 1f : 0f;
            car.SteerOverride = wheelShown ? wheel.Value : (float?)null;
            speedText.text = $"{car.SpeedKmh:0} km/h{(car.Speed < -0.1f ? "  R" : string.Empty)}";
        }

        // ---------------- building ----------------

        HoldButton Pedal(string name, string label, Vector2 pos, Vector2 size, Color color)
        {
            var img = MakeImage(name, root.transform, roundedSprite, color);
            Place(img.rectTransform, new Vector2(1f, 0f), pos, size);
            Label(img.transform, label, 26).fontStyle = FontStyle.Bold;
            return img.gameObject.AddComponent<HoldButton>();
        }

        static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            return img;
        }

        Text Label(Transform parent, string text, int size)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
