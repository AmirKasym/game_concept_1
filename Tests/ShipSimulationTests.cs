using System;
using TradeWinds;

internal static class ShipSimulationTests
{
    private static int passed;
    private static int failed;
    private static int Main()
    {
        Run("Jump leaves the deck and lands without drift", delegate {
            var player = new DeckMotor(); player.Step(0.02f, 0, 0, 0, false, true);
            Expect(player.Y > DeckMotor.Floor && !player.Grounded, "Jump never left deck");
            for (int i = 0; i < 80; i++) player.Step(0.02f, 0, 0, 0, false, false);
            Expect(player.Y == DeckMotor.Floor && player.Grounded && player.VerticalSpeed == 0, "Landing failed");
        });
        Run("Airborne jump cannot create double jump", delegate {
            var a = new DeckMotor(); var b = new DeckMotor();
            for (int i = 0; i < 25; i++) {
                a.Step(0.02f, 0, 0, 0, false, i == 0);
                b.Step(0.02f, 0, 0, 0, false, true);
            }
            Expect(a.Y == b.Y && a.VerticalSpeed == b.VerticalSpeed, "Air jumps added lift");
        });
        Run("Deck rail contains running and jumping player", delegate {
            var player = new DeckMotor();
            for (int i = 0; i < 1000; i++) player.Step(0.02f, 1, -1, 0, true, i % 100 == 0);
            Expect(player.X <= 2.5f && player.Z >= -6.5f, "Player escaped rail");
        });
        Run("Mast blocks walking and airborne movement", delegate {
            var player = new DeckMotor(); player.Reset(0, -1.5f);
            for (int i = 0; i < 60; i++) player.Step(0.02f, 0, 1, 0, false, i == 0);
            Expect(player.Z <= -0.65f, "Player entered mast");
        });
        Run("Jump height is consistent at 30 and 100 frames per second", delegate {
            float[] peaks = new float[2]; float[] steps = { 1f / 30, 0.01f };
            for (int n = 0; n < 2; n++) {
                var player = new DeckMotor();
                for (int i = 0; i < 100; i++) { player.Step(steps[n], 0, 0, 0, false, i == 0); peaks[n] = Math.Max(peaks[n], player.Y); }
            }
            Expect(Math.Abs(peaks[0] - peaks[1]) < 0.1f, "Frame rate changes jump too much");
        });
        Run("Movement rejects non-finite network input", delegate {
            bool rejected = false;
            try { new DeckMotor().Step(0.02f, float.NaN, 1, 0, false, false); } catch (ArgumentException) { rejected = true; }
            Expect(rejected, "Non-finite input accepted");
        });
        Run("Late join snapshot reproduces ship and subsequent simulation", delegate {
            var host = Depart(); Tick(host, 500, 0.4, 1);
            var client = new ShipSimulation(); client.Restore(host.Capture());
            Tick(host, 100, -0.2, 0); Tick(client, 100, -0.2, 0);
            Expect(host.X == client.X && host.Z == client.Z && host.Clock == client.Clock && host.Anchored == client.Anchored, "Snapshot diverged");
        });
        Run("Anchored ship stays put even with full sail", delegate {
            var ship = new ShipSimulation(); Tick(ship, 500, 1, 1);
            Expect(ship.Distance == 0 && ship.Heading == 0 && ship.Speed == 0, "Anchor allowed motion");
        });
        Run("Sails respect both limits", delegate {
            var ship = new ShipSimulation(); Tick(ship, 1000, 0, 1); Expect(ship.Sail == 1, "Upper bound");
            Tick(ship, 1000, 0, -1); Expect(ship.Sail == 0, "Lower bound");
        });
        Run("Departure accelerates progressively", delegate {
            var ship = Depart(); ship.Step(0.02, 0, 1);
            Expect(ship.Speed > 0 && ship.Speed < 0.02, "Instant acceleration");
            Tick(ship, 1000, 0, 1); Expect(ship.Speed > 3 && ship.Speed <= 8, "Cruise speed");
        });
        Run("Anchor brakes and holds", delegate {
            var ship = Depart(); Tick(ship, 1000, 0, 1); double before = ship.Speed;
            ship.ToggleAnchor(); ship.Step(0.02, 0, 0);
            Expect(ship.Speed > 0 && ship.Speed < before, "No braking inertia");
            Tick(ship, 200, 0, 0); double distance = ship.Distance;
            Tick(ship, 100, 0, 1); Expect(ship.Speed == 0 && ship.Distance == distance, "Anchor drift");
        });
        Run("Releasing sails preserves coasting", delegate {
            var ship = Depart(); Tick(ship, 1000, 0, 1); Tick(ship, 167, 0, -1);
            Expect(ship.Sail == 0 && ship.Speed > 0, "No coasting");
            Tick(ship, 1000, 0, 0); Expect(ship.Speed == 0, "Never stopped");
        });
        Run("Steering changes heading and returns to centre", delegate {
            var ship = Depart(); Tick(ship, 700, 0, 1); Tick(ship, 100, 1, 0);
            Expect(ship.Heading > 1 && ship.X > 0, "No starboard turn");
            Tick(ship, 100, 0, 0); Expect(ship.Rudder == 0, "Rudder stuck");
        });
        Run("Identical commands reproduce the same state", delegate {
            var a = Depart(); var b = Depart(); var random = new Random(42);
            for (int i = 0; i < 10000; i++) {
                double steering = random.NextDouble() * 2 - 1;
                double sail = random.NextDouble() * 2 - 0.8;
                a.Step(0.02, steering, sail); b.Step(0.02, steering, sail);
            }
            Expect(a.X == b.X && a.Z == b.Z && a.Heading == b.Heading && a.Speed == b.Speed, "Replay diverged");
        });
        Run("Map boundary stops the voyage", delegate {
            var ship = Depart(); Tick(ship, 30000, 0, 1);
            Expect(ship.X * ship.X + ship.Z * ship.Z <= 700 * 700, "Outside map");
            Expect(ship.Blocked && ship.Speed == 0, "Boundary did not stop ship");
            double edge = ship.X * ship.X + ship.Z * ship.Z; Tick(ship, 500, 0, -1);
            Expect(ship.X * ship.X + ship.Z * ship.Z < edge - 1000 && !ship.Blocked, "Cannot row back from the boundary");
        });
        Run("Reset removes previous voyage state", delegate {
            var ship = Depart(); Tick(ship, 1000, 1, 1); ship.Reset();
            Expect(ship.Anchored && ship.X == 0 && ship.Z == 0 && ship.Distance == 0 && ship.Clock == 0
                && ship.Speed == 0 && ship.Heading == 0 && ship.Sail == 0 && ship.Rudder == 0, "Stale state");
        });
        Run("Obstacle stop restores the last safe position", delegate {
            var ship = Depart(); Tick(ship, 200, 0, 1); double x = ship.X, z = ship.Z, heading = ship.Heading;
            ship.Step(0.02, 1, 1); ship.StopAtObstacle(x, z, heading);
            Expect(ship.X == x && ship.Z == z && ship.Heading == heading && ship.Speed == 0 && ship.Blocked && !ship.Anchored, "Obstacle penetration");
        });
        Run("Ship pressed against a pier can row clear", delegate {
            foreach (double approach in new[] { 0.0, 20, 45, 70 }) {
                var ship = At(0, 60, approach); int hits = 0;
                for (int i = 0; i < 3000; i++) hits += StepAgainstWall(ship, 0, 1, 100) ? 1 : 0;
                Expect(hits > 0 && ship.Speed < 0.1, "Never reached pier at " + approach);
                double z = ship.Z;
                for (int i = 0; i < 1500; i++) StepAgainstWall(ship, 0, -1, 100);
                Expect(ship.Z < z - 5, "Still stuck at " + approach);
            }
        });
        Run("Rowing astern needs a furled sail and a raised anchor", delegate {
            var ship = new ShipSimulation(); Tick(ship, 200, 0, -1); Expect(ship.Z == 0, "Anchor dragged");
            ship.ToggleAnchor(); Tick(ship, 500, 0, -1);
            Expect(ship.Speed == -ShipSimulation.ReverseSpeed && ship.Z < -5, "No reverse");
            Tick(ship, 200, 0, 0); Expect(ship.Speed == 0, "Reverse never stops");
        });
        Run("Every approach moors parallel without the hull crossing the pier", delegate {
            foreach (var berth in Berths()) for (int heading = 0; heading < 360; heading += 15)
                foreach (double along in new[] { -15.0, 0, 15 }) foreach (double outward in new[] { 3.7, 6, 12, 23.5 }) {
                    var ship = new ShipSimulation(); ship.SetBerths(new[] { berth });
                    var pose = ship.Capture(); pose.heading = heading; pose.speed = 2.5; pose.sail = 0.4; pose.anchored = false;
                    pose.x = berth.x + berth.outX * outward - berth.outZ * along;
                    pose.z = berth.z + berth.outZ * outward + berth.outX * along;
                    ship.Restore(pose);
                    double first = Clearance(ship, berth); if (first < 0) continue;
                    Expect(ship.TryMoor(), "Refused " + heading);
                    int ticks = 0; double px = ship.X, pz = ship.Z;
                    while (ship.Mooring == MooringPhase.Approaching && ticks++ < 2000) {
                        ship.Step(0.02, 1, 1);
                        Expect(Clearance(ship, berth) > Math.Min(first, 0.4), "Hull entered pier from " + heading + "/" + along + "/" + outward);
                        Expect(Math.Abs(ship.X - px) + Math.Abs(ship.Z - pz) < 0.1, "Teleport"); px = ship.X; pz = ship.Z;
                    }
                    Expect(ship.Mooring == MooringPhase.Moored && ship.Anchored && ship.Speed == 0, "Never moored from " + heading);
                    double turn = Math.Abs(ship.Heading - berth.Heading) % 180;
                    Expect(Math.Abs(ship.X - berth.x) + Math.Abs(ship.Z - berth.z) < 1e-6 && Math.Min(turn, 180 - turn) < 0.01, "Wrong berth pose");
                }
        });
        Run("Mooring is refused at speed and far away", delegate {
            var berth = Berths()[0]; var ship = new ShipSimulation(); ship.SetBerths(new[] { berth });
            Expect(!ship.TryMoor(), "Moored from across the map");
            var pose = ship.Capture(); pose.x = berth.x; pose.z = berth.z + berth.outZ * 10; pose.speed = 5; pose.anchored = false; ship.Restore(pose);
            Expect(ship.NearbyBerth() == 0 && !ship.TryMoor(), "Moored at full speed");
        });
        Run("Casting off leaves the ship free to sail", delegate {
            foreach (var berth in Berths()) {
                var ship = Moor(berth); Tick(ship, 500, 1, 1); ship.ToggleAnchor();
                Expect(ship.Mooring == MooringPhase.Moored && ship.Anchored && ship.X == berth.x, "Lines did not hold");
                Expect(ship.CastOff(), "Cast off refused"); Tick(ship, 600, 0, 0);
                Expect(ship.Mooring == MooringPhase.None && !ship.Anchored && Clearance(ship, berth) > 5, "Not clear of the pier");
                double distance = ship.Distance; Tick(ship, 500, 0, 1); Expect(ship.Distance > distance + 5, "Cannot sail away");
            }
        });
        Run("Client joining mid-mooring follows the host", delegate {
            var berth = Berths()[1]; var host = Moor(berth, 150); Expect(host.Mooring == MooringPhase.Approaching, "Too late");
            var client = new ShipSimulation(); client.SetBerths(new[] { berth }); client.Restore(host.Capture());
            Tick(host, 1500, 0, 0); Tick(client, 1500, 0, 0);
            Expect(host.Mooring == MooringPhase.Moored && client.Mooring == host.Mooring && client.X == host.X && client.Heading == host.Heading && client.Sway == host.Sway, "Diverged");
            bool rejected = false;
            try { new ShipSimulation().Restore(host.Capture()); } catch (ArgumentException) { rejected = true; }
            Expect(rejected, "Unknown berth accepted");
        });
        Run("Reset releases the mooring", delegate {
            var ship = Moor(Berths()[0]); ship.Reset(); ship.ToggleAnchor(); Tick(ship, 500, 0, 1);
            Expect(ship.Mooring == MooringPhase.None && ship.Z > 5, "Mooring survived reset");
        });
        Run("Perfect delivery pays the full reward", delegate {
            var trade = new TradeVoyage(); Expect(trade.Take(0, 1, 50) && !trade.Take(0, 0, 50), "Take rules");
            Expect(!trade.Deliver(0, All(), 100) && trade.Deliver(1, All(), 100), "Wrong port rules");
            Expect(trade.Result.net == 240 && trade.Money == 100 + trade.Result.net && trade.Active == null, "Payment " + trade.Money);
            Expect(!trade.Deliver(1, All(), 100), "Paid twice");
        });
        Run("Spoilage, impacts, delay and missing crates reduce payment", delegate {
            var trade = new TradeVoyage(); trade.Take(0, 0, 0); trade.Hit(0, 100); trade.Deliver(1, All(), 100);
            Expect(trade.Result.gross == 160 && trade.Result.damageLoss == 52 && trade.Result.net == 108, "Fish " + trade.Result.net);
            trade.Reset(); trade.Take(0, 1, 0); trade.Hit(0, TradeVoyage.SafeImpact); Expect(trade.Condition(0, 0) == 1, "Gentle drop hurt");
            trade.Hit(0, 9); Expect(Math.Abs(trade.Condition(0, 0) - 0.4) < 1e-9, "Glass survived a throw");
            var two = All(); two[2] = false; trade.Deliver(1, two, TradeVoyage.Offer(0, 1).Seconds + 1);
            Expect(trade.Result.late && trade.Result.delivered == 2 && trade.Result.damageLoss == 48 && trade.Result.lateLoss == 56 && trade.Result.missingFine == 40 && trade.Result.net == 16, "Glass " + trade.Result.net);
        });
        Run("Abandoning fines the crew but never leaves a debt", delegate {
            var trade = new TradeVoyage(); Expect(!trade.Abandon(0), "Nothing to abandon");
            trade.Take(0, 2, 0); trade.Abandon(10); Expect(trade.Result.net == -125 && trade.Money == 0 && trade.Take(1, 0, 10), "Fine " + trade.Money);
        });
        Run("An empty pier cannot close a contract", delegate {
            var trade = new TradeVoyage(); trade.Take(0, 0, 0); Expect(!trade.Deliver(1, new bool[6], 10) && trade.Active != null, "Closed by accident");
        });
        Run("Every contract fits the crate pool and is profitable", delegate {
            Expect(TradeVoyage.Contracts.Length == TradeVoyage.Ports.Length * TradeVoyage.ContractsPerPort, "Board size");
            for (int i = 0; i < TradeVoyage.Contracts.Length; i++) {
                var terms = TradeVoyage.Contracts[i];
                Expect(terms.Count <= TradeVoyage.MaxCrates && terms.Origin == i / TradeVoyage.ContractsPerPort && terms.Destination != terms.Origin, "Terms " + i);
                var trade = new TradeVoyage(); trade.Take(terms.Origin, i % TradeVoyage.ContractsPerPort, 0); trade.Deliver(terms.Destination, All(), terms.Seconds);
                Expect(trade.Result.net > terms.Good.Price * terms.Count / 2 && !trade.Result.late, "Unprofitable " + i);
            }
        });
        Run("Trade snapshot reproduces the settlement", delegate {
            var host = new TradeVoyage(); host.Take(1, 1, 5); host.Hit(2, 8);
            var client = new TradeVoyage(); client.Restore(host.Capture()); host.Hit(1, 8);
            Expect(client.Condition(1, 9) == 1 && client.Condition(2, 9) == host.Condition(2, 9) && client.TimeLeft(9) == host.TimeLeft(9), "Snapshot shares or loses state");
            var bad = host.Capture(); bad.contract = 99; bool rejected = false;
            try { client.Restore(bad); } catch (ArgumentException) { rejected = true; } Expect(rejected, "Invalid contract accepted");
        });
        Run("Storm builds, rages and passes", delegate {
            var storm = new StormVoyage(1); double clock = 0, peak = 0, previous = 0;
            for (int i = 0; i < 6000; i++) {
                clock += 0.02; storm.Step(0.02, clock, 0.5, true, 7); foreach (int leak in new[] { 0, 1, 2, 3 }) storm.Repair(leak, 1);
                double level = storm.Level(clock); peak = Math.Max(peak, level);
                Expect(level >= 0 && level <= 1 && Math.Abs(level - previous) < 0.02, "Jump in storm strength at " + clock); previous = level;
            }
            Expect(peak == 1 && storm.Level(clock) == 0, "Storm never peaked or ended");
        });
        Run("No storm without a contract or in harbour", delegate {
            var storm = new StormVoyage(1);
            for (int i = 1; i < 3000; i++) { storm.Step(0.02, i * 0.02, 1, true, -1); storm.Step(0.02, i * 0.02, 1, false, 3); }
            Expect(storm.Level(60) == 0 && storm.OpenLeaks == 0, "Unexpected storm");
        });
        Run("Neglected ship floods, a working crew stays afloat", delegate {
            int idleFloods = 0, crewFloods = 0;
            for (int seed = 0; seed < 100; seed++) {
                foreach (bool working in new[] { false, true }) {
                    var storm = new StormVoyage(seed); double clock = 0, found = -1;
                    for (int i = 0; i < 6000; i++) {
                        clock += 0.02; bool flood = storm.Step(0.02, clock, working ? 0.5 : 1, true, 1);
                        if (flood) { if (working) crewFloods++; else idleFloods++; }
                        if (!working) continue;
                        if (storm.OpenLeaks == 0) { found = -1; storm.Pump(0.02, clock); continue; }
                        if (found < 0) found = clock; if (clock - found < 5) continue; // One sailor needs time to reach it.
                        for (int leak = 0; leak < 4; leak++) if (storm.Leak(leak) > 0) { storm.Repair(leak, 0.02); break; }
                    }
                }
            }
            Expect(idleFloods >= 100 && crewFloods == 0, "Balance: idle " + idleFloods + ", crew " + crewFloods);
        });
        Run("Harbour calms the storm and drains the hold", delegate {
            var storm = new StormVoyage(4); double clock = 0;
            for (int i = 0; i < 2500; i++) { clock += 0.02; storm.Step(0.02, clock, 1, true, 1); }
            double level = storm.Level(clock); Expect(level == 1 && storm.Water > 0, "No storm to calm");
            clock += 0.02; storm.Step(0.02, clock, 0, false, 1); Expect(storm.Level(clock) > 0.98, "Sudden calm");
            for (int i = 0; i < 3000; i++) { clock += 0.02; storm.Step(0.02, clock, 0, false, 1); }
            Expect(storm.Level(clock) == 0 && storm.Water == 0, "Harbour is not safe");
        });
        Run("Heavy sliding crates break planks, light ones do not", delegate {
            var storm = new StormVoyage(2); storm.Step(0.02, 0.02, 0.5, true, 1);
            Expect(!storm.Slam(25, 3, 1), "Slam in calm water"); double clock = 30;
            Expect(!storm.Slam(8, 2, clock) && storm.Slam(25, 2.1, clock) && storm.OpenLeaks == 1 && !storm.Slam(25, 3, clock + 1), "Slam rules");
        });
        Run("A nudged crate comes to rest in calm water", delegate {
            for (int start = 0; start < 60; start++) {
                double vx = 0.4, vz = -0.4, travelled = 0;
                for (int i = 0; i < 1000; i++) {
                    double t = start + i * 0.02; // At anchor, sea as ShipController scales it in calm weather.
                    double pitch = (ShipSimulation.WaveHeight(0, 5, t, 0.6) - ShipSimulation.WaveHeight(0, -5, t, 0.6)) / 10;
                    double roll = (ShipSimulation.WaveHeight(2, 0, t, 0.6) - ShipSimulation.WaveHeight(-2, 0, t, 0.6)) / 4;
                    StormVoyage.Slide(ref vx, ref vz, -9.81 * roll, -9.81 * pitch, 0.02);
                    travelled += Math.Sqrt(vx * vx + vz * vz) * 0.02;
                }
                Expect(vx == 0 && vz == 0 && travelled < 0.3, "Still moving after " + travelled + " m, start " + start);
            }
        });
        Run("Crates hold in calm water and slide in a storm", delegate {
            foreach (double strength in new[] { 0.6, 1.8 }) {
                double vx = 0, vz = 0, travelled = 0, fastest = 0;
                for (int i = 0; i < 3000; i++) {
                    double t = i * 0.02, x = t * 3; // Deck slopes as ShipController samples them.
                    double pitch = (ShipSimulation.WaveHeight(x, 5, t, strength) - ShipSimulation.WaveHeight(x, -5, t, strength)) / 10;
                    double roll = (ShipSimulation.WaveHeight(x + 2, 0, t, strength) - ShipSimulation.WaveHeight(x - 2, 0, t, strength)) / 4;
                    StormVoyage.Slide(ref vx, ref vz, -9.81 * roll, -9.81 * pitch, 0.02);
                    double speed = Math.Sqrt(vx * vx + vz * vz); travelled += speed * 0.02; fastest = Math.Max(fastest, speed);
                }
                if (strength < 1) Expect(travelled < 0.01, "Calm drift " + travelled);
                else Expect(travelled > 5 && fastest > 1.35 && fastest <= 4, "Storm slide " + travelled + " m, " + fastest + " m/s");
            }
        });
        Run("Water slows the ship and storm snapshot restores", delegate {
            var host = new StormVoyage(3); for (int i = 1; i < 2600; i++) host.Step(0.02, i * 0.02, 1, true, 1);
            var client = new StormVoyage(9); client.Restore(host.Capture());
            Expect(host.Water > 0 && client.Water == host.Water && client.OpenLeaks == host.OpenLeaks && client.Level(52) == host.Level(52), "Snapshot diverged");
            Expect(host.SpeedFactor(52) < 0.75 && host.SpeedFactor(52) > 0.2, "Speed factor " + host.SpeedFactor(52));
            var ship = Depart(); ship.SpeedFactor = 0.5; Tick(ship, 2000, 0, 1); Expect(ship.Speed < 4.1, "Water ignored");
            bool rejected = false; try { client.Restore(new StormSnapshot()); } catch (ArgumentException) { rejected = true; } Expect(rejected, "Empty snapshot accepted");
        });
        Run("Client playback stays smooth under network jitter", delegate {
            foreach (double jitter in new[] { 0.0, 0.03, 0.08 }) {
                var timeline = new SnapshotTimeline<double[]>(); var random = new Random(5);
                var packets = new System.Collections.Generic.Queue<double[]>(); // arrival, host clock
                double next = 0, arrival = 0, previous = double.NaN, worst = 0, lag = 0; const double frame = 1.0 / 144;
                for (int i = 0; i < 144 * 30; i++) {
                    double now = i * frame;
                    if (now >= next) { // The host sends every 50 ms but its clock moves in 20 ms steps.
                        next += 0.05; arrival = Math.Max(arrival, now + 0.04 + random.NextDouble() * jitter);
                        packets.Enqueue(new[] { arrival, Math.Floor(now / 0.02) * 0.02 });
                    }
                    while (packets.Count > 0 && packets.Peek()[0] <= now) { var packet = packets.Dequeue(); timeline.Push(packet[1] + 500, now, new[] { packet[1] * 5 }); }
                    double[] from, to; double blend;
                    if (!timeline.Sample(now, out from, out to, out blend) || now < 5) continue;
                    double position = from[0] + (to[0] - from[0]) * blend;
                    if (!double.IsNaN(previous)) worst = Math.Max(worst, Math.Abs((position - previous) / frame - 5)); // 5 m/s sailing
                    previous = position; lag = Math.Max(lag, now * 5 - position);
                }
                Expect(worst < 1 && lag < 5 * 0.45, "Jitter " + jitter + ": speed error " + worst + ", lag " + lag);
            }
        });
        Run("Playback holds on loss and restarts with the host clock", delegate {
            var timeline = new SnapshotTimeline<string>(); string from, to; double blend;
            Expect(!timeline.Sample(0, out from, out to, out blend), "Sampled nothing");
            timeline.Push(10, 0, "a"); timeline.Push(10.05, 0.05, "b"); timeline.Sample(3, out from, out to, out blend);
            Expect(from == "b" && to == "b", "Extrapolated past the last snapshot");
            timeline.Push(0, 3.1, "c"); timeline.Sample(3.1, out from, out to, out blend); Expect(from == "c", "Kept a finished session");
        });
        Run("Snapshot blending turns the short way and keeps states", delegate {
            var a = new ShipSnapshot { heading = 350, x = 0, anchored = true, berth = -1 }; var b = new ShipSnapshot { heading = 10, x = 4, berth = -1 };
            var middle = ShipSnapshot.Lerp(a, b, 0.5);
            Expect(Math.Abs(middle.heading % 360) < 1e-9 && middle.x == 2 && middle.anchored && !ShipSnapshot.Lerp(a, b, 1).anchored, "Blend " + middle.heading);
        });
        Run("Repeating one route floods its market, others recover", delegate {
            var trade = new TradeVoyage(3); int first = trade.PriceOf(1); Expect(first == 80 && trade.Shortage == -1, "Starting market");
            for (int i = 0; i < 3; i++) { trade.Take(0, 1, 0); trade.Deliver(1, All(), 0); Expect(trade.Shortage >= 0 && trade.Shortage != 1, "Shortage of what was just sold"); }
            int flooded = trade.PriceOf(1); Expect(flooded < 60, "Price stayed " + flooded);
            for (int i = 0; i < 20; i++) { trade.Take(0, 1, 0); trade.Deliver(1, All(), 0); }
            Expect(trade.PriceOf(1) == 40, "Price fell through the floor");
            for (int i = 0; i < 6; i++) { trade.Take(1, 0, 0); trade.Abandon(0); }
            Expect(trade.PriceOf(1) >= 78, "Market never recovered " + trade.PriceOf(1));
        });
        Run("Agreed price does not change during the voyage", delegate {
            var trade = new TradeVoyage(3); trade.Take(0, 1, 0); trade.Deliver(1, All(), 0);
            int slot = trade.Shortage % TradeVoyage.ContractsPerPort, port = trade.Shortage / TradeVoyage.ContractsPerPort; int price = trade.PriceOf(trade.Shortage);
            Expect(price > TradeVoyage.Offer(port, slot).Price, "Shortage pays no extra");
            trade.Take(port, slot, 0); trade.Deliver(TradeVoyage.Offer(port, slot).Destination, All(), 0);
            Expect(trade.Result.gross == price * TradeVoyage.Offer(port, slot).Count, "Paid a different price");
        });
        Run("Upgrades cost money, have limits and work", delegate {
            var trade = new TradeVoyage(); Expect(!trade.Buy(TradeVoyage.Sails) && trade.Buy(TradeVoyage.IceBox) && trade.Money == 0, "Purchase rules");
            trade.Take(0, 0, 0); Expect(Math.Abs(trade.Condition(0, 100) - 0.92) < 1e-9 && !trade.Buy(0), "Ice box or mid-contract purchase"); trade.Abandon(0);
            var save = trade.CaptureCampaign(); save.money = 5000; trade.RestoreCampaign(save);
            for (int i = 0; i < 4; i++) for (int n = 0; n < 5; n++) trade.Buy(i);
            Expect(trade.Level(0) == 3 && trade.Level(3) == 3 && trade.UpgradePrice(2) == -1 && trade.Money == 5000 - 950 - 760 - 650 - 550, "Totals " + trade.Money);
            var storm = new StormVoyage(4); storm.PumpFactor = trade.PumpFactor;
            for (int i = 1; i < 2500; i++) storm.Step(0.02, i * 0.02, 1, true, 1);
            double water = storm.Water; storm.Pump(1, 50); Expect(water > 0 && (storm.Water == 0 || Math.Abs(water - storm.Water - StormVoyage.PumpRate * 2.2) < 1e-9), "Pump upgrade ignored");
        });
        Run("Stronger hull springs fewer leaks", delegate {
            int[] opened = new int[2];
            for (int seed = 0; seed < 100; seed++) for (int n = 0; n < 2; n++) {
                var storm = new StormVoyage(seed) { HullFactor = n == 0 ? 1 : 2.05 };
                for (int i = 1; i < 4500; i++) { storm.Step(0.02, i * 0.02, 0.7, true, 1); for (int leak = 0; leak < 4; leak++) if (storm.Leak(leak) > 0) { opened[n]++; storm.Repair(leak, 9); } }
            }
            Expect(opened[1] < opened[0] * 0.65 && opened[1] > 0, "Leaks " + opened[0] + " -> " + opened[1]);
        });
        Run("Campaign survives a restart, damaged saves are refused", delegate {
            var trade = new TradeVoyage(3); trade.Take(0, 1, 0); trade.Deliver(1, All(), 0); trade.Buy(TradeVoyage.Pump); trade.Take(1, 2, 0);
            var loaded = new TradeVoyage(8); loaded.RestoreCampaign(trade.CaptureCampaign());
            Expect(loaded.Money == trade.Money && loaded.Level(TradeVoyage.Pump) == 1 && loaded.Active == null && loaded.PriceOf(1) == trade.PriceOf(1) && loaded.Shortage == trade.Shortage, "Progress lost");
            var bad = new CampaignSave[4]; for (int i = 0; i < 4; i++) bad[i] = trade.CaptureCampaign();
            bad[0].version = 99; bad[1].levels = null; bad[2].levels[0] = 50; bad[3].demand[2] = double.NaN;
            foreach (var save in bad) { bool rejected = false; try { loaded.RestoreCampaign(save); } catch (ArgumentException) { rejected = true; } Expect(rejected && loaded.Money == trade.Money, "Damaged save accepted"); }
        });
        Run("Two-port save keeps its money, upgrades and market", delegate {
            var trade = new TradeVoyage();
            trade.RestoreCampaign(new CampaignSave { version = 1, money = 147, shortage = 4, levels = new[] { 0, 1, 2, 0 }, demand = new[] { 0.72, 1, 1, 0.8, 1, 0.9 } });
            Expect(trade.Money == 147 && trade.Level(1) == 1 && trade.Level(2) == 2 && trade.Shortage == 5, "Progress lost");
            Expect(trade.Demand(0) == 0.72 && trade.Demand(3) == 1 && trade.Demand(4) == 0.8 && trade.Demand(6) == 0.9 && trade.Demand(11) == 1, "Market shuffled");
            Expect(TradeVoyage.Contracts[4].Good.Name == "Фрукты" && TradeVoyage.Contracts[6].Good.Name == "Железо", "Old contracts moved");
            Expect(trade.CaptureCampaign().version == TradeVoyage.SaveVersion, "Old version written back");
            bool rejected = false;
            try { trade.RestoreCampaign(new CampaignSave { version = 1, money = 5, levels = new int[4], demand = new double[3] }); } catch (ArgumentException) { rejected = true; }
            Expect(rejected && trade.Money == 147, "Damaged old save accepted");
        });
        Run("Every port buys and sells", delegate {
            for (int port = 0; port < TradeVoyage.Ports.Length; port++)
                Expect(Array.Exists(TradeVoyage.Contracts, value => value.Origin == port) && Array.Exists(TradeVoyage.Contracts, value => value.Destination == port), "Dead end " + port);
        });
        Run("Powder explodes once, salt dissolves", delegate {
            var trade = new TradeVoyage(); trade.Take(2, 1, 0);
            Expect(!trade.Hit(0, 5.5) && !trade.Burnt(0) && trade.Condition(0, 0) > 0.9, "Gentle blow set it off");
            Expect(trade.Hit(0, 6.5) && trade.Burnt(0) && !trade.Hit(0, 9) && trade.Condition(0, 0) == 0 && !trade.Burnt(1), "Blast rules");
            for (int i = 0; i < 100000; i++) trade.Soak(1, 1, 0.02); Expect(!trade.Burnt(1), "Water set powder off");
            trade.Abandon(0); trade.Take(2, 0, 0);
            trade.Soak(0, 0, 60); Expect(trade.Condition(0, 0) == 1, "Dry salt spoiled");
            trade.Soak(0, 0.5, 60); Expect(Math.Abs(trade.Condition(0, 0) - 0.64) < 1e-9 && !trade.Hit(1, 50), "Salt " + trade.Condition(0, 0));
        });
        Run("Later voyages bring storm, fog or a jammed rudder", delegate {
            int storms = 0, fogs = 0, jams = 0;
            for (int seed = 0; seed < 300; seed++) {
                var sea = new StormVoyage(seed); sea.Step(0.02, 0.02, 0, true, 1); Expect(sea.StartsAt > 0 && sea.FogStartsAt < 0, "First voyage without a storm");
                bool jammed = false, storm = false, fog = false; double previous = 0;
                for (int i = 0; i < 8000; i++) {
                    double clock = 500 + i * 0.02; sea.Step(0.02, clock, 0.4, true, 2);
                    for (int leak = 0; leak < 4; leak++) sea.Repair(leak, 9);
                    storm |= sea.Level(clock) > 0; fog |= sea.Fog(clock) == 1; jammed |= sea.Rudder > 0;
                    Expect(Math.Abs(sea.Fog(clock) - previous) < 0.01 && (sea.Fog(clock) == 0 || sea.Level(clock) == 0), "Fog jumps or meets a storm"); previous = sea.Fog(clock);
                    if (jammed && sea.Rudder > 0) sea.RepairRudder(0.02);
                }
                Expect(storm || fog || jammed, "Empty voyage " + seed); Expect(sea.Rudder == 0 && sea.SteeringFactor == 1, "Rudder stays broken");
                if (storm) storms++; if (fog) fogs++; if (jammed) jams++;
            }
            Expect(storms > 120 && storms < 180 && fogs > 65 && fogs < 115 && jams > 140 && jams < 220, "Shares " + storms + " " + fogs + " " + jams);
        });
        Run("Reefs and powder open leaks", delegate {
            var sea = new StormVoyage(5); Expect(!sea.Strike(1, 10) && sea.OpenLeaks == 0, "Crawling holed the hull");
            Expect(sea.Strike(6, 10) && !sea.Strike(6, 12) && sea.OpenLeaks == 1 && sea.Strike(6, 16) && sea.OpenLeaks == 2, "Strike rules");
            sea.Blast(20); Expect(sea.OpenLeaks == 4, "Blast"); sea.Blast(21); Expect(sea.OpenLeaks == 4, "More leaks than planks");
            var client = new StormVoyage(1); client.Restore(sea.Capture()); Expect(client.StruckAt == 16 && client.BlastAt == 21 && client.OpenLeaks == 4, "Snapshot");
        });
        Run("Jammed rudder turns the ship slowly", delegate {
            var good = Depart(); var bad = Depart(); bad.SteeringFactor = StormVoyage.JammedSteering; Tick(good, 500, 0, 1); Tick(bad, 500, 0, 1);
            double from = good.Heading; Tick(good, 200, 1, 0); Tick(bad, 200, 1, 0);
            Expect(bad.Heading - from > 2 && bad.Heading - from < (good.Heading - from) * 0.4, "Turned " + (bad.Heading - from) + " against " + (good.Heading - from));
        });
        Run("New campaign brings the first storm again", delegate {
            foreach (bool forget in new[] { false, true }) {
                var trade = new TradeVoyage(1); var storm = new StormVoyage(1); trade.Take(0, 1, 0);
                for (int i = 1; i < 2000; i++) storm.Step(0.02, i * 0.02, 0.5, true, trade.Serial);
                trade.Reset(); if (forget) storm.Reset(); trade.Take(0, 1, 40);
                for (int i = 2000; i < 6000; i++) storm.Step(0.02, i * 0.02, 0.5, false, trade.Serial);
                for (int i = 6000; i < 8000; i++) storm.Step(0.02, i * 0.02, 0.5, true, trade.Serial);
                Expect((storm.Level(160) > 0.9) == forget, "Storm after reset, forget=" + forget + ": " + storm.Level(160));
            }
        });
        Run("Invalid timestep and commands are rejected", delegate {
            foreach (double dt in new[] { 0, -1, 0.2, double.NaN, double.PositiveInfinity }) {
                bool rejected = false;
                try { new ShipSimulation().Step(dt, 0, 0); } catch (ArgumentException) { rejected = true; }
                Expect(rejected, "Accepted invalid dt");
            }
            bool badInput = false;
            try { new ShipSimulation().Step(0.02, double.NaN, 0); } catch (ArgumentException) { badInput = true; }
            Expect(badInput, "Accepted invalid command");
        });
        Run("Wave samples stay bounded during long sessions", delegate {
            for (int i = 0; i < 10000; i++) {
                double wave = ShipSimulation.WaveHeight(i * 0.37, -i * 0.15, i * 0.02, 1.6);
                Expect(Math.Abs(wave) <= 0.8 && !double.IsNaN(wave), "Unbounded wave");
            }
        });
        Console.WriteLine("RESULT: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    private static bool[] All() { return new[] { true, true, true, true, true, true }; }
    // World poses used by HarborSetup, plus a rotated pier.
    private static MooringBerth[] Berths()
    {
        return new[] {
            new MooringBerth { name = "Lighthouse", x = -84, z = 30.4, outX = 0, outZ = -1 },
            new MooringBerth { name = "Market", x = 66, z = 38.4, outX = 0, outZ = -1 },
            new MooringBerth { name = "Rotated", x = 10, z = 20, outX = 0.6, outZ = 0.8 } };
    }
    private static ShipSimulation Moor(MooringBerth berth, int ticks = 2000)
    {
        var ship = new ShipSimulation(); ship.SetBerths(new[] { berth });
        var pose = ship.Capture(); pose.heading = 10; pose.anchored = false;
        pose.x = berth.x + berth.outX * 12; pose.z = berth.z + berth.outZ * 12; ship.Restore(pose);
        Expect(ship.TryMoor(), "Mooring refused"); Tick(ship, ticks, 0, 0); return ship;
    }
    // Distance between the pier edge (3.6 m from the berth centre) and the nearest hull corner.
    private static double Clearance(ShipSimulation ship, MooringBerth berth)
    {
        double a = ship.Heading * Math.PI / 180;
        double centre = (ship.X - berth.x) * berth.outX + (ship.Z - berth.z) * berth.outZ;
        double ahead = Math.Sin(a) * berth.outX + Math.Cos(a) * berth.outZ, side = Math.Cos(a) * berth.outX - Math.Sin(a) * berth.outZ;
        return centre + 3.6 - 7.55 * Math.Abs(ahead) - 3.15 * Math.Abs(side);
    }
    private static ShipSimulation At(double x, double z, double heading)
    {
        var ship = Depart(); var pose = ship.Capture(); pose.x = x; pose.z = z; pose.heading = heading; ship.Restore(pose); return ship;
    }
    private static bool StepAgainstWall(ShipSimulation ship, double steering, double sail, double wall)
    {
        double x = ship.X, z = ship.Z, heading = ship.Heading; ship.Step(0.02, steering, sail);
        double a = ship.Heading * Math.PI / 180;
        if (ship.Z + 7.2 * Math.Abs(Math.Cos(a)) + 2.9 * Math.Abs(Math.Sin(a)) < wall) return false;
        ship.StopAtObstacle(x, z, heading); return true;
    }
    private static ShipSimulation Depart() { var ship = new ShipSimulation(); ship.ToggleAnchor(); return ship; }
    private static void Tick(ShipSimulation ship, int count, double steering, double sail)
    { for (int i = 0; i < count; i++) ship.Step(0.02, steering, sail); }
    private static void Expect(bool result, string message) { if (!result) throw new Exception(message); }
    private static void Run(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception error) { failed++; Console.WriteLine("FAIL " + name + ": " + error.Message); }
    }
}
