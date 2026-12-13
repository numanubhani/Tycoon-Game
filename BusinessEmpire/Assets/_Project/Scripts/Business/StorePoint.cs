using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// A named spot AI and systems can look up, e.g. the entrance customers walk to
    /// or the delivery point suppliers unload at. Forward = facing direction.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class StorePoint : MonoBehaviour
    {
        static readonly List<StorePoint> all = new List<StorePoint>();

        [SerializeField] StorePointType type;

        public StorePointType Type => type;
        public static IReadOnlyList<StorePoint> All => all;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public static StorePoint Find(StorePointType type)
        {
            foreach (var p in all)
                if (p.type == type) return p;
            return null;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.1f, 0.35f);
            Gizmos.DrawRay(transform.position + Vector3.up * 0.1f, transform.forward * 0.7f);
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.6f, type.ToString());
#endif
        }
    }
}
