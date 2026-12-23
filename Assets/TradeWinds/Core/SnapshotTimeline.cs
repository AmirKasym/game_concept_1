using System;
using System.Collections.Generic;

namespace TradeWinds
{
    // Plays host snapshots back slightly in the past, so motion between two of them can be
    // interpolated. Times are the host's voyage clock: it advances exactly with simulation
    // steps, unlike send times, so constant speed stays constant on screen.
    public sealed class SnapshotTimeline<T> where T : class
    {
        public const double BaseDelay = 0.1, MaxDelay = 0.35;
        private const int Capacity = 32;
        private struct Entry { public double time; public T value; }
        private readonly List<Entry> entries = new List<Entry>();
        private double offset, jitter, rendered, sampledAt;
        private bool started;
        public double Delay { get { return Math.Min(MaxDelay, BaseDelay + jitter * 2); } }

        public void Clear() { entries.Clear(); started = false; offset = jitter = rendered = 0; }

        public void Push(double hostTime, double localTime, T value)
        {
            if (value == null || double.IsNaN(hostTime) || double.IsInfinity(hostTime)) throw new ArgumentException("Invalid snapshot time");
            double measured = hostTime - localTime;
            bool restarted = entries.Count > 0 && hostTime < entries[entries.Count - 1].time;
            if (!started || restarted || Math.Abs(measured - offset) > 0.5)
            {
                // First packet, host restart or a long stall: start over instead of drifting.
                entries.Clear(); offset = measured; jitter = 0; rendered = double.NegativeInfinity; started = true;
            }
            else
            {
                double error = measured - offset;
                offset += error * 0.05; jitter += (Math.Abs(error) - jitter) * 0.05;
                if (entries.Count > 0 && hostTime == entries[entries.Count - 1].time) entries.RemoveAt(entries.Count - 1);
            }
            entries.Add(new Entry { time = hostTime, value = value });
            if (entries.Count > Capacity) entries.RemoveAt(0);
        }

        // Neighbouring snapshots and the blend between them. Never extrapolates.
        public bool Sample(double localTime, out T from, out T to, out double blend)
        {
            from = to = null; blend = 0;
            if (entries.Count == 0) return false;
            double target = localTime + offset - Delay, elapsed = Math.Max(0, localTime - sampledAt);
            sampledAt = localTime;
            // Correct the clock by running up to 10% faster or slower: a jump would be visible.
            if (Math.Abs(target - rendered) > 0.5) rendered = target;
            else rendered += elapsed * (1 + Math.Max(-0.1, Math.Min(0.1, (target - rendered) * 2)));
            while (entries.Count > 2 && entries[1].time <= rendered) entries.RemoveAt(0);
            Entry a = entries[0], b = entries[entries.Count > 1 ? 1 : 0];
            if (b.time <= rendered) a = b;
            from = a.value; to = b.value;
            blend = b.time > a.time ? Math.Max(0, Math.Min(1, (rendered - a.time) / (b.time - a.time))) : 0;
            return true;
        }
    }
}
