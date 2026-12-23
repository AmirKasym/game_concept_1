using UnityEngine;

namespace TradeWinds
{
    // Physical board on a pier. Finds nothing and decides nothing itself: forwards the
    // sailor's choice to the host's TradeManager.
    public sealed class ContractBoard : MonoBehaviour
    {
        public int Port { get; private set; }
        public bool Shipyard { get; private set; } // Sells upgrades instead of offering contracts.
        public TradeManager Trade { get; private set; }
        private Transform island;
        private Vector3 firstCrate;
        private Bounds pier;

        // All positions are local to the island root. The pier bounds are where goods count as ashore.
        public void Configure(TradeManager trade, Transform root, int port, Vector3 cratePosition, Bounds pierBounds)
        { Trade = trade; island = root; Port = port; firstCrate = cratePosition; pier = pierBounds; }

        public void ConfigureShipyard(TradeManager trade, int port) { Trade = trade; Port = port; Shipyard = true; }

        public Vector3 CratePosition(int index)
        { return island.TransformPoint(firstCrate + new Vector3(index % 3, 0, index / 3)); }

        public Quaternion CrateRotation { get { return island.rotation; } }
        public bool Contains(Vector3 world) { return pier.Contains(island.InverseTransformPoint(world)); }
    }
}
