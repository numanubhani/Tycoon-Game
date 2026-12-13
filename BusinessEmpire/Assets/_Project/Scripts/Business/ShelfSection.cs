using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// A named group of shelves/fridges holding one product category (e.g. "Dairy").
    /// Customers walk to CustomerStandPoint to browse it; the Customer Assistant
    /// uses DisplayName to give directions ("Milk is in the Dairy fridges").
    /// </summary>
    [AutoStaticsCleanup]
    public partial class ShelfSection : MonoBehaviour
    {
        static readonly List<ShelfSection> all = new List<ShelfSection>();

        [SerializeField] ProductCategory category;
        [SerializeField] string displayName = "Section";
        [Tooltip("Where a customer stands to browse this section, facing the shelves.")]
        [SerializeField] Transform customerStandPoint;

        public ProductCategory Category => category;
        public string DisplayName => displayName;
        public Transform CustomerStandPoint => customerStandPoint != null ? customerStandPoint : transform;

        /// <summary>All active sections in loaded scenes.</summary>
        public static IReadOnlyList<ShelfSection> All => all;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>Returns the first section for a category, or null.</summary>
        public static ShelfSection Find(ProductCategory category)
        {
            foreach (var s in all)
                if (s.category == category) return s;
            return null;
        }

        void OnDrawGizmos()
        {
            var p = CustomerStandPoint;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireSphere(p.position + Vector3.up * 0.05f, 0.3f);
            Gizmos.DrawRay(p.position + Vector3.up * 0.05f, p.forward * 0.6f);
#if UNITY_EDITOR
            UnityEditor.Handles.Label(p.position + Vector3.up * 2.2f, displayName);
#endif
        }
    }
}
