using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 작업 로봇의 길찾기
    public class WorkerPaths
    {
        readonly GameSession s;
        readonly ViewStage stage;
        readonly WorkerRoster roster;

        public WorkerPaths(ViewStage stage, WorkerRoster roster)
        {
            this.stage = stage;
            s = stage.Session;
            this.roster = roster;
        }

        public bool Standable(Vector2Int p) => s.Map.InGrid(p.x, p.y) && s.Map.LevelAt(p.x, p.y) == 0
            && !s.Map.IsReservedCell(p.x, p.y) && !stage.Occupied(p.x, p.y) &&
            s.Ore.DepositAt(p.x, p.y) == Deposit.None && s.State.regions[s.Map.RegionOfCell(p.x, p.y)].claimed;

        // 평지의 빈 칸만 지나며, 현장 바로 옆 또는 본부 앞 가장 가까운 빈 칸에서 멈춘다.
        bool BesideSite(WorkerBot bot, Vector2Int p)
        {
            var (w, h) = bot.siteSize;
            // 메카 공장 정면 가운데에는 조립물이 놓인다
            if (bot.bay != null && p.x == bot.site.x + w / 2) return false;
            int dx = p.x - Mathf.Clamp(p.x, bot.site.x, bot.site.x + w - 1);
            int dy = p.y - Mathf.Clamp(p.y, bot.site.y, bot.site.y + h - 1);
            return Mathf.Abs(dx) + Mathf.Abs(dy) == 1;
        }

        // 평지의 빈 칸을 걸어서 가까운 순서로 훑는다
        IEnumerable<Vector2Int> Spread(Vector2Int from, Dictionary<Vector2Int, Vector2Int> previous)
        {
            var frontier = new Queue<Vector2Int>();
            frontier.Enqueue(from);
            previous[from] = from;
            while (frontier.Count > 0)
            {
                var p = frontier.Dequeue();
                yield return p;
                for (int d = 0; d < 4; d++)
                {
                    var q = p + new Vector2Int((int)Dirs.X[d], (int)Dirs.Z[d]);
                    if (previous.ContainsKey(q) || !Standable(q)) continue;
                    previous[q] = p;
                    frontier.Enqueue(q);
                }
            }
        }

        bool Parked(WorkerBot bot, Vector2Int p) => roster.Bots.Exists(o => o != bot && o.job == null && o.planned && o.end == p);

        // 쉬는 로봇은 0.5초마다 자리를 다시 고르므로, 로봇 쪽이 아니라 본부 앞에서부터 훑어 몇 칸 만에 끝낸다
        Vector2Int RestSpot(WorkerBot bot)
        {
            foreach (var p in Spread(roster.Home, new Dictionary<Vector2Int, Vector2Int>()))
                if (Standable(p) && !Parked(bot, p)) return p;
            return roster.Home;
        }

        public void Plan(WorkerBot bot)
        {
            bot.route.Clear();
            bot.servicing = false;
            bot.planned = true;
            bool job = bot.job != null;
            var rest = job ? roster.Home : RestSpot(bot);
            var previous = new Dictionary<Vector2Int, Vector2Int>();
            var end = bot.cell;
            int best = int.MaxValue;
            foreach (var p in Spread(bot.cell, previous))
            {
                if (!Standable(p)) continue;
                if (job && BesideSite(bot, p) && !roster.Bots.Exists(o => o != bot && o.servicing && o.end == p))
                {
                    bot.servicing = true;
                    end = p;
                    break;
                }
                int distance = (p - rest).sqrMagnitude;
                if (distance >= best || (!job && Parked(bot, p))) continue;
                best = distance;
                end = p;
                if (!job && distance == 0) break;
            }
            bot.end = end;
            var steps = new Stack<Vector2Int>();
            for (var p = end; p != bot.cell; p = previous[p]) steps.Push(p);
            foreach (var p in steps) bot.route.Enqueue(p);
        }
    }
}
