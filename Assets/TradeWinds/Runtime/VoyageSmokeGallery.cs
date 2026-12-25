#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;

namespace TradeWinds
{
    // Fixed views for comparing the picture, with the frame time of each on both settings.
    public sealed partial class VoyageSmokeTest
    {
        private IEnumerator View(string name, Vector3 eye, Vector3 at, float wait = 0.6f)
        {
            var view = player.View; player.enabled = false; var hud = FindFirstObjectByType<PrototypeHud>(); hud.enabled = false;
            var look = FindFirstObjectByType<SceneLook>(); var ship = player.OfflineActor.HomeShip;
            Vector3 local = ship.transform.InverseTransformPoint(eye), target = ship.transform.InverseTransformPoint(at); bool riding = local.magnitude < 40;
            float until = Time.time + wait; string times = "";
            while (Time.time < until) { Aim(); yield return null; }
            Aim(); yield return CaptureScreen("gallery-" + name + ".png");
            foreach (bool full in new[] { true, false })
            {
                look.SetDetail(full); for (int i = 0; i < 20; i++) { Aim(); yield return null; }
                float started = Time.realtimeSinceStartup; for (int i = 0; i < 150; i++) { Aim(); yield return null; }
                times += (full ? "full " : ", low ") + ((Time.realtimeSinceStartup - started) / 150 * 1000).ToString("0.00") + " ms";
            }
            look.SetDetail(true); player.enabled = true; hud.enabled = true;
            systemResults.AppendLine(name + ": " + times);

            void Aim()
            {
                if (riding) { eye = ship.transform.TransformPoint(local); at = ship.transform.TransformPoint(target); }
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                Shader.SetGlobalFloat("_VoyageTime", (float)ship.State.Clock); Shader.SetGlobalFloat("_SeaStrength", ship.VisibleSea);
            }
        }

        private IEnumerator RunGallery()
        {
            var ship = player.OfflineActor.HomeShip; var storm = FindFirstObjectByType<StormManager>(); var trade = FindFirstObjectByType<TradeManager>();
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; yield return Keys(1);
            Vector3 On(float x, float y, float z) { return ship.transform.TransformPoint(new Vector3(x, y, z)); }
            yield return View("deck", On(1.6f, 3.9f, -5.6f), On(0, 2.9f, 4));
            trade.Choose(Board(2, false), 1);
            Vector3 salt = Board(2, false).transform.position;
            yield return View("salt-pier", salt + new Vector3(3, 2.2f, 9), salt + new Vector3(-1, 0.5f, -14), 1.5f);
            yield return View("salt-island", salt + new Vector3(38, 13, 42), salt + new Vector3(0, 2, -22));
            Vector3 market = Board(1, false).transform.position;
            yield return View("market", market + new Vector3(24, 11, -34), market + new Vector3(0, 3, 14));
            Vector3 light = Board(0, false).transform.position;
            yield return View("lighthouse", light + new Vector3(34, 9, -40), light + new Vector3(0, 7, 22));
            Vector3 reef = SeaReefs.Centres[0];
            yield return View("reef", reef + new Vector3(24, 5, -26), reef + Vector3.up);
            ship.State.Restore(new ShipSnapshot { z = -160, heading = 60, speed = 7, sail = 1, sway = 1, wind = 1, clock = ship.State.Clock, berth = -1 });
            ship.UpdatePresentation(); player.OfflineActor.Respawn(new Vector3(0, 2.2f, 1.3f)); yield return Keys(5);
            yield return View("under-sail", On(13, 7, -17), On(0, 3, 0));
            yield return View("sail", On(-1.5f, 3.9f, -5), On(0, 9, 3));
            yield return View("into-sun", On(2.6f, 4.2f, 2), On(2.6f, 4.2f, 2) + new Vector3(51, 4, -73));
            Weather(storm, state => { state.fogStartsAt = StormVoyage.Never; state.startsAt = ship.State.Clock - StormVoyage.Warning - 5; return state; }); yield return Keys(3);
            yield return View("storm", On(1.6f, 4.1f, -5.6f), On(-3, 3.2f, 8));
            Weather(storm, state => { state.startsAt = StormVoyage.Never; state.fogStartsAt = ship.State.Clock - StormVoyage.FogRise; return state; }); yield return Keys(1);
            yield return View("fog", On(1.6f, 4.1f, -5.6f), On(0, 3.2f, 8));
            Finish("PASS: gallery\n" + systemResults);
        }
    }
}
#endif
