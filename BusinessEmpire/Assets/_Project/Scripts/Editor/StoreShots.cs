using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BusinessEmpire.EditorTools
{
    /// <summary>Tools > Greybox > Store Graphics > Take store screenshots: renders fixed views to Temp/shots (for checking art changes).</summary>
    [NoAutoStaticsCleanup]
    public static class StoreShots
    {
        static readonly (string name, Vector3 pos, Vector3 look)[] Views =
        {
            ("A_entrance", new Vector3(0.2f, 2.4f, 0.6f), new Vector3(-1.5f, 1.1f, 10f)),
            ("B_checkout_side", new Vector3(5.6f, 2.3f, 1.2f), new Vector3(-3f, 1.0f, 9f)),
            ("C_aisle", new Vector3(-2.7f, 1.9f, 4.6f), new Vector3(-2.7f, 1.1f, 12f)),
            ("D_checkout", new Vector3(2.4f, 2.0f, 0.8f), new Vector3(4.6f, 0.9f, 3.4f)),
            ("E_fridges", new Vector3(-1.5f, 1.9f, 10.8f), new Vector3(-3.5f, 1.3f, 14f)),
            ("F_overview", new Vector3(6.8f, 3.2f, 0.6f), new Vector3(-4f, 0.6f, 10f)),
        };

        [MenuItem("Tools/Greybox/Store Graphics/Take store screenshots")]
        public static void Take() => Take("shot");

        public static void Take(string prefix, int width = 1280, int height = 720)
        {
            Directory.CreateDirectory("Temp/shots");
            var go = new GameObject("ShotCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 60f;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            foreach (var v in Views)
            {
                go.transform.position = v.pos;
                go.transform.rotation = Quaternion.LookRotation(v.look - v.pos);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes($"Temp/shots/{prefix}_{v.name}.png", tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
            Debug.Log($"[StoreShots] {Views.Length} screenshots in Temp/shots ({prefix}_*.png)");
        }
    }
}
