using DeepColony.Core;
using NUnit.Framework;

public class SwarmTests : SessionTestBase
{
    // 침공 차수만 올리고 경보와 스폰 없이 원하는 적만 세운다
    Enemy Attacker(MonsterType type, float x, float z, int dir = 0)
    {
        var e = Monster(type, x, z, 9999f);
        e.dir = dir;
        e.speed = s.Config.monsterSpeed[(int)type];
        if (type == MonsterType.Flapper) e.targetBlock = -1;
        return e;
    }

    // 본부 가운데에서 (x, z)만큼 떨어진 곳에 가장 가까운 자리에 다 지어진 시설을 둔다
    Building Put(BuildingType type, float x, float z)
    {
        System.Array.Clear(s.State.rocks, 0, s.State.rocks.Length);
        s.State.ore = 10000f;
        (int x, int y) at = (0, 0);
        float best = float.MaxValue;
        for (int gy = 0; gy < s.Map.GridSide; gy++)
            for (int gx = 0; gx < s.Map.GridSide; gx++)
            {
                var c = s.Map.CellCenter(gx, gy);
                float d = ColonyMap.Dist(c.x, c.z, x, z);
                if (d >= best || !s.Construction.CanBuildAt(gx, gy, type)) continue;
                (best, at) = (d, (gx, gy));
            }
        Assert.IsNull(s.Construction.Build(at.x, at.y, type));
        var b = s.Map.BuildingAt(at.x, at.y);
        b.build = 0f;
        b.enabled = b.linked = true;
        return b;
    }

    void Expect(int dir) => s.State.spawnQueue.Add(new PendingSpawn { dir = dir, hp = 1f, at = 999f });

    [Test]
    public void Swarm_GathersOutside_ThenChargesTogether_WhenAllArrive()
    {
        s.State.waveNumber = Swarm.MusterFrom;
        Expect(0);
        var early = Attacker(MonsterType.Nibbler, 2.5f, 60f);
        Run(8f);
        float camp = s.Map.DistToHq(early);
        Assert.Greater(camp, s.Config.Of(BuildingType.Gun).range + s.Config.hqRadius, "포탑 밖에서 기다린다");
        Assert.IsFalse(early.charging);
        Assert.AreEqual(1, s.Notices.FindAll(n => n.ToString().Contains("집결 중")).Count);

        var late = Attacker(MonsterType.Nibbler, 2.5f, 60f);
        s.State.spawnQueue.Clear();
        Run(1f);
        Assert.IsFalse(early.charging, "아직 오는 동료를 기다린다");
        Run(7f);
        Assert.IsTrue(early.charging && late.charging);
        Assert.Less(s.Map.DistToHq(early), camp - 5f);
    }

    [Test]
    public void Swarm_ChargesWhenHit_OrAfterWaitingLongEnough()
    {
        s.State.waveNumber = Swarm.MusterFrom;
        Expect(0);
        var e = Attacker(MonsterType.Nibbler, 2.5f, 40f);
        Run(5f);
        Assert.IsFalse(e.charging);
        e.hp -= 1f;
        Run(0.2f);
        Assert.IsTrue(e.charging, "맞으면 바로 달려든다");

        s.State.enemies.Clear();
        var patient = Attacker(MonsterType.Nibbler, 2.5f, 40f);
        Run(Swarm.MusterTime + 3f);
        Assert.IsTrue(patient.charging, "끝없이 기다리지 않는다");
    }

    [Test]
    public void Swarm_DoesNotGather_WhereAMortarCovers()
    {
        s.State.waveNumber = Swarm.MusterFrom;
        var mortar = Put(BuildingType.Mortar, 0f, 14f);
        Expect(0);
        var e = Attacker(MonsterType.Nibbler, 2.5f, 60f);
        Run(0.1f);
        Assert.IsTrue(e.charging, "뭉치면 포탄 한 발에 함께 맞으므로 바로 온다");

        s.State.buildings.Remove(mortar);
        s.State.waveNumber++;
        var next = Attacker(MonsterType.Nibbler, 2.5f, 60f);
        Run(8f);
        Assert.IsFalse(next.charging, "박격포가 없으면 다시 모인다");
        Assert.Greater(next.waited, 0f);
    }

    [Test]
    public void Swarm_IsOffInEarlyWaves()
    {
        s.State.waveNumber = Swarm.MusterFrom - 1;
        Expect(0);
        var e = Attacker(MonsterType.Nibbler, 2.5f, 60f);
        Run(6f);
        Assert.Less(s.Map.DistToHq(e), 20f, "초반에는 모이지 않고 바로 온다");
        Assert.AreEqual(0f, e.waited);
    }

    [Test]
    public void Glider_FliesPastOtherBuildings_ToCutPower()
    {
        s.State.waveNumber = Swarm.RolesFrom;
        var solar = Put(BuildingType.Solar, -12f, 0f);
        var cooler = Put(BuildingType.Cooler, -12f, 12f);
        var c = s.Map.BuildingCenter(cooler);
        s.State.nextId |= 1;
        var raider = Attacker(MonsterType.Flapper, c.x, c.z + 12f);
        raider.charging = true;
        var other = Attacker(MonsterType.Flapper, c.x, c.z + 12f);
        other.charging = true;
        Run(0.1f);
        Assert.AreSame(solar, raider.prey);
        Assert.IsNull(other.prey, "절반은 본부로 간다");
        for (int i = 0; i < 200 && s.Battle.TargetOf(raider) == null; i++) Run(0.1f);
        Assert.AreSame(solar, s.Battle.TargetOf(raider).Value.building);

        s.State.buildings.Remove(solar);
        Run(0.1f);
        Assert.IsNull(raider.prey, "끊을 전력이 없으면 본부로 간다");
    }

    [Test]
    public void Spitter_PrefersMortar_AndBrutePrefersStrongestTower()
    {
        s.State.waveNumber = Swarm.RolesFrom;
        var gun = Put(BuildingType.Gun, 12f, 10f);
        var mortar = Put(BuildingType.Mortar, 16f, 10f);
        var c = s.Map.BuildingCenter(gun);
        Assert.AreSame(mortar, s.Battle.TargetOf(Attacker(MonsterType.Spitter, c.x, c.z + 3f)).Value.building);
        var between = s.Map.BuildingCenter(mortar);
        var brute = Attacker(MonsterType.Stomper, (c.x + between.x) * 0.5f, c.z);
        Assert.AreSame(gun, s.Battle.TargetOf(brute).Value.building);
        s.State.waveNumber = Swarm.RolesFrom - 1;
        Assert.AreSame(gun, s.Battle.TargetOf(s.State.enemies[0]).Value.building, "배우기 전에는 가까운 것부터");
    }

    [Test]
    public void Swarm_SpreadsOut_AfterBlast()
    {
        s.State.waveNumber = Swarm.ScatterFrom;
        Spawn(MechType.Cinder, 12f, 0f);
        var hit = Attacker(MonsterType.Nibbler, 14f, 2f);
        Run(0.2f);
        Assert.IsTrue(hit.scattered);
    }

    [Test]
    public void Swarm_TakesTheWeaklyDefendedRoute()
    {
        float DamageTaken(int wave)
        {
            SetUp();
            s.State.waveNumber = wave;
            foreach (float x in new[] { 0f, 5f, 10f }) Put(BuildingType.Gun, x, 14f);
            var e = Attacker(MonsterType.Nibbler, 2.5f, 60f);
            e.charging = true;
            for (int i = 0; i < 600 && s.State.enemies.Contains(e); i++) Run(0.1f);
            return e.maxHp - e.hp;
        }
        Assert.Less(DamageTaken(Swarm.FlankFrom), DamageTaken(Swarm.FlankFrom - 1));
    }
}
