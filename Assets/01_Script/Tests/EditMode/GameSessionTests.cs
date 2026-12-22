using DeepColony.Core;
using NUnit.Framework;

public class GameSessionTests
{
    GameSession s;

    [SetUp]
    // 전력이 어디에나 닿게 둔다. 전력 영역은 PowerArea_ 테스트가 기본값으로 따로 본다
    public void SetUp() => s = new GameSession(new GameConfig { hq = { powerRange = 1000f } });

    void Run(float seconds)
    {
        int steps = (int)System.Math.Round(seconds / s.Config.tick);
        for (int i = 0; i < steps; i++) s.Tick(s.Config.tick);
    }

    const int Start = 12;

    // 시작 칸 안의 지역 격자 좌표 → 전체 격자 좌표
    static int Gx(int lx) => 32 + lx * 2;
    static int Gy(int ly) => 32 + ly * 2;

    // 시드 0 고정 매장물((2,12), (12,12), (12,4), 결정 (14,8))과 겹치지 않는 시작 칸 평지
    // 돌이 남은 자리에는 지을 수 없으므로, 그 자리의 돌은 이미 캔 것으로 둔다
    void ClearRocks(int lx, int ly, int w = 2, int h = 2)
    {
        for (int y = Gy(ly); y < Gy(ly) + h; y++)
            for (int x = Gx(lx); x < Gx(lx) + w; x++) s.State.rocks[y * s.Map.GridSide + x] = 0f;
    }

    string Mine(int lx, int ly)
    {
        ClearRocks(lx, ly);
        return s.Construction.PlaceMiner(Gx(lx), Gy(ly));
    }

    [Test]
    public void FirstThirtySeconds_RockMiningThenMinerOutput()
    {
        Run(5f); // 작업 로봇 3기가 돌을 캔다
        Assert.AreEqual(s.Config.startOre + 5f * 3f * 0.6f, s.State.ore, 0.01f);
        float left = s.State.ore - s.Config.miner.ore;
        Assert.IsNull(Mine(1, 3));
        Assert.AreEqual(left, s.State.ore, 0.01f);
        // 1기가 걸어가 짓는 동안 2기가 캐고, 완료 뒤에는 그 1기가 채굴기를 돌린다
        float site = s.Construction.WalkTime(Gx(1), Gy(3)) + s.Config.miner.buildTime;
        Assert.Greater(site, 4.5f, "본부에서 걸어가는 시간이 든다");
        Run(25f);
        Assert.AreEqual(left + site * 1.2f + (25f - site) * (1.2f + 2f), s.State.ore, 0.4f);
    }

    [Test]
    public void Miner_OnlyOnClaimedFlatFreeCells()
    {
        s.State.ore = 1000f;
        Assert.IsNotNull(s.Construction.PlaceMiner(48, 32), "개척 전 칸");
        Assert.IsNotNull(Mine(3, 3), "본부 자리");
        s.Construction.Build(Gx(0), Gy(0), BuildingType.Gun);
        Assert.IsNotNull(Mine(0, 0), "건물이 있는 자리");
        Assert.IsNull(Mine(1, 3));
        Assert.IsNotNull(Mine(1, 3), "이미 채굴기");
        Assert.IsNull(Mine(1, 2));
        Assert.IsNull(Mine(1, 4), "한 구역에 몇 대든 짓는다");
    }

    [Test]
    public void Footprints_CoverAllCellsAndReleaseOnDemolition()
    {
        Assert.AreEqual(80, s.Map.GridSide);
        int reserved = 0;
        for (int y = 0; y < s.Map.GridSide; y++)
            for (int x = 0; x < s.Map.GridSide; x++)
                if (s.Map.IsReservedCell(x, y)) reserved++;
        Assert.AreEqual(16, reserved);
        s.State.ore = 10000;
        ClearRocks(0, 0, 4, 4);
        foreach (BuildingType type in System.Enum.GetValues(typeof(BuildingType)))
        {
            var (w, h) = ColonyMap.SizeOf(type);
            Assert.IsNull(s.Construction.Build(32, 32, type));
            var b = s.Map.BuildingAt(32, 32);
            for (int x = 32; x < 32 + w; x++)
                for (int y = 32; y < 32 + h; y++)
                {
                    Assert.AreSame(b, s.Map.BuildingAt(x, y));
                    Assert.IsFalse(s.Construction.CanBuildAt(x, y));
                    Assert.IsFalse(s.Construction.CanPlaceMinerAt(x, y));
                }
            Assert.IsNull(s.Map.BuildingAt(32 + w, 32));
            Assert.IsNull(s.Map.BuildingAt(32, 32 + h));
            s.Construction.DemolishBuilding(b);
            Assert.IsTrue(s.Construction.CanBuildAt(32, 32, type));
        }
    }

    [Test]
    public void Footprints_RejectPartialOverlapsAndProtectMinerSites()
    {
        s.State.ore = 1000;
        s.State.defenses = 1;
        Assert.IsNull(s.Construction.ClaimRegion(13));
        float ore = s.State.ore;
        Assert.IsNotNull(s.Construction.Build(46, 32, BuildingType.RepairBay), "구역 경계");
        Assert.IsNotNull(s.Construction.Build(36, 36, BuildingType.LandingPad), "본부 모서리");
        Assert.IsNotNull(s.Construction.Build(43, 35, BuildingType.Solar), "광맥 모서리");
        Assert.IsNotNull(s.Construction.Build(45, 37, BuildingType.Gun), "광맥 우측 상단");
        Assert.AreEqual(ore, s.State.ore);
        Assert.IsNull(s.Construction.PlaceMiner(45, 37));
        var m = s.Map.MinerAt(44, 36);
        Assert.IsTrue(m.onVein);
        Assert.AreSame(m, s.Map.MinerAt(45, 37));
        s.Construction.DemolishMiner(m);
        Assert.IsTrue(s.Construction.CanPlaceMinerAt(44, 36));
        Assert.IsNull(s.Construction.Build(34, 34, BuildingType.Gun));
        Assert.IsNotNull(s.Construction.Build(32, 32, BuildingType.LandingPad));
        Assert.IsNotNull(s.Construction.PlaceMiner(33, 33));
    }

    [Test]
    public void Deposit_ReservedForMiners()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        Assert.IsNotNull(s.Construction.Build(gx, gy, BuildingType.Gun), "광맥 위에는 시설을 못 지음");
        Assert.IsNull(s.Construction.PlaceMiner(gx, gy));
        Assert.IsTrue(s.Map.MinerAt(gx, gy).onVein);
    }

    [Test]
    public void VeinMiner_ProducesOneAndHalfTimes()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        Assert.AreEqual(3f, s.Mining.OreIncome - s.Mining.RockIncome, 0.001f);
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
        Assert.That(s.State.hp, Is.LessThan(s.Lab.HqMaxHp).And.GreaterThanOrEqualTo(s.Lab.HqMaxHp - 25f));
        Assert.AreEqual(1, s.State.defenses);
        Assert.AreEqual(0f, s.State.vibration);
        Run(15f);
        Assert.AreEqual(Phase.Mining, s.State.phase);
    }

    [Test]
    public void TwoGunsBesideHq_HoldFirstWave()
    {
        s.State.ore = 1000f;
        Assert.IsNull(s.Construction.Build(Gx(2), Gy(3), BuildingType.Gun));
        Assert.IsNull(s.Construction.Build(Gx(5), Gy(4), BuildingType.Gun));
        Run(2f);
        s.State.vibration = 100f;
        Run(60f);
        Assert.AreEqual(s.Lab.HqMaxHp, s.State.hp, 0.01f);
        Assert.AreEqual(1, s.State.defenses);
    }

    [Test]
    public void PowerShortage_CompletesBuildingInStoppedState()
    {
        s.State.ore = 1000f;
        for (int i = 0; i < 4; i++) s.Construction.Build(Gx(i), Gy(0), BuildingType.Gun);
        FinishSites();
        Assert.AreEqual(6, s.Power.PowerUsed);
        var last = s.Map.BuildingAt(Gx(3), Gy(0));
        Assert.IsFalse(last.enabled);
        Assert.AreEqual("전력 2 부족", s.Construction.SetBuildingEnabled(last, true));
        s.Construction.Build(Gx(0), Gy(1), BuildingType.Solar);
        FinishSites();
        Assert.IsNull(s.Construction.SetBuildingEnabled(last, true));
        s.Construction.DemolishBuilding(s.Map.BuildingAt(Gx(0), Gy(1)));
        Assert.LessOrEqual(s.Power.PowerUsed, s.Power.PowerSupply);
    }

    [Test]
    public void EnvironmentAlarm_After120sFromFirstOrder()
    {
        Run(50f);
        Assert.AreEqual(Phase.Mining, s.State.phase, "첫 주문 전에는 시간을 세지 않음");
        float placed = s.State.time;
        Mine(1, 3);
        FinishSites();
        // 진동 경보가 먼저 울리지 않게 채굴기를 세워 환경 시계만 본다
        s.State.vibration = 0f;
        Assert.IsNull(s.Construction.SetMinerEnabled(s.Map.MinerAt(Gx(1), Gy(3)), false));
        Run(119.5f - (s.State.time - placed));
        Assert.AreEqual(Phase.Mining, s.State.phase);
        Run(1f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
    }

    [Test]
    public void ExtraScouts_ForMinersRunningThroughAlarm()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        FinishSites();
        s.State.vibration = 100f;
        Run(15.1f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Assert.AreEqual(5 + 1, s.State.spawnQueue.Count + s.State.enemies.Count);
    }

    [Test]
    public void InvasionClock_StartsAtFirstOrder_OrAfterGrace()
    {
        Run(59f);
        Assert.AreEqual(0f, s.State.survived, "아무것도 안 지으면 60초까지는 멈춰 있다");
        Run(11f);
        Assert.AreEqual(10f, s.State.survived, 0.15f);

        SetUp();
        Run(5f);
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(0), BuildingType.Solar));
        Run(10f);
        Assert.AreEqual(10f, s.State.survived, 0.01f, "채굴기가 아닌 시설을 주문해도 돈다");
    }

    [TestCase(0f, 5, 12f)]
    [TestCase(300f, 10, 24.14f)]
    [TestCase(600f, 15, 48.55f)]
    [TestCase(1800f, 20, 794.5f)]
    public void Waves_GrowWithSurvivedTime_CountIsCapped(float survived, int count, float hp)
    {
        s.State.survived = survived;
        s.State.vibration = 100f;
        Run(15.2f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Assert.AreEqual(count, s.State.enemies.Count + s.State.spawnQueue.Count);
        Assert.AreEqual(hp, s.State.enemies[0].maxHp, hp * 0.001f, "첫 마리는 러너라 배율이 1이다");
    }

    [Test]
    public void CrystalMiner_OnlyInOuterRegions_OneCrystalPerFiveSeconds()
    {
        s.State.ore = 5000f;
        s.State.defenses = 3;
        const int north = 17, farNorth = 22;
        Assert.IsEmpty(s.Ore.DepositsIn(north, Deposit.Crystal));
        Assert.IsNull(s.Construction.ClaimRegion(north));
        Assert.IsNull(s.Construction.ClaimRegion(farNorth));
        var crystals = s.Ore.DepositsIn(farNorth, Deposit.Crystal);
        Assert.AreEqual(1, crystals.Count);
        var (gx, gy) = crystals[0];
        Assert.IsNull(s.Construction.PlaceMiner(gx, gy));
        Assert.IsTrue(s.Map.MinerAt(gx, gy).crystal);
        FinishSites();
        Run(10f);
        Assert.AreEqual(2, s.State.crystals);
    }

    [Test]
    public void ClaimRegion_RequiresAdjacencyDefensesAndOre_ThenAllowsBuilding()
    {
        s.State.ore = 1000f;
        const int east = 13;
        Assert.IsNotNull(s.Construction.ClaimRegion(east), "방어 0회");
        s.State.defenses = 1;
        Assert.IsNotNull(s.Construction.ClaimRegion(14), "붙어 있지 않음");
        Assert.IsNotNull(s.Construction.Build(48, 32, BuildingType.Gun), "개척 전");
        Assert.IsNull(s.Construction.ClaimRegion(east));
        Assert.AreEqual(840f, s.State.ore, 0.01f);
        Assert.IsNull(s.Construction.Build(48, 32, BuildingType.Gun));
        Assert.IsNotNull(s.Construction.Build(Gx(3), Gy(3), BuildingType.Gun), "본부 자리");
    }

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
    public void Enemies_EnterFromOutsideAndApproachHq()
    {
        s.State.vibration = 100f;
        Run(15.2f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        var e = s.State.enemies[0];
        CollectionAssert.Contains(s.State.waveDirs, e.dir);
        float start = s.Map.DistToHq(e);
        Assert.Greater(start, s.Map.HalfWorld);
        Run(1f);
        // 첫 블록 중심까지는 최대 2.5만큼 옆으로 비껴 가서 조금 덜 다가온다
        Assert.AreEqual(start - s.Config.approachSpeed, s.Map.DistToHq(e), 0.5f);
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
    public void WaveDirections_GrowToFour_KeepingAnnouncedOnes()
    {
        s.State.waveNumber = 3;
        s.State.survived = 479f;
        var two = s.Invasion.NextDirs;
        Assert.AreEqual(2, two.Length);
        s.State.survived = 480f;
        var three = s.Invasion.NextDirs;
        Assert.AreEqual(3, three.Length);
        CollectionAssert.IsSubsetOf(two, three);
        s.State.survived = 720f;
        CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, s.Invasion.NextDirs);
    }

    [Test]
    public void EmergencyFire_DamagesOnlyEnemiesNearPoint()
    {
        s.State.enemies.Add(new Enemy { id = 1, x = 0f, z = 0f, hp = 20f, maxHp = 20f });
        s.State.enemies.Add(new Enemy { id = 2, x = 10f, z = 0f, hp = 20f, maxHp = 20f });
        Assert.IsNull(s.Battle.EmergencyFire(1f, 0f));
        Assert.AreEqual(8f, s.State.enemies[0].hp, 0.01f);
        Assert.AreEqual(20f, s.State.enemies[1].hp, 0.01f);
        Assert.IsNotNull(s.Battle.EmergencyFire(1f, 0f), "재사용 대기");
    }

    [Test]
    public void Miner_DigsOutItsGround_ThenLeavesAPit()
    {
        s.State.ore = 1000f;
        s.State.phase = Phase.Maintenance;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        Assert.AreEqual(900f, s.Ore.GroundAt(gx, gy), 0.1f, "초당 3으로 300초");
        Assert.AreEqual(240f, s.Ore.GroundAt(Gx(0), Gy(0)), 0.1f, "맨땅은 초당 2로 120초");
        Assert.IsNull(s.Construction.PlaceMiner(gx, gy));
        FinishSites();
        var m = s.Map.MinerAt(gx, gy);
        KeepMining(100f);
        Assert.AreEqual(600f, s.Ore.ReserveOf(m), 1f);
        Assert.AreEqual(1f / 3f, s.Ore.DugOf(m), 0.01f);

        s.Construction.DemolishMiner(m);
        Assert.AreEqual(600f, s.Ore.GroundAt(gx, gy), 1f, "부수고 다시 지어도 매장량은 돌아오지 않는다");
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        int idle = s.Crew.IdleCrew;
        KeepMining(205f);
        Assert.IsNull(s.Map.MinerAt(gx, gy), "다 캐면 저절로 철거");
        Assert.AreEqual(idle + 1, s.Crew.IdleCrew);
        Assert.AreEqual(1, s.State.pits.Count);
        Assert.AreEqual(Deposit.None, s.Ore.DepositAt(gx, gy));
        Assert.IsNotNull(s.Construction.PlaceMiner(gx, gy), "빈 땅은 다시 못 캔다");
        Assert.IsNull(s.Construction.Build(gx, gy, BuildingType.Solar), "구덩이 위에는 지을 수 있다");
    }

    [Test]
    public void UpgradedMiner_DigsDeeper_FindsCrystals_AndShakesMore()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        var m = s.Map.MinerAt(gx, gy);
        float before = s.Ore.ReserveOf(m), noise = s.Invasion.NoiseOf(m);
        s.Config.hq.power = 99;
        Assert.IsNull(s.Construction.UpgradeMiner(m));
        FinishSites();
        Assert.AreEqual(before * 1.5f, s.Ore.ReserveOf(m), 10f);
        Assert.AreEqual(noise * 2f, s.Invasion.NoiseOf(m), 0.001f);
        int crystals = s.State.crystals;
        KeepMining(61f);
        Assert.AreEqual(crystals + 2, s.State.crystals, "30초마다 하나");
    }

    [Test]
    public void CrystalVein_RunsOut()
    {
        s.State.ore = 5000f;
        s.State.defenses = 3;
        s.Construction.ClaimRegion(17);
        s.Construction.ClaimRegion(22);
        var (gx, gy) = s.Ore.DepositsIn(22, Deposit.Crystal)[0];
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        KeepMining(210f);
        Assert.AreEqual(40, s.State.crystals);
        Assert.IsNull(s.Map.MinerAt(gx, gy));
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

    // 침공이 끼어들지 않게 정비 단계에 묶어 두고 캐기만 한다
    void KeepMining(float seconds)
    {
        for (float t = 0f; t < seconds - 0.05f; t += s.Config.tick)
        {
            s.State.phase = Phase.Maintenance;
            s.State.phaseTimer = 0f;
            s.Tick(s.Config.tick);
        }
    }

    [Test]
    public void Research_CostGrows_AndNeedsCrystalsFromFourthLevel()
    {
        s.State.ore = 5000f;
        s.State.crystals = 14;
        foreach (float cost in new[] { 80f, 120f, 180f })
        {
            Assert.AreEqual(cost, s.Lab.CostOf(Research.Turret));
            Assert.AreEqual(0, s.Lab.CrystalsOf(Research.Turret));
            Assert.IsNull(s.Lab.BuyResearch(Research.Turret));
        }
        Assert.AreEqual(270f, s.Lab.CostOf(Research.Turret));
        Assert.AreEqual(5, s.Lab.CrystalsOf(Research.Turret));
        Assert.IsNull(s.Lab.BuyResearch(Research.Turret));
        Assert.AreEqual(9, s.State.crystals);
        float ore = s.State.ore;
        Assert.IsNotNull(s.Lab.BuyResearch(Research.Turret), "5단계는 결정 10개");
        Assert.AreEqual(ore, s.State.ore);
        Assert.AreEqual(4, s.Lab.LevelOf(Research.Turret));
        Assert.AreEqual(80f, s.Lab.CostOf(Research.Mining), "항목마다 가격이 따로 오른다");
        s.State.ore = 0f;
        Assert.IsNotNull(s.Lab.BuyResearch(Research.Mining));
    }

    [Test]
    public void Research_AppliesAtOnce()
    {
        s.State.ore = 5000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        s.Construction.PlaceMiner(gx, gy);
        s.Construction.Build(Gx(0), Gy(0), BuildingType.Gun);
        FinishSites();
        var miner = s.Map.MinerAt(gx, gy);
        var gun = s.Map.BuildingAt(Gx(0), Gy(0));
        float rocks = s.Mining.RockIncome, reserve = s.Ore.ReserveOf(miner), gunHp = s.Lab.MaxHpOf(gun);
        var mech = new Mech { id = 900, type = MechType.Bastion, hp = 100f, maxHp = 240f, enabled = true };
        s.State.mechs.Add(mech);
        s.State.hp = 50f;
        foreach (Research r in System.Enum.GetValues(typeof(Research))) Assert.IsNull(s.Lab.BuyResearch(r));

        Assert.AreEqual(3.6f, s.Mining.OreRateOf(miner), 0.001f);
        Assert.AreEqual(rocks * 1.2f, s.Mining.RockIncome, 0.001f);
        Assert.AreEqual(reserve * 1.2f, s.Ore.ReserveOf(miner), 0.1f, "빨리 마르지 않고 얻는 양이 는다");
        Assert.AreEqual(1.2f * s.Config.Of(BuildingType.Gun).dps, s.Lab.GunDps(1), 0.001f);
        Assert.AreEqual(1.2f * s.Config.hq.hp, s.Lab.HqMaxHp);
        Assert.AreEqual(50f + 0.2f * s.Config.hq.hp, s.State.hp, 0.01f);
        Assert.AreEqual(gunHp * 1.2f, s.Lab.MaxHpOf(gun), 0.001f);
        Assert.AreEqual(288f, mech.maxHp);
        Assert.AreEqual(148f, mech.hp);

        var target = Scout(0f, -10f, 100f);
        s.Battle.EmergencyFire(target.x, target.z);
        Assert.AreEqual(100f - 14.4f, target.hp, 0.001f);
    }

    [Test]
    public void MiningResearch_GetsMoreFromTheSameRock()
    {
        s.State.ore = 80f;
        s.Lab.BuyResearch(Research.Mining);
        int first = s.Ore.HarvestCell;
        float seconds = s.Config.rockOre / (s.Crew.IdleCrew * s.Config.rockRate);
        Run(seconds + 0.2f);
        Assert.AreNotEqual(first, s.Ore.HarvestCell, "돌이 마르는 시간은 그대로");
        Assert.AreEqual(s.Config.rockOre * 1.2f, s.State.ore, 1.5f);
    }

    [Test]
    public void Monsters_LeaveCrystalsWhenKilled()
    {
        Monster(MonsterType.Nibbler, 24f, 0f, 5f);
        Monster(MonsterType.Spitter, 25f, 0f, 5f);
        Monster(MonsterType.Stomper, 26f, 0f, 5f);
        Assert.IsNull(s.Battle.EmergencyFire(25f, 0f));
        Assert.AreEqual(1 + 2, s.State.crystals, "스피터 1, 브루트 2, 러너는 없음");
        Assert.Contains("브루트 처치 — 결정 +2", s.Notices);
        Spawn(MechType.Kestrel, 12f, 0f);
        Monster(MonsterType.Spitter, 18f, 0f, 1f);
        Run(0.5f);
        Assert.AreEqual(4, s.State.crystals, "메카가 잡아도 남긴다");
    }

    [Test]
    public void Crystals_PayForGunUpgradeAndCinder_ComeBackOnDemolishAndCancel()
    {
        var bay = Bay();
        BuildAndFinish(1, 2, BuildingType.Gun);
        var gun = s.Map.BuildingAt(Gx(1), Gy(2));
        float ore = s.State.ore;
        Assert.AreEqual("결정 2개 부족", s.Construction.UpgradeBuilding(gun));
        Assert.AreEqual("결정 3개 부족", s.Factory.QueueMech(bay, MechType.Cinder));
        Assert.AreEqual(ore, s.State.ore, "거절되면 광물도 그대로");
        s.State.crystals = 5;
        Assert.IsNull(s.Construction.UpgradeBuilding(gun));
        Assert.AreEqual(3, s.State.crystals);
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Cinder));
        Assert.AreEqual(0, s.State.crystals);
        s.Factory.CancelMech(bay, 0);
        Assert.AreEqual(3, s.State.crystals, "생산 취소는 전부 돌려준다");
        s.Construction.DemolishBuilding(gun);
        Assert.AreEqual(4, s.State.crystals, "철거는 절반");
    }

    void LoseHq()
    {
        s.State.hp = 0f;
        Run(0.1f);
        Assert.IsTrue(s.State.hqLost);
    }

    [Test]
    public void HqLost_GameGoesOn_UntilEveryBuildingFalls()
    {
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Gun);
        Assert.IsNull(Mine(1, 1));
        Run(20f);
        Assert.IsNull(s.Crew.QueueWorker());
        float ore = s.State.ore;
        LoseHq();
        Assert.IsFalse(s.Over);
        Assert.Greater(s.State.ore, ore, "만들던 로봇 값은 돌려준다");
        Assert.AreEqual(0, s.State.crewQueue.Count);
        Assert.AreEqual(0, s.Power.GeneratedPower);
        Assert.IsNotNull(s.Crew.QueueWorker());
        Assert.IsNotNull(s.Lab.BuyResearch(Research.Mining));
        Assert.IsNotNull(s.Repair());

        Assert.IsNull(s.Construction.Build(Gx(5), Gy(4), BuildingType.Relay));
        s.State.buildings[0].harm = 9999f;
        Run(0.1f);
        Assert.IsFalse(s.Over, "채굴기도 건물이다");
        s.State.miners[0].harm = 9999f;
        Run(0.1f);
        Assert.IsTrue(s.Over, "짓는 중인 자리는 세지 않는다");
    }

    [Test]
    public void HqLost_MonstersHuntDownWhatIsLeft()
    {
        foreach (MonsterType t in System.Enum.GetValues(typeof(MonsterType)))
        {
            SetUp();
            s.State.ore = 5000f;
            BuildAndFinish(0, 0, BuildingType.Relay);
            BuildAndFinish(5, 5, BuildingType.Relay);
            LoseHq();
            Monster(t, 2.5f, 12f);
            Run(60f);
            Assert.IsTrue(s.Over, $"{t}");
            StringAssert.Contains(Names.Of(t), s.State.lastDamageCause);
        }
        for (uint seed = 1; seed <= 6; seed++)
        {
            s = new GameSession(new GameConfig { mapSeed = seed });
            s.State.ore = 5000f;
            int placed = 0;
            for (int i = 0; i < s.Map.GridSide * s.Map.GridSide && placed < 4; i += 37)
                if (s.Construction.Build(i % s.Map.GridSide, i / s.Map.GridSide, BuildingType.Relay) == null) placed++;
            Run(60f);
            LoseHq();
            s.State.vibration = 100f;
            Run(120f);
            Assert.IsTrue(s.Over, $"시드 {seed}: 남은 건물 {s.State.buildings.Count}, 적 {s.State.enemies.Count}");
        }
    }

    [Test]
    public void HqLost_SolarBecomesPowerSource()
    {
        s = new GameSession(new GameConfig());
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Solar);
        BuildAndFinish(2, 0, BuildingType.Gun);
        BuildAndFinish(5, 5, BuildingType.Relay);
        LoseHq();
        Run(0.2f);
        var solar = s.State.buildings.Find(b => b.type == BuildingType.Solar);
        Assert.IsTrue(solar.linked);
        Assert.IsTrue(s.State.buildings.Find(b => b.type == BuildingType.Gun).Active);
        foreach (var link in s.Power.PowerLinks()) Assert.IsNotNull(link.from, "본부에서 나가는 관은 없다");
        solar.harm = 9999f;
        Run(0.2f);
        Assert.IsFalse(s.State.buildings.Exists(b => b.linked), "태양광이 없으면 모두 꺼진다");
    }

    [Test]
    public void ExtraHq_PowersFarRegion_AndKeepsWorkersAndResearch_AfterFirstHqFalls()
    {
        s = new GameSession(new GameConfig());
        s.State.ore = 5000f;
        s.State.defenses = 1;
        Assert.IsNull(s.Construction.ClaimRegion(13));
        System.Array.Clear(s.State.rocks, 0, s.State.rocks.Length);
        int power = s.Power.GeneratedPower;
        Assert.IsFalse(s.Power.HasPowerAt(56, 32, 4, 4), "첫 본부의 전력이 닿지 않는 곳");
        Assert.IsNull(s.Construction.Build(56, 32, BuildingType.Hq));
        var hq = s.Map.BuildingAt(59, 35);
        for (int i = 0; i < 600 && !hq.Built; i++) s.Tick(s.Config.tick);
        Run(0.2f);
        Assert.IsTrue(hq.Active);
        Assert.AreEqual(power + s.Config.hq.power, s.Power.GeneratedPower);

        Assert.IsNull(s.Crew.QueueWorker());
        LoseHq();
        Run(0.2f);
        Assert.IsFalse(s.Over);
        Assert.AreEqual(1, s.State.crewQueue.Count, "남은 본부가 이어서 만든다");
        Assert.IsNull(s.Lab.BuyResearch(Research.Armor));
        Assert.AreEqual(0f, s.State.hp, "연구로 부서진 본부가 되살아나지 않는다");

        float ore = s.State.ore;
        hq.harm = 9999f;
        s.State.buildings.Add(new Building { id = 9999, gx = 32, gy = 32, type = BuildingType.Relay });
        Run(0.1f);
        Assert.IsEmpty(s.State.crewQueue);
        Assert.AreEqual(ore + s.Config.crewCost, s.State.ore, 1f);
        Assert.IsNotNull(s.Crew.QueueWorker());
        Assert.IsNotNull(s.Lab.BuyResearch(Research.Armor));
    }

    [Test]
    public void HqLost_FreesItsGround_ForBuildingAndWalking()
    {
        BuildAndFinish(0, 0, BuildingType.Solar);
        s.State.ore = 1000f;
        Assert.IsNotNull(s.Construction.Build(38, 38, BuildingType.Hq), "서 있는 본부 자리");
        LoseHq();
        Run(0.2f);
        var c = s.Map.CellCenter(39, 39);
        Spawn(MechType.Kestrel, c.x - 20f, c.z);
        var mech = s.State.mechs[0];
        s.Squad.OrderMove(mech, c.x, c.z);
        Run(15f);
        Assert.Less(ColonyMap.Dist(mech.x, mech.z, c.x, c.z), 0.5f, "본부가 있던 자리로 걸어 들어간다");
        Assert.IsNull(s.Construction.Build(38, 38, BuildingType.Hq));
        Assert.IsFalse(s.Construction.CanBuildAt(40, 40));
    }

    [Test]
    public void HqDestroyed_InCombat_IsDefeat()
    {
        s.State.hp = 5f;
        s.State.vibration = 100f;
        Run(45f);
        Assert.AreEqual(Phase.Lost, s.State.phase);
        Assert.IsNotEmpty(s.State.lastDamageCause);
        float survived = s.State.survived;
        Run(5f);
        Assert.AreEqual(survived, s.State.survived, "끝난 판은 기록이 늘지 않는다");
    }

    [Test]
    public void DefensePriority_StopsMinersToPowerGuns()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        Mine(1, 2);
        s.Construction.Build(Gx(0), Gy(0), BuildingType.Gun);
        s.Construction.Build(Gx(1), Gy(0), BuildingType.Gun);
        FinishSites();
        Assert.AreEqual(6, s.Power.PowerUsed);
        int stopped = s.State.buildings.FindAll(b => !b.enabled).Count + s.State.miners.FindAll(m => !m.enabled).Count;
        Assert.AreEqual(1, stopped);
        s.Power.DefensePriority();
        Assert.IsTrue(s.State.buildings.TrueForAll(b => b.enabled));
    }

    [Test]
    public void GroundTremor_DoublesMinerNoise_AfterSecondDefense()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        FinishSites();
        s.State.defenses = 2;
        s.State.envClockStarted = true;
        s.State.vibration = 0f;
        s.State.sinceMaintenance = 25f;
        Assert.IsTrue(s.Invasion.DisasterActive);
        Assert.AreEqual(2f, s.Invasion.NoiseRate, 0.001f);
    }

    // 로봇이 걸어가 짓는 동안 돌린다. 놀고 있는 로봇이 없어 멈춘 현장은 그대로 둔다
    void FinishSites()
    {
        for (int i = 0; i < 1200; i++)
        {
            bool busy = s.State.buildings.Exists(b => !b.Built && b.builder) || s.State.miners.Exists(m => !m.Built && m.builder);
            bool waiting = s.State.buildings.Exists(b => !b.Built && !b.builder) || s.State.miners.Exists(m => !m.Built && !m.builder);
            if (!busy && (!waiting || s.Crew.IdleCrew == 0)) return;
            s.Tick(s.Config.tick);
        }
        Assert.Fail("건설이 끝나지 않음");
    }

    void BuildAndFinish(int lx, int ly, BuildingType t)
    {
        var (w, h) = ColonyMap.SizeOf(t);
        ClearRocks(lx, ly, w, h);
        Assert.IsNull(s.Construction.Build(Gx(lx), Gy(ly), t));
        var b = s.Map.BuildingAt(Gx(lx), Gy(ly));
        for (int i = 0; i < 600 && !b.Built; i++) s.Tick(s.Config.tick);
        Assert.IsTrue(b.Built);
    }

    [Test]
    public void Coolers_CutMinerNoise_ButNeverToZero()
    {
        s.State.ore = 2000f;
        s.State.miners.Add(new Miner { id = 99, region = Start, enabled = true, linked = true, build = 0f });
        Assert.AreEqual(1f, s.Invasion.NoiseRate, 0.001f);
        for (int i = 0; i < 4; i++)
        {
            BuildAndFinish(i, 0, BuildingType.Cooler);
            Assert.AreEqual(System.Math.Pow(0.85, i + 1), s.Invasion.NoiseLeft, 0.001f);
        }
    }

    [Test]
    public void Radar_ExtendsAlarm_AndRevealsNextDirections()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Radar);
        Assert.IsTrue(s.Invasion.HasRadar);
        BuildAndFinish(1, 0, BuildingType.Radar);
        Assert.AreEqual(20f, s.Invasion.AlarmDuration, "둘이어도 한 번만");
        var next = s.Invasion.NextDirs;
        s.State.vibration = 100f;
        Run(0.1f);
        CollectionAssert.AreEqual(next, s.State.waveDirs);
        Run(15.5f);
        Assert.AreEqual(Phase.Alarm, s.State.phase, "경보 20초");
        Run(5f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
    }

    [Test]
    public void Enemy_IsSpotted_OnlyInSightOrByActiveRadar()
    {
        s.State.ore = 1000f;
        var near = new Enemy { x = 0f, z = -(s.Config.hqRadius + s.Config.sightRange - 1f) };
        var far = new Enemy { x = 0f, z = -50f };
        Assert.IsTrue(s.Battle.IsSpotted(near));
        Assert.IsFalse(s.Battle.IsSpotted(far), "시야 밖");

        BuildAndFinish(0, 0, BuildingType.Radar);
        Assert.IsTrue(s.Battle.IsSpotted(far), "레이더에 잡힘");
        Assert.IsFalse(s.Battle.IsSpotted(new Enemy { x = 0f, z = -95f }), "레이더 밖");

        s.Map.BuildingAt(Gx(0), Gy(0)).enabled = false;
        Assert.IsFalse(s.Battle.IsSpotted(far), "꺼진 레이더");

        s.State.mechs.Add(new Mech { x = 0f, z = -40f, hp = 1f, maxHp = 1f });
        Assert.IsTrue(s.Battle.IsSpotted(far), "메카 시야");
    }

    [Test]
    public void PowerArea_OnlyFullyInsideWorks_RelayExtends_AndLosingItCutsPower()
    {
        s = new GameSession(new GameConfig());
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Radar);
        var radar = s.Map.BuildingAt(Gx(0), Gy(0));
        Assert.IsFalse(radar.Active, "구역 모서리는 본부 원에 걸치기만 한다");
        Assert.AreEqual(0, s.Power.PowerUsed);

        BuildAndFinish(0, 1, BuildingType.Solar);
        Assert.AreEqual(6, s.Power.GeneratedPower, "이어지지 않은 태양광은 전력을 보태지 못한다");

        BuildAndFinish(2, 2, BuildingType.Relay);
        Run(0.1f);
        Assert.IsTrue(radar.Active);
        Assert.AreEqual(1, s.Power.PowerUsed);
        Assert.AreEqual(10, s.Power.GeneratedPower);
        Building relay = s.Map.BuildingAt(Gx(2), Gy(2)), solar = s.Map.BuildingAt(Gx(0), Gy(1));
        CollectionAssert.AreEqual(new[] { ((Building)null, relay), (relay, solar) }, s.Power.PowerLinks());

        relay.harm = 999f;
        Run(0.2f);
        Assert.IsFalse(radar.Active, "중계기가 부서지면 그 너머가 꺼진다");
        Assert.IsEmpty(s.Power.PowerLinks());
        Assert.AreEqual(6, s.Power.GeneratedPower);
    }

    [Test]
    public void Goals_AdvanceInOrder_SkipWhatIsDone_AndNeverGoBack()
    {
        s.State.ore = 5000f;
        Run(0.1f);
        Assert.AreEqual(0, s.State.goal);
        BuildAndFinish(0, 0, BuildingType.Solar);
        Assert.AreEqual(0, s.State.goal, "먼저 할 일이 남아 있으면 넘어가지 않는다");
        Assert.IsNull(Mine(1, 1));
        Run(0.1f);
        Assert.AreEqual(1, s.State.goal);
        BuildAndFinish(3, 1, BuildingType.Gun);
        Assert.AreEqual(3, s.State.goal, "이미 지은 태양광은 건너뛴다");

        s.State.buildings.Clear();
        s.State.miners.Clear();
        Run(0.1f);
        Assert.AreEqual(3, s.State.goal);

        Assert.IsNull(s.Crew.QueueWorker());
        s.State.defenses = 1;
        s.State.mechs.Add(new Mech { id = 900, type = MechType.Kestrel, hp = 40f, maxHp = 40f });
        Run(0.1f);
        Assert.AreEqual(5, s.State.goal);
        BuildAndFinish(0, 0, BuildingType.RepairBay);
        s.State.ore = 5000f;
        Assert.IsNull(s.Lab.BuyResearch(Research.Mining));
        Run(0.1f);
        Assert.IsNull(s.Goals.GoalText);
        Assert.AreEqual(1, s.Notices.FindAll(n => n.Contains("오래 버티세요")).Count);
        Run(1f);
        Assert.AreEqual(1, s.Notices.FindAll(n => n.Contains("오래 버티세요")).Count, "마지막 알림은 한 번만");
    }

    [Test]
    public void PowerArea_SolarExtends_EvenWhileUpgrading()
    {
        // 레이더는 본부 원 밖이고 태양광 원 안이다
        s = new GameSession(new GameConfig { hq = { powerRange = 15f } });
        s.State.ore = 5000f;
        BuildAndFinish(1, 2, BuildingType.Radar);
        var radar = s.Map.BuildingAt(Gx(1), Gy(2));
        Assert.IsFalse(radar.Active);
        BuildAndFinish(2, 2, BuildingType.Solar);
        Run(0.1f);
        Assert.IsTrue(radar.Active);

        var solar = s.Map.BuildingAt(Gx(2), Gy(2));
        Assert.IsNull(s.Construction.UpgradeBuilding(solar));
        Run(0.5f);
        Assert.IsFalse(solar.Built);
        Assert.IsTrue(radar.Active, "강화하는 동안에도 이어져 있다");
    }

    [Test]
    public void MechFactory_RepairsMechs_NotHq()
    {
        var c = s.Map.BuildingCenter(Bay());
        var m = Spawn(MechType.Bastion, c.x, c.z + 4f);
        m.hp = 100f;
        s.State.hp = 50f;
        Run(5f);
        Assert.AreEqual(100f + 5f * s.Config.Of(BuildingType.RepairBay).repairHps, m.hp, 0.5f);
        Assert.AreEqual(50f, s.State.hp, "본부는 수리 버튼으로만 고친다");
    }

    [Test]
    public void Depot_SpeedsUpNearbyMiners_WithoutMoreOre()
    {
        s.State.ore = 2000f;
        s.Config.hq.power = 20;
        Assert.IsNull(Mine(1, 1));
        Assert.IsNull(Mine(3, 1));
        FinishSites();
        // far는 원에 걸치지만 완전히 들어가지는 않는다
        Miner near = s.Map.MinerAt(Gx(1), Gy(1)), far = s.Map.MinerAt(Gx(3), Gy(1));
        BuildAndFinish(0, 0, BuildingType.Depot);
        BuildAndFinish(1, 0, BuildingType.Depot);
        Assert.AreEqual(2.6f, s.Mining.OreRateOf(near), 0.001f, "둘이 겹쳐도 한 번만");
        Assert.AreEqual(2f, s.Mining.OreRateOf(far), 0.001f);

        near.level = 2;
        float reserve = s.Ore.ReserveOf(near), ore = s.State.totalOreMined, crystal = near.crystalProgress;
        float other = s.Ore.ReserveOf(far), rock = s.Mining.RockIncome;
        Run(1f);
        float dug = reserve - s.Ore.ReserveOf(near);
        Assert.AreEqual(5.2f, dug, 0.01f);
        Assert.AreEqual(1.3f, near.crystalProgress - crystal, 0.01f, "빨리 마르는 만큼 결정도 빨리 찾는다");
        Assert.AreEqual(dug + other - s.Ore.ReserveOf(far) + rock, s.State.totalOreMined - ore, 0.05f, "캔 만큼만 들어온다");

        foreach (var b in s.State.buildings) s.Construction.SetBuildingEnabled(b, false);
        Assert.AreEqual(4f, s.Mining.OreRateOf(near), 0.001f, "꺼진 창고");
    }

    [Test]
    public void Crew_LimitsRunningMiners_NewWorkerRestartsOne()
    {
        s.State.ore = 5000f;
        s.State.defenses = 1;
        Assert.IsNull(s.Construction.ClaimRegion(13));
        BuildAndFinish(0, 0, BuildingType.Solar);
        Mine(1, 3); Mine(1, 2);
        Assert.IsNull(Mine(9, 3)); Assert.IsNull(Mine(9, 2));
        FinishSites();
        Assert.AreEqual(3, s.Crew.CrewUsed, "인원 3명이라 채굴기 4대 중 3대만 가동");
        var waiting = s.State.miners.Find(m => !m.Built);
        Assert.IsFalse(waiting.builder, "놀고 있는 로봇이 없으면 4대째는 짓지 못한다");
        Assert.AreEqual(0, s.Crew.IdleCrew);
        // 채굴기 하나를 세우면 빠진 로봇이 기다리던 채굴기를 짓고 그대로 들어간다
        var pulled = s.State.miners.Find(m => m.Active);
        Assert.IsNull(s.Construction.SetMinerEnabled(pulled, false));
        FinishSites();
        Assert.IsTrue(waiting.Active);
        Assert.AreEqual("작업 로봇 부족 — 본부에서 생산하세요", s.Construction.SetMinerEnabled(pulled, true));
        Assert.IsNull(s.Crew.QueueWorker());
        Run(s.Config.crewTime);
        Assert.AreEqual(4, s.State.crew);
        Assert.IsNull(s.Construction.SetMinerEnabled(pulled, true));
    }

    [Test]
    public void Solar_UpgradeDoublesOutput()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Solar);
        Assert.AreEqual(10, s.Power.PowerSupply);
        Assert.IsNull(s.Construction.UpgradeBuilding(s.Map.BuildingAt(Gx(0), Gy(0))));
        Assert.AreEqual(6, s.Power.PowerSupply, "강화 공사 중에는 공급 없음");
        FinishSites();
        Assert.AreEqual(14, s.Power.PowerSupply);
    }

    [Test]
    public void Solar_DropsAtNight_WithWarningAndNotices()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Solar);
        Assert.IsFalse(s.Day.IsNight);
        Run(s.Config.dayLength - s.Config.nightWarn - s.State.time + 0.5f);
        Assert.Contains("10초 뒤 밤이 됩니다", s.Notices);
        Run(s.Config.nightWarn);
        Assert.IsTrue(s.Day.IsNight);
        Assert.AreEqual(6 + s.Config.Of(BuildingType.Solar).solarNight, s.Power.PowerSupply);
        Assert.Contains("밤이 되었습니다 — 태양광 출력 감소", s.Notices);
        Run(s.Config.nightLength);
        Assert.IsFalse(s.Day.IsNight);
        Assert.AreEqual(6 + s.Config.Of(BuildingType.Solar).solarDay, s.Power.PowerSupply);
    }

    [Test]
    public void Battery_StoresSurplus_CoversNight_ThenRestartsStarvedAtDawn()
    {
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Solar);
        BuildAndFinish(0, 1, BuildingType.Battery);
        BuildAndFinish(1, 0, BuildingType.Gun);
        BuildAndFinish(1, 1, BuildingType.Gun);
        BuildAndFinish(0, 2, BuildingType.Gun);
        BuildAndFinish(1, 2, BuildingType.Gun);
        // 낮: 발전 10, 포탑 4기 8 → 남는 2를 모은다
        Assert.AreEqual(8, s.Power.PowerUsed);
        Run(60f);
        Assert.Greater(s.State.stored, 100f);
        Run(s.Config.dayLength - s.State.time % s.Day.CycleLength + 1f);
        Assert.IsTrue(s.Day.IsNight);
        // 밤: 발전 7에 저장소가 최대 3을 메워 포탑 4기가 모두 돈다
        Assert.AreEqual(8, s.Power.PowerUsed);
        Assert.Less(s.State.stored, s.Config.Of(BuildingType.Battery).batteryCapacity);
        s.State.stored = 0.05f;
        Run(3f);
        Assert.AreEqual(6, s.Power.PowerUsed, "저장 전력이 바닥나면 마지막 포탑이 멈추고, 조금 다시 차도 바로 켜지지 않는다");
        var stopped = s.State.buildings.Find(b => b.type == BuildingType.Gun && !b.enabled);
        Assert.IsTrue(stopped.starved);
        Run(s.Day.SecondsToSwitch + 0.5f);
        Assert.IsFalse(s.Day.IsNight);
        Assert.IsTrue(stopped.enabled, "해가 뜨면 저절로 다시 켜진다");
    }

    [Test]
    public void Rocks_IdleRobotsMineNearestFirst_UntilRegionRunsOut()
    {
        float total = 0f;
        int count = 0;
        for (int i = 0; i < s.State.rocks.Length; i++)
            if (s.State.rocks[i] > 0f && s.Map.RegionOfCell(i % s.Map.GridSide, i / s.Map.GridSide) == Start)
            {
                total += s.State.rocks[i];
                count++;
            }
        Assert.AreEqual(s.Config.rocksPerRegion, count);
        int first = s.Ore.HarvestCell;
        Assert.GreaterOrEqual(first, 0);
        Assert.AreEqual(3f * s.Config.rockRate, s.Mining.RockIncome, 0.001f);
        Run(5f);
        Assert.AreEqual(s.Config.rockOre - 5f * 1.8f, s.State.rocks[first], 0.01f);

        s.State.ore = 1000f;
        s.Config.waveReward = 0f;
        int gx = first % s.Map.GridSide, gy = first / s.Map.GridSide;
        Assert.IsNotNull(s.Construction.Build(gx, gy, BuildingType.Gun), "돌이 남은 자리");
        Assert.IsFalse(s.Construction.CanPlaceMinerAt(gx, gy));
        Assert.Greater(s.State.rocks[first], 0f);
        Assert.AreEqual(1000f, s.State.ore);
        Run(s.State.rocks[first] / 1.8f + 0.2f);
        Assert.IsTrue(s.Construction.CanBuildAt(gx, gy), "다 캔 자리");

        Run(total / 1.8f + 5f);
        Assert.AreEqual(-1, s.Ore.HarvestCell, "개척한 칸의 돌을 다 캤다");
        Assert.AreEqual(0f, s.Mining.RockIncome);
    }

    [Test]
    public void Workers_QueueSpendsOre_StopsAtCap_LandingPadRaisesIt()
    {
        s.State.ore = 40f;
        Assert.AreEqual("광물 10 부족", s.Crew.QueueWorker());
        s.State.ore = 5000f;
        for (int i = 0; i < 3; i++) Assert.IsNull(s.Crew.QueueWorker());
        Assert.AreEqual(5000f - 150f, s.State.ore);
        Assert.AreEqual("로봇 상한 6기 — 격납고를 지으면 4기 늘어납니다", s.Crew.QueueWorker(), "만드는 중인 로봇도 상한에 든다");
        s.Crew.CancelWorker(2);
        Assert.AreEqual(5000f - 100f, s.State.ore);
        Run(s.Config.crewTime * 2f + 0.1f);
        Assert.AreEqual(5, s.State.crew);
        Run(60f);
        Assert.AreEqual(5, s.State.crew, "저절로 늘지 않는다");

        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.LandingPad);
        Assert.AreEqual(10, s.Crew.CrewCap);
        for (int i = 0; i < 5; i++) Assert.IsNull(s.Crew.QueueWorker());
        Assert.AreEqual("대기열은 5기까지입니다", s.Crew.QueueWorker());
        s.Construction.DemolishBuilding(s.Map.BuildingAt(Gx(0), Gy(0)));
        Assert.AreEqual(5, s.State.crew, "상한이 줄어도 있던 로봇은 남는다");
    }

    [Test]
    public void Workers_MechCrewCountsTowardCap()
    {
        var bay = Bay();
        s.State.crew = 6;
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Bastion));
        Assert.AreEqual(4, s.State.crew);
        Assert.AreEqual(6, s.Crew.CrewTotal, "생산 중인 메카에 들어간 로봇");
        Assert.IsNotNull(s.Crew.QueueWorker());
        Run(s.Config.mechs[1].buildTime + 0.1f);
        Assert.AreEqual(6, s.Crew.CrewTotal, "출격한 메카에 탄 로봇");
        Assert.IsNotNull(s.Crew.QueueWorker());
        s.State.mechs[0].hp = -100f;
        Run(0.1f);
        Assert.AreEqual(4, s.Crew.CrewTotal);
        Assert.IsNull(s.Crew.QueueWorker(), "잃은 만큼 다시 뽑는다");
    }

    [Test]
    public void Workers_LastOneGone_OneIsFreeEvenAtCap_ButCannotBoardAMech()
    {
        var bay = Bay();
        s.State.crew = 0;
        s.State.ore = 0f;
        for (int i = 0; i < 3; i++) Spawn(MechType.Bastion, 12f, 5f * i);
        Assert.AreEqual(s.Crew.CrewCap, s.Crew.CrewTotal);
        Assert.IsNull(s.Crew.QueueWorker());
        s.Crew.CancelWorker(0);
        Assert.AreEqual(0f, s.State.ore, "공짜 로봇은 취소해도 돌려받지 않는다");
        Assert.IsNull(s.Crew.QueueWorker());
        Assert.IsNotNull(s.Crew.QueueWorker(), "공짜는 한 기뿐");
        Run(s.Config.crewTime);
        Assert.AreEqual(1, s.State.crew);
        s.State.ore = 5000f;
        Assert.IsNotNull(s.Factory.QueueMech(bay, MechType.Kestrel), "상한을 넘긴 로봇으로 메카를 늘릴 수 없다");
        BuildAndFinish(0, 2, BuildingType.LandingPad);
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Kestrel));
    }

    [Test]
    public void WorkerUpkeep_IdleRobotsRunOnLeftoverPower_FirstThreeAreFree()
    {
        s.State.ore = 5000f;
        Assert.AreEqual(0, s.Power.PowerUsed, "시작 로봇 3기는 본부가 충전한다");
        s.State.crew = 6;
        Assert.AreEqual(3, s.Power.PowerUsed);
        BuildAndFinish(0, 0, BuildingType.Gun);
        BuildAndFinish(1, 0, BuildingType.Gun);
        Run(0.1f);
        Assert.IsTrue(s.Map.BuildingAt(Gx(1), Gy(0)).enabled, "돌 캐던 로봇이 전력을 포탑에 내준다");
        Assert.AreEqual(6, s.Power.PowerUsed);
        Assert.AreEqual(1, s.State.crewOff);
        Assert.AreEqual(5f * s.Config.rockRate, s.Mining.RockIncome, 0.001f);

        BuildAndFinish(2, 0, BuildingType.Gun);
        Run(0.1f);
        Assert.AreEqual(3, s.State.crewOff);
        Assert.AreEqual(3, s.Crew.IdleCrew, "전력이 없어도 3기는 움직인다");
        s.Config.baseCrewCap = 7;
        Assert.IsNull(s.Crew.QueueWorker(), "뽑는 것은 막지 않는다");
        Run(s.Config.crewTime);
        Assert.Contains("작업 로봇 완성 — 전력 부족으로 대기", s.Notices);

        BuildAndFinish(0, 2, BuildingType.Solar);
        Run(0.1f);
        Assert.AreEqual(0, s.State.crewOff, "전력이 생기면 저절로 움직인다");
    }

    [Test]
    public void WorkerUpkeep_MinerTakesASleepingRobot_AndCountsItsPower()
    {
        s.State.ore = 5000f;
        Mine(1, 3); Mine(1, 2);
        FinishSites();
        BuildAndFinish(0, 0, BuildingType.Gun);
        s.State.crew = 2;
        s.Config.freeCrew = 0;
        Run(0.1f);
        Assert.AreEqual(1, s.Crew.CrewUsed, "공급 6: 포탑 2 + 채굴기 2 + 로봇 1, 둘째 채굴기는 로봇까지 3이 더 든다");
        Assert.AreEqual(0, s.State.crewOff, "남은 1로 다른 로봇은 돌을 캔다");
        Assert.AreEqual(6, s.Power.PowerUsed);
        var off = s.State.miners.Find(m => !m.enabled);
        Assert.AreEqual("전력 2 부족", s.Construction.SetMinerEnabled(off, true));
        s.Config.hq.power = 4;
        Run(0.1f);
        s.Config.hq.power = 8;
        Run(0.1f);
        Assert.AreEqual(2, s.Crew.CrewUsed);
        Assert.AreEqual(8, s.Power.PowerUsed);
    }

    [Test]
    public void WorkerUpkeep_FullPower_SleepingRobotStillBuildsSolar()
    {
        s.State.ore = 5000f;
        Mine(1, 3); Mine(1, 2);
        FinishSites();
        s.Config.freeCrew = 2;
        s.Config.hq.power = 4;
        Run(0.1f);
        Assert.AreEqual(2, s.Crew.CrewUsed);
        Assert.AreEqual(1, s.State.crewOff);
        s.Config.hq.power = 5;
        Run(0.1f);
        float fromRock = s.Construction.WalkTime(Gx(0), Gy(0));
        s.Config.hq.power = 4;
        Run(0.1f);
        Assert.AreNotEqual(fromRock, s.Construction.WalkTime(Gx(0), Gy(0)), "멈춘 로봇은 돌이 아니라 본부에서 출발한다");
        BuildAndFinish(0, 0, BuildingType.Solar);
        Run(0.1f);
        Assert.IsTrue(s.Map.BuildingAt(Gx(0), Gy(0)).Built, "전력이 꽉 차도 태양광은 지을 수 있다");
        Assert.AreEqual(2, s.Crew.CrewUsed, "짓는 동안 채굴기를 끄지 않는다");
        Assert.AreEqual(0, s.State.crewOff);
    }

    [Test]
    public void WorkerUpkeep_BatteryNight_DoesNotFlicker()
    {
        s.State.ore = 5000f;
        // 낮 공급 10, 밤 7, 사용 9: 밤에는 초당 2씩 꺼내 쓰다가 20초 만에 바닥난다
        s.Config.Of(BuildingType.Battery).batteryCapacity = 40f;
        BuildAndFinish(0, 0, BuildingType.Battery);
        BuildAndFinish(0, 2, BuildingType.Solar);
        BuildAndFinish(2, 0, BuildingType.Gun);
        BuildAndFinish(3, 0, BuildingType.Gun);
        s.State.crew = 8;
        int changes = 0, last = s.State.crewOff;
        while (s.State.time < 200f)
        {
            s.Tick(s.Config.tick);
            if (s.State.crewOff != last) changes++;
            last = s.State.crewOff;
            Assert.IsTrue(s.State.buildings.TrueForAll(b => b.Active), "포탑이 먼저다");
        }
        Assert.AreEqual(2, changes, "바닥날 때 한 번 멈추고 아침에 한 번 움직인다");
        Assert.AreEqual(0, s.State.crewOff);
    }

    [Test]
    public void WorkerUpkeep_SleepingRobotCanBoardAMech()
    {
        var bay = Bay();
        s.State.crew = 6;
        s.Config.hq.power = -2;
        Run(0.1f);
        Assert.AreEqual(3, s.State.crewOff);
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Bastion));
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Bastion));
        Assert.AreEqual(2, s.State.crew);
        Assert.AreEqual(0, s.State.crewOff);
        Assert.AreEqual(2, s.Crew.IdleCrew);
    }

    // ───── 메카 ─────

    Building Bay()
    {
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Solar);
        BuildAndFinish(2, 0, BuildingType.RepairBay);
        return s.Map.BuildingAt(Gx(2), Gy(0));
    }

    Mech Spawn(MechType t, float x, float z)
    {
        var m = new Mech { id = s.State.nextId++, type = t, x = x, z = z, hp = s.Config.mechs[(int)t].hp, maxHp = s.Config.mechs[(int)t].hp };
        s.State.mechs.Add(m);
        return m;
    }

    Enemy Scout(float x, float z, float hp, float speed = 0f)
    {
        var e = new Enemy { id = s.State.nextId++, x = x, z = z, hp = hp, maxHp = hp, speed = speed, damage = 5 };
        s.State.enemies.Add(e);
        return e;
    }

    Enemy Monster(MonsterType t, float x, float z, float hp = 999f)
    {
        var e = Scout(x, z, hp, s.Config.monsterSpeed[(int)t]);
        e.type = t;
        e.targetBlock = (int)((z + s.Map.HalfWorld) / 5f) * s.Map.BlocksPerSide + (int)((x + s.Map.HalfWorld) / 5f);
        s.State.phase = Phase.Combat;
        return e;
    }

    Building BuiltAt(int lx, int ly, BuildingType type)
    {
        s.State.ore = 1000f;
        Assert.IsNull(s.Construction.Build(Gx(lx), Gy(ly), type));
        var b = s.Map.BuildingAt(Gx(lx), Gy(ly));
        b.build = 0f;
        b.enabled = s.Power.IsPassive(type);
        return b;
    }

    [Test]
    public void Spawn_WaitsAtMonsterCap_AndRefillsAsMonstersDie()
    {
        s.Config.maxMonsters = 2;
        s.State.phase = Phase.Combat;
        for (int i = 0; i < 5; i++) s.State.spawnQueue.Add(new PendingSpawn { hp = 1000f });
        Run(1f);
        Assert.AreEqual(2, s.State.enemies.Count);
        Assert.AreEqual(3, s.State.spawnQueue.Count);
        s.State.enemies[0].hp = 0f;
        Run(0.5f);
        Assert.AreEqual(2, s.State.enemies.Count, "빈자리를 채운다");
        Assert.AreEqual(2, s.State.spawnQueue.Count);
        Assert.AreEqual(Phase.Combat, s.State.phase, "대기 중인 몬스터가 있으면 침공이 끝나지 않는다");
    }

    [Test]
    public void LongCombat_BringsNextWave_WhileSurvivorStays()
    {
        var gun = BuiltAt(4, 7, BuildingType.Gun);
        gun.enabled = false;
        gun.harm = 10f;
        s.State.phase = Phase.Combat;
        s.State.waveNumber = 1;
        var survivor = new Enemy { id = 999, x = 90f, z = 90f, hp = 1e6f, maxHp = 1e6f };
        s.State.enemies.Add(survivor);
        Run(s.Config.combatLimit - 1f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Run(1.5f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
        Assert.AreEqual(2, s.State.waveNumber);
        Assert.AreEqual(0, s.State.defenses, "적이 남았으면 막은 것으로 치지 않는다");
        Run(s.Config.alarmDuration);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Assert.Contains(survivor, s.State.enemies);
        Assert.Greater(s.State.enemies.Count + s.State.spawnQueue.Count, 1);
        Assert.AreEqual(10f, gun.harm, 0.01f, "적이 남은 동안에는 경보 중에도 회복하지 않는다");
    }

    [Test]
    public void Wave_MixesMonsterTypes_SwarmFirst()
    {
        s.State.waveNumber = 2;
        s.State.survived = 300f;
        s.State.vibration = 100f;
        Run(15.1f);
        float hp = s.State.waveHp;
        var q = new System.Collections.Generic.List<(MonsterType type, float hp)>();
        foreach (var e in s.State.enemies) q.Add((e.type, e.maxHp));
        foreach (var p in s.State.spawnQueue) q.Add((p.type, p.hp));
        Assert.AreEqual(10, q.Count);
        for (int i = 0; i < 4; i++) Assert.AreEqual((MonsterType.Nibbler, hp), q[i]);
        for (int i = 4; i < 6; i++) Assert.AreEqual((MonsterType.Flapper, hp * 0.9f), q[i]);
        for (int i = 6; i < 9; i++) Assert.AreEqual((MonsterType.Spitter, hp * 1.25f), q[i]);
        Assert.AreEqual((MonsterType.Stomper, hp * 5f), q[9]);
    }

    [Test]
    public void Spitter_DestroysStructureFromRange_WithoutRefund_ThenMovesOn()
    {
        var solar = BuiltAt(4, 7, BuildingType.Solar);
        var c = s.Map.BuildingCenter(solar);
        var e = Monster(MonsterType.Spitter, c.x, c.z + 9f);
        Run(1f);
        Assert.Greater(solar.harm, 0f);
        float z = e.z, income = s.State.ore;
        Assert.Greater(z - (c.z + 2.5f), 5f, "사거리 밖으로 다가가지 않는다");
        Run(3f);
        Assert.AreEqual(z, e.z, 0.001f, "쏘는 동안 멈춘다");
        Run(26f);
        Assert.IsFalse(s.State.buildings.Contains(solar));
        Assert.Contains("태양광 패널 파괴", s.Notices);
        Assert.Less(s.State.ore, income + 29f * 3f * s.Config.rockRate + 1f, "파괴는 환급이 없다");
        Assert.Less(e.z, z, "부순 뒤 다시 전진한다");
    }

    [Test]
    public void Mech_InRangeOfSpitter_TakesDamage()
    {
        var m = Spawn(MechType.Bastion, 20f, 0f);
        Monster(MonsterType.Spitter, 26f, 0f);
        Run(1f);
        Assert.AreEqual(m.maxHp - s.Config.monsterDps[1], m.hp, 0.01f);
    }

    [Test]
    public void Bastion_DrawsFireFromCloserStructures_OtherMechsDoNot()
    {
        var solar = BuiltAt(4, 7, BuildingType.Solar);
        var c = s.Map.BuildingCenter(solar);
        var e = Monster(MonsterType.Spitter, c.x, c.z + 6f);
        var kestrel = Spawn(MechType.Kestrel, c.x, c.z + 12.5f);
        Assert.AreSame(solar, s.Battle.TargetOf(e).Value.building, "더 먼 레인저는 무시한다");
        kestrel.hp = 0f;
        var bastion = Spawn(MechType.Bastion, c.x, c.z + 12.5f);
        Assert.AreSame(bastion, s.Battle.TargetOf(e).Value.mech);
        bastion.z = c.z + 13.5f;
        Assert.AreSame(solar, s.Battle.TargetOf(e).Value.building, "사거리 밖의 가디언은 끌어오지 못한다");
    }

    [Test]
    public void Stomper_And_Spitter_StopInsideHqCannonRange_AndKeepHitting()
    {
        foreach (var t in new[] { MonsterType.Spitter, MonsterType.Stomper, MonsterType.Flapper })
        {
            SetUp();
            var e = Monster(t, 2.5f, 12f);
            Run(6f);
            float hp = s.State.hp;
            Run(2f);
            Assert.AreEqual(hp - 2f * s.Config.monsterDps[(int)t], s.State.hp, 0.05f);
            Assert.Contains(e, s.State.enemies, "부딪혀 사라지지 않는다");
            Assert.Less(e.hp, 999f, "포탑이 없어도 본부 포가 닿는다");
            StringAssert.Contains(Names.Of(t), s.State.lastDamageCause);
        }
    }

    [Test]
    public void Flapper_SpawnsWithoutPath_AndFliesStraightToHq()
    {
        s.State.waveNumber = 2;
        s.State.survived = 300f;
        s.State.vibration = 100f;
        Run(24f);
        var spawned = s.State.enemies.FindAll(x => x.type == MonsterType.Flapper);
        Assert.AreEqual(2, spawned.Count);
        foreach (var f in spawned) Assert.AreEqual(-1, f.targetBlock, "길 블록을 받지 않는다");

        SetUp();
        var e = Monster(MonsterType.Flapper, 31f, 23f);
        e.targetBlock = -1;
        var hq = s.Map.HqPos;
        float slope = (e.z - hq.z) / (e.x - hq.x);
        Run(2f);
        Assert.Less(e.x, 25f);
        Assert.AreEqual(slope, (e.z - hq.z) / (e.x - hq.x), 0.001f, "본부로 곧장 난다");
    }

    [Test]
    public void Nibbler_BitesThroughBlockingStructure_InsteadOfWalkingThrough()
    {
        var solar = BuiltAt(4, 7, BuildingType.Solar);
        var c = s.Map.BuildingCenter(solar);
        var e = Monster(MonsterType.Nibbler, c.x, c.z + 5f);
        e.targetBlock = solar.gy / 2 * s.Map.BlocksPerSide + solar.gx / 2;
        Run(5f);
        Assert.Greater(solar.harm, 0f);
        Assert.Greater(e.z, c.z + 2.5f, "시설 안으로 들어가지 않는다");
    }

    [Test]
    public void Structures_RecoverOnlyOutsideCombat_AndMinersCanBeDestroyed()
    {
        Assert.IsNull(Mine(1, 3));
        var gun = BuiltAt(4, 7, BuildingType.Gun);
        gun.harm = 10f;
        s.State.phase = Phase.Combat;
        s.State.spawnQueue.Add(new PendingSpawn { hp = 1f, at = 999f });
        Run(2f);
        Assert.AreEqual(10f, gun.harm, 0.01f);
        s.State.phase = Phase.Maintenance;
        Run(2f);
        Assert.AreEqual(10f - 2f * s.Config.structureRepairHps, gun.harm, 0.01f);
        s.State.miners[0].harm = s.Config.miner.hp;
        Run(0.1f);
        Assert.IsEmpty(s.State.miners);
        Assert.AreEqual(3, s.State.crew, "작업 로봇은 살아남는다");
    }

    [Test]
    public void Mech_QueueSpendsOreAndCrew_ProducesAtBayFront_CancelRefunds()
    {
        var bay = Bay();
        Assert.AreEqual("이 시설에서는 만들 수 없습니다", s.Factory.QueueMech(s.Map.BuildingAt(Gx(0), Gy(0)), MechType.Kestrel));
        float ore = s.State.ore;
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Kestrel));
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Bastion));
        Assert.AreEqual(ore - s.Config.mechs[0].ore - s.Config.mechs[1].ore, s.State.ore);
        Assert.AreEqual(0, s.State.crew, "인원은 생산을 걸 때 메카로 넘어간다");
        s.State.crystals = s.Config.mechs[2].crystal;
        Assert.AreEqual("작업 로봇 2기 부족", s.Factory.QueueMech(bay, MechType.Cinder));
        s.Factory.CancelMech(bay, 1);
        Assert.AreEqual(ore - s.Config.mechs[0].ore, s.State.ore);
        Assert.AreEqual(2, s.State.crew);
        Run(s.Config.mechs[0].buildTime + 0.1f);
        Assert.AreEqual(1, s.State.mechs.Count);
        var m = s.State.mechs[0];
        Assert.AreEqual(MechType.Kestrel, m.type);
        int mx = (int)((m.x + s.Map.HalfWorld) / s.Config.cellSize), my = (int)((m.z + s.Map.HalfWorld) / s.Config.cellSize);
        Assert.IsTrue(s.Map.BuildingAt(mx, my) == null && !s.Map.IsReservedCell(mx, my), "시설·본부 밖 빈 칸에서 나온다");
        var c = s.Map.BuildingCenter(bay);
        Assert.Less(ColonyMap.Dist(m.x, m.z, c.x, c.z), 6f, "메카 공장 바로 옆");
        Assert.Contains("레인저 출격", s.Notices);
        Assert.AreEqual(2 + 1, s.Power.PowerUsed, "메카 공장 2 + 레인저 1");
    }

    [Test]
    public void Mech_PowerShortageParksIt_ThenRestartsAtDawn()
    {
        var bay = Bay();
        var m = Spawn(MechType.Bastion, 12f, 0f);
        BuildAndFinish(1, 0, BuildingType.Gun);
        BuildAndFinish(0, 2, BuildingType.Gun);
        BuildAndFinish(1, 2, BuildingType.Gun);
        Assert.AreEqual(2 + 2 + 6, s.Power.PowerUsed);
        Run(s.Day.SecondsToSwitch + 0.5f);
        Assert.IsTrue(s.Day.IsNight);
        // 밤 공급 7: 메카(2)와 마지막 포탑(2)을 끄면 6, 다시 켤 여유가 없다
        Assert.AreEqual(6, s.Power.PowerUsed);
        Assert.IsFalse(m.enabled);
        Assert.IsTrue(m.starved);
        Scout(12f, 2f, 100f);
        Assert.IsNull(s.Squad.TargetOf(m), "멈춘 메카는 쏘지 않는다");
        Run(s.Day.SecondsToSwitch + 0.5f);
        Assert.IsTrue(m.enabled, "해가 뜨면 다시 움직인다");
        Assert.IsNotNull(s.Squad.TargetOf(m));
    }

    [Test]
    public void Mech_KestrelShootsOne_CinderBurnsCluster()
    {
        var kestrel = Spawn(MechType.Kestrel, 12f, 0f);
        Spawn(MechType.Cinder, -12f, 0f);
        var far = Scout(12f, 8f, 2f * s.Config.mechs[0].dps);
        var a = Scout(-12f, 4f, 10f);
        var b = Scout(-11f, 5.5f, 10f);
        var c = Scout(-13f, 4.5f, 10f);
        var outside = Scout(-12f, 9.5f, 10f);
        Assert.AreSame(far, s.Squad.TargetOf(kestrel));
        Run(2.1f);
        foreach (var e in new[] { far, a, b, c }) Assert.IsFalse(s.State.enemies.Contains(e));
        Assert.IsTrue(s.State.enemies.Contains(outside), "사거리와 화염 범위 밖");
    }

    [Test]
    public void Mech_BastionHoldsScouts_AndLosesCrewWhenDestroyed()
    {
        var bastion = Spawn(MechType.Bastion, 0f, -12f);
        var e = Scout(0f, -13f, 999f, 2f);
        Run(3f);
        Assert.AreEqual(-13f, e.z, 0.001f, "막힌 정찰병은 제자리");
        Assert.AreEqual(s.Config.mechs[1].hp - 3f * s.Config.monsterDps[0], bastion.hp, 0.01f);
        int crew = s.State.crew;
        bastion.hp = 1f;
        Run(1f);
        Assert.IsFalse(s.State.mechs.Contains(bastion));
        Assert.AreEqual(crew, s.State.crew, "파괴된 메카의 인원은 돌아오지 않는다");
        Assert.Contains("가디언 파괴 — 작업 로봇 2기 손실", s.Notices);
        Run(1f);
        Assert.Greater(e.z, -13f, "막던 메카가 사라지면 다시 움직인다");
    }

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
    public void Mech_OrderMove_TakesTheShortestWayAroundBuildings()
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
                        if (j < 0 || steps[j] >= 0 || Solid(j)) continue;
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
                foreach (int cell in m.path) Assert.IsFalse(Solid(cell), $"시드 {seed}: 시설을 지나지 않는다");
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
    public void Mech_BuildingPlacedOnThePath_OrOnTheMech_IsAvoided()
    {
        s.State.ore = 5000f;
        var c = s.Map.CellCenter(Gx(1), Gy(1));
        var end = s.Map.CellCenter(Gx(1), Gy(4));
        var m = Spawn(MechType.Kestrel, c.x, c.z);
        s.Squad.OrderMove(m, end.x, end.z);
        Run(0.1f);
        Assert.IsNull(s.Construction.Build(Gx(1), Gy(2), BuildingType.Gun));
        RunOutsideBuildings(m, 10f);
        Assert.IsFalse(m.moving);
        Assert.AreEqual(end.z, m.z, 0.01f, "걷는 사이 생긴 시설을 돌아간다");

        Assert.IsNull(s.Construction.Build(Gx(1), Gy(4), BuildingType.Gun));
        Run(3f);
        Assert.IsFalse(m.moving);
        RunOutsideBuildings(m, 0.5f);
    }

    [Test]
    public void Mech_OrderAttack_PrefersTargetAndChases_UntilItDies()
    {
        // 본부에서 14보다 먼 적은 speed와 상관없이 달려오므로 모두 그 안에 세운다
        var m = Spawn(MechType.Kestrel, 12f, 0f);
        var near = Scout(12f, 3f, 999f);
        var far = Scout(8f, 8f, 999f);
        Assert.AreSame(near, s.Squad.TargetOf(m));
        s.Squad.OrderAttack(m, far);
        Assert.AreSame(far, s.Squad.TargetOf(m), "더 가까운 적이 있어도 지정한 적을 쏜다");

        (far.x, far.z) = (-12f, 0f);
        Assert.AreSame(near, s.Squad.TargetOf(m), "쫓는 동안에는 사거리 안의 다른 적을 쏜다");
        Run(12f);
        Assert.AreSame(far, s.Squad.TargetOf(m), "쫓아가 사거리에 넣는다");
        Assert.IsFalse(m.moving);

        (far.x, far.z) = (0f, -13f);
        Assert.IsNull(s.Squad.TargetOf(m));
        Run(8f);
        Assert.AreSame(far, s.Squad.TargetOf(m), "멈춘 뒤 달아나도 다시 쫓는다");

        far.hp = 0.1f;
        Run(0.3f);
        Assert.AreEqual(0, m.attackId);
        Assert.IsFalse(m.moving);

        s.Squad.OrderAttack(m, near);
        s.Squad.OrderMove(m, 12f, 5f);
        Assert.AreEqual(0, m.attackId, "이동 명령은 공격 명령을 지운다");
    }

    [Test]
    public void Mech_BastionOrderedToAttack_ClosesInToBlock()
    {
        var m = Spawn(MechType.Bastion, 12f, 0f);
        var e = Scout(6f, 11f, 999f);
        s.Squad.OrderAttack(m, e);
        Run(12f);
        Assert.AreSame(m, s.Battle.ContactOf(e, out bool blocked));
        Assert.IsTrue(blocked);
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
    public void RangedMonster_LetsMeleeLead_ButDoesNotWaitAlone([Values(MonsterType.Spitter, MonsterType.Flapper)] MonsterType ranged,
        [Values(MonsterType.Nibbler, MonsterType.Stomper)] MonsterType melee)
    {
        Enemy Ranged()
        {
            var e = Monster(ranged, 2.5f, -12.5f);
            if (ranged == MonsterType.Flapper) e.targetBlock = -1;
            return e;
        }
        var behind = Ranged();
        var front = Monster(melee, 2.5f, -13.5f);
        front.damage = 0;
        Run(3f);
        Assert.Less(s.Map.DistToHq(front), s.Map.DistToHq(behind), "근접이 앞질러 나간다");

        s.State.enemies.Clear();
        var alone = Ranged();
        var elsewhere = Monster(melee, 12.5f, 2.5f);
        elsewhere.dir = 1;
        float d = s.Map.DistToHq(alone);
        Run(0.5f);
        Assert.AreEqual(s.Config.monsterSpeed[(int)ranged] * 0.5f, d - s.Map.DistToHq(alone), 0.1f, "같은 방향에 근접이 없으면 제 속도로 온다");
    }

    [Test]
    public void Mechs_OrderedTogether_FormUp_WithBastionTowardTheEnemy()
    {
        var back = Spawn(MechType.Kestrel, 11f, -6f);
        var back2 = Spawn(MechType.Kestrel, 14f, -6f);
        var middle = Spawn(MechType.Cinder, 12f, -9f);
        var front = Spawn(MechType.Bastion, 12f, -12f);
        s.Squad.OrderMove(s.State.mechs, 12f, 6f);
        Run(12f);
        Assert.IsFalse(s.State.mechs.Exists(m => m.moving));
        Assert.Greater(front.z, middle.z + 1.5f, "적이 없으면 가는 쪽이 앞이다");
        Assert.Greater(middle.z, back.z + 1.5f);
        Assert.AreEqual(back.z, back2.z, 0.6f, "같은 메카는 한 줄에 선다");
        Assert.Less(back.x, back2.x, "좌우 순서를 지킨다");

        Scout(12f, 13f, 9999f);
        s.Squad.OrderMove(s.State.mechs, 12f, -6f);
        Run(12f);
        Assert.Greater(front.z, middle.z + 1.5f, "물러서도 가디언이 적 쪽에 선다");
        Assert.Greater(middle.z, back.z + 1.5f);
    }

    [Test]
    public void Mechs_OrderedToAttackTogether_MeleeClosesIn_RangedKeepsDistance()
    {
        // 원거리가 앞에 있어도 가디언이 지나쳐 파고든다
        var ranger = Spawn(MechType.Kestrel, 12f, 0f);
        var inferno = Spawn(MechType.Cinder, 14f, -1f);
        var guardian = Spawn(MechType.Bastion, 12f, -4f);
        var e = Scout(8f, 11f, 9999f);
        foreach (var m in s.State.mechs) s.Squad.OrderAttack(m, e);
        Run(15f);
        float D(Mech m) => ColonyMap.Dist(m.x, m.z, e.x, e.z);
        Assert.LessOrEqual(D(guardian), s.Config.mechs[(int)MechType.Bastion].block);
        Assert.Greater(D(inferno), D(guardian) + 1.5f);
        Assert.Greater(D(ranger), D(inferno) + 0.5f);
        foreach (var m in s.State.mechs) Assert.AreSame(e, s.Squad.TargetOf(m), $"{m.type}");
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

    [Test]
    public void Builders_TakeSitesInOrderPlaced_IncludingUpgrades()
    {
        s.State.ore = 5000f;
        s.State.crystals = s.Config.Of(BuildingType.Gun).upgradeCrystal;
        BuildAndFinish(0, 0, BuildingType.Gun);
        var gun = s.Map.BuildingAt(Gx(0), Gy(0));
        s.State.crew = 0;
        ClearRocks(1, 0);
        Assert.IsNull(s.Construction.Build(Gx(1), Gy(0), BuildingType.Solar));
        Assert.IsNull(s.Construction.UpgradeBuilding(gun));
        Mine(1, 3);
        var solar = s.Map.BuildingAt(Gx(1), Gy(0));
        var miner = s.State.miners[0];
        s.State.crew = 1;
        Run(0.1f);
        Assert.IsTrue(solar.builder);
        Assert.IsFalse(gun.builder || miner.builder);
        s.State.crew = 2;
        Run(0.1f);
        Assert.IsTrue(gun.builder, "강화도 주문한 순서를 따른다");
        Assert.IsFalse(miner.builder, "채굴기라고 먼저 짓지 않는다");
    }

    // ───── 절차적 지형 ─────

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
