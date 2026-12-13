using UnityEngine;

namespace BusinessEmpire.World
{
    /// <summary>
    /// Simple top-down map data for Phone > Map, written by the M7 builder:
    /// rectangles in world X/Z (x = minX, y = minZ, z = maxX, w = maxZ).
    /// </summary>
    public class CityMap : MonoBehaviour
    {
        [SerializeField] Vector4 bounds = new Vector4(-170f, -70f, 70f, 50f);
        [SerializeField] Vector4[] roads = new Vector4[0];
        [SerializeField] Vector4[] buildings = new Vector4[0];

        public Vector4 Bounds => bounds;
        public Vector4[] Roads => roads;
        public Vector4[] Buildings => buildings;

        /// <summary>World X/Z to 0..1 map coordinates.</summary>
        public Vector2 Normalize(Vector3 world) => new Vector2(
            Mathf.InverseLerp(bounds.x, bounds.z, world.x),
            Mathf.InverseLerp(bounds.y, bounds.w, world.z));
    }
}
