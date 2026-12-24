using DeepColony.Core;
using NUnit.Framework;

public class MonsterTests : SessionTestBase
{
    [Test]
    public void Enemies_EnterFromOutsideAndApproachHq()
    {
        s.State.vibration = 100f;
        Run(15.2f);
        Assert.AreEqual(Phase.Combat, s.State.phase);
        var e = s.State.enemies[0];
        CollectionAssert.Contains(s.State.waveDirs, e.dir);
        float start = s.Map.DistToHq(e);
        Assert.Greater(start, s.Map.HalfWorld);
        Run(1f);
        // 첫 블록 중심까지는 최대 2.5만큼 옆으로 비껴 가서 조금 덜 다가온다
        Assert.AreEqual(start - s.Config.approachSpeed, s.Map.DistToHq(e), 0.5f);
    }

    [Test]
    public void OrbitalStrike_GrowsWithFirepower()
    {
        s.State.ore = 1000f;
        float bare = s.Battle.StrikeDamage;
        s.Construction.Build(Gx(0), Gy(0), BuildingType.Gun);
        FinishSites();
        Assert.AreEqual(bare + 5f * s.Lab.GunDps(1), s.Battle.StrikeDamage, 0.01f);
    }

    [Test]
    public void AllOut_DoublesDamage_StopsMiners_ThenRestores()
    {
        s.State.ore = 1000f;
        var (gx, gy) = s.Ore.DepositsIn(Start, Deposit.Vein)[0];
        s.Construction.PlaceMiner(gx, gy);
        FinishSites();
        float gun = s.Lab.GunDps(1), income = s.Mining.OreIncome, reward = s.WaveReward, miner = s.Mining.OreRateOf(s.State.miners[0]);
        Assert.IsNotNull(s.Battle.AllOut(), "평소에는 못 쓴다");
        s.State.phase = Phase.Combat;
        Assert.IsNull(s.Battle.AllOut());
        Assert.AreEqual(2f * gun, s.Lab.GunDps(1), 0.001f);
        Assert.AreEqual(income - miner, s.Mining.OreIncome, 0.001f);
        Assert.AreEqual(reward, s.WaveReward, "방어 보상은 줄지 않는다");
        Assert.IsNotNull(s.Battle.AllOut(), "재사용 대기");
        Run(MonsterBattle.AllOutTime + 0.2f);
        Assert.AreEqual(gun, s.Lab.GunDps(1), 0.001f);
        Assert.IsTrue(s.State.miners[0].Active);
        Assert.GreaterOrEqual(s.Mining.OreIncome, miner);
    }

    [Test]
    public void EmergencyFire_DamagesOnlyEnemiesNearPoint()
    {
        s.State.enemies.Add(new Enemy { id = 1, x = 0f, z = 0f, hp = 20f, maxHp = 20f });
        s.State.enemies.Add(new Enemy { id = 2, x = 10f, z = 0f, hp = 20f, maxHp = 20f });
        Assert.IsNull(s.Battle.EmergencyFire(1f, 0f));
        Assert.AreEqual(20f - 5f * s.Config.hq.dps, s.State.enemies[0].hp, 0.01f);
        Assert.AreEqual(20f, s.State.enemies[1].hp, 0.01f);
        Assert.IsNotNull(s.Battle.EmergencyFire(1f, 0f), "재사용 대기");
    }

    [Test]
    public void Monsters_LeaveCrystalsWhenKilled()
    {
        Monster(MonsterType.Nibbler, 24f, 0f, 5f);
        Monster(MonsterType.Spitter, 25f, 0f, 5f);
        Monster(MonsterType.Stomper, 26f, 0f, 5f);
        Assert.IsNull(s.Battle.EmergencyFire(25f, 0f));
        Assert.AreEqual(1 + 2, s.State.crystals, "스피터 1, 브루트 2, 러너는 없음");
        Assert.IsTrue(s.Notices.Exists(n => n.ToString() == "브루트 처치 — 마리당 결정 +2"));
        Spawn(MechType.Kestrel, 12f, 0f);
        Monster(MonsterType.Spitter, 18f, 0f, 1f);
        Run(0.5f);
        Assert.AreEqual(4, s.State.crystals, "메카가 잡아도 남긴다");
    }

    [Test]
    public void Enemy_IsSpotted_OnlyInSightOrByActiveRadar()
    {
        s.State.ore = 1000f;
        var near = new Enemy { x = 0f, z = -(s.Config.hqRadius + s.Config.sightRange - 1f) };
        var far = new Enemy { x = 0f, z = -50f };
        Assert.IsTrue(s.Battle.IsSpotted(near));
        Assert.IsFalse(s.Battle.IsSpotted(far), "시야 밖");

        BuildAndFinish(0, 0, BuildingType.Radar);
        Assert.IsTrue(s.Battle.IsSpotted(far), "레이더에 잡힘");
        Assert.IsFalse(s.Battle.IsSpotted(new Enemy { x = 0f, z = -95f }), "레이더 밖");

        s.Map.BuildingAt(Gx(0), Gy(0)).enabled = false;
        Assert.IsFalse(s.Battle.IsSpotted(far), "꺼진 레이더");

        s.State.mechs.Add(new Mech { x = 0f, z = -40f, hp = 1f, maxHp = 1f });
        Assert.IsTrue(s.Battle.IsSpotted(far), "메카 시야");
    }

    [Test]
    public void Spitter_DestroysStructureFromRange_WithoutRefund_ThenMovesOn()
    {
        var solar = BuiltAt(4, 7, BuildingType.Solar);
        s.State.crew = 0;
        var c = s.Map.BuildingCenter(solar);
        var e = Monster(MonsterType.Spitter, c.x, c.z + 9f);
        Run(1f);
        Assert.Greater(solar.harm, 0f);
        float z = e.z, income = s.State.ore;
        Assert.Greater(z - (c.z + 2.5f), 5f, "사거리 밖으로 다가가지 않는다");
        Run(3f);
        Assert.AreEqual(z, e.z, 0.001f, "쏘는 동안 멈춘다");
        Run(26f);
        Assert.IsFalse(s.State.buildings.Contains(solar));
        Assert.IsTrue(s.Notices.Exists(n => n.ToString() == "태양광 패널 파괴"));
        Assert.Less(s.State.ore, income + 29f * 3f * s.Config.rockRate + 1f, "파괴는 환급이 없다");
        Assert.Less(e.z, z, "부순 뒤 다시 전진한다");
    }

    [Test]
    public void Mech_InRangeOfSpitter_TakesDamage()
    {
        var m = Spawn(MechType.Bastion, 20f, 0f);
        Monster(MonsterType.Spitter, 26f, 0f);
        Run(1f);
        Assert.AreEqual(m.maxHp - s.Config.monsterDps[1], m.hp, 0.01f);
    }

    [Test]
    public void Bastion_DrawsFireFromCloserStructures_OtherMechsDoNot()
    {
        var solar = BuiltAt(4, 7, BuildingType.Solar);
        var c = s.Map.BuildingCenter(solar);
        var e = Monster(MonsterType.Spitter, c.x, c.z + 6f);
        var kestrel = Spawn(MechType.Kestrel, c.x, c.z + 12.5f);
        Assert.AreSame(solar, s.Battle.TargetOf(e).Value.building, "더 먼 레인저는 무시한다");
        kestrel.hp = 0f;
        var bastion = Spawn(MechType.Bastion, c.x, c.z + 12.5f);
        Assert.AreSame(bastion, s.Battle.TargetOf(e).Value.mech);
        bastion.z = c.z + 13.5f;
        Assert.AreSame(solar, s.Battle.TargetOf(e).Value.building, "사거리 밖의 가디언은 끌어오지 못한다");
    }

    [Test]
    public void Stomper_And_Spitter_StopInsideHqCannonRange_AndKeepHitting()
    {
        foreach (var t in new[] { MonsterType.Spitter, MonsterType.Stomper, MonsterType.Flapper })
        {
            SetUp();
            var e = Monster(t, 2.5f, 12f);
            Run(6f);
            float hp = s.State.hp;
            Run(2f);
            Assert.AreEqual(hp - 2f * s.Config.monsterDps[(int)t], s.State.hp, 0.05f);
            Assert.Contains(e, s.State.enemies, "부딪혀 사라지지 않는다");
            Assert.Less(e.hp, 999f, "포탑이 없어도 본부 포가 닿는다");
            StringAssert.Contains(Names.Of(t), s.State.lastDamageCause);
        }
    }

    [Test]
    public void Flapper_SpawnsWithoutPath_AndFliesStraightToHq()
    {
        s.State.waveNumber = 2;
        s.State.survived = 300f;
        s.State.vibration = 100f;
        Run(24f);
        var spawned = s.State.enemies.FindAll(x => x.type == MonsterType.Flapper);
        Assert.AreEqual(2, spawned.Count);
        foreach (var f in spawned) Assert.AreEqual(-1, f.targetBlock, "길 블록을 받지 않는다");

        SetUp();
        var e = Monster(MonsterType.Flapper, 31f, 23f);
        e.targetBlock = -1;
        var hq = s.Map.HqPos;
        float slope = (e.z - hq.z) / (e.x - hq.x);
        Run(2f);
        Assert.Less(e.x, 25f);
        Assert.AreEqual(slope, (e.z - hq.z) / (e.x - hq.x), 0.001f, "본부로 곧장 난다");
    }

    [Test]
    public void Nibbler_BitesThroughBlockingStructure_InsteadOfWalkingThrough()
    {
        var solar = BuiltAt(4, 7, BuildingType.Solar);
        var c = s.Map.BuildingCenter(solar);
        var e = Monster(MonsterType.Nibbler, c.x, c.z + 5f);
        e.targetBlock = solar.gy / 2 * s.Map.BlocksPerSide + solar.gx / 2;
        Run(5f);
        Assert.Greater(solar.harm, 0f);
        Assert.Greater(e.z, c.z + 2.5f, "시설 안으로 들어가지 않는다");
    }

    [Test]
    public void Structures_AreRepairedByIdleRobots_EvenInCombat_AndMinersCanBeDestroyed()
    {
        Assert.IsNull(Mine(1, 3));
        var gun = BuiltAt(4, 7, BuildingType.Gun);
        gun.harm = 10f;
        s.State.phase = Phase.Combat;
        s.State.spawnQueue.Add(new PendingSpawn { hp = 1f, at = 999f });
        Run(0.2f);
        Assert.AreEqual(2, s.State.repairs.Count, "쉬는 엔지니어가 모두 붙는다");
        Assert.AreEqual(10f, gun.harm, 0.01f, "걸어가는 동안에는 낫지 않는다");
        Run(12f);
        Assert.AreEqual(0f, gun.harm, 0.01f);
        Assert.IsEmpty(s.State.repairs, "다 고치면 풀려난다");
        gun.harm = 60f;
        Run(0.2f);
        Assert.AreEqual(2, s.State.repairs.Count);
        s.State.ore = 1000f;
        ClearRocks(0, 0);
        Assert.IsNull(s.Construction.Build(Gx(0), Gy(0), BuildingType.Gun));
        Run(0.2f);
        Assert.AreEqual(1, s.State.repairs.Count, "건설이 먼저다");
        Assert.AreEqual(1, s.Crew.Builders);
        s.State.miners[0].harm = s.Config.miner.hp;
        Run(0.1f);
        Assert.IsEmpty(s.State.miners);
        Assert.AreEqual(3, s.State.crew, "엔지니어는 살아남는다");
    }

    [Test]
    public void RangedMonster_LetsMeleeLead_ButDoesNotWaitAlone([Values(MonsterType.Spitter, MonsterType.Flapper)] MonsterType ranged,
        [Values(MonsterType.Nibbler, MonsterType.Stomper)] MonsterType melee)
    {
        Enemy Ranged()
        {
            var e = Monster(ranged, 2.5f, -12.5f);
            if (ranged == MonsterType.Flapper) e.targetBlock = -1;
            return e;
        }
        var behind = Ranged();
        var front = Monster(melee, 2.5f, -13.5f);
        front.damage = 0;
        Run(3f);
        Assert.Less(s.Map.DistToHq(front), s.Map.DistToHq(behind), "근접이 앞질러 나간다");

        s.State.enemies.Clear();
        var alone = Ranged();
        var elsewhere = Monster(melee, 12.5f, 2.5f);
        elsewhere.dir = 1;
        float d = s.Map.DistToHq(alone);
        Run(0.5f);
        Assert.AreEqual(s.Config.monsterSpeed[(int)ranged] * 0.5f, d - s.Map.DistToHq(alone), 0.1f, "같은 방향에 근접이 없으면 제 속도로 온다");
    }

    [Test]
    public void MonsterDamage_GrowsWithSurvivedTime()
    {
        Assert.AreEqual(1f, s.Battle.DamageGrowth);
        s.State.survived = 600f;
        Assert.AreEqual(System.Math.Pow(1.05, 10), s.Battle.DamageGrowth, 0.001);
        float hp = s.State.hp;
        var hq = s.Map.HqPos;
        Monster(MonsterType.Stomper, hq.x + s.Config.hqRadius + 2f, hq.z);
        Run(1f);
        Assert.AreEqual(s.Config.monsterDps[(int)MonsterType.Stomper] * 1.63f, hp - s.State.hp, 0.1f);
    }

    [Test]
    public void Mortar_HitsDistantCrowdAfterFlight_ButNotFlyersOrCloseEnemies()
    {
        s.Config.approachSpeed = 0f;
        var mortar = BuiltAt(4, 7, BuildingType.Mortar);
        mortar.enabled = mortar.linked = true;
        var c = s.Map.BuildingCenter(mortar);
        float far = s.Config.Of(BuildingType.Mortar).range - 5f;
        Assert.Greater(far, 3f * s.Config.Of(BuildingType.Gun).range, "사거리가 기관포를 압도한다");
        Enemy At(float dz, MonsterType type = MonsterType.Stomper)
        {
            var e = Monster(type, c.x, c.z + dz);
            e.targetBlock = -1;
            return e;
        }
        At(s.Config.Of(BuildingType.Mortar).minRange - 1f);
        Assert.IsNull(s.Battle.TargetOf(mortar), "너무 가까운 적");
        s.State.enemies.Clear();
        var alone = At(far - 15f);
        var first = At(far);
        var second = At(far + 1f);
        var flyer = At(far + 0.5f, MonsterType.Flapper);
        Assert.AreNotSame(alone, s.Battle.TargetOf(mortar), "많이 몰린 쪽");
        Run(1f);
        Assert.AreEqual(1, s.State.shells.Count);
        Assert.AreEqual(first.maxHp, first.hp, 0.01f, "아직 날아가는 중");
        Run(1f);
        Assert.AreEqual(first.maxHp - s.Lab.ShellDamage(1), first.hp, 0.01f);
        Assert.AreEqual(second.maxHp - s.Lab.ShellDamage(1), second.hp, 0.01f);
        Assert.AreEqual(alone.maxHp, alone.hp, 0.01f);
        Assert.AreEqual(flyer.maxHp, flyer.hp, 0.01f);
        Assert.Greater(mortar.cooldown, 5f, "느리게 장전한다");
    }

    [Test]
    public void Mortar_LeadsRunningEnemy()
    {
        var mortar = BuiltAt(4, 7, BuildingType.Mortar);
        mortar.enabled = mortar.linked = true;
        mortar.cooldown = 0.5f;
        var c = s.Map.BuildingCenter(mortar);
        var runner = Monster(MonsterType.Nibbler, c.x, c.z + 40f);
        runner.targetBlock = -1;
        Run(2.5f);
        Assert.Less(runner.hp, runner.maxHp, "달리는 적을 앞질러 맞힌다");
    }

    [Test]
    public void Laser_SpendsChargeOnBeam_AndRestsUntilPartlyRecharged()
    {
        s.Config.approachSpeed = 0f;
        // 여유분을 없애 충전이 쏘는 만큼만 줄게 한다
        s.Config.hq.power = 0;
        var stats = s.Config.Of(BuildingType.Laser);
        var laser = BuiltAt(4, 7, BuildingType.Laser);
        laser.enabled = laser.linked = true;
        laser.charge = stats.chargeUse;
        var c = s.Map.BuildingCenter(laser);
        var flyer = Monster(MonsterType.Flapper, c.x, c.z + stats.range - 1f);
        flyer.targetBlock = -1;
        Run(0.5f);
        Assert.AreEqual(flyer.maxHp - s.Lab.LaserDps(1) * 0.5f, flyer.hp, 0.05f, "글라이더도 맞힌다");
        Assert.AreEqual(stats.chargeUse * 0.5f, laser.charge, 0.01f);
        Run(1f);
        Assert.AreEqual(flyer.maxHp - s.Lab.LaserDps(1), flyer.hp, 0.05f, "충전이 비면 멈춘다");
        laser.charge = stats.chargeCapacity * 0.1f;
        Run(0.5f);
        Assert.AreEqual(flyer.maxHp - s.Lab.LaserDps(1), flyer.hp, 0.05f, "조금 찼을 때는 쉰다");
        laser.charge = stats.chargeCapacity * 0.5f;
        Run(0.5f);
        Assert.Less(flyer.hp, flyer.maxHp - s.Lab.LaserDps(1) - 1f, "다시 쏜다");
    }
}
