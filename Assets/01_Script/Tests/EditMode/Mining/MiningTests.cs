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
}
