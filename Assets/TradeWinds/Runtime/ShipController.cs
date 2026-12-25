using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    [DefaultExecutionOrder(-100)]
    public sealed class ShipController : MonoBehaviour
    {
        public ShipSimulation State { get; private set; }
        public float SeaStrength { get; set; } = 0.6f;
        public float StormSea { get; set; } // At least SeaStrength; raised by StormManager.
        public float VisibleSea { get { return Mathf.Max(SeaStrength, StormSea); } }
        public float Steering { get; set; }
        public float SailChange { get; set; }
        public bool Paused { get; set; }
        public ShipActor Helmsman { get; private set; }
        public Collider Obstacle { get; private set; } // The last shore the hull ran into.
        public event System.Action<Collider, double> Ran; // Obstacle and speed, on the simulating side only.
        private Vector3 linearVelocity, angularVelocity;
        private bool hasPreviousPose;
        [SerializeField] private Transform wheel;
        [SerializeField] private Transform sail;
        [SerializeField] private Vector3[] islands;
        [SerializeField] private Transform[] detailedIslandRoots = System.Array.Empty<Transform>();
        private readonly List<Transform> extraShores = new List<Transform>();
        private readonly Collider[] shoreHits = new Collider[256];

        public IReadOnlyList<Transform> IslandRoots { get { return detailedIslandRoots; } }
        public void AddShore(Transform shore) { extraShores.Add(shore); }

        private void Awake() { State = new ShipSimulation(); }

        public void Initialize(Transform wheelVisual, Transform sailVisual, Vector3[] obstacles)
        {
            State = new ShipSimulation();
            wheel = wheelVisual;
            sail = sailVisual;
            islands = obstacles;
        }

        private void FixedUpdate()
        {
            if (State == null) return;
            if (Paused) { UpdatePresentation(); Physics.SyncTransforms(); return; }
            double x = State.X, z = State.Z, previousHeading = State.Heading;
            State.Step(Time.fixedDeltaTime, Steering, SailChange);
            // Mooring follows a path that is clear by construction.
            if (State.Mooring != MooringPhase.None) { UpdatePresentation(); Physics.SyncTransforms(); return; }
            // A ship at rest already lies in a clear pose; checking it again could only invent an obstacle.
            bool moved = State.X != x || State.Z != z || State.Heading != previousHeading;
            if (moved && TouchesDetailedShore())
            {
                double speed = State.Speed; State.StopAtObstacle(x, z, previousHeading);
                Ran?.Invoke(Obstacle, speed);
            }
            foreach (Vector3 island in islands)
            {
                var delta = new Vector2((float)State.X - island.x, (float)State.Z - island.z);
                if (delta.sqrMagnitude < (island.y + 11) * (island.y + 11))
                {
                    State.StopAtObstacle(x, z, previousHeading);
                    break;
                }
            }
            UpdatePresentation();
            Physics.SyncTransforms();
        }

        private bool TouchesDetailedShore()
        {
            // Check the hull at the proposed pose. Ignore crew, cargo and the ship itself.
            var center = new Vector3((float)State.X, 1, (float)State.Z);
            int count = Physics.OverlapBoxNonAlloc(center, new Vector3(2.9f, .85f, 7.2f), shoreHits,
                Quaternion.Euler(0, (float)State.Heading, 0), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                foreach (var root in detailedIslandRoots)
                    if (root != null && shoreHits[i].transform.IsChildOf(root)) { Obstacle = shoreHits[i]; return true; }
                foreach (var root in extraShores)
                    if (root != null && shoreHits[i].transform.IsChildOf(root)) { Obstacle = shoreHits[i]; return true; }
            }
            // A saturated query cannot establish that the next pose is clear.
            return count == shoreHits.Length;
        }

        public bool TryTakeHelm(ShipActor actor)
        {
            if (Helmsman != null || actor.Interaction.HeldItem != null || !actor.NearHelm) return false;
            actor.Respawn(DeckPlayer.HelmPosition); Helmsman = actor;
            return true;
        }

        public void ReleaseHelm(ShipActor actor)
        {
            if (Helmsman != actor) return;
            Helmsman = null; Steering = SailChange = 0;
        }

        public bool OnDeck(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            return Mathf.Abs(local.x) < 3.1f && Mathf.Abs(local.z) < 7.6f && local.y > 1.9f && local.y < 5;
        }

        public Vector3 GetPointVelocity(Vector3 point)
        { return linearVelocity + Vector3.Cross(angularVelocity, point - transform.position); }

        // One key for everything that holds the ship: mooring lines beside a berth, anchor elsewhere.
        public void ToggleAnchor()
        {
            if (State.Mooring == MooringPhase.Moored) State.CastOff();
            else if (State.Mooring == MooringPhase.None && !State.TryMoor()) State.ToggleAnchor();
        }

        // Derived from replicated state, so host and clients read the same hint.
        public string HelmHint
        {
            get
            {
                if (State.Mooring == MooringPhase.Approaching) return "Швартуемся…";
                if (State.Mooring == MooringPhase.CastingOff) return "Отходим от причала…";
                if (State.Mooring == MooringPhase.Moored) return "[B] Отдать швартовы";
                int berth = State.NearbyBerth();
                if (berth >= 0)
                    return System.Math.Abs(State.Speed) <= ShipSimulation.MooringMaxSpeed
                        ? "[B] Пришвартоваться: " + State.BerthAt(berth).name
                        : "Причал рядом. Сбавьте ход: удерживайте [S]";
                if (State.Anchored) return "[B] Поднять якорь";
                if (State.Blocked) return "Дальше хода нет. Удерживайте [S], чтобы отойти назад";
                if (State.Sail == 0 && State.Speed == 0) return "[W] Поставить парус   [S] Задний ход";
                return "";
            }
        }

        public void ResetVoyage()
        {
            State.Reset();
            Helmsman = null; hasPreviousPose = false;
            Steering = SailChange = 0;
        }

        public void UpdatePresentation()
        {
            float t = (float)State.Clock;
            float x = (float)State.X, z = (float)State.Z;
            float heading = (float)State.Heading;
            var forward = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            var right = Quaternion.Euler(0, heading, 0) * Vector3.right;
            float bow = Height(x + forward.x * 5, z + forward.z * 5, t);
            float stern = Height(x - forward.x * 5, z - forward.z * 5, t);
            float port = Height(x - right.x * 2, z - right.z * 2, t);
            float starboard = Height(x + right.x * 2, z + right.z * 2, t);
            float pitch = -Mathf.Atan2(bow - stern, 10) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(starboard - port, 4) * Mathf.Rad2Deg;
            Vector3 position = new Vector3(x, Height(x, z, t), z);
            Quaternion rotation = Quaternion.Euler(0, heading, 0) * Quaternion.Euler(pitch, 0, roll);
            // A jump is a reset or a restored position, not motion: the deck then moves at the ship's own speed.
            if (hasPreviousPose && (position - transform.position).sqrMagnitude < 1)
            {
                linearVelocity = (position - transform.position) / Time.fixedDeltaTime;
                Quaternion delta = rotation * Quaternion.Inverse(transform.rotation);
                delta.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180) angle -= 360;
                angularVelocity = Mathf.Abs(angle) < 0.0001f ? Vector3.zero : axis * angle * Mathf.Deg2Rad / Time.fixedDeltaTime;
            }
            else { linearVelocity = forward * (float)State.Speed; angularVelocity = Vector3.zero; hasPreviousPose = true; }
            transform.SetPositionAndRotation(position, rotation);
            wheel.localRotation = Quaternion.Euler(0, 0, (float)-State.Rudder * 85);
            sail.localScale = new Vector3(1, Mathf.Lerp(0.12f, 1, (float)State.Sail), 1);
        }

        private float Height(float x, float z, float t)
        {
            return (float)ShipSimulation.WaveHeight(x, z, t, VisibleSea * State.Sway);
        }
    }
}
