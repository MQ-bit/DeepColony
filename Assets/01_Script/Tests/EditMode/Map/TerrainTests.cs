using DeepColony.Core;
using NUnit.Framework;

public class TerrainTests : SessionTestBase
{
    [Test]
    public void EnemyRoutes_AvoidNewStructuresAndReopenAfterDemolition()
    {
        s.State.ore = 500;
        int n = s.Map.BlocksPerSide;
        int start = (n - 1) * n + n / 2;
        bool Passes(int target)
        {
            for (int i = start; s.Map.NextBlock(i) != i; i = s.Map.NextBlock(i))
                if (i == target) return true;
            return false;
        }
        int obstacle = 22 * n + 20;
        Assert.IsTrue(Passes(obstacle));
        Assert.IsNull(s.Construction.Build(40, 44, BuildingType.Solar));
        Assert.IsFalse(Passes(obstacle));
        s.Construction.DemolishBuilding(s.Map.BuildingAt(41, 45));
        Assert.IsTrue(Passes(obstacle));
        Assert.IsNull(s.Construction.PlaceMiner(40, 44));
        Assert.IsFalse(Passes(obstacle));
        s.Construction.DemolishMiner(s.Map.MinerAt(41, 45));
        Assert.IsTrue(Passes(obstacle));
    }

    [Test]
    public void Ground_DiffersBySpot_WithinSpread()
    {
        var game = new GameSession(new GameConfig { mapSeed = 5 });
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int ly = 0; ly < 16; ly += 2)
            for (int lx = 0; lx < 16; lx += 2)
            {
                if (game.Ore.DepositAt(32 + lx, 32 + ly) != Deposit.None) continue;
                float amount = game.Ore.GroundAt(32 + lx, 32 + ly);
                Assert.That(amount, Is.InRange(240f * 0.7f - 0.1f, 240f * 1.3f + 0.1f));
                seen.Add((int)amount);
            }
        Assert.Greater(seen.Count, 30);
    }

    [Test]
    public void Terrain_SeedSweep_DeterministicVariedAndBuildable()
    {
        const int n = 40, per = 8;
        var maps = new System.Collections.Generic.HashSet<string>();
        for (uint seed = 1; seed <= 200; seed++)
        {
            var a = TerrainGen.Generate(seed, n, per);
            CollectionAssert.AreEqual(a, TerrainGen.Generate(seed, n, per), $"시드 {seed} 재현");
            maps.Add(string.Join("", a));
            int raisedAll = 0;
            for (int r = 0; r < 25; r++)
            {
                int raised = 0;
                for (int by = 0; by < per; by++)
                    for (int bx = 0; bx < per; bx++)
                    {
                        int x = r % 5 * per + bx, y = r / 5 * per + by, v = a[y * n + x];
                        bool center = bx >= 3 && bx <= 4 && by >= 3 && by <= 4;
                        if (center) Assert.AreEqual(0, v, $"시드 {seed} 칸 {r} 가운데는 평지");
                        if (v > 0) raised++;
                        Assert.That(v, Is.InRange(0, 1));
                    }
                Assert.LessOrEqual(raised, TerrainGen.MaxRaisedPerRegion, $"시드 {seed} 칸 {r}");
                raisedAll += raised;
            }
            Assert.That(raisedAll / (float)(n * n), Is.InRange(0.02f, 0.5f), $"시드 {seed} 대지 비율");
        }
        Assert.GreaterOrEqual(maps.Count, 195, "시드마다 다른 지도");
        CollectionAssert.AreEqual(new int[n * n], TerrainGen.Generate(0, n, per), "시드 0은 평지");
    }

    [Test]
    public void Terrain_AllPlainsAndWideHillsHaveAContinuousRoute()
    {
        int climbs = 0;
        for (uint seed = 1; seed <= 200; seed++)
        {
            var game = new GameSession(new GameConfig { mapSeed = seed });
            int n = game.Map.BlocksPerSide;
            var level = game.Map.Terrain;
            var ramps = game.Map.RampDirs;
            for (int i = 0; i < level.Length; i++)
            {
                if (!game.Map.Reachable(i))
                {
                    Assert.AreEqual(1, level[i]);
                    // 고립된 경관용 언덕은 한두 블록뿐이어야 한다.
                    int neighbors = 0;
                    for (int d = 0; d < 4; d++)
                    {
                        int j = TerrainGen.Neighbor(i, d, n);
                        if (j < 0 || level[j] == 0) continue;
                        Assert.IsFalse(game.Map.Reachable(j));
                        neighbors++;
                    }
                    Assert.LessOrEqual(neighbors, 1);
                    continue;
                }
                int next = game.Map.NextBlock(i);
                if (next != i)
                {
                    bool legal = false;
                    for (int d = 0; d < 4; d++)
                        if (TerrainGen.Neighbor(i, d, n) == next)
                            legal = TerrainGen.CanStep(level, ramps, n, i, d) &&
                                    TerrainGen.CanStep(level, ramps, n, next, (d + 2) % 4);
                    Assert.IsTrue(legal);
                }
                if (ramps[i] < 0) continue;
                climbs++;
                int down = ramps[i], up = (down + 2) % 4;
                Assert.AreEqual(0, level[TerrainGen.Neighbor(i, down, n)]);
                Assert.AreEqual(1, level[TerrainGen.Neighbor(i, up, n)]);
                Assert.IsTrue(TerrainGen.CanStep(level, ramps, n, i, down));
                Assert.IsTrue(TerrainGen.CanStep(level, ramps, n, i, up));
                float size = game.Config.cellSize;
                float x = (i % n * 2 + 1) * size - game.Map.HalfWorld;
                float z = (i / n * 2 + 1) * size - game.Map.HalfWorld;
                Assert.AreEqual(size / 2, game.Map.GroundHeight(x, z), 0.001f);
                Assert.AreEqual(0, game.Map.GroundHeight(x + Dirs.X[down] * size, z + Dirs.Z[down] * size), 0.001f);
                Assert.AreEqual(size, game.Map.GroundHeight(x + Dirs.X[up] * size, z + Dirs.Z[up] * size), 0.001f);
            }
        }
        Assert.Greater(climbs, 200);
    }

    [Test]
    public void Invasion_AllFourEdgesReachHqWithoutClimbingCliffs()
    {
        for (uint seed = 1; seed <= 50; seed++)
        {
            var game = new GameSession(new GameConfig { mapSeed = seed, hq = { dps = 0 } });
            game.State.phase = Phase.Combat;
            float initial = game.State.hp;
            for (int d = 0; d < 4; d++)
                foreach (float offset in new[] { -10f, 0f, 10f })
                {
                    var p = game.Map.SpawnPoint(d, offset);
                    Assert.Greater(p.x * Dirs.X[d] + p.z * Dirs.Z[d], game.Map.HalfWorld);
                    game.State.spawnQueue.Add(new PendingSpawn { dir = d, offset = offset, hp = 10 });
                }
            var heights = new System.Collections.Generic.Dictionary<int, float>();
            for (int tick = 0; tick < 900 && game.State.phase == Phase.Combat; tick++)
            {
                game.Tick(0.1f);
                foreach (var e in game.State.enemies)
                {
                    float y = game.Map.GroundHeight(e.x, e.z);
                    heights.TryGetValue(e.id, out float previous);
                    if (System.Math.Abs(y - previous) > game.Config.approachSpeed * 0.05f + 0.001f) Assert.Fail($"절벽 통과 {seed}, {e.id}");
                    heights[e.id] = y;
                }
            }
            Assert.AreEqual(initial - 12 * game.Config.scoutDamage, game.State.hp);
        }
    }

    [Test]
    public void Deposits_SeedSweep_OnFlatFreeCells()
    {
        for (uint seed = 1; seed <= 60; seed++)
        {
            var a = new GameSession(new GameConfig { mapSeed = seed });
            var b = new GameSession(new GameConfig { mapSeed = seed });
            for (int r = 0; r < 25; r++)
            {
                var veins = a.Ore.DepositsIn(r, Deposit.Vein);
                CollectionAssert.AreEqual(veins, b.Ore.DepositsIn(r, Deposit.Vein), $"시드 {seed} 재현");
                int expected = a.Map.LandscapeOf(r) == Landscape.Plain ? 1 : a.Map.LandscapeOf(r) == Landscape.OreBelt ? 5 : 3;
                Assert.AreEqual(expected, veins.Count, $"시드 {seed} 칸 {r} 광맥 수");
                Assert.AreEqual(a.State.regions[r].tier >= a.Config.crystalMinTier ? 1 : 0, a.Ore.DepositsIn(r, Deposit.Crystal).Count, $"시드 {seed} 칸 {r} 결정맥");
                foreach (var (gx, gy) in veins)
                {
                    Assert.AreEqual(0, a.Map.LevelAt(gx, gy), "평지");
                    Assert.IsFalse(a.Map.IsReservedCell(gx, gy), "본부 자리 아님");
                }
            }
        }
    }

    [Test]
    public void Landscapes_FirstChoicesAndRewards()
    {
        for (uint seed = 1; seed <= 200; seed++)
        {
            var game = new GameSession(new GameConfig { mapSeed = seed });
            game.State.defenses = 10;
            game.State.ore = 1000;
            var seen = new System.Collections.Generic.HashSet<Landscape>();
            foreach (int region in new[] { 7, 11, 13, 17 })
            {
                var kind = game.Map.LandscapeOf(region);
                Assert.IsTrue(seen.Add(kind));
                float before = game.State.ore;
                Assert.IsNull(game.Construction.ClaimRegion(region));
                float after = before - (kind == Landscape.Wreck ? 120 : 160);
                Assert.AreEqual(after, game.State.ore);
                Assert.IsNotNull(game.Construction.ClaimRegion(region));
                Assert.AreEqual(after, game.State.ore);
                var miner = new Miner { region = region, onVein = true, level = 1 };
                Assert.AreEqual(kind == Landscape.OreBelt ? 7.2f : 6f, game.Mining.OreRateOf(miner), 0.001f);
                Assert.AreEqual(game.Config.tierNoise[1] * (kind == Landscape.Ridge ? 0.75f : 1f), game.Invasion.NoiseOf(miner));
            }
            Assert.IsFalse(seen.Contains(Landscape.Landing));
        }
    }

    [Test]
    public void CellLookup_FollowsBuildAndDemolish()
    {
        s.State.ore = 1000f;
        ClearRocks(0, 0);
        int gx = Gx(0), gy = Gy(0), layout = s.Map.LayoutVersion;
        Assert.IsNull(s.Construction.Build(gx, gy, BuildingType.Solar));
        Assert.Greater(s.Map.LayoutVersion, layout);
        var b = s.State.buildings[0];
        for (int y = -1; y <= 2; y++)
            for (int x = -1; x <= 2; x++)
                Assert.AreSame(x >= 0 && x < 2 && y >= 0 && y < 2 ? b : null, s.Map.BuildingAt(gx + x, gy + y));
        Assert.IsNull(s.Map.MinerAt(gx, gy));
        Assert.IsNull(s.Map.BuildingAt(-1, gy));
        Assert.IsNull(s.Map.MinerAt(gx, s.Map.GridSide));

        layout = s.Map.LayoutVersion;
        s.Construction.DemolishBuilding(b);
        Assert.Greater(s.Map.LayoutVersion, layout);
        Assert.IsNull(s.Map.BuildingAt(gx + 1, gy + 1));

        Assert.IsNull(s.Construction.PlaceMiner(gx, gy));
        Assert.AreSame(s.State.miners[0], s.Map.MinerAt(gx + 1, gy + 1));
        Assert.IsNull(s.Map.BuildingAt(gx + 1, gy + 1));
    }

    [Test]
    public void RaisedBlock_CannotBeBuiltOn()
    {
        for (uint seed = 1; seed < 100; seed++)
        {
            s = new GameSession(new GameConfig { mapSeed = seed });
            s.State.ore = 1000f;
            for (int ly = 0; ly < 8; ly++)
                for (int lx = 0; lx < 8; lx++)
                    if (s.Map.LevelAt(Gx(lx), Gy(ly)) > 0)
                    {
                        Assert.IsNotNull(s.Construction.Build(Gx(lx), Gy(ly), BuildingType.Gun));
                        return;
                    }
        }
        Assert.Fail("시작 칸에 대지가 있는 시드를 못 찾음");
    }
}
