using System.Collections.Generic;
using BusinessEmpire.Employees;
using BusinessEmpire.Restaurants;
using BusinessEmpire.World;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using static BusinessEmpire.EditorTools.GreyboxUtility;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// M9: Tools > Greybox > Setup M9 Restaurant (also part of Build M2).
    /// Tycoon Burger, a sit-down fast-food restaurant on Main Street, about 90 m west of the grocery store
    /// (built around x -46..-30, then moved by Offset to x -98..-82; z -4..12, front door on Main Street):
    ///   - dining room with 6 tables, billing counter by the entrance, kitchen behind a pass window,
    ///     office, back staff door
    ///   - FOR SALE sign + locked front door until the player buys it ($3,000)
    ///   - menu (8 items) and ingredients (10) as data assets, Chef / Waiter / Restaurant Manager roles
    ///   - diner prefab, travel point (fast travel), two CCTV cameras
    /// Rebakes the NavMesh so guests and staff can walk in. Safe to run again.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class RestaurantBuilder
    {
        const string DataDir = "Assets/_Project/Data/Restaurant";
        const string DinerPath = "Assets/_Project/Prefabs/Characters/CH_Diner_Greybox.prefab";
        const string EmployeePath = "Assets/_Project/Prefabs/Characters/CH_Employee_Greybox.prefab";

        const float X0 = -46f, X1 = -30f, Z0 = -4f, Z1 = 12f, H = 3.5f, T = 0.2f;
        const float PartitionZ = 6f;
        /// <summary>The layout below is drawn next to the store, then the whole restaurant is moved here.</summary>
        static readonly Vector3 Offset = new Vector3(-52f, 0f, 0f);

        static Material wall, floor, wood, dark, patio, red, green, yellow, plate, stove;

        [MenuItem("Tools/Greybox/Setup M9 Restaurant")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            wall   = Material("M_Greybox_RestaurantWall", new Color(0.93f, 0.86f, 0.74f));
            floor  = Material("M_Greybox_RestaurantFloor", new Color(0.62f, 0.3f, 0.25f));
            wood   = Material("M_Greybox_Wood", new Color(0.55f, 0.4f, 0.28f));
            dark   = Material("M_Greybox_Dark", Dark);
            patio  = Material("M_Greybox_Sidewalk", new Color(0.72f, 0.72f, 0.7f));
            red    = Material("M_Greybox_Red", Red);
            green  = Material("M_Greybox_Green", Green);
            yellow = Material("M_Greybox_Food", new Color(0.95f, 0.75f, 0.25f));
            plate  = Material("M_Greybox_White", new Color(0.95f, 0.95f, 0.95f));
            stove  = Material("M_Greybox_Steel", new Color(0.7f, 0.72f, 0.75f));

            var menu = CreateMenuAssets();
            var cashierRole = AssetDatabase.LoadAssetAtPath<EmployeeRoleDefinition>("Assets/_Project/Data/EmployeeRoles/Role_Cashier.asset");
            var roles = new[]
            {
                EmployeesBuilder.Role(EmployeeRole.Chef, "Chef", "Cooks the orders in the kitchen.", 2200, 1500, 2, new Color(0.95f, 0.95f, 0.95f)),
                EmployeesBuilder.Role(EmployeeRole.Waiter, "Waiter", "Takes orders, serves food and clears tables.", 1600, 1000, 3, new Color(0.15f, 0.15f, 0.15f)),
                EmployeesBuilder.Role(EmployeeRole.RestaurantManager, "Restaurant Manager", "Re-orders ingredients from your grocery store.", 2800, 2000, 1, new Color(0.55f, 0.15f, 0.2f)),
                cashierRole,   // same job as in the grocery store: takes payments at the billing counter
            };

            var old = GameObject.Find("Restaurant");
            if (old != null) Object.DestroyImmediate(old);
            var root = Group("Restaurant");

            var structure = Group("Structure", root.transform).transform;
            BuildStructure(structure, out var lockedDoor);
            var tables = Group("Tables", root.transform).transform;
            BuildTables(tables);
            BuildKitchen(Group("Kitchen", root.transform).transform);
            BuildBillingCounter(Group("Billing", root.transform).transform);
            var signs = Group("Signs", root.transform).transform;
            var forSale = BuildForSaleSign(signs);
            var openSign = BuildOpenSign(signs);
            BuildPoints(Group("Points", root.transform).transform);
            MakeStatic(structure.gameObject);
            MakeStatic(tables.gameObject);
            GameObjectUtility.SetStaticEditorFlags(lockedDoor, 0);
            foreach (var t in tables.GetComponentsInChildren<Transform>(true))
                if (t.name == "Food" || t.name == "DirtyPlates") GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            // CCTV
            var cams = Group("CCTV", root.transform).transform;
            var housing = Material("M_Greybox_Dark", Dark);
            var lens = Material("M_Greybox_CameraLens", new Color(0.1f, 0.12f, 0.2f));
            SecurityBuilder.AddCamera(cams, 5, "Restaurant dining", new Vector3(-30.6f, 3.1f, -3.5f), new Vector3(-40f, 0.5f, 3f), housing, lens);
            SecurityBuilder.AddCamera(cams, 6, "Restaurant kitchen", new Vector3(-30.6f, 3.1f, 6.6f), new Vector3(-40f, 0.5f, 11f), housing, lens);

            // Travel point (fast travel + map)
            var tpGO = new GameObject("TravelPoint_Restaurant");
            tpGO.transform.SetParent(root.transform, false);
            tpGO.transform.position = new Vector3(-38f, 0f, 0f);
            var tp = tpGO.AddComponent<TravelPoint>();
            SetSerializedEnum(tp, "destination", (int)TravelDestination.Restaurant);
            SetSerialized(tp, "displayName", "Tycoon Burger");
            SetSerialized(tp, "arriveSpot", Point(tpGO.transform, "ArriveSpot", new Vector3(-35.5f, 0f, -7.5f), 0f));
            SetSerialized(tp, "carSpot", Point(tpGO.transform, "CarSpot", new Vector3(-43f, 0f, -8f), 90f));
            var tso = new SerializedObject(tp);
            tso.FindProperty("arriveRadius").floatValue = 14f;
            tso.ApplyModifiedPropertiesWithoutUndo();

            // Move the finished building to its lot (away from the grocery store)
            root.transform.position = Offset;

            // Components
            var business = root.AddComponent<RestaurantBusiness>();
            root.AddComponent<RestaurantLedger>();
            var roster = root.AddComponent<RestaurantRoster>();
            var spawner = root.AddComponent<DinerSpawner>();
            SetSerialized(business, "menu", menu);
            SetSerialized(business, "lockedDoor", lockedDoor);
            SetSerialized(business, "forSaleSign", forSale);
            SetSerialized(business, "openSign", openSign);
            var rso = new SerializedObject(roster);
            var list = rso.FindProperty("roles");
            list.arraySize = roles.Length;
            for (int i = 0; i < roles.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = roles[i];
            var employee = AssetDatabase.LoadAssetAtPath<GameObject>(EmployeePath);
            rso.FindProperty("workerPrefab").objectReferenceValue = employee != null ? employee.GetComponent<EmployeeLook>() : null;
            rso.ApplyModifiedPropertiesWithoutUndo();
            SetSerialized(spawner, "dinerPrefab", CreateDinerPrefab().GetComponent<Diner>());

            // Walkable: bake with the door open so guests can come in once it is bought.
            lockedDoor.SetActive(false);
            CheckoutLoopBuilder.BakeNavMesh();
            lockedDoor.SetActive(true);

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[M9] Tycoon Burger restaurant set up (for sale, $3,000).");
        }

        // ------------------------------------------------------------------ building

        static void BuildStructure(Transform p, out GameObject lockedDoor)
        {
            BlockMinMax(p, "Patio", new Vector3(X0, -0.2f, -10f), new Vector3(X1, 0.02f, Z0 - T), patio);
            BlockMinMax(p, "BackYard", new Vector3(X0, -0.2f, Z1 + T), new Vector3(X1, 0.02f, 16f), patio);
            BlockMinMax(p, "Floor", new Vector3(X0 - T, -0.2f, Z0 - T), new Vector3(X1 + T, 0.02f, Z1 + T), floor);

            // Front: pillar | window | door (2 m) | window | pillar
            BlockMinMax(p, "Front_L", new Vector3(X0 - T, 0f, Z0 - T), new Vector3(-44.5f, H, Z0), wall);
            BlockMinMax(p, "Front_WindowL_Low", new Vector3(-44.5f, 0f, Z0 - T), new Vector3(-39f, 1f, Z0), wall);
            BlockMinMax(p, "Front_WindowL_High", new Vector3(-44.5f, 2.5f, Z0 - T), new Vector3(-39f, H, Z0), wall);
            InvisibleWall(p, "Front_WindowL_Glass", new Vector3(-44.5f, 1f, Z0 - 0.15f), new Vector3(-39f, 2.5f, Z0 - 0.05f));
            BlockMinMax(p, "Front_Door_Lintel", new Vector3(-39f, 2.1f, Z0 - T), new Vector3(-37f, H, Z0), wall);
            BlockMinMax(p, "Front_WindowR_Low", new Vector3(-37f, 0f, Z0 - T), new Vector3(-31.5f, 1f, Z0), wall);
            BlockMinMax(p, "Front_WindowR_High", new Vector3(-37f, 2.5f, Z0 - T), new Vector3(-31.5f, H, Z0), wall);
            InvisibleWall(p, "Front_WindowR_Glass", new Vector3(-37f, 1f, Z0 - 0.15f), new Vector3(-31.5f, 2.5f, Z0 - 0.05f));
            BlockMinMax(p, "Front_R", new Vector3(-31.5f, 0f, Z0 - T), new Vector3(X1 + T, H, Z0), wall);
            lockedDoor = BlockMinMax(p, "LockedDoor", new Vector3(-39f, 0f, Z0 - 0.16f), new Vector3(-37f, 2.1f, Z0 - 0.04f), red);

            // Sides and back (staff door 1.4 m on the right)
            BlockMinMax(p, "Wall_Left", new Vector3(X0 - T, 0f, Z0), new Vector3(X0, H, Z1 + T), wall);
            BlockMinMax(p, "Wall_Right", new Vector3(X1, 0f, Z0), new Vector3(X1 + T, H, Z1 + T), wall);
            BlockMinMax(p, "Back_L", new Vector3(X0, 0f, Z1), new Vector3(-33.2f, H, Z1 + T), wall);
            BlockMinMax(p, "Back_Door_Lintel", new Vector3(-33.2f, 2.1f, Z1), new Vector3(-31.8f, H, Z1 + T), wall);
            BlockMinMax(p, "Back_R", new Vector3(-31.8f, 0f, Z1), new Vector3(X1, H, Z1 + T), wall);

            // Kitchen partition: staff door (left) and the pass window with its counter (centre)
            float z0 = PartitionZ - 0.1f, z1 = PartitionZ + 0.1f;
            BlockMinMax(p, "Partition_A", new Vector3(X0, 0f, z0), new Vector3(-45.4f, H, z1), wall);
            BlockMinMax(p, "Partition_StaffDoor_Lintel", new Vector3(-45.4f, 2.1f, z0), new Vector3(-44f, H, z1), wall);
            BlockMinMax(p, "Partition_B", new Vector3(-44f, 0f, z0), new Vector3(-39.5f, H, z1), wall);
            BlockMinMax(p, "Pass_Counter", new Vector3(-39.5f, 0f, PartitionZ - 0.25f), new Vector3(-36.5f, 1.05f, PartitionZ + 0.25f), wood);
            BlockMinMax(p, "Pass_Lintel", new Vector3(-39.5f, 2.1f, z0), new Vector3(-36.5f, H, z1), wall);
            BlockMinMax(p, "Partition_C", new Vector3(-36.5f, 0f, z0), new Vector3(X1, H, z1), wall);
        }

        static void BuildTables(Transform p)
        {
            float[] xs = { -43.5f, -40.5f, -35.5f };   // the right side is the billing counter
            float[] zs = { -0.5f, 3.0f };
            int n = 0;
            foreach (float z in zs)
                foreach (float x in xs)
                {
                    var t = new GameObject($"Table_{++n}");
                    t.transform.SetParent(p, false);
                    t.transform.position = new Vector3(x, 0f, z);
                    Block(t.transform, "Top", new Vector3(x, 0.75f, z), new Vector3(0.9f, 0.06f, 0.9f), wood);
                    Block(t.transform, "Leg", new Vector3(x, 0.36f, z), new Vector3(0.12f, 0.72f, 0.12f), wood);
                    Block(t.transform, "Chair", new Vector3(x, 0.23f, z - 0.75f), new Vector3(0.45f, 0.45f, 0.45f), red, false);
                    var food = Block(t.transform, "Food", new Vector3(x, 0.84f, z - 0.15f), new Vector3(0.3f, 0.12f, 0.3f), yellow, false);
                    var dirty = Block(t.transform, "DirtyPlates", new Vector3(x, 0.8f, z - 0.1f), new Vector3(0.35f, 0.04f, 0.35f), plate, false);
                    var seat = Point(t.transform, "Seat", new Vector3(x, 0f, z - 0.95f), 0f);
                    var waiter = Point(t.transform, "WaiterSpot", new Vector3(x - 1.0f, 0f, z), 90f);
                    var table = t.AddComponent<RestaurantTable>();
                    SetSerialized(table, "seat", seat);
                    SetSerialized(table, "waiterSpot", waiter);
                    SetSerialized(table, "foodVisual", food);
                    SetSerialized(table, "dirtyVisual", dirty);
                }
        }

        static void BuildBillingCounter(Transform p)
        {
            var counter = Block(p, "BillingCounter", new Vector3(-32.8f, 0.5f, 0f), new Vector3(0.8f, 1.0f, 3.2f), wood);
            counter.AddComponent<BillingCounter>();
            Block(p, "Register", new Vector3(-32.75f, 1.15f, 0.6f), new Vector3(0.45f, 0.3f, 0.4f), dark, false);
            Block(p, "PayHereBoard", new Vector3(-32.6f, 2.3f, 0f), new Vector3(0.06f, 0.5f, 1.6f), red, false);
            Label(p, "PAY HERE", new Vector3(-32.65f, 2.3f, 0f), 90f, Color.white);
        }

        static void BuildKitchen(Transform p)
        {
            Block(p, "Stove", new Vector3(-36f, 0.45f, 11.5f), new Vector3(3f, 0.9f, 0.8f), stove);
            Block(p, "Fryer", new Vector3(-40.5f, 0.45f, 11.5f), new Vector3(1.6f, 0.9f, 0.8f), stove);
            Block(p, "PrepCounter", new Vector3(-31f, 0.45f, 9f), new Vector3(0.8f, 0.9f, 3f), stove);
            Block(p, "Fridge", new Vector3(-31f, 1f, 11.4f), new Vector3(0.9f, 2f, 0.8f), plate);
            Block(p, "ManagerDesk", new Vector3(-44f, 0.375f, 11.4f), new Vector3(1.4f, 0.75f, 0.7f), wood);
        }

        static GameObject BuildForSaleSign(Transform p)
        {
            var root = new GameObject("ForSaleSign");
            root.transform.SetParent(p, false);
            root.transform.position = new Vector3(-34.5f, 0f, -6.5f);
            Block(root.transform, "Post", new Vector3(-34.5f, 0.8f, -6.5f), new Vector3(0.12f, 1.6f, 0.12f), wood, false);
            Block(root.transform, "Board", new Vector3(-34.5f, 1.75f, -6.5f), new Vector3(1.8f, 0.9f, 0.08f), red, false);
            Label(root.transform, "FOR SALE\n$3,000", new Vector3(-34.5f, 1.75f, -6.56f), 0f, Color.white);
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.1f, 0f);
            col.size = new Vector3(1.8f, 2.2f, 0.4f);
            root.AddComponent<RestaurantSaleSign>();
            return root;
        }

        static GameObject BuildOpenSign(Transform p)
        {
            // Name board on the facade (always) and a green OPEN light shown once you own it
            Block(p, "NameBoard", new Vector3(-38f, 3.0f, Z0 - 0.3f), new Vector3(5f, 0.7f, 0.1f), dark, false);
            Label(p, "TYCOON BURGER", new Vector3(-38f, 3.0f, Z0 - 0.36f), 0f, new Color(1f, 0.75f, 0.2f));
            var open = Block(p, "OpenSign", new Vector3(-35.8f, 2.3f, Z0 - 0.3f), new Vector3(1.0f, 0.35f, 0.06f), green, false);
            Label(open.transform.parent, "OPEN", new Vector3(-35.8f, 2.3f, Z0 - 0.34f), 0f, Color.white, open.transform);
            return open;
        }

        static void Label(Transform parent, string text, Vector3 position, float yaw, Color color, Transform attachTo = null)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(attachTo != null ? attachTo : parent, true);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (attachTo != null) go.transform.localScale = new Vector3(1f / attachTo.lossyScale.x, 1f / attachTo.lossyScale.y, 1f / attachTo.lossyScale.z);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = 0.05f;
            tm.color = color;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        static void BuildPoints(Transform p)
        {
            AddPoint(p, RestaurantPointType.DinerSpawn, new Vector3(-26f, 0f, -12f), 270f);
            AddPoint(p, RestaurantPointType.Entrance, new Vector3(-38f, 0f, -3.1f), 0f);
            AddPoint(p, RestaurantPointType.WaitingSpot, new Vector3(-36.6f, 0f, -3.0f), 180f);
            AddPoint(p, RestaurantPointType.Pass, new Vector3(-38f, 0f, 5.1f), 0f);
            AddPoint(p, RestaurantPointType.KitchenPass, new Vector3(-38f, 0f, 6.9f), 180f);
            AddPoint(p, RestaurantPointType.Stove, new Vector3(-36f, 0f, 10.6f), 0f);
            AddPoint(p, RestaurantPointType.ManagerDesk, new Vector3(-44f, 0f, 10.5f), 0f);
            AddPoint(p, RestaurantPointType.StaffDoor, new Vector3(-32.5f, 0f, 13.4f), 180f);
            AddPoint(p, RestaurantPointType.WaiterPost, new Vector3(-38f, 0f, 4.2f), 180f);
            AddPoint(p, RestaurantPointType.BillingCustomer, new Vector3(-33.9f, 0f, 0.6f), 90f);  // queue forms towards the door
            AddPoint(p, RestaurantPointType.BillingCashier, new Vector3(-31.5f, 0f, 0.6f), 270f);
        }

        static void AddPoint(Transform p, RestaurantPointType type, Vector3 position, float yaw)
        {
            var t = Point(p, $"Point_{type}", position, yaw);
            var rp = t.gameObject.AddComponent<RestaurantPoint>();
            SetSerializedEnum(rp, "type", (int)type);
        }

        // ------------------------------------------------------------------ data

        static RestaurantMenu CreateMenuAssets()
        {
            EnsureFolder(DataDir + "/Ingredients");
            EnsureFolder(DataDir + "/MenuItems");
            var buns     = Ingredient("buns", "Burger buns", 25, 24, 72);
            var patty    = Ingredient("beef_patty", "Beef patties", 90, 20, 60);
            var chicken  = Ingredient("chicken", "Chicken pieces", 80, 20, 60);
            var potatoes = Ingredient("potatoes", "Potatoes (portions)", 20, 30, 90);
            var cheese   = Ingredient("cheese", "Cheese slices", 15, 30, 90);
            var sausage  = Ingredient("sausage", "Sausages", 55, 20, 60);
            var dough    = Ingredient("pizza_dough", "Pizza dough", 45, 16, 48);
            var tomato   = Ingredient("tomato", "Tomatoes (portions)", 12, 30, 90);
            var cola     = Ingredient("cola", "Cola (cups)", 25, 30, 90);
            var milk     = Ingredient("milk", "Milk (cups)", 35, 20, 60);

            var items = new[]
            {
                Item("burger", "Burger", MenuItemDefinition.Course.Main, 699, 12f, (buns, 1), (patty, 1), (cheese, 1), (tomato, 1)),
                Item("fried_chicken", "Fried Chicken", MenuItemDefinition.Course.Main, 749, 14f, (chicken, 2)),
                Item("chicken_sandwich", "Chicken Sandwich", MenuItemDefinition.Course.Main, 599, 10f, (buns, 1), (chicken, 1), (tomato, 1)),
                Item("pizza_slice", "Pizza Slice", MenuItemDefinition.Course.Main, 349, 8f, (dough, 1), (cheese, 1), (tomato, 1)),
                Item("hot_dog", "Hot Dog", MenuItemDefinition.Course.Main, 399, 7f, (buns, 1), (sausage, 1)),
                Item("fries", "Fries", MenuItemDefinition.Course.Side, 299, 6f, (potatoes, 1)),
                Item("cola", "Cola", MenuItemDefinition.Course.Drink, 199, 2f, (cola, 1)),
                Item("milkshake", "Milkshake", MenuItemDefinition.Course.Drink, 349, 4f, (milk, 1)),
            };

            string path = DataDir + "/Menu_TycoonBurger.asset";
            var menu = AssetDatabase.LoadAssetAtPath<RestaurantMenu>(path);
            if (menu == null) { menu = ScriptableObject.CreateInstance<RestaurantMenu>(); AssetDatabase.CreateAsset(menu, path); }
            var so = new SerializedObject(menu);
            var it = so.FindProperty("items");
            it.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) it.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            var ing = so.FindProperty("ingredients");
            var all = new[] { buns, patty, chicken, potatoes, cheese, sausage, dough, tomato, cola, milk };
            ing.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++) ing.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return menu;
        }

        static IngredientDefinition Ingredient(string id, string name, long costCents, int pack, int capacity)
        {
            string path = $"{DataDir}/Ingredients/Ingredient_{id}.asset";
            var a = AssetDatabase.LoadAssetAtPath<IngredientDefinition>(path);
            if (a == null) { a = ScriptableObject.CreateInstance<IngredientDefinition>(); AssetDatabase.CreateAsset(a, path); }
            var so = new SerializedObject(a);
            so.FindProperty("ingredientId").stringValue = id;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("costPerUnitCents").longValue = costCents;
            so.FindProperty("packUnits").intValue = pack;
            so.FindProperty("capacity").intValue = capacity;
            so.ApplyModifiedPropertiesWithoutUndo();
            return a;
        }

        static MenuItemDefinition Item(string id, string name, MenuItemDefinition.Course course, long priceCents, float cookSeconds, params (IngredientDefinition ing, int units)[] recipe)
        {
            string path = $"{DataDir}/MenuItems/Menu_{id}.asset";
            var a = AssetDatabase.LoadAssetAtPath<MenuItemDefinition>(path);
            if (a == null) { a = ScriptableObject.CreateInstance<MenuItemDefinition>(); AssetDatabase.CreateAsset(a, path); }
            var so = new SerializedObject(a);
            so.FindProperty("itemId").stringValue = id;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("course").enumValueIndex = (int)course;
            so.FindProperty("priceCents").longValue = priceCents;
            so.FindProperty("cookSeconds").floatValue = cookSeconds;
            var r = so.FindProperty("recipe");
            r.arraySize = recipe.Length;
            for (int i = 0; i < recipe.Length; i++)
            {
                var e = r.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Ingredient").objectReferenceValue = recipe[i].ing;
                e.FindPropertyRelative("Units").intValue = recipe[i].units;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return a;
        }

        static GameObject CreateDinerPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(DinerPath);
            if (existing != null) return existing;
            var bodyMat = Material("M_Greybox_Diner", new Color(0.35f, 0.7f, 0.75f));
            var root = new GameObject("CH_Diner_Greybox");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 1.8f;
            agent.speed = 1.2f;
            agent.angularSpeed = 540f;
            agent.acceleration = 8f;
            agent.stoppingDistance = 0.1f;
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
            root.AddComponent<Diner>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, DinerPath);
            Object.DestroyImmediate(root);
            return prefab;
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
