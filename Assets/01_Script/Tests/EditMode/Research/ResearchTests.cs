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
