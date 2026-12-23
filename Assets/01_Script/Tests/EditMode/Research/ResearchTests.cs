using DeepColony.Core;
using NUnit.Framework;

public class ResearchTests : SessionTestBase
{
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
        float rocks = s.Mining.RockIncome, gunHp = s.Lab.MaxHpOf(gun);
        var mech = new Mech { id = 900, type = MechType.Bastion, hp = 100f, maxHp = 240f, enabled = true };
        s.State.mechs.Add(mech);
        s.State.hp = 50f;
        foreach (var r in new[] { Research.Mining, Research.Turret, Research.Mech, Research.Armor }) Assert.IsNull(s.Lab.BuyResearch(r));

        Assert.AreEqual(3.75f, s.Mining.OreRateOf(miner), 0.001f);
        Assert.AreEqual(rocks * 1.25f, s.Mining.RockIncome, 0.001f);
        Assert.AreEqual(1.25f * s.Config.Of(BuildingType.Gun).dps, s.Lab.GunDps(1), 0.001f);
        Assert.AreEqual(1.25f * s.Config.hq.hp, s.Lab.HqMaxHp);
        Assert.AreEqual(50f + 0.25f * s.Config.hq.hp, s.State.hp, 0.01f);
        Assert.AreEqual(gunHp * 1.25f, s.Lab.MaxHpOf(gun), 0.001f);
        Assert.AreEqual(300f, mech.maxHp);
        Assert.AreEqual(160f, mech.hp);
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
        Assert.AreEqual(s.Config.rockOre * 1.25f, s.State.ore, 1.5f);
    }

    [Test]
    public void Research_Compounds_WithoutLimit()
    {
        s.State.ore = 1e9f;
        s.State.crystals = 100000;
        for (int i = 0; i < 30; i++) Assert.IsNull(s.Lab.BuyResearch(Research.Turret));
        Assert.AreEqual(System.Math.Pow(1.25, 30), s.Lab.BonusOf(Research.Turret), 0.5);
    }

    [Test]
    public void CraftCrystals_TradesOre_AndGetsPricier()
    {
        s.State.ore = 420f;
        int crystals = s.State.crystals;
        Assert.IsNull(s.Lab.CraftCrystals());
        Assert.AreEqual(crystals + 5, s.State.crystals);
        Assert.AreEqual(220f, s.State.ore, 0.01f);
        Assert.AreEqual(220f, s.Lab.CrystalCraftCost);
        Assert.IsNull(s.Lab.CraftCrystals());
        Assert.IsNotNull(s.Lab.CraftCrystals(), "광물 부족");
        Assert.AreEqual(crystals + 10, s.State.crystals);
        s.State.hqLost = true;
        s.State.ore = 1000f;
        Assert.IsNotNull(s.Lab.CraftCrystals(), "본부가 없으면 못 만든다");
    }

    [Test]
    public void MineRank_RaisesIncome_AndOpensUpgrades()
    {
        s.State.ore = 5000f;
        float income = s.Mining.RockIncome;
        Assert.IsNotNull(s.Lab.BuyResearch(Research.Work), "채굴 등급 1에 열린다");
        Assert.AreEqual(5000f, s.State.ore);

        s.State.totalOreMined = 499.9f;
        Run(0.2f);
        Assert.AreEqual(1, s.State.mineRank);
        Assert.AreEqual(income * 1.25f, s.Mining.RockIncome, 0.001f);
        Assert.AreEqual(2000f, s.Lab.NextRankOre);
        Assert.IsNull(s.Lab.BuyResearch(Research.Work));
        Assert.AreEqual(income * 1.25f * 1.25f, s.Mining.RockIncome, 0.001f);
        Assert.GreaterOrEqual(s.State.bestIncome, income);

        s.State.totalOreMined = 33000f;
        Run(0.1f);
        Assert.AreEqual(4, s.State.mineRank, "한 번에 여러 등급을 오른다");
        foreach (Research r in System.Enum.GetValues(typeof(Research))) Assert.IsTrue(s.Lab.IsOpen(r));
    }

    [Test]
    public void RankUpgrades_ApplyToWorkSolarBarrageAndBounty()
    {
        s.State.ore = 5000f;
        s.State.mineRank = 4;
        int day = s.Power.SolarPower(1, false);
        float reward = s.WaveReward;
        foreach (var r in new[] { Research.Solar, Research.Barrage, Research.Bounty }) Assert.IsNull(s.Lab.BuyResearch(r));
        Assert.AreEqual(4, day);
        Assert.AreEqual(5, s.Power.SolarPower(1, false));
        Assert.AreEqual(reward * 1.25f, s.WaveReward, 1f);
        var target = Scout(0f, -10f, 100f);
        s.Battle.EmergencyFire(target.x, target.z);
        Assert.AreEqual(100f - 18f, target.hp, 0.001f);

        ClearRocks(1, 1);
        Assert.IsNull(s.Construction.PlaceMiner(Gx(1), Gy(1)));
        var site = s.Map.MinerAt(Gx(1), Gy(1));
        Assert.IsNull(s.Lab.BuyResearch(Research.Work));
        for (int i = 0; i < 600 && !(site.builder && site.walk <= 0f); i++) s.Tick(0.1f);
        float left = site.build;
        s.Tick(0.1f);
        Assert.AreEqual(0.125f, left - site.build, 0.001f, "건설도 빨라진다");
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

        foreach (var b in s.State.buildings.ToArray()) s.Construction.DemolishBuilding(b);
        foreach (var m in s.State.miners.ToArray()) s.Construction.DemolishMiner(m);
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
}
