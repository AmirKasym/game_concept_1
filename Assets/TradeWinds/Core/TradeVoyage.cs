using System;

namespace TradeWinds
{
    public sealed class TradeGood
    {
        public readonly string Name, Trait;
        public readonly float Weight;
        public readonly int Price;
        // Condition lost per m/s of impact above SafeImpact, and per second of travel.
        public readonly double Fragility, Spoilage;
        public TradeGood(string name, string trait, float weight, int price, double fragility, double spoilage)
        { Name = name; Trait = trait; Weight = weight; Price = price; Fragility = fragility; Spoilage = spoilage; }
    }

    public sealed class TradeContract
    {
        public readonly int Origin, Destination, Count, Seconds;
        public readonly TradeGood Good;
        public TradeContract(int origin, int destination, TradeGood good, int count, int seconds)
        { Origin = origin; Destination = destination; Good = good; Count = count; Seconds = seconds; }
        public int Reward { get { return Good.Price * Count; } }
    }

    [Serializable]
    public struct TradeSnapshot
    {
        public int money, contract, serial;
        public double takenAt;
        public double[] impactLoss;
        public TradeResult result;
    }

    [Serializable]
    public struct TradeResult
    {
        public int contract, delivered, gross, damageLoss, lateLoss, missingFine, net;
        public double finishedAt;
        public bool late;
    }

    // Host-owned money, contract terms and cargo condition. No Unity types: positions and
    // collisions are reported by TradeManager, everything about money is decided here.
    public sealed class TradeVoyage
    {
        public const int MaxCrates = 6, ContractsPerPort = 3, StartingMoney = 100;
        public const double SafeImpact = 5, LateShare = 0.5, MissingShare = 0.5;
        public static readonly string[] Ports = { "Маяк", "Торговая гавань" };
        private static readonly TradeGood Fish = new TradeGood("Рыба", "портится в пути", 8, 40, 0.02, 0.001);
        private static readonly TradeGood Fruit = new TradeGood("Фрукты", "портятся, мнутся", 8, 45, 0.05, 0.0007);
        private static readonly TradeGood Glass = new TradeGood("Стекло", "бьётся при бросках", 10, 80, 0.15, 0);
        private static readonly TradeGood Iron = new TradeGood("Железо", "тяжёлое, но прочное", 25, 50, 0, 0);
        // Grouped by origin port, ContractsPerPort each, in the order shown on the board.
        public static readonly TradeContract[] Contracts = {
            new TradeContract(0, 1, Fish, 4, 300),
            new TradeContract(0, 1, Glass, 3, 360),
            new TradeContract(0, 1, Iron, 5, 420),
            new TradeContract(1, 0, Fruit, 4, 300),
            new TradeContract(1, 0, Glass, 4, 390),
            new TradeContract(1, 0, Iron, 6, 480)
        };

        private readonly double[] impactLoss = new double[MaxCrates];
        private int contract;
        public int Money { get; private set; }
        public double TakenAt { get; private set; }
        public int Serial { get; private set; } // Grows with every take, finish and reset.
        public TradeResult Result { get; private set; }
        public bool HasResult { get { return Result.contract >= 0; } }
        public TradeContract Active { get { return contract < 0 ? null : Contracts[contract]; } }

        public TradeVoyage() { Reset(); }

        public void Reset()
        {
            Money = StartingMoney; contract = -1; TakenAt = 0; Serial++;
            Result = new TradeResult { contract = -1 };
            Array.Clear(impactLoss, 0, MaxCrates);
        }

        public static TradeContract Offer(int port, int slot) { return Contracts[port * ContractsPerPort + slot]; }

        public bool Take(int port, int slot, double clock)
        {
            if (Active != null || port < 0 || port >= Ports.Length || slot < 0 || slot >= ContractsPerPort) return false;
            contract = port * ContractsPerPort + slot; TakenAt = clock; Serial++;
            Result = new TradeResult { contract = -1 };
            Array.Clear(impactLoss, 0, MaxCrates);
            return true;
        }

        public double TimeLeft(double clock) { return Active == null ? 0 : Active.Seconds - (clock - TakenAt); }

        public void Hit(int crate, double speed)
        {
            if (Active == null || crate < 0 || crate >= Active.Count || double.IsNaN(speed) || speed <= SafeImpact) return;
            impactLoss[crate] = Math.Min(1, impactLoss[crate] + (speed - SafeImpact) * Active.Good.Fragility);
        }

        public double Condition(int crate, double clock)
        {
            if (Active == null || crate < 0 || crate >= Active.Count) return 0;
            return Math.Max(0, 1 - impactLoss[crate] - Math.Max(0, clock - TakenAt) * Active.Good.Spoilage);
        }

        // Closes the contract with whatever stands on the destination pier.
        public bool Deliver(int port, bool[] ashore, double clock)
        {
            if (Active == null || port != Active.Destination || ashore == null) return false;
            for (int i = 0; i < Active.Count && i < ashore.Length; i++)
                if (ashore[i]) { Finish(ashore, clock); return true; }
            return false;
        }

        public bool Abandon(double clock)
        {
            if (Active == null) return false;
            Finish(new bool[MaxCrates], clock); return true;
        }

        private void Finish(bool[] ashore, double clock)
        {
            var terms = Active; int delivered = 0; double value = 0;
            for (int i = 0; i < terms.Count && i < ashore.Length; i++)
                if (ashore[i]) { delivered++; value += terms.Good.Price * Condition(i, clock); }
            int gross = delivered * terms.Good.Price, worth = (int)Math.Round(value);
            bool late = TimeLeft(clock) < 0;
            int lateLoss = late ? (int)Math.Round(worth * LateShare) : 0;
            int fine = (int)Math.Round((terms.Count - delivered) * terms.Good.Price * MissingShare);
            int net = worth - lateLoss - fine;
            Result = new TradeResult { contract = contract, delivered = delivered, gross = gross, damageLoss = gross - worth,
                lateLoss = lateLoss, missingFine = fine, net = net, finishedAt = clock, late = late };
            Money = Math.Max(0, Money + net); // A bad voyage empties the purse but never ends the game.
            contract = -1; Serial++;
        }

        public TradeSnapshot Capture()
        {
            return new TradeSnapshot { money = Money, contract = contract, serial = Serial, takenAt = TakenAt,
                impactLoss = (double[])impactLoss.Clone(), result = Result };
        }

        public void Restore(TradeSnapshot state)
        {
            if (state.contract < -1 || state.contract >= Contracts.Length || state.result.contract < -1
                || state.result.contract >= Contracts.Length || state.impactLoss == null || state.impactLoss.Length != MaxCrates
                || double.IsNaN(state.takenAt) || double.IsInfinity(state.takenAt)) throw new ArgumentException("Invalid trade snapshot");
            Money = state.money; contract = state.contract; Serial = state.serial; TakenAt = state.takenAt; Result = state.result;
            Array.Copy(state.impactLoss, impactLoss, MaxCrates);
        }
    }
}
