using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    // Berths at the two finished islands and the salt works. Positions are local to the island roots, so moving
    // an island in the scene moves its berth too. Water seaward of each pier edge must stay clear.
    public static class HarborSetup
    {
        public const float HullToPier = 3.6f;
        private static readonly Color Timber = new Color(0.47f, 0.32f, 0.2f);
        private static readonly Color Post = new Color(0.3f, 0.21f, 0.12f);

        public static void Install(ShipController ship, TradeManager trade, Material material)
        {
            var berths = new List<MooringBerth>();
            foreach (var root in ship.IslandRoots)
            {
                if (root == null) continue;
                if (root.name == "Lighthouse island")
                {
                    // The central pier ends at z = -36; the DockLanding marker stands two metres inshore.
                    berths.Add(Berth(root, TradeVoyage.Ports[0], new Vector3(1, 1.25f, -36), 2.2f, material));
                    Board(root, trade, 0, new Vector3(3.2f, 1.25f, -31.9f), 90, new Vector3(-1, 1.75f, -32.5f),
                        new Bounds(new Vector3(1, 3, -27), new Vector3(5, 4, 18)), material);
                    Shipyard(root, trade, 0, new Vector3(3.2f, 1.25f, -28), 90, material);
                }
                else if (root.name == "Market harbor")
                {
                    // Decorative ships block the heads of the original docks. This spur reaches
                    // open water south of them, between two of the first dock's posts.
                    ShipPhysicsSetup.MakeBox("Mooring spur", root, new Vector3(-19, 1.2f, -23), new Vector3(3.2f, 0.3f, 10), material, Timber, true);
                    foreach (float z in new[] { -21.0f, -24.5f, -27.7f })
                        foreach (int side in new[] { -1, 1 })
                            ShipPhysicsSetup.MakeBox("Spur post", root, new Vector3(-19 + side * 1.4f, -0.45f, z), new Vector3(0.25f, 3, 0.25f), material, Post, false);
                    berths.Add(Berth(root, TradeVoyage.Ports[1], new Vector3(-19, 1.35f, -28), 1.45f, material));
                    Board(root, trade, 1, new Vector3(-22.9f, 1.35f, -14.2f), 0, new Vector3(-27.8f, 1.85f, -17),
                        new Bounds(new Vector3(-19.5f, 3, -21), new Vector3(19, 4, 14)), material);
                    Shipyard(root, trade, 1, new Vector3(-15, 1.35f, -17.8f), 180, material);
                }
            }
            var salt = SaltIsland.Install(ship.transform.parent, ship, material);
            const float end = SaltIsland.PierEnd, ground = SaltIsland.Ground;
            berths.Add(Berth(salt, TradeVoyage.Ports[2], new Vector3(0, ground, end), 2.2f, material));
            Board(salt, trade, 2, new Vector3(2.2f, ground, end + 4.1f), 90, new Vector3(-2, ground + 0.5f, end + 3.5f),
                new Bounds(new Vector3(0, 3, end + 9), new Vector3(5, 4, 18)), material);
            Shipyard(salt, trade, 2, new Vector3(2.2f, ground, end + 8), 90, material);
            SeaReefs.Install(ship.transform.parent, ship, material);
            ship.State.SetBerths(berths.ToArray());
            ship.gameObject.AddComponent<Gangway>().Initialize(ship, material);
            if (berths.Count == 0) Debug.LogWarning("No finished islands assigned to the ship: mooring is unavailable.");
        }

        // The board faces local -Z of its own transform; readers stand on that side.
        private static void Board(Transform root, TradeManager trade, int port, Vector3 foot, float yaw, Vector3 crates, Bounds pier, Material material)
        {
            BuildBoard("Contract board", root, foot, yaw, TradeVoyage.ContractsPerPort, new Color(0.75f, 0.2f, 0.12f), material)
                .Configure(trade, root, port, crates, pier);
        }

        private static void Shipyard(Transform root, TradeManager trade, int port, Vector3 foot, float yaw, Material material)
        {
            BuildBoard("Shipyard board", root, foot, yaw, TradeVoyage.Upgrades.Length, new Color(0.12f, 0.36f, 0.55f), material)
                .ConfigureShipyard(trade, port);
        }

        private static ContractBoard BuildBoard(string title, Transform root, Vector3 foot, float yaw, int sheets, Color roof, Material material)
        {
            var board = new GameObject(title).transform;
            board.SetParent(root, false); board.localPosition = foot; board.localRotation = Quaternion.Euler(0, yaw, 0);
            ShipPhysicsSetup.MakeBox("Board panel", board, new Vector3(0, 1.55f, 0), new Vector3(2, 1.2f, 0.12f), material, Timber, true);
            ShipPhysicsSetup.MakeBox("Board roof", board, new Vector3(0, 2.25f, -0.08f), new Vector3(2.3f, 0.1f, 0.45f), material, roof, false);
            foreach (int side in new[] { -1, 1 })
                ShipPhysicsSetup.MakeBox("Board post", board, new Vector3(side * 0.95f, 1.1f, 0.02f), new Vector3(0.12f, 2.2f, 0.12f), material, Post, false);
            for (int i = 0; i < sheets; i++)
                ShipPhysicsSetup.MakeBox("Contract sheet", board, new Vector3((i - (sheets - 1) / 2f) * 1.8f / sheets, 1.55f, -0.07f), new Vector3(1.35f / sheets, 0.75f, 0.02f), material, new Color(0.93f, 0.89f, 0.76f), false);
            return board.gameObject.AddComponent<ContractBoard>();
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
