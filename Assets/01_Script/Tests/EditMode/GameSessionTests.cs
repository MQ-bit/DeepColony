using DeepColony.Core;
using NUnit.Framework;

public class GameSessionTests
{
    GameSession s;

    [SetUp]
    public void SetUp() => s = new GameSession(new GameConfig());

    void Run(float seconds)
    {
        int steps = (int)System.Math.Round(seconds / s.Config.tick);
        for (int i = 0; i < steps; i++) s.Tick(s.Config.tick);
    }

    const int Start = 12;

    // 시작 칸 안의 지역 격자 좌표 → 전체 격자 좌표
    static int Gx(int lx) => 16 + lx;
    static int Gy(int ly) => 16 + ly;

    // 시드 0 고정 매장물((1,6), (6,6), (6,2), 결정 (7,4))과 겹치지 않는 시작 칸 평지
    string Mine(int lx, int ly) => s.PlaceMiner(Gx(lx), Gy(ly));

    [Test]
    public void FirstThirtySeconds_HqIncomeThenMinerOutput()
    {
        Run(5f);
        Assert.AreEqual(65f, s.State.ore, 0.01f);
        Assert.IsNull(Mine(1, 3));
        Assert.AreEqual(35f, s.State.ore, 0.01f);
        Run(25f); // 건설 2초 동안은 본부 수입만, 완료 틱부터 생산
        Assert.AreEqual(35f + 25f + 23f * 2f, s.State.ore, 0.3f);
    }

    [Test]
    public void Miner_OnlyOnClaimedFlatFreeCells_AndCappedPerRegion()
    {
        s.State.ore = 1000f;
        Assert.IsNotNull(s.PlaceMiner(24, 16), "개척 전 칸");
        Assert.IsNotNull(Mine(3, 3), "본부 자리");
        s.Build(Gx(0), Gy(0), BuildingType.Gun);
        Assert.IsNotNull(Mine(0, 0), "건물이 있는 자리");
        Assert.IsNull(Mine(1, 3));
        Assert.IsNotNull(Mine(1, 3), "이미 채굴기");
        Assert.IsNull(Mine(1, 2));
        Assert.IsNotNull(Mine(1, 4), "칸마다 2대");
    }

    [Test]
    public void Deposit_ReservedForMiners()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.DepositsIn(Start, Deposit.Vein)[0];
        Assert.IsNotNull(s.Build(gx, gy, BuildingType.Gun), "광맥 위에는 시설을 못 지음");
        Assert.IsNull(s.PlaceMiner(gx, gy));
        Assert.IsTrue(s.MinerAt(gx, gy).onVein);
    }

    [Test]
    public void VeinMiner_ProducesOneAndHalfTimes()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.DepositsIn(Start, Deposit.Vein)[0];
        s.PlaceMiner(gx, gy);
        Run(2f);
        Assert.AreEqual(1f + 3f, s.OreIncome, 0.001f);
    }

    [Test]
    public void UndefendedFirstWave_HitsHq_ThenMaintenanceRewards()
    {
        s.State.vibration = 100f;
        Run(0.1f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
        Assert.AreEqual(1, s.State.waveDirs.Length);
        Run(15f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Run(25f);
        Assert.AreEqual(Phase.Maintenance, s.State.phase);
        // 본부 기본포가 일부를 잡으므로 범위로 확인
        Assert.That(s.State.hp, Is.LessThan(100f).And.GreaterThanOrEqualTo(75f));
        Assert.AreEqual(1, s.State.defenses);
        Assert.AreEqual(0f, s.State.vibration);
        Run(15f);
        Assert.AreEqual(Phase.Mining, s.State.phase);
    }

    [Test]
    public void TwoGunsBesideHq_HoldFirstWave()
    {
        Assert.IsNull(s.Build(Gx(2), Gy(3), BuildingType.Gun));
        s.State.ore = 1000f;
        Assert.IsNull(s.Build(Gx(5), Gy(4), BuildingType.Gun));
        Run(2f);
        s.State.vibration = 100f;
        Run(60f);
        Assert.AreEqual(100f, s.State.hp, 0.01f);
        Assert.AreEqual(1, s.State.defenses);
    }

    [Test]
    public void PowerShortage_CompletesBuildingInStoppedState()
    {
        s.State.ore = 1000f;
        for (int i = 0; i < 4; i++) s.Build(Gx(i), Gy(0), BuildingType.Gun);
        Run(2.1f);
        Assert.AreEqual(6, s.PowerUsed);
        var last = s.BuildingAt(Gx(3), Gy(0));
        Assert.IsFalse(last.enabled);
        Assert.AreEqual("전력 2 부족", s.SetBuildingEnabled(last, true));
        s.Build(Gx(0), Gy(1), BuildingType.Generator);
        Run(2.1f);
        Assert.IsNull(s.SetBuildingEnabled(last, true));
        s.DemolishBuilding(s.BuildingAt(Gx(0), Gy(1)));
        Assert.LessOrEqual(s.PowerUsed, s.PowerSupply);
    }

    [Test]
    public void EnvironmentAlarm_After120sFromFirstMiner()
    {
        Run(50f);
        Assert.AreEqual(Phase.Mining, s.State.phase, "첫 채굴기 전에는 시간을 세지 않음");
        Mine(1, 3);
        Run(2.1f);
        // 진동 경보가 먼저 울리지 않게 채굴기를 세워 환경 시계만 본다
        s.State.vibration = 0f;
        Assert.IsNull(s.SetMinerEnabled(s.MinerAt(Gx(1), Gy(3)), false));
        Run(117.4f);
        Assert.AreEqual(Phase.Mining, s.State.phase);
        Run(1f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
    }

    [Test]
    public void ExtraScouts_ForMinersRunningThroughAlarm()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        Run(2f);
        s.State.vibration = 100f;
        Run(15.1f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Assert.AreEqual(5 + 1, s.State.spawnQueue.Count + s.State.enemies.Count);
    }

    [Test]
    public void LaterWaves_HaveMoreHp()
    {
        s.State.waveNumber = 1;
        s.State.vibration = 100f;
        Run(15.2f);
        Assert.AreEqual(2, s.State.waveNumber);
        Assert.AreEqual(16f, s.State.enemies[0].maxHp, 0.01f);
    }

    [Test]
    public void CrystalMiner_OnlyInOuterRegions_OneCrystalPerFiveSeconds()
    {
        s.State.ore = 5000f;
        s.State.defenses = 3;
        const int north = 17, farNorth = 22;
        Assert.IsEmpty(s.DepositsIn(north, Deposit.Crystal));
        Assert.IsNull(s.ClaimRegion(north));
        Assert.IsNull(s.ClaimRegion(farNorth));
        var crystals = s.DepositsIn(farNorth, Deposit.Crystal);
        Assert.AreEqual(1, crystals.Count);
        var (gx, gy) = crystals[0];
        Assert.IsNull(s.PlaceMiner(gx, gy));
        Assert.IsTrue(s.MinerAt(gx, gy).crystal);
        Run(2f + 10f);
        Assert.AreEqual(2, s.State.crystals);
    }

    [Test]
    public void ClaimRegion_RequiresAdjacencyDefensesAndOre_ThenAllowsBuilding()
    {
        s.State.ore = 1000f;
        const int east = 13;
        Assert.IsNotNull(s.ClaimRegion(east), "방어 0회");
        s.State.defenses = 1;
        Assert.IsNotNull(s.ClaimRegion(14), "붙어 있지 않음");
        Assert.IsNotNull(s.Build(24, 16, BuildingType.Gun), "개척 전");
        Assert.IsNull(s.ClaimRegion(east));
        Assert.AreEqual(840f, s.State.ore, 0.01f);
        Assert.IsNull(s.Build(24, 16, BuildingType.Gun));
        Assert.IsNotNull(s.Build(Gx(3), Gy(3), BuildingType.Gun), "본부 자리");
    }

    [Test]
    public void Enemies_SpawnFromWaveDirections_AndWalkStraightToHq()
    {
        s.State.vibration = 100f;
        Run(15.2f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        var e = s.State.enemies[0];
        CollectionAssert.Contains(s.State.waveDirs, e.dir);
        float start = s.DistToHq(e);
        Assert.AreEqual(s.Config.spawnDistance, start, s.Config.spawnSpread + 0.5f);
        Run(1f);
        Assert.AreEqual(start - s.Config.enemySpeed, s.DistToHq(e), 0.3f);
    }

    [Test]
    public void LaterWaves_ComeFromTwoDifferentDirections()
    {
        s.State.waveNumber = 1;
        s.State.vibration = 100f;
        Run(0.1f);
        Assert.AreEqual(2, s.State.waveDirs.Length);
        Assert.AreNotEqual(s.State.waveDirs[0], s.State.waveDirs[1]);
    }

    [Test]
    public void EmergencyFire_DamagesOnlyEnemiesNearPoint()
    {
        s.State.enemies.Add(new Enemy { id = 1, x = 0f, z = 0f, hp = 20f, maxHp = 20f });
        s.State.enemies.Add(new Enemy { id = 2, x = 10f, z = 0f, hp = 20f, maxHp = 20f });
        Assert.IsNull(s.EmergencyFire(1f, 0f));
        Assert.AreEqual(8f, s.State.enemies[0].hp, 0.01f);
        Assert.AreEqual(20f, s.State.enemies[1].hp, 0.01f);
        Assert.IsNotNull(s.EmergencyFire(1f, 0f), "재사용 대기");
    }

    [Test]
    public void Beacon_SurvivingFinalDefense_Wins()
    {
        s.State.crystals = 30;
        s.State.hp = 1000f;
        Assert.IsNull(s.ActivateBeacon());
        Assert.AreEqual(Phase.Final, s.State.phase);
        Run(45f);
        Assert.AreEqual(Phase.Won, s.State.phase);
    }

    [Test]
    public void Beacon_LockedDuringAlarm()
    {
        s.State.crystals = 30;
        s.State.vibration = 100f;
        Run(0.1f);
        Assert.IsNotNull(s.ActivateBeacon());
    }

    [Test]
    public void HqDestroyed_DuringFinal_IsDefeat()
    {
        s.State.crystals = 30;
        s.State.hp = 10f;
        s.ActivateBeacon();
        Run(45f);
        Assert.AreEqual(Phase.Lost, s.State.phase);
        Assert.IsNotEmpty(s.State.lastDamageCause);
    }

    [Test]
    public void DefensePriority_StopsMinersToPowerGuns()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        Mine(1, 2);
        s.Build(Gx(0), Gy(0), BuildingType.Gun);
        s.Build(Gx(1), Gy(0), BuildingType.Gun);
        Run(2.1f);
        Assert.AreEqual(6, s.PowerUsed);
        int stopped = s.State.buildings.FindAll(b => !b.enabled).Count + s.State.miners.FindAll(m => !m.enabled).Count;
        Assert.AreEqual(1, stopped);
        s.DefensePriority();
        Assert.IsTrue(s.State.buildings.TrueForAll(b => b.enabled));
    }

    [Test]
    public void GroundTremor_DoublesMinerNoise_AfterSecondDefense()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        Run(2f);
        s.State.defenses = 2;
        s.State.envClockStarted = true;
        s.State.vibration = 0f;
        s.State.sinceMaintenance = 25f;
        Assert.IsTrue(s.DisasterActive);
        Assert.AreEqual(2f, s.NoiseRate, 0.001f);
    }

    void BuildAndFinish(int lx, int ly, BuildingType t)
    {
        Assert.IsNull(s.Build(Gx(lx), Gy(ly), t));
        Run(2.1f);
    }

    [Test]
    public void Coolers_CutMinerNoise_UpToThree()
    {
        s.State.ore = 2000f;
        s.State.miners.Add(new Miner { id = 99, region = Start, enabled = true, build = 0f });
        Assert.AreEqual(1f, s.NoiseRate, 0.001f);
        for (int i = 0; i < 3; i++) BuildAndFinish(i, 0, BuildingType.Cooler);
        Assert.AreEqual(0.55f, s.NoiseRate, 0.001f);
        Assert.IsNotNull(s.Build(Gx(3), Gy(0), BuildingType.Cooler), "4기째");
    }

    [Test]
    public void Radar_ExtendsAlarm_AndRevealsNextDirections()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Radar);
        Assert.IsTrue(s.HasRadar);
        var next = s.State.nextDirs;
        s.State.vibration = 100f;
        Run(0.1f);
        CollectionAssert.AreEqual(next, s.State.waveDirs);
        Run(15.5f);
        Assert.AreEqual(Phase.Alarm, s.State.phase, "경보 20초");
        Run(5f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
    }

    [Test]
    public void RepairBay_HealsHqOutsideCombat()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.RepairBay);
        s.State.hp = 50f;
        Run(10f);
        Assert.AreEqual(55f, s.State.hp, 0.1f);
    }

    [Test]
    public void Depot_AddsBaseIncome()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Depot);
        Assert.AreEqual(2f, s.OreIncome, 0.001f);
        Assert.IsNotNull(s.SetBuildingEnabled(s.BuildingAt(Gx(0), Gy(0)), false), "끌 수 없음");
    }

    [Test]
    public void Crew_LimitsRunningMiners_LandingPadDeliversMore()
    {
        s.State.ore = 5000f;
        s.State.defenses = 1;
        Assert.IsNull(s.ClaimRegion(13));
        Mine(1, 3); Mine(1, 2);
        Assert.IsNull(s.PlaceMiner(25, 19)); Assert.IsNull(s.PlaceMiner(25, 18));
        BuildAndFinish(0, 0, BuildingType.Generator);
        Assert.AreEqual(3, s.CrewUsed, "인원 3명이라 채굴기 4대 중 3대만 가동");
        var idle = s.State.miners.Find(m => !m.enabled);
        Assert.AreEqual("인원 부족 — 착륙장을 지으세요", s.SetMinerEnabled(idle, true));
        BuildAndFinish(1, 0, BuildingType.LandingPad);
        Assert.AreEqual(7, s.CrewCap);
        Run(40f);
        Assert.AreEqual(4, s.State.crew);
        Assert.IsNull(s.SetMinerEnabled(idle, true));
    }

    [Test]
    public void Generator_UpgradeAddsSupply()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Generator);
        Assert.AreEqual(12, s.PowerSupply);
        Assert.IsNull(s.UpgradeBuilding(s.BuildingAt(Gx(0), Gy(0))));
        Assert.AreEqual(6, s.PowerSupply, "강화 공사 중에는 공급 없음");
        Run(2.1f);
        Assert.AreEqual(18, s.PowerSupply);
    }

    // ───── 절차적 지형 ─────

    [Test]
    public void Terrain_SeedSweep_DeterministicVariedAndBuildable()
    {
        const int n = 20, per = 4;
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
                    bool center = bx >= 1 && bx <= 2 && by >= 1 && by <= 2;
                    if (center) Assert.AreEqual(0, v, $"시드 {seed} 칸 {r} 가운데는 평지");
                    if (v > 0) raised++;
                    if (v == 2)
                        for (int d = 0; d < Dirs.Count; d++)
                        {
                            int nx = x + (int)Dirs.X[d], ny = y + (int)Dirs.Z[d];
                            if (nx >= 0 && ny >= 0 && nx < n && ny < n) Assert.AreNotEqual(0, a[ny * n + nx], $"시드 {seed} 높은 대지는 평지와 바로 닿지 않음");
                        }
                }
                Assert.LessOrEqual(raised, TerrainGen.MaxRaisedPerRegion, $"시드 {seed} 칸 {r}");
                raisedAll += raised;
            }
            Assert.That(raisedAll / 400f, Is.InRange(0.02f, 0.5f), $"시드 {seed} 대지 비율");
        }
        Assert.GreaterOrEqual(maps.Count, 195, "시드마다 다른 지도");
        CollectionAssert.AreEqual(new int[n * n], TerrainGen.Generate(0, n, per), "시드 0은 평지");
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
                var veins = a.DepositsIn(r, Deposit.Vein);
                CollectionAssert.AreEqual(veins, b.DepositsIn(r, Deposit.Vein), $"시드 {seed} 재현");
                Assert.AreEqual(a.Config.veinsPerRegion, veins.Count, $"시드 {seed} 칸 {r} 광맥 수");
                Assert.AreEqual(a.State.regions[r].tier >= a.Config.crystalMinTier ? 1 : 0, a.DepositsIn(r, Deposit.Crystal).Count, $"시드 {seed} 칸 {r} 결정맥");
                foreach (var (gx, gy) in veins)
                {
                    Assert.AreEqual(0, a.LevelAt(gx, gy), "평지");
                    Assert.IsFalse(a.IsReservedCell(gx, gy), "본부 자리 아님");
                }
            }
        }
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
                if (s.LevelAt(Gx(lx), Gy(ly)) > 0)
                {
                    Assert.IsNotNull(s.Build(Gx(lx), Gy(ly), BuildingType.Gun));
                    return;
                }
        }
        Assert.Fail("시작 칸에 대지가 있는 시드를 못 찾음");
    }
}
