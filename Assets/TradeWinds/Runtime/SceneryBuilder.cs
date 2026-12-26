using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TradeWinds
{
    // Collects faceted scenery and turns it into one mesh per finish. Whatever is added as solid is collided with
    // by the very same triangles that are drawn, so a visible wall can never be walked through.
    public sealed class SceneryBuilder
    {
        public sealed class Finish
        {
            public readonly string Name; public readonly Color Color; public readonly float Pattern; public readonly bool Ground;
            public Finish(string name, float r, float g, float b, float pattern = 0, bool ground = false) { Name = name; Color = new Color(r, g, b); Pattern = pattern; Ground = ground; }
        }
        private sealed class Part { public readonly List<Vector3> Points = new List<Vector3>(); public readonly List<Vector4> Metres = new List<Vector4>(); }
        public static readonly Finish Stone = new Finish("stone", 0.62f, 0.58f, 0.5f, 1), Slab = new Finish("slab", 0.68f, 0.64f, 0.56f), Cobble = new Finish("cobble", 0.6f, 0.54f, 0.45f, 3, true),
            Planks = new Finish("planks", 0.55f, 0.37f, 0.22f, 5), Timber = new Finish("timber", 0.34f, 0.22f, 0.14f, 5), Grass = new Finish("grass", 0.42f, 0.55f, 0.24f, 4, true),
            Sand = new Finish("sand", 0.86f, 0.76f, 0.54f, 6, true), Rock = new Finish("rock", 0.5f, 0.49f, 0.45f), Iron = new Finish("iron", 0.16f, 0.17f, 0.18f), Glass = new Finish("glass", 0.2f, 0.33f, 0.4f, 7),
            Light = new Finish("light", 1, 0.78f, 0.38f, 7), Leaf = new Finish("leaf", 0.3f, 0.48f, 0.2f, 4), LeafLight = new Finish("leaf light", 0.46f, 0.6f, 0.25f, 4), Rope = new Finish("rope", 0.72f, 0.6f, 0.4f);

        private readonly Dictionary<Finish, Part>[] parts = { new Dictionary<Finish, Part>(), new Dictionary<Finish, Part>() };
        private readonly List<Vector3> ramps = new List<Vector3>();
        private readonly System.Random random;
        private Matrix4x4 frame = Matrix4x4.identity;
        private float seed;
        public SceneryBuilder(int seed) { random = new System.Random(seed); }
        public float Range(float low, float high) { return Mathf.Lerp(low, high, (float)random.NextDouble()); }

        // Everything added next is measured from this place.
        public void At(Vector3 place, float yaw = 0) { frame = Matrix4x4.TRS(place, Quaternion.Euler(0, yaw, 0), Vector3.one); }
        public void At(Matrix4x4 place) { frame = place; }
        public Matrix4x4 Frame { get { return frame; } }
        private void NextPart() { seed = (float)random.NextDouble(); }

        private void Face(Finish finish, bool solid, Vector3 inside, bool longGrain, params Vector3[] corners)
        {
            for (int i = 0; i < corners.Length; i++) corners[i] = frame.MultiplyPoint3x4(corners[i]);
            inside = frame.MultiplyPoint3x4(inside);
            Vector3 normal = Vector3.zero, centre = Vector3.zero;
            foreach (var c in corners) centre += c / corners.Length;
            for (int i = 0; i < corners.Length; i++) normal += Vector3.Cross(corners[i] - centre, corners[(i + 1) % corners.Length] - centre);
            if (normal.sqrMagnitude < 1e-12f) return;
            normal.Normalize();
            if (Vector3.Dot(normal, centre - inside) < 0) { System.Array.Reverse(corners); normal = -normal; }
            Vector3 across, up;
            if (longGrain)
            {
                Vector3 longest = Vector3.zero;
                for (int i = 0; i < corners.Length; i++) { Vector3 edge = corners[(i + 1) % corners.Length] - corners[i]; if (edge.sqrMagnitude > longest.sqrMagnitude) longest = edge; }
                across = longest.normalized; up = Vector3.Cross(normal, across);
            }
            else if (Mathf.Abs(normal.y) > 0.97f) { across = Vector3.right; up = Vector3.forward; }
            else { across = Vector3.Cross(Vector3.up, normal).normalized; up = Vector3.Cross(normal, across); }
            var groups = parts[solid ? 0 : 1];
            if (!groups.TryGetValue(finish, out Part part)) groups.Add(finish, part = new Part());
            for (int i = 1; i < corners.Length - 1; i++) { Add(corners[0]); Add(corners[i]); Add(corners[i + 1]); }
            void Add(Vector3 point) { part.Points.Add(point); part.Metres.Add(new Vector4(Vector3.Dot(point, across), Vector3.Dot(point, up), finish.Ground ? 0.5f : seed, 0)); }
        }

        // Thin greenery, seen from both sides and never solid.
        public void Blade(Finish finish, params Vector3[] corners)
        {
            NextPart(); Vector3 centre = Vector3.zero, normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized; foreach (var c in corners) centre += c / corners.Length;
            Face(finish, false, centre + normal, false, (Vector3[])corners.Clone()); Face(finish, false, centre - normal, false, corners);
        }

        private static bool Grained(Finish finish) { return finish.Pattern == 5; }

        // Outline in plan (x, z), counted either way round; the shape must be star-shaped about its middle.
        public void Prism(Finish side, Finish top, Vector2[] outline, float low, float high, bool solid = true, bool bottom = false)
        {
            NextPart(); Vector2 middle = Vector2.zero; foreach (var p in outline) middle += p / outline.Length;
            Vector3 centre = new Vector3(middle.x, (low + high) / 2, middle.y);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                Face(side, solid, centre, Grained(side), new Vector3(a.x, low, a.y), new Vector3(b.x, low, b.y), new Vector3(b.x, high, b.y), new Vector3(a.x, high, a.y));
                Face(top, solid, centre, Grained(top), new Vector3(a.x, high, a.y), new Vector3(b.x, high, b.y), new Vector3(middle.x, high, middle.y));
                if (bottom) Face(side, solid, centre, Grained(side), new Vector3(a.x, low, a.y), new Vector3(b.x, low, b.y), new Vector3(middle.x, low, middle.y));
            }
        }

        // A band of slope between two outlines with the same number of points.
        public void Slope(Finish finish, Vector2[] inner, float innerHeight, Vector2[] outer, float outerHeight)
        {
            seed = 0.5f;
            for (int i = 0; i < inner.Length; i++)
            {
                int j = (i + 1) % inner.Length; var below = new Vector3(inner[i].x, -99, inner[i].y);
                Face(finish, true, below, false, new Vector3(inner[i].x, innerHeight, inner[i].y), new Vector3(inner[j].x, innerHeight, inner[j].y), new Vector3(outer[j].x, outerHeight, outer[j].y));
                Face(finish, true, below, false, new Vector3(inner[i].x, innerHeight, inner[i].y), new Vector3(outer[j].x, outerHeight, outer[j].y), new Vector3(outer[i].x, outerHeight, outer[i].y));
            }
        }

        public void Box(Finish finish, Vector3 centre, Vector3 size, bool solid = true, float yaw = 0, float roll = 0, float pitch = 0)
        {
            NextPart(); var keep = frame; frame = keep * Matrix4x4.TRS(centre, Quaternion.Euler(pitch, yaw, roll), Vector3.one);
            Vector3 h = size / 2; bool grain = Grained(finish);
            for (int axis = 0; axis < 3; axis++)
                foreach (int side in new[] { -1, 1 })
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3; var corners = new Vector3[4];
                    for (int i = 0; i < 4; i++) { corners[i][axis] = h[axis] * side; corners[i][u] = h[u] * (i == 1 || i == 2 ? 1 : -1); corners[i][v] = h[v] * (i > 1 ? 1 : -1); }
                    Face(finish, solid, Vector3.zero, grain, corners);
                }
            frame = keep;
        }

        // Round or tapering bar between two points.
        public void Beam(Finish finish, Vector3 a, Vector3 b, float radius, bool solid = true, int sides = 6, float endRadius = -1)
        {
            NextPart(); if (endRadius < 0) endRadius = radius;
            Vector3 direction = (b - a).normalized, u = Vector3.Cross(direction, Mathf.Abs(direction.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, v = Vector3.Cross(direction, u), centre = (a + b) / 2;
            var first = new Vector3[sides]; var last = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2 / sides; Vector3 out_ = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                first[i] = a + out_ * radius; last[i] = b + out_ * endRadius;
            }
            for (int i = 0; i < sides; i++) { int j = (i + 1) % sides; Face(finish, solid, centre, Grained(finish), first[i], first[j], last[j], last[i]); }
            Face(finish, solid, centre, false, first); if (endRadius > 0.01f) Face(finish, solid, centre, false, last);
        }

        // Convex shape swept along z: gables, roof slabs, arches.
        public void Extrude(Finish finish, Vector2[] profile, float from, float to, bool solid = true)
        {
            NextPart(); Vector3 centre = new Vector3(0, 0, (from + to) / 2); foreach (var p in profile) centre += new Vector3(p.x, p.y, 0) / profile.Length;
            var near = new Vector3[profile.Length]; var far = new Vector3[profile.Length];
            for (int i = 0; i < profile.Length; i++)
            {
                Vector2 a = profile[i], b = profile[(i + 1) % profile.Length]; near[i] = new Vector3(a.x, a.y, from); far[i] = new Vector3(a.x, a.y, to);
                Face(finish, solid, centre, false, new Vector3(a.x, a.y, from), new Vector3(b.x, b.y, from), new Vector3(b.x, b.y, to), new Vector3(a.x, a.y, to));
            }
            Face(finish, solid, centre, false, near); Face(finish, solid, centre, false, far);
        }

        // Boulders and bushes: an uneven ball, flattened by its size.
        public void Blob(Finish finish, Vector3 centre, Vector3 size, float roughness, bool solid)
        {
            NextPart(); const int sides = 7; float[] levels = { -0.6f, 0.05f, 0.65f }, widths = { 0.78f, 1, 0.68f }; var points = new Vector3[3, sides];
            for (int r = 0; r < 3; r++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = (i + r * 0.5f) * Mathf.PI * 2 / sides, wide = widths[r] * (1 + Range(-roughness, roughness));
                    points[r, i] = centre + Vector3.Scale(new Vector3(Mathf.Cos(angle) * wide, levels[r] + Range(-roughness, roughness) * 0.3f, Mathf.Sin(angle) * wide), size / 2);
                }
            Vector3 top = centre + Vector3.up * size.y / 2;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides; Face(finish, solid, centre, false, points[2, i], points[2, j], top);
                for (int r = 0; r < 2; r++) { Face(finish, solid, centre, false, points[r, i], points[r, j], points[r + 1, i]); Face(finish, solid, centre, false, points[r, j], points[r + 1, j], points[r + 1, i]); }
            }
        }

        public void Copy(Finish finish, Mesh mesh, Matrix4x4 place, bool solid)
        {
            NextPart(); var keep = frame; frame = keep * place; var points = mesh.vertices; var indices = mesh.triangles; Vector3 middle = mesh.bounds.center;
            for (int i = 0; i < indices.Length; i += 3) Face(finish, solid, middle, false, points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
            frame = keep;
        }

        // Drawn as steps, walked as a slope through their edges: the view stays level and crates slide instead of catching.
        public void Stairs(Finish finish, Vector3 foot, Vector3 head, float width)
        {
            Vector3 run = head - foot; float rise = run.y; run.y = 0; float length = run.magnitude; int count = Mathf.CeilToInt(rise / 0.2f);
            var keep = frame; frame = keep * Matrix4x4.TRS(foot, Quaternion.LookRotation(run), Vector3.one);
            var walked = parts[0]; parts[0] = new Dictionary<Finish, Part>();
            for (int i = 0; i < count; i++)
            {
                float from = length * i / count, top = rise * (i + 1) / count; NextPart();
                Vector3 inside = new Vector3(0, -1, length + 1); float w = width / 2, to = length * (i + 1) / count, before = rise * i / count;
                Face(finish, true, inside, false, new Vector3(-w, before, from), new Vector3(w, before, from), new Vector3(w, top, from), new Vector3(-w, top, from));
                Face(finish, true, inside, false, new Vector3(-w, top, from), new Vector3(w, top, from), new Vector3(w, top, to), new Vector3(-w, top, to));
            }
            foreach (var pair in parts[0]) // The steps are drawn only.
            {
                if (!parts[1].TryGetValue(pair.Key, out Part drawn)) parts[1].Add(pair.Key, drawn = new Part());
                drawn.Points.AddRange(pair.Value.Points); drawn.Metres.AddRange(pair.Value.Metres);
            }
            parts[0] = walked;
            Vector3 a = new Vector3(-width / 2, 0, -length / count / 2), b = new Vector3(width / 2, 0, -length / count / 2), c = new Vector3(width / 2, rise, length), d = new Vector3(-width / 2, rise, length);
            foreach (var p in new[] { a, d, c, a, c, b }) ramps.Add(frame.MultiplyPoint3x4(p));
            foreach (int side in new[] { -1, 1 }) // Solid cheeks close the sides and keep people on the steps.
            {
                float x = side * (width / 2 + 0.16f); var outline = new[] { new Vector3(x, -0.4f, -0.3f), new Vector3(x, -0.4f, length), new Vector3(x, rise + 0.45f, length), new Vector3(x, 0.45f, -0.3f) };
                Plate(finish, outline, new Vector3(0.16f, 0, 0));
            }
            frame = keep;
        }

        // A flat convex outline given thickness both ways.
        public void Plate(Finish finish, Vector3[] outline, Vector3 half, bool solid = true)
        {
            NextPart(); Vector3 centre = Vector3.zero; foreach (var p in outline) centre += p / outline.Length;
            var one = new Vector3[outline.Length]; var two = new Vector3[outline.Length];
            for (int i = 0; i < outline.Length; i++) { one[i] = outline[i] - half; two[i] = outline[i] + half; }
            for (int i = 0; i < outline.Length; i++) { int j = (i + 1) % outline.Length; Face(finish, solid, centre, Grained(finish), one[i], one[j], two[j], two[i]); }
            Face(finish, solid, centre, Grained(finish), (Vector3[])one.Clone()); Face(finish, solid, centre, Grained(finish), (Vector3[])two.Clone());
        }

        // Children of the given root, in its own coordinates. The caller owns the created assets.
        public void Build(Transform root, string title, Shader shader, List<Object> owned)
        {
            int island = LayerMask.NameToLayer("Island");
            for (int kind = 0; kind < 2; kind++)
                foreach (var pair in parts[kind])
                {
                    var item = new GameObject(title + " " + pair.Key.Name + (kind == 0 ? "" : " (trim)"), typeof(MeshFilter), typeof(MeshRenderer)); item.transform.SetParent(root, false);
                    var mesh = Mesh(item.name, pair.Value.Points); mesh.SetUVs(0, pair.Value.Metres); owned.Add(mesh); item.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var material = new Material(shader) { name = item.name }; owned.Add(material);
                    material.SetColor("_BaseColor", pair.Key.Color); material.SetFloat("_Pattern", pair.Key.Pattern); material.SetFloat("_Smoothness", pair.Key.Pattern == 7 ? 0.8f : 0.08f);
                    item.GetComponent<MeshRenderer>().sharedMaterial = material;
                    if (pair.Key.Ground) item.layer = island;
                    if (kind == 0) item.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            if (ramps.Count == 0) return;
            var slope = new GameObject(title + " stair slopes"); slope.transform.SetParent(root, false);
            var walk = Mesh(slope.name, ramps); owned.Add(walk); slope.AddComponent<MeshCollider>().sharedMesh = walk;
        }

        private static Mesh Mesh(string name, List<Vector3> points)
        {
            var indices = new int[points.Count]; for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
