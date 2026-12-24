using DeepColony.Core;
using NUnit.Framework;

public class CrewTests : SessionTestBase
{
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
        Assert.IsFalse(waiting.builder, "놀고 있는 엔지니어가 없으면 4대째는 짓지 못한다");
        Assert.AreEqual(0, s.Crew.IdleCrew);
        // 채굴기 하나를 세우면 빠진 로봇이 기다리던 채굴기를 짓고 그대로 들어간다
        var pulled = s.State.miners.Find(m => m.Active);
        Assert.IsNull(s.Construction.SetMinerEnabled(pulled, false));
        FinishSites();
        Assert.IsTrue(waiting.Active);
        Assert.AreEqual("엔지니어 부족 — 본부에서 생산하세요", s.Construction.SetMinerEnabled(pulled, true));
        Assert.IsNull(s.Crew.QueueWorker());
        Run(s.Config.crewTime);
        Assert.AreEqual(4, s.State.crew);
        Assert.IsNull(s.Construction.SetMinerEnabled(pulled, true));
    }

    [Test]
    public void Crew_RobotOutBuilding_CannotAlsoRunAMiner()
    {
        s.State.ore = 5000f;
        Assert.IsNull(Mine(1, 3)); Assert.IsNull(Mine(1, 2));
        FinishSites();
        ClearRocks(0, 0); ClearRocks(0, 2);
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(0), BuildingType.Solar));
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(2), BuildingType.Solar));
        Run(0.2f);
        Assert.AreEqual(1, s.Crew.Builders, "엔지니어 3명 중 둘은 채굴기에 있어 한 곳만 짓는다");
        var pulled = s.State.miners.Find(m => m.Active);
        Assert.IsNull(s.Construction.SetMinerEnabled(pulled, false));
        Run(0.2f);
        Assert.AreEqual(2, s.Crew.Builders);
        Assert.AreEqual("엔지니어 부족 — 본부에서 생산하세요", s.Construction.SetMinerEnabled(pulled, true), "건설하러 간 엔지니어는 채굴기를 돌리지 못한다");
        FinishSites();
        Assert.IsNull(s.Construction.SetMinerEnabled(pulled, true));
    }

    [Test]
    public void Crew_StarvedMiner_StaysOffWhileItsRobotBuilds()
    {
        s.State.ore = 5000f;
        Assert.IsNull(Mine(1, 3)); Assert.IsNull(Mine(1, 2));
        FinishSites();
        int power = s.Config.hq.power;
        s.Config.hq.power = 0;
        Run(0.2f);
        Assert.AreEqual(0, s.Crew.CrewUsed, "전력이 끊겨 채굴기가 모두 선다");
        ClearRocks(0, 0); ClearRocks(0, 2);
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(0), BuildingType.Depot));
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(2), BuildingType.Depot));
        Run(0.2f);
        Assert.AreEqual(2, s.Crew.Builders);
        s.Config.hq.power = power;
        Run(0.2f);
        Assert.AreEqual(1, s.Crew.CrewUsed, "남은 한 명만 채굴기로 돌아간다");
        FinishSites();
        Run(0.2f);
        Assert.AreEqual(2, s.Crew.CrewUsed, "건설을 마친 엔지니어가 돌아오면 나머지도 켜진다");
    }

    [Test]
    public void Crew_MinerThatGetsPower_StaysOffWhileEveryRobotBuilds()
    {
        s.State.ore = 5000f;
        Assert.IsNull(Mine(1, 3)); Assert.IsNull(Mine(1, 2));
        FinishSites();
        ClearRocks(0, 0); ClearRocks(0, 2); ClearRocks(0, 4);
        foreach (int ly in new[] { 0, 2, 4 }) Assert.IsNull(s.Construction.Build(Gx(0), Gy(ly), BuildingType.Battery));
        s.Config.hq.powerRange = 0.1f;
        Run(0.2f);
        Assert.AreEqual(0, s.Crew.CrewUsed, "전력이 닿지 않는 채굴기는 엔지니어를 쓰지 않는다");
        Assert.AreEqual(3, s.Crew.Builders);
        s.Config.hq.powerRange = 1000f;
        Run(0.2f);
        Assert.AreEqual(0, s.Crew.CrewUsed, "엔지니어가 모두 건설 중이면 전력이 닿아도 돌지 않는다");
        FinishSites();
        Run(0.2f);
        Assert.AreEqual(2, s.Crew.CrewUsed);
    }

    [Test]
    public void Workers_RepairAlreadyLostToASite_CannotBoardAMech()
    {
        var bay = Bay();
        Assert.IsNull(Mine(1, 3)); Assert.IsNull(Mine(1, 2));
        FinishSites();
        ClearRocks(0, 2);
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(2), BuildingType.Depot));
        Run(0.2f);
        Assert.AreEqual(0, s.Crew.Spare);
        // 건설에 뺏긴 수리는 다음 틱에야 풀린다
        s.State.repairs.Add(new RepairJob { building = bay });
        Assert.AreEqual("엔지니어 1기 부족", s.Factory.QueueMech(bay, MechType.Kestrel));
    }

    [Test]
    public void Workers_QueueSpendsOre_StopsAtCap_LandingPadRaisesIt()
    {
        s.State.ore = 40f;
        Assert.AreEqual("광물 10 부족", s.Crew.QueueWorker());
        s.State.ore = 5000f;
        for (int i = 0; i < 3; i++) Assert.IsNull(s.Crew.QueueWorker());
        Assert.AreEqual(5000f - 150f, s.State.ore);
        Assert.AreEqual("인구 상한 6기 — 격납고를 지으면 10기 늘어납니다", s.Crew.QueueWorker(), "만드는 중인 엔지니어도 상한에 든다");
        s.Crew.CancelWorker(2);
        Assert.AreEqual(5000f - 100f, s.State.ore);
        Run(s.Config.crewTime * 2f + 0.1f);
        Assert.AreEqual(5, s.State.crew);
        Run(60f);
        Assert.AreEqual(5, s.State.crew, "저절로 늘지 않는다");

        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.LandingPad);
        Assert.AreEqual(16, s.Crew.CrewCap);
        s.Config.baseCrewCap = 1000;
        Assert.AreEqual(200, s.Crew.CrewCap, "아무리 지어도 200기까지다");
        s.Config.baseCrewCap = 6;
        for (int i = 0; i < 5; i++) Assert.IsNull(s.Crew.QueueWorker());
        Assert.AreEqual("대기열은 5기까지입니다", s.Crew.QueueWorker());
        s.Construction.DemolishBuilding(s.Map.BuildingAt(Gx(0), Gy(0)));
        Assert.AreEqual(5, s.State.crew, "상한이 줄어도 있던 엔지니어는 남는다");
    }

    [Test]
    public void Workers_MechCrewCountsTowardCap()
    {
        var bay = Bay();
        s.State.crew = 6;
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Bastion));
        Assert.AreEqual(4, s.State.crew);
        Assert.AreEqual(6, s.Crew.CrewTotal, "생산 중인 메카에 들어간 엔지니어");
        Assert.IsNotNull(s.Crew.QueueWorker());
        Run(s.Config.mechs[1].buildTime + 0.1f);
        Assert.AreEqual(6, s.Crew.CrewTotal, "출격한 메카에 탄 엔지니어");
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
        Assert.AreEqual(0f, s.State.ore, "공짜 엔지니어는 취소해도 돌려받지 않는다");
        Assert.IsNull(s.Crew.QueueWorker());
        Assert.IsNotNull(s.Crew.QueueWorker(), "공짜는 한 기뿐");
        Run(s.Config.crewTime);
        Assert.AreEqual(1, s.State.crew);
        s.State.ore = 5000f;
        Assert.IsNotNull(s.Factory.QueueMech(bay, MechType.Kestrel), "상한을 넘긴 엔지니어로 메카를 늘릴 수 없다");
        BuildAndFinish(0, 2, BuildingType.LandingPad);
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Kestrel));
    }

    [Test]
    public void WorkerUpkeep_IdleRobotsRunOnLeftoverPower_FirstThreeAreFree()
    {
        s.State.ore = 5000f;
        Assert.AreEqual(0, s.Power.PowerUsed, "시작 엔지니어 3기는 본부가 충전한다");
        s.State.crew = 6;
        Assert.AreEqual(3, s.Power.PowerUsed);
        BuildAndFinish(0, 0, BuildingType.Gun);
        BuildAndFinish(1, 0, BuildingType.Gun);
        Run(0.1f);
        Assert.IsTrue(s.Map.BuildingAt(Gx(1), Gy(0)).enabled, "돌 캐던 엔지니어가 전력을 포탑에 내준다");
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
        Assert.IsTrue(s.Notices.Exists(n => n.ToString() == "엔지니어 완성 — 전력 부족으로 대기"));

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
        Assert.AreEqual(1, s.Crew.CrewUsed, "공급 6: 포탑 2 + 채굴기 2 + 엔지니어 1, 둘째 채굴기는 엔지니어까지 3이 더 든다");
        Assert.AreEqual(0, s.State.crewOff, "남은 1로 다른 엔지니어는 돌을 캔다");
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
        Assert.AreNotEqual(fromRock, s.Construction.WalkTime(Gx(0), Gy(0)), "멈춘 엔지니어는 돌이 아니라 본부에서 출발한다");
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
}
