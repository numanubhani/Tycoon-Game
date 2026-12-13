using System.Collections.Generic;
using BusinessEmpire.Business;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static BusinessEmpire.EditorTools.GreyboxUtility;
using Unity.Scripting.LifecycleManagement;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Builds the M2 greybox corner grocery store: Tools > Greybox > Build M2 Grocery Store.
    ///
    /// Layout (interior 12 x 15 m, x = -6..6, z = 0..15, front door faces the street at z = 0):
    ///   z 0-4.5    entrance, produce stands under the front window, checkout on the right
    ///   z 4.5-9.3  shelf aisles (1.75 m wide), wall shelves left and right
    ///   z 9.6-11   fridge wall: Dairy + Drinks
    ///   z 11-15    back of house: office (left), storage + delivery door (right)
    ///   outside    sidewalk, parking lot, back alley for deliveries
    /// Safe to run again: the scene is rebuilt, materials and prefabs are reused.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class GroceryStoreBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main/GroceryStore.unity";

        const float WallHeight = 3.5f;
        const float Wall = 0.2f;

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
            // Ground sits 1 cm below the store floor to avoid flicker where they overlap.
            BlockMinMax(p, "Ground_Lot", new Vector3(-12f, -0.21f, -14f), new Vector3(12f, -0.01f, 19f), dark);
            BlockMinMax(p, "Sidewalk", new Vector3(-12f, -0.2f, -3f), new Vector3(12f, -0.005f, -0.2f), grey);

            // Parking bays: thin painted lines (no collider)
            for (int i = 0; i <= 6; i++)
            {
                float x = -7.5f + i * 2.5f;
                Block(p, $"ParkingLine_{i}", new Vector3(x, 0f, -7.5f), new Vector3(0.1f, 0.01f, 5f), grey, false);
            }

            // Keep the player inside the playable lot
            var bounds = Group("Boundary", p).transform;
            InvisibleWall(bounds, "Boundary_W", new Vector3(-12.2f, 0f, -14f), new Vector3(-12f, 4f, 19f));
            InvisibleWall(bounds, "Boundary_E", new Vector3(12f, 0f, -14f), new Vector3(12.2f, 4f, 19f));
            InvisibleWall(bounds, "Boundary_S", new Vector3(-12f, 0f, -14.2f), new Vector3(12f, 4f, -14f));
            InvisibleWall(bounds, "Boundary_N", new Vector3(-12f, 0f, 19f), new Vector3(12f, 4f, 19.2f));
        }

        static void BuildStructure(Transform p)
        {
            float h = WallHeight;
            BlockMinMax(p, "Floor", new Vector3(-6.2f, -0.2f, -0.2f), new Vector3(6.2f, 0f, 15.2f), grey);

            // Side walls
            BlockMinMax(p, "Wall_Left",  new Vector3(-6.2f, 0f, -0.2f), new Vector3(-6f, h, 15.2f), grey);
            BlockMinMax(p, "Wall_Right", new Vector3(6f, 0f, -0.2f),    new Vector3(6.2f, h, 15.2f), grey);

            // Front wall: pillar | window (1.0-2.5 m) | pillar | door 2 m x 2.2 m | solid
            BlockMinMax(p, "Front_Pillar_L",     new Vector3(-6.2f, 0f, -0.2f),  new Vector3(-5.5f, h, 0f), grey);
            BlockMinMax(p, "Front_Window_Below", new Vector3(-5.5f, 0f, -0.2f),  new Vector3(-1.5f, 1f, 0f), grey);
            BlockMinMax(p, "Front_Window_Above", new Vector3(-5.5f, 2.5f, -0.2f), new Vector3(-1.5f, h, 0f), grey);
            InvisibleWall(p, "Front_Window_Glass", new Vector3(-5.5f, 1f, -0.15f), new Vector3(-1.5f, 2.5f, -0.05f));
            BlockMinMax(p, "Front_Pillar_Door",  new Vector3(-1.5f, 0f, -0.2f),  new Vector3(-1f, h, 0f), grey);
            BlockMinMax(p, "Front_Door_Lintel",  new Vector3(-1f, 2.2f, -0.2f),  new Vector3(1f, h, 0f), grey);
            BlockMinMax(p, "Front_Wall_R",       new Vector3(1f, 0f, -0.2f),     new Vector3(6.2f, h, 0f), grey);

            // Back wall with a 2 m x 2.5 m delivery door into storage
            BlockMinMax(p, "Back_Wall_L",       new Vector3(-6.2f, 0f, 15f), new Vector3(1f, h, 15.2f), grey);
            BlockMinMax(p, "Back_Delivery_Lintel", new Vector3(1f, 2.5f, 15f), new Vector3(3f, h, 15.2f), grey);
            BlockMinMax(p, "Back_Wall_R",       new Vector3(3f, 0f, 15f),    new Vector3(6.2f, h, 15.2f), grey);

            // Partition between shop and back of house, 1.2 m staff door on the right
            BlockMinMax(p, "Partition_Wall_L",      new Vector3(-6f, 0f, 11f),   new Vector3(4.6f, h, 11.2f), grey);
            BlockMinMax(p, "Partition_Door_Lintel", new Vector3(4.6f, 2.2f, 11f), new Vector3(5.8f, h, 11.2f), grey);
            BlockMinMax(p, "Partition_Wall_R",      new Vector3(5.8f, 0f, 11f),  new Vector3(6f, h, 11.2f), grey);

            // Office / storage wall with a 1 m door
            BlockMinMax(p, "Office_Wall_A",      new Vector3(-2.2f, 0f, 11.2f),  new Vector3(-2f, h, 12.5f), grey);
            BlockMinMax(p, "Office_Door_Lintel", new Vector3(-2.2f, 2.2f, 12.5f), new Vector3(-2f, h, 13.5f), grey);
            BlockMinMax(p, "Office_Wall_B",      new Vector3(-2.2f, 0f, 13.5f),  new Vector3(-2f, h, 15f), grey);

            // Staff-only floor marking at the back-of-house door
            Block(p, "StaffOnly_Marking", new Vector3(5.2f, 0.005f, 10.7f), new Vector3(1.2f, 0.01f, 0.5f), red, false);
        }

        static void BuildShopFloor(Transform p)
        {
            // Aisle centres: aisle 1 x = -4.625, aisle 2 x = -1.875, aisle 3 x = 0.875
            Section(p, "Section_Household", ProductCategory.Household, "Household",
                new Vector3(-4.625f, 0f, 7.5f), -90f,
                Shelves(new[] { 5.1f, 6.3f, 7.5f, 8.7f }, -5.75f, 90f));

            Section(p, "Section_Pantry", ProductCategory.Pantry, "Pantry (rice, flour, canned food)",
                new Vector3(-4.625f, 0f, 5.7f), 90f,
                Shelves(new[] { 5.1f, 6.3f, 7.5f }, -3.5f, -90f));

            Section(p, "Section_Bakery", ProductCategory.Bakery, "Bakery",
                new Vector3(-1.875f, 0f, 7.0f), -90f,
                Shelves(new[] { 5.1f, 6.3f, 7.5f }, -3.0f, 90f));

            Section(p, "Section_Snacks", ProductCategory.Snacks, "Snacks",
                new Vector3(-1.875f, 0f, 5.4f), 90f,
                Shelves(new[] { 5.1f, 6.3f, 7.5f }, -0.75f, -90f));

            Section(p, "Section_PersonalCare", ProductCategory.PersonalCare, "Personal Care",
                new Vector3(0.875f, 0f, 6.3f), -90f,
                Shelves(new[] { 5.1f, 6.3f, 7.5f }, -0.25f, 90f));

            Section(p, "Section_Sweets", ProductCategory.Sweets, "Sweets",
                new Vector3(4.9f, 0f, 8.3f), 90f,
                Shelves(new[] { 7.1f, 8.3f, 9.5f }, 5.75f, -90f));

            Section(p, "Section_Dairy", ProductCategory.Dairy, "Dairy fridges",
                new Vector3(-4f, 0f, 9.6f), 0f,
                new List<(GameObject, Vector3, float)> {
                    (fridge, new Vector3(-5f, 0f, 10.6f), 180f),
                    (fridge, new Vector3(-3f, 0f, 10.6f), 180f) });

            Section(p, "Section_Drinks", ProductCategory.Drinks, "Drinks fridges",
                new Vector3(1f, 0f, 9.6f), 0f,
                new List<(GameObject, Vector3, float)> {
                    (fridge, new Vector3(-1f, 0f, 10.6f), 180f),
                    (fridge, new Vector3(1f, 0f, 10.6f), 180f),
                    (fridge, new Vector3(3f, 0f, 10.6f), 180f) });

            Section(p, "Section_Produce", ProductCategory.Produce, "Fruit & Veg",
                new Vector3(-3.5f, 0f, 1.4f), 0f,
                new List<(GameObject, Vector3, float)> {
                    (produceStand, new Vector3(-4.5f, 0f, 2.4f), 0f),
                    (produceStand, new Vector3(-2.5f, 0f, 2.4f), 0f) });
        }

        static void BuildCheckout(Transform p)
        {
            var counterGO = Place(counter, p, new Vector3(3.5f, 0f, 2.5f), 90f, "Checkout_1");
            var checkout = counterGO.AddComponent<CheckoutCounter>();

            var cashier = Point(counterGO.transform, "CashierPoint", new Vector3(4.5f, 0f, 2.5f), -90f);
            var pay     = Point(counterGO.transform, "CustomerPayPoint", new Vector3(2.5f, 0f, 2.5f), 90f);
            var queue = new List<Transform>();
            for (int i = 0; i < 4; i++)
                queue.Add(Point(counterGO.transform, $"QueuePoint_{i}", new Vector3(2.5f, 0f, 3.4f + i * 0.8f), 180f));

            SetSerialized(checkout, "cashierPoint", cashier);
            SetSerialized(checkout, "customerPayPoint", pay);
            SetSerializedArray(checkout, "queuePoints", queue);

            Place(box, p, new Vector3(3.5f, 1f, 2.0f), 0f, "CounterBox");
        }

        static void BuildBackOfHouse(Transform p)
        {
            // Storage: racks on the back wall, a pallet of stock, room for deliveries
            Place(shelf, p, new Vector3(-1.2f, 0f, 14.75f), 180f, "Storage_Rack_1");
            Place(shelf, p, new Vector3(0.0f, 0f, 14.75f), 180f, "Storage_Rack_2");
            Place(shelf, p, new Vector3(4.2f, 0f, 14.75f), 180f, "Storage_Rack_3");
            Place(shelf, p, new Vector3(5.4f, 0f, 14.75f), 180f, "Storage_Rack_4");

            Place(pallet, p, new Vector3(4.3f, 0f, 12.7f), 0f, "Storage_Pallet");
            Place(box, p, new Vector3(4.0f, 0.15f, 12.5f), 0f, "StockBox_1");
            Place(box, p, new Vector3(4.4f, 0.15f, 12.5f), 0f, "StockBox_2");
            Place(box, p, new Vector3(4.0f, 0.45f, 12.5f), 0f, "StockBox_3");
            Place(box, p, new Vector3(4.6f, 0.15f, 12.9f), 0f, "StockBox_4");

            // Office: desk (CCTV monitors and computer go here in M8)
            Place(desk, p, new Vector3(-4f, 0f, 14.3f), 180f, "Office_Desk");
        }

        static void BuildPoints(Transform p)
        {
            StorePointAt(p, StorePointType.CustomerSpawn, new Vector3(-10f, 0f, -1.6f), 90f);
            StorePointAt(p, StorePointType.Entrance, new Vector3(0f, 0f, -0.8f), 0f);
            StorePointAt(p, StorePointType.BasketStand, new Vector3(-0.6f, 0f, 1.0f), 0f);
            StorePointAt(p, StorePointType.StorageDropOff, new Vector3(2f, 0f, 12.5f), 180f);
            StorePointAt(p, StorePointType.DeliveryPoint, new Vector3(2f, 0f, 16.5f), 180f);
            StorePointAt(p, StorePointType.OfficeDesk, new Vector3(-4f, 0f, 13.5f), 0f);

            // Where a second checkout can be added as an upgrade
            var future = StorePointAt(p, StorePointType.FutureCheckout, new Vector3(3.5f, 0f, 6.0f), 90f);
            Block(future.transform, "Footprint", new Vector3(3.5f, 0.005f, 6.0f), new Vector3(0.8f, 0.01f, 2f), green, false);
        }

        // ---- helpers ----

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
