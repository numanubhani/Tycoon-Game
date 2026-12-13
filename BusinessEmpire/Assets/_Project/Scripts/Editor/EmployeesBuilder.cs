using BusinessEmpire.Business;
using BusinessEmpire.Employees;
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
    /// Adds M5 (employees) to the open store scene: Tools > Greybox > Setup M5 Employees.
    /// - One role asset per job (Data/EmployeeRoles): pay, max per store, uniform colour
    /// - Employee prefab (NavMeshAgent + uniform + name tag + hold point)
    /// - Spill prefab + CleanlinessManager, StaffRoster on the store
    /// - Assistant post near the entrance, Staff tab on the phone
    /// Safe to run again.
    /// </summary>
    public static class EmployeesBuilder
    {
        const string RoleDir      = "Assets/_Project/Data/EmployeeRoles";
        const string EmployeePath = "Assets/_Project/Prefabs/Characters/CH_Employee_Greybox.prefab";
        const string DirtPath     = "Assets/_Project/Prefabs/Props/GB_DirtSpot.prefab";
        const string PhonePath    = "Assets/_Project/Prefabs/UI/UI_Phone.prefab";

        [MenuItem("Tools/Greybox/Setup M5 Employees")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            var store = Object.FindAnyObjectByType<Store>();
            if (store == null) { Debug.LogError("[M5] Open the grocery store scene first."); return; }

            // Salaries and one-time hiring fees (cents) - sized for a small starting store
            var roles = new[]
            {
                Role(EmployeeRole.Cashier, "Cashier", "Works the till: scans items and takes cash, card and phone payments.", 1800, 1000, 1, new Color(0.2f, 0.75f, 0.7f)),
                Role(EmployeeRole.CustomerAssistant, "Customer Assistant", "Tells customers where to find products.", 1500, 800, 1, new Color(0.75f, 0.85f, 0.25f)),
                Role(EmployeeRole.Loader, "Loader", "Unloads the supplier truck and stacks the cases in the storage room.", 1400, 800, 1, new Color(0.6f, 0.45f, 0.3f)),
                Role(EmployeeRole.ShelfStocker, "Shelf Stocker", "Carries stock boxes from storage and refills empty shelves.", 1500, 800, 2, new Color(0.95f, 0.55f, 0.2f)),
                Role(EmployeeRole.Cleaner, "Cleaner", "Cleans spills; a clean store attracts more customers.", 1200, 600, 2, new Color(0.45f, 0.75f, 0.95f)),
                Role(EmployeeRole.StoreManager, "Store Manager", "Works from the office and reorders stock that runs low.", 3000, 2000, 1, new Color(0.3f, 0.35f, 0.7f)),
            };

            var employeePrefab = CreateEmployeePrefab();
            var dirtPrefab = CreateDirtPrefab();

            var roster = store.GetComponent<StaffRoster>();
            if (roster == null) roster = store.gameObject.AddComponent<StaffRoster>();
            var so = new SerializedObject(roster);
            var list = so.FindProperty("roles");
            list.arraySize = roles.Length;
            for (int i = 0; i < roles.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = roles[i];
            so.FindProperty("workerPrefab").objectReferenceValue = employeePrefab.GetComponent<EmployeeLook>();
            so.ApplyModifiedPropertiesWithoutUndo();

            var cleanliness = store.GetComponent<CleanlinessManager>();
            if (cleanliness == null) cleanliness = store.gameObject.AddComponent<CleanlinessManager>();
            SetSerialized(cleanliness, "dirtPrefab", dirtPrefab.GetComponent<DirtSpot>());

            EnsureAssistantPost(store);
            AddStaffTabToPhone();

            EditorSceneManager.MarkSceneDirty(store.gameObject.scene);
            Debug.Log("[M5] Employees, cleanliness and Staff app set up.");
        }

        static EmployeeRoleDefinition Role(EmployeeRole role, string name, string description, long salaryCents, long hiringFeeCents, int max, Color color)
        {
            EnsureFolder(RoleDir);
            string path = $"{RoleDir}/Role_{role}.asset";
            var def = AssetDatabase.LoadAssetAtPath<EmployeeRoleDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<EmployeeRoleDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            var so = new SerializedObject(def);
            so.FindProperty("role").enumValueIndex = (int)role;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("description").stringValue = description;
            so.FindProperty("baseDailySalaryCents").longValue = salaryCents;
            so.FindProperty("hiringFeeCents").longValue = hiringFeeCents;
            so.FindProperty("maxPerStore").intValue = max;
            so.FindProperty("uniformColor").colorValue = color;
            so.ApplyModifiedPropertiesWithoutUndo();
            return def;
        }

        static GameObject CreateEmployeePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(EmployeePath);
            if (existing != null) return existing;

            var mat = Material("M_Greybox_Employee", new Color(0.9f, 0.9f, 0.9f));
            var root = new GameObject("CH_Employee_Greybox");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 1.8f;
            agent.speed = 1.3f;
            agent.angularSpeed = 540f;
            agent.acceleration = 8f;
            agent.stoppingDistance = 0.1f;
            agent.avoidancePriority = 20; // staff get right of way over shoppers

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.62f, 0.9f, 0.62f);
            body.GetComponent<Renderer>().sharedMaterial = mat;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "FacingMarker";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.5f, 0.32f);
            nose.transform.localScale = new Vector3(0.18f, 0.08f, 0.18f);
            nose.GetComponent<Renderer>().sharedMaterial = mat;

            var hold = new GameObject("HoldPoint").transform;
            hold.SetParent(root.transform, false);
            hold.localPosition = new Vector3(0f, 1.0f, 0.45f);

            var look = root.AddComponent<EmployeeLook>();
            SetSerialized(look, "body", body.GetComponent<Renderer>());
            SetSerialized(look, "holdPoint", hold);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, EmployeePath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject CreateDirtPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(DirtPath);
            if (existing != null) return existing;
            EnsureFolder("Assets/_Project/Prefabs/Props");

            var mat = Material("M_Greybox_Dirt", new Color(0.38f, 0.27f, 0.16f));
            var root = new GameObject("GB_DirtSpot");
            var spill = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spill.name = "Spill";
            Object.DestroyImmediate(spill.GetComponent<Collider>());
            spill.transform.SetParent(root.transform, false);
            spill.transform.localPosition = new Vector3(0f, 0.006f, 0f);
            spill.transform.localScale = new Vector3(0.8f, 0.004f, 0.55f);
            spill.GetComponent<Renderer>().sharedMaterial = mat;

            // Trigger so the player's interact probe finds it without blocking anyone
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(0.8f, 0.3f, 0.8f);
            trigger.center = new Vector3(0f, 0.15f, 0f);
            root.AddComponent<DirtSpot>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, DirtPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void EnsureAssistantPost(Store store)
        {
            foreach (var p in store.GetComponentsInChildren<StorePoint>())
                if (p.Type == StorePointType.AssistantPost) return;
            var parent = store.transform.Find("Points") ?? store.transform;
            var t = Point(parent, "Point_AssistantPost", new Vector3(-1.0f, 0f, 4.4f), 180f);
            var sp = t.gameObject.AddComponent<StorePoint>();
            SetSerializedEnum(sp, "type", (int)StorePointType.AssistantPost);
        }

        static void AddStaffTabToPhone()
        {
            var root = PrefabUtility.LoadPrefabContents(PhonePath);
            if (root == null) return;
            var ui = root.GetComponent<PhoneUI>();
            var tabs = root.transform.Find("Window/Tabs");
            if (ui != null && tabs != null && tabs.Find("StaffTab") == null)
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                var staffTab = InventoryEconomyBuilder.MakeButton(tabs, "StaffTab", "Staff", font, sprite, 30);
                SetSerialized(ui, "staffTab", staffTab);
                PrefabUtility.SaveAsPrefabAsset(root, PhonePath);
            }
            PrefabUtility.UnloadPrefabContents(root);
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
