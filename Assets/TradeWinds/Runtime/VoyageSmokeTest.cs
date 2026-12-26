#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TradeWinds
{
    // Opt-in test driver. Exercises the actual keyboard controller in separate players.
    public sealed partial class VoyageSmokeTest : MonoBehaviour
    {
        private string role, output;
        private Keyboard keyboard;
        private Mouse testMouse;
        private CoopSession session;
        private DeckPlayer player;
        private bool sawPeer, sawJump, sawLanding, sawSailing, sawCarrier, sawDrop;
        private float highest;
        private readonly StringBuilder systemResults = new StringBuilder();
        private int systemFailures;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "--voyage-smoke");
            // Unlike --voyage-smoke this one uses the real campaign file, so it needs its own switch.
            bool campaign = index < 0;
            if (campaign) index = Array.IndexOf(args, "--campaign-smoke");
            if (index < 0 || index + 2 >= args.Length) return;
            var runner = new GameObject("Opt-in voyage smoke test").AddComponent<VoyageSmokeTest>();
            runner.role = campaign ? "campaign-" + args[index + 1] : args[index + 1]; runner.output = args[index + 2];
        }

        private IEnumerator Start()
        {
            yield return null;
            session = FindFirstObjectByType<CoopSession>(); player = FindFirstObjectByType<DeckPlayer>();
            if (session == null || player == null) { Debug.LogError("SMOKE: world did not start"); Application.Quit(2); yield break; }
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
            player.KeepRunningUnfocused = true; player.SetPaused(false);
            if (role == "campaign-buy") { yield return RunCampaignBuy(); yield break; }
            if (role == "campaign-verify") { yield return RunCampaignVerify(); yield break; }
            if (role == "gallery") { yield return RunGallery(); yield break; }
            if (role == "islands") { yield return RunIslands(); yield break; }
            if (role == "sea") { yield return RunSea(); yield break; }
            if (role == "voyage") { yield return RunVoyage(); yield break; }
            if (role == "crew-host") { yield return RunCrewHost(); yield break; }
            if (role == "crew-client") { yield return RunCrewClient(); yield break; }
            if (role == "systems") { yield return RunSystems(); yield break; }
            if (role == "water") { yield return RunWater(); yield break; }
            if (role == "storm") { yield return RunStorm(); yield break; }
            if (role == "trade") { yield return RunTrade(); yield break; }
            if (role == "mooring") { yield return RunMooring(); yield break; }
            if (role == "cargo-host" || role == "cargo-client") { yield return RunNetworkCargo(); yield break; }
            if (role == "host") session.StartHost(); else session.StartClient("127.0.0.1");
            float deadline = Time.realtimeSinceStartup + 20;
            while (session.LastSnapshot == null && Time.realtimeSinceStartup < deadline) yield return null;
            if (session.LastSnapshot == null) { Finish("FAIL: no connected snapshot"); yield break; }
            yield return Keys(0.4f);
            if (role == "host")
            {
                player.LookAtPoint(player.OfflineActor.HomeShip.transform.TransformPoint(new Vector3(0, 3.4f, -3.95f)));
                yield return Keys(0.2f);
                yield return Keys(0.15f, Key.E);
                yield return Keys(0.15f);
                float pickupDeadline = Time.realtimeSinceStartup + 30;
                while (!sawCarrier && Time.realtimeSinceStartup < pickupDeadline) yield return Keys(0.1f);
                yield return Keys(0.15f, Key.B);
                yield return Keys(3.5f, Key.W);
                yield return Keys(0.15f, Key.E);
                yield return Keys(0.15f);
                yield return Keys(0.15f, Key.Space);
                yield return Keys(3f);
                yield return Keys(0.15f, Key.Tab);
                yield return Keys(0.5f);
                yield return Capture("host-overview.png");
                yield return Keys(13f);
            }
            else
            {
                yield return Keys(0.15f, Key.Space);
                yield return Keys(1f);
                yield return Keys(1.2f, Key.W);
                yield return Keys(1.1f, Key.D);
                var target = Array.Find(FindObjectsByType<PickableItem>(FindObjectsSortMode.None), item => item.Id == 0);
                float aimUntil = Time.realtimeSinceStartup + 12;
                while (!sawCarrier && Time.realtimeSinceStartup < aimUntil)
                {
                    player.LookAtPoint(target.transform.position);
                    Vector3 offset = target.transform.position - player.WorldPosition;
                    offset.y = 0;
                    if (offset.magnitude > 1.5f) yield return Keys(0.1f, Key.W);
                    else
                    {
                        yield return Keys(0.15f);
                        yield return Keys(0.1f, Key.F);
                        yield return Keys(0.2f);
                    }
                }
                if (!sawCarrier) Debug.Log("SMOKE pickup missed: player=" + player.WorldPosition + " cargo=" + target.transform.position);
                yield return Keys(5f);
                yield return Keys(0.15f, Key.F);
                yield return Keys(0.7f);
                yield return Capture("client-deck.png");
                yield return Keys(5f);
            }
            bool pass = sawPeer && sawJump && sawLanding && sawSailing && sawCarrier && sawDrop;
            Finish((pass ? "PASS" : "FAIL") + ": role=" + role + " peer=" + sawPeer + " jump=" + sawJump
                + " landing=" + sawLanding + " sailing=" + sawSailing + " carry=" + sawCarrier + " drop=" + sawDrop + " peak=" + highest);
        }

        private IEnumerator Keys(float duration, params Key[] keys)
        {
            float end = Time.time + duration;
            while (Time.time < end)
            {
                if (player.Paused) player.SetPaused(false);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                Observe();
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        private void Observe()
        {
            var snapshot = session.LastSnapshot;
            if (snapshot == null) return;
            sawPeer |= snapshot.crew.Length >= 2; sawSailing |= snapshot.ship.speed > 0.1;
            sawCarrier |= snapshot.carrier >= 0; sawDrop |= sawCarrier && snapshot.carrier == -1;
            foreach (var pose in snapshot.crew)
            {
                if (pose.id != session.LocalClientId) continue;
                highest = Mathf.Max(highest, pose.position.y);
                sawJump |= pose.position.y > DeckMotor.Floor + 0.3f;
                sawLanding |= sawJump && pose.grounded;
            }
        }

        private IEnumerator Capture(string name)
        {
            yield return null;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(Camera.main, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); texture.Apply();
            Directory.CreateDirectory(output); File.WriteAllBytes(Path.Combine(output, name), texture.EncodeToPNG());
            Destroy(texture);
            RenderTexture.active = previous; target.Release(); Destroy(target);
        }

        private IEnumerator RunSystems()
        {
            var actor = player.OfflineActor; var ship = actor.HomeShip;
            var cargo = Array.Find(FindObjectsByType<PickableItem>(FindObjectsSortMode.None), item => item.Id == 0);
            var holdCargo = Array.Find(FindObjectsByType<PickableItem>(FindObjectsSortMode.None), item => item.Id == 2);
            var ladder = Array.Find(FindObjectsByType<LadderInteraction>(FindObjectsSortMode.None), value => !value.IsRescueRope);
            yield return Keys(1.2f);
            Check(actor.Platform == ship && actor.transform.parent == ship.transform, "Player attaches to the ship");
            Vector3 worldBefore = actor.transform.position; actor.Detach();
            Check(actor.transform.parent == null && Vector3.Distance(actor.transform.position, worldBefore) < 0.001f, "Detach preserves world position");
            actor.Attach(ship);
            Check(Vector3.Distance(actor.transform.position, worldBefore) < 0.001f, "Attach preserves world position");
            Check(holdCargo.State == CargoState.Secured && holdCargo.Body.isKinematic && holdCargo.transform.parent == ship.transform, "Hold cargo starts lashed");

            actor.Respawn(new Vector3(1.7f, 2.2f, -3.6f));
            yield return Keys(0.3f); player.LookAtPoint(cargo.transform.position); yield return Keys(0.2f);
            yield return Keys(0.15f, Key.E); yield return Keys(0.4f);
            Check(actor.Interaction.HeldItem == cargo && cargo.isCarried && !cargo.Body.isKinematic && !cargo.Body.useGravity && cargo.transform.parent == null, "E raycast picks up a dynamic item");
            Check(actor.Interaction.SpeedMultiplier < 1, "Weight reduces walking speed");
            Vector3 carriedStart = actor.transform.position;
            yield return Keys(0.45f, Key.S);
            float carriedDistance = Vector3.Distance(carriedStart, actor.transform.position);
            Check(carriedDistance > 0.5f && carriedDistance < 1.22f, "Weighted movement is applied to the controller");
            yield return Keys(0.15f, Key.E); yield return Keys(0.1f);
            Check(!cargo.isCarried && cargo.Body.useGravity && !cargo.Body.isKinematic && cargo.Body.linearVelocity.magnitude < 3, "E sets the crate down without a throw");

            cargo.ResetItem(); actor.Respawn(new Vector3(1.7f, 2.2f, -3.6f)); yield return Keys(0.5f);
            player.LookAtPoint(cargo.transform.position); yield return Keys(0.2f); yield return Keys(0.15f, Key.E); yield return Keys(0.4f);
            testMouse = InputSystem.AddDevice<Mouse>(); testMouse.MakeCurrent();
            InputSystem.QueueStateEvent(testMouse, new MouseState().WithButton(MouseButton.Left)); yield return null;
            InputSystem.QueueStateEvent(testMouse, new MouseState()); yield return Keys(0.1f);
            Check(!cargo.isCarried && cargo.Body.useGravity && cargo.Body.linearVelocity.magnitude > 1, "Left mouse button throws the carried item");

            actor.Respawn(new Vector3(0, 2.2f, 3.6f)); yield return Keys(0.3f);
            player.LookAtPoint(holdCargo.transform.position); yield return Keys(0.2f);
            yield return Keys(0.15f, Key.E); yield return Keys(0.4f);
            Check(actor.Interaction.HeldItem == holdCargo && !holdCargo.Body.isKinematic && holdCargo.transform.parent == null, "Secured cargo can be picked up again");
            actor.Interaction.Release(false); yield return Keys(0.5f);
            float landed = ship.transform.InverseTransformPoint(holdCargo.transform.position).z; yield return Keys(1);
            Check(holdCargo.State == CargoState.Loose, "Dropped cargo stays loose until lashed");
            player.LookAtPoint(holdCargo.transform.position); yield return Keys(0.2f);
            var aimed = actor.Interaction.FindTarget();
            string before = " (landed at z " + landed.ToString("0.00") + ", before Q: aim " + (aimed == null ? "nothing" : aimed.name) + ", crate at " + ship.transform.InverseTransformPoint(holdCargo.transform.position).ToString("0.00")
                + ", sliding " + (holdCargo.Body.linearVelocity - ship.GetPointVelocity(holdCargo.transform.position)).magnitude.ToString("0.00")
                + ", in hold " + CargoHold.Contains(ship, holdCargo.transform.position) + ", sailor at " + actor.transform.localPosition.ToString("0.00") + ")";
            yield return Keys(0.15f, Key.Q); yield return Keys(0.2f);
            Check(holdCargo.State == CargoState.Secured && holdCargo.Body.isKinematic && holdCargo.transform.parent == ship.transform, "Q lashes cargo in the hold" + before);

            actor.Respawn(new Vector3(0, 2.2f, -6.3f)); yield return Keys(0.3f);
            player.LookAtPoint(ladder.transform.TransformPoint(new Vector3(0, 2.1f, 0))); yield return Keys(0.2f);
            yield return Keys(0.15f, Key.E); yield return Keys(0.1f);
            Check(actor.Climbing && !actor.Controller.enabled, "E enters climbing mode");
            yield return ClimbKey(Key.S); yield return Keys(0.4f);
            Check(!actor.Climbing && actor.Controller.enabled && actor.Platform == null && actor.transform.parent == null, "Ladder bottom restores world controller on shore");
            Check(actor.transform.position.z < -8.5f && actor.transform.position.y > 0.35f, "Player lands on the pier");
            player.LookAtPoint(ladder.transform.TransformPoint(new Vector3(0, 1.3f, 0))); yield return Keys(0.2f);
            yield return Keys(0.15f, Key.E); yield return ClimbKey(Key.W); yield return Keys(0.2f);
            Check(!actor.Climbing && actor.Controller.enabled && actor.Platform == ship && actor.transform.parent == ship.transform, "Ladder top restores ship parenting");
            yield return Keys(0.15f, Key.Tab); yield return Keys(0.3f); yield return Capture("systems-character-and-pier.png");
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": systems failures=" + systemFailures + "\n" + systemResults);
        }

        private void Check(bool passed, string name)
        {
            if (!passed) systemFailures++;
            systemResults.AppendLine((passed ? "PASS " : "FAIL ") + name);
        }

        // Real storm on open water: lashed and loose crates, a leak, the pump.
        private IEnumerator RunStorm()
        {
            var actor = player.OfflineActor; var ship = actor.HomeShip;
            var trade = FindFirstObjectByType<TradeManager>(); var storm = FindFirstObjectByType<StormManager>();
            var board = Array.Find(FindObjectsByType<ContractBoard>(FindObjectsSortMode.None), value => value.Port == 0 && !value.Shipyard);
            yield return Keys(1);
            trade.Choose(board, 3); // Iron: the heaviest loose load.
            for (int i = 0; i < trade.State.Active.Count; i++)
                Move(trade.Crate(i), ship.transform.TransformPoint(new Vector3(i < 2 ? -1 + i * 2 : -1.5f + (i - 2) * 1.5f, 2.6f, i < 2 ? 5.4f : 1.4f)));
            yield return Keys(1);
            Check(trade.Crate(0).Lash() && trade.Crate(1).Lash() && !trade.Crate(2).Lash(), "Only crates in the hold can be lashed");
            Vector3 lashed = ship.transform.InverseTransformPoint(trade.Crate(0).transform.position);
            Vector3 loose = ship.transform.InverseTransformPoint(trade.Crate(2).transform.position);
            ship.State.Restore(new ShipSnapshot { z = -120, heading = 180, speed = 4, sail = 0.8, sway = 1, wind = 1, berth = -1 });
            ship.UpdatePresentation(); // Crates outside the hold are placed again: the ship was moved instantly.
            for (int i = 2; i < trade.State.Active.Count; i++) { Move(trade.Crate(i), ship.transform.TransformPoint(new Vector3(-1.5f + (i - 2) * 1.5f, 2.6f, 1.4f))); trade.Crate(i).Body.linearVelocity = ship.GetPointVelocity(trade.Crate(i).Body.position); }
            actor.Respawn(new Vector3(-1.3f, 2.2f, -3.6f));
            yield return Keys(3);
            Check(Vector3.Distance(loose, ship.transform.InverseTransformPoint(trade.Crate(2).transform.position)) < 1, "Loose crate rides with the deck in calm water");
            float travelled = 0; Vector3 previous = ship.transform.InverseTransformPoint(trade.Crate(2).transform.position);
            float end = Time.time + 45; string left = "";
            while (Time.time < end)
            {
                yield return Keys(0.1f);
                Vector3 now = ship.transform.InverseTransformPoint(trade.Crate(2).transform.position);
                travelled += Vector3.Distance(previous, now);
                if (left == "" && !ship.OnDeck(trade.Crate(2).transform.position)) left = ", left the deck from " + previous.ToString("0.00") + " to " + now.ToString("0.00");
                previous = now;
            }
            Check(storm.Level > 0.9f, "Storm reaches full strength");
            Check(travelled > 2, "Loose crate slides in the storm: " + travelled);
            Check(ship.OnDeck(trade.Crate(2).transform.position), "Sliding crate stays inside the bulwark" + left);
            Check(Vector3.Distance(lashed, ship.transform.InverseTransformPoint(trade.Crate(0).transform.position)) < 0.01f, "Lashed crate does not move");
            Check(storm.State.OpenLeaks > 0 && storm.State.Water > 0, "Leak opens and water rises");
            yield return Capture("storm-deck.png");
            var stations = FindObjectsByType<ShipStation>(FindObjectsSortMode.None);
            var pump = Array.Find(stations, value => value.Leak == ShipStation.Pump);
            player.LookAtPoint(pump.transform.TransformPoint(Vector3.up * 0.5f)); yield return Keys(0.2f);
            Check(!storm.State.Pumping(storm.Clock), "Pump is idle before E is held");
            double waterBefore = storm.State.Water, pumpStart = storm.Clock; int floodsBefore = storm.State.Floods;
            yield return Keys(2, Key.E);
            double pumpSeconds = storm.Clock - pumpStart, inflow = storm.State.OpenLeaks * StormVoyage.LeakRate * pumpSeconds;
            Check(storm.State.Pumping(storm.Clock), "Holding E works the pump");
            double expected = Math.Max(0, waterBefore + inflow - 0.75 * StormVoyage.PumpRate * pumpSeconds);
            Check(storm.State.Floods == floodsBefore && storm.State.Water <= expected, "Pump offsets the inflow, water: " + waterBefore + " -> " + storm.State.Water + ", limit " + expected);
            var leak = Array.Find(stations, value => value.Leak >= 0);
            Vector3 place = leak.transform.localPosition; actor.Respawn(new Vector3(place.x * 0.5f, 2.2f, place.z)); yield return Keys(0.3f);
            player.LookAtPoint(leak.transform.position); yield return Keys(0.2f);
            double before = storm.State.Leak(leak.Leak); yield return Keys(1.5f, Key.E);
            Check(storm.State.Leak(leak.Leak) < before - 0.3, "Holding E repairs the leak");
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": storm failures=" + systemFailures + "\n" + systemResults);
        }

        // One full contract through the real board, crates and pier zones; sailing is covered by RunMooring.
        private IEnumerator RunTrade()
        {
            var actor = player.OfflineActor; var trade = FindFirstObjectByType<TradeManager>();
            var allBoards = FindObjectsByType<ContractBoard>(FindObjectsSortMode.None);
            var boards = Array.FindAll(allBoards, value => !value.Shipyard);
            yield return Keys(1);
            for (int port = 0; port < TradeVoyage.Ports.Length; port++)
            {
                var from = Array.Find(boards, value => value.Port == port); var to = Array.Find(boards, value => value.Port == TradeVoyage.Offer(port, 1).Destination);
                string label = TradeVoyage.Ports[port] + ": "; int money = trade.State.Money;
                yield return StandAt(actor, from); yield return Keys(0.15f, Key.Digit2); yield return Keys(1.5f);
                Check(trade.State.Active != null && trade.State.Active.Origin == port, label + "contract taken at the board");
                yield return Capture("trade-board-" + port + ".png");
                if (trade.State.Active == null) continue;
                int count = trade.State.Active.Count;
                Check(trade.CountAshore(from) == count, label + "all crates rest on the pier: " + trade.CountAshore(from));
                Check(trade.State.Condition(0, trade.Clock) > 0.99, label + "appearing does not damage goods");
                player.LookAtPoint(trade.Crate(0).transform.position);
                for (int i = 0; i < count; i++) Move(trade.Crate(i), to.CratePosition(i));
                yield return Keys(1.5f);
                yield return StandAt(actor, to); yield return Keys(0.15f, Key.E); yield return Keys(0.5f);
                Check(trade.State.HasResult && trade.State.Result.delivered == count && trade.State.Money > money, label + "delivery paid, money " + money + " -> " + trade.State.Money);
                Check(trade.Crate(0).State == CargoState.Stored, label + "delivered crates leave the pier");
                yield return Capture("trade-result-" + port + ".png");
                var yard = Array.Find(allBoards, value => value.Shipyard && value.Port == to.Port);
                int before = trade.State.Money; int cost = trade.State.UpgradePrice(TradeVoyage.Pump);
                yield return StandAt(actor, yard); yield return Keys(0.15f, Key.Digit3); yield return Keys(0.3f);
                Check(trade.State.Level(TradeVoyage.Pump) == port + 1 && trade.State.Money == before - cost, label + "shipyard sells an upgrade");
                yield return Capture("shipyard-" + port + ".png");
            }
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": trade failures=" + systemFailures + "\n" + systemResults);
        }

        // Earns and spends money through the real boards, then leaves the expected save for the next launch.
        private IEnumerator RunCampaignBuy()
        {
            string save = Path.Combine(Application.persistentDataPath, "campaign.json");
            if (File.Exists(save) || File.Exists(save + ".bak")) { Finish("FAIL: a campaign already exists, move it away first: " + save); yield break; }
            var actor = player.OfflineActor; var trade = FindFirstObjectByType<TradeManager>();
            var all = FindObjectsByType<ContractBoard>(FindObjectsSortMode.None);
            var from = Array.Find(all, value => !value.Shipyard && value.Port == 0); var to = Array.Find(all, value => !value.Shipyard && value.Port == 1);
            var yard = Array.Find(all, value => value.Shipyard && value.Port == 1);
            yield return Keys(1);
            yield return StandAt(actor, from); yield return Keys(0.15f, Key.Digit2); yield return Keys(1.5f);
            Check(trade.State.Active != null, "Contract taken");
            Check(!File.Exists(save), "An unfinished contract is not saved");
            for (int i = 0; trade.State.Active != null && i < trade.State.Active.Count; i++) Move(trade.Crate(i), to.CratePosition(i));
            yield return Keys(1.5f);
            yield return StandAt(actor, to); yield return Keys(0.15f, Key.E); yield return Keys(0.5f);
            Check(trade.State.Money > 250 && File.Exists(save), "Delivery is paid and saved, money " + trade.State.Money);
            int money = trade.State.Money, cost = trade.State.UpgradePrice(TradeVoyage.Pump);
            yield return StandAt(actor, yard); yield return Keys(0.15f, Key.Digit3); yield return Keys(0.3f);
            Check(trade.State.Level(TradeVoyage.Pump) == 1 && trade.State.Money == money - cost, "Pump bought, money " + money + " -> " + trade.State.Money);
            Check(File.Exists(save + ".bak"), "Previous save became the backup");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "campaign-expected.json"), JsonUtility.ToJson(trade.State.CaptureCampaign()));
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": campaign buy failures=" + systemFailures + "\n" + systemResults);
        }

        // Runs in a new process: everything must come from the file on disk.
        private IEnumerator RunCampaignVerify()
        {
            var trade = FindFirstObjectByType<TradeManager>();
            string expected = File.ReadAllText(Path.Combine(output, "campaign-expected.json"));
            string loaded = JsonUtility.ToJson(trade.State.CaptureCampaign());
            Check(loaded == expected, "Campaign after restart: " + loaded + " expected " + expected);
            Check(trade.State.Level(TradeVoyage.Pump) == 1, "Pump upgrade survives the restart");
            Check(trade.State.Active == null, "No contract is active after the restart");
            yield return Keys(0.5f); yield return Keys(0.15f, Key.R); yield return Keys(0.5f);
            Check(JsonUtility.ToJson(trade.State.CaptureCampaign()) == expected, "R keeps the saved campaign");
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": campaign verify failures=" + systemFailures + "\n" + systemResults);
        }

        // Body and transform together: a transform changed earlier in the frame would override the body alone.
        private static void Move(PickableItem item, Vector3 position) { item.transform.position = position; item.Body.position = position; }

        private IEnumerator StandAt(ShipActor actor, ContractBoard board)
        {
            actor.Controller.enabled = false; actor.Detach();
            actor.transform.position = board.transform.TransformPoint(new Vector3(0, 0.1f, -1.4f)); actor.Controller.enabled = true;
            yield return Keys(0.4f); player.LookAtPoint(board.transform.TransformPoint(new Vector3(0, 1.55f, 0))); yield return Keys(0.2f);
        }

        // Both harbours, both sides of the hull: moor, carry a crate ashore, return, cast off.
        private IEnumerator RunMooring()
        {
            var actor = player.OfflineActor; var ship = actor.HomeShip;
            var cargo = Array.Find(FindObjectsByType<PickableItem>(FindObjectsSortMode.None), item => item.Id == 0);
            var gangway = ship.GetComponent<Gangway>();
            yield return Keys(1);
            Check(ship.State.BerthCount == TradeVoyage.Ports.Length, "Every port has a berth");
            for (int index = 0; index < ship.State.BerthCount; index++)
                foreach (double heading in new[] { 70.0, 250 })
                {
                    var berth = ship.State.BerthAt(index); string label = berth.name + " " + heading + ": ";
                    player.ResetPlayerAndShip();
                    ship.State.Restore(new ShipSnapshot { x = berth.x + berth.outX * 14, z = berth.z + berth.outZ * 14, heading = heading, speed = 1, sway = 1, wind = 1, berth = -1 });
                    ship.UpdatePresentation(); Physics.SyncTransforms();
                    actor.Respawn(new Vector3(0, 2.2f, 1.3f)); cargo.ResetItem();
                    yield return Keys(0.5f);
                    ship.ToggleAnchor();
                    Check(ship.State.Mooring == MooringPhase.Approaching, label + "mooring starts");
                    yield return Keys(25);
                    Check(ship.State.Mooring == MooringPhase.Moored && gangway.Deployed, label + "ship moored, gangway down");
                    actor.Respawn(new Vector3(0, 2.2f, 1.3f)); yield return Keys(0.3f);
                    cargo.Body.position = ship.transform.TransformPoint(new Vector3(1.5f, 2.6f, 1.3f)); yield return Keys(0.3f);
                    player.LookAtPoint(cargo.transform.position); yield return Keys(0.2f);
                    yield return Keys(0.15f, Key.E); yield return Keys(0.2f);
                    bool held = actor.Interaction.HeldItem == cargo;
                    float side = Vector3.Dot(ship.transform.right, new Vector3((float)berth.outX, 0, (float)berth.outZ)) > 0 ? -1 : 1;
                    actor.Respawn(new Vector3(side * 1.8f, 2.2f, 0.4f)); yield return Keys(0.2f);
                    player.LookAtPoint(ship.transform.TransformPoint(new Vector3(side * 9, 2.2f, 0.4f)));
                    yield return Keys(2.6f, Key.W);
                    Check(actor.Platform == null && !actor.Swimming && Mathf.Abs(actor.transform.position.y - berth.pierHeight) < 0.3f, label + "player walks ashore at " + actor.transform.position);
                    Check(held && Vector3.Distance(cargo.transform.position, actor.transform.position) < 3 && cargo.transform.position.y > berth.pierHeight, label + "crate carried ashore");
                    actor.Interaction.Release(false);
                    yield return Capture("mooring-" + index + "-" + heading + ".png");
                    player.LookAtPoint(ship.transform.TransformPoint(new Vector3(0, 3.8f, 0.4f)));
                    yield return Keys(3, Key.W);
                    Check(actor.Platform == ship && actor.transform.localPosition.y > 2, label + "player returns aboard");
                    ship.ToggleAnchor(); yield return Keys(10);
                    Check(ship.State.Mooring == MooringPhase.None && !gangway.Deployed && !ship.State.Anchored, label + "ship casts off, gate closed");
                    Check(!ship.State.Blocked, label + "hull is clear of the shore");
                }
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": mooring failures=" + systemFailures + "\n" + systemResults);
        }

        private IEnumerator RunWater()
        {
            var actor = player.OfflineActor;
            var cargo = Array.Find(FindObjectsByType<PickableItem>(FindObjectsSortMode.None), item => item.Id == 0);
            var rope = Array.Find(FindObjectsByType<LadderInteraction>(FindObjectsSortMode.None), value => value.IsRescueRope);
            yield return Keys(0.5f);
            actor.Controller.enabled = false; actor.Detach(); actor.transform.position = new Vector3(12, 2, -5); actor.Controller.enabled = true;
            yield return Keys(1.5f);
            Check(actor.Swimming && actor.Platform == null, "Water entry enables swimming and detaches player");
            float y = actor.transform.position.y;
            yield return Keys(1, Key.LeftShift);
            Check(actor.transform.position.y < y - 0.8f, "Shift swims down without gravity: " + y + " -> " + actor.transform.position.y);
            yield return Keys(0.2f);
            Check(FindFirstObjectByType<VoyageFeedback>().Underwater, "Camera below surface enables underwater feedback");
            y = actor.transform.position.y;
            yield return Keys(0.8f, Key.Space);
            Check(actor.transform.position.y > y + 0.7f, "Held Space swims up");
            yield return Keys(2.5f);
            Check(actor.transform.position.y > -1.5f && actor.transform.position.y < 0, "Passive ascent stabilizes near surface");
            cargo.Body.position = new Vector3(14, 3, -5); cargo.Body.linearVelocity = Vector3.down * 4;
            yield return Keys(4);
            Check(cargo.State == CargoState.Floating && cargo.Body.position.y > -1 && cargo.Body.position.y < 0, "Crate floats near water surface");
            Vector3 before = cargo.Body.position;
            yield return Keys(2);
            Check(Vector2.Distance(new Vector2(before.x, before.z), new Vector2(cargo.Body.position.x, cargo.Body.position.z)) > 0.07f, "Current drifts floating cargo");
            cargo.Body.position = new Vector3(14, -51, -5);
            yield return Keys(0.3f);
            Check(cargo.Body.position.y > 1, "KillZone rescues cargo to deck");
            actor.Controller.enabled = false; actor.transform.position = new Vector3(12, -51, -5); actor.Controller.enabled = true;
            yield return Keys(0.3f);
            Check(actor.Platform == actor.HomeShip && !actor.Swimming && actor.Controller.enabled, "KillZone rescues player and restores walking");
            actor.Controller.enabled = false; actor.Detach(); actor.transform.position = rope.transform.TransformPoint(new Vector3(0.9f, -0.9f, 0)); actor.Controller.enabled = true;
            yield return Keys(0.2f);
            player.LookAtPoint(rope.transform.TransformPoint(new Vector3(0, 0.4f, 0)));
            yield return Keys(0.2f); yield return Keys(0.15f, Key.E);
            Check(actor.Climbing && actor.Ladder == rope, "E raycast grabs rescue rope from water");
            yield return Keys(3.5f, Key.W); yield return Keys(0.3f);
            Check(!actor.Climbing && !actor.Swimming && actor.Platform == actor.HomeShip && actor.Controller.enabled, "Rescue rope returns player to deck");
            Check(Physics.GetIgnoreLayerCollision(LayerMask.NameToLayer("Cargo"), LayerMask.NameToLayer("Cargo")), "Cargo self-collision is disabled");
            Check(actor.Controller.stepOffset >= 0.3f, "Controller can step over small dock seams");
            foreach (var mesh in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if (mesh.gameObject.layer == LayerMask.NameToLayer("Island")) Check(mesh.GetComponent<Collider>() != null, "Island mesh collision: " + mesh.name);
            yield return Capture("water-rescue-deck.png");
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": water failures=" + systemFailures + "\n" + systemResults);
        }

        private IEnumerator RunNetworkCargo()
        {
            bool host = role == "cargo-host";
            if (host) session.StartHost(); else session.StartClient("127.0.0.1");
            float deadline = Time.realtimeSinceStartup + 35;
            while ((session.LastSnapshot == null || session.CrewCount < 2) && Time.realtimeSinceStartup < deadline) yield return null;
            if (session.CrewCount < 2) { Finish("FAIL: two peers did not connect"); yield break; }
            yield return Keys(1);
            var item = session.CargoItems[0];
            Check(item.GetComponent<Unity.Netcode.NetworkObject>().IsSpawned, "Cargo NetworkObject spawned on peer");
            Check(item.GetComponent<Unity.Netcode.Components.NetworkTransform>() != null && item.GetComponent<Unity.Netcode.Components.NetworkRigidbody>() != null, "NGO transform and rigidbody installed");
            if (host)
            {
                item.Body.position = new Vector3(15, 2, -5); item.Body.linearVelocity = Vector3.down * 3;
                yield return Keys(5);
                Check(item.State == CargoState.Floating && !item.Body.isKinematic, "Host simulates floating rigidbody");
                item.Body.position = item.HomeShip.transform.TransformPoint(new Vector3(0, 2.65f, 5.4f));
                item.Body.linearVelocity = item.HomeShip.GetPointVelocity(item.Body.position);
                yield return Keys(3); item.Lash(); yield return Keys(1);
                Check(item.State == CargoState.Secured, "Host secures floating cargo in hold");
                yield return Keys(4);
                item.ResetItem();
                yield return Keys(4);
                session.StopSession();
                yield return Keys(1);
                Check(!session.Active && session.CargoItems[0] != null && !session.CargoItems[0].IsReplica, "Host returns to offline cargo after shutdown");
            }
            else
            {
                bool floating = false, secured = false, released = false;
                deadline = Time.realtimeSinceStartup + 35;
                while (session.Active && Time.realtimeSinceStartup < deadline)
                {
                    if (item != null)
                    {
                        floating |= item.State == CargoState.Floating && item.Body.isKinematic && item.transform.position.y < 0 && item.transform.parent == null;
                        secured |= floating && item.State == CargoState.Secured && item.Body.isKinematic && item.transform.parent == item.HomeShip.transform;
                        released |= secured && item.State == CargoState.Loose && item.transform.parent == null;
                    }
                    yield return null;
                }
                Check(floating, "Client observes floating kinematic replica in world coordinates");
                Check(secured, "Client observes secured cargo parented to moving ship");
                Check(released, "Client observes release from ship back into world coordinates");
                Check(!session.Active && session.CargoItems[0] != null && !session.CargoItems[0].IsReplica, "Disconnect restores offline cargo");
            }
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": network cargo failures=" + systemFailures + "\n" + systemResults);
        }

        private IEnumerator ClimbKey(Key key)
        {
            float deadline = Time.realtimeSinceStartup + 3;
            while (player.Climbing && Time.realtimeSinceStartup < deadline)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private void Finish(string result)
        {
            Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, role + "-smoke.txt"), result);
            Debug.Log("SMOKE " + result);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (testMouse != null) InputSystem.RemoveDevice(testMouse);
            int exitCode = result.StartsWith("PASS") ? 0 : 1;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(exitCode);
#else
            Application.Quit(exitCode);
#endif
        }
    }
}
#endif
