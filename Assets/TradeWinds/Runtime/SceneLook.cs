using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TradeWinds
{
    // Light, colour and surface detail. Nothing here is read by the simulation.
    public sealed class SceneLook : MonoBehaviour
    {
        private static Material spray;
        private readonly List<Object> owned = new List<Object>();
        private readonly Dictionary<string, Material> surfaces = new Dictionary<string, Material>();
        private readonly List<ScriptableRendererFeature> features = new List<ScriptableRendererFeature>();
        private UniversalRenderPipelineAsset pipeline;
        private ShipController ship;
        private Shader timber;
        private Bloom bloom;
        private Vector3 lastPlace;
        private float lastHeading, speed, turning;
        private bool depth;

        // Soft round drops, shared by splashes, rain and leaks.
        public static Material Spray { get { return spray != null ? spray : Resources.Load<Material>("Splash"); } }

        // Runs before the weather, which remembers these values as its clear sky.
        public void Prepare(ShipController controller, Camera view, Transform ocean)
        {
            ship = controller; timber = Resources.Load<Shader>("ShipWood");
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.63f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.53f, 0.53f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.29f, 0.27f);
            if (RenderSettings.sun != null) { RenderSettings.sun.intensity = 2.1f; RenderSettings.sun.shadows = LightShadows.Soft; RenderSettings.sun.shadowStrength = 0.92f; }
            if (RenderSettings.skybox != null)
            {
                var sky = new Material(RenderSettings.skybox); owned.Add(sky);
                sky.SetColor("_SkyTop", new Color(0.09f, 0.32f, 0.62f)); RenderSettings.skybox = sky;
            }
            if (ocean != null)
            {
                var sea = ocean.GetComponent<Renderer>().material; owned.Add(sea);
                sea.SetColor("_DeepColor", new Color(0.012f, 0.15f, 0.22f)); sea.SetColor("_CrestColor", new Color(0.09f, 0.42f, 0.44f)); sea.SetFloat("_Opacity", 0.74f);
            }
            BuildSpray();

            var volume = new GameObject("Colour grading").AddComponent<Volume>(); volume.transform.SetParent(transform, false); volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); owned.Add(profile); volume.sharedProfile = profile;
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.12f); color.contrast.Override(9); color.saturation.Override(3);
            profile.Add<WhiteBalance>().temperature.Override(4);
            bloom = profile.Add<Bloom>(); bloom.threshold.Override(1.05f); bloom.intensity.Override(0.32f); bloom.scatter.Override(0.62f);
            var vignette = profile.Add<Vignette>(); vignette.intensity.Override(0.16f); vignette.smoothness.Override(0.6f);
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null)
            {
                depth = pipeline.supportsCameraDepthTexture;
                foreach (var data in pipeline.rendererDataList)
                    if (data != null) foreach (var feature in data.rendererFeatures) if (feature != null && feature.isActive) features.Add(feature);
            }
            SetDetail(true); lastPlace = ship.transform.position; lastHeading = ship.transform.eulerAngles.y;
        }

        // The low setting drops everything that needs a second look at the scene.
        public void SetDetail(bool full)
        {
            foreach (var feature in features) if (feature != null) feature.SetActive(full);
            if (pipeline != null) pipeline.supportsCameraDepthTexture = full && depth;
            if (bloom != null) bloom.active = full;
            Shader.SetGlobalFloat("_SeaDetail", full && depth ? 1 : 0);
        }

        // Wood and canvas for the ship, the piers and every crate.
        public void Dress(PickableItem[] cargo)
        {
            if (timber == null) { Debug.LogError("The timber shader is missing."); return; }
            foreach (var renderer in transform.GetComponentsInChildren<MeshRenderer>(true)) Dress(renderer);
            foreach (var item in cargo)
                foreach (var renderer in item.GetComponentsInChildren<MeshRenderer>(true)) Dress(renderer);
        }

        // Paints of the ship's own woodwork. Baked materials are named after their files, so colour identifies them.
        private static readonly Color[] Timbers = { new Color(0.33f, 0.21f, 0.12f), new Color(0.57f, 0.41f, 0.24f), new Color(0.62f, 0.46f, 0.29f) };
        private static bool Same(Color a, Color b) { return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f; }

        private void Dress(MeshRenderer renderer)
        {
            if (renderer.sharedMaterial == null) return;
            string part = renderer.name; Color paint = renderer.sharedMaterial.HasProperty("_BaseColor") ? renderer.sharedMaterial.GetColor("_BaseColor") : Color.clear;
            bool crate = renderer.GetComponentInParent<PickableItem>() != null && renderer.GetComponent<Collider>() != null;
            if (crate) Use(renderer, "crate", 0.6f, 0.19f, 0.1f);
            else if (part == "Secured cargo") Use(renderer, "chest", 0.6f, 0.26f, 0.12f);
            else if (part == "Deck") Use(renderer, "deck", 0.6f, 0.65f, 0, 1, 0.45f); // Lines up with the plank joints already laid on it.
            else if (part.StartsWith("Bulwark") || part.StartsWith("Stern rail") || part == "Bow rail") Use(renderer, "bulwark", 0.55f, 0.25f, 0, 0, 0.25f, new Color(0.11f, 0.29f, 0.31f));
            else if (part.StartsWith("Gunwale")) Use(renderer, "rail", 0.6f, 0, 0, 3, 0, new Color(0.5f, 0.31f, 0.16f));
            else if (part == "Hull") Use(renderer, "hull", 0.5f, 0.34f, 0, 3, 0, new Color(0.08f, 0.23f, 0.25f));
            else if (part == "Billowing sail") Use(renderer, "sail", 0, 0, 0, 0, 0, null, 1);
            else if (renderer.transform.IsChildOf(ship.transform) && System.Array.Exists(Timbers, value => Same(value, paint))) Use(renderer, "timber " + paint, 0.65f, 0, 0);
            else if (part == "Salt pier" || part == "Landing pier" || part == "Starter landing pier" || part == "Gangway plank") Use(renderer, "pier", 0.7f, 0.42f, 0, 1);
            else if (part == "Pier pile" || part == "Pier post" || part == "Ladder rung" || part == "Ladder rail" || part == "Boarding gap sill" || part == "Berth flagpole" || part == "Board post") Use(renderer, "post", 0.7f, 0, 0);
            else if (part == "Board panel" || part == "House door" || part == "Gear box" || part == "Pump body") Use(renderer, "panel", 0.6f, 0.24f, 0);
        }

        private void Use(MeshRenderer renderer, string key, float grain, float plank, float frame, int axis = 0, float offset = 0, Color? tint = null, float cloth = 0)
        {
            Material source = renderer.sharedMaterial;
            if (!surfaces.TryGetValue(key, out Material surface))
            {
                surface = new Material(timber) { name = "Look: " + key }; owned.Add(surface); surfaces.Add(key, surface);
                surface.SetColor("_BaseColor", tint ?? (source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white));
                surface.SetFloat("_Grain", grain); surface.SetFloat("_Plank", plank); surface.SetFloat("_Frame", frame);
                surface.SetFloat("_Axis", axis); surface.SetFloat("_PlankOffset", offset); surface.SetFloat("_Cloth", cloth); surface.SetFloat("_Cull", cloth > 0 ? 0 : 2);
            }
            renderer.sharedMaterial = surface; // Colours set per object stay in their property blocks.
        }

        private void BuildSpray()
        {
            const int size = 32;
            var dot = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Soft drop", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x - (size - 1) / 2f, y - (size - 1) / 2f).magnitude / (size / 2f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(1, 0, r)));
                }
            dot.SetPixels32(pixels); dot.Apply();
            var shader = Resources.Load<Shader>("SprayDrop");
            if (shader == null) return;
            spray = new Material(shader) { name = "Spray" }; spray.SetTexture("_BaseMap", dot); spray.SetColor("_BaseColor", new Color(0.86f, 0.94f, 0.96f, 0.85f)); owned.Add(spray);
        }

        private void LateUpdate()
        {
            if (ship == null || Time.deltaTime <= 0) return;
            // Measured from the visible ship: clients have no simulation of their own.
            Vector3 place = ship.transform.position, moved = place - lastPlace; moved.y = 0; float heading = ship.transform.eulerAngles.y;
            float ahead = Vector3.Dot(moved, ship.transform.forward) / Time.deltaTime, rate = Mathf.DeltaAngle(lastHeading, heading) * Mathf.Deg2Rad / Time.deltaTime;
            lastPlace = place; lastHeading = heading;
            if (moved.magnitude > 10) return; // Placed elsewhere, not sailed.
            float blend = 1 - Mathf.Exp(-Time.deltaTime * 2);
            speed = Mathf.Lerp(speed, Mathf.Max(0, ahead), blend); turning = Mathf.Lerp(turning, rate, blend);
            float angle = heading * Mathf.Deg2Rad;
            Shader.SetGlobalVector("_WakePose", new Vector4(place.x, place.z, Mathf.Sin(angle), Mathf.Cos(angle)));
            Shader.SetGlobalVector("_WakeMotion", new Vector4(speed, Mathf.Clamp(turning / Mathf.Max(speed, 1), -0.05f, 0.05f), 0, 0));
        }

        private void OnDestroy()
        {
            SetDetail(true); Shader.SetGlobalVector("_WakeMotion", Vector4.zero); spray = null;
            foreach (var item in owned) if (item != null) Destroy(item);
        }
    }
}
