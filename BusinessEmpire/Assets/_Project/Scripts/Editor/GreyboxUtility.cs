using System.Collections.Generic;
using BusinessEmpire.Player;
using UnityEditor;
using UnityEngine;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Shared helpers for greybox builder tools: colour-coded materials, box prefabs,
    /// wall/floor blocks, prefab placement, static flags and the player placeholder.
    /// </summary>
    public static class GreyboxUtility
    {
        public const string MaterialDir = "Assets/_Project/Materials/Greybox";
        public const string PrefabDir   = "Assets/_Project/Prefabs/Greybox";
        const string ShaderName = "BusinessEmpire/GreyboxGrid";

        // Colour code: grey = structure, blue = interactive, green = spawn/event, red = off-limits.
        public static readonly Color Grey   = new Color(0.62f, 0.62f, 0.62f);
        public static readonly Color Dark   = new Color(0.40f, 0.40f, 0.42f);
        public static readonly Color Blue   = new Color(0.36f, 0.56f, 0.86f);
        public static readonly Color Green  = new Color(0.42f, 0.74f, 0.46f);
        public static readonly Color Red    = new Color(0.86f, 0.36f, 0.36f);
        public static readonly Color Player = new Color(0.95f, 0.72f, 0.28f);

        public const StaticEditorFlags StaticFlags =
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;

        public static Material Material(string name, Color color)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var shader = Shader.Find(ShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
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

        /// <summary>Box prefab with its pivot on the floor, centred. Reused if it already exists.</summary>
        public static GameObject BoxPrefab(string name, Vector3 size, Material mat)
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

        /// <summary>A box from its centre and size, in world space.</summary>
        public static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A box spanning two corners (min/max), handy for walls and floors.</summary>
        public static GameObject BlockMinMax(Transform parent, string name, Vector3 min, Vector3 max, Material mat, bool collider = true) =>
            Block(parent, name, (min + max) * 0.5f, max - min, mat, collider);

        /// <summary>Invisible collider, e.g. window glass or map boundary.</summary>
        public static GameObject InvisibleWall(Transform parent, string name, Vector3 min, Vector3 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            var box = go.AddComponent<BoxCollider>();
            box.size = max - min;
            return go;
        }

        public static GameObject Place(GameObject prefab, Transform parent, Vector3 position, float rotationY = 0f, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
            if (!string.IsNullOrEmpty(name)) go.name = name;
            return go;
        }

        public static Transform Point(Transform parent, string name, Vector3 position, float rotationY = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = position;
            t.rotation = Quaternion.Euler(0f, rotationY, 0f);
            return t;
        }

        public static GameObject Group(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Marks everything static except objects that can be picked up.</summary>
        public static void MakeStatic(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponentInParent<PickupItem>() != null) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticFlags);
            }
        }

        /// <summary>1.8 m capsule player with a CharacterController and a facing marker.</summary>
        public static GameObject PlayerPlaceholder(Vector3 position, float rotationY)
        {
            var mat = Material("M_Greybox_Player", Player);
            var player = new GameObject("Player");
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotationY, 0f));
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(player.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            body.GetComponent<Renderer>().sharedMaterial = mat;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "FacingMarker";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(player.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.5f, 0.35f);
            nose.transform.localScale = new Vector3(0.2f, 0.1f, 0.2f);
            nose.GetComponent<Renderer>().sharedMaterial = mat;
            return player;
        }

        public static void SetSerialized(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetSerialized(Object target, string property, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetSerializedEnum(Object target, string property, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetSerializedArray(Object target, string property, IList<Transform> values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void AddSceneToBuild(string path, bool first)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            var entry = new EditorBuildSettingsScene(path, true);
            if (first) scenes.Insert(0, entry); else scenes.Add(entry);
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
