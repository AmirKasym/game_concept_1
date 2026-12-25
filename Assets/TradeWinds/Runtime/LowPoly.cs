using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    // Faceted meshes for scenery built at start. Every triangle owns its vertices, so faces stay flat.
    public static class LowPoly
    {
        // Rings of points from bottom to top, closed above by one apex.
        public static Mesh Spire(string name, float radius, float height, int sides, float roughness, int seed)
        {
            var random = new System.Random(seed); const int rings = 3;
            float[] widths = { 1, 0.72f, 0.36f }, levels = { 0, 0.5f, 0.86f };
            var points = new Vector3[rings, sides];
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides, wide = radius * widths[r] * (1 + roughness * ((float)random.NextDouble() - 0.5f));
                    points[r, i] = new Vector3(Mathf.Cos(angle) * wide, height * levels[r] * (1 + roughness * 0.4f * ((float)random.NextDouble() - 0.5f)), Mathf.Sin(angle) * wide);
                }
            var triangles = new List<Vector3>(); Vector3 apex = Vector3.up * height, middle = Vector3.up * height * 0.3f;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                for (int r = 0; r < rings - 1; r++)
                {
                    Face(triangles, points[r, i], points[r, j], points[r + 1, i], middle);
                    Face(triangles, points[r, j], points[r + 1, j], points[r + 1, i], middle);
                }
                Face(triangles, points[rings - 1, i], points[rings - 1, j], apex, middle);
            }
            return Build(name, triangles);
        }

        // Adds a triangle whose front points away from the given inner point.
        public static void Face(List<Vector3> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            bool outward = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3 - inside) > 0;
            triangles.Add(a); triangles.Add(outward ? b : c); triangles.Add(outward ? c : b);
        }

        public static Mesh Build(string name, List<Vector3> triangles)
        {
            var indices = new int[triangles.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(triangles); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject Place(Mesh mesh, Transform parent, Vector3 position, float yaw, Material material, Color color, bool collision)
        {
            var item = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false); item.transform.localPosition = position; item.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            var properties = new MaterialPropertyBlock(); properties.SetColor("_BaseColor", color); renderer.SetPropertyBlock(properties);
            if (collision) item.AddComponent<MeshCollider>().sharedMesh = mesh;
            return item;
        }
    }
}
