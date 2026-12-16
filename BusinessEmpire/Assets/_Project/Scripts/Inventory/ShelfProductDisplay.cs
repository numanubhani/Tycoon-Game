using System.Collections.Generic;
using BusinessEmpire.Art;
using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    public enum ProductDisplayKind { Shelf, Fridge, ProduceStand }

    /// <summary>
    /// Fills one shelf / fridge / produce stand with colourful product packs and shows as many
    /// as the section's stock allows (a half-empty section really looks half empty).
    /// All packs of one shelf are a single mesh with one shared material: one draw call per shelf.
    /// Front of the fixture = local +Z.
    /// </summary>
    public class ShelfProductDisplay : MonoBehaviour
    {
        public const int AtlasColumns = 8;
        public const int AtlasRows = 9; // one row per ProductCategory

        [SerializeField] ProductDisplayKind kind = ProductDisplayKind.Shelf;
        [SerializeField] Material productMaterial;
        [SerializeField] int seed = 1;

        ShelfSection section;
        StoreInventory inventory;
        Mesh mesh;
        int[] order;          // which boxes disappear first (random, so gaps look natural)
        int shown = -1;
        readonly List<int> visibleTris = new List<int>();

        public ProductDisplayKind Kind { get => kind; set => kind = value; }
        public Material ProductMaterial { get => productMaterial; set => productMaterial = value; }
        public int Seed { get => seed; set => seed = value; }

        void Start()
        {
            section = GetComponentInParent<ShelfSection>();
            inventory = GetComponentInParent<StoreInventory>();
            if (inventory == null) inventory = FindAnyObjectByType<StoreInventory>();
            BuildMesh();
            if (inventory != null) inventory.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (inventory != null) inventory.Changed -= Refresh;
            if (mesh != null) Destroy(mesh);
        }

        static Rect Cell(int row, int col)
        {
            float w = 1f / AtlasColumns, h = 1f / AtlasRows;
            // texture rows are drawn top-down, UV v goes bottom-up
            return new Rect(col * w, 1f - (row + 1) * h, w, h);
        }

        void BuildMesh()
        {
            var rnd = new System.Random(seed);
            int row = section != null ? (int)section.Category : 0;
            var b = new BoxMeshBuilder();
            switch (kind)
            {
                case ProductDisplayKind.Shelf: FillShelf(b, rnd, row); break;
                case ProductDisplayKind.Fridge: FillFridge(b, rnd, row); break;
                default: FillProduce(b, rnd, row); break;
            }
            mesh = b.Build("Products_" + name);
            mesh.MarkDynamic();

            order = new int[b.BoxCount];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--) { int j = rnd.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }

            var go = new GameObject("Products");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = productMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // cheap: shelves already shade them
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        }

        // ---- layouts (local space of the fixture, front = +Z) ----

        static void Row(BoxMeshBuilder b, System.Random rnd, int row, float xMin, float xMax, float y, float zFront,
                        float minW, float maxW, float minH, float maxH, float depth, float gap)
        {
            float x = xMin;
            int design = rnd.Next(AtlasColumns);
            while (true)
            {
                if (rnd.NextDouble() < 0.35) design = rnd.Next(AtlasColumns); // runs of the same product
                float w = Mathf.Lerp(minW, maxW, (float)rnd.NextDouble());
                if (x + w > xMax) break;
                float h = Mathf.Lerp(minH, maxH, (float)rnd.NextDouble());
                b.AddAtlasBox(new Vector3(x + w * 0.5f, y + h * 0.5f, zFront - depth * 0.5f), new Vector3(w, h, depth), Cell(row, design));
                x += w + gap;
            }
        }

        void FillShelf(BoxMeshBuilder b, System.Random rnd, int row)
        {
            // shelf: 1.2 m wide, boards at these heights (top surfaces), 0.4 m between boards
            float[] levels = { 0.145f, 0.575f, 1.005f, 1.435f };
            bool tall = section != null && (section.Category == ProductCategory.Household || section.Category == ProductCategory.PersonalCare);
            foreach (float y in levels)
                Row(b, rnd, row, -0.55f, 0.55f, y, 0.2f, 0.11f, tall ? 0.14f : 0.17f, 0.16f, tall ? 0.34f : 0.3f, 0.3f, 0.012f);
        }

        void FillFridge(BoxMeshBuilder b, System.Random rnd, int row)
        {
            float[] levels = { 0.16f, 0.58f, 1.0f, 1.42f };
            foreach (float y in levels)
                for (int depthRow = 0; depthRow < 2; depthRow++)
                    Row(b, rnd, row, -0.9f, 0.9f, y, 0.22f - depthRow * 0.17f, 0.075f, 0.1f, 0.2f, 0.32f, 0.08f, 0.01f);
        }

        void FillProduce(BoxMeshBuilder b, System.Random rnd, int row)
        {
            // 3 x 2 crates on the stand, each a fruit / veg pile seen from above
            for (int cx = 0; cx < 3; cx++)
                for (int cz = 0; cz < 2; cz++)
                {
                    float x = -0.48f + cx * 0.48f, z = -0.24f + cz * 0.48f;
                    b.AddAtlasBox(new Vector3(x, 0.96f, z), new Vector3(0.42f, 0.12f, 0.42f), Cell(row, rnd.Next(AtlasColumns)), fullTop: true);
                }
        }

        void Refresh()
        {
            if (mesh == null || inventory == null || section == null) return;
            float fill = Mathf.Clamp01(inventory.CategoryFill(section.Category));
            int count = Mathf.RoundToInt(fill * order.Length);
            if (count == shown) return;
            shown = count;
            visibleTris.Clear();
            var visible = new bool[order.Length];
            for (int i = 0; i < count; i++) visible[order[i]] = true;
            for (int box = 0; box < visible.Length; box++)
                if (visible[box]) BoxMeshBuilder.BoxTriangles(box, visibleTris);
            mesh.SetTriangles(visibleTris, 0, false);
        }
    }
}
