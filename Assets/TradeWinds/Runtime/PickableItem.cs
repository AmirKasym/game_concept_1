using System;
using System.Collections;
using UnityEngine;

namespace TradeWinds
{
    public enum CargoState { Loose, Carried, Secured, Floating, Stored }
    [Serializable]
    public struct CargoPose
    {
        public int id;
        public Vector3 position;
        public Quaternion rotation;
        public CargoState state;
        public long carrier;
    }

    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class PickableItem : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float weight = 12;
        [SerializeField] private string itemName = "Ящик";
        public float Weight { get { return weight; } }
        public string ItemName { get { return itemName; } }
        public bool isCarried { get { return State == CargoState.Carried; } }
        public CargoState State { get; private set; }
        public PlayerInteraction Carrier { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool IsReplica { get; private set; }
        public int Id { get; private set; }
        private ShipController homeShip;
        public ShipController HomeShip { get { return homeShip; } }
        private Vector3 initialLocal;
        private Collider ownCollider;
        private float secureAfter;
        private float nextImpact;
        public event Action<Vector3, float> Impact;
        // Speed against the surface that was hit, measured relative to the moving ship.
        public event Action<PickableItem, float> Struck;
        public event Action<PickableItem, float> Slammed; // Slid across the deck into the ship's side.
        private const float SlamDamage = 2.5f; // A slide is slow, but the whole load lands on one edge.
        private Vector3 lastVelocity;
        private float deckContactUntil = -1;
        private bool startsLashed;
        private static PhysicsMaterial slick;
        private bool OnDeck { get { return State == CargoState.Loose && Time.time < deckContactUntil; } }

        private void OnCollisionStay(Collision collision)
        {
            if (IsReplica || State != CargoState.Loose || homeShip == null || collision.contactCount == 0) return;
            if (collision.transform.IsChildOf(homeShip.transform) && Vector3.Dot(collision.GetContact(0).normal, homeShip.transform.up) > 0.7f)
                deckContactUntil = Time.time + 0.1f;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsReplica && State == CargoState.Loose && collision.contactCount > 0)
            {
                Vector3 surface = homeShip != null && collision.transform.IsChildOf(homeShip.transform)
                    ? homeShip.GetPointVelocity(transform.position) : Vector3.zero;
                Vector3 normal = collision.GetContact(0).normal;
                float hit = Mathf.Abs(Vector3.Dot(lastVelocity - surface, normal));
                bool slam = OnDeck && Mathf.Abs(Vector3.Dot(normal, homeShip.transform.up)) < 0.5f && !(collision.collider is CharacterController);
                Struck?.Invoke(this, slam ? hit * SlamDamage : hit);
                if (slam) Slammed?.Invoke(this, hit);
            }
            float speed = collision.relativeVelocity.magnitude;
            if (IsReplica || speed < 1 || Time.time < nextImpact) return;
            nextImpact = Time.time + 0.2f;
            Impact?.Invoke(transform.position, speed);
        }

        private void Awake()
        {
            Body = GetComponent<Rigidbody>(); ownCollider = GetComponent<Collider>();
            gameObject.layer = LayerMask.NameToLayer("Cargo");
            weight = Mathf.Max(0.1f, weight); Body.mass = weight;
        }

        public void Configure(int id, ShipController ship, string title, float mass)
        {
            Id = id; homeShip = ship; itemName = title; weight = Mathf.Max(0.1f, mass);
            Body = GetComponent<Rigidbody>(); ownCollider = GetComponent<Collider>();
            Body.mass = weight; Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.sleepThreshold = 0; // Sleeping crates report no contacts and would stop riding with the deck.
            initialLocal = ship.transform.InverseTransformPoint(transform.position);
            ResetItem();
        }

        public bool TryPickUp(PlayerInteraction interaction)
        {
            if (IsReplica || isCarried || State == CargoState.Stored || interaction == null) return false;
            if (Vector3.Distance(interaction.Eye.position, ownCollider.ClosestPoint(interaction.Eye.position)) > 2.5f) return false;
            Carrier = interaction; State = CargoState.Carried;
            transform.SetParent(null, true);
            Body.isKinematic = false; Body.useGravity = false;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero;
            Body.constraints = RigidbodyConstraints.FreezeRotation;
            Physics.IgnoreCollision(ownCollider, interaction.Actor.Controller, true);
            return true;
        }

        public void Release(Vector3 inheritedVelocity, Vector3 impulse)
        {
            if (IsReplica || !isCarried) return;
            var previous = Carrier; Carrier = null; State = CargoState.Loose;
            transform.SetParent(null, true); Body.isKinematic = false; Body.useGravity = true;
            Body.constraints = RigidbodyConstraints.None;
            Body.linearVelocity = inheritedVelocity; lastVelocity = inheritedVelocity;
            Body.AddForce(impulse, ForceMode.Impulse);
            secureAfter = Time.time + 0.45f; // A throw must be able to leave the hold before it can be secured again.
            if (previous != null) StartCoroutine(RestoreCollision(previous.Actor.Controller));
        }

        private IEnumerator RestoreCollision(Collider previous)
        {
            yield return new WaitForSeconds(0.3f);
            if (previous != null && ownCollider != null && (Carrier == null || Carrier.Actor.Controller != previous))
                Physics.IgnoreCollision(ownCollider, previous, false);
        }

        public bool TrySecure(ShipController ship)
        {
            if (IsReplica || isCarried || State == CargoState.Secured || State == CargoState.Stored || Time.time < secureAfter) return false;
            if ((Body.linearVelocity - ship.GetPointVelocity(transform.position)).sqrMagnitude > 2.25f) return false;
            Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero;
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Body.isKinematic = true; Body.useGravity = false;
            transform.SetParent(ship.transform, true); State = CargoState.Secured;
            return true;
        }

        private void FixedUpdate()
        {
            if (Body == null || IsReplica) return;
            if (State == CargoState.Stored)
            {
                Body.useGravity = false; Body.isKinematic = true; // NGO may restore dynamics when it spawns the object.
                return;
            }
            if (OnDeck) RideDeck();
            SetSlick(OnDeck);
            if (!Body.isKinematic) lastVelocity = Body.linearVelocity;
            if (Carrier != null)
            {
                Vector3 velocity = (Carrier.HoldPoint.position - Body.position) * 16;
                Body.linearVelocity = Vector3.ClampMagnitude(velocity, 10);
                Body.MoveRotation(Quaternion.Slerp(Body.rotation, Carrier.HoldPoint.rotation, 0.25f));
            }
            else if (homeShip != null && transform.position.y < -50) ResetItem();
        }

        // The hull is moved kinematically and has no solver velocity, so contact friction would
        // drag every loose crate astern. Carry the crate with the deck and slide it by tilt only.
        private void RideDeck()
        {
            Vector3 deck = homeShip.GetPointVelocity(transform.position), up = homeShip.transform.up;
            Vector3 relative = Body.linearVelocity - deck;
            float lift = Mathf.Min(Vector3.Dot(relative, up), 0);
            Vector3 along = homeShip.transform.InverseTransformDirection(Vector3.ProjectOnPlane(relative, up));
            Vector3 pull = homeShip.transform.InverseTransformDirection(Vector3.ProjectOnPlane(Physics.gravity, up));
            double vx = along.x, vz = along.z;
            StormVoyage.Slide(ref vx, ref vz, pull.x, pull.z, Time.fixedDeltaTime);
            Body.linearVelocity = deck + homeShip.transform.TransformDirection(new Vector3((float)vx, 0, (float)vz)) + up * lift;
        }

        private void SetSlick(bool value)
        {
            if (slick == null) slick = new PhysicsMaterial("Crate on deck") { dynamicFriction = 0, staticFriction = 0, bounciness = 0, frictionCombine = PhysicsMaterialCombine.Minimum };
            PhysicsMaterial wanted = value ? slick : null;
            if (ownCollider.sharedMaterial != wanted) ownCollider.sharedMaterial = wanted;
        }

        public bool Lash() { return CargoHold.Contains(homeShip, transform.position) && TrySecure(homeShip); }

        public void Unlash()
        {
            if (IsReplica || State != CargoState.Secured) return;
            State = CargoState.Loose; transform.SetParent(null, true);
            Body.isKinematic = false; Body.useGravity = true;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.linearVelocity = lastVelocity = homeShip.GetPointVelocity(transform.position);
        }

        // Ship's own cargo that begins every voyage already lashed.
        public void LashAtStart() { startsLashed = true; ResetItem(); }

        public void WashOverboard(int side)
        {
            if (IsReplica || isCarried || State == CargoState.Stored) return;
            Unlash();
            Vector3 position = homeShip.transform.TransformPoint(new Vector3(side * 5.5f, 1, 1.5f));
            transform.position = position; Body.position = position; deckContactUntil = -1;
            Body.linearVelocity = lastVelocity = homeShip.transform.right * side * 2;
        }

        public void SetFloating(bool floating)
        {
            if (IsReplica || isCarried || State == CargoState.Secured || State == CargoState.Stored) return;
            State = floating ? CargoState.Floating : CargoState.Loose;
        }

        public void SetReplica(bool replica)
        {
            IsReplica = replica; Carrier = null;
            Body.collisionDetectionMode = replica || State == CargoState.Secured || State == CargoState.Stored ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousDynamic;
            Body.isKinematic = replica || State == CargoState.Secured || State == CargoState.Stored;
            Body.useGravity = !Body.isKinematic;
        }

        public CargoPose Capture()
        {
            bool secured = State == CargoState.Secured;
            return new CargoPose { id = Id, position = secured ? transform.localPosition : transform.position,
                rotation = secured ? transform.localRotation : transform.rotation, state = State,
                carrier = Carrier == null ? -1 : (long)Carrier.Actor.OwnerId };
        }

        public void Apply(CargoPose pose)
        {
            if (!IsReplica) return;
            State = pose.state;
            Transform parent = State == CargoState.Secured ? homeShip.transform : null;
            if (transform.parent != parent) transform.SetParent(parent, true);
            if (parent != null) { transform.localPosition = pose.position; transform.localRotation = pose.rotation; }
            else { Body.position = pose.position; Body.rotation = pose.rotation; }
        }

        public void ApplyNetworkAttachment(CargoState state)
        {
            if (!IsReplica) return;
            State = state; Show(state != CargoState.Stored);
            Transform parent = state == CargoState.Secured ? homeShip.transform : null;
            if (transform.parent != parent) transform.SetParent(parent, true);
        }

        // Contract crates stay spawned for the whole session and are hidden between contracts:
        // network objects then never have to appear or disappear during a voyage.
        public void Store()
        {
            if (IsReplica) return;
            if (Carrier != null) Carrier.Release(false);
            State = CargoState.Stored; Show(false);
            transform.SetParent(null, true);
            Body.constraints = RigidbodyConstraints.None;
            if (!Body.isKinematic) { Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero; }
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Body.useGravity = false; Body.isKinematic = true;
        }

        public void Unstore(Vector3 position, Quaternion rotation)
        {
            if (IsReplica || State != CargoState.Stored) return;
            transform.SetPositionAndRotation(position, rotation);
            Body.position = position; Body.rotation = rotation;
            State = CargoState.Loose; Show(true); lastVelocity = Vector3.zero;
            Body.isKinematic = false; Body.useGravity = true;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private bool labelled; // A fresh network copy may inherit the name but never the colour.
        public void SetGoods(string title, float mass, Color color)
        {
            if (labelled && itemName == title && weight == mass) return;
            labelled = true; itemName = title; weight = mass; Body.mass = mass;
            var properties = new MaterialPropertyBlock(); properties.SetColor("_BaseColor", color);
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.SetPropertyBlock(properties);
        }

        private void Show(bool visible)
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = visible;
            ownCollider.enabled = visible;
        }

        public void ResetItem()
        {
            if (homeShip == null || State == CargoState.Stored) return;
            if (Carrier != null) Carrier.Release(false);
            Carrier = null; State = CargoState.Loose;
            transform.SetParent(null, true);
            Body.isKinematic = false; Body.useGravity = true; Body.constraints = RigidbodyConstraints.None;
            Body.collisionDetectionMode = IsReplica ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousDynamic;
            Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero;
            Body.position = homeShip.transform.TransformPoint(initialLocal); Body.rotation = homeShip.transform.rotation;
            secureAfter = Time.time + 0.2f;
            if (IsReplica) Body.isKinematic = true;
            else if (startsLashed)
            {
                transform.SetPositionAndRotation(homeShip.transform.TransformPoint(initialLocal), homeShip.transform.rotation);
                secureAfter = 0; Body.linearVelocity = homeShip.GetPointVelocity(transform.position); TrySecure(homeShip);
            }
        }
    }
}
