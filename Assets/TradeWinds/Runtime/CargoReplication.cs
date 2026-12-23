using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace TradeWinds
{
    public struct CargoAttachment : INetworkSerializable, System.IEquatable<CargoAttachment>
    {
        public int id;
        public CargoState state;
        public long carrier;
        public bool riding; // Loose or carried on deck: the pose is relative to the ship.
        public Vector3 localPosition;
        public Quaternion localRotation;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id); serializer.SerializeValue(ref state); serializer.SerializeValue(ref carrier); serializer.SerializeValue(ref riding);
            serializer.SerializeValue(ref localPosition); serializer.SerializeValue(ref localRotation);
        }
        public bool Equals(CargoAttachment other)
        {
            return id == other.id && state == other.state && carrier == other.carrier && riding == other.riding
                && localPosition == other.localPosition && localRotation == other.localRotation;
        }
    }

    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(NetworkRigidbody))]
    public sealed class CargoReplication : NetworkBehaviour
    {
        public NetworkVariable<CargoAttachment> Attachment = new NetworkVariable<CargoAttachment>();
        private PickableItem item;
        private NetworkTransform motion;
        private bool wasRiding;
        private Vector3 ridePosition;
        private Quaternion rideRotation;
        private CoopSession session;

        public void PrepareSpawn()
        {
            item = GetComponent<PickableItem>(); motion = GetComponent<NetworkTransform>();
            Attachment.Value = Capture();
            motion.InLocalSpace = item.State == CargoState.Secured;
        }
        public override void OnNetworkSpawn()
        {
            item = GetComponent<PickableItem>(); motion = GetComponent<NetworkTransform>();
            session = FindFirstObjectByType<CoopSession>();
            if (!IsServer) session.RegisterCargo(Attachment.Value.id, item);
            item.SetReplica(!IsServer);
            Attachment.OnValueChanged += Changed;
            item.Impact += Impact;
            if (!IsServer) Apply(Attachment.Value);
        }
        private CargoAttachment Capture()
        {
            var pose = item.Capture();
            var result = new CargoAttachment { id = pose.id, state = pose.state, carrier = pose.carrier, localRotation = Quaternion.identity };
            if (pose.state == CargoState.Secured) { result.localPosition = pose.position; result.localRotation = pose.rotation; return result; }
            Transform hull = item.HomeShip.transform;
            result.riding = (pose.state == CargoState.Loose || pose.state == CargoState.Carried) && item.HomeShip.OnDeck(transform.position);
            if (result.riding)
            {
                result.localPosition = hull.InverseTransformPoint(transform.position);
                result.localRotation = Quaternion.Inverse(hull.rotation) * transform.rotation;
            }
            return result;
        }
        private void LateUpdate()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                var value = Capture();
                bool changedSpace = motion.InLocalSpace != (value.state == CargoState.Secured);
                bool toggledStorage = (Attachment.Value.state == CargoState.Stored) != (value.state == CargoState.Stored);
                Attachment.Value = value;
                motion.InLocalSpace = value.state == CargoState.Secured;
                if (changedSpace || toggledStorage) motion.Teleport(motion.InLocalSpace ? transform.localPosition : transform.position,
                    motion.InLocalSpace ? transform.localRotation : transform.rotation, transform.localScale);
            }
            else if (Attachment.Value.state == CargoState.Secured)
            {
                // Exact ship-relative anchoring avoids interpolation drift while the hull rocks.
                transform.localPosition = Attachment.Value.localPosition;
                transform.localRotation = Attachment.Value.localRotation;
                wasRiding = false;
            }
            else if (Attachment.Value.riding) Ride();
            else wasRiding = false;
        }

        // World positions of cargo and hull arrive on different timelines. On a moving deck that
        // looks like shaking, so crates aboard are drawn relative to the hull instead.
        private void Ride()
        {
            Transform hull = item.HomeShip.transform;
            if (!wasRiding)
            {
                ridePosition = hull.InverseTransformPoint(transform.position);
                rideRotation = Quaternion.Inverse(hull.rotation) * transform.rotation;
                if (Vector3.Distance(ridePosition, Attachment.Value.localPosition) > 3) { ridePosition = Attachment.Value.localPosition; rideRotation = Attachment.Value.localRotation; }
                wasRiding = true;
            }
            float follow = 1 - Mathf.Exp(-18 * Time.deltaTime);
            ridePosition = Vector3.Lerp(ridePosition, Attachment.Value.localPosition, follow);
            rideRotation = Quaternion.Slerp(rideRotation, Attachment.Value.localRotation, follow);
            transform.SetPositionAndRotation(hull.TransformPoint(ridePosition), hull.rotation * rideRotation);
        }
        private void Changed(CargoAttachment before, CargoAttachment after) 
        {
            // Riding crates change every tick; only a new state needs reattaching.
            if (!IsServer && (before.state != after.state || after.state == CargoState.Secured)) Apply(after);
        }
        private void Apply(CargoAttachment value)
        {
            item.ApplyNetworkAttachment(value.state);
            motion.InLocalSpace = value.state == CargoState.Secured;
            if (motion.InLocalSpace) { transform.localPosition = value.localPosition; transform.localRotation = value.localRotation; }
        }
        private void Impact(Vector3 position, float strength) { if (IsServer) ImpactRpc(position, strength); }
        [Rpc(SendTo.NotServer)]
        private void ImpactRpc(Vector3 position, float strength)
        {
            if (session != null) session.GetComponent<VoyageFeedback>().PlayImpact(position, strength);
        }
        public override void OnNetworkDespawn()
        {
            Attachment.OnValueChanged -= Changed;
            if (item != null) item.Impact -= Impact;
        }
    }
}
