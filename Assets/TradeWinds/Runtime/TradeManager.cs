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
        private static readonly Color[] GoodColors = {
            new Color(0.35f, 0.5f, 0.62f), new Color(0.62f, 0.8f, 0.78f), new Color(0.24f, 0.25f, 0.28f),
            new Color(0.82f, 0.48f, 0.2f), new Color(0.62f, 0.8f, 0.78f), new Color(0.24f, 0.25f, 0.28f) };
        public TradeVoyage State { get; private set; } = new TradeVoyage();
        public double Clock { get { return ship.State.Clock; } }
        private readonly List<ContractBoard> boards = new List<ContractBoard>();
        private readonly bool[] ashore = new bool[TradeVoyage.MaxCrates];
        private ShipController ship;
        private PickableItem[] items, originals;

        // The array is shared with CoopSession, which swaps in network copies on clients.
        public void Initialize(ShipController owner, PickableItem[] cargo)
        {
            ship = owner; items = cargo; originals = (PickableItem[])cargo.Clone();
            foreach (var item in originals) item.Struck += Struck;
            StoreCrates();
        }

        public void AddBoard(ContractBoard board) { boards.Add(board); }
        public PickableItem Crate(int index) { return items[FirstCrateId + index]; }
        public int IndexOf(PickableItem item)
        {
            int index = item.Id - FirstCrateId;
            return State.Active != null && index >= 0 && index < State.Active.Count ? index : -1;
        }

        public void ResetTrade() { StoreCrates(); State.Reset(); }

        public void Choose(ContractBoard board, int choice)
        {
            if (choice == AbandonChoice) { if (State.Abandon(Clock)) StoreCrates(); return; }
            if (!State.Take(board.Port, choice - 1, Clock)) return;
            Label();
            for (int i = 0; i < State.Active.Count; i++) Crate(i).Unstore(board.CratePosition(i), board.CrateRotation);
        }

        public void Deliver(ContractBoard board)
        {
            CountAshore(board);
            if (State.Deliver(board.Port, ashore, Clock)) StoreCrates();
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

        private void Struck(PickableItem item, float speed) { State.Hit(IndexOf(item), speed); }

        // Runs on every peer: names, weights and colours follow the replicated contract.
        private void FixedUpdate() { if (ship != null) Label(); }

        private void Label()
        {
            if (State.Active == null) return;
            Color color = GoodColors[Array.IndexOf(TradeVoyage.Contracts, State.Active)];
            for (int i = 0; i < State.Active.Count; i++)
                if (Crate(i) != null) Crate(i).SetGoods(State.Active.Good.Name, State.Active.Good.Weight, color);
        }

        private void OnDestroy()
        {
            if (originals != null) foreach (var item in originals) if (item != null) item.Struck -= Struck;
        }
    }
}
