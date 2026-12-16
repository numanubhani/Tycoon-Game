using System.Collections.Generic;
using System.IO;
using BusinessEmpire.Art;
using BusinessEmpire.Business;
using BusinessEmpire.Inventory;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Store art pass (Tools > Greybox > Store Graphics > ...):
    /// 1) Build: textures + materials, tiled floor / plaster / wood walls, ceiling with light panels,
    ///    shelf, fridge, produce-stand and checkout models, colourful products, glass windows,
    ///    sign, plants, light probes, reflection probes, glow + colour post-processing.
    /// 2) Bake lighting: baked area lights from the ceiling panels (only the store is lightmapped,
    ///    the sun stays real-time for the day / night cycle).
    /// Textures come from ArtSource/generate_store_textures.py (procedural, no downloads).
    /// Safe to run again: everything it adds lives under "Art" objects that are rebuilt.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class StoreGraphicsBuilder
    {
        const string Root = "Assets/_Project/Art/Store";
        const string TexDir = Root + "/Textures";
        const string MatDir = Root + "/Materials";
        const string MeshDir = Root + "/Meshes";
        const float WallHeight = 3.5f;
        const float CeilingY = WallHeight - 0.05f;   // ceiling underside, 5 cm below the wall tops

        static readonly Color WarmLight = new Color(1f, 0.86f, 0.7f);

        [MenuItem("Tools/Greybox/Store Graphics/1. Build store graphics")]
        public static void BuildFromMenu()
        {
            Build();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Tools/Greybox/Store Graphics/2. Bake store lighting")]
        public static void BakeFromMenu() => StartBake();

        // =====================================================================
        public static void Build()
        {
            var store = Object.FindAnyObjectByType<Store>();
            if (store == null) { Debug.LogError("[StoreGfx] Open the grocery store scene first."); return; }
            EnsureFolder(MatDir); EnsureFolder(MeshDir);
            ImportTextures();
            var m = new Mats();

            var structure = store.transform.Find("Structure");
            DressStructure(structure, m);
            var art = FreshGroup(store.transform, "Art");
            BuildCeiling(art, m);
            BuildWainscot(art, m);
            BuildWindows(art, m);
            DressFixtures(store, m);
            BuildSign(art, m);
            BuildPlants(art, m, "Plants", new[] { new Vector3(-7.0f, 0f, 0.55f), new Vector3(7.05f, 0f, 0.6f), new Vector3(7.15f, 0f, 12.6f), new Vector3(3.2f, 0f, 13.5f) });
            BuildFacade(art, m);
            BuildCounterDecor(art, m);
            BuildStorageRacks(store, art, m);
            BuildOfficeScreen(art, m);
            BuildProbes(store, art);
            SetupLightingFlags(store);
            SetupPostProcessing();
            SetupLightingSettings();
            CheckoutLoopBuilder.BakeNavMesh();   // racks changed the storage-room footprint
            EditorSceneManager.MarkSceneDirty(store.gameObject.scene);
            Debug.Log("[StoreGfx] Store graphics built. Next: Tools > Greybox > Store Graphics > 2. Bake store lighting.");
        }

        // ---------------------------------------------------------------- textures + materials
        static void ImportTextures()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                bool sign = path.Contains("Sign");
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = sign || path.Contains("Products") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.anisoLevel = path.Contains("Floor") ? 4 : 2;
                ti.maxTextureSize = path.Contains("Products") ? 2048 : 1024;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        class Mats
        {
            public Material Floor, Plaster, Ceiling, WoodLight, WoodDark, Metal, White, Dark, LightPanel, Glass,
                            FridgeGlow, Products, Sign, Screen, Leaf, Pot, Stone, Belt, CoveLight,
                            NeonSuperMart, NeonOpen, Awning, Poster, Fascia, Lamp, TvScreen;

            public Mats()
            {
                Floor = Lit("M_Store_Floor", Tex("T_Store_FloorTile"), Color.white, 0.82f);
                Plaster = Lit("M_Store_Plaster", Tex("T_Store_Plaster"), Color.white, 0.2f);
                Ceiling = Lit("M_Store_Ceiling", Tex("T_Store_Ceiling"), Color.white, 0.1f);
                WoodLight = Lit("M_Store_WoodLight", Tex("T_Store_WoodLight"), Color.white, 0.45f);
                WoodDark = Lit("M_Store_WoodDark", Tex("T_Store_WoodDark"), Color.white, 0.5f);
                Metal = Lit("M_Store_Metal", Tex("T_Store_Metal"), Color.white, 0.55f, 0.6f);
                White = Lit("M_Store_WhiteEnamel", null, new Color(0.93f, 0.94f, 0.95f), 0.7f);
                Dark = Lit("M_Store_DarkPlastic", null, new Color(0.12f, 0.13f, 0.15f), 0.55f);
                Stone = Lit("M_Store_CounterTop", null, new Color(0.9f, 0.88f, 0.84f), 0.75f);
                Belt = Lit("M_Store_Belt", null, new Color(0.08f, 0.08f, 0.09f), 0.3f);
                LightPanel = Emissive("M_Store_LightPanel", null, Color.white, WarmLight * 6f);
                CoveLight = Emissive("M_Store_CoveLight", null, new Color(1f, 0.8f, 0.5f), new Color(1f, 0.7f, 0.35f) * 4f);
                FridgeGlow = Emissive("M_Store_FridgeGlow", null, new Color(0.85f, 0.92f, 1f), new Color(0.75f, 0.85f, 1f) * 1.6f);
                Screen = Emissive("M_Store_TillScreen", null, new Color(0.2f, 0.45f, 0.9f), new Color(0.25f, 0.55f, 1f) * 1.5f);
                Products = Lit("M_Store_Products", Tex("T_Store_Products"), Color.white, 0.35f);
                Sign = Emissive("M_Store_Sign", Tex("T_Store_Sign"), Color.white, Color.white * 2.4f, Tex("T_Store_Sign_Emission"));
                Leaf = Lit("M_Store_Leaf", null, new Color(0.22f, 0.5f, 0.2f), 0.35f);
                Pot = Lit("M_Store_PlantPot", null, new Color(0.95f, 0.95f, 0.93f), 0.6f);
                NeonSuperMart = Neon("M_Store_NeonSuperMart", Tex("T_Store_NeonSuperMart"), new Color(1f, 0.25f, 0.7f) * 5f);
                NeonOpen = Neon("M_Store_NeonOpen", Tex("T_Store_NeonOpen"), new Color(0.2f, 1f, 0.45f) * 4f);
                Awning = Lit("M_Store_Awning", Tex("T_Store_Awning"), Color.white, 0.3f);
                Poster = Lit("M_Store_Poster", Tex("T_Store_Poster"), Color.white, 0.35f);
                Fascia = Lit("M_Store_Fascia", null, new Color(0.11f, 0.12f, 0.15f), 0.45f);
                Lamp = Emissive("M_Store_WallLamp", null, new Color(1f, 0.9f, 0.7f), new Color(1f, 0.8f, 0.5f) * 4f);
                TvScreen = Unlit("M_Store_TvScreen", new Color(0.02f, 0.03f, 0.05f));
                Glass = Lit("M_Store_Glass", null, new Color(0.75f, 0.88f, 0.95f, 0.22f), 0.95f, 0f, transparent: true);
            }
        }

        static Material Lit(string name, Texture2D tex, Color color, float smooth, float metal = 0f, bool transparent = false)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetFloat("_ZWrite", 1f);
                mat.renderQueue = -1;
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Neon: letters only (alpha clip) that glow; no shadows.</summary>
        static Material Neon(string name, Texture2D tex, Color emission)
        {
            var mat = Emissive(name, tex, Color.white, emission, tex);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.4f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Unlit(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find("Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Emissive(string name, Texture2D tex, Color baseColor, Color emission, Texture2D emissionMap = null)
        {
            var mat = Lit(name, tex, baseColor, 0.5f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.SetTexture("_EmissionMap", emissionMap != null ? emissionMap : tex);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- meshes
        static Mesh SaveMesh(Mesh mesh, string name, bool lightmapUvs)
        {
            if (lightmapUvs)
            {
                var p = new UnwrapParam();
                UnwrapParam.SetDefaults(out p);
                Unwrapping.GenerateSecondaryUVSet(mesh, p);
            }
            string path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = name;
                EditorUtility.SetDirty(existing);
                return existing;
            }
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Unit cube with UVs sized for the object's real (scaled) size.</summary>
        static Mesh ScaledUvCube(Vector3 realSize, float metres)
        {
            string key = $"Cube_{realSize.x:0.##}x{realSize.y:0.##}x{realSize.z:0.##}_{metres:0.##}m".Replace(',', '.');
            var b = new BoxMeshBuilder();
            b.AddScaledUvBox(Vector3.zero, Vector3.one, realSize, metres);
            return SaveMesh(b.Build(key), key, true);
        }

        /// <summary>Mesh with one sub-mesh per builder (one material each).</summary>
        static Mesh Combine(string name, bool lightmapUvs, params BoxMeshBuilder[] parts)
        {
            var list = new List<CombineInstance>();
            var temp = new List<Mesh>();
            foreach (var part in parts)
            {
                var pm = part.Build(name + "_part");
                temp.Add(pm);
                list.Add(new CombineInstance { mesh = pm, transform = Matrix4x4.identity });
            }
            var mesh = new Mesh();
            mesh.CombineMeshes(list.ToArray(), false, false);
            foreach (var t in temp) Object.DestroyImmediate(t);
            return SaveMesh(mesh, name, lightmapUvs);
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            MakeStatic(go);
            return go;
        }

        static void MakeStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                                       StaticEditorFlags.ReflectionProbeStatic);
        }

        static Transform FreshGroup(Transform parent, string name)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Transform FreshChild(Transform parent, string name) => FreshGroup(parent, name);

        // ---------------------------------------------------------------- walls / floor
        static void DressStructure(Transform structure, Mats m)
        {
            foreach (var r in structure.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name;
                string parent = r.transform.parent != null ? r.transform.parent.name : "";
                Material mat; float metres;
                if (n == "Floor") { mat = m.Floor; metres = 1.2f; }
                else if (parent.Contains("_Frame")) { mat = m.WoodDark; metres = 1.2f; }
                else if (n.StartsWith("Partition")) { mat = m.WoodLight; metres = 1.2f; }
                else if (n.Contains("Marking")) continue;
                else { mat = m.Plaster; metres = 2f; }
                r.sharedMaterial = mat;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = ScaledUvCube(r.transform.lossyScale, metres);
                MakeStatic(r.gameObject);
            }
        }

        static void BuildCeiling(Transform art, Mats m)
        {
            var b = new BoxMeshBuilder();
            b.AddBox(Vector3.zero, new Vector3(15.4f, 0.06f, 19.4f), 1.2f);
            var go = MeshObject("Ceiling", art, SaveMesh(b.Build("Store_Ceiling"), "Store_Ceiling", true), m.Ceiling);
            go.transform.localPosition = new Vector3(0f, CeilingY + 0.03f, 9.5f);   // overlaps the wall tops: no light leaks at the seam
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided; // keeps the sun out
            var col = go.AddComponent<BoxCollider>();                                    // keeps the camera inside
            col.size = new Vector3(15.4f, 0.06f, 19.4f);

            // light panels + baked area lights
            var lights = new GameObject("CeilingLights").transform;
            lights.SetParent(art, false);
            var pb = new BoxMeshBuilder();
            pb.AddBox(Vector3.zero, new Vector3(0.62f, 0.03f, 1.22f));
            var panelMesh = SaveMesh(pb.Build("Store_LightPanel"), "Store_LightPanel", true);
            var spots = new List<Vector3>();
            foreach (float x in new[] { -5.4f, -1.8f, 1.8f, 5.4f })
                foreach (float z in new[] { 2.2f, 5.4f, 8.6f, 11.8f })
                    spots.Add(new Vector3(x, 0f, z));
            spots.Add(new Vector3(1.4f, 0f, 16.6f));   // storage room
            spots.Add(new Vector3(5.2f, 0f, 16.6f));
            spots.Add(new Vector3(-4.8f, 0f, 16.6f));  // office
            int i = 0;
            foreach (var s in spots)
            {
                var panel = MeshObject("Panel_" + i, lights, panelMesh, m.LightPanel);
                panel.transform.localPosition = new Vector3(s.x, CeilingY - 0.015f, s.z);
                panel.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var lgo = new GameObject("AreaLight_" + i);
                lgo.transform.SetParent(lights, false);
                lgo.transform.localPosition = new Vector3(s.x, CeilingY - 0.04f, s.z);
                lgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Rectangle;
                l.lightmapBakeType = LightmapBakeType.Baked;
                l.areaSize = new Vector2(0.6f, 1.2f);
                l.color = WarmLight;
                l.intensity = s.z > 14f ? 3.5f : 4.8f;
                l.shadows = LightShadows.Soft;
                l.range = 9f;
                i++;
            }
        }

        static void Panel(BoxMeshBuilder b, Vector3 min, Vector3 max)
        {
            b.AddBox((min + max) * 0.5f, max - min, 1.2f);
        }

        static void BuildWainscot(Transform art, Mats m)
        {
            // warm wood panelling on the lower walls of the shop floor + a dark cap rail
            var wood = new BoxMeshBuilder();
            var rail = new BoxMeshBuilder();
            const float h = 1.1f, t = 0.03f;
            Panel(wood, new Vector3(-7.5f, 0f, 0f), new Vector3(-7.5f + t, h, 14f));     // left wall
            Panel(wood, new Vector3(7.5f - t, 0f, 0f), new Vector3(7.5f, h, 14f));       // right wall
            Panel(wood, new Vector3(1f, 0f, 0f), new Vector3(7.5f, h, t));               // front wall, right of the door
            Panel(rail, new Vector3(-7.5f, h, 0f), new Vector3(-7.5f + 0.05f, h + 0.06f, 14f));
            Panel(rail, new Vector3(7.5f - 0.05f, h, 0f), new Vector3(7.5f, h + 0.06f, 14f));
            Panel(rail, new Vector3(1f, h, 0f), new Vector3(7.5f, h + 0.06f, 0.05f));
            // dark skirting along the partition wall
            Panel(rail, new Vector3(-7.5f, 0f, 13.97f), new Vector3(5.6f, 0.12f, 14f));
            MeshObject("Wainscot", art, Combine("Store_Wainscot", true, wood, rail), m.WoodLight, m.WoodDark);

            // warm LED strips along the top of the walls (glow + a little baked light)
            var cove = new BoxMeshBuilder();
            Panel(cove, new Vector3(-7.5f, 3.38f, 0.2f), new Vector3(-7.44f, 3.42f, 13.9f));
            Panel(cove, new Vector3(7.44f, 3.38f, 0.2f), new Vector3(7.5f, 3.42f, 13.9f));
            Panel(cove, new Vector3(-7.4f, 3.38f, 13.94f), new Vector3(5.5f, 3.42f, 14f));
            var strips = MeshObject("CoveLights", art, SaveMesh(cove.Build("Store_CoveLights"), "Store_CoveLights", true), m.CoveLight);
            strips.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildWindows(Transform art, Mats m)
        {
            var b = new BoxMeshBuilder();
            b.AddBox(new Vector3(-4.15f, 1.75f, -0.1f), new Vector3(5.3f, 1.5f, 0.02f));
            var go = MeshObject("WindowGlass", art, SaveMesh(b.Build("Store_WindowGlass"), "Store_WindowGlass", false), m.Glass);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // window frame bars
            var f = new BoxMeshBuilder();
            foreach (float x in new[] { -6.8f, -5.03f, -3.27f, -1.5f })
                f.AddBox(new Vector3(x, 1.75f, -0.1f), new Vector3(0.06f, 1.5f, 0.08f), 1.2f);
            f.AddBox(new Vector3(-4.15f, 1.0f, -0.1f), new Vector3(5.3f, 0.06f, 0.1f), 1.2f);
            f.AddBox(new Vector3(-4.15f, 2.5f, -0.1f), new Vector3(5.3f, 0.06f, 0.1f), 1.2f);
            MeshObject("WindowFrames", art, SaveMesh(f.Build("Store_WindowFrames"), "Store_WindowFrames", true), m.WoodDark);
        }

        // ---------------------------------------------------------------- shelves / fridges / stands / checkout
        static void DressFixtures(Store store, Mats m)
        {
            var shelfMesh = ShelfModel();
            var fridgeMesh = FridgeModel(out var fridgeGlass);
            var produceMesh = ProduceStandModel();
            int seed = 1;
            foreach (var section in store.GetComponentsInChildren<ShelfSection>(true))
            {
                var visual = section.GetComponent<ShelfStockVisual>();
                if (visual != null) Object.DestroyImmediate(visual); // product packs show the stock now

                foreach (Transform fixture in section.transform)
                {
                    var body = fixture.Find("Body");
                    if (body == null) continue;
                    var bodyRenderer = body.GetComponent<MeshRenderer>();
                    if (bodyRenderer != null) bodyRenderer.enabled = false; // keep its collider, hide the grey box
                    var old = fixture.Find("Model");
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    var oldProducts = fixture.GetComponent<ShelfProductDisplay>();
                    if (oldProducts != null) Object.DestroyImmediate(oldProducts);

                    ProductDisplayKind kind;
                    if (fixture.name.Contains("Fridge"))
                    {
                        kind = ProductDisplayKind.Fridge;
                        MeshObject("Model", fixture, fridgeMesh, m.White, m.FridgeGlow, m.Metal);
                        var glass = MeshObject("Glass", fixture.Find("Model"), fridgeGlass, m.Glass);
                        GameObjectUtility.SetStaticEditorFlags(glass, StaticEditorFlags.BatchingStatic);
                        glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                    else if (fixture.name.Contains("Produce"))
                    {
                        kind = ProductDisplayKind.ProduceStand;
                        MeshObject("Model", fixture, produceMesh, m.WoodLight, m.WoodDark);
                    }
                    else
                    {
                        kind = ProductDisplayKind.Shelf;
                        MeshObject("Model", fixture, shelfMesh, m.WoodDark, m.WoodLight);
                    }
                    var display = fixture.gameObject.AddComponent<ShelfProductDisplay>();
                    display.Kind = kind;
                    display.ProductMaterial = m.Products;
                    display.Seed = seed++ * 7919;
                }
            }

            // checkout counter
            var checkout = store.GetComponentInChildren<CheckoutCounter>(true);
            if (checkout != null)
            {
                var body = checkout.transform.Find("Body");
                if (body != null && body.TryGetComponent(out MeshRenderer br)) br.enabled = false;
                var old = checkout.transform.Find("Model");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                MeshObject("Model", checkout.transform, CheckoutModel(), m.WoodDark, m.Stone, m.Belt, m.Dark, m.Screen);
                var oldScreen = checkout.GetComponent<TillScreen>();
                if (oldScreen != null) Object.DestroyImmediate(oldScreen);
                checkout.gameObject.AddComponent<TillScreen>();
            }

            // back of house: metal racks, wooden desk
            var back = store.transform.Find("BackOfHouse");
            if (back != null)
                foreach (var r in back.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name != "Body") continue;
                    r.sharedMaterial = r.transform.parent.name.Contains("Desk") ? m.WoodDark : r.transform.parent.name.Contains("Pallet") ? m.WoodLight : m.Metal;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null) mf.sharedMesh = ScaledUvCube(r.transform.lossyScale, 1.2f);
                    MakeStatic(r.gameObject);
                }
        }

        /// <summary>1.2 m gondola shelf: dark frame (sub-mesh 0) + light boards (sub-mesh 1). Front = +Z.</summary>
        static Mesh ShelfModel()
        {
            var frame = new BoxMeshBuilder();
            var boards = new BoxMeshBuilder();
            frame.AddBox(new Vector3(0f, 0.9f, -0.23f), new Vector3(1.2f, 1.8f, 0.04f), 1.2f);      // back
            frame.AddBox(new Vector3(-0.585f, 0.9f, 0f), new Vector3(0.03f, 1.8f, 0.5f), 1.2f);     // sides
            frame.AddBox(new Vector3(0.585f, 0.9f, 0f), new Vector3(0.03f, 1.8f, 0.5f), 1.2f);
            frame.AddBox(new Vector3(0f, 0.06f, 0.02f), new Vector3(1.2f, 0.12f, 0.46f), 1.2f);     // plinth
            frame.AddBox(new Vector3(0f, 1.79f, 0f), new Vector3(1.2f, 0.03f, 0.5f), 1.2f);         // top
            foreach (float y in new[] { 0.565f, 0.995f, 1.425f })
            {
                boards.AddBox(new Vector3(0f, y - 0.0125f, -0.01f), new Vector3(1.14f, 0.025f, 0.44f), 1.2f);
                frame.AddBox(new Vector3(0f, y - 0.04f, 0.215f), new Vector3(1.14f, 0.05f, 0.012f), 1.2f); // price rail
            }
            boards.AddBox(new Vector3(0f, 0.1325f, -0.01f), new Vector3(1.14f, 0.025f, 0.44f), 1.2f);
            return Combine("Store_Shelf_1m2", true, frame, boards);
        }

        /// <summary>2 m drinks / dairy fridge: white body, glowing back panel, metal shelves + separate glass door mesh.</summary>
        static Mesh FridgeModel(out Mesh glassMesh)
        {
            var body = new BoxMeshBuilder();
            var glow = new BoxMeshBuilder();
            var metal = new BoxMeshBuilder();
            body.AddBox(new Vector3(-0.97f, 1f, 0f), new Vector3(0.06f, 2f, 0.8f));
            body.AddBox(new Vector3(0.97f, 1f, 0f), new Vector3(0.06f, 2f, 0.8f));
            body.AddBox(new Vector3(0f, 1.925f, 0f), new Vector3(2f, 0.15f, 0.8f));
            body.AddBox(new Vector3(0f, 0.06f, 0f), new Vector3(2f, 0.12f, 0.8f));
            body.AddBox(new Vector3(0f, 1f, 0.37f), new Vector3(0.05f, 1.7f, 0.06f));              // door mullion
            glow.AddBox(new Vector3(0f, 0.985f, -0.38f), new Vector3(1.88f, 1.73f, 0.04f));        // lit back panel
            glow.AddBox(new Vector3(0f, 1.925f, 0.405f), new Vector3(1.7f, 0.07f, 0.01f));          // header light strip
            foreach (float y in new[] { 0.14f, 0.56f, 0.98f, 1.40f })
                metal.AddBox(new Vector3(0f, y, -0.02f), new Vector3(1.88f, 0.02f, 0.68f));
            var g = new BoxMeshBuilder();
            g.AddBox(new Vector3(0f, 0.985f, 0.385f), new Vector3(1.88f, 1.73f, 0.01f));
            glassMesh = SaveMesh(g.Build("Store_FridgeGlass"), "Store_FridgeGlass", false);
            return Combine("Store_Fridge_2m", true, body, glow, metal);
        }

        /// <summary>1.5 m produce table with 3 x 2 crates (the fruit itself comes from ShelfProductDisplay).</summary>
        static Mesh ProduceStandModel()
        {
            var table = new BoxMeshBuilder();
            var crates = new BoxMeshBuilder();
            table.AddBox(new Vector3(0f, 0.42f, 0f), new Vector3(1.5f, 0.84f, 1.0f), 1.2f);
            for (int cx = 0; cx < 3; cx++)
                for (int cz = 0; cz < 2; cz++)
                    crates.AddBox(new Vector3(-0.48f + cx * 0.48f, 0.89f, -0.24f + cz * 0.48f), new Vector3(0.46f, 0.1f, 0.46f), 1.2f);
            return Combine("Store_ProduceStand", true, table, crates);
        }

        /// <summary>
        /// Checkout in the counter's own frame: 2 m long along local X, 0.8 m wide along Z,
        /// cashier on the +Z side, customers on -Z. Wood body, light top, dark belt on the
        /// customer side, till with a monitor facing the cashier (the bill is drawn on it by TillScreen).
        /// </summary>
        static Mesh CheckoutModel()
        {
            var wood = new BoxMeshBuilder();
            var top = new BoxMeshBuilder();
            var belt = new BoxMeshBuilder();
            var till = new BoxMeshBuilder();
            var screen = new BoxMeshBuilder();
            wood.AddBox(new Vector3(0f, 0.45f, 0f), new Vector3(1.98f, 0.9f, 0.78f), 1.2f);
            top.AddBox(new Vector3(0f, 0.92f, 0f), new Vector3(2.06f, 0.04f, 0.86f), 1.2f);
            belt.AddBox(new Vector3(-0.3f, 0.95f, -0.17f), new Vector3(1.3f, 0.02f, 0.42f), 1.2f);
            till.AddBox(new Vector3(0.65f, 1.0f, 0.2f), new Vector3(0.34f, 0.12f, 0.32f));       // till drawer
            till.AddBox(new Vector3(0.65f, 1.13f, 0.22f), new Vector3(0.05f, 0.26f, 0.05f));     // monitor stand
            till.AddBox(new Vector3(0.65f, 1.36f, 0.235f), new Vector3(0.51f, 0.37f, 0.04f));    // monitor bezel
            screen.AddBox(new Vector3(0.65f, 1.36f, 0.25f), new Vector3(0.46f, 0.33f, 0.025f));  // screen
            return Combine("Store_Checkout", true, wood, top, belt, till, screen);
        }

        // ---------------------------------------------------------------- sign + plants
        static void BuildSign(Transform art, Mats m)
        {
            var b = new BoxMeshBuilder();
            b.AddPictureBox(Vector3.zero, new Vector3(3.6f, 0.79f, 0.04f));
            var go = MeshObject("StoreSign", art, SaveMesh(b.Build("Store_Sign"), "Store_Sign", true), m.Sign);
            go.transform.localPosition = new Vector3(-2.5f, 2.74f, 13.97f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // face the shop floor
        }

        static void BuildPlants(Transform art, Mats m, string groupName, Vector3[] spots)
        {
            var plants = new GameObject(groupName).transform;
            plants.SetParent(art, false);
            var cyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var rnd = new System.Random(5);
            for (int i = 0; i < spots.Length; i++)
            {
                var root = new GameObject("Plant_" + i).transform;
                root.SetParent(plants, false);
                root.localPosition = spots[i];
                var pot = MeshObject("Pot", root, cyl, m.Pot);
                pot.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                pot.transform.localScale = new Vector3(0.5f, 0.25f, 0.5f);
                for (int k = 0; k < 7; k++)
                {
                    var leaf = MeshObject("Leaf_" + k, root, sphere, m.Leaf);
                    float a = k * 51f + (float)rnd.NextDouble() * 20f;
                    float lean = k == 0 ? 0f : 28f + (float)rnd.NextDouble() * 18f;
                    leaf.transform.localRotation = Quaternion.Euler(lean, a, 0f);
                    leaf.transform.localPosition = new Vector3(0f, 0.55f, 0f) + leaf.transform.localRotation * new Vector3(0f, 0.35f, 0f);
                    leaf.transform.localScale = new Vector3(0.22f, 0.62f, 0.07f);
                }
            }
        }


        // ---------------------------------------------------------------- store front
        /// <summary>
        /// Street side of the store (front wall's outside face is z = -0.2):
        /// dark fascia band with the pink "SUPER MART" neon, red-white awning over the windows and door,
        /// dark wood cladding at the bottom, two warm wall lamps by the door, a green "OPEN" neon in the
        /// window (lit only while the store is open) and two plants by the entrance.
        /// </summary>
        static void BuildFacade(Transform art, Mats m)
        {
            var facade = new GameObject("Facade").transform;
            facade.SetParent(art, false);
            const float face = -0.2f;

            var fascia = new BoxMeshBuilder();
            fascia.AddBox(new Vector3(0f, 3.55f, face - 0.04f), new Vector3(15.6f, 1.3f, 0.08f));
            MeshObject("Fascia", facade, SaveMesh(fascia.Build("Store_Fascia"), "Store_Fascia", true), m.Fascia);

            var neon = new BoxMeshBuilder();
            neon.AddPictureBox(Vector3.zero, new Vector3(4.6f, 1.15f, 0.02f));
            var neonGo = MeshObject("Neon_SuperMart", facade, SaveMesh(neon.Build("Store_NeonSuperMart"), "Store_NeonSuperMart", true), m.NeonSuperMart);
            neonGo.transform.localPosition = new Vector3(0f, 3.55f, face - 0.1f);
            neonGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // faces the street
            neonGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // awning: 15 m wide, sloping 25 degrees down and out from just above the windows
            var awning = new BoxMeshBuilder();
            var valance = new BoxMeshBuilder();
            const float depth = 1.05f;
            Vector3 top = new Vector3(0f, 2.75f, face);
            Vector3 dir = new Vector3(0f, -Mathf.Sin(25f * Mathf.Deg2Rad), -Mathf.Cos(25f * Mathf.Deg2Rad));
            awning.AddBox(top + dir * (depth * 0.5f), new Vector3(15.2f, 0.035f, depth), 1.2f, Quaternion.Euler(-25f, 0f, 0f));
            Vector3 edge = top + dir * depth;
            valance.AddBox(edge + new Vector3(0f, -0.09f, 0f), new Vector3(15.2f, 0.18f, 0.03f), 1.2f);
            var aw = MeshObject("Awning", facade, Combine("Store_Awning", true, awning, valance), m.Awning, m.Awning);

            // dark wood cladding under the windows, either side of the door
            var clad = new BoxMeshBuilder();
            clad.AddBox(new Vector3(-4.35f, 0.475f, face - 0.015f), new Vector3(6.7f, 0.95f, 0.03f), 1.2f);
            clad.AddBox(new Vector3(4.35f, 0.475f, face - 0.015f), new Vector3(6.7f, 0.95f, 0.03f), 1.2f);
            MeshObject("Cladding", facade, SaveMesh(clad.Build("Store_Cladding"), "Store_Cladding", true), m.WoodDark);

            // wall lamps beside the door
            var lamps = new BoxMeshBuilder();
            var lampBody = new BoxMeshBuilder();
            foreach (float x in new[] { -1.45f, 1.45f })
            {
                lampBody.AddBox(new Vector3(x, 2.3f, face - 0.06f), new Vector3(0.16f, 0.3f, 0.12f));
                lamps.AddBox(new Vector3(x, 2.3f, face - 0.125f), new Vector3(0.1f, 0.22f, 0.01f));
            }
            var lampGo = MeshObject("WallLamps", facade, Combine("Store_WallLamps", true, lampBody, lamps), m.Dark, m.Lamp);
            lampGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // green OPEN neon hanging inside the shop window, readable from the street
            var open = new BoxMeshBuilder();
            open.AddPictureBox(Vector3.zero, new Vector3(1.1f, 0.41f, 0.01f));
            var openGo = MeshObject("Neon_Open", facade, SaveMesh(open.Build("Store_NeonOpen"), "Store_NeonOpen", false), m.NeonOpen);
            GameObjectUtility.SetStaticEditorFlags(openGo, 0);   // switched on and off, so not baked
            openGo.transform.localPosition = new Vector3(-2.3f, 1.85f, -0.05f);
            openGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            openGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var sign = openGo.AddComponent<OpenSign>();
            sign.SetRenderer(openGo.GetComponent<MeshRenderer>());

            BuildPlants(facade, m, "EntrancePlants", new[] { new Vector3(-1.75f, 0f, -0.75f), new Vector3(1.75f, 0f, -0.75f) });
        }

        // ---------------------------------------------------------------- behind the counter
        /// <summary>Wall shelf with sweets and snacks behind the cashier + a "DAILY DEALS" poster near the queue.</summary>
        static void BuildCounterDecor(Transform art, Mats m)
        {
            var root = new GameObject("CounterDecor").transform;
            root.SetParent(art, false);

            // wall shelf on the right wall (inner face x = 7.5), facing the shop (-X)
            var shelf = new GameObject("WallShelf").transform;
            shelf.SetParent(root, false);
            shelf.localPosition = new Vector3(7.5f, 0f, 3.0f);
            shelf.localRotation = Quaternion.Euler(0f, -90f, 0f);    // local +Z = into the shop
            var wood = new BoxMeshBuilder();
            wood.AddBox(new Vector3(0f, 1.7f, 0.015f), new Vector3(1.9f, 1.1f, 0.03f), 1.2f);            // back board
            wood.AddBox(new Vector3(-0.935f, 1.7f, 0.14f), new Vector3(0.03f, 1.1f, 0.25f), 1.2f);
            wood.AddBox(new Vector3(0.935f, 1.7f, 0.14f), new Vector3(0.03f, 1.1f, 0.25f), 1.2f);
            foreach (float y in new[] { 1.18f, 1.54f, 1.9f, 2.24f })
                wood.AddBox(new Vector3(0f, y - 0.0125f, 0.14f), new Vector3(1.84f, 0.025f, 0.25f), 1.2f);
            var goods = new BoxMeshBuilder();
            var rnd = new System.Random(77);
            int[] rows = { (int)ProductCategory.Sweets, (int)ProductCategory.Snacks, (int)ProductCategory.Sweets };
            float[] levels = { 1.18f, 1.54f, 1.9f };
            for (int l = 0; l < levels.Length; l++)
            {
                float x = -0.88f;
                while (true)
                {
                    float w = 0.07f + (float)rnd.NextDouble() * 0.04f;
                    if (x + w > 0.88f) break;
                    float h = 0.12f + (float)rnd.NextDouble() * 0.12f;
                    goods.AddAtlasBox(new Vector3(x + w * 0.5f, levels[l] + h * 0.5f, 0.2f), new Vector3(w, h, 0.09f),
                                      AtlasCell(rows[l], rnd.Next(ShelfProductDisplay.AtlasColumns)));
                    x += w + 0.01f;
                }
            }
            MeshObject("Model", shelf, Combine("Store_WallShelf", true, wood, goods), m.WoodDark, m.Products);

            // framed poster near the queue
            var poster = new GameObject("Poster").transform;
            poster.SetParent(root, false);
            poster.localPosition = new Vector3(7.5f, 0f, 5.6f);
            poster.localRotation = Quaternion.Euler(0f, -90f, 0f);
            var frame = new BoxMeshBuilder();
            frame.AddBox(new Vector3(0f, 1.95f, 0.02f), new Vector3(0.7f, 0.9f, 0.04f), 1.2f);
            var pic = new BoxMeshBuilder();
            pic.AddPictureBox(new Vector3(0f, 1.95f, 0.045f), new Vector3(0.6f, 0.8f, 0.01f));
            MeshObject("Model", poster, Combine("Store_Poster", true, frame, pic), m.WoodDark, m.Poster);
        }

        static Rect AtlasCell(int row, int col)
        {
            float w = 1f / ShelfProductDisplay.AtlasColumns, h = 1f / ShelfProductDisplay.AtlasRows;
            return new Rect(col * w, 1f - (row + 1) * h, w, h);
        }

        // ---------------------------------------------------------------- storage room
        /// <summary>
        /// Two metal racks along the storage room's back wall (left and right of the delivery door),
        /// 4 levels each, with one slot per case. StorageRacks hands the slots to deliveries / the loader.
        /// The old grey-box rack blocks are switched off.
        /// </summary>
        static void BuildStorageRacks(Store store, Transform art, Mats m)
        {
            var back = store.transform.Find("BackOfHouse");
            if (back != null)
                foreach (Transform t in back)
                    if (t.name.StartsWith("Storage_Rack"))
                    {
                        var body = t.Find("Body");
                        if (body == null) continue;
                        if (body.TryGetComponent(out MeshRenderer r)) r.enabled = false;
                        if (body.TryGetComponent(out BoxCollider c)) c.enabled = false;
                    }

            var root = new GameObject("StorageRacks").transform;
            root.SetParent(art, false);
            var racks = root.gameObject.AddComponent<BusinessEmpire.Suppliers.StorageRacks>();
            var slots = new List<Vector3>();
            const float zFront = 18.48f, zBack = 18.98f, height = 2.02f;
            float[] boards = { 0.08f, 0.6f, 1.12f, 1.64f };
            var frame = new BoxMeshBuilder();
            var shelves = new BoxMeshBuilder();
            foreach (var (xMin, xMax) in new[] { (-1.95f, 1.3f), (3.72f, 7.45f) })
            {
                float width = xMax - xMin, cx = (xMin + xMax) * 0.5f, cz = (zFront + zBack) * 0.5f;
                int uprights = Mathf.CeilToInt(width / 1.25f) + 1;
                for (int u = 0; u < uprights; u++)
                {
                    float x = Mathf.Lerp(xMin + 0.03f, xMax - 0.03f, u / (float)(uprights - 1));
                    frame.AddBox(new Vector3(x, height * 0.5f, zFront + 0.02f), new Vector3(0.05f, height, 0.05f));
                    frame.AddBox(new Vector3(x, height * 0.5f, zBack - 0.02f), new Vector3(0.05f, height, 0.05f));
                }
                foreach (float y in boards)
                {
                    shelves.AddBox(new Vector3(cx, y - 0.015f, cz), new Vector3(width, 0.03f, zBack - zFront), 1.2f);
                    frame.AddBox(new Vector3(cx, y - 0.045f, zFront + 0.02f), new Vector3(width, 0.06f, 0.04f));   // front beam
                }
                frame.AddBox(new Vector3(cx, height - 0.02f, zFront + 0.02f), new Vector3(width, 0.04f, 0.04f));

                var col = new GameObject("RackCollider").AddComponent<BoxCollider>();
                col.transform.SetParent(root, false);
                col.center = new Vector3(cx, height * 0.5f, cz);
                col.size = new Vector3(width, height, zBack - zFront);

                int perLevel = Mathf.FloorToInt((width - 0.1f) / 0.5f);
                float start = cx - (perLevel - 1) * 0.25f;
                foreach (int level in new[] { 1, 0, 2, 3 })   // easy-reach shelves fill first
                    for (int i = 0; i < perLevel; i++)
                        slots.Add(new Vector3(start + i * 0.5f, boards[level], cz));
            }
            MeshObject("Model", root, Combine("Store_StorageRacks", true, frame, shelves), m.Metal, m.WoodLight);
            racks.SetSlots(slots);
            EditorUtility.SetDirty(racks);
            Debug.Log($"[StoreGfx] Storage racks: {slots.Count} case slots.");
        }

        // ---------------------------------------------------------------- office
        /// <summary>LED screen on the office's left wall that shows the CCTV cameras while you are in the office.</summary>
        static void BuildOfficeScreen(Transform art, Mats m)
        {
            var tv = new GameObject("OfficeCctvScreen").transform;
            tv.SetParent(art, false);
            tv.localPosition = new Vector3(-7.46f, 1.75f, 16.6f);
            tv.localRotation = Quaternion.Euler(0f, -90f, 0f);   // screen face (local -Z) looks into the office (+X)
            tv.localScale = Vector3.one * 1.4f;                    // about 2.2 m x 1.3 m
            var frame = new BoxMeshBuilder();
            frame.AddBox(Vector3.zero, new Vector3(1.6f, 0.92f, 0.05f));
            MeshObject("Frame", tv, SaveMesh(frame.Build("Store_TvFrame"), "Store_TvFrame", true), m.Dark);
            var screenGo = new GameObject("Screen");
            screenGo.transform.SetParent(tv, false);
            screenGo.transform.localPosition = new Vector3(0f, 0f, -0.028f);
            screenGo.transform.localScale = new Vector3(1.5f, 0.84f, 1f);
            screenGo.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var sr = screenGo.AddComponent<MeshRenderer>();
            sr.sharedMaterial = m.TvScreen;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            var screen = tv.gameObject.AddComponent<BusinessEmpire.CCTV.OfficeCctvScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("screen").objectReferenceValue = sr;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- probes
        static void BuildProbes(Store store, Transform art)
        {
            // light probes: dense inside the store, a ring outside so people in the street get outdoor light
            var pts = new List<Vector3>();
            for (float x = -7f; x <= 7.01f; x += 2f)
                for (float z = 0.5f; z <= 18.6f; z += 2f)
                    foreach (float y in new[] { 0.4f, 1.6f, 3.0f })
                        pts.Add(new Vector3(x, y, z));
            for (float x = -12f; x <= 12.01f; x += 4f)
                foreach (float z in new[] { -4f, 23f })
                    foreach (float y in new[] { 0.5f, 2.5f, 6f })
                        pts.Add(new Vector3(x, y, z));
            for (float z = 0f; z <= 20.01f; z += 4f)
                foreach (float x in new[] { -12f, 12f })
                    foreach (float y in new[] { 0.5f, 2.5f, 6f })
                        pts.Add(new Vector3(x, y, z));
            var lp = new GameObject("LightProbes");
            lp.transform.SetParent(art, false);
            lp.AddComponent<LightProbeGroup>().probePositions = pts.ToArray();

            // reflection probes (box projected): shop floor + back rooms
            AddReflectionProbe(art, "Reflections_Shop", new Vector3(0f, 1.75f, 7f), new Vector3(15.2f, 3.5f, 14.2f));
            AddReflectionProbe(art, "Reflections_Back", new Vector3(0f, 1.75f, 16.6f), new Vector3(15.2f, 3.5f, 5f));
        }

        static void AddReflectionProbe(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Baked;
            p.boxProjection = true;
            p.size = size;
            p.resolution = 128;
            p.hdr = true;
            p.importance = 2;
            p.blendDistance = 0.5f;
        }

        // ---------------------------------------------------------------- lighting + post
        static bool IsUnder(Transform t, Transform root)
        {
            for (var p = t; p != null; p = p.parent) if (p == root) return true;
            return false;
        }

        /// <summary>Only the store is lightmapped; everything else keeps real-time sun + probes (day / night stays right).</summary>
        static void SetupLightingFlags(Store store)
        {
            int cleared = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (IsUnder(r.transform, store.transform)) continue;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((flags & StaticEditorFlags.ContributeGI) == 0) continue;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags & ~StaticEditorFlags.ContributeGI);
                cleared++;
            }
            int probeLit = 0;
            foreach (var r in store.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool lit = true;
                foreach (var mat in r.sharedMaterials)
                    if (mat != null && mat.shader != null && !mat.shader.name.StartsWith("Universal Render Pipeline")) lit = false;
                if (lit) continue;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags & ~StaticEditorFlags.ContributeGI);
                probeLit++;
            }
            Debug.Log($"[StoreGfx] {cleared} renderers outside the store no longer lightmapped; {probeLit} old-shader store parts use light probes.");
        }

        static void SetupLightingSettings()
        {
            string path = Root + "/StoreLighting.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (ls == null)
            {
                ls = new LightingSettings { name = "StoreLighting" };
                AssetDatabase.CreateAsset(ls, path);
            }
            ls.bakedGI = true;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls.lightmapper = LightingSettings.Lightmapper.UnityComputeGPU;
            ls.lightmapResolution = 12f;
            ls.lightmapPadding = 2;
            ls.lightmapMaxSize = 1024;
            ls.directionalityMode = LightmapsMode.NonDirectional;   // cheaper on phones
            ls.lightmapCompression = LightmapCompression.NormalQuality;
            ls.maxBounces = 2;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 256;
            ls.environmentSampleCount = 128;
            ls.ao = true;
            ls.aoMaxDistance = 0.8f;
            ls.aoExponentDirect = 0f;
            ls.aoExponentIndirect = 1f;
            ls.filteringMode = LightingSettings.FilterMode.Auto;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
        }

        static void SetupPostProcessing()
        {
            string path = Root + "/StorePostProcessing.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.8f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.82f));
            bloom.highQualityFiltering.Override(false);
            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);
            var ca = Get<ColorAdjustments>(profile);
            ca.postExposure.Override(0.35f);
            ca.contrast.Override(8f);
            ca.saturation.Override(14f);
            var wb = Get<WhiteBalance>(profile);
            wb.temperature.Override(14f);
            var vig = Get<Vignette>(profile);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);

            var go = GameObject.Find("PostProcessing") ?? new GameObject("PostProcessing");
            var vol = go.GetComponent<Volume>() ?? go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            vol.priority = 0;

            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                EditorUtility.SetDirty(data);
            }
            var systems = GameObject.Find("GameSystems");
            if (systems != null && systems.GetComponent<BusinessEmpire.Core.GraphicsQuality>() == null)
                systems.AddComponent<BusinessEmpire.Core.GraphicsQuality>();

            // both quality levels: HDR (for glow) + box-projected reflections
            for (int i = 0; i < QualitySettings.count; i++)
            {
                var asset = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                SetBool(so, "m_SupportsHDR", true);
                SetBool(so, "m_ReflectionProbeBoxProjection", true);
                SetBool(so, "m_ReflectionProbeBlending", true);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void SetBool(SerializedObject so, string prop, bool value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.boolValue = value;
            else Debug.LogWarning($"[StoreGfx] URP setting {prop} not found");
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T c))
            {
                c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            c.active = true;
            return c;
        }

        // ---------------------------------------------------------------- bake
        public static void StartBake()
        {
            SetupLightingSettings();
            Lightmapping.BakeAsync();
            Debug.Log("[StoreGfx] Lighting bake started (watch the progress bar at the bottom right).");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
