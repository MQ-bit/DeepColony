using System.Linq;
using DeepColony.Core;
using DeepColony.Game;
using NUnit.Framework;
using UnityEngine;

public class WorkerPathsTests : SessionTestBase
{
    static readonly Vector2Int Home = new Vector2Int(Gx(3), Gy(2)), Hole = new Vector2Int(Gx(1), Gy(1));
    GameObject root;
    WorkerRoster roster;
    WorkerPaths paths;

    // 시작 칸 구석의 2×2 빈자리를 태양광 여덟 개로 빈틈없이 두른다
    [SetUp]
    public void Surround()
    {
        s.State.ore = 1e6f;
        ClearRocks(0, 0, 16, 6);
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
                if (x != 1 || y != 1) Assert.IsNull(s.Construction.Build(Gx(x), Gy(y), BuildingType.Solar), $"({x}, {y})");
        root = new GameObject("Test");
        var stage = new ViewStage(s, root.transform, null);
        roster = new WorkerRoster(stage, null) { Home = Home };
        paths = new WorkerPaths(stage, roster);
    }

    [TearDown]
    public void Clear() => Object.DestroyImmediate(root);

    [Test]
    public void SurroundedWorker_WalksOutThroughFacilities_NotThroughTheHq()
    {
        var bot = new WorkerBot { cell = Hole };
        paths.Plan(bot);
        Assert.AreEqual(Home, bot.end);
        Assert.AreEqual(Home, bot.route.Last());
        Assert.IsTrue(bot.route.Any(p => s.Map.BuildingAt(p.x, p.y) != null), "시설을 지나간다");
        Assert.IsFalse(bot.route.Any(p => s.Map.IsReservedCell(p.x, p.y)), "본부는 돌아간다");
        Assert.IsTrue(paths.Standable(bot.end), "빈 칸에 선다");
    }

    [Test]
    public void SurroundedSite_IsServedFromInsideANeighbor_UntilAFreeCellOpens()
    {
        var bot = new WorkerBot { cell = Home, job = new object(), site = Hole, siteSize = (2, 2) };
        paths.Plan(bot);
        Assert.IsTrue(bot.servicing);
        Assert.IsFalse(paths.Standable(bot.end), "빈 옆 칸이 없으면 옆 시설 칸에서 일한다");

        s.Construction.DemolishBuilding(s.Map.BuildingAt(Gx(0), Gy(1)));
        paths.Plan(bot);
        Assert.IsTrue(bot.servicing);
        Assert.IsTrue(paths.Standable(bot.end), "멀어도 빈 옆 칸이 먼저다");
    }
}
