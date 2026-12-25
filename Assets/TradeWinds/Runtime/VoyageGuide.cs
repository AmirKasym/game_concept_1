using System.Text;
using UnityEngine;

namespace TradeWinds
{
    // Tells the crew where the ports are and what to do next. Reads replicated state only,
    // so the host and every client get the same advice.
    public static class VoyageGuide
    {
        private static readonly string[] Points = { "С", "СВ", "В", "ЮВ", "Ю", "ЮЗ", "З", "СЗ" };

        // Null for headings between the eight named points.
        public static string PointAt(int degrees)
        { int value = ((degrees % 360) + 360) % 360; return value % 45 == 0 ? Points[value / 45] : null; }

        public static bool TryPort(ShipController ship, int port, out Vector3 position)
        {
            for (int i = 0; i < ship.State.BerthCount; i++)
            {
                var berth = ship.State.BerthAt(i);
                if (berth.name != TradeVoyage.Ports[port]) continue;
                position = new Vector3((float)berth.x, berth.pierHeight, (float)berth.z);
                return true;
            }
            position = Vector3.zero; return false;
        }

        public static float Bearing(Vector3 from, Vector3 to)
        { return Mathf.Repeat(Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg, 360); }

        public static float Distance(Vector3 from, Vector3 to)
        { return Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z)); }

        // What the port pays for today, as read through the spyglass.
        public static string Market(TradeVoyage state, int port)
        {
            var text = new StringBuilder("Покупает: ");
            bool first = true;
            for (int i = 0; i < TradeVoyage.Contracts.Length; i++)
            {
                if (TradeVoyage.Contracts[i].Destination != port) continue;
                if (!first) text.Append("  ·  ");
                first = false;
                text.Append(TradeVoyage.Contracts[i].Good.Name).Append(' ').Append(state.PriceOf(i));
                if (state.Shortage == i) text.Append(" (дефицит)");
            }
            return text.ToString();
        }

        public static string NextStep(ShipController ship, DeckPlayer player, TradeManager trade)
        {
            var state = ship.State; var terms = trade.State.Active;
            if (state.Mooring == MooringPhase.Approaching || state.Mooring == MooringPhase.CastingOff) return "";
            bool moored = state.Mooring == MooringPhase.Moored;
            int port = moored ? System.Array.IndexOf(TradeVoyage.Ports, state.BerthAt(state.Berth).name) : -1;
            if (terms == null)
            {
                if (moored) return "Сойдите по сходням к красной доске и возьмите контракт. Синяя доска — верфь.";
                return Sail(ship, player, Nearest(ship), "за контрактом");
            }
            int aboard = 0, lashed = 0;
            for (int i = 0; i < terms.Count; i++)
            {
                var crate = trade.Crate(i);
                if (crate == null || !ship.OnDeck(crate.transform.position)) continue;
                aboard++;
                if (crate.State == CargoState.Secured) lashed++;
            }
            if (moored && port == terms.Destination)
                return aboard > 0 ? "Вынесите ящики на причал. На борту ещё " + aboard + "." : "Нажмите [E] у красной доски, чтобы сдать груз.";
            if (moored)
            {
                if (aboard < terms.Count) return "Перенесите ящики с причала на корабль: " + aboard + " из " + terms.Count + ".";
                if (lashed < terms.Count) return "В море бывает всякое. Привяжите ящики [Q] в зелёной зоне на носу: " + lashed + " из " + terms.Count + ".";
                return "Груз закреплён. Отдайте швартовы: [B] у штурвала.";
            }
            return Sail(ship, player, terms.Destination, "сдавать груз");
        }

        private static int Nearest(ShipController ship)
        {
            int best = 0; float shortest = float.MaxValue;
            for (int i = 0; i < TradeVoyage.Ports.Length; i++)
                if (TryPort(ship, i, out Vector3 place) && Distance(ship.transform.position, place) < shortest)
                { shortest = Distance(ship.transform.position, place); best = i; }
            return best;
        }

        private static string Sail(ShipController ship, DeckPlayer player, int port, string purpose)
        {
            if (!TryPort(ship, port, out Vector3 place)) return "";
            Vector3 from = ship.transform.position;
            int berth = ship.State.NearbyBerth();
            if (berth >= 0 && ship.State.BerthAt(berth).name == TradeVoyage.Ports[port]) return "Причал рядом. Сбавьте ход и нажмите [B] у штурвала.";
            string course = TradeVoyage.Ports[port] + " — курс " + Bearing(from, place).ToString("000") + "°, " + Mathf.RoundToInt(Distance(from, place)) + " м";
            if (ship.State.Anchored) return (player.AtHelm ? "Поднимите якорь [B] и поставьте парус [W]. " : "Встаньте к штурвалу [E]. ") + course + ".";
            return "Идём " + purpose + ": " + course + ".";
        }
    }
}
