#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TradeWinds
{
    // Longer opt-in scenarios: a whole voyage under sail, and trade and storm played by a client.
    public sealed partial class VoyageSmokeTest
    {
        // Unlike Capture, this picture includes the interface.
        private IEnumerator CaptureScreen(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); texture.Apply();
            Directory.CreateDirectory(output); File.WriteAllBytes(Path.Combine(output, name), texture.EncodeToPNG());
            Destroy(texture);
        }

        private static ContractBoard Board(int port, bool shipyard)
        { return Array.Find(FindObjectsByType<ContractBoard>(FindObjectsSortMode.None), value => value.Port == port && value.Shipyard == shipyard); }

        private IEnumerator TakeHelm(ShipActor actor)
        {
            actor.Respawn(new Vector3(0.6f, 2.2f, -5.2f)); yield return Keys(0.3f);
            player.LookAtPoint(actor.HomeShip.transform.TransformPoint(new Vector3(0, 3.4f, -3.95f)));
            yield return Keys(0.2f); yield return Keys(0.15f, Key.E); yield return Keys(0.2f);
            Check(actor.AtHelm, "Sailor takes the helm");
        }

        // Steers with W, S, A and D only. A mate closes each leak about ten seconds after it opens.
        private IEnumerator SailToBerth(int index, string label)
        {
            var ship = player.OfflineActor.HomeShip; var storm = FindFirstObjectByType<StormManager>();
            var berth = ship.State.BerthAt(index);
            Vector3 target = new Vector3((float)(berth.x + berth.outX * 15), 0, (float)(berth.z + berth.outZ * 15));
            // Leave the pier towards open water before turning on course.
            int near = ship.State.NearbyBerth(); Vector3 clear = Vector3.zero; bool leaving = near >= 0 && near != index;
            if (leaving) { var left = ship.State.BerthAt(near); clear = new Vector3((float)(left.x + left.outX * 28), 0, (float)(left.z + left.outZ * 28)); }
            float distance = VoyageGuide.Distance(ship.transform.position, target), length = distance;
            double started = ship.State.Clock, strongest = 0, wettest = 0; string blocked = ""; int shots = 0;
            var open = new float[StormVoyage.LeakCount]; float jammed = 0, thickest = 0, closest = float.MaxValue; int jams = 0;
            // The mate goes by the ship's clock: a fixed amount per pass made him slower whenever frames were longer.
            double last = started; int passes = 0, frames = Time.frameCount; float real = Time.realtimeSinceStartup;
            Time.timeScale = 3;
            while (ship.State.Clock - started < 420 && !(ship.State.NearbyBerth() == index && Math.Abs(ship.State.Speed) <= ShipSimulation.MooringMaxSpeed))
            {
                distance = VoyageGuide.Distance(ship.transform.position, target);
                float turn = Mathf.DeltaAngle((float)ship.State.Heading, VoyageGuide.Bearing(ship.transform.position, leaving ? clear : AroundReefs(ship.transform.position, target)));
                leaving &= VoyageGuide.Distance(ship.transform.position, clear) > 10;
                double speed = ship.State.Speed;
                Key sail = distance > 55 ? Key.W : speed > 2.7 ? Key.S : speed < 2 ? Key.W : Key.None;
                if (sail == Key.S && ship.State.Sail <= 0) sail = Key.None; // Let the hull lose way without rowing astern.
                Key helm = turn > 3 ? Key.D : turn < -3 ? Key.A : Key.None;
                if (sail != Key.None && helm != Key.None) yield return Keys(0.05f, sail, helm);
                else if (sail != Key.None || helm != Key.None) yield return Keys(0.05f, sail != Key.None ? sail : helm);
                else yield return Keys(0.05f);
                if (ship.State.Blocked && blocked == "") blocked = ", RAN INTO " + (ship.Obstacle == null ? "the edge" : ship.Obstacle.name + " " + ship.Obstacle.bounds) + " at " + ship.transform.position + " heading " + ship.State.Heading.ToString("0"); strongest = Math.Max(strongest, storm.Level); wettest = Math.Max(wettest, storm.State.Water);
                float passed = (float)(ship.State.Clock - last); last = ship.State.Clock; passes++;
                for (int i = 0; i < open.Length; i++)
                {
                    open[i] = storm.State.Leak(i) > 0 ? open[i] + passed : 0;
                    if (open[i] > 10) storm.State.Repair(i, StormVoyage.RepairSeconds);
                }
                if (storm.State.Rudder > 0 && jammed == 0) jams++;
                jammed = storm.State.Rudder > 0 ? jammed + passed : 0;
                if (jammed > 10) storm.State.RepairRudder(StormVoyage.RudderSeconds); // The mate again, as with leaks.
                thickest = Mathf.Max(thickest, (float)storm.State.Fog(storm.Clock)); closest = Mathf.Min(closest, SeaReefs.Nearest(ship.transform.position));
                if (shots == 0 && ship.State.Clock - started > 12)
                {
                    shots++; player.LookAtPoint(new Vector3(target.x, player.WorldPosition.y + 1.65f, target.z));
                    yield return Keys(1, Key.Z); yield return CaptureScreen("voyage-spyglass-" + label + ".png");
                    yield return Keys(1); yield return CaptureScreen("voyage-course-" + label + ".png");
                }
                if (shots == 1 && storm.Level > 0.95f) { shots++; yield return CaptureScreen("voyage-storm-" + label + ".png"); }
            }
            Time.timeScale = 1;
            string pace = ", pass " + ((ship.State.Clock - started) / Math.Max(1, passes)).ToString("0.000") + " s, frame " + ((Time.realtimeSinceStartup - real) * 1000 / Math.Max(1, Time.frameCount - frames)).ToString("0.0") + " ms";
            Check(blocked == "" && ship.State.NearbyBerth() == index, label + ": " + length.ToString("0") + " m sailed in " + (ship.State.Clock - started).ToString("0")
                + " s, storm " + strongest.ToString("0.00") + ", water " + wettest.ToString("0.00") + ", fog " + thickest.ToString("0.00") + ", jams " + jams + ", nearest reef " + closest.ToString("0") + " m" + pace + blocked);
            yield return Keys(0.15f, Key.B); Time.timeScale = 3; yield return Keys(28); Time.timeScale = 1;
            Check(ship.State.Mooring == MooringPhase.Moored && ship.State.Berth == index, label + ": moored");
        }

        private IEnumerator RunVoyage()
        {
            var actor = player.OfflineActor; var ship = actor.HomeShip; var trade = FindFirstObjectByType<TradeManager>();
            yield return Keys(1); yield return CaptureScreen("voyage-start.png");
            yield return TakeHelm(actor); yield return Keys(0.15f, Key.B);
            Check(!ship.State.Anchored && !ship.State.Blocked, "Anchor is up, the way is clear");
            yield return SailToBerth(0, "first");
            // Origin and row on its board: every port is left and reached by at least one passage.
            int[,] legs = { { 0, 2 }, { 1, 2 }, { 0, 4 }, { 2, 4 }, { 1, 4 }, { 2, 2 } }; string[] names = { "out", "back", "far", "powder", "south", "home" };
            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
            for (int leg = 0; leg < names.Length; leg++)
            {
                int port = legs[leg, 0]; string label = names[leg]; int other = TradeVoyage.Offer(port, legs[leg, 1] - 1).Destination, money = trade.State.Money;
                yield return StandAt(actor, Board(port, false)); yield return CaptureScreen("voyage-offers-" + label + ".png");
                yield return Keys(0.15f, digits[legs[leg, 1] - 1]); yield return Keys(1.5f);
                Check(trade.State.Active != null, label + ": contract taken");
                if (trade.State.Active == null) break;
                yield return CaptureScreen("voyage-loading-" + label + ".png");
                int count = trade.State.Active.Count; bool lashed = true;
                for (int i = 0; i < count; i++) Move(trade.Crate(i), ship.transform.TransformPoint(new Vector3(-1.5f + i % 4, 2.6f, i < 4 ? 5.8f : 4.9f)));
                yield return Keys(1.5f);
                for (int i = 0; i < count; i++) lashed &= trade.Crate(i).Lash();
                Check(lashed, label + ": crates lashed in the hold");
                yield return TakeHelm(actor); yield return Keys(0.15f, Key.B); yield return Keys(10);
                Check(ship.State.Mooring == MooringPhase.None && !ship.State.Anchored, label + ": cast off");
                yield return SailToBerth(other, label);
                for (int i = 0; i < count; i++) { trade.Crate(i).Unlash(); Move(trade.Crate(i), Board(other, false).CratePosition(i)); }
                yield return Keys(1.5f); yield return StandAt(actor, Board(other, false)); yield return Keys(0.15f, Key.E); yield return Keys(0.5f);
                Check(trade.State.HasResult && trade.State.Result.delivered == count && !trade.State.Result.late && trade.State.Money > money,
                    label + ": delivered on time, money " + money + " -> " + trade.State.Money);
                yield return CaptureScreen("voyage-result-" + label + ".png");
                yield return StandAt(actor, Board(other, true)); yield return CaptureScreen("voyage-shipyard-" + label + ".png");
            }
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": voyage failures=" + systemFailures + "\n" + systemResults);
        }

        // The host only moves people and scenery; every action below is pressed by the client.
        private IEnumerator RunCrewHost()
        {
            session.StartHost();
            float deadline = Time.realtimeSinceStartup + 35;
            while (session.CrewCount < 2 && Time.realtimeSinceStartup < deadline) yield return null;
            var mate = Array.Find(FindObjectsByType<ShipActor>(FindObjectsSortMode.None), value => value != player.OfflineActor && value.OwnerId != session.LocalClientId);
            if (mate == null) { Finish("FAIL: two peers did not connect"); yield break; }
            var trade = FindFirstObjectByType<TradeManager>(); var storm = FindFirstObjectByType<StormManager>(); var ship = mate.HomeShip;
            yield return Keys(1);
            Place(mate, Board(0, false)); yield return Until(() => trade.State.Active != null, 12);
            Check(trade.State.Active != null, "Client takes a contract");
            yield return Keys(2.5f);
            for (int i = 0; trade.State.Active != null && i < trade.State.Active.Count; i++) Move(trade.Crate(i), Board(1, false).CratePosition(i));
            yield return Keys(1.5f);
            Place(mate, Board(1, false)); yield return Until(() => trade.State.HasResult, 12);
            Check(trade.State.HasResult && trade.State.Result.delivered == 3, "Client delivers the cargo");
            yield return Keys(2);
            Place(mate, Board(1, true)); yield return Until(() => trade.State.Level(TradeVoyage.Pump) == 1, 12);
            Check(trade.State.Level(TradeVoyage.Pump) == 1, "Client buys an upgrade");
            yield return Keys(2);
            trade.Choose(Board(0, false), 1);
            ship.State.Restore(new ShipSnapshot { z = -120, heading = 180, speed = 4, sail = 0.8, sway = 1, wind = 1, berth = -1 });
            ship.UpdatePresentation(); mate.Respawn(new Vector3(-1.3f, 2.2f, -3.6f));
            yield return Until(() => storm.State.Pumping(storm.Clock), 60);
            Check(storm.State.Pumping(storm.Clock), "Client works the pump");
            yield return Keys(1.5f);
            yield return Until(() => storm.State.OpenLeaks > 0, 20);
            int leak = -1; for (int i = 0; i < StormVoyage.LeakCount; i++) if (storm.State.Leak(i) > 0) { leak = i; break; }
            if (leak >= 0)
            {
                var place = Array.Find(FindObjectsByType<ShipStation>(FindObjectsSortMode.None), value => value.Leak == leak).transform.localPosition;
                mate.Respawn(new Vector3(place.x * 0.5f, 2.2f, place.z));
                yield return Until(() => storm.State.Leak(leak) <= 0, 12);
            }
            Check(leak >= 0 && storm.State.Leak(leak) <= 0, "Client repairs a leak");
            for (int i = 0; i < StormVoyage.LeakCount; i++) // Every place where the hull can open must be reachable.
            {
                Weather(storm, state => { state.startsAt = StormVoyage.Never; state.water = 0; for (int n = 0; n < state.leaks.Length; n++) state.leaks[n] = n == i ? 1 : 0; return state; });
                yield return Keys(0.3f);
                var place = Array.Find(FindObjectsByType<ShipStation>(FindObjectsSortMode.None), value => value.Leak == i).transform.localPosition;
                mate.Respawn(new Vector3(place.x * 0.5f, 2.2f, place.z)); yield return Until(() => storm.State.Leak(i) <= 0, 12);
                Check(storm.State.Leak(i) <= 0, "Client repairs leak " + i);
            }
            // Breakdown and fog: the host sets them, the client mends and sees them.
            Weather(storm, state => { state.rudder = 1; state.startsAt = StormVoyage.Never; state.fogStartsAt = storm.Clock - StormVoyage.FogRise; return state; });
            mate.Respawn(new Vector3(0.9f, 2.2f, -5.6f)); yield return Until(() => storm.State.Rudder <= 0, 20);
            Check(storm.State.Rudder <= 0, "Client repairs the rudder");
            var berth = ship.State.BerthAt(0);
            ship.State.Restore(new ShipSnapshot { x = berth.x + berth.outX * 14, z = berth.z + berth.outZ * 14, heading = 70, speed = 1, sway = 1, wind = 1, clock = ship.State.Clock, berth = -1 });
            ship.UpdatePresentation(); mate.Respawn(new Vector3(0, 2.2f, 1.3f)); ship.ToggleAnchor();
            yield return Until(() => ship.State.Mooring == MooringPhase.Moored, 40);
            Check(ship.State.Mooring == MooringPhase.Moored, "Ship is moored with a client aboard");
            trade.Choose(Board(0, false), TradeManager.AbandonChoice); trade.Choose(Board(2, false), 2); yield return Keys(1.5f);
            trade.Crate(0).Body.position += Vector3.up; trade.Crate(0).Body.linearVelocity = Vector3.down * 9; yield return Until(() => trade.State.Burnt(0), 3);
            Check(trade.State.Burnt(0), "Powder goes off on the host");
            yield return Keys(5);
            session.StopSession(); yield return Keys(1);
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": crew host failures=" + systemFailures + "\n" + systemResults);
        }

        private IEnumerator Until(Func<bool> done, float seconds)
        { float deadline = Time.realtimeSinceStartup + seconds; while (!done() && Time.realtimeSinceStartup < deadline) yield return Keys(0.05f); }

        private static void Place(ShipActor actor, ContractBoard board)
        {
            actor.Controller.enabled = false; actor.Detach();
            actor.transform.position = board.transform.TransformPoint(new Vector3(0, 0.1f, -1.4f)); actor.Controller.enabled = true;
        }

        private IEnumerator RunCrewClient()
        {
            session.StartClient("127.0.0.1");
            float deadline = Time.realtimeSinceStartup + 35;
            while (session.LastSnapshot == null && Time.realtimeSinceStartup < deadline) yield return null;
            if (session.LastSnapshot == null) { Finish("FAIL: no connected snapshot"); yield break; }
            var trade = FindFirstObjectByType<TradeManager>(); var storm = FindFirstObjectByType<StormManager>();
            var ship = player.OfflineActor.HomeShip; var gangway = ship.GetComponent<Gangway>();
            bool contract = false, crates = false, paid = false, upgrade = false, stormy = false, pumped = false, repaired = false, moored = false, foggy = false, steered = false, burnt = false;
            deadline = Time.realtimeSinceStartup + 260;
            while (session.Active && Time.realtimeSinceStartup < deadline)
            {
                yield return Keys(0.1f);
                if (!session.Active) break;
                var state = trade.State;
                if (state.Active != null && !contract)
                {
                    contract = true; yield return Keys(0.8f);
                    crates = trade.Crate(0).State == CargoState.Loose && trade.Crate(0).GetComponentInChildren<Renderer>().enabled
                        && Vector3.Distance(trade.Crate(0).transform.position, Board(0, false).CratePosition(0)) < 1.5f;
                    yield return CaptureScreen("crew-client-contract.png");
                }
                if (state.HasResult && !paid) { paid = state.Money > TradeVoyage.StartingMoney && state.Result.delivered == 3; yield return Keys(0.3f); yield return CaptureScreen("crew-client-result.png"); }
                if (state.Level(TradeVoyage.Pump) == 1 && !upgrade) { upgrade = true; yield return Keys(0.3f); yield return CaptureScreen("crew-client-shipyard.png"); }
                if (storm.Level > 0.95f && !stormy) { stormy = true; yield return CaptureScreen("crew-client-storm.png"); }
                if (ship.State.Mooring == MooringPhase.Moored && gangway.Deployed && !moored) { moored = true; yield return Keys(0.5f); yield return CaptureScreen("crew-client-moored.png"); }
                pumped |= storm.State.Pumping(storm.Clock); burnt |= state.Burnt(0);
                if (storm.State.Fog(storm.Clock) > 0.95 && !foggy) { yield return Keys(0.2f); foggy = RenderSettings.fogEndDistance < 85; yield return CaptureScreen("crew-client-fog.png"); }

                ContractBoard board = null;
                foreach (var value in FindObjectsByType<ContractBoard>(FindObjectsSortMode.None))
                    if (Vector3.Distance(value.transform.position, player.WorldPosition) < 2) board = value;
                if (board != null)
                {
                    Key key = board.Shipyard ? (state.Level(TradeVoyage.Pump) == 0 ? Key.Digit3 : Key.None)
                        : state.Active == null ? (state.HasResult ? Key.None : Key.Digit2) : board.Port == state.Active.Destination ? Key.E : Key.None;
                    if (key == Key.None) continue;
                    player.LookAtPoint(board.transform.TransformPoint(new Vector3(0, 1.55f, 0)));
                    yield return Keys(0.3f); yield return Keys(0.15f, key); yield return Keys(0.7f);
                    continue;
                }
                ShipStation station = null; float nearest = 2;
                foreach (var value in FindObjectsByType<ShipStation>(FindObjectsSortMode.None))
                {
                    float away = Vector3.Distance(value.transform.position, player.WorldPosition);
                    // A station with nothing to do must not hide a broken one beside it.
                    bool idle = value.Leak == ShipStation.Pump ? storm.State.Water <= 0 : value.Leak == ShipStation.Rudder ? storm.State.Rudder <= 0 : storm.State.Leak(value.Leak) <= 0;
                    if (!idle && away < nearest) { nearest = away; station = value; }
                }
                if (station == null) continue;
                int leak = station.Leak;
                player.LookAtPoint(station.transform.TransformPoint(leak < 0 ? Vector3.up * 0.4f : Vector3.zero));
                yield return Keys(0.2f); yield return Keys(0.8f, Key.E);
                pumped |= storm.State.Pumping(storm.Clock);
                if (leak == ShipStation.Rudder) { yield return Keys(4, Key.E); yield return Keys(0.3f); steered |= storm.State.Rudder <= 0; }
                if (leak >= 0) { yield return Keys(0.3f); repaired |= storm.State.Leak(leak) <= 0; }
            }
            Check(contract, "Client sees the contract it took"); Check(crates, "Client sees contract crates on the pier");
            Check(paid, "Client sees the payment"); Check(upgrade, "Client sees the upgrade");
            Check(stormy, "Client sees the storm"); Check(pumped, "Client sees the pump working");
            Check(repaired, "Client sees the leak closed"); Check(steered, "Client sees the rudder repaired"); Check(foggy, "Client sees the fog"); Check(burnt, "Client sees the burnt powder"); Check(moored, "Client sees the moored ship and the gangway");
            Check(!session.Active && trade.State.Money == TradeVoyage.StartingMoney, "Host's campaign leaves the client's own money alone");
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": crew client failures=" + systemFailures + "\n" + systemResults);
        }
    }
}
#endif
