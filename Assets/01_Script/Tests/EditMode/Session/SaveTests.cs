using System;
using System.Linq;
using System.Reflection;
using DeepColony.Core;
using DeepColony.Game;
using NUnit.Framework;
using UnityEngine;

public class SaveTests : SessionTestBase
{
    static GameConfig Config(uint seed) => new GameConfig { mapSeed = seed, startCrew = 8, baseCrewCap = 20, startOre = 5000f, hq = { powerRange = 1000f } };

    [SetUp]
    public void Prepare() => s = new GameSession(Config(0));

    static GameSession Resume(GameSession from) => new GameSession(Config(0), RunSave.Read(RunSave.Write(from.State, from.State.survived)));

    static string Json(GameSession session) => JsonUtility.ToJson(session.State);

    // 저장한 판과 저장하지 않고 계속한 판이 침공을 한 번 치른 뒤에도 똑같아야 한다
    [Test]
    public void Resume_PlaysOutExactlyLikeTheOriginal()
    {
        var bay = Bay();
        BuildAndFinish(4, 0, BuildingType.Gun);
        BuildAndFinish(6, 0, BuildingType.Battery);
        Assert.IsNull(Mine(2, 6));
        FinishSites();
        s.State.crystals = 50;
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Cinder));
        Assert.IsNull(s.Factory.QueueMech(bay, MechType.Kestrel));
        Assert.IsNull(s.Lab.BuyResearch(Research.Mining));
        Assert.IsNull(s.Crew.QueueWorker());
        Run(15f);
        Assert.IsTrue(s.State.Quiet);

        var resumed = Resume(s);
        Assert.AreEqual(Json(s), Json(resumed));
        bool fought = false;
        for (int i = 0; i < 2000; i++)
        {
            s.Tick(s.Config.tick);
            resumed.Tick(resumed.Config.tick);
            fought |= s.State.phase == Phase.Combat;
        }
        Assert.IsTrue(fought);
        Assert.AreEqual(Json(s), Json(resumed));
    }

    [Test]
    public void Resume_KeepsTheMapAndTheRockOrder()
    {
        s = new GameSession(Config(7));
        Run(40f);
        var resumed = Resume(s);
        Assert.AreEqual(7u, resumed.Config.mapSeed);
        CollectionAssert.AreEqual(s.Map.Terrain, resumed.Map.Terrain);
        CollectionAssert.AreEqual(s.Ore.HarvestCells(), resumed.Ore.HarvestCells());
        CollectionAssert.AreEqual(s.Ore.BareVeins(), resumed.Ore.BareVeins());
    }

    [Test]
    public void Resume_ReassignsRepairsToTheRestoredBuilding()
    {
        BuildAndFinish(4, 0, BuildingType.Gun);
        s.State.buildings[0].harm = 20f;
        Run(1f);
        Assert.IsNotEmpty(s.State.repairs);
        s = Resume(s);
        Run(20f);
        Assert.AreEqual(0f, s.State.buildings[0].harm);
    }

    [Test]
    public void Quiet_IsFalseWhenTheNextAlarmRingsWithEnemiesLeft()
    {
        Assert.IsTrue(s.State.Quiet);
        Scout(30f, 30f, 10f);
        s.State.phase = Phase.Alarm;
        Assert.IsFalse(s.State.Quiet);
        s.State.enemies.Clear();
        s.State.spawnQueue.Add(new PendingSpawn());
        Assert.IsFalse(s.State.Quiet);
    }

    [Test]
    public void Read_RejectsRunsThisBuildCannotContinue()
    {
        string good = RunSave.Write(s.State, 0f);
        Assert.IsNotNull(RunSave.Read(good));
        Assert.IsNull(RunSave.Read("{}"));
        Assert.IsNull(RunSave.Read(""));
        Assert.IsNull(RunSave.Read("<html>Bad Gateway</html>"));
        Assert.IsNull(RunSave.Read(good.Replace("\"version\":1", "\"version\":0")));
        s.State.research = new int[3];
        Assert.IsNull(RunSave.Read(RunSave.Write(s.State, 0f)));
    }

    // 저장이 없을 때 서버가 주는 빈 객체와, 있는데 이어 갈 수 없는 판을 가려야 알릴 수 있다
    [Test]
    public void Unusable_TellsAStaleRunFromNoRun()
    {
        string good = RunSave.Write(s.State, 0f);
        Assert.IsFalse(RunSave.Unusable(good));
        Assert.IsFalse(RunSave.Unusable("{}"));
        Assert.IsFalse(RunSave.Unusable(" {} \n"));
        Assert.IsTrue(RunSave.Unusable(good.Replace("\"version\":1", "\"version\":0")));
        Assert.IsTrue(RunSave.Unusable("<html>Bad Gateway</html>"));
    }

    // 로그인만 되고 저장을 받지 못한 계정으로 게스트 판을 열어 저장하면 서버의 판을 덮어쓴다
    [Test]
    public void CanSave_OnlyAfterTheServerRunWasLoaded()
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
        var token = typeof(Account).GetField("accessToken", Hidden);
        var loaded = typeof(RunSave).GetProperty(nameof(RunSave.Loaded)).GetSetMethod(true);
        try
        {
            Assert.IsFalse(RunSave.CanSave(s.State));
            token.SetValue(null, "token");
            Assert.IsFalse(RunSave.CanSave(s.State));
            loaded.Invoke(null, new object[] { true });
            Assert.IsTrue(RunSave.CanSave(s.State));
        }
        finally
        {
            token.SetValue(null, null);
            loaded.Invoke(null, new object[] { false });
        }
    }

    [Test]
    public void Read_RejectsALostRun()
    {
        s.State.phase = Phase.Lost;
        Assert.IsNull(RunSave.Read(RunSave.Write(s.State, 0f)));
    }

    // 이름이 달라진 필드는 저장에서 조용히 기본값이 된다. 빼거나 바꾸려면 RunSave.Version을 올리고 여기도 고친다
    [TestCase(typeof(GameState), "phase time hp hqLost ore crystals vibration startRegion regions miners buildings enemies shells repairs mechs sortieSize spawnQueue nextId nextOrder envClockStarted survived sinceMaintenance phaseTimer defenses waveNumber waveDirs nextDirs crew crewOff crewQueue crewProgress research mechLevel goal rocks firstRock stored waveSize waveHp repairCooldown emergencyCooldown allOut allOutCooldown totalOreMined mineRank bestIncome lastDamageCause rng mapSeed")]
    [TestCase(typeof(Region), "x y tier claimed")]
    [TestCase(typeof(Miner), "id region gx gy level harm crystal onVein enabled linked build spent crystalProgress alarmActive starved builder walk order")]
    [TestCase(typeof(Building), "id gx gy type level harm enabled linked build spent starved queue produce cooldown charge drained builder walk order")]
    [TestCase(typeof(Mech), "id type x z hp maxHp enabled starved path tx tz moving displaced attackId chaseCell guard postX postZ dismantling")]
    public void SavedFields_KeepTheirNames(Type type, string names) =>
        CollectionAssert.IsSubsetOf(names.Split(' '), type.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name));

    // 저장에는 순번이 들어가므로 새 종류는 맨 뒤에만 더한다
    [TestCase(typeof(Phase), "Mining Alarm Combat Maintenance Lost")]
    [TestCase(typeof(BuildingType), "Gun Solar Cooler Radar RepairBay Depot LandingPad Battery Relay Hq Mortar Laser")]
    [TestCase(typeof(MechType), "Kestrel Bastion Cinder")]
    [TestCase(typeof(Research), "Mining Turret Mech Armor Work Solar Barrage Bounty")]
    public void SavedEnums_KeepTheirOrder(Type type, string names) =>
        CollectionAssert.AreEqual(names.Split(' '), Enum.GetNames(type).Take(names.Split(' ').Length));

    // 서버 함수 save_run의 인자 이름이다
    [Test]
    public void Write_KeepsTheServerKeys()
    {
        string json = RunSave.Write(s.State, 0f);
        StringAssert.StartsWith("{\"version\":1,\"survived\":", json);
        StringAssert.Contains(",\"state\":{", json);
    }
}
