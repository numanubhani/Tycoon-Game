using System.Collections.Generic;
using BusinessEmpire.Business;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static BusinessEmpire.EditorTools.GreyboxUtility;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Builds the M2 greybox corner grocery store: Tools > Greybox > Build M2 Grocery Store.
    ///
    /// Layout (interior 15 x 19 m, x = -7.5..7.5, z = 0..19, front door faces the street at z = 0):
    ///   z 0-6      entrance, produce stands under the front window, checkout on the right
    ///   z 6-12     shelf aisles (2.2 m wide), wall shelves left and right
    ///   z 13.2-14  fridge wall: Dairy + Drinks
    ///   z 14-19    back of house: office (left), storage + delivery door (right)
    ///   outside    sidewalk, parking lot, back alley for deliveries
    /// Shelves keep their real size; extra space goes into walkways.
    /// Safe to run again: the scene is rebuilt, materials and prefabs are reused.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class GroceryStoreBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main/GroceryStore.unity";

        // Building
        const float HalfWidth = 7.5f;         // interior x = -7.5..7.5 (15 m)
        const float Depth = 19f;              // interior z = 0..19
        const float PartitionZ = 14f;         // shop / back-of-house wall
        const float WallHeight = 3.5f;
        const float Wall = 0.2f;
        const float DoorHeight = 2.1f;        // standard door
        const float DeliveryDoorHeight = 2.5f;

        // Shop floor (aisles 2.2 m wide)
        const float WallShelfLeftX = -7.25f;
        const float Aisle1X = -5.9f;
        const float GondolaAWestX = -4.55f, GondolaAEastX = -4.05f;
        const float Aisle2X = -2.7f;
        const float GondolaBWestX = -1.35f, GondolaBEastX = -0.85f;
        const float Aisle3X = 0.5f;
        const float WallShelfRightX = 7.25f;
        static readonly float[] GondolaZ = { 6.6f, 7.8f, 9.0f, 10.2f };
        const float FridgeZ = 13.6f;          // fridge backs touch the partition

        static Material grey, dark, blue, green, red;
        static GameObject shelf, fridge, produceStand, counter, box, desk, pallet;

        [MenuItem("Tools/Greybox/Build M2 Grocery Store")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            grey  = Material("M_Greybox_Grey", Grey);
            dark  = Material("M_Greybox_Dark", Dark);
            blue  = Material("M_Greybox_Blue", Blue);
            green = Material("M_Greybox_Green", Green);
            red   = Material("M_Greybox_Red", Red);

            shelf        = BoxPrefab("GB_Shelf_1m2", new Vector3(1.2f, 1.8f, 0.5f), blue);
            fridge       = BoxPrefab("GB_Fridge_2m", new Vector3(2.0f, 2.0f, 0.8f), blue);
            produceStand = BoxPrefab("GB_ProduceStand_1m5", new Vector3(1.5f, 0.9f, 1.0f), blue);
            counter      = BoxPrefab("GB_Counter_2m", new Vector3(2.0f, 1.0f, 0.8f), blue);
            box          = BoxPrefab("GB_ProductBox_30cm", new Vector3(0.3f, 0.3f, 0.3f), blue);
            desk         = BoxPrefab("GB_Desk_1m4", new Vector3(1.4f, 0.75f, 0.7f), grey);
            pallet       = BoxPrefab("GB_Pallet_1m2", new Vector3(1.2f, 0.15f, 1.0f), grey);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateLightAndCamera();

            var outside = Group("Outside");
            BuildOutside(outside.transform);

            var storeGO = Group("GroceryStore");
            storeGO.AddComponent<Store>();
            BuildStructure(Group("Structure", storeGO.transform).transform);
            BuildShopFloor(Group("ShopFloor", storeGO.transform).transform);
            BuildCheckout(Group("Checkout", storeGO.transform).transform);
            BuildBackOfHouse(Group("BackOfHouse", storeGO.transform).transform);
            BuildPoints(Group("Points", storeGO.transform).transform);

            MakeStatic(outside);
            MakeStatic(storeGO);

            PlayerPlaceholder(new Vector3(0f, 0f, -3f), 0f);
            PlayerRigBuilder.SetupInActiveScene();

            // NavMesh is saved next to the scene, so the scene needs its path first.
            EditorSceneManager.SaveScene(scene, ScenePath);
            CheckoutLoopBuilder.SetupInActiveScene();
            InventoryEconomyBuilder.SetupInActiveScene();
            EmployeesBuilder.SetupInActiveScene();
            GameFlowBuilder.SetupInActiveScene();
            CityBuilder.SetupInActiveScene();
            SecurityBuilder.SetupInActiveScene();
            RestaurantBuilder.SetupInActiveScene();
            UpgradesBuilder.SetupInActiveScene();
            AudioBuilder.SetupInActiveScene();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath, first: true);
            AssetDatabase.SaveAssets();
            Debug.Log("[Greybox] M2 grocery store built: " + ScenePath);
        }

        // ------------------------------------------------------------------

        static void CreateLightAndCamera()
        {
            var lightGO = new GameObject("Directional Light");
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.intensity = 1.2f;
            lightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            camGO.AddComponent<Camera>();
            camGO.AddComponent<AudioListener>();
        }

        static void BuildOutside(Transform p)
        {
            const float lotX = 15f, lotFront = -14f, lotBack = 23f;

            // Ground sits 1 cm below the store floor to avoid flicker where they overlap.
            BlockMinMax(p, "Ground_Lot", new Vector3(-lotX, -0.21f, lotFront), new Vector3(lotX, -0.01f, lotBack), dark);
            BlockMinMax(p, "Sidewalk", new Vector3(-lotX, -0.2f, -3f), new Vector3(lotX, -0.005f, -0.2f), grey);

            // Parking bays: thin painted lines (no collider)
            for (int i = 0; i <= 6; i++)
            {
                float x = -7.5f + i * 2.5f;
                Block(p, $"ParkingLine_{i}", new Vector3(x, 0f, -7.5f), new Vector3(0.1f, 0.01f, 5f), grey, false);
            }

            // Keep the player inside the playable lot
            var bounds = Group("Boundary", p).transform;
            InvisibleWall(bounds, "Boundary_W", new Vector3(-lotX - 0.2f, 0f, lotFront), new Vector3(-lotX, 4f, lotBack));
            InvisibleWall(bounds, "Boundary_E", new Vector3(lotX, 0f, lotFront), new Vector3(lotX + 0.2f, 4f, lotBack));
            InvisibleWall(bounds, "Boundary_S", new Vector3(-lotX, 0f, lotFront - 0.2f), new Vector3(lotX, 4f, lotFront));
            InvisibleWall(bounds, "Boundary_N", new Vector3(-lotX, 0f, lotBack), new Vector3(lotX, 4f, lotBack + 0.2f));
        }

        static void BuildStructure(Transform p)
        {
            float h = WallHeight, w = HalfWidth, d = Depth, t = Wall;
            BlockMinMax(p, "Floor", new Vector3(-w - t, -0.2f, -t), new Vector3(w + t, 0f, d + t), grey);

            // Side walls
            BlockMinMax(p, "Wall_Left",  new Vector3(-w - t, 0f, -t), new Vector3(-w, h, d + t), grey);
            BlockMinMax(p, "Wall_Right", new Vector3(w, 0f, -t),      new Vector3(w + t, h, d + t), grey);

            // Front wall: pillar | window (1.0-2.5 m) | pillar | door 2 m x 2.1 m | solid
            BlockMinMax(p, "Front_Pillar_L",     new Vector3(-w - t, 0f, -t),   new Vector3(-6.8f, h, 0f), grey);
            BlockMinMax(p, "Front_Window_Below", new Vector3(-6.8f, 0f, -t),    new Vector3(-1.5f, 1f, 0f), grey);
            BlockMinMax(p, "Front_Window_Above", new Vector3(-6.8f, 2.5f, -t),  new Vector3(-1.5f, h, 0f), grey);
            InvisibleWall(p, "Front_Window_Glass", new Vector3(-6.8f, 1f, -0.15f), new Vector3(-1.5f, 2.5f, -0.05f));
            BlockMinMax(p, "Front_Pillar_Door",  new Vector3(-1.5f, 0f, -t),    new Vector3(-1f, h, 0f), grey);
            BlockMinMax(p, "Front_Door_Lintel",  new Vector3(-1f, DoorHeight, -t), new Vector3(1f, h, 0f), grey);
            DoorFrame(p, "Front_Door_Frame", new Vector3(0f, 0f, -0.1f), 2f, DoorHeight, alongX: true);
            BlockMinMax(p, "Front_Wall_R",       new Vector3(1f, 0f, -t),       new Vector3(w + t, h, 0f), grey);

            // Back wall with a 2 m x 2.5 m delivery door into storage
            BlockMinMax(p, "Back_Wall_L",          new Vector3(-w - t, 0f, d), new Vector3(1.5f, h, d + t), grey);
            BlockMinMax(p, "Back_Delivery_Lintel", new Vector3(1.5f, DeliveryDoorHeight, d), new Vector3(3.5f, h, d + t), grey);
            DoorFrame(p, "Back_Delivery_Frame", new Vector3(2.5f, 0f, d + 0.1f), 2f, DeliveryDoorHeight, alongX: true);
            BlockMinMax(p, "Back_Wall_R",          new Vector3(3.5f, 0f, d),   new Vector3(w + t, h, d + t), grey);

            // Partition between shop and back of house, 1.2 m staff door on the right
            float pz = PartitionZ;
            BlockMinMax(p, "Partition_Wall_L",      new Vector3(-w, 0f, pz),        new Vector3(5.6f, h, pz + t), grey);
            BlockMinMax(p, "Partition_Door_Lintel", new Vector3(5.6f, DoorHeight, pz), new Vector3(6.8f, h, pz + t), grey);
            DoorFrame(p, "Partition_Door_Frame", new Vector3(6.2f, 0f, pz + 0.1f), 1.2f, DoorHeight, alongX: true);
            BlockMinMax(p, "Partition_Wall_R",      new Vector3(6.8f, 0f, pz),      new Vector3(w, h, pz + t), grey);

            // Office / storage wall with a 1 m door
            BlockMinMax(p, "Office_Wall_A",      new Vector3(-2.2f, 0f, pz + t),     new Vector3(-2f, h, 16f), grey);
            BlockMinMax(p, "Office_Door_Lintel", new Vector3(-2.2f, DoorHeight, 16f), new Vector3(-2f, h, 17f), grey);
            DoorFrame(p, "Office_Door_Frame", new Vector3(-2.1f, 0f, 16.5f), 1f, DoorHeight, alongX: false);
            BlockMinMax(p, "Office_Wall_B",      new Vector3(-2.2f, 0f, 17f),        new Vector3(-2f, h, d), grey);

            // Staff-only floor marking at the back-of-house door
            Block(p, "StaffOnly_Marking", new Vector3(6.2f, 0.005f, pz - 0.3f), new Vector3(1.2f, 0.01f, 0.5f), red, false);
        }

        static void BuildShopFloor(Transform p)
        {
            Section(p, "Section_Household", ProductCategory.Household, "Household",
                new Vector3(Aisle1X, 0f, 9.6f), -90f,
                Shelves(new[] { 6.6f, 7.8f, 9.0f, 10.2f, 11.4f }, WallShelfLeftX, 90f));

            Section(p, "Section_Pantry", ProductCategory.Pantry, "Pantry (rice, flour, canned food)",
                new Vector3(Aisle1X, 0f, 7.2f), 90f,
                Shelves(GondolaZ, GondolaAWestX, -90f));

            Section(p, "Section_Bakery", ProductCategory.Bakery, "Bakery",
                new Vector3(Aisle2X, 0f, 9.6f), -90f,
                Shelves(GondolaZ, GondolaAEastX, 90f));

            Section(p, "Section_Snacks", ProductCategory.Snacks, "Snacks",
                new Vector3(Aisle2X, 0f, 7.2f), 90f,
                Shelves(GondolaZ, GondolaBWestX, -90f));

            Section(p, "Section_PersonalCare", ProductCategory.PersonalCare, "Personal Care",
                new Vector3(Aisle3X, 0f, 8.4f), -90f,
                Shelves(GondolaZ, GondolaBEastX, 90f));

            Section(p, "Section_Sweets", ProductCategory.Sweets, "Sweets",
                new Vector3(6.2f, 0f, 9.8f), 90f,
                Shelves(new[] { 8.6f, 9.8f, 11.0f }, WallShelfRightX, -90f));

            Section(p, "Section_Dairy", ProductCategory.Dairy, "Dairy fridges",
                new Vector3(-5.5f, 0f, 12.3f), 0f,
                new List<(GameObject, Vector3, float)> {
                    (fridge, new Vector3(-6.5f, 0f, FridgeZ), 180f),
                    (fridge, new Vector3(-4.5f, 0f, FridgeZ), 180f) });

            Section(p, "Section_Drinks", ProductCategory.Drinks, "Drinks fridges",
                new Vector3(-0.5f, 0f, 12.3f), 0f,
                new List<(GameObject, Vector3, float)> {
                    (fridge, new Vector3(-2.5f, 0f, FridgeZ), 180f),
                    (fridge, new Vector3(-0.5f, 0f, FridgeZ), 180f),
                    (fridge, new Vector3(1.5f, 0f, FridgeZ), 180f) });

            Section(p, "Section_Produce", ProductCategory.Produce, "Fruit & Veg",
                new Vector3(-4.5f, 0f, 1.7f), 0f,
                new List<(GameObject, Vector3, float)> {
                    (produceStand, new Vector3(-5.5f, 0f, 2.8f), 0f),
                    (produceStand, new Vector3(-3.5f, 0f, 2.8f), 0f) });
        }

        static void BuildCheckout(Transform p)
        {
            var counterGO = Place(counter, p, new Vector3(4.5f, 0f, 3f), 90f, "Checkout_1");
            var checkout = counterGO.AddComponent<CheckoutCounter>();

            var cashier = Point(counterGO.transform, "CashierPoint", new Vector3(5.6f, 0f, 3f), -90f);
            var pay     = Point(counterGO.transform, "CustomerPayPoint", new Vector3(3.4f, 0f, 3f), 90f);
            var queue = new List<Transform>();
            for (int i = 0; i < 4; i++)
                queue.Add(Point(counterGO.transform, $"QueuePoint_{i}", new Vector3(3.4f, 0f, 4.0f + i * 0.8f), 180f));

            SetSerialized(checkout, "cashierPoint", cashier);
            SetSerialized(checkout, "customerPayPoint", pay);
            SetSerializedArray(checkout, "queuePoints", queue);
        }

        static void BuildBackOfHouse(Transform p)
        {
            float rackZ = Depth - 0.25f;
            // Storage: racks on the back wall (delivery door kept clear), a pallet of stock
            Place(shelf, p, new Vector3(-1.2f, 0f, rackZ), 180f, "Storage_Rack_1");
            Place(shelf, p, new Vector3(0.0f, 0f, rackZ), 180f, "Storage_Rack_2");
            Place(shelf, p, new Vector3(5.0f, 0f, rackZ), 180f, "Storage_Rack_3");
            Place(shelf, p, new Vector3(6.2f, 0f, rackZ), 180f, "Storage_Rack_4");

            Place(pallet, p, new Vector3(4.8f, 0f, 16.3f), 0f, "Storage_Pallet"); // starting stock boxes go on top (M4)

            // Office: desk (CCTV monitors and computer go here in M8)
            Place(desk, p, new Vector3(-4.8f, 0f, 18.3f), 180f, "Office_Desk");
        }

        static void BuildPoints(Transform p)
        {
            StorePointAt(p, StorePointType.CustomerSpawn, new Vector3(-13f, 0f, -1.6f), 90f);
            StorePointAt(p, StorePointType.Entrance, new Vector3(0f, 0f, -0.8f), 0f);
            StorePointAt(p, StorePointType.BasketStand, new Vector3(-0.6f, 0f, 1.2f), 0f);
            StorePointAt(p, StorePointType.AssistantPost, new Vector3(-1.0f, 0f, 4.4f), 180f);
            StorePointAt(p, StorePointType.StorageDropOff, new Vector3(2.5f, 0f, 16.2f), 180f);
            StorePointAt(p, StorePointType.DeliveryPoint, new Vector3(2.5f, 0f, Depth + 1.5f), 180f);
            StorePointAt(p, StorePointType.OfficeDesk, new Vector3(-4.8f, 0f, 17.5f), 0f);

            // Where a second checkout can be added as an upgrade
            var future = StorePointAt(p, StorePointType.FutureCheckout, new Vector3(4.5f, 0f, 7.2f), 90f);
            Block(future.transform, "Footprint", new Vector3(4.5f, 0.005f, 7.2f), new Vector3(0.8f, 0.01f, 2f), green, false);
        }

        // ---- helpers ----

        /// <summary>
        /// Dark door frame (top beam + two side posts) around an opening so doorways read clearly.
        /// center = bottom-centre of the opening, alongX = wall runs along the X axis.
        /// </summary>
        static void DoorFrame(Transform parent, string name, Vector3 center, float width, float height, bool alongX)
        {
            const float frame = 0.12f;  // frame thickness
            const float depth = 0.3f;   // sticks out 5 cm each side of a 20 cm wall
            var g = Group(name, parent).transform;
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            Vector3 beamSize = alongX ? new Vector3(width + frame * 2f, frame, depth) : new Vector3(depth, frame, width + frame * 2f);
            Vector3 postSize = alongX ? new Vector3(frame, height, depth) : new Vector3(depth, height, frame);

            Block(g, "Top", center + Vector3.up * (height + frame * 0.5f), beamSize, dark);
            Block(g, "Post_A", center + Vector3.up * (height * 0.5f) - along * (width * 0.5f + frame * 0.5f), postSize, dark);
            Block(g, "Post_B", center + Vector3.up * (height * 0.5f) + along * (width * 0.5f + frame * 0.5f), postSize, dark);
        }

        static List<(GameObject, Vector3, float)> Shelves(float[] zs, float x, float rotationY)
        {
            var list = new List<(GameObject, Vector3, float)>();
            foreach (var z in zs) list.Add((shelf, new Vector3(x, 0f, z), rotationY));
            return list;
        }

        static void Section(Transform parent, string name, ProductCategory category, string displayName,
                            Vector3 standPoint, float standRotationY, List<(GameObject prefab, Vector3 pos, float rot)> fixtures)
        {
            var go = Group(name, parent);
            var section = go.AddComponent<ShelfSection>();
            int i = 1;
            foreach (var f in fixtures)
                Place(f.prefab, go.transform, f.pos, f.rot, $"{f.prefab.name}_{i++}");

            var stand = Point(go.transform, "CustomerStandPoint", standPoint, standRotationY);
            SetSerializedEnum(section, "category", (int)category);
            SetSerialized(section, "displayName", displayName);
            SetSerialized(section, "customerStandPoint", stand);
        }

        static StorePoint StorePointAt(Transform parent, StorePointType type, Vector3 position, float rotationY)
        {
            var t = Point(parent, $"Point_{type}", position, rotationY);
            var sp = t.gameObject.AddComponent<StorePoint>();
            SetSerializedEnum(sp, "type", (int)type);
            return sp;
        }
    }
}
