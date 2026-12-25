using System;
using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    // Connects the trade rules to physical crates. Only the side that simulates the voyage
    // (solo player or host) calls Choose/Deliver; clients receive TradeSnapshot.
    public sealed class TradeManager : MonoBehaviour
    {
        public const int FirstCrateId = 3; // Ids below belong to the ship's own crates.
        public const int AbandonChoice = 4;
        private static readonly Dictionary<string, Color> GoodColors = new Dictionary<string, Color> {
            { "Рыба", new Color(0.35f, 0.5f, 0.62f) }, { "Стекло", new Color(0.62f, 0.8f, 0.78f) }, { "Железо", new Color(0.24f, 0.25f, 0.28f) },
            { "Фрукты", new Color(0.82f, 0.48f, 0.2f) }, { "Соль", new Color(0.93f, 0.93f, 0.9f) }, { "Порох", new Color(0.62f, 0.13f, 0.08f) } };
        public event Action<PickableItem> Exploded; // On the simulating side only.
        public TradeVoyage State { get; private set; } = new TradeVoyage(Environment.TickCount);
        public double Clock { get { return ship.State.Clock; } }
        private CampaignSave campaign; // This player's own progress; a joined host's never replaces it.
        private readonly bool[] ashore = new bool[TradeVoyage.MaxCrates];
        private ShipController ship;
        private PickableItem[] items, originals;

        // The array is shared with CoopSession, which swaps in network copies on clients.
        public void Initialize(ShipController owner, PickableItem[] cargo)
        {
            ship = owner; items = cargo; originals = (PickableItem[])cargo.Clone();
            foreach (var item in originals) item.Struck += Struck;
            if (!CampaignStore.TryLoad(out campaign)) campaign = State.CaptureCampaign();
            ResetTrade();
        }

        public PickableItem Crate(int index) { return items[FirstCrateId + index]; }
        public int IndexOf(PickableItem item)
        {
            int index = item.Id - FirstCrateId;
            return State.Active != null && index >= 0 && index < State.Active.Count ? index : -1;
        }

        // Cancels the current contract and returns to this player's last saved progress.
        public void ResetTrade() { StoreCrates(); State.RestoreCampaign(campaign); }
        public void NewCampaign() { StoreCrates(); State.Reset(); Save(); }
        private void Save() { campaign = State.CaptureCampaign(); CampaignStore.Write(campaign); }

        public void Choose(ContractBoard board, int choice)
        {
            if (board.Shipyard) { if (State.Buy(choice - 1)) Save(); return; }
            if (choice == AbandonChoice && State.Active != null) { if (State.Abandon(Clock)) { StoreCrates(); Save(); } return; }
            if (!State.Take(board.Port, choice - 1, Clock)) return;
            Label();
            for (int i = 0; i < State.Active.Count; i++) Crate(i).Unstore(board.CratePosition(i), board.CrateRotation);
        }

        public void Deliver(ContractBoard board)
        {
            if (board.Shipyard) return;
            CountAshore(board);
            if (State.Deliver(board.Port, ashore, Clock)) { StoreCrates(); Save(); }
        }

        public int CountAshore(ContractBoard board)
        {
            int count = 0;
            for (int i = 0; i < ashore.Length; i++)
            {
                var item = State.Active != null && i < State.Active.Count ? Crate(i) : null;
                ashore[i] = item != null && item.State == CargoState.Loose && board.Contains(item.transform.position);
                if (ashore[i]) count++;
            }
            return count;
        }

        private void StoreCrates()
        {
            for (int i = 0; i < TradeVoyage.MaxCrates; i++) if (Crate(i) != null) Crate(i).Store();
        }

        private void Struck(PickableItem item, float speed) { if (State.Hit(IndexOf(item), speed)) Exploded?.Invoke(item); }

        // Runs on every peer: names, weights and colours follow the replicated contract.
        private void FixedUpdate() { if (ship != null) Label(); }

        private void Label()
        {
            if (State.Active == null) return;
            Color color = GoodColors[State.Active.Good.Name];
            for (int i = 0; i < State.Active.Count; i++)
                if (Crate(i) == null) continue;
                else if (State.Burnt(i)) Crate(i).SetGoods("Сгоревший порох", State.Active.Good.Weight, new Color(0.07f, 0.06f, 0.06f));
                else Crate(i).SetGoods(State.Active.Good.Name, State.Active.Good.Weight, color);
        }

        private void OnDestroy()
        {
            if (originals != null) foreach (var item in originals) if (item != null) item.Struck -= Struck;
        }
    }
}
