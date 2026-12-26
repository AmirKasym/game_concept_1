#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TradeWinds
{
    // Two promises about a port: what is drawn is solid, and its streets can be walked end to end.
    public static class IslandCheck
    {
        // Greenery, water and hanging cloth are meant to be passed through.
        private static readonly string[] Soft = { "Plants", "leaf", "Vegetation", "water", "Salt pan", "Salt crust", "Sail", "Berth flag", "Contract sheet", "rope (trim)" };
        private const int Samples = 1500;

        public static void Run(Transform root, Action<bool, string> check)
        {
            Physics.SyncTransforms(); Solid(root, check);
            foreach (var way in Ways(root.name)) Walk(root, way.Key, way.Value, check);
        }

        // From half a metre in front of every sampled spot, a ray towards it must be stopped there or earlier.
        // Thin trim has no collision of its own and must lie against something solid.
        private static void Solid(Transform root, Action<bool, string> check)
        {
            var random = new System.Random(4); int spots = 0, open = 0, parts = 0; var worst = new List<string>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>(); if (renderer == null || !renderer.enabled || Soft.Any(name => filter.name.Contains(name)) && !filter.name.EndsWith("pole")) continue;
                var mesh = filter.sharedMesh; if (!mesh.isReadable) { check(false, filter.name + " cannot be read"); continue; }
                bool trim = filter.GetComponent<Collider>() == null; var points = mesh.vertices; var indices = mesh.triangles; int count = Mathf.Min(Samples, indices.Length / 3 * 4), holes = 0; string where = ""; parts++;
                for (int i = 0; i < count; i++)
                {
                    int t = random.Next(indices.Length / 3) * 3; float a = (float)random.NextDouble(), b = (float)random.NextDouble(); if (a + b > 1) { a = 1 - a; b = 1 - b; }
                    Vector3 p0 = filter.transform.TransformPoint(points[indices[t]]), p1 = filter.transform.TransformPoint(points[indices[t + 1]]), p2 = filter.transform.TransformPoint(points[indices[t + 2]]);
                    Vector3 spot = p0 + (p1 - p0) * a + (p2 - p0) * b, normal = Vector3.Cross(p1 - p0, p2 - p0).normalized; if (normal == Vector3.zero || spot.y < -0.5f) continue;
                    spots++; bool solid = trim ? Physics.CheckSphere(spot, 0.3f, ~0, QueryTriggerInteraction.Ignore) : Physics.Raycast(spot + normal * 0.5f, -normal, 0.54f, ~0, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(spot, 0.02f, ~0, QueryTriggerInteraction.Ignore);
                    if (!solid) { holes++; where = root.InverseTransformPoint(spot).ToString("F1"); }
                }
                open += holes; if (holes > 0) worst.Add(filter.name + " " + holes + "/" + count + " at " + where);
            }
            check(open == 0 && spots > 1000, root.name + ": " + parts + " visible parts, " + spots + " spots, passable " + open + (worst.Count > 0 ? ": " + string.Join("; ", worst.Take(8)) : ""));
        }

        // The same body and limits as a sailor. Points give the way in the plane and the height expected there.
        private static void Walk(Transform root, string name, Vector3[] way, Action<bool, string> check)
        {
            var body = new GameObject("Walking probe").AddComponent<CharacterController>(); body.height = 1.8f; body.radius = 0.28f; body.center = Vector3.up * 0.9f; body.skinWidth = 0.025f; body.stepOffset = 0.35f; body.slopeLimit = 55;
            body.enabled = false; body.transform.position = root.TransformPoint(way[0]) + Vector3.up * 0.15f; body.enabled = true; Physics.SyncTransforms(); string stuck = "";
            for (int i = 1; i < way.Length && stuck == ""; i++)
            {
                Vector3 target = root.TransformPoint(way[i]); int budget = Mathf.CeilToInt(Vector3.Distance(body.transform.position, target) / 0.054f * 1.6f) + 60; bool there = false;
                for (int step = 0; step < budget && !there; step++)
                {
                    Vector3 left = target - body.transform.position; left.y = 0; there = left.magnitude < 0.2f;
                    body.Move(Vector3.ClampMagnitude(left, 0.054f) + Vector3.down * 0.08f);
                }
                if (!there || Mathf.Abs(body.transform.position.y - target.y) > 0.4f) stuck = " stopped at " + root.InverseTransformPoint(body.transform.position).ToString("F1") + " on the way to " + way[i].ToString("F1");
            }
            if (Application.isPlaying) UnityEngine.Object.Destroy(body.gameObject); else UnityEngine.Object.DestroyImmediate(body.gameObject);
            check(stuck == "", root.name + ", " + name + (stuck == "" ? ": walked" : ":" + stuck));
        }

        private static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }

        private static Dictionary<string, Vector3[]> Ways(string island)
        {
            const float q = HarborTown.Quay + 0.05f, s = HarborTown.Square, u = HarborTown.Street, d = HarborTown.DockTop;
            if (island == "Market harbor") return new Dictionary<string, Vector3[]> {
                { "berth to boards", new[] { P(-19, d, -27), P(-19, d, -19), P(-22.9f, d, -16.2f), P(-19, d, -16.5f), P(-15, d, -16.3f), P(-12.8f, q, -16.4f) } },
                { "quay and docks", new[] { P(-12.8f, q, -16.4f), P(-12.8f, q, -4), P(-23, d, -3.9f), P(-12.8f, q, -4), P(-12.8f, q, 9), P(-21, d, 9.6f), P(-12.8f, q, 9), P(-12.8f, q, 19.6f), P(-21, d, 20) } },
                { "market road", new[] { P(-12.8f, q, -16.4f), P(-6, q, -17.2f), P(9, q, -17.4f), P(20, q, -15.6f), P(28.6f, q, -8.4f), P(31.6f, q, 2), P(32, q, 8.6f) } },
                { "main stairs to the street", new[] { P(9, q, -17), P(9, s, -7.2f), P(11.8f, s, -4), P(12.2f, s, 1), P(9, s, 5), P(9, u, 14.6f), P(-6, u, 16.8f), P(9, u, 16.8f), P(26, u, 16.8f), P(26.9f, u, 22) } },
                { "side stairs", new[] { P(31, q, 2), P(22, s, 2), P(19, s, 2), P(18, s, 4.3f), P(3, s, 4.8f), P(-3.6f, s, 6.4f) } },
                { "shore to the grass", new[] { P(12, 0.3f, -27), P(12, HarborTown.Quay, -22.6f), P(9.5f, q, -17.6f) } } };
            if (island == "Lighthouse island") return new Dictionary<string, Vector3[]> {
                { "pier to promenade", new[] { P(1, 1.25f, -35), P(1, 1.25f, -18), P(-14, 1.25f, -15.8f), P(-23, 1.25f, -13), P(-14, 1.25f, -15.8f), P(0, 1.25f, -18), P(15, 1.25f, -16), P(22, 1.25f, -11) } },
                { "village lane", new[] { P(-23, 1.25f, -9), P(-14, 1.25f, -7), P(0, 1.25f, -8), P(13, 1.25f, -7), P(23, 1.25f, -9) } },
                { "behind the houses", new[] { P(5, 1.25f, -5), P(5, 1.2f, 1.4f) } },
                { "west ascent", new[] { P(-23, 1.25f, -9), P(-25, 3.8f, -1), P(-22, 6.25f, 7), P(-17, 6.25f, 10) } },
                { "east ascent", new[] { P(23, 1.25f, -9), P(25, 3.8f, -1), P(22, 6.25f, 7), P(17, 6.25f, 10) } },
                { "upper terrace", new[] { P(-19, 6.25f, 10), P(-12, 6.25f, 8), P(0, 6.25f, 7.5f), P(13, 6.25f, 7), P(20, 6.25f, 9), P(20, 6.25f, 14) } },
                { "to the lighthouse door", new[] { P(14, 6.25f, 9), P(14, 8, 17), P(11.2f, 9.1f, 20.5f), P(11, 10.2f, 25), P(7, 11.25f, 28), P(-2, 11.25f, 26), P(-7, 11.25f, 24), P(-7, 11.25f, 18), P(-2, 11.25f, 15.9f), P(-2, 11.7f, 17.25f) } },
                { "west bridge and under the watchtower", new[] { P(-18, 6.25f, 15), P(-27, 6.03f, 15), P(-36, 5.05f, 15), P(-37, 5.05f, 13.6f), P(-37, 5.05f, 11), P(-37, 5.05f, 7) } },
                { "east high bridge", new[] { P(18, 6.25f, 18), P(27, 5.53f, 18), P(36, 4.05f, 18) } },
                { "south bridge", new[] { P(24, 1.25f, -13), P(28.5f, 3.1f, -13), P(32.25f, 4.32f, -13), P(36.4f, 4.05f, -13), P(37, 4.05f, -9) } } };
            return new Dictionary<string, Vector3[]> { { "pier to the beach", new[] { P(0, SaltIsland.Ground, SaltIsland.PierEnd + 1), P(0, SaltIsland.Ground, -14) } } };
        }
    }

    public sealed partial class VoyageSmokeTest
    {
        private System.Collections.IEnumerator RunIslands()
        {
            yield return Keys(1); var roots = new List<Transform>(player.OfflineActor.HomeShip.IslandRoots); roots.Add(FindFirstObjectByType<SaltIsland>().transform);
            Check(roots.Count == 3, "Three ports");
            foreach (var root in roots) { IslandCheck.Run(root, Check); yield return null; }
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": islands failures=" + systemFailures + "\n" + systemResults);
        }
    }
}
#endif
