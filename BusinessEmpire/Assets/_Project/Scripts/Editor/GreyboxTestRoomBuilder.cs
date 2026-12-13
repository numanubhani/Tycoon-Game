using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Builds the M1 greybox test room: Tools > Greybox > Build M1 Test Room.
    /// Safe to run again: materials and prefabs are reused, the scene is rebuilt.
    /// Every material, prefab and the scene are saved as separate asset files.
    /// </summary>
    public static class GreyboxTestRoomBuilder
    {
        const string MaterialDir = "Assets/_Project/Materials/Greybox";
        const string PrefabDir   = "Assets/_Project/Prefabs/Greybox";
        const string ScenePath   = "Assets/_Project/Scenes/Prototypes/M1_TestRoom.unity";
        const string ShaderName  = "BusinessEmpire/GreyboxGrid";

        // Colour code (see Greybox plan sheet):
        // grey = walls/buildings, blue = interactive, green = spawn/event, red = off-limits.
        static readonly Color Grey   = new Color(0.62f, 0.62f, 0.62f);
        static readonly Color Blue   = new Color(0.36f, 0.56f, 0.86f);
        static readonly Color Green  = new Color(0.42f, 0.74f, 0.46f);
        static readonly Color Red    = new Color(0.86f, 0.36f, 0.36f);
        static readonly Color Player = new Color(0.95f, 0.72f, 0.28f);

        [MenuItem("Tools/Greybox/Build M1 Test Room")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // ---- Materials (one file each) ----
            var grey   = GetOrCreateMaterial("M_Greybox_Grey", Grey);
            var blue   = GetOrCreateMaterial("M_Greybox_Blue", Blue);
            var green  = GetOrCreateMaterial("M_Greybox_Green", Green);
            var red    = GetOrCreateMaterial("M_Greybox_Red", Red);
            var player = GetOrCreateMaterial("M_Greybox_Player", Player);

            // ---- Prefabs (one file each, pivot on the floor) ----
            var shelf   = GetOrCreateBoxPrefab("GB_Shelf_1m2", new Vector3(1.2f, 1.8f, 0.5f), blue);
            var counter = GetOrCreateBoxPrefab("GB_Counter_2m", new Vector3(2.0f, 1.0f, 0.8f), blue);
            var box     = GetOrCreateBoxPrefab("GB_ProductBox_30cm", new Vector3(0.3f, 0.3f, 0.3f), blue);

            // ---- Scene ----
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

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
            camGO.transform.position = new Vector3(0f, 7f, -15f);
            camGO.transform.LookAt(new Vector3(0f, 0f, -2f));

            // Room: 20 x 20 m, walls 3.5 m tall
            var env = new GameObject("Environment");
            Block(env, "Floor",  new Vector3(0f, -0.1f, 0f),   new Vector3(20f, 0.2f, 20f), grey);
            Block(env, "Wall_N", new Vector3(0f, 1.75f, 10.1f),  new Vector3(20.4f, 3.5f, 0.2f), grey);
            Block(env, "Wall_S", new Vector3(0f, 1.75f, -10.1f), new Vector3(20.4f, 3.5f, 0.2f), grey);
            Block(env, "Wall_E", new Vector3(10.1f, 1.75f, 0f),  new Vector3(0.2f, 3.5f, 20f), grey);
            Block(env, "Wall_W", new Vector3(-10.1f, 1.75f, 0f), new Vector3(0.2f, 3.5f, 20f), grey);

            // Storage room (NE corner) with a 1 m x 2.1 m door
            Block(env, "Storage_Wall_W",      new Vector3(7f, 1.75f, 7f),    new Vector3(0.2f, 3.5f, 6f), grey);
            Block(env, "Storage_Wall_S_A",    new Vector3(7.5f, 1.75f, 4f),  new Vector3(1f, 3.5f, 0.2f), grey);
            Block(env, "Storage_Wall_S_B",    new Vector3(9.5f, 1.75f, 4f),  new Vector3(1f, 3.5f, 0.2f), grey);
            Block(env, "Storage_Door_Lintel", new Vector3(8.5f, 2.8f, 4f),   new Vector3(1f, 1.4f, 0.2f), grey);

            // Movement tests: 15 degree ramp + platform, and three step heights
            var ramp = Block(env, "Test_Ramp_15deg", new Vector3(-8f, 0.42f, -4f), new Vector3(2f, 0.2f, 4f), grey);
            ramp.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);
            Block(env, "Test_Ramp_Platform", new Vector3(-8f, 0.5175f, -1f), new Vector3(2f, 1.035f, 2f), grey);
            Block(env, "Test_Step_15cm", new Vector3(-5f, 0.075f, -7f),  new Vector3(1f, 0.15f, 1f), grey);
            Block(env, "Test_Step_30cm", new Vector3(-5f, 0.15f, -5.5f), new Vector3(1f, 0.3f, 1f), grey);
            Block(env, "Test_Step_45cm_TooHigh", new Vector3(-5f, 0.225f, -4f), new Vector3(1f, 0.45f, 1f), grey);

            // Camera test: narrow 1.2 m corridor
            Block(env, "Test_Corridor_L", new Vector3(5f, 1.75f, -7.5f),   new Vector3(0.2f, 3.5f, 4f), grey);
            Block(env, "Test_Corridor_R", new Vector3(6.4f, 1.75f, -7.5f), new Vector3(0.2f, 3.5f, 4f), grey);

            // Store props: 3 rows of 4 shelves with 1.75 m aisles, a checkout, boxes
            var props = new GameObject("Props");
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4; i++)
                    Place(shelf, props, new Vector3(-6f + i * 1.2f, 0f, 2f + row * 2.25f));
            Place(counter, props, new Vector3(3.5f, 0f, -3f), 90f);
            Place(box, props, new Vector3(3.5f, 1f, -3.5f));
            Place(box, props, new Vector3(8.5f, 0f, 8f));
            Place(box, props, new Vector3(9.0f, 0f, 8f));
            Place(box, props, new Vector3(8.5f, 0.3f, 8f));

            // Markers (no colliders)
            var markers = new GameObject("Markers");
            Block(markers, "PlayerSpawn", new Vector3(0f, 0.01f, -7f), new Vector3(1f, 0.02f, 1f), green, false);
            Block(markers, "OffLimits_Zone", new Vector3(8f, 0.01f, -8f), new Vector3(2f, 0.02f, 2f), red, false);

            // Player placeholder: 1.8 m capsule with a CharacterController
            var playerGO = new GameObject("Player");
            playerGO.transform.position = new Vector3(0f, 0f, -7f);
            var cc = playerGO.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(playerGO.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            body.GetComponent<Renderer>().sharedMaterial = player;
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "FacingMarker";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(playerGO.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.5f, 0.35f);
            nose.transform.localScale = new Vector3(0.2f, 0.1f, 0.2f);
            nose.GetComponent<Renderer>().sharedMaterial = player;

            // Occluder/Occludee static flags are deprecated in Unity 6.7 (GPU occlusion culling replaces them).
            const StaticEditorFlags staticFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
                                                  StaticEditorFlags.ReflectionProbeStatic;
            SetStaticRecursive(env, staticFlags);
            SetStaticRecursive(props, staticFlags);

            // Wire up the player controller, camera and mobile HUD.
            PlayerRigBuilder.SetupInActiveScene();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Greybox] M1 test room built: " + ScenePath);
        }

        static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[Greybox] Shader '{ShaderName}' not found, falling back to URP Lit.");
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_LineColor")) mat.SetColor("_LineColor", color * 0.6f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject GetOrCreateBoxPrefab(string name, Vector3 size, Material mat)
        {
            string path = $"{PrefabDir}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var root = new GameObject(name);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            body.transform.localScale = size;
            body.GetComponent<Renderer>().sharedMaterial = mat;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject Block(GameObject parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void Place(GameObject prefab, GameObject parent, Vector3 position, float rotationY = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
        }

        static void SetStaticRecursive(GameObject root, StaticEditorFlags flags)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                // Objects that can be picked up must stay dynamic.
                if (t.GetComponentInParent<BusinessEmpire.Player.PickupItem>() != null) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }
        }

        static void AddSceneToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
