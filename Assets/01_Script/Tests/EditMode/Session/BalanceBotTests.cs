using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DeepColony.Core;
using NUnit.Framework;

// 전략만 다른 봇 셋을 같은 시드로 돌려 비교한다. 봇의 실력은 사람과 다르므로 시간 자체보다 전략 사이의 차이를 본다
public class BalanceBotTests
{
    public enum Plan { Guns, Mechs, Mixed }

    const int Seeds = 8;
    const float LimitMinutes = 40f;

    [TestCase(Plan.Guns)]
    [TestCase(Plan.Mechs)]
    [TestCase(Plan.Mixed)]
    public void Bot_BuildsOnlyItsPlan(Plan plan)
    {
        var bot = new Bot(1, plan);
        bot.Play(6f);
        Assert.Greater(bot.S.State.defenses, 0, "침공을 한 번은 막는다");
        Assert.AreEqual(plan != Plan.Mechs, bot.GunsBuilt > 0);
        Assert.AreEqual(plan != Plan.Guns, bot.MechsQueued > 0);
    }

    [Test, Explicit("몇 분 걸린다. 결과는 프로젝트의 Logs/balance.csv")]
    public void CompareStrategies()
    {
        var csv = new StringBuilder("plan,seed,ended,survived_min,hq_lost_min,defenses,longest_combat_s,ore_mined,ore_left,crystals_left,guns_built,mechs_built,r_mining,r_turret,r_mech,r_armor,r_work,r_solar,r_barrage,r_bounty,rank,best_income\n");
        var summary = new StringBuilder();
        var plans = (Plan[])Enum.GetValues(typeof(Plan));
        var bots = new Bot[plans.Length * Seeds];
        // 코어를 다 쓰면 에디터가 멈춘 것처럼 보인다
        Parallel.For(0, bots.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            bots[i] = new Bot((uint)(i % Seeds + 1), plans[i / Seeds]);
            bots[i].Play(LimitMinutes);
        });
        foreach (var plan in plans)
        {
            var minutes = new List<float>();
            int unfinished = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var bot = bots[(int)plan * Seeds + seed - 1];
                var g = bot.S.State;
                minutes.Add(g.survived / 60f);
                if (!bot.S.Over) unfinished++;
                csv.AppendLine(string.Join(",", new object[]
                {
                    plan, seed, bot.S.Over ? 1 : 0, g.survived / 60f, bot.HqLostAt / 60f, g.defenses, bot.LongestCombat, g.totalOreMined, g.ore, g.crystals,
                    bot.GunsBuilt, bot.MechsQueued, g.research[0], g.research[1], g.research[2], g.research[3], g.research[4], g.research[5], g.research[6], g.research[7], g.mineRank, g.bestIncome
                }.Select(v => v is float f ? f.ToString("0.0", CultureInfo.InvariantCulture) : v.ToString())));
            }
            minutes.Sort();
            summary.AppendLine(FormattableString.Invariant(
                $"{plan}: 중앙값 {(minutes[(Seeds - 1) / 2] + minutes[Seeds / 2]) / 2f:0.0}분, 최소 {minutes[0]:0.0}, 최대 {minutes[^1]:0.0}, {LimitMinutes:0}분까지 버팀 {unfinished}/{Seeds}"));
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/balance.csv", csv.ToString());
        TestContext.WriteLine(summary.ToString());
    }

    class Bot
    {
        public readonly GameSession S;
        public int GunsBuilt, MechsQueued;
        public float HqLostAt, LongestCombat;
        readonly Plan plan;
        Phase lastPhase;

        GameState G => S.State;
        GameConfig C => S.Config;

        public Bot(uint seed, Plan plan)
        {
            S = new GameSession(new GameConfig { mapSeed = seed });
            this.plan = plan;
        }

        public void Play(float minutes)
        {
            for (int tick = 0; !S.Over && G.survived < minutes * 60f; tick++)
            {
                // 사람 손보다 빠르지 않게 명령은 1초에 한 묶음만 낸다
                if (tick % 10 == 0)
                {
                    Spend();
                    Fight();
                }
                S.Tick(C.tick);
                S.Notices.Clear();
                if (G.phase == Phase.Combat) LongestCombat = Math.Max(LongestCombat, G.phaseTimer);
                if (G.hqLost && HqLostAt == 0f) HqLostAt = G.survived;
            }
        }

        // ───── 경제: 앞의 것부터 사고, 살 돈이 모자라면 모일 때까지 기다린다 ─────

        void Spend()
        {
            if (G.hp < S.Lab.HqMaxHp - C.repairHp) S.Repair();
            if (G.buildings.Count(b => !b.Built) + G.miners.Count(m => !m.Built) >= Math.Max(3, G.crew / 2)) return;
            // 본부를 모두 잃으면 다시 짓는다
            bool _ = (!S.State.HasHq && G.crew > 0 && Count(BuildingType.Hq) == 0 && Place(BuildingType.Hq, S.Map.HqPos)) || NeedPower() || NeedMiner() || NeedCrew() || NeedForce();
        }

        int Count(BuildingType t) => S.State.CountOf(t, false);

        // 저장소를 태양광 수만큼 두면 밤에도 낮의 4분의 3쯤을 쓸 수 있다
        bool NeedPower()
        {
            int solar = Count(BuildingType.Solar), battery = Count(BuildingType.Battery);
            float supply = C.hq.power + solar * S.Power.SolarPower(1, true)
                + Math.Min(solar * (S.Power.SolarPower(1, false) - S.Power.SolarPower(1, true)) * 0.75f, battery * C.Of(BuildingType.Battery).batteryOutput);
            int demand = Math.Max(0, G.crew + G.crewQueue.Count - C.freeCrew) * C.crewPower;
            foreach (var m in G.miners) demand += S.Power.PowerOf(m);
            foreach (var b in G.buildings)
            {
                demand += S.Power.PowerOf(b);
                foreach (var t in b.queue) demand += C.mechs[(int)t].power;
            }
            foreach (var m in G.mechs) demand += S.Power.PowerOf(m);
            if (supply >= demand + 2) return false;
            return Place(battery < solar ? BuildingType.Battery : BuildingType.Solar, S.Map.HqPos);
        }

        // 이만큼 쌓이면 더 캐도 쓸 손이 없다. 먼 칸까지 가느라 병력을 못 뽑는 일을 막는다
        bool Rich => G.ore > 1500f;

        bool NeedMiner()
        {
            if (Rich) return false;
            int want = Math.Min(12, 2 + (int)(G.survived / 60f));
            if (G.miners.Count >= want) return false;
            var hq = S.Map.HqPos;
            (int gx, int gy) best = (-1, -1);
            float bestScore = float.MaxValue;
            for (int gy = 0; gy < S.Map.GridSide; gy += ColonyMap.MinerSize)
                for (int gx = 0; gx < S.Map.GridSide; gx += ColonyMap.MinerSize)
                {
                    var region = G.regions[S.Map.RegionOfCell(gx, gy)];
                    if (!region.claimed) continue;
                    var p = S.Map.CellCenter(gx, gy);
                    float score = ColonyMap.Dist(p.x, p.z, hq.x, hq.z) - region.tier * 20f - (S.Ore.DepositAt(gx, gy) != Deposit.None ? 30f : 0f);
                    if (score >= bestScore || !S.Construction.CanPlaceMinerAt(gx, gy) || !Reaches(gx, gy)) continue;
                    bestScore = score;
                    best = (gx, gy);
                }
            // 좋은 자리가 떨어지면 넓힌다
            if (bestScore > 0f && NeedLand()) return true;
            if (best.gx < 0) return false;
            if (!S.Power.HasPowerAt(best.gx, best.gy, ColonyMap.MinerSize, ColonyMap.MinerSize))
                return !G.buildings.Exists(b => b.type == BuildingType.Relay && !b.Built) && Place(BuildingType.Relay, S.Map.CellCenter(best.gx, best.gy));
            S.Construction.PlaceMiner(best.gx, best.gy);
            return true;
        }

        // 전력이 닿거나 중계기 하나로 닿을 만한 자리만 본다
        bool Reaches(int gx, int gy)
        {
            var p = S.Map.CellCenter(gx, gy);
            float relay = C.Of(BuildingType.Relay).powerRange * 0.7f;
            foreach (var a in S.Power.PowerAreas())
                if (ColonyMap.Dist(p.x, p.z, a.x, a.z) < a.range + relay) return true;
            return false;
        }

        bool NeedLand()
        {
            int best = -1;
            for (int r = 0; r < G.regions.Count; r++)
                if (S.Map.IsClaimable(r) && G.defenses >= C.claimDefenses[G.regions[r].tier]
                    && (best < 0 || G.regions[r].tier < G.regions[best].tier)) best = r;
            if (best < 0) return false;
            S.Construction.ClaimRegion(best);
            return true;
        }

        bool NeedCrew()
        {
            int seats = NextMech() is MechType t ? C.mechs[(int)t].crew : 0;
            if (S.Crew.IdleCrew + G.crewOff + G.crewQueue.Count >= (Rich ? 4 : 2) + seats) return false;
            if (S.Crew.CrewTotal + G.crewQueue.Count < S.Crew.CrewCap)
            {
                S.Crew.QueueWorker();
                return true;
            }
            // 상한이 막혀도 방어에 쓸 돈까지 묶지 않는다
            return !G.buildings.Exists(b => b.type == BuildingType.LandingPad && !b.Active) && Place(BuildingType.LandingPad, S.Map.HqPos);
        }

        // ───── 병력 ─────

        // 섞는 봇은 지금까지 쓴 광물이 적은 쪽을 고른다
        bool MechTurn()
        {
            if (plan != Plan.Mixed) return plan == Plan.Mechs;
            float guns = Count(BuildingType.Gun) * S.Construction.CostOf(BuildingType.Gun);
            float mechs = Count(BuildingType.RepairBay) * C.Of(BuildingType.RepairBay).ore + G.mechs.Sum(m => MechCost(m.type))
                + G.buildings.Sum(b => b.queue.Sum(MechCost));
            return mechs < guns;
        }

        float MechCost(MechType t) => C.mechs[(int)t].ore + C.mechs[(int)t].crew * C.crewCost;

        MechType? NextMech()
        {
            if (!MechTurn() || Count(BuildingType.RepairBay) == 0) return null;
            int tanks = G.mechs.Count(m => m.type == MechType.Bastion) + G.buildings.Sum(b => b.queue.Count(t => t == MechType.Bastion));
            int all = G.mechs.Count + G.buildings.Sum(b => b.queue.Count);
            if (tanks * 3 < all) return MechType.Bastion;
            return G.crystals >= C.mechs[(int)MechType.Cinder].crystal ? MechType.Cinder : MechType.Kestrel;
        }

        // 모자란 결정을 1분 안에 모을 만큼 정제소를 둔다. 이미 충분하면 모일 때까지 다른 데 쓴다
        bool NeedRefinery(int lack)
        {
            var all = G.buildings.FindAll(b => b.type == BuildingType.Depot);
            if (lack <= 0 || all.Exists(b => !b.Built) || all.Sum(b => 60f / S.Mining.RefineTime(b.level)) >= lack) return false;
            var old = all.Find(b => b.level == 1);
            return old != null ? S.Construction.UpgradeBuilding(old) == null : Place(BuildingType.Depot, S.Map.HqPos);
        }

        bool NeedForce()
        {
            bool mech = MechTurn();
            int units = mech ? G.mechs.Count + G.buildings.Sum(b => b.queue.Count) : Count(BuildingType.Gun);
            float unitCost = mech ? 180f : S.Construction.CostOf(BuildingType.Gun) + 50f;
            // 병력 하나를 더하는 것보다 연구가 광물값을 더 하면 연구를 산다
            bool Worth(Research r, float force) => S.Lab.IsOpen(r)
                && C.researchStep[(int)r] * force * unitCost > S.Lab.CostOf(r) + (G.crystals < S.Lab.CrystalsOf(r) ? (S.Lab.CrystalsOf(r) - G.crystals) * C.Of(BuildingType.Depot).crystalOre : 0f);
            if (S.State.HasHq && units > 0)
            {
                foreach (MechType t in Enum.GetValues(typeof(MechType)))
                    if (C.researchStep[(int)Research.Mech] * G.mechs.Count(m => m.type == t) * unitCost > S.Lab.CostOf(t) && S.Lab.CrystalsOf(t) <= G.crystals && S.Lab.BuyMech(t) == null) return true;
                foreach (var (r, force) in new[] { (Research.Turret, mech ? 0f : units), (Research.Mining, G.miners.Count * 0.7f), (Research.Armor, units * 0.4f),
                    (Research.Work, S.Crew.IdleCrew * 0.5f), (Research.Solar, Count(BuildingType.Solar) * 0.3f), (Research.Barrage, 2f), (Research.Bounty, S.WaveReward * 5f / unitCost) })
                {
                    if (!Worth(r, force)) continue;
                    if (S.Lab.BuyResearch(r) == null) return true;
                    if (G.ore < S.Lab.CostOf(r)) return true;
                    if (NeedRefinery(S.Lab.CrystalsOf(r) - G.crystals)) return true;
                }
            }
            if (!mech)
            {
                var old = G.buildings.Find(b => b.type == BuildingType.Gun && b.level == 1 && b.Built);
                if (units >= 4 && old != null && G.phase != Phase.Combat && G.crystals >= C.Of(BuildingType.Gun).upgradeCrystal)
                {
                    S.Construction.UpgradeBuilding(old);
                    return true;
                }
                // 포탑이 닿지 않는 외곽에 남은 적은 옆에 포탑을 지어 잡는다. 그냥 두면 전투가 끝나지 않는다
                var left = G.phase == Phase.Combat && G.phaseTimer > 60f ? G.enemies.Find(S.Battle.IsSpotted) : null;
                if (left != null && !G.buildings.Exists(b => b.type == BuildingType.Gun && !b.Built)) return Place(BuildingType.Gun, (left.x, left.z));
                int dir = units % Dirs.Count;
                var hq = S.Map.HqPos;
                return Place(BuildingType.Gun, (hq.x + Dirs.X[dir] * 11f, hq.z + Dirs.Z[dir] * 11f));
            }
            var bays = G.buildings.FindAll(b => b.type == BuildingType.RepairBay);
            if (bays.Count < 1 + G.mechs.Count / 8) return Place(BuildingType.RepairBay, S.Map.HqPos);
            var bay = bays.Where(b => b.Built).OrderBy(b => b.queue.Count).FirstOrDefault();
            if (bay == null || !(NextMech() is MechType type)) return false;
            if (S.Factory.QueueMech(bay, type) == null) MechsQueued++;
            return true;
        }

        // 목표 지점에 가장 가까운, 전력이 닿는 자리에 짓는다. 자리가 없으면 false
        bool Place(BuildingType type, (float x, float z) near)
        {
            var size = ColonyMap.SizeOf(type);
            (int gx, int gy) best = (-1, -1);
            float bestD = float.MaxValue;
            for (int gy = 0; gy < S.Map.GridSide; gy++)
                for (int gx = 0; gx < S.Map.GridSide; gx++)
                {
                    var p = S.Map.CellCenter(gx, gy);
                    float d = ColonyMap.Dist(p.x, p.z, near.x, near.z);
                    if (d >= bestD || !S.Construction.CanBuildAt(gx, gy, type) || (type != BuildingType.Hq && !S.Power.HasPowerAt(gx, gy, size.w, size.h))) continue;
                    bestD = d;
                    best = (gx, gy);
                }
            if (best.gx < 0) return false;
            if (S.Construction.Build(best.gx, best.gy, type) == null && type == BuildingType.Gun) GunsBuilt++;
            return true;
        }

        // ───── 전투 조작 ─────

        void Fight()
        {
            var hq = S.Map.HqPos;
            var near = G.enemies.Where(e => e.hp > 0f && S.Battle.IsSpotted(e)).OrderBy(S.Map.DistToHq).ToList();
            if (near.Count > 0 && G.emergencyCooldown <= 0f)
            {
                var at = near.OrderByDescending(e => near.Count(o => ColonyMap.Dist(e.x, e.z, o.x, o.z) <= C.emergencyRadius)).First();
                S.Battle.EmergencyFire(at.x, at.z);
            }
            if (near.Count >= 6 && G.allOutCooldown <= 0f) S.Battle.AllOut();
            var army = G.mechs.FindAll(m => m.Active);
            if (army.Count > 0)
            {
                if (G.phase == Phase.Combat && near.Count > 0)
                {
                    foreach (var m in army)
                        if (m.attackId == 0) S.Squad.OrderAttack(m, near.OrderBy(e => ColonyMap.Dist(e.x, e.z, m.x, m.z)).First());
                }
                else if (G.phase == Phase.Alarm && lastPhase != Phase.Alarm)
                {
                    float x = G.waveDirs.Sum(d => Dirs.X[d]), z = G.waveDirs.Sum(d => Dirs.Z[d]);
                    float length = Math.Max(1f, ColonyMap.Dist(x, z, 0f, 0f));
                    S.Squad.OrderMove(army, hq.x + x / length * 14f, hq.z + z / length * 14f);
                }
                else if (G.phase == Phase.Maintenance && lastPhase != Phase.Maintenance)
                {
                    var bay = G.buildings.Find(b => b.type == BuildingType.RepairBay && b.Active);
                    if (bay != null)
                    {
                        var c = S.Map.BuildingCenter(bay);
                        S.Squad.OrderMove(army, c.x, c.z);
                    }
                }
            }
            lastPhase = G.phase;
        }
    }
}
