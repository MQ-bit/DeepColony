using DeepColony.Core;
using NUnit.Framework;

// 규칙 테스트가 함께 쓰는 준비 과정과 도우미
public abstract class SessionTestBase
{
    protected GameSession s;

    [SetUp]
    // 전력이 어디에나 닿게 둔다. 전력 영역은 PowerArea_ 테스트가 기본값으로 따로 본다
    public void SetUp() => s = new GameSession(new GameConfig { hq = { powerRange = 1000f } });

    protected void Run(float seconds)
    {
        int steps = (int)System.Math.Round(seconds / s.Config.tick);
        for (int i = 0; i < steps; i++) s.Tick(s.Config.tick);
    }

    protected const int Start = 12;

    // 시작 칸 안의 지역 격자 좌표 → 전체 격자 좌표
    protected static int Gx(int lx) => 32 + lx * 2;
    protected static int Gy(int ly) => 32 + ly * 2;

    // 시드 0 고정 매장물((2,12), (12,12), (12,4), 결정 (14,8))과 겹치지 않는 시작 칸 평지
    // 돌이 남은 자리의 현장은 돌을 다 캘 때까지 기다리므로, 그 자리의 돌은 이미 캔 것으로 둔다
    protected void ClearRocks(int lx, int ly, int w = 2, int h = 2)
    {
        for (int y = Gy(ly); y < Gy(ly) + h; y++)
            for (int x = Gx(lx); x < Gx(lx) + w; x++) s.State.rocks[y * s.Map.GridSide + x] = 0f;
    }

    protected string Mine(int lx, int ly)
    {
        ClearRocks(lx, ly);
        return s.Construction.PlaceMiner(Gx(lx), Gy(ly));
    }

    // 로봇이 걸어가 짓는 동안 돌린다. 놀고 있는 로봇이 없어 멈춘 현장은 그대로 둔다
    protected void FinishSites()
    {
        for (int i = 0; i < 1200; i++)
        {
            bool busy = s.State.buildings.Exists(b => !b.Built && b.builder) || s.State.miners.Exists(m => !m.Built && m.builder);
            bool waiting = s.State.buildings.Exists(b => !b.Built && !b.builder) || s.State.miners.Exists(m => !m.Built && !m.builder);
            if (!busy && (!waiting || s.Crew.IdleCrew == 0)) return;
            s.Tick(s.Config.tick);
        }
        Assert.Fail("건설이 끝나지 않음");
    }

    protected void BuildAndFinish(int lx, int ly, BuildingType t)
    {
        var (w, h) = ColonyMap.SizeOf(t);
        ClearRocks(lx, ly, w, h);
        Assert.IsNull(s.Construction.Build(Gx(lx), Gy(ly), t));
        var b = s.Map.BuildingAt(Gx(lx), Gy(ly));
        for (int i = 0; i < 600 && !b.Built; i++) s.Tick(s.Config.tick);
        Assert.IsTrue(b.Built);
    }

    protected Building Bay()
    {
        s.State.ore = 5000f;
        BuildAndFinish(0, 0, BuildingType.Solar);
        BuildAndFinish(2, 0, BuildingType.RepairBay);
        return s.Map.BuildingAt(Gx(2), Gy(0));
    }

    protected Mech Spawn(MechType t, float x, float z)
    {
        var m = new Mech { id = s.State.nextId++, type = t, x = x, z = z, hp = s.Config.mechs[(int)t].hp, maxHp = s.Config.mechs[(int)t].hp };
        s.State.mechs.Add(m);
        return m;
    }

    protected Enemy Scout(float x, float z, float hp, float speed = 0f)
    {
        var e = new Enemy { id = s.State.nextId++, x = x, z = z, hp = hp, maxHp = hp, speed = speed, damage = 5 };
        s.State.enemies.Add(e);
        return e;
    }

    protected Enemy Monster(MonsterType t, float x, float z, float hp = 999f)
    {
        var e = Scout(x, z, hp, s.Config.monsterSpeed[(int)t]);
        e.type = t;
        e.targetBlock = (int)((z + s.Map.HalfWorld) / 5f) * s.Map.BlocksPerSide + (int)((x + s.Map.HalfWorld) / 5f);
        s.State.phase = Phase.Combat;
        return e;
    }

    protected Building BuiltAt(int lx, int ly, BuildingType type)
    {
        s.State.ore = 1000f;
        Assert.IsNull(s.Construction.Build(Gx(lx), Gy(ly), type));
        var b = s.Map.BuildingAt(Gx(lx), Gy(ly));
        b.build = 0f;
        b.enabled = s.Power.IsPassive(type);
        return b;
    }
}
