using System.Linq;
using DeepColony.Core;
using NUnit.Framework;

public class EvolutionTests : SessionTestBase
{
    [TestCase(1, "원생", 0f)]
    [TestCase(3, "원생", 0f)]
    [TestCase(4, "각성", 0.1f)]
    [TestCase(7, "변이", 0.15f)]
    [TestCase(16, "재앙", 0.3f)]
    [TestCase(19, "재앙 2", 0.3f)]
    public void Stage_RisesEveryThreeWaves_EliteShareStopsAtThirty(int wave, string name, float share)
    {
        int stage = Evolution.StageOf(wave);
        Assert.AreEqual(name, Evolution.NameOf(stage));
        Assert.AreEqual(share, Evolution.EliteShare(stage), 0.001f);
    }

    [Test]
    public void SeventhWave_SpawnsTougherElitesAcrossTypes()
    {
        s.State.waveNumber = 6;
        s.State.survived = 900f;
        s.State.vibration = s.Config.alarmThreshold;
        s.State.envClockStarted = true;
        Run(0.2f);
        Assert.AreEqual(Phase.Alarm, s.State.phase);
        Run(s.Invasion.AlarmDuration + 0.1f);
        var all = s.State.spawnQueue;
        var elites = all.Where(p => p.elite).ToList();
        Assert.AreEqual(12, elites.Count, "80마리의 15%");
        Assert.IsTrue(all.TrueForAll(p => p.stage == 2));
        Assert.Greater(elites.Select(p => p.type).Distinct().Count(), 1);
        foreach (var e in elites)
        {
            var plain = all.FirstOrDefault(p => p.type == e.type && !p.elite);
            if (plain != null) Assert.AreEqual(plain.hp * (e.type == MonsterType.Stomper ? 1.5f : 2f), e.hp, 0.01f);
        }
    }

    [Test]
    public void EliteSpitter_ReachesFarther()
    {
        float reach = s.Config.monsterRange[(int)MonsterType.Spitter];
        var e = Monster(MonsterType.Spitter, 40f, 0f, 10f);
        Spawn(MechType.Kestrel, 40f + reach + 1.5f, 0f);
        Assert.IsFalse(s.Battle.TargetOf(e).HasValue);
        e.elite = true;
        Assert.IsTrue(s.Battle.TargetOf(e).HasValue);
    }
}
