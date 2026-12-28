using DeepColony.Core;
using NUnit.Framework;

public class PowerTests : SessionTestBase
{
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
    public void PowerLinks_ReachEverySource_FromSomethingAlreadyJoined()
    {
        s.State.ore = 10000f;
        for (int i = 0; i < 4; i++) BuildAndFinish(i, 0, i % 2 == 0 ? BuildingType.Relay : BuildingType.Solar);
        var links = s.Power.PowerLinks();
        CollectionAssert.AreEquivalent(s.State.buildings.FindAll(s.Power.SendsPower), links.ConvertAll(l => l.to));
        for (int i = 0; i < links.Count; i++)
            Assert.IsTrue(links[i].from == null || links.FindIndex(l => l.to == links[i].from) is int k && k >= 0 && k < i);
    }

    [Test]
    public void Solar_DropsAtNight_WithWarningAndNotices()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Solar);
        Assert.IsFalse(s.Day.IsNight);
        Run(s.Config.dayLength - s.Config.nightWarn - s.State.time + 0.5f);
        Assert.IsTrue(s.Notices.Exists(n => n.ToString() == "10초 뒤 밤이 됩니다"));
        Run(s.Config.nightWarn);
        Assert.IsTrue(s.Day.IsNight);
        Assert.AreEqual(6 + s.Config.Of(BuildingType.Solar).solarNight, s.Power.PowerSupply);
        Assert.IsTrue(s.Notices.Exists(n => n.ToString() == "밤이 되었습니다 — 태양광 출력 감소"));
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
    public void Laser_ChargesFromSurplusBeforeBattery_AndLeavesStoredPowerAlone()
    {
        ClearRocks(0, 0, 4, 4);
        var first = BuiltAt(0, 0, BuildingType.Laser);
        var second = BuiltAt(1, 0, BuildingType.Laser);
        BuiltAt(0, 1, BuildingType.Battery);
        Assert.IsFalse(s.Power.IsPassive(BuildingType.Laser), "켜고 끌 수 있다");
        first.enabled = second.enabled = true;
        Run(0.1f);
        int spare = s.Power.GeneratedPower - s.Power.PowerUsed;
        Assert.Greater(spare, 0);
        first.charge = second.charge = s.State.stored = 0f;
        Run(1f);
        Assert.AreEqual(spare / 2f, first.charge, 0.01f, "여유분을 고르게 나눈다");
        Assert.AreEqual(spare / 2f, second.charge, 0.01f);
        Assert.AreEqual(0f, s.State.stored, 0.01f, "저장소는 나중");

        first.charge = second.charge = s.Config.Of(BuildingType.Laser).chargeCapacity;
        Run(1f);
        Assert.AreEqual(spare, s.State.stored, 0.01f, "다 차면 저장소로 간다");

        first.charge = second.charge = 0f;
        s.Config.hq.power = 0;
        s.State.stored = 50f;
        Run(1f);
        Assert.AreEqual(0f, first.charge, "모자라면 충전하지 않고 저장소도 쓰지 않는다");
    }

    // 건설 카드의 "지은 뒤 남는 전력"이 완공 때의 판정과 어긋나지 않아야 한다
    [Test]
    public void LeftAfterBuilding_MatchesWhatHappensWhenItFinishes()
    {
        s.State.ore = 5000f;
        bool stopped = false;
        var order = new[] { BuildingType.Gun, BuildingType.Gun, BuildingType.Gun, BuildingType.Gun, BuildingType.Solar, BuildingType.Gun };
        for (int i = 0; i < order.Length; i++)
        {
            int gx = Gx(i), gy = Gy(0), committed = s.Power.PowerCommitted();
            int left = s.Power.LeftAfterBuilding(gx, gy, order[i]);
            BuildAndFinish(i, 0, order[i]);
            var b = s.Map.BuildingAt(gx, gy);
            Assert.AreEqual(left >= 0, b.enabled, $"{i}번째 {order[i]}");
            if (order[i] == BuildingType.Solar) Assert.AreEqual(left, s.Power.PowerSupply - committed, "태양광이 보탤 전력까지 센다");
            stopped |= !b.enabled;
        }
        Assert.IsTrue(stopped, "모자라 멈추는 경우도 봐야 한다");
    }
}
