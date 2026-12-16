using System.Collections.Generic;
using UnityEngine;

namespace BusinessEmpire.Art
{
    /// <summary>
    /// Builds simple box meshes in code (shelves, counters, products, panels).
    /// Two UV modes:
    /// - World UVs: texture repeats every <c>metres</c>, so a 4 m wall and a 1 m wall show the same plank size.
    /// - Atlas UVs: the front face shows one cell of a texture atlas (product labels), the other faces a thin strip of it.
    /// </summary>
    public class BoxMeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        public int BoxCount { get; private set; }

        // face order: +X, -X, +Y, -Y, +Z (front), -Z
        static readonly Vector3[] FaceNormals =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back
        };

        /// <summary>Box with world-scale UVs (texture repeats every <paramref name="metres"/>).</summary>
        public void AddBox(Vector3 center, Vector3 size, float metres = 1f, Quaternion? rotation = null)
        {
            AddBoxInternal(center, size, rotation ?? Quaternion.identity, (face, u, v, fu, fv) =>
                new Vector2(u * fu / metres, v * fv / metres));
        }

        /// <summary>
        /// Unit-cube style box whose UVs are worked out for <paramref name="realSize"/> -
        /// for objects that keep their size in transform.localScale (greybox walls).
        /// </summary>
        public void AddScaledUvBox(Vector3 center, Vector3 size, Vector3 realSize, float metres)
        {
            Vector3 k = new Vector3(realSize.x / size.x, realSize.y / size.y, realSize.z / size.z);
            AddBoxInternal(center, size, Quaternion.identity, (face, u, v, fu, fv) =>
            {
                float su = face <= 1 ? k.z : k.x;          // faces' first axis: z for X faces, x otherwise
                float sv = face == 2 || face == 3 ? k.z : k.y;
                return new Vector2(u * fu * su / metres, v * fv * sv / metres);
            });
        }

        /// <summary>Front (+Z) face shows the whole texture (signs); other faces a corner of it.</summary>
        public void AddPictureBox(Vector3 center, Vector3 size)
        {
            AddBoxInternal(center, size, Quaternion.identity, (face, u, v, fu, fv) =>
                face == 4 ? new Vector2(u, v) : new Vector2(0.01f, 0.01f));
        }

        /// <summary>Box whose front (+Z) face shows atlas cell <paramref name="cell"/>; other faces use an edge strip of it.</summary>
        public void AddAtlasBox(Vector3 center, Vector3 size, Rect cell, bool fullTop = false)
        {
            AddBoxInternal(center, size, Quaternion.identity, (face, u, v, fu, fv) =>
            {
                if (face == 4 || (fullTop && face == 2))
                    return new Vector2(cell.xMin + u * cell.width, cell.yMin + v * cell.height);
                // sides / top / back: a strip near the left edge of the label (its main colour)
                return new Vector2(cell.xMin + (0.04f + u * 0.12f) * cell.width, cell.yMin + (0.3f + v * 0.4f) * cell.height);
            });
        }

        delegate Vector2 UvFunc(int face, float u, float v, float faceWidth, float faceHeight);

        void AddBoxInternal(Vector3 c, Vector3 s, Quaternion rot, UvFunc uv)
        {
            Vector3 h = s * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = FaceNormals[f];
                // a = the viewer's right, b = the viewer's up (keeps clockwise winding = front face)
                Vector3 a, b; float fa, fb;
                switch (f)
                {
                    case 0: a = Vector3.forward; b = Vector3.up; fa = s.z; fb = s.y; break;      // +X
                    case 1: a = Vector3.back; b = Vector3.up; fa = s.z; fb = s.y; break;   // -X
                    case 2: a = Vector3.right; b = Vector3.forward; fa = s.x; fb = s.z; break; // +Y
                    case 3: a = Vector3.right; b = Vector3.back; fa = s.x; fb = s.z; break;    // -Y
                    case 4: a = Vector3.left; b = Vector3.up; fa = s.x; fb = s.y; break;       // +Z (front, seen from +Z)
                    default: a = Vector3.right; b = Vector3.up; fa = s.x; fb = s.y; break;     // -Z
                }
                Vector3 faceCenter = Vector3.Scale(n, h);
                Vector3 ha = Vector3.Scale(a, h), hb = Vector3.Scale(b, h);
                int start = verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    float u = (k == 1 || k == 2) ? 1f : 0f;
                    float v = (k >= 2) ? 1f : 0f;
                    Vector3 p = faceCenter + ha * (u * 2f - 1f) + hb * (v * 2f - 1f);
                    verts.Add(c + rot * p);
                    normals.Add(rot * n);
                    uvs.Add(uv(f, u, v, fa, fb));
                }
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
            }
            BoxCount++;
        }

        /// <summary>Triangles of one box (36 indices) - used to show only some products.</summary>
        public static void BoxTriangles(int box, List<int> into)
        {
            int baseVert = box * 24;
            for (int f = 0; f < 6; f++)
            {
                int s = baseVert + f * 4;
                into.Add(s); into.Add(s + 2); into.Add(s + 1);
                into.Add(s); into.Add(s + 3); into.Add(s + 2);
            }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
