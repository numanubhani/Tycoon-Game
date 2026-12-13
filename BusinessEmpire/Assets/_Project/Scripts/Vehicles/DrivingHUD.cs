using BusinessEmpire.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.Vehicles
{
    /// <summary>
    /// Touch controls shown only while driving (the left joystick steers):
    /// - Gas pedal (bottom right) and Brake / Reverse pedal next to it
    /// - "Get out" button (top right, under the phone button)
    /// - Speedometer (bottom centre)
    /// Built in code at start-up so the prefab stays tiny; sprites are assigned by the M7 builder.
    /// </summary>
    public class DrivingHUD : MonoBehaviour
    {
        [SerializeField] Sprite roundedSprite;
        [SerializeField] Sprite knobSprite;

        GameObject root;
        HoldButton gas, brake;
        Text speedText;
        CarController car;
        Font font;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            root = new GameObject("Controls", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Stretch((RectTransform)root.transform);

            gas = Pedal("Gas", "GAS", new Vector2(-170f, 220f), new Vector2(230f, 320f), new Color(0.25f, 0.7f, 0.35f, 0.85f));
            brake = Pedal("Brake", "BRAKE\nreverse", new Vector2(-430f, 180f), new Vector2(220f, 240f), new Color(0.8f, 0.3f, 0.3f, 0.85f));

            var exit = MakeImage("GetOut", root.transform, roundedSprite, new Color(0.36f, 0.56f, 0.86f, 0.95f));
            Place(exit.rectTransform, new Vector2(1f, 1f), new Vector2(-115f, -160f), new Vector2(180f, 80f));
            var exitButton = exit.gameObject.AddComponent<Button>();
            exitButton.onClick.AddListener(() => { if (car != null) car.Exit(); });
            Label(exit.transform, "Get out", 32);

            var speedBg = MakeImage("Speed", root.transform, roundedSprite, new Color(0f, 0f, 0f, 0.5f));
            speedBg.raycastTarget = false;
            Place(speedBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(260f, 80f));
            speedText = Label(speedBg.transform, "0 km/h", 38);

            root.SetActive(false);
            CarController.DrivingChanged += OnDrivingChanged;
        }

        void OnDestroy() => CarController.DrivingChanged -= OnDrivingChanged;

        void OnDrivingChanged(CarController driven)
        {
            car = driven;
            root.SetActive(driven != null);
        }

        void Update()
        {
            if (car == null) return;
            car.PedalGas = gas.IsHeld ? 1f : 0f;
            car.PedalBrake = brake.IsHeld ? 1f : 0f;
            speedText.text = $"{car.SpeedKmh:0} km/h{(car.Speed < -0.1f ? "  R" : string.Empty)}";
        }

        // ---------------- building ----------------

        HoldButton Pedal(string name, string label, Vector2 pos, Vector2 size, Color color)
        {
            var img = MakeImage(name, root.transform, roundedSprite, color);
            Place(img.rectTransform, new Vector2(1f, 0f), pos, size);
            Label(img.transform, label, 34).fontStyle = FontStyle.Bold;
            return img.gameObject.AddComponent<HoldButton>();
        }

        static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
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
