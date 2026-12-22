using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 작업 로봇이 메카 공장으로 걸어 들어가 메카가 되어 나오고, 해체하면 다시 걸어 나오는 연출.
    // 인원은 주문하는 순간 GameSession이 빼므로, 로봇이 늦게 닿아도 생산은 기다리지 않는다
    public class WorkerTransit
    {
        readonly GameSession s;
        readonly ViewStage stage;
        readonly WorkerRoster roster;
        readonly WorkerPaths paths;
        readonly WorkerMotion motion;
        readonly WorkerCargo cargo;
        readonly MechView mechs;

        const float RushTime = 3.5f;

        /// <summary>메카 공장마다 지난번에 본, 대기열에 묶인 인원.</summary>
        readonly Dictionary<Building, int> aboard = new Dictionary<Building, int>();

        public WorkerTransit(ViewStage stage, WorkerRoster roster, WorkerPaths paths, WorkerMotion motion, WorkerCargo cargo, MechView mechs)
        {
            this.stage = stage;
            s = stage.Session;
            this.roster = roster;
            this.paths = paths;
            this.motion = motion;
            this.cargo = cargo;
            this.mechs = mechs;
        }

        public void Sync()
        {
            // 새 메카의 인원을 먼저 빼 두어야 남은 감소분이 취소나 파괴로 나온 인원이 된다
            foreach (var m in s.State.mechs)
            {
                if (mechs.Knows(m)) continue;
                int crew = s.Config.mechs[(int)m.type].crew;
                Building home = null;
                foreach (var kv in aboard)
                    if (kv.Value >= crew && (home == null ||
                        (stage.CenterOf(kv.Key) - V(m.x, m.z)).sqrMagnitude < (stage.CenterOf(home) - V(m.x, m.z)).sqrMagnitude)) home = kv.Key;
                if (home == null) continue;
                aboard[home] -= crew;
                mechs.LaunchFrom(m, home);
            }
            foreach (var m in mechs.Dismantled)
                if (s.Factory.BayFor(m) is Building bay) WalkOut(bay, s.Config.mechs[(int)m.type].crew);
            foreach (var b in new List<Building>(aboard.Keys))
                if (!s.State.buildings.Contains(b))
                {
                    Disembark(b, aboard[b]);
                    aboard.Remove(b);
                }
            foreach (var b in s.State.buildings)
            {
                if (b.type != BuildingType.RepairBay) continue;
                int now = CrewIn(b);
                aboard.TryGetValue(b, out int before);
                aboard[b] = now;
                if (now > before) Embark(b, now - before);
                else if (now < before) Disembark(b, before - now);
            }
        }

        int CrewIn(Building b)
        {
            int n = 0;
            foreach (var t in b.queue) n += s.Config.mechs[(int)t].crew;
            return n;
        }

        // 건설과 채굴기를 맡은 로봇은 두고, 노는 로봇 중 가까운 쪽부터 보낸다
        void Embark(Building b, int count)
        {
            for (; count > 0; count--)
            {
                WorkerBot best = null;
                float bestD = float.MaxValue;
                foreach (var bot in roster.Bots)
                {
                    float d = (bot.pos - stage.CenterOf(b)).sqrMagnitude + (bot.job == null || bot.job is string ? 0f : 1e6f);
                    if (d < bestD) { bestD = d; best = bot; }
                }
                if (best == null) return;
                roster.Bots.Remove(best);
                roster.Transit.Add(best);
                if (best.carrying) cargo.Drop(best);
                WorkerRoster.SetOff(best, false);
                best.bay = b;
                best.job = b;
                best.site = new Vector2Int(b.gx, b.gy);
                // 아랫줄만 현장으로 잡아 화면에 보이는 정면으로 들어가게 한다
                best.siteSize = (ColonyMap.SizeOf(b.type).w, 1);
                best.planned = best.servicing = best.inside = best.leaving = false;
                best.wait = 0f;
                best.route.Clear();
            }
        }

        // 아직 들어가지 않은 로봇은 그 자리에서 돌아서고, 이미 들어간 로봇은 문 앞으로 걸어 나온다
        void Disembark(Building b, int count)
        {
            for (int i = roster.Transit.Count - 1; i >= 0 && count > 0; i--)
            {
                var bot = roster.Transit[i];
                if (bot.bay != b || bot.inside || bot.leaving) continue;
                roster.Transit.RemoveAt(i);
                Release(bot);
                count--;
            }
            WalkOut(b, count);
        }

        void WalkOut(Building b, int count)
        {
            int room = Mathf.Min(s.State.crew, WorkerRoster.MaxBots) - roster.Bots.Count - roster.Leaving;
            for (int i = 0; i < Mathf.Min(count, room); i++)
            {
                var end = DoorCell(b, roster.Leaving);
                var bot = roster.Add();
                roster.Bots.Remove(bot);
                roster.Transit.Add(bot);
                bot.leaving = true;
                bot.end = end;
                bot.t.position = bot.pos = stage.CenterOf(b);
            }
        }

        void Release(WorkerBot bot)
        {
            bot.pace = 1f;
            bot.walking = false;
            bot.bay = null;
            bot.job = null;
            bot.leaving = bot.planned = bot.servicing = false;
            bot.route.Clear();
            roster.Bots.Add(bot);
        }

        Vector2Int DoorCell(Building b, int nth)
        {
            var door = new Vector2Int(b.gx + nth % 2 * (ColonyMap.SizeOf(b.type).w - 1), b.gy - 1);
            var best = roster.Home;
            int bestD = int.MaxValue;
            for (int j = -4; j <= 4; j++)
                for (int i = -4; i <= 4; i++)
                {
                    var p = door + new Vector2Int(i, j);
                    int d = i * i + j * j;
                    if (d >= bestD || !paths.Standable(p)) continue;
                    bestD = d;
                    best = p;
                }
            return best;
        }

        public void Step(float dt)
        {
            for (int i = roster.Transit.Count - 1; i >= 0; i--)
            {
                var bot = roster.Transit[i];
                if (bot.leaving)
                {
                    if (!motion.WalkStraight(bot, stage.Cell(bot.end.x, bot.end.y), dt)) continue;
                    bot.cell = bot.end;
                    roster.Transit.RemoveAt(i);
                    Release(bot);
                    continue;
                }
                if (!bot.inside)
                {
                    int left = bot.route.Count;
                    motion.Step(bot, dt);
                    // 메카가 먼저 완성되면 합체로 보이지 않으므로 멀수록 빨리 뛰어 RushTime 안에 닿게 한다
                    if (bot.route.Count > left)
                    {
                        bot.pace = Mathf.Clamp(bot.route.Count * s.Config.cellSize / (s.Config.workerSpeed * RushTime), 1f, 3f);
                        bot.walking = false;
                    }
                    if (bot.route.Count > 0 || !bot.planned) continue;
                    // 정면이 막혔으면 옆과 뒤도 찾아보고, 거기도 막혔으면 잠깐 기다렸다가 곧장 들어간다
                    if (!bot.servicing && bot.siteSize.h == 1)
                    {
                        bot.siteSize = ColonyMap.SizeOf(bot.bay.type);
                        bot.planned = false;
                        continue;
                    }
                    bot.wait += dt;
                    if (!bot.servicing && bot.wait < 2f) continue;
                    bot.inside = true;
                    bot.pos += bot.drift;
                    bot.drift = Vector3.zero;
                }
                if (!motion.WalkStraight(bot, stage.CenterOf(bot.bay), dt)) continue;
                Kill(bot.t.gameObject);
                roster.Transit.RemoveAt(i);
            }
        }
    }
}
