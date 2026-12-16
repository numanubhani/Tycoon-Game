using BusinessEmpire.Player;
using BusinessEmpire.Restaurants;
using BusinessEmpire.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.CCTV
{
    /// <summary>
    /// The LED screen on the office wall: while you are in the office it shows the store's
    /// security cameras, switching camera every few seconds (CAM 2 · Shop floor  ● REC).
    /// Uses the same single CCTV feed as the phone app, so it costs one small camera render
    /// and only while someone is in the office. If the phone's CCTV app is open, the screen
    /// simply shows whatever the phone is watching.
    /// </summary>
    public class OfficeCctvScreen : MonoBehaviour
    {
        [SerializeField] Renderer screen;
        [SerializeField] Vector3 roomMin = new Vector3(-7.5f, -1f, 14.2f);
        [SerializeField] Vector3 roomMax = new Vector3(-2.1f, 4f, 19f);
        [SerializeField] float cycleSeconds = 5f;

        CCTVManager cctv;
        Transform player;
        RestaurantBusiness restaurant;
        Material mat;
        Text label;
        SecurityCamera mine;      // the camera this screen switched to (null = not driving the feed)
        float timer, checkTimer;
        int index = -1;

        void Start()
        {
            cctv = FindAnyObjectByType<CCTVManager>();
            var interactor = FindAnyObjectByType<PlayerInteractor>();
            if (interactor != null) player = interactor.transform;
            restaurant = FindAnyObjectByType<RestaurantBusiness>();
            if (screen != null) mat = screen.material; // own instance
            BuildLabel();
            ShowOff();
        }

        void BuildLabel()
        {
            var go = new GameObject("ScreenLabel", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.localPosition = new Vector3(0f, 0f, -0.034f);   // just in front of the screen face
            rt.localRotation = Quaternion.identity;
            rt.sizeDelta = new Vector2(1500f, 840f);
            rt.localScale = Vector3.one * 0.001f;
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(rt, false);
            var tr = t.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(30f, 20f); tr.offsetMax = new Vector2(-30f, -20f);
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 56;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.UpperLeft;
            t.color = Color.white;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            go.AddComponent<Shadow>();
            label = t;
        }

        void Update()
        {
            checkTimer -= Time.unscaledDeltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.25f;
            if (cctv == null || mat == null) return;

            bool inside = player != null && CarController.Driven == null && InRoom(player.position);
            if (!inside)
            {
                if (mine != null && cctv.Watched == mine) cctv.StopWatching();
                mine = null;
                ShowOff();
                return;
            }

            bool someoneElseWatching = cctv.IsWatching && cctv.Watched != mine;
            if (!someoneElseWatching)
            {
                timer -= 0.25f;
                if (mine == null || !cctv.IsWatching || timer <= 0f) NextCamera();
            }
            else mine = null; // the phone's CCTV app is in charge - just mirror it

            if (!cctv.IsWatching) { ShowOff(); return; }
            mat.SetTexture("_BaseMap", cctv.Feed);
            mat.SetColor("_BaseColor", Color.white);
            var cam = cctv.Watched;
            label.text = $"CAM {cctv.WatchedIndex + 1}  ·  {cam.DisplayName}\n<size=40><color=#FF5050>● REC</color></size>";
        }

        void NextCamera()
        {
            var cams = cctv.Cameras;
            if (cams.Count == 0) return;
            bool ownsRestaurant = restaurant != null && restaurant.Owned;
            for (int tries = 0; tries < cams.Count; tries++)
            {
                index = (index + 1) % cams.Count;
                var c = cams[index];
                bool restaurantCam = c.GetComponentInParent<RestaurantBusiness>(true) != null;
                if (restaurantCam && !ownsRestaurant) continue;
                cctv.Watch(c);
                mine = c;
                timer = cycleSeconds;
                return;
            }
        }

        bool InRoom(Vector3 p) =>
            p.x >= roomMin.x && p.x <= roomMax.x && p.z >= roomMin.z && p.z <= roomMax.z;

        void ShowOff()
        {
            if (mat != null)
            {
                mat.SetTexture("_BaseMap", null);
                mat.SetColor("_BaseColor", new Color(0.02f, 0.03f, 0.05f));
            }
            if (label != null) label.text = string.Empty;
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }
}
