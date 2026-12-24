using DeepColony.Core;
using NUnit.Framework;

public class HqTests : SessionTestBase
{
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
        Assert.Greater(s.State.ore, ore, "만들던 엔지니어 값은 돌려준다");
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
            // 다음 무리가 거들지 않고 이 한 마리가 둘 다 부술 만큼 돌린다
            s.Config.combatLimit = 1000f;
            Run(45f + 2f * s.Config.Of(BuildingType.Relay).hp / s.Config.monsterDps[(int)t]);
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
}
