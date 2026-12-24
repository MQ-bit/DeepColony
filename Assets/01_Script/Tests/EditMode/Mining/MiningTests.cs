using DeepColony.Core;
using NUnit.Framework;

public class MiningTests : SessionTestBase
{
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
    public void VeinMiner_ProducesOneAndHalfTimes()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        Assert.AreEqual(3f, s.Mining.OreIncome - s.Mining.RockIncome, 0.001f);
    }

    [Test]
    public void CrystalVein_OnlyInOuterRegions_DeepMinerDigsOneCrystalPerFiveSeconds()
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
        var miner = s.Map.MinerAt(gx, gy);
        Assert.IsTrue(miner.crystal);
        FinishSites();
        Assert.Greater(s.Mining.OreRateOf(miner), 0f, "결정맥 위에서도 광물을 캔다");
        Assert.AreEqual(0f, s.Mining.CrystalsPerMinute, "깊이 파기 전에는 결정을 캐지 않는다");
        Assert.IsNull(s.Construction.UpgradeMiner(miner));
        FinishSites();
        Run(10f);
        Assert.AreEqual(2, s.State.crystals);
    }

    [Test]
    public void Miner_NeverRunsOut()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        Assert.AreEqual(3f, s.Mining.OreRateAt(gx, gy), 0.001f);
        Assert.AreEqual(2f, s.Mining.OreRateAt(Gx(0), Gy(0)), 0.001f, "맨땅");
        Assert.IsNull(s.Construction.PlaceMiner(gx, gy));
        FinishSites();
        var m = s.Map.MinerAt(gx, gy);
        KeepMining(600f);
        Assert.AreSame(m, s.Map.MinerAt(gx, gy));
        Assert.AreEqual(3f * s.Lab.MineGain, s.Mining.OreRateOf(m), 0.001f);
    }

    [Test]
    public void UpgradedMiner_DigsFaster_FindsCrystals_AndShakesMore()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        var m = s.Map.MinerAt(gx, gy);
        float before = s.Mining.OreRateOf(m), noise = s.Invasion.NoiseOf(m);
        s.Config.hq.power = 99;
        Assert.IsNull(s.Construction.UpgradeMiner(m));
        FinishSites();
        Assert.AreEqual(before * 2f, s.Mining.OreRateOf(m), 0.001f);
        Assert.AreEqual(noise * 2f, s.Invasion.NoiseOf(m), 0.001f);
        int crystals = s.State.crystals;
        KeepMining(61f);
        Assert.AreEqual(crystals + 2, s.State.crystals, "30초마다 하나");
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
        s.Config.waveReward = s.Config.waveRewardSeconds = 0f;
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

        int vein = s.Ore.DigCell;
        Assert.AreEqual(Deposit.Vein, s.Ore.DepositAt(vein % s.Map.GridSide, vein / s.Map.GridSide), "돌이 없으면 빈 광맥으로 간다");
        Assert.AreEqual(0.5f * s.Crew.IdleCrew * s.Config.rockRate, s.Mining.HandIncome, 0.001f);
        s.State.ore = 1000f;
        Assert.IsNull(s.Construction.PlaceMiner(vein % s.Map.GridSide, vein / s.Map.GridSide));
        Assert.AreNotEqual(vein, s.Ore.DigCell, "채굴기를 놓은 광맥은 손으로 캐지 않는다");
    }

    [Test]
    public void FirstRock_IsMinedBeforeNearerOnes_ThenBackToTheNearest()
    {
        int nearest = s.Ore.HarvestCell, side = s.Map.GridSide;
        int far = System.Array.FindLastIndex(s.State.rocks, r => r > 0f);
        Assert.IsNotNull(s.Mining.MineFirst(far % side, far / side), "개척하지 않은 칸의 돌");
        int pick = -1;
        for (int i = 0; i < s.State.rocks.Length; i++)
            if (i != nearest && s.State.rocks[i] > 0f && s.Map.RegionOfCell(i % side, i / side) == Start) pick = i;
        float income = s.Mining.RockIncome;
        Assert.IsNull(s.Mining.MineFirst(pick % side, pick / side));
        Assert.AreEqual(pick, s.Ore.HarvestCell);
        Assert.AreEqual(income, s.Mining.RockIncome, "캐는 속도는 그대로다");
        Run(1f);
        Assert.Less(s.State.rocks[pick], s.Config.rockOre);
        Assert.AreEqual(s.Config.rockOre, s.State.rocks[nearest]);
        Run(s.Config.rockOre / income + 1f);
        Assert.AreEqual(0f, s.State.rocks[pick]);
        Assert.AreEqual(nearest, s.Ore.HarvestCell, "다 캐면 가까운 돌로 돌아간다");
        Assert.IsNotNull(s.Mining.MineFirst(pick % side, pick / side), "돌이 없는 자리");
    }

    [Test]
    public void Refinery_TurnsOreIntoCrystals_WaitsWhenPoor_AndDoublesWhenUpgraded()
    {
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Depot);
        var b = s.State.buildings[0];
        var stats = s.Config.Of(BuildingType.Depot);
        s.State.crew = 0;
        s.State.ore = stats.crystalOre * 2f;
        int crystals = s.State.crystals;
        Run(stats.crystalInterval + 0.2f);
        Assert.AreEqual(crystals + 1, s.State.crystals);
        Assert.AreEqual(stats.crystalOre, s.State.ore, 0.01f);

        s.State.ore = stats.crystalOre - 1f;
        Run(stats.crystalInterval * 2f);
        Assert.AreEqual(crystals + 1, s.State.crystals, "광물이 모자라면 기다린다");
        s.State.ore = stats.crystalOre;
        Run(0.1f);
        Assert.AreEqual(crystals + 2, s.State.crystals, "기다린 만큼 몰아서 만들지 않는다");

        s.State.ore = 5000f;
        Assert.IsNull(s.Construction.SetBuildingEnabled(b, false));
        Run(stats.crystalInterval * 2f);
        Assert.AreEqual(crystals + 2, s.State.crystals, "끄면 멈춘다");
        Assert.AreEqual(stats.crystalInterval / 2f, s.Mining.RefineTime(2));
        Assert.IsNull(s.Construction.UpgradeBuilding(b));
    }

    [Test]
    public void Refinery_UpgradesSeveralLevels_EachFasterAndDearer_WhileOthersStopAtOne()
    {
        s.Config.hq.power = 99;
        s.State.ore = 50000f;
        BuildAndFinish(0, 0, BuildingType.Depot);
        var depot = s.State.buildings[0];
        var stats = s.Config.Of(BuildingType.Depot);
        for (int level = 2; level <= Building.DepotMaxLevel; level++)
        {
            Assert.AreEqual(stats.upgradeOre * (level - 1), s.Construction.UpgradeOreOf(depot), $"{level}단계 값");
            float before = s.State.ore;
            Assert.IsNull(s.Construction.UpgradeBuilding(depot), $"{level}단계");
            Assert.AreEqual(stats.upgradeOre * (level - 1), before - s.State.ore, 0.01f, $"{level}단계에 낸 광물");
            FinishSites();
            Assert.IsTrue(depot.Built);
            Assert.AreEqual(level, depot.level);
            Assert.AreEqual(stats.power + (level - 1) * stats.upgradePower, s.Power.PowerOf(depot));
        }
        Assert.Greater(Building.DepotMaxLevel, 2);
        Assert.AreEqual(stats.crystalInterval / Building.DepotMaxLevel, s.Mining.RefineTime(depot.level));
        Assert.AreEqual("이미 강화했습니다", s.Construction.UpgradeBuilding(depot));

        BuildAndFinish(4, 0, BuildingType.Solar);
        var solar = s.Map.BuildingAt(Gx(4), Gy(0));
        Assert.IsNull(s.Construction.UpgradeBuilding(solar));
        FinishSites();
        Assert.AreEqual("이미 강화했습니다", s.Construction.UpgradeBuilding(solar), "다른 시설은 한 단계뿐이다");
    }

    [Test]
    public void CrystalsPerMinute_CountsWhatIsMakingCrystalsNow()
    {
        s.Config.hq.power = 99;
        s.State.ore = 5000f;
        Assert.AreEqual(0f, s.Mining.CrystalsPerMinute);
        BuildAndFinish(0, 0, BuildingType.Depot);
        var depot = s.State.buildings[0];
        var stats = s.Config.Of(BuildingType.Depot);
        Assert.AreEqual(60f / stats.crystalInterval, s.Mining.CrystalsPerMinute, 0.01f);

        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        Assert.AreEqual(60f / stats.crystalInterval, s.Mining.CrystalsPerMinute, 0.01f, "강화하지 않은 채굴기는 결정을 캐지 않는다");
        Assert.IsNull(s.Construction.UpgradeMiner(s.Map.MinerAt(gx, gy)));
        FinishSites();
        Assert.AreEqual(60f / stats.crystalInterval + 60f / s.Config.miner.crystalInterval, s.Mining.CrystalsPerMinute, 0.01f);

        s.State.ore = stats.crystalOre - 1f;
        Assert.AreEqual(60f / s.Config.miner.crystalInterval, s.Mining.CrystalsPerMinute, 0.01f, "광물이 모자라 기다리는 정제소는 세지 않는다");
        s.State.ore = 5000f;
        Assert.IsNull(s.Construction.SetBuildingEnabled(depot, false));
        Assert.AreEqual(60f / s.Config.miner.crystalInterval, s.Mining.CrystalsPerMinute, 0.01f, "꺼진 정제소는 세지 않는다");
    }
}
