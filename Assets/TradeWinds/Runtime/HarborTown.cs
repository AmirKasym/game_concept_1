using System.Collections.Generic;
using UnityEngine;
using B = TradeWinds.SceneryBuilder;

namespace TradeWinds
{
    // The market harbour, built at start: quay, market road, square with a fountain and the upper street.
    // Coordinates are local to the island root. Docks, the spur and the water around them keep the places
    // of the first model, because berths, boards and cargo are laid out against them.
    public sealed class HarborTown : MonoBehaviour
    {
        public const float Quay = 1.4f, Square = 4, Street = 7, DockTop = 1.35f;
        private static readonly B.Finish Cream = new B.Finish("plaster cream", 0.93f, 0.85f, 0.67f), Ochre = new B.Finish("plaster ochre", 0.87f, 0.66f, 0.4f), Blue = new B.Finish("plaster blue", 0.62f, 0.75f, 0.78f),
            Rose = new B.Finish("plaster rose", 0.85f, 0.6f, 0.5f), Tiles = new B.Finish("tiles red", 0.68f, 0.31f, 0.2f, 2), Slate = new B.Finish("tiles slate", 0.32f, 0.38f, 0.43f, 2), Brown = new B.Finish("tiles brown", 0.47f, 0.3f, 0.2f, 2),
            Red = new B.Finish("paint red", 0.74f, 0.22f, 0.17f), Green = new B.Finish("paint green", 0.24f, 0.47f, 0.34f), Navy = new B.Finish("paint blue", 0.2f, 0.38f, 0.56f), Gold = new B.Finish("paint yellow", 0.9f, 0.68f, 0.26f),
            Cloth = new B.Finish("cloth", 0.93f, 0.89f, 0.78f), Water = new B.Finish("fountain water", 0.25f, 0.58f, 0.66f, 7);
        private readonly List<Object> owned = new List<Object>();
        private B make;

        public static HarborTown Install(Transform root)
        {
            foreach (var old in root.GetComponentsInChildren<Transform>())
            {
                if (old.name.StartsWith("MarketHarbor_Collision")) { old.gameObject.SetActive(false); continue; }
                if (old.GetComponent<MeshFilter>() == null || old.name.StartsWith("COL_")) continue;
                if (old.name == "Ships" || old.name == "Rigging") old.gameObject.AddComponent<MeshCollider>().sharedMesh = old.GetComponent<MeshFilter>().sharedMesh;
                else old.gameObject.SetActive(false);
            }
            var town = new GameObject("Harbour town").AddComponent<HarborTown>(); town.transform.SetParent(root, false);
            town.Build(); return town;
        }

        private static Vector2 P(float x, float z) { return new Vector2(x, z); }

        private void Build()
        {
            var shader = Resources.Load<Shader>("Masonry"); if (shader == null) { Debug.LogError("The masonry shader is missing."); return; }
            make = new B(11);
            Ground(); Terraces(); Docks();
            House(new Vector3(-4.6f, Street, 21.2f), -4, 5.6f, 5, 5.4f, Cream, Tiles, Navy);
            House(new Vector3(2.2f, Street, 21.5f), 1, 5.2f, 5, 4.6f, Rose, Brown, Green);
            House(new Vector3(9.3f, Street, 22), 0, 6.6f, 5.6f, 6.2f, Cream, Slate, Red); BellTower(new Vector3(9.3f, Street, 22), 6.2f + 6.6f * 0.42f);
            House(new Vector3(16.6f, Street, 21.5f), -1, 5.6f, 5, 5, Blue, Tiles, Navy);
            House(new Vector3(23, Street, 20.8f), 5, 5.2f, 4.8f, 5.6f, Ochre, Brown, Green);
            House(new Vector3(0, Square, 10.7f), 0, 6.4f, 5, 3.4f, Ochre, Slate, Red); Sign(new Vector3(2.9f, Square, 8.1f));
            House(new Vector3(18.2f, Square, 10.7f), 0, 6.4f, 5, 3.4f, Blue, Tiles, Navy);
            House(new Vector3(-8.5f, Quay, 3), 90, 9, 4.8f, 3.6f, Cream, Brown, Green, true);
            House(new Vector3(-8.5f, Quay, 17.5f), 90, 5, 4.4f, 3.1f, Rose, Tiles, Navy);
            House(new Vector3(33, Quay, 12.6f), 0, 5, 4.4f, 3.1f, Cream, Slate, Red);
            Fountain(new Vector3(9, Square, -0.8f));
            B.Finish[] cloths = { Red, Navy, Green, Gold };
            Vector3[] stalls = { new Vector3(-2.6f, Quay, -20.6f), new Vector3(3.9f, Quay, -21), new Vector3(14, Quay, -21), new Vector3(21, Quay, -19), new Vector3(-0.4f, Square, -2.8f), new Vector3(-0.4f, Square, 2.6f), new Vector3(18.4f, Square, -3.4f) };
            float[] turns = { 180, 180, 180, 150, -90, -90, 90 };
            for (int i = 0; i < stalls.Length; i++) Stall(stalls[i], turns[i], cloths[i % 4], i);
            foreach (var p in new[] { new Vector3(-10.2f, Quay, -13.4f), new Vector3(5.2f, Quay, -14.6f), new Vector3(12.8f, Quay, -14.6f), new Vector3(24.6f, Quay, -15.6f), new Vector3(28.6f, Quay, -4), new Vector3(-10.9f, Quay, 12.6f), new Vector3(-10.9f, Quay, 21.2f),
                new Vector3(5.6f, Square, -6.6f), new Vector3(12.4f, Square, -6.6f), new Vector3(5.6f, Square, 5.6f), new Vector3(12.4f, Square, 5.6f), new Vector3(5.6f, Street, 15.2f), new Vector3(12.4f, Street, 15.2f), new Vector3(-6.4f, Street, 15.2f), new Vector3(24.6f, Street, 15.2f) }) Lantern(p);
            foreach (var p in new[] { new Vector3(4, Square, -4.6f), new Vector3(14, Square, -4.6f) }) { Planter(p); Palm(p + Vector3.up * 0.45f, 4.6f); }
            foreach (var p in new[] { new Vector3(-7.4f, Quay, -11.5f), new Vector3(-3.6f, Quay, -12.6f), new Vector3(1.6f, Quay, -12), new Vector3(17.2f, Quay, -12.4f), new Vector3(24, Quay, -8.6f), new Vector3(30.8f, Quay, -11.4f), new Vector3(34.2f, Quay, 4.6f),
                new Vector3(34.6f, Quay, 19.5f), new Vector3(-7, Quay, 27), new Vector3(8, Quay, 32), new Vector3(29, Quay, 27.6f), new Vector3(-9.6f, Quay, -20) }) Palm(p, make.Range(5, 6.6f));
            foreach (var p in new[] { new Vector3(3.6f, Quay, -13.2f), new Vector3(14.4f, Quay, -13.2f) }) Bench(p, 180);
            Bench(new Vector3(9, Square, -5.4f), 0); Bench(new Vector3(-2.8f, Street, 14.9f), 180); Bench(new Vector3(20.4f, Street, 14.9f), 180);
            Vector3[] rocks = { new Vector3(27, 0.4f, -21.5f), new Vector3(29.6f, 0.2f, -19.8f), new Vector3(38.8f, 0.4f, -7), new Vector3(40.6f, 0.1f, 5), new Vector3(39.5f, 0.4f, 21.5f), new Vector3(30, 0.3f, 34), new Vector3(28, 0, 35.4f), new Vector3(9, 0.2f, 38), new Vector3(-9, 0.3f, 33.4f), new Vector3(-12.4f, 0.1f, 31) };
            foreach (var p in rocks) make.Blob(B.Rock, p, new Vector3(make.Range(2, 3.6f), make.Range(1.8f, 3), make.Range(2, 3.4f)), 0.16f, true);
            make.Build(transform, "Town", shader, owned);
            Physics.SyncTransforms();
            Plants.Scatter(transform, shader, owned, 5, 230, new Vector2(12, 5), new Vector2(28, 32), hit => hit.collider.name == "Town grass");
        }

        private void Ground()
        {
            make.At(Vector3.zero);
            Vector2[] shore = { P(-13, -19), P(-6, -21.8f), P(2, -23.6f), P(11, -24), P(20, -22.5f), P(28, -17.5f), P(34, -10), P(37, -1), P(38, 9), P(37, 19), P(33, 27), P(26, 32.5f), P(16, 35), P(5, 35), P(-4, 33), P(-11, 28), P(-14.5f, 20), P(-15, 10), P(-14.5f, 0), P(-14, -10) };
            Vector2 middle = P(11, 5);
            Vector2[] Out(float by) { var ring = new Vector2[shore.Length]; for (int i = 0; i < ring.Length; i++) ring[i] = shore[i] + (shore[i] - middle).normalized * by * (1 + 0.18f * Mathf.Sin(i * 2.4f)); return ring; }
            make.Prism(B.Grass, B.Grass, shore, Quay - 0.1f, Quay);
            // A beach all round: whoever falls in can walk ashore.
            make.Slope(B.Sand, shore, Quay - 0.02f, Out(2.4f), 0.45f); make.Slope(B.Sand, Out(2.4f), 0.45f, Out(6), -1); make.Slope(B.Sand, Out(6), -1, Out(13), -6);
            Road(3.4f, P(-12.8f, -16.2f), P(-6, -17.2f), P(9, -17.4f), P(20, -15.6f), P(28.6f, -8.4f), P(31.6f, 2), P(32.6f, 9.6f));
            Road(3, P(-12.8f, -16.4f), P(-12.8f, 21)); Road(5.4f, P(9, -17), P(9, -14.2f)); Road(3.6f, P(31.4f, 2), P(29.2f, 2));
        }

        private void Road(float width, params Vector2[] way)
        {
            const float top = Quay + 0.05f;
            for (int i = 0; i < way.Length; i++)
            {
                var round = new Vector2[10]; for (int k = 0; k < 10; k++) round[k] = way[i] + new Vector2(Mathf.Cos(k * Mathf.PI / 5), Mathf.Sin(k * Mathf.PI / 5)) * width / 2;
                make.Prism(B.Cobble, B.Cobble, round, Quay - 0.05f, top);
                if (i == 0) continue;
                Vector2 along = (way[i] - way[i - 1]).normalized, side = new Vector2(-along.y, along.x) * width / 2;
                make.Prism(B.Cobble, B.Cobble, new[] { way[i - 1] - side, way[i - 1] + side, way[i] + side, way[i] - side }, Quay - 0.05f, top);
            }
        }

        private void Terraces()
        {
            make.Prism(B.Stone, B.Cobble, new[] { P(-5, -3), P(0, -8), P(18, -8), P(23, -3), P(23, 14.1f), P(-5, 14.1f) }, Quay - 0.3f, Square);
            Vector2[] rear = { P(-9, 14), P(27.5f, 14), P(29, 19), P(27, 25.5f), P(20, 28), P(-2, 28), P(-9, 25) };
            make.Prism(B.Stone, B.Cobble, rear, Quay - 0.3f, Street);
            make.Stairs(B.Slab, new Vector3(9, Quay + 0.05f, -14.4f), new Vector3(9, Square, -8), 5);
            make.Stairs(B.Slab, new Vector3(9, Square, 6.8f), new Vector3(9, Street, 14), 5);
            make.Stairs(B.Slab, new Vector3(29.3f, Quay + 0.05f, 2), new Vector3(23, Square, 2), 3.6f);
            Parapet(Square, P(-5, 13.8f), P(-5, -3), P(0, -8), P(6.2f, -8)); Parapet(Square, P(11.8f, -8), P(18, -8), P(23, -3), P(23, -0.1f)); Parapet(Square, P(23, 4.1f), P(23, 13.8f));
            Parapet(Street, P(6.2f, 14), P(-9, 14), P(-9, 25), P(-2, 28), P(20, 28), P(27, 25.5f), P(29, 19), P(27.5f, 14), P(11.8f, 14));
        }

        // A low wall just inside the terrace edge.
        private void Parapet(float ground, params Vector2[] way)
        {
            for (int i = 1; i < way.Length; i++)
            {
                Vector2 a = way[i - 1], b = way[i]; Vector2 middle = (a + b) / 2; float yaw = Mathf.Atan2(b.x - a.x, b.y - a.y) * Mathf.Rad2Deg, length = Vector2.Distance(a, b);
                make.Box(B.Stone, new Vector3(middle.x, ground + 0.36f, middle.y), new Vector3(0.34f, 0.8f, length), true, yaw);
                make.Box(B.Slab, new Vector3(middle.x, ground + 0.81f, middle.y), new Vector3(0.48f, 0.12f, length + 0.1f), true, yaw);
            }
            foreach (var p in way) { make.Box(B.Stone, new Vector3(p.x, ground + 0.5f, p.y), new Vector3(0.6f, 1.1f, 0.6f)); make.Box(B.Slab, new Vector3(p.x, ground + 1.1f, p.y), new Vector3(0.74f, 0.14f, 0.74f)); }
        }

        private void Docks()
        {
            float[,] docks = { { -16, -29 }, { -4, -30 }, { 10, -27 }, { 20, -23 } }; const float start = -13;
            for (int d = 0; d < 4; d++)
            {
                float z = docks[d, 0], end = docks[d, 1], length = start - end;
                make.Box(B.Timber, new Vector3((start + end) / 2, DockTop - 0.3f, z - 1.7f), new Vector3(length, 0.3f, 0.25f)); make.Box(B.Timber, new Vector3((start + end) / 2, DockTop - 0.3f, z + 1.7f), new Vector3(length, 0.3f, 0.25f));
                int count = Mathf.RoundToInt(length / 0.5f); float board = length / count;
                for (int i = 0; i < count; i++) make.Box(B.Planks, new Vector3(end + (i + 0.5f) * board, DockTop - 0.08f, z), new Vector3(board - 0.015f, 0.16f, 4));
                for (float x = end + 0.25f; x < start - 1; x += 4)
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (d == 0 && side < 0 && x > -21.5f && x < -16.5f) continue; // The spur leaves the dock here.
                        make.Beam(B.Timber, new Vector3(x, -3, z + side * 1.9f), new Vector3(x, DockTop + 0.55f, z + side * 1.9f), 0.17f, true, 8); make.Beam(B.Rope, new Vector3(x, DockTop + 0.3f, z + side * 1.9f), new Vector3(x, DockTop + 0.42f, z + side * 1.9f), 0.2f, true, 8);
                    }
            }
            // Ships at anchor block the heads of the docks. This spur reaches open water south of them.
            for (int i = 0; i < 20; i++) make.Box(B.Planks, new Vector3(-19, DockTop - 0.08f, -18.25f - i * 0.5f), new Vector3(3.2f, 0.16f, 0.485f));
            foreach (int side in new[] { -1, 1 })
            {
                make.Box(B.Timber, new Vector3(-19 + side * 1.35f, DockTop - 0.3f, -23), new Vector3(0.25f, 0.3f, 9.9f));
                foreach (float z in new[] { -19.6f, -23.6f, -27.6f }) make.Beam(B.Timber, new Vector3(-19 + side * 1.35f, -3, z), new Vector3(-19 + side * 1.35f, DockTop - 0.1f, z), 0.15f, true, 8);
            }
            Crates(new Vector3(-16.4f, DockTop, -2.9f), Red, Green); Crates(new Vector3(-20.6f, DockTop, -5.2f), Gold, null); Crates(new Vector3(-16.2f, DockTop, 11.1f), Green, Red); Crates(new Vector3(-22.4f, DockTop, 9), Navy, null); Crates(new Vector3(-17, DockTop, 21), Gold, Navy);
            Crates(new Vector3(-10.6f, Quay, -11.2f), Gold, Red); Crates(new Vector3(-9.4f, Quay, 9.6f), Red, Navy); Crates(new Vector3(26.4f, Quay, -13.6f), Green, Gold);
            Barrel(new Vector3(-17.9f, DockTop, -2.8f)); Barrel(new Vector3(-14.1f, DockTop, 11.2f)); Barrel(new Vector3(-20.6f, DockTop, 18.9f)); Barrel(new Vector3(-10.9f, Quay, -9.6f)); Barrel(new Vector3(-9.9f, Quay, -9.3f)); Barrel(new Vector3(-10.9f, Quay, 8.4f));
            // Crane at the head of the second dock, with its load on the hook.
            foreach (float x in new[] { -27.4f, -24.4f }) { make.Beam(B.Timber, new Vector3(x, DockTop, -2.7f), new Vector3(x, 6.8f, -2.7f), 0.18f); make.Beam(B.Timber, new Vector3(x, 5.5f, -2.7f), new Vector3(x + (x < -26 ? 1 : -1), 6.7f, -2.7f), 0.1f); }
            make.Beam(B.Timber, new Vector3(-28.6f, 6.85f, -2.7f), new Vector3(-21, 6.85f, -2.7f), 0.2f); make.Beam(B.Rope, new Vector3(-22, 6.8f, -2.7f), new Vector3(-22, 2.6f, -2.7f), 0.03f, false); make.Box(B.Planks, new Vector3(-22, 2.2f, -2.7f), Vector3.one * 0.85f);
            // Furled sails for the ships at anchor: their yards were bare.
            foreach (var ship in new[] { P(-34, -16), P(-35, -3), P(-31, 11) })
                for (int mast = 0; mast < 2; mast++)
                {
                    float top = mast == 0 ? 9 : 7.6f, z = ship.y + (mast == 0 ? -1.6f : 1.4f);
                    foreach (float part in new[] { 0.5f, 0.73f, 0.92f }) for (int side = -1; side <= 1; side += 2) make.Beam(Cloth, new Vector3(ship.x + side * 0.1f, top * part - 0.12f, z - 0.05f), new Vector3(ship.x + side * 1.85f, top * part - 0.08f, z - 0.05f), 0.17f, true, 6, 0.1f);
                }
        }

        private void Crates(Vector3 foot, B.Finish first, B.Finish second)
        {
            Crate(foot, 1.1f, first, make.Range(-12, 12)); if (second == null) return;
            Crate(foot + new Vector3(0.1f, 1.1f, 0.05f), 0.85f, second, make.Range(-20, 20)); Crate(foot + new Vector3(1.15f, 0, 0.05f), 0.8f, second, make.Range(-9, 9));
        }

        private void Crate(Vector3 foot, float size, B.Finish paint, float yaw)
        {
            make.At(foot, yaw); float h = size / 2, w = 0.11f; make.Box(paint, new Vector3(0, h, 0), Vector3.one * (size - 0.06f));
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 }) { make.Box(B.Timber, new Vector3(x * (h - w / 2), h, z * (h - w / 2)), new Vector3(w, size, w)); }
            foreach (float y in new[] { w / 2, size - w / 2 }) foreach (int side in new[] { -1, 1 }) { make.Box(B.Timber, new Vector3(0, y, side * (h - w / 2)), new Vector3(size - w * 2, w, w)); make.Box(B.Timber, new Vector3(side * (h - w / 2), y, 0), new Vector3(w, w, size - w * 2)); }
            make.At(Vector3.zero);
        }

        private void Barrel(Vector3 foot)
        {
            make.Beam(B.Planks, foot, foot + Vector3.up * 0.5f, 0.33f, true, 10, 0.42f); make.Beam(B.Planks, foot + Vector3.up * 0.5f, foot + Vector3.up, 0.42f, true, 10, 0.33f);
            foreach (float y in new[] { 0.16f, 0.76f }) make.Beam(B.Iron, foot + Vector3.up * y, foot + Vector3.up * (y + 0.08f), 0.4f, true, 10);
        }

        // Front is local -Z. Every wall is finished, since people can walk round every house.
        private void House(Vector3 foot, float yaw, float w, float d, float h, B.Finish wall, B.Finish roof, B.Finish paint, bool store = false)
        {
            make.At(foot, yaw); float peak = h + w * 0.42f;
            make.Extrude(wall, new[] { P(-w / 2, -0.2f), P(w / 2, -0.2f), P(w / 2, h), P(0, peak), P(-w / 2, h) }, -d / 2, d / 2);
            make.Box(B.Stone, new Vector3(0, 0.15f, 0), new Vector3(w + 0.16f, 0.7f, d + 0.16f));
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) make.Box(B.Timber, new Vector3(x * w / 2, (h + 0.5f) / 2, z * d / 2), new Vector3(0.2f, h - 0.5f, 0.2f));
            int floors = h > 4.2f ? 2 : 1; make.Box(B.Timber, new Vector3(0, h, 0), new Vector3(w + 0.12f, 0.18f, d + 0.12f)); if (floors == 2) make.Box(B.Timber, new Vector3(0, 2.75f, 0), new Vector3(w + 0.12f, 0.18f, d + 0.12f));
            foreach (int z in new[] { -1, 1 }) { make.Box(B.Timber, new Vector3(0, (h + peak) / 2 - 0.1f, z * (d / 2 + 0.02f)), new Vector3(0.16f, peak - h - 0.3f, 0.12f)); }
            // Roof slabs meet at the ridge and overhang evenly.
            float slope = Mathf.Atan2(peak - h, w / 2) * Mathf.Rad2Deg, reach = w / 2 / Mathf.Cos(slope * Mathf.Deg2Rad) + 0.5f;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 down = new Vector3(side * Mathf.Cos(slope * Mathf.Deg2Rad), -Mathf.Sin(slope * Mathf.Deg2Rad), 0), up = new Vector3(side * Mathf.Sin(slope * Mathf.Deg2Rad), Mathf.Cos(slope * Mathf.Deg2Rad), 0);
                make.Box(roof, new Vector3(0, peak, 0) + down * (reach / 2) + up * 0.09f, new Vector3(reach, 0.18f, d + 0.9f), true, 0, -side * slope);
                foreach (int z in new[] { -1, 1 }) make.Box(B.Timber, new Vector3(0, peak, z * (d / 2 + 0.44f)) + down * (reach / 2) + up * 0.03f, new Vector3(reach, 0.26f, 0.1f), true, 0, -side * slope);
            }
            make.Box(B.Timber, new Vector3(0, peak + 0.2f, 0), new Vector3(0.26f, 0.18f, d + 1), true);
            make.Box(B.Stone, new Vector3(w * 0.27f, (h + peak + 0.85f) / 2, d * 0.2f), new Vector3(0.7f, peak + 0.85f - h, 0.7f)); make.Box(B.Slab, new Vector3(w * 0.27f, peak + 0.9f, d * 0.2f), new Vector3(0.88f, 0.14f, 0.88f));

            float door = store ? 0 : -w * 0.22f, wide = store ? 2.4f : 1.1f, front = -d / 2;
            make.Box(paint, new Vector3(door, 1.12f, front - 0.06f), new Vector3(wide, 2.2f, 0.14f)); make.Box(B.Slab, new Vector3(door, 0.02f, front - 0.42f), new Vector3(wide + 0.5f, 0.24f, 0.8f));
            foreach (int side in new[] { -1, 1 }) make.Box(B.Timber, new Vector3(door + side * (wide / 2 + 0.08f), 1.15f, front - 0.08f), new Vector3(0.16f, 2.3f, 0.22f));
            make.Box(B.Timber, new Vector3(door, 2.32f, front - 0.08f), new Vector3(wide + 0.44f, 0.18f, 0.24f)); make.Box(B.Iron, new Vector3(door + wide * 0.36f, 1.05f, front - 0.16f), new Vector3(0.07f, 0.16f, 0.08f), false);
            if (store) make.Box(B.Timber, new Vector3(door, 1.1f, front - 0.14f), new Vector3(0.08f, 2.1f, 0.06f), false);
            make.Box(roof, new Vector3(door, 2.62f, front - 0.42f), new Vector3(wide + 0.8f, 0.09f, 0.9f), true, 0, 0, -16);
            for (int floor = 0; floor < floors; floor++)
            {
                float y = floor == 0 ? 1.62f : 3.95f; if (y + 0.6f > h) continue;
                for (int side = 0; side < 4; side++)
                {
                    float across = side % 2 == 0 ? w : d, away = side % 2 == 0 ? d / 2 : w / 2; int count = across > 5.4f && floor == 1 ? 3 : 2;
                    for (int i = 0; i < count; i++)
                    {
                        float x = (i - (count - 1) / 2f) * across * (count == 3 ? 0.31f : 0.46f); if (side == 0 && floor == 0 && Mathf.Abs(x - door) < wide / 2 + 0.75f) continue;
                        Window(foot, yaw + side * 90, x, y, away, paint, side == 0);
                    }
                }
                make.At(foot, yaw);
            }
            make.At(Vector3.zero);
        }

        private void Window(Vector3 foot, float yaw, float x, float y, float away, B.Finish paint, bool flowers)
        {
            make.At(foot, yaw); float z = -away;
            make.Box(B.Timber, new Vector3(x, y, z - 0.03f), new Vector3(0.96f, 1.16f, 0.1f)); make.Box(B.Glass, new Vector3(x, y, z - 0.05f), new Vector3(0.76f, 0.96f, 0.1f));
            make.Box(B.Timber, new Vector3(x, y, z - 0.09f), new Vector3(0.07f, 0.96f, 0.06f), false); make.Box(B.Timber, new Vector3(x, y, z - 0.09f), new Vector3(0.76f, 0.07f, 0.06f), false);
            foreach (int side in new[] { -1, 1 }) make.Box(paint, new Vector3(x + side * 0.68f, y, z - 0.05f), new Vector3(0.4f, 1.1f, 0.08f));
            make.Box(B.Slab, new Vector3(x, y - 0.62f, z - 0.12f), new Vector3(1.1f, 0.1f, 0.28f));
            if (!flowers) return;
            make.Box(B.Planks, new Vector3(x, y - 0.46f, z - 0.22f), new Vector3(0.9f, 0.2f, 0.22f));
            for (int i = 0; i < 4; i++) make.Blob(i % 2 == 0 ? B.LeafLight : paint == Red ? Gold : Red, new Vector3(x - 0.33f + i * 0.22f, y - 0.3f, z - 0.24f), Vector3.one * 0.24f, 0.2f, false);
        }

        private void BellTower(Vector3 foot, float ridge)
        {
            make.At(foot + new Vector3(0, ridge, -1.2f)); make.Box(Cream, new Vector3(0, 0.5f, 0), new Vector3(1.9f, 2.2f, 1.9f)); make.Box(B.Timber, new Vector3(0, 1.6f, 0), new Vector3(2.1f, 0.16f, 2.1f));
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) make.Box(B.Timber, new Vector3(x * 0.8f, 2.4f, z * 0.8f), new Vector3(0.18f, 1.5f, 0.18f));
            make.Beam(Gold, new Vector3(0, 1.95f, 0), new Vector3(0, 2.6f, 0), 0.42f, true, 10, 0.2f); make.Beam(B.Iron, new Vector3(0, 2.55f, 0), new Vector3(0, 3.2f, 0), 0.05f); make.Beam(Slate, new Vector3(0, 3.1f, 0), new Vector3(0, 4.7f, 0), 1.7f, true, 4, 0); make.Beam(B.Iron, new Vector3(0, 4.6f, 0), new Vector3(0, 6.2f, 0), 0.04f); make.Box(Red, new Vector3(0.5f, 5.85f, 0), new Vector3(0.95f, 0.55f, 0.04f));
            make.Beam(Cloth, new Vector3(0, 0.75f, -0.93f), new Vector3(0, 0.75f, -1), 0.62f, true, 12); make.Box(B.Iron, new Vector3(0, 0.92f, -1.01f), new Vector3(0.06f, 0.4f, 0.04f), false); make.Box(B.Iron, new Vector3(0.12f, 0.75f, -1.01f), new Vector3(0.3f, 0.06f, 0.04f), false);
            make.At(Vector3.zero);
        }

        private void Sign(Vector3 place) { make.Beam(B.Iron, place + new Vector3(0, 2.75f, 0.1f), place + new Vector3(0, 2.75f, -1), 0.04f); foreach (float z in new[] { -0.4f, -0.8f }) make.Beam(B.Iron, place + new Vector3(0, 2.74f, z), place + new Vector3(0, 2.6f, z), 0.02f); make.Box(B.Planks, place + new Vector3(0, 2.35f, -0.6f), new Vector3(0.08f, 0.6f, 0.7f)); make.Beam(Gold, place + new Vector3(-0.07f, 2.35f, -0.6f), place + new Vector3(0.07f, 2.35f, -0.6f), 0.2f, true, 8); }

        private void Fountain(Vector3 foot)
        {
            make.At(foot); const int sides = 16; Vector2[] Ring(float r) { var ring = new Vector2[sides]; for (int i = 0; i < sides; i++) ring[i] = new Vector2(Mathf.Cos(i * Mathf.PI * 2 / sides), Mathf.Sin(i * Mathf.PI * 2 / sides)) * r; return ring; }
            make.Prism(B.Slab, B.Slab, Ring(2.7f), -0.05f, 0.14f); var outer = Ring(2.25f); var inner = Ring(1.95f);
            for (int i = 0; i < sides; i++) { int j = (i + 1) % sides; make.Prism(B.Stone, B.Slab, new[] { outer[i], outer[j], inner[j], inner[i] }, 0.1f, 0.68f); }
            make.Prism(Water, Water, Ring(1.98f), 0.1f, 0.52f);
            make.Beam(B.Slab, new Vector3(0, 0.1f, 0), new Vector3(0, 1.7f, 0), 0.42f, true, 8, 0.24f); make.Beam(B.Slab, new Vector3(0, 1.55f, 0), new Vector3(0, 1.85f, 0), 0.4f, true, 12, 1); make.Beam(Water, new Vector3(0, 1.8f, 0), new Vector3(0, 1.87f, 0), 0.88f, true, 12);
            make.Beam(B.Slab, new Vector3(0, 1.8f, 0), new Vector3(0, 2.7f, 0), 0.2f, true, 8, 0.14f); make.Blob(B.Slab, new Vector3(0, 2.85f, 0), Vector3.one * 0.5f, 0.05f, true);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); make.Beam(Water, way * 0.95f + Vector3.up * 1.83f, way * 1.2f + Vector3.up * 0.5f, 0.05f, false, 5, 0.09f); }
            make.At(Vector3.zero);
        }

        private void Stall(Vector3 foot, float yaw, B.Finish cloth, int kind)
        {
            make.At(foot, yaw);
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) make.Box(B.Timber, new Vector3(x * 1.5f, z < 0 ? 1.25f : 1.45f, z * 1.15f), new Vector3(0.13f, z < 0 ? 2.5f : 2.9f, 0.13f));
            // The counter stands on the ground, with a kick board and a shelf of goods.
            make.Box(B.Planks, new Vector3(0, 0.45f, -0.8f), new Vector3(2.8f, 0.9f, 0.7f)); make.Box(B.Timber, new Vector3(0, 0.95f, -0.8f), new Vector3(3, 0.1f, 0.86f)); make.Box(B.Timber, new Vector3(0, 2.5f, -1.15f), new Vector3(3.2f, 0.12f, 0.12f)); make.Box(B.Timber, new Vector3(0, 2.9f, 1.15f), new Vector3(3.2f, 0.12f, 0.12f));
            for (int i = 0; i < 8; i++) { make.Box(i % 2 == 0 ? cloth : Cloth, new Vector3(-1.575f + i * 0.45f, 2.78f, -0.1f), new Vector3(0.45f, 0.06f, 3.05f), true, 0, 0, -9.8f); make.Box(i % 2 == 0 ? cloth : Cloth, new Vector3(-1.575f + i * 0.45f, 2.37f, -1.6f), new Vector3(0.45f, 0.3f, 0.05f), false); }
            B.Finish[] fruit = { Red, Gold, Green, Navy };
            for (int box = 0; box < 3; box++)
            {
                float x = -0.95f + box * 0.95f; make.Box(B.Planks, new Vector3(x, 1.06f, -0.82f), new Vector3(0.8f, 0.14f, 0.58f));
                for (int i = 0; i < 6; i++) make.Blob(fruit[(kind + box) % 4], new Vector3(x - 0.24f + i % 3 * 0.24f, 1.19f, -0.95f + i / 3 * 0.25f), Vector3.one * 0.25f, 0.06f, false);
            }
            Vector3 back = make.Frame.MultiplyPoint3x4(new Vector3(0.9f, 0, 0.75f)); make.At(Vector3.zero); Crate(back, 0.75f, Cloth, yaw + 8);
        }

        private void Lantern(Vector3 foot)
        {
            make.Box(B.Slab, foot + Vector3.up * 0.1f, new Vector3(0.44f, 0.3f, 0.44f)); make.Beam(B.Iron, foot + Vector3.up * 0.2f, foot + Vector3.up * 2.7f, 0.07f, true, 6, 0.05f);
            make.Box(B.Light, foot + Vector3.up * 2.92f, new Vector3(0.26f, 0.38f, 0.26f)); make.Box(B.Iron, foot + Vector3.up * 2.71f, new Vector3(0.36f, 0.06f, 0.36f)); make.Beam(B.Iron, foot + Vector3.up * 3.1f, foot + Vector3.up * 3.34f, 0.3f, true, 4, 0.03f);
        }

        private void Bench(Vector3 foot, float yaw)
        {
            make.At(foot, yaw); make.Box(B.Planks, new Vector3(0, 0.46f, 0), new Vector3(1.8f, 0.09f, 0.5f)); make.Box(B.Planks, new Vector3(0, 0.82f, 0.24f), new Vector3(1.8f, 0.4f, 0.07f));
            foreach (int side in new[] { -1, 1 }) { make.Box(B.Iron, new Vector3(side * 0.7f, 0.21f, 0), new Vector3(0.09f, 0.42f, 0.44f)); make.Box(B.Iron, new Vector3(side * 0.7f, 0.7f, 0.26f), new Vector3(0.09f, 0.6f, 0.08f)); }
            make.At(Vector3.zero);
        }

        private void Planter(Vector3 foot) { make.Box(B.Stone, foot + Vector3.up * 0.25f, new Vector3(1.5f, 0.6f, 1.5f)); make.Box(B.Slab, foot + Vector3.up * 0.54f, new Vector3(1.66f, 0.1f, 1.66f)); make.Box(B.LeafLight, foot + Vector3.up * 0.58f, new Vector3(1.3f, 0.08f, 1.3f)); }
        private void Palm(Vector3 foot, float height) { Plants.Palm(make, foot, height); }
        private void OnDestroy() { foreach (var item in owned) if (item != null) Destroy(item); }
    }
}
