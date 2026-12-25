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
        public readonly double Solubility; // Condition lost per second in a completely flooded hold.
        public readonly bool Volatile; // Blows up on a hard impact.
        public TradeGood(string name, string trait, float weight, int price, double fragility, double spoilage, double solubility = 0, bool explosive = false)
        { Name = name; Trait = trait; Weight = weight; Price = price; Fragility = fragility; Spoilage = spoilage; Solubility = solubility; Volatile = explosive; }
    }

    public sealed class TradeContract
    {
        public readonly int Origin, Destination, Count, Seconds, Price;
        public readonly TradeGood Good;
        // price: per crate when the passage pays more than the usual price of the goods.
        public TradeContract(int origin, int destination, TradeGood good, int count, int seconds, int price = 0)
        { Origin = origin; Destination = destination; Good = good; Count = count; Seconds = seconds; Price = price > 0 ? price : good.Price; }
    }

    public sealed class ShipUpgrade
    {
        public readonly string Name, Effect;
        public readonly int[] Prices;
        public ShipUpgrade(string name, string effect, params int[] prices) { Name = name; Effect = effect; Prices = prices; }
    }

    // What survives between voyages and launches. An unfinished contract does not.
    [Serializable]
    public struct CampaignSave
    {
        public int version, money, shortage;
        public int[] levels;
        public double[] demand;
    }

    [Serializable]
    public struct TradeSnapshot
    {
        public int money, contract, serial, price, shortage;
        public int[] levels;
        public double[] demand;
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
        public const int MaxCrates = 6, ContractsPerPort = 4, StartingMoney = 100;
        public const double SafeImpact = 5, BlastImpact = 6, LateShare = 0.5, MissingShare = 0.5;
        public static readonly string[] Ports = { "Маяк", "Торговая гавань", "Солеварня" };
        private static readonly TradeGood Fish = new TradeGood("Рыба", "портится в пути", 8, 40, 0.02, 0.001);
        private static readonly TradeGood Fruit = new TradeGood("Фрукты", "портятся, мнутся", 8, 45, 0.05, 0.0007);
        private static readonly TradeGood Glass = new TradeGood("Стекло", "бьётся при бросках", 10, 80, 0.15, 0);
        private static readonly TradeGood Iron = new TradeGood("Железо", "тяжёлое, но прочное", 25, 50, 0, 0);
        private static readonly TradeGood Salt = new TradeGood("Соль", "тает от воды в трюме", 15, 45, 0, 0, 0.012);
        private static readonly TradeGood Powder = new TradeGood("Порох", "взрывается от сильного удара", 8, 110, 0.05, 0, 0.004, true);
        // Grouped by origin port, ContractsPerPort each, in the order shown on the board.
        public static readonly TradeContract[] Contracts = {
            new TradeContract(0, 1, Fish, 4, 460),
            new TradeContract(0, 1, Glass, 3, 500),
            new TradeContract(0, 1, Iron, 5, 600),
            new TradeContract(0, 2, Fish, 5, 620, 70),
            new TradeContract(1, 0, Fruit, 4, 520),
            new TradeContract(1, 0, Glass, 4, 560),
            new TradeContract(1, 0, Iron, 6, 660),
            new TradeContract(1, 2, Fruit, 4, 460, 60),
            new TradeContract(2, 0, Salt, 5, 680, 70),
            new TradeContract(2, 0, Powder, 3, 680, 150),
            new TradeContract(2, 1, Salt, 5, 460),
            new TradeContract(2, 1, Powder, 3, 460)
        };

        public const int SaveVersion = 2, Sails = 0, Hull = 1, Pump = 2, IceBox = 3;
        public static readonly ShipUpgrade[] Upgrades = {
            new ShipUpgrade("Паруса", "скорость +10%", 150, 300, 500),
            new ShipUpgrade("Обшивка", "течи на 35% реже", 120, 240, 400),
            new ShipUpgrade("Помпа", "откачивает на 40% быстрее", 100, 200, 350),
            new ShipUpgrade("Ледник", "рыба и фрукты портятся на 20% медленнее", 100, 200, 350)
        };
        // Demand for each contract's goods at its destination: 1 is normal.
        public const double DemandPerCrate = 0.07, LowestDemand = 0.5, Recovery = 0.4, ShortageFactor = 1.5;

        private readonly double[] impactLoss = new double[MaxCrates];
        private readonly double[] demand = new double[Contracts.Length];
        private readonly int[] levels = new int[Upgrades.Length];
        private readonly Random random;
        private int contract, price;
        public int Shortage { get; private set; } // Contract index paid extra, or -1.
        public int Money { get; private set; }
        public double TakenAt { get; private set; }
        public int Serial { get; private set; } // Grows with every take, finish and reset.
        public TradeResult Result { get; private set; }
        public bool HasResult { get { return Result.contract >= 0; } }
        public TradeContract Active { get { return contract < 0 ? null : Contracts[contract]; } }

        public TradeVoyage(int seed = 1) { random = new Random(seed); Reset(); }

        public void Reset()
        {
            Money = StartingMoney; contract = -1; TakenAt = 0; Serial++;
            Result = new TradeResult { contract = -1 };
            Array.Clear(impactLoss, 0, MaxCrates); Array.Clear(levels, 0, levels.Length);
            for (int i = 0; i < demand.Length; i++) demand[i] = 1;
            Shortage = -1; price = 0;
        }

        public int Level(int upgrade) { return levels[upgrade]; }
        public double SailFactor { get { return 1 + 0.1 * levels[Sails]; } }
        public double HullFactor { get { return 1 + 0.35 * levels[Hull]; } }
        public double PumpFactor { get { return 1 + 0.4 * levels[Pump]; } }
        private double SpoilageFactor { get { return 1 - 0.2 * levels[IceBox]; } }

        // Next level's price, or -1 when fully upgraded.
        public int UpgradePrice(int upgrade)
        { return levels[upgrade] < Upgrades[upgrade].Prices.Length ? Upgrades[upgrade].Prices[levels[upgrade]] : -1; }

        // Between contracts only, so terms never change in the middle of a voyage.
        public bool Buy(int upgrade)
        {
            if (Active != null || upgrade < 0 || upgrade >= Upgrades.Length) return false;
            int cost = UpgradePrice(upgrade);
            if (cost < 0 || cost > Money) return false;
            Money -= cost; levels[upgrade]++; return true;
        }

        public double Demand(int index) { return demand[index] * (index == Shortage ? ShortageFactor : 1); }
        // Price per crate today; fixed for the crew when they take the contract.
        public int PriceOf(int index) { return Math.Max(1, (int)Math.Round(Contracts[index].Price * Demand(index))); }
        public int CratePrice { get { return price; } }

        private void MoveMarket(int sold, int delivered)
        {
            for (int i = 0; i < demand.Length; i++)
                if (i == sold) demand[i] = Math.Max(LowestDemand, demand[i] - DemandPerCrate * delivered);
                else demand[i] += (1 - demand[i]) * Recovery;
            Shortage = random.Next(demand.Length - 1); // Somebody always runs short of something else.
            if (Shortage >= sold) Shortage++;
        }

        public CampaignSave CaptureCampaign()
        {
            return new CampaignSave { version = SaveVersion, money = Money, shortage = Shortage,
                levels = (int[])levels.Clone(), demand = (double[])demand.Clone() };
        }

        // The first version knew two ports with three contracts each.
        private static CampaignSave FromTwoPorts(CampaignSave save)
        {
            if (save.demand == null || save.demand.Length != 6 || save.shortage < -1 || save.shortage > 5) throw new ArgumentException("Invalid old campaign");
            var demand = new double[Contracts.Length];
            for (int i = 0; i < demand.Length; i++) demand[i] = 1;
            for (int i = 0; i < 6; i++) demand[i < 3 ? i : i + 1] = save.demand[i];
            save.demand = demand; save.version = SaveVersion;
            if (save.shortage >= 3) save.shortage++;
            return save;
        }

        public void RestoreCampaign(CampaignSave save)
        {
            if (save.version == 1) save = FromTwoPorts(save);
            if (save.version != SaveVersion || save.money < 0) throw new ArgumentException("Unsupported campaign save");
            Check(save.levels, save.demand, save.shortage);
            Reset();
            Money = save.money; Apply(save.levels, save.demand, save.shortage);
        }

        private static void Check(int[] savedLevels, double[] savedDemand, int shortage)
        {
            bool valid = savedLevels != null && savedLevels.Length == Upgrades.Length && savedDemand != null
                && savedDemand.Length == Contracts.Length && shortage >= -1 && shortage < Contracts.Length;
            for (int i = 0; valid && i < savedLevels.Length; i++) valid = savedLevels[i] >= 0 && savedLevels[i] <= Upgrades[i].Prices.Length;
            for (int i = 0; valid && i < savedDemand.Length; i++) valid = savedDemand[i] >= LowestDemand && savedDemand[i] <= 1;
            if (!valid) throw new ArgumentException("Invalid market or upgrades");
        }

        private void Apply(int[] savedLevels, double[] savedDemand, int shortage)
        {
            Array.Copy(savedLevels, levels, levels.Length); Array.Copy(savedDemand, demand, demand.Length); Shortage = shortage;
        }

        public static TradeContract Offer(int port, int slot) { return Contracts[port * ContractsPerPort + slot]; }

        public bool Take(int port, int slot, double clock)
        {
            if (Active != null || port < 0 || port >= Ports.Length || slot < 0 || slot >= ContractsPerPort) return false;
            contract = port * ContractsPerPort + slot; price = PriceOf(contract); TakenAt = clock; Serial++;
            Result = new TradeResult { contract = -1 };
            Array.Clear(impactLoss, 0, MaxCrates);
            return true;
        }

        public double TimeLeft(double clock) { return Active == null ? 0 : Active.Seconds - (clock - TakenAt); }

        // True when the blow sets off a volatile crate.
        public bool Hit(int crate, double speed)
        {
            if (Active == null || crate < 0 || crate >= Active.Count || double.IsNaN(speed) || speed <= SafeImpact) return false;
            bool blast = Active.Good.Volatile && speed >= BlastImpact && impactLoss[crate] < 1;
            impactLoss[crate] = blast ? 1 : Math.Min(1, impactLoss[crate] + (speed - SafeImpact) * Active.Good.Fragility);
            return blast;
        }

        // A volatile crate that has gone off; clients read it from the snapshot.
        public bool Burnt(int crate) { return Active != null && crate >= 0 && crate < Active.Count && Active.Good.Volatile && impactLoss[crate] >= 1; }

        // Water in the hold, 0 to 1, spoils soluble goods. Never sets anything off.
        public void Soak(int crate, double water, double dt)
        {
            if (Active == null || crate < 0 || crate >= Active.Count || !(water > 0) || Active.Good.Solubility <= 0 || impactLoss[crate] >= 1) return;
            impactLoss[crate] = Math.Min(Active.Good.Volatile ? 0.99 : 1, impactLoss[crate] + water * Active.Good.Solubility * dt);
        }

        public double Condition(int crate, double clock)
        {
            if (Active == null || crate < 0 || crate >= Active.Count) return 0;
            return Math.Max(0, 1 - impactLoss[crate] - Math.Max(0, clock - TakenAt) * Active.Good.Spoilage * SpoilageFactor);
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
                if (ashore[i]) { delivered++; value += price * Condition(i, clock); }
            int gross = delivered * price, worth = (int)Math.Round(value);
            bool late = TimeLeft(clock) < 0;
            int lateLoss = late ? (int)Math.Round(worth * LateShare) : 0;
            int fine = (int)Math.Round((terms.Count - delivered) * price * MissingShare);
            int net = worth - lateLoss - fine;
            Result = new TradeResult { contract = contract, delivered = delivered, gross = gross, damageLoss = gross - worth,
                lateLoss = lateLoss, missingFine = fine, net = net, finishedAt = clock, late = late };
            Money = Math.Max(0, Money + net); // A bad voyage empties the purse but never ends the game.
            MoveMarket(contract, delivered);
            contract = -1; Serial++;
        }

        public TradeSnapshot Capture()
        {
            return new TradeSnapshot { money = Money, contract = contract, serial = Serial, takenAt = TakenAt,
                impactLoss = (double[])impactLoss.Clone(), result = Result,
                price = price, shortage = Shortage, levels = (int[])levels.Clone(), demand = (double[])demand.Clone() };
        }

        public void Restore(TradeSnapshot state)
        {
            if (state.contract < -1 || state.contract >= Contracts.Length || state.result.contract < -1
                || state.result.contract >= Contracts.Length || state.impactLoss == null || state.impactLoss.Length != MaxCrates
                || double.IsNaN(state.takenAt) || double.IsInfinity(state.takenAt)) throw new ArgumentException("Invalid trade snapshot");
            Check(state.levels, state.demand, state.shortage); Apply(state.levels, state.demand, state.shortage); price = state.price;
            Money = state.money; contract = state.contract; Serial = state.serial; TakenAt = state.takenAt; Result = state.result;
            Array.Copy(state.impactLoss, impactLoss, MaxCrates);
        }
    }
}
