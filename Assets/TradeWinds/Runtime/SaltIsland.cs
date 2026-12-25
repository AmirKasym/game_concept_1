using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    // The third port, built at start from a fixed seed: a flat beach, a rocky hill, salt heaps
    // and a windmill. Local -Z is the seaward side of the pier, as on the other islands.
    public sealed class SaltIsland : MonoBehaviour
    {
        public static readonly Vector3 Position = new Vector3(600, 0, -300);
        public const float PierEnd = -40, Ground = 1.3f;
        private const int Sides = 40, Rings = 13;
        private const float Shore = 38;
        private static readonly Color Timber = new Color(0.47f, 0.32f, 0.2f), Dark = new Color(0.3f, 0.21f, 0.12f), Wall = new Color(0.86f, 0.81f, 0.68f),
            Roof = new Color(0.6f, 0.2f, 0.13f), White = new Color(0.95f, 0.95f, 0.93f);
        private readonly List<Object> owned = new List<Object>();
        private Transform sails;

        public static Transform Install(Transform world, ShipController ship, Material material)
        {
            var island = new GameObject("Salt island").AddComponent<SaltIsland>(); var root = island.transform;
            root.SetParent(world, false); root.localPosition = Position; root.localRotation = Quaternion.Euler(0, 180, 0); // The pier faces north, towards the other ports.
            island.Build(material); ship.AddShore(root);
            return root;
        }

        private static float Height(float x, float z)
        {
            float distance = Mathf.Sqrt(x * x + z * z);
            float edge = Mathf.InverseLerp(Shore, 26 + Mathf.Sin(Mathf.Atan2(z, x) * 5) * 1.5f, distance);
            float hill = 11 * Mathf.Exp(-((x - 3) * (x - 3) / 130 + (z - 17) * (z - 17) / 60));
            float bump = Mathf.Sin(x * 0.9f) * Mathf.Cos(z * 0.7f) * hill * 0.12f;
            return Mathf.Lerp(-3, Ground, edge) + (hill > 0.25f ? hill + bump : 0) * edge;
        }

        private void Build(Material material)
        {
            var sand = new List<Vector3>(); var grass = new List<Vector3>(); var rock = new List<Vector3>();
            for (int ring = 0; ring <= Rings; ring++) // The last ring is the slope into deep water.
                for (int i = 0; i < Sides; i++)
                {
                    Vector3 a = Point(ring, i), b = Point(ring, i + 1), c = Point(ring + 1, i), d = Point(ring + 1, i + 1);
                    if (ring > 0) Sort(a, b, c, sand, grass, rock);
                    Sort(b, d, c, sand, grass, rock);
                }
            Terrain("Salt island sand", sand, new Color(0.82f, 0.73f, 0.52f), material);
            Terrain("Salt island grass", grass, new Color(0.4f, 0.5f, 0.28f), material);
            Terrain("Salt island rock", rock, new Color(0.42f, 0.42f, 0.4f), material);

            // Pier: level with the beach, so crates are carried without a step.
            Box("Salt pier", new Vector3(0, Ground - 0.15f, (PierEnd - 18) / 2), new Vector3(5, 0.3f, -18 - PierEnd), Timber, true, material);
            for (float z = PierEnd + 0.6f; z < -24; z += 5)
                foreach (int side in new[] { -1, 1 }) Box("Pier pile", new Vector3(side * 2.3f, -0.6f, z), new Vector3(0.35f, 3.4f, 0.35f), Dark, false, material);

            float[,] heaps = { { -10, -6, 3.4f, 3.6f }, { -15, -1, 2.8f, 2.8f }, { -8, 1, 2.4f, 2.3f }, { -16, -9, 2.2f, 2 } };
            for (int i = 0; i < heaps.GetLength(0); i++)
            {
                var mesh = LowPoly.Spire("Salt heap", heaps[i, 2], heaps[i, 3], 12, 0.12f, 50 + i); owned.Add(mesh);
                LowPoly.Place(mesh, transform, new Vector3(heaps[i, 0], Ground - 0.05f, heaps[i, 1]), i * 25, material, White, true);
            }
            for (int i = 0; i < 6; i++) // Evaporation pans: shallow white frames on the beach.
            {
                var place = new Vector3(-20 + i % 2 * 5, Ground + 0.03f, 4 + i / 2 * 4.2f);
                if (Height(place.x, place.z) > Ground + 0.3f) continue;
                Box("Salt pan", place, new Vector3(4.2f, 0.12f, 3.4f), Dark, false, material);
                Box("Salt crust", place + Vector3.up * 0.04f, new Vector3(3.8f, 0.12f, 3), new Color(0.8f, 0.9f, 0.9f), false, material);
            }
            House(new Vector3(11, Ground, -9), new Vector3(7, 3.6f, 5), -12, Wall, Roof, material);
            House(new Vector3(-3, Ground, -4), new Vector3(4.5f, 3, 4), 8, Wall, new Color(0.35f, 0.4f, 0.42f), material);
            House(new Vector3(19, Ground, -2), new Vector3(3.6f, 2.6f, 3.6f), 30, new Color(0.5f, 0.27f, 0.2f), Dark, material); // Powder store, away from the others.
            for (int i = 0; i < 4; i++) Box("Powder keg", new Vector3(16 + i % 2 * 0.9f, Ground + 0.4f, -5 - i / 2 * 0.9f), new Vector3(0.7f, 0.8f, 0.7f), new Color(0.45f, 0.12f, 0.08f), true, material);

            var tower = LowPoly.Spire("Windmill tower", 2.6f, 12, 8, 0, 3); owned.Add(tower);
            LowPoly.Place(tower, transform, new Vector3(9, Ground - 0.1f, 1), 0, material, Wall, true);
            Box("Windmill cap", new Vector3(9, Ground + 8.4f, 1), new Vector3(2.6f, 1.6f, 2.8f), Roof, false, material);
            sails = new GameObject("Windmill sails").transform; sails.SetParent(transform, false); sails.localPosition = new Vector3(9, Ground + 8.4f, -0.9f);
            for (int i = 0; i < 4; i++)
            {
                var arm = new GameObject("Sail arm").transform; arm.SetParent(sails, false); arm.localRotation = Quaternion.Euler(0, 0, i * 90 + 20);
                ShipPhysicsSetup.MakeBox("Sail spar", arm, new Vector3(0, 2.6f, 0), new Vector3(0.16f, 5.2f, 0.16f), material, Dark, false);
                ShipPhysicsSetup.MakeBox("Sail cloth", arm, new Vector3(0.55f, 3.1f, 0), new Vector3(1, 3.8f, 0.05f), material, White, false);
            }
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 41 * Mathf.Deg2Rad, away = 27 + i % 3 * 2.5f; var place = new Vector3(Mathf.Cos(angle) * away, -1.2f, Mathf.Sin(angle) * away);
                if (place.z < -14 && Mathf.Abs(place.x) < 14) continue; // Keep the pier and the approach open.
                var mesh = LowPoly.Spire("Shore rock", 1.4f + i % 4 * 0.5f, 3 + i % 3, 7, 0.5f, 80 + i); owned.Add(mesh);
                LowPoly.Place(mesh, transform, place, i * 33, material, new Color(0.36f, 0.38f, 0.37f), true);
            }
            foreach (Transform child in GetComponentsInChildren<Transform>())
                if (child.name.StartsWith("Salt island ")) child.gameObject.layer = LayerMask.NameToLayer("Island");
        }

        private static Vector3 Point(int ring, int side)
        {
            if (ring > Rings) { float turn = side % Sides * Mathf.PI * 2 / Sides; return new Vector3(Mathf.Cos(turn) * 58, -16, Mathf.Sin(turn) * 58); }
            float angle = side % Sides * Mathf.PI * 2 / Sides, distance = ring * Shore / Rings; float x = Mathf.Cos(angle) * distance, z = Mathf.Sin(angle) * distance;
            return new Vector3(x, Height(x, z), z);
        }

        private static void Sort(Vector3 a, Vector3 b, Vector3 c, List<Vector3> sand, List<Vector3> grass, List<Vector3> rock)
        {
            float steep = Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.y), high = (a.y + b.y + c.y) / 3;
            LowPoly.Face(high > Ground + 0.6f && steep < 0.78f ? rock : high > Ground + 0.6f ? grass : sand, a, b, c, new Vector3(0, -200, 0));
        }

        private void Terrain(string title, List<Vector3> triangles, Color color, Material material)
        {
            if (triangles.Count == 0) return;
            var mesh = LowPoly.Build(title, triangles); owned.Add(mesh);
            LowPoly.Place(mesh, transform, Vector3.zero, 0, material, color, true);
        }

        private void Box(string title, Vector3 position, Vector3 size, Color color, bool solid, Material material)
        { ShipPhysicsSetup.MakeBox(title, transform, position, size, material, color, solid); }

        private void House(Vector3 foot, Vector3 size, float yaw, Color wall, Color roof, Material material)
        {
            var house = new GameObject("Salt works house").transform; house.SetParent(transform, false);
            house.localPosition = foot; house.localRotation = Quaternion.Euler(0, yaw, 0);
            ShipPhysicsSetup.MakeBox("House walls", house, new Vector3(0, size.y / 2, 0), size, material, wall, true);
            foreach (int side in new[] { -1, 1 })
            {
                var slope = ShipPhysicsSetup.MakeBox("House roof", house, new Vector3(side * size.x * 0.26f, size.y + size.x * 0.13f, 0), new Vector3(size.x * 0.62f, 0.22f, size.z + 0.8f), material, roof, false);
                slope.transform.localRotation = Quaternion.Euler(0, 0, side * -28);
                ShipPhysicsSetup.MakeBox("House window", house, new Vector3(side * size.x * 0.28f, size.y * 0.55f, -size.z / 2 - 0.02f), new Vector3(0.8f, 0.9f, 0.08f), material, new Color(0.95f, 0.78f, 0.42f), false);
            }
            ShipPhysicsSetup.MakeBox("House door", house, new Vector3(0, 1, -size.z / 2 - 0.03f), new Vector3(1.1f, 2, 0.1f), material, Dark, false);
        }

        private void Update() { if (sails != null) sails.Rotate(0, 0, Time.deltaTime * 22, Space.Self); }
        private void OnDestroy() { foreach (var item in owned) if (item != null) Destroy(item); }
    }
}
