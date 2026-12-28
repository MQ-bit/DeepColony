using DeepColony.Core;
using NUnit.Framework;

public class MechTests : SessionTestBase
{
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
        Assert.AreEqual("엔지니어 2기 부족", s.Factory.QueueMech(bay, MechType.Cinder));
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
        Assert.IsTrue(s.Notices.Exists(n => n.ToString() == "레인저 출격"));
        Assert.AreEqual(2, s.Power.PowerUsed, "메카 공장만 쓴다");
    }

    [Test]
    public void Dismantle_WalksToTheBay_ThenReturnsAllCrewAndHalfTheCost()
    {
        var c = s.Map.BuildingCenter(Bay());
        var m = Spawn(MechType.Cinder, -12f, 0f);
        var stats = s.Config.mechs[(int)MechType.Cinder];
        int crew = s.State.crew, crystals = s.State.crystals, total = s.Crew.CrewTotal;
        Assert.IsNull(s.Squad.OrderDismantle(m));
        Run(0.5f);
        Assert.IsTrue(s.State.mechs.Contains(m), "공장에 닿기 전에는 그대로다");
        Assert.AreEqual(crew, s.State.crew);
        for (int i = 0; i < 200 && s.State.mechs.Contains(m); i++)
        {
            float ore = s.State.ore;
            Run(s.Config.tick);
            if (!s.State.mechs.Contains(m)) Assert.AreEqual(ore + (float)System.Math.Floor(stats.ore / 2f), s.State.ore, 1f, "한 틱에 캔 광물만큼만 다르다");
        }
        Assert.IsFalse(s.State.mechs.Contains(m));
        Assert.LessOrEqual(ColonyMap.Dist(m.x, m.z, c.x, c.z), s.Config.Of(BuildingType.RepairBay).range);
        Assert.AreEqual(crew + stats.crew, s.State.crew);
        Assert.AreEqual(total, s.Crew.CrewTotal, "메카에 탄 엔지니어도 상한에 들어 있었으므로 전체 수는 그대로다");
        Assert.AreEqual(crystals + stats.crystal / 2, s.State.crystals);
        Assert.IsFalse(s.Notices.Exists(n => n.ToString().Contains("파괴")), "해체는 파괴로 알리지 않는다");
    }

    [Test]
    public void Dismantle_IsCancelledByAnotherOrder()
    {
        Bay();
        var m = Spawn(MechType.Kestrel, -12f, 0f);
        s.Squad.OrderDismantle(m);
        Run(0.5f);
        s.Squad.OrderMove(m, -12f, 0f);
        Run(10f);
        Assert.IsTrue(s.State.mechs.Contains(m));
        s.Squad.OrderDismantle(m);
        s.Squad.OrderAttack(m, Scout(-12f, 5f, 9999f));
        Run(10f);
        Assert.IsTrue(s.State.mechs.Contains(m));
    }

    [Test]
    public void Dismantle_NeedsARunningBay_AndStopsWhenItIsLost()
    {
        var bay = Bay();
        var m = Spawn(MechType.Kestrel, -12f, 0f);
        bay.enabled = false;
        Assert.IsNotNull(s.Squad.OrderDismantle(m));
        Assert.IsFalse(m.dismantling);
        bay.enabled = true;
        Assert.IsNull(s.Squad.OrderDismantle(m));
        Run(0.5f);
        s.Construction.DemolishBuilding(bay);
        Run(0.2f);
        Assert.IsFalse(m.dismantling || m.moving);
        Assert.IsTrue(s.State.mechs.Contains(m));
        Assert.IsTrue(s.Notices.Exists(n => n.ToString().Contains("해체 취소")));
    }

    [Test]
    public void Dismantle_BayLostOnTheWay_GoesToAnother()
    {
        var bay = Bay();
        BuildAndFinish(0, 2, BuildingType.RepairBay);
        var m = Spawn(MechType.Kestrel, 12f, -12f);
        Assert.AreSame(bay, s.Factory.NearestBay(m));
        s.Squad.OrderDismantle(m);
        s.Construction.DemolishBuilding(bay);
        Run(20f);
        Assert.IsFalse(s.State.mechs.Contains(m));
    }

    [Test]
    public void Dismantle_UnreachableBay_GivesUp()
    {
        Bay();
        var m = Spawn(MechType.Kestrel, -12f, 0f);
        // 시설은 지나갈 수 있으므로 메카가 선 자리만 비탈 없는 절벽 위로 올린다
        int x = (int)((m.x + s.Map.HalfWorld) / s.Config.cellSize), y = (int)((m.z + s.Map.HalfWorld) / s.Config.cellSize);
        s.Map.Terrain[y / 2 * s.Map.BlocksPerSide + x / 2] = 1;
        s.Squad.OrderDismantle(m);
        Run(2f);
        Assert.IsTrue(s.State.mechs.Contains(m));
        Assert.IsFalse(m.dismantling);
        Assert.IsTrue(s.Notices.Exists(notice => notice.ToString().Contains("길이 없습니다")));
    }

    [Test]
    public void Dismantle_ParkedMech_WaitsForPower()
    {
        Bay();
        var m = Spawn(MechType.Kestrel, -12f, 0f);
        m.enabled = false;
        s.Squad.OrderDismantle(m);
        Run(5f);
        Assert.IsTrue(s.State.mechs.Contains(m) && m.dismantling, "멈춘 메카는 걷지 못하지만 명령은 남는다");
        m.enabled = true;
        Run(20f);
        Assert.IsFalse(s.State.mechs.Contains(m));
    }

    [Test]
    public void Mech_KeepsFightingThroughPowerShortage()
    {
        Bay();
        var m = Spawn(MechType.Bastion, 12f, 0f);
        BuildAndFinish(1, 0, BuildingType.Gun);
        BuildAndFinish(1, 2, BuildingType.Gun);
        BuildAndFinish(0, 2, BuildingType.Battery);
        Assert.AreEqual(2 + 4, s.Power.PowerUsed);
        // 저장소가 4분의 1 아래면 한번 꺼진 것은 바로 다시 켜지지 않는다
        s.State.stored = 10f;
        s.Config.hq.power = -2;
        Run(0.2f);
        Assert.AreEqual(4, s.Power.PowerUsed, "공급 5라 포탑 하나가 꺼진다");
        Assert.IsTrue(m.enabled);
        Scout(12f, 2f, 100f);
        Assert.IsNotNull(s.Squad.TargetOf(m));
    }

    [Test]
    public void Mech_WithPowerCost_ParksOnShortage_ThenRestartsAtDawn()
    {
        s.Config.mechs[(int)MechType.Bastion].power = 2;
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
        var outside = Scout(1f, 10.5f, 10f);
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
        bastion.hp = 0.25f;
        Run(1f);
        Assert.IsFalse(s.State.mechs.Contains(bastion));
        Assert.AreEqual(crew, s.State.crew, "파괴된 메카의 인원은 돌아오지 않는다");
        Assert.IsTrue(s.Notices.Exists(n => n.ToString() == "가디언 파괴 — 잃은 엔지니어 2기"));
        Run(1f);
        Assert.Greater(e.z, -13f, "막던 메카가 사라지면 다시 움직인다");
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
    public void Mechs_WithoutOrders_SortieTogether_OnceEnoughGather_ThenReturn()
    {
        s.State.sortieSize = 2;
        var first = Spawn(MechType.Kestrel, 12f, 0f);
        var far = Scout(12f, -20f, 999f);
        s.Config.approachSpeed = 0f;
        Run(3f);
        Assert.AreEqual(1, s.Squad.Waiting);
        Assert.AreEqual(0f, first.z, 0.1f, "모일 때까지 기다린다");

        var second = Spawn(MechType.Kestrel, 14f, 0f);
        Run(4f);
        foreach (var m in new[] { first, second }) Assert.AreSame(far, s.Squad.TargetOf(m), "함께 나가 싸운다");

        s.State.enemies.Clear();
        Run(8f);
        Assert.AreEqual(0f, first.z, 3f, "자리로 돌아온다");
        Assert.AreEqual(2, s.Squad.Waiting);

        Scout(12f, -20f, 999f);
        Run(1f);
        s.Squad.OrderMove(first, 12f, 8f);
        Run(5f);
        Assert.AreEqual(8f, first.z, 1.5f, "직접 내린 명령이 먼저다");
    }

    [Test]
    public void Mech_WaitingForSquad_StillStopsEnemiesNearby()
    {
        var m = Spawn(MechType.Bastion, 12f, 0f);
        var e = Scout(12f, -10f, 999f);
        Run(5f);
        Assert.AreSame(e, s.Squad.TargetOf(m));
    }

    [Test]
    public void SortieSize_StaysInRange()
    {
        foreach (var (asked, size) in new[] { (0, 1), (99, 12), (5, 5) })
        {
            s.Squad.SetSortieSize(asked);
            Assert.AreEqual(size, s.State.sortieSize);
        }
    }
}
