using System;
using System.Collections.Generic;
using UnityEngine;

namespace TradeWinds
{
    // Greenery shared by the islands. Trunks are solid; leaves, bushes and grass can be walked through.
    public static class Plants
    {
        private static readonly SceneryBuilder.Finish Poppy = new SceneryBuilder.Finish("flower red", 0.85f, 0.27f, 0.22f), Daisy = new SceneryBuilder.Finish("flower yellow", 0.96f, 0.8f, 0.32f), Bell = new SceneryBuilder.Finish("flower violet", 0.55f, 0.42f, 0.75f);

        public static void Palm(SceneryBuilder make, Vector3 foot, float height)
        {
            float turn = make.Range(0, Mathf.PI * 2), lean = make.Range(0.5f, 1.3f); var bend = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)); Vector3 last = foot - Vector3.up * 0.2f; const int pieces = 6;
            for (int i = 1; i <= pieces; i++)
            {
                float t = (float)i / pieces; Vector3 next = foot + Vector3.up * height * t + bend * lean * t * t;
                make.Beam(SceneryBuilder.Timber, last, next, Mathf.Lerp(0.25f, 0.15f, t - 1f / pieces), true, 7, Mathf.Lerp(0.22f, 0.13f, t)); last = next;
            }
            for (int i = 0; i < 3; i++) { float a = turn + i * 2.1f; make.Blob(SceneryBuilder.Timber, last + new Vector3(Mathf.Cos(a) * 0.2f, -0.2f, Mathf.Sin(a) * 0.2f), Vector3.one * 0.32f, 0.05f, false); }
            for (int i = 0; i < 9; i++)
            {
                float a = turn + i * Mathf.PI * 2 / 9; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = new Vector3(-way.z, 0, way.x); float length = make.Range(2.3f, 3), droop = make.Range(1.1f, 1.8f); var finish = i % 2 == 0 ? SceneryBuilder.Leaf : SceneryBuilder.LeafLight;
                Vector3 Rib(float t) { return last + way * length * t + Vector3.up * (Mathf.Sin(t * Mathf.PI * 0.8f) * 0.7f - t * t * droop); }
                float[] at = { 0, 0.3f, 0.65f, 1 }, wide = { 0.06f, 0.5f, 0.4f, 0.02f };
                for (int k = 0; k < 3; k++)
                    foreach (int s in new[] { -1, 1 })
                    {
                        Vector3 a0 = Rib(at[k]), a1 = Rib(at[k + 1]), b0 = a0 + side * s * wide[k] - Vector3.up * wide[k] * 0.35f, b1 = a1 + side * s * wide[k + 1] - Vector3.up * wide[k + 1] * 0.35f;
                        make.Blade(finish, a0, a1, b1, b0);
                    }
            }
        }

        // Tufts, flowers and bushes on open ground only: nothing sprouts through a road, a wall or a crate.
        public static void Scatter(Transform root, Shader shader, List<UnityEngine.Object> owned, int seed, int count, Vector2 middle, Vector2 half, Predicate<RaycastHit> soil)
        {
            var make = new SceneryBuilder(seed); SceneryBuilder.Finish[] petals = { Poppy, Daisy, Bell };
            for (int i = 0; i < count; i++)
            {
                Vector3 place = new Vector3(middle.x + make.Range(-half.x, half.x), 60, middle.y + make.Range(-half.y, half.y)); float size = make.Range(0.7f, 1.3f);
                if (!Physics.Raycast(root.TransformPoint(place), Vector3.down, out RaycastHit hit, 80, ~0, QueryTriggerInteraction.Ignore) || !soil(hit) || hit.normal.y < 0.97f || Physics.CheckSphere(hit.point + Vector3.up * 1.05f, 0.95f, ~0, QueryTriggerInteraction.Ignore)) continue;
                Vector3 foot = root.InverseTransformPoint(hit.point);
                if (i % 5 == 0)
                    for (int b = 0; b < 3; b++) make.Blob(b == 1 ? SceneryBuilder.LeafLight : SceneryBuilder.Leaf, foot + new Vector3((b - 1) * 0.45f * size, 0.24f * size, (b % 2) * 0.3f), new Vector3(0.95f, 0.85f, 0.95f) * size * (b == 1 ? 1.15f : 0.85f), 0.14f, false);
                else
                    for (int b = 0; b < 7; b++)
                    {
                        float a = b * 0.9f + size * 9, tall = make.Range(0.22f, 0.46f) * size; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Vector3 low = foot + way * 0.14f, side = new Vector3(-way.z, 0, way.x) * 0.05f, tip = low + way * 0.13f + Vector3.up * tall;
                        make.Blade(b % 2 == 0 ? SceneryBuilder.LeafLight : SceneryBuilder.Leaf, low - side - Vector3.up * 0.02f, low + side - Vector3.up * 0.02f, tip);
                        if (i % 5 == 1 && b % 2 == 0) make.Blob(petals[i / 5 % 3], tip, Vector3.one * 0.13f, 0.1f, false);
                    }
            }
            make.Build(root, "Plants", shader, owned);
        }
    }
}
