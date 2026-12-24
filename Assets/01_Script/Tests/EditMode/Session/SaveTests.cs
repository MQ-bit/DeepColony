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

    [Test]
    public void Read_RejectsALostRun()
    {
        s.State.phase = Phase.Lost;
        Assert.IsNull(RunSave.Read(RunSave.Write(s.State, 0f)));
    }
}
