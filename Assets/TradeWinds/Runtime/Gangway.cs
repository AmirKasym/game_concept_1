using UnityEngine;

namespace TradeWinds
{
    // Opens a bulwark gate and lays a ramp to the pier while moored. Follows ShipSimulation
    // only, so host and clients show the same ramp without extra network messages.
    public sealed class Gangway : MonoBehaviour
    {
        // Opening between two existing rail supports, clear of the mast, crates and cargo.
        private const float GateStart = -0.32f, GateEnd = 1.12f, GateCentre = 0.4f;
        private const float DeckTop = 2.16f, Reach = 5.7f, Thickness = 0.1f;
        private readonly GameObject[] bulwarkGates = new GameObject[2], railGates = new GameObject[2];
        private ShipController ship;
        private Transform ramp;
        public bool Deployed { get; private set; }

        public void Initialize(ShipController owner, Material material)
        {
            ship = owner;
            var children = new Transform[transform.childCount];
            for (int i = 0; i < children.Length; i++) children[i] = transform.GetChild(i);
            foreach (var child in children)
            {
                int side = child.localPosition.x < 0 ? 0 : 1;
                if (child.name == "Bulwark") bulwarkGates[side] = CutGate(child);
                else if (child.name == "Gunwale") railGates[side] = CutGate(child);
            }
            ramp = new GameObject("Gangway").transform;
            ramp.SetParent(transform, false);
            ShipPhysicsSetup.MakeBox("Gangway plank", ramp, new Vector3(0, -Thickness / 2, 0.5f), new Vector3(1.3f, Thickness, 1), material, new Color(0.62f, 0.46f, 0.29f), true);
            for (int i = 1; i < 8; i++)
                ShipPhysicsSetup.MakeBox("Gangway slat", ramp, new Vector3(0, 0.01f, i / 8f), new Vector3(1.3f, 0.02f, 0.02f), material, new Color(0.33f, 0.21f, 0.12f), false);
            ramp.gameObject.SetActive(false);
        }

        // Splits one long rail into two fixed pieces and a gate, keeping its material and collider.
        private static GameObject CutGate(Transform rail)
        {
            float start = rail.localPosition.z - rail.localScale.z / 2, end = rail.localPosition.z + rail.localScale.z / 2;
            var fore = Instantiate(rail.gameObject, rail.parent).transform;
            var gate = Instantiate(rail.gameObject, rail.parent).transform;
            gate.name = rail.name + " gate";
            Fit(rail, start, GateStart); Fit(fore, GateEnd, end); Fit(gate, GateStart, GateEnd);
            return gate.gameObject;
        }

        private static void Fit(Transform piece, float start, float end)
        {
            Vector3 position = piece.localPosition, scale = piece.localScale;
            position.z = (start + end) / 2; scale.z = end - start;
            piece.localPosition = position; piece.localScale = scale;
        }

        private void FixedUpdate()
        {
            if (ship == null || ship.State == null) return;
            var state = ship.State;
            bool moored = state.Mooring == MooringPhase.Moored;
            if (!moored && !Deployed) return;
            int side = 0;
            if (moored)
            {
                var berth = state.BerthAt(state.Berth);
                double angle = state.Heading * System.Math.PI / 180;
                side = System.Math.Cos(angle) * berth.outX - System.Math.Sin(angle) * berth.outZ > 0 ? 0 : 1; // The pier is opposite open water.
                // The hull still sways a little; keep the far end resting on the pier.
                float sign = side == 0 ? -1 : 1;
                Vector3 from = transform.TransformPoint(new Vector3(sign * 2.95f, DeckTop, GateCentre));
                Vector3 to = transform.TransformPoint(new Vector3(sign * Reach, DeckTop, GateCentre));
                to.y = berth.pierHeight + 0.02f;
                ramp.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                ramp.localScale = new Vector3(1, 1, Vector3.Distance(from, to));
            }
            if (moored == Deployed) return;
            Deployed = moored;
            ramp.gameObject.SetActive(moored);
            for (int i = 0; i < 2; i++)
            {
                bool closed = !moored || i != side;
                if (bulwarkGates[i] != null) bulwarkGates[i].SetActive(closed);
                if (railGates[i] != null) railGates[i].SetActive(closed);
            }
        }
    }
}
