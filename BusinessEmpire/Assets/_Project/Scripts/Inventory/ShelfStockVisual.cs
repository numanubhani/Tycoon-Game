using BusinessEmpire.Business;
using UnityEngine;

namespace BusinessEmpire.Inventory
{
    /// <summary>
    /// Greybox stock indicator: tints a section's shelves by how full they are.
    /// Blue = well stocked, yellow = running low, red = empty.
    /// (Real product models on shelves replace this with the art pass.)
    /// </summary>
    [RequireComponent(typeof(ShelfSection))]
    public class ShelfStockVisual : MonoBehaviour
    {
        [SerializeField] Color fullColor = new Color(0.36f, 0.56f, 0.86f);
        [SerializeField] Color lowColor  = new Color(0.95f, 0.78f, 0.25f);
        [SerializeField] Color emptyColor = new Color(0.86f, 0.36f, 0.36f);
        [Range(0f, 1f)] [SerializeField] float lowThreshold = 0.3f;

        ShelfSection section;
        StoreInventory inventory;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        int baseColorId;

        void Start()
        {
            section = GetComponent<ShelfSection>();
            inventory = GetComponentInParent<StoreInventory>();
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            baseColorId = Shader.PropertyToID("_BaseColor");
            if (inventory != null) inventory.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (inventory != null) inventory.Changed -= Refresh;
        }

        void Refresh()
        {
            if (inventory == null) return;
            float fill = inventory.CategoryFill(section.Category);
            Color c = fill <= 0f ? emptyColor
                    : fill < lowThreshold ? Color.Lerp(lowColor, fullColor, fill / lowThreshold * 0.3f)
                    : fullColor;
            block.SetColor(baseColorId, c);
            foreach (var r in renderers) r.SetPropertyBlock(block);
        }
    }
}
