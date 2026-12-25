#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TradeWinds
{
    // Reefs, a jammed rudder, fog, powder and salt. The weather is set by hand, everything after it is played.
    public sealed partial class VoyageSmokeTest
    {
        private static void Weather(StormManager storm, Func<StormSnapshot, StormSnapshot> change) { storm.State.Restore(change(storm.State.Capture())); }

        // Puts the ship at sea with way on, the crew aboard.
        private IEnumerator PutToSea(ShipController ship, ShipActor actor, Vector3 place, float heading, Vector3 spot)
        {
            ship.State.Restore(new ShipSnapshot { x = place.x, z = place.z, heading = heading, speed = 5, sail = 1, sway = 1, wind = 1, clock = ship.State.Clock, berth = -1 });
            ship.UpdatePresentation(); Physics.SyncTransforms(); actor.Respawn(spot); yield return Keys(0.4f);
        }

        // Lets a crate fall onto the deck with the given extra speed, and reports whether it went off.
        private IEnumerator Drop(TradeManager trade, ShipController ship, int crate, float speed)
        {
            Move(trade.Crate(crate), ship.transform.TransformPoint(new Vector3(-1 + crate, 3.1f, 1.4f)));
            trade.Crate(crate).Body.linearVelocity = ship.GetPointVelocity(trade.Crate(crate).Body.position) + Vector3.down * speed;
            yield return Keys(1);
        }

        private IEnumerator RunSea()
        {
            var actor = player.OfflineActor; var ship = actor.HomeShip; var trade = FindFirstObjectByType<TradeManager>(); var storm = FindFirstObjectByType<StormManager>();
            var open = new Vector3(0, 0, -160); var deck = new Vector3(0.9f, 2.2f, -5.6f);
            yield return Keys(1);

            // Every reef stands off the straight line to be sailed around, and stops a ship that ignores it.
            for (int i = 0; i < SeaReefs.Centres.Length; i++)
            {
                Vector3 centre = SeaReefs.Centres[i];
                yield return PutToSea(ship, actor, centre + new Vector3(-55, 0, 0), 90, new Vector3(0, 2.2f, 1.3f));
                double since = ship.State.Clock; int leaks = storm.State.OpenLeaks;
                player.LookAtPoint(centre + Vector3.up * 2); yield return CaptureScreen("sea-reef-" + i + ".png");
                yield return Until(() => storm.State.StruckAt > since, 25);
                Check(storm.State.StruckAt > since && storm.State.OpenLeaks == leaks + 1, "Reef " + i + " holes the hull, leaks " + leaks + " -> " + storm.State.OpenLeaks);
                Check(Math.Abs(ship.State.Speed) < 0.5, "Reef " + i + " stops the ship");
                yield return CaptureScreen("sea-struck-" + i + ".png");
            }
            for (int i = 0; i < StormVoyage.LeakCount; i++) storm.State.Repair(i, 99);

            // Jammed rudder: the same order turns the ship far less, E at the stern repairs it.
            yield return PutToSea(ship, actor, open, 90, deck); yield return TakeHelm(actor);
            double from = ship.State.Heading; yield return Keys(4, Key.D); double sound = Mathf.DeltaAngle((float)from, (float)ship.State.Heading);
            yield return Keys(0.15f, Key.E);
            yield return PutToSea(ship, actor, open, 90, deck); Weather(storm, state => { state.rudder = 1; return state; }); yield return TakeHelm(actor);
            from = ship.State.Heading; yield return Keys(4, Key.D); double jammed = Mathf.DeltaAngle((float)from, (float)ship.State.Heading);
            Check(sound > 5 && jammed > 0 && jammed < sound * 0.5, "Jammed rudder turns the ship slowly: " + jammed.ToString("0.0") + " against " + sound.ToString("0.0"));
            yield return CaptureScreen("sea-rudder-jammed.png");
            yield return Keys(0.15f, Key.E); yield return Keys(0.2f); actor.Respawn(deck); yield return Keys(0.3f);
            var gear = Array.Find(FindObjectsByType<ShipStation>(FindObjectsSortMode.None), value => value.Leak == ShipStation.Rudder);
            player.LookAtPoint(gear.transform.TransformPoint(Vector3.up * 0.4f)); yield return Keys(0.3f); yield return CaptureScreen("sea-rudder-gear.png");
            double broken = storm.State.Rudder; yield return Keys(1);
            Check(broken == 1 && storm.State.Rudder == 1, "Rudder does not mend itself");
            yield return Keys(1, Key.E); Check(storm.State.Rudder < 0.85 && storm.State.Rudder > 0, "Holding E repairs the rudder: " + storm.State.Rudder.ToString("0.00"));
            yield return Keys(4, Key.E); Check(storm.State.Rudder == 0, "Rudder is repaired"); yield return Keys(0.1f);
            Check(ship.State.SteeringFactor == 1, "Ship steers normally again");

            // Fog closes the view, then lets it go.
            yield return PutToSea(ship, actor, open, 90, new Vector3(0, 2.2f, 1.3f));
            float clear = RenderSettings.fogEndDistance; Weather(storm, state => { state.fogStartsAt = ship.State.Clock; return state; });
            yield return Keys((float)StormVoyage.FogRise + 1);
            Check(RenderSettings.fogEndDistance <= 81 && clear > 200, "Fog cuts the view from " + clear.ToString("0") + " to " + RenderSettings.fogEndDistance.ToString("0") + " m");
            ship.State.Restore(new ShipSnapshot { x = 470, z = -165, heading = 0, speed = 2, sail = 0.2, sway = 1, wind = 1, clock = ship.State.Clock, berth = -1 }); ship.UpdatePresentation(); actor.Respawn(new Vector3(0, 2.2f, 1.3f));
            yield return Keys(0.3f); player.LookAtPoint(SeaReefs.Centres[1] + Vector3.up * 2); yield return Keys(0.2f); yield return CaptureScreen("sea-fog.png");
            Weather(storm, state => { state.fogStartsAt = ship.State.Clock - StormVoyage.FogRise - StormVoyage.FogHold - StormVoyage.FogFade; return state; });
            yield return Keys(0.3f); Check(Mathf.Abs(RenderSettings.fogEndDistance - clear) < 1, "The view comes back after the fog");

            // Powder: put down by hand it is safe, thrown down it goes off once and breaks the deck planking.
            trade.Choose(Board(2, false), 2); Check(trade.State.Active != null && trade.State.Active.Good.Volatile, "Powder is taken at the salt works");
            yield return PutToSea(ship, actor, open, 90, new Vector3(0, 2.2f, -1.6f));
            for (int i = 0; i < StormVoyage.LeakCount; i++) storm.State.Repair(i, 99);
            yield return Drop(trade, ship, 0, 0);
            Check(!trade.State.Burnt(0) && storm.State.OpenLeaks == 0, "Powder survives a gentle fall");
            actor.Respawn(new Vector3(-1.4f, 2.2f, -0.3f)); yield return Keys(0.3f); // Clear of the mast.
            player.LookAtPoint(trade.Crate(0).transform.position); yield return Keys(0.2f); yield return Keys(0.15f, Key.E); yield return Keys(0.3f);
            bool held = actor.Interaction.HeldItem == trade.Crate(0); yield return Keys(0.15f, Key.E); yield return Keys(1);
            Check(held && actor.Interaction.HeldItem == null && !trade.State.Burnt(0), "Powder is carried and put down safely: held " + held + ", free " + (actor.Interaction.HeldItem == null) + ", burnt " + trade.State.Burnt(0));
            player.LookAtPoint(ship.transform.TransformPoint(new Vector3(0, 2.6f, 1.4f)));
            Move(trade.Crate(1), ship.transform.TransformPoint(new Vector3(0, 3.6f, 1.4f)));
            trade.Crate(1).Body.linearVelocity = ship.GetPointVelocity(trade.Crate(1).Body.position) + Vector3.down * 9;
            yield return Until(() => trade.State.Burnt(1), 2); yield return Keys(0.12f); yield return CaptureScreen("sea-powder.png"); yield return Keys(1);
            Check(trade.State.Burnt(1) && !trade.State.Burnt(2), "A hard blow sets off that crate only");
            Check(storm.State.OpenLeaks == 2, "The blast breaks two planks: " + storm.State.OpenLeaks);
            for (int i = 0; i < StormVoyage.LeakCount; i++) storm.State.Repair(i, 99);
            yield return Drop(trade, ship, 1, 9); Check(storm.State.OpenLeaks == 0, "A burnt crate does not go off again");

            // Salt on deck of a flooded ship dissolves, salt on the pier does not.
            trade.Choose(Board(2, false), TradeManager.AbandonChoice); trade.Choose(Board(2, false), 1); yield return Keys(0.5f);
            Check(trade.State.Active != null && trade.State.Active.Good.Solubility > 0, "Salt is taken at the salt works");
            yield return PutToSea(ship, actor, open, 90, new Vector3(0, 2.2f, -1.6f)); yield return Drop(trade, ship, 0, 0);
            double dry = trade.State.Condition(0, trade.Clock); Weather(storm, state => { state.water = 0.5; return state; }); yield return Keys(5);
            Check(dry > 0.99 && trade.State.Condition(0, trade.Clock) < dry - 0.02, "Water in the hold spoils salt: " + dry.ToString("0.00") + " -> " + trade.State.Condition(0, trade.Clock).ToString("0.00"));
            Check(trade.State.Condition(3, trade.Clock) > 0.99, "Salt on the pier stays dry");
            Finish((systemFailures == 0 ? "PASS" : "FAIL") + ": sea failures=" + systemFailures + "\n" + systemResults);
        }

        // The way around: the first reef near the straight line gives a point beside it.
        private static Vector3 AroundReefs(Vector3 from, Vector3 target)
        {
            Vector3 best = target; float nearest = float.MaxValue; from.y = target.y = 0;
            Vector3 course = target - from; float length = course.magnitude; if (length < 1) return target;
            course /= length; Vector3 right = Vector3.Cross(Vector3.up, course);
            // The starting pier is south of the first reef, so that reef is passed on its open northern side.
            Vector3 pier = new Vector3(0, 0, -22);
            foreach (var reef in new[] { pier, SeaReefs.Centres[0], SeaReefs.Centres[1], SeaReefs.Centres[2] })
            {
                float along = Vector3.Dot(reef - from, course), aside = Vector3.Dot(reef - from, right);
                if (along < -10 || along > length || Mathf.Abs(aside) > 40 || along > nearest) continue;
                nearest = along; best = reef == pier ? new Vector3(0, 0, 28) : reef == SeaReefs.Centres[0] ? reef + Vector3.forward * 48 : reef - right * (aside > 0 ? 48 : -48);
            }
            return best;
        }
    }
}
#endif
