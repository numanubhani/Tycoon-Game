using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.UI;
using BusinessEmpire.Vehicles;
using BusinessEmpire.World;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using static BusinessEmpire.EditorTools.GreyboxUtility;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// M7: Tools > Greybox > Setup M7 City, Home and Car (also part of Build M2).
    /// Adds a compact greybox city around the grocery store:
    ///   - Main Street in front of the store (x -160..60), East Road (truck route), a cross street
    ///   - Sidewalks, lane markings and filler buildings (simple boxes, cheap on phones)
    ///   - The player's home 125 m west: living room, office (computer), bedroom (bed = sleep),
    ///     kitchen, bathroom and a garage with the player's starter car
    ///   - Travel points (home / store) for Phone > Map and fast travel, city map data
    ///   - Driving HUD (gas, brake, get out, speed) and the redesigned phone's sprites
    /// Safe to run again: the City group is rebuilt; prefabs are reused.
    /// Layout in metres, store front door at (0, 0, 0) facing -Z (Main Street).
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class CityBuilder
    {
        const string CarPath = "Assets/_Project/Prefabs/Vehicles/GB_PlayerCar_Hatchback.prefab";
        const string DrivingHudPath = "Assets/_Project/Prefabs/UI/UI_DrivingHUD.prefab";
        const string PhonePath = "Assets/_Project/Prefabs/UI/UI_Phone.prefab";

        static readonly Vector4 MapBounds = new Vector4(-170f, -70f, 70f, 50f);

        static readonly Vector4[] Roads =
        {
            new Vector4(-160f, -22f, 60f, -14f),   // Main Street
            new Vector4(15f, -14f, 23f, 40f),      // East Road (delivery trucks)
            new Vector4(-64f, -70f, -56f, -22f),   // Cross street south
            new Vector4(-64f, -14f, -56f, 50f),    // Cross street north
        };

        static readonly Vector4[] Sidewalks =
        {
            new Vector4(-160f, -26f, -64f, -22f), new Vector4(-56f, -26f, 60f, -22f),
            new Vector4(-160f, -14f, -64f, -10f), new Vector4(-56f, -14f, -15f, -10f), new Vector4(23f, -14f, 60f, -10f),
            new Vector4(23f, -10f, 27f, 40f),
            new Vector4(-68f, -70f, -64f, -26f), new Vector4(-56f, -70f, -52f, -26f),
            new Vector4(-68f, -10f, -64f, 50f), new Vector4(-56f, -10f, -52f, 50f),
        };

        // minX, minZ, maxX, maxZ, height
        static readonly float[][] Buildings =
        {
            new[] { -50f, -6f, -20f, 18f, 9f },  /* x -108..-72: Tycoon Burger restaurant lot (M9) */ new[] { -158f, -6f, -116f, 20f, 7f },
            new[] { 29f, -6f, 58f, 16f, 11f },   new[] { -50f, 26f, -20f, 46f, 6f },   new[] { 29f, 22f, 58f, 40f, 8f },
            new[] { -108f, 22f, -72f, 46f, 10f },
            new[] { -50f, -60f, -20f, -30f, 12f }, new[] { -16f, -60f, 10f, -30f, 8f }, new[] { 14f, -60f, 58f, -30f, 16f },
            new[] { -104f, -60f, -72f, -30f, 10f }, new[] { -158f, -60f, -142f, -30f, 6f },
        };

        static Material road, grass, line, sidewalk, homeFloor, wall, wood, white, darkMat, blue, green, carPaint;
        static Material[] buildingMats;

        [MenuItem("Tools/Greybox/Setup M7 City, Home and Car")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            if (Object.FindAnyObjectByType<Store>() == null) { Debug.LogError("[M7] Open the grocery store scene first."); return; }

            road      = Material("M_Greybox_Road", new Color(0.27f, 0.27f, 0.29f));
            grass     = Material("M_Greybox_Grass", new Color(0.45f, 0.62f, 0.38f));
            line      = Material("M_Greybox_RoadLine", new Color(0.92f, 0.9f, 0.8f));
            sidewalk  = Material("M_Greybox_Sidewalk", new Color(0.72f, 0.72f, 0.7f));
            homeFloor = Material("M_Greybox_HomeFloor", new Color(0.78f, 0.7f, 0.58f));
            wall      = Material("M_Greybox_HomeWall", new Color(0.86f, 0.84f, 0.8f));
            wood      = Material("M_Greybox_Wood", new Color(0.55f, 0.4f, 0.28f));
            white     = Material("M_Greybox_White", new Color(0.95f, 0.95f, 0.95f));
            darkMat   = Material("M_Greybox_Dark", Dark);
            blue      = Material("M_Greybox_Blue", Blue);
            green     = Material("M_Greybox_Green", Green);
            carPaint  = Material("M_Greybox_PlayerCar", new Color(0.95f, 0.55f, 0.18f));
            buildingMats = new[]
            {
                Material("M_Greybox_Building_A", new Color(0.66f, 0.68f, 0.74f)),
                Material("M_Greybox_Building_B", new Color(0.78f, 0.72f, 0.64f)),
                Material("M_Greybox_Building_C", new Color(0.6f, 0.66f, 0.62f)),
            };

            // The old lot walls would trap the car: the city has its own edge.
            var oldBounds = GameObject.Find("Outside/Boundary");
            if (oldBounds != null) Object.DestroyImmediate(oldBounds);
            var oldCity = GameObject.Find("City");
            if (oldCity != null) Object.DestroyImmediate(oldCity);

            var city = Group("City");
            BuildStreets(Group("Streets", city.transform).transform);
            BuildBuildings(Group("Buildings", city.transform).transform);
            var home = Group("Home", city.transform);
            var homePoint = BuildHome(home.transform);
            var storePoint = BuildStoreTravelPoint(city.transform);
            BuildBoundary(Group("Boundary", city.transform).transform);
            MakeStatic(city);
            // Travel points and the interactables stay non-static (they are looked up at run time).
            foreach (var t in new[] { homePoint.transform, storePoint.transform }) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var map = city.AddComponent<CityMap>();
            var mso = new SerializedObject(map);
            mso.FindProperty("bounds").vector4Value = MapBounds;
            var roadList = new List<Vector4>(Roads) { new Vector4(-15f, -14f, 15f, 23f) }; // store lot
            WriteVectors(mso.FindProperty("roads"), roadList);
            var buildingRects = new List<Vector4>();
            foreach (var b in Buildings) buildingRects.Add(new Vector4(b[0], b[1], b[2], b[3]));
            buildingRects.Add(new Vector4(-136.2f, -46.2f, -114.8f, -33.8f)); // home
            buildingRects.Add(new Vector4(-7.7f, -0.2f, 7.7f, 19.2f));        // store
            buildingRects.Add(new Vector4(-98.2f, -4.2f, -81.8f, 12.2f));     // restaurant (M9), 90 m west of the store
            WriteVectors(mso.FindProperty("buildings"), buildingRects);
            mso.ApplyModifiedPropertiesWithoutUndo();

            // Starter car in the home garage
            foreach (var oldCar in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include)) Object.DestroyImmediate(oldCar.gameObject);
            var carGO = (GameObject)PrefabUtility.InstantiatePrefab(CreateCarPrefab());
            var carSpot = homePoint.CarSpot;
            carGO.transform.SetPositionAndRotation(carSpot.position, carSpot.rotation);
            carGO.name = "PlayerCar";

            // Systems
            var systems = GameObject.Find("GameSystems") ?? new GameObject("GameSystems");
            if (systems.GetComponent<TravelService>() == null) systems.AddComponent<TravelService>();
            var clock = systems.GetComponent<GameClock>();
            if (clock != null)
            {
                var cso = new SerializedObject(clock);
                cso.FindProperty("dayStartMinute").intValue = 7 * 60 + 30;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            // UI
            if (Object.FindAnyObjectByType<DrivingHUD>(FindObjectsInactive.Include) == null)
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DrivingHudPath) ?? CreateDrivingHud());
            UpdatePhonePrefab();

            // The player starts the morning at home (New Game / Continue place them anyway).
            var player = GameObject.Find("Player");
            if (player != null) player.transform.SetPositionAndRotation(homePoint.WakeSpot.position, homePoint.WakeSpot.rotation);

            EditorSceneManager.MarkSceneDirty(city.scene);
            Debug.Log("[M7] City, home, starter car, travel points and driving HUD set up.");
        }

        // ------------------------------------------------------------------ streets

        static void BuildStreets(Transform p)
        {
            BlockMinMax(p, "Ground_Grass", new Vector3(MapBounds.x, -0.3f, MapBounds.y), new Vector3(MapBounds.z, -0.03f, MapBounds.w), grass);
            for (int i = 0; i < Roads.Length; i++)
                BlockMinMax(p, $"Road_{i}", new Vector3(Roads[i].x, -0.25f, Roads[i].y), new Vector3(Roads[i].z, -0.005f, Roads[i].w), road);
            for (int i = 0; i < Sidewalks.Length; i++)
                BlockMinMax(p, $"Sidewalk_{i}", new Vector3(Sidewalks[i].x, -0.25f, Sidewalks[i].y), new Vector3(Sidewalks[i].z, 0.02f, Sidewalks[i].w), sidewalk);

            // Dashed centre lines (no colliders)
            var lines = Group("LaneLines", p).transform;
            for (float x = -158f; x < 58f; x += 6f)
                if (!(x > -67f && x < -53f) && !(x > 12f && x < 26f))
                    Block(lines, "Dash", new Vector3(x + 1.5f, 0.0f, -18f), new Vector3(3f, 0.012f, 0.2f), line, false);
            for (float z = -10f; z < 38f; z += 6f)
                Block(lines, "Dash", new Vector3(19f, 0.0f, z + 1.5f), new Vector3(0.2f, 0.012f, 3f), line, false);
            for (float z = -68f; z < 48f; z += 6f)
                if (!(z > -25f && z < -11f))
                    Block(lines, "Dash", new Vector3(-60f, 0.0f, z + 1.5f), new Vector3(0.2f, 0.012f, 3f), line, false);
        }

        static void BuildBuildings(Transform p)
        {
            for (int i = 0; i < Buildings.Length; i++)
            {
                var b = Buildings[i];
                BlockMinMax(p, $"Building_{i}", new Vector3(b[0], -0.1f, b[1]), new Vector3(b[2], b[4], b[3]), buildingMats[i % buildingMats.Length]);
            }
        }

        static void BuildBoundary(Transform p)
        {
            float x0 = MapBounds.x, z0 = MapBounds.y, x1 = MapBounds.z, z1 = MapBounds.w;
            InvisibleWall(p, "Edge_W", new Vector3(x0 - 0.5f, 0f, z0), new Vector3(x0, 8f, z1));
            InvisibleWall(p, "Edge_E", new Vector3(x1, 0f, z0), new Vector3(x1 + 0.5f, 8f, z1));
            InvisibleWall(p, "Edge_S", new Vector3(x0, 0f, z0 - 0.5f), new Vector3(x1, 8f, z0));
            InvisibleWall(p, "Edge_N", new Vector3(x0, 0f, z1), new Vector3(x1, 8f, z1 + 0.5f));
        }

        // ------------------------------------------------------------------ home

        /// <summary>
        /// House x -136..-122, z -46..-34 (front door faces Main Street), garage x -122..-115.
        /// Front row: living room (left) | office (right). Back row: bedroom | kitchen | bathroom.
        /// </summary>
        static TravelPoint BuildHome(Transform p)
        {
            const float h = 3f;
            BlockMinMax(p, "Floor", new Vector3(-136.2f, -0.2f, -46.2f), new Vector3(-114.8f, 0.01f, -33.8f), homeFloor);
            BlockMinMax(p, "Driveway", new Vector3(-121.6f, -0.2f, -33.8f), new Vector3(-115.4f, 0.01f, -26f), sidewalk);
            BlockMinMax(p, "FrontPath", new Vector3(-131.8f, -0.2f, -33.8f), new Vector3(-130.2f, 0.01f, -26f), sidewalk);

            // Outer walls
            WallAlongX(p, "Wall_Front", -34f, -33.8f, -136.2f, -114.8f, h, (-131.8f, -130.2f, 2.1f), (-121.6f, -115.4f, 2.6f));
            WallAlongX(p, "Wall_Back", -46.2f, -46f, -136.2f, -114.8f, h);
            WallAlongZ(p, "Wall_Left", -136.2f, -136f, -46f, -34f, h);
            WallAlongZ(p, "Wall_Right", -115f, -114.8f, -46f, -34f, h);
            WallAlongZ(p, "Wall_Garage", -122.1f, -121.9f, -46f, -34f, h, (-38.6f, -37.4f, 2.1f));

            // Inner walls
            WallAlongX(p, "Wall_Middle", -40.1f, -39.9f, -136f, -122.1f, h, (-131.6f, -130.2f, 2.1f), (-127.7f, -126.3f, 2.1f)); // bedroom door kept clear of the sofa
            WallAlongZ(p, "Wall_LivingOffice", -129.1f, -128.9f, -39.9f, -34f, h, (-37.7f, -36.3f, 2.1f));
            WallAlongZ(p, "Wall_BedKitchen", -129.1f, -128.9f, -46f, -40.1f, h);
            WallAlongZ(p, "Wall_Bathroom", -125.1f, -124.9f, -46f, -40.1f, h, (-43.7f, -42.3f, 2.1f));

            // Bedroom: the bed is where each day ends
            var bed = Block(p, "Bed", new Vector3(-134.3f, 0.25f, -43.6f), new Vector3(1.6f, 0.5f, 2.2f), blue);
            Block(bed.transform.parent, "Pillow", new Vector3(-134.3f, 0.58f, -44.45f), new Vector3(1.2f, 0.16f, 0.4f), white, false);
            bed.AddComponent<Bed>();
            Block(p, "Wardrobe", new Vector3(-135.6f, 1f, -41.0f), new Vector3(0.7f, 2f, 1.4f), wood);
            Block(p, "Nightstand", new Vector3(-134.3f, 0.3f, -45.6f), new Vector3(0.5f, 0.6f, 0.5f), wood);

            // Office: reports on the home computer
            Block(p, "Desk", new Vector3(-125.5f, 0.375f, -34.5f), new Vector3(1.4f, 0.75f, 0.7f), wood);
            var computer = Block(p, "Computer", new Vector3(-125.5f, 1.0f, -34.55f), new Vector3(0.6f, 0.45f, 0.08f), darkMat);
            computer.AddComponent<OfficeComputer>();
            Block(p, "Chair", new Vector3(-125.5f, 0.25f, -35.5f), new Vector3(0.5f, 0.5f, 0.5f), darkMat);

            // Living room
            Block(p, "Sofa", new Vector3(-134.2f, 0.4f, -39.3f), new Vector3(2.2f, 0.8f, 0.9f), green);
            Block(p, "TV", new Vector3(-134.2f, 1.2f, -34.15f), new Vector3(1.4f, 0.8f, 0.1f), darkMat);
            Block(p, "CoffeeTable", new Vector3(-134.2f, 0.22f, -37.6f), new Vector3(1.0f, 0.44f, 0.6f), wood);

            // Kitchen
            Block(p, "KitchenCounter", new Vector3(-127f, 0.45f, -45.6f), new Vector3(3.6f, 0.9f, 0.7f), sidewalk);
            Block(p, "Fridge", new Vector3(-128.5f, 1f, -41.0f), new Vector3(0.8f, 2f, 0.7f), white);

            // Bathroom
            Block(p, "Bathtub", new Vector3(-123.5f, 0.3f, -45.3f), new Vector3(2.6f, 0.6f, 1.2f), white);
            Block(p, "Sink", new Vector3(-124.6f, 0.45f, -41.2f), new Vector3(0.5f, 0.9f, 0.6f), white);

            // Travel point
            var point = new GameObject("TravelPoint_Home");
            point.transform.SetParent(p, false);
            point.transform.position = new Vector3(-125f, 0f, -36f);
            var tp = point.AddComponent<TravelPoint>();
            var arrive = Point(point.transform, "ArriveSpot", new Vector3(-131f, 0f, -31.5f), 180f);
            var car = Point(point.transform, "CarSpot", new Vector3(-118.5f, 0f, -40.5f), 0f);
            var wake = Point(point.transform, "WakeSpot", new Vector3(-132.4f, 0f, -43.6f), 270f);
            SetSerializedEnum(tp, "destination", (int)TravelDestination.Home);
            SetSerialized(tp, "displayName", "Home");
            SetSerialized(tp, "arriveSpot", arrive);
            SetSerialized(tp, "carSpot", car);
            SetSerialized(tp, "wakeSpot", wake);
            var so = new SerializedObject(tp);
            so.FindProperty("arriveRadius").floatValue = 16f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return tp;
        }

        static TravelPoint BuildStoreTravelPoint(Transform p)
        {
            var point = new GameObject("TravelPoint_GroceryStore");
            point.transform.SetParent(p, false);
            point.transform.position = new Vector3(0f, 0f, 4f);
            var tp = point.AddComponent<TravelPoint>();
            var arrive = Point(point.transform, "ArriveSpot", new Vector3(-2.5f, 0f, -2f), 0f);
            var car = Point(point.transform, "CarSpot", new Vector3(-6.25f, 0f, -7.8f), 0f);
            SetSerializedEnum(tp, "destination", (int)TravelDestination.GroceryStore);
            SetSerialized(tp, "displayName", "Grocery Store");
            SetSerialized(tp, "arriveSpot", arrive);
            SetSerialized(tp, "carSpot", car);
            var so = new SerializedObject(tp);
            so.FindProperty("arriveRadius").floatValue = 21f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return tp;
        }

        /// <summary>A wall running along X (thickness along Z) with door openings (x0, x1, door height).</summary>
        static void WallAlongX(Transform p, string name, float z0, float z1, float x0, float x1, float h, params (float a, float b, float doorH)[] doors)
        {
            float x = x0;
            int i = 0;
            foreach (var d in doors)
            {
                if (d.a > x) BlockMinMax(p, $"{name}_{i++}", new Vector3(x, 0f, z0), new Vector3(d.a, h, z1), wall);
                BlockMinMax(p, $"{name}_Lintel_{i++}", new Vector3(d.a, d.doorH, z0), new Vector3(d.b, h, z1), wall);
                x = d.b;
            }
            if (x1 > x) BlockMinMax(p, $"{name}_{i}", new Vector3(x, 0f, z0), new Vector3(x1, h, z1), wall);
        }

        /// <summary>A wall running along Z (thickness along X) with door openings (z0, z1, door height).</summary>
        static void WallAlongZ(Transform p, string name, float x0, float x1, float z0, float z1, float h, params (float a, float b, float doorH)[] doors)
        {
            float z = z0;
            int i = 0;
            foreach (var d in doors)
            {
                if (d.a > z) BlockMinMax(p, $"{name}_{i++}", new Vector3(x0, 0f, z), new Vector3(x1, h, d.a), wall);
                BlockMinMax(p, $"{name}_Lintel_{i++}", new Vector3(x0, d.doorH, d.a), new Vector3(x1, h, d.b), wall);
                z = d.b;
            }
            if (z1 > z) BlockMinMax(p, $"{name}_{i}", new Vector3(x0, 0f, z), new Vector3(x1, h, z1), wall);
        }

        static void WriteVectors(SerializedProperty array, List<Vector4> values)
        {
            array.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) array.GetArrayElementAtIndex(i).vector4Value = values[i];
        }

        // ------------------------------------------------------------------ car

        static GameObject CreateCarPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CarPath);
            if (existing != null) return existing;
            EnsureFolder("Assets/_Project/Prefabs/Vehicles");

            var glass = Material("M_Greybox_Glass", new Color(0.2f, 0.25f, 0.32f));
            var lamp = Material("M_Greybox_Headlight", new Color(1f, 0.95f, 0.7f));
            var tail = Material("M_Greybox_Taillight", new Color(0.85f, 0.15f, 0.15f));
            var root = new GameObject("GB_PlayerCar_Hatchback");

            // Small hatchback, 3.9 m x 1.7 m, nose towards +Z
            Block(root.transform, "Body", new Vector3(0f, 0.6f, 0f), new Vector3(1.7f, 0.6f, 3.9f), carPaint, false);
            Block(root.transform, "Cabin", new Vector3(0f, 1.17f, -0.35f), new Vector3(1.5f, 0.55f, 2.1f), carPaint, false);
            Block(root.transform, "Windscreen", new Vector3(0f, 1.17f, 0.71f), new Vector3(1.4f, 0.45f, 0.03f), glass, false);
            Block(root.transform, "RearWindow", new Vector3(0f, 1.17f, -1.41f), new Vector3(1.4f, 0.45f, 0.03f), glass, false);
            Block(root.transform, "SideWindows", new Vector3(0f, 1.2f, -0.35f), new Vector3(1.52f, 0.35f, 1.8f), glass, false);
            foreach (float x in new[] { -0.6f, 0.6f })
            {
                Block(root.transform, "Headlight", new Vector3(x, 0.7f, 1.95f), new Vector3(0.35f, 0.15f, 0.04f), lamp, false);
                Block(root.transform, "Taillight", new Vector3(x, 0.75f, -1.95f), new Vector3(0.3f, 0.12f, 0.04f), tail, false);
            }

            var steering = new List<Transform>();
            var meshes = new List<Transform>();
            foreach (float z in new[] { 1.25f, -1.25f })
                foreach (float x in new[] { -0.82f, 0.82f })
                {
                    var pivot = new GameObject(z > 0f ? "FrontWheel" : "RearWheel").transform;
                    pivot.SetParent(root.transform, false);
                    pivot.localPosition = new Vector3(x, 0.32f, z);
                    var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name = "Wheel";
                    Object.DestroyImmediate(wheel.GetComponent<Collider>());
                    wheel.transform.SetParent(pivot, false);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheel.transform.localScale = new Vector3(0.64f, 0.11f, 0.64f);
                    wheel.GetComponent<Renderer>().sharedMaterial = darkMat;
                    meshes.Add(wheel.transform);
                    if (z > 0f) steering.Add(pivot);
                }

            var seat = new GameObject("Seat").transform;
            seat.SetParent(root.transform, false);
            seat.localPosition = new Vector3(-0.35f, 0.2f, -0.2f);

            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.85f, 0f);
            body.size = new Vector3(1.7f, 1.1f, 3.9f);

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.mass = 1100f;

            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, 0.8f, 0f);
            obstacle.size = new Vector3(1.8f, 1.6f, 4.0f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            var car = root.AddComponent<CarController>();
            SetSerialized(car, "body", body);
            SetSerialized(car, "seat", seat);
            SetSerializedArray(car, "steeringWheels", steering);
            SetSerializedArray(car, "wheelMeshes", meshes);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CarPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ UI

        static GameObject CreateDrivingHud()
        {
            EnsureFolder("Assets/_Project/Prefabs/UI");
            var root = new GameObject("UI_DrivingHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12; // above the mobile HUD, under the phone
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            var hud = root.AddComponent<DrivingHUD>();
            SetSerialized(hud, "roundedSprite", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));
            SetSerialized(hud, "knobSprite", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, DrivingHudPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>The phone now builds its own screens in code; it only needs sprites, and the old window goes.</summary>
        static void UpdatePhonePrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PhonePath);
            if (root == null) return;
            var old = root.transform.Find("Window");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var phone = root.GetComponent<PhoneUI>();
            if (phone != null)
            {
                SetSerialized(phone, "roundedSprite", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));
                SetSerialized(phone, "knobSprite", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"));
            }
            PrefabUtility.SaveAsPrefabAsset(root, PhonePath);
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
