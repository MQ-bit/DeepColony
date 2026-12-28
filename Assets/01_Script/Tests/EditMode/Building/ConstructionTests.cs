using DeepColony.Core;
using NUnit.Framework;

public class ConstructionTests : SessionTestBase
{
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

    [Test]
    public void SpotFor_ShiftsToFitTheClickedCell_ThenOrdersOverRocks()
    {
        s.State.ore = 5000f;
        int gx = Gx(1), gy = Gy(1), side = s.Map.GridSide;
        ClearRocks(0, 0, 6, 6);
        Assert.AreEqual((gx, gy), s.Construction.SpotFor(gx, gy, BuildingType.Solar), "들어가면 누른 칸이 모서리다");
        s.State.rocks[gy * side + gx + 1] = 30f;
        foreach (var type in new BuildingType?[] { BuildingType.Solar, null })
        {
            Assert.AreEqual((gx - 1, gy), s.Construction.SpotFor(gx, gy, type), "오른쪽 돌을 피해 왼쪽으로 옮긴다");
            Assert.IsFalse(s.Construction.BlockedByRocks(gx - 1, gy, type));
        }

        for (int y = gy - 1; y <= gy + 1; y++)
            for (int x = gx - 1; x <= gx + 1; x++)
                if (x != gx || y != gy) s.State.rocks[y * side + x] = 30f;
        var (sx, sy) = s.Construction.SpotFor(gx, gy, BuildingType.Solar);
        Assert.IsTrue(s.Construction.BlockedByRocks(sx, sy, BuildingType.Solar));
        Assert.IsNull(s.Construction.Build(sx, sy, BuildingType.Solar), "돌이 깔린 자리에도 주문은 받는다");
        var site = s.Map.BuildingAt(sx, sy);
        Assert.IsTrue(s.Construction.WaitsForRocks(site));
        Run(1f);
        Assert.IsFalse(site.builder, "돌을 다 캘 때까지 엔지니어를 보내지 않는다");
        Assert.AreSame(site, s.Map.BuildingAt(s.Ore.HarvestCell % side, s.Ore.HarvestCell / side), "현장에 깔린 돌부터 캔다");
        for (int i = 0; i < 3000 && !site.Built; i++) s.Tick(s.Config.tick);
        Assert.IsTrue(site.Built, "돌을 다 캐면 저절로 짓는다");
        Assert.IsFalse(s.Ore.RocksIn(sx, sy, ColonyMap.SizeOf(site.type).w, ColonyMap.SizeOf(site.type).h));
    }

    [Test]
    public void SpotFor_MinerNeverJumpsToAVeinBesideTheClickedCell()
    {
        for (int gy = Gy(0); gy < Gy(0) + 16; gy++)
            for (int gx = Gx(0); gx < Gx(0) + 16; gx++)
            {
                if (s.Ore.MinerOrigin(gx, gy) != (gx, gy)) continue;
                var (x, y) = s.Construction.SpotFor(gx, gy, null);
                if (!s.Construction.CanPlaceMinerAt(x, y)) continue;
                Assert.AreEqual((x, y), s.Ore.MinerOrigin(x, y));
                Assert.IsTrue(gx - x is 0 or 1 && gy - y is 0 or 1, $"{gx},{gy} → {x},{y}");
            }
    }

    [Test]
    public void BuildFirst_NextFreeRobotGoesThere_WithoutPullingBuilders()
    {
        s.State.ore = 5000f;
        var spots = new[] { (0, 0), (1, 0), (2, 0), (0, 2), (1, 2) };
        foreach (var (x, y) in spots)
        {
            ClearRocks(x, y);
            Assert.IsNull(s.Construction.Build(Gx(x), Gy(y), BuildingType.Solar));
        }
        Run(0.1f);
        var sites = s.State.buildings;
        Assert.AreEqual(3, sites.FindAll(b => b.builder).Count, "엔지니어 세 기가 먼저 주문한 셋을 맡는다");
        Assert.IsTrue(s.Construction.IsNext(sites[3].order));
        Assert.IsFalse(s.Construction.IsNext(sites[4].order));
        s.Construction.BuildFirst(sites[4]);
        Assert.IsTrue(s.Construction.IsNext(sites[4].order));
        Assert.IsFalse(s.Construction.IsNext(sites[3].order));
        Run(0.1f);
        Assert.IsFalse(sites[4].builder, "짓던 엔지니어를 빼 오지는 않는다");
        for (int i = 0; i < 600 && !sites[4].builder; i++)
        {
            Assert.IsFalse(sites[3].builder);
            s.Tick(s.Config.tick);
        }
        Assert.IsTrue(sites[4].builder);
        FinishSites();
        Assert.IsTrue(sites.TrueForAll(b => b.Built), "밀린 현장도 결국 짓는다");
    }

    [Test]
    public void Demolish_PaysExactlyWhatTheButtonSays()
    {
        s.State.ore = 5000f;
        s.State.crystals = 100;
        BuildAndFinish(0, 0, BuildingType.Gun);
        Assert.IsNull(Mine(2, 6));
        FinishSites();
        var gun = s.Map.BuildingAt(Gx(0), Gy(0));
        var miner = s.Map.MinerAt(Gx(2), Gy(6));
        Assert.IsNull(s.Construction.UpgradeBuilding(gun));
        Assert.IsNull(s.Construction.UpgradeMiner(miner));

        float ore = s.State.ore, refund = s.Construction.OreRefundOf(gun);
        Assert.Greater(refund, 0f);
        s.Construction.DemolishBuilding(gun);
        Assert.AreEqual(ore + refund, s.State.ore, 0.01f);

        ore = s.State.ore;
        refund = s.Construction.OreRefundOf(miner);
        Assert.Greater(refund, 0f);
        s.Construction.DemolishMiner(miner);
        Assert.AreEqual(ore + refund, s.State.ore, 0.01f);
    }
}
