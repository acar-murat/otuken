using System;
using System.Linq;
using NUnit.Framework;
using Otuken.Core;
using Otuken.World;

namespace Otuken.Tests
{
    /// <summary>Engine-free map maths: grid parsing, height function, craters, sight lines (SPEC 3.12, 6).</summary>
    public class WorldMathTests
    {
        const float Eps = 1e-3f;

        static MapLayout Layout(string key)
        {
            var m = MapCatalog.Get(key);
            return MapLayout.Parse(m.Grid, m.KutTree);
        }

        static int Walls(MapLayout l, WallKind k) => l.Walls.Count(w => w.Kind == k);
        static int Obs(MapLayout l, params ObstacleKind[] k) => l.Obstacles.Count(o => k.Contains(o.Kind));

        [Test]
        public void Grids_Are56By36()
        {
            foreach (var key in MapCatalog.Keys)
            {
                var g = MapCatalog.Get(key).Grid;
                Assert.AreEqual(36, g.Length, key);
                Assert.IsTrue(g.All(r => r.Length == 56), key);
            }
        }

        [Test]
        public void Otuken_ContentsMatchTheSpecTable()
        {
            var l = Layout("otuken");
            Assert.AreEqual(24, Walls(l, WallKind.Tall));
            Assert.AreEqual(8, Walls(l, WallKind.Low));
            Assert.AreEqual(16, Walls(l, WallKind.Fence));
            Assert.AreEqual(16, Obs(l, ObstacleKind.Rock));
            Assert.AreEqual(12, Obs(l, ObstacleKind.Balbal));
            Assert.AreEqual(40, Obs(l, ObstacleKind.Larch, ObstacleKind.Birch));
            Assert.AreEqual(8, Obs(l, ObstacleKind.RuinedYurt));
            Assert.AreEqual(4, Obs(l, ObstacleKind.Yurt));
            Assert.AreEqual(4, Walls(l, WallKind.Hut));
            Assert.AreEqual(8, Walls(l, WallKind.Cart));
            Assert.AreEqual(12, Walls(l, WallKind.Wagon));
            Assert.AreEqual(20, Walls(l, WallKind.Crates));
            Assert.AreEqual(36, l.Bushes.Count);
            Assert.AreEqual(8, l.Herd.Count(h => !h.Cow));
            Assert.AreEqual(4, l.Herd.Count(h => h.Cow));
            Assert.AreEqual(1, Obs(l, ObstacleKind.KutTree));
        }

        [Test]
        public void OlumAndHerkes_UseOtukenGroundWithoutKutTree()
        {
            foreach (var key in new[] { "olum", "herkes" })
            {
                var m = MapCatalog.Get(key);
                Assert.AreEqual(key, m.Key);
                Assert.AreEqual(7, m.NoiseSeed);
                Assert.IsFalse(m.KutTree);
                Assert.AreEqual(0, Obs(Layout(key), ObstacleKind.KutTree));
            }
            Assert.AreEqual(GameMode.Ffa, MapCatalog.Get("herkes").Mode);
            Assert.AreEqual("otuken", MapCatalog.Get("nowhere").Key);
        }

        [Test]
        public void Orhun_AndErgenekon_WallCounts()
        {
            var o = Layout("orhun");
            Assert.AreEqual(new[] { 12, 8, 4 }, new[] { Walls(o, WallKind.Tall), Walls(o, WallKind.Low), Walls(o, WallKind.Fence) });
            Assert.AreEqual(24, o.Bushes.Count);
            var e = Layout("ergenekon");
            Assert.AreEqual(new[] { 42, 1, 5 }, new[] { Walls(e, WallKind.Tall), Walls(e, WallKind.Low), Walls(e, WallKind.Fence) });
            Assert.AreEqual(79, Obs(e, ObstacleKind.Larch, ObstacleKind.Birch));
            Assert.AreEqual(6, e.Bushes.Count);
        }

        [Test]
        public void Kits_SitWhereTheSpecSays()
        {
            var l = Layout("otuken");
            Assert.IsTrue(l.Kits.Any(k => !k.Big && k.X == -35f && k.Z == -21f));
            Assert.IsTrue(l.Kits.Any(k => k.Big && k.X == 3f && k.Z == 29f));
            var e = Layout("ergenekon");
            Assert.IsTrue(e.Kits.Any(k => k.Big && k.X == -11f && k.Z == -11f));
            Assert.IsTrue(e.Kits.Any(k => !k.Big && k.X == 17f && k.Z == 17f));
        }

        [Test]
        public void Otuken_LowWallsFrameTheCentre()
        {
            var low = Layout("otuken").Walls.Where(w => w.Kind == WallKind.Low).ToList();
            Assert.IsTrue(low.Any(w => w.X == -9f && w.Z == -11f && w.Length == 6f && w.DirDeg == 0f && w.Thick == 0.8f));
            Assert.IsTrue(low.Any(w => w.X == 11f && w.Z == 8f && w.Length == 4f && w.DirDeg == 90f));
            var tall = Layout("otuken").Walls.Where(w => w.Kind == WallKind.Tall).ToList();
            Assert.IsTrue(tall.Any(w => w.X == -12f && w.Z == -31f && w.Length == 8f && w.Thick == 2f && w.Height == 3.2f));
        }

        [Test]
        public void EscortRoad_Is129Point5Metres()
        {
            Assert.AreEqual(129.5f, HeightField.PathLength(MapCatalog.Get("ergenekon").Path), 0.05f);
        }

        [Test]
        public void Height_FlatAtCampsAndPoint_BanksRiseAtEdges()
        {
            var h = new HeightField(MapCatalog.Get("otuken"));
            Assert.AreEqual(0f, h.BaseHeight(-50f, 0f), Eps);
            Assert.AreEqual(0f, h.BaseHeight(50f, 1f), Eps);
            Assert.AreEqual(0f, h.BaseHeight(0f, 0f), Eps);
            Assert.Greater(h.BaseHeight(60f, 10f), 6.5f);           // bank beyond the field edge
            Assert.Greater(h.BaseHeight(-29f, -16f), 2.8f - 0.36f);  // top of a 2.8 m kurgan, noise at most 0.35
            Assert.Less(MathF.Abs(h.BaseHeight(25f, 30f)), 0.36f);  // open ground: noise only
        }

        [Test]
        public void Height_GridMatchesBaseBeforeCraters()
        {
            var h = new HeightField(MapCatalog.Get("orhun"));
            foreach (var (x, z) in new[] { (3.3f, 7.1f), (-20.25f, 13.6f), (40f, -30f) })
                Assert.AreEqual(h.BaseHeight(x, z), h.Height(x, z), 0.02f);
            Assert.AreEqual(0f, h.BaseHeight(-43f, 0f), Eps);   // flag home is flat
        }

        [Test]
        public void Noise_IsDeterministicAndBounded()
        {
            var a = new FastNoise(7, 0.05f, 3);
            var b = new FastNoise(7, 0.05f, 3);
            var c = new FastNoise(38, 0.05f, 3);
            float diff = 0f;
            for (int i = 0; i < 400; i++)
            {
                float x = i * 0.73f - 140f, z = i * 0.41f - 70f;
                float va = a.Get(x, z);
                Assert.AreEqual(va, b.Get(x, z));
                Assert.LessOrEqual(MathF.Abs(va), 1f);
                diff += MathF.Abs(va - c.Get(x, z));
            }
            Assert.Greater(diff, 1f);   // a different seed gives different ground
        }

        [Test]
        public void Crater_SingleBlastIsOneThirdOfRadius_TenBlastsCapAt1Point2()
        {
            var h = new HeightField(MapCatalog.Get("otuken"));
            float x = 0f, z = 0f, b = h.BaseHeight(x, z);
            h.Dig(x, z, 3f, out _, out _, out _, out _);
            Assert.AreEqual(b - 1.0f, h.Height(x, z), 0.01f);
            for (int i = 0; i < 9; i++) h.Dig(x, z, 3f, out _, out _, out _, out _);
            Assert.AreEqual(b - WorldConst.MaxCraterDepth, h.Height(x, z), 0.01f);
            Assert.AreEqual(b, h.BaseHeight(x, z), Eps);
            Assert.AreEqual(10, h.Craters.Count);
            h.ResetCraters();
            Assert.AreEqual(b, h.Height(x, z), Eps);
        }

        [Test]
        public void Crater_ArrowTrenchDepth()
        {
            var h = new HeightField(MapCatalog.Get("otuken"));
            float b = h.Height(-50f, 0f);
            h.Dig(-50f, 0f, 1.1f, out _, out _, out _, out _);
            Assert.AreEqual(b - 1.1f / 3f, h.Height(-50f, 0f), 0.01f);
        }

        [Test]
        public void SpawnSlots_RingTheCamp()
        {
            for (int team = 0; team < 2; team++)
                for (int s = 0; s < 5; s++)
                {
                    var p = HeightField.SpawnSlot(team, s);
                    Assert.AreEqual(1.48f, P2.Dist(p, new P2(team == 0 ? -50f : 50f, 0f)), Eps);
                }
            Assert.Less(HeightField.SpawnSlot(0, 2).X, -50f + 1.5f);
        }

        static WorldGeometry Geometry(string key, out MapLayout layout)
        {
            var m = MapCatalog.Get(key);
            layout = MapLayout.Parse(m.Grid, m.KutTree);
            var g = new WorldGeometry(new HeightField(m));
            foreach (var w in layout.Walls) g.AddWall(w, w.IsStone ? g.WallFoot(w) : g.Ground.BaseHeight(w.X, w.Z));
            foreach (var o in layout.Obstacles) g.AddObstacle(o, g.Ground.BaseHeight(o.X, o.Z));
            foreach (var b in layout.Bushes) g.AddBush(b);
            return g;
        }

        [Test]
        public void Sight_TallWallBlocks_LowWallCanBeSeenOver()
        {
            var g = Geometry("otuken", out _);
            float eye = WorldConst.EyeHeight;
            // Tall wall at (-12, -31), 8 m along x: look across it in z.
            float y0 = g.Ground.Height(-12f, -34f) + eye, y1 = g.Ground.Height(-12f, -28f) + eye;
            Assert.IsTrue(g.Blocked(-12f, y0, -34f, -12f, y1, -28f));
            // Low wall at (-9, -11) runs x -12..-6; cross it at x = -7 (clear of the balbal at (-9, -9)).
            float a = g.Ground.Height(-7f, -14f) + eye, b = g.Ground.Height(-7f, -8f) + eye;
            Assert.IsFalse(g.Blocked(-7f, a, -14f, -7f, b, -8f));
            Assert.IsTrue(g.Blocked(-7f, a - 1.3f, -14f, -7f, b - 1.3f, -8f));
        }

        [Test]
        public void Raycast_HitsWallFaceWithItsNormal_AndTheGround()
        {
            var g = Geometry("otuken", out _);
            float y = g.Ground.BaseHeight(-12f, -31f) + 1.5f;
            Assert.IsTrue(g.Raycast(-12f, y, -36f + 0.5f, 0f, 0f, 1f, 20f, out float d, out _, out _, out float nz));
            Assert.AreEqual(-31f - 1f - (-35.5f), d, 0.01f);   // the wall is 2 m thick, centred on z = -31
            Assert.AreEqual(-1f, nz, Eps);
            Assert.IsTrue(g.Raycast(30f, 10f, 30f, 0f, -1f, 0f, 30f, out float dg, out _, out float ny, out _));
            Assert.AreEqual(10f - g.Ground.Height(30f, 30f), dg, 0.02f);
            Assert.Greater(ny, 0.8f);
        }

        [Test]
        public void Bush_ConcealsBeyondFourMetres()
        {
            var g = Geometry("otuken", out var l);
            var bush = l.Bushes[0];
            Assert.IsTrue(g.InBush(bush.X + 0.5f, bush.Z));
            Assert.IsTrue(g.Concealed(bush.X + 6f, bush.Z, bush.X, bush.Z));
            Assert.IsFalse(g.Concealed(bush.X + 3.5f, bush.Z, bush.X, bush.Z));
            Assert.IsFalse(g.Concealed(bush.X, bush.Z, bush.X + 6f, bush.Z));
        }

        [Test]
        public void Bush_HidesEnemiesOnly_AlliesAlwaysSeeEachOther()
        {
            var g = Geometry("otuken", out var l);
            var bush = l.Bushes[0];
            Assert.IsTrue(g.ConcealedFrom(bush.X + 6f, bush.Z, 0, bush.X, bush.Z, 1));
            Assert.IsFalse(g.ConcealedFrom(bush.X + 6f, bush.Z, 1, bush.X, bush.Z, 1));
            Assert.IsFalse(g.ConcealedFrom(bush.X + 3.5f, bush.Z, 0, bush.X, bush.Z, 1));
        }
    }
}
