using UnityEngine;

namespace TradeWinds
{
    // Marked area at the bow where crates can be lashed. Lashing is a crew action, not automatic.
    public static class CargoHold
    {
        private static readonly Bounds Area = new Bounds(new Vector3(0, 2.9f, 5.4f), new Vector3(5.1f, 1.7f, 2.1f));
        public static bool Contains(ShipController ship, Vector3 world)
        { return ship != null && Area.Contains(ship.transform.InverseTransformPoint(world)); }
    }
}
