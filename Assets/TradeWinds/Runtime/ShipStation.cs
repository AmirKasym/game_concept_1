using UnityEngine;

namespace TradeWinds
{
    // A place on deck that is worked by holding E: the bilge pump or a broken plank.
    public sealed class ShipStation : MonoBehaviour
    {
        public const int Pump = -1;
        public StormManager Storm { get; private set; }
        public int Leak { get; private set; }
        public void Configure(StormManager storm, int leak) { Storm = storm; Leak = leak; }
    }
}
