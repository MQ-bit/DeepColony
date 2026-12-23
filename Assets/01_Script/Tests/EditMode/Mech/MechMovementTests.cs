using DeepColony.Core;
using NUnit.Framework;

public class MechMovementTests : SessionTestBase
{
    [Test]
    public void Mech_OrderMove_FollowsWalkableCellsToTheTarget()
    {
        for (uint seed = 1; seed <= 30; seed++)
        {
            var game = new GameSession(new GameConfig { mapSeed = seed });
            var m = new Mech { id = 1, type = MechType.Kestrel, x = 0f, z = -7.5f, hp = 40f, maxHp = 40f };
            game.State.mechs.Add(m);
            float tx = (seed % 7) * 9f - 30f, tz = (seed % 5) * 9f - 20f;
            game.Squad.OrderMove(m, tx, tz);
            int n = game.Map.GridSide, blocks = game.Map.BlocksPerSide;
            int Block(int cell) => cell / n / 2 * blocks + cell % n / 2;
            int prev = (int)((m.z + game.Map.HalfWorld) / 2.5f) * n + (int)((m.x + game.Map.HalfWorld) / 2.5f);
            int goal = (int)((tz + game.Map.HalfWorld) / 2.5f) * n + (int)((tx + game.Map.HalfWorld) / 2.5f);
            int gap = System.Math.Abs(prev % n - goal % n) + System.Math.Abs(prev / n - goal / n);
            Assert.LessOrEqual(m.path.Count, gap * 3 + 16, $"시드 {seed}: 크게 돌아가지 않는다");
            foreach (int cell in m.path)
            {
                int dir = -1;
                for (int d = 0; d < 4; d++) if (TerrainGen.Neighbor(prev, d, n) == cell) dir = d;
                Assert.GreaterOrEqual(dir, 0, $"시드 {seed}: 이웃 칸으로만 간다");
                Assert.IsTrue(Block(prev) == Block(cell) || TerrainGen.CanStep(game.Map.Terrain, game.Map.RampDirs, blocks, Block(prev), dir), $"시드 {seed}: 절벽을 넘지 않는다");
                prev = cell;
            }
            for (int i = 0; i < 1000 && m.moving; i++)
            {
                game.Tick(0.1f);
                Assert.GreaterOrEqual(System.Math.Max(System.Math.Abs(m.x), System.Math.Abs(m.z)), 5f, $"시드 {seed}: 본부를 뚫지 않는다");
            }
            Assert.IsFalse(m.moving, $"시드 {seed}: 도착");
            Assert.AreEqual(m.tx, m.x, 0.01f);
            Assert.AreEqual(m.tz, m.z, 0.01f);
        }
    }

    [Test]
    public void Mech_OrderMove_TakesTheShortestWay_ThroughFacilities_AroundTheHq()
    {
        for (uint seed = 1; seed <= 20; seed++)
        {
            var game = new GameSession(new GameConfig { mapSeed = seed });
            game.State.ore = 1e6f;
            int n = game.Map.GridSide, blocks = game.Map.BlocksPerSide, checks = 0;
            var random = new System.Random((int)seed);
            for (int k = 0; k < 4000 && game.State.buildings.Count < 40; k++)
                game.Construction.Build(n / 2 + random.Next(-8, 8), n / 2 + random.Next(-8, 8), k % 3 == 0 ? BuildingType.Solar : BuildingType.Relay);
            bool Solid(int i) => game.Map.IsReservedCell(i % n, i / n) || game.Map.BuildingAt(i % n, i / n) != null || game.Map.MinerAt(i % n, i / n) != null;
            int Block(int i) => i / n / 2 * blocks + i % n / 2;
            for (int trial = 0; trial < 12; trial++)
            {
                int from = random.Next(n * n), goal = random.Next(n * n);
                if (Solid(from) || Solid(goal)) continue;
                var steps = new int[n * n];
                System.Array.Fill(steps, -1);
                steps[from] = 0;
                var queue = new System.Collections.Generic.Queue<int>();
                queue.Enqueue(from);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    for (int d = 0; d < 4; d++)
                    {
                        int j = TerrainGen.Neighbor(i, d, n);
                        if (j < 0 || steps[j] >= 0 || game.Map.IsReservedCell(j % n, j / n)) continue;
                        if (Block(i) != Block(j) && !TerrainGen.CanStep(game.Map.Terrain, game.Map.RampDirs, blocks, Block(i), d)) continue;
                        steps[j] = steps[i] + 1;
                        queue.Enqueue(j);
                    }
                }
                int gap = System.Math.Abs(from % n - goal % n) + System.Math.Abs(from / n - goal / n);
                if (steps[goal] < 0 || steps[goal] > gap * 3 + 16) continue;
                var (x, z) = game.Map.CellCenter(from % n, from / n);
                var (tx, tz) = game.Map.CellCenter(goal % n, goal / n);
                var m = new Mech { id = 1, type = MechType.Kestrel, x = x, z = z, hp = 40f, maxHp = 40f };
                game.Squad.OrderMove(m, tx, tz);
                Assert.AreEqual(steps[goal], m.path.Count, $"시드 {seed}: 가장 짧은 길");
                foreach (int cell in m.path) Assert.IsFalse(game.Map.IsReservedCell(cell % n, cell / n), $"시드 {seed}: 본부는 지나지 않는다");
                checks++;
            }
            Assert.Greater(checks, 0, $"시드 {seed}");
        }
    }

    void RunOutsideBuildings(Mech m, float seconds)
    {
        float r = s.Config.mechs[(int)m.type].radius - 0.01f;
        for (float t = 0f; t < seconds; t += s.Config.tick)
        {
            s.Tick(s.Config.tick);
            foreach (var (dx, dz) in new[] { (r, 0f), (-r, 0f), (0f, r), (0f, -r) })
            {
                int gx = (int)((m.x + dx + s.Map.HalfWorld) / s.Config.cellSize), gy = (int)((m.z + dz + s.Map.HalfWorld) / s.Config.cellSize);
                Assert.IsFalse(s.Map.IsReservedCell(gx, gy) || s.Map.BuildingAt(gx, gy) != null || s.Map.MinerAt(gx, gy) != null, $"({m.x}, {m.z})에서 시설과 겹침");
            }
        }
    }

    [Test]
    public void Mech_WalksAroundHq_AndStopsBesideItWhenOrderedInside([Values] MechType type)
    {
        var m = Spawn(type, 1f, -8.75f);
        s.Squad.OrderMove(m, 1f, 8.75f);
        RunOutsideBuildings(m, 25f);
        Assert.IsFalse(m.moving);
        Assert.AreEqual(8.75f, m.z, 0.01f, "본부 반대편에 도착");

        s.Squad.OrderMove(m, 1f, 4.9f);
        RunOutsideBuildings(m, 5f);
        Assert.IsFalse(m.moving);
        Assert.Less(m.z, 7.5f, "본부를 찍으면 바로 옆까지 간다");

        s.Squad.OrderMove(m, 1f, 5.1f);
        RunOutsideBuildings(m, 5f);
        Assert.AreEqual(5f + s.Config.mechs[(int)type].radius, m.z, 0.01f, "본부에 바짝 찍어도 몸통이 박히지 않는다");
    }

    [Test]
    public void Mech_FacilityPlacedOnThePath_IsCrossed_OnTheStopOrOnTheMech_IsLeft()
    {
        s.State.ore = 5000f;
        var c = s.Map.CellCenter(Gx(1), Gy(1));
        var end = s.Map.CellCenter(Gx(1), Gy(4));
        var m = Spawn(MechType.Kestrel, c.x, c.z);
        s.Squad.OrderMove(m, end.x, end.z);
        Run(0.1f);
        Assert.IsNull(s.Construction.Build(Gx(1), Gy(2), BuildingType.Gun));
        Run(10f);
        Assert.IsFalse(m.moving);
        Assert.AreEqual(end.z, m.z, 0.01f, "걷는 사이 생긴 시설은 지나간다");

        Assert.IsNull(s.Construction.Build(Gx(1), Gy(4), BuildingType.Gun));
        Run(3f);
        Assert.IsFalse(m.moving, "서 있는 자리에 시설이 생기면 비켜 선다");
        RunOutsideBuildings(m, 0.5f);

        ClearRocks(1, 1, 1, 1);
        s.Squad.OrderMove(m, c.x, c.z);
        Run(0.1f);
        Assert.IsNull(s.Construction.Build(Gx(1), Gy(1), BuildingType.Gun));
        Run(10f);
        Assert.IsFalse(m.moving, "멈출 자리에 시설이 생기면 그 옆에 선다");
        RunOutsideBuildings(m, 0.5f);
    }

    [Test]
    public void Mech_WalledInByFacilities_WalksStraightOut_AndNeverStopsInsideOne()
    {
        s.State.ore = 5000f;
        ClearRocks(0, 0, 4, 4);
        int cx = Gx(0) + 2, cy = Gy(0) + 2;
        for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
                if (x != cx || y != cy) Assert.IsNull(s.Construction.Build(x, y, BuildingType.Gun));
        var c = s.Map.CellCenter(cx, cy);
        var end = s.Map.CellCenter(cx, cy - 2);
        var m = Spawn(MechType.Kestrel, c.x, c.z);
        s.Squad.OrderMove(m, end.x, end.z);
        Assert.AreEqual(2, m.path.Count, "시설을 곧장 지나간다");
        Run(10f);
        Assert.IsFalse(m.moving);
        Assert.AreEqual(end.z, m.z, 0.01f, "사방이 막힌 자리에서도 빠져나온다");

        var gun = s.Map.CellCenter(cx + 1, cy - 1);
        s.Squad.OrderMove(m, gun.x, gun.z);
        RunOutsideBuildings(m, 10f);
        Assert.IsFalse(m.moving, "시설 안을 찍으면 그 옆 빈칸에 선다");
    }

    [Test]
    public void Mech_BayWalledInByFacilitiesAndACliff_ComesOutThroughAFacility()
    {
        s.State.ore = 5000f;
        BuildAndFinish(1, 2, BuildingType.RepairBay);
        var bay = s.Map.BuildingAt(Gx(1), Gy(2));
        // 남쪽 옆 줄은 절벽 위로 올리고 나머지 둘레는 시설로 채운다
        for (int x = bay.gx - 1; x <= bay.gx + 3; x += 2) s.Map.Terrain[(bay.gy - 1) / 2 * s.Map.BlocksPerSide + x / 2] = 1;
        for (int y = bay.gy - 1; y <= bay.gy + 2; y++)
            for (int x = bay.gx - 1; x <= bay.gx + 3; x++)
            {
                if (s.Map.BuildingAt(x, y) != null || s.Map.LevelAt(x, y) != 0) continue;
                s.State.rocks[y * s.Map.GridSide + x] = 0f;
                Assert.IsNull(s.Construction.Build(x, y, BuildingType.Relay));
            }
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Kestrel));
        Run(s.Config.mechs[0].buildTime + 0.1f);
        var m = s.State.mechs[0];
        Run(5f);
        Assert.IsFalse(m.moving);
        int gx = (int)((m.x + s.Map.HalfWorld) / s.Config.cellSize), gy = (int)((m.z + s.Map.HalfWorld) / s.Config.cellSize);
        Assert.AreEqual(0, s.Map.LevelAt(gx, gy), "절벽 위가 아니라 메카 공장과 같은 높이로 나온다");
        RunOutsideBuildings(m, 0.5f);
    }

    [Test]
    public void Mechs_StoppedTogether_SpreadApart_WithoutEnteringBuildings()
    {
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Gun);
        var gun = s.Map.BuildingAt(Gx(0), Gy(0));
        var c = s.Map.CellCenter(gun.gx, gun.gy);
        float edge = c.x + s.Config.cellSize * 0.5f;
        for (int i = 0; i < 4; i++) Spawn(MechType.Kestrel, edge + 0.1f, c.z);
        Run(6f);
        var mechs = s.State.mechs;
        for (int i = 0; i < mechs.Count; i++)
        {
            Assert.IsFalse(s.Map.BuildingAt((int)((mechs[i].x + s.Map.HalfWorld) / s.Config.cellSize), (int)((mechs[i].z + s.Map.HalfWorld) / s.Config.cellSize)) == gun, "포탑 안으로 밀리지 않는다");
            for (int j = i + 1; j < mechs.Count; j++)
                Assert.Greater(ColonyMap.Dist(mechs[i].x, mechs[i].z, mechs[j].x, mechs[j].z), 1.5f, $"{i}-{j}");
        }
    }

    [Test]
    public void Mechs_StoppedInOneLine_SpreadSideways()
    {
        // 공장 벽 앞에 나온 메카들은 정확히 한 줄에 선다
        for (int i = 0; i < 20; i++) Spawn(i % 2 == 0 ? MechType.Kestrel : MechType.Bastion, 8f + 0.3f * i, 10f);
        Run(6f);
        var mechs = s.State.mechs;
        for (int i = 0; i < mechs.Count; i++)
            for (int j = i + 1; j < mechs.Count; j++)
                Assert.Greater(ColonyMap.Dist(mechs[i].x, mechs[i].z, mechs[j].x, mechs[j].z), 1.5f, $"{i}-{j}");
    }

    [Test]
    public void Mechs_StoppedOnOneSpot_BetweenBuildings_SpreadAlongTheGap()
    {
        s.State.ore = 5000f;
        ClearRocks(0, 0, 5, 2);
        // 같은 길을 따라와 한 점에 선 메카들. 동서가 막힌 한 칸 통로라 남북으로만 비킬 수 있다
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(0), BuildingType.Gun));
        Assert.IsNull(s.Construction.Build(Gx(0) + 2, Gy(0), BuildingType.Gun));
        var c = s.Map.CellCenter(Gx(0) + 1, Gy(0));
        var a = Spawn(MechType.Kestrel, c.x, c.z);
        var b = Spawn(MechType.Bastion, c.x, c.z);
        Run(6f);
        Assert.Greater(ColonyMap.Dist(a.x, a.z, b.x, b.z), 1.5f);
        Assert.IsNull(s.Map.BuildingAt((int)((a.x + s.Map.HalfWorld) / s.Config.cellSize), (int)((a.z + s.Map.HalfWorld) / s.Config.cellSize)), "포탑 안으로 밀리지 않는다");
        Assert.IsNull(s.Map.BuildingAt((int)((b.x + s.Map.HalfWorld) / s.Config.cellSize), (int)((b.z + s.Map.HalfWorld) / s.Config.cellSize)), "포탑 안으로 밀리지 않는다");
    }

    [Test]
    public void Mech_ShootingUnderOrders_MakesWay_WithoutWalkingInPlace()
    {
        var shooter = Spawn(MechType.Kestrel, 11.25f, 0f);
        s.Squad.OrderAttack(shooter, Scout(11.25f, 7f, 9999f));
        Run(0.5f);
        var walker = Spawn(MechType.Kestrel, 11.25f, -6f);
        s.Squad.OrderMove(walker, 11.25f, 5f);
        Run(6f);
        Assert.IsFalse(walker.moving);
        Assert.IsFalse(shooter.moving);
    }

    [Test]
    public void Mechs_HaveOneSpeed_SoFormationHoldsWhileWalking()
    {
        foreach (var stats in s.Config.mechs) Assert.AreEqual(s.Config.mechs[0].speed, stats.speed);
    }

    // 서로 가장 깊이 겹친 비율(0 = 닿지 않음, 1 = 완전히 겹침)
    float DeepestOverlap(Mech a, Mech b, float seconds)
    {
        float gap = s.Config.mechs[(int)a.type].radius + s.Config.mechs[(int)b.type].radius, worst = 0f;
        for (float t = 0f; t < seconds; t += s.Config.tick)
        {
            s.Tick(s.Config.tick);
            worst = System.Math.Max(worst, 1f - ColonyMap.Dist(a.x, a.z, b.x, b.z) / gap);
        }
        return worst;
    }

    [Test]
    public void Mechs_WalkingIntoEachOther_StepAside_AndStillArrive([Values] MechType type, [Values] bool standing)
    {
        var a = Spawn(type, 11.25f, -11.25f);
        var b = Spawn(MechType.Bastion, 11.25f, standing ? 1.25f : 11.25f);
        s.Squad.OrderMove(a, 11.25f, 11.25f);
        if (!standing) s.Squad.OrderMove(b, 11.25f, -11.25f);
        float worst = DeepestOverlap(a, b, 12f);
        Assert.Less(worst, 0.4f, "어깨가 스치는 정도까지만 겹친다");
        Assert.IsFalse(a.moving || b.moving);
        Assert.AreEqual(11.25f, a.z, 0.01f);
        if (standing) Assert.AreEqual(1.25f, b.z, 0.01f, "비켜 준 메카는 제자리로 돌아온다");
        Assert.AreEqual(11.25f, b.x, 0.01f);
    }

    [Test]
    public void Mechs_CrowdOrders_NeverGetStuck()
    {
        for (uint seed = 1; seed <= 20; seed++)
        {
            s = new GameSession(new GameConfig { mapSeed = seed, clockGrace = 9999f, hq = { power = 99 } });
            for (int i = 0; i < 8; i++) Spawn((MechType)(i % 3), -6f + i * 1.5f, -8f);
            for (int order = 0; order < 3; order++)
            {
                var half = s.State.mechs.GetRange(0, 4);
                s.Squad.OrderMove(half, (seed * 7 + order * 11) % 40 - 20f, (seed * 13 + order * 17) % 40 - 20f);
                s.Squad.OrderMove(s.State.mechs.GetRange(4, 4), (seed * 5 + order * 19) % 40 - 20f, (seed * 3 + order * 23) % 40 - 20f);
                Run(4f);
            }
            Run(60f);
            Assert.IsFalse(s.State.mechs.Exists(m => m.moving), $"시드 {seed}");
        }
    }
}
