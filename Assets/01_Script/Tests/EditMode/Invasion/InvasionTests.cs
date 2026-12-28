using DeepColony.Core;
using NUnit.Framework;

public class InvasionTests : SessionTestBase
{
    [Test]
    public void UndefendedFirstWave_HitsHq_ThenMaintenanceRewards()
    {
        s.State.vibration = 100f;
        Run(0.1f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
        Assert.AreEqual(1, s.State.waveDirs.Length);
        Run(15f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Run(25f);
        Assert.AreEqual(Phase.Maintenance, s.State.phase);
        // 본부 기본포가 일부를 잡으므로 범위로 확인
        Assert.That(s.State.hp, Is.LessThan(s.Lab.HqMaxHp).And.GreaterThanOrEqualTo(s.Lab.HqMaxHp - 25f));
        Assert.AreEqual(1, s.State.defenses);
        Assert.AreEqual(0f, s.State.vibration);
        Assert.AreEqual(1, s.Notices.FindAll(n => n.ToString().Contains("등급 2 칸 개척 가능") && n.ToString().Contains("×2")).Count, "첫 방어로 열리는 칸을 알린다");
        Assert.IsFalse(s.Notices.Exists(n => n.ToString().Contains("등급 3 칸")), "등급 3은 방어 3회부터다");
        Run(15f);
        Assert.AreEqual(Phase.Mining, s.State.phase);
    }

    [Test]
    public void TwoGunsBesideHq_HoldFirstWave()
    {
        s.State.ore = 1000f;
        Assert.IsNull(s.Construction.Build(Gx(2), Gy(3), BuildingType.Gun));
        Assert.IsNull(s.Construction.Build(Gx(5), Gy(4), BuildingType.Gun));
        Run(2f);
        s.State.vibration = 100f;
        Run(60f);
        Assert.AreEqual(s.Lab.HqMaxHp, s.State.hp, 0.01f);
        Assert.AreEqual(1, s.State.defenses);
    }

    [Test]
    public void EnvironmentAlarm_After120sFromFirstOrder()
    {
        Run(50f);
        Assert.AreEqual(Phase.Mining, s.State.phase, "첫 주문 전에는 시간을 세지 않음");
        float placed = s.State.time;
        Mine(1, 3);
        FinishSites();
        // 진동 경보가 먼저 울리지 않게 채굴기를 세워 환경 시계만 본다
        s.State.vibration = 0f;
        Assert.IsNull(s.Construction.SetMinerEnabled(s.Map.MinerAt(Gx(1), Gy(3)), false));
        Run(119.5f - (s.State.time - placed));
        Assert.AreEqual(Phase.Mining, s.State.phase);
        Run(1f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
    }

    [Test]
    public void ExtraScouts_ForMinersRunningThroughAlarm()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        FinishSites();
        s.State.vibration = 100f;
        Run(15.1f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        // 짓는 동안 흐른 시간만큼 이미 한 마리 늘었다
        Assert.AreEqual(9, s.State.waveSize);
        Assert.AreEqual(9 + 1, s.State.spawnQueue.Count + s.State.enemies.Count);
    }

    [Test]
    public void InvasionClock_StartsAtFirstOrder_OrAfterGrace()
    {
        Run(59f);
        Assert.AreEqual(0f, s.State.survived, "아무것도 안 지으면 60초까지는 멈춰 있다");
        Run(11f);
        Assert.AreEqual(10f, s.State.survived, 0.15f);

        SetUp();
        Run(5f);
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(0), BuildingType.Solar));
        Run(10f);
        Assert.AreEqual(10f, s.State.survived, 0.01f, "채굴기가 아닌 시설을 주문해도 돈다");
    }

    [TestCase(0f, 8, 3.5f)]
    [TestCase(300f, 43, 13f)]
    [TestCase(600f, 78, 48.25f)]
    [TestCase(1800f, 80, 9169.99f)]
    public void Waves_GrowWithSurvivedTime_CountIsCapped(float survived, int count, float hp)
    {
        s.State.survived = survived;
        s.State.vibration = 100f;
        Run(15.2f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Assert.AreEqual(count, s.State.enemies.Count + s.State.spawnQueue.Count);
        Assert.AreEqual(hp, s.State.enemies[0].maxHp, hp * 0.001f, "첫 마리는 러너라 배율이 1이다");
        Assert.AreEqual(hp / 3.5f, s.Invasion.HpScale, hp / 3.5f * 0.001f);
    }

    [Test]
    public void LaterWaves_ComeFromTwoDifferentDirections()
    {
        s.State.waveNumber = 1;
        s.State.vibration = 100f;
        Run(0.1f);
        Assert.AreEqual(2, s.State.waveDirs.Length);
        Assert.AreNotEqual(s.State.waveDirs[0], s.State.waveDirs[1]);
    }

    [Test]
    public void WaveDirections_GrowToFour_KeepingAnnouncedOnes()
    {
        s.State.waveNumber = 3;
        s.State.survived = 479f;
        var two = s.Invasion.NextDirs;
        Assert.AreEqual(2, two.Length);
        s.State.survived = 480f;
        var three = s.Invasion.NextDirs;
        Assert.AreEqual(3, three.Length);
        CollectionAssert.IsSubsetOf(two, three);
        s.State.survived = 720f;
        CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, s.Invasion.NextDirs);
    }

    [Test]
    public void GroundTremor_DoublesMinerNoise_AfterSecondDefense()
    {
        s.State.ore = 1000f;
        Mine(1, 3);
        FinishSites();
        s.State.defenses = 2;
        s.State.envClockStarted = true;
        s.State.vibration = 0f;
        s.State.sinceMaintenance = 25f;
        Assert.IsTrue(s.Invasion.DisasterActive);
        Assert.AreEqual(2f, s.Invasion.NoiseRate, 0.001f);
    }

    [Test]
    public void Coolers_CutMinerNoise_ButNeverToZero()
    {
        s.State.ore = 2000f;
        s.State.miners.Add(new Miner { id = 99, region = Start, enabled = true, linked = true, build = 0f });
        Assert.AreEqual(1f, s.Invasion.NoiseRate, 0.001f);
        for (int i = 0; i < 4; i++)
        {
            BuildAndFinish(i, 0, BuildingType.Cooler);
            Assert.AreEqual(System.Math.Pow(0.85, i + 1), s.Invasion.NoiseLeft, 0.001f);
        }
    }

    [Test]
    public void Radar_ExtendsAlarm_AndRevealsNextDirections()
    {
        s.State.ore = 1000f;
        BuildAndFinish(0, 0, BuildingType.Radar);
        Assert.IsTrue(s.Invasion.HasRadar);
        BuildAndFinish(1, 0, BuildingType.Radar);
        Assert.AreEqual(20f, s.Invasion.AlarmDuration, "둘이어도 한 번만");
        var next = s.Invasion.NextDirs;
        s.State.vibration = 100f;
        Run(0.1f);
        CollectionAssert.AreEqual(next, s.State.waveDirs);
        Run(15.5f);
        Assert.AreEqual(Phase.Alarm, s.State.phase, "경보 20초");
        Run(5f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
    }

    [Test]
    public void Spawn_WaitsAtMonsterCap_AndRefillsAsMonstersDie()
    {
        s.Config.maxMonsters = 2;
        s.State.phase = Phase.Combat;
        for (int i = 0; i < 5; i++) s.State.spawnQueue.Add(new PendingSpawn { hp = 1000f });
        Run(1f);
        Assert.AreEqual(2, s.State.enemies.Count);
        Assert.AreEqual(3, s.State.spawnQueue.Count);
        s.State.enemies[0].hp = 0f;
        Run(0.5f);
        Assert.AreEqual(2, s.State.enemies.Count, "빈자리를 채운다");
        Assert.AreEqual(2, s.State.spawnQueue.Count);
        Assert.AreEqual(Phase.Combat, s.State.phase, "대기 중인 몬스터가 있으면 침공이 끝나지 않는다");
    }

    [Test]
    public void LongCombat_BringsNextWave_WhileSurvivorStays()
    {
        var gun = BuiltAt(4, 7, BuildingType.Gun);
        gun.enabled = false;
        s.State.phase = Phase.Combat;
        s.State.waveNumber = 1;
        var survivor = new Enemy { id = 999, x = 90f, z = 90f, hp = 1e6f, maxHp = 1e6f };
        s.State.enemies.Add(survivor);
        Run(s.Config.combatLimit - 1f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Assert.AreEqual(1f, s.Invasion.SecondsToOverlap, 0.01f);
        s.State.spawnQueue.Add(new PendingSpawn());
        Assert.IsTrue(float.IsPositiveInfinity(s.Invasion.SecondsToOverlap), "나올 적이 남아 있으면 겹치지 않는다");
        s.State.spawnQueue.Clear();
        Run(1.5f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
        Assert.AreEqual(2, s.State.waveNumber);
        Assert.AreEqual(0, s.State.defenses, "적이 남았으면 막은 것으로 치지 않는다");
        Assert.AreEqual(1, s.Notices.FindAll(n => n.ToString().Contains("다음 무리가 겹쳐")).Count, "왜 또 경보가 울리는지 알린다");
        Run(s.Config.alarmDuration);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        Assert.Contains(survivor, s.State.enemies);
        Assert.Greater(s.State.enemies.Count + s.State.spawnQueue.Count, 1);
    }

    [Test]
    public void Wave_MixesMonsterTypes_SwarmFirst()
    {
        s.State.waveNumber = 2;
        s.State.survived = 300f;
        s.State.vibration = 100f;
        Run(15.1f);
        float hp = s.State.waveHp;
        var q = new System.Collections.Generic.List<(MonsterType type, float hp)>();
        foreach (var e in s.State.enemies) q.Add((e.type, e.maxHp));
        foreach (var p in s.State.spawnQueue) q.Add((p.type, p.hp));
        Assert.AreEqual(43, q.Count);
        for (int i = 0; i < 37; i++) Assert.AreEqual((MonsterType.Nibbler, hp), q[i]);
        for (int i = 37; i < 39; i++) Assert.AreEqual((MonsterType.Flapper, hp * 2.5f), q[i]);
        for (int i = 39; i < 42; i++) Assert.AreEqual((MonsterType.Spitter, hp * 3f), q[i]);
        Assert.AreEqual((MonsterType.Stomper, hp * 12f), q[42]);
        foreach (MonsterType t in System.Enum.GetValues(typeof(MonsterType)))
            Assert.AreEqual(q.FindAll(x => x.type == t).Count, s.Invasion.CountInWave(t), "경보가 알리는 수와 실제로 오는 수가 같다");
    }
}
