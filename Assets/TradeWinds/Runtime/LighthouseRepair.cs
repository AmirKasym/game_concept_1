using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using B = TradeWinds.SceneryBuilder;

namespace TradeWinds
{
    // Mends the finished lighthouse island at start. Its simplified collision left roofs, props and trees
    // open, walled up the watchtowers and put an invisible floor over the hollows of the cliff.
    public sealed class LighthouseRepair : MonoBehaviour
    {
        private const float Terrace = 6.2f;
        private readonly List<Object> owned = new List<Object>();

        public static LighthouseRepair Install(Transform root)
        {
            var repair = new GameObject("Lighthouse repairs").AddComponent<LighthouseRepair>(); repair.transform.SetParent(root, false);
            repair.Build(root); return repair;
        }

        private void Build(Transform root)
        {
            var shader = Resources.Load<Shader>("Masonry"); if (shader == null) { Debug.LogError("The masonry shader is missing."); return; }
            var make = new B(23); int island = LayerMask.NameToLayer("Island"); Mesh upper = null;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                string part = filter.name; var renderer = filter.GetComponent<MeshRenderer>();
                if (part.StartsWith("COL_"))
                {
                    // The bridge parapets existed only as collision; the handrails above them hung in the air.
                    if (part.StartsWith("COL_Hull_") && int.TryParse(part.Substring(9), out int hull) && hull >= 13 && hull <= 108) 
                    {
                        // A little thicker than the collision was, or its face would share a plane with the bridge side and flicker.
                        Matrix4x4 place = root.worldToLocalMatrix * filter.transform.localToWorldMatrix; Vector3 middle = place.MultiplyPoint3x4(filter.sharedMesh.bounds.center);
                        make.Copy(B.Stone, filter.sharedMesh, Matrix4x4.Translate(middle) * Matrix4x4.Scale(new Vector3(1, 1, 1.24f)) * Matrix4x4.Translate(-middle) * place, true);
                    }
                    foreach (var old in filter.GetComponents<Collider>()) old.enabled = false;
                    continue;
                }
                if (renderer == null || !renderer.enabled) continue;
                if (renderer.isPartOfStaticBatch || !filter.sharedMesh.isReadable) { Debug.LogError("Island mesh cannot be read: " + part); continue; }
                if (part == "Terrain_UpperVillage") filter.sharedMesh = upper = CutBack(root, filter);
                if (part == "Vegetation")
                {
                    Trunks(root, filter);
                    var leaves = new Material(renderer.sharedMaterial); owned.Add(leaves); leaves.SetFloat("_Cull", 0); leaves.doubleSidedGI = true; renderer.sharedMaterial = leaves; // Leaves were invisible from one side.
                    continue;
                }
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                if (part.StartsWith("Terrain_") || part.StartsWith("Paths_") && part != "Paths_Bridges") filter.gameObject.layer = island;
            }
            if (upper != null) Fence(make, upper);

            // The south bridge ended in mid-air beside the headland, on a side wall without a pier.
            make.Box(B.Stone, new Vector3(35.4f, 0.4f, -13.05f), new Vector3(3, 7.1f, 4.5f)); make.Box(B.Slab, new Vector3(35.4f, 3.97f, -13.05f), new Vector3(3.2f, 0.14f, 4.7f));
            make.Box(B.Stone, new Vector3(23.6f, -1, -13.05f), new Vector3(2.4f, 4.3f, 4.5f));
            // The bundle of logs under the hoist floated: it rests on a rack now.
            foreach (float z in new[] { -24.5f, -23.3f })
            {
                make.Box(B.Timber, new Vector3(-14.9f, 2.24f, z), new Vector3(3.9f, 0.16f, 0.16f));
                foreach (float x in new[] { -16.7f, -14.9f, -13.1f }) make.Box(B.Timber, new Vector3(x, 1.7f, z), new Vector3(0.16f, 0.95f, 0.16f));
            }
            // The tower door stood off the sloping wall. A stone porch joins them, with steps up from the path.
            foreach (int side in new[] { -1, 1 }) make.Box(B.Stone, new Vector3(-2 + side * 0.68f, 12.8f, 17.9f), new Vector3(0.36f, 2.3f, 0.75f));
            make.Box(B.Stone, new Vector3(-2, 14.02f, 17.88f), new Vector3(1.9f, 0.4f, 0.85f)); make.Box(B.Slab, new Vector3(-2, 14.28f, 17.83f), new Vector3(2.1f, 0.14f, 1)); make.Box(B.Iron, new Vector3(-1.66f, 12.6f, 17.62f), new Vector3(0.07f, 0.18f, 0.08f));
            make.Box(B.Slab, new Vector3(-2, 11.3f, 16.85f), new Vector3(1.9f, 0.32f, 0.8f));
            foreach (var p in new[] { new Vector3(-4.2f, 1.3f, -21), new Vector3(6, 1.3f, -21), new Vector3(-21.4f, 1.3f, -12.2f), new Vector3(20.6f, 1.3f, -17.2f), new Vector3(-10.4f, Terrace, 10.6f), new Vector3(4, Terrace, 10), new Vector3(-6.6f, 11.3f, 13.6f) }) Lantern(make, p);
            make.Build(transform, "Repair", shader, owned);
            Physics.SyncTransforms();
            Plants.Scatter(transform, shader, owned, 8, 420, new Vector2(0, 8), new Vector2(46, 28), hit => hit.collider.name.StartsWith("Terrain_"));
        }

        // Moves the cliff behind the village houses: they were sunk into it and their roofs stuck out of the grass above.
        private Mesh CutBack(Transform root, MeshFilter filter)
        {
            var place = root.worldToLocalMatrix * filter.transform.localToWorldMatrix; var back = place.inverse; var mesh = Instantiate(filter.sharedMesh); owned.Add(mesh); var points = mesh.vertices;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = place.MultiplyPoint3x4(points[i]); if (p.z > 10 || Mathf.Abs(p.x) > 17) continue;
                p.z = Mathf.Max(p.z, p.y < 2 ? 2.9f : p.y < 6 ? 3.05f : 3.35f); points[i] = back.MultiplyPoint3x4(p);
            }
            mesh.vertices = points; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        // Each piece of trunk is a separate narrow shell; leaves are wide.
        private void Trunks(Transform root, MeshFilter filter)
        {
            var place = root.worldToLocalMatrix * filter.transform.localToWorldMatrix; var points = filter.sharedMesh.vertices.Select(v => place.MultiplyPoint3x4(v)).ToArray(); var indices = filter.sharedMesh.triangles;
            var ids = new Dictionary<Vector3Int, int>(); var weld = new int[points.Length];
            for (int i = 0; i < points.Length; i++) { var key = Vector3Int.RoundToInt(points[i] * 1000); if (!ids.TryGetValue(key, out weld[i])) ids.Add(key, weld[i] = ids.Count); }
            var parent = Enumerable.Range(0, ids.Count).ToArray(); int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            for (int i = 0; i < indices.Length; i += 3) { parent[Find(weld[indices[i]])] = Find(weld[indices[i + 1]]); parent[Find(weld[indices[i + 1]])] = Find(weld[indices[i + 2]]); }
            var shells = new Dictionary<int, Bounds>();
            for (int i = 0; i < indices.Length; i++) { int id = Find(weld[indices[i]]); if (shells.TryGetValue(id, out Bounds b)) { b.Encapsulate(points[indices[i]]); shells[id] = b; } else shells.Add(id, new Bounds(points[indices[i]], Vector3.zero)); }
            var solid = new List<int>();
            for (int i = 0; i < indices.Length; i += 3) { var size = shells[Find(weld[indices[i]])].size; if (size.x < 0.75f && size.z < 0.75f) { solid.Add(indices[i]); solid.Add(indices[i + 1]); solid.Add(indices[i + 2]); } }
            if (solid.Count == 0) { Debug.LogError("No palm trunks found."); return; }
            var mesh = new Mesh { name = "Palm trunks", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(points); mesh.SetTriangles(solid, 0); mesh.RecalculateBounds(); owned.Add(mesh);
            var trunks = new GameObject("Palm trunks").AddComponent<MeshCollider>(); trunks.transform.SetParent(transform, false); trunks.sharedMesh = mesh;
        }

        // Along the cliff above the houses, where the drop is.
        private void Fence(B make, Mesh upper)
        {
            var edge = upper.vertices.Where(v => v.y > Terrace - 0.05f && v.z < 4.9f && Mathf.Abs(v.x) < 16.5f).Distinct().OrderBy(v => v.x).ToArray(); Vector3 last = default; bool any = false;
            for (int i = 1; i < edge.Length; i++)
            {
                Vector3 a = edge[i - 1], b = edge[i]; int count = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 1.8f));
                for (int k = 0; k <= count; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (float)k / count) + Vector3.forward * 0.3f; p.y = Terrace; if (any && Vector3.Distance(p, last) < 0.4f) continue;
                    make.Box(B.Timber, p + Vector3.up * 0.5f, new Vector3(0.16f, 1.1f, 0.16f));
                    if (any) foreach (float y in new[] { 0.45f, 0.88f }) make.Beam(B.Timber, last + Vector3.up * y, p + Vector3.up * y, 0.055f, true, 5);
                    last = p; any = true;
                }
            }
        }

        private static void Lantern(B make, Vector3 foot)
        {
            make.Box(B.Timber, foot + Vector3.up * 1.2f, new Vector3(0.16f, 2.6f, 0.16f)); make.Box(B.Timber, foot + new Vector3(0.3f, 2.4f, 0), new Vector3(0.75f, 0.1f, 0.1f));
            make.Beam(B.Iron, foot + new Vector3(0.58f, 2.4f, 0), foot + new Vector3(0.58f, 2.2f, 0), 0.02f, false); make.Box(B.Light, foot + new Vector3(0.58f, 2.02f, 0), new Vector3(0.22f, 0.32f, 0.22f)); make.Box(B.Iron, foot + new Vector3(0.58f, 2.21f, 0), new Vector3(0.32f, 0.07f, 0.32f));
        }

        private void OnDestroy() { foreach (var item in owned) if (item != null) Destroy(item); }
    }
}
