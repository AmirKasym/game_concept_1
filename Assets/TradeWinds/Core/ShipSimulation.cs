using System;

namespace TradeWinds
{
    [Serializable]
    public struct ShipSnapshot
    {
        public double x, z, heading, speed, sail, rudder, distance, clock, wind, sway;
        public bool anchored, blocked;
        public MooringPhase mooring;
        public int berth;

        // Continuous values are blended; states such as the anchor switch with the later snapshot.
        public static ShipSnapshot Lerp(ShipSnapshot a, ShipSnapshot b, double t)
        {
            ShipSnapshot result = t < 1 ? a : b;
            double turn = ((b.heading - a.heading) % 360 + 540) % 360 - 180;
            result.heading = ((a.heading + turn * t) % 360 + 360) % 360;
            result.x = a.x + (b.x - a.x) * t; result.z = a.z + (b.z - a.z) * t;
            result.speed = a.speed + (b.speed - a.speed) * t; result.sail = a.sail + (b.sail - a.sail) * t;
            result.rudder = a.rudder + (b.rudder - a.rudder) * t; result.distance = a.distance + (b.distance - a.distance) * t;
            result.clock = a.clock + (b.clock - a.clock) * t; result.wind = a.wind + (b.wind - a.wind) * t;
            result.sway = a.sway + (b.sway - a.sway) * t;
            return result;
        }
    }

    public enum MooringPhase { None, Approaching, Moored, CastingOff }

    // Pose of a hull lying alongside a pier. The outward unit vector points to open water:
    // everything seaward of the pier edge must be free of obstacles.
    [Serializable]
    public struct MooringBerth
    {
        public string name;
        public double x, z, outX, outZ;
        public float pierHeight;
        public double Heading { get { return (Math.Atan2(-outZ, outX) * 180 / Math.PI + 360) % 360; } }
    }

    // Plain C# authoritative state. Input and rendering never own a second copy.
    public sealed class ShipSimulation
    {
        public double X { get; private set; }
        public double Z { get; private set; }
        public double Heading { get; private set; }
        public double Speed { get; private set; }
        public double Sail { get; private set; }
        public double Rudder { get; private set; }
        public bool Anchored { get; private set; }
        public double Distance { get; private set; }
        public double Clock { get; private set; }
        public double WindEfficiency { get; private set; }
        public double Sway { get; private set; }
        public bool Blocked { get; private set; }
        // Set by the host from water in the hold and weather; clients never step the model.
        public double SpeedFactor { get; set; }
        public double SteeringFactor { get; set; } // Below 1 while the rudder is jammed.
        public MooringPhase Mooring { get; private set; }
        public int Berth { get; private set; }
        public const double WorldRadius = 700;
        public const double ReverseSpeed = 1.2;
        public const double MooringMaxSpeed = 3;
        // Far enough from the pier for the hull diagonal to turn without touching it.
        public const double TurningDistance = 6;
        private MooringBerth[] berths = new MooringBerth[0];

        public ShipSimulation() { Reset(); }

        public void Reset()
        {
            X = Z = Heading = Speed = Sail = Rudder = Distance = Clock = 0;
            Anchored = true;
            WindEfficiency = Sway = SpeedFactor = SteeringFactor = 1;
            Blocked = false; Mooring = MooringPhase.None; Berth = -1;
        }

        public void SetBerths(MooringBerth[] value) { berths = value ?? new MooringBerth[0]; }
        public int BerthCount { get { return berths.Length; } }
        public MooringBerth BerthAt(int index) { return berths[index]; }

        public void ToggleAnchor() { if (Mooring == MooringPhase.None) Anchored = !Anchored; }

        // Berth beside the ship regardless of speed, or -1.
        public int NearbyBerth()
        {
            for (int i = 0; i < berths.Length; i++)
            {
                double outward, along;
                Offset(berths[i], out outward, out along);
                if (outward >= -0.8 && outward <= 24 && Math.Abs(along) <= 16) return i;
            }
            return -1;
        }

        public bool TryMoor()
        {
            int index = NearbyBerth();
            if (Mooring != MooringPhase.None || index < 0 || Math.Abs(Speed) > MooringMaxSpeed) return false;
            Mooring = MooringPhase.Approaching; Berth = index;
            Speed = Math.Abs(Speed); Anchored = Blocked = false;
            return true;
        }

        public bool CastOff()
        {
            if (Mooring != MooringPhase.Moored) return false;
            Mooring = MooringPhase.CastingOff; Speed = 0; Anchored = false;
            return true;
        }

        public ShipSnapshot Capture()
        {
            return new ShipSnapshot { x = X, z = Z, heading = Heading, speed = Speed, sail = Sail,
                rudder = Rudder, distance = Distance, clock = Clock, wind = WindEfficiency, sway = Sway,
                anchored = Anchored, blocked = Blocked, mooring = Mooring, berth = Berth };
        }

        public void Restore(ShipSnapshot state)
        {
            if (!Finite(state.x) || !Finite(state.z) || !Finite(state.heading) || !Finite(state.speed)
                || !Finite(state.sail) || !Finite(state.rudder) || !Finite(state.distance)
                || !Finite(state.clock) || !Finite(state.wind) || !Finite(state.sway)
                || state.mooring < MooringPhase.None || state.mooring > MooringPhase.CastingOff
                || (state.mooring != MooringPhase.None && (state.berth < 0 || state.berth >= berths.Length))) throw new ArgumentException("Invalid snapshot");
            X = state.x; Z = state.z; Heading = state.heading; Speed = state.speed; Sail = state.sail;
            Rudder = state.rudder; Distance = state.distance; Clock = state.clock;
            WindEfficiency = state.wind; Anchored = state.anchored;
            Sway = state.sway; Blocked = state.blocked; Mooring = state.mooring;
            Berth = Mooring == MooringPhase.None ? -1 : state.berth;
        }

        public void Step(double dt, double steering, double sailChange)
        {
            if (double.IsNaN(dt) || double.IsInfinity(dt) || dt <= 0 || dt > 0.1)
                throw new ArgumentOutOfRangeException("dt");
            if (!Finite(steering) || !Finite(sailChange))
                throw new ArgumentException("Ship commands must be finite.");
            Clock += dt;
            bool alongside = Mooring == MooringPhase.Approaching || Mooring == MooringPhase.Moored;
            Sway = Approach(Sway, alongside ? 0.12 : 1, dt * 0.3);
            if (Mooring != MooringPhase.None) { StepMooring(dt); return; }
            Sail = Clamp(Sail + Clamp(sailChange, -1, 1) * dt * 0.3, 0, 1);
            Rudder = Approach(Rudder, Clamp(steering, -1, 1) * SteeringFactor, dt * 1.8);
            WindEfficiency = 0.6 + 0.4 * Math.Cos((Heading - 35) * Math.PI / 180);
            double target = Anchored ? 0 : Sail * 8 * WindEfficiency * SpeedFactor;
            // Furled sail and a further "back" command: the crew rows astern.
            if (!Anchored && Sail == 0 && sailChange < 0) target = -ReverseSpeed;
            Speed = Approach(Speed, target, dt * (Anchored ? 2.5 : 0.6));
            Heading = (Heading + Rudder * 19 * Math.Max(-1, Math.Min(Speed / 3, 1)) * dt + 360) % 360;
            double radians = Heading * Math.PI / 180;
            double nextX = X + Math.Sin(radians) * Speed * dt;
            double nextZ = Z + Math.Cos(radians) * Speed * dt;
            if (nextX * nextX + nextZ * nextZ <= WorldRadius * WorldRadius)
            {
                X = nextX;
                Z = nextZ;
                Distance += Math.Abs(Speed) * dt;
                if (Math.Abs(Speed) > 0.4) Blocked = false;
            }
            else
            {
                Speed = Sail = 0;
                Blocked = true;
            }
        }

        // Guided and collision-free: pull clear of the pier, turn parallel, then slide in.
        private void StepMooring(double dt)
        {
            Sail = Approach(Sail, 0, dt * 0.6);
            Rudder = Approach(Rudder, 0, dt * 1.8);
            if (Mooring == MooringPhase.Moored) { Speed = 0; return; }
            MooringBerth berth = berths[Berth];
            double outward, along;
            Offset(berth, out outward, out along);
            double goalOutward = TurningDistance, goalAlong = along;
            double turn = 0;
            if (Mooring == MooringPhase.Approaching)
            {
                turn = AngleDelta(Heading, berth.Heading);
                if (Math.Abs(turn) > 90) turn = AngleDelta(Heading, berth.Heading + 180); // Either side may face the pier.
                goalAlong = 0;
                if (Math.Abs(turn) < 0.001 && Math.Abs(along) < 0.001) goalOutward = 0;
                if (outward >= TurningDistance - 0.01) Heading = (Heading + Clamp(turn, -18 * dt, 18 * dt) + 360) % 360;
            }
            double moveOut = goalOutward - outward, moveAlong = goalAlong - along;
            double remaining = Math.Sqrt(moveOut * moveOut + moveAlong * moveAlong);
            Speed = Approach(Speed, Math.Min(2, 0.25 + remaining * 0.5), dt * 1.5);
            double part = remaining <= Speed * dt ? 1 : Speed * dt / remaining;
            outward += moveOut * part; along += moveAlong * part;
            X = berth.x + berth.outX * outward - berth.outZ * along;
            Z = berth.z + berth.outZ * outward + berth.outX * along;
            if (part < 1) return;
            if (Mooring == MooringPhase.CastingOff)
            {
                Mooring = MooringPhase.None; Berth = -1; Speed = 0; Anchored = false;
            }
            else if (goalOutward == 0)
            {
                Mooring = MooringPhase.Moored; Speed = Sail = Rudder = 0; Anchored = true;
            }
        }

        private void Offset(MooringBerth berth, out double outward, out double along)
        {
            double dx = X - berth.x, dz = Z - berth.z;
            outward = dx * berth.outX + dz * berth.outZ;
            along = dz * berth.outX - dx * berth.outZ;
        }

        private static double AngleDelta(double from, double to)
        {
            double delta = ((to - from) % 360 + 360) % 360;
            return delta > 180 ? delta - 360 : delta;
        }

        // Restores the whole last clear pose. Keeping the new heading could leave the hull
        // overlapping the shore for good. The anchor stays up so the crew can row astern at once.
        public void StopAtObstacle(double previousX, double previousZ, double previousHeading)
        {
            X = previousX;
            Z = previousZ;
            Heading = previousHeading;
            Speed = Sail = 0;
            Blocked = true;
        }

        public static double WaveHeight(double x, double z, double time, double strength)
        {
            return strength * (Math.Sin(x * 0.075 + z * 0.12 + time * 0.9) * 0.32
                + Math.Sin(x * -0.16 + z * 0.05 + time * 1.3) * 0.18);
        }

        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
        private static double Clamp(double value, double min, double max) { return Math.Max(min, Math.Min(max, value)); }
        private static double Approach(double value, double target, double step)
        {
            return value < target ? Math.Min(value + step, target) : Math.Max(value - step, target);
        }
    }
}
