using System;
using UnityEngine;

namespace TradeWinds
{
    // Runs the weather and breakdowns on the simulating side and shows it on every peer.
    [DefaultExecutionOrder(-110)] // Speed limits apply to the same ship step.
    public sealed class StormManager : MonoBehaviour
    {
        public const float StormSea = 1.8f;
        private static readonly Vector3[] LeakPositions = {
            new Vector3(-2.88f, 2.5f, -5.95f), new Vector3(2.88f, 2.5f, -5.95f),
            new Vector3(-2.88f, 2.5f, -1.2f), new Vector3(2.88f, 2.5f, -1.2f) };
        public StormVoyage State { get; private set; }
        public float Level { get { return (float)State.Level(Clock); } }
        public double Clock { get { return ship.State.Clock; } }
        private ShipController ship;
        private TradeManager trade;
        private Camera view;
        private PickableItem[] items, originals;
        private readonly GameObject[] leaks = new GameObject[StormVoyage.LeakCount];
        private Transform pumpHandle, steeringGear;
        private ParticleSystem rain;
        private AudioSource wind;
        private AudioClip windClip;
        private Color fogColor, ambientSky, ambientEquator, ambientGround;
        private float fogStart, fogEnd, sunIntensity;

        public void Initialize(ShipController owner, TradeManager tradeManager, PickableItem[] cargo, Camera camera, Material material)
        {
            ship = owner; trade = tradeManager; items = cargo; originals = (PickableItem[])cargo.Clone(); view = camera;
            State = new StormVoyage(Environment.TickCount);
            foreach (var item in originals) item.Slammed += Slammed;
            fogColor = RenderSettings.fogColor; fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance;
            ambientSky = RenderSettings.ambientSkyColor; ambientEquator = RenderSettings.ambientEquatorColor; ambientGround = RenderSettings.ambientGroundColor;
            if (RenderSettings.sun != null) sunIntensity = RenderSettings.sun.intensity;
            BuildPump(material); BuildSteeringGear(material);
            ship.Ran += Ran; trade.Exploded += Exploded;
            var particles = SceneLook.Spray;
            for (int i = 0; i < leaks.Length; i++) leaks[i] = BuildLeak(i, material, particles);
            BuildRain(particles); BuildWind();
        }

        public void ResetStorm() { State.Reset(); }

        public void Work(ShipStation station, float dt)
        {
            if (station.Leak == ShipStation.Pump) State.Pump(dt, Clock);
            else if (station.Leak == ShipStation.Rudder) State.RepairRudder(dt);
            else State.Repair(station.Leak, dt);
        }

        public int UnlashedCrates()
        {
            int count = 0;
            foreach (var item in items)
                if (item != null && item.State == CargoState.Loose && ship.OnDeck(item.transform.position)) count++;
            return count;
        }

        private void FixedUpdate()
        {
            if (ship == null || ship.State == null) return;
            if (!ship.Paused) // Clients keep the ship paused and receive snapshots instead.
            {
                State.HullFactor = trade.State.HullFactor; State.PumpFactor = trade.State.PumpFactor;
                int contract = trade.State.Active == null ? -1 : trade.State.Serial;
                if (State.Step(Time.fixedDeltaTime, Clock, ship.State.Sail, ship.State.Mooring == MooringPhase.None, contract)) WashCrateOverboard();
                for (int i = 0; i < TradeVoyage.MaxCrates; i++)
                    if (trade.Crate(i) != null && ship.OnDeck(trade.Crate(i).transform.position)) trade.State.Soak(i, State.Water, Time.fixedDeltaTime);
                ship.State.SteeringFactor = State.SteeringFactor;
                ship.State.SpeedFactor = State.SpeedFactor(Clock) * trade.State.SailFactor;
            }
            ship.StormSea = Mathf.Max(ship.SeaStrength, Mathf.Lerp(ship.SeaStrength, StormSea, Level));
        }

        private void WashCrateOverboard()
        {
            for (int i = TradeVoyage.MaxCrates - 1; i >= 0; i--)
            {
                var item = trade.Crate(i);
                if (item == null || (item.State != CargoState.Loose && item.State != CargoState.Secured) || !ship.OnDeck(item.transform.position)) continue;
                item.WashOverboard(i % 2 == 0 ? 1 : -1);
                return;
            }
        }

        private void Ran(Collider obstacle, double speed) { if (obstacle != null && obstacle.GetComponentInParent<SeaReefs>() != null) State.Strike(speed, Clock); }
        private void Exploded(PickableItem item) { if (ship.OnDeck(item.transform.position)) State.Blast(Clock); }
        private void Slammed(PickableItem item, float speed) { State.Slam(item.Weight, speed, Clock); }

        private void Update()
        {
            if (ship == null || ship.State == null) return;
            float level = Level;
            float fog = (float)State.Fog(Clock);
            Shader.SetGlobalFloat("_StormLevel", level); Shader.SetGlobalFloat("_FogLevel", fog);
            RenderSettings.fogColor = Color.Lerp(fogColor, new Color(0.3f, 0.36f, 0.39f), level);
            float sight = DeckPlayer.SightOf(view);
            RenderSettings.fogStartDistance = Mathf.Lerp(Mathf.Lerp(fogStart, 35, level), 6, fog) * sight;
            RenderSettings.fogEndDistance = Mathf.Lerp(Mathf.Lerp(fogEnd, 190, level), 80, fog) * sight; // Harbours stay visible from mid-channel.
            float dim = Mathf.Lerp(1, 0.55f, level);
            RenderSettings.ambientSkyColor = ambientSky * dim; RenderSettings.ambientEquatorColor = ambientEquator * dim; RenderSettings.ambientGroundColor = ambientGround * dim;
            if (RenderSettings.sun != null) RenderSettings.sun.intensity = sunIntensity * Mathf.Lerp(1, 0.25f, level) * Mathf.Lerp(1, 0.45f, fog);
            for (int i = 0; i < leaks.Length; i++)
            {
                bool open = State.Leak(i) > 0;
                if (leaks[i].activeSelf != open) leaks[i].SetActive(open);
            }
            pumpHandle.localRotation = Quaternion.Euler(State.Pumping(Clock) ? Mathf.Sin(Time.time * 9) * 25 : -20, 0, 0);
            // A jammed rudder shows: the gear leans over and jerks.
            steeringGear.localRotation = State.Rudder > 0 ? Quaternion.Euler(0, 0, 24 + Mathf.Sin(Time.time * 13) * 4) : Quaternion.identity;
            wind.volume = level * 0.5f;
            var emission = rain.emission; emission.rateOverTime = level * 900;
        }

        private void LateUpdate()
        {
            if (view != null && rain != null) rain.transform.position = view.transform.position + Vector3.up * 9;
        }

        private void BuildPump(Material material)
        {
            var pump = new GameObject("Bilge pump").transform;
            pump.SetParent(ship.transform, false); pump.localPosition = new Vector3(-2.3f, 2.13f, -3.6f);
            ShipPhysicsSetup.MakeBox("Pump body", pump, new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.9f, 0.45f), material, new Color(0.76f, 0.52f, 0.22f), true);
            ShipPhysicsSetup.MakeBox("Pump spout", pump, new Vector3(-0.35f, 0.75f, 0), new Vector3(0.4f, 0.14f, 0.14f), material, new Color(0.3f, 0.3f, 0.32f), false);
            pumpHandle = new GameObject("Pump handle").transform;
            pumpHandle.SetParent(pump, false); pumpHandle.localPosition = new Vector3(0, 0.95f, 0);
            ShipPhysicsSetup.MakeBox("Pump lever", pumpHandle, new Vector3(0, 0.05f, 0.25f), new Vector3(0.08f, 0.08f, 0.9f), material, new Color(0.33f, 0.21f, 0.12f), false);
            pump.gameObject.AddComponent<ShipStation>().Configure(this, ShipStation.Pump);
        }

        private void BuildSteeringGear(Material material)
        {
            var station = new GameObject("Steering gear").transform;
            station.SetParent(ship.transform, false); station.localPosition = new Vector3(1.75f, 2.13f, -6.95f);
            ShipPhysicsSetup.MakeBox("Gear box", station, new Vector3(0, 0.3f, 0), new Vector3(0.7f, 0.6f, 0.55f), material, new Color(0.33f, 0.21f, 0.12f), true);
            steeringGear = new GameObject("Steering lever").transform; steeringGear.SetParent(station, false); steeringGear.localPosition = new Vector3(0, 0.6f, 0);
            ShipPhysicsSetup.MakeBox("Steering post", steeringGear, new Vector3(0, 0.3f, 0), new Vector3(0.12f, 0.6f, 0.12f), material, new Color(0.76f, 0.52f, 0.22f), false);
            ShipPhysicsSetup.MakeBox("Steering cross", steeringGear, new Vector3(0, 0.55f, 0), new Vector3(0.7f, 0.1f, 0.1f), material, new Color(0.75f, 0.2f, 0.12f), false);
            station.gameObject.AddComponent<ShipStation>().Configure(this, ShipStation.Rudder);
        }

        private GameObject BuildLeak(int index, Material material, Material water)
        {
            var leak = new GameObject("Leak " + index);
            leak.transform.SetParent(ship.transform, false); leak.transform.localPosition = LeakPositions[index];
            float inward = LeakPositions[index].x < 0 ? 1 : -1;
            leak.layer = 0;
            var box = leak.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(0.35f, 0.9f, 1);
            ShipPhysicsSetup.MakeBox("Broken plank", leak.transform, new Vector3(0, 0, 0), new Vector3(0.1f, 0.5f, 0.8f), material, new Color(0.05f, 0.09f, 0.1f), false);
            ShipPhysicsSetup.MakeBox("Splinter", leak.transform, new Vector3(inward * 0.1f, 0.12f, 0.1f), new Vector3(0.08f, 0.12f, 0.7f), material, new Color(0.57f, 0.41f, 0.24f), false).transform.localRotation = Quaternion.Euler(18, inward * 14, 0);
            var jet = NewParticles("Water jet", leak.transform, water, 90);
            jet.transform.localPosition = new Vector3(inward * 0.1f, 0, 0);
            jet.transform.localRotation = Quaternion.LookRotation(new Vector3(inward, 0.5f, 0));
            var main = jet.main; main.startSpeed = new ParticleSystem.MinMaxCurve(2, 3.2f); main.startLifetime = 0.6f; main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f); main.gravityModifier = 1;
            var shape = jet.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 14; shape.radius = 0.12f;
            var emission = jet.emission; emission.rateOverTime = 90;
            leak.AddComponent<ShipStation>().Configure(this, index);
            leak.SetActive(false);
            return leak;
        }

        private void BuildRain(Material water)
        {
            rain = NewParticles("Rain", transform, water, 1100);
            var main = rain.main; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 16; main.startLifetime = 1.1f; main.startSize = 0.028f; main.startColor = new Color(0.85f, 0.92f, 0.97f, 0.7f);
            var shape = rain.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(26, 26, 1);
            rain.transform.rotation = Quaternion.Euler(80, 30, 0); // The box emits along its forward axis: slanted rain.
            var emission = rain.emission; emission.rateOverTime = 0;
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.lengthScale = 1; renderer.velocityScale = 0.035f;
        }

        private static ParticleSystem NewParticles(string title, Transform parent, Material material, int limit)
        {
            var particles = new GameObject(title).AddComponent<ParticleSystem>();
            particles.transform.SetParent(parent, false);
            var main = particles.main; main.maxParticles = limit; main.loop = true; main.playOnAwake = true;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return particles;
        }

        private void BuildWind()
        {
            const int rate = 22050, length = rate * 6, blend = rate;
            var raw = new float[length + blend]; var random = new System.Random(19); float low = 0, lower = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                low = Mathf.Lerp(low, (float)random.NextDouble() * 2 - 1, 0.09f); lower = Mathf.Lerp(lower, low, 0.25f);
                raw[i] = lower * 3;
            }
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                // Cross-fade the tail into the start so the loop has no click.
                float value = i < blend ? Mathf.Lerp(raw[length + i], raw[i], i / (float)blend) : raw[i];
                samples[i] = Mathf.Clamp(value * (0.7f + 0.3f * Mathf.Sin(i * Mathf.PI * 4 / length)), -1, 1);
            }
            windClip = AudioClip.Create("Storm wind", length, 1, rate, false); windClip.SetData(samples, 0);
            wind = gameObject.AddComponent<AudioSource>();
            wind.clip = windClip; wind.loop = true; wind.spatialBlend = 0; wind.volume = 0; wind.Play();
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat("_StormLevel", 0); Shader.SetGlobalFloat("_FogLevel", 0);
            if (ship != null) ship.Ran -= Ran;
            if (trade != null) trade.Exploded -= Exploded;
            if (originals != null) foreach (var item in originals) if (item != null) item.Slammed -= Slammed;
            Destroy(windClip);
        }
    }
}
