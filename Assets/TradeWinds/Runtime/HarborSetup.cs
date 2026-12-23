using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    // Berths at the two finished islands. Positions are local to the island roots, so moving
    // an island in the scene moves its berth too. Water seaward of each pier edge must stay clear.
    public static class HarborSetup
    {
        public const float HullToPier = 3.6f;
        private static readonly Color Timber = new Color(0.47f, 0.32f, 0.2f);
        private static readonly Color Post = new Color(0.3f, 0.21f, 0.12f);

        public static void Install(ShipController ship, Material material)
        {
            var berths = new List<MooringBerth>();
            foreach (var root in ship.IslandRoots)
            {
                if (root == null) continue;
                if (root.name == "Lighthouse island")
                    berths.Add(Berth(root, "Маяк", new Vector3(1, 1.25f, -34), 2.2f, material));
                else if (root.name == "Market harbor")
                {
                    // Decorative ships block the heads of the original docks. This spur reaches
                    // open water south of them, between two of the first dock's posts.
                    ShipPhysicsSetup.MakeBox("Mooring spur", root, new Vector3(-19, 1.2f, -23), new Vector3(3.2f, 0.3f, 10), material, Timber, true);
                    foreach (float z in new[] { -21.0f, -24.5f, -27.7f })
                        foreach (int side in new[] { -1, 1 })
                            ShipPhysicsSetup.MakeBox("Spur post", root, new Vector3(-19 + side * 1.4f, -0.45f, z), new Vector3(0.25f, 3, 0.25f), material, Post, false);
                    berths.Add(Berth(root, "Торговая гавань", new Vector3(-19, 1.35f, -28), 1.45f, material));
                }
            }
            ship.State.SetBerths(berths.ToArray());
            ship.gameObject.AddComponent<Gangway>().Initialize(ship, material);
            if (berths.Count == 0) Debug.LogWarning("No finished islands assigned to the ship: mooring is unavailable.");
        }

        private static MooringBerth Berth(Transform root, string title, Vector3 edge, float flagOffset, Material material)
        {
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 foot = edge + new Vector3(side * flagOffset, 0, 0.25f);
                ShipPhysicsSetup.MakeBox("Berth flagpole", root, foot + Vector3.up * 2, new Vector3(0.12f, 4, 0.12f), material, Post, false);
                ShipPhysicsSetup.MakeBox("Berth flag", root, foot + new Vector3(side * 0.5f, 3.6f, 0), new Vector3(1, 0.6f, 0.05f), material, new Color(0.75f, 0.2f, 0.12f), false);
            }
            Vector3 outward = root.TransformDirection(Vector3.back); outward.y = 0; outward.Normalize();
            Vector3 edgeWorld = root.TransformPoint(edge), centre = edgeWorld + outward * HullToPier;
            return new MooringBerth { name = title, x = centre.x, z = centre.z, outX = outward.x, outZ = outward.z, pierHeight = edgeWorld.y };
        }
    }
}
