using BusinessEmpire.Alerts;
using BusinessEmpire.Business;
using BusinessEmpire.CCTV;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static BusinessEmpire.EditorTools.GreyboxUtility;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// M8: Tools > Greybox > Setup M8 CCTV, Alerts and Security (also part of Build M2).
    /// - Five CCTV cameras: entrance, cash counter, shop floor, storage room, back alley
    /// - Game systems: AlertCenter, StoreAlertMonitor, CCTVManager
    /// - Security Guard role (via the M5 staff setup) and the guard's post by the entrance
    /// Safe to run again.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class SecurityBuilder
    {
        [MenuItem("Tools/Greybox/Setup M8 CCTV, Alerts and Security")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            var store = Object.FindAnyObjectByType<Store>();
            if (store == null) { Debug.LogError("[M8] Open the grocery store scene first."); return; }

            // Staff roles (adds the Security Guard) and the guard post
            EmployeesBuilder.SetupInActiveScene();
            EnsurePoint(store, StorePointType.SecurityPost, "Point_SecurityPost", new Vector3(2.0f, 0f, 1.0f), 270f);

            // Cameras
            var old = store.transform.Find("CCTV");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = Group("CCTV", store.transform).transform;
            var housing = Material("M_Greybox_Dark", Dark);
            var lens = Material("M_Greybox_CameraLens", new Color(0.1f, 0.12f, 0.2f));
            AddCamera(group, 0, "Entrance",     new Vector3(5.0f, 3.1f, 0.4f),  new Vector3(-1f, 0.8f, 3f), housing, lens);
            AddCamera(group, 1, "Cash counter", new Vector3(1.0f, 3.1f, 5.6f),  new Vector3(4.5f, 0.8f, 2.5f), housing, lens);
            AddCamera(group, 2, "Shop floor",   new Vector3(-7.0f, 3.1f, 13.4f), new Vector3(1f, 0.5f, 6f), housing, lens);
            AddCamera(group, 3, "Storage room", new Vector3(7.0f, 3.1f, 14.6f), new Vector3(2f, 0.5f, 18f), housing, lens);
            AddCamera(group, 4, "Back alley",   new Vector3(0.5f, 3.4f, 19.5f), new Vector3(8f, 0.5f, 22.5f), housing, lens);

            // Systems
            var systems = GameObject.Find("GameSystems") ?? new GameObject("GameSystems");
            if (systems.GetComponent<AlertCenter>() == null) systems.AddComponent<AlertCenter>();
            if (systems.GetComponent<StoreAlertMonitor>() == null) systems.AddComponent<StoreAlertMonitor>();
            if (systems.GetComponent<CCTVManager>() == null) systems.AddComponent<CCTVManager>();

            EditorSceneManager.MarkSceneDirty(store.gameObject.scene);
            Debug.Log("[M8] CCTV cameras, alerts and security guard set up.");
        }

        internal static void AddCamera(Transform parent, int order, string name, Vector3 position, Vector3 lookAt, Material housing, Material lens)
        {
            var root = new GameObject($"CCTV_{order + 1}_{name.Replace(' ', '_')}");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);

            // Small housing on a short arm (no colliders: the player and the camera rig pass under it)
            var body = Block(root.transform, "Housing", position, new Vector3(0.2f, 0.16f, 0.34f), housing, false);
            body.transform.rotation = root.transform.rotation;
            var glass = Block(root.transform, "Lens", position + root.transform.forward * 0.18f, new Vector3(0.12f, 0.1f, 0.02f), lens, false);
            glass.transform.rotation = root.transform.rotation;
            Block(root.transform, "Arm", position + Vector3.up * 0.15f, new Vector3(0.05f, 0.3f, 0.05f), housing, false);

            var camGO = new GameObject("FeedCamera");
            camGO.transform.SetParent(root.transform, false);
            camGO.transform.localPosition = new Vector3(0f, 0f, 0.22f);
            var cam = camGO.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = 72f;
            cam.farClipPlane = 45f;

            var sc = root.AddComponent<SecurityCamera>();
            SetSerialized(sc, "displayName", name);
            SetSerialized(sc, "feedCamera", cam);
            var so = new SerializedObject(sc);
            so.FindProperty("order").intValue = order;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsurePoint(Store store, StorePointType type, string name, Vector3 position, float yaw)
        {
            foreach (var p in store.GetComponentsInChildren<StorePoint>())
                if (p.Type == type) return;
            var parent = store.transform.Find("Points") ?? store.transform;
            var t = Point(parent, name, position, yaw);
            var sp = t.gameObject.AddComponent<StorePoint>();
            SetSerializedEnum(sp, "type", (int)type);
        }
    }
}
