using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    // Rocks on the straight lines between ports. Fixed places: a crew can learn them, and
    // every peer builds the same ones. Buoys carry a bell that is heard before the rocks are
    // seen in fog.
    public sealed class SeaReefs : MonoBehaviour
    {
        public const float Radius = 16;
        public static readonly Vector3[] Centres = { new Vector3(115, 0, 14), new Vector3(470, 0, -110), new Vector3(300, 0, -137) };
        private static readonly Vector4[] Rocks = { // x, z, radius, height above the seabed line
            new Vector4(0, 0, 5, 7), new Vector4(8, 5, 3.6f, 5.2f), new Vector4(-7, 7, 4, 4.6f), new Vector4(4, -9, 3.2f, 4.4f), new Vector4(-6, -6, 2.6f, 3.6f) };
        private readonly List<Object> owned = new List<Object>();
        private readonly List<Transform> buoys = new List<Transform>();
        private ShipController ship;

        public static SeaReefs Install(Transform world, ShipController ship, Material material)
        {
            var reefs = new GameObject("Reefs").AddComponent<SeaReefs>();
            reefs.transform.SetParent(world, false); reefs.ship = ship; reefs.Build(material);
            ship.AddShore(reefs.transform);
            return reefs;
        }

        // Distance from the point to the nearest reef centre.
        public static float Nearest(Vector3 from)
        {
            float best = float.MaxValue;
            foreach (var centre in Centres) best = Mathf.Min(best, VoyageGuide.Distance(from, centre));
            return best;
        }

        private void Build(Material material)
        {
            var bell = Bell(); owned.Add(bell);
            for (int c = 0; c < Centres.Length; c++)
            {
                for (int i = 0; i < Rocks.Length; i++)
                {
                    var rock = Rocks[i]; var mesh = LowPoly.Spire("Reef rock", rock.z, rock.w, 8, 0.5f, 31 + c * 10 + i); owned.Add(mesh);
                    LowPoly.Place(mesh, transform, Centres[c] + new Vector3(rock.x, -2, rock.y), c * 70 + i * 40, material,
                        i % 2 == 0 ? new Color(0.27f, 0.3f, 0.3f) : new Color(0.35f, 0.37f, 0.34f), true);
                }
                foreach (int side in new[] { -1, 1 })
                {
                    var buoy = new GameObject("Bell buoy").transform; buoy.SetParent(transform, false);
                    buoy.localPosition = Centres[c] + new Vector3(side * 19, 0, side * -4); buoys.Add(buoy);
                    ShipPhysicsSetup.MakeBox("Buoy float", buoy, new Vector3(0, 0.1f, 0), new Vector3(1.5f, 0.9f, 1.5f), material, new Color(0.78f, 0.16f, 0.1f), false);
                    ShipPhysicsSetup.MakeBox("Buoy mast", buoy, new Vector3(0, 1.6f, 0), new Vector3(0.25f, 2.4f, 0.25f), material, new Color(0.9f, 0.88f, 0.8f), false);
                    ShipPhysicsSetup.MakeBox("Buoy top", buoy, new Vector3(0, 3, 0), new Vector3(0.9f, 0.6f, 0.9f), material, new Color(0.78f, 0.16f, 0.1f), false);
                    var voice = buoy.gameObject.AddComponent<AudioSource>();
                    voice.clip = bell; voice.loop = true; voice.spatialBlend = 1; voice.rolloffMode = AudioRolloffMode.Linear;
                    voice.minDistance = 8; voice.maxDistance = 130; voice.volume = 0.5f; voice.PlayDelayed(side > 0 ? 1.7f : 0);
                }
            }
        }

        private void Update()
        {
            if (ship == null || ship.State == null) return;
            foreach (var buoy in buoys)
            {
                Vector3 place = buoy.localPosition; float time = (float)ship.State.Clock;
                place.y = (float)ShipSimulation.WaveHeight(place.x, place.z, time, ship.VisibleSea); buoy.localPosition = place;
                buoy.localRotation = Quaternion.Euler(Mathf.Sin(time * 1.1f + place.x) * 9, 0, Mathf.Cos(time * 0.9f + place.z) * 9);
            }
        }

        private static AudioClip Bell()
        {
            const int rate = 22050; var samples = new float[rate * 4];
            float[] tones = { 520, 1040, 1435, 2090 }, gains = { 0.5f, 0.25f, 0.16f, 0.09f };
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate, value = 0;
                for (int n = 0; n < tones.Length; n++) value += Mathf.Sin(t * tones[n] * Mathf.PI * 2) * gains[n] * Mathf.Exp(-t * (1.6f + n));
                samples[i] = value * Mathf.Clamp01(t * 400) * Mathf.Clamp01((4 - t) * 4);
            }
            var clip = AudioClip.Create("Reef bell", samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }

        private void OnDestroy() { foreach (var item in owned) if (item != null) Destroy(item); }
    }
}
