using System;

namespace TradeWinds
{
    [Serializable]
    public struct StormSnapshot
    {
        public double startsAt, water, pumpedAt, floodedAt, fogStartsAt, rudder, struckAt, blastAt;
        public double[] leaks;
        public int floods;
    }

    // Weather, breakdowns, leaks and water in the hold. Host-owned and free of Unity types; clients
    // derive the storm's strength from the replicated clock.
    public sealed class StormVoyage
    {
        public const int LeakCount = 4;
        public const double Warning = 14, Raging = 60, Fading = 12;
        public const double RepairSeconds = 3, LeakRate = 0.009, PumpRate = 0.035, HarbourDrain = 0.03;
        public const double StormChance = 0.5, FogChance = 0.3, SlamEnergy = 100;
        public const double FogRise = 12, FogHold = 75, FogFade = 15;
        public const double RudderSeconds = 4, JammedSteering = 0.25, RudderChance = 0.5;
        public const double Never = -1000000;
        private readonly double[] leaks = new double[LeakCount]; // Remaining repair work, 0 = sound plank.
        private readonly Random random;
        private double nextLeak, slamAllowedAt, rudderFailsAt;
        private int handledContract, voyages;
        public double StartsAt { get; private set; }
        public double Water { get; private set; }
        public double PumpedAt { get; private set; }
        public double FloodedAt { get; private set; }
        public int Floods { get; private set; }
        public double FogStartsAt { get; private set; }
        public double Rudder { get; private set; } // Remaining repair work, 0 = steers normally.
        public double StruckAt { get; private set; } // Last time the hull hit a reef.
        public double BlastAt { get; private set; } // Last time powder went off aboard.
        public double SteeringFactor { get { return Rudder > 0 ? JammedSteering : 1; } }
        // Ship upgrades, set by the host. Higher is better, 1 is the basic ship.
        public double HullFactor { get; set; }
        public double PumpFactor { get; set; }

        public StormVoyage(int seed) { random = new Random(seed); HullFactor = PumpFactor = 1; Reset(); }

        public void Reset()
        {
            StartsAt = PumpedAt = FloodedAt = FogStartsAt = StruckAt = BlastAt = Never; Water = Rudder = 0; Floods = 0;
            rudderFailsAt = double.PositiveInfinity;
            handledContract = -1; voyages = 0; nextLeak = 6; slamAllowedAt = Never;
            Array.Clear(leaks, 0, LeakCount);
        }

        public double Leak(int index) { return leaks[index]; }
        public int OpenLeaks { get { int count = 0; foreach (double leak in leaks) if (leak > 0) count++; return count; } }
        public bool Approaching(double clock) { return clock >= StartsAt && clock < StartsAt + Warning; }
        public bool Pumping(double clock) { return clock - PumpedAt >= 0 && clock - PumpedAt < 0.3; }

        // 0 = calm, up to 0.35 during the warning, 1 at full strength.
        public double Level(double clock)
        {
            double t = clock - StartsAt;
            if (t <= 0 || t >= Warning + Raging + Fading) return 0;
            if (t < Warning) return 0.35 * t / Warning;
            t -= Warning;
            if (t < Raging) return Math.Min(1, 0.35 + t / 6);
            return 1 - (t - Raging) / Fading;
        }

        // 0 = clear air, 1 = thick fog. Never together with a storm.
        public double Fog(double clock)
        {
            double t = clock - FogStartsAt;
            if (t <= 0 || t >= FogRise + FogHold + FogFade) return 0;
            if (t < FogRise) return t / FogRise;
            return t < FogRise + FogHold ? 1 : 1 - (t - FogRise - FogHold) / FogFade;
        }

        // Water in the hold and headwind both slow the ship; it never stops entirely.
        public double SpeedFactor(double clock) { return (1 - 0.65 * Water) * (1 - 0.25 * Level(clock)); }

        // contract: unique number of the active contract, -1 without one.
        // Returns true when the hold has flooded and the sea takes a crate.
        public bool Step(double dt, double clock, double sail, bool underway, int contract)
        {
            if (!(dt > 0) || dt > 0.1) throw new ArgumentOutOfRangeException("dt");
            if (underway && contract >= 0 && contract != handledContract)
            {
                handledContract = contract;
                bool first = voyages++ == 0;
                double weather = first ? 0 : random.NextDouble(); // The first voyage always teaches the storm.
                if (weather < StormChance) { StartsAt = clock + 4; nextLeak = 6; }
                else if (weather < StormChance + FogChance) FogStartsAt = clock + 4;
                // Clear weather always brings a breakdown, so no voyage is empty.
                bool fails = !first && (weather >= StormChance + FogChance || random.NextDouble() < RudderChance);
                rudderFailsAt = fails ? clock + 25 + random.NextDouble() * 45 : double.PositiveInfinity;
            }
            double level = Level(clock);
            if (!underway)
            {
                // Harbours are sheltered: let the storm fade at its present strength.
                if (level > 0 && clock < StartsAt + Warning + Raging) StartsAt = clock - Warning - Raging - Fading * (1 - level);
                double fog = Fog(clock);
                if (fog > 0 && clock < FogStartsAt + FogRise + FogHold) FogStartsAt = clock - FogRise - FogHold - FogFade * (1 - fog);
                Rudder = 0; // Harbour hands put it right.
                Water = Math.Max(0, Water - HarbourDrain * dt);
                return false;
            }
            if (clock >= rudderFailsAt) { Rudder = 1; rudderFailsAt = double.PositiveInfinity; }
            if (level > 0.8)
            {
                nextLeak -= dt * (0.6 + 0.8 * Math.Max(0, Math.Min(1, sail))) / HullFactor; // Carrying sail strains the hull.
                if (nextLeak <= 0) { OpenLeak(); nextLeak = 11 + random.NextDouble() * 7; }
            }
            Water = Math.Min(1, Water + OpenLeaks * LeakRate * dt);
            if (Water < 1) return false;
            Water = 0.55; Floods++; FloodedAt = clock;
            return true;
        }

        // A heavy loose crate sliding into the side can break a plank.
        public bool Slam(double weight, double speed, double clock)
        {
            if (Level(clock) < 0.2 || clock < slamAllowedAt || !(weight * speed * speed >= SlamEnergy * HullFactor)) return false;
            slamAllowedAt = clock + 10;
            return OpenLeak();
        }

        // Running onto a reef holes the hull; scraping along it at a crawl does not.
        public bool Strike(double speed, double clock)
        {
            if (!(Math.Abs(speed) >= 1.5) || clock - StruckAt < 5) return false;
            StruckAt = clock; OpenLeak();
            return true;
        }

        // Powder going off on deck breaks two planks at once.
        public void Blast(double clock) { BlastAt = clock; OpenLeak(); OpenLeak(); }

        public void RepairRudder(double dt) { Rudder = Math.Max(0, Rudder - dt / RudderSeconds); }

        private bool OpenLeak()
        {
            int sound = LeakCount - OpenLeaks;
            if (sound == 0) return false;
            int pick = random.Next(sound);
            for (int i = 0; i < LeakCount; i++)
                if (leaks[i] <= 0 && pick-- == 0) { leaks[i] = 1; return true; }
            return false;
        }

        public void Repair(int index, double dt)
        {
            if (index >= 0 && index < LeakCount) leaks[index] = Math.Max(0, leaks[index] - dt / RepairSeconds);
        }

        public void Pump(double dt, double clock)
        {
            if (Water <= 0) return;
            Water = Math.Max(0, Water - PumpRate * PumpFactor * dt); PumpedAt = clock;
        }

        // Motion of an unlashed crate across a tilted deck. gx/gz: gravity along the deck, m/s².
        // Calm-sea tilt stays below the static limit, so crates only wander in rough weather.
        public static void Slide(ref double vx, ref double vz, double gx, double gz, double dt)
        {
            const double Boost = 2, Hold = 1, Drag = 0.5, Grip = 2.5, MaxSpeed = 4; // Boost exaggerates tilt for readable chaos.
            gx *= Boost; gz *= Boost;
            double speed = Math.Sqrt(vx * vx + vz * vz);
            bool holds = gx * gx + gz * gz < Hold * Hold;
            if (speed < 0.05 && holds) { vx = vz = 0; return; }
            if (speed > 0)
            {
                // Below the static limit a crate that was dropped or pushed must stop, not coast on every wave.
                double kept = Math.Max(0, speed - (holds ? Grip : Drag) * dt) / speed;
                vx *= kept; vz *= kept;
            }
            vx += gx * dt; vz += gz * dt;
            speed = Math.Sqrt(vx * vx + vz * vz);
            if (speed > MaxSpeed) { vx *= MaxSpeed / speed; vz *= MaxSpeed / speed; }
        }

        public StormSnapshot Capture()
        {
            return new StormSnapshot { startsAt = StartsAt, water = Water, pumpedAt = PumpedAt, floodedAt = FloodedAt,
                fogStartsAt = FogStartsAt, rudder = Rudder, struckAt = StruckAt, blastAt = BlastAt,
                leaks = (double[])leaks.Clone(), floods = Floods };
        }

        public void Restore(StormSnapshot state)
        {
            if (state.leaks == null || state.leaks.Length != LeakCount || !(state.water >= 0 && state.water <= 1)
                || !(state.rudder >= 0 && state.rudder <= 1) || double.IsNaN(state.fogStartsAt) || double.IsInfinity(state.fogStartsAt)
                || double.IsNaN(state.startsAt) || double.IsInfinity(state.startsAt)) throw new ArgumentException("Invalid storm snapshot");
            StartsAt = state.startsAt; Water = state.water; PumpedAt = state.pumpedAt; FloodedAt = state.floodedAt; Floods = state.floods;
            FogStartsAt = state.fogStartsAt; Rudder = state.rudder; StruckAt = state.struckAt; BlastAt = state.blastAt;
            Array.Copy(state.leaks, leaks, LeakCount);
        }
    }
}
